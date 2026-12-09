using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using Unity.Notifications;
#endif

namespace Deprem.Learning
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class LearningAppController : MonoBehaviour
    {
        [SerializeField] private Font bodyFont;
        private LearningCatalog catalog;
        private LearningProgress store;
        private LearningProfile Profile => store.Data.Active;
        private VisualElement root, safeArea, header, nav, modalLayer, lessonViewport;
        private VisualElement menuBackdrop;
        private IVisualElementScheduledItem backdropMotion;
        private ScrollView body;
        private AudioSource music, effects;
        private AudioClip clickTone, positiveTone, negativeTone, completeTone, badgeTone;
        private AudioClip lessonCorrectTone, lessonRetryTone;
        private readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private string tab = "education";
        private Action backAction;
        private LearningCourse course;
        private int exerciseIndex, lessonMistakes;
        private (LearningMistake mistake, LearningExercise exercise)[] reviewRound;
        private LearningDailyReview dailyLesson;
        private Action refreshDailyEntry;
        private int reviewCorrect;
        private Rect lastSafeArea;
        private Vector2Int lastSize;
        public LearningCatalog Catalog => catalog;
        public LearningProfile ActiveProfile => Profile;
        public string CurrentTab => tab;
        public string CurrentCourseId => course?.id;

        private void OnEnable()
        {
            store = LearningProgress.Current;
            UseShellPanel();
            root = GetComponent<UIDocument>().rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/LearningStyles"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/VisualPlay"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/Online"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/FamilyStyles"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/SourceLook"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/Icons"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/MobileShell"));
            // The theme's own font definition outranks unityFont, so the body font is set as a definition too.
            if (bodyFont != null) { root.style.unityFont = bodyFont; root.style.unityFontDefinition = FontDefinition.FromFont(bodyFont); }
            safeArea = root.Q("SafeArea"); header = root.Q("Header");
            menuBackdrop = root.Q("MenuBackdrop");
            backdropMotion = safeArea.schedule.Execute(() => safeArea.ToggleInClassList("backdrop-drift")).Every(5400);
            root.RegisterCallback<GeometryChangedEvent>(_ => ApplySafeArea());
            body = root.Q<ScrollView>("Body"); lessonViewport = root.Q("LessonViewport");
            nav = root.Q("BottomNav"); modalLayer = root.Q("ModalLayer");
            badgeNotice = root.Q("BadgeNotice");
            StartCoroutine(LoadLearningContent());
        }
        private bool ready;
        private IEnumerator LoadLearningContent()
        {
            var startup = root.Q("Startup");
            startup.style.display = DisplayStyle.Flex;
            var bar = startup.Q<ProgressBar>("StartupProgress");
            var content = Resources.LoadAsync<TextAsset>("LearningApp/catalog");
            var soundtrack = Resources.LoadAsync<AudioClip>("LearningApp/Audio/music");
            while (!content.isDone || !soundtrack.isDone)
            {
                bar.value = (content.progress + soundtrack.progress) * 50f;
                yield return null;
            }
            catalog = JsonUtility.FromJson<LearningCatalog>(((TextAsset)content.asset).text);
            store.RecoverMistakeModes(catalog);
            if (music == null) music = gameObject.AddComponent<AudioSource>();
            music.loop = true; music.playOnAwake = false; music.clip = (AudioClip)soundtrack.asset;
            if (effects == null) effects = gameObject.AddComponent<AudioSource>(); effects.playOnAwake = false;
            clickTone = Resources.Load<AudioClip>("LearningApp/Audio/click");
            positiveTone = Resources.Load<AudioClip>("LearningApp/Audio/correct");
            negativeTone = Resources.Load<AudioClip>("LearningApp/Audio/wrong");
            lessonCorrectTone = Resources.Load<AudioClip>("LearningApp/Audio/lesson-correct");
            lessonRetryTone = Resources.Load<AudioClip>("LearningApp/Audio/lesson-retry");
            completeTone = Resources.Load<AudioClip>("LearningApp/Audio/levelComplete");
            badgeTone = Resources.Load<AudioClip>("LearningApp/Audio/achievement");
            InitializeNarration();
            InitializeOnline();
            InitializeFamily();
            ApplyAudio();
            ApplyLearningReminder();
            LearningGameBridge.Ensure(sourcePanel != null ? sourcePanel : GetComponent<UIDocument>().panelSettings, bodyFont);
            ready = true; startup.style.display = DisplayStyle.None;
            // The splash Timeline can briefly disable and re-enable this document after its first reveal.
            if (LearningGameBridge.ReturnedFromGame) { playerChosen = true; ShowTab("games"); }
            else if (ShouldAskWhoIsPlaying) ShowWhoIsPlaying();
            else ShowTab(tab);
            LearningGameBridge.ReturnedFromGame = false;
            ApplySafeArea();
        }
        private void OnDisable() { ready = false; ClearBadgeNotices(); backdropMotion?.Pause(); ShutdownFamily(); ShutdownOnline(); StopNarration(); StopAllCoroutines(); music?.Stop(); effects?.Stop(); store?.Save(); }
        private bool appPaused;
        private void OnApplicationPause(bool pause)
        {
            appPaused = pause; miniClockSample = Time.realtimeSinceStartupAsDouble;
            PauseNarration(pause); if (pause) store?.Save();
            if (!pause && ready)
            {
                if (dailyLesson != null && !dailyLesson.IsDay(DateTime.Today)) StartDailyReview(backAction);
                else refreshDailyEntry?.Invoke();
            }
        }
        private void OnApplicationQuit() => store?.Save();
        private void Update()
        {
            if (!ready) return;
            UpdateNarrationMix();
            UpdateOnlineRace();
            UpdateMiniClock();
            CheckReminderPermission();
            if (lastSafeArea != Screen.safeArea || lastSize != new Vector2Int(Screen.width, Screen.height)) ApplySafeArea();
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape)) Back();
#elif ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
#endif
        }
        // Tablets get their own shell scale: the reference height fills the screen, so pages gain
        // room instead of being a magnified phone. The mini-game pages and the game overlay keep
        // the phone scale they were designed and verified with.
        private PanelSettings sourcePanel, shellPanel;
        private bool shellGamePage;
        private void UseShellPanel()
        {
            var document = GetComponent<UIDocument>();
            if (shellPanel != null || document.panelSettings == null) return;
            sourcePanel = document.panelSettings;
            shellPanel = Instantiate(sourcePanel); shellPanel.name = sourcePanel.name + " (app shell)";
            document.panelSettings = shellPanel;
        }
        private void OnDestroy() { if (shellPanel != null) Destroy(shellPanel); }
        private static bool TabletScreen => Screen.width > 0 && (float)Screen.height / Screen.width < 1.62f;
        private void UseShellScale(bool gamePage)
        {
            shellGamePage = gamePage;
            bool tablet = TabletScreen && !gamePage;
            if (shellPanel != null)
            {
                float match = tablet ? 1f : sourcePanel.match;
                if (!Mathf.Approximately(shellPanel.match, match)) shellPanel.match = match;
            }
            safeArea?.EnableInClassList("tablet", tablet);
        }
        private void ApplySafeArea()
        {
            lastSafeArea = Screen.safeArea; lastSize = new Vector2Int(Screen.width, Screen.height);
            if (safeArea == null || Screen.width == 0 || Screen.height == 0) return;
            UseShellScale(shellGamePage);
            float ratio = root.resolvedStyle.width / Screen.width;
            if (float.IsNaN(ratio) || ratio <= 0) return;
            safeArea.EnableInClassList("review-short-screen", lastSafeArea.height * ratio < 820f);
            safeArea.style.paddingTop = (Screen.height - lastSafeArea.yMax) * ratio;
            safeArea.style.paddingBottom = lastSafeArea.yMin * ratio;
            safeArea.style.paddingLeft = lastSafeArea.xMin * ratio;
            safeArea.style.paddingRight = (Screen.width - lastSafeArea.xMax) * ratio;
        }
        private void ApplyAudio()
        {
            if (music == null) return;
            music.volume = store.Data.volume * 0.38f;
            if (store.Data.music && !music.isPlaying) music.Play();
            else if (!store.Data.music) music.Pause();
            effects.volume = store.Data.volume;
        }
        private float PlayCue(AudioClip clip)
        {
            if (!store.Data.effects || effects.volume <= 0 || clip == null) return 0;
            effects.PlayOneShot(clip);
            return clip.length;
        }
        private void Sound(bool positive) => PlayCue(positive ? positiveTone : negativeTone);
        private bool Save()
        {
            if (store.Save()) { familyService?.MarkDirty(Profile.id); return true; }
            Notice("Kayıt tamamlanamadı", "Cihazdaki boş alanı kontrol et. İlerlemen bu oturumda korunuyor."); return false;
        }
        private VisualElement Box(VisualElement parent, string classes = null)
        {
            var element = new VisualElement(); AddClasses(element, classes); parent.Add(element); return element;
        }
        private static void AddClasses(VisualElement element, string classes)
        {
            foreach (string c in (classes ?? "").Split(' ')) if (c.Length > 0) element.AddToClassList(c);
        }
        private Label Text(VisualElement parent, string value, string classes = "paragraph")
        {
            var label = new Label(value ?? "") { enableRichText = false }; AddClasses(label, classes); parent.Add(label); return label;
        }
        private Button Button(VisualElement parent, string title, Action action, string classes = null, string name = null, bool clickSound = true)
        {
            var button = new Button(() => { if (clickSound) PlayCue(clickTone); action(); }) { text = title, name = name ?? title, enableRichText = false };
            AddClasses(button, classes); parent.Add(button); return button;
        }
        private Image Art(VisualElement parent, string key, string classes = "art")
        {
            var image = new Image { image = ArtTexture(key), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            AddClasses(image, classes); parent.Add(image); return image;
        }
        private Texture2D ArtTexture(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (!textures.TryGetValue(key, out var texture))
            {
                var entry = catalog.art.FirstOrDefault(a => a.key == key);
                texture = entry == null ? null : Resources.Load<Texture2D>(entry.resource);
                textures[key] = texture;
            }
            return texture;
        }
        private void SetStoryArt(VisualElement window, LearningExercise exercise)
        {
            var texture = ArtTexture(exercise?.SceneArt);
            window.style.backgroundImage = texture == null ? StyleKeyword.None : new StyleBackground(texture);
            window.EnableInClassList("has-story-art", texture != null);
        }
        private void Progress(VisualElement parent, float value)
        {
            var track = Box(parent, "progress-track"); var fill = Box(track, "progress-fill");
            fill.style.width = Length.Percent(Mathf.Clamp01(value) * 100);
        }
        private void ResetPage(string title, string subtitle, bool showNav = true, Action toolbarReturn = null)
        {
            LeaveFamilyPage();
            ResetNarrationPage();
            onlineScreen = null; onlineContent = null; onlineStatus = null; onlineHud = null;
            StopAllCoroutines(); miniActive = false; course = null; reviewRound = null; currentPractice = null;
            dailyLesson = null; refreshDailyEntry = null;
            memoryWatching = false;
            safeArea.RemoveFromClassList("intro-open");
            if (screenLook != null) safeArea.RemoveFromClassList(screenLook);
            screenLook = null;
            header.RemoveFromClassList("source-hud"); header.RemoveFromClassList("page-bar");
            modalLayer.RemoveFromClassList("toolbar-menu-open");
            header.Clear(); body.Clear(); lessonViewport.Clear(); nav.Clear(); modalLayer.Clear(); modalLayer.style.display = DisplayStyle.None;
            root.Q("App").SetEnabled(true);
            UseShellScale(gamePage: false);
            body.scrollOffset = Vector2.zero; backAction = () => ShowTab("education");
            safeArea.EnableInClassList("adult", Profile.adult);
            BuildHeader(title, subtitle, toolbarReturn);
            nav.style.display = showNav ? DisplayStyle.Flex : DisplayStyle.None;
            menuBackdrop.style.display = DisplayStyle.Flex;
            if (showNav) backdropMotion.Resume(); else backdropMotion.Pause();
            if (showNav) BuildNavigation();
            RefreshProgressIndicators();
        }
        public void ShowTab(string value)
        {
            CloseGrownUpArea();
            if (noticeOwner != null && (noticeOwner != Profile || Profile.badges.Count == 0)) ClearBadgeNotices();
            if (online != null) EnsureOnlineProfile();
            if (familyService?.ParentSignedIn == true) familyService.LockParent();
            if (!Profile.badgesInitialized)
            {
                SyncBadges(true);
                Profile.badgesInitialized = true;
                store.Save();
            }
            if (online?.Room != null && !online.Room.Terminal && online.Self?.status == "joined")
            { ShowOnlineScreen("room"); return; }
            tab = value;
            switch (value)
            {
                case "games": ShowVisualGames(); break;
                case "family": ShowOnlineScreen("friends"); break;
                case "profile": ShowProfile(); break;
                default:
                    tab = "education";
                    if (Profile.adult) OpenAdultReader();
                    else if (!Profile.hasLessonViewChoice || Profile.useLessonMap) ShowLessonMap();
                    else ShowEducation();
                    break;
            }
        }
        private void Stat(VisualElement parent, string value, string label)
        { var stat = Box(parent, "stat"); Text(stat, value, "stat-value"); Text(stat, label, "small"); }
        private void PreviewCourse(LearningCourse item)
        {
            var panel = Modal("", ""); panel.Clear(); panel.AddToClassList("course-preview");
            var well = Box(panel, "preview-well story-window");
            if (!item.adult) SetStoryArt(well, item.exercises[0]);
            else Art(well, item.icon, "preview-icon");
            Text(panel, item.title, "preview-name"); Text(panel, item.subtitle, "preview-description");
            var best = Profile.courseScores.Find(s => s.id == item.id);
            if (best?.best > 0) Text(panel, "En iyi ders puanın " + best.best, "small");
            var start = Button(panel, "Başla", () => StartCourse(item.id), "arcade-button green-skin", "Derse başla");
            Text(start, "▷", "start-glyph").pickingMode = PickingMode.Ignore;
            Button(panel, "×", CloseModal, "preview-close", "Yola dön").tooltip = "Yola dön";
        }
        private void OpenAdultReader()
        {
            var courses = catalog.Courses(true);
            var resume = Array.FindIndex(courses, c => c.id == Profile.resumeCourse);
            StartCourse(courses[resume >= 0 ? resume : Mathf.Clamp(Profile.adultReaderPage, 0, courses.Length - 1)].id);
        }
        public void StartCourse(string id, bool resume = false)
        {
            var found = catalog.courses.First(c => c.id == id);
            int savedIndex = resume && Profile.resumeCourse == id ? Profile.resumeExercise : 0;
            int savedMistakes = resume && Profile.resumeCourse == id ? Profile.resumeMistakes : 0;
            if (savedMistakes >= 3) { savedIndex = 0; savedMistakes = 0; }
            ResetPage(found.adult ? "Yetişkin eğitimi" : "Öğrenme zamanı", found.title, found.adult,
                found.adult ? () => ShowTab("education") : null); course = found;
            exerciseIndex = Mathf.Clamp(savedIndex, 0, course.exercises.Length - 1); lessonMistakes = Mathf.Clamp(savedMistakes, 0, 2);
            if (found.adult)
            {
                Profile.adultReaderPage = Array.IndexOf(catalog.Courses(true), found);
                if (Profile.resumeCourse?.StartsWith("adult-", StringComparison.Ordinal) == true) Profile.resumeCourse = "";
            }
            else { Profile.resumeCourse = id; Profile.resumeExercise = exerciseIndex; Profile.resumeMistakes = lessonMistakes; }
            Save();
            backAction = found.adult ? () => ShowTab("profile") : () => Confirm("Derse ara verilsin mi?", "Kaldığın adım kaydedildi. Eğitim yolundan devam edebilirsin.", "Eğitim yoluna dön", () => ShowTab("education"));
            if (!found.adult) header.Q<Button>("ModeSwitch").SetEnabled(false);
            RenderExercise();
        }
        private void RenderExercise()
        {
            ResetNarrationPage();
            lessonViewport.Clear(); var exercise = course.exercises[exerciseIndex];
            int points = course.exercises.Take(exerciseIndex).Count(e => e.kind != "info") * 20;
            bool reviewing = reviewRound != null || dailyLesson != null;
            bool childReview = reviewing && !course.adult;
            bool adultCourse = course.adult && !reviewing;
            bool article = adultCourse && exercise.kind == "info";
            SetScreenLook(article ? "adult-reader" : "child-lesson");
            lessonViewport.EnableInClassList("child-review-viewport", childReview);
            lessonViewport.EnableInClassList("child-story-viewport", !course.adult && !reviewing);
            nav.style.display = article ? DisplayStyle.Flex : DisplayStyle.None;
            var frameName = article ? "LessonFrame" : childReview ? "ReviewLessonFrame" : "ChildLessonFrame";
            var frame = Resources.Load<VisualTreeAsset>("LearningApp/" + frameName).Instantiate();
            if (reviewing) frame.AddToClassList("personal-review-lesson");
            lessonViewport.Add(frame);
            EnterPageMotion(frame);
            var courses = catalog.Courses(course.adult); int index = Array.IndexOf(courses, course);
            frame.Q<Label>("Chapter").text = dailyLesson != null ? "Günlük kişisel tekrar" : reviewing ? "Kişisel tekrar" : article ? "Yetişkin Afet Eğitimi" : adultCourse ? "Mini test" : "Bölüm " + (index + 1);
            frame.Q<Label>("Heading").text = reviewing ? exercise.skill : article ? "Konu anlatımı ve kısa kontroller" : course.title;
            var pointLabel = frame.Q<Label>("LessonPoints");
            pointLabel.text = adultCourse ? "Test " + Profile.adultQuizCorrect.Count + "/" + Profile.adultQuizAnswered.Count : points + " puan";
            if (reviewing) pointLabel.style.display = DisplayStyle.None;
            if (article)
            {
                Progress(frame.Q("Meter"), (index + 1f) / courses.Length);
                frame.Q<Label>("Hearts").text = (index + 1) + "/" + courses.Length;
                frame.Q<Label>("Section").text = course.subtitle;
                Button(frame.Q("ReaderActions"), index == 0 ? "Menü" : "Önceki", () => {
                    if (index == 0) ShowTab("profile"); else StartCourse(courses[index - 1].id);
                }, "secondary", "PreviousCourse");
            }
            else
            {
                var leave = frame.Q<Button>("LeaveLesson");
                if (adultCourse) leave.tooltip = "Yetişkin menüsüne dön";
                if (reviewing) leave.tooltip = "Tekrardan çık";
                leave.clicked += () => { PlayCue(clickTone); Back(); };
                var secondaryAction = frame.Q<Button>("RestartLesson");
                if (reviewing) secondaryAction.style.display = DisplayStyle.None;
                else if (adultCourse)
                {
                    frame.AddToClassList("study-adult-quiz");
                    secondaryAction.name = "PreviousCourse";
                    secondaryAction.text = index == 0 ? "Menü" : "Önceki";
                    secondaryAction.tooltip = index == 0 ? "Menüye dön" : "Önceki konu";
                    secondaryAction.clicked += () => {
                        PlayCue(clickTone);
                        if (index == 0) ShowTab("profile"); else StartCourse(courses[index - 1].id);
                    };
                }
                else secondaryAction.clicked += () => {
                    PlayCue(clickTone); Confirm("Derse baştan başlansın mı?", course.title, "Baştan başla", () => StartCourse(course.id));
                };
                frame.Q<Button>("LessonSettings").clicked += () => {
                    PlayCue(clickTone);
                    var sheet = Modal("", ""); sheet.Clear(); sheet.AddToClassList("preferences-sheet");
                    Text(sheet, "Ayarlar", "friends-heading");
                    var choices = new ScrollView(ScrollViewMode.Vertical) { name = "LessonPreferences" };
                    choices.verticalScrollerVisibility = ScrollerVisibility.Hidden; choices.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                    sheet.Add(choices);
                    AddPreferences(choices.contentContainer);
                    Button(sheet, "Tamam", CloseModal, "arcade-button blue-skin", "CloseLessonSettings");
                };
                if (adultCourse)
                {
                    frame.Q<Label>("Hearts").text = (index + 1) + "/" + courses.Length;
                    Progress(frame.Q("Dots"), (index + 1f) / courses.Length);
                }
                else
                {
                    frame.Q<Label>("Hearts").text = reviewing ? $"{exerciseIndex + 1} / {course.exercises.Length}" :
                        new string('♥', Math.Max(0, 3 - lessonMistakes)) + new string('♡', Math.Min(3, lessonMistakes));
                    for (int i = 0; i < course.exercises.Length; i++) Box(frame.Q("Dots"), i <= exerciseIndex ? "reader-dot filled" : "reader-dot");
                }
            }
            NarrationControls(frame.Q("Listen"));
            if (!course.adult)
            {
                // Children who cannot read yet find listen, stop and restart by their pictures.
                frame.AddToClassList("picture-dock");
                DockButton(narrationReplay, "volume"); DockButton(narrationStop, "stop-fill");
                if (!reviewing) DockButton(frame.Q<Button>("RestartLesson"), "reset");
            }
            Narrate(ExerciseVoice(exercise));
            if (childReview)
                frame.Q("ReviewScene").AddToClassList(catalog.ReviewSceneFor(exercise));
            else if (course.adult)
                Art(frame.Q("Illustration"), string.IsNullOrEmpty(exercise.icon) ? course.icon : exercise.icon, "lesson-item");
            else
            {
                frame.AddToClassList("illustrated-lesson");
                SetStoryArt(frame.Q("StudyScene"), exercise);
            }
            frame.Q<Label>("Title").text = exercise.kind == "info" ? exercise.title : exercise.prompt;
            if (exercise.kind == "info")
            {
                string copy = string.IsNullOrEmpty(exercise.displayText) ? exercise.text : exercise.displayText;
                var reading = frame.Q("Copy");
                if (!course.adult)
                {
                    reading.AddToClassList("study-reading-card");
                    Art(reading, string.IsNullOrEmpty(exercise.icon) ? course.icon : exercise.icon, "study-reading-cue");
                    reading = Box(reading, "study-reading-text");
                }
                var paragraphs = copy.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < paragraphs.Length; i++)
                {
                    string paragraph = paragraphs[i];
                    bool task = (article && paragraphs.Length > 1 && i == paragraphs.Length - 1) || paragraph.StartsWith("Bugün:");
                    Text(reading, paragraph, task ? "lesson-task" : paragraph.StartsWith("• ") ? "lesson-paragraph reader-bullet" : "lesson-paragraph");
                }
                Button(frame.Q(course.adult ? "ReaderActions" : "Actions"), course.adult ? (index + 1 == courses.Length ? "Bitir" : "Sonraki") : "Devam et",
                    NextExercise, course.adult ? "reader-next" : "arcade-button green-skin", "ContinueLesson"); return;
            }
            frame.AddToClassList("lesson-question");
            var choices = frame.Q("Choices");
            var feedback = frame.Q("Feedback");
            var actions = frame.Q("Actions");
            var copyArea = frame.Q("Copy");
            if (!adultCourse && !string.IsNullOrEmpty(exercise.situation))
            {
                var situation = frame.Q<Label>(reviewing ? "Situation" : "StudyCaption");
                situation.text = exercise.situation;
                situation.style.display = DisplayStyle.Flex;
                if (!reviewing) situation.parent.AddToClassList("study-captioned");
            }
            else if (!string.IsNullOrEmpty(exercise.situation)) Text(copyArea, exercise.situation, "study-situation");
            Button selectedButton = null;
            LearningChoice selectedChoice = null;
            bool answered = false;
            if (!adultCourse && !string.IsNullOrEmpty(exercise.hint))
            {
                bool expanded = false;
                var hintLabel = new Label(exercise.hint) { name = "LessonHint", enableRichText = false };
                hintLabel.AddToClassList("lesson-hint-text");
                hintLabel.style.display = DisplayStyle.None;
                Button toggle = null;
                toggle = Button(copyArea, "İpucu", () => {
                    expanded = !expanded;
                    hintLabel.style.display = expanded ? DisplayStyle.Flex : DisplayStyle.None;
                    frame.EnableInClassList(childReview ? "review-hint-open" : "study-hint-open", expanded);
                    toggle.text = expanded ? "İpucunu gizle" : "İpucu";
                }, "lesson-hint-toggle", "LessonHintToggle");
                copyArea.Add(hintLabel);
            }
            void CheckAnswer()
            {
                if (answered || selectedChoice == null || frame.panel == null) return;
                if (dailyLesson != null)
                {
                    var now = DateTime.Now;
                    if (!dailyLesson.IsDay(now)) { StartDailyReview(backAction); return; }
                    if (!dailyLesson.Answer(Profile, now, exerciseIndex, selectedChoice.correct, selectedChoice.practiceId)) return;
                    if (dailyLesson.completed) SyncBadges();
                    Save();
                }
                answered = true;
                var choice = selectedChoice;
                selectedButton.RemoveFromClassList("choice-selected");
                selectedButton.AddToClassList(choice.correct ? "correct" : "wrong");
                frame.AddToClassList("lesson-answered");
                choices.SetEnabled(false);
                float cueDuration = PlayCue(choice.correct ? lessonCorrectTone : lessonRetryTone);
                copyArea.Clear();
                actions.Clear();
                if (reviewRound != null)
                {
                    Profile.AnswerReview(reviewRound[exerciseIndex].mistake, choice.correct);
                    if (!Profile.adult && !choice.correct && !string.IsNullOrEmpty(choice.practiceId))
                        Profile.RecordMistake(exercise, choice, false);
                    if (choice.correct) reviewCorrect++;
                    Save();
                }
                else if (adultCourse)
                {
                    if (!Profile.adultQuizAnswered.Contains(course.id)) Profile.adultQuizAnswered.Add(course.id);
                    if (choice.correct && !Profile.adultQuizCorrect.Contains(course.id)) Profile.adultQuizCorrect.Add(course.id);
                    pointLabel.text = "Test " + Profile.adultQuizCorrect.Count + "/" + Profile.adultQuizAnswered.Count;
                    if (choice.correct) Save();
                }
                else if (!reviewing && choice.correct) pointLabel.text = (points + 20) + " puan";
                if (!reviewing && !choice.correct)
                {
                    lessonMistakes++;
                    if (!course.adult)
                    {
                        Profile.resumeMistakes = lessonMistakes;
                        frame.Q<Label>("Hearts").text = new string('♥', Math.Max(0, 3 - lessonMistakes)) + new string('♡', Math.Min(3, lessonMistakes));
                    }
                    Profile.RecordMistake(exercise, choice, course.adult); Save();
                }
                var message = Box(feedback, choice.correct ? "feedback" : "feedback wrong");
                Reveal(message, "feedback-enter");
                var correctChoice = exercise.choices.First(c => c.correct);
                Text(message, choice.correct ? "✓  Doğru!" : reviewing ? "Doğru yanıt · " + correctChoice.label : "×  Yanlış cevap", "path-name");
                string explanation = !string.IsNullOrEmpty(choice.feedback) ? choice.feedback : choice.correct ? exercise.success : exercise.tip;
                if (string.IsNullOrEmpty(explanation)) explanation = exercise.text;
                Text(message, explanation, "paragraph");
                Narrate(new[] { choice.correct ? null : RetryVoice, reviewing && !choice.correct ? correctChoice.label : null, explanation }, startDelay: Mathf.Max(.18f, cueDuration + .04f));
                string buttonStyle = choice.correct ? "arcade-button green-skin" : "arcade-button orange-skin";
                if (reviewing || choice.correct) Button(actions, reviewing && exerciseIndex + 1 == course.exercises.Length ? "Tekrarı bitir" : "Devam et", NextExercise, buttonStyle, "NextExercise");
                else if (lessonMistakes >= 3) Button(actions, "Bir kez daha deneyelim", () => StartCourse(course.id), buttonStyle);
                else Button(actions, "Tekrar dene", RenderExercise, buttonStyle);
            }
            var check = Button(actions, "Kontrol et", CheckAnswer, "arcade-button green-skin", "CheckAnswer", false);
            check.SetEnabled(false);
            bool pictures = exercise.choices.All(c => !string.IsNullOrEmpty(c.icon));
            choices.EnableInClassList("study-picture-choices", pictures);
            // A very long word cannot wrap inside a picture card, so the whole set gets a smaller caption.
            choices.EnableInClassList("study-long-words", pictures && exercise.choices.Any(c => c.label.Split(' ').Any(w => w.Length >= 16)));
            if (!course.adult && !reviewing && pictures && exercise.choices.Length > 3) frame.AddToClassList("study-two-rows");
            if (childReview && exercise.choices.Length >= 4) frame.AddToClassList("review-many-answers");
            int columns = exercise.choices.Length <= 3 ? exercise.choices.Length : 2;
            var answerRow = choices;
            for (int i = 0; i < exercise.choices.Length; i++)
            {
                var choice = exercise.choices[i];
                Button button = null;
                if (pictures && i % columns == 0)
                    answerRow = Box(choices, "study-picture-row");
                button = Button(answerRow, "", () => {
                    if (answered) return;
                    selectedButton?.RemoveFromClassList("choice-selected");
                    selectedChoice = choice; selectedButton = button;
                    button.AddToClassList("choice-selected");
                    check.SetEnabled(true);
                }, "choice", "Answer_" + i);
                if (!string.IsNullOrEmpty(choice.icon) && (!childReview || pictures)) Art(button, choice.icon);
                Text(button, choice.label, "");
                if (childReview) Box(button, "review-choice-mark").pickingMode = PickingMode.Ignore;
            }
        }
        private void NextExercise()
        {
            if (course == null) return;
            if (dailyLesson != null)
            {
                if (!dailyLesson.IsDay(DateTime.Today)) { StartDailyReview(backAction); return; }
                if (exerciseIndex >= dailyLesson.Answered) return;
            }
            exerciseIndex++;
            if (reviewRound != null || dailyLesson != null)
            {
                if (exerciseIndex < course.exercises.Length) { RenderExercise(); return; }
                if (dailyLesson != null)
                {
                    ShowDailySummary(dailyLesson, backAction);
                    return;
                }
                string result = $"{course.exercises.Length} sorudan {reviewCorrect} tanesini doğru yanıtladın.";
                if (reviewRound.Any(r => r.mistake.reviewWins < 2)) result += " Birkaç ders sonra yeniden pratik yapabilirsin.";
                Profile.RecordActivity(DateTime.Now); SyncBadges(); Save();
                backAction();
                var sheet = Modal("Tekrar tamamlandı", result);
                Button(sheet, "Devam et", CloseStudyNotice, "green", "FinishReview");
                return;
            }
            if (exerciseIndex < course.exercises.Length)
            { Profile.resumeExercise = exerciseIndex; Save(); RenderExercise(); return; }
            var finished = course;
            int points = finished.exercises.Count(e => e.kind != "info") * 20;
            bool first = Profile.CompleteCourse(finished.id, DateTime.Now, points);
            var newBadges = SyncBadges();
            var courses = catalog.Courses(finished.adult);
            int next = Array.IndexOf(courses, finished) + 1;
            if (finished.adult && next < courses.Length)
            {
                Save(); ContinueToCourse(courses[next]); return;
            }
            ResetPage("Harika iş çıkardın!", finished.title, false);
            SetScreenLook("unit-complete");
            var reward = Resources.Load<VisualTreeAsset>("LearningApp/UnitReward").Instantiate(); lessonViewport.Add(reward);
            EnterPageMotion(reward);
            Reveal(reward.Q("Medal"), "star-enter", 100);
            if (finished.adult) Art(reward.Q("Medal"), finished.icon, "completion-art");
            else
            {
                reward.AddToClassList("illustrated-completion");
                SetStoryArt(reward.Q("Medal"), finished.exercises[0]);
            }
            reward.Q<Label>("Score").text = finished.title;
            reward.Q<Label>("Unlock").text = next == courses.Length ? "Tüm eğitim tamamlandı!" : first ? "Sıradaki bölüm açıldı." : "Bölümü tekrar tamamladın.";
            var finish = reward.Q<Button>("FinishLesson");
            finish.text = finished.adult ? "Menüye dön" : Profile.hasLessonViewChoice && !Profile.useLessonMap ? "Derslere dön" : "Haritaya dön";
            finish.clicked += () => { PlayCue(clickTone); ShowTab(finished.adult ? "profile" : "education"); };
            var nextButton = reward.Q<Button>("NextCourse");
            if (next < courses.Length)
                nextButton.clicked += () => { PlayCue(clickTone); ContinueToCourse(courses[next]); };
            else
            {
                nextButton.style.display = DisplayStyle.None;
                reward.Q("MainAction").Add(finish);
                finish.AddToClassList("completion-primary");
            }
            reward.Q<Label>("Xp").style.display = first ? DisplayStyle.Flex : DisplayStyle.None;
            var stats = reward.Q("Stats");
            Stat(stats, points.ToString(), "DERS PUANI");
            if (finished.adult) Stat(stats, Profile.adultQuizCorrect.Count + " / " + Profile.adultQuizAnswered.Count, "DOĞRU YANIT");
            else Stat(stats, Math.Max(0, 3 - lessonMistakes) + " / 3", "KALAN CAN");
            Stat(stats, Profile.DisplayStreak(DateTime.Now) + " gün", "SERİ");
            reward.Q<Button>("ReplayLesson").clicked += () => { PlayCue(clickTone); StartCourse(finished.id); };
            reward.Q<Button>("Oyunlar").clicked += () => { PlayCue(clickTone); ShowTab("games"); };
            if (!finished.adult)
                AddDailyReviewEntry(reward.Q("DailyReviewSlot"), () => ShowTab("education"), showEmpty: false);
            NarrationControls(reward.Q("Listen")); Narrate(new[] { LessonCompleteVoice });
            ShowEarnedBadgeSummary(newBadges, reward.Q("BadgeSlot"));
            if (newBadges.Length == 0) PlayCue(completeTone);
            Save();
        }
        private void OpenGame(string route)
        {
            if (!Save()) return;
            StopNarration();
            LearningGameBridge.Instance.Launch(route, error => Notice("Oyun açılamadı", error));
        }
        private Foldout Disclosure(VisualElement parent, string title, string name)
        {
            var group = new Foldout { name = name, text = title, value = false };
            group.AddToClassList("page-disclosure"); parent.Add(group);
            return group;
        }

        private void ShowProfile()
        {
            ResetPage("Profilim", "", toolbarReturn: () => ShowTab("profile"));
            SetScreenLook("profile-screen");
            if (!Profile.adult)
            {
                ShowChildProfile();
                return;
            }
            var card = Box(body, "source-player");
            var line = Box(card, "row");
            string initial = string.IsNullOrEmpty(Profile.name) ? "O" : System.Globalization.StringInfo.GetNextTextElement(Profile.name).ToUpperInvariant();
            Text(line, initial, "player-initial");
            var copy = Box(line, "grow"); Text(copy, Profile.name, "source-player-name");
            Text(copy, Profile.completed.Count + " ders · " + Profile.xp + " XP", "player-role");
            Button(line, "Düzenle", ShowSettings, "secondary compact", "EditProfile");
            var stats = Box(card, "player-counts");
            void Count(string icon, string value)
            {
                var group = Box(stats, "row player-stat");
                Box(group, "player-symbol symbol-" + icon); Text(group, value, "player-value");
            }
            Count("fire", Profile.DisplayStreak(DateTime.Now) + " gün");
            Count("cup", Profile.badges.Count + " rozet");
            Count("star", Profile.TotalStars + " yıldız");
            var menu = Box(body, "profile-links");
            AddReviewEntry(menu, ShowProfile);
            var achievements = ProfileMenuAction(menu, "Rozetlerim", "Başarımlar", "star", ShowAchievements);
            int unseen = Profile.badges.Count(b => !b.seen);
            if (unseen > 0) Text(achievements, unseen.ToString(), "profile-unread");
            ProfileMenuAction(menu, "Deprem rehberi", "Deprem rehberi", "guide", ShowGuide);
            ProfileMenuAction(menu, "Hazırlık planım", "Hazırlık planım", "plan", ShowPlan);
            ProfileMenuAction(menu, "Ayarlar", "Ses ve profil ayarları", "settings", ShowSettings);
            AddProfileHistoryAndFamily(body);
        }

        private Button ProfileMenuAction(VisualElement parent, string label, string name, string symbol, Action action)
        {
            var button = Button(parent, label, action, "profile-menu", name);
            Box(button, "profile-menu-icon symbol-" + symbol).pickingMode = PickingMode.Ignore;
            return button;
        }

        private void ShowChildProfile()
        {
            var page = Resources.Load<VisualTreeAsset>("LearningApp/ChildProfile").Instantiate();
            body.Add(page);
            var courses = catalog.Courses(false);
            var games = catalog.Levels(false);
            int lessons = courses.Count(c => Profile.completed.Contains(c.id));
            var nameLabel = page.Q<Label>("PlayerName");
            nameLabel.text = Profile.name;
            nameLabel.tooltip = Profile.name;
            BindChildPortrait(page.Q<Image>("ChildPortrait"), Profile.avatar);
            page.Q<Label>("CompletedLessons").text = $"{lessons} / {courses.Length} ders";
            page.Q("LessonFill").style.width = Length.Percent(courses.Length == 0 ? 0 : 100f * lessons / courses.Length);
            page.Q<Label>("StatStreak").text = Profile.DisplayStreak(DateTime.Today) + " gün";
            page.Q<Label>("StatXp").text = Profile.xp.ToString();
            page.Q<Label>("StatStars").text = Profile.results.Where(r => games.Any(g => g.SaveId == r.id)).Sum(r => r.stars).ToString();
            var earned = (from record in Profile.badges
                          join badge in catalog.badges on record.id equals badge.id
                          orderby record.earnedAt descending
                          select badge).Distinct().ToArray();
            page.Q<Label>("BadgeCount").text = $"{earned.Length} / {catalog.badges.Length}";
            var shelf = page.Q("BadgeShelf");
            shelf.style.display = earned.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            int slot = 0;
            foreach (var medal in shelf.Children())
            {
                if (slot >= earned.Length) { medal.style.display = DisplayStyle.None; continue; }
                var badge = earned[slot++];
                medal.Q<Image>().image = BadgeTexture(badge);
                medal.Q<Label>().text = badge.title;
                medal.tooltip = badge.description;
            }
            var goal = NextChildBadgeGoal();
            if (goal.badge == null) page.Q("ProfileBadgeGoal").style.display = DisplayStyle.None;
            else
            {
                page.Q<Image>("GoalBadgeArt").image = BadgeTexture(goal.badge);
                page.Q<Label>("GoalBadgeName").text = goal.badge.title;
                page.Q<Label>("GoalDescription").text = goal.badge.description;
                page.Q<Label>("GoalCount").text = $"{goal.current} / {goal.target}";
                page.Q("GoalFill").style.width = Length.Percent(100f * goal.current / goal.target);
            }
            void Link(string name, Action action) => page.Q<Button>(name).clicked += () => { PlayCue(clickTone); action(); };
            Link("EditProfile", EditChildIdentity);
            Link("Başarımlar", ShowAchievements);
            Link("ProfileBadgeGoal", ShowAchievements);
            Link("Deprem rehberi", ShowGuide);
            Link("Hazırlık planım", ShowPlan);
            Link("Ses ve profil ayarları", ShowSettings);
            AddProfileHistoryAndFamily(page.Q("ProfileDetails"));
        }

        private void AddProfileHistoryAndFamily(VisualElement parent)
        {
            var progress = Disclosure(parent, "Öğrenme geçmişi", "LearningHistory");
            ProfileMenuAction(progress, "Cihaz sıralaması", "Cihaz sıralaması", "cup", ShowLocalBoard);
            Button(progress, "Hatalarımdan öğren", ShowMistakes, "secondary");
            if (Profile.adult)
                Button(progress, "Oyunlar ve 3D maceralar", () => ShowTab("games"), "secondary");
            else
                Button(progress, "Ders listesi", () => { tab = "education"; OpenLessonList(); }, "secondary");
            var family = Disclosure(parent, "Aile ve arkadaşlar", "ProfileFamily");
            if (Profile.adult) ProfileMenuAction(family, "Çocukların öğrenme durumu", "Çocukların öğrenme durumu", "family", ShowLocalChildReport);
            Button(family, "Veli bağlantısı", GrownUp(() => { if (Profile.adult) ShowParentEntry(); else ShowChildConnection(); }), "secondary", "ProfileFamilyLink");
            Button(family, "Arkadaşlar ve çevrimiçi yarış", () => ShowTab("family"), "secondary");
            var partners = Box(family, "partner-panel"); Text(partners, "İŞ BİRLİĞİ", "partner-caption");
            var logos = Box(partners, "partner-row");
            foreach (string key in new[] { "afmer", "imo", "lootbag" })
                Button(logos, "", ShowAbout, "partner partner-" + key, "Partner_" + key).tooltip = key == "imo" ? "İnşaat Mühendisleri Odası" : key == "afmer" ? "AFMER" : "Lootbag Studios";
        }
        private void ShowFamily()
        {
            ResetPage("Birlikte öğreniyoruz", "Bu cihazdaki aile profilleri");
            AddFamilyConnectionEntry();
            backAction = () => ShowOnlineScreen("friends");
            Text(body, "Herkesin kendi yolculuğu.", "title");
            Text(body, "Bir profil seç. Dersler, yıldızlar ve hazırlık planı her kişi için ayrı saklanır.", "subtitle");
            foreach (var profile in store.Data.profiles.OrderByDescending(p => p.xp))
            {
                var selected = profile; var card = Box(body, "card family-card");
                card.EnableInClassList("active-family", profile == Profile);
                var row = Box(card, "row");
                Text(row, string.IsNullOrEmpty(profile.name) ? "?" : System.Globalization.StringInfo.GetNextTextElement(profile.name).ToUpperInvariant(), "family-avatar");
                var copy = Box(row, "grow");
                Text(copy, profile.name, "path-name");
                Text(copy, profile.xp + " XP  ·  " + profile.completed.Count + " ders  ·  " + profile.TotalStars + " yıldız", "small");
                if (profile == Profile) Text(row, "Sen", "count-chip");
                if (profile != Profile) Button(card, "Bu profille devam et", () => { store.Data.activeProfile = store.Data.profiles.IndexOf(selected); Save(); ShowTab("education"); }, "secondary compact");
            }
            var field = new TextField("Yeni profil adı") { maxLength = 24, name = "NewProfileName" }; body.Add(field);
            Button(body, "Aile profili ekle", () => {
                try { store.AddProfile(field.value); ShowTab("education"); }
                catch (ArgumentException e) { Notice("Bir isim yaz", e.Message); }
            }, "green", "AddProfile");
            Text(body, "Aile sıralaması bu cihazdaki gerçek ilerlemeyi gösterir.", "small");
        }
        // Settings are grouped cards of full-width rows, the way phone settings screens are laid out.
        private VisualElement SettingsGroup(VisualElement parent, string caption)
        {
            if (!string.IsNullOrEmpty(caption)) Text(parent, caption, "settings-caption");
            return Box(parent, "settings-group");
        }
        private VisualElement SettingsRow(VisualElement group, string icon, string title, string detail = null)
        {
            var row = Box(group, "settings-row");
            if (group.childCount == 1) row.AddToClassList("settings-first");
            Icon(Box(row, "settings-icon-well"), icon);
            var copy = Box(row, "settings-copy"); copy.pickingMode = PickingMode.Ignore;
            Text(copy, title, "settings-title").pickingMode = PickingMode.Ignore;
            var note = Text(copy, detail ?? "", "settings-detail"); note.pickingMode = PickingMode.Ignore;
            note.style.display = string.IsNullOrEmpty(detail) ? DisplayStyle.None : DisplayStyle.Flex;
            return row;
        }
        // The Toggle is an unseen layer over the whole row (the touch target, and the named value that saves and
        // checks read); the track and thumb beside the text are drawn here so they never depend on the theme's checkbox.
        private Toggle SettingsSwitch(VisualElement group, string icon, string title, string detail, bool current, Action<bool> change, string name)
        {
            var row = SettingsRow(group, icon, title, detail); row.AddToClassList("settings-switch-row");
            var track = Box(row, "switch-track"); track.pickingMode = PickingMode.Ignore;
            Box(track, "switch-thumb").pickingMode = PickingMode.Ignore;
            var toggle = new Toggle { value = current, name = name, tooltip = title };
            toggle.AddToClassList("settings-switch");
            row.Add(toggle);
            row.EnableInClassList("switch-on", current);
            toggle.RegisterValueChangedCallback(e => row.EnableInClassList("switch-on", e.newValue));
            if (change != null) toggle.RegisterValueChangedCallback(e => { PlayCue(clickTone); change(e.newValue); });
            return toggle;
        }
        private Button SettingsLink(VisualElement group, string icon, string title, string detail, Action action, string name)
        {
            var button = Button(group, "", action, "settings-row settings-link", name);
            if (group.childCount == 1) button.AddToClassList("settings-first");
            button.tooltip = title;
            Icon(Box(button, "settings-icon-well"), icon);
            var copy = Box(button, "settings-copy"); copy.pickingMode = PickingMode.Ignore;
            Text(copy, title, "settings-title").pickingMode = PickingMode.Ignore;
            if (!string.IsNullOrEmpty(detail)) Text(copy, detail, "settings-detail").pickingMode = PickingMode.Ignore;
            Icon(button, "arrow", "settings-chevron");
            return button;
        }
        private Slider SettingsSlider(VisualElement group, string icon, string title, float current, string name, Action<float> change)
        {
            var row = SettingsRow(group, icon, title); row.AddToClassList("settings-slider-row");
            var amount = Text(row, Mathf.RoundToInt(current * 100) + "%", "settings-value");
            var slider = new Slider(0, 1) { value = current, name = name, fill = true, tooltip = title };
            slider.AddToClassList("settings-slider"); group.Add(slider);
            slider.RegisterValueChangedCallback(e => { amount.text = Mathf.RoundToInt(e.newValue * 100) + "%"; change(e.newValue); });
            slider.RegisterCallback<PointerCaptureOutEvent>(_ => Save());
            return slider;
        }
        private void AddPreferences(VisualElement sheet)
        {
            var sound = SettingsGroup(sheet, "SES");
            SettingsSwitch(sound, "music", "Müzik", null, store.Data.music, value => { store.Data.music = value; ApplyAudio(); Save(); }, "MusicEnabled");
            SettingsSwitch(sound, "effects", "Ses efektleri", null, store.Data.effects, value => { store.Data.effects = value; Save(); }, "EffectsEnabled");
            SettingsSlider(sound, "volume", "Ses düzeyi", store.Data.volume, "MasterVolume", value => { store.Data.volume = value; ApplyAudio(); });
            AddReminderSettings(sheet);
        }
        private void ShowSettings() => RequireGrownUp(OpenSettings);
        private void OpenSettings()
        {
            ResetPage("Ayarlar", "Ses, hatırlatma ve profil tercihleri", false); backAction = ShowProfile;
            SetScreenLook("settings-screen");
            header.Q<Button>("PageBack").name = "Geri dön";
            var page = Box(body, "settings-page");
            AddPreferences(page);

            var identity = SettingsGroup(page, "PROFİL");
            var nameRow = Box(identity, "settings-field-row");
            var name = new TextField("Görünen ad") { value = Profile.name, maxLength = 24, name = "DisplayName" }; nameRow.Add(name);
            var saveName = Button(nameRow, "Kaydet", () => {
                if (string.IsNullOrWhiteSpace(name.value)) return;
                Profile.name = name.value.Trim(); Save(); Notice("Kaydedildi", "Profil adın güncellendi.");
            }, "settings-inline-action", "Adımı kaydet");
            saveName.tooltip = "Adımı kaydet";

            AddNarrationSettings(page);

            var app = SettingsGroup(page, "UYGULAMA");
            SettingsLink(app, "info", "Hakkında", "Sürüm " + Application.version, ShowAbout, "AboutApp");
            SettingsLink(app, "shield", "Gizlilik politikası", null, () => ShowLegal("gizlilik", "Gizlilik politikası", ShowSettings), "PrivacyPolicy");

            var data = SettingsGroup(page, "VERİ");
            SettingsLink(data, "reset", "İlerlemeyi sıfırla", Profile.name + " profilinin dersleri, oyunları ve rozetleri", ConfirmLearningReset, "ResetLearning")
                .AddToClassList("settings-danger");
            if (store.Data.profiles.Count > 1)
                SettingsLink(data, "trash", "Tüm profilleri sıfırla", "Bu cihazdaki bütün öğrenme verileri", () => Confirm("Tüm profillerin ilerlemesi silinsin mi?",
                    "Bu cihazdaki tüm profillerin dersleri, oyunları, rozetleri, planları ve cihaz içi hedefleri silinecek. Profil adları, bağlantılar ve ayarlar korunur.",
                    "Tüm öğrenme verilerini sıfırla", () => {
                        foreach (var profile in store.Data.profiles) { profile.ResetLearning(); familyService?.MarkDirty(profile.id); }
                        Save(); ShowTab("education");
                    }), "ResetDeviceLearning").AddToClassList("settings-danger");
            EnsureOnlineProfile();
            AddRaceAccountControls(page);

            var mark = Box(page, "settings-footer");
            AddInstitutionLogo(mark);
            Text(mark, "Deprem Kahramanları · Sürüm " + Application.version, "settings-version");
        }
        private void ConfirmLearningReset() => Confirm("Öğrenme verileri silinsin mi?",
            Profile.name + " için dersler, oyun sonuçları, rozetler, hazırlık planı ve cihaz içi hedefler silinecek.",
            "Bu profili sıfırla", () => { Profile.ResetLearning(); Save(); ShowTab("education"); });
        private void AddReminderSettings(VisualElement sheet)
        {
            var group = SettingsGroup(sheet, "HATIRLATMA");
            var toggle = SettingsSwitch(group, "bell", "Günlük hatırlatma", "Kapalı", store.Data.remindersEnabled, null, "DailyReminder");
            var status = toggle.parent.Q<Label>(className: "settings-detail"); status.name = "ReminderStatus";
            var hourRow = SettingsRow(group, "clock", "Hatırlatma saati"); hourRow.AddToClassList("settings-hour-row");
            var chosen = Text(hourRow, "", "settings-value");
            var hour = new LearningHourPicker(7, 22, store.Data.reminderHour) { name = "ReminderHour" };
            group.Add(hour);
            void Show()
            {
                hour.SetEnabled(toggle.value); hourRow.SetEnabled(toggle.value);
                hour.style.display = toggle.value ? DisplayStyle.Flex : DisplayStyle.None;
                chosen.text = hour.value;
                status.text = toggle.value ? "Her gün yerel saatle " + hour.value : "Kapalı";
            }
            void Refresh() { Show(); ApplyLearningReminder(); Save(); }
            Show();
            toggle.RegisterValueChangedCallback(e => { PlayCue(clickTone); store.Data.remindersEnabled = e.newValue; Refresh(); });
            hour.changed += index => { PlayCue(clickTone); store.Data.reminderHour = index + 7; Refresh(); };
        }
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        private const int ReminderId = 4201;
        private NotificationsPermissionRequest permissionRequest;
