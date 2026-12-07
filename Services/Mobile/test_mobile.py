import io
import json
import secrets
import tempfile
import threading
import time
import unittest
from contextlib import closing
from http.client import HTTPConnection
from pathlib import Path
from wsgiref.simple_server import make_server

from Services.Mobile.server import MobileApplication, PUBLIC_FILES, PUBLIC_SITE
from Services.Family.server import QuietHandler, ThreadedServer
from Services.Family.verification_fixture import TestMailbox
from Tools.LearningApp.check_mobile_pilot import PilotClient, run_pilot


class SharedServiceTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.app = MobileApplication(Path(directory.name) / "mobile.sqlite3", stage="test")
        self.app.family.mailer = TestMailbox()
        self.addCleanup(self.app.races.service.db.close)

    def request(self, method, path, token="", data=None, status=200):
        body = json.dumps(data or {}).encode()
        env = {"REQUEST_METHOD":method,"PATH_INFO":path,"CONTENT_LENGTH":str(len(body)),
               "CONTENT_TYPE":"application/json","HTTP_AUTHORIZATION":"Bearer "+token if token else "",
               "wsgi.input":io.BytesIO(body),"REMOTE_ADDR":"127.0.0.1"}
        code = []
        output = b"".join(self.app(env,lambda value,headers:code.append(int(value.split()[0]))))
        self.assertEqual(code[0], status, output)
        return json.loads(output)

    def parent(self, name, email):
        return self.request("POST", "/v1/parent/register", data={"name":name, "email":email, "password":"local-test-only"})["token"]

    def issue(self, token, scope):
        data = {"scope": scope, "noticeVersion": 2}
        self.request("POST", "/v1/parent/consent/start", token, data)
        with closing(self.app.family.connect()) as db:
            from Services.Family.server import digest
            email = db.execute("SELECT p.email FROM parents p JOIN sessions s ON s.parent_id=p.id WHERE s.token_hash=?", (digest(token),)).fetchone()[0]
        data.update(emailCode=self.app.family.mailer.codes[email, scope], confirmed=True)
        return self.request("POST", "/v1/parent/approval-code", token, data)["code"]

    def start_http(self):
        server = make_server("127.0.0.1", 0, self.app, ThreadedServer, QuietHandler)
        self.addCleanup(server.server_close)
        thread = threading.Thread(target=server.serve_forever, daemon=True)
        thread.start()
        self.addCleanup(thread.join)
        self.addCleanup(server.shutdown)
        return server.server_port

    def test_direct_host_serves_only_public_store_documents(self):
        port = self.start_http()
        with closing(HTTPConnection("127.0.0.1", port, timeout=5)) as http:
            for name in PUBLIC_FILES:
                for method in ("GET", "HEAD"):
                    with self.subTest(name=name, method=method):
                        http.request(method, "/belgeler/" + name)
                        with http.getresponse() as reply:
                            page = (PUBLIC_SITE / name).read_bytes()
                            self.assertEqual(reply.status, 200)
                            self.assertEqual(int(reply.getheader("Content-Length")), len(page))
                            self.assertEqual(reply.read(), page if method == "GET" else b"")
            for method, path, status in (("GET", "/belgeler/unknown.txt", 404), ("POST", "/belgeler/eula.html", 405)):
                http.request(method, path)
                with http.getresponse() as reply:
                    self.assertEqual(reply.status, status)
                    reply.read()

    def test_live_health_reflects_guardian_enrollment_configuration(self):
        self.app.stage = "live"
        self.assertTrue(self.request("GET", "/health")["consentMailConfigured"])
        self.app.family.mailer.configured = False
        self.assertFalse(self.request("GET", "/health")["consentMailConfigured"])
        parent = self.parent("Veli", "guardian@example.test")
        result = self.request("POST", "/v1/parent/consent/start", parent, {"scope": "race", "noticeVersion":2}, status=503)
        self.assertEqual(result["error"], "mail_unavailable")

    def test_guardian_link_and_friend_race_with_two_http_clients(self):
        parent = self.parent("Veli", "guardian@example.test")
        client = PilotClient(f"http://127.0.0.1:{self.start_http()}")

        def issue(scope, number):
            if scope == "race" and number == 1:
                summary, = client.request("GET", "/v1/parent/children", parent)["children"]
                self.assertEqual(summary["progress"]["name"], "Deneme")
                self.assertEqual(summary["progress"]["results"][0]["stars"], 1)
            return self.issue(parent, scope)

        run_pilot(client.request, issue, report=lambda _: None)
        overview = client.request("GET", "/v1/parent/children", parent)
        self.assertEqual((overview["children"], overview["permissions"]), ([], []))
        with closing(self.app.family.connect()) as db:
            for table in ("players", "friends", "rooms", "results", "links"):
                self.assertEqual(db.execute("SELECT COUNT(*) FROM " + table).fetchone()[0], 0, table)

    def test_inactivity_expires_accounts_without_removing_an_active_family(self):
        now = int(time.time())
        old = now - 366 * 86400
        for name in ("active","old"):
            token = self.parent(name, name+"@example.test")
            code = self.issue(token, "race")
            racer = secrets.token_hex(32)
            self.request("POST","/v1/account/authorize",racer,{"code":code})
            player = self.request("POST","/v1/session",racer)["me"]
            if name == "old":
                with closing(self.app.family.connect()) as db, db:
                    db.execute("UPDATE players SET last_seen=? WHERE id=?",(old,player["id"]))
        with closing(self.app.family.connect()) as db, db:
            db.execute("UPDATE parent_activity SET last_active=?", (old,))
        self.app.cleanup()
        with closing(self.app.family.connect()) as db:
            self.assertEqual([r["email"] for r in db.execute("SELECT email FROM parents")], ["active@example.test"])
            self.assertEqual(db.execute("SELECT COUNT(*) FROM players").fetchone()[0],1)

    def test_independent_scopes_and_parent_erasure_use_one_database(self):
        parent = self.parent("Test", "adult@example.test")
        racer = secrets.token_hex(32)
        child = "d_" + secrets.token_urlsafe(32)
        self.request("POST","/v1/session",racer,status=428)
        def issue(scope):
            return self.issue(parent, scope)
        race = issue("race")
        self.request("POST","/v1/child/authorize",child,{"code":race},403)
        self.request("POST","/v1/account/authorize",racer,{"code":race})
        self.assertEqual(self.request("POST","/v1/session",racer)["me"]["name"], "Sen")
        progress = self.request("POST","/v1/child/authorize",child,{"code":issue("progress")})
        permits = self.request("GET","/v1/parent/children",parent)["permissions"]
        labels = {permit["scope"]: permit["label"] for permit in permits}
        self.assertEqual(labels["progress"], "")
        self.assertTrue(labels["race"].startswith("Oyuncu "))
        self.request("DELETE","/v1/parent/permissions/"+progress["id"],parent)
        self.request("GET","/v1/child/permission",child,status=403)
        self.request("GET","/v1/state",racer)
        self.request("DELETE","/v1/parent/account",parent)
        self.request("GET","/v1/state",racer,status=428)
        self.request("DELETE","/v1/account",racer)
        with closing(self.app.family.connect()) as db:
            for table in ("parents","children","sessions","players","permissions","verified_guardians","approval_codes"):
                self.assertEqual(db.execute("SELECT COUNT(*) FROM " + table).fetchone()[0], 0, table)
            self.assertEqual(db.execute("PRAGMA foreign_key_check").fetchall(), [])
