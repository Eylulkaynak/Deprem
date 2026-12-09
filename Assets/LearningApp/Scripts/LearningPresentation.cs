using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Deprem.Learning
{
    // Presentation only: catalog IDs, saves and the scene bridge remain the source of truth.
    public sealed partial class LearningAppController
    {
        private int pageRevision;
        private string screenLook;
        private VisualElement badgeNotice;
        private LearningProfile noticeOwner;
        private readonly Queue<LearningBadge> pendingNotices = new Queue<LearningBadge>();
        private IVisualElementScheduledItem noticeTimer;

        private static void BindChildPortrait(Image portrait, string avatar)
        {
            bool ada = avatar == "ada";
            bool efe = avatar == "efe";
            portrait.EnableInClassList("identity-ada", ada);
            portrait.EnableInClassList("identity-efe", efe);
            portrait.scaleMode = ScaleMode.ScaleToFit;
            portrait.image = ada || efe ? null : Resources.Load<Texture2D>("LearningApp/Profile/ChildPortrait");
        }

        private void EditChildIdentity()
        {
            var profile = Profile;
            var panel = Modal("", "");
            panel.Clear();
            panel.AddToClassList("identity-panel");
            panel.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/ChildIdentity"));
            Resources.Load<VisualTreeAsset>("LearningApp/ChildIdentityEditor").CloneTree(panel);
            var nameField = panel.Q<TextField>("ChildNameInput");
            var save = panel.Q<Button>("SaveIdentity");
            nameField.SetValueWithoutNotify(profile.name);
            save.SetEnabled(!string.IsNullOrWhiteSpace(nameField.value));
            nameField.RegisterValueChangedCallback(change => save.SetEnabled(!string.IsNullOrWhiteSpace(change.newValue)));

            var choices = new[] {
                (button: panel.Q<Button>("ChooseDuo"), avatar: "duo"),
                (button: panel.Q<Button>("ChooseAda"), avatar: "ada"),
                (button: panel.Q<Button>("ChooseEfe"), avatar: "efe")
            };
            string draft = profile.avatar == "ada" || profile.avatar == "efe" ? profile.avatar : "duo";
            void Select(string avatar)
            {
                draft = avatar;
                foreach (var choice in choices)
                    choice.button.EnableInClassList("identity-selected", choice.avatar == avatar);
            }
            foreach (var choice in choices)
                choice.button.clicked += () => Select(choice.avatar);
            Select(draft);
            panel.Q<Button>("CancelIdentity").clicked += CloseModal;
            save.clicked += () =>
            {
                if (string.IsNullOrWhiteSpace(nameField.value)) return;
                var previousName = profile.name;
                var previousAvatar = profile.avatar;
                profile.name = nameField.value.Trim();
                profile.avatar = draft;
                if (!Save())
                {
                    profile.name = previousName;
                    profile.avatar = previousAvatar;
                    return;
                }
                CloseModal();
                ShowProfile();
            };
        }

        private void SetScreenLook(string style)
        {
            if (screenLook != null) safeArea.RemoveFromClassList(screenLook);
            screenLook = style;
            safeArea.AddToClassList(style);
        }

        // One vector icon set (LearningIconPaths, built with the HD PNG icons) keeps symbols crisp at every DPI.
        private VisualElement LineIcon(VisualElement parent, string symbol, string classes = "")
        {
            var icon = Box(parent, "line-icon " + classes);
            icon.pickingMode = PickingMode.Ignore;
            if (!LearningIconPaths.All.TryGetValue(symbol, out var parts)) parts = LearningIconPaths.All["arrow"];
            icon.generateVisualContent += context => {
                var painter = context.painter2D;
                float unit = Mathf.Min(icon.contentRect.width, icon.contentRect.height) / 24f;
                if (unit <= 0) return;
                var origin = icon.contentRect.center - new Vector2(12, 12) * unit;
                painter.strokeColor = painter.fillColor = icon.resolvedStyle.color;
                painter.lineWidth = 1.9f * unit;
                painter.lineJoin = LineJoin.Round; painter.lineCap = LineCap.Round;
                foreach (string part in parts)
                {
                    var tokens = part.Split(' ');
                    int at = 1;
                    Vector2 Next() => origin + new Vector2(
                        float.Parse(tokens[at++].TrimStart('M', 'L', 'C'), System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(tokens[at++], System.Globalization.CultureInfo.InvariantCulture)) * unit;
                    painter.BeginPath();
                    while (at < tokens.Length)
                    {
                        char command = tokens[at][0];
                        if (command == 'Z') { painter.ClosePath(); at++; }
                        else if (command == 'M') painter.MoveTo(Next());
                        else if (command == 'L') painter.LineTo(Next());
                        else { var first = Next(); var second = Next(); painter.BezierCurveTo(first, second, Next()); }
                    }
                    if (tokens[0] == "F") painter.Fill(); else painter.Stroke();
                }
            };
            return icon;
        }

        // The same symbols as tintable HD bitmaps, for places styled only from USS.
        private VisualElement Icon(VisualElement parent, string symbol, string classes = "")
        {
            var icon = Box(parent, "ui-icon icon-" + symbol + " " + classes);
            icon.pickingMode = PickingMode.Ignore;
            return icon;
        }

        private static void Reveal(VisualElement item, string motion, long delay = 25)
        {
            item.AddToClassList(motion);
            item.RegisterCallbackOnce<GeometryChangedEvent>(_ =>
                item.schedule.Execute(() => item.AddToClassList("revealed")).StartingIn(delay));
        }

        private void QueueBadgeNotices(LearningBadge[] badges)
        {
            if (noticeOwner != null && noticeOwner != Profile) ClearBadgeNotices();
            noticeOwner = Profile;
            foreach (var badge in badges) pendingNotices.Enqueue(badge);
            if (noticeTimer == null) ShowNextBadgeNotice();
        }

        private void ShowNextBadgeNotice()
        {
            if (pendingNotices.Count == 0 || noticeOwner != Profile)
            {
                ClearBadgeNotices();
                return;
            }
            var badge = pendingNotices.Dequeue();
            badgeNotice.Q<Image>("NoticeArt").image = BadgeTexture(badge);
            badgeNotice.Q<Label>("NoticeTitle").text = badge.title;
            badgeNotice.style.visibility = Visibility.Visible;
            badgeNotice.AddToClassList("notice-visible");
            PlayCue(badgeTone);
            noticeTimer = badgeNotice.schedule.Execute(() => {
                badgeNotice.RemoveFromClassList("notice-visible");
                noticeTimer = badgeNotice.schedule.Execute(ShowNextBadgeNotice).StartingIn(250);
            }).StartingIn(3100);
        }

        private void ClearBadgeNotices()
        {
            noticeTimer?.Pause();
            noticeTimer = null;
            pendingNotices.Clear();
            noticeOwner = null;
            if (badgeNotice == null) return;
            badgeNotice.RemoveFromClassList("notice-visible");
            badgeNotice.style.visibility = Visibility.Hidden;
        }

        private void ShowEarnedBadgeSummary(LearningBadge[] earned, VisualElement parent, bool offerDetails = false)
        {
            if (earned.Length == 0) return;
            var panel = Box(parent, "badge-announcement"); panel.name = "NewBadges";
            var heading = Box(panel, "row"); LineIcon(heading, "stars");
            Text(heading, earned.Length == 1 ? "Yeni rozet" : "Yeni rozetler", "eyebrow");
            var chips = Box(panel, "badge-chips");
            foreach (var badge in earned)
            {
                var chip = Box(chips, "badge-chip"); BadgeArt(chip, badge);
                Text(chip, badge.title, "small");
            }
            Reveal(panel, "feedback-enter", 180);
            if (offerDetails) Button(panel, earned.Length == 1 ? "Rozeti incele" : "Rozetleri incele",
                () => PresentBadge(earned, 0), "secondary compact", "ViewEarnedBadges");
        }
        private void PresentBadge(LearningBadge[] earned, int index)
        {
            var badge = earned[index];
            var panel = Modal("Rozet kazandın!", badge.title); panel.Clear();
            panel.name = "BadgeCelebration"; panel.AddToClassList("award-sheet");
            Text(panel, "YENİ ROZET!", "award-ribbon");
            var emblem = Box(panel, "award-medal"); BadgeArt(emblem, badge); Reveal(emblem, "star-enter", 90);
            Text(panel, badge.title, "title"); Text(panel, badge.description, "paragraph");
            bool more = index + 1 < earned.Length;
            Button(panel, more ? "Sonraki rozet için dokun" : "Devam için dokun", () => {
                if (more) PresentBadge(earned, index + 1); else CloseModal();
            }, "award-continue", "ContinueBadge");
        }
        private static Texture2D BadgeTexture(LearningBadge badge) => Resources.Load<Texture2D>("LearningApp/Badges/" + badge.id);

        private static void BadgeArt(VisualElement parent, LearningBadge badge)
        {
            var image = new Image { image = BadgeTexture(badge),
                scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList("badge-art"); parent.Add(image);
        }

        private void BuildHeader(string title, string subtitle, Action toolbarReturn)
        {
            header.tooltip = subtitle;
            EnterPageMotion();
            if (toolbarReturn == null)
            {
                // Sub-pages get a phone-style bar: back, title, and the small mode chip.
                header.AddToClassList("page-bar");
                var back = Button(header, "", () => backAction?.Invoke(), "page-back", "PageBack");
                back.tooltip = "Geri"; Icon(back, "back");
                var identity = Box(header, "identity grow");
                Text(identity, title, "header-title");
                Text(identity, subtitle, "header-subtitle");
                Button(header, Profile.adult ? "Yetişkin" : "Çocuk", SwitchEducationMode, "secondary compact", "ModeSwitch");
                return;
            }
            header.AddToClassList("source-hud");
            Resources.Load<VisualTreeAsset>("LearningApp/AppToolbar").CloneTree(header);
            header.Q<Label>("ToolbarTitle").text = title;
            header.Q<Button>("OpenHeaderMenu").clicked += () => { PlayCue(clickTone); OpenHeaderMenu(toolbarReturn); };
        }
        private void EnterPageMotion(VisualElement content = null)
        {
            content ??= body.contentContainer;
            int revision = ++pageRevision;
            content.AddToClassList("page-reset");
            content.RemoveFromClassList("page-visible");
            content.AddToClassList("page-enter");
            content.schedule.Execute(() => {
                if (revision != pageRevision) return;
                content.RemoveFromClassList("page-reset");
                content.AddToClassList("page-visible");
            }).StartingIn(35);
        }

        private void BuildNavigation()
        {
            string[] keys = { "education", "games", "family", "profile" };
            string[] names = { "Eğitim", "Oyunlar", "Arkadaşlar", "Profil" };
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                if (Profile.adult && key == "games") continue;
                var button = Button(nav, "", () => ShowTab(key), "nav-button", "Nav_" + key);
                button.tooltip = names[i];
                button.EnableInClassList("active", key == tab);
                var iconWell = Box(button, "nav-icon-well");
                Box(iconWell, "source-nav-icon nav-" + key + " icon-" + key).pickingMode = PickingMode.Ignore;
                Text(button, names[i], "nav-label"); Box(button, "nav-indicator").pickingMode = PickingMode.Ignore;
            }
        }

        private void RefreshProgressIndicators()
        {
            var streak = header.Q(className: "hud-streak");
            if (streak != null)
            {
                int days = Profile.DisplayStreak(DateTime.Now);
                streak.Q<Label>("StreakDays").text = days + " gün";
                streak.EnableInClassList("active-streak", days > 0);
            }
            var counter = modalLayer.Q<Label>("MenuBadgeCount");
            if (counter != null) counter.text = Profile.badges.Count + "/" + catalog.badges.Length;
            bool unread = Profile.badges.Any(b => !b.seen);
            header.EnableInClassList("has-unread-badges", unread);
            if (!unread) return;
            var profileButton = nav.Q<Button>("Nav_profile");
            if (profileButton != null && profileButton.Q("UnseenBadgeDot") == null)
            {
                var dot = Box(profileButton.Q(className: "nav-icon-well"), "unseen-dot");
                dot.name = "UnseenBadgeDot"; dot.pickingMode = PickingMode.Ignore;
                profileButton.tooltip = "Profil · Yeni rozet";
            }
        }
        private void SwitchEducationMode()
        {
            if (!Profile.adult && !GrownUpOpen) { ShowParentGate(SwitchEducationMode); return; }
            Profile.adult = !Profile.adult;
            Save();
            ShowTab("education");
        }
        private void OpenHeaderMenu(Action returnTo)
        {
            OpenModalLayer();
            modalLayer.AddToClassList("toolbar-menu-open");
            Resources.Load<VisualTreeAsset>("LearningApp/ToolbarMenu").CloneTree(modalLayer);
            modalLayer.Q<Label>("MenuModeAction").text = Profile.adult ? "Çocuk moduna geç" : "Yetişkin moduna geç";
            modalLayer.Q<Button>("DismissHeaderMenu").clicked += CloseModal;
            modalLayer.Q<Button>("CloseHeaderMenu").clicked += CloseModal;
            modalLayer.Q<Button>("ModeSwitch").clicked += () => { PlayCue(clickTone); SwitchEducationMode(); };
            var settings = modalLayer.Q<Button>("Ayarlar");
            settings.clicked += () => { PlayCue(clickTone); RequireGrownUp(() => { OpenSettings(); backAction = returnTo; }); };
            modalLayer.Q<Button>("Rozet albümü").clicked += () => OpenBadgeAlbum(returnTo);
            modalLayer.Q("GrownUpsCaption").style.display = Profile.adult ? DisplayStyle.None : DisplayStyle.Flex;
            QuickSwitch("QuickMusic", () => store.Data.music, on => { store.Data.music = on; ApplyAudio(); });
            QuickSwitch("QuickEffects", () => store.Data.effects, on => store.Data.effects = on);
            QuickSwitch("QuickVoice", () => Profile.voiceEnabled, on => { Profile.voiceEnabled = on; if (!on) StopNarration(); UpdateNarrationControls(); });
            RefreshProgressIndicators();
            modalLayer.Q<Button>("QuickMusic").Focus();
        }
        private void QuickSwitch(string name, Func<bool> current, Action<bool> change)
        {
            var tile = modalLayer.Q<Button>(name);
            void Show() { bool on = current(); tile.EnableInClassList("quick-off", !on); tile.tooltip = tile.Q<Label>().text + (on ? " açık" : " kapalı"); }
            Show();
            tile.clicked += () => { change(!current()); Save(); Show(); PlayCue(clickTone); };
        }
        private void OpenBadgeAlbum(Action returnTo)
        {
            PlayCue(clickTone);
            ShowAchievements();
            backAction = returnTo;
        }

        private void ShowEducation()
        {
            ResetPage("Ders listesi", "Deprem Kahramanları", toolbarReturn: () => ShowTab("education"));
            SetScreenLook("lesson-index-screen");
            backAction = () => Confirm("Bugünlük bu kadar mı?", "İlerlemen kaydedildi. Yarın kaldığın yerden devam edebilirsin.", "Uygulamadan çık", Application.Quit);
            var courses = catalog.Courses(Profile.adult);
            int done = courses.Count(c => Profile.completed.Contains(c.id));
            var resume = courses.FirstOrDefault(c => c.id == Profile.resumeCourse);
            var next = resume ?? courses.FirstOrDefault(c => !Profile.completed.Contains(c.id)) ?? courses[0];

            bool isReview = Profile.completed.Contains(next.id);
            var hero = Box(body, "card hero");
            var heroRow = Box(hero, "row");
            var intro = Box(heroRow, "grow");
            Text(intro, resume != null ? "Yarım kalan ders" : isReview ? "Ders tekrarı" : "Sıradaki ders", "eyebrow");
            Text(intro, next.title, "title hero-title");
            Text(intro, next.subtitle, "subtitle");
            var artWell = Box(heroRow, "hero-art-well");
            Art(artWell, next.icon, "hero-art");
            var badge = Box(artWell, "hero-badge row");
            LineIcon(badge, isReview ? "check" : "xp");
            Text(badge, isReview ? "TEKRAR" : "+30 XP", "hero-badge-text");
            var action = Button(hero, "", () => {
                if (resume != null) StartCourse(resume.id, true); else PreviewCourse(next);
            }, "hero-action", resume != null ? "ResumeLesson" : "ContinueJourney");
            var actionCopy = Box(action, "grow");
            Text(actionCopy, resume != null ? "Derse devam et" : isReview ? "Tekrar et" : "Dersi aç", "action-title");
            Text(actionCopy, next.exercises.Length + " adım", "action-caption");
            LineIcon(action, "arrow", "action-arrow");

            AddDailyReviewEntry(body, () => ShowTab("education"));
            AddReviewEntry(body, () => ShowTab("education"));
            var stats = Box(body, "row stats dashboard-stats");
            JourneyStat(stats, Profile.xp.ToString(), "Toplam XP", "xp");
            JourneyStat(stats, Profile.DisplayStreak(DateTime.Now) + " gün", "Günlük seri", "streak");
            JourneyStat(stats, Profile.TotalStars.ToString(), "Yıldız", "stars");
            var summary = Box(body, "row spread journey-heading");
            Text(summary, "Dersler", "section-title");
            Text(summary, done + " / " + courses.Length + " ders", "count-chip");
            Progress(body, (float)done / courses.Length);
            if (!Profile.adult) Button(body, "Haritayı aç", () => {
                Profile.hasLessonViewChoice = true; Profile.useLessonMap = true; Save(); ShowTab("education");
            }, "secondary compact", "OpenLessonMap");

            // Children see each chapter as three picture cards: play, check and lock read without words.
            bool pictures = !Profile.adult;
            VisualElement chapter = null, cards = null, playableCell = null;
            for (int i = 0; i < courses.Length; i++)
            {
                var item = courses[i]; bool complete = Profile.completed.Contains(item.id);
                bool unlocked = i == 0 || Profile.completed.Contains(courses[i - 1].id) || complete;
                if (i % 3 == 0)
                {
                    chapter = Box(body, "chapter");
                    var chapterHeader = Box(chapter, "chapter-header row");
                    Text(chapterHeader, (i / 3 + 1).ToString("00"), "chapter-number");
                    var chapterCopy = Box(chapterHeader, "grow");
                    Text(chapterCopy, string.IsNullOrEmpty(item.chapter) ? "Bölüm " + (i / 3 + 1) : item.chapter, "chapter-title");
                    if (pictures) cards = Box(chapter, "lesson-cards");
                }
                if (pictures)
                {
                    var cell = Box(cards, "lesson-cell");
                    var card = Button(cell, "", () => PreviewCourse(item), "lesson-card", "Course_" + item.id);
                    card.tooltip = item.title + " · " + item.subtitle; card.SetEnabled(unlocked);
                    card.EnableInClassList("lesson-card-current", unlocked && !complete);
                    card.EnableInClassList("lesson-card-locked", !unlocked);
                    Text(card, (i + 1).ToString(), "lesson-card-number");
                    Art(Box(card, "lesson-card-picture"), item.icon, "lesson-card-art");
                    Text(card, item.title, "lesson-card-title");
                    if (complete || !unlocked)
                        Icon(Box(card, "lesson-card-badge " + (complete ? "stop-done" : "stop-locked")), complete ? "check" : "lock");
                    if (!unlocked)
                    {
                        var lockedCard = card;
                        Button(cell, "", () => NudgeLockedLesson(lockedCard), "lesson-locked-tap", "CourseLocked_" + item.id, false).tooltip =
                            item.title + " · önceki ders bitince açılır.";
                    }
                    else if (!complete && playableCell == null)
                    {
                        playableCell = cell;
                        var hand = Box(cell, "lesson-hand"); hand.pickingMode = PickingMode.Ignore;
                        Icon(hand, "hand-fill", "hand-halo"); Icon(hand, "hand", "hand-line");
                        var pulsing = cell;
                        pulsing.schedule.Execute(() => pulsing.ToggleInClassList("lesson-pulse")).Every(800);
                    }
                    continue;
                }
                if (i % 3 != 0) Box(chapter, "path-connector");
                var row = Button(chapter, "", () => PreviewCourse(item), "path-row", "Course_" + item.id);
                row.tooltip = item.title; row.SetEnabled(unlocked);
                row.EnableInClassList("path-current", unlocked && !complete);
                row.EnableInClassList("path-locked", !unlocked);
                var node = Box(row, "path-node");
                node.EnableInClassList("completed", complete); node.EnableInClassList("current", unlocked && !complete);
                Art(node, item.icon, "path-art");
                var details = Box(row, "path-text grow");
                Text(details, "Ders " + (i + 1) + (complete ? " · Tamamlandı" : ""), "step-label");
                Text(details, item.title, "path-name");
                Text(details, item.subtitle, "small");
                LineIcon(row, complete ? "check" : unlocked ? "arrow" : "lock", "path-status");
            }
            var guide = Box(body, "card guide-card");
            Button(guide, "Deprem rehberini aç", ShowGuide, "secondary");
            AddInstitutionLogo(Box(body, "institution-footer"));

            void NudgeLockedLesson(Button lockedCard)
            {
                PlayCue(clickTone);
                float[] shake = { -8, 8, -6, 6, -3, 0 };
                int frame = 0;
                lockedCard.schedule.Execute(() => {
                    if (frame < shake.Length) lockedCard.style.translate = new Translate(shake[frame], 0);
                    frame++;
                }).Every(55).Until(() => frame > shake.Length);
                if (HasVoice(LockedLessonVoice)) Narrate(new[] { LockedLessonVoice }, true, 0);
                if (playableCell == null) return;
                lockedCard.schedule.Execute(() => {
                    body.ScrollTo(playableCell);
                    playableCell.AddToClassList("lesson-call");
                    playableCell.schedule.Execute(() => playableCell.RemoveFromClassList("lesson-call")).StartingIn(1600);
                }).StartingIn(380);
            }
        }

        private static void AddInstitutionLogo(VisualElement parent)
        {
            var logo = new Image {
                image = Resources.Load<Texture2D>("LearningApp/Brand/imo-logo-full"),
                scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore,
                tooltip = "KTMMOB İnşaat Mühendisleri Odası"
            };
            logo.AddToClassList("institution-logo"); parent.Add(logo);
        }

        private void JourneyStat(VisualElement parent, string value, string label, string kind)
        {
            var stat = Box(parent, "stat journey-stat " + kind);
            var line = Box(stat, "row"); LineIcon(line, kind, "stat-icon"); Text(line, value, "stat-value");
            Text(stat, label, "small");
        }

        private void ShowLessonMap()
        {
            ResetPage("Kıbrıs ders yolu", string.Empty, toolbarReturn: () => ShowTab("education"));
            SetScreenLook("journey-screen");
            backAction = () => Confirm("Bugünlük bu kadar mı?", "Derslerine kaldığın yerden devam edebilirsin.", "Uygulamadan çık", Application.Quit);
            var courses = catalog.Courses(false);
            var map = Box(body, "lesson-map");
            Resources.Load<VisualTreeAsset>("LearningApp/MapCyprus").CloneTree(map);
            var controls = map.Q("CityControls");
            root.Q("MapNavigation").Add(controls);
            var shortcuts = map.Q("MapTools");
            root.Q("MapShortcuts").Add(shortcuts);
            shortcuts.Q<Button>("CloseLessonMap").clicked += () => { PlayCue(clickTone); OpenLessonList(); };
            shortcuts.Q<Button>("MapBadgeGoal").clicked += () => OpenBadgeAlbum(() => ShowTab("education"));
            RefreshMapBadgeGoal();
            AddDailyReviewEntry(shortcuts.Q("MapDaily"), () => ShowTab("education"));
            // The bottom strip reads as three picture tiles: list, daily practice, next badge.
            var dailyTile = shortcuts.Q<Button>("StartDailyReview");
            if (dailyTile != null)
            {
                dailyTile.Insert(0, Icon(dailyTile, "reset", "map-tile-icon"));
                dailyTile.Q<Label>(className: "path-name").text = "Günlük tekrar";
            }
            AddReviewEntry(map.Q("MapCatchUp"), () => ShowTab("education"));
            var cities = map.Query<TemplateContainer>(className: "map-city").ToList();
            var links = controls.Q("CityLinks");
            var linkTemplate = Resources.Load<VisualTreeAsset>("LearningApp/MapCityLink");
            var stepTemplate = Resources.Load<VisualTreeAsset>("LearningApp/MapStep");
            int first = 0;
            VisualElement resumeTarget = null, playableStep = null;
            Button playableStop = null;
            for (int i = 0; i < cities.Count; i++)
            {
                var city = cities[i];
                bool isFirst = i == 0;
                string nextStart = i + 1 < cities.Count ? cities[i + 1].viewDataKey : null;
                var banner = city.Q("CityBanner");
                var stops = city.Q("CityStops");
                var link = linkTemplate.Instantiate().Q<Button>("CityLink");
                link.name = "Visit_" + city.name;
                link.Q<Label>("LinkName").text = city.Q<Label>("CityName").text;
                links.Add(link);
                link.clicked += () => {
                    PlayCue(clickTone);
                    if (isFirst) body.scrollOffset = Vector2.zero;
                    else AlignTo(banner, false);
                };
                int end = first;
                int completed = 0;
                while (end < courses.Length && courses[end].id != nextStart)
                {
                    var courseOnMap = courses[end];
                    bool done = Profile.completed.Contains(courseOnMap.id);
                    bool open = done || end == 0 || Profile.completed.Contains(courses[end - 1].id);
                    var step = stepTemplate.Instantiate();
                    stops.Add(step);
                    step.name = "Stop_" + courseOnMap.id;
                    step.EnableInClassList("map-right", (end - first) % 2 == 1);
                    step.AddToClassList("scenery-" + (end - first) % 6);
                    step.EnableInClassList("map-current", open && !done);
                    step.EnableInClassList("map-complete", done);
                    if (end + 1 == courses.Length || courses[end + 1].id == nextStart)
                        step.Q("Trail").style.display = DisplayStyle.None;
                    var node = step.Q<Button>("Stop"); node.name = "Map_" + courseOnMap.id;
                    node.SetEnabled(open); node.tooltip = courseOnMap.title;
                    step.Q<Label>("Number").text = (end + 1).ToString();
                    step.Q<Label>("Unit").text = courseOnMap.title;
                    step.Q<Label>("Status").text = done ? "Tamamlandı" : open ? "Dersi aç" : "Kilitli";
                    // Picture states for children who cannot read: play, check or lock on the disc.
                    var disc = step.Q("Disc");
                    if (open && !done) Icon(disc, "play-fill", "stop-play");
                    else Icon(Box(disc, done ? "stop-badge stop-done" : "stop-badge stop-locked"), done ? "check" : "lock");
                    node.clicked += () => {
                        PlayCue(clickTone);
                        if (Profile.resumeCourse == courseOnMap.id) StartCourse(courseOnMap.id, true);
                        else PreviewCourse(courseOnMap);
                    };
                    var lane = step.Q(className: "map-step");
                    if (!open)
                    {
                        // A disabled stop cannot answer a tap, so a clear layer answers for it:
                        // the stop shakes and the route scrolls back to the lesson that is open.
                        var lockedStop = node;
                        var tap = Button(lane, "", () => NudgeLockedStop(lockedStop), "map-locked-tap", "MapLocked_" + courseOnMap.id, false);
                        tap.tooltip = courseOnMap.title + " · önceki ders bitince açılır.";
                    }
                    if (done) completed++;
                    if (open && Profile.resumeCourse == courseOnMap.id)
                    {
                        step.Q<Label>("Status").text = "Devam et";
                        resumeTarget = end == first ? banner : node;
                    }
                    if (open && !done)
                    {
                        resumeTarget ??= end == first ? banner : node;
                        playableStep ??= step; playableStop ??= node;
                        var hand = Box(lane, "map-hand"); hand.pickingMode = PickingMode.Ignore;
                        Icon(hand, "hand-fill", "hand-halo"); Icon(hand, "hand", "hand-line");
                        step.schedule.Execute(() => step.ToggleInClassList("map-pulse")).Every(1500);
                    }
                    end++;
                }
                int total = end - first;
                city.Q<Label>("CityCount").text = $"{completed} / {total} ders";
                city.Q("CityFill").style.width = Length.Percent(total == 0 ? 0 : 100f * completed / total);
                link.EnableInClassList("city-done", total > 0 && completed == total);
                first = end;
            }

            void AlignTo(VisualElement target, bool center)
            {
                var viewport = body.contentViewport.worldBound;
                float delta = center ? target.worldBound.center.y - viewport.center.y : target.worldBound.yMin - viewport.yMin;
                body.scrollOffset = new Vector2(0, body.scrollOffset.y + delta);
            }
            void NudgeLockedStop(Button stop)
            {
                PlayCue(clickTone);
                float[] shake = { -8, 8, -6, 6, -3, 0 };
                int frame = 0;
                stop.schedule.Execute(() => {
                    if (frame < shake.Length) stop.style.translate = new Translate(shake[frame], 0);
                    frame++;
                }).Every(55).Until(() => frame > shake.Length);
                if (HasVoice(LockedLessonVoice)) Narrate(new[] { LockedLessonVoice }, true, 0);
                if (playableStop == null) return;
                stop.schedule.Execute(() => {
                    AlignTo(playableStop, true);
                    playableStep.AddToClassList("map-call");
                    playableStep.schedule.Execute(() => playableStep.RemoveFromClassList("map-call")).StartingIn(1600);
                }).StartingIn(380);
            }
            void MarkCity(float offset)
            {
                int visible = 0;
                for (int i = 1; i < cities.Count; i++)
                    if (cities[i].worldBound.yMin - body.contentContainer.worldBound.yMin <= offset + 2) visible = i;
                for (int i = 0; i < links.childCount; i++)
                    links[i].EnableInClassList("city-selected", i == visible);
            }
            body.verticalScroller.valueChanged += MarkCity;
            map.RegisterCallback<DetachFromPanelEvent>(_ => {
                body.verticalScroller.valueChanged -= MarkCity;
                controls.RemoveFromHierarchy();
                shortcuts.RemoveFromHierarchy();
            });
            map.RegisterCallbackOnce<GeometryChangedEvent>(_ => map.schedule.Execute(() => {
                if (resumeTarget == null) resumeTarget = cities.Last().Q("CityBanner");
                if (resumeTarget != cities[0].Q("CityBanner"))
                    AlignTo(resumeTarget, resumeTarget is Button);
                MarkCity(body.scrollOffset.y);
            }));
        }

        private (LearningBadge badge, int current, int target, string unit) NextChildBadgeGoal() =>
            PendingBadgeProgress(forMap: true).OrderByDescending(g => (double)g.current / g.target)
                .ThenByDescending(g => g.unit == "ders").ThenBy(g => g.target).FirstOrDefault();

        private void RefreshMapBadgeGoal()
        {
            var card = root.Q("MapBadgeGoal");
            if (card == null) return;
            var goal = NextChildBadgeGoal();
            bool finished = goal.badge == null;
            card.Q<Label>("GoalCaption").text = finished ? "Rozet albümü" : "Sıradaki rozet";
            card.Q<Label>("GoalTitle").text = finished ? "Tüm rozetleri kazandın!" : goal.badge.title;
            card.Q<Image>("GoalArt").image = finished ? Resources.Load<Texture2D>("LearningApp/Art/icon-star") : BadgeTexture(goal.badge);
            int current = finished ? catalog.badges.Length : goal.current;
            int target = finished ? catalog.badges.Length : goal.target;
            card.Q<Label>("GoalCount").text = $"{current} / {target}";
            card.Q("GoalFill").style.width = Length.Percent(100f * current / target);
            // The tile shows the remaining work as its bar; the words stay in the tooltip for grown-ups.
            var remaining = card.Q<Label>("GoalRemaining");
            if (!finished) remaining.text = goal.unit == "oyun" && goal.target == 1 && goal.badge.id != "first-step"
                ? goal.badge.description : $"{target - current} {goal.unit} kaldı";
            card.tooltip = finished ? "Rozet albümünü aç" : goal.badge.title + " · " + remaining.text;
        }
        private void OpenLessonList()
        {
            Profile.hasLessonViewChoice = true; Profile.useLessonMap = false;
            Save(); ShowEducation();
        }
    }
}