#endif
        private void ApplyLearningReminder()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            var args = NotificationCenterArgs.Default;
            args.AndroidChannelId = "learning-daily";
            args.AndroidChannelName = "Günlük öğrenme";
            args.AndroidChannelDescription = "Seçtiğin saatte öğrenme hatırlatması";
            NotificationCenter.Initialize(args);
            if (!store.Data.remindersEnabled)
            {
                NotificationCenter.CancelScheduledNotification(ReminderId);
                NotificationCenter.CancelDeliveredNotification(ReminderId);
                return;
            }
            permissionRequest ??= NotificationCenter.RequestPermission();
#endif
        }
        private void CheckReminderPermission()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (permissionRequest == null || permissionRequest.Status == NotificationsPermissionStatus.RequestPending) return;
            bool granted = permissionRequest.Status == NotificationsPermissionStatus.Granted;
            permissionRequest = null;
            if (!store.Data.remindersEnabled) return;
            if (granted)
            {
                var notice = new Notification { Identifier = ReminderId, Title = "Deprem Kahramanları", Text = "Bugünün görevini yap, serini koru!" };
                var schedule = new NotificationDateTimeSchedule(DateTime.Today.AddHours(store.Data.reminderHour), NotificationRepeatInterval.Daily);
                NotificationCenter.CancelScheduledNotification(ReminderId);
                NotificationCenter.ScheduleNotification(notice, schedule);
            }
            else
            {
                NotificationCenter.CancelScheduledNotification(ReminderId);
                store.Data.remindersEnabled = false; store.Save();
                var reminder = root.Q<Toggle>("DailyReminder");
                if (reminder != null) { reminder.SetValueWithoutNotify(false); reminder.parent.RemoveFromClassList("switch-on"); }
                var picker = root.Q("ReminderHour");
                if (picker != null) { picker.SetEnabled(false); picker.style.display = DisplayStyle.None; }
                var label = root.Q<Label>("ReminderStatus");
                if (label != null) label.text = "Bildirim izni kapalı. Telefon ayarlarından açabilirsin.";
            }
