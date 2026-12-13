using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Deprem.Learning
{
    public sealed partial class LearningAppController
    {
        private LearningQuizClient quiz;
        private VisualElement quizView;
        private Button quizBack, quizHome;
        private Label quizNotice, quizTimer;
        private string quizPage, quizMode, quizCategory, quizJoinCode;
        private bool returnedQuizRoom;

        private void OpenQuiz()
        {
            EnsureOnlineProfile();
            ResetPage("Arkadaşınla yarış", "", showNav: false);
            header.Q<Button>("ModeSwitch")?.RemoveFromHierarchy();
            quizBack = Button(header, "‹ Geri", BackFromQuiz, "secondary compact", "QuizBack");
            quizHome = Button(header, "", ExitQuizToGames, name: "QuizHome");
            LearningGameBridge.ConfigureHomeButton(quizHome);
            backAction = BackFromQuiz;
            if (quiz == null)
            {
                quiz = gameObject.AddComponent<LearningQuizClient>();
                quiz.Changed += OnQuizChanged;
            }
            quiz.UseEndpoint(online.Endpoint);
            quizPage = "home";
            quizMode = "auto";
            quizCategory = quizJoinCode = "";
            returnedQuizRoom = false;
            quizNotice = Text(body, "", "online-status");
            quizNotice.name = "QuizStatus";
            quizView = Box(body);
            RenderQuiz();
        }

        private void ClearQuizPage()
        {
            if (quizView == null) return;
            quizView = null;
            quizBack = quizHome = null;
            quizNotice = quizTimer = null;
            quiz?.Stop();
        }

        private void OnQuizChanged()
        {
            if (quizView?.panel == null) return;
            if (quiz.Room == null && returnedQuizRoom) quizPage = "home";
            returnedQuizRoom = quiz.Room != null;
            RenderQuiz();
        }

        private void RenderQuiz()
        {
            quizView.Clear();
            bool showBack = quiz.Room == null && quizPage != "home";
            quizBack.style.display = showBack ? DisplayStyle.Flex : DisplayStyle.None;
            quizHome.style.display = showBack ? DisplayStyle.None : DisplayStyle.Flex;
            quizTimer = null;
            quizNotice.text = quiz.Error ?? "";
            quizNotice.style.display = quiz.Error == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (quiz.Room != null) RenderQuizRoom(quiz.Room);
            else if (quizPage == "create") RenderQuizSetup();
            else if (quizPage == "join") RenderQuizJoin();
            else
            {
                var landing = Resources.Load<VisualTreeAsset>("LearningApp/QuizRoomLanding").Instantiate();
                quizView.Add(landing);
                landing.Q<Button>("QuizOpenRoom").clicked += () =>
                {
                    quizPage = "create";
                    RenderQuiz();
                    if (quiz.Categories.Length == 0) RequestQuiz(quiz.LoadCategories);
                };
                landing.Q<Button>("QuizJoinCode").clicked += () => { quizPage = "join"; RenderQuiz(); };
            }
        }

        private void RenderQuizSetup()
        {
            var form = Box(quizView, "card");
            Text(form, "Oda aç", "section-title");
            var modes = Box(form, "page-switch");
            var auto = Button(modes, "Yöneticisiz", () => ChooseQuizMode("auto"), "secondary", "QuizModeAuto");
            var hosted = Button(modes, "Yöneticiyle", () => ChooseQuizMode("hosted"), "secondary", "QuizModeHosted");
            auto.EnableInClassList("selected", quizMode == "auto");
            hosted.EnableInClassList("selected", quizMode == "hosted");
            Text(form, quizMode == "auto"
                ? "Hazır oyları tamamlanınca yarış kendiliğinden başlar."
                : "Hazır oyları tamamlanınca yönetici yarışı başlatır ve soruları ilerletir.", "small");
            if (quiz.Categories.Length == 0)
            {
                Button(form, "Kategorileri yükle", () => RequestQuiz(quiz.LoadCategories), "secondary", "QuizLoadCategories");
                return;
            }
            var categories = quiz.Categories;
            int selected = Math.Max(0, Array.FindIndex(categories, item => item.id == quizCategory));
            quizCategory = categories[selected].id;
            var picker = new DropdownField("Kategori", categories.Select(item => item.title).ToList(), selected) { name = "QuizCategory" };
            picker.RegisterValueChangedCallback(change =>
            {
                var category = categories.FirstOrDefault(item => item.title == change.newValue);
                if (category != null) quizCategory = category.id;
            });
            form.Add(picker);
            Button(form, "Odayı oluştur", () => RequestQuiz(() => quiz.Create(quizCategory, quizMode)), "green", "QuizCreate");
        }

        private void ChooseQuizMode(string mode)
        {
            if (quiz.Busy) return;
            quizMode = mode;
            RenderQuiz();
        }

        private void RenderQuizJoin()
        {
            var form = Box(quizView, "card");
            Text(form, "Koda katıl", "section-title");
            var field = new TextField("Oda kodu") { name = "QuizCode", maxLength = 12, value = quizJoinCode };
            form.Add(field);
            field.RegisterValueChangedCallback(change => quizJoinCode = change.newValue);
            Button(form, "Katıl", () =>
            {
                string code = quizJoinCode.Trim().Replace("-", "").Replace(" ", "").ToUpperInvariant();
                if (code.Length != 8 || code.Any(c => !"ABCDEFGHJKLMNPQRSTUVWXYZ23456789".Contains(c)))
                {
                    quizNotice.text = "Sekiz karakterli oda kodunu gir.";
                    quizNotice.style.display = DisplayStyle.Flex;
                    return;
                }
                RequestQuiz(() => quiz.Join(code));
            }, "green", "QuizJoin");
        }

        private void RenderQuizRoom(QuizRoom room)
        {
            var card = Box(quizView, "card");
            Text(card, room.category, "section-title");
            if (room.phase == "lobby" || room.phase == "countdown")
            {
                Text(card, DisplayOnlineCode(room.code), "online-code").name = "QuizRoomCode";
                Button(card, "Kodu kopyala", () => GUIUtility.systemCopyBuffer = room.code, "secondary compact", "QuizCopyCode");
                Text(card, room.players.Length + " oyuncu · " + room.votes + " / " + room.required + " hazır oyu", "small").name = "QuizVotes";
                if (room.phase == "countdown") quizTimer = Text(card, "", "online-countdown");
                else if (room.isHost)
                    Button(card, "Başlat", () => RequestQuiz(quiz.StartRace), "green", "QuizStart")
                        .SetEnabled(room.players.Length >= 2 && room.votes >= room.required);
                else
                    Button(card, room.selfReady ? "Hazır oyunu geri al" : "Hazırım", () => RequestQuiz(quiz.Ready), "green", "QuizReady");
                RenderQuizPlayers(card, room, true);
            }
            else if (room.phase == "finished")
            {
                Text(card, "Yarış tamamlandı", "title").name = "QuizFinished";
                RenderQuizPlayers(card, room, false);
            }
            else if (room.question?.choices is { Length: > 0 })
            {
                var question = room.question;
                bool revealed = room.phase == "review";
                Text(card, "Soru " + (room.questionIndex + 1) + " / " + room.questionCount, "small");
                if (room.deadline > 0) quizTimer = Text(card, "", "online-status");
                if (!string.IsNullOrEmpty(question.situation) && question.situation != question.prompt)
                    Text(card, question.situation, "paragraph");
                Text(card, question.prompt, "section-title").name = "QuizPrompt";
                for (int i = 0; i < question.choices.Length; i++)
                {
                    int choice = i;
                    string mark = (char)('A' + i) + " · ";
                    if (revealed && i == question.correct) mark = "✓  " + mark;
                    else if (i == room.selfChoice) mark = "•  " + mark;
                    var answer = Button(card, mark + question.choices[i],
                        () => RequestQuiz(() => quiz.Answer(room.questionIndex, choice)), "secondary quiz-answer", "QuizAnswer_" + i);
                    bool locked = room.isHost || revealed || room.selfChoice >= 0;
                    if (locked)
                    {
                        answer.pickingMode = PickingMode.Ignore;
                        answer.focusable = false;
                    }
                    if (revealed && i == question.correct) answer.AddToClassList("green");
                }
                if (revealed)
                {
                    Text(card, question.explanation, "paragraph");
                    if (room.isHost)
                        Button(card, room.questionIndex + 1 == room.questionCount ? "Sonucu göster" : "Sonraki soru",
                            () => RequestQuiz(quiz.Next), "green", "QuizNext");
                }
                else
                {
                    string caption = room.selfChoice >= 0 ? "Cevabın alındı." : room.answered + " / " + room.players.Length + " cevap";
                    Text(card, caption, "small").name = "QuizAnswerStatus";
                }
                RenderQuizPlayers(card, room, false);
            }
            Button(quizView, room.phase == "finished" && room.isHost ? "Odayı kapat" : "Odadan ayrıl",
                BackFromQuiz, "secondary", "QuizLeave");
            UpdateQuizTimer();
        }

        private void RenderQuizPlayers(VisualElement card, QuizRoom room, bool lobby)
        {
            foreach (var player in room.players)
            {
                var row = Box(card, "online-person row");
                Text(row, "Oyuncu " + player.number + (player.number == room.selfNumber ? " · Sen" : ""), "path-name grow");
                Text(row, lobby ? player.ready ? "Hazır" : "Bekliyor" : player.score + " puan", "small");
            }
        }

        private void RequestQuiz(Action send)
        {
            if (quiz.Busy) return;
            quizNotice.text = "Bağlanıyor…";
            quizNotice.style.display = DisplayStyle.Flex;
            send();
        }

        private void BackFromQuiz()
        {
            if (quiz.Room == null)
            {
                if (quizPage == "home") ShowTab("games");
                else
                {
                    quiz.Stop();
                    quizPage = "home";
                    RenderQuiz();
                }
                return;
            }
            LeaveQuizRoom(() =>
            {
                quizPage = "home";
                returnedQuizRoom = false;
                RenderQuiz();
            });
        }

        private void ExitQuizToGames()
        {
            if (quiz.Room == null) ShowTab("games");
            else LeaveQuizRoom(() => ShowTab("games"));
        }

        private void LeaveQuizRoom(Action onLeft)
        {
            void Leave() => quiz.Leave(onLeft);
            if (quiz.Room.phase == "finished") Leave();
            else Confirm("Odadan ayrılsın mı?", quiz.Room.isHost ? "Bağlantı varsa oda tüm oyuncular için kapanır." : "Bu odadan çıkarsın.", "Ayrıl", Leave);
        }

        private void UpdateQuizTimer()
        {
            if (quizTimer == null || quiz.Room == null) return;
            int seconds = quiz.SecondsLeft;
            if (quizTimer.userData is int last && last == seconds) return;
            quizTimer.userData = seconds;
            quizTimer.text = quiz.Room.phase == "countdown" ? seconds.ToString() : "Kalan süre · " + seconds + " sn";
        }
    }
}
