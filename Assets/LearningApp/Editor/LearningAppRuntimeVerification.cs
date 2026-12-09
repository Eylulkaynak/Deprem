using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.EditorCoroutines.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Deprem.Learning.Editor
{
    // Exercises actual runtime UI callbacks in an isolated save. Never edits a user's progress.
    public static class LearningAppRuntimeVerification
    {
        private static string Folder => Environment.GetEnvironmentVariable("DEPREM_REVIEW_OUTPUT") ?? ".codex_tmp/learning-app";
        private static readonly List<string> results = new List<string>();
        private static LearningAppController App => UnityEngine.Object.FindFirstObjectByType<LearningAppController>();
        private static VisualElement UI => App.GetComponent<UIDocument>().rootVisualElement;
        private static readonly MethodInfo Click = typeof(Clickable).GetMethod("SimulateSingleClick", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static bool running;
        private static readonly List<string> errors = new List<string>();
        private const string BatchKey = "Deprem.Learning.ParityBatch";
        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Requires a batch Editor.");
            SessionState.SetBool(BatchKey, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { 1080, 1920, "Learning review 1080x1920", false });
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        private static void ResumeBatch()
        {
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(BatchKey, false))
                    EditorApplication.delayCall += Start;
            };
        }
        [MenuItem("Tools/Deprem App/Review/Run Runtime Verification")]
        public static void Start()
        {
            if (!EditorApplication.isPlaying || running) throw new InvalidOperationException("Enter Play mode first; run one verification at a time.");
            running = true; results.Clear(); errors.Clear(); Application.logMessageReceived += Log; Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/runtime-report.txt", "RUNNING\n");
            EditorCoroutineUtility.StartCoroutineOwnerless(Guard(Run()));
        }
        private static IEnumerator Guard(IEnumerator routine)
        {
            while (true)
            {
                object next;
                try { if (!routine.MoveNext()) break; next = routine.Current; }
                catch (Exception e) { results.Add("FAIL: " + e); Debug.LogException(e); break; }
                yield return next;
            }
            Application.logMessageReceived -= Log;
            if (errors.Count > 0) results.Add("FAIL: runtime logged " + errors.Count + " errors: " + string.Join("; ", errors.Take(3)));
            else results.Add("PASS: no runtime errors or exceptions during verification.");
            running = false; File.WriteAllLines(Folder + "/runtime-report.txt", results);
            Debug.Log("[Deprem App] Runtime verification finished: " + string.Join("; ", results));
            if (SessionState.GetBool(BatchKey, false))
            {
                SessionState.EraseBool(BatchKey);
                EditorApplication.Exit(results.Contains("COMPLETE") && !results.Any(s => s.StartsWith("FAIL")) ? 0 : 1);
            }
        }
        private static void Log(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); }
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Press(string name)
        {
            var button = UI.Q<Button>(name); Check(button != null && button.enabledInHierarchy, "Missing/disabled UI button: " + name);
            for (var item = button.parent; item != null; item = item.parent)
            {
                if (item is Foldout section) section.value = true;
            }
            Click.Invoke(button.clickable, new object[] { null, 0 });
        }
        private static void StartAdventureFromCover(bool? expectSaved = null)
        {
            var bridge = LearningGameBridge.Instance;
            Check(bridge.AdventureEntryOpen, "Missing Yan Yana cover");
            var cover = bridge.GetComponent<UIDocument>().rootVisualElement;
            if (expectSaved.HasValue)
            {
                Check(cover.Q<Label>("AdventurePlayLabel").text == (expectSaved.Value ? "Devam et" : "Başla"), "Wrong primary action on the cover");
                Check((cover.Q<Button>("AdventureNew").style.display == DisplayStyle.Flex) == expectSaved.Value, "Wrong new game visibility on the cover");
            }
            Click.Invoke(cover.Q<Button>("AdventurePlay").clickable, new object[] { null, 0 });
        }
        private static object Field(string name) => typeof(LearningAppController).GetField(name, Private).GetValue(App);
        private static void ArrangeOrder(LearningTarget[] steps)
        {
            var list = UI.Q("OrderList");
            for (int i = 0; i < steps.Length; i++)
            {
                var row = (Button)list[i];
                if (((LearningTarget)row.userData).id == steps[i].id) continue;
                Press(row.name); Press("Step_" + steps[i].id);
            }
        }
        internal static void SolveOrder(LearningRound round)
        {
            ArrangeOrder(round.steps);
            Press("CheckOrder");
        }
        private static void Invoke(string name) => typeof(LearningAppController).GetMethod(name, Private).Invoke(App, null);
        internal static IEnumerator WaitForApp()
        {
            // The splash still owns input briefly after Timeline enables the UIDocument.
            bool CanInteract() => App != null && App.Catalog != null && UI.Q<Button>("OpenHeaderMenu") != null &&
                GameObject.Find(LearningImoBrandSetup.OpeningName + "/Splash Canvas") == null;
            double deadline = EditorApplication.timeSinceStartup + 30;
            while (!CanInteract() && EditorApplication.timeSinceStartup < deadline) yield return null;
            Check(CanInteract(), "App did not open after splash Timeline");
        }
        private static IEnumerator Run()
        {
            LearningProgress.UseVerificationStore(Path.GetFullPath(Folder + "/verification-" + Guid.NewGuid().ToString("N") + ".json"));
            SceneManager.LoadScene(LearningGameBridge.SceneName); yield return null;
            var opening = WaitForApp(); while (opening.MoveNext()) yield return opening.Current;
            Check(App != null, "App did not start");
            // The institutional Timeline also fades the camera after enabling the document.
            yield return new EditorWaitForSeconds(1.6f);
            if (Environment.GetCommandLineArgs().Contains("-gameNavigationOnly"))
            {
                var navigation = VerifyGameNavigation();
                while (navigation.MoveNext()) yield return navigation.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-quizRoomReview"))
            {
                var review = VerifyQuizRoom();
                while (review.MoveNext()) yield return review.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-choiceReviewOnly"))
            {
                var review = VerifyChoiceReview();
                while (review.MoveNext()) yield return review.Current;
                results.Add("COMPLETE"); yield break;
            }
            var safetyReview = Environment.GetCommandLineArgs().FirstOrDefault(arg => arg == "-safetyReviewOnly" ||
                arg == "-hazardReviewOnly" || arg == "-firstAidReviewOnly" || arg == "-newsReviewOnly" || arg == "-assemblyReviewOnly");
            if (safetyReview != null)
            {
                var review = VerifySafetyChoiceReview(safetyReview);
                while (review.MoveNext()) yield return review.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-dailyReviewOnly"))
            {
                var review = VerifyDailyQuizReview();
                while (review.MoveNext()) yield return review.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-personalReviewOnly"))
            {
                var review = VerifyPersonalReview();
                while (review.MoveNext()) yield return review.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-lessonAudioOnly"))
            {
                var audio = VerifyLessonAnswerAudio();
                while (audio.MoveNext()) yield return audio.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-childProfileReview"))
            {
                var profile = VerifyChildProfile();
                while (profile.MoveNext()) yield return profile.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-esikReview"))
            {
                foreach (string chapter in new[] { "EarthquakeHome", "FloodSchool" })
                {
                    App.ShowTab("games"); Press("Play_Eşik"); yield return null;
                    while (LearningGameBridge.Instance.IsLoading) yield return null;
                    typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.NonPublic | BindingFlags.Static)
                        .Invoke(null, new object[] { 1920, 1080, "Jam review 1920x1080", false });
                    yield return null;
                    var play = EsikIntegrationQA.StartChapter(chapter);
                    while (play.MoveNext()) yield return play.Current;
                    LearningGameBridge.Instance.ReturnToLearning(); yield return null;
                    while (LearningGameBridge.Instance.IsLoading) yield return null;
                    opening = WaitForApp(); while (opening.MoveNext()) yield return opening.Current;
                    EsikIntegrationQA.CheckClosed();
                    yield return new EditorWaitForSeconds(1.6f);
                }
                results.Add("PASS: Eşik menu, both disaster chapters and return to learning.");
                results.Add("COMPLETE"); yield break;
            }
            bool stations = Environment.GetCommandLineArgs().Contains("-yanYanaActivities");
            if (stations || Environment.GetCommandLineArgs().Contains("-yanYanaSceneOnly"))
            {
                global::YanYana.Editor.YanYanaPhysicalQA.BeginSceneReview();
                try
                {
                    bool walking = Environment.GetCommandLineArgs().Contains("-walkCycle") || Environment.GetCommandLineArgs().Contains("-walkCarry");
                    bool shelter = Environment.GetCommandLineArgs().Contains("-coverPosture");
                    if (stations || shelter) global::YanYana.Editor.YanYanaPhysicalQA.LoadPreparationCheckpoint();
                    App.ShowTab("games");
                    Press("Play_Yan Yana");
                    StartAdventureFromCover(stations || shelter);
                    yield return null;
                    while (LearningGameBridge.Instance.IsLoading) yield return null;
                    Check(SceneManager.GetActiveScene().name == LearningGameBridge.RouteScene("adventure"), "Yan Yana did not open");
                    if (walking || shelter)
                    {
                        var check = walking ? global::YanYana.Editor.YanYanaPhysicalQA.ReviewContinuousWalking()
                            : global::YanYana.Editor.YanYanaPhysicalQA.ReviewFamilyShelterPosture();
                        foreach (var frame in check) yield return frame;
                        results.Add(walking ? "PASS: continuous visible walking from a room floor tap."
                            : "PASS: family bodies crouch and clear the tabletop during the earthquake.");
                        yield break;
                    }
                    if (stations)
                    {
                        foreach (var frame in global::YanYana.Editor.YanYanaPhysicalQA.ReviewStations()) yield return frame;
                        LearningGameBridge.Instance.ReturnToLearning(); yield return null;
                        while (LearningGameBridge.Instance.IsLoading) yield return null;
                        opening = WaitForApp(); while (opening.MoveNext()) yield return opening.Current;
                        results.Add("PASS: Yan Yana activity review through the learning app.");
                        results.Add("COMPLETE"); yield break;
                    }
                    foreach (var frame in global::YanYana.Editor.YanYanaPhysicalQA.ReviewScenePresentation()) yield return frame;
                    var overlay = LearningGameBridge.Instance.GetComponent<UIDocument>().rootVisualElement;
                    Click.Invoke(overlay.Q<Button>("ReturnToLearning").clickable, new object[] { null, 0 });
                    Check(Time.timeScale == 0, "Return confirmation did not pause the adventure");
                    Click.Invoke(overlay.Q<Button>("ConfirmReturnToLearning").clickable, new object[] { null, 0 });
                    yield return null;
                    while (LearningGameBridge.Instance.IsLoading) yield return null;
                    opening = WaitForApp(); while (opening.MoveNext()) yield return opening.Current;
                    Check(Time.timeScale == 1, "The app is still paused");
                    App.ShowTab("games"); Press("Play_Yan Yana"); StartAdventureFromCover(true); yield return null;
                    while (LearningGameBridge.Instance.IsLoading) yield return null;
                    foreach (var frame in global::YanYana.Editor.YanYanaPhysicalQA.ReviewRemainingChapters()) yield return frame;
                    LearningGameBridge.Instance.ReturnToLearning(); yield return null;
                    while (LearningGameBridge.Instance.IsLoading) yield return null;
                    opening = WaitForApp(); while (opening.MoveNext()) yield return opening.Current;
                }
                finally { global::YanYana.Editor.YanYanaPhysicalQA.FinishSceneReview(); }
                results.Add("PASS: Yan Yana fresh start, family preparation, resume, shelter, sibling support, apartment exit, evacuation, fire, aid, broadcast, identity check, family reunion and return to the app.");
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-appThemeOnly"))
            {
                var review = LearningImoBrandReview.Run();
                while (review.MoveNext()) yield return review.Current;
                results.Add("PASS: native splash settings, blue IMO opening and main navigation at four portrait sizes.");
                var pages = VerifyAppPages();
                while (pages.MoveNext()) yield return pages.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-memoryGameOnly"))
            {
                var memory = VerifyMemoryGame();
                while (memory.MoveNext()) yield return memory.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-sequenceGameOnly"))
            {
                var order = VerifyOrderGame();
                while (order.MoveNext()) yield return order.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-catchBagOnly"))
            {
                var catching = VerifyCatchBag();
                while (catching.MoveNext()) yield return catching.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-dangerHuntOnly"))
            {
                var hunt = VerifyDangerHunt();
                while (hunt.MoveNext()) yield return hunt.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-safeChoiceOnly"))
            {
                var quiz = VerifySafeChoice();
                while (quiz.MoveNext()) yield return quiz.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-matchGameOnly"))
            {
                var match = VerifyMatching();
                while (match.MoveNext()) yield return match.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-sortGameOnly"))
            {
                var sort = VerifySorting();
                while (sort.MoveNext()) yield return sort.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-bagGameOnly"))
            {
                var review = VerifyBagGame();
                while (review.MoveNext()) yield return review.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-journeyMapOnly"))
            {
                var mapReview = VerifyJourneyMap();
                while (mapReview.MoveNext()) yield return mapReview.Current;
                results.Add("COMPLETE"); yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-lessonLayoutsOnly"))
            {
                var layouts = VerifyLessonLayouts();
                while (layouts.MoveNext()) yield return layouts.Current;
                results.Add("COMPLETE"); yield break;
            }
            Check(Screen.width == 1080 && Screen.height == 1920, "Unexpected portrait capture resolution");
            foreach (string tab in new[] { "education", "games", "family", "profile" })
            {
                App.ShowTab(tab); yield return new EditorWaitForSeconds(0.65f);
                float headerHeight = UI.Q("Header").resolvedStyle.height;
                Check(UI.Q("Map_child-0") != null ? headerHeight >= 48 && headerHeight <= 52 : headerHeight >= 70, "Unexpected header height on " + tab);
                Check(UI.Q("BottomNav").worldBound.yMax <= UI.worldBound.yMax + 1, "Navigation exceeds screen");
                if (tab == "games")
                {
                    var chapters = UI.Query<Button>(className: "chapter-game").ToList();
                    Check(chapters.Count == 8 && chapters.Last().worldBound.yMax <= UI.Q("BottomNav").worldBound.yMin, "All eight illustrated chapters must fit above the navigation");
                    Check(chapters[0].enabledInHierarchy && !chapters[1].enabledInHierarchy && chapters[0].worldBound.yMin == chapters[1].worldBound.yMin, "Chapter grid or fresh-profile unlock mismatch");
                }
                ScreenCapture.CaptureScreenshot(Folder + "/" + tab + ".png");
                yield return new EditorWaitForSeconds(0.15f);
            }
            results.Add("PASS: four native tabs render with visible bottom navigation.");
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.NonPublic | BindingFlags.Static);
            setSize.Invoke(null, new object[] { 1080, 2340, "Learning review 1080x2340", false });
            yield return new EditorWaitForSeconds(.5f);
            Press("Nav_games"); yield return new EditorWaitForSeconds(.65f);
            Check(Screen.width == 1080 && Screen.height == 2340, "Tall portrait frame unavailable");
            var tallChapters = UI.Query<Button>(className: "chapter-game").ToList();
            Check(tallChapters.Count == 8 && tallChapters[7].worldBound.yMax < UI.Q("BottomNav").worldBound.yMin, "Tall portrait navigation overlaps the chapters");
            ScreenCapture.CaptureScreenshot(Folder + "/bolumler-1080x2340.png"); yield return new EditorWaitForSeconds(.25f);
            setSize.Invoke(null, new object[] { 1080, 1920, "Learning review 1080x1920", false });
            yield return new EditorWaitForSeconds(.45f);
            results.Add("PASS: 1080x1920 and 1080x2340 layouts, all eight chapters above the fixed navigation.");
            foreach (string screen in new[] { "ShowPlan", "ShowGuide", "ShowAchievements", "ShowSettings", "ShowMistakes" })
            {
                Invoke(screen); yield return new EditorWaitForSeconds(0.45f); Check(UI.Q<ScrollView>("Body").childCount > 0, "Empty " + screen);
                if (screen == "ShowGuide" || screen == "ShowAchievements")
                {
                    ScreenCapture.CaptureScreenshot(Folder + (screen == "ShowGuide" ? "/rehber.png" : "/basarimlar.png"));
                    yield return new EditorWaitForSeconds(.2f);
                }
            }
            Invoke("ShowPlan"); UI.Q<TextField>("Plan_meetingPoint").value = "Test buluşma alanı";
            UI.Q<Toggle>("Check_bag").value = true; Press("Planımı kaydet");
            Check(LearningProgress.Current.Data.Active.Plan("meetingPoint").value == "Test buluşma alanı", "Plan input failed");
            results.Add("PASS: plan inputs, checklist, guide, achievements, audio settings and mistake review.");
            App.ShowTab("education");
            Check(UI.Q<Button>("Map_child-0") != null, "Fresh child profile did not start on the learning map");
            Check(UI.Q<Label>("GoalTitle").text == "İlk Ders" && UI.Q<Label>("GoalRemaining").text == "1 ders kaldı", "Fresh map goal did not point to the first lesson");
            Press("Map_child-0"); yield return new EditorWaitForSeconds(0.55f);
            ScreenCapture.CaptureScreenshot(Folder + "/ders-onizleme.png"); yield return new EditorWaitForSeconds(.2f);
            Press("Derse başla"); yield return new EditorWaitForSeconds(.55f);
            Press("LessonSettings"); Check(UI.Q("ReminderHour") != null, "Lesson settings did not open");
            Press("CloseLessonSettings"); Check(App.CurrentCourseId == "child-0" && UI.Q<Button>("ContinueLesson") != null, "Closing settings interrupted the lesson");
            CheckLessonLayout("child lesson");
            ScreenCapture.CaptureScreenshot(Folder + "/ders-karti.png"); yield return new EditorWaitForSeconds(.2f);
            Press("ContinueLesson"); yield return new EditorWaitForSeconds(0.1f);
            Press("Answer_1"); Press("CheckAnswer"); yield return new EditorWaitForSeconds(0.1f);
            Check(App.ActiveProfile.resumeMistakes == 1, "Wrong answer did not persist");
            Press("Tekrar dene"); yield return new EditorWaitForSeconds(0.1f);
            ScreenCapture.CaptureScreenshot(Folder + "/lesson.png");
            SceneManager.LoadScene(LearningGameBridge.SceneName); yield return new EditorWaitForSeconds(0.3f);
            opening = WaitForApp(); while (opening.MoveNext()) yield return opening.Current;
            Press("Map_child-0"); yield return new EditorWaitForSeconds(0.1f);
            Check((int)Field("exerciseIndex") == 1, "Lesson checkpoint not restored");
            while (App.CurrentCourseId != null)
            {
                var c = (LearningCourse)Field("course"); var exercise = c.exercises[(int)Field("exerciseIndex")];
                if (exercise.kind == "info") Press("ContinueLesson");
                else { Press("Answer_" + Array.FindIndex(exercise.choices, e => e.correct)); Press("CheckAnswer"); Press("NextExercise"); }
                yield return new EditorWaitForSeconds(0.1f);
            }
            Check(App.ActiveProfile.completed.Contains("child-0") && App.ActiveProfile.xp == 30, "Lesson completion failed");
            Check(App.ActiveProfile.badges.Any(b => b.id == "edu-first" && !b.seen && b.earnedAt > 0), "First lesson badge missing");
            Check(App.ActiveProfile.courseScores.Single(s => s.id == "child-0").best > 0, "Lesson points not saved");
            yield return new EditorWaitForSeconds(.55f); CheckLessonLayout("lesson reward");
            CheckBadgeNotice("İlk Ders");
            ScreenCapture.CaptureScreenshot(Folder + "/rozet-bildirimi.png"); yield return new EditorWaitForSeconds(.2f);
            ScreenCapture.CaptureScreenshot(Folder + "/ders-sonucu.png"); yield return new EditorWaitForSeconds(.2f);
            results.Add("PASS: lesson wrong answer, feedback, restart checkpoint, completion and next-unit unlock.");
            Press("FinishLesson"); yield return new EditorWaitForSeconds(.12f);
            CheckBadgeNotice("İlk Ders");
            Check(UI.Q<Label>("GoalTitle").text == "Ateş Serisi" && UI.Q<Label>("GoalRemaining").text == "2 gün kaldı", "Map goal did not advance after the lesson");
            Press("OpenHeaderMenu"); Press("ModeSwitch"); yield return new EditorWaitForSeconds(0.1f);
            Check(App.ActiveProfile.adult && App.CurrentCourseId == "adult-0", "Adult reader did not open on the first article");
            yield return new EditorWaitForSeconds(.55f);
            CheckLessonLayout("adult reader");
            ScreenCapture.CaptureScreenshot(Folder + "/adult.png");
            yield return new EditorWaitForSeconds(0.15f);
            App.StartCourse("adult-0"); Press("ContinueLesson");
            Check(App.ActiveProfile.completed.Contains("adult-0") && App.CurrentCourseId == "adult-1", "Adult article progress or next page missing");
            Press("LeaveLesson"); yield return new EditorWaitForSeconds(.5f);
            Check(UI.Q<Button>("Çocukların öğrenme durumu") != null && UI.Q<Button>("Hazırlık planım") != null, "Adult profile shortcuts unavailable");
            ScreenCapture.CaptureScreenshot(Folder + "/yetiskin-profil.png"); yield return new EditorWaitForSeconds(.2f);
            Press("ProfileGames"); Check(UI.Q<Button>("Play_Yan Yana") != null, "Adult profile did not open games");
            App.ActiveProfile.adult = false;
            results.Add("PASS: adult mode and original adult lesson content.");
            App.ShowTab("games");
            Check(!UI.Q<Button>("Play_" + App.Catalog.Levels(false)[1].title).enabledInHierarchy, "Second game was open before first game");
            foreach (var definition in App.Catalog.levels)
            {
                App.ActiveProfile.adult = definition.adult;
                App.ShowTab("games"); Press("Play_" + definition.title);
                if (UI.Q<Button>("BeginRound") != null)
                {
                    if (definition.type == "bag" && !definition.adult) {
                        yield return new EditorWaitForSeconds(.65f); ScreenCapture.CaptureScreenshot(Folder + "/canta-baslangic.png"); yield return new EditorWaitForSeconds(.2f);
                    }
                    Press("BeginRound");
                }
                yield return new EditorWaitForSeconds(0.15f);
                var level = (LearningLevel)Field("miniLevel");
                ScreenCapture.CaptureScreenshot(Folder + (level.adult ? "/mini-adult-" : "/mini-") + level.type + ".png");
                yield return new EditorWaitForSeconds(0.15f);
                if (level.type == "bag")
                {
                    int firstTap = 0;
                    if (!level.adult)
                    {
                        var tile = UI.Q<Button>("Tile_" + level.correctItems[0]); var drop = UI.Q("Drop");
                        Check(drop != null && drop.worldBound.yMax <= UI.worldBound.yMax, "Bag drop area outside portrait");
                        var evt = new Event { type = EventType.MouseDown, button = 0, mousePosition = tile.worldBound.center };
                        using (var down = PointerDownEvent.GetPooled(evt)) { down.target = tile; tile.SendEvent(down); }
                        evt.type = EventType.MouseDrag; evt.mousePosition = drop.worldBound.center;
                        using (var move = PointerMoveEvent.GetPooled(evt)) { move.target = tile; tile.SendEvent(move); }
                        evt.type = EventType.MouseUp;
                        using (var up = PointerUpEvent.GetPooled(evt)) { up.target = tile; tile.SendEvent(up); }
                        Check((int)Field("miniDone") == 1 && !tile.enabledInHierarchy, "Dragging into the bag did not score exactly one item");
                        firstTap = 1; results.Add("PASS: an item dragged from the shelf into the bag scores once, remaining items accept taps.");
                    }
                    foreach (string id in level.correctItems.Skip(firstTap)) Press("Tile_" + id);
                }
                if (level.type == "sort") foreach (string id in level.items) { Press("Tile_" + id); Press(level.packItems.Contains(id) ? "Çantaya koy" : "Dışarıda bırak"); }
                if (level.type == "match") foreach (var target in level.targets) { Press("Tile_" + target.accepts); Press(target.label); }
                if (level.type == "danger") foreach (var target in level.actions.Where(a => a.dangerous)) Press("Tile_" + target.id);
                if (level.type == "sequence") foreach (var round in level.rounds) SolveOrder(round);
                if (level.type == "quiz") foreach (var question in level.questions)
                {
                    Press("MiniChoice_" + Array.FindIndex(question.choices, c => c.correct));
                }
                if (level.type == "memory")
                {
                    // Observe actual lit pads; then replay that sequence through the buttons.
                    var observed = new List<string>(); string prior = "";
                    while ((bool)Field("memoryWatching"))
                    {
                        var lit = UI.Query<Button>(className: "memory-lit").First();
                        string id = lit?.name;
                        if (id != null && id != prior) observed.Add(id);
                        prior = id; yield return null;
                    }
                    Check(observed.Count == level.sequenceLength, "Memory sequence not presented");
                    foreach (string id in observed) Press(id);
                }
                if (level.type == "catch")
                {
                    var catching = CatchRound(level);
                    while (catching.MoveNext()) yield return catching.Current;
                }
                Check(App.ActiveProfile.results.Any(r => r.id == level.SaveId), "Mini-game failed: " + level.type);
                Check(UI.Q<Label>("ResultScore").text == App.ActiveProfile.results.Single(r => r.id == level.SaveId).score.ToString(), "Result score not saved");
                if (level.type == "bag" && !level.adult)
                {
                    Check(UI.Q<Button>("NextMiniGame") != null && UI.Q("NewBadges") != null, "Missing unlock or badge banner");
                    var captureFolder = Environment.GetEnvironmentVariable("DEPREM_LEARNING_MOTION_DIR");
                    IVisualElementScheduledItem capture = null;
                    if (!string.IsNullOrEmpty(captureFolder))
                    {
                        Directory.CreateDirectory(captureFolder);
                        double started = Time.realtimeSinceStartupAsDouble;
                        capture = UI.schedule.Execute(() => {
                            long elapsed = (long)((Time.realtimeSinceStartupAsDouble - started) * 1000);
                            ScreenCapture.CaptureScreenshot(Path.Combine(captureFolder, elapsed.ToString("D5") + ".png"));
                        }).Every(80);
                    }
                    yield return new EditorWaitForSeconds(0.95f);
                    Check(UI.Q("Star2").resolvedStyle.opacity > .95f, "Last earned star did not appear");
                    Check(UI.Q("ResultScore").worldBound.xMin >= 0 && UI.Q("AccuracyBonus").worldBound.xMax <= UI.worldBound.xMax, "Reward does not fit portrait");
                    ScreenCapture.CaptureScreenshot(Folder + "/oyun-sonucu.png");
                    yield return new EditorWaitForSeconds(1.2f);
                    Check(UI.Q("BadgeCelebration") == null && UI.Q("ModalLayer").resolvedStyle.display == DisplayStyle.None, "An achievement interrupted the result screen");
                    double badgeDeadline = EditorApplication.timeSinceStartup + 8;
                    while (UI.Q<Label>("NoticeTitle").text != "Çanta Hazır" && EditorApplication.timeSinceStartup < badgeDeadline) yield return null;
                    yield return new EditorWaitForSeconds(.3f);
                    CheckBadgeNotice("Çanta Hazır");
                    Press("ViewEarnedBadges"); yield return new EditorWaitForSeconds(.35f);
                    Check(UI.Q("BadgeCelebration") != null, "Missing badge celebration");
                    ScreenCapture.CaptureScreenshot(Folder + "/yeni-rozet.png");
                    yield return new EditorWaitForSeconds(.2f);
                    capture?.Pause();
                    while (UI.Q<Button>("ContinueBadge") != null) Press("ContinueBadge");
                    Press("NextMiniGame"); Check(UI.Q("RoundIntro") != null, "Next game did not open");
                    results.Add("PASS: queued game awards, uninterrupted result, on-demand badge details and next game.");
                }
                results.Add("PASS: " + level.SaveId + " completes via its UI.");
                yield return new EditorWaitForSeconds(0.1f);
            }
            App.ActiveProfile.adult = false;
            var parity = ProfileParity();
            while (parity.MoveNext()) yield return parity.Current;
            var navigationReview = VerifyGameNavigation();
            while (navigationReview.MoveNext()) yield return navigationReview.Current;
            App.ShowTab("education"); results.Add("COMPLETE");
        }

        private static IEnumerator VerifyGameNavigation()
        {
            var completed = App.ActiveProfile.completed.ToArray();
            App.ActiveProfile.adult = false;
            App.ActiveProfile.useLessonMap = true;
            App.ShowTab("education");
            yield return new EditorWaitForSeconds(.2f);
            var firstCity = UI.Q<Button>("Visit_Girne");
            var lastCity = UI.Q<Button>("Visit_Lefke");
            Check(firstCity != null && lastCity != null, "Missing city navigation");
            Press(lastCity.name);
            yield return null;
            Check(lastCity.ClassListContains("city-selected") && !firstCity.ClassListContains("city-selected"), "Scrolling did not select the last city");
            Press(firstCity.name);
            yield return null;
            Check(firstCity.ClassListContains("city-selected") && !lastCity.ClassListContains("city-selected"), "Scrolling back did not select the first city");

            App.ShowTab("games");
            var nextWave = UI.Q<Button>("Play_Sonraki Dalga");
            Check(nextWave != null && new[] { "Yan Yana", "Eşik", "Kâğıt Üstünde", "Yeniden Yaz" }
                .All(title => UI.Q<Button>("Play_" + title)?.parent == nextWave.parent), "Supplementary games do not share one list");
            Check(UI.Q<Button>("Play_Acil Rota") == null, "Acil Rota is still visible");
            Press("OpenOnlinePlay");
            Check(UI.Q<Button>("QuizHome").ClassListContains("game-home-button"), "Quiz lacks a home icon");
            Press("QuizHome");
            Check(App.CurrentTab == "games" && UI.Q<Button>("OpenOnlinePlay") != null, "Quiz home did not open the game list");
            var firstLevel = App.Catalog.Levels(App.ActiveProfile.adult)[0];
            Press("Play_" + firstLevel.title);
            if (UI.Q<Button>("BeginRound") != null) Press("BeginRound");
            yield return null;
            var miniHome = UI.Q<Button>("MiniBack");
            Check(miniHome.ClassListContains("game-home-button") && miniHome.worldBound.center.x > UI.worldBound.center.x,
                "Mini-game lacks a top-right home icon");
            Press("MiniBack"); Press("LeaveMiniGame");
            Check(UI.Q<Button>("Play_" + firstLevel.title) != null, "Mini-game home did not open the game list");

            foreach (var (title, route) in new[] { ("Yan Yana", "adventure"), ("Eşik", "esik"), ("Sonraki Dalga", "next-wave") })
            {
                Press("Play_" + title);
                var bridge = LearningGameBridge.Instance;
                var overlay = bridge.GetComponent<UIDocument>().rootVisualElement;
                if (route == "adventure")
                {
                    yield return null;
                    var coverHome = overlay.Q<Button>("AdventureBack");
                    Check(coverHome.ClassListContains("game-home-button") && coverHome.worldBound.center.x > overlay.worldBound.center.x,
                        "Adventure cover lacks a top-right home icon");
                    StartAdventureFromCover();
                }
                Check(LearningGameBridge.Instance.IsLoading, "Scene transition did not start");
                while (bridge.IsLoading) yield return null;
                Check(SceneManager.GetActiveScene().name == LearningGameBridge.RouteScene(route), "Wrong scene: " + route);
                yield return new EditorWaitForSeconds(.3f);
                var home = overlay.Q<Button>("ReturnToLearning");
                Check(home.resolvedStyle.display == DisplayStyle.Flex && home.ClassListContains("game-home-button") &&
                    home.worldBound.yMin < overlay.worldBound.height * .15f, "Missing top home button: " + route);
                if (route == "esik")
                {
                    var chapter = EsikIntegrationQA.StartChapter("EarthquakeHome");
                    while (chapter.MoveNext()) yield return chapter.Current;
                    EsikIntegrationQA.CheckPhoneJoystick();
                    results.Add("PASS: Eşik joystick analog, diagonal, second touch and release.");
                }
                else if (route == "next-wave")
                {
                    UnityEngine.Object.FindFirstObjectByType<CivilGameJam.Menu.MainMenuController>().PlayGame();
                    double deadline = EditorApplication.timeSinceStartup + 30;
                    while (SceneManager.GetActiveScene().name != "NextWaveCards" && EditorApplication.timeSinceStartup < deadline)
                        yield return null;
                    Check(SceneManager.GetActiveScene().name == "NextWaveCards", "Next Wave cards did not open");
                    yield return null;
                    Check(home.resolvedStyle.display == DisplayStyle.Flex, "The home button disappeared in Next Wave gameplay");
                }
                Click.Invoke(home.clickable, new object[] { null, 0 });
                Check(Time.timeScale == 0, "Return confirmation did not pause 3D game");
                Click.Invoke(overlay.Q<Button>("ConfirmReturnToLearning").clickable, new object[] { null, 0 });
                while (bridge.IsLoading) yield return null;
                var opening = WaitForApp(); while (opening.MoveNext()) yield return opening.Current;
                Check(App.CurrentTab == "games" && completed.SequenceEqual(App.ActiveProfile.completed), "Return lost the game list or progress");
                Check(Time.timeScale == 1, "Return left application paused");
                results.Add("PASS: " + title + " launches and returns through its home button.");
            }
            results.Add("PASS: City navigation, unified games list and mini-game/quiz home buttons.");
        }

        private static IEnumerator VerifyQuizRoom()
        {
            string endpoint = Environment.GetEnvironmentVariable("DEPREM_QUIZ_REVIEW_URL");
            Check(((LearningOnlineClient)Field("online")).SetEndpoint(endpoint), "Invalid quiz test endpoint");
            App.ShowTab("games");
            Press("OpenOnlinePlay");
            Check(UI.Q<Button>("QuizOpenRoom") != null && UI.Q<Button>("QuizJoinCode") != null &&
                UI.Q("RaceApprovalCode") == null, "The quiz entry must open directly");
            Press("QuizJoinCode");
            UI.Q<TextField>("QuizCode").value = "bad";
            Press("QuizJoin");
            Check(UI.Q<Label>("QuizStatus").text.Contains("Sekiz"), "The room code is not validated");
            Press("QuizBack");
            Press("QuizOpenRoom");
            double deadline = EditorApplication.timeSinceStartup + 8;
            while (UI.Q<DropdownField>("QuizCategory") == null && EditorApplication.timeSinceStartup < deadline) yield return null;
            Check(UI.Q<DropdownField>("QuizCategory")?.choices.Count == 4, "The server categories did not load");
            Press("QuizModeHosted");
            Press("QuizCreate");
            deadline = EditorApplication.timeSinceStartup + 8;
            while (UI.Q<Label>("QuizRoomCode") == null && EditorApplication.timeSinceStartup < deadline) yield return null;
            string code = UI.Q<Label>("QuizRoomCode")?.text.Replace("-", "");
            Check(code?.Length == 8 && !UI.Q<Button>("QuizStart").enabledSelf, "No hosted lobby or quorum guard");
            ScreenCapture.CaptureScreenshot(Folder + "/quiz-hosted-lobby.png");
            string path = endpoint + "/v1/quiz/rooms/" + code;
            var peers = new[] { Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                                Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N") };
            foreach (string member in peers)
            {
                foreach (string action in new[] { "join", "ready" })
                {
                    using var request = new UnityEngine.Networking.UnityWebRequest(path + "/" + action, "POST")
                    {
                        downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer(),
                        uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(
                            action == "ready" ? "{\"ready\":true}" : "{}")),
                        timeout = 8
                    };
                    request.SetRequestHeader("Authorization", "Bearer " + member);
                    request.SetRequestHeader("Content-Type", "application/json");
                    var sending = request.SendWebRequest();
                    while (!sending.isDone) yield return null;
                    Check(request.result == UnityEngine.Networking.UnityWebRequest.Result.Success, "Quiz test player could not " + action);
                }
            }
            deadline = EditorApplication.timeSinceStartup + 8;
            while (!UI.Q<Button>("QuizStart").enabledSelf && EditorApplication.timeSinceStartup < deadline) yield return null;
            Check(UI.Q<Label>("QuizVotes").text.Contains("2 / 2"), "Both players did not count toward quorum");
            Press("QuizStart");
            deadline = EditorApplication.timeSinceStartup + 10;
            while (UI.Q<Label>("QuizPrompt") == null && EditorApplication.timeSinceStartup < deadline) yield return null;
            Check(UI.Q<Label>("QuizPrompt") != null && UI.Q<Button>("QuizAnswer_2") != null, "The question and its three options did not appear");
            ScreenCapture.CaptureScreenshot(Folder + "/quiz-hosted-question.png");
            yield return new EditorWaitForSeconds(.5f);
            results.Add("PASS: direct quiz room entry, code validation, four server categories, hosted lobby, two-player quorum, and three-choice question.");
            Press("QuizLeave");
            Press("Ayrıl");
            Check(UI.Q<Button>("QuizOpenRoom") != null && UI.Q<Label>("QuizRoomCode") == null,
                "Leaving must return to the quiz menu before the server responds");
            results.Add("PASS: leaving a room returns to the quiz menu immediately.");
        }

        private static IEnumerator VerifyAppPages()
        {
            string captures = Folder + "/app-theme-review/";
            var art = App.Catalog.art.ToDictionary(entry => entry.key, entry => entry.resource);
            var lessonKeys = App.Catalog.courses.Select(c => c.icon).Concat(App.Catalog.courses
                .SelectMany(c => c.exercises).SelectMany(e => e.choices).Select(c => c.icon));
            foreach (var key in lessonKeys.Where(k => !string.IsNullOrEmpty(k)).Distinct())
                Check(art.TryGetValue(key, out var path) && Resources.Load<Texture2D>(path) != null, "Missing lesson illustration " + key);
            foreach (bool adult in new[] { false, true })
            {
                App.ActiveProfile.adult = adult;
                string mode = adult ? "yetiskin" : "cocuk";
                App.ShowTab("games");
                yield return new EditorWaitForSeconds(.45f);
                var cards = UI.Query<Button>(className: "chapter-game").ToList();
                var levels = App.Catalog.Levels(adult);
                Check(cards.Count == levels.Length && levels.Length == 8, "Missing game card in " + mode);
                foreach (var level in levels)
                {
                    var card = UI.Q<Button>("Play_" + level.title);
                    Check(card.Q<Image>().image == Resources.Load<Texture2D>(art[level.previewTextureKey]), "Incorrect game cover " + level.title);
                    Check((card.Q(className: "level-lock").resolvedStyle.display == DisplayStyle.None) == card.enabledInHierarchy, "Incorrect lock on " + level.title);
                }
                ScreenCapture.CaptureScreenshot(captures + mode + "-oyunlar.png");
                yield return new EditorWaitForSeconds(.2f);
                foreach (var title in new[]{"Yan Yana", "Eşik", "Sonraki Dalga", "Kâğıt Üstünde", "Yeniden Yaz"})
                    Check(UI.Q<Button>("Play_" + title) != null, "Missing adventure in the game list: " + title);
                foreach (var title in new[]{"Acil Rota", "Yardım Masası", "Sarsıntı Atölyesi", "Sel Nöbeti"})
                    Check(UI.Q<Button>("Play_" + title) == null, "Removed game is still in the game list: " + title);
                App.ShowTab("profile"); Invoke("ShowSettings");
                yield return new EditorWaitForSeconds(.45f);
                var reminder = UI.Q<Toggle>("DailyReminder");
                bool before = reminder.value;
                reminder.value = !before;
                Check(UI.Q("ReminderHour").enabledInHierarchy == !before, "Reminder change not reflected");
                reminder.value = before;
                var mark = reminder.Q(className: "unity-toggle__checkmark");
                Check(mark.resolvedStyle.display != DisplayStyle.None && mark.worldBound.width >= 20, "Preferences checkmark hidden");
                ScreenCapture.CaptureScreenshot(captures + mode + "-ayarlar.png");
                yield return new EditorWaitForSeconds(.2f);
                Press("AboutApp"); yield return new EditorWaitForSeconds(.4f);
                var about = UI.Q<ScrollView>("AboutLinks");
                Check(about.Q<Image>(className: "institution-logo").image != null && about.worldBound.height > 100, "Missing institution or About links");
                Check(UI.Q<Button>("Kapat").worldBound.yMax <= UI.worldBound.yMax + 1, "About close button outside viewport");
                Press("Kapat"); Press("PrivacyPolicy");
                Check(UI.Q(className: "paragraph") != null && UI.Q<Button>("Geri dön") != null, "Privacy document or back action absent");
                App.ShowTab("profile"); Invoke("ShowGuide");
                var guides = App.Catalog.guides.Where(g => g.adult == adult).ToArray();
                for (int i = 0; i < guides.Length; ++i)
                {
                    var guide = guides[i];
                    var image = UI.Q<Image>(className: "guide-item");
                    Check(!string.IsNullOrEmpty(guide.iconKey) && image.image == Resources.Load<Texture2D>(art[guide.iconKey]) && image.image != null, "Guide art missing " + guide.title);
                    Check(UI.Query<Button>().ToList().Count(b => b.text == "Dinle") == 1, "Guide must have a single listen action");
                    if (i == (adult ? 7 : 0))
                    {
                        yield return new EditorWaitForSeconds(.45f);
                        ScreenCapture.CaptureScreenshot(captures + mode + "-rehber.png");
                        yield return new EditorWaitForSeconds(.2f);
                    }
                    if (i + 1 < guides.Length) Press("GuideNext");
                }
                Invoke("ShowAchievements");
                yield return new EditorWaitForSeconds(.45f);
                Check(UI.Query(className: "album-medal").ToList().All(m => m.Q<Image>()?.image != null), "Album contains an empty badge");
                ScreenCapture.CaptureScreenshot(captures + mode + "-rozetler.png");
                yield return new EditorWaitForSeconds(.2f);
                Invoke("ShowPlan");
                Check(UI.Q<TextField>("Plan_meetingPoint") != null, "Meeting place missing from plan");
                App.ShowTab("family");
                Check(UI.Q("PracticeCode") != null && UI.Q("RaceApprovalCode") == null, "The local friend list must open independently of online race consent");
                Press("OnlineTab_play"); Check(UI.Q("RaceApprovalCode") != null, "Race permission must be available from the race tab");
                Press("OnlineTab_friends");
                Press("LocalChallenges");
                Check(UI.Q<ScrollView>("Body").childCount > 1, "Local challenges page empty");
                if (adult)
                {
                    Invoke("ShowParentEntry");
                    Check(UI.Q<TextField>("ParentEmail") != null, "Parent connection form missing");
                }
                else typeof(LearningAppController).GetMethod("ShowChildConnection", Private).Invoke(App, new object[] { false });
                yield return new EditorWaitForSeconds(.4f);
                ScreenCapture.CaptureScreenshot(captures + mode + "-veli.png");
                yield return new EditorWaitForSeconds(.2f);
                results.Add("PASS: " + mode + " game covers and locks, settings, About, privacy, " + guides.Length + " illustrated guide pages, album, plan, local practice and family entry.");
            }
            App.ActiveProfile.adult = false;
        }

        private static IEnumerator VerifyBagGame()
        {
            string captures = Path.Combine(Folder, "bag-review");
            Directory.CreateDirectory(captures);
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            var safe = UI.Q("SafeArea");
            void Drag(Button tile, Vector2 to, bool cancel = false)
            {
                var evt = new Event { type = EventType.MouseDown, button = 0, mousePosition = tile.worldBound.center };
                using (var down = PointerDownEvent.GetPooled(evt)) { down.target = tile; tile.SendEvent(down); }
                evt.type = EventType.MouseDrag; evt.mousePosition = to;
                using (var move = PointerMoveEvent.GetPooled(evt)) { move.target = tile; tile.SendEvent(move); }
                Check(UI.Q<Image>("BagDragImage").image == tile.Q<Image>().image && tile.ClassListContains("kit-dragging"), "Dragged illustration missing");
                if (cancel)
                {
                    using (var lost = PointerCancelEvent.GetPooled(evt)) { lost.target = tile; tile.SendEvent(lost); }
                }
                evt.type = EventType.MouseUp;
                using (var up = PointerUpEvent.GetPooled(evt)) { up.target = tile; tile.SendEvent(up); }
                Check(UI.Q<Image>("BagDragImage").image == null && !tile.ClassListContains("kit-dragging"), "Drag left an illustration floating");
            }
            foreach (var size in new[] { new Vector2Int(750, 1334), new Vector2Int(1080, 2340), new Vector2Int(1536, 2048), new Vector2Int(1080, 1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Bag review " + size, false });
                double deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Bag resolution mismatch " + size);
                safe.style.paddingTop = size.x == 1536 ? 18 : 0;
                safe.style.paddingBottom = size.x == 1536 ? 14 : 0;
                foreach (bool adult in new[] { false, true })
                {
                    App.ActiveProfile.adult = adult;
                    var definition = App.Catalog.Levels(adult)[0];
                    App.ShowTab("games"); Press("Play_" + definition.title);
                    yield return new EditorWaitForSeconds(.35f);
                    Check(UI.Q(className: "kit-example-bag").resolvedStyle.backgroundImage.texture != null, "Intro illustration missing");
                    if (!adult && size.x == 750) ScreenCapture.CaptureScreenshot(captures + "/canta-baslangic.png");
                    yield return null; Press("BeginRound"); yield return new EditorWaitForSeconds(.35f);
                    var level = (LearningLevel)Field("miniLevel");
                    var area = safe.LocalToWorld(safe.contentRect);
                    void Fits(VisualElement element)
                    {
                        var r = element.worldBound;
                        Check(r.width > 1 && r.height > 1 && r.xMin >= area.xMin - 1 && r.yMin >= area.yMin - 1 &&
                            r.xMax <= area.xMax + 1 && r.yMax <= area.yMax + 1, element.name + " outside safe area at " + size + ": " + r + ", " + area);
                    }
                    var board = UI.Q("BagBoard"); var target = board.Q("Drop");
                    Check(UI.Q("Body").resolvedStyle.display == DisplayStyle.None && target.Q("BagArt").resolvedStyle.backgroundImage.texture != null, "Full-screen bag artwork unavailable");
                    Fits(target);
                    foreach (var name in new[] { "MiniBack", "RestartRound", "RoundClock", "MiniHelp", "BagListen", "BagCount" }) Fits(board.Q(name));
                    var tiles = board.Query<Button>(className: "kit-tile").ToList();
                    Check(tiles.Count == (adult ? 12 : 10), "Missing choices");
                    foreach (var tile in tiles)
                    {
                        Fits(tile);
                        var hit = UI.panel.Pick(tile.worldBound.center);
                        var label = tile.Q<Label>("ItemName");
                        Check((hit == tile || tile.Contains(hit)) && tile.worldBound.height >= 44 && tile.Q<Image>().image != null && !label.isElided, "Unreachable or unreadable " + tile.name + " at " + size);
                    }
                    var origin = target.worldBound;
                    using (var wheel = WheelEvent.GetPooled(new Event { type = EventType.ScrollWheel, delta = new Vector2(0,8), mousePosition = origin.center }))
                    { wheel.target = target; target.SendEvent(wheel); }
                    SwipeUp(target);
                    yield return null; Check(target.worldBound == origin, "The bag scrolled");
                    var first = board.Q<Button>("Tile_" + level.correctItems[0]);
                    Drag(first, board.Q("MiniBack").worldBound.center);
                    Drag(first, target.worldBound.center, true);
                    Check((int)Field("miniDone") == 0 && (int)Field("miniMistakes") == 0, "Cancelled or missed drop changed the score");
                    var wrong = level.items.First(id => !level.correctItems.Contains(id));
                    Press("Tile_" + wrong); Press("MiniHelp");
                    Check((int)Field("miniMistakes") == 1 && board.Q(className: "kit-suggested") != null && (int)Field("miniDone") == 0, "Wrong choice or hint changed progress");
                    Drag(first, target.worldBound.center);
                    Check(!first.enabledSelf && (int)Field("miniDone") == 1 && target.Q<Image>("Packed_" + level.correctItems[0]).image == first.Q<Image>().image, "Drop failed to pack the selected object exactly once");
                    Press("BagReason"); Check(UI.Q("ModalLayer").Q<Label>(className: "paragraph").text == App.Catalog.Item(level.correctItems[0]).reason, "Missing item explanation"); Press("Tamam");
                    Press("MiniBack"); yield return null;
                    double paused = (double)Field("miniSeconds");
                    yield return new EditorWaitForSeconds(.25f); Check(Math.Abs((double)Field("miniSeconds") - paused) < .02, "Exit dialog consumed game time"); Press("ResumeMiniGame");
                    var second = board.Q<Button>("Tile_" + level.correctItems[1]);
                    var tap = new Event { type = EventType.MouseDown, button = 0, mousePosition = second.worldBound.center };
                    using (var down = PointerDownEvent.GetPooled(tap)) { down.target = second; second.SendEvent(down); }
                    tap.type = EventType.MouseUp;
                    using (var up = PointerUpEvent.GetPooled(tap)) { up.target = second; second.SendEvent(up); }
                    Check((int)Field("miniDone") == 2 && !second.enabledSelf, "Physical tap did not score exactly once");
                    var third = board.Q<Button>("Tile_" + level.correctItems[2]);
                    var finger = new Touch { fingerId = 0, position = third.worldBound.center, phase = TouchPhase.Began, tapCount = 1 };
                    using (var down = PointerDownEvent.GetPooled(finger, EventModifiers.None)) { down.target = third; third.SendEvent(down); }
                    if (!adult)
                    {
                        finger.deltaPosition = target.worldBound.center - finger.position;
                        finger.position = target.worldBound.center; finger.phase = TouchPhase.Moved;
                        using var move = PointerMoveEvent.GetPooled(finger, EventModifiers.None); move.target = third; third.SendEvent(move);
                    }
                    finger.phase = TouchPhase.Ended; finger.deltaPosition = Vector2.zero;
                    using (var up = PointerUpEvent.GetPooled(finger, EventModifiers.None)) { up.target = third; third.SendEvent(up); }
                    Check((int)Field("miniDone") == 3 && !third.enabledSelf, "Touch " + (adult ? "tap" : "drop") + " failed at " + size);
                    yield return new EditorWaitForSeconds(.35f);
                    if ((!adult && (size.x == 750 || size.x == 1536)) || (adult && size.x == 1080 && size.y == 1920))
                        ScreenCapture.CaptureScreenshot(captures + "/canta-" + (adult ? "yetiskin-" : "cocuk-") + size.x + ".png");
                    yield return null;
                    foreach (var id in level.correctItems.Skip(3)) Press("Tile_" + id);
                    yield return new EditorWaitForSeconds(.65f);
                    var reward = UI.Q("BagReward");
                    Check(reward != null && reward.Query<Image>(className: "kit-packed-item").ToList().Count == level.correctItems.Length && App.ActiveProfile.results.Any(r => r.id == level.SaveId), "Completed contents or saved result missing");
                    foreach (var action in new[] { "NextMiniGame", "FinishMiniGame", "ReplayMiniGame" }) Fits(reward.Q(action));
                    if (!adult && size.x == 750)
                    {
                        ScreenCapture.CaptureScreenshot(captures + "/canta-sonuc.png"); yield return new EditorWaitForSeconds(.2f);
                        Press("ViewEarnedBadges"); Check(UI.Q("BadgeCelebration") != null, "Earned badge could not be inspected");
                        while (UI.Q<Button>("ContinueBadge") != null) Press("ContinueBadge");
                        Press("ReplayMiniGame"); Press("BeginRound"); Press("RestartRound"); Press("Baştan başla"); Press("BeginRound");
                        Check((int)Field("miniDone") == 0 && UI.Q("PackedItems").Query<Image>().ToList().Count == 0, "Restart kept contents");
                    }
                    results.Add("PASS: " + definition.SaveId + " " + size + " safe area, drag/cancel, hint, content, timing and result.");
                }
            }
            var client = App.GetComponent<LearningOnlineClient>();
            var state = typeof(LearningOnlineClient).GetProperty("State");
            var previous = client.State;
            var race = App.Catalog.Levels(true)[0].CreateRound();
            var self = new OnlinePlayer { id = "local", done = 2, mistakes = 1, accepted = race.correctItems.Take(2).ToArray() };
            var room = new OnlineRoom { id = "bag-review", seed = 42, adult = true, goal = race.correctItems.Length, round = race, players = new[] { self } };
            try
            {
                state.SetValue(client, new OnlineSnapshot { me = self, room = room });
                typeof(LearningAppController).GetMethod("BeginOnlineRound", Private).Invoke(App, new object[] { room });
                var board = UI.Q("BagBoard");
                Check(board.Q("BagRaceHud").Contains(UI.Q("OnlineRaceHud")) && board.Q<Label>("BagCount").text == "2 / 7 eşya" &&
                    board.Q("RestartRound").style.display == DisplayStyle.None, "Competition lost its race HUD or resumed count");
                Check(board.Q("PackedItems").Query<Image>().ToList().Select(i => i.name).SequenceEqual(self.accepted.Select(id => "Packed_" + id)), "Resumed objects changed places");
                foreach (var id in self.accepted) Check(!board.Q<Button>("Tile_" + id).enabledSelf && board.Q<Image>("Packed_" + id).image != null, "Resumed choice was lost");
                Press("MiniHelp");
                Check(board.Q(className: "kit-suggested") == null && (int)Field("miniDone") == 2, "Race instructions gave away a choice");
                results.Add("PASS: resumed competition restores both packed illustrations, the race HUD and its own timer.");
            }
            finally { state.SetValue(client, previous); }
        }

        private static void DragKitTile(Button tile, Vector2 to, bool cancel = false, Button over = null)
        {
            var board = UI.Q(className: "kit-board");
            var preview = board.Q<Image>("BagDragImage");
            var touch = new Touch { fingerId = 0, position = tile.worldBound.center, phase = TouchPhase.Began, tapCount = 1 };
            using (var down = PointerDownEvent.GetPooled(touch, EventModifiers.None)) { down.target = tile; tile.SendEvent(down); }
            touch.phase = TouchPhase.Moved; touch.deltaPosition = to - touch.position; touch.position = to;
            using (var move = PointerMoveEvent.GetPooled(touch, EventModifiers.None)) { move.target = tile; tile.SendEvent(move); }
            Check(preview.image == tile.Q<Image>().image && (over == null || over.ClassListContains("kit-over")), "Drag image or target missing");
            if (cancel)
            {
                touch.phase = TouchPhase.Canceled;
                using (var lost = PointerCancelEvent.GetPooled(touch, EventModifiers.None)) { lost.target = tile; tile.SendEvent(lost); }
            }
            touch.phase = TouchPhase.Ended; touch.deltaPosition = Vector2.zero;
            using (var up = PointerUpEvent.GetPooled(touch, EventModifiers.None)) { up.target = tile; tile.SendEvent(up); }
            Check(preview.image == null && board.Q(className: "kit-over") == null, "Drop highlight or image stuck");
        }

        private static IEnumerator VerifySorting()
        {
            string captures = Path.Combine(Folder, "sort-review");
            Directory.CreateDirectory(captures);
            foreach (var item in App.Catalog.items)
            {
                var art = App.Catalog.art.Single(a => a.key == item.textureKey);
                Check(art.resource == "LearningApp/FieldItems/" + item.textureKey && Resources.Load<Texture2D>(art.resource) != null,
                    "Missing field illustration for " + item.label);
            }
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            var safe = UI.Q("SafeArea");
            foreach (var size in new[] { new Vector2Int(750,1334), new Vector2Int(1080,2340), new Vector2Int(1536,2048), new Vector2Int(1080,1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Sort review " + size, false });
                double deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Sorting resolution mismatch " + size);
                safe.style.paddingTop = size.x == 1536 ? 18 : 0; safe.style.paddingBottom = size.x == 1536 ? 14 : 0;
                foreach (bool adult in new[] { false, true })
                {
                    App.ActiveProfile.adult = adult;
                    var levels = App.Catalog.Levels(adult);
                    App.ShowTab("games");
                    if (UI.Q<Button>("Play_" + levels[1].title).enabledInHierarchy) Press("Play_" + levels[1].title);
                    else
                    {
                        Press("Play_" + levels[0].title); Press("BeginRound");
                        foreach (string id in ((LearningLevel)Field("miniLevel")).correctItems) Press("Tile_" + id);
                        Press("NextMiniGame");
                    }
                    yield return new EditorWaitForSeconds(.36f);
                    var examples = UI.Q("RoundIntro").Query(className: "sort-sample-item").ToList();
                    Check(examples.Count == 2 && examples.All(v => v.resolvedStyle.backgroundImage.texture != null), "Intro objects missing");
                    if (size.y == 1920 && !adult) { ScreenCapture.CaptureScreenshot(captures + "/ayirma-baslangic.png"); yield return null; }
                    Press("BeginRound"); yield return new EditorWaitForSeconds(.36f);
                    var board = UI.Q("SortBoard");
                    if (size.x == 750 && !adult) { ScreenCapture.CaptureScreenshot(captures + "/ayirma-telefon.png"); yield return null; }
                    var level = (LearningLevel)Field("miniLevel");
                    var pack = board.Q<Button>("Çantaya koy"); var leave = board.Q<Button>("Dışarıda bırak");
                    var area = safe.LocalToWorld(safe.contentRect);
                    void Fits(VisualElement v)
                    {
                        var r = v.worldBound;
                        Check(r.width >= 1 && r.height >= 1 && r.xMin >= area.xMin - 1 && r.xMax <= area.xMax + 1 &&
                            r.yMin >= area.yMin - 1 && r.yMax <= area.yMax + 1, v.name + " outside " + size + ": " + r);
                    }
                    Check(UI.Q("Body").resolvedStyle.display == DisplayStyle.None && !pack.worldBound.Overlaps(leave.worldBound) &&
                        pack.Q("BagArt").resolvedStyle.backgroundImage.texture != null && leave.Q("DrawerArt").resolvedStyle.backgroundImage.texture != null, "Sorting surfaces missing");
                    var tiles = board.Query<Button>(className: "kit-tile").ToList();
                    Check(tiles.Count == (adult ? 14 : 12), "Missing sorting cards");
                    foreach (var v in tiles.Concat(new[] { pack, leave, board.Q<Button>("MiniHelp"), board.Q<Button>("MiniBack"), board.Q<Button>("RestartRound") }))
                    {
                        Fits(v); var hit = UI.panel.Pick(v.worldBound.center);
                        Check(v.worldBound.height >= 44 && (hit == v || v.Contains(hit)), "Untouchable " + v.name + " at " + size + ", bounds " + v.worldBound + ", hit " + hit?.name + " (" + hit?.GetType().Name + ")");
                    }
                    foreach (var tile in tiles) Check(!tile.Q<Label>("ItemName").isElided && tile.Q("ItemArt").worldBound.height >= 32 && tile.Q<Image>().image ==
                        Resources.Load<Texture2D>("LearningApp/FieldItems/" + App.Catalog.Item(tile.name.Substring(5)).textureKey), "Small or missing illustration or clipped label: " + tile.name + " " + tile.Q("ItemArt").worldBound + " at " + size);
                    Fits(board.Q("BagListen")); var original = pack.worldBound;
                    SwipeUp(board.Q<Label>("BagTitle")); yield return null;
                    Check(pack.worldBound == original, "Sorting board scrolled");
                    var homeIds = level.items.Except(level.packItems).ToArray();
                    var first = board.Q<Button>("Tile_" + level.packItems[0]);
                    DragKitTile(first, board.Q("MiniBack").worldBound.center);
                    Press(pack.name); Check((int)Field("miniDone") == 0 && (int)Field("miniMistakes") == 0, "Untargeted move scored");
                    Press(first.name); Press(leave.name);
                    Check((int)Field("miniMistakes") == 1 && (int)Field("miniDone") == 0 && first.ClassListContains("kit-selected") && board.Q("MiniFeedback").ClassListContains("kit-retry"), "Wrong placement was accepted or selection lost");
                    Press("MiniHelp"); Check(pack.ClassListContains("kit-suggested"), "Hint pointed to the wrong destination");
                    Press(pack.name); Press(pack.name);
                    Check(!first.enabledSelf && (int)Field("miniDone") == 1 && pack.Q<Image>("Packed_" + level.packItems[0]).image == first.Q<Image>().image, "Tap placement failed or scored twice");
                    Press("BagReason"); Press("Tamam");
                    DragKitTile(board.Q<Button>("Tile_" + homeIds[0]), leave.worldBound.center, over: leave);
                    DragKitTile(board.Q<Button>("Tile_" + level.packItems[1]), pack.worldBound.center, over: pack);
                    Press("Tile_" + homeIds[1]); Press(leave.name);
                    Check(leave.Query<Image>(className: "kit-packed-item").ToList().Count == 2 && (int)Field("miniDone") == 4, "Sorted items failed to persist");
                    Press("MiniBack");
                    if (size.y == 1920 && !adult)
                    {
                        double until = EditorApplication.timeSinceStartup + 22;
                        while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < until) yield return null;
                    }
                    Press("ResumeMiniGame");
                    Press("Tile_" + level.packItems[2]); yield return new EditorWaitForSeconds(.35f);
                    if ((size.y == 1920 && !adult) || (size.x == 1536 && adult))
                    { ScreenCapture.CaptureScreenshot(captures + (adult ? "/ayirma-tablet.png" : "/ayirma-oyun.png")); yield return new EditorWaitForSeconds(.2f); }
                    foreach (string id in level.items)
                    {
                        if (!board.Q<Button>("Tile_" + id).enabledSelf) continue;
                        Press("Tile_" + id); Press(level.packItems.Contains(id) ? pack.name : leave.name);
                    }
                    yield return new EditorWaitForSeconds(.65f);
                    var result = UI.Q("BagReward");
                    Check(result != null && result.Query<Image>(className: "kit-packed-item").ToList().Count == level.items.Length, "Result lost sorted items");
                    var bin = result.Q<Button>("Dışarıda bırak");
                    Check(!bin.enabledInHierarchy && bin.resolvedStyle.opacity >= .99f && bin.parent.resolvedStyle.opacity >= .99f, "Result art appears disabled");
                    foreach (var id in homeIds) Check(result.Q("DrawerItems").Q<Image>("Packed_" + id) != null, "Result misplaced " + id);
                    Check(App.ActiveProfile.results.Any(r => r.id == level.SaveId), "Score missing");
                    foreach (var name in new[] { "ResultArt", "NextMiniGame", "FinishMiniGame", "ReplayMiniGame" }) Fits(result.Q(name));
                    if (size.y == 1920 && !adult) { ScreenCapture.CaptureScreenshot(captures + "/ayirma-sonuc.png"); yield return new EditorWaitForSeconds(.2f); }
                    results.Add("PASS: " + level.SaveId + " " + size + " touch, both destinations, retry, hint, artwork, result and safe area.");
                }
            }
            var race = App.Catalog.Levels(true)[1].CreateRound();
            var packed = race.packItems[0]; var home = race.items.First(id => !race.packItems.Contains(id));
            var restored = new OnlinePlayer { done = 2, mistakes = 1, accepted = new[] { home, packed } };
            typeof(LearningAppController).GetMethod("BeginMiniGame", Private).Invoke(App, new object[] { race, race, 445, restored });
            var resumed = UI.Q("SortBoard");
            Check(resumed.Q("PackedItems").Q<Image>("Packed_" + packed) != null && resumed.Q("DrawerItems").Q<Image>("Packed_" + home) != null &&
                !resumed.Q<Button>("Tile_" + home).enabledSelf && resumed.Q<Label>("BagCount").text == "2 / 14 eşya", "Resumed sorting race misplaced items");
            Press("MiniHelp"); Check(resumed.Q(className: "kit-suggested") == null, "Race help gave away a destination");
            results.Add("PASS: competition restores both destinations without replaying moves.");
        }

        private static IEnumerator VerifyMatching()
        {
            var captures = Path.Combine(Folder, "match-review");
            Directory.CreateDirectory(captures);
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            var safe = UI.Q("SafeArea");
            foreach (var definition in App.Catalog.levels.Where(l => l.type == "match"))
                foreach (var pair in definition.pairPool)
                    Check(Resources.Load<Texture2D>("LearningApp/FieldUses/" + pair.itemId) != null, "Missing illustrated use: " + pair.itemId);
            foreach (var size in new[] { new Vector2Int(750,1334), new Vector2Int(1080,2340), new Vector2Int(1536,2048), new Vector2Int(1080,1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Match review " + size, false });
                double deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Matching resolution mismatch " + size);
                safe.style.paddingTop = size.x == 1536 ? 18 : 0; safe.style.paddingBottom = size.x == 1536 ? 14 : 0;
                foreach (bool adult in new[] { false, true })
                {
                    App.ActiveProfile.adult = adult;
                    var levels = App.Catalog.Levels(adult);
                    foreach (var earlier in levels.Take(2))
                        if (!App.ActiveProfile.results.Any(r => r.id == earlier.SaveId)) App.ActiveProfile.CompleteGame(earlier.SaveId, 3, 100, DateTime.Now);
                    App.ShowTab("games"); Press("Play_" + levels[2].title);
                    yield return new EditorWaitForSeconds(.4f);
                    var board = UI.Q("MatchBoard");
                    var level = (LearningLevel)Field("miniLevel");
                    var area = safe.LocalToWorld(safe.contentRect);
                    void Fits(VisualElement v)
                    {
                        var r = v.worldBound;
                        Check(r.width > 1 && r.height > 1 && r.xMin >= area.xMin - 1 && r.xMax <= area.xMax + 1 &&
                            r.yMin >= area.yMin - 1 && r.yMax <= area.yMax + 1, v.name + " exceeds " + size + ": " + r);
                    }
                    Button Row(int i) => board.Q<Button>(level.targets[i].label);
                    Button Tile(int i) => board.Q<Button>("Tile_" + level.targets[i].accepts);
                    Check(board.Query<Button>(className: "match-pair").ToList().Count == (adult ? 5 : 4) &&
                        UI.Q("RoundIntro") == null && UI.Q("Body").resolvedStyle.display == DisplayStyle.None, "Matching board missing");
                    for (int i = 0; i < level.targets.Length; i++)
                    {
                        var tile = Tile(i); var row = Row(i); var target = level.targets[i];
                        foreach (var b in new[] { tile, row })
                        {
                            Fits(b);
                            var hit = UI.panel.Pick(b.worldBound.center);
                            Check(b.worldBound.width >= 44 && b.worldBound.height >= 44 && (hit == b || b.Contains(hit)), "Untouchable " + b.name + " at " + size + ": " + b.worldBound + " hit " + hit?.name);
                        }
                        Check(tile.Q<Image>().image == Resources.Load<Texture2D>("LearningApp/FieldItems/" + App.Catalog.Item(target.accepts).textureKey) &&
                            tile.Q("ItemArt").worldBound.height >= 32 && !tile.Q<Label>("ItemName").isElided, "Small or clipped item: " + target.accepts + " at " + size);
                        Check(row.Q<Image>("UseScene").image == Resources.Load<Texture2D>("LearningApp/FieldUses/" + target.accepts) &&
                            row.Q("UseScene").worldBound.height >= 32 && !row.Q<Label>("UseName").isElided, "Clipped or missing use: " + target.label);
                    }
                    foreach (var name in new[] { "MiniHelp", "MiniBack", "RestartRound", "BagListen" }) Fits(board.Q(name));
                    var bounds = Row(0).worldBound;
                    SwipeUp(board.Q<Label>("BagTitle")); yield return null; Check(Row(0).worldBound == bounds, "Matching board scrolled");
                    Press(Row(0).name); Press("MiniHelp");
                    Check(board.Q(className: "kit-suggested").name.StartsWith("Tile_"), "First hint did not highlight a remaining object");
                    DragKitTile(Tile(0), board.Q("MiniBack").worldBound.center);
                    DragKitTile(Tile(0), Row(0).worldBound.center, cancel: true, over: Row(0));
                    Check((int)Field("miniDone") == 0 && (int)Field("miniMistakes") == 0, "Cancelled or outside drop changed score");
                    Press(Tile(0).name); Press(Row(1).name);
                    Check((int)Field("miniMistakes") == 1 && Tile(0).ClassListContains("kit-selected") && Row(1).ClassListContains("match-miss"), "Retry lost selected item");
                    Press("MiniHelp"); Check(Row(0).ClassListContains("kit-suggested") && !Row(1).ClassListContains("match-miss"), "Hint did not identify the right use");
                    Press(Row(0).name);
                    Check(!Row(0).enabledSelf && !Tile(0).enabledSelf && Row(0).Q<Image>("PairedItem").image == Tile(0).Q<Image>().image, "Tap did not fill both halves");
                    Press("BagReason"); Press("Tamam");
                    Press(Tile(2).name);
                    DragKitTile(Tile(1), Row(0).worldBound.center);
                    Check((int)Field("miniDone") == 1 && (int)Field("miniMistakes") == 1, "A filled use scored twice");
                    DragKitTile(Tile(1), Row(1).worldBound.center, over: Row(1));
                    Check((int)Field("miniDone") == 2 && Row(1).Q<Image>("PairedItem").image == Tile(1).Q<Image>().image && !Tile(2).ClassListContains("kit-selected"), "Drag used the previous selection");
                    Press("MiniBack"); Press("ResumeMiniGame"); Press(Tile(2).name);
                    Check(board.Q<Label>("BagCount").text == "2 / " + level.targets.Length + " çift", "Resume lost pairs");
                    bool portrait = !adult && size.y == 1920;
                    if (portrait || (adult && size.x == 1536))
                    {
                        double until = EditorApplication.timeSinceStartup + 20;
                        while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < until) yield return null;
                        yield return new EditorWaitForSeconds(1.5f);
                        ScreenCapture.CaptureScreenshot(Path.Combine(captures, adult ? "esler-tablet.png" : "esler-oyun.png"));
                        yield return new EditorWaitForSeconds(.2f);
                    }
                    for (int i = 2; i < level.targets.Length; i++) { Press(Tile(i).name); Press(Row(i).name); }
                    yield return new EditorWaitForSeconds(.6f);
                    var result = UI.Q("BagReward");
                    Check(result != null && result.Query(className: "match-complete").ToList().Count == level.targets.Length &&
                        result.Q<Label>("ResultErrors").text == "1" && App.ActiveProfile.results.Any(r => r.id == level.SaveId), "Lost result or mistakes");
                    foreach (var target in level.targets)
                    {
                        var row = result.Q<Button>(target.label);
                        Check(row.Q<Image>("PairedItem").image != null && row.Q<Image>("UseScene").image != null &&
                            row.Q<Label>("MatchedName").text == App.Catalog.Item(target.accepts).label && row.resolvedStyle.opacity >= .99f &&
                            row.Q("PairedItem").resolvedStyle.opacity >= .99f, "Result did not show " + target.accepts);
                    }
                    foreach (var name in new[] { "ResultArt", "NextMiniGame", "FinishMiniGame", "ReplayMiniGame" }) Fits(result.Q(name));
                    if (portrait) { ScreenCapture.CaptureScreenshot(Path.Combine(captures, "esler-sonuc.png")); yield return new EditorWaitForSeconds(.2f); }
                    Press("ReplayMiniGame");
                    Check(UI.Q("MatchBoard") != null && (int)Field("miniDone") == 0 && UI.Q(className: "match-complete") == null, "Replay retained a match");
                    results.Add("PASS: " + level.SaveId + " " + size + " fits, tap and touch drag, retry, hints, correct pairs and replay.");
                }
            }
            var race = App.Catalog.Levels(true)[2].CreateRound();
            var accepted = race.targets.Take(2).Select(t => t.accepts).ToArray();
            var restored = new OnlinePlayer { done = 2, mistakes = 1, accepted = accepted };
            typeof(LearningAppController).GetMethod("BeginMiniGame", Private).Invoke(App, new object[] { race, race, 445, restored });
            var resumed = UI.Q("MatchBoard");
            Check(resumed.Q<Label>("BagCount").text == "2 / 5 çift", "Lost competition progress");
            foreach (var target in race.targets)
            {
                var row = resumed.Q<Button>(target.label); var tile = resumed.Q<Button>("Tile_" + target.accepts);
                bool filled = accepted.Contains(target.accepts);
                Check(tile.enabledSelf == !filled && row.enabledSelf == !filled && (!filled || row.Q<Image>("PairedItem").image == tile.Q<Image>().image), "Restored incorrect pair: " + target.accepts);
            }
            Press("MiniHelp"); Check(resumed.Q(className: "kit-suggested") == null, "Competition help revealed a solution");
            results.Add("PASS: resumed race restores both illustrated pairs and keeps remaining targets playable.");
        }

        private static IEnumerator VerifySafeChoice()
        {
            var captures = Path.Combine(Folder, "quiz-review");
            Directory.CreateDirectory(captures);
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            var safe = UI.Q("SafeArea");
            Texture2D Illustration(LearningChoice c) => Resources.Load<Texture2D>(App.Catalog.art.Single(a => a.key == c.icon).resource);
            foreach (var size in new[] { new Vector2Int(750,1334), new Vector2Int(1080,2340), new Vector2Int(1536,2048), new Vector2Int(1080,1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Quiz review " + size, false });
                double deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Quiz resolution mismatch " + size);
                safe.style.paddingTop = size.x == 1536 ? 18 : 0; safe.style.paddingBottom = size.x == 1536 ? 14 : 0;
                foreach (bool adult in new[] { false, true })
                {
                    App.ActiveProfile.adult = adult;
                    var levels = App.Catalog.Levels(adult);
                    foreach (var earlier in levels.Take(3))
                        if (!App.ActiveProfile.results.Any(r => r.id == earlier.SaveId)) App.ActiveProfile.CompleteGame(earlier.SaveId, 3, 100, DateTime.Now);
                    App.ShowTab("games");
                    var entry = UI.Q<Button>("Play_" + levels[3].title);
                    var preview = entry?.Q<Image>(className: "level-art");
                    Check(preview?.image != null && preview.image == Resources.Load<Texture2D>("LearningApp/FieldChoices/drop-cover-hold"), "Missing quiz illustration at game entry");
                    Press(entry.name);
                    yield return new EditorWaitForSeconds(.35f);
                    var level = (LearningLevel)Field("miniLevel"); var board = UI.Q("QuizBoard");
                    var area = safe.LocalToWorld(safe.contentRect);
                    void Fits(VisualElement v)
                    {
                        var r = v.worldBound;
                        Check(r.width > 1 && r.height > 1 && r.xMin >= area.xMin - 1 && r.xMax <= area.xMax + 1 &&
                            r.yMin >= area.yMin - 1 && r.yMax <= area.yMax + 1, v.name + " outside " + size + ": " + r);
                    }
                    void Touchable(Button b)
                    {
                        Fits(b); var hit = UI.panel.Pick(b.worldBound.center);
                        Check(b.worldBound.width >= 44 && b.worldBound.height >= 44 && (b == hit || b.Contains(hit)), "Untouchable " + b.name + " at " + size + ", bounds " + b.worldBound + ", hit " + hit?.name);
                    }
                    Check(board != null && level.questions.Length == 6 && UI.Q("Body").resolvedStyle.display == DisplayStyle.None && UI.Q("RoundIntro") == null, "Quiz did not open on its board");
                    foreach (var name in new[] { "MiniBack", "MiniHelp", "RestartRound", "BagListen" }) Fits(board.Q(name));
                    var prompt = board.Q<Label>("QuizPrompt"); var initial = prompt.worldBound;
                    SwipeUp(prompt); yield return null; Check(prompt.worldBound == initial, "Quiz scrolled");
                    const int captureIndex = 3;
                    bool phonePreview = !adult && size.y == 1920;
                    Button previousCard = null;
                    for (int i = 0; i < level.questions.Length; i++)
                    {
                        yield return new EditorWaitForSeconds(.12f);
                        var q = level.questions[i];
                        var sceneLabel = board.Q<Label>("QuizSituation");
                        Check(sceneLabel.text == q.situation && !sceneLabel.isElided && sceneLabel.worldBound.yMax <= prompt.worldBound.yMin + 1,
                            "Missing scenario before quiz question " + q.id);
                        Check(prompt.text == q.prompt && !prompt.isElided && board.Q<Label>("BagCount").text == $"Soru {i + 1} / {level.questions.Length}", "Question or count missing");
                        Fits(prompt);
                        var cards = board.Query<Button>(className: "quiz-choice").ToList();
                        Check(cards.Count == q.choices.Length && cards.All(b => b.enabledSelf), "Stale or missing choices");
                        var spoken = (string[])Field("narrationContext");
                        var lines = new[] { q.situation, q.prompt }.Concat(q.choices.Select(c => c.label)).ToArray();
                        Check(spoken.Skip(i == 0 ? 1 : 0).SequenceEqual(lines), "Spoken and visible quiz card differ");
                        if (i == 1 || i == 2) Check(q.skill != level.questions[0].skill, "Missed topic returned too early");
                        if (i == 3)
                        {
                            var first = level.questions[0];
                            Check(q.skill == first.skill && q.id != first.id && q.situation != first.situation, "Missed topic did not return in a new scenario");
                            if (!adult && size.x == 750)
                            {
                                Press("NarrationReplay");
                                var reading = VerifyPlayedLines(lines, "heard-quiz-transfer");
                                while (reading.MoveNext()) yield return reading.Current;
                            }
                        }
                        for (int k = 0; k < cards.Count; k++)
                        {
                            var b = cards[k]; var c = q.choices[k]; Touchable(b);
                            var label = b.Q<Label>("ChoiceLabel"); var scene = b.Q<Image>("ChoiceArt");
                            Check(label.text == c.label && !label.isElided && scene.image != null && scene.image == Illustration(c) &&
                                scene.worldBound.height >= 47 && (k == 0 || cards[k-1].worldBound.yMax <= b.worldBound.yMin), "Missing or overlapping choice " + c.label + " " + size);
                        }
                        if (previousCard != null)
                        {
                            Click.Invoke(previousCard.clickable, new object[] { null, 0 });
                            Check((int)Field("miniDone") == i, "Old question scored twice");
                        }
                        if (i == captureIndex && (phonePreview || adult && size.x == 1536))
                        {
                            Press("MiniBack");
                            double until = EditorApplication.timeSinceStartup + 22;
                            while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < until) yield return null;
                            Press("ResumeMiniGame"); yield return new EditorWaitForSeconds(.4f);
                            ScreenCapture.CaptureScreenshot(Path.Combine(captures, adult ? "davranis-tablet.png" : "davranis-oyun.png"));
                            yield return new EditorWaitForSeconds(.15f);
                        }
                        if (i == 0)
                        {
                            Press("MiniHelp"); Press("MiniHelp");
                            Check(cards.Count(b => !b.enabledSelf) == 1 && (int)Field("miniMistakes") == 0 && (int)Field("miniDone") == 0, "Hint awarded a move or removed both distractors");
                            var wrong = cards.Single(b => b.enabledSelf && !((LearningChoice)b.userData).correct);
                            Press(wrong.name); Click.Invoke(wrong.clickable, new object[] { null, 0 });
                            Check((int)Field("miniMistakes") == 1 && (int)Field("miniDone") == 0 && !wrong.enabledSelf && wrong.ClassListContains("quiz-missed"), "Wrong answer advanced or counted twice");
                            Press("MiniBack"); Press("ResumeMiniGame");
                        }
                        previousCard = cards.Single(b => ((LearningChoice)b.userData).correct);
                        Press(previousCard.name);
                    }
                    yield return new EditorWaitForSeconds(.65f);
                    var result = UI.Q("BagReward");
                    Check(result != null && result.Q<Label>("ResultErrors").text == "1" && App.ActiveProfile.results.Any(r => r.id == level.SaveId), "Quiz result or saved score missing");
                    foreach (var name in new[] { "ResultArt", "NextMiniGame", "ReplayMiniGame", "FinishMiniGame" }) Fits(result.Q(name));
                    if (!adult) Touchable(result.Q<Button>("StartDailyReview"));
                    else Check(result.Q("StartDailyReview") == null, "Child daily review appeared in an adult quiz");
                    for (int i = 0; i < level.questions.Length; i++)
                    {
                        var q = level.questions[i]; var correct = q.choices.Single(c => c.correct);
                        var reviewVoice = (string[])Field("narrationContext");
                        Check(reviewVoice.Skip(i == 0 ? 1 : 0).SequenceEqual(new[] { q.situation, q.prompt, correct.label }) &&
                            result.Q<Label>("ReviewSituation").text == q.situation &&
                            result.Q<Label>("ReviewPrompt").text == q.prompt && !result.Q<Label>("ReviewPrompt").isElided &&
                            result.Q<Label>("ReviewAnswer").text == correct.label && result.Q<Image>("ReviewScene").image == Illustration(correct) &&
                            result.Q<Button>("ReviewPrevious").enabledSelf == (i > 0) && result.Q<Button>("ReviewNext").enabledSelf == (i < level.questions.Length - 1), "Review lost the question context or safe choice");
                        if (phonePreview && i == captureIndex)
                        { ScreenCapture.CaptureScreenshot(Path.Combine(captures, "davranis-sonuc.png")); yield return new EditorWaitForSeconds(.18f); }
                        if (i + 1 < level.questions.Length) { Touchable(result.Q<Button>("ReviewNext")); Press("ReviewNext"); yield return null; }
                    }
                    Touchable(result.Q<Button>("ReviewPrevious")); Press("ReviewPrevious");
                    Check(result.Q<Label>("ReviewCount").text == $"{level.questions.Length - 1} / {level.questions.Length}", "Backwards review failed");
                    Press("ReplayMiniGame"); Check(UI.Q("QuizBoard") != null && (int)Field("miniDone") == 0 && (int)Field("miniMistakes") == 0, "Replay retained answers");
                    results.Add("PASS: " + level.SaveId + " " + size + " illustrations, touch geometry, retry, hint, narration order, all reviews and replay.");
                }
            }
            foreach (bool adult in new[] { false, true })
            {
                App.ActiveProfile.adult = adult;
                var completePool = JsonUtility.FromJson<LearningLevel>(JsonUtility.ToJson(App.Catalog.Levels(adult)[3]));
                completePool.questionCount = completePool.questions.Length; App.StartMiniGame(completePool);
                var round = (LearningLevel)Field("miniLevel");
                foreach (var q in round.questions)
                {
                    yield return null;
                    var prompt = UI.Q<Label>("QuizPrompt"); var scene = UI.Q<Label>("QuizSituation");
                    Check(prompt.text == q.prompt && scene.text == q.situation && !prompt.isElided && !scene.isElided,
                        "Clipped or incorrect quiz card " + q.id);
                    foreach (var b in UI.Query<Button>(className: "quiz-choice").ToList())
                    {
                        var c = (LearningChoice)b.userData;
                        var label = b.Q<Label>("ChoiceLabel");
                        Check(b.Q<Image>("ChoiceArt").image != null && b.Q<Image>("ChoiceArt").image == Illustration(c) &&
                            label.text == c.label && !label.isElided && label.worldBound.yMax <= b.worldBound.yMax + 1, "Clipped label or missing illustration " + c.label);
                    }
                    Press("MiniChoice_" + Array.FindIndex(q.choices, c => c.correct));
                }
                Check(UI.Q("BagReward") != null && round.questions.Length == completePool.questions.Length &&
                    round.questions.Select(q => q.id).Distinct().Count() == completePool.questions.Length, "Full scenario pool did not complete");
            }
            results.Add("PASS: every authored quiz scenario renders three matching illustrations and completes in both profiles.");
            var profile = App.ActiveProfile;
            profile.adult = false;
            var childQuiz = App.Catalog.Levels(false).Single(l => l.type == "quiz");
            App.StartMiniGame(childQuiz);
            var lastRound = (LearningLevel)Field("miniLevel");
            void Answer(LearningExercise q, bool correct) => Press("MiniChoice_" + Array.FindIndex(q.choices, c => c.correct == correct));
            for (int i = 0; i < lastRound.questions.Length - 1; i++) Answer(lastRound.questions[i], true);
            var last = lastRound.questions.Last();
            Answer(last, false); Answer(last, true);
            var reloaded = new LearningProgress(LearningProgress.Current.SavePath).Data.Active;
            Check(reloaded.childQuiz.retries.Single().sourceId == last.id && reloaded.childQuiz.retries[0].remaining == 2,
                "End-of-round miss was not saved");
            Press("ReplayMiniGame"); Press("RestartRound"); Press("Baştan başla");
            var nextRound = (LearningLevel)Field("miniLevel");
            for (int i = 0; i < 2; i++)
            {
                Check(nextRound.questions[i].skill != last.skill, "Restart advanced the retry before two answers");
                Answer(nextRound.questions[i], true);
            }
            var carried = nextRound.questions[2];
            Check(carried.skill == last.skill && carried.id != last.id && carried.situation != last.situation, "Lost the retry between quiz rounds");
            Answer(carried, true);
            Check(profile.childQuiz.retries.Count == 0, "Correct transfer did not resolve the queued retry");
            results.Add("PASS: last-card error survives save, replay and restart, then returns after two completed questions.");
            profile.adult = true;
            var race = JsonUtility.FromJson<LearningLevel>(JsonUtility.ToJson(App.Catalog.Levels(true)[3]));
            var outside = race.questions.Single(q => q.id == "safe-choice/q10");
            outside.prompt = "Dışarıdaysan nereden uzak durursun?"; outside.choices.Single(c => c.correct).label = "Bina ve direkler";
            Array.Reverse(outside.choices); foreach (var c in outside.choices) c.icon = "";
            race.questions = new[] { race.questions[0], outside, race.questions[1] };
            var restored = new OnlinePlayer { done = 1, mistakes = 1 };
            typeof(LearningAppController).GetMethod("BeginMiniGame", Private).Invoke(App, new object[] { race, race, 105, restored });
            var resumed = UI.Q("QuizBoard"); var corrected = ((LearningLevel)Field("miniLevel")).questions[1];
            Check(resumed.Q<Label>("BagCount").text == "Soru 2 / 3" && corrected.prompt == "Dışarıda güvenli yer hangisi?" &&
                Array.FindIndex(corrected.choices, c => c.correct) == Array.FindIndex(outside.choices, c => c.correct) &&
                resumed.Query<Image>(className: "quiz-choice-art").ToList().All(im => im.image != null), "Old room lost artwork or grading order");
            Press("MiniHelp");
            Check(resumed.Query<Button>(className: "quiz-choice").ToList().All(b => b.enabledSelf), "Competition hint eliminated a choice");
            results.Add("PASS: legacy competition resumes at the server question and retains shuffled grading indices.");
        }

        private static IEnumerator VerifyMemoryGame()
        {
            var captures = Path.Combine(Folder, "memory-review"); Directory.CreateDirectory(captures);
            LearningProgress.Current.Data.volume = 0;
            var safe = UI.Q("SafeArea");
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            Texture2D ItemArt(string id) => Resources.Load<Texture2D>("LearningApp/FieldItems/" + App.Catalog.Item(id).textureKey);
            IEnumerator Observe(VisualElement board, List<string> order, string capture = null, bool pause = false)
            {
                string previous = null;
                double deadline = EditorApplication.timeSinceStartup + 16;
                while ((bool)Field("memoryWatching") && EditorApplication.timeSinceStartup < deadline)
                {
                    var lit = board.Q<Button>(className: "memory-lit");
                    if (lit != null && lit.name != previous)
                    {
                        order.Add(lit.name.Substring("Tile_".Length));
                        Check(!lit.enabledInHierarchy && !board.Q<Button>("MemoryReplay").enabledSelf &&
                            lit.Q<Label>("LightNumber").text == order.Count.ToString() &&
                            board.Q<Label>("MemoryCue").text.Contains(lit.Q<Label>("PadLabel").text), "Flash has no ordinal or item name");
                        if (capture != null)
                        {
                            yield return new EditorWaitForSeconds(.10f);
                            ScreenCapture.CaptureScreenshot(Path.Combine(captures, order.Count == 2 ? capture : $"hafiza-isik-{order.Count}.png"));
                        }
                        if (pause && order.Count == 1)
                        {
                            Press("MiniBack"); var elapsed = (double)Field("miniSeconds");
                            yield return new EditorWaitForSeconds(1.15f);
                            Check(lit.ClassListContains("memory-lit") && Math.Abs((double)Field("miniSeconds") - elapsed) < .02, "Leaving covered a flash while its timer ran");
                            Press("ResumeMiniGame");
                        }
                    }
                    if (capture != null && lit == null && previous != null)
                        ScreenCapture.CaptureScreenshot(Path.Combine(captures, $"hafiza-ara-{order.Count}.png"));
                    previous = lit?.name; yield return null;
                }
                Check(!(bool)Field("memoryWatching") && board.Q<Label>("MemoryPhase").text == "Sıra sende" &&
                    board.Q<Button>("MemoryReplay").enabledSelf && board.Q(className: "memory-lit") == null, "Recall never became playable");
            }
            void Tap(Button pad)
            {
                var at = pad.worldBound.center;
                CatchPointer(pad, EventType.MouseDown, at); CatchPointer(pad, EventType.MouseUp, at);
            }
            foreach (var size in new[] { new Vector2Int(750, 1334), new Vector2Int(1080, 2340), new Vector2Int(1206, 2622), new Vector2Int(1536, 2048), new Vector2Int(1080, 1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Memory review " + size, false });
                double deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Memory resolution mismatch " + size);
                safe.style.paddingTop = size.x == 1536 ? 18 : 0; safe.style.paddingBottom = size.x == 1536 ? 14 : 0;
                foreach (bool adult in new[] { false, true })
                {
                    App.ActiveProfile.adult = adult;
                    var levels = App.Catalog.Levels(adult); var level = levels.Last();
                    Check(levels.Length == 8 && level.type == "memory" && level.sequenceLength == (adult ? 4 : 3), "Wrong last game or length");
                    foreach (var prior in levels.Take(7))
                        if (!App.ActiveProfile.results.Any(r => r.id == prior.SaveId)) App.ActiveProfile.CompleteGame(prior.SaveId, 3, 100, DateTime.Now);
                    typeof(LearningAppController).GetMethod("SyncBadges", Private).Invoke(App, new object[] { true });
                    App.ShowTab("games"); Press("Play_" + level.title); yield return new EditorWaitForSeconds(.16f);
                    var board = UI.Q("MemoryBoard"); var area = safe.LocalToWorld(safe.contentRect);
                    var slots = board.Q("MemorySlots"); var pads = board.Query<Button>(className: "mem-pad").ToList();
                    void Fits(VisualElement e)
                    {
                        var b = e.worldBound;
                        Check(b.width > 0 && b.height > 0 && b.xMin >= area.xMin - 1 && b.xMax <= area.xMax + 1 && b.yMin >= area.yMin - 1 && b.yMax <= area.yMax + 1,
                            e.name + " outside memory game at " + size + ": " + b);
                    }
                    Check(UI.Q("Body").resolvedStyle.display == DisplayStyle.None && slots.childCount == level.sequenceLength &&
                        board.Q<Label>("BagCount").text == $"{level.sequenceLength} eşya" && slots.Children().All(s => s.Q<Image>("SlotArt").image == null) &&
                        pads.Count == 4 && pads.All(b => !b.enabledInHierarchy), "Opening leaks its answer or accepts taps");
                    foreach (var name in new[] { "MiniBack", "RestartRound", "RoundClock", "MemoryPhase", "MemoryCue", "MemoryReplay", "BagListen", "MemorySlots" }) Fits(board.Q(name));
                    var gridBounds = board.Q("MemoryGrid").worldBound;
                    Click.Invoke(pads[0].clickable, new object[] { null, 0 }); SwipeUp(board.Q("MemoryPhase"));
                    var order = new List<string>();
                    bool phone = size.y == 1920 && !adult, tablet = size.x == 1536 && adult;
                    var watch = Observe(board, order, phone ? "hafiza-izle.png" : null, size.y == 1334 && !adult);
                    while (watch.MoveNext()) yield return watch.Current;
                    Check(order.Count == level.sequenceLength && order.All(level.memoryPads.Contains) && (int)Field("miniDone") == 0 &&
                        (int)Field("miniMistakes") == 0 && board.Q("MemoryGrid").worldBound == gridBounds, "Sequence skipped an item, scrolled or scored while watching");
                    var padBounds = pads.Select(pad => pad.worldBound).ToArray();
                    Check(Mathf.Abs(padBounds[0].yMin - padBounds[1].yMin) <= 1 && Mathf.Abs(padBounds[2].yMin - padBounds[3].yMin) <= 1 &&
                        Mathf.Abs(padBounds[0].xMin - padBounds[2].xMin) <= 1 && Mathf.Abs(padBounds[1].xMin - padBounds[3].xMin) <= 1 &&
                        padBounds[0].xMax <= padBounds[1].xMin && padBounds[0].yMax <= padBounds[2].yMin &&
                        padBounds.All(bounds => gridBounds.Contains(bounds.center)), "Memory cards left the two-column grid at " + size);
                    foreach (string id in level.memoryPads)
                    {
                        var pad = board.Q<Button>("Tile_" + id); var label = pad.Q<Label>("PadLabel"); Fits(pad);
                        var hit = UI.panel.Pick(pad.worldBound.center);
                        Check(pad.enabledInHierarchy && pad.worldBound.height >= 44 && (hit == pad || pad.Contains(hit)) &&
                            pad.Q<Image>("PadArt").image == ItemArt(id) && ItemArt(id) != null && pad.Q<Image>("PadArt").worldBound.height >= 45 &&
                            label.text == App.Catalog.Item(id).label && !label.isElided && !pads.Any(other => other != pad && other.worldBound.Overlaps(pad.worldBound)),
                            "Covered, clipped or missing item " + id + " " + size);
                    }
                    if (phone)
                    {
                        yield return new EditorWaitForSeconds(.12f);
                        ScreenCapture.CaptureScreenshot(Path.Combine(captures, "hafiza-hazir.png")); yield return new EditorWaitForSeconds(.12f);
                    }
                    Tap(board.Q<Button>("Tile_" + order[0])); yield return null;
                    Check((int)Field("miniDone") == 1 && board.Q<Label>("BagCount").text == $"1 / {level.sequenceLength} eşya" && slots[0].Q<Image>("SlotArt").image == ItemArt(order[0]) &&
                        slots.Children().Skip(1).All(s => s.Q<Image>("SlotArt").image == null), "Accepted step did not appear by itself");
                    if (phone || tablet)
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(captures, phone ? "hafiza-sira-sende.png" : "hafiza-tablet.png"));
                        yield return new EditorWaitForSeconds(.18f);
                    }
                    if (size.y == 1920)
                    {
                        foreach (bool mistake in new[] { false, true })
                        {
                            if (mistake) Tap(board.Q<Button>("Tile_" + level.memoryPads.First(id => id != order[1])));
                            else Press("MemoryReplay");
                            Check((bool)Field("memoryWatching") && (int)Field("miniDone") == 1 && (int)Field("miniMistakes") == (mistake ? 1 : 0), "Offline replay or error lost progress");
                            var repeated = new List<string>(); watch = Observe(board, repeated);
                            while (watch.MoveNext()) yield return watch.Current;
                            Check(repeated.SequenceEqual(order), "Replay changed the sequence");
                        }
                    }
                    foreach (string id in order.Skip(1)) Tap(board.Q<Button>("Tile_" + id));
                    yield return new EditorWaitForSeconds(.85f);
                    var result = UI.Q("BagReward"); var trail = result.Q("MemorySlots");
                    Check(result.Q<Label>("ResultTitle").text == "Tüm oyunları tamamladın!" && result.Q<Button>("NextMiniGame") == null &&
                        result.Q<Button>("FinishMiniGame").ClassListContains("kit-primary") && result.Q<Label>("ResultErrors").text == (size.y == 1920 ? "1" : "0") &&
                        App.ActiveProfile.results.Any(r => r.id == level.SaveId), "Final result, save or action incorrect");
                    for (int i = 0; i < trail.childCount; i++)
                    {
                        Fits(trail[i]); var name = trail[i].Q<Label>("SlotName");
                        Check(name.text == App.Catalog.Item(order[i]).label && !name.isElided && trail[i].Q<Image>("SlotArt").image == ItemArt(order[i]) &&
                            trail[i].Q<Image>("SlotArt").worldBound.height >= 20, "Incorrect or clipped final sequence at " + size);
                    }
                    Fits(result.Q("FinishMiniGame")); Fits(result.Q("ReplayMiniGame"));
                    if (phone) { ScreenCapture.CaptureScreenshot(Path.Combine(captures, "hafiza-sonuc.png")); yield return new EditorWaitForSeconds(.2f); }
                    if (size.y == 1334)
                    {
                        Press("ReplayMiniGame"); Press("RestartRound"); Press("Baştan başla");
                        Click.Invoke(pads[0].clickable, new object[] { null, 0 });
                        Check((int)Field("miniDone") == 0 && (int)Field("miniMistakes") == 0 && UI.Q("MemorySlots").Children().All(s => s.Q<Image>("SlotArt").image == null), "Restart scored a stale pad");
                        Press("MiniBack"); Press("LeaveMiniGame");
                    }
                    else Press("FinishMiniGame");
                    Check(!(bool)Field("memoryWatching") && UI.Q<Button>("Play_" + level.title) != null, "Could not return to the game menu");
                    results.Add("PASS: " + level.SaveId + " " + size + " actual flash order, illustrated keys, touch, fixed layout, progress strip, ordered final receipt and exit.");
                }
            }
            var race = App.Catalog.Levels(true).Last().CreateRound();
            race.sequence = new[] { "whistle", "water", "whistle", "flashlight" };
            var me = new OnlinePlayer { id = "memory-review", done = 1, mistakes = 2, status = "joined" };
            var room = new OnlineRoom { id = "memory-test", state = "playing", startsAt = 100, deadline = 400, adult = true, round = race, players = new[] { me } };
            var client = (LearningOnlineClient)Field("online");
            typeof(LearningOnlineClient).GetMethod("Apply", Private).Invoke(client, new object[] { new OnlineSnapshot { serverTime = 105, me = me, room = room } });
            typeof(LearningAppController).GetMethod("BeginOnlineRound", Private).Invoke(App, new object[] { room });
            var onlineBoard = UI.Q("MemoryBoard");
            var pending = (List<OnlineAction>)typeof(LearningOnlineClient).GetField("pending", Private).GetValue(client);
            for (int i = 0; i < 3; i++)
            {
                var observed = new List<string>(); var watch = Observe(onlineBoard, observed);
                while (watch.MoveNext()) yield return watch.Current;
                Check(observed.SequenceEqual(race.sequence) && onlineBoard.Q("MemorySlots").Children().Count(s => s.ClassListContains("mem-filled")) == (i == 0 ? 1 : 0) &&
                    UI.Q("OnlineRaceHud") != null && onlineBoard.Q("RestartRound").style.display == DisplayStyle.None, "Race replay or restored progress diverged");
                if (i == 0) Press("MemoryReplay");
                if (i == 1) { Press("Tile_whistle"); Press("Tile_flashlight"); }
            }
            Check(pending.Select(a => a.key).SequenceEqual(new[] { "replay", "whistle", "flashlight" }) && (int)Field("miniMistakes") == 3 && (int)Field("miniDone") == 0,
                "Race sent preview taps or scored a replay twice");
            results.Add("PASS: online resume, repeated item, voluntary replay and one incorrect input match the server action stream.");
        }

        private static IEnumerator VerifyOrderGame()
        {
            var captures = Path.Combine(Folder, "sequence-review");
            Directory.CreateDirectory(captures);
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            var safe = UI.Q("SafeArea");
            Texture2D SceneFor(string key) => Resources.Load<Texture2D>(App.Catalog.art.Single(a => a.key == key).resource);
            foreach (var size in new[] { new Vector2Int(750, 1334), new Vector2Int(1080, 2340), new Vector2Int(1536, 2048), new Vector2Int(1080, 1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Order review " + size, false });
                double until = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < until)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Order resolution mismatch " + size);
                safe.style.paddingTop = size.x == 1536 ? 18 : 0; safe.style.paddingBottom = size.x == 1536 ? 14 : 0;
                foreach (bool adult in new[] { false, true })
                {
                    App.ActiveProfile.adult = adult;
                    var levels = App.Catalog.Levels(adult); var level = levels[6];
                    foreach (var earlier in levels.Take(6))
                        if (!App.ActiveProfile.results.Any(r => r.id == earlier.SaveId)) App.ActiveProfile.CompleteGame(earlier.SaveId, 3, 100, DateTime.Now);
                    typeof(LearningAppController).GetMethod("SyncBadges", Private).Invoke(App, new object[] { true });
                    App.ShowTab("games");
                    var entry = UI.Q<Button>("Play_" + level.title);
                    var cover = entry?.Q<Image>(className: "level-art");
                    Check(cover?.image != null && cover.image == SceneFor("sequence-safe-exit"), "Missing order cover");
                    Press(entry.name); yield return new EditorWaitForSeconds(.3f);
                    var board = UI.Q("SequenceBoard"); var area = safe.LocalToWorld(safe.contentRect);
                    void Fits(VisualElement e)
                    {
                        var b = e.worldBound;
                        Check(b.width > 0 && b.height > 0 && b.xMin >= area.xMin - 1 && b.xMax <= area.xMax + 1 &&
                            b.yMin >= area.yMin - 1 && b.yMax <= area.yMax + 1, e.name + " outside " + size + ": " + b);
                    }
                    void CheckRows(VisualElement list, LearningRound scenario, bool review)
                    {
                        Check(list.childCount == (adult ? 4 : 3), "Wrong number of order cards");
                        for (int i = 0; i < list.childCount; i++)
                        {
                            var row = (Button)list[i]; Fits(row);
                            var step = (LearningTarget)row.userData; var label = row.Q<Label>("OrderLabel"); var illustration = row.Q<Image>("OrderArt");
                            var hit = UI.panel.Pick(row.worldBound.center);
                            Check(label.text == step.label && !label.isElided && illustration.image != null && illustration.image == SceneFor(step.textureKey) &&
                                illustration.worldBound.height > 20 && row.Q<Label>("OrderNumber").text == (i + 1).ToString() &&
                                (review ? step.id == scenario.steps[i].id : row.worldBound.height >= 44 && (hit == row || row.Contains(hit))),
                                "Order card clipped, blocked or missing its drawing " + step.id + " " + size + " " + row.worldBound);
                        }
                    }
                    bool phone = !adult && size.y == 1920, tablet = adult && size.x == 1536;
                    Check(board != null && UI.Q("Body").resolvedStyle.display == DisplayStyle.None, "Order game outside full-screen viewport");
                    for (int i = 0; i < level.rounds.Length; i++)
                    {
                        var scenario = level.rounds[i]; var list = board.Q("OrderList");
                        CheckRows(list, scenario, false);
                        Check(board.Q<Label>("OrderPrompt").text == scenario.prompt && board.Q<Label>("BagCount").text == $"Tur {i + 1} / {level.rounds.Length}" &&
                            !list.Children().Select(row => ((LearningTarget)row.userData).id).SequenceEqual(scenario.steps.Select(s => s.id)), "Order revealed at start or wrong scenario");
                        foreach (var control in new[] { "MiniBack", "RoundClock", "MiniHelp", "BagListen", "OrderMessage", "CheckOrder" }) Fits(board.Q(control));
                        if (i == 0)
                        {
                            var first = (Button)list[0]; var last = (Button)list[list.childCount - 1];
                            var before = first.userData;
                            DragKitTile(first, last.worldBound.center, over: last);
                            Check(last.userData == before && (int)Field("miniDone") == 0 && board.Q(className: "order-picked") == null, "Drag also tapped or failed to reorder");
                            foreach (var row in new[] { last, first })
                            {
                                var point = row.worldBound.center;
                                CatchPointer(row, EventType.MouseDown, point); CatchPointer(row, EventType.MouseUp, point);
                            }
                            Check(first.userData == before && board.Q(className: "order-picked") == null, "Two finger taps failed to swap the cards back");
                            Press("MiniHelp");
                            Check(board.Q<Label>("OrderMessage").text == scenario.hint && ((string[])Field("narrationContext")).Contains(scenario.hint) &&
                                first.userData == before, "Hint changed the draft or lacks narration");
                            var wrong = scenario.steps.ToArray();
                            (wrong[1], wrong[2]) = (wrong[2], wrong[1]); ArrangeOrder(wrong);
                            Press("CheckOrder"); var check = board.Q<Button>("CheckOrder");
                            Click.Invoke(check.clickable, new object[] { null, 0 });
                            Check((int)Field("miniMistakes") == 1 && (int)Field("miniDone") == 1 && list[0].ClassListContains("order-locked") &&
                                !list[0].enabledSelf && list[1].ClassListContains("order-miss") && !check.enabledSelf, "Wrong check lost prefix or charged twice");
                            Press("MiniBack"); Press("ResumeMiniGame");
                        }
                        if ((phone || tablet) && i == 2)
                        {
                            var rect = list.worldBound; SwipeUp(board.Q("OrderPrompt")); yield return null;
                            Check(rect == list.worldBound, "Sequence board scrolled");
                            double clearBy = EditorApplication.timeSinceStartup + 22;
                            while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < clearBy) yield return null;
                            ScreenCapture.CaptureScreenshot(Path.Combine(captures, phone ? "siralama-oyun.png" : "siralama-tablet.png"));
                            yield return new EditorWaitForSeconds(.2f);
                        }
                        SolveOrder(scenario); yield return new EditorWaitForSeconds(.28f);
                    }
                    var reward = UI.Q("BagReward");
                    Check(reward != null && reward.Q<Label>("ResultErrors").text == "1" && App.ActiveProfile.results.Any(r => r.id == level.SaveId), "Order result or score missing");
                    for (int i = 0; i < level.rounds.Length; i++)
                    {
                        var round = level.rounds[i]; CheckRows(reward.Q("ReviewSteps"), round, true);
                        Check(reward.Q<Label>("ReviewPrompt").text == round.prompt && ((string[])Field("narrationContext")).Contains(round.hint), "Incorrect sequence review or voice");
                        Fits(reward.Q("NextMiniGame"));
                        if (phone && i == 0)
                        {
                            double clearBy = EditorApplication.timeSinceStartup + 22;
                            while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < clearBy) yield return null;
                            yield return new EditorWaitForSeconds(.65f);
                            ScreenCapture.CaptureScreenshot(Path.Combine(captures, "siralama-sonuc.png")); yield return new EditorWaitForSeconds(.2f);
                        }
                        if (i < level.rounds.Length - 1) { Press("ReviewNext"); yield return null; }
                    }
                    Press("ReviewPrevious"); Press("ReplayMiniGame");
                    Check((int)Field("miniDone") == 0 && (int)Field("miniMistakes") == 0 && UI.Q("OrderList").Children().All(r => r.enabledSelf), "Order replay retained progress");
                    results.Add("PASS: " + level.SaveId + " " + size + " three illustrated scenarios, fixed layout, touch swap, drag, partial grading, hint, reward pages and replay.");
                }
            }
            var race = App.Catalog.Levels(true)[6].CreateRound();
            race.title = "Güvenli Sıra";
            foreach (var r in race.rounds) { r.prompt = ""; foreach (var step in r.steps) { step.label = step.id; step.textureKey = "item-stop-and-exit"; } }
            var resume = new OnlinePlayer { id = "order-review", done = race.rounds[0].steps.Length + 1, mistakes = 2, status = "joined" };
            var room = new OnlineRoom { id = "order-test", state = "playing", startsAt = 100, deadline = 400, seed = 105, adult = true, round = race, players = new[] { resume } };
            var client = (LearningOnlineClient)Field("online");
            typeof(LearningOnlineClient).GetMethod("Apply", Private).Invoke(client, new object[] { new OnlineSnapshot { serverTime = 105, me = resume, room = room } });
            typeof(LearningAppController).GetMethod("BeginOnlineRound", Private).Invoke(App, new object[] { room });
            var restored = UI.Q("SequenceBoard"); var instruction = restored.Q<Label>("OrderMessage").text; Press("MiniHelp");
            var expected = App.Catalog.Levels(true)[6].rounds[1];
            Check(restored.Q<Label>("BagTitle").text == "Adımları Sırala" && restored.Q<Label>("BagCount").text == "Tur 2 / 3" &&
                restored.Q<Label>("OrderPrompt").text == expected.prompt && restored.Q<Label>("OrderMessage").text == instruction &&
                restored.Q("OrderList").Children().Count(b => !b.enabledSelf) == 1 && !restored.Q("Step_" + expected.steps[0].id).enabledSelf &&
                UI.Q("OnlineRaceHud") != null && expected.steps.All(s => restored.Q("Step_" + s.id).Q<Image>("OrderArt").image == SceneFor(s.textureKey)),
                "Legacy race lost its round, prefix, HUD or current art");
            var attempt = expected.steps.ToArray();
            (attempt[2], attempt[3]) = (attempt[3], attempt[2]);
            ArrangeOrder(attempt); Press("CheckOrder");
            var moves = (List<OnlineAction>)typeof(LearningOnlineClient).GetField("pending", Private).GetValue(client);
            Check(moves.Select(m => m.key).SequenceEqual(new[] { expected.steps[1].id, expected.steps[3].id }) &&
                (int)Field("miniDone") == resume.done + 1 && (int)Field("miniMistakes") == 3, "Race sent a preview move, duplicate credit or extra mistake");
            SolveOrder(expected);
            Check(moves.Select(m => m.key).SequenceEqual(new[] { expected.steps[1].id, expected.steps[3].id, expected.steps[2].id, expected.steps[3].id }) &&
                restored.Q<Label>("BagCount").text == "Tur 3 / 3", "Race did not send the remaining steps in server order");
            results.Add("PASS: legacy race resumes at the correct step, restores the artwork and sends only confirmed steps and one wrong answer.");
        }

        private static IEnumerator VerifyDangerHunt()
        {
            var captures = Path.Combine(Folder, "danger-review");
            Directory.CreateDirectory(captures);
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            var safe = UI.Q("SafeArea");
            Texture2D SceneFor(string key) => Resources.Load<Texture2D>(App.Catalog.art.Single(a => a.key == key).resource);
            foreach (var size in new[] { new Vector2Int(750, 1334), new Vector2Int(1080, 2340), new Vector2Int(1206, 2622), new Vector2Int(1536, 2048), new Vector2Int(1080, 1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Danger review " + size, false });
                double deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Danger resolution mismatch " + size);
                safe.style.paddingTop = size.x == 1536 ? 18 : 0; safe.style.paddingBottom = size.x == 1536 ? 14 : 0;
                foreach (bool adult in new[] { false, true })
                {
                    App.ActiveProfile.adult = adult;
                    var levels = App.Catalog.Levels(adult);
                    foreach (var earlier in levels.Take(4))
                        if (!App.ActiveProfile.results.Any(r => r.id == earlier.SaveId)) App.ActiveProfile.CompleteGame(earlier.SaveId, 3, 100, DateTime.Now);
                    typeof(LearningAppController).GetMethod("SyncBadges", Private).Invoke(App, new object[] { true });
                    App.ShowTab("games");
                    var level = levels[4]; var hazards = level.actions.Where(a => a.dangerous).ToArray();
                    var entry = UI.Q<Button>("Play_" + level.title);
                    var cover = entry?.Q<Image>(className: "level-art");
                    Check(cover?.image != null && cover.image == SceneFor("quiz-run-window"), "Missing illustrated hazard game cover");
                    Press(entry.name); yield return new EditorWaitForSeconds(.35f);
                    var board = UI.Q("DangerBoard");
                    var area = safe.LocalToWorld(safe.contentRect);
                    void Fits(VisualElement element)
                    {
                        var r = element.worldBound;
                        Check(r.width > 1 && r.height > 1 && r.xMin >= area.xMin - 1 && r.xMax <= area.xMax + 1 &&
                            r.yMin >= area.yMin - 1 && r.yMax <= area.yMax + 1, element.name + " outside " + size + ": " + r);
                    }
                    void Touchable(Button b)
                    {
                        Fits(b); var hit = UI.panel.Pick(b.worldBound.center);
                        Check(b.worldBound.width >= 44 && b.worldBound.height >= 44 && (b == hit || b.Contains(hit)), "Untouchable " + b.name + " at " + size + ": " + b.worldBound + ", hit " + hit?.name);
                    }
                    Check(board != null && UI.Q("RoundIntro") == null && UI.Q("Body").resolvedStyle.display == DisplayStyle.None &&
                        board.Q<Label>("BagCount").text == $"{hazards.Length} tehlike kaldı" && hazards.Length == (adult ? 5 : 4), "Wrong hazard board or starting counter");
                    var cards = board.Query<Button>(className: "danger-card").ToList();
                    Check(cards.Count == (adult ? 8 : 6) && cards.All(b => b.enabledSelf), "Wrong card count or pre-marked card");
                    foreach (var control in new[] { "MiniBack", "MiniHelp", "RestartRound", "BagListen" }) Fits(board.Q(control));
                    foreach (var action in level.actions)
                    {
                        var tile = board.Q<Button>("Tile_" + action.id); Touchable(tile);
                        var scene = tile.Q<Image>("ActionArt"); var label = tile.Q<Label>("ActionName");
                        Check(scene.image != null && scene.image == SceneFor("quiz-" + action.id) && scene.worldBound.height >= 36 &&
                            label.text == action.label && !label.isElided && tile.Q<Label>("FindingMark").resolvedStyle.display == DisplayStyle.None &&
                            !scene.worldBound.Overlaps(label.worldBound) && !cards.Any(other => other != tile && other.worldBound.Overlaps(tile.worldBound)),
                            "Missing, revealed or overlapping hazard card: " + tile.name + " " + size);
                    }
                    var grid = board.Q("DangerGrid"); var gridBounds = grid.worldBound;
                    Check(board.Q("MiniFeedback").worldBound.yMax <= gridBounds.yMin + 1, "Hazard feedback is below the illustrations");
                    SwipeUp(grid); yield return null;
                    Check(grid.worldBound == gridBounds, "Hazard board scrolled");
                    var message = board.Q<Label>("BagMessage");
                    Press("MiniHelp");
                    Check(hazards.Any(a => a.safetyTip == message.text) && ((string[])Field("narrationContext")).Contains(message.text) &&
                        cards.All(b => b.enabledSelf) && (int)Field("miniMistakes") == 0 && (int)Field("miniDone") == 0, "Hint eliminated a card or changed the score");
                    var safeCard = board.Q<Button>("Tile_drop-cover-hold");
                    Press(safeCard.name); Click.Invoke(safeCard.clickable, new object[] { null, 0 });
                    var found = board.Q<Button>("Tile_run-window");
                    Press(found.name); Click.Invoke(found.clickable, new object[] { null, 0 });
                    yield return null;
                    Check(!safeCard.enabledSelf && safeCard.Q<Label>("FindingMark").text == "Güvenli" && !found.enabledSelf &&
                        found.Q<Label>("FindingMark").text == "✓  Tehlikeyi buldun" && !found.Q<Label>("FindingMark").isElided &&
                        found.Q<Label>("FindingMark").resolvedStyle.display == DisplayStyle.Flex &&
                        board.Q<Label>("BagCount").text == $"{hazards.Length - 1} tehlike kaldı" && (int)Field("miniMistakes") == 1 &&
                        message.text == hazards.Single(a => a.id == "run-window").safetyTip && !message.isElided, "Hazard marking or feedback failed");
                    Press("MiniBack");
                    bool phonePreview = !adult && size.y == 1920;
                    bool tabletPreview = adult && size.x == 1536;
                    if (phonePreview || tabletPreview)
                    {
                        double until = EditorApplication.timeSinceStartup + 22;
                        while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < until) yield return null;
                    }
                    Press("ResumeMiniGame"); yield return new EditorWaitForSeconds(.3f);
                    Check(!found.enabledSelf && grid.worldBound == gridBounds, "Pause lost discoveries or shifted layout");
                    if (phonePreview || tabletPreview)
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(captures, tabletPreview ? "tehlike-tablet.png" : "tehlike-oyun.png"));
                        yield return new EditorWaitForSeconds(.2f);
                    }
                    foreach (var a in hazards.Where(a => a.id != "run-window")) Press("Tile_" + a.id);
                    yield return new EditorWaitForSeconds(.45f);
                    var result = UI.Q("BagReward");
                    Check(result != null && result.Q<Label>("ResultErrors").text == "1" && App.ActiveProfile.results.Any(r => r.id == level.SaveId), "Missing hazard score or result");
                    foreach (var control in new[] { "ResultArt", "NextMiniGame", "ReplayMiniGame", "FinishMiniGame" }) Fits(result.Q(control));
                    for (int i = 0; i < hazards.Length; i++)
                    {
                        var h = hazards[i]; var risk = result.Q<Image>("RiskScene"); var response = result.Q<Image>("ReviewScene");
                        var note = result.Q<Label>("ReviewNote"); var riskLabel = result.Q<Label>("RiskLabel"); var answer = result.Q<Label>("ReviewAnswer");
                        var voice = (string[])Field("narrationContext");
                        Check(risk.image == SceneFor(h.textureKey) && response.image == SceneFor(h.safeTextureKey) && response.image != null &&
                            risk.worldBound.height >= 35 && response.worldBound.height >= 35 && !risk.worldBound.Overlaps(response.worldBound) &&
                            riskLabel.text == h.label && !riskLabel.isElided && answer.text == h.safeLabel && !answer.isElided && note.text == h.safetyTip && !note.isElided &&
                            voice.Contains(h.safetyTip) && voice.Last() == h.safeLabel && result.Q<Label>("ReviewCount").text == $"{i + 1} / {hazards.Length}" &&
                            result.Q<Button>("ReviewPrevious").enabledSelf == (i > 0) && result.Q<Button>("ReviewNext").enabledSelf == (i < hazards.Length - 1),
                            "Missing hazard / safe action review " + h.id + " at " + size + ", art height " + risk.worldBound.height);
                        if (phonePreview && h.id == "run-window")
                        { ScreenCapture.CaptureScreenshot(Path.Combine(captures, "tehlike-sonuc.png")); yield return new EditorWaitForSeconds(.2f); }
                        if (i + 1 < hazards.Length) { Touchable(result.Q<Button>("ReviewNext")); Press("ReviewNext"); yield return null; }
                    }
                    Touchable(result.Q<Button>("ReviewPrevious")); Press("ReviewPrevious");
                    Check(result.Q<Label>("ReviewCount").text == $"{hazards.Length - 1} / {hazards.Length}", "Review back navigation failed");
                    Press("ReplayMiniGame"); Press("Tile_use-elevator"); Press("RestartRound"); Press("Baştan başla");
                    var restarted = UI.Q("DangerBoard");
                    Click.Invoke(found.clickable, new object[] { null, 0 });
                    Check(restarted.Query<Button>(className: "danger-card").ToList().All(b => b.enabledSelf) &&
                        (int)Field("miniMistakes") == 0 && (int)Field("miniDone") == 0, "Restart retained marks or scored a stale tap");
                    results.Add("PASS: " + level.SaveId + " " + size + " art, card hit areas, fixed layout, hint, one-time marks, every review, pause and restart.");
                }
            }
            var race = JsonUtility.FromJson<LearningLevel>(JsonUtility.ToJson(App.Catalog.Levels(true)[4]));
            Array.Reverse(race.actions);
            foreach (var a in race.actions) { a.label = a.id; a.textureKey = "item-" + a.id; a.safetyTip = ""; }
            var restore = new OnlinePlayer { done = 2, mistakes = 1, accepted = new[] { "use-elevator", "light-match" } };
            typeof(LearningAppController).GetMethod("BeginMiniGame", Private).Invoke(App, new object[] { race, race, 105, restore });
            var resumed = UI.Q("DangerBoard");
            var instruction = resumed.Q<Label>("BagMessage").text; Press("MiniHelp");
            Check(resumed.Q<Label>("BagCount").text == "3 tehlike kaldı" && resumed.Q<Label>("BagMessage").text == instruction &&
                resumed.Q<Button>("RestartRound").style.display == DisplayStyle.None, "Race exposed the offline hint or restart");
            foreach (var a in App.Catalog.Levels(true)[4].actions)
            {
                var tile = resumed.Q<Button>("Tile_" + a.id); bool done = restore.accepted.Contains(a.id);
                Check(tile.enabledSelf == !done && tile.ClassListContains("danger-found") == done &&
                    tile.Q<Image>("ActionArt").image == SceneFor(a.textureKey) && tile.Q<Label>("ActionName").text == a.label, "Incorrect restored hazard card " + a.id);
            }
            results.Add("PASS: legacy race restores server discoveries and grading IDs with current illustrations and competition help.");
        }

        private static IEnumerator VerifyJourneyMap()
        {
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var size in new[] { new Vector2Int(750, 1334), new Vector2Int(1080, 2340), new Vector2Int(1206, 2622), new Vector2Int(1536, 2048), new Vector2Int(1080, 1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Map review " + size, false });
                double deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Map resolution mismatch " + size);
                App.ShowTab("education"); yield return new EditorWaitForSeconds(.6f);
                var safe = UI.Q("SafeArea");
                var area = safe.LocalToWorld(safe.contentRect);
                void CheckTarget(string name)
                {
                    var button = UI.Q<Button>(name);
                    var rect = button.worldBound;
                    var picked = UI.panel.Pick(rect.center);
                    Check(rect.height >= 43 && area.Contains(rect.center) && (picked == button || button.Contains(picked)), "Unreachable map control " + name + " at " + size);
                }
                foreach (var name in new[] { "OpenHeaderMenu", "MapBadgeGoal", "CloseLessonMap", "Map_child-0", "Nav_profile",
                    "Visit_Girne", "Visit_Magusa", "Visit_Lefkosa", "Visit_Guzelyurt", "Visit_Lefke" }) CheckTarget(name);
                var header = UI.Q("Header");
                var streak = UI.Q<Label>("StreakDays");
                var title = header.Q<Label>("ToolbarTitle");
                Check(title == null && header.worldBound.height <= 52,
                    "The map toolbar must leave its title slot free at " + size);
                Check(!streak.isElided &&
                    streak.worldBound.xMax < UI.Q("OpenHeaderMenu").worldBound.xMin, "Map controls overlap or are clipped at " + size);
                var goal = UI.Q("MapBadgeGoal");
                Check(goal.worldBound.height <= 69 && !goal.Q<Label>("GoalTitle").isElided && goal.Q<Label>("GoalTitle").worldBound.height < 30,
                    "Badge text wraps or clips the map shortcuts at " + size);
                var viewport = UI.Q<ScrollView>("Body").contentViewport.worldBound;
                var cityHeading = UI.Q("Girne").Q("CityBanner");
                var stop = UI.Q<Button>("Map_child-0");
                var landmark = UI.Q("Stop_child-0").Q(className: "map-landmark");
                Check(cityHeading.worldBound.height <= 74 && cityHeading.worldBound.yMax <= stop.worldBound.yMin &&
                    stop.worldBound.center.y < area.yMin + area.height * .35f && stop.worldBound.height >= 64 &&
                    stop.Q<Label>("Status").text == "Dersi aç" &&
                    viewport.Contains(UI.Q("Stop_child-2").Q("Unit").worldBound.center),
                    "The playable lesson and the following stops must be visible on entry at " + size);
                Check(viewport.yMax <= goal.worldBound.yMin + 1 && goal.worldBound.yMax <= UI.Q("BottomNav").worldBound.yMin + 1,
                    "Map shortcuts cover the route or bottom navigation at " + size);
                Check(landmark.resolvedStyle.backgroundImage.texture != null && !landmark.worldBound.Overlaps(stop.worldBound) &&
                    landmark.pickingMode == PickingMode.Ignore, "The castle is missing or overlaps the first lesson");
                var mapStops = UI.Query<Button>(className: "map-stop").ToList();
                Check(mapStops.Count == App.Catalog.Courses(false).Length && !UI.Q<Button>("Map_child-1").enabledInHierarchy, "Map stops or locks changed");
                foreach (var button in mapStops)
                {
                    var unit = button.Q<Label>("Unit");
                    var status = button.Q<Label>("Status");
                    var bounds = button.worldBound;
                    Check(!unit.isElided && unit.worldBound.xMin >= bounds.xMin - 1 && unit.worldBound.xMax <= bounds.xMax + 1 &&
                        unit.worldBound.yMax <= status.worldBound.yMin + 1 && status.worldBound.yMax <= bounds.yMax + 1,
                        "Lesson title or status overlaps the card at " + size + ": " + unit.text);
                }
                ScreenCapture.CaptureScreenshot(Folder + $"/ana-harita-{size.x}x{size.y}.png"); yield return new EditorWaitForSeconds(.25f);
                Press("OpenHeaderMenu"); yield return new EditorWaitForSeconds(.22f);
                foreach (var name in new[] { "Ayarlar", "Rozet albümü", "ModeSwitch", "CloseHeaderMenu" }) CheckTarget(name);
                Check(UI.panel.Pick(stop.worldBound.center) == UI.Q("DismissHeaderMenu"), "The map still accepts touches behind the menu");
                Check(UI.Q<Label>("MenuModeAction").text == "Yetişkin moduna geç", "Wrong mode offered for child");
                Check(UI.Q("MenuModeAction").worldBound.xMax + 6 <= UI.Q("ModeSwitch").Q(className: "menu-row-arrow").worldBound.xMin,
                    "The mode label runs into the arrow");
                if (size == new Vector2Int(1080, 1920))
                {
                    ScreenCapture.CaptureScreenshot(Folder + "/ust-menu-acik.png"); yield return new EditorWaitForSeconds(.25f);
                }
                if (size.x == 750) Press("CloseHeaderMenu");
                else if (size.x == 1536) Invoke("Back");
                else Press("DismissHeaderMenu");
                Check(UI.Q("HeaderMenuCard") == null && stop.enabledInHierarchy && UI.focusController.focusedElement == UI.Q("OpenHeaderMenu"),
                    "Closing the menu did not restore the map and keyboard focus");
                results.Add("PASS: toolbar, menu touch targets, dismiss, goal and all course stops at " + size);
            }
            Press("MapBadgeGoal"); Check(UI.Q("NextBadges") != null, "Map goal did not open the badge album"); Press("Geri dön");
            Press("OpenHeaderMenu"); Press("Ayarlar"); Check(UI.Q("ReminderHour") != null, "The toolbar did not open settings"); Press("Geri dön");
            Press("OpenHeaderMenu"); Press("Rozet albümü"); Check(UI.Q("NextBadges") != null, "The menu did not open the badge album"); Press("Geri dön");
            Press("OpenHeaderMenu"); Press("ModeSwitch"); Check(App.ActiveProfile.adult && App.CurrentCourseId == "adult-0", "The menu did not switch to adult education");
            Press("OpenHeaderMenu"); Check(UI.Q<Label>("MenuModeAction").text == "Çocuk moduna geç", "Adult menu did not offer child mode"); Press("ModeSwitch");
            Check(UI.Q("Map_child-0") != null, "Returning to child mode lost the learning map");
            Press("Map_child-0"); Check(UI.Q<Button>("Derse başla") != null, "The active pin did not open its lesson preview"); Press("Yola dön");
            foreach (var course in App.Catalog.Courses(false).Take(4)) App.ActiveProfile.CompleteCourse(course.id, DateTime.Today);
            App.ActiveProfile.badgesInitialized = false; App.ShowTab("education"); yield return new EditorWaitForSeconds(.5f);
            Check(UI.Q<Label>("GoalRemaining").text == "1 ders kaldı" && UI.Q<Label>("GoalCount").text == "4 / 5", "Earned progress did not reach the map heading");
            Check(UI.Q<Label>("StreakDays").text == "1 gün" && UI.Q(className: "hud-streak").ClassListContains("active-streak"), "Daily streak did not update");
            Check(UI.Q("Stop_child-0").ClassListContains("map-complete") && UI.Q("Stop_child-4").ClassListContains("map-current"), "Completed and current pins swapped");
            Check(UI.Q<ScrollView>("Body").contentViewport.worldBound.Contains(UI.Q("Map_child-4").worldBound.center),
                "Reopening the map did not bring the next lesson into view");
            ScreenCapture.CaptureScreenshot(Folder + "/ana-harita-ilerleme.png"); yield return new EditorWaitForSeconds(.25f);
            var scroll = UI.Q<ScrollView>("Body");
            var lastStop = UI.Q("Map_" + App.Catalog.Courses(false).Last().id);
            scroll.ScrollTo(lastStop); yield return new EditorWaitForSeconds(.25f);
            Check(scroll.contentViewport.worldBound.Overlaps(lastStop.worldBound), "The last stop is unreachable");
            scroll.scrollOffset = Vector2.zero; yield return new EditorWaitForSeconds(.2f);
            Press("CloseLessonMap"); yield return new EditorWaitForSeconds(.4f);
            Check(UI.Q<Button>("ContinueJourney") != null && UI.Q<Button>("Course_child-4").enabledInHierarchy, "Course list missed the next lesson");
            ScreenCapture.CaptureScreenshot(Folder + "/ana-ders-listesi.png"); yield return new EditorWaitForSeconds(.25f);
            Press("OpenLessonMap"); Check(UI.Q("MapBadgeGoal") != null, "The list did not return to the map");
            results.Add("PASS: current lesson preview, completed markers, updated badge goal, reachable final stop and map/list round trip.");
            var lessons = App.Catalog.Courses(false);
            foreach (var lesson in lessons.Take(21)) App.ActiveProfile.CompleteCourse(lesson.id, DateTime.Today);
            App.ShowTab("education");
            yield return new EditorWaitForSeconds(.3f);
            var nextStop = UI.Q<Button>("Map_" + lessons[21].id);
            Check(nextStop.enabledInHierarchy && !UI.Q<Button>("Map_" + lessons[22].id).enabledInHierarchy,
                "Completing the original path must unlock the first practice lesson");
            UI.Q<ScrollView>("Body").ScrollTo(nextStop);
            Press(nextStop.name); Press("Derse başla"); Press("ContinueLesson");
            Check(App.CurrentCourseId == lessons[21].id && UI.Q<Label>("Title").text == lessons[21].exercises[1].prompt,
                "The first new scenario did not open from the map");
            results.Add("PASS: a profile with 21 completed lessons continues straight into the first new scenario.");
            LearningProgress.Current.AddProfile("Ada’nın Kıbrıs yolu");
            string[] cityNames = { "Girne", "Magusa", "Lefkosa", "Guzelyurt", "Lefke" };
            string[] labels = { "Girne", "Mağusa", "Lefkoşa", "Güzelyurt", "Lefke" };
            int first = 0;
            for (int i = 0; i < cityNames.Length; i++)
            {
                string name = cityNames[i];
                App.ShowTab("education"); yield return new EditorWaitForSeconds(.6f);
                var city = UI.Q(name);
                var pins = city.Query<Button>(className: "map-stop").ToList();
                int total = i < 4 ? 12 : 15;
                Check(pins.Count == total && pins[0].name == "Map_" + lessons[first].id && pins[0].enabledInHierarchy &&
                    !pins[1].enabledInHierarchy && city.Q<Label>("CityCount").text == $"0 / {total} ders",
                    "Incorrect lesson boundary or unlock in " + name);
                Check(UI.Q("Visit_" + name).ClassListContains("city-selected") && UI.Q<ScrollView>("Body").contentViewport.worldBound.Contains(pins[0].worldBound.center),
                    "The saved profile did not return to its next city " + name);
                var trailArt = city.Query(className: "map-landmark").ToList().Select(e => e.resolvedStyle.backgroundImage.texture).ToArray();
                Check(city.Q<Label>("CityName").text == labels[i] && city.Q("CityBanner").worldBound.height <= 74 &&
                    trailArt.All(texture => texture != null) && trailArt.Take(6).Distinct().Count() == 6,
                    "Missing city heading, missing art or a repeated landmark in the first six stops of " + name);
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"kibris-{i + 1}-{name}.png")); yield return new EditorWaitForSeconds(.3f);
                Press("Visit_" + cityNames[(i + 1) % 5]); yield return new EditorWaitForSeconds(.18f);
                Check(UI.Q("Visit_" + cityNames[(i + 1) % 5]).ClassListContains("city-selected") &&
                    !pins[1].enabledInHierarchy, "Visiting another city changed the lesson locks or failed to move the route");
                Press("Visit_" + name); yield return new EditorWaitForSeconds(.18f);
                Press(pins[0].name);
                Check(UI.Q<Button>("Derse başla") != null, "First lesson preview did not open in " + name);
                for (int j = 0; j < total; j++) App.ActiveProfile.CompleteCourse(lessons[first + j].id, DateTime.Today);
                App.ActiveProfile.badgesInitialized = false;
                first += total;
            }
            App.ShowTab("education"); yield return new EditorWaitForSeconds(.4f);
            Check(first == lessons.Length && UI.Query(className: "city-done").ToList().Count == 5 &&
                UI.Query(className: "map-complete").ToList().Count == lessons.Length, "Completed trip lost a lesson or a city");
            results.Add("PASS: all 63 lessons, five compact city headings and touch links, illustrated landmarks, saved progression and completion across every city boundary.");
            LearningProgress.Current.AddProfile("Ders kartı kontrolü");
            var longCourse = lessons.Single(lesson => lesson.id == "child-51");
            foreach (var lesson in lessons.TakeWhile(lesson => lesson != longCourse))
                App.ActiveProfile.CompleteCourse(lesson.id, DateTime.Today);
            App.ActiveProfile.badgesInitialized = false;
            App.ShowTab("education"); yield return new EditorWaitForSeconds(.4f);
            var longStop = UI.Q<Button>("Map_" + longCourse.id);
            var longTitle = longStop.Q<Label>("Unit");
            var action = longStop.Q<Label>("Status");
            Check(longTitle.text == longCourse.title && !longTitle.isElided && longTitle.worldBound.yMax <= action.worldBound.yMin + 1 &&
                longStop.worldBound.Contains(longTitle.worldBound.center) && longStop.worldBound.Contains(action.worldBound.center) &&
                !longStop.worldBound.Overlaps(UI.Q("Stop_" + longCourse.id).Q(className: "map-landmark").worldBound),
                "The long lesson title overlaps its action or the illustration on the right-hand stop");
            Press(longStop.name); Press("Derse başla"); Press("ContinueLesson"); App.ShowTab("education");
            yield return new EditorWaitForSeconds(.4f);
            Check(UI.Q<Button>(longStop.name).Q<Label>("Status").text == "Devam et", "Saved lesson lost its resume action");
            Press(longStop.name);
            Check(App.CurrentCourseId == longCourse.id && UI.Q<Label>("Title").text == longCourse.exercises[1].prompt,
                "The main card did not resume its saved exercise");
            results.Add("PASS: long lesson title, right-hand touch target and resume from the same exercise.");
        }

        private static IEnumerator VerifyLessonAnswerAudio()
        {
            var settings = LearningProgress.Current.Data;
            settings.music = false;
            var voice = (AudioSource)Field("narrator");
            var effects = (AudioSource)Field("effects");
            var editorMute = typeof(EditorUtility).GetProperty("audioMasterMute", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            bool wasMuted = (bool)editorMute.GetValue(null);
            foreach (var id in new[] { "child-0", "adult-14" })
            foreach (bool correct in new[] { false, true })
            foreach (bool audible in new[] { true, false })
            {
                var lesson = App.Catalog.courses.First(c => c.id == id);
                App.ActiveProfile.adult = lesson.adult;
                App.ActiveProfile.voiceAutoplay = true;
                App.ActiveProfile.voiceEnabled = audible && !lesson.adult;
                settings.effects = audible;
                Invoke("ApplyAudio");
                App.StartCourse(id);
                var exercise = lesson.exercises.First(e => e.kind != "info");
                if (lesson.exercises[0].kind == "info") Press("ContinueLesson");
                Press("Answer_" + Array.FindIndex(exercise.choices, choice => choice.correct == correct));
                yield return new EditorWaitForSeconds(.3f);
                var tone = (AudioClip)Field(correct ? "lessonCorrectTone" : "lessonRetryTone");
                Check(tone != null && tone.loadState == AudioDataLoadState.Loaded, "Answer tone must already be in memory: " + tone?.name + " " + tone?.loadState);
                var pcm = new float[1024];
                Check(tone.GetData(pcm, 512) && pcm.Max() > .1f, "Imported answer tone contains no signal");
                float peak = 0;
                int previousRate = Time.captureFramerate;
                Time.captureFramerate = 60;
                Check(AudioRenderer.Start(), "Could not start Unity audio capture");
                try
                {
                    editorMute.SetValue(null, false);
                    Press("CheckAnswer");
                    Check(UI.Q(className: "feedback") != null, "The confirm button did not grade the answer");
                    double end = EditorApplication.timeSinceStartup + tone.length * .8;
                    while (EditorApplication.timeSinceStartup < end)
                    {
                        Check(!voice.isPlaying, id + ": narration overlaps the answer cue");
                        int channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                        using (var buffer = new Unity.Collections.NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame() * channels, Unity.Collections.Allocator.Temp))
                        {
                            Check(AudioRenderer.Render(buffer), "Could not capture the Unity master mix");
                            foreach (float sample in buffer) peak = Mathf.Max(peak, Mathf.Abs(sample));
                        }
                        yield return null;
                    }
                }
                finally { editorMute.SetValue(null, wasMuted); AudioRenderer.Stop(); Time.captureFramerate = previousRate; }
                Check(audible ? peak > .015f : peak < .003f, $"{id}: output={peak}, effects={audible}, gain={effects.volume}, master={AudioListener.volume}, paused={AudioListener.pause}");
                if (App.ActiveProfile.voiceEnabled)
                {
                    double deadline = EditorApplication.timeSinceStartup + 3;
                    while (!voice.isPlaying && EditorApplication.timeSinceStartup < deadline) yield return null;
                    Check(voice.isPlaying, "The explanation did not follow the cue");
                }
                results.Add($"PASS: {id}, correct={correct}, effects={audible}, output peak={peak:F3}");
                App.StopNarration();
                yield return new EditorWaitForSeconds(.4f);
            }
        }

        private static IEnumerator VerifyReviewReading(bool replay, string report = null)
        {
            var scene = UI.Q<Label>("Situation");
            var prompt = UI.Q<Label>("Title");
            Check(!string.IsNullOrEmpty(scene.text) && scene.worldBound.yMax <= prompt.worldBound.yMin + 1,
                "Personal review must show the scenario before the question");
            var options = UI.Q("Choices").Query<Button>().ToList().Select(b => b.Q<Label>().text);
            var lines = new[] { scene.text, prompt.text }.Concat(options).ToArray();
            Check(lines.SequenceEqual((string[])Field("narrationContext")), "Review reading differs from the displayed question or choices");
            if (replay) Press("NarrationReplay");
            var reading = VerifyPlayedLines(lines, report ?? (replay ? "heard-replay" : "heard-autoplay"));
            while (reading.MoveNext()) yield return reading.Current;
        }

        private static IEnumerator VerifyPlayedLines(string[] lines, string report)
        {
            var entries = LearningNarrationCatalog.Load().entries.ToDictionary(e => e.text);
            var expected = lines.Select(line => Path.GetFileName(entries[line].resource)).ToArray();
            var source = (AudioSource)Field("narrator");
            var heard = new List<string>();
            AudioClip previous = null;
            double deadline = EditorApplication.timeSinceStartup + 65;
            while (App.IsNarrating && EditorApplication.timeSinceStartup < deadline)
            {
                var playing = source.isPlaying ? source.clip : null;
                if (playing != null && playing != previous) heard.Add(playing.name);
                previous = playing;
                yield return null;
            }
            Check(heard.SequenceEqual(expected) && App.MissingNarration.Length == 0,
                "Missing or out-of-order Nisa clips: " + string.Join(", ", heard) + " / " + string.Join(", ", expected));
            File.WriteAllLines(Path.Combine(Folder, report + ".txt"),
                heard.Zip(lines, (file, line) => file + "\t" + line));
            results.Add($"PASS: Nisa played all {lines.Length} lines in order ({report}).");
        }

        private static IEnumerator VerifyChoiceReview()
        {
            var profile = App.ActiveProfile;
            LearningExercise Current() => ((LearningCourse)Field("course")).exercises[(int)Field("exerciseIndex")];
            void Select(LearningChoice choice)
            {
                Press("Answer_" + Array.IndexOf(Current().choices, choice));
                Press("CheckAnswer");
            }
            LearningChoice Wrong(string label) => Current().choices.Single(c => !c.correct && c.label == label);
            App.StartCourse("child-0"); Press("ContinueLesson");
            var vase = Wrong("Vazo"); Select(vase);
            App.StartCourse("child-1"); Press("ContinueLesson");
            for (int i = 0; i < 2; i++) { Select(Current().choices.Single(c => c.correct)); Press("NextExercise"); }
            var parent = Wrong("Sadece babam"); Select(parent);

            var levels = App.Catalog.Levels(false);
            var quiz = levels.Single(l => l.id == "safe-choice");
            foreach (var level in levels.TakeWhile(l => l != quiz)) profile.CompleteGame(level.SaveId, 2, 100, DateTime.Today);
            // Leave the communication question as the only unseen quiz card.
            profile.childQuiz.seen.AddRange(quiz.questions.Where(q => q.id != "safe-choice/q6").Select(q => q.id));
            App.ShowTab("games"); Press("Play_" + quiz.title);
            var round = (LearningLevel)Field("miniLevel");
            var first = round.questions[0];
            Check(first.id == "safe-choice/q6", "The communication question was not shown");
            var video = first.choices.Single(c => c.label == "Görüntülü ara");
            Press("MiniChoice_" + Array.IndexOf(first.choices, video));
            for (int i = 0; i < round.questions.Length; i++) Press("MiniChoice_" + Array.FindIndex(round.questions[i].choices, c => c.correct));

            var expected = new[] { vase.practiceId, parent.practiceId, video.practiceId };
            var disk = new LearningProgress(LearningProgress.Current.SavePath).Data.Active;
            Check(disk.mistakes.SelectMany(m => m.pendingChoiceIds).ToHashSet().SetEquals(expected), "Wrong options missing from saved lesson/quiz answers");
            Press("StartDailyReview");
            var daily = profile.dailyReview;
            Check(daily.cards.Select(c => c.questionId).ToHashSet().SetEquals(expected), "Daily did not select all three matching cases");
            string yesterday = null, tomorrowId = null;
            for (int i = 0; i < 3; i++)
            {
                yield return new EditorWaitForSeconds(.3f);
                var q = Current();
                var reading = VerifyReviewReading(true, "choice-" + q.id.Split('/').Last());
                while (reading.MoveNext()) yield return reading.Current;
                double noticeDeadline = EditorApplication.timeSinceStartup + 20;
                while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < noticeDeadline) yield return null;
                CheckLessonLayout("Wrong choice: " + q.id);
                var capture = q.id == vase.practiceId ? "cantada-vazo-tekrari" : q.id == parent.practiceId ? "aile-plani" : "haberlesme";
                var picture = UI.Q("ReviewScene");
                Check(picture.ClassListContains(App.Catalog.ReviewSceneFor(q)) && picture.resolvedStyle.backgroundImage.texture != null && picture.worldBound.height >= 80,
                    "Expected the illustrated setting for " + q.id);
                if (q.id == vase.practiceId) yesterday = q.situation;
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder, capture + ".png"));
                yield return new EditorWaitForSeconds(.16f);
                var answer = q.id == vase.practiceId ? q.choices.Single(c => c.label == "Radyo" && !c.correct) :
                    q.choices.Single(c => c.correct);
                if (q.id == vase.practiceId)
                {
                    Check(q.choices.Select(c => c.label).ToHashSet().SetEquals(new[] { "Düdük", "El feneri", "Radyo" }),
                        "The vase practice did not ask the child to choose between three real tools");
                    tomorrowId = answer.practiceId;
                }
                Press("Answer_" + Array.IndexOf(q.choices, answer));
                yield return new EditorWaitForSeconds(.25f);
                var checkAction = UI.Q<Button>("CheckAnswer");
                Check(checkAction.enabledSelf &&
                    UI.Q("Choices").Query<Button>(className: "choice-selected").ToList().Count == 1,
                    "Review selection must enable checking and mark exactly one answer");
                Check(ContrastRatio(checkAction.resolvedStyle.color, checkAction.resolvedStyle.backgroundColor) >= 4.5f,
                    "Selected review action is hard to read");
                if (q.id == parent.practiceId)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "aile-plani-yanit-secimi.png"));
                    yield return new EditorWaitForSeconds(.16f);
                }
                Press("CheckAnswer");
                yield return new EditorWaitForSeconds(.3f);
                CheckLessonLayout("Review feedback / " + q.id);
                if (q.id == vase.practiceId)
                {
                    var original = new Vector2Int(Screen.width, Screen.height);
                    foreach (var size in new[] { new Vector2Int(768, 1024), original })
                    {
                        var resize = SelectReviewSize(size.x, size.y);
                        while (resize.MoveNext()) yield return resize.Current;
                        CheckLessonLayout("Bag feedback at " + size);
                    }
                }
                Press("NextExercise");
            }
            Check(daily.completed && UI.Q("DailySummary") != null, "Choice practice did not finish at the daily summary");
            daily.date = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            App.ShowTab("education"); Press("StartDailyReview");
            var next = Current();
            Check(next.id == tomorrowId && tomorrowId != vase.practiceId && next.situation != yesterday &&
                daily.Exercises(App.Catalog.ChildDailyQuestions).All(q => q.skill == next.skill),
                "Tomorrow's practice did not follow the newly chosen radio in a fresh setting while the other topics rested");
            yield return new EditorWaitForSeconds(.3f);
            var tomorrow = VerifyReviewReading(true, "choice-next-day");
            while (tomorrow.MoveNext()) yield return tomorrow.Current;
            results.Add("PASS: family, communication and bag choices were saved from real UI answers and led to their own narrated scenarios; the missed choice returned the next day.");

            Invoke("ShowMistakes"); Press("StartPersonalReview");
            var perfume = Wrong("Parfüm"); Select(perfume);
            var rootMistake = new LearningProgress(LearningProgress.Current.SavePath).Data.Active.mistakes.Single(m => m.questionId == "child-0/q1");
            Check(rootMistake.pendingChoiceIds.First() == perfume.practiceId, "The short personal review lost the newly chosen distractor");

            // An older room supplies untagged, shuffled options. Keep its ordering while recovering local follow-ups.
            var oldRoom = JsonUtility.FromJson<LearningLevel>(JsonUtility.ToJson(quiz));
            var oldQuestion = oldRoom.questions.Single(q => q.id == first.id);
            oldRoom.questions = new[] { oldQuestion };
            Array.Reverse(oldQuestion.choices);
            var labels = oldQuestion.choices.Select(c => c.label).ToArray();
            foreach (var c in oldQuestion.choices) c.practiceId = null;
            var levelField = typeof(LearningAppController).GetField("miniLevel", Private);
            var priorLevel = levelField.GetValue(App);
            try { levelField.SetValue(App, oldRoom); Invoke("BindOnlineQuizArt"); }
            finally { levelField.SetValue(App, priorLevel); }
            Check(oldQuestion.choices.Select(c => c.label).SequenceEqual(labels) &&
                oldQuestion.choices.Single(c => c.label == video.label).practiceId == video.practiceId, "Legacy room did not bind the displayed option");
            results.Add("PASS: the short personal review retained a second bag mistake, and a legacy room recovered its local choice IDs in server order.");

            LearningProgress.Current.AddProfile("Fener tekrarı");
            foreach (var level in levels.TakeWhile(l => l != quiz)) App.ActiveProfile.CompleteGame(level.SaveId, 2, 100, DateTime.Today);
            var quizPractice = App.ActiveProfile.childQuiz;
            quizPractice.seen.AddRange(quiz.questions.Where(q => q.id != "safe-choice/gece-cikis").Select(q => q.id));
            App.StartMiniGame(quiz);
            round = (LearningLevel)Field("miniLevel");
            first = round.questions[0];
            Check(first.id == "safe-choice/gece-cikis", "Expected the opening flashlight question");
            Press("MiniChoice_" + Array.FindIndex(first.choices, c => c.label == "Vazo"));
            for (int i = 0; i < 3; i++)
            {
                Check(i == 0 || round.questions[i].skill != first.skill, "The bag retry came before two intervening questions");
                Press("MiniChoice_" + Array.FindIndex(round.questions[i].choices, c => c.correct));
            }
            var transfer = round.questions[3];
            var buttons = UI.Q("QuizChoices").Query<Button>(className: "quiz-choice").ToList();
            var displayed = buttons.Select(b => b.Q<Label>("ChoiceLabel").text).ToArray();
            Check(transfer.id == "safe-choice/uc-aracla-aydinlatma" && transfer.situation != first.situation &&
                buttons.All(b => b.Q<Image>("ChoiceArt").image != null) && displayed.ToHashSet().SetEquals(new[] { "El feneri", "Radyo", "Düdük" }),
                "The vase retry must show a different situation and three illustrated tools");
            var quizLines = new[] { UI.Q<Label>("QuizSituation").text, UI.Q<Label>("QuizPrompt").text }.Concat(displayed).ToArray();
            var quizReading = VerifyPlayedLines(quizLines, "quiz-vazo-aktarimi");
            while (quizReading.MoveNext()) yield return quizReading.Current;
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "quiz-vazo-aktarimi.png"));
            yield return new EditorWaitForSeconds(.16f);
            results.Add("PASS: after two unrelated questions the flashlight quiz used a new setting, three illustrated tools and the displayed Nisa reading order.");
        }

        private static IEnumerator VerifySafetyChoiceReview(string mode)
        {
            bool firstAid = mode == "-firstAidReviewOnly", news = mode == "-newsReviewOnly";
            bool assembly = mode == "-assemblyReviewOnly";
            if (firstAid || news || assembly)
            {
                var phone = SelectReviewSize(750, 1334);
                while (phone.MoveNext()) yield return phone.Current;
            }
            var levels = App.Catalog.Levels(false);
            var quiz = levels.Single(l => l.id == "safe-choice");
            var bank = App.Catalog.ChildDailyQuestions;
            var examples = assembly ? new[] {
                ("safe-choice/q7", "Yola otur", "toplanma-yol"),
                ("safe-choice/q7", "Binaya geri dön", "bulusmada-geri-donus"),
                ("safe-choice/q2", "Balkona çık", "aileyi-balkonda-arama"),
                ("safe-choice/bulusma-catlak-eve-donus", "Eşya almak için içeri girerim", "esya-icin-donus"),
                ("safe-choice/bulusma-kontrolu-bekleme", "Hemen içeri girerim", "yetkiliyi-bekleme") } : news ? new[] {
                ("safe-choice/arkadastan-gelen-soz", "Hemen herkese iletmek", "haber-iletme"),
                ("safe-choice/arkadastan-gelen-soz", "Sürekli ara", "haber-tekrar-arama"),
                ("safe-choice/haber-duyuru-basladi", "Önemsemeden oturup beklerim", "resmi-duyuru"),
                ("safe-choice/haber-duyuru-basladi", "Korkup herkese hemen söylerim", "soylentiyi-anlatma"),
                ("safe-choice/haber-kesin-diye-anlatma", "Yeni büyük deprem olacak", "deprem-tahmini") } : firstAid ? new[] {
                ("safe-choice/bleeding-safety-wave", "Yaranın üzerine su dökerim", "kanamada-su"),
                ("safe-choice/bleeding-safety-wave", "Onu kaldırmaya çalışırım", "kanamada-kaldirma"),
                ("safe-choice/avoid-moving-safety-panic", "Onu kaldırmaya çalışırım", "yaraliyi-kaldirma"),
                ("safe-choice/avoid-moving-safety-panic", "Sarsıp uyandırmaya çalışırım", "yaraliyi-sarsma"),
                ("safe-choice/emergency-call-safety-rumor", "İyiyim", "112-konum"),
                ("safe-choice/emergency-call-safety-only-self", "Yeni büyük deprem olacak", "112-soylenti") } : mode == "-hazardReviewOnly" ? new[] {
                ("safe-choice/q5", "Çakmak yak", "gaz-cakmak"),
                ("safe-choice/q5", "Düğmeye bas", "gaz-dugme"),
                ("safe-choice/q11", "Dokun", "kablo-dokunma"),
                ("safe-choice/q11", "Su dök", "kablo-su"),
                ("safe-choice/q8", "Sürekli bağır", "enkaz-bagirma"),
                ("safe-choice/q8", "Toz kaldır", "enkaz-toz") } : new[] {
                ("safe-choice/q1", "Pencereye koş", "cok-kapan-tutun"),
                ("safe-choice/okuldan-cikis", "Asansörle aşağı inerim", "guvenli-tahliye"),
                ("safe-choice/q4", "Dolaba yaslan", "artci-sarsinti"),
                ("safe-choice/aracta-artci", "Hemen dışarı fırlarım", "aracta-artci"),
                ("safe-choice/q10", "Vitrin kenarı", "acik-alana-cikis") };
            foreach (var (sourceId, label, name) in examples)
            {
                LearningProgress.Current.AddProfile(name);
                var p = App.ActiveProfile;
                foreach (var l in levels.TakeWhile(l => l != quiz)) p.CompleteGame(l.SaveId, 2, 100, DateTime.Today);
                p.childQuiz.seen.AddRange(quiz.questions.Where(q => q.id != sourceId).Select(q => q.id));
                App.StartMiniGame(quiz);
                var round = ((LearningLevel)Field("miniLevel")).questions;
                var source = round[0];
                var wrong = source.choices.Single(c => !c.correct && c.label == label);
                Check(source.id == sourceId && !string.IsNullOrEmpty(wrong.practiceId), "Unexpected source for " + name);
                Press("MiniChoice_" + Array.IndexOf(source.choices, wrong));
                if (name == "kablo-su")
                {
                    // Earlier releases saved the label and retry delay before this choice had a practice ID.
                    p.childQuiz.retries.Single().practiceId = null;
                    var record = p.mistakes.Single(m => m.questionId == sourceId);
                    record.pendingChoiceIds = null; record.choiceCount = 0;
                }
                for (int i = 0; i < 3; i++)
                {
                    Check(i == 0 || round[i].skill != source.skill, "Retry came early for " + name);
                    Press("MiniChoice_" + Array.FindIndex(round[i].choices, c => c.correct));
                }
                var transfer = round[3];
                Check(transfer.retryFor.Contains(wrong.practiceId) && transfer.situation != source.situation, "Wrong quiz transfer for " + name);
                if (name == "kablo-su") results.Add("PASS: the old wire retry recovered the child's saved water choice.");
                var buttons = UI.Q("QuizChoices").Query<Button>(className: "quiz-choice").ToList();
                var lines = new[] { UI.Q<Label>("QuizSituation").text, UI.Q<Label>("QuizPrompt").text }
                    .Concat(buttons.Select(b => b.Q<Label>("ChoiceLabel").text)).ToArray();
                Check(buttons.Count == 3 && buttons.All(b => b.Q<Image>("ChoiceArt").image != null), "Missing quiz art for " + name);
                var reading = VerifyPlayedLines(lines, name + "-quiz"); while (reading.MoveNext()) yield return reading.Current;
                if (firstAid || news || assembly)
                {
                    Check(buttons.All(b => !b.Q<Label>("ChoiceLabel").isElided), "A quiz answer was clipped for " + name);
                    if (name == "112-konum" || name == "haber-iletme" || name == "toplanma-yol")
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, assembly ? "toplanma-quiz.png" : news ? "duyuru-quiz.png" : "112-quiz.png"));
                        yield return new EditorWaitForSeconds(.2f);
                    }
                }
                for (int i = 3; i < round.Length; i++) Press("MiniChoice_" + Array.FindIndex(round[i].choices, c => c.correct));
                Press("StartDailyReview");
                var daily = p.dailyReview;
                var first = daily.Exercises(bank)[0];
                Check(first.id == wrong.practiceId && first.situation != source.situation && first.situation != transfer.situation,
                    "Daily practice must give the selected mistake another setting after the quiz for " + name);
                yield return new EditorWaitForSeconds(.3f);
                reading = VerifyReviewReading(true, name + "-gunluk"); while (reading.MoveNext()) yield return reading.Current;
                CheckLessonLayout(name);
                if (news || assembly || (firstAid && first.prompt == "112'ye ne dersin?"))
                {
                    var answers = UI.Q("Choices").Query<Button>(className: "choice").ToList();
                    Check(answers.Count == 2 && answers.All(b => !b.Q<Label>().isElided &&
                        b.Q<Image>(className: "art")?.worldBound.height >= 24f), "The daily answer or its illustration was crowded on the phone for " + name);
                }
                // Unlocking the quiz in this fixture queues several unrelated achievement banners.
                Invoke("ClearBadgeNotices"); yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + ".png"));
                yield return new EditorWaitForSeconds(.2f);
                var nextWrong = first.choices.First(c => !c.correct);
                var deck = daily.Exercises(bank);
                for (int i = 0; i < deck.Length; i++)
                {
                    int index = i == 0 ? Array.FindIndex(deck[i].choices, c => c.label == nextWrong.label) : Array.FindIndex(deck[i].choices, c => c.correct);
                    Press("Answer_" + index); Press("CheckAnswer"); Press("NextExercise");
                }
                Check(daily.completed && UI.Q("DailySummary") != null, "Missing daily summary for " + name);
                daily.date = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                App.ShowTab("education"); Press("StartDailyReview");
                var next = daily.Exercises(bank)[0];
                Check(next.id == nextWrong.practiceId && next.situation != first.situation, "Next day lost the selected answer for " + name);
                if (news || assembly) Check(next.situation != transfer.situation && next.situation != source.situation, "Next day repeated the quiz incident for " + name);
                yield return new EditorWaitForSeconds(.3f);
                reading = VerifyReviewReading(true, name + "-ertesi-gun"); while (reading.MoveNext()) yield return reading.Current;
                results.Add("PASS: " + name + " followed the selected quiz and daily choices, including next-day Nisa playback.");
            }
        }

        private static IEnumerator VerifyDailyQuizReview()
        {
            var profile = App.ActiveProfile;
            App.ShowTab("education");
            Check(UI.Q<Button>("StartDailyReview")?.enabledSelf == false, "Daily lesson should wait for a child's first mistake");
            var bank = App.Catalog.ChildDailyQuestions;
            var lessonMiss = bank.Single(q => q.id == "child-1/q3");
            profile.CompleteCourse("child-0", DateTime.Today);
            App.ShowTab("education"); Press("Map_child-1"); Press("Derse başla"); Press("ContinueLesson");
            Grade(true); Press("NextExercise"); Grade(true); Press("NextExercise");
            Grade(false); Press("Tekrar dene"); Grade(true); Press("NextExercise");
            var daily = profile.dailyReview;
            Check(UI.Q("DailyReviewSlot")?.Q<Button>("StartDailyReview")?.enabledSelf == true &&
                daily.Exercises(bank).All(q => q.skill == lessonMiss.skill) && profile.mistakes.Single().questionId == lessonMiss.id,
                "Lesson result did not offer the child's lesson-only topic");
            Press("FinishLesson");
            var levels = App.Catalog.Levels(false);
            var quiz = levels.Single(l => l.type == "quiz");
            foreach (var level in levels.TakeWhile(l => l != quiz)) profile.CompleteGame(level.SaveId, 2, 100, DateTime.Today);
            profile.resumeCourse = "child-0"; profile.resumeExercise = 2;
            // The mixed-summary exercise needs two quiz topics distinct from the family-plan course.
            profile.childQuiz.seen.AddRange(quiz.questions.Where(q => q.id != "safe-choice/q1" && q.id != "safe-choice/q4").Select(q => q.id));
            App.ShowTab("games"); Press("Play_" + quiz.title);
            var round = (LearningLevel)Field("miniLevel");
            var weak = new HashSet<string> { lessonMiss.skill };
            for (int i = 0; i < round.questions.Length; i++)
            {
                var q = round.questions[i];
                if (i < 2) { Press("MiniChoice_" + Array.FindIndex(q.choices, c => !c.correct)); weak.Add(q.skill); }
                Press("MiniChoice_" + Array.FindIndex(q.choices, c => c.correct));
            }
            int xp = profile.xp, activities = profile.todayActivities;
            Check(UI.Q("BagReward")?.Q<Button>("StartDailyReview")?.enabledSelf == true && daily.cards.Count == 3 &&
                weak.SetEquals(daily.Exercises(bank).Select(q => q.skill)), "Quiz result did not combine the lesson and quiz mistakes");
            Press("StartDailyReview");
            double deadline = EditorApplication.timeSinceStartup + 12;
            while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < deadline) yield return null;
            yield return new EditorWaitForSeconds(.3f);
            CheckLessonLayout("Mixed daily review");
            Check(UI.Q<Label>("Chapter").text == "Günlük kişisel tekrar" && (int)Field("exerciseIndex") == 0, "Daily lesson did not open at its first question");
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "gunluk-tekrar-dersi.png"));
            var reading = VerifyReviewReading(true); while (reading.MoveNext()) yield return reading.Current;
            void Grade(bool correct)
            {
                var q = ((LearningCourse)Field("course")).exercises[(int)Field("exerciseIndex")];
                Press("Answer_" + Array.FindIndex(q.choices, c => c.correct == correct)); Press("CheckAnswer");
            }
            Grade(false);
            Check(UI.Q("Feedback").Query<Label>().ToList().Any(l => l.text.Contains("Doğru yanıt")), "Daily miss did not show the correct answer");
            var expected = daily.Exercises(bank);
            Press("LeaveLesson");
            Check(UI.Q<Label>("DailyReviewAction").text.StartsWith("Devam et"), "Map lost daily progress on exit");
            var saved = new LearningProgress(LearningProgress.Current.SavePath).Data.Active.dailyReview;
            Check(saved.Answered == 1 && saved.Correct == 0 && !saved.completed, "Interrupted daily answer missing from disk");
            Press("CloseLessonMap"); Press("StartDailyReview");
            var visibleChoices = UI.Q("Choices").Query<Button>().ToList().Select(b => b.Q<Label>().text);
            Check((int)Field("exerciseIndex") == 1 && UI.Q<Label>("Situation").text == expected[1].situation &&
                visibleChoices.SequenceEqual(expected[1].choices.Select(c => c.label)), "List resumed a different scenario or option order");
            Check(expected[1].skill == lessonMiss.skill && UI.Q<Label>("Heading").text == lessonMiss.skill,
                "Quiz mistakes displaced the course-only skill");
            yield return null;
            reading = VerifyReviewReading(false); while (reading.MoveNext()) yield return reading.Current;
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "dersteki-konuyu-tekrar.png"));
            yield return null;
            typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { 750, 1334, "Daily review 750x1334", false });
            deadline = EditorApplication.timeSinceStartup + 8;
            while ((Screen.width != 750 || Screen.height != 1334) && EditorApplication.timeSinceStartup < deadline)
            { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
            Check(Screen.width == 750 && Screen.height == 1334, "Daily review phone resolution unavailable");
            for (int i = 1; i < expected.Length; i++) { Grade(true); Press("NextExercise"); }
            yield return null;
            var summary = UI.Q("DailySummary");
            Check(summary != null && summary.Q<Label>("SummaryScore").text == "3 soruda 2 doğru", "Missing daily completion score");
            var recorded = App.Catalog.dailySummaryLines.ToDictionary(line => line.skill, line => line.text);
            var summaryReading = new List<string> { "Bu bölümü tamamladın." };
            foreach (var section in new[] { "Recalled", "Tomorrow" })
            {
                var group = summary.Q(section);
                var skills = (section == "Recalled" ? expected.Skip(1) : expected.Take(1)).Select(q => q.skill).ToArray();
                Check(group.Query<Label>("Skill").ToList().Select(l => l.text).SequenceEqual(skills), "Wrong skills in " + section);
                var visible = group.Query<Label>("Reminder").ToList().Select(l => l.text).ToArray();
                Check(visible.SequenceEqual(skills.Select(skill => recorded[skill])), "Wrong reminder in " + section);
                summaryReading.Add(group.Q<Label>("Heading").text); summaryReading.AddRange(visible);
            }
            Check(summaryReading.SequenceEqual((string[])Field("narrationContext")), "Spoken summary differs from the two visible lists");
            var summaryScroll = summary.Q<ScrollView>("SummaryScroll").contentViewport.worldBound;
            foreach (var label in summary.Query<Label>("Skill").ToList())
                Check(!label.isElided && label.worldBound.yMin >= summaryScroll.yMin - 1 && label.worldBound.yMax <= summaryScroll.yMax + 1,
                    "Daily topic clipped on a phone: " + label.text);
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "gunluk-konu-ozeti.png"));
            reading = VerifyPlayedLines(summaryReading.ToArray(), "heard-daily-summary"); while (reading.MoveNext()) yield return reading.Current;
            var finishButton = summary.Q<Button>("FinishReview"); var replayButton = summary.Q<Button>("NarrationReplay");
            foreach (var target in new[] { finishButton, replayButton })
            {
                var picked = UI.panel.Pick(target.worldBound.center);
                Check(target.worldBound.height >= 44 && (picked == target || target.Contains(picked)), "Untappable daily summary control " + target.name);
            }
            Press("FinishReview");
            Check(daily.completed && UI.Q<Button>("StartDailyReview").enabledSelf && UI.Q<Label>("DailyReviewAction").text.StartsWith("Özeti gör") &&
                profile.todayActivities == activities + 1 && profile.xp == xp && profile.resumeCourse == "child-0" && profile.resumeExercise == 2,
                "Daily completion changed the course checkpoint or credited the wrong activity count");
            string completedDeck = JsonUtility.ToJson(daily);
            var savedSummary = new LearningProgress(LearningProgress.Current.SavePath).Data.Active.dailyReview;
            Check(savedSummary.completed && savedSummary.TopicResults(bank).SequenceEqual(daily.TopicResults(bank)),
                "A completed summary could not be reconstructed from the child's saved work");
            profile.voiceAutoplay = false; Press("StartDailyReview");
            Check(UI.Q("DailySummary") != null && !App.IsNarrating, "Reopened summary ignored autoplay preference");
            Press("NarrationReplay");
            reading = VerifyPlayedLines(summaryReading.ToArray(), "heard-summary-replay"); while (reading.MoveNext()) yield return reading.Current;
            Press("NarrationReplay"); Press("NarrationStop"); Check(!App.IsNarrating, "Summary stop did not stop Nisa");
            Press("NarrationReplay"); Invoke("Back");
            Check(!App.IsNarrating && completedDeck == JsonUtility.ToJson(daily) && profile.todayActivities == activities + 1,
                "Leaving or replaying the summary changed progress or leaked audio");
            profile.voiceAutoplay = true;
            results.Add("PASS: the daily summary lists remembered and tomorrow's skills and reopens on a 750x1334 phone without extra credit.");
            daily.date = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            App.ShowTab("education");
            Check(UI.Q<Button>("StartDailyReview").enabledSelf && daily.Answered == 0 &&
                !daily.cards.Select(c => c.situation).Intersect(expected.Select(q => q.situation)).Any(), "Next day repeated yesterday's lesson");
            Press("StartDailyReview");
            var lesson = (LearningCourse)Field("course");
            Check(lesson.exercises.Length >= 2 && lesson.exercises.All(q => q.skill == expected[0].skill),
                "Tomorrow's lesson must revisit the failed daily skill while the correct skills rest");
            yield return new EditorWaitForSeconds(.3f);
            reading = VerifyReviewReading(true, "heard-next-day"); while (reading.MoveNext()) yield return reading.Current;
            results.Add("PASS: the daily miss returned the next day in a fresh Nisa scenario; correctly recalled skills stayed out.");
            var firstTomorrow = lesson.exercises[0];
            foreach (var topic in bank.GroupBy(q => q.skill))
            {
                var longest = topic.SelectMany(q => q.DailyScenarios().Select(scene => (q, scene)))
                    .Select(item => item.q.ForDaily(item.scene, 31))
                    .OrderByDescending(q => q.prompt.Length + q.situation.Length + q.choices.Max(c => c.label.Length)).First();
                lesson.exercises[0] = longest;
                Invoke("RenderExercise"); yield return new EditorWaitForSeconds(.26f);
                CheckLessonLayout("Daily phone / " + topic.Key);
                var picture = UI.Q("ReviewScene");
                var sceneClass = App.Catalog.ReviewSceneFor(longest);
                Check(picture.ClassListContains(sceneClass) && picture.resolvedStyle.backgroundImage.texture != null && picture.worldBound.height > 32,
                    "Missing or collapsed topic illustration for " + topic.Key);
                Check(!UI.Q<Label>("Heading").isElided && !UI.Q<Label>("Situation").isElided && !UI.Q<Label>("Title").isElided &&
                    UI.Q("Choices").Query<Label>().ToList().All(l => !l.isElided), "Daily text clipped for " + topic.Key);
            }
            results.Add($"PASS: longest daily cards across {bank.Select(q => q.skill).Distinct().Count()} lesson and quiz topics fit a 750x1334 phone.");
            foreach (var (id, opening, illustration) in new[]
            {
                ("daily-choice/family-plan/one-parent", "Ailenle küçük", "AilePlani"),
                ("daily-choice/contact/video-call", "Deprem oldu, anneni", "Haberlesme"),
                ("daily-choice/contact/video-call", "Açık bir alanda", "AcikAlan"),
                ("daily-choice/bag-light/bag-light-vase", "Evde ", "AcilCanta"),
                ("daily-choice/bag-light/bag-light-vase", "Sınıfta ", "Sinif"),
                ("safe-choice/signal-safety-shout", "Evde enkaz altında kaldın.", "Enkaz"),
                ("safe-choice/avoid-moving-safety-shake", "Evde yanında ağır yaralı", "IlkYardim"),
                ("safe-choice/haber-duyuru-basladi", "Evde resmi kaynaktan bir mesaj gördün.", "Duyuru"),
                ("safe-choice/bulusma-aileyi-iceride-arama", "Toplanma alanında anneni merak ediyorsun.", "Toplanma"),
                ("safe-choice/bulusma-esyalari-almaya-donus", "Çatlamış, hasarlı bir bina gördün.", "HasarliEv"),
                ("safe-choice/aile-ile-ev-turu", "Şimdi evimizdeki", "EvdeHazirlik"),
                ("child-40/q1", "Araçta güvenli", "Yolculuk")
            })
            {
                var question = bank.Single(q => q.id == id);
                var situation = question.DailyScenarios().First(s => s.StartsWith(opening, StringComparison.Ordinal));
                lesson.exercises[0] = question.ForDaily(situation, 31);
                Invoke("RenderExercise"); yield return new EditorWaitForSeconds(.26f);
                Check(UI.Q("ReviewScene").resolvedStyle.backgroundImage.texture?.name == illustration,
                    "Wrong setting for " + situation + " (expected " + illustration + ")");
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "ortam-" + illustration + ".png"));
                yield return new EditorWaitForSeconds(.16f);
            }
            results.Add("PASS: the five-town settings, rescue, first aid, radio, assembly area and damaged house illustrations reached the phone UI.");
            var tabletSize = SelectReviewSize(768, 1024);
            while (tabletSize.MoveNext()) yield return tabletSize.Current;
            foreach (var question in bank.Where(q => (q.dailyChoices?.Length > 0 ? q.dailyChoices : q.choices).Length >= 4))
            {
                string scene = question.DailyScenarios().OrderByDescending(s => s.Length).FirstOrDefault();
                lesson.exercises[0] = scene == null ? question.ForReview() : question.ForDaily(scene, 31);
                Invoke("RenderExercise");
                yield return new EditorWaitForSeconds(.26f);
                CheckLessonLayout("Daily tablet with four answers / " + question.id);
                if (UI.Q<Button>("LessonHintToggle") != null) Press("LessonHintToggle");
                yield return new EditorWaitForSeconds(.26f);
                CheckLessonLayout("Daily tablet with four answers and hint / " + question.id);
            }
            results.Add("PASS: four-choice daily questions remain reachable with the hint open on a 768x1024 tablet.");
            var phoneSize = SelectReviewSize(750, 1334);
            while (phoneSize.MoveNext()) yield return phoneSize.Current;
            lesson.exercises[0] = firstTomorrow; Invoke("RenderExercise");
            for (int i = 0; i < lesson.exercises.Length; i++) { Grade(i > 0); Press("NextExercise"); }
            summary = UI.Q("DailySummary"); yield return null;
            Check(summary.Q("Recalled").resolvedStyle.display == DisplayStyle.None &&
                summary.Q("Tomorrow").Query<Label>("Skill").ToList().Single().text == firstTomorrow.skill,
                "A repeated topic with a mixed result must appear only once under tomorrow");
            Press("FinishReview");
            profile.adult = true; App.ShowTab("education"); Check(UI.Q("StartDailyReview") == null, "Child daily lesson leaked into adult education");
            LearningProgress.Current.AddProfile("Yeni öğrenci"); App.ShowTab("education");
            Check(UI.Q<Button>("StartDailyReview")?.enabledSelf == false, "Another child inherited a daily lesson");
            Press("Map_child-0"); Press("Derse başla"); Press("ContinueLesson");
            Grade(false); Press("Tekrar dene"); Grade(false); Press("Tekrar dene");
            Grade(false); Press("Bir kez daha deneyelim"); Press("ContinueLesson");
            Grade(true); Press("NextExercise");
            Grade(true); Press("NextExercise"); Grade(true); Press("NextExercise");
            yield return new EditorWaitForSeconds(.4f);
            var safe = UI.Q("SafeArea"); var area = safe.LocalToWorld(safe.contentRect);
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "ders-sonucundan-tekrar.png"));
            yield return null;
            foreach (var name in new[] { "StartDailyReview", "NextCourse", "FinishLesson" })
            {
                var button = UI.Q<Button>(name); var rect = button.worldBound; var hit = UI.panel.Pick(rect.center);
                Check(button.enabledInHierarchy && rect.height >= 44 && rect.yMin >= area.yMin && rect.yMax <= area.yMax + 1 &&
                    (hit == button || button.Contains(hit)), $"Untappable {name}: {rect}, height {rect.height:F3}, safe {area}, hit {hit?.name}");
            }
            Press("StartDailyReview");
            Check(UI.Q<Label>("Chapter").text == "Günlük kişisel tekrar" && App.ActiveProfile.mistakes.All(m => m.questionId.StartsWith("child-")),
                "A new child could not start the daily lesson directly from a course result");
            string opened = JsonUtility.ToJson(App.ActiveProfile.dailyReview);
            Press("LeaveLesson");
            var extra = App.Catalog.ChildQuizQuestions[0];
            App.ActiveProfile.RecordMistake(extra.prompt, extra.choices.First(c => !c.correct).label, extra.choices.Single(c => c.correct).label, extra.id);
            App.ShowTab("education");
            Check(JsonUtility.ToJson(App.ActiveProfile.dailyReview) == opened, "An opened, unanswered lesson was reshuffled by a later quiz");
            results.Add("PASS: a lesson mistake alone opens daily practice directly from the 750x1334 completion screen and keeps an opened lesson stable.");
            results.Add("PASS: mistakes from a real course and quiz, lesson result entry, mixed daily lesson, Nisa playback on a course-only topic, resume, next-day rotation and profile isolation.");
            LearningProgress.Current.AddProfile("Ece"); var resting = App.ActiveProfile;
            resting.RecordMistake(lessonMiss.prompt, "", "", lessonMiss.id);
            var yesterday = DateTime.Today.AddDays(-1);
            var prior = resting.dailyReview;
            prior.Prepare(resting, bank, yesterday);
            for (int i = 0; i < prior.cards.Count; i++) prior.Answer(resting, yesterday, i, true);
            App.ShowTab("education"); yield return null;
            Check(!UI.Q<Button>("StartDailyReview").enabledSelf && UI.Q<Label>("DailyReviewTopics").text == "Sıradaki tekrarın yarın.",
                "A child who recalled the only due topic was not shown the next practice day");
            results.Add("PASS: the education screen shows when the next spaced practice is due.");
            resting.RecordMistake(lessonMiss.prompt, "", "", lessonMiss.id);
            resting.voiceEnabled = false; App.ShowTab("education"); Press("StartDailyReview");
            for (int i = 0; i < prior.cards.Count; i++) { Grade(true); Press("NextExercise"); }
            summary = UI.Q("DailySummary"); yield return null;
            Check(summary.Q("Tomorrow").resolvedStyle.display == DisplayStyle.None &&
                summary.Q("Recalled").Query<Label>("Skill").ToList().Single().text == lessonMiss.skill &&
                !App.IsNarrating && !summary.Q<Button>("NarrationReplay").enabledSelf,
                "All-correct or muted summary showed the wrong topics or played audio");
            Press("FinishReview");
            results.Add("PASS: single-topic, all-correct and mixed answers produce the matching visible groups and respect muted narration.");
        }

        private static IEnumerator VerifyPersonalReview()
        {
            var profile = App.ActiveProfile;
            void Grade(bool correct)
            {
                var session = (LearningCourse)Field("course");
                var question = session.exercises[(int)Field("exerciseIndex")];
                Press("Answer_" + Array.FindIndex(question.choices, c => c.correct == correct));
                Press("CheckAnswer");
            }
            void FinishChildCourse()
            {
                var session = (LearningCourse)Field("course");
                foreach (var e in session.exercises)
                {
                    if (e.kind == "info") Press("ContinueLesson");
                    else { Grade(true); Press("NextExercise"); }
                }
            }
            App.ShowTab("education");
            Check(UI.Q("StartPersonalReview") == null, "A new profile received a review");
            Press("Map_child-0"); Press("Derse başla"); Press("ContinueLesson");
            Grade(true); Press("NextExercise"); Grade(true); Press("NextExercise");
            Grade(false); Press("Tekrar dene"); Grade(true); Press("NextExercise");
            var missed = profile.mistakes.Single();
            Press("NextCourse");
            Check(UI.Q("AcceptReview") == null && App.CurrentCourseId == "child-1", "Review appeared after only one course");
            FinishChildCourse(); Press("NextCourse"); Press("AcceptReview");
            double noticeDeadline = EditorApplication.timeSinceStartup + 12;
            while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < noticeDeadline) yield return null;
            yield return new EditorWaitForSeconds(.3f);
            CheckLessonLayout("First personal review");
            Check(UI.Q<Label>("Title").text == missed.question && UI.Q<Label>("Hearts").text == "1 / 1", "Wrong question in first review");
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "kisisel-tekrar.png"));
            yield return new EditorWaitForSeconds(.35f);
            var reading = VerifyReviewReading(true);
            while (reading.MoveNext()) yield return reading.Current;
            Grade(true); Press("NextExercise"); Press("FinishReview");
            Check(App.CurrentCourseId == "child-2" && profile.resumeCourse == "child-2" && profile.resumeExercise == 0 &&
                profile.resumeMistakes == 0 && profile.xp == 60 && profile.completed.Count == 2 && missed.reviewWins == 1, "Review changed ordinary progress");
            for (int i = 0; i < 3; i++) { FinishChildCourse(); Press("NextCourse"); }
            Press("SkipReview");
            Check(App.CurrentCourseId == "child-5" && !profile.CanOfferReview, "Deferring a review interrupted the next course");
            App.ShowTab("education");
            noticeDeadline = EditorApplication.timeSinceStartup + 12;
            while (Field("noticeTimer") != null && EditorApplication.timeSinceStartup < noticeDeadline) yield return null;
            yield return new EditorWaitForSeconds(.25f);
            var invite = UI.Q<Button>("StartPersonalReview");
            Check(ContrastRatio(invite.Q<Label>(className: "path-name").resolvedStyle.color, invite.resolvedStyle.backgroundColor) >= 4.5f,
                "Review entry title has insufficient contrast");
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "haritada-tekrar.png"));
            yield return new EditorWaitForSeconds(.35f);
            Press("CloseLessonMap"); Press("StartPersonalReview");
            Check(UI.Q<Label>("Title").text != missed.question, "Second recall repeated the same question despite an alternative");
            yield return null;
            reading = VerifyReviewReading(false);
            while (reading.MoveNext()) yield return reading.Current;
            Grade(true); Press("NextExercise"); Press("FinishReview");
            Check(UI.Q("StartPersonalReview") == null && missed.reviewWins == 2, "Mastered question still offered on the lesson list");
            Check(new LearningProgress(LearningProgress.Current.SavePath).Data.Active.mistakes.Single().reviewWins == 2, "Mastery lost on reload");
            results.Add("PASS: two spaced child recalls, related transfer question, skip, map/list entry, saved mastery, ordinary checkpoint and XP.");

            profile.adult = true; App.StartCourse("adult-1");
            Grade(false); Press("Tekrar dene"); Grade(true); Press("NextExercise");
            Press("ContinueLesson"); Press("AcceptReview");
            int testsTaken = profile.adultQuizAnswered.Count, testsCorrect = profile.adultQuizCorrect.Count;
            Grade(false);
            Check(UI.Q("Feedback").Query<Label>().ToList().Any(l => l.text.Contains("Doğru yanıt")), "Missed review did not explain the answer");
            Press("NextExercise"); Press("FinishReview");
            Check(App.CurrentCourseId == "adult-3" && profile.adultReaderPage == 3 && profile.resumeCourse == "child-5" &&
                profile.adultQuizAnswered.Count == testsTaken && profile.adultQuizCorrect.Count == testsCorrect &&
                profile.mistakes.Single(m => m.mode == "adult").reviewWins == 0, "Adult review changed a test score or checkpoint");
            results.Add("PASS: adult intermission, missed review feedback, adult test scores and return to the reader.");

            LearningProgress.Current.AddProfile("Quiz denemesi"); profile = App.ActiveProfile;
            var levels = App.Catalog.Levels(false);
            var quiz = levels.Single(l => l.type == "quiz");
            foreach (var l in levels.TakeWhile(l => l != quiz)) profile.CompleteGame(l.SaveId, 2, 100, DateTime.Today);
            App.ShowTab("games"); Press("Play_" + quiz.title);
            var game = (LearningLevel)Field("miniLevel");
            var first = game.questions[0];
            int wrong = Array.FindIndex(first.choices, c => !c.correct);
            Press("MiniChoice_" + wrong);
            string feedback = first.choices[wrong].feedback;
            Check(UI.Q<Label>("BagMessage").text == (string.IsNullOrEmpty(feedback) ? first.tip : feedback), "Quiz did not explain the choice");
            foreach (var q in game.questions) Press("MiniChoice_" + Array.FindIndex(q.choices, c => c.correct));
            App.ShowTab("profile"); Press("Hatalarımdan öğren"); Press("StartPersonalReview");
            Check(UI.Q<Label>("Title").text == first.prompt && profile.mistakes.Single().questionId == first.id, "Manual review lost the quiz question");
            Press("LeaveLesson");
            Check(UI.Q("StartPersonalReview") != null && profile.mistakes.Single().reviewWins == 0, "Exiting early credited an unanswered review");
            results.Add("PASS: illustrated quiz feedback, per-profile mistakes, manual practice and early exit.");
        }

        private static IEnumerator VerifyLessonLayouts()
        {
            var lessons = App.Catalog.courses;
            var requested = Environment.GetEnvironmentVariable("DEPREM_LESSON_REVIEW_IDS");
            if (!string.IsNullOrWhiteSpace(requested))
            {
                var ids = requested.Split(',').Select(id => id.Trim()).ToHashSet();
                lessons = lessons.Where(c => ids.Contains(c.id)).ToArray();
                Check(lessons.Length == ids.Count, "Unknown course in lesson layout selection");
            }
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            App.ActiveProfile.adult = false;
            App.ShowTab("education");
            if (UI.Q<Button>("OpenLessonMap") != null) Press("OpenLessonMap");
            yield return new EditorWaitForSeconds(.4f);
            var current = UI.Q(className: "map-current");
            Check(current?.Q(className: "trail-light") != null, "The current stop has no trail lights");
            bool phase = current.ClassListContains("map-pulse");
            double deadline = EditorApplication.timeSinceStartup + 3;
            while (current.ClassListContains("map-pulse") == phase && EditorApplication.timeSinceStartup < deadline) yield return null;
            Check(current.ClassListContains("map-pulse") != phase, "Map pulse did not advance");
            var motionFolder = Environment.GetEnvironmentVariable("DEPREM_LEARNING_MOTION_DIR");
            if (!string.IsNullOrEmpty(motionFolder))
            {
                Directory.CreateDirectory(motionFolder);
                for (int i = 0; i < 36; i++)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(motionFolder, $"journey-{i:D2}.png"));
                    yield return new EditorWaitForSeconds(.1f);
                }
            }
            var scroll = UI.Q<ScrollView>("Body");
            SendWheel(scroll.contentViewport);
            yield return new EditorWaitForSeconds(.2f);
            Check(scroll.scrollOffset.y > 0, "Map did not scroll on wheel input");
            scroll.scrollOffset = Vector2.zero;
            SwipeUp(scroll.contentViewport);
            yield return new EditorWaitForSeconds(.2f);
            Check(scroll.scrollOffset.y > 0, "Map did not scroll on touch input");
            foreach (var size in new[] { new Vector2Int(1536, 2048), new Vector2Int(1080, 2340), new Vector2Int(1080, 1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Lesson review " + size, false });
                deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                {
                    EditorApplication.QueuePlayerLoopUpdate(); yield return null;
                }
                Check(Screen.width == size.x && Screen.height == size.y, "Expected " + size + ", Game View is " + Screen.width + "x" + Screen.height);
                yield return new EditorWaitForSeconds(.2f);
                if (size.x == 1536)
                {
                    var safe = UI.Q("SafeArea");
                    safe.style.paddingTop = 18; safe.style.paddingBottom = 14;
                }
                float promptTop = float.NaN;
                foreach (var lesson in lessons)
                {
                    App.ActiveProfile.adult = lesson.adult;
                    App.StartCourse(lesson.id);
                    for (int step = 0; step < lesson.exercises.Length; step++)
                    {
                        var exercise = lesson.exercises[step];
                        yield return new EditorWaitForSeconds(.13f);
                        CheckLessonLayout(lesson.id);
                        if (lesson.id == "child-0" && step == 0)
                        {
                            yield return new EditorWaitForSeconds(.45f);
                            ScreenCapture.CaptureScreenshot(Folder + "/ders-giris-" + size.y + ".png");
                            var card = UI.Q("Card"); Rect before = card.worldBound;
                            SendWheel(card);
                            SwipeUp(card);
                            yield return new EditorWaitForSeconds(.2f);
                            Check(card.worldBound == before && scroll.scrollOffset == Vector2.zero, "Input moved the fixed lesson");
                        }
                        if (exercise.kind == "info") { Press("ContinueLesson"); continue; }
                        float titleY = UI.Q<Label>("Title").worldBound.yMin;
                        if (float.IsNaN(promptTop)) promptTop = titleY;
                        Check(Mathf.Abs(promptTop - titleY) <= 1, lesson.id + ": question moved from " + promptTop + " to " + titleY);
                        var artViews = UI.Q("Choices").Query<Image>().ToList();
                        if (lesson.adult) artViews.Add(UI.Q("Illustration").Q<Image>());
                        foreach (var picture in artViews)
                            Check(picture.image != null && picture.worldBound.width >= 76 && picture.worldBound.height >= 70,
                                lesson.id + ": illustration too small " + picture.worldBound);
                        if (lesson.id == "adult-14" && size.y == 1920)
                        {
                            yield return new EditorWaitForSeconds(.45f);
                            ScreenCapture.CaptureScreenshot(Folder + "/gas-question.png");
                            yield return new EditorWaitForSeconds(.25f);
                        }

                        if (!lesson.adult)
                        {
                            var hint = UI.Q("LessonHint");
                            Check(!UI.Q<Button>("CheckAnswer").enabledInHierarchy && hint != null && hint.resolvedStyle.display == DisplayStyle.None, lesson.id + ": question must open before its hint or grading");
                            Press("LessonHintToggle");
                            yield return new EditorWaitForSeconds(.08f);
                            CheckLessonLayout(lesson.id + " hint");
                            Check(Mathf.Abs(promptTop - UI.Q<Label>("Title").worldBound.yMin) <= 1, lesson.id + ": hint moved the prompt");
                            Check(hint.resolvedStyle.display != DisplayStyle.None && UI.Q<Label>("Title").resolvedStyle.fontSize > hint.resolvedStyle.fontSize, lesson.id + ": question lost priority");
                            if (lesson.id == "child-0" && step == 1 && size.y == 1920)
                            {
                                ScreenCapture.CaptureScreenshot(Folder + "/ders-ipucu.png");
                                yield return new EditorWaitForSeconds(.16f);
                            }
                            Press("LessonHintToggle");
                            if (lesson.id == "child-0" && step == 1)
                            {
                                yield return new EditorWaitForSeconds(.15f);
                                ScreenCapture.CaptureScreenshot(Folder + "/ders-soru-" + size.y + ".png");
                                yield return new EditorWaitForSeconds(.16f);
                                int livesUsed = App.ActiveProfile.resumeMistakes;
                                Press("Answer_" + Array.FindIndex(exercise.choices, a => a.correct));
                                Check(App.ActiveProfile.resumeMistakes == livesUsed && UI.Q(className: "feedback") == null, "Choosing a different answer before checking must be free");
                            }
                        }
                        // The retry and success sheets can contain different amounts of text.
                        Press("Answer_" + Array.FindIndex(exercise.choices, a => !a.correct));
                        Check(UI.Q<Button>("CheckAnswer").enabledInHierarchy && UI.Q(className: "feedback") == null, "Selecting must not grade the answer");
                        Press("CheckAnswer");
                        yield return new EditorWaitForSeconds(.22f);
                        CheckLessonLayout(lesson.id + " retry");
                        Check(Mathf.Abs(promptTop - UI.Q<Label>("Title").worldBound.yMin) <= 1, lesson.id + ": feedback moved the prompt");
                        if (lesson.id == "adult-14" && size.y == 1920)
                        {
                            ScreenCapture.CaptureScreenshot(Folder + "/gas-feedback.png");
                            yield return new EditorWaitForSeconds(.25f);
                        }
                        if (UI.Q<Button>("Tekrar dene") != null) Press("Tekrar dene");
                        else
                        {
                            Press("Bir kez daha deneyelim");
                            foreach (var previous in lesson.exercises.Take(step))
                            {
                                if (previous.kind == "info") Press("ContinueLesson");
                                else { Press("Answer_" + Array.FindIndex(previous.choices, a => a.correct)); Press("CheckAnswer"); Press("NextExercise"); }
                            }
                        }
                        Press("Answer_" + Array.FindIndex(exercise.choices, a => a.correct));
                        Press("CheckAnswer");
                        yield return new EditorWaitForSeconds(.22f);
                        CheckLessonLayout(lesson.id + " feedback");
                        Check(Mathf.Abs(promptTop - UI.Q<Label>("Title").worldBound.yMin) <= 1, lesson.id + ": correct answer moved the prompt");
                        if (lesson.id == "child-0" && step == 2 && size.y == 1920)
                        {
                            ScreenCapture.CaptureScreenshot(Folder + "/ders-yaniti.png");
                            yield return new EditorWaitForSeconds(.55f);
                        }
                        Press("NextExercise");
                    }
                    if (UI.Q<Button>("FinishLesson") != null)
                    {
                        yield return new EditorWaitForSeconds(.25f);
                        CheckLessonLayout(lesson.id + " reward");
                        if (lesson.id == "child-0" && size.y == 1920)
                        {
                            yield return new EditorWaitForSeconds(.5f);
                            ScreenCapture.CaptureScreenshot(Folder + "/lesson-complete.png");
                            yield return new EditorWaitForSeconds(.25f);
                        }
                        if (lesson.id == "child-0" && size.x == 1536)
                        {
                            yield return new EditorWaitForSeconds(.15f);
                            CheckBadgeNotice("İlk Ders");
                            ScreenCapture.CaptureScreenshot(Folder + "/ders-sonucu-tablet.png");
                            yield return new EditorWaitForSeconds(.55f);
                        }
                    }
                }
                results.Add($"PASS: {lessons.Length} courses, feedback, rewards and narration controls fit at {size}.");
            }
            App.ActiveProfile.adult = false;
        }

        private static void SendWheel(VisualElement target)
        {
            using var wheel = WheelEvent.GetPooled(new Event { type = EventType.ScrollWheel, delta = new Vector2(0, 4), mousePosition = target.worldBound.center });
            wheel.target = target; target.SendEvent(wheel);
        }

        private static void SwipeUp(VisualElement target)
        {
            var touch = new Touch { fingerId = 0, position = target.worldBound.center, phase = TouchPhase.Began, tapCount = 1 };
            target = target.panel.Pick(touch.position);
            using (var down = PointerDownEvent.GetPooled(touch, EventModifiers.None)) { down.target = target; target.SendEvent(down); }
            touch.phase = TouchPhase.Moved; touch.deltaPosition = new Vector2(0, -65); touch.deltaTime = .05f;
            for (int i = 0; i < 2; i++)
            {
                touch.position += touch.deltaPosition;
                using var move = PointerMoveEvent.GetPooled(touch, EventModifiers.None);
                move.target = target; target.SendEvent(move);
            }
            touch.phase = TouchPhase.Ended; touch.deltaPosition = Vector2.zero;
            using var up = PointerUpEvent.GetPooled(touch, EventModifiers.None);
            up.target = target; target.SendEvent(up);
        }

        private static IEnumerator SelectReviewSize(int width, int height)
        {
            typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { width, height, $"Review {width}x{height}", false });
            double deadline = EditorApplication.timeSinceStartup + 7;
            while ((Screen.width != width || Screen.height != height) && EditorApplication.timeSinceStartup < deadline)
            { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
            Check(Screen.width == width && Screen.height == height, "Review size not applied");
            yield return new EditorWaitForSeconds(.25f);
        }

        private static float ContrastRatio(Color foreground, Color background)
        {
            float Luminance(Color c) { var rgb = c.linear; return .2126f * rgb.r + .7152f * rgb.g + .0722f * rgb.b; }
            float ink = Luminance(foreground), paper = Luminance(background);
            return (Mathf.Max(ink, paper) + .05f) / (Mathf.Min(ink, paper) + .05f);
        }

        private static void CheckLessonLayout(string context)
        {
            var viewport = UI.Q("LessonViewport");
            var bounds = viewport.worldBound;
            Check(bounds.height > 100 && UI.Q<ScrollView>("Body").resolvedStyle.display == DisplayStyle.None, context + ": shared scroll is active");
            var safe = UI.Q("SafeArea");
            var safeBounds = safe.LocalToWorld(safe.contentRect);
            var nav = UI.Q("BottomNav");
            float bottom = nav.resolvedStyle.display == DisplayStyle.None ? safeBounds.yMax : nav.worldBound.yMin;
            Check(bounds.yMin >= safeBounds.yMin - 1 && bounds.yMax <= Mathf.Min(bottom, UI.worldBound.yMax) + 1, context + ": viewport exceeds safe area");
            var card = viewport.Q("Card");
            foreach (var element in viewport.Query<TextElement>().ToList())
            {
                if (element is not Button && string.IsNullOrEmpty(element.text)) continue;
                var ancestor = (VisualElement)element;
                while (ancestor != viewport && ancestor.resolvedStyle.display != DisplayStyle.None) ancestor = ancestor.parent;
                if (ancestor != viewport) continue;
                var area = card != null && card.Contains(element) ? card.worldBound : bounds;
                var parent = element.parent.worldBound;
                area = Rect.MinMaxRect(Mathf.Max(area.xMin, parent.xMin), Mathf.Max(area.yMin, parent.yMin),
                    Mathf.Min(area.xMax, parent.xMax), Mathf.Min(area.yMax, parent.yMax));
                var rect = element.worldBound;
                Check(rect.height > 0 && rect.width > 0 && rect.xMin >= area.xMin - 1 && rect.xMax <= area.xMax + 1 &&
                    rect.yMin >= area.yMin - 1 && rect.yMax <= area.yMax + 1, context + ": " + element.name + " " + element.text + " at " + rect + " outside " + area);
                if (element is Button button && button.enabledInHierarchy)
                {
                    var hit = viewport.panel.Pick(rect.center);
                    Check(hit == button || (hit != null && button.Contains(hit)), context + ": covered button " + button.name + " at " + rect + " hit " + hit?.name);
                }
            }
        }
        private static void CheckBadgeNotice(string title)
        {
            var notice = UI.Q("BadgeNotice");
            var safe = UI.Q("SafeArea");
            var area = safe.LocalToWorld(safe.contentRect);
            var banner = notice.worldBound;
            Check(notice.ClassListContains("notice-visible") && notice.resolvedStyle.opacity > .95f &&
                notice.Q<Label>("NoticeTitle").text == title && notice.Q<Image>("NoticeArt").image != null, "Missing visible badge notice for " + title);
            Check(banner.xMin >= area.xMin && banner.xMax <= area.xMax && banner.yMin >= area.yMin - 1 &&
                banner.yMin < area.yMin + 30 && banner.yMax <= area.yMax, "Badge notice outside the safe top edge: " + banner);
            var hit = UI.panel.Pick(banner.center);
            Check(hit != notice && (hit == null || !notice.Contains(hit)), "Badge notice intercepted touch");
        }
        private static void CatchPointer(VisualElement field, EventType type, Vector2 position)
        {
            var phase = type == EventType.MouseDown ? TouchPhase.Began : type == EventType.MouseUp ? TouchPhase.Ended : TouchPhase.Moved;
            var touch = new Touch { fingerId = 0, phase = phase, position = position, tapCount = 1 };
            if (phase == TouchPhase.Began) { using var down = PointerDownEvent.GetPooled(touch, EventModifiers.None); down.target = field; field.SendEvent(down); }
            else if (phase == TouchPhase.Ended) { using var up = PointerUpEvent.GetPooled(touch, EventModifiers.None); up.target = field; field.SendEvent(up); }
            else { using var move = PointerMoveEvent.GetPooled(touch, EventModifiers.None); move.target = field; field.SendEvent(move); }
        }

        private static IEnumerator VerifyCatchBag()
        {
            string capture = Path.Combine(Folder, "catch-review"); Directory.CreateDirectory(capture);
            var setSize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.Static | BindingFlags.NonPublic);
            var safe = UI.Q("SafeArea");
            var bagArt = Resources.Load<Texture2D>("LearningApp/SourceSkin/catch-bag");
            foreach (var size in new[] { new Vector2Int(750, 1334), new Vector2Int(1080, 2340), new Vector2Int(1536, 2048), new Vector2Int(1080, 1920) })
            {
                setSize.Invoke(null, new object[] { size.x, size.y, "Catch review " + size, false });
                double deadline = EditorApplication.timeSinceStartup + 8;
                while ((Screen.width != size.x || Screen.height != size.y) && EditorApplication.timeSinceStartup < deadline)
                { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                Check(Screen.width == size.x && Screen.height == size.y, "Catch resolution mismatch " + size);
                safe.style.paddingTop = size.x == 1536 ? 18 : 0; safe.style.paddingBottom = size.x == 1536 ? 14 : 0;
                foreach (bool adult in new[] { false, true })
                {
                    App.ActiveProfile.adult = adult;
                    var levels = App.Catalog.Levels(adult); var level = levels[5];
                    foreach (var earlier in levels.Take(5))
                        if (!App.ActiveProfile.results.Any(r => r.id == earlier.SaveId)) App.ActiveProfile.CompleteGame(earlier.SaveId, 3, 100, DateTime.Now);
                    typeof(LearningAppController).GetMethod("SyncBadges", Private).Invoke(App, new object[] { true });
                    App.ShowTab("games"); var entry = UI.Q<Button>("Play_" + level.title);
                    var preview = entry?.Q<Image>(className: "level-art");
                    Check(bagArt != null && preview?.image == bagArt, "The game menu lost the painted catch bag");
                    Press(entry.name); yield return new EditorWaitForSeconds(.35f);
                    var board = UI.Q("CatchBoard"); var area = safe.LocalToWorld(safe.contentRect);
                    var field = board.Q("CatchField"); var basket = field.Q("CatchBasket"); var pockets = board.Q("CatchPockets");
                    var originalSlots = pockets.Children().ToArray(); var bounds = field.worldBound;
                    bool Fits(VisualElement e) => e != null && e.worldBound.width > 0 && e.worldBound.height > 0 &&
                        area.xMin - 1 <= e.worldBound.xMin && area.xMax + 1 >= e.worldBound.xMax && area.yMin - 1 <= e.worldBound.yMin && area.yMax + 1 >= e.worldBound.yMax;
                    Check(UI.Q("Body").resolvedStyle.display == DisplayStyle.None && field.resolvedStyle.backgroundImage.texture != null &&
                        field.Q("CatchBagArt").resolvedStyle.backgroundImage.texture == bagArt && originalSlots.Length == (adult ? 9 : 7) &&
                        !((bool)Field("catchStarted")) && (double)Field("miniSeconds") == 0 && field.Q(className: "catch-item") == null &&
                        Mathf.Abs(basket.worldBound.center.x - bounds.center.x) < 3 && bounds.Contains(basket.worldBound.center), "Catch board starts incorrectly " + size);
                    var steer = board.Q<Slider>("CatchSteer");
                    var thumb = steer.Q(className: "unity-base-slider__dragger");
                    foreach (var name in new[] { "BagTitle", "BagCount", "MiniBack", "MiniHelp", "RestartRound", "CatchField", "CatchSteer", "StartCatch", "BagListen", "BagMessage" })
                        Check(Fits(board.Q(name)), "Catch control outside safe area: " + name + " at " + size);
                    Check(bounds.height >= 205 && steer.worldBound.height >= 44 && bounds.yMax <= steer.worldBound.yMin && Fits(thumb) && Fits(thumb.Q("CatchGrip")) &&
                        UI.panel.Pick(basket.worldBound.center) == field, "Covered bag, short playfield or hidden thumb " + size + ": " + bounds);
                    bool phonePreview = !adult && size.y == 1920;
                    bool tabletPreview = adult && size.x == 1536;
                    if (phonePreview) { ScreenCapture.CaptureScreenshot(Path.Combine(capture, "yakala-baslangic.png")); yield return new EditorWaitForSeconds(.16f); }
                    var start = board.Q<Button>("StartCatch");
                    var pick = UI.panel.Pick(start.worldBound.center);
                    Check(pick == start || start.Contains(pick), "Start button covered");
                    CatchPointer(start, EventType.MouseDown, start.worldBound.center); CatchPointer(start, EventType.MouseUp, start.worldBound.center);
                    yield return new EditorWaitForSeconds(.12f);
                    Check((bool)Field("catchStarted") && Mathf.Abs(steer.value - .5f) < .01f, "Starting moved the bag or failed to start");
                    var dragArea = steer.Q(className: "unity-base-slider__drag-container");
                    var farRight = new Vector2(dragArea.worldBound.xMax - 1, dragArea.worldBound.center.y);
                    CatchPointer(dragArea, EventType.MouseDown, thumb.worldBound.center);
                    CatchPointer(dragArea, EventType.MouseDrag, farRight); CatchPointer(dragArea, EventType.MouseUp, farRight);
                    yield return new EditorWaitForSeconds(.12f);
                    Check(steer.value > .95f && basket.worldBound.center.x > bounds.center.x + 25, "Separate steering control did not move the bag");
                    CatchPointer(field, EventType.MouseDown, bounds.center);
                    CatchPointer(field, EventType.MouseDrag, new Vector2(bounds.xMin - 80, bounds.center.y)); yield return new EditorWaitForSeconds(.12f);
                    Check(Mathf.Abs(basket.worldBound.xMin - bounds.xMin) <= 4, "Bag did not follow captured drag to left edge " + basket.worldBound + " in " + bounds + ", left " + basket.style.left + ", started " + Field("catchStarted"));
                    CatchPointer(field, EventType.MouseDrag, new Vector2(bounds.xMax + 80, bounds.yMin)); yield return new EditorWaitForSeconds(.12f);
                    CatchPointer(field, EventType.MouseUp, bounds.center);
                    Check(Mathf.Abs(basket.worldBound.xMax - bounds.xMax) <= 4 && field.worldBound == bounds &&
                        board.Q("CatchReady").resolvedStyle.display == DisplayStyle.None, "Bag escaped field or vertical drag scrolled " + size);
                    var keyboard = new Event { type = EventType.KeyDown, keyCode = KeyCode.LeftArrow };
                    using (var key = KeyDownEvent.GetPooled(keyboard)) { key.target = field; field.SendEvent(key); }
                    yield return new EditorWaitForSeconds(.10f);
                    Check(basket.worldBound.xMax < bounds.xMax - 30, "Keyboard could not move the bag after a touch");
                    Press("MiniHelp"); var paused = (double)Field("miniSeconds");
                    yield return new EditorWaitForSeconds(.32f);
                    Check(UI.Q<Button>("ResumeCatch") != null && Math.Abs((double)Field("miniSeconds") - paused) < .005, "Help did not pause catch time");
                    Press("ResumeCatch");
                    Press("MiniBack"); Press("ResumeMiniGame");
                    var actual = level.goodItems.Concat(level.badItems).ToDictionary(id => id, id =>
                        Resources.Load<Texture2D>("LearningApp/FieldItems/" + App.Catalog.Item(id).textureKey));
                    Check(actual.Values.All(v => v != null), "The catch item pool has missing drawings");
                    bool savedFrame = false;
                    int frames = 0; double nextFrame = 0;
                    double previousInput = EditorApplication.timeSinceStartup;
                    float fingerX = basket.worldBound.center.x;
                    if (phonePreview) CatchPointer(field, EventType.MouseDown, basket.worldBound.center);
                    var rng = UnityEngine.Random.state; UnityEngine.Random.InitState(adult ? 914 : 187);
                    deadline = EditorApplication.timeSinceStartup + 60;
                    while ((bool)Field("miniActive") && EditorApplication.timeSinceStartup < deadline)
                    {
                        var drops = field.Query<Image>(className: "catch-item").ToList();
                        foreach (var d in drops)
                        {
                            var item = (LearningItem)d.userData;
                            Check(actual.TryGetValue(item.id, out var expected) && d.image == expected,
                                "Wrong or missing falling art " + item.id);
                        }
                        var next = drops.Where(d => level.goodItems.Contains(((LearningItem)d.userData).id)).OrderByDescending(d => d.worldBound.y).FirstOrDefault();
                        float x = next != null ? next.worldBound.center.x : bounds.xMin + 18;
                        var at = new Vector2(x, bounds.yMax - 25);
                        double now = EditorApplication.timeSinceStartup;
                        if (phonePreview)
                        {
                            fingerX = Mathf.MoveTowards(fingerX, x, (float)(now - previousInput) * bounds.width * 1.8f);
                            CatchPointer(field, EventType.MouseDrag, new Vector2(fingerX, at.y));
                        }
                        else { CatchPointer(field, EventType.MouseDown, at); CatchPointer(field, EventType.MouseUp, at); }
                        previousInput = now;
                        if ((phonePreview || tabletPreview) && !savedFrame && (int)Field("miniDone") >= 2 &&
                            drops.Count(d => d.worldBound.center.y > bounds.yMin + 42 && d.worldBound.center.y < basket.worldBound.yMin - 5) >= 2)
                        {
                            ScreenCapture.CaptureScreenshot(Path.Combine(capture, tabletPreview ? "yakala-tablet.png" : "yakala-oyun.png"));
                            savedFrame = true;
                            nextFrame = now + .16;
                        }
                        if (phonePreview && savedFrame && frames < 18 && now >= nextFrame)
                        {
                            ScreenCapture.CaptureScreenshot(Path.Combine(capture, $"hareket-{frames:D2}.png"));
                            frames++; nextFrame = now + .16;
                        }
                        yield return null;
                    }
                    UnityEngine.Random.state = rng;
                    if (phonePreview) CatchPointer(UI, EventType.MouseUp, new Vector2(fingerX, bounds.yMax - 25));
                    yield return new EditorWaitForSeconds(.85f);
                    var result = UI.Q("BagReward");
                    Check(result != null && (!phonePreview && !tabletPreview || savedFrame) && (!phonePreview || frames == 18) && App.ActiveProfile.results.Any(r => r.id == level.SaveId),
                        "Catch game, preview or saved result missing " + size);
                    var collected = originalSlots.Select(p => p.userData as LearningItem).ToArray();
                    Check(collected.All(i => i != null && level.goodItems.Contains(i.id)), "Receipt includes a missed or unnecessary item");
                    var groups = collected.GroupBy(i => i.id).ToArray(); var displayed = result.Q("CatchPockets").Children().ToArray();
                    Check(displayed.Length == groups.Length && result.Q<Label>("ResultTitle").text == "Çantan doldu!", "Missing or repeated catch receipt");
                    foreach (var g in groups)
                    {
                        var art = displayed.Single(p => ((LearningItem)p.userData).id == g.Key);
                        var label = art.Q<Label>("PocketName");
                        Check(Fits(art) && !label.isElided && label.text == g.First().label + (g.Count() > 1 ? " ×" + g.Count() : "") &&
                            art.Q<Image>("PocketArt").image != null && art.Q<Image>("PocketArt").worldBound.height >= 20,
                            "Clipped or incorrect catch receipt: " + label.text + " at " + size);
                    }
                    foreach (var name in new[] { "ResultArt", "NextMiniGame", "ReplayMiniGame", "FinishMiniGame" }) Check(Fits(result.Q(name)), "Outside catch result: " + name);
                    if (phonePreview) { ScreenCapture.CaptureScreenshot(Path.Combine(capture, "yakala-sonuc.png")); yield return new EditorWaitForSeconds(.2f); }
                    Press("ReplayMiniGame");
                    Check((int)Field("miniDone") == 0 && !(bool)Field("catchStarted") && UI.Q("CatchPockets").Children().All(p => p.userData == null), "Replay retained catches");
                    results.Add("PASS: " + level.SaveId + " " + size + " bag edges, fixed viewport, modal pause, illustrated falls, full round, grouped inventory and replay.");
                }
            }
            var fixture = App.Catalog.Levels(true)[5].CreateRound();
            fixture.catchMaxOnScreen = 1; fixture.catchGoodChance = 0; fixture.goodItems = new[] { "water" }; fixture.badItems = new[] { "vase" };
            App.StartMiniGame(fixture); yield return new EditorWaitForSeconds(.2f);
            var testField = UI.Q("CatchField");
            double until = EditorApplication.timeSinceStartup + 10;
            while ((int)Field("miniMistakes") == 0 && EditorApplication.timeSinceStartup < until)
            {
                var drop = testField.Q<Image>(className: "catch-item");
                var b = testField.worldBound; float x = b.xMin + 12;
                if (drop != null) x = ((LearningItem)drop.userData).id == "vase" ? drop.worldBound.center.x :
                    (drop.worldBound.center.x > b.center.x ? b.xMin + 12 : b.xMax - 12);
                var at = new Vector2(x, b.yMax - 30); CatchPointer(testField, EventType.MouseDown, at); CatchPointer(testField, EventType.MouseUp, at);
                yield return null;
            }
            Check((int)Field("miniDone") == 0 && (int)Field("miniMistakes") == 1 && !UI.Q("CatchPockets").Children().Any(p => p.userData != null) &&
                UI.Q<Label>("BagMessage").text.Contains("Vazo"), "Missing a useful item or catching a vase corrupted the inventory");
            Press("RestartRound"); Press("Baştan başla");
            Check((int)Field("miniMistakes") == 0 && !(bool)Field("catchStarted"), "Restart retained a wrong catch");
            results.Add("PASS: offline miss, wrong catch, name feedback, restart, and clean inventory.");

            var race = App.Catalog.Levels(true)[5].CreateRound(); race.title = "Çanta Yakala";
            race.catchSpawns = new[] {
                new LearningCatchSpawn { id = "water", good = true }, new LearningCatchSpawn { id = "mask", good = true, at = .1f },
                new LearningCatchSpawn { id = "vase", at = .3f }, new LearningCatchSpawn { id = "radio", good = true, at = .6f },
                new LearningCatchSpawn { id = "gloves", good = true, at = 4, x = .72f }
            };
            var me = new OnlinePlayer { id = "catch-review", done = 2, mistakes = 1, status = "joined", accepted = new[] { "0", "1", "2" } };
            var room = new OnlineRoom { id = "review", state = "playing", startsAt = 100, deadline = 400, adult = true, round = race, players = new[] { me } };
            var client = (LearningOnlineClient)Field("online");
            typeof(LearningOnlineClient).GetMethod("Apply", Private).Invoke(client, new object[] { new OnlineSnapshot { serverTime = 104, me = me, room = room } });
            typeof(LearningAppController).GetMethod("BeginOnlineRound", Private).Invoke(App, new object[] { room });
            yield return new EditorWaitForSeconds(.25f);
            testField = UI.Q("CatchField"); Press("MiniHelp");
            Check(UI.Q("OnlineRaceHud") != null && UI.Q("ResumeCatch") == null && UI.Q("CatchReady").resolvedStyle.display == DisplayStyle.None &&
                UI.Q("CatchPockets").Query(className: "catch-recorded").ToList().Count == 2 && UI.Q<Label>("BagTitle").text == "Çantayla Yakala" &&
                (int)Field("miniMistakes") == 2, "Resumed race fabricated items, paused its stream, or double-counted a miss");
            until = EditorApplication.timeSinceStartup + 5;
            while ((int)Field("miniDone") == 2 && EditorApplication.timeSinceStartup < until)
            {
                var drop = testField.Q<Image>(className: "catch-item");
                if (drop != null) { var at = drop.worldBound.center; CatchPointer(testField, EventType.MouseDown, at); CatchPointer(testField, EventType.MouseUp, at); }
                yield return null;
            }
            var moves = (List<OnlineAction>)typeof(LearningOnlineClient).GetField("pending", Private).GetValue(client);
            Check((int)Field("miniDone") == 3 && UI.Q<Label>("BagCount").text == "3 / 9 eşya" && moves.Count == 2 &&
                moves[0].index == 3 && moves[0].key == "miss" && moves[1].index == 4 && moves[1].key == "catch" &&
                ((LearningItem)UI.Q("CatchPockets")[2].userData).id == "gloves", "Server drop IDs, current artwork or resumed score diverged");
            results.Add("PASS: old race resumes immediately with known progress and sends one correct action for each elapsed or caught drop.");
        }

        internal static IEnumerator CatchRound(LearningLevel level)
        {
            double deadline = EditorApplication.timeSinceStartup + 55;
            while ((bool)Field("miniActive") && EditorApplication.timeSinceStartup < deadline)
            {
                var field = UI.Q("CatchField");
                var good = field.Query<Image>(className: "catch-item").ToList().FirstOrDefault(i => level.goodItems.Any(id => ((Texture2D)i.image).name == App.Catalog.Item(id).textureKey));
                float x = good != null ? good.worldBound.center.x : field.worldBound.xMin + 30;
                var at = new Vector2(x, field.worldBound.yMax - 40);
                CatchPointer(field, EventType.MouseDown, at); CatchPointer(field, EventType.MouseUp, at);
                yield return null;
            }
        }
        private static IEnumerator VerifyChildProfile()
        {
            var store = LearningProgress.Current;
            string captures = Path.Combine(Folder, "child-profile");
            Directory.CreateDirectory(captures);
            string Value(string id) => UI.Q<Label>(id)?.text;
            const string efePath = "Assets/YanYana/UI/Portraits/Efe.png";
            var efeTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(efePath);
            var efeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(efePath);
            Texture2D SelectedEfeArt()
            {
                var hero = UI.Q<Image>("ChildPortrait");
                if (hero == null || !hero.ClassListContains("identity-efe")) return null;
                var background = hero.resolvedStyle.backgroundImage;
                if (background.sprite != null)
                    return background.sprite == efeSprite ? background.sprite.texture : null;
                return background.texture == efeTexture ? background.texture : null;
            }
            var sizes = new[] { new Vector2Int(720,1280), new Vector2Int(1080,2340), new Vector2Int(1536,2048) };
            var resize = typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.NonPublic | BindingFlags.Static);
            var fresh = App.ActiveProfile;
            fresh.name = "İpek Deniz";
            Check(store.Save(), "Could not save isolated profile");
            foreach (bool earned in new[] { false, true })
            {
                if (earned)
                {
                    store.AddProfile("Öykü Çınar");
                    var profile = App.ActiveProfile;
                    // Both age modes contribute XP. The child's lesson count and stars have their own scope.
                    profile.CompleteCourse("adult-0",DateTime.Today.AddDays(-1),0);
                    profile.CompleteGame(App.Catalog.Levels(true)[0].SaveId,3,300,DateTime.Today.AddDays(-1));
                    profile.CompleteGame(App.Catalog.Levels(false)[0].SaveId,2,120,DateTime.Today);
                    profile.CompleteGame(App.Catalog.Levels(false)[0].SaveId,1,80,DateTime.Today);
                    App.ShowTab("education");
                    Press("Map_child-0"); Press("Derse başla"); Press("ContinueLesson");
                    foreach (var exercise in App.Catalog.Courses(false)[0].exercises.Skip(1))
                    {
                        Press("Answer_" + Array.FindIndex(exercise.choices,c => c.correct));
                        Press("CheckAnswer"); Press("NextExercise");
                    }
                    Check(profile.badges.Any(b=>b.id=="edu-first" && !b.seen && b.earnedAt>0) &&
                        profile.badges.Any(b=>b.id=="bag-ready"), "Real activity did not earn the lesson and game badges");
                    Press("FinishLesson");
                    yield return new EditorWaitForSeconds(3.6f);
                    Check(profile.xp==100 && profile.DisplayStreak(DateTime.Today)==2 && profile.TotalStars==5,
                        "The fixture must distinguish total XP, active days and child-only stars");
                }
                App.ShowTab("education");
                string expectedGoal=Value("GoalTitle"), expectedCount=Value("GoalCount");
                foreach (var size in sizes)
                {
                    resize.Invoke(null,new object[]{size.x,size.y,"Profile review " + size,false});
                    double until = EditorApplication.timeSinceStartup + 10;
                    while ((Screen.width!=size.x || Screen.height!=size.y) && EditorApplication.timeSinceStartup<until)
                    { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
                    Check(Screen.width==size.x && Screen.height==size.y, "Profile viewport did not resize to "+size);
                    Press("Nav_profile");
                    yield return new EditorWaitForSeconds(.45f);
                    var page = UI.Q("ChildProfile");
                    var profile = App.ActiveProfile;
                    Check(page!=null && Value("PlayerName")==profile.name && UI.Q<Image>("ChildPortrait")?.image!=null,
                        "Missing real child identity/portrait at "+size);
                    int total = App.Catalog.Courses(false).Length;
                    Check(Value("StatXp")==profile.xp.ToString() && Value("StatStreak")==profile.DisplayStreak(DateTime.Today)+" gün" &&
                        Value("StatStars")==(earned?"2":"0") && Value("CompletedLessons")==(earned?"1":"0")+" / "+total+" ders",
                        "Profile stat scope is wrong at "+size);
                    var badgeIds = profile.badges.Select(b=>b.id).Distinct().ToHashSet();
                    var shelf = page.Q("BadgeShelf");
                    var medals = shelf.Children().Where(m=>shelf.resolvedStyle.display!=DisplayStyle.None &&
                        m.resolvedStyle.display!=DisplayStyle.None).ToList();
                    var earnedBadges = profile.badges.OrderByDescending(b=>b.earnedAt)
                        .Select(b=>App.Catalog.badges.FirstOrDefault(def=>def.id==b.id)).Where(b=>b!=null).Distinct().ToArray();
                    Check(Value("BadgeCount")==earnedBadges.Length+" / "+App.Catalog.badges.Length &&
                        medals.Count==Math.Min(3,earnedBadges.Length) && medals.Select(m=>m.Q<Label>().text).SequenceEqual(earnedBadges.Take(3).Select(b=>b.title)),
                        "Shelf count, titles or order do not match earned awards at "+size);
                    for(int i=0;i<medals.Count;i++)
                    {
                        var art=Resources.Load<Texture2D>("LearningApp/Badges/"+earnedBadges[i].id);
                        Check(art!=null && medals[i].Q<Image>().image==art,"Wrong artwork for "+earnedBadges[i].id);
                    }
                    Check(UI.Query("ChildProfile").ToList().Count==1 && UI.Q(className:"source-player")==null &&
                        UI.Q(className:"profile-links")==null, "Obsolete profile header or button menu still rendered");
                    foreach (var name in new[]{"EditProfile","Başarımlar","Hazırlık planım","Deprem rehberi"})
                        Check(page.Query<Button>(name).ToList().Count==1,"Expected one profile action: "+name);
                    Check(page.Q("ProfileBadgeGoal")!=null && !string.IsNullOrEmpty(expectedGoal) &&
                        Value("GoalBadgeName")==expectedGoal && Value("GoalCount")==expectedCount && page.Q("GoalFill")!=null &&
                        App.Catalog.badges.Any(b=>b.title==expectedGoal && !badgeIds.Contains(b.id)),
                        "Missing next real badge goal at "+size);
                    var body=UI.Q<ScrollView>("Body");
                    Check(page.worldBound.xMin>=body.contentViewport.worldBound.xMin-2 &&
                        page.worldBound.xMax<=body.contentViewport.worldBound.xMax+2 &&
                        page.Q("PlayerName").worldBound.Overlaps(body.contentViewport.worldBound), "Profile overflowed its initial viewport at "+size);
                    string path=Path.Combine(captures,$"{(earned?"earned":"fresh")}-{size.x}x{size.y}.png");
                    var previousCapture=File.GetLastWriteTimeUtc(path);
                    ScreenCapture.CaptureScreenshot(path);
                    until=EditorApplication.timeSinceStartup+6;
                    while ((File.GetLastWriteTimeUtc(path)==previousCapture || new FileInfo(path).Length<1024) &&
                        EditorApplication.timeSinceStartup<until) yield return null;
                    Check(File.GetLastWriteTimeUtc(path)!=previousCapture && new FileInfo(path).Length>=1024,"Missing profile screenshot: "+path);
                    foreach (string action in new[]{"EditProfile","Başarımlar","ProfileBadgeGoal","Deprem rehberi","Hazırlık planım","Ses ve profil ayarları"})
                    {
                        var button=page.Q<Button>(action);
                        body.ScrollTo(button); yield return null; yield return null;
                        Vector2 center=button.worldBound.center;
                        var hit=UI.panel.Pick(center);
                        Check(body.contentViewport.worldBound.Contains(center) && (hit==button || hit!=null && button.Contains(hit)),
                            "Profile action cannot receive a tap: "+action+" at "+size);
                    }
                }
                Press("Başarımlar");
                Check(UI.Q("NextBadges")!=null && App.ActiveProfile.badges.All(b=>b.seen), "Badge album did not acknowledge read awards");
                Press("Geri dön"); Check(UI.Q("ChildProfile")!=null,"Badge album returned to the wrong page");
                Press("ProfileBadgeGoal"); Check(UI.Q("NextBadges")!=null,"Next badge did not open the album");
                Press("Geri dön");
                var initialName=App.ActiveProfile.name;
                var initialPortrait=UI.Q<Image>("ChildPortrait").image;
                Press("EditProfile");
                var editor=UI.Q("ChildIdentityEditor");
                var nameField=editor?.Q<TextField>("ChildNameInput");
                Check(nameField!=null && nameField.value==initialName && editor.Q<Button>("ChooseDuo")!=null,
                    "Edit identity did not open the current child's name and portrait");
                nameField.value="Kaydedilmeyen";
                Press("ChooseAda"); Press("CancelIdentity");
                Check(UI.Q("ChildIdentityEditor")==null && Value("PlayerName")==initialName &&
                    App.ActiveProfile.name==initialName && UI.Q<Image>("ChildPortrait").image==initialPortrait,
                    "Cancelling the editor changed the child");
                if (earned)
                {
                    Press("EditProfile"); UI.Q<TextField>("ChildNameInput").value="Deniz Efe";
                    Press("ChooseEfe");
                    Press("SaveIdentity");
                    yield return new EditorWaitForSeconds(.15f);
                    var changedArt=SelectedEfeArt();
                    Check(Value("PlayerName")=="Deniz Efe" && App.ActiveProfile.avatar=="efe" && changedArt!=null &&
                        changedArt!=initialPortrait,"The editor did not apply the chosen name and portrait");
                    var disk=new LearningProgress(store.SavePath).Data;
                    int active=store.Data.activeProfile;
                    Check(disk.Active.name=="Deniz Efe" && disk.Active.avatar=="efe" && disk.profiles[0].name==fresh.name &&
                        (string.IsNullOrEmpty(disk.profiles[0].avatar) || disk.profiles[0].avatar=="duo"),"Edited identity crossed profile saves");
                    store.Data.activeProfile=0; App.ShowTab("profile");
                    Check(Value("PlayerName")==fresh.name && UI.Q<Image>("ChildPortrait").image==initialPortrait,
                        "The other child's identity or default portrait changed");
                    store.Data.activeProfile=active; App.ShowTab("profile");
                    yield return new EditorWaitForSeconds(.15f);
                    Check(Value("PlayerName")=="Deniz Efe" && SelectedEfeArt()==changedArt,
                        "Returned profile lost its selected portrait");
                }
                Press("Ses ve profil ayarları"); Check(UI.Q("ReminderHour")!=null,"General settings did not open");
                Press("Geri dön"); Check(Value("PlayerName")==App.ActiveProfile.name,"Settings lost its return profile");
                Press("Hazırlık planım"); Check(UI.Q("Plan_meetingPoint")!=null,"Preparation plan did not open");
                Press("Profile dön"); Press("Deprem rehberi"); Check(UI.Q("GuideTitle")!=null,"Earthquake guide did not open");
                Press("Menü"); Check(UI.Q("ChildProfile")!=null,"Guide returned to the wrong page");
            }
            App.ActiveProfile.adult=true; App.ShowTab("profile");
            Check(UI.Q("ChildProfile")==null && UI.Q(className:"source-player")!=null &&
                UI.Q<Button>("Çocukların öğrenme durumu")!=null && UI.Q<Button>("Veli bağlantısı")!=null,
                "Adult profile lost its original family/report routes");
            Press("Çocukların öğrenme durumu"); Press("Profile dön");
            Check(UI.Q(className:"source-player")!=null && fresh.xp==0 && fresh.badges.Count==0,"Profiles leaked state");
            results.Add("PASS: child identity, mode-scoped counts, real awards, streak, six device captures, navigation and the adult profile.");
        }

        private static IEnumerator ProfileParity()
        {
            App.ShowTab("profile");
            Check(UI.Q("UnseenBadgeDot") != null, "Unread badge indicator missing");
            Press("Başarımlar");
            Check(App.ActiveProfile.badges.All(b => b.seen), "Album did not acknowledge earned badges");
            Press("NextBadges"); Press("PreviousBadges");
            App.ShowTab("education"); Press("OpenHeaderMenu"); Press("Ayarlar"); yield return new EditorWaitForSeconds(.6f);
            ScreenCapture.CaptureScreenshot(Folder + "/ayarlar.png"); yield return new EditorWaitForSeconds(.2f);
            Press("Geri dön");
            Check(UI.Q("Map_child-1") != null, "Settings did not return to its original tab");
            Press("CloseLessonMap");
            Check(UI.Q("ContinueJourney") != null, "List view unavailable from map");
            Press("OpenLessonMap");
            Check(UI.Query<Button>(className: "map-stop").ToList().Count == App.Catalog.Courses(false).Length, "Map missing a child unit");
            Check(UI.Q<Button>("Map_child-1").enabledInHierarchy && !UI.Q<Button>("Map_child-2").enabledInHierarchy, "Map lock mismatch");
            Press("Map_child-1"); Press("Yola dön");
            yield return new EditorWaitForSeconds(.5f);
            ScreenCapture.CaptureScreenshot(Folder + "/ogrenme-haritasi.png"); yield return new EditorWaitForSeconds(.2f);
            Press("CloseLessonMap");
            results.Add("PASS: all map stops, next lesson preview, locked stop, map/list navigation.");
            Invoke("ShowGuide"); Press("GuideNext"); Press("GuidePrevious");
            App.ShowTab("family"); Press("LocalChallenges"); UI.Q<TextField>("PracticeName").value = "Ada"; Press("AddPracticeFriend");
            Press("PlayPractice_" + App.ActiveProfile.practiceFriends.Single().id); Press("BeginRound");
            var bag = (LearningLevel)Field("miniLevel");
            int xp = App.ActiveProfile.xp;
            foreach (string id in bag.correctItems) Press("Tile_" + id);
            Check(App.ActiveProfile.challenges.Single().finished && App.ActiveProfile.xp == xp && UI.Q("NewBadges") == null, "Offline challenge or replay reward incorrect");
            App.ShowTab("profile"); Press("Ses ve profil ayarları"); UI.Q<Toggle>("DailyReminder").value = true; UI.Q<DropdownField>("ReminderHour").index = 14;
            Press("AboutApp"); Press("Kapat"); Press("ResetLearning"); Press("Vazgeç");
            var disk = new LearningProgress(LearningProgress.Current.SavePath).Data;
            Check(disk.remindersEnabled && disk.reminderHour == 21 && disk.Active.badges.All(b => b.seen) && disk.Active.challenges.Single().finished && disk.Active.xp == xp, "Disk reopen lost preferences or rewards");
            App.ShowTab("profile"); Press("Cihaz sıralaması");
            results.Add("PASS: offline challenge, earned/seen state, replay XP, settings, reset cancellation and disk reopen.");
            var store = LearningProgress.Current; int original = store.Data.activeProfile;
            store.AddProfile("Önceki sürüm"); var legacy = store.Data.Active;
            foreach (var game in App.Catalog.Levels(false)) legacy.CompleteGame(game.SaveId, 3, 1000, DateTime.Today);
            foreach (var lesson in App.Catalog.Courses(false)) legacy.CompleteCourse(lesson.id, DateTime.Today);
            legacy.longestStreak = 7;
            App.ShowTab("profile");
            Check(legacy.badges.Count == 26 && legacy.badges.All(b => b.seen && b.earnedAt == 0), "Old profile did not recover all 26 badge conditions");
            App.ShowTab("education");
            Check(UI.Q<Label>("GoalTitle").text == "Tüm rozetleri kazandın!" && UI.Q<Label>("GoalCount").text == "26 / 26" &&
                !UI.Q("BadgeNotice").ClassListContains("notice-visible"), "Recovered profile replayed historical awards or offered a completed goal");
            App.ShowTab("profile");
            Press("Ses ve profil ayarları"); Press("ResetLearning"); Press("Bu profili sıfırla");
            Check(legacy.xp == 0 && legacy.badges.Count == 0 && store.Data.profiles[original].xp == xp, "Profile reset changed the wrong data");
            var today = DateTime.Today;
            legacy.CompleteCourse("child-0", today.AddDays(-8)); legacy.RecordActivity(today.AddDays(-7));
            legacy.badgesInitialized = false;
            App.ShowTab("education");
            Check(UI.Q<Label>("GoalTitle").text == "Meraklı" && UI.Q<Label>("GoalCount").text == "1 / 5", "Expired two-day streak overstated map progress");
            foreach (var lesson in App.Catalog.Courses(false).Skip(1).Take(3)) legacy.CompleteCourse(lesson.id, today.AddDays(-7));
            App.ShowTab("education");
            Check(UI.Q<Label>("GoalCount").text == "4 / 5" && UI.Q<Label>("GoalRemaining").text == "1 ders kaldı", "Nearest badge did not show the remaining lesson");
            yield return new EditorWaitForSeconds(.6f);
            ScreenCapture.CaptureScreenshot(Folder + "/harita-rozet-hedefi.png"); yield return new EditorWaitForSeconds(.2f);
            legacy.RecordActivity(today.AddDays(-2)); legacy.RecordActivity(today.AddDays(-1));
            legacy.adult = true; App.ShowTab("education"); Press("ContinueLesson");
            var safeArea = UI.Q("SafeArea");
            var top = safeArea.style.paddingTop; safeArea.style.paddingTop = 35;
            yield return new EditorWaitForSeconds(.4f);
            Check(App.CurrentCourseId == "adult-1", "Adult reader did not advance after earning a badge");
            CheckBadgeNotice("Ateş Serisi");
            safeArea.style.paddingTop = top;
            yield return new EditorWaitForSeconds(3.4f);
            App.StartCourse("adult-0"); Press("ContinueLesson");
            Check(!UI.Q("BadgeNotice").ClassListContains("notice-visible"), "Replay displayed an already earned badge");
            legacy.adult = false; App.ShowTab("education");
            var client = App.GetComponent<LearningOnlineClient>();
            var finisher = new OnlinePlayer { id = "test-player", status = "finished", score = 1990, mistakes = 2 };
            var room = new OnlineRoom { id = "test-completed-race", state = "finished", round = App.Catalog.Levels(false)[0], players = new[] { finisher } };
            // Feed the finished-room snapshot into the isolated client's normal result handler.
            typeof(LearningOnlineClient).GetField("identity", Private).SetValue(client, new OnlineIdentity { profileId = legacy.id });
            typeof(LearningOnlineClient).GetMethod("Apply", Private).Invoke(client, new object[] { new OnlineSnapshot { room = room, me = finisher } });
            Invoke("OnOnlineChanged"); Invoke("OnOnlineChanged");
            yield return new EditorWaitForSeconds(.4f);
            CheckBadgeNotice("İlk Adım");
            Check(legacy.creditedRaces.Count == 1 && legacy.results.Count == 1 && client.RecordedRoom == room.id, "Online result was not credited once");
            Check(UI.Q<Label>("GoalTitle").text == "Puan Avcısı" && UI.Q<Label>("GoalRemaining").text == "10 puan kaldı" &&
                UI.Q("Header").ClassListContains("has-unread-badges"), "Open map did not refresh its online award and goal");
            Press("OpenHeaderMenu");
            Check(UI.Q<Label>("MenuBadgeCount").text == legacy.badges.Count + "/26", "Menu badge count did not update");
            Press("CloseHeaderMenu");
            store.Data.activeProfile = original; store.Save(); App.ShowTab("education");
            Check(client.Room == null && !UI.Q("BadgeNotice").ClassListContains("notice-visible"), "Active award or online room crossed profiles");
            yield return new EditorWaitForSeconds(3.5f);
            Check(!UI.Q("BadgeNotice").ClassListContains("notice-visible"), "Queued award crossed profiles");
            results.Add("PASS: finished race snapshot updates the open map and HUD once; switching profile clears active and queued notices.");
            results.Add("PASS: 26 original badge conditions, silent recovery, profile isolation and confirmed reset in isolated test data.");
            results.Add("PASS: nearest badge, expired streak, completed collection, safe-area touch-through and adult auto-advance without repeat notices.");
            yield return null;
        }
    }
}
