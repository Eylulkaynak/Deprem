using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.EditorCoroutines.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UIElements;

namespace Deprem.Learning.Editor
{
    // Editor-only visual review of the real Timeline, Game View and existing app pages.
    public static class LearningImoBrandReview
    {
        private const string Folder = ".codex_tmp/learning-app/app-theme-review";
        private static readonly List<string> report = new List<string>();
        private static bool running;
        private static int previousSize;
        private static LearningAppController App => UnityEngine.Object.FindFirstObjectByType<LearningAppController>();
        private static VisualElement UI => App.GetComponent<UIDocument>().rootVisualElement;
        private static readonly BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [MenuItem("Tools/Deprem App/Branding/Review IMO Opening")]
        public static void Start()
        {
            if (!EditorApplication.isPlaying || running) throw new InvalidOperationException("Enter Play mode and let the opening finish first.");
            running = true;
            report.Clear();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/review.txt", "RUNNING\n");
            var view = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            previousSize = (int)view.GetProperty("selectedSizeIndex", Flags).GetValue(EditorWindow.GetWindow(view));
            EditorCoroutineUtility.StartCoroutineOwnerless(Guard(Run()));
        }

        private static IEnumerator Guard(IEnumerator routine)
        {
            try
            {
                while (true)
                {
                    object next;
                    try { if (!routine.MoveNext()) break; next = routine.Current; }
                    catch (Exception e) { report.Add("FAIL: " + e); break; }
                    yield return next;
                }
            }
            finally
            {
                var director = GameObject.Find(LearningImoBrandSetup.OpeningName)?.GetComponent<PlayableDirector>();
                if (director != null) { director.Stop(); director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime; }
                if (App != null) App.ShowTab("education");
                var view = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                view.GetProperty("selectedSizeIndex", Flags).SetValue(EditorWindow.GetWindow(view), previousSize);
                File.WriteAllLines(Folder + "/review.txt", report);
                running = false;
                Debug.Log("[IMO Review] " + string.Join("; ", report));
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            report.Add("PASS: " + message);
        }

        private static void Dimensions(int width, int height) => typeof(MobilePortraitGameView)
            .GetMethod("ConfigureAndSelect", Flags).Invoke(null, new object[] { width, height, "IMO " + width + "x" + height, false });

        private static void Capture(string name) => ScreenCapture.CaptureScreenshot(Folder + "/" + name + ".png");

        private static void Layout(string name)
        {
            var safe = UI.Q("SafeArea").worldBound;
            var nav = UI.Q("BottomNav").worldBound;
            var body = UI.Q<ScrollView>("Body").worldBound;
            Check(body.height > 100 && nav.yMax <= safe.yMax + 1 && body.yMax <= nav.yMin + 1, name + ": body and navigation fit");
            Check(UI.Q("Header").worldBound.yMax <= body.yMin + 1, name + ": header does not overlap content");
            foreach (var button in UI.Q("BottomNav").Query<Button>().ToList())
                if (button.worldBound.height < 44 || button.worldBound.xMin < safe.xMin - 1 || button.worldBound.xMax > safe.xMax + 1)
                    throw new InvalidOperationException(name + ": navigation target does not fit");
            Check(true, name + ": navigation targets remain accessible");
        }

        internal static IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);
            var director = GameObject.Find(LearningImoBrandSetup.OpeningName).GetComponent<PlayableDirector>();
            var canvas = director.transform.Find("Splash Canvas").gameObject;
            Check(App != null && !canvas.activeSelf, "automatic opening releases the application and removes the splash");
            Check(!PlayerSettings.SplashScreen.showUnityLogo && !PlayerSettings.SplashScreen.show, "native Unity splash disabled");
            var field = canvas.transform.Find("Brand Blue").GetComponent<UnityEngine.UI.Image>().color;
            field.a = 1f;
            Check(field == LearningImoBrandSetup.BrandBlue && PlayerSettings.SplashScreen.backgroundColor == field, "opening uses the institutional blue");
            Check(canvas.transform.Find("Logo Lockup/IMO Logo").GetComponent<UnityEngine.UI.RawImage>().texture != null, "institution emblem bound");
            Dimensions(1080, 1920);
            yield return new EditorWaitForSeconds(0.5f);
            director.timeUpdateMode = DirectorUpdateMode.Manual;
            director.Play();
            foreach (var sample in new[] { (0.75, "acilis"), (1.95, "gecis") })
            {
                director.time = sample.Item1;
                director.Evaluate();
                yield return new EditorWaitForSeconds(0.4f);
                Check(canvas.activeInHierarchy, sample.Item2 + ": splash visible");
                if (sample.Item1 < LearningImoBrandSetup.Reveal) Check(App == null, sample.Item2 + ": app input is inactive");
                else Check(App != null, sample.Item2 + ": app is ready behind the fade");
                var logo = (RectTransform)canvas.transform.Find("Logo Lockup");
                report.Add("FRAME: " + sample.Item1 + "s; logoY=" + logo.anchoredPosition.y + "; logoAlpha=" + logo.GetComponent<CanvasGroup>().alpha);
                Capture(sample.Item2);
                yield return new EditorWaitForSeconds(0.2f);
            }
            director.time = LearningImoBrandSetup.Duration;
            director.Evaluate();
            director.Stop();
            yield return new EditorWaitForSeconds(0.4f);
            Check(App != null && !canvas.activeSelf, "completed opening leaves no input-blocking overlay");
            foreach (var size in new[] { new Vector2Int(1080, 1920), new Vector2Int(1080, 2340), new Vector2Int(750, 1334), new Vector2Int(1536, 2048) })
            {
                Dimensions(size.x, size.y);
                App.ShowTab("education");
                yield return new EditorWaitForSeconds(0.5f);
                Check(Screen.width == size.x && Screen.height == size.y, "Game View size " + size);
                if (App.ActiveProfile.adult)
                    Check(UI.Q("LessonViewport").worldBound.height > 100, "adult reader visible at " + size);
                else
                {
                    Layout("education " + size);
                    Check(UI.Q(className: "journey-grid").resolvedStyle.backgroundImage.texture != null, "paper grid visible on the learning page");
                }
                Capture("education-" + size.x + "x" + size.y);
                yield return new EditorWaitForSeconds(0.2f);
            }
            Dimensions(1080, 1920);
            foreach (var tab in new[] { "games", "family", "profile" })
            {
                App.ShowTab(tab);
                yield return new EditorWaitForSeconds(0.5f);
                Layout(tab);
                Capture(tab);
                yield return new EditorWaitForSeconds(0.2f);
            }
            report.Add("COMPLETE: scene-authored opening and main navigation captured in Unity.");
        }
    }
}
