using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Deprem.Learning
{
    public sealed partial class LearningAppController
    {
        // A child who cannot read yet finds the way here by picture, colour, motion and voice:
        // the next game glows and a hand points at it, locked games shake and send the eye to
        // the next one, and every open game can explain itself aloud.
        private void ShowVisualGames()
        {
            ResetPage("Oyunlar", "Bir resim seç, oyna.", toolbarReturn: () => ShowTab("games"));
            SetScreenLook("levels-screen");
            bool child = !Profile.adult;
            var levels = catalog.Levels(Profile.adult);
            int unlocked = Profile.UnlockedGames(levels);
            int next = Array.FindIndex(levels, l => !Profile.results.Exists(r => r.id == l.SaveId));
            if (next >= unlocked) next = -1;
            var scores = Profile.results.Where(r => levels.Any(l => l.SaveId == r.id)).ToArray();
            Text(body, "Mini oyunlar", "arcade-heading");
            var summary = Box(body, "level-summary");
            var trail = Box(summary, "level-trail");
            trail.tooltip = scores.Length + "/" + levels.Length + " tamamlandı";
            for (int i = 0; i < levels.Length; i++)
            {
                var dot = Box(trail, "game-dot"); dot.pickingMode = PickingMode.Ignore;
                dot.EnableInClassList("game-dot-done", Profile.results.Exists(r => r.id == levels[i].SaveId));
                dot.EnableInClassList("game-dot-next", i == next);
            }
            Text(summary, scores.Length + "/" + levels.Length, "level-count");
            var starPill = Box(summary, "level-star-pill"); starPill.tooltip = "Toplam yıldız";
            Art(starPill, "icon-star", "level-total-star");
            Text(starPill, scores.Sum(r => r.stars).ToString(), "level-total");
            var grid = Box(body, "source-levels");
            var template = Resources.Load<VisualTreeAsset>("LearningApp/LevelCard");
            VisualElement nextCell = null;
            for (int i = 0; i < levels.Length; i++)
            {
                var level = levels[i]; bool open = i < unlocked;
                var cell = template.Instantiate(); cell.AddToClassList("level-cell"); grid.Add(cell);
                var card = cell.Q<Button>("Play"); card.name = "Play_" + level.title;
                card.AddToClassList("level-" + i); card.SetEnabled(open); cell.EnableInClassList("level-locked", !open);
                card.tooltip = open ? level.title : levels[i-1].title + " tamamlanınca açılır.";
                card.clicked += () => { PlayCue(clickTone); StartMiniGame(level); };
                Art(card.Q("Artwork"), level.previewTextureKey, "level-art");
                card.Q("LockBadge").BringToFront();
                card.Q<Label>("Number").text = (i + 1).ToString();
                card.Q<Label>("Title").text = level.title;
                var result = Profile.results.Find(r => r.id == level.SaveId);
                var description = card.Q<Label>("Description");
                description.text = child ? KidCaption(level) : result != null ? result.score + " puan" : level.shortTitle;
                if (result != null) card.Q("Stars").tooltip = result.score + " puan";
                var tray = card.Q("Stars");
                for (int j = 0; j < tray.childCount; j++) tray[j].EnableInClassList("won", j < (result?.stars ?? 0));
                if (open) AddGameListen(cell, level);
                else
                {
                    // A disabled card cannot answer a tap, so a clear layer on top answers for it.
                    var locked = Button(cell, "", () => NudgeLockedGame(cell, nextCell), "level-locked-tap", "Locked_" + level.title, false);
                    locked.tooltip = card.tooltip;
                }
                if (i != next) continue;
                nextCell = cell; cell.AddToClassList("level-next");
                var halo = new VisualElement { pickingMode = PickingMode.Ignore }; halo.AddToClassList("level-halo");
                cell.Insert(0, halo);
                if (child)
                {
                    var hand = Box(cell, "level-hand"); hand.pickingMode = PickingMode.Ignore;
                    Box(hand, "ui-icon icon-hand-fill hand-halo").pickingMode = PickingMode.Ignore;
                    Box(hand, "ui-icon icon-hand hand-line").pickingMode = PickingMode.Ignore;
                }
                bool raised = false;
                cell.schedule.Execute(() => { raised = !raised; cell.EnableInClassList("level-pulse", raised); }).Every(800);
            }
            var extra = Box(body, "extra-games");
            Text(extra, "3D Maceralar", "section-title");
            void Adventure(string title, string description, string kid, string icon, string route)
            {
                var card = Button(extra, "", () => OpenGame(route), "visual-adventure row", "Play_" + title);
                Art(card, icon);
                var copy = Box(card, "grow");
                Text(copy, title, "path-name"); Text(copy, child ? kid : description, "small");
                var go = Box(card, "adventure-go"); go.pickingMode = PickingMode.Ignore;
                Icon(go, "play-fill").pickingMode = PickingMode.Ignore;
            }
            Adventure("Sarsıntı Atölyesi", "Katları kur, destekleri tak ve maketini sarsıntı masasında dene.", "Evini kur, sonra sarsıntıda dene.", "field-house", "quake-workshop");
            Adventure("Yan Yana", "Ailenle hazırlan, birlikte güvenliğe ulaş.", "Ailenle güvenli yere git.", "item-meet-family", "adventure");
            Adventure("Eşik", "Deprem ve selde ailenle yolunu bul.", "Ailenle doğru yolu bul.", "item-map", "esik");
            Adventure("Acil Rota", "İtfaiye aracıyla engelleri aş.", "İtfaiye aracını sür.", "fire-engine", "minigames");
            Adventure("Yardım Masası", "Komşuna ihtiyacı olan malzemeyi teslim et.", "Komşuna yardım et.", "item-first-aid", "aid-desk");
            AddOnlineGameEntry();
        }

        // Short captions in a child's words; the catalog's own text stays for adults.
        private static string KidCaption(LearningLevel level) => level.type switch
        {
            "bag" => "Gereken eşyaları bul",
            "sort" => "Çantaya mı, dışarıya mı?",
            "match" => "Eşyayı işiyle eşleştir",
            "quiz" => "Güvenli olanı seç",
            "danger" => "Tehlikeyi bul",
            "catch" => "Lazım olanı yakala",
            "sequence" => "Önce ne, sonra ne?",
            "memory" => "İzle, aynısına dokun",
            _ => level.shortTitle
        };

        // The speaker reads the game's own recorded instruction, so it works offline.
        private Button speakingButton;
        private void AddGameListen(VisualElement cell, LearningLevel level)
        {
            if (string.IsNullOrWhiteSpace(level.instruction)) return;
            Button listen = null;
            listen = Button(cell, "", () => {
                bool again = speakingButton == listen && IsNarrating;
                StopNarration();
                if (again || !Profile.voiceEnabled) return;
                Narrate(new[] { level.instruction }, false); PlayNarration();
                if (!IsNarrating) return;
                speakingButton = listen; listen.AddToClassList("speaking");
            }, "level-listen", "Listen_" + level.title, false);
            listen.tooltip = "Nasıl oynanır? Dinle";
            Icon(listen, "volume").pickingMode = PickingMode.Ignore;
        }

        private void NudgeLockedGame(VisualElement cell, VisualElement target)
        {
            PlayCue(clickTone);
            var card = cell.Q<Button>(className: "chapter-game");
            float[] shake = { -8, 8, -6, 6, -3, 0 };
            int step = 0;
            card.schedule.Execute(() => {
                if (step < shake.Length) card.style.translate = new Translate(shake[step], 0);
                step++;
            }).Every(55).Until(() => step > shake.Length);
            if (HasVoice(LockedGameVoice)) Narrate(new[] { LockedGameVoice }, true, 0);
            if (target == null) return;
            body.ScrollTo(target);
            target.AddToClassList("level-call");
            target.schedule.Execute(() => target.RemoveFromClassList("level-call")).StartingIn(1600);
        }

        private void ConfirmMiniRestart() => Confirm("Tura baştan başlansın mı?", miniLevel.title, "Baştan başla", () => {
            var challenge = currentPractice;
            StartMiniGame(miniQuizSource ?? miniLevel);
            if (challenge != null && miniActive && !miniOnline) ShowPracticeTarget(challenge);
        });

        private void ConfirmMiniExit()
        {
            if (miniOnline) { ConfirmOnlineExit(); return; }
            var sheet = Modal("Turdan çıkılsın mı?", "Bu turun puanı oyunu tamamlayınca kaydedilir.");
            Button(sheet, "Devam et", CloseModal, "kit-primary", "ResumeMiniGame");
            Button(sheet, "Oyunlara dön", () => ShowTab("games"), "kit-link", "LeaveMiniGame");
        }

        // Font-independent pictograms also work offline and with sound disabled.
        private VisualElement Symbol(VisualElement parent, string kind)
        {
            var icon = Box(parent, "play-symbol"); icon.name = "Symbol_" + kind; icon.pickingMode = PickingMode.Ignore;
            icon.generateVisualContent += context => {
                var p = context.painter2D;
                float size = Mathf.Min(icon.contentRect.width, icon.contentRect.height);
                if (size <= 0) return;
                Vector2 origin = icon.contentRect.center - Vector2.one * size * .5f;
                Vector2 V(float x, float y) => origin + new Vector2(x, y) * size / 100;
                p.strokeColor = new Color32(34, 54, 94, 255); p.fillColor = new Color32(239, 184, 72, 255); p.lineWidth = size * .045f;
                void Line(params float[] xy) { p.BeginPath(); for (int i = 0; i < xy.Length; i += 2) { if (i == 0) p.MoveTo(V(xy[i], xy[i + 1])); else p.LineTo(V(xy[i], xy[i + 1])); } p.Stroke(); }
                void Poly(params float[] xy) { p.BeginPath(); for (int i = 0; i < xy.Length; i += 2) { if (i == 0) p.MoveTo(V(xy[i], xy[i + 1])); else p.LineTo(V(xy[i], xy[i + 1])); } p.ClosePath(); p.Fill(); p.Stroke(); }
                void Circle(float x, float y, float r) { p.BeginPath(); p.Arc(V(x,y), size*r/100, 0, 360); p.Fill(); p.Stroke(); }
                void Person(float x, float y) { Circle(x,y,7); Line(x,y+8,x,y+30); Line(x-12,y+17,x+12,y+17); Line(x-10,y+45,x,y+30,x+10,y+45); }
                void House() { Poly(15,85,15,35,50,10,85,35,85,85); Line(8,40,50,8,92,40); Line(42,85,42,60,58,60,58,85); }
                switch (kind)
                {
                    case "check": p.strokeColor = new Color32(28,126,80,255); Line(18,50,40,73,83,23); break;
                    case "cross": Line(24,24,76,76); Line(76,24,24,76); break;
                    case "back": Line(72,50,24,50,45,27); Line(24,50,45,73); break;
                    case "arrow": Line(12,50,86,50,65,28); Line(86,50,65,72); break;
                    case "play": Poly(30,18,80,50,30,82); break;
                    case "replay": p.BeginPath(); p.Arc(V(50,50),size*.32f,35,315); p.Stroke(); Line(51,12,74,26,78,5); break;
                    case "eye": Poly(8,50,25,28,50,21,75,28,92,50,75,72,50,79,25,72); Circle(50,50,12); break;
                    case "hand": Poly(32,56,32,19,42,15,48,22,48,48,56,39,65,41,70,48,81,48,85,58,76,85,49,89,20,63,22,53); Line(18,24,10,16); Line(58,17,66,9); break;
                    case "home": House(); break;
                    case "drink": Poly(27,41,73,41,67,88,33,88); p.fillColor = new Color32(86,173,215,255); Poly(50,6,37,24,38,34,50,39,62,34,63,24); break;
                    case "energy": Poly(55,8,25,55,48,55,40,93,78,38,55,38); break;
                    case "route": Circle(18,78,9); Circle(80,20,9); Line(28,78,65,78,65,50,35,50,35,20,69,20); break;
                    case "call": Person(32,39); Line(52,34,63,24); Line(56,48,75,48); Line(53,61,65,71); break;
                    case "light": Circle(38,43,23); Line(27,66,27,81,49,81,49,66); Line(74,22,88,11); Line(76,43,95,43); Line(72,64,87,77); break;
                    case "bandage": p.fillColor = new Color32(238,187,151,255); Poly(10,32,24,16,91,67,77,84); Poly(24,84,10,68,77,16,91,32); p.fillColor = Color.white; Poly(38,38,62,38,62,62,38,62); break;
                    case "news": Poly(12,18,88,18,88,82,12,82); Line(24,32,76,32); Poly(23,44,43,44,43,65,23,65); Line(54,47,76,47); Line(54,62,76,62); break;
                    case "warm": Circle(50,24,13); Poly(25,45,50,38,75,45,83,90,17,90); Line(31,54,50,64,68,53); break;
                    case "mask": Circle(50,42,30); p.fillColor = Color.white; Poly(24,43,76,43,69,69,50,77,31,69); Line(32,51,68,51); Line(35,61,65,61); break;
                    case "phone": Poly(28,8,72,8,72,92,28,92); Line(37,20,63,20); Circle(50,82,3); break;
                    case "gas": House(); Line(35,47,27,39,34,29); Line(64,47,56,36,62,25); break;
                    case "rubble": Poly(9,80,29,49,54,77); Poly(40,75,69,40,93,83); Line(14,28,34,34,46,15); break;
                    case "cable": Line(5,68,31,55,39,70); Line(63,46,70,31,94,40); Poly(51,18,36,45,51,45,42,65,66,37,51,37); break;
                    case "elevator": Poly(15,10,85,10,85,90,15,90); Line(50,10,50,90); Line(27,38,27,64,19,55); Line(71,64,71,38,79,47); break;
                    case "park": p.fillColor = new Color32(162,203,143,255); Circle(19,28,16); Line(19,44,19,79); Line(5,91,95,91); Person(64,39); break;
                    case "outdoors": p.fillColor = new Color32(162,203,143,255); Circle(76,24,16); Line(76,40,76,87); Poly(10,87,10,31,42,31,42,87); Line(5,92,95,92); break;
                    case "building": Poly(9,90,9,15,53,15,53,90); Line(20,30,40,30); Line(20,47,40,47); Person(70,44); break;
                    case "shop": Poly(7,90,7,23,68,23,68,90); Line(7,40,68,40); Line(17,40,17,74,56,74,56,40); Person(83,44); break;
                    case "balcony": Poly(12,92,12,12,88,12,88,92); Person(50,24); Line(21,79,21,64,80,64,80,79); Line(35,64,35,79); Line(65,64,65,79); break;
                    case "under-balcony": Poly(10,8,90,8,90,35,10,35); Line(20,8,20,35); Line(40,8,40,35); Line(60,8,60,35); Person(50,47); break;
                    case "school": House(); Circle(50,32,9); Line(50,26,50,32,55,32); break;
                    case "quake": House(); Line(5,53,1,64,8,76); Line(94,50,99,63,93,76); break;
                    case "warning": Poly(50,8,94,87,6,87); Line(50,33,50,59); Circle(50,74,2); break;
                    default: throw new ArgumentException("Unknown pictogram: " + kind);
                }
            };
            return icon;
        }
    }
}
