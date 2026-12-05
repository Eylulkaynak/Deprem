"""Exercise a KWS Test deployment with three permissions granted by the test guardian."""
import argparse
from contextlib import closing, ExitStack
from getpass import getpass
from http.client import HTTPConnection, HTTPSConnection
import json
import secrets
import time
from urllib.parse import urlsplit


class PilotClient:
    def __init__(self, origin, tls=None):
        address = urlsplit(origin)
        local = address.scheme == "http" and address.hostname in {"localhost", "127.0.0.1", "::1"}
        if (not address.hostname or address.username is not None or address.password is not None
                or address.path not in ("", "/") or address.query or address.fragment
                or (address.scheme != "https" and not local)):
            raise ValueError("Bir HTTPS sunucu adresi girin.")
        self.address, self.tls = address, tls

    def request(self, method, path, token="", body=None):
        options = {"timeout": 20}
        connection = HTTPConnection
        if self.address.scheme == "https":
            connection = HTTPSConnection
            options["context"] = self.tls
        headers = {"Accept": "application/json", "Content-Type": "application/json"}
        if token:
            headers["Authorization"] = "Bearer " + token
        with closing(connection(self.address.hostname, self.address.port, **options)) as conn:
            conn.request(method, path, None if body is None else json.dumps(body).encode(), headers)
            with conn.getresponse() as response:
                if response.status != 200:
                    raise RuntimeError(f"{method} {path.split('?')[0]} HTTP {response.status}")
                return json.load(response)


def check(ok, message):
    if not ok:
        raise RuntimeError(message)


def run_pilot(request, get_code, report=print):
    health = request("GET", "/health")
    check(health.get("service") == "deprem-mobile" and health.get("stage") == "test"
          and health.get("adultVerificationConfigured"), "Test sunucusu ve KWS Test ayarları hazır olmalı.")
    child = "d_" + secrets.token_urlsafe(32)
    accounts = []
    with ExitStack() as cleanup:
        progress_code = get_code("progress", 1)
        cleanup.callback(request, "DELETE", "/v1/child", child)
        request("POST", "/v1/child/authorize", child, {"code": progress_code})
        request("PUT", "/v1/child/progress", child, {"progress": {"name": "Deneme", "completed": [],
                "results": [{"id": "child:bag-packing", "score": 40, "stars": 1}]}})
        check(len(request("GET", "/v1/child/guardians", child)["guardians"]) == 1, "Veli bağlantısı kurulamadı.")
        report("Test profili bağlandı. Veli panelinde Deneme ve bir yıldız görünmeli.")
        for number in (1, 2):
            key = secrets.token_hex(32)
            code = get_code("race", number)
            cleanup.callback(request, "DELETE", "/v1/account", key)
            request("POST", "/v1/account/authorize", key, {"code": code})
            player = request("POST", "/v1/session", key)["me"]
            accounts.append((key, player))
        (first, player_a), (second, player_b) = accounts
        request("POST", "/v1/friends/request", first, {"code": player_b["code"]})
        incoming = request("GET", "/v1/state", second)["incoming"]
        check(any(p["id"] == player_a["id"] for p in incoming), "Arkadaş isteği ulaşmadı.")
        request("POST", "/v1/friends/respond", second, {"playerId": player_a["id"], "accept": True})
        room = request("POST", "/v1/rooms", first, {"gameId": "bag-packing", "adult": False,
                       "friendId": player_b["id"], "requestId": secrets.token_hex(16)})["room"]
        invites = request("GET", "/v1/state", second)["invites"]
        invite = next((entry for entry in invites if entry["roomId"] == room["id"]), None)
        check(invite is not None, "Özel yarış daveti ulaşmadı.")
        joined = request("POST", "/v1/rooms/join", second, {"code": invite["code"]})["room"]
        check(joined["round"] == room["round"], "İstemciler farklı yarış turları aldı.")
        route = "/v1/rooms/" + room["id"]
        request("POST", route + "/ready", first)
        countdown = request("POST", route + "/ready", second)["room"]
        check(countdown["state"] == "countdown", "İki oyuncu hazır olamadı.")
        deadline = time.monotonic() + 30
        while request("GET", "/v1/state", first)["room"]["state"] != "playing":
            check(time.monotonic() < deadline, "Yarış başlayamadı.")
            time.sleep(0.5)
        correct = room["round"]["correctItems"]
        wrong = next(item for item in room["round"]["items"] if item not in correct)
        for key, moves in ((first, correct), (second, [wrong, *correct])):
            request("POST", route + "/actions", key,
                    {"events": [{"seq": n, "key": item} for n, item in enumerate(moves, 1)]})
        expected = {player_a["id"]: 1000, player_b["id"]: 925}
        for key, _ in accounts:
            result = request("GET", "/v1/state", key)["room"]
            check(result["state"] == "finished" and result["winnerId"] == player_a["id"],
                  "Yarış sonucu uyuşmadı.")
            scores = {p["id"]: p["score"] for p in result["players"]}
            board = request("GET", "/v1/leaderboard?scope=friends&game=bag-packing", key)["entries"]
            check(scores == expected and {p["id"]: p["score"] for p in board} == expected,
                  "Sonuç ekranı ile arkadaş sıralaması uyuşmadı.")
        report("İki istemci de aynı kazananı ve 1000–925 sonucunu gördü.")
    report("İki test yarış hesabı ve test ilerleme paylaşımı kaldırıldı.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("endpoint", help="KWS Test ortamının HTTPS adresi")
    client = PilotClient(parser.parse_args().endpoint)

    def prompt(scope, number):
        action = "İlerleme paylaşımına izin ver" if scope == "progress" else "Arkadaş yarışlarına izin ver"
        return getpass(f"Veli panelinde {number}. deneme oyuncusu için «{action}» kodunu oluşturup girin: ")

    try:
        run_pilot(client.request, prompt)
    except (OSError, RuntimeError, ValueError) as exc:
        parser.exit(1, f"Test tamamlanamadı. {exc}\n")
