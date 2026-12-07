"""Scoped guardian permissions shared by the family and multiplayer services in one SQLite database."""
import hashlib
import re
import secrets

VERSION = 2
TTL = 600
ALPHABET = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"
SCOPES = ("progress", "race")
SCHEMA = """
CREATE TABLE IF NOT EXISTS verified_guardians (
    parent_id TEXT PRIMARY KEY REFERENCES parents(id) ON DELETE CASCADE, verified_at INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS approval_codes (
    hash TEXT PRIMARY KEY, parent_id TEXT NOT NULL REFERENCES parents(id) ON DELETE CASCADE,
    scope TEXT NOT NULL, expires INTEGER NOT NULL, UNIQUE(parent_id,scope));
CREATE TABLE IF NOT EXISTS permissions (
    id TEXT PRIMARY KEY, subject TEXT NOT NULL, scope TEXT NOT NULL,
    parent_id TEXT NOT NULL REFERENCES parents(id) ON DELETE CASCADE,
    notice_version INTEGER NOT NULL, approved_at INTEGER NOT NULL, code_hash TEXT NOT NULL,
    UNIQUE(subject,scope));
CREATE INDEX IF NOT EXISTS permission_parent ON permissions(parent_id);
CREATE TABLE IF NOT EXISTS email_challenges (
    parent_id TEXT NOT NULL REFERENCES parents(id) ON DELETE CASCADE, scope TEXT NOT NULL,
    notice_version INTEGER NOT NULL, code_hash TEXT NOT NULL, issued INTEGER NOT NULL,
    expires INTEGER NOT NULL, attempts INTEGER NOT NULL DEFAULT 0, sent INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY(parent_id,scope));
CREATE TABLE IF NOT EXISTS consent_receipts (
    grant_hash TEXT PRIMARY KEY, parent_id TEXT NOT NULL REFERENCES parents(id) ON DELETE CASCADE,
    scope TEXT NOT NULL, notice_version INTEGER NOT NULL, approved_at INTEGER NOT NULL,
    next_send INTEGER NOT NULL, sent_at INTEGER, revoke_hash TEXT UNIQUE);
CREATE INDEX IF NOT EXISTS receipt_due ON consent_receipts(sent_at,next_send);
CREATE TRIGGER IF NOT EXISTS erase_permission_receipt AFTER DELETE ON permissions
BEGIN DELETE FROM consent_receipts WHERE grant_hash=OLD.code_hash; END;
"""


def hashed(value):
    return hashlib.sha256(value.encode()).hexdigest()


def permitted(db, subject, scope):
    return db.execute("SELECT 1 FROM permissions WHERE subject=? AND scope=? AND notice_version IN (1,?)",
                      (subject, scope, VERSION)).fetchone() is not None


def issue(db, parent_id, scope, now):
    db.execute("DELETE FROM approval_codes WHERE expires<=? OR (parent_id=? AND scope=?)", (now, parent_id, scope))
    while True:
        code = "".join(secrets.choice(ALPHABET) for _ in range(10))
        if not db.execute("SELECT 1 FROM approval_codes WHERE hash=?", (hashed(code),)).fetchone():
            break
    db.execute("INSERT INTO approval_codes VALUES(?,?,?,?)", (hashed(code), parent_id, scope, now + TTL))
    return code


def redeem(db, subject, scope, code, now):
    """Called inside a write transaction. A retry by the same device survives a lost response."""
    if not isinstance(code, str) or len(code) > 24:
        return None
    fingerprint = hashed(re.sub(r"[\s-]", "", code).upper())
    current = db.execute("SELECT * FROM permissions WHERE subject=? AND scope=?", (subject, scope)).fetchone()
    if current is not None:
        return current if current["code_hash"] == fingerprint and current["notice_version"] in (1, VERSION) else None
    grant = db.execute("SELECT parent_id,expires FROM approval_codes WHERE hash=? AND scope=? AND expires>?",
                       (fingerprint, scope, now)).fetchone()
    if grant is None:
        return None
    ref = secrets.token_hex(8)
    receipt = db.execute("SELECT notice_version FROM consent_receipts WHERE grant_hash=?", (fingerprint,)).fetchone()
    db.execute("INSERT INTO permissions VALUES(?,?,?,?,?,?,?)",
               (ref, subject, scope, grant["parent_id"], receipt[0] if receipt else 1, grant["expires"] - TTL, fingerprint))
    db.execute("DELETE FROM approval_codes WHERE hash=?", (fingerprint,))
    return db.execute("SELECT * FROM permissions WHERE id=?", (ref,)).fetchone()


def erase_racer(db, subject):
    if db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='players'").fetchone():
        player = db.execute("SELECT id FROM players WHERE credential=?", (subject,)).fetchone()
        if player:
            pid = player[0]
            rooms = db.execute("""SELECT id FROM rooms WHERE owner=? OR invited=? OR winner=?
                UNION SELECT room FROM members WHERE player=?""", (pid, pid, pid, pid)).fetchall()
            ids = [(r[0],) for r in rooms]
            db.executemany("DELETE FROM members WHERE room=?", ids)
            db.executemany("DELETE FROM rooms WHERE id=?", ids)
            # Other racers retain their own earned results, independently of the deleted rooms.
            db.execute("DELETE FROM results WHERE player=?", (pid,))
            db.execute("DELETE FROM friends WHERE sender=? OR recipient=?", (pid, pid))
            db.execute("DELETE FROM players WHERE id=?", (pid,))
    db.execute("DELETE FROM permissions WHERE scope='race' AND subject=?", (subject,))


def withdraw(db, permission):
    subject = permission["subject"]
    if permission["scope"] == "race":
        erase_racer(db, subject)
    else:
        db.execute("DELETE FROM children WHERE token_hash=?", (subject,))
        db.execute("DELETE FROM permissions WHERE id=?", (permission["id"],))


def erase_parent(db, parent_id):
    for permission in db.execute("SELECT * FROM permissions WHERE parent_id=?", (parent_id,)).fetchall():
        withdraw(db, permission)
    db.execute("DELETE FROM parents WHERE id=?", (parent_id,))
