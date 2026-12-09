using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Deprem.Learning
{
    public sealed partial class LearningAppController
    {
        private LearningOnlineClient online;
        private string onlineScreen, onlineStartedRoom;
        private bool miniOnline, boardRequested;
        private string boardPeriod = "all", boardGame = "";
        private VisualElement onlineContent, onlineHud;
        private Label onlineStatus, onlineCountdown, onlineScoreLabel, onlineRivalLabel, onlineClockLabel;
        private Button onlineConnectButton, onlineJoinButton;

        private void InitializeOnline()
        {
            online = GetComponent<LearningOnlineClient>() ?? gameObject.AddComponent<LearningOnlineClient>();
            EnsureOnlineProfile();
            online.Changed += OnOnlineChanged;
        }
        private void EnsureOnlineProfile() => online.Initialize(Profile.id, Profile.name,
            Path.Combine(Path.GetDirectoryName(store.SavePath), "learning-online-v1.json"));
        private void ShutdownOnline()
        {
            if (online == null) return;
            online.Changed -= OnOnlineChanged; online.Disconnect();
        }
        private void AddOnlineGameEntry()
        {
            var card = Box(body, "card online-entry");
            var title = Box(card, "row"); LineIcon(title, "family"); Text(title, "Birlikte oyna", "section-title grow");
            Text(card, Profile.adult ? "Arkadaşını ekle, aynı oyunda yarış, sıralamada yerini gör." : "Arkadaşınla aynı oyunu oyna. Kim daha hızlı?", "small");
            Button(card, "Arkadaşınla yarış", () => ShowOnlineScreen("play"), "", "OpenOnlinePlay");
        }

        private void AddLocalFriends()
        {
            var view = Resources.Load<VisualTreeAsset>("LearningApp/FriendsLanding").Instantiate();
            body.Add(view);
            view.Q<Image>("FriendsArt").image = Resources.Load<Texture2D>("LearningApp/Profile/ChildPortrait");
            if (Profile.adult)
            {
                view.Q<Label>("FriendsHeroTitle").text = "Arkadaşlarınla öğren";
                view.Q<Label>("FriendsHeroText").text = "Aynı cihazda oyunun puan hedeflerine karşı oynayın.";
            }
            view.Q<Label>("PracticeCode").text = "Kodun  AF-" + (PracticeHash(Profile.id) % 10000).ToString("0000");
            view.Q<Button>("LocalChallenges").clicked += () => { PlayCue(clickTone); ShowPracticeFriends(); };
            view.Q<Label>("FriendsEmpty").style.display = Profile.practiceFriends.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var friend in Profile.practiceFriends)
            {
                var row = Button(view.Q("PracticeList"), "", () => {
                    ShowPracticeFriends();
                    body.schedule.Execute(() => { var entry = body.Q("Practice_" + friend.id); if (entry != null) body.ScrollTo(entry); });
                }, "friend-list-row", "PracticeFriend_" + friend.id);
                row.tooltip = friend.name;
                FriendAvatar(row, friend.id, friend.name);
                var copy = Box(row, "grow friend-copy");
                Text(copy, friend.name, "friend-name");
                var match = Profile.challenges.FirstOrDefault(c => c.friendId == friend.id);
                if (match != null) Text(copy, match.finished ? match.score + " puan" : "Hedef " + match.target + " puan", "friend-detail");
                Icon(Box(row, "adventure-go"), "play-fill");
            }
        }
        // A coloured initial stands in for a photo, so children find a friend by colour and letter.
        private Label FriendAvatar(VisualElement parent, string seed, string name)
        {
            string initial = string.IsNullOrEmpty(name) ? "?" : System.Globalization.StringInfo.GetNextTextElement(name).ToUpperInvariant();
            var avatar = Text(parent, initial, "friend-avatar avatar-tone-" + PracticeHash(seed ?? name ?? "") % 4);
            avatar.pickingMode = PickingMode.Ignore;
            return avatar;
        }

        private void ShowOnlineScreen(string screen)
        {
            EnsureOnlineProfile();
            if (online.Room != null && !online.Room.Terminal && online.Self?.status == "joined") screen = "room";
            tab = "family";
            ResetPage(screen == "board" ? "Sıralamam" : screen == "room" ? "Arkadaş yarışı" : screen == "play" ? "Birlikte oyna" : "Arkadaşlar",
                screen == "friends" ? "Bir kod paylaş, birlikte öğren." : "Aynı oyun, aynı başlangıç, tatlı bir rekabet.", screen != "room",
                screen == "room" ? null : () => ShowOnlineScreen(screen));
            onlineScreen = screen; boardRequested = false;
            if (screen != "room") SetScreenLook("friends-screen");
            onlineCountdown = null; onlineJoinButton = null;
            backAction = screen == "room" ? (Action)ConfirmOnlineExit : () => ShowTab("games");
            if (screen == "room") header.Q<Button>("ModeSwitch").SetEnabled(false);
            else
            {
                var tabs = Box(body, "page-switch");
                void Tab(string key, string label, string icon)
                {
                    var button = Button(tabs, label, () => ShowOnlineScreen(key), "secondary", "OnlineTab_" + key);
                    button.EnableInClassList("selected", key == screen);
                    Icon(button, icon, "tab-icon");
                }
                Tab("friends", "Arkadaşlar", "family"); Tab("play", "Yarış", "play"); Tab("board", "Sıralamam", "cup");
            }
            onlineStatus = Text(body, "", "online-status"); onlineStatus.name = "OnlineStatus";
            if (!online.MayConnect)
            {
                if (screen == "friends") AddLocalFriends();
                if (online.DeletionPending)
                    Text(body, "Yarış hesabının silinmesi sunucudan onay bekliyor.", "paragraph");
                else if (screen != "friends")
                {
                    var setup = Box(body, "friends-list");
                    Text(setup, "Veli izni", "friends-heading");
                    Text(setup, "Özel bir odada yarışmak için velinden yarış izin kodunu al. Arkadaşın yalnızca o yarıştaki puanını ve durumunu görür.", "small");
                    var consent = new TextField("İzin kodu") { name = "RaceApprovalCode", maxLength = 16 }; setup.Add(consent);
                    Button(setup, "İzni kullan", () => online.AuthorizeRace(consent.value, () => {
                        if (consent.panel != null) ShowOnlineScreen(screen);
                    }), "green", "AuthorizeRace");
                }
                AddOnlineOptions(screen);
                RefreshOnlineUI();
                return;
            }
            onlineConnectButton = Button(body, "Bağlan / yeniden dene", online.Connect, "green", "OnlineConnect");
            if (screen == "friends") AddLocalFriends();
            else if (screen == "play")
            {
                var join = Box(body, "card"); Text(join, "Bir yarışa katıl", "section-title");
                var code = new TextField("Oda kodu") { maxLength = 12, name = "RoomCode" }; join.Add(code);
                onlineJoinButton = Button(join, "Odaya katıl", () => online.Join(code.value), "green", "JoinOnlineRoom");
            }
            else if (screen == "board") BuildBoardFilters();
            onlineContent = Box(body); onlineContent.name = "OnlineContent";
            if (screen != "room") AddOnlineOptions(screen);
            RefreshOnlineUI();
            if (!online.Connected && !online.Busy) online.Connect();
            if (screen == "board" && online.Connected) RequestOnlineBoard();
        }
        private void AddOnlineOptions(string screen)
        {
            if (screen != "friends")
                Button(body, "Bu cihazdaki arkadaşlar", ShowPracticeFriends, "secondary", "LocalChallenges");
            if (!Profile.adult) Text(body, "BÜYÜKLER İÇİN", "grown-ups-caption");
            var family = Disclosure(body, "Aile ve profiller", "FriendFamilyOptions");
            FamilyEntryButtons(family);
            Button(family, "Bu cihazdaki profiller", GrownUp(ShowFamily), "secondary", "LocalFamilyProfiles");
            if (online.HasSavedAccount || Application.isEditor || Debug.isDebugBuild)
            {
                var settings = Disclosure(body, "Bağlantı ayarları", "FriendConnectionOptions");
                if (Application.isEditor || Debug.isDebugBuild)
                    Button(settings, "Sunucu adresi", ShowOnlineConnection, "secondary compact", "OnlineConnectionSettings");
                AddRaceAccountControls(settings);
            }
        }
        private void AddRaceAccountControls(VisualElement parent)
        {
            if (!online.HasSavedAccount) return;
            bool settings = parent.ClassListContains("settings-page");
            var group = settings ? SettingsGroup(parent, "ÇEVRİMİÇİ YARIŞ") : parent;
            var status = Text(parent, online.DeletionPending ? "Silme isteği bekliyor. İnternet bağlantısıyla yeniden gönderebilirsin." : "", settings ? "settings-note" : "small");
            status.name = "RaceDeletionStatus";
            void Erase()
            {
                status.text = "Silme isteği gönderiliyor…";
                online.DeleteAccount(() => {
                    if (status.panel == null) return;
                    if (onlineScreen == null) OpenSettings(); else ShowOnlineScreen("friends");
                    Notice("Yarış hesabın silindi", "Yarış odaların, sonuçların ve sıralama kaydın silindi. Derslerin ve yıldızların bu cihazda duruyor.");
                });
            }
            string title = online.DeletionPending ? "Silme isteğini yeniden gönder" : "Yarış hesabımı sil";
            void Ask() => Confirm("Yarış hesabın silinsin mi?", "Bu profilin yarış odaları, sonuçları ve sıralama kaydı kalıcı olarak silinir. Derslerine çevrimdışı devam edebilirsin.",
                "Yarış hesabımı sil", Erase);
            if (settings) SettingsLink(group, "trash", title, "Yarış odaların ve sıralama kaydın silinir", Ask, "DeleteRaceAccount").AddToClassList("settings-danger");
            else Button(parent, title, Ask, "secondary", "DeleteRaceAccount");
        }
        private void ShowPracticeFriends()
        {
            ResetPage(Profile.adult ? "Cihaz içi meydan okumalar" : "Arkadaşınla oyna", "Oyunun belirlediği puan hedefine karşı tek başına oyna.");
            backAction = () => ShowTab("family");
            // Adding a friend is one row: a plus avatar, the name box and a big add button.
            var add = Box(body, "practice-add");
            Text(add, "Arkadaşının adı", "practice-add-title");
            var line = Box(add, "practice-add-line");
            Icon(Box(line, "friend-avatar avatar-new"), "plus");
            var name = new TextField { name = "PracticeName", maxLength = 18 }; line.Add(name);
            name.AddToClassList("practice-name");
            name.textEdition.placeholder = "Ad veya kod yaz";
            Text(add, "Senin kodun  AF-" + (PracticeHash(Profile.id) % 10000).ToString("0000"), "friends-code");
            var addButton = Button(line, "", () => {
                var value = (name.value ?? "").Trim();
                if (value.Length == 0) return;
                var comparer = StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true);
                if (!Profile.practiceFriends.Any(f => comparer.Equals(f.name, value)))
                    Profile.practiceFriends.Add(new PracticeFriend { id = Guid.NewGuid().ToString("N"), name = value });
                Save(); ShowPracticeFriends();
            }, "practice-add-button", "AddPracticeFriend");
            addButton.tooltip = "Listeye ekle"; Icon(addButton, "check");
            var levels = catalog.Levels(Profile.adult);
            int index = Array.FindIndex(levels, l => !Profile.results.Exists(r => r.id == l.SaveId));
            if (index < 0) index = 0;
            foreach (var friend in Profile.practiceFriends)
            {
                var active = Profile.challenges.Find(c => !c.finished && c.friendId == friend.id &&
                    levels.Any(l => l.SaveId == c.levelId));
                var level = active == null ? levels[index] : Array.Find(levels, l => l.SaveId == active.levelId);
                int target = active?.target ?? PracticeTarget(friend, level.adult, index);
                // Each friend card shows who, which game (as its picture) and the score to beat; the orange button plays.
                var card = Box(body, "practice-card"); card.name = "Practice_" + friend.id;
                var top = Box(card, "practice-top");
                FriendAvatar(top, friend.id, friend.name);
                Text(top, friend.name, "friend-name grow");
                var remove = Button(top, "", () => Confirm("Listeden çıkarılsın mı?", friend.name + " ile cihaz içi hedef geçmişi silinecek.", "Çıkar", () => {
                    Profile.practiceFriends.Remove(friend); Profile.challenges.RemoveAll(c => c.friendId == friend.id); Save(); ShowPracticeFriends();
                }), "practice-remove", "RemovePractice_" + friend.id);
                remove.tooltip = "Listeden çıkar"; Icon(remove, "trash");
                var game = Box(card, "practice-game");
                Art(Box(game, "practice-art"), level.previewTextureKey, "practice-art-image");
                var copy = Box(game, "grow practice-copy");
                Text(copy, level.title, "practice-level");
                var goalRow = Box(copy, "practice-goal");
                Icon(goalRow, "star-fill", "practice-goal-star"); Text(goalRow, target + " puan", "practice-target");
                var play = Button(game, "", () => {
                    if (active == null)
                    {
                        active = new PracticeChallenge { friendId = friend.id, levelId = level.SaveId, target = target };
                        Profile.challenges.Insert(0, active);
                        if (Profile.challenges.Count > 24)
                        {
                            int oldest = Profile.challenges.FindLastIndex(c => c.finished);
                            if (oldest >= 0) Profile.challenges.RemoveAt(oldest);
                        }
                        if (!Save()) return;
                    }
                    StartMiniGame(level);
                    if (miniActive && !miniOnline) ShowPracticeTarget(active);
                }, "practice-play", "PlayPractice_" + friend.id);
                play.tooltip = active == null ? "Meydan oku" : "Meydan okumaya devam et";
                Icon(play, "play-fill");
            }
            var finished = Profile.challenges.Where(c => c.finished).Take(3).ToArray();
            if (finished.Length > 0) Text(body, "Son oyunlar", "practice-history-title");
            foreach (var match in finished)
            {
                var friend = Profile.practiceFriends.Find(f => f.id == match.friendId);
                bool beaten = match.score >= match.target;
                var row = Box(body, "practice-result"); row.EnableInClassList("beaten", beaten);
                FriendAvatar(row, friend?.id ?? match.friendId, friend?.name ?? "");
                var copy = Box(row, "grow practice-copy");
                Text(copy, (friend?.name ?? "") + (beaten ? " · Hedef geçildi" : " · Hedefe ulaşılamadı"), "practice-level");
                Text(copy, match.score + " / " + match.target + " puan · " + match.seconds + " saniye", "friend-detail");
                Icon(Box(row, "practice-result-mark"), beaten ? "check" : "reset");
            }
        }
        private static int PracticeTarget(PracticeFriend friend, bool adult, int index)
        {
            uint hash = PracticeHash(friend.id + ":" + friend.name + ":" + (adult ? "adult" : "child") + ":" + index);
            return 540 + index * 85 + (int)(hash % 280 + hash % 9 * 18);
        }
        private static uint PracticeHash(string value)
        {
            uint hash = 2166136261;
            foreach (char ch in value) hash = unchecked((hash ^ ch) * 16777619);
            return hash;
        }
        private void ShowOnlineConnection()
        {
            var panel = Modal("Çevrimiçi bağlantı", "İki oyuncu aynı sunucuya bağlanmalı.");
            var address = new TextField("Sunucu adresi") { value = online.Endpoint, maxLength = 200, name = "OnlineServerAddress" }; panel.Add(address);
            Text(panel, "Sunucu adresini kaydettiğinde bu profilin arkadaş hesabına bağlanılır.", "small");
            Button(panel, "Kaydet ve bağlan", () => {
                if (!online.SetEndpoint(address.value)) { Text(panel, online.LastError, "small"); return; }
                string screen = onlineScreen ?? "friends"; CloseModal(); ShowOnlineScreen(screen);
            }, "green", "SaveOnlineConnection");
            Button(panel, "Geri", CloseModal, "secondary");
        }
        private void OnOnlineChanged()
        {
            var deletionStatus = root?.Q<Label>("RaceDeletionStatus");
            if (deletionStatus != null && online.DeletionPending && !string.IsNullOrEmpty(online.LastError))
                deletionStatus.text = online.LastError + " Silme isteği cihazında saklanıyor.";
            if (onlineScreen != null && !online.MayConnect && onlineContent != null)
            { miniOnline = false; ShowOnlineScreen("friends"); return; }
            var room = online.Room; var self = online.Self;
            if (room != null && self?.status == "finished" && online.RecordedRoom != room.id)
            {
                int stars = self.mistakes == 0 ? 3 : self.mistakes <= 2 ? 2 : 1;
                if (!Profile.creditedRaces.Contains(room.id))
                {
                    Profile.CompleteGame(room.round.SaveId, stars, self.score, DateTime.Now);
                    Profile.creditedRaces.Add(room.id);
                    SyncBadges();
                }
                if (Save()) online.RecordLocalResult(room.id);
            }
            if (room != null && !room.Terminal && onlineScreen != null && onlineScreen != "room")
            { ShowOnlineScreen("room"); return; }
            if (miniOnline && (room == null || room.Terminal || self?.status == "left"))
            {
                miniOnline = false; ShowOnlineScreen(room == null ? "play" : "room"); return;
            }
            if (onlineScreen != null) RefreshOnlineUI();
            if (onlineScreen == "board" && online.Connected && !boardRequested) RequestOnlineBoard();
            UpdateOnlineRace();
        }
        private void RefreshOnlineUI()
        {
            if (onlineStatus == null) return;
            if (onlineContent == null)
            {
                onlineStatus.text = online.LastError ?? (online.Busy ? "Sunucu yanıtı bekleniyor…" : "");
                onlineStatus.style.display = string.IsNullOrEmpty(onlineStatus.text) ? DisplayStyle.None : DisplayStyle.Flex;
                return;
            }
            onlineStatus.style.display = online.Connected && string.IsNullOrEmpty(online.LastError) ? DisplayStyle.None : DisplayStyle.Flex;
            onlineStatus.text = online.LastError ?? (online.Connected ? "Bağlı · " + online.State.me.name : online.Busy ? "Sunucuya bağlanılıyor…" : "Çevrimiçi oynamak için bağlan.");
            onlineStatus.EnableInClassList("offline", !online.Connected || online.LastError != null);
            onlineConnectButton.style.display = !online.Connected || online.LastError != null ? DisplayStyle.Flex : DisplayStyle.None;
            onlineConnectButton.SetEnabled(!online.Busy);
            onlineJoinButton?.SetEnabled(online.Connected && !online.Busy);
            onlineContent.Clear();
            if (!online.Connected)
            {
                Text(onlineContent, "Yarış bilgilerin bağlantı kurulduğunda burada görünür.", "subtitle"); return;
            }
            switch (onlineScreen)
            {
                case "friends": Button(onlineContent, "Özel odada yarış", () => ShowOnlineScreen("play"), "green", "OpenPrivateRace"); break;
                case "play": RenderOnlineGames(); break;
                case "board": RenderOnlineBoard(); break;
                case "room": RenderOnlineRoom(); break;
            }
        }
        private void RenderOnlineGames()
        {
            Text(onlineContent, "Bir oyun seç, oda aç", "section-title");
            Text(onlineContent, "Oda kodunu paylaş. İkiniz de hazır olduğunuzda 5 saniyelik geri sayımla yarış başlar.", "subtitle");
            foreach (var definition in catalog.Levels(Profile.adult))
            {
                var level = definition; var card = Box(onlineContent, "online-person");
                var row = Box(card, "row"); Art(row, level.previewTextureKey); Text(row, level.title, "path-name grow");
                Button(card, "Yarış odası aç", () => online.CreateRoom(level), "green", "CreateOnlineRoom_" + level.id);
            }
        }
        private void RenderOnlineRoom()
        {
            var room = online.Room;
            if (room == null)
            {
                Text(onlineContent, "Aktif bir yarış odan yok.", "subtitle");
                Button(onlineContent, "Yeni yarış", () => ShowOnlineScreen("play"), "green"); return;
            }
            var card = Box(onlineContent, "card"); card.name = "OnlineRoomCard";
            Art(card, room.round.previewTextureKey, "large-art"); Text(card, room.round.title, "section-title");
            Text(card, room.adult ? "Yetişkin yarışı" : "Çocuk yarışı", "small");
            if (room.state == "waiting")
            {
                Text(card, "Oda kodu", "small"); Text(card, DisplayOnlineCode(room.code), "online-code").name = "MyRoomCode";
                Button(card, "Oda kodunu kopyala", () => GUIUtility.systemCopyBuffer = room.code, "secondary compact", "CopyRoomCode");
            }
            foreach (var player in room.players)
            {
                var person = Box(card, "online-member"); Text(person, player.name, "path-name");
                Text(person, room.state == "waiting" ? player.ready ? "Hazır" : "Hazırlanıyor" : player.status == "left" ? "Yarıştan ayrıldı" : player.score + " puan · " + player.done + " / " + room.goal, "small");
            }
            if (room.state == "waiting")
            {
                if (room.players.Length < 2) Text(card, "Arkadaşının katılması bekleniyor…", "subtitle");
                Button(card, online.Self.ready ? "Hazırsın · Arkadaşın bekleniyor" : "Hazırım", online.Ready, "green", "OnlineReady").SetEnabled(!online.Self.ready && !online.Busy);
            }
            else if (room.state == "countdown")
            {
                Text(card, "İkiniz de hazırsınız. Başlıyoruz!", "subtitle"); onlineCountdown = Text(card, "5", "online-countdown"); onlineCountdown.name = "OnlineCountdown";
            }
            else if (room.state == "playing")
            {
                Text(card, online.Self.status == "finished" ? "Tamamladın! Arkadaşının sonucu bekleniyor…" : online.HasPendingActions ? "Yanıtların sunucuya gönderiliyor…" : online.Self.status == "left" ? "Yarıştan ayrıldın." : "Yarış sürüyor…", "subtitle");
                onlineCountdown = Text(card, "", "small");
            }
            else if (room.state == "finished")
            {
                string title = string.IsNullOrEmpty(room.winnerId) ? room.players.All(p => p.status == "left") ? "Yarış tamamlanamadı" : "Berabere!" : room.winnerId == online.State.me.id ? "Yarışı kazandın!" : room.Player(room.winnerId).name + " kazandı";
                Text(card, title, "title").name = "OnlineRaceResult";
                Text(card, "Önce puan, eşit puanda bitirme süresi belirleyici. Tamamlanan oyunların puanı sıralamana eklenir.", "small");
                foreach (var player in room.players.Where(p => p.status == "finished"))
                    Text(card, player.name + " · " + player.score + " puan" + (player.id == online.State.me.id ? " · " + player.elapsed.ToString("0.0") + " saniye" : ""), "paragraph");
            }
            else Text(card, room.state == "expired" ? "Odanın süresi doldu. Yeni bir oda açabilirsin." : "Yarış iptal edildi.", "subtitle");
            if (room.Terminal)
            {
                Button(card, "Yeni yarış", () => online.Acknowledge(() => { miniOnline = false; ShowOnlineScreen("play"); }), "green", "FinishOnlineRace");
                Button(card, "Sıralamayı gör", () => online.Acknowledge(() => { miniOnline = false; ShowOnlineScreen("board"); }), "secondary", "RaceLeaderboard");
            }
            else Button(card, "Odadan ayrıl", ConfirmOnlineExit, "secondary", "LeaveOnlineRoom");
        }
        private void ConfirmOnlineExit()
        {
            if (online.Room == null) { miniOnline = false; ShowOnlineScreen("play"); return; }
            if (online.Room.Terminal) { online.Acknowledge(() => { miniOnline = false; ShowOnlineScreen("play"); }); return; }
            Confirm("Yarıştan ayrılmak istiyor musun?", online.Room.state == "waiting" || online.Room.state == "countdown" ? "Bu yarış odası kapanacak." : "Yarış sürüyor. Ayrılırsan bu tur tamamlanmamış sayılacak.", "Yarıştan ayrıl", () => {
                CloseModal(); online.Leave(() => { miniOnline = false; onlineStartedRoom = null; ShowOnlineScreen("play"); });
            });
        }
        private void BuildBoardFilters()
        {
            var filters = Box(body, "online-filter");
            var period = new DropdownField("Dönem", new List<string> { "Tüm zamanlar", "Son 7 gün" }, boardPeriod == "week" ? 1 : 0) { name = "LeaderboardPeriod" }; filters.Add(period);
            period.RegisterValueChangedCallback(e => { boardPeriod = e.newValue == "Son 7 gün" ? "week" : "all"; RequestOnlineBoard(); });
            var levels = catalog.Levels(Profile.adult); var names = new List<string> { "Tüm oyunlar" }; names.AddRange(levels.Select(l => l.title));
            int index = Array.FindIndex(levels, l => l.id == boardGame)+1;
            var game = new DropdownField("Oyun", names, Math.Max(0,index)) { name = "LeaderboardGame" }; filters.Add(game);
            game.RegisterValueChangedCallback(e => { int selected = names.IndexOf(e.newValue); boardGame = selected <= 0 ? "" : levels[selected-1].id; RequestOnlineBoard(); });
            Text(filters, (Profile.adult ? "Yetişkin" : "Çocuk") + " oyunları · Her oyundaki en iyi yarış puanın toplanır.", "small");
            Button(filters, "Sıralamayı yenile", RequestOnlineBoard, "secondary compact", "RefreshOnlineLeaderboard");
        }
        private void RequestOnlineBoard()
        {
            if (!online.Connected) return;
            boardRequested = true; online.LoadLeaderboard(Profile.adult, "global", boardPeriod, boardGame);
        }
        private void RenderOnlineBoard()
        {
            var board = online.Board;
            if (board == null) { Text(onlineContent, "Sıralama yükleniyor…", "subtitle"); return; }
            if (board.entries.Length == 0) Text(onlineContent, "Bu sıralamada henüz sonuç yok. Bir arkadaş yarışı tamamlayarak ilk adımı at.", "subtitle");
            void Entry(OnlinePlayer p)
            {
                var row = Box(onlineContent, "online-person row" + (p.id == online.State.me.id ? " current-player" : ""));
                Text(row, p.rank.ToString(), "online-rank");
                var copy = Box(row, "grow"); Text(copy, p.name, "path-name");
                Text(copy, p.wins + " galibiyet · " + p.played + " yarış", "small"); Text(row, p.score + " puan", "path-name");
            }
            foreach (var p in board.entries) Entry(p);
            if (board.self != null && !board.entries.Any(p => p.id == board.self.id)) { Text(onlineContent, "Senin sıran", "section-title"); Entry(board.self); }
            if (board.self == null) Text(onlineContent, "Sıralamaya girmek için bir çevrimiçi oyunu tamamla.", "small");
        }
        private static string DisplayOnlineCode(string code) => code != null && code.Length == 8 ? code.Substring(0,4) + "-" + code.Substring(4) : code;
        private string OnlineGameTitle(string id, bool adult) => catalog.levels.FirstOrDefault(l => l.id == id && l.adult == adult)?.title ?? "Arkadaş yarışı";
        private void ShowPracticeTarget(PracticeChallenge challenge)
        {
            currentPractice = challenge;
            var friend = Profile.practiceFriends.Find(f => f.id == challenge.friendId);
            Text(miniStage.Q("BagRaceHud") ?? miniStage, (friend == null ? "" : friend.name + " · ") + "Hedef " + challenge.target, "small");
        }

        private void BeginOnlineRound(OnlineRoom room)
        {
            onlineStartedRoom = room.id;
            BeginMiniGame(room.round, room.round, room.seed, online.Self);
            miniOnline = true; backAction = ConfirmOnlineExit;
            onlineHud = new VisualElement(); onlineHud.AddToClassList("online-hud"); onlineHud.name = "OnlineRaceHud";
            (miniStage.Q("BagRaceHud") ?? (VisualElement)body).Insert(0, onlineHud);
            onlineScoreLabel = Text(onlineHud, "", "online-score");
            onlineRivalLabel = Text(onlineHud, "", "small");
            onlineClockLabel = Text(onlineHud, "", "online-timer");
        }
        private void UpdateOnlineRace()
        {
            if (online == null || !online.Connected || online.Room == null) return;
            var room = online.Room;
            if ((room.state == "countdown" || room.state == "playing") && online.ServerTime >= room.startsAt &&
                online.Self?.status == "joined" && onlineStartedRoom != room.id) BeginOnlineRound(room);
            if (onlineCountdown != null && onlineScreen == "room")
                onlineCountdown.text = room.state == "countdown" ? Math.Max(0,Math.Ceiling(room.startsAt-online.ServerTime)).ToString("0") : "Kalan süre · " + Math.Max(0,Math.Ceiling(room.deadline-online.ServerTime)) + " sn";
            if (onlineHud == null || !miniOnline) return;
            var rival = room.players.FirstOrDefault(p => p.id != online.State.me.id);
            int score = miniDone >= miniGoal ? Math.Max(100,1000-miniMistakes*75) : Math.Max(0,Mathf.RoundToInt(1000f*miniDone/miniGoal)-miniMistakes*75);
            onlineScoreLabel.text = "Sen · " + score + " puan · " + miniDone + " / " + miniGoal;
            onlineRivalLabel.text = rival == null ? "Rakip bekleniyor" : rival.name + " · " + rival.score + " puan · " + rival.done + " / " + room.goal + (rival.status == "finished" ? " · Bitirdi" : rival.status == "left" ? " · Ayrıldı" : "");
            onlineClockLabel.text = online.LastError ?? "Kalan süre · " + Math.Max(0,Math.Ceiling(room.deadline-online.ServerTime)) + " sn";
        }
        private void OnlineMove(string key, string target = "", int index = 0)
        {
            if (miniOnline) online.QueueAction(key, target, index);
        }
        private void CompleteOnlineRound()
        {
            online.FlushActions(); ShowOnlineScreen("room");
        }
    }
}
