using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Deprem.Learning;
using TMPro;
using Unity.EditorCoroutines.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Button = UnityEngine.UI.Button;
using AppButton = UnityEngine.UIElements.Button;
using Object = UnityEngine.Object;

// Opt-in batch verification. The command owns this Editor process and exits it.
public static class QuakeWorkshopSmoke
{
    const string SessionKey = "Deprem.QuakeWorkshop.BatchVerification";
    const string ScenePath = "Assets/Scenes/Minigame_QuakeWorkshop.unity";
    static string Output => Path.Combine(Path.GetTempPath(), "Deprem-Workshop-QA");
    static string Report => Path.Combine(Output, "verification.txt");
    static readonly List<string> Errors = new List<string>();
    static readonly BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    static QuakeWorkshopManager game;

    public static void Run()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Run this verification in a dedicated batch Editor.");
        Directory.CreateDirectory(Output);
        File.WriteAllText(Report, "Starting Play Mode" + Environment.NewLine);
        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(SessionKey, true);
            SelectResolution(1080, 1920);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error) { Finish(error); }
    }

    [InitializeOnLoadMethod]
    static void RegisterBatch()
    {
        if (Application.isBatchMode) EditorApplication.playModeStateChanged += OnPlayChange;
    }

    static void OnPlayChange(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(SessionKey, false)) return;
        Application.logMessageReceived += RecordError;
        EditorApplication.delayCall += () => EditorCoroutineUtility.StartCoroutineOwnerless(Guard(Play()));
    }

    static void RecordError(string message, string stack, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Errors.Add(message);
    }

    static IEnumerator Guard(IEnumerator scenario)
    {
        var steps = new Stack<IEnumerator>();
        steps.Push(scenario);
        while (steps.Count > 0)
        {
            object next = null;
            try
            {
                var current = steps.Peek();
                if (!current.MoveNext()) { steps.Pop(); continue; }
                next = current.Current;
                if (next is IEnumerator child) { steps.Push(child); continue; }
            }
            catch (Exception error) { Finish(error); yield break; }
            yield return next;
        }
        Finish(null);
    }

    static void Finish(Exception error)
    {
        Application.logMessageReceived -= RecordError;
        SessionState.EraseBool(SessionKey);
        foreach (string log in Errors.Distinct()) Line("Runtime error: " + log);
        if (error != null) Line(error.ToString());
        bool passed = error == null && Errors.Count == 0;
        Line(passed ? "PASS" : "FAIL");
        EditorApplication.Exit(passed ? 0 : 1);
    }

    static void Line(string message)
    {
        File.AppendAllText(Report, message + Environment.NewLine);
        Debug.Log("[QuakeWorkshopSmoke] " + message);
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static IEnumerator Until(Func<bool> ready, string description, double timeout = 20)
    {
        double deadline = EditorApplication.timeSinceStartup + timeout;
        while (!ready() && EditorApplication.timeSinceStartup < deadline) yield return null;
        Require(ready(), "Timed out waiting for " + description);
    }

    static void SelectResolution(int width, int height)
    {
        typeof(MobilePortraitGameView).GetMethod("ConfigureAndSelect", PrivateStatic)
            .Invoke(null, new object[] { width, height, "Workshop " + width + "x" + height, false });
    }

    static IEnumerator Resolution(int width, int height)
    {
        SelectResolution(width, height);
        yield return Until(() => Screen.width == width && Screen.height == height, width + "x" + height + " Game View");
        yield return null;
        Canvas.ForceUpdateCanvases();
    }

    static void Press(Button button)
    {
        Require(button && button.isActiveAndEnabled && button.IsInteractable(),
            "Cannot press " + (button ? button.name : "unassigned button"));
        Require(button.onClick.GetPersistentEventCount() > 0, "Missing serialized listener on " + button.name);
        var rect = (RectTransform)button.transform;
        var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        Require(new Rect(0, 0, Screen.width, Screen.height).Contains(center), button.name + " is outside the view");
        var pointer = new PointerEventData(EventSystem.current) { position = center, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
            button.name + " is blocked at " + center + " by " + (hits.Count > 0 ? hits[0].gameObject.name : "nothing"));
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }

    static IEnumerator Capture(string name)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Line("Capture unavailable without a graphics device: " + name);
            yield break;
        }
        string path = Path.Combine(Output, name + ".png");
        if (File.Exists(path)) File.Delete(path);
        // Unity's batch Game View may not schedule its asynchronous screenshot write.
        // The project's capture helper also renders authored uGUI and text offscreen.
        ScreenCapture.CaptureScreenshot(path);
        double deadline = EditorApplication.timeSinceStartup + 2;
        while (!File.Exists(path) && EditorApplication.timeSinceStartup < deadline) yield return null;
        if (!File.Exists(path))
        {
            var method = typeof(MinigamePolishedSceneBuilder).GetMethod("CaptureCurrentCamera", PrivateStatic);
            method.Invoke(null, new object[] { Camera.main, path, Screen.width, Screen.height, false, true });
        }
        Require(File.Exists(path) && new FileInfo(path).Length > 4096, "Missing/empty capture " + name);
        Line(name + ".png (" + Screen.width + "x" + Screen.height + ")");
    }

    static string Caption(TMP_Text text) => text.text.Trim().ToLower(new System.Globalization.CultureInfo("tr-TR"));

    static void CheckThreeFloors()
    {
        var floors = game.heavyFloors.Concat(game.lightFloors).Where(floor => floor.activeInHierarchy).ToArray();
        Require(floors.Length == 3, "Expected three visible floors");
        foreach (var floor in floors)
        {
            var parts = floor.GetComponentsInChildren<Renderer>();
            Require(parts.Length > 0, floor.name + " has no visible geometry");
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            var point = Camera.main.WorldToViewportPoint(bounds.center);
            Require(point.x > 0 && point.x < 1 && point.y > 0 && point.y < 1 && point.z > 0,
                floor.name + " is outside the camera view at " + point);
        }
    }

    static IEnumerator Test(bool success, bool last = false)
    {
        Press(game.testButton);
        string next = success ? (last ? "baştan oyna" : "sonraki") : "düzelt";
        yield return Until(() => game.testButton.IsInteractable() && Caption(game.testLabel) == next,
            "test result " + next + " in " + game.levelText.text);
        Line(game.levelText.text + " | " + game.statusText.text + " | " + game.testLabel.text);
    }

    static void CheckLevel(int number)
    {
        Require(game.levelText.text.Contains(number + " / 4"), "Unexpected level " + game.levelText.text);
        Require(!string.IsNullOrWhiteSpace(game.titleText.text) && !string.IsNullOrWhiteSpace(game.goalText.text),
            "Missing level title/goal");
        Require(Caption(game.testLabel) == "sına", "Unexpected primary action " + game.testLabel.text);
        Line(game.levelText.text + " | " + game.titleText.text + " | " + game.goalText.text);
    }

    static Button ExitButton()
    {
        return Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b =>
            Enumerable.Range(0, b.onClick.GetPersistentEventCount()).Any(i =>
                b.onClick.GetPersistentMethodName(i) == nameof(QuakeWorkshopManager.ExitWorkshop)));
    }

    static IEnumerator ClickAppButton(AppButton button)
    {
        Require(button != null && button.enabledInHierarchy, "Missing or disabled app button");
        yield return Until(() => button.worldBound.height > 0, button.name + " layout");
        button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);
        yield return Until(() =>
        {
            var hit = button.panel.Pick(button.worldBound.center);
            return hit != null && (hit == button || button.Contains(hit));
        }, button.name + " is reachable at its center");
        typeof(Clickable).GetMethod("SimulateSingleClick", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(button.clickable, new object[] { null, 0 });
    }

    static IEnumerator VerifyCardRoute()
    {
        yield return Deprem.Learning.Editor.LearningAppRuntimeVerification.WaitForApp();
        var app = Object.FindFirstObjectByType<LearningAppController>();
        Require(!app.ActiveProfile.adult, "The verification profile must start in child mode");
        var root = app.GetComponent<UIDocument>().rootVisualElement;
        yield return ClickAppButton(root.Q<AppButton>("Nav_games"));
        yield return ClickAppButton(root.Q<AppButton>("Play_Sarsıntı Atölyesi"));
        var bridge = LearningGameBridge.Instance;
        Require(bridge && bridge.IsLoading, "The child game card did not start its scene transition");
        yield return Until(() => !bridge.IsLoading && SceneManager.GetActiveScene().path == ScenePath,
            "workshop arrival from the child menu");
        var overlay = bridge.GetComponent<UIDocument>().rootVisualElement;
        yield return Until(() => overlay.Q("SceneTransition").resolvedStyle.display == DisplayStyle.None &&
            overlay.Q("ReturnToLearning").resolvedStyle.display == DisplayStyle.None, "transition layer dismissal");
        game = Object.FindFirstObjectByType<QuakeWorkshopManager>();
        CheckLevel(1);
        Canvas.ForceUpdateCanvases();
        Press(game.lightButton);
        Require(game.lightFloors[0].activeInHierarchy && game.testButton.IsInteractable(),
            "The workshop did not accept a build action with the navigation overlay present");
        Press(ExitButton());
        Require(bridge.IsLoading, "Workshop exit did not start the bridge's return transition");
        yield return Until(() => !bridge.IsLoading && SceneManager.GetActiveScene().name == LearningGameBridge.SceneName,
            "return through the game bridge");
        yield return Deprem.Learning.Editor.LearningAppRuntimeVerification.WaitForApp();
        var returnedApp = Object.FindFirstObjectByType<LearningAppController>();
        yield return Until(() => returnedApp.CurrentTab == "games" &&
            returnedApp.GetComponent<UIDocument>().rootVisualElement?.Q<AppButton>("Play_Sarsıntı Atölyesi") != null,
            "the child games tab and workshop card to reopen (current tab: " + returnedApp.CurrentTab + ")");
        Line("Child games tab, workshop card, raycast to build while the bridge is present, return to the games tab passed.");
    }

    static IEnumerator Play()
    {
        LearningProgress.UseVerificationStore(Path.Combine(Output, "test-profile-" + Guid.NewGuid().ToString("N") + ".json"));
        yield return Until(() => (game = Object.FindFirstObjectByType<QuakeWorkshopManager>()) != null &&
            game.lightButton && game.lightButton.isActiveAndEnabled && EventSystem.current != null, "authored workshop HUD");
        yield return Resolution(1080, 1920);
        CheckLevel(1);
        Require(!game.testButton.IsInteractable(), "An empty table can start a test");
        yield return Capture("01-baslangic");
        Press(game.lightButton);
        yield return Test(true);
        Press(game.testButton);
        CheckLevel(2);

        Press(game.heavyButton);
        Press(game.lightButton);
        string inventory = game.inventoryText.text;
        yield return Test(false);
        yield return Capture("02-duzeltme");
        Press(game.testButton);
        Require(game.inventoryText.text == inventory && game.undoButton.IsInteractable(),
            "Returning to edit discarded materials or undo history");
        Press(game.undoButton);
        Press(game.braceButton);
        Press(game.lightButton);
        yield return Test(true);
        Press(game.testButton);
        CheckLevel(3);

        Press(game.heavyButton);
        Press(game.braceButton);
        Press(game.lightButton);
        Press(game.lightButton);
        CheckThreeFloors();
        yield return Capture("03-uc-kat-dikey");
        yield return Resolution(1920, 1080);
        CheckThreeFloors();
        yield return Capture("03-uc-kat-yatay");
        yield return Resolution(1080, 1920);
        yield return Test(true);
        Press(game.testButton);
        CheckLevel(4);

        Press(game.heavyButton);
        Press(game.braceButton);
        Press(game.heavyButton);
        Press(game.braceButton);
        Press(game.lightButton);
        yield return Test(true, true);
        yield return Capture("04-final");
        Press(game.testButton);
        CheckLevel(1);
        Require(!game.undoButton.IsInteractable(), "Replay retained the last run's construction");
        Press(ExitButton());
        yield return Until(() => SceneManager.GetActiveScene().name == LearningGameBridge.SceneName, "return to the app");
        Line("Four stages, failed test, repair, undo, replay and return passed.");
        yield return VerifyCardRoute();
    }
}
