import io
import json
from pathlib import Path
import secrets
import tempfile
import threading
import unittest
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
from urllib.error import HTTPError
from urllib.request import Request, urlopen
from wsgiref.simple_server import make_server

from server import CODE_TTL, SESSION_TTL, FamilyApplication, QuietHandler, ThreadedServer, digest
from consent_mail import CODE_TTL as EMAIL_TTL, FOLLOW_UP_DELAY
import consents
from verification_fixture import TestMailbox
from urllib.parse import urlsplit


class FamilyApiTests(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.now = [1_791_158_400]
        self.mail = TestMailbox()
        self.app = FamilyApplication(Path(self.folder.name) / "family.sqlite3", clock=lambda: self.now[0], mailer=self.mail)
        self.sponsor = None

    def tearDown(self):
        self.folder.cleanup()

    def request(self, method, path, data=None, token="", app=None):
        payload = json.dumps(data or {}).encode()
        status = []
        env = {"REQUEST_METHOD": method, "PATH_INFO": path, "CONTENT_TYPE": "application/json",
               "CONTENT_LENGTH": str(len(payload)), "wsgi.input": io.BytesIO(payload), "REMOTE_ADDR": "127.0.0.1",
               "HTTP_AUTHORIZATION": "Bearer " + token if token else ""}
        output = (app or self.app)(env, lambda code, headers: status.append(int(code.split()[0])))
        return status[0], json.loads(b"".join(output))

    def parent(self, email="veli@example.test", name="Veli", legacy=True):
        status, data = self.request("POST", "/v1/parent/register", {"name": name, "email": email, "password": "Birlikte2026!"})
        self.assertEqual(status, 200, data)
        if legacy:
            # Model accounts which completed the previous release's guardian verification.
            with closing(self.app.connect()) as db, db:
                db.execute("INSERT INTO verified_guardians SELECT id,? FROM parents WHERE email=?", (self.now[0], email.casefold()))
            self.sponsor = self.sponsor or data["token"]
        return data["token"]

    def start(self, parent, scope="progress"):
        return self.request("POST", "/v1/parent/consent/start", {"scope": scope, "noticeVersion": 2}, parent)

    def approve(self, parent, code, scope="progress", confirmed=True):
        return self.request("POST", "/v1/parent/approval-code",
                            {"scope": scope, "noticeVersion": 2, "confirmed": confirmed, "emailCode": code}, parent)

    def browser(self, method, query):
        payload = query.encode() if method == "POST" else b""
        env = {"REQUEST_METHOD": method, "PATH_INFO": "/v1/parent/consent/withdraw",
               "QUERY_STRING": query if method == "GET" else "", "CONTENT_TYPE": "application/x-www-form-urlencoded",
               "CONTENT_LENGTH": str(len(payload)), "wsgi.input": io.BytesIO(payload)}
        status = []
        result = self.app(env, lambda code, _: status.append(int(code.split()[0])))
        return status[0], b"".join(result).decode()

    @staticmethod
    def progress(name="Ada", completed=None):
        return {"progress": {"name": name, "completed": completed or ["child-0"],
                             "results": [{"id": "child:bag-packing", "stars": 3, "score": 900}],
                             "reviewTopics": [{"courseId": "child-0", "count": 2}],
                             "lastActivity": "2026-10-05", "streak": 2, "longestStreak": 3,
                             "todayActivities": 2, "xp": 9999, "resumeCourse": "child-1", "resumeExercise": 1}}

    def child(self, name="Ada"):
        token = "d_" + secrets.token_urlsafe(32)
        parent = self.sponsor or self.parent()
        with closing(self.app.connect()) as db, db:
            pid = db.execute("SELECT parent_id FROM sessions WHERE token_hash=?", (digest(parent),)).fetchone()[0]
            code = consents.issue(db, pid, "progress", self.now[0])
        self.assertEqual(self.request("POST", "/v1/child/authorize", {"code": code}, token)[0], 200)
        status, data = self.request("PUT", "/v1/child/progress", self.progress(name), token)
        self.assertEqual(status, 200, data)
        return token, data["id"]

    def code(self, token):
        status, data = self.request("POST", "/v1/child/pair-code", {}, token)
        self.assertEqual(status, 200, data)
        return data["code"]

    def link(self, parent, child):
        status, data = self.request("POST", "/v1/parent/links", {"code": self.code(child)}, parent)
        self.assertEqual(status, 200, data)

    def test_registration_hashes_credentials_and_login_is_case_insensitive(self):
        token = self.parent(email="Veli@Example.Test")
        with closing(self.app.connect()) as conn:
            row = conn.execute("SELECT * FROM parents").fetchone()
            self.assertEqual(row["email"], "veli@example.test")
            self.assertNotEqual(row["password_hash"], b"Birlikte2026!")
            self.assertEqual(len(row["password_salt"]), 16)
            saved = conn.execute("SELECT token_hash FROM sessions").fetchone()[0]
            self.assertNotEqual(saved, token)
        status, data = self.request("POST", "/v1/parent/login", {"email": "VELI@example.test", "password": "Birlikte2026!"})
        self.assertEqual(status, 200)
        self.assertNotEqual(data["token"], token)
        status, _ = self.request("POST", "/v1/parent/login", {"email": "veli@example.test", "password": "yanlisparola"})
        self.assertEqual(status, 401)

    def test_link_sync_and_restart_keep_each_child_separate(self):
        parent = self.parent()
        ada, ada_id = self.child()
        can, can_id = self.child("Can")
        self.link(parent, ada)
        self.link(parent, can)
        status, _ = self.request("PUT", "/v1/child/progress", self.progress("Ada", ["child-0", "child-1"]), ada)
        self.assertEqual(status, 200)
        restarted = FamilyApplication(self.app.database, clock=lambda: self.now[0])
        status, data = self.request("GET", "/v1/parent/children", token=parent, app=restarted)
        self.assertEqual(status, 200)
        children = {c["id"]: c for c in data["children"]}
        self.assertEqual(children[ada_id]["progress"]["xp"], 80)
        self.assertEqual(children[can_id]["progress"]["xp"], 50)
        self.assertEqual(len(children[can_id]["progress"]["completed"]), 1)
        self.assertEqual({permission["label"] for permission in data["permissions"]}, {"Ada", "Can"})
        self.assertNotIn("token", json.dumps(data))
        self.assertNotIn("email", json.dumps(data))

    def test_entire_published_child_path_syncs_and_resumes_at_its_last_lesson(self):
        catalog = Path(__file__).resolve().parents[2] / "Assets/LearningApp/Resources/LearningApp/catalog.json"
        courses = [c["id"] for c in json.loads(catalog.read_text(encoding="utf-8"))["courses"] if not c["adult"]]
        parent = self.parent()
        child, child_id = self.child()
        self.link(parent, child)
        data = self.progress(completed=courses)
        data["progress"].update(resumeCourse=courses[-1], reviewTopics=[{"courseId": c, "count": 1} for c in courses])
        self.assertEqual(self.request("PUT", "/v1/child/progress", data, child)[0], 200)
        _, response = self.request("GET", "/v1/parent/children", token=parent)
        saved = next(c["progress"] for c in response["children"] if c["id"] == child_id)
        self.assertCountEqual(saved["completed"], courses)
        self.assertEqual(saved["resumeCourse"], courses[-1])
        self.assertEqual(len(saved["reviewTopics"]), len(courses))
        data["progress"]["resumeCourse"] = "child-" + str(len(courses))
        self.assertEqual(self.request("PUT", "/v1/child/progress", data, child)[0], 400)

    def test_other_parent_and_child_cannot_access_or_write_another_child(self):
        parent = self.parent()
        stranger = self.parent("baska@example.test")
        child, child_id = self.child()
        other, _ = self.child("Can")
        self.link(parent, child)
        _, data = self.request("GET", "/v1/parent/children", token=stranger)
        self.assertEqual(data["children"], [])
        status, _ = self.request("DELETE", "/v1/parent/children/" + child_id, token=stranger)
        self.assertEqual(status, 404)
        for method, path, token, body in [
            ("GET", "/v1/parent/children", child, {}),
            ("GET", "/v1/parent/children", "", {}),
            ("PUT", "/v1/child/progress", parent, self.progress()),
            ("POST", "/v1/child/pair-code", parent, {}),
        ]:
            status, _ = self.request(method, path, body, token)
            self.assertEqual(status, 401, path)
        _, guardians = self.request("GET", "/v1/child/guardians", token=other)
        self.assertEqual([p["name"] for p in guardians["guardians"]], ["Veli"])

    def test_pair_codes_expire_are_single_use_and_rotation_invalidates_previous(self):
        parent = self.parent()
        child, _ = self.child()
        old = self.code(child)
        new = self.code(child)
        status, _ = self.request("POST", "/v1/parent/links", {"code": old}, parent)
        self.assertEqual(status, 400)
        status, _ = self.request("POST", "/v1/parent/links", {"code": new[:4].lower() + "-" + new[4:].lower()}, parent)
        self.assertEqual(status, 200)
        status, _ = self.request("POST", "/v1/parent/links", {"code": new}, parent)
        self.assertEqual(status, 400)
        expired = self.code(child)
        self.now[0] += CODE_TTL
        status, _ = self.request("POST", "/v1/parent/links", {"code": expired}, parent)
        self.assertEqual(status, 400)

    def test_failed_code_guesses_are_rate_limited(self):
        parent = self.parent()
        for _ in range(5):
            status, _ = self.request("POST", "/v1/parent/links", {"code": "ABCDEFGH"}, parent)
            self.assertEqual(status, 400)
        status, _ = self.request("POST", "/v1/parent/links", {"code": "ABCDEFGH"}, parent)
        self.assertEqual(status, 429)
        self.now[0] += 60
        status, _ = self.request("POST", "/v1/parent/links", {"code": "ABCDEFGH"}, parent)
        self.assertEqual(status, 400)

    def test_failed_login_counters_survive_errors(self):
        self.parent()
        for _ in range(9):
            status, _ = self.request("POST", "/v1/parent/login", {"email": "veli@example.test", "password": "yanlisparola"})
            self.assertEqual(status, 401)
        status, _ = self.request("POST", "/v1/parent/login", {"email": "veli@example.test", "password": "Birlikte2026!"})
        self.assertEqual(status, 429)

    def test_child_can_revoke_one_guardian_or_stop_all_sharing(self):
        parent = self.parent()
        second = self.parent("anne@example.test", "Anne")
        child, _ = self.child()
        self.link(parent, child)
        self.link(second, child)
        _, guardians = self.request("GET", "/v1/child/guardians", token=child)
        self.assertEqual(len(guardians["guardians"]), 2)
        self.assertNotIn("email", json.dumps(guardians))
        parent_id = next(p["id"] for p in guardians["guardians"] if p["name"] == "Veli")
        status, _ = self.request("DELETE", "/v1/child/guardians/" + parent_id, token=child)
        self.assertEqual(status, 200)
        _, data = self.request("GET", "/v1/parent/children", token=parent)
        self.assertEqual(data["children"], [])
        self.assertEqual([permission["label"] for permission in data["permissions"]], [""])
        unused = self.code(child)
        status, _ = self.request("DELETE", "/v1/child", token=child)
        self.assertEqual(status, 200)
        _, data = self.request("GET", "/v1/parent/children", token=second)
        self.assertEqual(data["children"], [])
        status, _ = self.request("PUT", "/v1/child/progress", self.progress(), child)
        self.assertEqual(status, 410, "A stopped device must never silently re-enroll")
        status, _ = self.request("POST", "/v1/parent/links", {"code": unused}, second)
        self.assertEqual(status, 400)
        self.assertEqual(self.request("DELETE", "/v1/child", token=child)[0], 200)
        with closing(self.app.connect()) as conn:
            self.assertEqual(conn.execute("SELECT snapshot FROM children").fetchone()[0], "{}")

    def test_parent_unlink_and_account_deletion_revoke_access(self):
        parent = self.parent()
        child, child_id = self.child()
        self.link(parent, child)
        status, _ = self.request("DELETE", "/v1/parent/children/" + child_id, token=parent)
        self.assertEqual(status, 200)
        self.link(parent, child)
        status, _ = self.request("DELETE", "/v1/parent/account", token=parent)
        self.assertEqual(status, 200)
        self.assertEqual(self.request("GET", "/v1/parent/children", token=parent)[0], 401)
        self.assertEqual(self.request("GET", "/v1/child/permission", token=child)[0], 403)

    def test_mailbox_ownership_scope_expiry_and_withdrawal(self):
        parent = self.parent(legacy=False)
        other = self.parent("other@example.test", legacy=False)
        child = "d_" + secrets.token_urlsafe(32)
        self.assertEqual(self.request("PUT", "/v1/child/progress", self.progress(), child)[0], 403)
        status, reply = self.start(parent)
        self.assertEqual(status, 200)
        self.assertNotIn("code", reply)
        code = self.mail.codes["veli@example.test", "progress"]
        self.assertEqual(self.approve(other, code)[0], 403)
        self.assertEqual(self.approve(parent, code, "race")[0], 403)
        self.assertEqual(self.approve(parent, code, confirmed=False)[0], 400)
        self.assertEqual(self.start(parent)[0], 429)
        self.now[0] += EMAIL_TTL
        self.assertEqual(self.approve(parent, code)[0], 403)
        self.assertEqual(self.start(parent)[0], 200)
        code = self.mail.codes["veli@example.test", "progress"]
        status, grant = self.approve(parent, code)
        self.assertEqual(status, 200)
        self.assertEqual(self.approve(parent, code)[0], 403)
        self.assertEqual(self.request("POST", "/v1/child/authorize", {"code": grant["code"]}, child)[0], 200)
        self.assertEqual(self.request("PUT", "/v1/child/progress", self.progress(), child)[0], 200)
        self.assertEqual(self.request("GET", "/v1/parent/children", token=parent)[1]["children"][0]["progress"]["name"], "Ada")
        self.assertFalse(self.request("GET", "/v1/parent/children", token=other)[1]["children"])
        self.assertEqual(self.request("POST", "/v1/child/pair-code", {}, child)[0], 403)
        self.assertEqual(self.request("POST", "/v1/parent/verification/check", token=parent)[1]["verified"], False)
        self.app.send_due_receipts()
        self.assertFalse(self.mail.receipts)
        self.now[0] += FOLLOW_UP_DELAY
        self.app.send_due_receipts()
        self.app.send_due_receipts()
        self.assertEqual(len(self.mail.receipts), 1)
        query = urlsplit(self.mail.receipts[0][3]).query
        self.assertIn("Bu izni geri al", self.browser("GET", query)[1])
        self.assertEqual(self.request("GET", "/v1/child/permission", token=child)[0], 200)
        self.assertEqual(self.browser("POST", query)[0], 200)
        self.assertEqual(self.request("GET", "/v1/child/permission", token=child)[0], 403)
        self.assertIn("etkin izin bulunmuyor", self.browser("POST", query)[1])

    def test_logout_and_expiry_invalidate_sessions(self):
        parent = self.parent()
        status, _ = self.request("POST", "/v1/parent/logout", {}, parent)
        self.assertEqual(status, 200)
        self.assertEqual(self.request("GET", "/v1/parent/children", token=parent)[0], 401)
        new = self.parent("anne@example.test")
        self.now[0] += SESSION_TTL
        self.assertEqual(self.request("GET", "/v1/parent/children", token=new)[0], 401)

    def test_failed_mail_delivery_cannot_grant_access_and_new_registration_is_independent(self):
        self.mail.configured = False
        parent = self.parent(legacy=False)
        self.assertEqual(self.request("POST", "/v1/parent/register", {"name":"V", "email":"veli@example.test", "password":"different-password"})[0], 409)
        self.assertEqual(self.start(parent)[0], 503)
        self.assertEqual(self.approve(parent, "")[0], 403)
        self.mail.configured = True
        self.assertEqual(self.start(parent)[0], 200)
        for _ in range(5):
            self.assertEqual(self.approve(parent, "WRONG")[0], 403)
        self.assertEqual(self.approve(parent, self.mail.codes["veli@example.test", "progress"])[0], 403)
        self.assertEqual(self.request("POST", "/v1/parent/verification/start", {"email":"veli@example.test", "country":"CY"})[0], 410)
        self.assertEqual(self.request("POST", "/v1/parent/approval-code", {"scope":"race", "noticeVersion":1}, parent)[0], 400)

    def test_delayed_mail_retries_after_restart_and_parent_deletion_clears_secrets(self):
        parent = self.parent(legacy=False)
        self.start(parent)
        grant = self.approve(parent, self.mail.codes["veli@example.test","progress"])[1]["code"]
        child = "d_" + secrets.token_urlsafe(32)
        self.request("POST", "/v1/child/authorize", {"code": grant}, child)
        self.now[0] += FOLLOW_UP_DELAY
        self.mail.configured = False
        self.app.send_due_receipts()
        self.assertFalse(self.mail.receipts)
        self.now[0] += 301
        self.mail.configured = True
        restarted = FamilyApplication(self.app.database, clock=lambda: self.now[0], mailer=self.mail)
        restarted.send_due_receipts()
        self.assertEqual(len(self.mail.receipts), 1)
        session = self.request("POST", "/v1/parent/login", {"email":"veli@example.test","password":"Birlikte2026!"})[1]["token"]
        self.start(session, "race")
        self.assertEqual(self.request("DELETE","/v1/parent/account",token=session)[0], 200)
        with closing(self.app.connect()) as db:
            for table in ("children", "email_challenges", "consent_receipts", "permissions"):
                self.assertEqual(db.execute("SELECT COUNT(*) FROM " + table).fetchone()[0], 0)

    def test_private_fields_adult_progress_and_invalid_payloads_are_rejected(self):
        child, _ = self.child()
        for patch in [{"plan": [{"key": "address", "value": "private"}]},
                      {"mistakes": [{"question": "private"}]}, {"completed": ["adult-0"]},
                      {"results": [{"id": "adult:bag-packing", "stars": 3, "score": 100}]},
                      {"streak": -1}, {"streak": True}, {"lastActivity": "yesterday"},
                      {"reviewTopics": [{"courseId": "adult-0", "count": 2}]}]:
            data = self.progress()
            data["progress"].update(patch)
            status, _ = self.request("PUT", "/v1/child/progress", data, child)
            self.assertEqual(status, 400, patch)
        self.assertEqual(self.request("PUT", "/v1/child/progress", {"progress": "invalid"}, child)[0], 400)
        self.assertEqual(self.request("POST", "/v1/parent/register", {"email": "x", "password": "short", "name": "Veli"})[0], 400)

    def test_device_retry_is_idempotent_and_code_is_stored_only_as_hash(self):
        child, child_id = self.child()
        status, data = self.request("PUT", "/v1/child/progress", self.progress(), child)
        self.assertEqual(status, 200)
        self.assertEqual(data["id"], child_id)
        code = self.code(child)
        with closing(self.app.connect()) as conn:
            self.assertEqual(conn.execute("SELECT COUNT(*) FROM children").fetchone()[0], 1)
            saved = conn.execute("SELECT code_hash FROM pair_codes").fetchone()[0]
            self.assertEqual(saved, digest(code))
            self.assertNotEqual(saved, code)

    def test_real_http_redeems_code_atomically_for_concurrent_parents(self):
        parent = self.parent()
        second = self.parent("anne@example.test")
        child, _ = self.child()
        code = self.code(child)
        with make_server("127.0.0.1", 0, self.app, server_class=ThreadedServer, handler_class=QuietHandler) as server:
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            url = f"http://127.0.0.1:{server.server_port}/v1/parent/links"

            def redeem(token):
                request = Request(url, json.dumps({"code": code}).encode(), headers={
                    "Content-Type": "application/json", "Authorization": "Bearer " + token}, method="POST")
                try:
                    with urlopen(request, timeout=10) as response:
                        return response.status
                except HTTPError as error:
                    with error:
                        return error.code

            try:
                with ThreadPoolExecutor(max_workers=2) as pool:
                    statuses = list(pool.map(redeem, [parent, second]))
                self.assertEqual(sorted(statuses), [200, 400])
            finally:
                server.shutdown()
                thread.join(timeout=5)


if __name__ == "__main__":
    unittest.main(verbosity=2)
