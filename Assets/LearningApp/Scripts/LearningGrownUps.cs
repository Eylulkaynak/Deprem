using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Deprem.Learning
{
    // Grown-up areas (adult mode, settings, family links and web pages) open behind a question a
    // pre-reader cannot answer: a number written in words, typed on a keypad. On a shared device
    // the app also starts with a "Kim oynuyor?" picker so every child continues their own route.
    public sealed partial class LearningAppController
    {
        private const float ParentGateWindow = 300f;
        private static readonly string[] DigitWords = { "sıfır", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz" };
        private static float parentGateUntil;
        private static bool parentGateOff, playerChosen;
        private string parentGateCode = "", parentGateEntry = "";
        private readonly System.Random parentGateRandom = new System.Random();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetGrownUpState() { parentGateUntil = 0; parentGateOff = false; playerChosen = false; }

        private bool GrownUpOpen => Profile.adult || parentGateOff || Time.realtimeSinceStartup < parentGateUntil;
        private Action GrownUp(Action next) => () => RequireGrownUp(next);
        // Returning to the child's own tabs closes the grown-up area again.
        private static void CloseGrownUpArea() => parentGateUntil = 0;

        private void RequireGrownUp(Action next)
        {
            if (!GrownUpOpen) { ShowParentGate(next); return; }
            parentGateUntil = Time.realtimeSinceStartup + ParentGateWindow;
            next();
        }

        private void ShowParentGate(Action next)
        {
            var panel = Modal("Büyükler için", "Bu bölümü bir büyüğün açsın. Yazıyla verilen sayıyı tuşlarla gir.");
            panel.name = "ParentGate"; panel.AddToClassList("parent-gate");
            var badge = Box(panel, "gate-badge"); Icon(badge, "lock");
            badge.SendToBack();
            var question = Text(panel, "", "gate-question"); question.name = "ParentGateQuestion";
            var slots = Box(panel, "gate-slots"); slots.name = "GateEntry";
            var digits = Enumerable.Range(0, 3).Select(_ => Text(Box(slots, "gate-slot"), "", "gate-digit")).ToArray();
            var status = Text(panel, "", "gate-status"); status.name = "ParentGateStatus";
            var keys = Box(panel, "gate-keys");
            // Phone keypad order: 1–9, then 0 in the middle and erase on the right.
            foreach (int digit in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }) Key(digit);
            Box(keys, "gate-key-space").pickingMode = PickingMode.Ignore;
            Key(0);
            var erase = Button(keys, "", () => {
                if (parentGateEntry.Length > 0) parentGateEntry = parentGateEntry.Substring(0, parentGateEntry.Length - 1);
                Refresh();
            }, "gate-key gate-erase", "GateErase");
            erase.tooltip = "Sil"; Icon(erase, "back");
            Button(panel, "Vazgeç", CloseModal, "secondary", "CloseParentGate");
            NewCode();
            if (HasVoice(ParentGateVoice)) Narrate(new[] { ParentGateVoice }, true, .1f);

            void Key(int digit) => Button(keys, digit.ToString(CultureInfo.InvariantCulture), () => Enter(digit), "gate-key", "GateKey_" + digit);
            void NewCode()
            {
                // Three different digits avoid patterns such as "111" that a child could hit by chance.
                parentGateCode = string.Concat(Enumerable.Range(0, 10).OrderBy(_ => parentGateRandom.Next()).Take(3));
                question.text = string.Join("  ·  ", parentGateCode.Select(c => DigitWords[c - '0']));
                parentGateEntry = ""; Refresh();
            }
            void Refresh()
            {
                for (int i = 0; i < digits.Length; i++)
                {
                    digits[i].text = i < parentGateEntry.Length ? parentGateEntry[i].ToString() : "";
                    digits[i].parent.EnableInClassList("filled", i < parentGateEntry.Length);
                }
            }
            void Enter(int digit)
            {
                if (parentGateEntry.Length >= 3) return;
                parentGateEntry += digit.ToString(CultureInfo.InvariantCulture); Refresh();
                if (parentGateEntry.Length < 3) return;
                if (parentGateEntry == parentGateCode)
                {
                    CloseModal();
                    parentGateUntil = Time.realtimeSinceStartup + ParentGateWindow;
                    next();
                    return;
                }
                status.text = "Olmadı. Yeni sayıyı dene.";
                float[] shake = { -9, 9, -6, 6, -3, 0 };
                int frame = 0;
                slots.schedule.Execute(() => {
                    if (frame < shake.Length) slots.style.translate = new Translate(shake[frame], 0);
                    frame++;
                }).Every(50).Until(() => frame > shake.Length);
                slots.schedule.Execute(NewCode).StartingIn(420);
            }
        }

        private bool ShouldAskWhoIsPlaying => !playerChosen && store.Data.profiles.Count > 1;

        private void ShowWhoIsPlaying()
        {
            ResetPage("Kim oynuyor?", "", false);
            SetScreenLook("who-screen");
            backAction = () => Confirm("Bugünlük bu kadar mı?", "Derslerine kaldığın yerden devam edebilirsin.", "Uygulamadan çık", Application.Quit);
            var page = Box(body, "who-page"); page.name = "WhoIsPlaying";
            page.styleSheets.Add(Resources.Load<StyleSheet>("LearningApp/ChildIdentity"));
            Text(page, "Kim oynuyor?", "who-title");
            var hint = Box(page, "who-hint row");
            Icon(hint, "hand-fill", "who-hint-icon");
            Text(hint, "Kendi resmine dokun.", "who-subtitle");
            var grid = Box(page, "who-grid");
            var profiles = store.Data.profiles;
            for (int i = 0; i < profiles.Count; i++)
            {
                int index = i; var player = profiles[i];
                var tile = Button(grid, "", () => ChoosePlayer(index), "who-tile", "Player_" + i);
                tile.tooltip = player.name;
                tile.EnableInClassList("who-last", index == store.Data.activeProfile);
                tile.EnableInClassList("who-adult", player.adult);
                var face = Box(tile, "who-face");
                if (player.adult)
                    Text(face, string.IsNullOrEmpty(player.name) ? "?" : StringInfo.GetNextTextElement(player.name).ToUpperInvariant(), "who-initial");
                else
                {
                    var portrait = new Image { pickingMode = PickingMode.Ignore };
                    portrait.AddToClassList("who-portrait"); face.Add(portrait);
                    BindChildPortrait(portrait, player.avatar);
                }
                Text(tile, player.name, "who-name");
                var stars = Box(tile, "who-stars row");
                Icon(stars, "star-fill", "who-star");
                Text(stars, player.TotalStars.ToString(CultureInfo.InvariantCulture), "who-star-count");
            }
            if (HasVoice(WhoIsPlayingVoice)) Narrate(new[] { WhoIsPlayingVoice }, true, .3f);
        }

        private void ChoosePlayer(int index)
        {
            playerChosen = true;
            store.Data.activeProfile = index; Save();
            ShowTab(tab);
        }
    }
}
