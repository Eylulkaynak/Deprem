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
    // Walks every app-shell screen (not the games) with an isolated save and writes real Game View captures.
    // Batch: Unity -batchmode -projectPath . -executeMethod Deprem.Learning.Editor.LearningUiTour.RunBatch
    // Output folder: DEPREM_TOUR_OUTPUT, default ClientExports/DepremApp/UiTour.
    public static class LearningUiTour
    {
        private const string BatchKey = "Deprem.Learning.UiTourBatch";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static string Folder => Environment.GetEnvironmentVariable("DEPREM_TOUR_OUTPUT") ?? "ClientExports/DepremApp/UiTour";
        private static readonly List<string> report = new List<string>();
        private static bool running;
        private static LearningAppController App => UnityEngine.Object.FindFirstObjectByType<LearningAppController>();
        private static VisualElement UI => App.GetComponent<UIDocument>().rootVisualElement;

        public static void RunBatch()
        {
            SessionState.SetBool(BatchKey, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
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

        [MenuItem("Tools/Deprem App/Review/UI Tour Screenshots")]
        public static void Start()
        {
            if (!EditorApplication.isPlaying || running) throw new InvalidOperationException("Enter Play mode first; run one tour at a time.");
            running = true; report.Clear(); Directory.CreateDirectory(Folder);
            EditorCoroutineUtility.StartCoroutineOwnerless(Guard(Run()));
        }

        private static IEnumerator Guard(IEnumerator routine)
        {
            string previousSave = LearningProgress.Current.SavePath;
            while (true)
            {
                object next;
                try { if (!routine.MoveNext()) break; next = routine.Current; }
                catch (Exception e) { report.Add("FAIL: " + e); Debug.LogException(e); break; }
                yield return next;
            }
            LearningProgress.UseVerificationStore(previousSave);
            running = false;
            File.WriteAllLines(Folder + "/tour.txt", report);
            Debug.Log("[UI Tour] " + string.Join("; ", report));
            if (SessionState.GetBool(BatchKey, false))
            {
                SessionState.EraseBool(BatchKey);
                EditorApplication.Exit(report.Any(line => line.StartsWith("FAIL")) ? 1 : 0);
            }
        }

        private static void Dimensions(int width, int height) =>
            typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { width, height, "UI Tour " + width + "x" + height, false });

        private static void Press(string name)
        {
            var button = UI.Q<Button>(name);
            if (button == null || !button.enabledInHierarchy) throw new InvalidOperationException("Missing or disabled: " + name);
            for (var item = button.parent; item != null; item = item.parent)
                if (item is Foldout section) section.value = true;
            typeof(Clickable).GetMethod("SimulateSingleClick", Private).Invoke(button.clickable, new object[] { null, 0 });
        }
        private static void Call(string method, params object[] args)
        {
            var found = typeof(LearningAppController).GetMethods(Private | BindingFlags.Public)
                .First(m => m.Name == method && m.GetParameters().Length >= args.Length);
            var values = found.GetParameters().Select((p, i) => i < args.Length ? args[i] : p.DefaultValue).ToArray();
            found.Invoke(App, values);
        }
        private static void Game(string type)
        {
            App.ShowTab("games");
            Call("BeginMiniGame", App.Catalog.Levels(false).First(level => level.type == type));
        }
        private static void Dump(VisualElement element, int depth)
        {
            if (element == null || depth > 4) return;
            report.Add("DUMP " + new string(' ', depth * 2) + element.GetType().Name + " [" + string.Join(" ", element.GetClasses()) + "] " +
                Mathf.RoundToInt(element.worldBound.width) + "x" + Mathf.RoundToInt(element.worldBound.height) +
                " dir=" + element.resolvedStyle.flexDirection + " align=" + element.resolvedStyle.alignSelf + " grow=" + element.resolvedStyle.flexGrow);
            foreach (var child in element.hierarchy.Children()) Dump(child, depth + 1);
        }
        private static void ScrollTo(float y) => UI.Q<ScrollView>("Body").scrollOffset = new Vector2(0, y);

        private static IEnumerator Run()
        {
            LearningProgress.UseVerificationStore(Path.GetFullPath(".codex_tmp/learning-app/tour-" + Guid.NewGuid().ToString("N") + ".json"));
            // Review runs skip the grown-up question and the shared-device player picker; one check covers both.
            LearningAppRuntimeVerification.OpenGrownUpArea();
            Dimensions(1080, 2340);
            SceneManager.LoadScene(LearningGameBridge.SceneName);
            yield return new EditorWaitForSeconds(0.9f);
            ScreenCapture.CaptureScreenshot(Folder + "/00-acilis.png");
            yield return new EditorWaitForSeconds(0.3f);
            bool CanInteract() => App != null && App.Catalog != null && UI.Q<Button>("OpenHeaderMenu") != null &&
                GameObject.Find(LearningImoBrandSetup.OpeningName + "/Splash Canvas") == null;
            double deadline = EditorApplication.timeSinceStartup + 40;
            while (!CanInteract() && EditorApplication.timeSinceStartup < deadline) yield return null;
            if (!CanInteract()) throw new InvalidOperationException("App did not open after the splash");
            yield return new EditorWaitForSeconds(1.6f);

            var steps = new List<(string name, Action act)>
            {
                ("01-harita", () => App.ShowTab("education")),
                ("01a-harita-kilitli", () => Press("MapLocked_child-3")),
                ("01b-ebeveyn-kapisi", () => {
                    LearningAppRuntimeVerification.OpenGrownUpArea(false);
                    App.ShowTab("education"); Press("OpenHeaderMenu"); Press("ModeSwitch");
                }),
                ("02-menu", () => { Call("CloseModal"); LearningAppRuntimeVerification.OpenGrownUpArea(); Press("OpenHeaderMenu"); }),
                ("03-ders-listesi", () => { Call("CloseModal"); Call("OpenLessonList"); }),
                ("04-ders-onizleme", () => {
                    App.ShowTab("education");
                    if (UI.Q<Button>("OpenLessonMap") != null) Press("OpenLessonMap");
                    Press(UI.Query<Button>(className: "map-stop").Where(b => b.enabledInHierarchy).First().name);
                }),
                ("05-ders-bilgi", () => Press("Derse başla")),
                ("06-ders-ayarlari", () => Press("LessonSettings")),
                ("07-ders-soru", () => { Call("CloseModal"); Press("ContinueLesson"); }),
                ("08-ders-secim", () => Press("Answer_0")),
                ("09-oyunlar", () => App.ShowTab("games")),
                ("10-oyunlar-alt", () => ScrollTo(900)),
                ("10a-oyunlar-ilerleme", () => {
                    var levels = App.Catalog.Levels(false);
                    for (int i = 0; i < 2; i++)
                        if (!App.ActiveProfile.results.Exists(r => r.id == levels[i].SaveId)) App.ActiveProfile.CompleteGame(levels[i].SaveId, 3 - i, 400, DateTime.Now);
                    App.ShowTab("games"); ScrollTo(0);
                }),
                ("10b-oyunlar-dinle", () => Press("Listen_" + App.Catalog.Levels(false)[2].title)),
                ("10c-oyunlar-kilitli", () => { Call("StopNarration"); Press("Locked_" + App.Catalog.Levels(false)[5].title); }),
                ("10d-oyunlar-menu", () => { Press("OpenHeaderMenu"); Press("QuickMusic"); }),
                ("11-arkadaslar", () => { Press("QuickMusic"); Call("CloseModal"); App.ShowTab("family"); }),
                ("12-cihaz-ici-meydan", () => {
                    Call("ShowPracticeFriends");
                    foreach (string friend in new[] { "Ada", "Efe" })
                    {
                        UI.Q<TextField>("PracticeName").value = friend;
                        Press("AddPracticeFriend");
                    }
                }),
                ("12a-arkadas-listesi", () => App.ShowTab("family")),
                ("13-aile-profilleri", () => Call("ShowFamily")),
                ("13a-kim-oynuyor", () => {
                    var data = LearningProgress.Current.Data; int playing = data.activeProfile;
                    data.profiles.Add(new LearningProfile { name = "Efe", avatar = "efe" });
                    data.profiles.Add(new LearningProfile { name = "Annem", adult = true });
                    data.activeProfile = playing; Call("ShowWhoIsPlaying");
                }),
                ("14-profil", () => App.ShowTab("profile")),
                ("15-profil-alt", () => {
                    foreach (var fold in UI.Query<Foldout>().ToList()) fold.value = true;
                    ScrollTo(900);
                }),
                ("16-ayarlar", () => Call("ShowSettings")),
                ("17-ayarlar-saat", () => {
                    var reminder = UI.Q<Toggle>("DailyReminder"); if (reminder != null) reminder.value = true;
                    UI.Q<Toggle>("EffectsEnabled").value = false;
                }),
                ("18-ayarlar-orta", () => ScrollTo(520)),
                ("19-ayarlar-alt", () => ScrollTo(5000)),
                ("20-hakkinda", () => { ScrollTo(0); Press("AboutApp"); }),
                ("21-sifirlama-onayi", () => { Call("CloseModal"); Press("ResetLearning"); }),
                ("22-rozetler", () => {
                    Call("CloseModal"); Call("SyncBadges", true);
                    if (App.ActiveProfile.badges.Count > 0) App.ActiveProfile.badges[0].seen = false;
                    Call("ShowAchievements");
                }),
                ("22a-rozet-kilitli", () => Press("Badge_star-collector")),
                ("22b-rozet-kazanildi", () => { Call("CloseModal"); Press("Badge_first-step"); }),
                ("23-rehber", () => { Call("CloseModal"); Call("ShowGuide"); }),
                ("23a-rehber-ileri", () => { Press("GuideNext"); ScrollTo(0); }),
                ("24-plan", () => Call("ShowPlan")),
                ("25-siralama", () => Call("ShowLocalBoard")),
                ("26-hatalarim", () => Call("ShowMistakes")),
                ("27-kimlik", () => Call("EditChildIdentity")),
                ("28-cocuk-baglanti", () => { Call("CloseModal"); Call("ShowChildConnection", false); }),
                ("29-gizlilik", () => Call("ShowLegal", "gizlilik", "Gizlilik politikası", (Action)(() => App.ShowTab("profile")))),
                ("30-oyun-giris", () => { App.ShowTab("games"); App.StartMiniGame(App.Catalog.Levels(false)[0]); }),
                ("31-oyun-ici", () => Press("BeginRound")),
                ("32-oyun-test", () => Game("quiz")),
                ("33-oyun-esleme", () => Game("match")),
                ("34-oyun-tehlike", () => Game("danger")),
                ("35-oyun-sira", () => Game("sequence")),
                ("36-yetiskin-egitim", () => { App.ShowTab("education"); Press("OpenHeaderMenu"); Press("ModeSwitch"); }),
                ("37-yetiskin-oyunlar", () => App.ShowTab("games")),
                ("38-yetiskin-profil", () => App.ShowTab("profile")),
                ("39-yetiskin-ayarlar", () => Call("ShowSettings")),
                ("40-veli-girisi", () => Call("ShowParentEntry")),
                ("41-yetiskin-rehber", () => Call("ShowGuide")),
            };
            foreach (var step in steps)
            {
                try { step.act(); report.Add("OK: " + step.name); }
                catch (Exception e) { report.Add("SKIP: " + step.name + " — " + (e.InnerException ?? e).Message); }
                yield return new EditorWaitForSeconds(0.55f);
                ScreenCapture.CaptureScreenshot(Folder + "/" + step.name + ".png");
                yield return new EditorWaitForSeconds(0.25f);
                if (step.name == "16-ayarlar")
                {
                    var music = UI.Q<Toggle>("MusicEnabled");
                    var track = music.parent.Q(className: "switch-track");
                    var picked = UI.panel.Pick(track.worldBound.center);
                    report.Add("SWITCH picked=" + (picked == null ? "null" : picked.GetType().Name + "#" + picked.name) + " inToggle=" + (picked != null && (picked == music || music.Contains(picked))) +
                        " toggle=" + music.worldBound + " track=" + track.worldBound + " mark=" + music.Q(className: "unity-toggle__checkmark").worldBound);
                }
            }

            // A small phone and a tablet check the same key screens for wrapping and overflow.
            foreach (var size in new[] { new Vector2Int(750, 1334), new Vector2Int(1536, 2048) })
            {
                Dimensions(size.x, size.y);
                yield return new EditorWaitForSeconds(0.5f);
                foreach (var screen in new (string name, Action act)[] {
                    ("harita", () => {
                        App.ShowTab("education");
                        if (App.ActiveProfile.adult) { Press("OpenHeaderMenu"); Press("ModeSwitch"); }
                        App.ShowTab("education");
                    }),
                    ("profil", () => App.ShowTab("profile")),
                    ("ayarlar", () => Call("ShowSettings")) })
                {
                    try { screen.act(); } catch (Exception e) { report.Add("SKIP: " + screen.name + " " + size.x + " — " + (e.InnerException ?? e).Message); }
                    yield return new EditorWaitForSeconds(0.55f);
                    ScreenCapture.CaptureScreenshot(Folder + "/" + size.x + "x" + size.y + "-" + screen.name + ".png");
                    yield return new EditorWaitForSeconds(0.25f);
                }
            }
            Dimensions(1080, 2340);
            report.Add("COMPLETE");
        }
    }
}
