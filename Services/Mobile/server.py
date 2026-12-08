"""Run both mobile APIs on one origin and one transactional SQLite database."""
import argparse
import json
import logging
import sqlite3
import threading
import time
from contextlib import closing
from pathlib import Path
from wsgiref.simple_server import make_server

from Services.Family.server import FamilyApplication, QuietHandler, ThreadedServer
from Services.Family import consents
from Services.Mobile.quiz import QuizService
from Tools.LearningApp.Online.server import OnlineService, WsgiApplication


PUBLIC_SITE = Path(__file__).resolve().parents[2] / "Docs/Magaza/web"
PUBLIC_FILES = {
    "gizlilik.html": "text/html", "eula.html": "text/html", "hesap-silme.html": "text/html",
    "destek.html": "text/html", "veli-dogrulama.html": "text/html",
    "belgeler.css": "text/css", "atiflar.txt": "text/plain",
}


class MobileApplication:
    def __init__(self, database, stage="live"):
        self.stage = stage
        self.family = FamilyApplication(database)
        self.races = WsgiApplication(OnlineService(database))
        self.quiz_rooms = WsgiApplication(QuizService())

    def __call__(self, environ, start_response):
        path = environ.get("PATH_INFO", "")
        if path.startswith("/belgeler/"):
            # Managed hosting terminates HTTPS itself and routes directly to this process.
            name = path.removeprefix("/belgeler/")
            if name not in PUBLIC_FILES:
                start_response("404 Not Found", [("Content-Length", "0")])
                return [b""]
            method = environ.get("REQUEST_METHOD")
            if method not in ("GET", "HEAD"):
                start_response("405 Method Not Allowed", [("Allow", "GET, HEAD"), ("Content-Length", "0")])
                return [b""]
            page = (PUBLIC_SITE / name).read_bytes()
            start_response("200 OK", [("Content-Type", PUBLIC_FILES[name] + "; charset=utf-8"),
                                       ("Content-Length", str(len(page))), ("X-Content-Type-Options", "nosniff"),
                                       ("Referrer-Policy", "no-referrer")])
            return [page if method == "GET" else b""]
        if path == "/health" and environ.get("REQUEST_METHOD") == "GET":
            payload = json.dumps({"ok": True, "service": "deprem-mobile", "version": 3,
                                  "stage": self.stage, "consentMailConfigured": self.family.mailer.configured,
                                  "quizRooms": True}).encode()
            start_response("200 OK",
                           [("Content-Type", "application/json"), ("Content-Length", str(len(payload))),
                            ("Cache-Control", "no-store")])
            return [payload]
        if path.startswith(("/v1/parent/", "/v1/child/")) or path == "/v1/child":
            return self.family(environ, start_response)
        if path.startswith("/v1/quiz/"):
            return self.quiz_rooms(environ, start_response)
        return self.races(environ, start_response)

    def cleanup(self):
        now = int(time.time())
        with closing(self.family.connect()) as db, db:
            for table, column in (("approval_codes", "expires"), ("parent_invitations", "expires"),
                                  ("pair_codes", "expires_at"), ("sessions", "expires_at")):
                db.execute(f"DELETE FROM {table} WHERE {column}<=?", (now,))
            db.execute("DELETE FROM rate_limits WHERE window_start<=?", (now - 86400,))
            db.execute("DELETE FROM children WHERE revoked=1 AND updated_at<=?", (now - 86400,))
            cutoff = now - 365 * 86400
            db.execute("DELETE FROM children WHERE updated_at<=? AND NOT EXISTS (SELECT 1 FROM permissions a "
                       "WHERE a.scope='progress' AND a.subject=children.token_hash)", (cutoff,))
            for racer in db.execute("SELECT credential FROM players WHERE last_seen<=?", (cutoff,)).fetchall():
                consents.erase_racer(db, racer["credential"])
            db.execute("DELETE FROM permissions WHERE scope='race' AND approved_at<=? AND "
                       "NOT EXISTS (SELECT 1 FROM players WHERE credential=permissions.subject)", (cutoff,))
            # Keep a guardian's account if a child is still actively using a permission they gave.
            inactive = db.execute("""SELECT parent_id FROM parent_activity p WHERE last_active<=?
                AND NOT EXISTS (SELECT 1 FROM permissions a JOIN players g ON g.credential=a.subject
                    WHERE a.parent_id=p.parent_id AND a.scope='race' AND g.last_seen>?)
                AND NOT EXISTS (SELECT 1 FROM permissions a JOIN children c ON c.token_hash=a.subject
                    WHERE a.parent_id=p.parent_id AND a.scope='progress' AND c.updated_at>?)""", (cutoff,cutoff,cutoff)).fetchall()
            for guardian in inactive:
                consents.erase_parent(db, guardian["parent_id"])

    def housekeeping(self):
        while True:
            try:
                self.cleanup()
            except sqlite3.Error:
                logging.exception("Mobile storage maintenance will retry")
                time.sleep(60)
            else:
                time.sleep(3600)

    def quiz_housekeeping(self):
        quiz = self.quiz_rooms.service
        while True:
            quiz.purge(quiz.clock())
            time.sleep(30)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--database", required=True)
    parser.add_argument("--port", type=int, default=8787)
    parser.add_argument("--stage", choices=("test", "live"), default="live")
    parser.add_argument("--dev", action="store_true")
    args = parser.parse_args()
    app = MobileApplication(args.database, stage=args.stage)
    threading.Thread(target=app.family.receipt_worker, daemon=True).start()
    threading.Thread(target=app.housekeeping, daemon=True).start()
    threading.Thread(target=app.quiz_housekeeping, daemon=True).start()
    if args.dev:
        with make_server("127.0.0.1", args.port, app, ThreadedServer, QuietHandler) as server:
            server.serve_forever()
    else:
        from waitress import serve
        # Only the hosting HTTPS proxy (or Caddy on the private Compose network) can reach this port.
        serve(app, host="0.0.0.0", port=args.port, threads=8, trusted_proxy="*",
              trusted_proxy_count=1, trusted_proxy_headers={"x-forwarded-for","x-forwarded-proto"},
              max_request_body_size=32768, channel_timeout=30)


if __name__ == "__main__":
    main()
