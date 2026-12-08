"""In-memory quiz rooms. No profiles, chat, or saved results."""
from dataclasses import dataclass, field
import hashlib
import json
import math
import re
import secrets
import threading
import time

from Tools.LearningApp.Online.server import CATALOG, CODE_ALPHABET, require


CATEGORIES = {
    "hazirlik": ("Afet hazırlığı", {"Ailece plan yapma", "Eşyaları sabitleme", "Çantada aydınlatma", "İçme suyu", "Buluşma yeri"}),
    "deprem": ("Deprem anı", {"Çök, kapan, tutun", "Korunma yeri", "Baş ve enseyi koruma", "Asansörde korunma", "Sınıfta korunma"}),
    "tahliye": ("Güvenli tahliye", {"İtişmeden çıkma", "Açık alan seçimi", "Hasarlı binadan uzak durma", "Merdivenle tahliye", "Artçı sarsıntı"}),
    "yardim": ("İlk yardım ve haberleşme", {"Yardım çağırma", "Yerini sesle duyurma", "Güvenli yardım", "Kanamada ilk yardım", "112'yi arama", "Kısa mesajla haberleşme"}),
}
QUESTION_COUNT = 6
QUESTION_TIME = 20
REVIEW_TIME = 6
COUNTDOWN_TIME = 5
ROOM_TIME = 30 * 60
IDLE_TIME = 5 * 60
MAX_PLAYERS = 24
MAX_ROOMS = 256


@dataclass
class Player:
    number: int
    ready: bool = False
    score: int = 0
    choice: int = -1
    earned: int = 0