#endif
        }
        private void ShowAbout()
        {
            var panel = Modal("Deprem Kahramanları", "Dersler ve oyunlarla deprem hazırlığı · Sürüm " + Application.version);
            panel.AddToClassList("about-sheet");
            var links = new ScrollView(ScrollViewMode.Vertical) { name = "AboutLinks" };
            panel.Add(links);
            AddInstitutionLogo(links);
            Text(links, "Rozet çizimleri · Twemoji, Twitter ve katkıda bulunanlar · CC BY 4.0", "small");
            Button(links, "Gizlilik politikası", () => ShowLegal("gizlilik", "Gizlilik politikası", ShowSettings), "secondary");
            Button(links, "Kullanım koşulları ve EULA", () => ShowLegal("eula", "Kullanım koşulları", ShowSettings), "secondary");
            Button(links, "Hesap ve veri silme", () => ShowLegal("hesap-silme", "Hesap ve veri silme", ShowSettings), "secondary");
            Button(links, "Destek", () => ShowLegal("destek", "Destek", ShowSettings), "secondary");
            Button(links, "İçerik ve lisans bildirimleri", () => ShowLegal("atiflar", "İçerik ve lisanslar", ShowSettings), "secondary");
            if (familyService?.ParentVerified == true)
            {
                // Leaving the app for a web page always passes the grown-up question first.
                Button(links, "Rozet kaynağı ve lisansı", GrownUp(() => Application.OpenURL("https://github.com/twitter/twemoji#license")), "secondary");
                Button(links, "AFMER", GrownUp(() => Application.OpenURL("https://www.afmer.com.tr/")), "secondary");
                Button(links, "İnşaat Mühendisleri Odası", GrownUp(() => Application.OpenURL("https://www.ktimo.com.tr/")), "secondary");
                Button(links, "Lootbag Studios", GrownUp(() => Application.OpenURL("https://www.lootbagstudios.com.tr/")), "secondary");
            }
            Button(panel, "Kapat", CloseModal, "green");
        }
        private void ShowLegal(string file, string title, Action back)
        {
            CloseModal(); ResetPage(title, "Deprem Kahramanları · LootBAG Studios");
            backAction = back;
            var document = Resources.Load<TextAsset>("LearningApp/Legal/" + file);
            if (document != null)
                foreach (var paragraph in document.text.Replace("\r", "").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
                    Text(body, paragraph, "paragraph");
            else Text(body, "Bu belgeye erişmek için contact@lootbagstudios.net adresine yazabilirsiniz.", "paragraph");
            if (familyService?.ParentVerified == true && familyService.ServiceUrl.StartsWith("https://", StringComparison.Ordinal))
                Button(body, "Web sayfasını aç", GrownUp(() => Application.OpenURL(familyService.ServiceUrl + "/belgeler/" + file + (file == "atiflar" ? ".txt" : ".html"))), "secondary");
            Button(body, "Geri dön", back, "secondary");
        }
        private void ShowLocalBoard()
        {
            ResetPage("Cihaz sıralaması", Profile.adult ? "Yetişkin oyunları" : "Çocuk oyunları"); backAction = ShowProfile;
            var prefix = Profile.adult ? "adult:" : "child:";
            var rows = store.Data.profiles.Select(p => {
                var games = p.results.Where(r => r.id.StartsWith(prefix, StringComparison.Ordinal)).ToList();
                return new { p.id, p.name, score = games.Sum(r => r.score), stars = games.Sum(r => r.stars), count = games.Count };
            }).OrderByDescending(s => s.score).ThenByDescending(s => s.stars).ThenByDescending(s => s.count)
                .ThenBy(s => s.name, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), false)).ToList();
            int ownIndex = rows.FindIndex(row => row.id == Profile.id);
            // A podium list: medal colours for the top three, the player's own row lit, stars as pictures.
            var summary = Box(body, "board-summary");
            Icon(Box(summary, "board-cup"), "cup-fill");
            var place = Box(summary, "grow");
            Text(place, (ownIndex + 1) + ". sıradasın", "board-place");
            Text(place, rows[ownIndex].score + " puan · " + rows.Count + " oyuncu", "board-place-detail");
            int rank = 0;
            foreach (var row in rows)
            {
                var card = Box(body, "board-row"); rank++;
                card.EnableInClassList("board-self", row.id == Profile.id);
                Text(card, rank.ToString(), "board-rank" + (rank <= 3 ? " board-rank-" + rank : ""));
                FriendAvatar(card, row.id, row.name);
                var copy = Box(card, "grow board-copy");
                Text(copy, row.name, "board-name");
                if (rows[0].score > 0) Progress(copy, (float)row.score / rows[0].score);
                var stars = Box(card, "board-stars"); Icon(stars, "star-fill", "board-star"); Text(stars, row.stars.ToString(), "board-star-count");
                Text(card, row.score.ToString(), "board-score");
            }
        }
        private void ShowLocalChildReport()
        {
            ResetPage("Çocukların öğrenme durumu", "Bu cihazdaki çocuk modu kayıtları"); backAction = ShowProfile;
            var questions = catalog.Questions(false);
            foreach (var p in store.Data.profiles)
            {
                var games = p.results.Where(r => r.id.StartsWith("child:", StringComparison.Ordinal)).ToList();
                var mistakes = p.mistakes.Where(m => m.mode == "child").OrderByDescending(m => m.count).ThenByDescending(m => m.lastAt).ToList();
                var card = Box(body, "card"); Text(card, p.name, "section-title");
                Text(card, p.completed.Count(id => id.StartsWith("child-", StringComparison.Ordinal)) + " ders · " +
                    games.Count + " oyun · " + games.Sum(r => r.stars) + " yıldız · " + games.Sum(r => r.score) +
                    " puan · " + mistakes.Sum(m => m.count) + " yanlış deneme", "small");
                foreach (var mistake in mistakes.Take(5))
                {
                    var source = LearningCatalog.FindSavedQuestion(questions, mistake);
                    if (!string.IsNullOrEmpty(source?.situation)) Text(card, source.situation, "small");
                    Text(card, mistake.question, "path-name");
                    Text(card, mistake.count + " kez · " + mistake.answer + " → " + mistake.correct, "small");
                }
                if (mistakes.Count > 5) Text(card, (mistakes.Count - 5) + " soruda daha yanlış deneme var.", "small");
            }
            Button(body, "Profile dön", ShowProfile, "secondary");
        }
        private void ShowPlan()
        {
            ResetPage("Hazırlık planım", "Ailenin ihtiyaçlarına göre düzenle."); backAction = ShowProfile;
            Text(body, "Planın burada, elinin altında.", "title");
            var completion = Text(body, "", "small");
            void UpdateCompletion() => completion.text = catalog.planFields.Count(f => !string.IsNullOrWhiteSpace(Profile.Plan(f.key).value)) + " / " + catalog.planFields.Length +
                " alan dolu   ·   " + catalog.checklist.Count(f => Profile.Plan(f.key + ":check").done) + " / " + catalog.checklist.Length + " hazırlık tamam";
            UpdateCompletion();
            foreach (var field in catalog.planFields)
            {
                var value = Profile.Plan(field.key); Text(body, field.label, "path-name plan-label");
                Text(body, field.placeholder, "small plan-hint");
                var input = new TextField { value = value.value, maxLength = 600, multiline = true, name = "Plan_" + field.key }; body.Add(input);
                input.AddToClassList("plan-field");
                input.RegisterValueChangedCallback(e => { value.value = e.newValue; UpdateCompletion(); });
                input.RegisterCallback<FocusOutEvent>(_ => Save());
            }
            Text(body, "Hazırlık kontrol listesi", "title");
            foreach (var item in catalog.checklist)
            {
                var value = Profile.Plan(item.key + ":check");
                var toggle = new Toggle(item.label) { value = value.done, name = "Check_" + item.key }; body.Add(toggle);
                toggle.AddToClassList("check-row");
                toggle.RegisterValueChangedCallback(e => { value.done = e.newValue; UpdateCompletion(); Save(); });
            }
            Button(body, "Planımı kaydet", () => { if (Save()) Notice("Planın kaydedildi", "Bilgilerin bu cihazda, seçili profilinde saklanıyor."); }, "green");
            Button(body, "Profile dön", () => { Save(); ShowProfile(); }, "secondary");
        }
        private void ShowGuide() => ShowGuideCard(0);
        private void ShowGuideCard(int index)
        {
            ResetPage("Deprem rehberi", "Önce, sırasında ve sonrasında."); backAction = () => ShowTab(tab);
            header.Q<Button>("PageBack").name = "Geri dön";
            SetScreenLook("guide-screen");
            var guides = catalog.guides.Where(g => g.adult == Profile.adult).ToArray();
            var guide = guides[index];
            var frame = Resources.Load<VisualTreeAsset>("LearningApp/GuideFrame").Instantiate(); body.Add(frame);
            frame.Q<Label>("Tag").text = guide.tag;
            if (!string.IsNullOrEmpty(guide.iconKey)) Art(frame.Q("Art"), guide.iconKey, "guide-item");
            frame.Q<Label>("GuideTitle").text = guide.title;
            var summary = frame.Q<Label>("Summary"); summary.text = guide.summary;
            if (string.IsNullOrEmpty(guide.summary)) summary.style.display = DisplayStyle.None;
            foreach (string point in guide.points)
            {
                var row = Box(frame.Q("Points"), "row guide-point");
                Text(row, "✓", "guide-check"); Text(row, point, "guide-point-text grow");
            }
            frame.Q<Label>("Index").text = (index + 1) + " / " + guides.Length;
            if (!Profile.adult) for (int i = 0; i < guides.Length; i++) Box(frame.Q("Dots"), i == index ? "reader-dot filled" : "reader-dot");
            // Page turns are big arrows either side of the page dots, so the card works without reading.
            var pages = frame.Q("Pages");
            var previous = Button(pages, "", () => ShowGuideCard(index - 1), "guide-turn", "GuidePrevious");
            previous.tooltip = "Önceki sayfa"; Icon(previous, "back"); previous.SendToBack(); previous.SetEnabled(index > 0);
            var next = Button(pages, "", () => ShowGuideCard(index + 1), "guide-turn guide-next", "GuideNext");
            next.tooltip = "Sonraki sayfa"; Icon(next, "arrow"); next.SetEnabled(index + 1 < guides.Length);
            Narrate(new[] { guide.title, guide.summary }.Concat(guide.points), false);
            NarrationControls(frame.Q("Voice"), "ReadGuide_" + guide.title);
            narrationReplay.AddToClassList("guide-listen"); Icon(narrationReplay, "volume", "voice-icon");
            narrationStop.AddToClassList("guide-stop"); Icon(narrationStop, "stop-fill", "voice-icon");
        }
        private void AddDailyReviewEntry(VisualElement parent, Action returnTo, bool showEmpty = true)
        {
            if (Profile.adult) return;
            var entry = Resources.Load<VisualTreeAsset>("LearningApp/DailyReviewEntry").Instantiate();
            entry.AddToClassList("daily-review-slot"); parent.Add(entry);
            var button = entry.Q<Button>("StartDailyReview");
            var status = entry.Q<Label>("DailyReviewTopics");
            var action = entry.Q<Label>("DailyReviewAction");
            var bank = catalog.ChildDailyQuestions;
            DateTime displayed = DateTime.MinValue;
            IVisualElementScheduledItem midnight = null;
            void Refresh()
            {
                var now = DateTime.Now;
                if (displayed == now.Date) return;
                displayed = now.Date;
                var daily = Profile.dailyReview;
                if (daily.Prepare(Profile, bank, now)) Save();
                bool available = daily.cards.Count > 0;
                entry.style.display = available || showEmpty ? DisplayStyle.Flex : DisplayStyle.None;
                button.SetEnabled(available);
                button.tooltip = daily.completed ? "Bugünkü tekrarının özetini aç" : "Bugünün kişisel tekrar dersini aç";
                action.text = !available ? "" : daily.completed ? "Özeti gör  ›" : daily.Answered > 0 ? "Devam et  ›" : "Başla  ›";
                if (!available)
                {
                    int days = daily.DaysUntilNext(now);
                    status.text = days == 0 ? "Derslerde ve quizde zorlandığın konuları burada çalışabilirsin." :
                        days == 1 ? "Sıradaki tekrarın yarın." : $"Sıradaki tekrarın {days} gün sonra.";
                }
                else if (daily.completed) status.text = $"Bugün {daily.cards.Count} soruyu tamamladın.";
                else
                {
                    var topics = daily.cards.Select(c => Array.Find(bank, q => q.id == c.questionId).skill).Distinct();
                    status.text = $"{daily.cards.Count - daily.Answered} soru · " + string.Join(" · ", topics);
                }
                midnight?.Pause();
                var tomorrow = new DateTimeOffset(now.Date.AddDays(1));
                midnight = entry.schedule.Execute(Refresh).StartingIn(Math.Max(1L, (long)(tomorrow - DateTimeOffset.Now).TotalMilliseconds + 100));
            }
            refreshDailyEntry = Refresh;
            button.clicked += () => { PlayCue(clickTone); StartDailyReview(returnTo); };
            Refresh();
        }

        private void StartDailyReview(Action returnTo)
        {
            var bank = catalog.ChildDailyQuestions;
            var daily = Profile.dailyReview;
            bool changed = daily.Prepare(Profile, bank, DateTime.Today);
            bool canStart = !Profile.adult && !daily.completed && daily.cards.Count > 0;
            if (canStart && daily.preview) { daily.preview = false; changed = true; }
            if (changed) Save();
            if (!Profile.adult && daily.completed && daily.IsDay(DateTime.Today)) { ShowDailySummary(daily, returnTo); return; }
            if (!canStart) { returnTo(); return; }
            ResetPage("Günlük kişisel tekrar", "", false);
            dailyLesson = daily; exerciseIndex = daily.Answered; lessonMistakes = 0;
            course = new LearningCourse { id = "daily-review", title = "Günlük kişisel tekrar",
                icon = "item-emergency-bag", exercises = daily.Exercises(bank) };
            backAction = returnTo; header.Q<Button>("ModeSwitch").SetEnabled(false);
            RenderExercise();
        }

        private void ShowDailySummary(LearningDailyReview daily, Action returnTo)
        {
            ResetPage("Günlük kişisel tekrar", "", false);
            SetScreenLook("unit-complete");
            backAction = returnTo;
            var sheet = Resources.Load<VisualTreeAsset>("LearningApp/DailySummary").Instantiate();
            lessonViewport.Add(sheet);
            BindChildPortrait(sheet.Q<Image>("ChildPortrait"), Profile.avatar);
            sheet.Q<Label>("SummaryScore").text = $"{daily.Answered} soruda {daily.Correct} doğru";
            var rows = Resources.Load<VisualTreeAsset>("LearningApp/DailySummaryTopic");
            var results = daily.TopicResults(catalog.ChildDailyQuestions);
            var reading = new List<string> { "Bu bölümü tamamladın." };
            void ShowGroup(string name, bool recalled)
            {
                var group = sheet.Q(name);
                var topics = results.Where(result => result.recalled == recalled).ToArray();
                if (topics.Length == 0) { group.style.display = DisplayStyle.None; return; }
                reading.Add(group.Q<Label>("Heading").text);
                var container = group.Q("Topics");
                foreach (var topic in topics)
                {
                    string line = Array.Find(catalog.dailySummaryLines, item => item.skill == topic.skill).text;
                    var row = rows.Instantiate();
                    row.Q<Label>("Skill").text = topic.skill;
                    var reminder = row.Q<Label>("Reminder"); reminder.text = line;
                    if (line == topic.skill) reminder.style.display = DisplayStyle.None;
                    container.Add(row);
                    reading.Add(line);
                }
            }
            ShowGroup("Recalled", true);
            ShowGroup("Tomorrow", false);
            sheet.Q<Button>("FinishReview").clicked += () => { PlayCue(clickTone); returnTo(); };
            NarrationControls(sheet.Q("Listen"));
            Narrate(reading);
        }

        private void AddReviewEntry(VisualElement parent, Action returnTo, bool manual = false)
        {
            var round = Profile.ReviewQuestions(catalog, manual);
            if (round.Length == 0) return;
            var entry = Resources.Load<VisualTreeAsset>("LearningApp/ReviewEntry").Instantiate();
            parent.Add(entry);
            entry.Q<Label>("ReviewTopics").text = $"{round.Length} soru · " + string.Join(" · ", round.Select(r => r.exercise.skill));
            entry.Q<Button>("StartPersonalReview").clicked += () => {
                PlayCue(clickTone); StartPersonalReview(round, returnTo);
            };
        }
        private void ContinueToCourse(LearningCourse next)
        {
            StartCourse(next.id);
            if (!Profile.CanOfferReview) return;
            var round = Profile.ReviewQuestions(catalog);
            if (round.Length == 0) return;
            Profile.MarkReviewOffered(); Save();
            var sheet = Modal("Kısa bir tekrar yapalım mı?", $"Önceki yanlışlarından {round.Length} soru hazır. Sonra {next.title} dersine devam edeceksin.");
            Button(sheet, "Tekrarı başlat", () => StartPersonalReview(round, () => StartCourse(next.id, true)), "green", "AcceptReview");
            Button(sheet, "Derse devam et", CloseStudyNotice, "secondary", "SkipReview");
        }
        private void CloseStudyNotice()
        {
            CloseModal();
            if (course != null) Narrate(ExerciseVoice(course.exercises[exerciseIndex]));
        }
        private void StartPersonalReview((LearningMistake mistake, LearningExercise exercise)[] round, Action returnTo)
        {
            ResetPage("Sana özel tekrar", "", false);
            reviewRound = round; reviewCorrect = 0; exerciseIndex = 0; lessonMistakes = 0;
            course = new LearningCourse {
                adult = Profile.adult, title = "Hatalarımdan öğren", icon = "item-emergency-bag",
                exercises = round.Select(r => r.exercise.ForReview(r.mistake.reviewWins > 0 && r.mistake.questionId == r.exercise.id)).ToArray()
            };
            backAction = returnTo;
            header.Q<Button>("ModeSwitch").SetEnabled(false);
            RenderExercise();
        }
        private void ShowMistakes()
        {
            ResetPage("Hatalarımdan öğren", "Öğrenme geçmişi"); backAction = ShowProfile;
            AddReviewEntry(body, ShowMistakes, manual: true);
            var history = Profile.mistakes.Where(m => m.mode == (Profile.adult ? "adult" : "child"))
                .OrderByDescending(m => m.lastAt).ToArray();
            var bank = catalog.Questions(Profile.adult);
            if (history.Length == 0)
            {
                var empty = Box(body, "empty-state"); empty.name = "NoMistakes";
                Icon(Box(empty, "empty-badge"), "check");
                Text(empty, Profile.adult ? "Henüz yanlış yanıt yok" : "Hiç yanlışın yok!", "empty-title");
                Text(empty, Profile.adult ? "Derslerde yanlış verilen yanıtlar burada tekrar için toplanır." : "Yanlış yaparsan burada birlikte tekrar ederiz.", "empty-text");
            }
            void AddCard(VisualElement parent, LearningMistake mistake)
            {
                var card = Box(parent, "card");
                var source = string.IsNullOrEmpty(mistake.mode) ? null : LearningCatalog.FindSavedQuestion(bank, mistake);
                if (!string.IsNullOrEmpty(source?.situation)) Text(card, source.situation, "small");
                Text(card, mistake.question, "path-name");
                Text(card, "Seçtiğin: " + mistake.answer, "small"); Text(card, "Doğru yanıt: " + mistake.correct, "paragraph");
                if (mistake.reviewWins > 0)
                    Text(card, mistake.reviewWins >= 2 ? "Pekişti" : "İlk tekrar tamamlandı", "small");
            }
            foreach (var mistake in history) AddCard(body, mistake);
            var legacy = Profile.mistakes.Where(m => string.IsNullOrEmpty(m.mode)).OrderByDescending(m => m.lastAt).ToArray();
            if (legacy.Length > 0)
            {
                var archive = Disclosure(body, "Modu kaydedilmemiş eski yanıtlar", "LegacyMistakes");
                foreach (var mistake in legacy) AddCard(archive, mistake);
            }
            Button(body, "Eğitim yoluna dön", () => ShowTab("education"), "green");
        }
        private void ShowAchievements()
        {
            var fresh = Profile.badges.Where(e => !e.seen).Select(e => e.id).ToHashSet();
            var ordered = catalog.badges.OrderByDescending(b => fresh.Contains(b.id)).ThenByDescending(b => Profile.badges.Exists(e => e.id == b.id)).ToArray();
            int earned = ordered.Count(b => Profile.badges.Exists(e => e.id == b.id));
            // One scrolling wall of medals: colour means won, a grey medal with a lock means not yet; a tap explains it.
            ResetPage("Rozet albümü", earned + " / " + ordered.Length + " rozet"); backAction = ShowProfile; SetScreenLook("album-screen");
            header.Q<Button>("PageBack").name = "Geri dön";
            var album = Box(body, "badge-album"); album.name = "BadgeAlbum";
            var hero = Box(album, "album-hero");
            Icon(Box(hero, "album-cup"), "medal");
            var meter = Box(hero, "album-meter");
            var count = Box(meter, "album-count");
            Text(count, earned.ToString(), "album-counter"); Text(count, " / " + ordered.Length, "album-total");
            Progress(meter, (float)earned / ordered.Length);
            var goals = PendingBadgeProgress().ToDictionary(g => g.badge.id);
            var grid = Box(album, "album-grid");
            foreach (var badge in ordered)
            {
                var record = Profile.badges.Find(e => e.id == badge.id);
                goals.TryGetValue(badge.id, out var goal);
                var tile = Button(grid, "", () => ShowBadgeDetail(badge, record, goal), "album-tile", "Badge_" + badge.id);
                tile.tooltip = badge.title;
                tile.EnableInClassList("badge-locked", record == null);
                tile.EnableInClassList("badge-fresh", fresh.Contains(badge.id));
                var medal = Box(tile, "album-medal"); BadgeArt(medal, badge);
                if (record == null) Icon(Box(medal, "album-lock"), "lock");
                else Icon(Box(tile, "album-tick"), "check");
                if (fresh.Contains(badge.id)) Text(tile, "Yeni", "album-new");
                Text(tile, badge.title, "album-name");
                if (record == null && goal.badge != null && goal.target > 1 && goal.current > 0)
                    Box(Box(tile, "album-progress"), "album-progress-fill").style.width = Length.Percent(100f * goal.current / goal.target);
            }
            if (Profile.badges.Any(e => !e.seen))
            { Profile.badges.ForEach(e => e.seen = true); nav.Q("UnseenBadgeDot")?.RemoveFromHierarchy(); Save(); }
        }
        private void ShowBadgeDetail(LearningBadge badge, EarnedBadge record, (LearningBadge badge, int current, int target, string unit) goal)
        {
            var panel = Modal(badge.title, badge.description);
            panel.AddToClassList("badge-sheet"); panel.name = "BadgeSheet";
            var medal = new VisualElement(); medal.AddToClassList("badge-sheet-medal");
            medal.EnableInClassList("badge-locked", record == null);
            panel.Insert(0, medal); BadgeArt(medal, badge);
            if (record == null) Icon(Box(medal, "album-lock"), "lock");
            var status = Box(panel, "badge-sheet-status");
            if (record != null)
            {
                status.AddToClassList("won");
                Icon(Box(status, "badge-sheet-tick"), "check");
                Text(status, record.earnedAt > 0 ? "Kazandın · " + DateTimeOffset.FromUnixTimeSeconds(record.earnedAt).ToLocalTime().ToString("dd.MM.yyyy") : "Kazandın", "badge-sheet-note");
            }
            else if (goal.badge != null)
            {
                Box(Box(status, "album-progress"), "album-progress-fill").style.width = Length.Percent(100f * goal.current / goal.target);
                Text(status, goal.current + " / " + goal.target + " " + goal.unit, "badge-sheet-note");
            }
            Button(panel, "Tamam", CloseModal, "", "CloseBadge");
            // Badge names and goals are read aloud once their recorded clips are installed.
            if (HasVoice(badge.title) && HasVoice(badge.description)) Narrate(new[] { badge.title, badge.description });
        }
        private LearningBadge[] SyncBadges(bool existingSave = false)
        {
            var earned = PendingBadgeProgress().Where(goal => goal.current == goal.target).Select(goal => goal.badge).ToArray();
            long stamp = existingSave ? 0 : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var b in earned) Profile.badges.Add(new EarnedBadge { id = b.id, earnedAt = stamp, seen = existingSave });
            if (!existingSave)
            {
                if (earned.Length > 0) QueueBadgeNotices(earned);
                RefreshProgressIndicators();
                if (screenLook == "journey-screen") RefreshMapBadgeGoal();
            }
            return earned;
        }
        private IEnumerable<(LearningBadge badge, int current, int target, string unit)> PendingBadgeProgress(bool forMap = false)
        {
            var best = Profile.results.GroupBy(r => r.id.Split(':').Last()).ToDictionary(g => g.Key, g => g.Max(r => r.stars));
            int perfect = best.Values.Count(value => value == 3), stars = best.Values.Sum(), score = Profile.results.Sum(r => r.score);
            var childCourses = catalog.Courses(false);
            int lessons = childCourses.Count(c => Profile.completed.Contains(c.id));
            int childGames = Profile.results.Count(r => r.id.StartsWith("child:", StringComparison.Ordinal));
            int streak = forMap ? Profile.DisplayStreak(DateTime.Today) : Profile.longestStreak;
            HashSet<string> available = null;
            if (forMap)
            {
                var levels = catalog.Levels(false);
                available = levels.Take(Profile.UnlockedGames(levels)).Select(level => level.id).ToHashSet();
            }
            (int, int, string) Game(string id) =>
                (best.ContainsKey(id) ? 1 : 0, available == null || available.Contains(id) ? 1 : 0, "oyun");

            foreach (var badge in catalog.badges)
            {
                if (Profile.badges.Exists(record => record.id == badge.id)) continue;
                var (current, target, unit) = badge.id switch
                {
                    "first-step" => (best.Count, 1, "oyun"),
                    "bag-ready" => Game("bag-packing"), "quiz-whiz" => Game("safe-choice"),
                    "mech-sort" => Game("category-sorting"), "mech-match" => Game("match-pairs"),
                    "mech-danger" => Game("danger-hunt"), "mech-catch" => Game("catch-bag"),
                    "mech-sequence" => Game("safe-order"), "mech-memory" => Game("memory-bag"),
                    "first-perfect" => (perfect, 1, "üç yıldızlı oyun"), "perfect-3" => (perfect, 3, "üç yıldızlı oyun"),
                    "perfect-5" => (perfect, 5, "üç yıldızlı oyun"), "three-star-master" => (perfect, 8, "üç yıldızlı oyun"),
                    "star-collector" => (stars, 10, "yıldız"), "star-20" => (stars, 20, "yıldız"),
                    "all-levels" or "all-mechanics" => (best.Count, 8, "oyun"),
                    "score-2000" => (score, 2000, "puan"), "score-5000" => (score, 5000, "puan"),
                    "streak-3" => (streak, 3, "gün"), "streak-7" => (streak, 7, "gün"),
                    "graduate" => (childGames, 8, "oyun"),
                    "edu-first" => (lessons, 1, "ders"), "edu-5" => (lessons, 5, "ders"),
                    "edu-10" => (lessons, 10, "ders"), "edu-all" => (lessons, childCourses.Length, "ders"),
                    _ => (0, 0, "")
                };
                if (target > 0) yield return (badge, Mathf.Clamp(current, 0, target), target, unit);
            }
        }
        private void OpenModalLayer()
        {
            modalLayer.RemoveFromClassList("toolbar-menu-open");
            modalLayer.Clear(); modalLayer.style.display = DisplayStyle.Flex;
            root.Q("App").SetEnabled(false);
        }
        private VisualElement Modal(string title, string detail)
        {
            StopNarration();
            OpenModalLayer();
            var panel = Box(modalLayer, "modal"); Text(panel, title, "title"); Text(panel, detail, "paragraph");
            Reveal(panel, "sheet-enter");
            return panel;
        }
        private void CloseModal()
        {
            bool returnToMenuButton = modalLayer.ClassListContains("toolbar-menu-open");
            modalLayer.style.display = DisplayStyle.None;
            modalLayer.Clear();
            modalLayer.RemoveFromClassList("toolbar-menu-open");
            safeArea.RemoveFromClassList("intro-open");
            root.Q("App").SetEnabled(true);
            if (returnToMenuButton) header.Q<Button>("OpenHeaderMenu")?.Focus();
        }
        private void Notice(string title, string message) { var panel = Modal(title, message); Button(panel, "Tamam", CloseModal); }
        private void Confirm(string title, string message, string confirm, Action action)
        {
            var panel = Modal(title, message); Button(panel, confirm, () => { CloseModal(); action(); }); Button(panel, "Vazgeç", CloseModal, "secondary");
        }
        private void Back()
        {
            if (LearningGameBridge.Instance != null && LearningGameBridge.Instance.AdventureEntryOpen)
                LearningGameBridge.Instance.CloseAdventureEntry();
            else if (modalLayer.style.display == DisplayStyle.Flex) CloseModal();
            else backAction?.Invoke();
        }
    }
}
