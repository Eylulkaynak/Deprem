using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Deprem.Learning
{
    public sealed partial class LearningAppController
    {
        private LearningLevel miniLevel;
        private LearningLevel miniQuizSource;
        private VisualElement miniStage, miniFeedback;
        private Label miniStatus, miniCounter;
        private int miniMistakes, miniDone, miniGoal, miniRound;
        private bool miniActive, memoryWatching;
        private readonly HashSet<string> miniAccepted = new HashSet<string>();
        private string selectedItem;
        private System.Random miniRandom;
        private double miniSeconds, miniClockSample;
        private Label miniClock;
        private int lastClockSecond;
        private int bagErrors;
        private double nextBagHint;
        private PracticeChallenge currentPractice;
        private bool catchStarted;

        public void StartMiniGame(LearningLevel level)
        {
            if (online?.Room != null && !online.Room.Terminal && online.Self?.status == "joined")
            { ShowOnlineScreen("room"); return; }
            var levels = catalog.Levels(Profile.adult);
            int index = Array.FindIndex(levels, l => l.SaveId == level.SaveId);
            if (index < 0 || index >= Profile.UnlockedGames(levels)) return;
            BeginMiniGame(level);
            if (level.type is "bag" or "sort")
            {
                var intro = Modal("", "");
                intro.Clear(); intro.name = "RoundIntro"; intro.AddToClassList("kit-intro-sheet");
                safeArea.AddToClassList("intro-open");
                bool sorting = level.type == "sort";
                Resources.Load<VisualTreeAsset>(sorting ? "LearningApp/SortIntro" : "LearningApp/BagIntro").CloneTree(intro);
                intro.Q<Label>("IntroTitle").text = level.title;
                if (!sorting) intro.Q<Label>("IntroGoal").text = $"Çantaya girecek {miniGoal} eşyayı bul.";
                intro.Q<Button>("BeginRound").clicked += () => {
                    PlayCue(clickTone); CloseModal(); miniClockSample = Time.realtimeSinceStartupAsDouble;
                };
                Narrate(new[] { level.instruction });
            }
        }
        private void BeginMiniGame(LearningLevel level, LearningLevel suppliedRound = null, int seed = 0, OnlinePlayer resume = null)
        {
            ResetPage(level.title, "Deneyerek öğreniyoruz.", false);
            header.Q<Button>("ModeSwitch").SetEnabled(false);
            miniOnline = suppliedRound != null; miniRandom = miniOnline ? new System.Random(seed) : null;
            miniQuizSource = !miniOnline && level.type == "quiz" ? level : null;
            if (miniOnline) miniLevel = JsonUtility.FromJson<LearningLevel>(JsonUtility.ToJson(suppliedRound));
            else miniLevel = miniQuizSource != null ? level.CreatePracticeQuiz() : level.CreateRound();
            miniMistakes = resume?.mistakes ?? 0; miniDone = resume?.done ?? 0; miniRound = 0;
            miniAccepted.Clear(); foreach (string accepted in resume?.accepted ?? Array.Empty<string>()) miniAccepted.Add(accepted);
            if (level.type == "sequence")
            {
                if (miniOnline) BindOnlineSequence();
                int remaining = miniDone;
                while (miniRound < miniLevel.rounds.Length - 1 && remaining >= miniLevel.rounds[miniRound].steps.Length)
                { remaining -= miniLevel.rounds[miniRound].steps.Length; miniRound++; }
            }
            selectedItem = null; miniActive = true;
            miniSeconds = 0; lastClockSecond = -1; miniClock = null;
            bagErrors = 0; nextBagHint = 10;
            miniClockSample = Time.realtimeSinceStartupAsDouble;
            if (miniOnline && miniLevel.type == "quiz") BindOnlineQuizArt();
            backAction = ConfirmMiniExit;
            BuildKitBoard(resume?.accepted ?? Array.Empty<string>());
            MiniCounter();
            if (level.type is not ("quiz" or "memory") && (miniOnline || level.type is "match" or "danger" or "catch" or "sequence"))
                Narrate(new[] { miniLevel.instruction });
        }
        private void MiniCounter()
        {
            if (miniLevel.type == "sequence") { miniCounter.text = $"Tur {miniRound + 1} / {miniLevel.rounds.Length}"; return; }
            if (miniLevel.type == "danger") { miniCounter.text = $"{miniGoal - miniDone} tehlike kaldı"; return; }
            if (miniLevel.type == "memory" && memoryWatching) { miniCounter.text = $"{miniGoal} eşya"; return; }
            if (miniLevel.type == "quiz")
            {
                miniCounter.text = $"Soru {Math.Min(miniDone + 1, miniGoal)} / {miniGoal}";
                miniStage.Q("QuizFill").style.width = Length.Percent(100f * miniDone / miniGoal);
                return;
            }
            string unit = miniLevel.type == "match" ? "çift" : "eşya";
            miniCounter.text = $"{miniDone} / {miniGoal} {unit}";
        }
        private void UpdateMiniClock()
        {
            if (!miniActive || miniOnline || miniClock == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (modalLayer.style.display != DisplayStyle.Flex && !appPaused && (miniLevel.type != "catch" || catchStarted))
                miniSeconds += now - miniClockSample;
            miniClockSample = now;
            if (miniLevel.type == "bag" && miniSeconds >= nextBagHint) ShowKitHint();
            int seconds = (int)miniSeconds;
            if (seconds == lastClockSecond) return;
            lastClockSecond = seconds;
            miniClock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            miniClock.tooltip = miniDone * miniLevel.ActionPoints + " puan";
        }
        private void MiniAnswer(bool correct, string message = null, int progress = 1)
        {
            if (!miniActive) return;
            if (correct) miniDone += progress; else miniMistakes++;
            lastClockSecond = -1;
            miniStatus.text = message ?? (correct ? "Harika, devam et!" : "Bir daha düşün. Tekrar deneyebilirsin.");
            Sound(correct);
            MiniCounter();
            if (!correct && (!IsNarrating || miniLevel.type == "danger"))
                Narrate(new[] { miniLevel.type == "danger" ? "Bu, güvenli bir davranış. Biz tehlikeli olanları arıyoruz. Bir daha bakalım." : TryAgainVoice });
            if (miniDone >= miniGoal) CompleteMiniGame();
        }
        private void CompleteMiniGame()
        {
            if (!miniActive) return;
            UpdateMiniClock(); miniActive = false;
            if (miniOnline) { CompleteOnlineRound(); return; }
            var finished = miniLevel;
            int seconds = Math.Max(1, (int)miniSeconds);
            var result = finished.ScoreRound(miniGoal, miniMistakes, seconds);
            var levels = catalog.Levels(finished.adult);
            int next = Array.FindIndex(levels, l => l.SaveId == finished.SaveId) + 1;
            bool first = !Profile.results.Exists(r => r.id == finished.SaveId);
            Profile.CompleteGame(finished.SaveId, result.stars, result.score, DateTime.Now);
            var earned = SyncBadges();
            var practice = currentPractice;
            if (practice != null) { practice.finished = true; practice.score = result.score; practice.seconds = seconds; }
            bool all = levels.All(l => Profile.results.Exists(r => r.id == l.SaveId));
            string artName = finished.type switch { "bag" => "BagArt", "sort" => "SortTargets", "match" => "MatchList", "catch" => "CatchHaul", "memory" => "MemoryTrace", _ => null };
            var finishedArt = artName == null ? null : miniStage.Q(artName);
            ResetPage(all ? "Tüm oyunlar tamamlandı!" : "Görev tamamlandı", finished.title, false);
            SetScreenLook("bag-reward");
            header.Q<Button>("ModeSwitch").style.display = DisplayStyle.None;
            var panel = Resources.Load<VisualTreeAsset>("LearningApp/BagReward").Instantiate();
            lessonViewport.Add(panel);
            panel.Q<Label>("ResultTitle").text = all ? "Tüm oyunları tamamladın!" : finished.type switch {
                "match" => "Eşleri buldun!", "sort" => "Eşyaları ayırdın!", "quiz" => "Güvenli seçimleri buldun!",
                "danger" => "Tehlikeleri buldun!", "catch" => "Çantan doldu!", "sequence" => "Adımları sıraladın!",
                "memory" => "Sırayı hatırladın!", _ => "Çantan hazır!"
            };
            var art = panel.Q("ResultArt");
            if (finished.type == "quiz") BuildQuizReview(art, finished.questions);
            else if (finished.type == "danger") BuildDangerReview(art, finished.actions);
            else if (finished.type == "catch") BuildCatchReview(art, finishedArt);
            else if (finished.type == "sequence") BuildSequenceReview(art, finished.rounds);
            else if (finished.type == "memory") art.AddToClassList("mem-result");
            else if (finished.type == "match")
            {
                finishedArt.RemoveFromClassList("kit-drop");
                art.AddToClassList("match-review");
            }
            else if (finished.type == "sort")
            {
                foreach (var bin in finishedArt.Query<Button>().ToList()) bin.SetEnabled(false);
                finishedArt.Q<Label>("PackLabel").text = "Çantada";
                finishedArt.Q<Label>("LeaveLabel").text = "Evde";
                art.AddToClassList("sort-surface");
            }
            else art.EnableInClassList("kit-seven", miniGoal > 6);
            if (finishedArt != null) art.Add(finishedArt);
            var extras = panel.Q("ResultExtras");
            panel.Q<Label>("ResultScore").text = result.score.ToString();
            panel.Q<Label>("ResultTime").text = $"{seconds / 60:00}:{seconds % 60:00}";
            panel.Q<Label>("ResultErrors").text = miniMistakes.ToString();
            panel.Q<Label>("SpeedBonus").text = "+" + result.speed;
            panel.Q<Label>("AccuracyBonus").text = "+" + result.accuracy;
            for (int i = 0; i < 3; i++)
            {
                var star = panel.Q("Star" + i);
                if (i < result.stars) Reveal(star, "star-enter", 120 + 150 * i);
                else star.AddToClassList("empty-star");
            }
            var actions = panel.Q("ResultActions");
            if (next < levels.Length) Button(actions, "Sıradaki oyun", () => StartMiniGame(levels[next]), "kit-primary", "NextMiniGame").tooltip = levels[next].title;
            Button(actions, "Tekrar", () => StartMiniGame(levels[next - 1]), "kit-link", "ReplayMiniGame");
            bool lastGame = next == levels.Length;
            string finishLabel = practice != null ? "Meydan okumalar" : lastGame ? "Oyunlara dön" : "Oyunlar";
            var finish = Button(actions, finishLabel, () => {
                if (practice == null) ShowTab("games"); else ShowPracticeFriends();
            }, lastGame ? "kit-primary" : "kit-link", "FinishMiniGame");
            if (lastGame) finish.SendToBack();
            Text(extras, (first ? "+20 DP   ·   " : "") + Profile.streak + " günlük seri", "result-note");
            if (practice != null) Text(extras, (result.score >= practice.target ? "Hedefi geçtin" : "Bu turun hedefi") + " · " + result.score + " / " + practice.target + " puan", "path-name");
            NarrationControls(extras);
            if (finished.type == "quiz" && !finished.adult)
                AddDailyReviewEntry(extras, () => ShowTab("education"), showEmpty: false);
            if (finished.type is not ("quiz" or "danger" or "sequence")) Narrate(new[] { GameCompleteVoice });
            ShowEarnedBadgeSummary(earned, extras, offerDetails: true);
            if (earned.Length == 0) PlayCue(completeTone);
            Save();
        }
        private float MiniRandomValue() => miniRandom == null ? UnityEngine.Random.value : (float)miniRandom.NextDouble();
        private IEnumerable<T> Shuffled<T>(IEnumerable<T> source) => source.OrderBy(_ => MiniRandomValue());
        private void BuildKitBoard(string[] restoredItems)
        {
            SetScreenLook("bag-round");
            Resources.Load<VisualTreeAsset>("LearningApp/BagBoard").CloneTree(lessonViewport);
            miniStage = lessonViewport.Q("BagBoard");
            bool sorting = miniLevel.type == "sort";
            miniGoal = miniLevel.type switch {
                "bag" => miniLevel.correctItems.Length, "match" => miniLevel.targets.Length,
                "quiz" => miniLevel.questions.Length, "danger" => miniLevel.actions.Count(a => a.dangerous),
                "catch" => Math.Max(1, miniLevel.catchTarget), "sequence" => miniLevel.rounds.Sum(r => r.steps.Length),
                "memory" => miniOnline ? miniLevel.sequence.Length : miniLevel.sequenceLength, "sort" => miniLevel.items.Length,
                _ => throw new InvalidOperationException("Unknown mini-game type: " + miniLevel.type)
            };
            miniCounter = miniStage.Q<Label>("BagCount");
            miniStatus = miniStage.Q<Label>("BagMessage");
            miniFeedback = miniStage.Q("MiniFeedback");
            miniStage.Q<Label>("BagTitle").text = miniLevel.title;
            if (miniLevel.type == "quiz")
            {
                miniStage.name = "QuizBoard"; miniStage.AddToClassList("quiz-board");
                miniStage.EnableInClassList("illustrated-quiz", !miniLevel.adult);
                Resources.Load<VisualTreeAsset>("LearningApp/QuizQuestion").CloneTree(miniStage.Q("Drop"));
                miniStatus.text = "Güvenli davranışa dokun.";
            }
            else if (miniLevel.type == "catch")
            {
                miniStage.name = "CatchBoard"; miniStage.AddToClassList("catch-board");
                if (miniOnline) miniStage.Q<Label>("BagTitle").text = catalog.Levels(miniLevel.adult).First(l => l.type == "catch").title;
                miniStatus.text = "Gerekli eşyaları çantayla yakala.";
            }
            else if (miniLevel.type == "memory")
            {
                miniStage.name = "MemoryBoard"; miniStage.AddToClassList("memory-board");
            }
            else if (miniLevel.type == "sequence")
            {
                miniStage.name = "SequenceBoard"; miniStage.AddToClassList("sequence-board");
                miniStatus.text = OrderControls;
            }
            else if (miniLevel.type == "danger")
            {
                miniStage.name = "DangerBoard"; miniStage.AddToClassList("danger-board");
                miniStatus.text = "Tehlikeli davranışlara dokun.";
            }
            else if (miniLevel.type == "match")
            {
                miniStage.name = "MatchBoard"; miniStage.AddToClassList("match-board");
                miniStatus.text = "Eşyayı resmine sürükle ya da ikisine dokun.";
            }
            else if (sorting)
            {
                miniStage.name = "SortBoard"; miniStage.AddToClassList("sort-board");
                miniStatus.text = "Önce eşyaya, sonra yerine dokun.";
            }
            var home = miniStage.Q<Button>("MiniBack");
            home.tooltip = "Oyunlara dön";
            home.Add(LearningGameBridge.NavigationPicture(true));
            home.clicked += () => { PlayCue(clickTone); Back(); };
            var restart = miniStage.Q<Button>("RestartRound");
            var clock = miniStage.Q<Label>("RoundClock");
            var help = miniStage.Q<Button>("MiniHelp");
            if (miniOnline)
            {
                restart.style.display = DisplayStyle.None; clock.style.display = DisplayStyle.None;
            }
            else { miniClock = clock; restart.clicked += ConfirmMiniRestart; }
            if (miniLevel.type == "memory")
            {
                help.name = "MemoryReplay"; help.text = "Yeniden izle";
            }
            else if (miniOnline)
            {
                string instruction = miniStatus.text;
                help.text = "Nasıl oynanır?";
                help.clicked += () => {
                    miniStatus.text = instruction; SetKitFeedback(null, false);
                    var lines = new[] { miniLevel.instruction }.AsEnumerable();
                    if (miniLevel.type == "quiz" && miniDone < miniGoal) lines = lines.Concat(ExerciseVoice(miniLevel.questions[miniDone]));
                    Narrate(lines, false); PlayNarration();
                };
            }
            else help.clicked += ShowKitHint;
            var why = miniFeedback.Q<Button>("BagReason");
            why.clicked += () => { if (why.userData is LearningItem item) Notice(item.label, item.reason); };
            if (miniLevel.type == "quiz") BuildMiniQuiz();
            else if (miniLevel.type == "catch") BuildCatch();
            else if (miniLevel.type == "danger") BuildDanger();
            else if (miniLevel.type == "sequence") BuildSequence();
            else if (miniLevel.type == "memory") BuildMemory(help);
            else if (miniLevel.type == "match") BuildMatch();
            else if (sorting) BuildSort(restoredItems);
            else BuildBag(restoredItems);
            NarrationControls(miniStage.Q("BagListen"));
        }

        private void SetKitFeedback(LearningItem item, bool retry)
        {
            miniFeedback.Q<Button>("BagReason").userData = item;
            miniFeedback.EnableInClassList("kit-explained", !string.IsNullOrWhiteSpace(item?.reason));
            miniFeedback.EnableInClassList("kit-retry", retry);
            miniStage.Q(className: "kit-suggested")?.RemoveFromClassList("kit-suggested");
            if (miniLevel.type == "match") miniStage.Q(className: "match-miss")?.RemoveFromClassList("match-miss");
        }

        private void FillKitShelf(Action<LearningItem, Button> bind, int columns = 4)
        {
            var grid = miniStage.Q("Shelf");
            miniStage.EnableInClassList("kit-four-rows", miniLevel.items.Length > 12);
            var template = Resources.Load<VisualTreeAsset>("LearningApp/BagTile");
            int index = 0;
            foreach (var id in Shuffled(miniLevel.items))
            {
                var item = catalog.Item(id);
                var row = grid[index++ / columns];
                template.CloneTree(row);
                var tile = (Button)row[row.childCount - 1];
                tile.name = "Tile_" + id; tile.tooltip = item.label;
                tile.Q<Label>("ItemName").text = item.label;
                Art(tile.Q("ItemArt"), item.textureKey);
                bind(item, tile);
                if (miniAccepted.Contains(id)) { tile.SetEnabled(false); tile.AddToClassList("done"); }
            }
        }

        private void PlaceKitItem(VisualElement target, LearningItem item, bool animate)
        {
            var pocket = target.Query(className: "kit-pocket").Where(slot => !slot.ClassListContains("kit-filled") &&
                (!slot.ClassListContains("kit-extra") || target.ClassListContains("kit-seven"))).First();
            pocket.AddToClassList("kit-filled");
            var image = Art(pocket, item.textureKey, "kit-packed-item");
            image.name = "Packed_" + item.id; image.tooltip = item.label;
            if (animate) Reveal(image, "kit-arrives");
        }

        private void BuildBag(string[] restoredItems)
        {
            var target = miniStage.Q("Drop");
            var targets = new[] { target };
            Resources.Load<VisualTreeAsset>("LearningApp/PackedBag").CloneTree(target);
            target.EnableInClassList("kit-seven", miniGoal > 6);
            var preview = miniStage.Q<Image>("BagDragImage");
            foreach (var id in restoredItems.Distinct().Where(id => miniLevel.correctItems.Contains(id)))
                PlaceKitItem(target, catalog.Item(id), false);
            FillKitShelf((item, tile) => {
                void Choose()
                {
                    if (!miniActive || miniAccepted.Contains(item.id)) return;
                    OnlineMove(item.id);
                    bool correct = miniLevel.correctItems.Contains(item.id);
                    SetKitFeedback(item, !correct);
                    if (correct)
                    {
                        miniAccepted.Add(item.id); PlaceKitItem(target, item, true);
                        tile.AddToClassList("done"); tile.SetEnabled(false);
                    }
                    nextBagHint = miniSeconds + 10;
                    bagErrors = correct ? 0 : bagErrors + 1;
                    MiniAnswer(correct, correct ? item.label + " çantada." : "Bu turda başka bir eşya dene.");
                    if (miniActive && !miniOnline && bagErrors >= 3) ShowKitHint();
                }
                tile.clicked += Choose; AddDrag(tile, preview, targets, _ => Choose());
            });
        }

        private void ShowKitHint()
        {
            SetKitFeedback(null, false);
            if (miniLevel.type == "sequence")
            {
                miniStatus.text = miniLevel.rounds[miniRound].hint;
                Narrate(new[] { miniStatus.text });
                return;
            }
            if (miniLevel.type == "catch")
            {
                var sheet = Modal("", "");
                sheet.Clear(); sheet.AddToClassList("catch-help-sheet");
                Resources.Load<VisualTreeAsset>("LearningApp/CatchGuide").CloneTree(sheet);
                Button(sheet, "Devam et", CloseModal, "kit-primary", "ResumeCatch");
                Narrate(new[] { miniLevel.instruction }, false); PlayNarration();
                return;
            }
            if (miniLevel.type == "danger")
            {
                var hazard = miniLevel.actions.FirstOrDefault(a => a.dangerous && !miniAccepted.Contains(a.id));
                if (hazard != null) { miniStatus.text = hazard.safetyTip; Narrate(new[] { hazard.safetyTip }); }
                return;
            }
            if (miniLevel.type == "quiz")
            {
                var choices = miniStage.Q("QuizChoices").Children();
                if (choices.Count() > 2 && choices.All(card => card.enabledSelf))
                {
                    var distractor = choices.First(card => !((LearningChoice)card.userData).correct);
                    distractor.Q<Label>("ChoiceMark").text = "–"; distractor.SetEnabled(false);
                }
                miniStatus.text = "Kalan resimleri karşılaştır.";
                return;
            }
            if (miniLevel.type == "match" && selectedItem != null)
            {
                var target = miniLevel.targets.First(t => t.accepts == selectedItem);
                miniStage.Q<Button>(target.label).AddToClassList("kit-suggested");
                miniStatus.text = "İşaretli kullanım resmine bak.";
                return;
            }
            if (miniLevel.type == "sort" && selectedItem != null)
            {
                bool pack = miniLevel.packItems.Contains(selectedItem);
                miniStage.Q(pack ? "Çantaya koy" : "Dışarıda bırak").AddToClassList("kit-suggested");
                miniStatus.text = catalog.Item(selectedItem).label + (pack ? " için çantaya bak." : " için çekmeceye bak.");
                return;
            }
            bool packing = miniLevel.type == "bag";
            var next = (packing ? miniLevel.correctItems : miniLevel.items).FirstOrDefault(id => !miniAccepted.Contains(id));
            if (next == null) return;
            nextBagHint = double.PositiveInfinity; bagErrors = 0;
            miniStage.Q("Tile_" + next).AddToClassList("kit-suggested");
            miniStatus.text = catalog.Item(next).label + (packing ? " için çantada yer var." : " ile başlayabilirsin.");
        }

        private bool SelectKitItem(LearningItem item, Button tile, string prompt)
        {
            if (!miniActive || miniAccepted.Contains(item.id)) return false;
            if (selectedItem != null) miniStage.Q("Tile_" + selectedItem).RemoveFromClassList("kit-selected");
            selectedItem = item.id;
            tile.AddToClassList("kit-selected");
            SetKitFeedback(null, false);
            miniStatus.text = item.label + prompt;
            return true;
        }

        private void BuildSort(string[] restoredItems)
        {
            var surface = miniStage.Q("Drop");
            Resources.Load<VisualTreeAsset>("LearningApp/SortTargets").CloneTree(surface);
            var pack = surface.Q<Button>("Çantaya koy"); var leave = surface.Q<Button>("Dışarıda bırak");
            var targets = new VisualElement[] { pack, leave };
            pack.EnableInClassList("kit-seven", miniLevel.packItems.Length > 6);
            leave.EnableInClassList("kit-seven", miniGoal - miniLevel.packItems.Length > 6);
            var preview = miniStage.Q<Image>("BagDragImage");
            foreach (var id in restoredItems.Distinct().Where(id => miniLevel.items.Contains(id)))
                PlaceKitItem(miniLevel.packItems.Contains(id) ? pack : leave, catalog.Item(id), false);

            void Place(bool inBag)
            {
                if (!miniActive || selectedItem == null || miniAccepted.Contains(selectedItem)) return;
                var item = catalog.Item(selectedItem);
                OnlineMove(item.id, inBag ? "pack" : "leave");
                bool correct = miniLevel.packItems.Contains(item.id) == inBag;
                SetKitFeedback(item, !correct);
                if (correct)
                {
                    var tile = miniStage.Q<Button>("Tile_" + item.id);
                    miniAccepted.Add(item.id); selectedItem = null;
                    tile.RemoveFromClassList("kit-selected"); tile.AddToClassList("done"); tile.SetEnabled(false);
                    PlaceKitItem(inBag ? pack : leave, item, true);
                }
                MiniAnswer(correct, correct ? item.label + (inBag ? " çantada." : " evde kaldı.") : item.label + " için diğer yeri dene.");
            }
            pack.clicked += () => Place(true); leave.clicked += () => Place(false);
            FillKitShelf((item, tile) => {
                bool Select() => SelectKitItem(item, tile, " için yer seç.");
                tile.clicked += () => Select();
                AddDrag(tile, preview, targets, target => { if (Select()) Place(target == pack); });
            });
        }
        private void BuildMatch()
        {
            var list = miniStage.Q("Drop");
            list.name = "MatchList"; list.AddToClassList("match-list");
            var template = Resources.Load<VisualTreeAsset>("LearningApp/MatchPair");
            var turkish = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            string SentenceCase(string label) => label.Substring(0, 1) + label.Substring(1).ToLower(turkish);

            void ShowPair(VisualElement row, LearningItem item, bool animate)
            {
                var tile = miniStage.Q<Button>("Tile_" + item.id);
                var art = row.Q<Image>("PairedItem");
                art.image = tile.Q<Image>().image;
                row.Q<Label>("MatchedName").text = item.label;
                row.AddToClassList("match-complete"); row.SetEnabled(false);
                tile.RemoveFromClassList("kit-selected"); tile.AddToClassList("done"); tile.SetEnabled(false);
                if (animate) Reveal(art, "kit-arrives");
            }

            void Match(VisualElement row)
            {
                if (!miniActive || selectedItem == null || !row.enabledSelf || miniAccepted.Contains(selectedItem)) return;
                var destination = (LearningTarget)row.userData;
                var item = catalog.Item(selectedItem);
                bool correct = item.id == destination.accepts;
                OnlineMove(item.id, destination.id);
                SetKitFeedback(correct ? item : null, !correct);
                if (correct)
                {
                    miniAccepted.Add(item.id); selectedItem = null;
                    ShowPair(row, item, true);
                }
                else row.AddToClassList("match-miss");
                MiniAnswer(correct, correct ? SentenceCase(item.label) + " " + destination.label.ToLower(turkish) + "." : SentenceCase(item.label) + " için başka bir resim dene.");
            }

            foreach (var target in Shuffled(miniLevel.targets))
            {
                template.CloneTree(list);
                var row = (Button)list[list.childCount - 1];
                row.name = target.label; row.userData = target; row.tooltip = target.label;
                row.Q<Label>("UseName").text = SentenceCase(target.label);
                row.Q<Image>("UseScene").image = Resources.Load<Texture2D>("LearningApp/FieldUses/" + target.accepts);
                row.clicked += () => Match(row);
            }
            var rows = list.Children().ToArray();
            var preview = miniStage.Q<Image>("BagDragImage");
            FillKitShelf((item, tile) => {
                bool Select() => SelectKitItem(item, tile, " ne işe yarar?");
                tile.clicked += () => Select();
                AddDrag(tile, preview, rows, row => { if (Select()) Match(row); });
            }, miniLevel.items.Length);
            foreach (var row in rows)
            {
                var target = (LearningTarget)row.userData;
                if (miniAccepted.Contains(target.accepts)) ShowPair(row, catalog.Item(target.accepts), false);
            }
        }
        private void BindOnlineQuizArt()
        {
            // Saved rooms can contain the earlier artwork keys. Keep the server's grading order.
            var authored = catalog.Levels(miniLevel.adult).FirstOrDefault(l => l.id == miniLevel.id);
            if (authored == null) return;
            foreach (var question in miniLevel.questions)
            {
                if ((string.IsNullOrEmpty(question.id) || question.id == "safe-choice/q10") &&
                    question.prompt == "Dışarıdaysan nereden uzak durursun?")
                {
                    question.prompt = "Dışarıda güvenli yer hangisi?";
                    question.choices.First(c => c.correct).label = "Açık alana git";
                }
                var local = !string.IsNullOrEmpty(question.id)
                    ? authored.questions.FirstOrDefault(q => q.id == question.id)
                    : LearningCatalog.FindSavedQuestion(authored.questions, new LearningMistake {
                        question = question.prompt, correct = question.choices.First(c => c.correct).label });
                if (local == null) continue;
                question.id = local.id; question.skill = local.skill; question.tip = local.tip;
                question.situation = local.situation;
                question.sceneArt = local.sceneArt;
                question.sceneVariants = local.sceneVariants;
                if (!string.IsNullOrEmpty(local.situation) && question.prompt.StartsWith(local.situation + " ", StringComparison.Ordinal) &&
                    local.MatchesPrompt(question.prompt)) question.prompt = local.prompt;
                foreach (var choice in question.choices)
                {
                    var authoredChoice = local.choices.FirstOrDefault(c => c.label == choice.label && c.correct == choice.correct);
                    choice.icon = authoredChoice?.icon ?? choice.icon;
                    choice.practiceId = authoredChoice?.practiceId;
                }
            }
        }

        private void BuildMiniQuiz()
        {
            var choices = miniStage.Q("QuizChoices");
            choices.Clear();
            if (miniDone >= miniGoal) { miniStatus.text = "Tüm soruları yanıtladın."; return; }
            int questionIndex = miniDone;
            var practice = miniQuizSource != null ? Profile.QuizPractice(miniLevel.adult) : null;
            if (practice != null && miniLevel.questions[questionIndex] == null)
            {
                miniLevel.questions[questionIndex] = practice.Next(miniQuizSource.questions, miniLevel.questions,
                    miniLevel.adult ? null : Profile.mistakes);
                Save();
            }
            var exercise = miniLevel.questions[questionIndex];
            if (!miniLevel.adult) SetStoryArt(miniStage.Q("QuizScene"), exercise);
            miniStage.Q<Label>("QuizPrompt").text = exercise.prompt;
            var situation = miniStage.Q<Label>("QuizSituation");
            situation.text = exercise.situation;
            situation.style.display = string.IsNullOrEmpty(exercise.situation) ? DisplayStyle.None : DisplayStyle.Flex;
            miniStatus.text = "";
            SetKitFeedback(null, false);
            var template = Resources.Load<VisualTreeAsset>("LearningApp/QuizChoice");
            for (int i = 0; i < exercise.choices.Length; i++)
            {
                int answerIndex = i;
                var answer = exercise.choices[i];
                template.CloneTree(choices);
                var card = (Button)choices[choices.childCount - 1];
                card.name = "MiniChoice_" + i; card.tooltip = answer.label; card.userData = answer;
                card.Q<Image>("ChoiceArt").image = ArtTexture(answer.icon);
                card.Q<Label>("ChoiceLabel").text = answer.label;
                card.clicked += () => {
                    if (!miniActive || miniDone != questionIndex || !card.enabledSelf || card.panel == null) return;
                    OnlineMove(answerIndex.ToString(), "", questionIndex);
                    if (!answer.correct)
                    {
                        card.Q<Label>("ChoiceMark").text = "×"; card.AddToClassList("quiz-missed"); card.SetEnabled(false);
                        practice?.Miss(exercise, answer.practiceId);
                        Profile.RecordMistake(exercise, answer, miniLevel.adult);
                        Save(); SetKitFeedback(null, true);
                        string explanation = string.IsNullOrEmpty(answer.feedback) ? exercise.tip : answer.feedback;
                        MiniAnswer(false, string.IsNullOrEmpty(explanation) ? "Seçeneklere bir kez daha bak." : explanation);
                        Narrate(new[] { RetryVoice, explanation }.Concat(ExerciseVoice(exercise)));
                        return;
                    }
                    practice?.Finish(exercise);
                    MiniAnswer(true);
                    if (miniActive) BuildMiniQuiz();
                };
            }
            var opening = questionIndex == 0 ? new[] { miniLevel.instruction } : Array.Empty<string>();
            Narrate(opening.Concat(ExerciseVoice(exercise)));
        }

        private void BuildQuizReview(VisualElement art, LearningExercise[] questions)
        {
            art.AddToClassList("quiz-result");
            art.EnableInClassList("illustrated-quiz-result", !miniLevel.adult);
            BuildCardReview(art, "QuizReview", questions.Length, index => {
                var question = questions[index];
                var answer = question.choices.First(c => c.correct);
                if (!miniLevel.adult) SetStoryArt(art.Q("QuizReviewScene"), question);
                art.Q<Label>("ReviewSituation").text = question.situation;
                art.Q<Label>("ReviewPrompt").text = question.prompt;
                art.Q<Label>("ReviewAnswer").text = answer.label;
                art.Q<Image>("ReviewScene").image = ArtTexture(answer.icon);
                return new[] { question.situation, question.prompt, answer.label };
            });
        }
        private void BuildDangerReview(VisualElement art, LearningTarget[] actions)
        {
            var hazards = actions.Where(a => a.dangerous).ToArray();
            art.AddToClassList("danger-result");
            BuildCardReview(art, "DangerReview", hazards.Length, index => {
                var hazard = hazards[index];
                art.Q<Image>("RiskScene").image = ArtTexture(hazard.textureKey);
                art.Q<Label>("RiskLabel").text = hazard.label;
                art.Q<Image>("ReviewScene").image = ArtTexture(hazard.safeTextureKey);
                art.Q<Label>("ReviewAnswer").text = hazard.safeLabel;
                art.Q<Label>("ReviewNote").text = hazard.safetyTip;
                return new[] { hazard.safetyTip, hazard.safeLabel };
            });
        }
        private void BuildCardReview(VisualElement art, string template, int count, Func<int, string[]> showCard)
        {
            Resources.Load<VisualTreeAsset>("LearningApp/" + template).CloneTree(art);
            var previous = art.Q<Button>("ReviewPrevious");
            var next = art.Q<Button>("ReviewNext");
            int page = 0;
            void Show(int index, bool opening = false)
            {
                page = Mathf.Clamp(index, 0, count - 1);
                var lines = showCard(page);
                art.Q<Label>("ReviewCount").text = $"{page + 1} / {count}";
                previous.SetEnabled(page > 0); next.SetEnabled(page + 1 < count);
                Narrate(opening ? new[] { GameCompleteVoice }.Concat(lines) : lines);
            }
            previous.clicked += () => { PlayCue(clickTone); Show(page - 1); };
            next.clicked += () => { PlayCue(clickTone); Show(page + 1); };
            Show(0, true);
        }
        private void BuildDanger()
        {
            var grid = miniStage.Q("Shelf");
            grid.Clear();
            grid.name = "DangerGrid";
            var template = Resources.Load<VisualTreeAsset>("LearningApp/DangerCard");
            var localActions = miniOnline ? catalog.Levels(miniLevel.adult).FirstOrDefault(l => l.id == miniLevel.id)?.actions : null;
            var rowHeight = Length.Percent(100f / Mathf.CeilToInt(miniLevel.actions.Length / 2f));
            foreach (var action in Shuffled(miniLevel.actions))
            {
                var card = localActions?.FirstOrDefault(a => a.id == action.id) ?? action;
                template.CloneTree(grid);
                var cell = grid[grid.childCount - 1];
                cell.style.height = rowHeight;
                var tile = cell.Q<Button>();
                tile.name = "Tile_" + action.id; tile.tooltip = card.label;
                tile.Q<Image>("ActionArt").image = ArtTexture(card.textureKey);
                tile.Q<Label>("ActionName").text = card.label;
                void Mark()
                {
                    tile.AddToClassList(action.dangerous ? "danger-found" : "danger-safe");
                    tile.Q<Label>("FindingMark").text = action.dangerous ? "✓  Tehlikeyi buldun" : "Güvenli";
                    tile.SetEnabled(false);
                }
                if (miniAccepted.Contains(action.id)) Mark();
                tile.clicked += () => {
                    if (!miniActive || !tile.enabledSelf || tile.panel == null || miniAccepted.Contains(action.id)) return;
                    OnlineMove(action.id);
                    if (action.dangerous) miniAccepted.Add(action.id);
                    Mark(); SetKitFeedback(null, !action.dangerous);
                    MiniAnswer(action.dangerous, action.dangerous ? card.safetyTip : "Bu davranış güvenli. Diğer resimlere bak.");
                    if (miniActive && action.dangerous) Narrate(new[] { card.safetyTip });
                };
            }
        }
        private const string OrderControls = "Kartları sürükle ya da iki karta dokun.";

        private void BindOnlineSequence()
        {
            var local = catalog.Levels(miniLevel.adult).First(l => l.type == "sequence");
            miniLevel.title = local.title; miniLevel.instruction = local.instruction;
            var illustrations = local.rounds.SelectMany(r => r.steps).ToLookup(step => step.id);
            foreach (var round in miniLevel.rounds)
            {
                var scenario = local.rounds.FirstOrDefault(r => r.steps.Select(s => s.id).SequenceEqual(round.steps.Select(s => s.id)));
                round.prompt = scenario?.prompt ?? (string.IsNullOrWhiteSpace(round.prompt) ? "Önce hangi adım gelir?" : round.prompt);
                round.hint = scenario?.hint ?? round.hint;
                foreach (var step in round.steps)
                {
                    var card = scenario?.steps.FirstOrDefault(s => s.id == step.id) ?? illustrations[step.id].FirstOrDefault();
                    if (card != null) { step.label = card.label; step.textureKey = card.textureKey; }
                }
            }
        }

        private void BindOrderRow(Button row, LearningTarget step, int position)
        {
            row.name = "Step_" + step.id; row.userData = step; row.tooltip = step.label;
            row.Q<Label>("OrderNumber").text = (position + 1).ToString();
            row.Q<Image>("OrderArt").image = ArtTexture(step.textureKey);
            row.Q<Label>("OrderLabel").text = step.label;
        }

        private void BuildSequence()
        {
            var round = miniLevel.rounds[miniRound];
            var steps = round.steps;
            int locked = Mathf.Clamp(miniDone - miniLevel.rounds.Take(miniRound).Sum(r => r.steps.Length), 0, steps.Length);
            var draft = steps.Take(locked).Concat(Shuffled(steps.Skip(locked))).ToArray();
            if (steps.Length - locked >= 2 && draft.SequenceEqual(steps))
                (draft[locked], draft[locked + 1]) = (draft[locked + 1], draft[locked]);

            var page = miniStage.Q("Drop");
            page.Clear();
            Resources.Load<VisualTreeAsset>("LearningApp/SequenceBoard").CloneTree(page);
            page.Q<Label>("OrderPrompt").text = round.prompt;
            miniStatus = page.Q<Label>("OrderMessage"); miniStatus.text = OrderControls;
            var list = page.Q("OrderList");
            var check = page.Q<Button>("CheckOrder");
            var template = Resources.Load<VisualTreeAsset>("LearningApp/SequenceRow");
            var rows = new Button[steps.Length];
            var preview = miniStage.Q<Image>("BagDragImage");
            int selected = -1, missed = -1;
            void Refresh()
            {
                for (int i = 0; i < rows.Length; i++)
                {
                    var row = rows[i];
                    BindOrderRow(row, draft[i], i);
                    row.EnableInClassList("order-picked", i == selected);
                    row.EnableInClassList("order-miss", i == missed);
                    row.EnableInClassList("order-locked", i < locked);
                    row.SetEnabled(i >= locked);
                }
            }
            void Swap(int from, int to)
            {
                if (!miniActive || check.panel == null || from < locked || to < locked || from == to) return;
                (draft[from], draft[to]) = (draft[to], draft[from]);
                selected = -1; missed = -1; check.SetEnabled(true);
                miniStatus.text = OrderControls; Refresh();
            }
            for (int i = 0; i < rows.Length; i++)
            {
                int position = i;
                template.CloneTree(list);
                rows[i] = (Button)list[i];
                rows[i].clicked += () => {
                    if (!miniActive || check.panel == null || position < locked) return;
                    if (selected >= 0 && selected != position) { Swap(selected, position); return; }
                    selected = selected == position ? -1 : position;
                    miniStatus.text = selected < 0 ? OrderControls : "Yerini değiştireceğin diğer karta dokun.";
                    Refresh();
                };
                AddDrag(rows[i], preview, rows, target => Swap(position, Array.IndexOf(rows, (Button)target)));
            }
            Refresh();
            check.SetEnabled(locked < steps.Length);
            check.clicked += () => {
                if (!miniActive || check.panel == null || !check.enabledSelf) return;
                selected = -1;
                int previous = locked;
                while (locked < steps.Length && draft[locked].id == steps[locked].id)
                {
                    OnlineMove(draft[locked].id); locked++;
                }
                if (locked < steps.Length)
                {
                    OnlineMove(draft[locked].id);
                    miniDone += locked - previous; missed = locked;
                    check.SetEnabled(false); Refresh();
                    MiniAnswer(false, $"{locked + 1}. sıradaki kartı yeniden düşün.");
                    return;
                }
                MiniAnswer(true, "Sıralaman doğru!", locked - previous);
                if (miniActive) { miniRound++; BuildSequence(); MiniCounter(); }
            };
        }

        private void BuildSequenceReview(VisualElement art, LearningRound[] rounds)
        {
            art.AddToClassList("order-result");
            var template = Resources.Load<VisualTreeAsset>("LearningApp/SequenceRow");
            BuildCardReview(art, "SequenceReview", rounds.Length, index => {
                var round = rounds[index];
                art.Q<Label>("ReviewPrompt").text = round.prompt;
                var list = art.Q("ReviewSteps"); list.Clear();
                for (int i = 0; i < round.steps.Length; i++)
                {
                    template.CloneTree(list);
                    var row = (Button)list[i]; BindOrderRow(row, round.steps[i], i);
                    row.SetEnabled(false);
                }
                return new[] { round.hint };
            });
        }
        private void BuildMemory(Button replay)
        {
            if (!miniOnline) miniLevel.sequence = Shuffled(miniLevel.memoryPads).Take(miniGoal).ToArray();
            var sequence = miniLevel.sequence;
            Resources.Load<VisualTreeAsset>("LearningApp/MemoryBoard").CloneTree(miniStage.Q("Drop"));
            var phase = miniStage.Q<Label>("MemoryPhase");
            miniStatus = miniStage.Q<Label>("MemoryCue");
            var grid = miniStage.Q("MemoryGrid");
            var slots = miniStage.Q("MemorySlots");
            var slotTemplate = Resources.Load<VisualTreeAsset>("LearningApp/MemorySlot");
            for (int i = 0; i < sequence.Length; i++)
            {
                slotTemplate.CloneTree(slots);
                slots[i].Q<Label>("SlotNumber").text = (i + 1).ToString();
            }
            void ShowAccepted(int count)
            {
                for (int i = 0; i < slots.childCount; i++)
                {
                    var slot = slots[i];
                    var item = i < count ? catalog.Item(sequence[i]) : null;
                    slot.EnableInClassList("mem-filled", item != null);
                    slot.Q<Image>("SlotArt").image = item == null ? null : ArtTexture(item.textureKey);
                    slot.Q<Label>("SlotName").text = item?.label ?? "";
                }
            }
            var pads = new Dictionary<string, Button>();
            var padTemplate = Resources.Load<VisualTreeAsset>("LearningApp/MemoryPad");
            var height = Length.Percent(100f / Mathf.CeilToInt(miniLevel.memoryPads.Length / 2f));
            bool CanAnswer() => miniActive && !memoryWatching && grid.panel != null && !appPaused && modalLayer.style.display != DisplayStyle.Flex;
            string RecallCue(int done) => done == 0 ? "İlk yanan eşyaya dokun." : $"Şimdi {done + 1}. eşyaya dokun.";
            foreach (string id in miniLevel.memoryPads)
            {
                var item = catalog.Item(id);
                padTemplate.CloneTree(grid);
                var cell = grid[grid.childCount - 1]; cell.style.height = height;
                var pad = cell.Q<Button>(); pads.Add(id, pad);
                pad.name = "Tile_" + id; pad.tooltip = item.label;
                pad.Q<Image>("PadArt").image = ArtTexture(item.textureKey);
                pad.Q<Label>("PadLabel").text = item.label;
                pad.clicked += () => {
                    if (!CanAnswer() || miniDone >= sequence.Length) return;
                    OnlineMove(id);
                    if (id != sequence[miniDone])
                    {
                        miniMistakes++; Sound(false);
                        Replay(pad); return;
                    }
                    ShowAccepted(miniDone + 1);
                    MiniAnswer(true, miniDone + 1 == sequence.Length ? "Sırayı hatırladın!" : RecallCue(miniDone + 1));
                };
            }
            void Replay(Button missed)
            {
                if (miniOnline) miniDone = 0;
                ShowAccepted(miniDone);
                StartCoroutine(Demonstrate(true, missed));
            }
            replay.clicked += () => {
                if (!CanAnswer()) return;
                OnlineMove("replay"); Replay(null);
            };
            IEnumerator Demonstrate(bool repeating, Button missed = null)
            {
                memoryWatching = true;
                MiniCounter();
                replay.SetEnabled(false);
                foreach (var pad in pads.Values) pad.SetEnabled(false);
                phase.text = repeating ? "Bir daha izle" : "Önce izle";
                miniStatus.text = missed == null ? "Eşyaların yanma sırasını aklında tut." : missed.tooltip + " bu sırada değildi.";
                missed?.AddToClassList("mem-miss");
                Narrate(new[] { "Önce sırayı birlikte izleyelim." });
                yield return MemoryDelay(missed == null ? .55f : .9f);
                while (appPaused || (!miniOnline && (IsNarrating || modalLayer.style.display == DisplayStyle.Flex))) yield return null;
                missed?.RemoveFromClassList("mem-miss");
                for (int i = 0; i < sequence.Length; i++)
                {
                    var pad = pads[sequence[i]];
                    pad.Q<Label>("LightNumber").text = (i + 1).ToString();
                    pad.AddToClassList("memory-lit");
                    miniStatus.text = $"{i + 1}. eşya · {pad.tooltip}";
                    Sound(true); yield return MemoryDelay(.8f);
                    pad.RemoveFromClassList("memory-lit"); yield return MemoryDelay(.27f);
                }
                phase.text = "Sıra sende"; miniStatus.text = RecallCue(miniDone);
                foreach (var pad in pads.Values) pad.SetEnabled(true);
                replay.SetEnabled(true); memoryWatching = false;
                MiniCounter();
                Narrate(new[] { "Şimdi aynı sırayla dokunabilirsin." });
            }
            ShowAccepted(miniDone);
            StartCoroutine(Demonstrate(false));
        }

        private IEnumerator MemoryDelay(float seconds)
        {
            while (seconds > 0)
            {
                yield return null;
                if (!appPaused && (miniOnline || modalLayer.style.display != DisplayStyle.Flex)) seconds -= Time.unscaledDeltaTime;
            }
        }
        private void BuildCatch()
        {
            Resources.Load<VisualTreeAsset>("LearningApp/CatchField").CloneTree(miniStage.Q("Drop"));
            var field = miniStage.Q("CatchField");
            var basket = field.Q("CatchBasket");
            var guide = field.Q("CatchReady");
            var start = guide.Q<Button>("StartCatch");
            var steer = miniStage.Q<Slider>("CatchSteer");
            steer.Q(className: "unity-base-slider__dragger").Add(miniStage.Q("CatchGrip"));
            var pockets = miniStage.Q("CatchPockets");
            var pocketTemplate = Resources.Load<VisualTreeAsset>("LearningApp/CatchPocket");
            for (int i = 0; i < miniGoal; i++)
            {
                pocketTemplate.CloneTree(pockets);
                if (i < miniDone) pockets[i].AddToClassList("catch-recorded");
            }
            catchStarted = miniOnline;
            if (catchStarted) guide.style.display = DisplayStyle.None;
            void Steer(float fraction)
            {
                if (!catchStarted)
                {
                    catchStarted = true; miniClockSample = Time.realtimeSinceStartupAsDouble;
                    guide.style.display = DisplayStyle.None;
                }
                PlaceAcross(basket, fraction);
                steer.SetValueWithoutNotify(fraction);
            }
            void Move(float center)
            {
                float half = basket.layout.width * .5f;
                Steer(Mathf.InverseLerp(half, field.contentRect.width - half, center));
            }
            start.clicked += () => { Steer(steer.value); steer.Focus(); };
            steer.RegisterValueChangedCallback(e => Steer(e.newValue));
            int pointer = -1;
            field.RegisterCallback<PointerDownEvent>(e => {
                if (pointer != -1 || e.button != 0 || e.target == start) return;
                pointer = e.pointerId; field.CapturePointer(pointer); field.Focus(); Move(field.WorldToLocal(e.position).x);
            });
            field.RegisterCallback<PointerMoveEvent>(e => { if (e.pointerId == pointer) Move(field.WorldToLocal(e.position).x); });
            void Release(int id) { if (id == pointer) { pointer = -1; field.ReleasePointer(id); } }
            field.RegisterCallback<PointerUpEvent>(e => Release(e.pointerId));
            field.RegisterCallback<PointerCancelEvent>(e => Release(e.pointerId));
            field.RegisterCallback<PointerCaptureOutEvent>(e => { if (e.pointerId == pointer) pointer = -1; });
            field.RegisterCallback<KeyDownEvent>(e => {
                float x = field.WorldToLocal(basket.worldBound.center).x;
                if (e.keyCode == KeyCode.LeftArrow) x -= basket.layout.width * .5f;
                else if (e.keyCode == KeyCode.RightArrow) x += basket.layout.width * .5f;
                else if (e.keyCode != KeyCode.Space && e.keyCode != KeyCode.Return) return;
                Move(x); e.StopPropagation();
            });
            StartCoroutine(CatchLoop(field.Q("CatchSky"), basket.Q("CatchMouth"), pockets));
        }

        private static void PlaceAcross(VisualElement element, float fraction)
        {
            // Offset by the same fraction of the sprite so both edges stay inside the field as it resizes.
            element.style.left = Length.Percent(100f * fraction);
            element.style.translate = new Translate(Length.Percent(-100f * fraction), 0);
        }

        private static void BuildCatchReview(VisualElement art, VisualElement haul)
        {
            art.AddToClassList("catch-result");
            var pockets = haul.Q("CatchPockets");
            var groups = pockets.Children().GroupBy(p => ((LearningItem)p.userData).id).ToArray();
            pockets.EnableInClassList("catch-three-across", groups.Length is 5 or 6);
            pockets.EnableInClassList("catch-five-across", groups.Length > 8);
            pockets.EnableInClassList("catch-two-rows", groups.Length > 4);
            foreach (var group in groups.Where(g => g.Count() > 1))
            {
                group.First().Q<Label>("PocketName").text += " ×" + group.Count();
                foreach (var repeat in group.Skip(1)) repeat.RemoveFromHierarchy();
            }
        }

        private sealed class FallingItem
        {
            public Image image;
            public LearningItem item;
            public bool good;
            public int index;
            public double at;
        }
        private IEnumerator CatchLoop(VisualElement sky, VisualElement mouth, VisualElement pockets)
        {
            yield return null;
            var falling = new List<FallingItem>();
            var bagArt = mouth.parent.Q("CatchBagArt");
            double travel = miniLevel.adult ? 2.9 : 3.5;
            double lastElapsed = miniOnline && online?.Room != null ? online.ServerTime - online.Room.startsAt : 0;
            double nextDrop = 0;
            int onlineIndex = 0;
            int dropLimit = miniLevel.catchMaxOnScreen > 0 ? miniLevel.catchMaxOnScreen : 3;
            float goodChance = miniLevel.catchSpawnDelay > 0 ? miniLevel.catchGoodChance : .74f;
            void Spawn(string id, bool good, float x, double at, int index = -1)
            {
                var item = catalog.Item(id);
                var image = Art(sky, item.textureKey, "catch-item"); image.userData = item; image.tooltip = item.label;
                PlaceAcross(image, x);
                falling.Add(new FallingItem { image = image, item = item, good = good, index = index, at = at });
            }
            void Resolve(int index, bool good, bool caught, LearningItem item = null)
            {
                if (miniOnline)
                {
                    if (!miniAccepted.Add(index.ToString())) return;
                    OnlineMove(caught ? "catch" : "miss", "", index);
                }
                if (!caught)
                {
                    if (good && miniOnline) { miniMistakes++; MiniCounter(); }
                    return;
                }
                if (good)
                {
                    var pocket = pockets[miniDone]; pocket.userData = item; pocket.tooltip = item.label;
                    pocket.Q<Label>("PocketName").text = item.label;
                    var art = pocket.Q<Image>("PocketArt"); art.image = ArtTexture(item.textureKey);
                    pocket.AddToClassList("catch-filled"); Reveal(art, "kit-arrives");
                    bagArt.AddToClassList("catch-landed");
                    bagArt.schedule.Execute(() => bagArt.RemoveFromClassList("catch-landed")).StartingIn(115);
                }
                SetKitFeedback(null, !good);
                MiniAnswer(good, item.label + (good ? " çantada." : " çantaya girmedi."));
            }
            while (miniActive && sky.panel != null)
            {
                if (!catchStarted || appPaused || (!miniOnline && modalLayer.style.display == DisplayStyle.Flex) || sky.contentRect.height <= 0)
                { yield return null; continue; }
                if (miniOnline && online?.Room == null) yield break;
                double elapsed = miniOnline ? online.ServerTime - online.Room.startsAt : miniSeconds;
                if (miniOnline)
                {
                    while (onlineIndex < miniLevel.catchSpawns.Length && miniLevel.catchSpawns[onlineIndex].at <= elapsed)
                    {
                        int index = onlineIndex++; var drop = miniLevel.catchSpawns[index];
                        if (miniAccepted.Contains(index.ToString())) continue;
                        if (elapsed - drop.at >= travel) Resolve(index, drop.good, false);
                        else Spawn(drop.id, drop.good, drop.x, drop.at, index);
                    }
                }
                else if (elapsed >= nextDrop && falling.Count < dropLimit)
                {
                    bool first = nextDrop == 0;
                    bool good = first || UnityEngine.Random.value < goodChance;
                    var pool = good ? miniLevel.goodItems : miniLevel.badItems;
                    Spawn(first ? pool[0] : pool[UnityEngine.Random.Range(0, pool.Length)], good, UnityEngine.Random.value, elapsed);
                    int interval = Math.Max(miniLevel.catchMinSpawnDelay, miniLevel.catchSpawnDelay - miniDone * miniLevel.catchSpawnStep);
                    nextDrop = elapsed + (miniLevel.catchSpawnDelay > 0 ? interval / 1000.0 : .9);
                }
                Rect opening = mouth.ChangeCoordinatesTo(sky, mouth.contentRect);
                for (int i = falling.Count - 1; i >= 0; i--)
                {
                    var drop = falling[i];
                    float size = drop.image.layout.height;
                    if (!(size > 0)) continue;
                    double distance = sky.contentRect.height + size;
                    float top = (float)((elapsed - drop.at) / travel * distance - size);
                    drop.image.style.top = top;
                    double atRim = drop.at + (opening.center.y + size * .16f) / distance * travel;
                    float x = sky.WorldToLocal(drop.image.worldBound.center).x;
                    bool passed = elapsed - drop.at >= travel;
                    bool caught = !passed && lastElapsed < atRim && elapsed >= atRim &&
                        x >= opening.xMin - size * .12f && x <= opening.xMax + size * .12f;
                    if (!caught && !passed) continue;
                    drop.image.RemoveFromHierarchy(); falling.RemoveAt(i);
                    Resolve(drop.index, drop.good, caught, drop.item);
                    if (!miniActive) yield break;
                }
                lastElapsed = elapsed;
                yield return null;
            }
        }
        private static void AddDrag(Button tile, Image preview, VisualElement[] targets, Action<VisualElement> dropped)
        {
            Vector2 start = default; bool dragging = false; int pointer = -1;
            VisualElement hovered = null;
            VisualElement Hit(Vector2 point)
            {
                foreach (var target in targets)
                    if (target.enabledInHierarchy && target.worldBound.Contains(point)) return target;
                return null;
            }
            void EndDrag()
            {
                if (dragging)
                {
                    preview.style.display = DisplayStyle.None; preview.image = null;
                    tile.RemoveFromClassList("kit-dragging"); hovered?.RemoveFromClassList("kit-over");
                }
                hovered = null; dragging = false; pointer = -1;
            }
            tile.RegisterCallback<PointerDownEvent>(e => {
                if (!e.isPrimary || e.button != 0 || pointer != -1) return;
                start = e.position; pointer = e.pointerId;
            }, TrickleDown.TrickleDown);
            tile.RegisterCallback<PointerMoveEvent>(e => {
                if (pointer != e.pointerId || e.pressedButtons == 0) return;
                Vector2 delta = (Vector2)e.position - start;
                if (!dragging && delta.sqrMagnitude <= 18 * 18) return;
                if (!dragging)
                {
                    dragging = true; tile.CapturePointer(pointer);
                    preview.image = tile.Q<Image>().image; preview.style.display = DisplayStyle.Flex;
                    tile.AddToClassList("kit-dragging");
                }
                var at = preview.parent.WorldToLocal(e.position);
                preview.style.left = at.x; preview.style.top = at.y;
                var next = Hit(e.position);
                if (hovered != next)
                {
                    hovered?.RemoveFromClassList("kit-over"); hovered = next; hovered?.AddToClassList("kit-over");
                }
                e.StopPropagation();
            });
            tile.RegisterCallback<PointerUpEvent>(e => {
                if (pointer != e.pointerId) return;
                bool wasDragging = dragging; EndDrag();
                if (!wasDragging) return;
                tile.ReleasePointer(e.pointerId);
                e.StopImmediatePropagation();
                var target = Hit(e.position);
                if (target != null) dropped(target);
            }, TrickleDown.TrickleDown);
            tile.RegisterCallback<PointerCancelEvent>(e => { if (e.pointerId == pointer) EndDrag(); });
            tile.RegisterCallback<PointerCaptureOutEvent>(e => { if (e.pointerId == pointer) EndDrag(); });
        }
    }
}