@dataclass
class Room:
    code: str
    category: str
    mode: str
    host: str
    questions: list
    created: float
    touched: float
    players: dict = field(default_factory=dict)
    phase: str = "lobby"
    index: int = -1
    deadline: float = 0
    next_number: int = 1

    def enough_ready(self):
        return len(self.players) >= 2 and self.votes >= self.required

    @property
    def required(self):
        return max(2, len(self.players) // 2 + 1)

    @property
    def votes(self):
        return sum(player.ready for player in self.players.values())


class QuizService:
    def __init__(self, catalog=CATALOG, clock=time.monotonic):
        self.clock = clock
        self.lock = threading.RLock()
        self.random = secrets.SystemRandom()
        self.rooms = {}
        self.admissions = {}
        self.salt = secrets.token_bytes(32)
        data = json.loads(catalog.read_text(encoding="utf-8-sig"))
        level = next(level for level in data["levels"] if level["id"] == "safe-choice" and not level["adult"])
        self.questions = {key: [] for key in CATEGORIES}
        for source in level["questions"]:
            choices = [(choice["label"], choice["correct"]) for choice in source["choices"]]
            if len(choices) < 3 or sum(correct for _, correct in choices) != 1:
                continue
            for key, (_, skills) in CATEGORIES.items():
                if source["skill"] in skills:
                    self.questions[key].append((source.get("situation", ""), source["prompt"], source["text"], choices))
        if any(len(questions) < QUESTION_COUNT for questions in self.questions.values()):
            raise ValueError("A quiz category has too few valid questions.")

    def purge(self, now):
        with self.lock:
            for code, room in list(self.rooms.items()):
                if now >= room.created + ROOM_TIME or now >= room.touched + IDLE_TIME:
                    del self.rooms[code]
            for address, (expires, _) in list(self.admissions.items()):
                if now >= expires:
                    del self.admissions[address]

    def admit(self, address, now):
        address = hashlib.sha256(self.salt + address.encode()).digest()
        expires, count = self.admissions.get(address, (now + 60, 0))
        require(count < 40 and (address in self.admissions or len(self.admissions) < 4096),
                "Çok fazla oda isteği. Biraz sonra tekrar dene.", 429)
        self.admissions[address] = expires, count + 1

    def add_player(self, room, member):
        room.players[member] = Player(room.next_number)
        room.next_number += 1

    def create(self, member, payload, now):
        category, mode = payload.get("category"), payload.get("mode")
        require(isinstance(category, str) and category in CATEGORIES, "Bir kategori seç.")
        require(mode in ("hosted", "auto"), "Bir oda modu seç.")
        for room in self.rooms.values():
            if room.host == member or member in room.players:
                return room
        require(len(self.rooms) < MAX_ROOMS, "Şu anda tüm odalar dolu. Biraz sonra tekrar dene.", 429)
        code = "".join(secrets.choice(CODE_ALPHABET) for _ in range(8))
        while code in self.rooms:
            code = "".join(secrets.choice(CODE_ALPHABET) for _ in range(8))
        questions = []
        for situation, prompt, explanation, original in self.random.sample(self.questions[category], QUESTION_COUNT):
            choices = list(original)
            self.random.shuffle(choices)
            questions.append((situation, prompt, explanation, choices))
        room = Room(code, category, mode, member if mode == "hosted" else "", questions, now, now)
        if mode == "auto":
            self.add_player(room, member)
        self.rooms[code] = room
        return room

    @staticmethod
    def review(room, now):
        for player in room.players.values():
            player.score += player.earned
            player.earned = 0
        room.phase = "review"
        room.deadline = now + REVIEW_TIME if room.mode == "auto" else 0

    def next_question(self, room, now):
        room.index += 1
        if room.index == len(room.questions):
            room.phase, room.deadline = "finished", 0
            return
        room.phase, room.deadline = "question", now + QUESTION_TIME
        for player in room.players.values():
            player.choice = -1

    def update(self, room, now):
        while room.deadline and now >= room.deadline:
            if room.phase == "question":
                self.review(room, room.deadline)
            else:
                self.next_question(room, room.deadline)

    def answer(self, room, member, payload, now):
        require(member in room.players, "Yönetici yarışa cevap göndermez.", 403)
        number, choice = payload.get("question"), payload.get("choice")
        require(type(number) is int and type(choice) is int, "Bir şık seç.")
        player = room.players[member]
        if number == room.index and player.choice == choice and choice >= 0:
            return
        require(room.phase == "question" and number == room.index and player.choice < 0, "Bu soru için cevap süresi kapandı.", 409)
        choices = room.questions[room.index][3]
        require(0 <= choice < len(choices), "Bir şık seç.")
        player.choice = choice
        if choices[choice][1]:
            player.earned = 1000 + math.floor(500 * max(0, room.deadline - now) / QUESTION_TIME)
        if all(player.choice >= 0 for player in room.players.values()):
            self.review(room, now)

    @staticmethod
    def snapshot(room, member, now):
        player = room.players.get(member)
        players = sorted(room.players.values(), key=lambda p: (-p.score, p.number))
        question = None
        if room.phase in ("question", "review"):
            situation, prompt, explanation, choices = room.questions[room.index]
            revealed = room.phase == "review"
            right = next(index for index, (_, correct) in enumerate(choices) if correct)
            question = dict(situation=situation, prompt=prompt, choices=[label for label, _ in choices],
                            correct=right if revealed else -1, explanation=explanation if revealed else "")
        result = dict(code=room.code, mode=room.mode, category=CATEGORIES[room.category][0], phase=room.phase,
                    isHost=member == room.host, selfNumber=player.number if player else 0,
                    selfReady=player.ready if player else False, selfChoice=player.choice if player else -1,
                    votes=room.votes, required=room.required, answered=sum(p.choice >= 0 for p in players),
                    questionIndex=room.index, questionCount=len(room.questions), question=question,
                    deadline=room.deadline,
                    players=[dict(number=p.number, ready=p.ready, score=p.score) for p in players])
        result["revision"] = hashlib.sha256(json.dumps(result, ensure_ascii=False).encode()).hexdigest()[:16]
        result["serverTime"] = now
        return result

    def dispatch(self, method, path, payload=None, credential="", query=None, ip="local"):
        if (method, path) == ("GET", "/v1/quiz/categories"):
            return {"categories": [{"id": key, "title": title} for key, (title, _) in CATEGORIES.items()]}
        require(re.fullmatch(r"[a-f0-9]{64}", credential) is not None, "Geçici oda anahtarı gerekli.", 401)
        member = hashlib.sha256(credential.encode()).hexdigest()
        payload = payload or {}
        with self.lock:
            now = self.clock()
            self.purge(now)
            if (method, path) == ("POST", "/v1/quiz/rooms"):
                self.admit(ip, now)
                return self.snapshot(self.create(member, payload, now), member, now)

            match = re.fullmatch(r"/v1/quiz/rooms/([A-Z2-9]{8})(?:/(join|ready|start|answer|next|leave))?", path)
            require(match is not None, "Bu yarış adresi bulunamadı.", 404)
            code, action = match.groups()
            if method == "POST" and action == "join":
                self.admit(ip, now)
            room = self.rooms.get(code)
            require(room is not None, "Oda bulunamadı veya süresi doldu.", 404)
            self.update(room, now)
            if method == "POST" and action == "join":
                if member not in room.players and member != room.host:
                    require(room.phase == "lobby", "Yarış başladı. Yeni bir oda açabilirsin.", 409)
                    require(len(room.players) < MAX_PLAYERS, "Oda dolu.", 409)
                    self.add_player(room, member)
            else:
                require(member == room.host or member in room.players, "Bu odanın katılımcısı değilsin.", 403)
                if method == "POST" and action == "ready":
                    require(room.phase == "lobby" and member in room.players, "Hazır oyu şu anda kapalı.", 409)
                    require(type(payload.get("ready")) is bool, "Hazır durumunu seç.")
                    room.players[member].ready = payload["ready"]
                    if room.mode == "auto" and room.enough_ready():
                        room.phase, room.deadline = "countdown", now + COUNTDOWN_TIME
                elif method == "POST" and action in ("start", "next"):
                    require(member == room.host, "Bu düğmeyi yalnızca oda yöneticisi kullanabilir.", 403)
                    if action == "start":
                        require(room.phase == "lobby" and room.enough_ready(), "Yeterli hazır oyu bekleniyor.", 409)
                        room.phase, room.deadline = "countdown", now + COUNTDOWN_TIME
                    else:
                        require(room.phase == "review" and type(payload.get("question")) is int
                                and payload["question"] == room.index, "Önce bu soruyu tamamla.", 409)
                        self.next_question(room, now)
                elif method == "POST" and action == "answer":
                    self.answer(room, member, payload, now)
                elif method == "POST" and action == "leave":
                    if member == room.host:
                        del self.rooms[code]
                    else:
                        del room.players[member]
                        if not room.players and not room.host:
                            del self.rooms[code]
                        elif room.phase == "countdown" and not room.enough_ready():
                            room.phase, room.deadline = "lobby", 0
                        elif room.phase == "question" and room.players and all(p.choice >= 0 for p in room.players.values()):
                            self.review(room, now)
                    return {"ok": True}
                else:
                    require(method == "GET" and not action, "Bu yarış adresi bulunamadı.", 404)
            if room.phase != "finished":
                room.touched = now
            return self.snapshot(room, member, now)
