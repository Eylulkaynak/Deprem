using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Deprem.Learning
{
    // Owns only navigation. Existing story and Visual Scripting saves remain authoritative.
    public sealed class LearningGameBridge : MonoBehaviour
    {
        public const string SceneName = "Deprem_App";
        public static LearningGameBridge Instance { get; private set; }
        public static bool ReturnedFromGame { get; set; }
        private UIDocument document;
        private PanelSettings overlaySettings;
        private Button returnButton;
        private VisualElement confirmation;
        private VisualElement returnPicture;
        private VisualElement transitionLayer;
        private ProgressBar transitionProgress;
        public const string AdventureSavePrefix = "Deprem.YanYana.v1.";
        private int adventureChoice;
        private VisualElement adventureEntry, adventureActions, adventureLoading;
        private Label adventureStatus;
        private ProgressBar adventureProgress;
        private Action<string> adventureError;
        public bool AdventureEntryOpen => adventureEntry != null && adventureEntry.style.display == DisplayStyle.Flex;

        // The scene's Start graph consumes this once. Opening the scene directly keeps its menu.
        [UnityEngine.Scripting.Preserve]
        public static int TakeAdventureChoice()
        {
            if (!Instance) return 0;
            int choice = Instance.adventureChoice;
            Instance.adventureChoice = 0;
            return choice;
        }
        private bool Child => !LearningProgress.Current.Data.Active.adult;
        private bool loading, dialogOpen, landscapeGame;
        private bool returnButtonAtTop;
        private ScreenOrientation previousOrientation;
        private Vector2Int defaultOverlayResolution;
        private float previousTimeScale;
        private bool previousAudioPause;
        public bool IsLoading => loading;
        public static string RouteScene(string route)
        {
            switch (route)
            {
                case "esik": return "MainMenu";
                case "next-wave": return "NextWaveMenu";
                case "seweriously-flooded": return "SeweriouslyFlooded";
                case "adventure": return "YanYana_Adventure";
                case "minigames": return "Story_04_FiretruckRunner";
                default: return null;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; ReturnedFromGame = false; }
        public static void Ensure(PanelSettings settings, Font font)
        {
            if (Instance != null) return;
            var host = new GameObject("Learning Game Navigation");
            var bridge = host.AddComponent<LearningGameBridge>();
            bridge.overlaySettings = Instantiate(settings); bridge.overlaySettings.name = "Learning Game Overlay";
            bridge.defaultOverlayResolution = settings.referenceResolution;
            // UIDocument sorting only orders documents inside one panel. The panel itself
            // must render above the legacy UGUI canvases of the 3D scenes.
            bridge.overlaySettings.sortingOrder = 20000;
            bridge.document = host.AddComponent<UIDocument>(); bridge.document.panelSettings = bridge.overlaySettings; bridge.document.sortingOrder = 10000;
            bridge.BuildOverlay(font); bridge.Refresh();
        }
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject); SceneManager.sceneLoaded += SceneLoaded;
        }
        private void BuildOverlay(Font font)
        {
            var root = document.rootVisualElement; root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1; if (font != null) root.style.unityFont = font;
            root.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/LearningStyles"));
            returnButton = new Button(RequestReturn) { text = "‹  Eğitime dön", name = "ReturnToLearning" };
            returnButton.AddToClassList("compact");
            returnButton.style.position = Position.Absolute; returnButton.style.right = 14; returnButton.style.bottom = 14;
            returnButton.style.width = 164; root.Add(returnButton);
            returnPicture = NavigationPicture(true); returnButton.Add(returnPicture);
            returnButton.style.flexDirection = FlexDirection.Row; returnButton.style.alignItems = Align.Center; returnButton.style.justifyContent = Justify.Center;
            returnPicture.style.width = 32; returnPicture.style.height = 32;
            confirmation = new VisualElement(); confirmation.AddToClassList("modal-layer"); confirmation.style.display = DisplayStyle.None; root.Add(confirmation);
            Resources.Load<VisualTreeAsset>("LearningApp/SceneTransition").CloneTree(root);
            transitionLayer = root.Q("SceneTransition");
            transitionProgress = transitionLayer.Q<ProgressBar>("TransitionProgress");
        }
        private static VisualElement NavigationPicture(bool home)
        {
            var picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.style.width = 56; picture.style.height = 56; picture.style.alignSelf = Align.Center;
            picture.generateVisualContent += context =>
            {
                var p = context.painter2D; p.fillColor = new Color32(255,248,227,255);
                float scale=picture.contentRect.width/56f;
                Vector2 V(float x,float y)=>new Vector2(x,y)*scale;
                p.BeginPath();
                if(home) { p.MoveTo(V(5,26)); p.LineTo(V(28,6)); p.LineTo(V(51,26)); p.LineTo(V(45,26)); p.LineTo(V(45,49)); p.LineTo(V(33,49)); p.LineTo(V(33,34)); p.LineTo(V(23,34)); p.LineTo(V(23,49)); p.LineTo(V(11,49)); p.LineTo(V(11,26)); }
                else { p.MoveTo(V(15,7)); p.LineTo(V(49,28)); p.LineTo(V(15,49)); }
                p.ClosePath(); p.Fill();
            };
            return picture;
        }
        private void SceneLoaded(Scene scene, LoadSceneMode mode) => Refresh();
        private void Refresh()
        {
            if (returnButton == null) return;
            var scene = SceneManager.GetActiveScene();
            bool esikScene = AfetUyanisi.Core.GameSceneRouter.IsGameScene(scene);
            bool nextWave = scene.path.StartsWith("Assets/JamGames/NextWave/", StringComparison.Ordinal);
            bool hasOwnNavigation = scene.name == SceneName || scene.name == RouteScene("minigames") || nextWave;
            SetGameOrientation(esikScene || scene.path.StartsWith("Assets/JamGames/", StringComparison.Ordinal));
            bool showHomeIcon = Child || landscapeGame;
            returnButton.text = showHomeIcon ? "" : "‹  Eğitime dön";
            returnButton.tooltip = "Oyunlara dön";
            returnPicture.style.display = showHomeIcon ? DisplayStyle.Flex : DisplayStyle.None;
            returnButton.style.width = landscapeGame ? 64 : Child ? 76 : 164;
            returnButtonAtTop = esikScene;
            PositionReturnButton();
            returnButton.style.display = hasOwnNavigation ? DisplayStyle.None : DisplayStyle.Flex;
        }
        private void SetGameOrientation(bool landscape)
        {
            if (landscapeGame == landscape) return;
            landscapeGame = landscape;
            overlaySettings.referenceResolution = landscape ? new Vector2Int(defaultOverlayResolution.y, defaultOverlayResolution.x) : defaultOverlayResolution;
            if (!Application.isMobilePlatform) return;
            if (landscape)
            {
                previousOrientation = Screen.orientation;
                Screen.orientation = ScreenOrientation.LandscapeLeft;
            }
            else
            {
                Screen.orientation = previousOrientation;
            }
        }
        private void PositionReturnButton()
        {
            if (returnButton == null || Screen.height <= 0 || Screen.width <= 0) return;
            var safe = Screen.safeArea;
            float safeRight = 100f * (Screen.width - safe.xMax) / Screen.width;
            returnButton.style.right = Length.Percent(safeRight + (returnButtonAtTop ? 17f : 2f));
            returnButton.style.top = returnButtonAtTop ? new StyleLength(Length.Percent(100f * (Screen.height - safe.yMax) / Screen.height + 1.5f)) : new StyleLength(StyleKeyword.Auto);
            returnButton.style.bottom = returnButtonAtTop ? new StyleLength(StyleKeyword.Auto) : new StyleLength(Length.Percent(100f * safe.yMin / Screen.height + 1.5f));
        }
        private void Update()
        {
            PositionReturnButton();
#if ENABLE_LEGACY_INPUT_MANAGER
            bool backPressed = Input.GetKeyDown(KeyCode.Escape);
#else
            bool backPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#endif
            var scene = SceneManager.GetActiveScene();
            if (!loading && backPressed && scene.name != SceneName && scene.name != RouteScene("minigames") && !AfetUyanisi.Core.GameSceneRouter.IsGameScene(scene))
            { if (dialogOpen) CloseDialog(); else RequestReturn(); }
        }
        public void Launch(string route, Action<string> error = null)
        {
            if (loading || AdventureEntryOpen || webGameOpen) return;
            string webResource = route switch {
                "kagit-ustunde" => "KagitUstunde",
                "rewrite-it" => "RewriteIt",
                _ => null
            };
            string scene = RouteScene(route);
            if (webResource == null && (scene == null || !Application.CanStreamedLevelBeLoaded(scene)))
            {
                error?.Invoke("Bu oyun sahnesi derlemeye eklenmemiş: " + (scene ?? route));
                return;
            }
            if (route == "adventure")
            {
                ShowAdventureEntry(error);
                return;
            }
            if (!LearningProgress.Current.Save()) { error?.Invoke("İlerleme kaydedilemedi. Cihazdaki boş alanı kontrol et."); return; }
            if (webResource != null) OpenWebGame(webResource, error);
            else StartCoroutine(Load(scene, error));
        }
        private bool webGameOpen;
        private Action<string> webGameError;

        private void OpenWebGame(string resourceName, Action<string> error)
        {
            var page = Resources.Load<TextAsset>("JamGames/" + resourceName);
            if (page == null) { error?.Invoke("Oyun dosyası bulunamadı."); return; }
            try
            {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
                webGameOpen = true;
                webGameError = error;
                SetGameOrientation(true);
#if UNITY_ANDROID
                using var host = new AndroidJavaClass("com.deprem.jam.OfflineGame");
                host.CallStatic("open", gameObject.name, page.text);
#else
                DepremOpenJamPage(gameObject.name, page.text);
#endif
#else
                var path = System.IO.Path.Combine(Application.temporaryCachePath, resourceName + ".html");
                System.IO.File.WriteAllBytes(path, page.bytes);
                Application.OpenURL(new Uri(path).AbsoluteUri);
#endif
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (webGameOpen) OnJamPageClosed("Oyun penceresi açılamadı.");
                else error?.Invoke("Oyun penceresi açılamadı.");
            }
            finally { Resources.UnloadAsset(page); }
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void DepremOpenJamPage(string receiver, string html);
#endif
        [UnityEngine.Scripting.Preserve]
        public void OnJamPageClosed(string failure)
        {
            if (!webGameOpen) return;
            webGameOpen = false;
            SetGameOrientation(false);
            var report = webGameError;
            webGameError = null;
            if (!string.IsNullOrEmpty(failure)) report?.Invoke(failure);
        }
        public void ReturnToLearning()
        {
            if (loading) return;
            Deprem.Minigames.MinigameScenarioJourney.Cancel();
            CloseDialog(); ReturnedFromGame = true;
            StartCoroutine(Load(SceneName, null));
        }
        private void ShowAdventureEntry(Action<string> error)
        {
            if (adventureEntry == null)
            {
                var root = document.rootVisualElement;
                Resources.Load<VisualTreeAsset>("LearningApp/AdventureEntry").CloneTree(root);
                adventureEntry = root.Q("AdventureEntry");
                adventureActions = adventureEntry.Q("AdventureActions");
                adventureLoading = adventureEntry.Q("AdventureLoading");
                adventureProgress = adventureEntry.Q<ProgressBar>("AdventureProgress");
                adventureStatus = adventureEntry.Q<Label>("AdventureStatus");
                adventureEntry.Q<Button>("AdventureBack").clicked += CloseAdventureEntry;
                adventureEntry.Q<Button>("AdventurePlay").clicked += () => EnterAdventure(1);
                adventureEntry.Q<Button>("AdventureNew").clicked += () => EnterAdventure(2);
            }
            adventureError = error;
            bool saved = PlayerPrefs.HasKey(AdventureSavePrefix + "physical.Phase");
            adventureEntry.Q<Label>("AdventurePlayLabel").text = saved ? "Devam et" : "Başla";
            adventureEntry.Q<Button>("AdventureNew").style.display = saved ? DisplayStyle.Flex : DisplayStyle.None;
            adventureActions.style.display = DisplayStyle.Flex;
            adventureLoading.style.display = DisplayStyle.None;
            adventureEntry.Q<Button>("AdventureBack").SetEnabled(true);
            var page = adventureEntry.Q(className: "adventure-page");
            if (Screen.height > 0)
            {
                page.style.paddingTop = Length.Percent(100f * (Screen.height - Screen.safeArea.yMax) / Screen.height);
                page.style.paddingBottom = Length.Percent(100f * Screen.safeArea.yMin / Screen.height);
            }
            adventureEntry.style.display = DisplayStyle.Flex;
            adventureEntry.Q<Button>("AdventurePlay").Focus();
        }
        public void CloseAdventureEntry()
        {
            if (loading || !AdventureEntryOpen) return;
            adventureEntry.style.display = DisplayStyle.None;
            adventureError = null;
        }
        private void EnterAdventure(int choice)
        {
            if (loading) return;
            if (!LearningProgress.Current.Save())
            {
                var error = adventureError;
                CloseAdventureEntry();
                error?.Invoke("İlerleme kaydedilemedi. Cihazdaki boş alanı kontrol et.");
                return;
            }
            adventureChoice = choice;
            adventureActions.style.display = DisplayStyle.None;
            adventureLoading.style.display = DisplayStyle.Flex;
            adventureStatus.text = "Mahalle yükleniyor…";
            adventureEntry.Q<Button>("AdventureBack").SetEnabled(false);
            StartCoroutine(Load(RouteScene("adventure"), adventureError));
        }
        private IEnumerator Load(string scene, Action<string> error)
        {
            loading = true;
            bool adventure = AdventureEntryOpen;
            var progress = adventure ? adventureProgress : transitionProgress;
            progress.value = 0;
            returnButton.SetEnabled(false); Time.timeScale = 1; AudioListener.pause = false;
            if (!adventure) transitionLayer.style.display = DisplayStyle.Flex;
            yield return null;
            AsyncOperation operation = null;
            string failure = null;
            var previousPriority = Application.backgroundLoadingPriority;
            try
            {
                // The cover is already interactive. Spend up to 10 ms per frame integrating
                // the neighborhood while its progress bar is the only animated content.
                if (adventure) Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.Normal;
                try { operation = SceneManager.LoadSceneAsync(scene); }
                catch (Exception e) { failure = e.Message; Debug.LogException(e); }
                if (operation != null)
                {
                    while (!operation.isDone)
                    {
                        progress.value = operation.progress;
                        if (adventure && operation.progress >= .9f) adventureStatus.text = "Mahalle açılıyor…";
                        yield return null;
                    }
                    progress.value = 1;
                    yield return null;
                }
            }
            finally
            {
                if (adventure) Application.backgroundLoadingPriority = previousPriority;
            }
            if (adventure)
            {
                adventureEntry.style.display = DisplayStyle.None;
                adventureChoice = 0;
                adventureError = null;
            }
            else
            {
                transitionLayer.AddToClassList("leaving");
                yield return new WaitForSecondsRealtime(0.22f);
                transitionLayer.style.display = DisplayStyle.None;
                transitionLayer.RemoveFromClassList("leaving");
            }
            loading = false; returnButton.SetEnabled(true); Refresh();
            if (operation == null) error?.Invoke(failure ?? "Oyun sahnesi açılamadı.");
        }
        private void RequestReturn()
        {
            if (loading || dialogOpen) return;
            previousTimeScale = Time.timeScale; previousAudioPause = AudioListener.pause;
            Time.timeScale = 0; AudioListener.pause = true; dialogOpen = true;
            confirmation.Clear(); confirmation.style.display = DisplayStyle.Flex;
            var panel = new VisualElement(); panel.AddToClassList("modal"); confirmation.Add(panel);
            if (Child)
            {
                var heading = new Label("Ara verelim mi?"); heading.AddToClassList("title"); panel.Add(heading);
                Button Choice(string name,string label,bool home,Action action)
                {
                    var choice = new Button(action) { name = name }; choice.style.flexDirection = FlexDirection.Row;
                    choice.style.alignItems = Align.Center; choice.style.justifyContent = Justify.Center;
                    var icon=NavigationPicture(home);icon.style.width=32;icon.style.height=32;icon.style.marginRight=12;choice.Add(icon);
                    var caption=new Label(label) { pickingMode=PickingMode.Ignore };caption.style.fontSize=22;choice.Add(caption);return choice;
                }
                panel.Add(Choice("ConfirmReturnToLearning","Ana menü",true,ReturnToLearning));
                panel.Add(Choice("Resume3DGame","Devam et",false,CloseDialog));
                return;
            }
            var title = new Label("Eğitime dönelim mi?"); title.AddToClassList("title"); panel.Add(title);
            var message = new Label("Eğitim ilerlemen kaydedildi. Oyundan çıkmak istiyor musun?"); message.AddToClassList("paragraph"); panel.Add(message);
            panel.Add(new Button(ReturnToLearning) { text = "Eğitime dön" });
            var stay = new Button(CloseDialog) { text = "Oyuna devam et" }; stay.AddToClassList("secondary"); panel.Add(stay);
        }
        private void CloseDialog()
        {
            if (dialogOpen) { Time.timeScale = previousTimeScale; AudioListener.pause = previousAudioPause; }
            dialogOpen = false; if (confirmation != null) confirmation.style.display = DisplayStyle.None;
        }
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (Instance == this) { CloseDialog(); Instance = null; }
            if (overlaySettings != null) Destroy(overlaySettings);
        }
    }
}
