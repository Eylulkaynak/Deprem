using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Deprem.Learning.Tests
{
    public sealed class LearningReviewTests
    {
        [Test] public void TwoSpacedRecallsUseTheSameSkillAndASecondPrompt()
        {
            var catalog = LearningCatalog.Load();
            var profile = new LearningProfile();
            var question = catalog.Courses(false)[1].exercises[2];
            profile.RecordMistake(question.prompt, "yanlış", question.choices.Single(c => c.correct).label, question.id);
            var mistake = profile.mistakes.Single();
            Assert.That(profile.ReviewQuestions(catalog), Is.Empty);
            Assert.That(profile.ReviewQuestions(catalog, manual: true).Single().exercise, Is.SameAs(question));
            profile.CompleteCourse("child-0", DateTime.Today);
            profile.CompleteGame("adult:safe-choice", 2, 100, DateTime.Today);
            Assert.That(profile.ReviewQuestions(catalog), Is.Empty);
            profile.CompleteGame("child:safe-choice", 2, 100, DateTime.Today);
            Assert.That(profile.ReviewQuestions(catalog).Single().mistake, Is.SameAs(mistake));
            profile.AnswerReview(mistake, false);
            Assert.That(profile.ReviewQuestions(catalog), Is.Empty);
            profile.AnswerReview(mistake, true);
            Assert.That(profile.ReviewQuestions(catalog, manual: true), Is.Empty);
            profile.CompleteCourse("child-1", DateTime.Today);
            profile.CompleteCourse("child-2", DateTime.Today);
            Assert.That(profile.ReviewQuestions(catalog), Is.Empty);
            profile.CompleteCourse("child-3", DateTime.Today);
            var second = profile.ReviewQuestions(catalog).Single();
            Assert.That(second.exercise.skill, Is.EqualTo(question.skill));
            Assert.That(second.exercise.prompt, Is.Not.EqualTo(question.prompt));
            profile.AnswerReview(second.mistake, true);
            Assert.That(profile.ReviewQuestions(catalog, manual: true), Is.Empty);
            Assert.That(profile.mistakes.Single().count, Is.EqualTo(1));
            profile.RecordMistake(question.prompt, "yanlış", "doğru", question.id);
            Assert.That(profile.mistakes.Single().reviewWins, Is.Zero);
        }

        [Test] public void ReloadSeparatesProfilesModesAndOldQuizQuestionsWithTheSamePrompt()
        {
            var directory = Path.Combine(Path.GetTempPath(), "DepremLearningTests", Guid.NewGuid().ToString("N"));
            try
            {
                var catalog = LearningCatalog.Load();
                var store = new LearningProgress(Path.Combine(directory, "review.json"));
                var quiz = catalog.Levels(false).Single(l => l.type == "quiz").questions.Single(q => q.id == "safe-choice/q13");
                var p = store.Data.Active;
                p.mistakes.Add(new LearningMistake { question = quiz.prompt, correct = quiz.choices.Single(c => c.correct).label, mode = "child", count = 3 });
                p.mistakes.Add(new LearningMistake { question = "Arşivde eski soru", count = 2 });
                p.mistakes.Add(new LearningMistake { question = quiz.prompt, correct = "Eski ve belirsiz yanıt", mode = "child", count = 1 });
                store.RecoverMistakeModes(catalog);
                var legacy = p.ReviewQuestions(catalog).Single();
                Assert.That(legacy.exercise, Is.SameAs(quiz));
                p.dailyReview.Prepare(p, catalog.ChildDailyQuestions, DateTime.Today);
                Assert.That(p.dailyReview.cards.Select(c => c.sourceId).Distinct(), Is.EqualTo(new[] { quiz.id }));
                p.AnswerReview(legacy.mistake, true); p.MarkReviewOffered(); Assert.That(store.Save(), Is.True);
                var restored = new LearningProgress(store.SavePath);
                var saved = restored.Data.Active;
                Assert.That(saved.mistakes[0].questionId, Is.EqualTo(quiz.id));
                Assert.That(saved.mistakes[0].reviewWins, Is.EqualTo(1));
                Assert.That(saved.mistakes[2].questionId, Is.Null.Or.Empty);
                Assert.That(saved.CanOfferReview, Is.False);
                saved.adult = true;
                Assert.That(saved.ReviewQuestions(catalog, manual: true), Is.Empty);
                Assert.That(saved.CanOfferReview, Is.True);
                restored.AddProfile("Ece");
                Assert.That(restored.Data.Active.ReviewQuestions(catalog, manual: true), Is.Empty);
                saved.ResetLearning();
                Assert.That(saved.mistakes, Is.Empty); Assert.That(saved.childNextOffer, Is.Zero);
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        [TestCase(false)] [TestCase(true)]
        public void QuizUsesEveryUnseenCaseBeforeCycling(bool adult)
        {
            var quiz = LearningCatalog.Load().Levels(adult).Single(l => l.type == "quiz");
            var bank = quiz.questions;
            Assert.That(bank.Length, Is.GreaterThanOrEqualTo(80));
            Assert.That(quiz.questionCount, Is.EqualTo(6));
            Assert.That(bank.Select(q => (q.situation, q.prompt)).Distinct().Count(), Is.EqualTo(bank.Length));
            foreach (var q in bank)
            {
                Assert.That(q.situation, Is.Not.Null.And.Not.Empty, q.id);
                Assert.That(q.choices.Count(c => c.correct), Is.EqualTo(1), q.id);
                Assert.That(q.choices.Select(c => c.icon).Distinct().Count(), Is.EqualTo(3), q.id);
                Assert.That(bank.Any(other => other.skill == q.skill && other.situation != q.situation), Is.True, q.id);
            }
            var profile = JsonUtility.FromJson<LearningProfile>("{\"name\":\"Ece\"}");
            profile.Normalize();
            var shown = new System.Collections.Generic.HashSet<string>();
            var round = quiz.CreatePracticeQuiz();
            for (int i = 0; i < bank.Length; i++)
            {
                int slot = i % quiz.questionCount;
                if (slot == 0) round = quiz.CreatePracticeQuiz();
                var question = profile.QuizPractice(adult).Next(bank, round.questions);
                round.questions[slot] = question;
                Assert.That(shown.Add(question.id), Is.True, question.id);
                profile.QuizPractice(adult).Finish(question);
            }
            var recent = profile.QuizPractice(adult).seen.Skip(bank.Length - quiz.questionCount).ToArray();
            var next = profile.QuizPractice(adult).Next(bank, quiz.CreatePracticeQuiz().questions);
            Assert.That(recent, Does.Not.Contain(next.id));
            Assert.That(profile.QuizPractice(!adult).seen, Is.Empty);
        }

        [Test] public void MissesSurviveBetweenRoundsAndOnlyFreshScenariosResolveThem()
        {
            var quiz = LearningCatalog.Load().Levels(false).Single(l => l.type == "quiz");
            var bank = quiz.questions;
            var p = new LearningProfile();
            var first = bank.Single(q => q.id == "safe-choice/q1");
            p.childQuiz.Miss(first); p.childQuiz.Miss(first); p.childQuiz.Finish(first);
            p = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p)); p.Normalize();
            var practice = p.childQuiz;
            Assert.That(practice.retries.Single().remaining, Is.EqualTo(2));
            Assert.That(p.adultQuiz.retries, Is.Empty);
            var round = quiz.CreatePracticeQuiz().questions;
            LearningExercise Draw(int i) => round[i] = practice.Next(bank, round);
            var a = Draw(0); Assert.That(a.skill, Is.Not.EqualTo(first.skill));
            practice.Miss(a); practice.Finish(a);
            var b = Draw(1); Assert.That(b.skill, Is.Not.EqualTo(first.skill)); practice.Finish(b);
            var retry = Draw(2);
            Assert.That(retry.skill, Is.EqualTo(first.skill));
            Assert.That(retry.id, Is.Not.EqualTo(first.id)); Assert.That(retry.situation, Is.Not.EqualTo(first.situation));
            practice.Miss(retry); practice.Finish(retry);
            var retryA = Draw(3);
            Assert.That(retryA.skill, Is.EqualTo(a.skill)); Assert.That(retryA.situation, Is.Not.EqualTo(a.situation));
            practice.Finish(retryA);
            var c = Draw(4); Assert.That(c.skill, Is.Not.EqualTo(first.skill)); practice.Finish(c);
            var final = Draw(5);
            Assert.That(final.skill, Is.EqualTo(first.skill)); Assert.That(final.situation, Is.Not.EqualTo(retry.situation));
            practice.Finish(final); Assert.That(practice.retries, Is.Empty);
            p.ResetLearning(); Assert.That(p.childQuiz.seen, Is.Empty);
        }

        [TestCase("safe-choice/gece-cikis", "Vazo", "safe-choice/uc-aracla-aydinlatma")]
        [TestCase("safe-choice/gece-cikis", "Oyuncak", "safe-choice/canta-isik")]
        [TestCase("safe-choice/q6", "Görüntülü ara", "safe-choice/beklerken-kisa-mesaj")]
        [TestCase("safe-choice/q6", "Sürekli ara", "safe-choice/aramak-yerine-haber-ver")]
        [TestCase("safe-choice/planda-haber-verilecek-kisi", "Herkesi peş peşe aramak", "safe-choice/ailenin-irtibat-kisisi")]
        [TestCase("safe-choice/planda-haber-verilecek-kisi", "Görüntülü arama yaparım", "safe-choice/aileye-durum-mesaji", "safe-choice/bulusma-yolda-kisa-mesaj")]
        [TestCase("safe-choice/hepimizin-bildigi-bulusma-yeri", "Vitrin kenarı", "safe-choice/ailece-guvenli-bulusma-yeri")]
        [TestCase("safe-choice/hepimizin-bildigi-bulusma-yeri", "Balkon altı", "safe-choice/ayriysak-nerede-bulusuruz")]
        [TestCase("safe-choice/q1", "Pencereye koş", "safe-choice/indoor-cover-safety-window")]
        [TestCase("safe-choice/q1", "Asansöre bin", "safe-choice/indoor-cover-safety-lift")]
        [TestCase("safe-choice/okuldan-cikis", "Asansörle aşağı inerim", "safe-choice/stairs-safety-lift")]
        [TestCase("safe-choice/okuldan-cikis", "Balkona çıkarım", "safe-choice/stairs-safety-balcony")]
        [TestCase("safe-choice/q4", "Pencereye koş", "safe-choice/aftershock-safety-window")]
        [TestCase("safe-choice/q4", "Dolaba yaslan", "safe-choice/aftershock-safety-cabinet")]
        [TestCase("safe-choice/aracta-artci", "Hemen dışarı fırlarım", "safe-choice/vehicle-wait-safety-leaveCar")]
        [TestCase("safe-choice/aracta-artci", "Zıplarım", "safe-choice/vehicle-wait-safety-jump")]
        [TestCase("safe-choice/q10", "Vitrin kenarı", "safe-choice/open-space-safety-shopfront")]
        [TestCase("safe-choice/q10", "Balkon altı", "safe-choice/open-space-safety-belowBalcony")]
        [TestCase("safe-choice/q5", "Çakmak yak", "safe-choice/gas-alert-safety-lighter")]
        [TestCase("safe-choice/q5", "Düğmeye bas", "safe-choice/gas-alert-safety-switch")]
        [TestCase("safe-choice/kapida-gaz", "Kibrit yakarım", "safe-choice/gas-spark-safety-match")]
        [TestCase("safe-choice/kapida-gaz", "Düğmeye bas", "safe-choice/gas-spark-safety-switch")]
        [TestCase("safe-choice/q11", "Dokun", "safe-choice/wire-safety-touch")]
        [TestCase("safe-choice/q11", "Su dök", "safe-choice/wire-safety-water")]
        [TestCase("safe-choice/q8", "Toz kaldır", "safe-choice/signal-safety-dust")]
        [TestCase("safe-choice/q3", "Camdan sark", "safe-choice/signal-safety-lean")]
        [TestCase("safe-choice/sesini-duyur", "Sürekli bağır", "safe-choice/signal-safety-shout")]
        [TestCase("safe-choice/enkazda-toz", "Kollarımı sallarım", "safe-choice/dust-safety-wave")]
        [TestCase("safe-choice/enkazda-toz", "Sürekli bağır", "safe-choice/dust-safety-shout")]
        [TestCase("safe-choice/yarali-yaninda", "Su dök", "safe-choice/call-help-safety-water")]
        [TestCase("safe-choice/yarali-yaninda", "Panikle dışarı koşarım", "safe-choice/call-help-safety-panic")]
        [TestCase("safe-choice/bleeding-safety-wave", "Yaranın üzerine su dökerim", "safe-choice/bleeding-safety-water")]
        [TestCase("safe-choice/bleeding-safety-wave", "Onu kaldırmaya çalışırım", "safe-choice/bleeding-safety-lift")]
        [TestCase("safe-choice/avoid-moving-safety-panic", "Onu kaldırmaya çalışırım", "safe-choice/avoid-moving-safety-lift")]
        [TestCase("safe-choice/avoid-moving-safety-panic", "Sarsıp uyandırmaya çalışırım", "safe-choice/avoid-moving-safety-shake")]
        [TestCase("safe-choice/emergency-call-safety-chain", "Hemen herkese iletmek", "safe-choice/emergency-call-safety-broadcast")]
        [TestCase("safe-choice/emergency-call-safety-chain", "Sonra ararım", "safe-choice/emergency-call-safety-delay")]
        public void ShuffledQuizChoiceDrivesTheRetryAfterTwoOtherQuestions(string sourceId, string label, string targetId, string alternateId = null)
        {
            var bank = LearningCatalog.Load().ChildQuizQuestions;
            var source = bank.Single(q => q.id == sourceId).WithShuffledChoices(new System.Random(31));
            var wrong = source.choices.Single(c => c.label == label && !c.correct);
            var practice = new LearningQuizPractice();
            practice.Miss(source, wrong.practiceId); practice.Finish(source);
            var round = new LearningExercise[6]; round[0] = source;
            for (int i = 1; i <= 2; i++)
            {
                round[i] = practice.Next(bank, round);
                Assert.That(round[i].skill, Is.Not.EqualTo(source.skill));
                practice.Finish(round[i]);
            }
            practice = JsonUtility.FromJson<LearningQuizPractice>(JsonUtility.ToJson(practice)); practice.Normalize();
            Assert.That(practice.retries.Single().practiceId, Is.EqualTo(wrong.practiceId));
            var retry = practice.Next(bank, round);
            Assert.That(new[] { targetId, alternateId }, Does.Contain(retry.id));
            Assert.That(retry.retryFor, Does.Contain(wrong.practiceId));
            Assert.That(retry.skill, Is.EqualTo(source.skill));
            Assert.That(retry.id, Is.Not.EqualTo(source.id));
            Assert.That(retry.situation, Is.Not.EqualTo(source.situation));
            Assert.That(retry.choices.Count(c => c.correct), Is.EqualTo(1));
            if (label == "Vazo")
                Assert.That(retry.choices.Select(c => c.label), Is.EquivalentTo(new[] { "El feneri", "Düdük", "Radyo" }));
            practice.Finish(retry); Assert.That(practice.retries, Is.Empty);
        }

        [TestCase("safe-choice/q4")]
        [TestCase("safe-choice/q5")]
        [TestCase("safe-choice/q11")]
        [TestCase("safe-choice/q8")]
        [TestCase("safe-choice/bleeding-safety-wave")]
        [TestCase("safe-choice/avoid-moving-safety-panic")]
        [TestCase("safe-choice/emergency-call-safety-only-self")]
        [TestCase("safe-choice/arkadastan-gelen-soz")]
        [TestCase("safe-choice/ders-sirasinda-soylenti")]
        [TestCase("safe-choice/haber-duyuru-basladi")]
        [TestCase("safe-choice/haber-aranacak-kisi")]
        [TestCase("safe-choice/haber-kesin-diye-anlatma")]
        [TestCase("safe-choice/hatlar-yogunken-duyuru")]
        [TestCase("safe-choice/q2")]
        [TestCase("safe-choice/q7")]
        [TestCase("safe-choice/bulusma-esyalari-almaya-donus")]
        [TestCase("safe-choice/bulusma-kontrolu-bekleme")]
        [TestCase("safe-choice/bulusma-toplanma-isaretine-giderken")]
        public void BothWrongQuizChoicesReturnWithTwoInterveningQuestionsEvenAcrossRounds(string sourceId)
        {
            var bank = LearningCatalog.Load().ChildQuizQuestions;
            var source = bank.Single(q => q.id == sourceId).WithShuffledChoices(new System.Random(7));
            var choices = source.choices.Where(c => !c.correct).ToArray();
            var practice = new LearningQuizPractice();
            practice.Miss(source, choices[0].practiceId);
            practice.Miss(source, choices[0].practiceId);
            practice.Miss(source, choices[1].practiceId);
            practice.Finish(source);
            Assert.That(practice.retries.Count, Is.EqualTo(2));
            var round = new LearningExercise[6]; round[0] = source;
            for (int turn = 1; turn <= 6; turn++)
            {
                int slot = turn % round.Length;
                if (slot == 0) round = new LearningExercise[6];
                var q = round[slot] = practice.Next(bank, round);
                if (turn % 3 == 0)
                {
                    Assert.That(q.retryFor, Does.Contain(choices[turn / 3 - 1].practiceId));
                    Assert.That(q.situation, Is.Not.EqualTo(source.situation));
                    practice = JsonUtility.FromJson<LearningQuizPractice>(JsonUtility.ToJson(practice)); practice.Normalize();
                }
                else Assert.That(q.skill, Is.Not.EqualTo(source.skill));
                practice.Finish(q);
            }
            Assert.That(practice.retries, Is.Empty);
        }

        [TestCase("safe-choice/q5", "Düğmeye bas")]
        [TestCase("safe-choice/q11", "Su dök")]
        [TestCase("safe-choice/q8", "Toz kaldır")]
        [TestCase("safe-choice/yarali-yaninda", "Su dök")]
        [TestCase("safe-choice/arkadastan-gelen-soz", "Sürekli ara")]
        [TestCase("safe-choice/arkadastan-gelen-soz", "Hemen herkese iletmek")]
        [TestCase("safe-choice/dogrulanmamis-cagri", "Herkesi peş peşe aramak")]
        [TestCase("safe-choice/q2", "Balkona çık")]
        [TestCase("safe-choice/q7", "Binaya geri dön")]
        [TestCase("safe-choice/okuldan-haber", "Eşya almak için içeri girerim")]
        public void PendingQuizFromAnOlderSaveRecoversTheChildsActualAnswer(string sourceId, string label)
        {
            var bank = LearningCatalog.Load().ChildQuizQuestions;
            var source = bank.Single(q => q.id == sourceId);
            var missed = source.choices.Single(c => c.label == label);
            var profile = new LearningProfile();
            string correct = source.choices.Single(c => c.correct).label;
            profile.RecordMistake(source.prompt, source.choices.First(c => !c.correct && c != missed).label, correct, sourceId, true);
            profile.RecordMistake(source.prompt, label, correct, sourceId);
            profile.childQuiz.Miss(source);
            profile.childQuiz.Finish(source);
            profile = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(profile)); profile.Normalize();
            var practice = profile.childQuiz;
            var round = new LearningExercise[6]; round[0] = source;
            for (int i = 1; i <= 2; i++)
            {
                round[i] = practice.Next(bank, round, profile.mistakes);
                Assert.That(round[i].skill, Is.Not.EqualTo(source.skill));
                practice.Finish(round[i]);
            }
            var retry = practice.Next(bank, round, profile.mistakes);
            Assert.That(practice.retries.Single().practiceId, Is.EqualTo(missed.practiceId));
            Assert.That(retry.retryFor, Does.Contain(missed.practiceId));
            Assert.That(retry.situation, Is.Not.EqualTo(source.situation));
        }

        [TestCase("safe-choice/q2", "Balkona çık", "meeting/balcony")]
        [TestCase("safe-choice/okuldan-haber", "Eşya almak için içeri girerim", "meeting/return-inside")]
        public void PendingAssemblyMistakesKeepTheirOriginalChoiceAcrossAContentUpdate(string sourceId, string label, string previous)
        {
            var catalog = LearningCatalog.Load();
            var source = catalog.ChildQuizQuestions.Single(q => q.id == sourceId);
            var selected = source.choices.Single(c => c.label == label);
            string oldId = "daily-choice/" + previous;
            var p = new LearningProfile();
            Miss(p, source, selected);
            var record = p.mistakes.Single();
            record.pendingChoiceIds[0] = oldId;
            p.childQuiz.Miss(source, oldId);
            p.childQuiz.retries.Single().remaining = 0;
            p = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p)); p.Normalize();
            var next = p.childQuiz.Next(catalog.ChildQuizQuestions, new[] { source }, p.mistakes);
            Assert.That(next.retryFor, Does.Contain(selected.practiceId));
            p.dailyReview.Prepare(p, catalog.ChildDailyQuestions, new DateTime(2027, 2, 10));
            Assert.That(p.dailyReview.cards[0].questionId, Is.EqualTo(selected.practiceId));
            record = p.mistakes.Single();
            Assert.That(record.pendingChoiceIds, Is.EquivalentTo(new[] { selected.practiceId }));
            record.pendingChoiceIds.Clear();
            Assert.That(record.RestoreChoice(source), Is.False);
            Assert.That(record.pendingChoiceIds, Is.Empty);
        }

        [Test] public void AnUnfinishedDailyCanResumeItsFormerFamilyOrStreetScenario()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var family = bank.Single(q => q.id == "safe-choice/ayriysak-nerede-bulusuruz");
            var oldGroup = "daily-choice/family-plan/run-alone";
            Assert.That(family.retryFor, Does.Not.Contain(oldGroup));
            Assert.That(family.CanResumeDaily(oldGroup, family.reviewSituation), Is.True);
            var street = bank.Single(q => q.id == "safe-choice/open-space-safety-bridge");
            var saved = street.previousDailySituations.First();
            Assert.That(street.dailySituations, Does.Not.Contain(saved));
            Assert.That(street.CanResumeDaily("daily-choice/open-space/under-bridge", saved), Is.True);
            Assert.That(street.CanResumeDaily(oldGroup, saved), Is.False);
        }

        [Test] public void EachShelterExitAndAftershockChoiceHasADistinctVoicedQuizAndDailyFollowup() =>
            CheckVoicedFollowups("Çök, kapan, tutun", "Çökme", "Tutunma", "Korunma yeri", "Sınıfta korunma",
                "Baş ve enseyi koruma", "Merdivenle tahliye", "Sınıfla çıkış", "İtişmeden çıkma", "Artçı sarsıntı",
                "Hasarlı binadan uzak durma", "Asansörde korunma", "Cam ve moloz", "Araçta bekleme", "Açık alan seçimi");

        [Test] public void EachGasWireAndRescueChoiceHasADistinctVoicedQuizAndDailyFollowup() =>
            CheckVoicedFollowups("Gaz kokusunu bildirme", "Gaz ve kıvılcım", "Kopuk kablo", "Yerini sesle duyurma", "Tozdan korunma");

        [Test] public void EachFirstAidAndEmergencyCallChoiceHasADistinctVoicedQuizAndDailyFollowup() =>
            CheckVoicedFollowups("Güvenli yardım", "Yardım çağırma", "Yaralıyı koruma", "Kanamada ilk yardım", "112'yi arama");

        [Test] public void EachNewsAndRadioChoiceHasADistinctVoicedQuizAndDailyFollowup() =>
            CheckVoicedFollowups("Haberi doğrulama", "Radyodan haber alma");

        [Test] public void EachAssemblyAndReentryChoiceHasADistinctVoicedQuizAndDailyFollowup() =>
            CheckVoicedFollowups("Buluşma yeri", "Açık alan seçimi", "Hasarlı binadan uzak durma",
                "Düşen parçalardan korunma", "Ailece plan yapma");

        [TestCase("safe-choice/q7", "Yola otur", "meeting/wait-on-road")]
        [TestCase("safe-choice/q7", "Binaya geri dön", "meeting/return-inside")]
        [TestCase("safe-choice/q2", "Balkona çık", "meeting/go-to-balcony")]
        [TestCase("safe-choice/ayri-yerlerde", "Balkon altı", "meeting/balcony")]
        [TestCase("safe-choice/okuldan-haber", "Eşya almak için içeri girerim", "meeting/fetch-belongings")]
        [TestCase("child-13/q2", "Köprünün altında", "open-space/under-bridge")]
        [TestCase("child-44/q2", "Yanlış", "damaged-building/without-clearance")]
        [TestCase("child-46/q2", "Yanlış", "damaged-building/safety-afterReturn")]
        [TestCase("safe-choice/bulusma-toplanma-isaretine-giderken", "Toplanma alanı", "falling-debris/safety-meeting")]
        [TestCase("safe-choice/bulusma-toplanma-isaretine-giderken", "Açık ve boş alan", "falling-debris/safety-open")]
        public void ReunionAndReturnPracticeKeepsTheMeaningOfTheChosenAnswer(string id, string label, string decision)
        {
            var catalog = LearningCatalog.Load();
            var bank = catalog.ChildDailyQuestions;
            var source = bank.Single(q => q.id == id);
            var wrong = source.choices.Single(c => !c.correct && c.label == label);
            string target = "daily-choice/" + decision;
            Assert.That(wrong.practiceId, Is.EqualTo(target));
            var p = new LearningProfile();
            Miss(p, source, wrong);
            var day = new DateTime(2027, 2, 10);
            p.dailyReview.Prepare(p, bank, day);
            var card = p.dailyReview.cards[0];
            Assert.That(card.questionId, Is.EqualTo(target));
            var form = bank.Single(q => q.id == card.ContentId);
            Assert.That(form.retryFor, Does.Contain(target));
            var daily = p.dailyReview.Exercises(bank)[0];
            Assert.That(daily.situation, Is.Not.EqualTo(source.situation));
            Assert.That(daily.choices.Length, Is.EqualTo(2));
            Assert.That(daily.choices.Single(c => !c.correct).practiceId, Is.EqualTo(target));
            var voice = LearningNarrationCatalog.Load().entries.Select(e => e.text).ToHashSet();
            var art = catalog.art.ToDictionary(a => a.key, a => a.resource);
            Assert.That(daily.choices.Select(c => c.label).Append(daily.prompt).Append(daily.situation).All(voice.Contains), Is.True);
            foreach (var c in daily.choices) Assert.That(Resources.Load<Texture2D>(art[c.icon]), Is.Not.Null);
            p.dailyReview.Answer(p, day, 0, false, target);
            p.dailyReview.Prepare(p, bank, day.AddDays(1));
            Assert.That(p.dailyReview.cards[0].questionId, Is.EqualTo(target));
            Assert.That(p.dailyReview.cards[0].situation, Is.Not.EqualTo(daily.situation));
        }

        [TestCase("child-52/q2", "Yanlış", "ignore-bulletin")]
        [TestCase("child-51/q2", "Doğru", "forward-rumour")]
        [TestCase("child-52/q1", "Kulaktan duyma söylentilerden", "check-source")]
        [TestCase("child-52/q1", "Hiç kimse", "ask-a-grownup")]
        [TestCase("child-14/q2", "Telefon hatlarını sürekli aramayla meşgul etmek", "keep-lines-free")]
        [TestCase("child-14/q3", "Panikle dışarı koşarım", "run-on-rumour")]
        [TestCase("safe-choice/arkadastan-gelen-soz", "Sürekli ara", "repeat-call")]
        [TestCase("safe-choice/dogrulanmamis-cagri", "Herkesi peş peşe aramak", "verify-a-report")]
        [TestCase("safe-choice/haber-duyuru-basladi", "Korkup herkese hemen söylerim", "alarmed-friend")]
        [TestCase("safe-choice/haber-kesin-diye-anlatma", "Yeni büyük deprem olacak", "prediction")]
        public void SelectedNewsAnswerOpensAnIllustratedSpokenPracticeForThatDecision(string id, string label, string decision)
        {
            var catalog = LearningCatalog.Load();
            var bank = catalog.ChildDailyQuestions;
            var source = bank.Single(q => q.id == id);
            var profile = new LearningProfile();
            var wrong = source.choices.Single(c => c.label == label && !c.correct);
            string practice = "daily-choice/verify-info/" + decision;
            Assert.That(wrong.practiceId, Is.EqualTo(practice));
            Miss(profile, source, wrong);
            profile.dailyReview.Prepare(profile, bank, new DateTime(2027, 5, 3));
            var card = profile.dailyReview.cards.First();
            Assert.That(card.questionId, Is.EqualTo(practice));
            var forms = catalog.ChildQuizQuestions.Where(q => q.retryFor?.Contains(practice) == true).ToArray();
            Assert.That(forms.Select(q => q.id), Does.Contain(card.ContentId));
            Assert.That(forms.Length, Is.GreaterThanOrEqualTo(2));
            var quizScenes = forms.SelectMany(f => new[] { f.situation, f.reviewSituation }).ToArray();
            Assert.That(bank.Single(q => q.id == practice).DailyScenarios().Intersect(quizScenes), Is.Empty);
            var voice = LearningNarrationCatalog.Load().entries.Select(e => e.text).ToHashSet();
            var art = catalog.art.ToDictionary(a => a.key, a => a.resource);
            foreach (var form in forms)
            {
                Assert.That(form.choices.Length, Is.EqualTo(3));
                Assert.That(form.dailySituations.Intersect(quizScenes), Is.Empty);
                var daily = form.ForDaily(form.dailySituations.First(), 3);
                Assert.That(daily.choices.Length, Is.EqualTo(2));
                Assert.That(daily.choices.Single(c => !c.correct).practiceId, Is.EqualTo(practice));
                Assert.That(daily.choices.Select(c => c.label).Append(daily.prompt).Append(daily.situation).All(voice.Contains), Is.True, form.id);
                foreach (var c in daily.choices.Concat(form.choices))
                    Assert.That(Resources.Load<Texture2D>(art[c.icon]), Is.Not.Null, form.id + " / " + c.label);
            }
        }

        [TestCase("Hiç kimse", "ask-a-grownup")]
        [TestCase("Kulaktan duyma söylentilerden", "check-source")]
        public void NewsMistakeSavedBeforeQuestionIdsStillFindsTheSelectedAnswer(string label, string decision)
        {
            var catalog = LearningCatalog.Load();
            var profile = new LearningProfile();
            profile.RecordMistake("Deprem haberlerini nereden öğrenmelisin?", label, "AFAD ve radyodan");
            var source = profile.ReviewQuestions(catalog, manual: true).Single().exercise;
            Assert.That(source.choices.Single(c => !c.correct && c.label == label).practiceId,
                Is.EqualTo("daily-choice/verify-info/" + decision));
        }

        [TestCase("haber-duyuru-basladi", "Evde ", "scene-news")]
        [TestCase("haber-duyuru-basladi", "Sınıfta ", "scene-school")]
        [TestCase("haber-ilet-tusu", "Toplanma alanında ", "scene-outdoors")]
        [TestCase("haber-sinifta-soz", "Artçı bitti. Sınıfta ", "scene-school")]
        [TestCase("bulusma-aileyi-iceride-arama", "Buluşma noktasında beklerken bir mesaj gördün.", "scene-assembly")]
        [TestCase("bulusma-esyalari-almaya-donus", "Toplanma alanında bir mesaj gördün.", "scene-assembly")]
        [TestCase("bulusma-kontrolu-bekleme", "Çatlamış, hasarlı bir bina gördün.", "scene-damaged-house")]
        public void ScenariosUseTheirIllustratedSetting(string id, string opening, string scene)
        {
            var catalog = LearningCatalog.Load();
            var q = catalog.ChildQuizQuestions.Single(item => item.id == "safe-choice/" + id);
            var settings = q.DailyScenarios().Where(s => s.StartsWith(opening, StringComparison.Ordinal)).ToArray();
            Assert.That(settings, Is.Not.Empty);
            foreach (var setting in settings)
                Assert.That(catalog.ReviewSceneFor(q.ForDaily(setting, 1)), Is.EqualTo(scene));
        }

        [TestCase("only-self")]
        [TestCase("rumor")]
        public void ReportsTo112DescribeTheActualPlaceAndPersonInEverySetting(string mistake)
        {
            var reports = LearningCatalog.Load().ChildQuizQuestions
                .Where(q => q.retryFor?.Contains("daily-choice/emergency-call/safety-" + mistake) == true).ToArray();
            var places = new System.Collections.Generic.HashSet<string>();
            foreach (var q in reports)
            {
                Assert.That(q.prompt, Is.EqualTo("112'ye ne dersin?"));
                var reply = q.choices.Single(c => c.correct).label;
                const string injury = " yaralı biri var ve kımıldayamıyor.";
                Assert.That(reply, Does.EndWith(injury));
                Assert.That(q.choices.Length, Is.EqualTo(3));
                Assert.That(q.dailyChoices.Length, Is.EqualTo(2));
                Assert.That(q.dailyChoices.Single(c => !c.correct).practiceId, Is.EqualTo("daily-choice/emergency-call/safety-" + mistake));
                string place = reply.Substring(0, reply.Length - injury.Length);
                places.Add(place);
                foreach (var scene in q.DailyScenarios().Append(q.situation))
                {
                    Assert.That(scene, Does.Contain(place).IgnoreCase, q.id);
                    Assert.That(scene, Does.Contain("ağır yaralı").IgnoreCase, q.id);
                    Assert.That(q.ForDaily(scene, 5).choices.Single(c => c.correct).label, Is.EqualTo(reply));
                }
            }
            Assert.That(places.Count, Is.GreaterThanOrEqualTo(2));
        }

        [TestCase("child-16/q3", "daily-choice/avoid-moving/safety-shake")]
        [TestCase("child-54/q2", "daily-choice/safe-help/safety-load")]
        public void FirstAidLessonTrueFalseMistakesKeepTheirMeaningInDailyPractice(string id, string mistake)
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var source = bank.Single(q => q.id == id);
            var p = new LearningProfile();
            var wrong = source.choices.Single(c => c.label == "Doğru" && !c.correct);
            Miss(p, source, wrong);
            p.dailyReview.Prepare(p, bank, new DateTime(2027, 3, 14));
            Assert.That(p.dailyReview.cards.First().questionId, Is.EqualTo(mistake));
            Assert.That(bank.Single(q => q.id == p.dailyReview.cards.First().ContentId).retryFor, Does.Contain(mistake));
        }

        [Test] public void IllustratedHazardChoicesShowTheNamedActionInItsSetting()
        {
            var catalog = LearningCatalog.Load();
            var resources = catalog.art.ToDictionary(a => a.key, a => a.resource);
            var bank = catalog.ChildDailyQuestions;
            void Check(string skill, string label, string icon)
            {
                var illustrated = bank.Where(q => q.skill == skill)
                    .SelectMany(q => q.choices.Concat(q.dailyChoices ?? Array.Empty<LearningChoice>()))
                    .Where(c => c.label == label && !string.IsNullOrEmpty(c.icon)).ToArray();
                Assert.That(illustrated, Is.Not.Empty, skill + " / " + label);
                Assert.That(illustrated.Select(c => c.icon).Distinct(), Is.EqualTo(new[] { icon }), skill + " / " + label);
                Assert.That(Resources.Load<Texture2D>(resources[icon]), Is.Not.Null, resources[icon]);
            }
            Check("Gaz ve kıvılcım", "Kibrit yakarım", "quiz-wooden-match");
            Check("Gaz kokusunu bildirme", "Dokunmadan uzaklaşırım", "sequence-safe-exit");
            Check("Kopuk kablo", "Zıpla", "quiz-hop");
            Check("Kopuk kablo", "Elektrik direğine tutun", "quiz-hold-pole");
            Check("Yerini sesle duyurma", "Kollarımı sallarım", "quiz-wave-arms");
            Check("Tozdan korunma", "Ağzımı bezle kapatırım", "quiz-cover-nose-mouth");
            Check("Asansörde korunma", "Zıpla", "quiz-jump-inside");
            Check("Yaralıyı koruma", "Onu kaldırmaya çalışırım", "quiz-aid-lift");
            Check("Yaralıyı koruma", "Sarsıp uyandırmaya çalışırım", "quiz-aid-shake");
            Check("Güvenli yardım", "Onu kaldırmaya çalışırım", "quiz-aid-heavy-box");
            Check("Kanamada ilk yardım", "Temiz bezle bastırırım", "quiz-aid-cloth");
            Check("112'yi arama", "Sonra ararım", "quiz-aid-delay");
        }

        [Test] public void RescueReviewUsesTheRubbleSceneWhenTheStoryPlacesTheChildUnderDebris()
        {
            var catalog = LearningCatalog.Load();
            var bank = catalog.ChildDailyQuestions.Where(q => q.skill == "Yerini sesle duyurma" || q.skill == "Tozdan korunma");
            var scenes = bank.SelectMany(q => q.DailyScenarios().Select(scene => (q, scene)))
                .Where(x => x.scene.IndexOf("enkaz altında kaldın", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    x.scene.StartsWith("Sıkışıp kaldığında ", StringComparison.Ordinal)).ToArray();
            Assert.That(scenes, Is.Not.Empty);
            foreach (var (q, scene) in scenes)
                Assert.That(catalog.ReviewSceneFor(q.ForDaily(scene, 1)), Is.EqualTo("scene-rescue"), scene);
            const string packing = "Ailece acil durum çantası hazırlıyorsunuz.";
            var gear = bank.First(q => q.skill == "Yerini sesle duyurma" && q.DailyScenarios().Contains(packing));
            Assert.That(catalog.ReviewSceneFor(gear.ForDaily(packing, 1)), Is.EqualTo("scene-bag"));
            Assert.That(Resources.Load<Texture2D>("LearningApp/ReviewScenes/Enkaz"), Is.Not.Null);
            var rescue = bank.Single(q => q.id == "safe-choice/signal-safety-shout");
            var solution = rescue.choices.Single(c => c.correct).label;
            Assert.That(rescue.DailyScenarios().All(scene => scene.IndexOf(solution, StringComparison.OrdinalIgnoreCase) < 0), Is.True);
        }

        private static void CheckVoicedFollowups(params string[] skills)
        {
            var catalog = LearningCatalog.Load();
            var quiz = catalog.ChildQuizQuestions;
            var bank = catalog.ChildDailyQuestions;
            var voice = LearningNarrationCatalog.Load().entries.Select(e => e.text).ToHashSet();
            var day = new DateTime(2027, 4, 4);
            foreach (string skill in skills)
            {
                Assert.That(quiz.Any(q => q.skill == skill), Is.True, skill);
                foreach (var source in quiz.Where(q => q.skill == skill))
                {
                    var siblings = new System.Collections.Generic.HashSet<string>();
                    foreach (var wrong in source.choices.Where(c => !c.correct))
                    {
                        var forms = quiz.Where(q => q.id != source.id && q.skill == skill && q.retryFor?.Contains(wrong.practiceId) == true).ToArray();
                        string label = source.id + " / " + wrong.label;
                        Assert.That(forms, Is.Not.Empty, label);
                        Assert.That(forms.All(f => siblings.Add(f.id)), Is.True, label);
                        foreach (var f in forms)
                            Assert.That(f.DailyScenarios().Append(f.prompt).Concat(f.choices.Select(c => c.label))
                                .Concat(f.choices.Where(c => !c.correct).Select(c => c.feedback)).All(voice.Contains), Is.True, f.id);
                        var p = new LearningProfile();
                        if (source.id == "safe-choice/q1" || source.id == "safe-choice/q5" || source.id == "safe-choice/q11")
                            p.RecordMistake(source.prompt, wrong.label, source.choices.Single(c => c.correct).label, source.id);
                        else Miss(p, source, wrong);
                        p.dailyReview.Prepare(p, bank, day);
                        var card = p.dailyReview.cards.First();
                        Assert.That(card.questionId, Is.EqualTo(wrong.practiceId), label);
                        var dailyForm = bank.Single(f => f.id == card.ContentId);
                        Assert.That(dailyForm.id, Is.Not.EqualTo(source.id), label);
                        Assert.That(dailyForm.retryFor, Does.Contain(wrong.practiceId), label);
                        var shown = p.dailyReview.Exercises(bank).First();
                        Assert.That(shown.situation, Is.Not.EqualTo(source.situation), label);
                        Assert.That(dailyForm.situation, Is.Not.EqualTo(shown.situation), label);
                        var missed = shown.choices.First(c => !c.correct);
                        p.dailyReview.Answer(p, day, 0, false, missed.practiceId);
                        p = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p)); p.Normalize();
                        p.dailyReview.Prepare(p, bank, day.AddDays(1));
                        Assert.That(p.dailyReview.cards[0].questionId, Is.EqualTo(missed.practiceId), label);
                        Assert.That(p.dailyReview.cards[0].situation, Is.Not.EqualTo(shown.situation), label);
                    }
                }
            }
        }

        [Test] public void AnAlreadySeenMatchingQuizCardUsesANewSettingWhenTheRetryComesDue()
        {
            var bank = LearningCatalog.Load().ChildQuizQuestions;
            var source = bank.Single(q => q.id == "safe-choice/q4");
            var target = bank.Single(q => q.id == "safe-choice/aftershock-safety-cabinet");
            var practice = new LearningQuizPractice();
            var round = new LearningExercise[6]; round[0] = target; round[1] = source;
            practice.Miss(source, source.choices.Single(c => c.label == "Dolaba yaslan").practiceId);
            practice.Finish(source);
            for (int i = 2; i < 4; i++) { round[i] = practice.Next(bank, round); practice.Finish(round[i]); }
            var recall = practice.Next(bank, round);
            Assert.That(recall.id, Is.EqualTo(target.id));
            Assert.That(round.Where(q => q != null).Select(q => q.situation), Does.Not.Contain(recall.situation));
            practice.Finish(recall); Assert.That(practice.retries, Is.Empty);
        }

        private static void Miss(LearningProfile profile, LearningExercise question)
        {
            Miss(profile, question, question.choices.First(c => !c.correct));
        }

        private static void Miss(LearningProfile profile, LearningExercise question, LearningChoice selected)
        {
            profile.RecordMistake(question, selected);
        }

        [Test] public void EveryDailySummaryTopicHasItsOwnPlayableNisaReminder()
        {
            var catalog = LearningCatalog.Load();
            var topics = catalog.dailySummaryLines;
            Assert.That(topics.Select(t => t.skill), Is.EquivalentTo(catalog.ChildDailyQuestions.Select(q => q.skill).Distinct()));
            Assert.That(topics.Select(t => t.text).Distinct().Count(), Is.EqualTo(topics.Length));
            var voices = LearningNarrationCatalog.Load().entries.ToDictionary(e => e.text);
            var sheet = Resources.Load<VisualTreeAsset>("LearningApp/DailySummary").Instantiate();
            var headings = sheet.Query<Label>("Heading").ToList().Select(label => label.text);
            foreach (var line in topics.Select(t => t.text).Concat(headings).Append("Bu bölümü tamamladın."))
            {
                Assert.That(voices.TryGetValue(line, out var entry), Is.True, line);
                Assert.That(entry.spoken, Is.EqualTo(line));
                Assert.That(Resources.Load<AudioClip>(entry.resource)?.length, Is.GreaterThan(.2f), line);
            }
        }

        [TestCase(true, true)] [TestCase(false, true)] [TestCase(true, false)] [TestCase(false, false)]
        public void SavedSummaryGroupsEachSkillOnceAndMatchesTomorrowsLesson(bool repeatedCorrect, bool otherCorrect)
        {
            var catalog = LearningCatalog.Load(); var bank = catalog.ChildDailyQuestions;
            var p = new LearningProfile(); var daily = p.dailyReview;
            var day = new DateTime(2027, 3, 31);
            Miss(p, bank.Single(q => q.id == "child-1/q3"));
            Miss(p, bank.Single(q => q.id == "safe-choice/q2"));
            daily.Prepare(p, bank, day);
            var shown = daily.Exercises(bank);
            var repeated = shown.GroupBy(q => q.skill).Single(g => g.Count() == 2).Key;
            var other = shown.First(q => q.skill != repeated).skill;
            int firstRepeated = Array.FindIndex(shown, q => q.skill == repeated);
            for (int i = 0; i < shown.Length; i++)
            {
                bool correct = shown[i].skill == other ? otherCorrect : repeatedCorrect || i != firstRepeated;
                daily.Answer(p, day, i, correct);
            }
            p = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p)); p.Normalize(); daily = p.dailyReview;
            string frozen = JsonUtility.ToJson(daily);
            var results = daily.TopicResults(bank).ToDictionary(t => t.skill, t => t.recalled);
            Assert.That(results.Count, Is.EqualTo(2));
            Assert.That(results[repeated], Is.EqualTo(repeatedCorrect));
            Assert.That(results[other], Is.EqualTo(otherCorrect));
            Assert.That(JsonUtility.ToJson(daily), Is.EqualTo(frozen));
            daily.Prepare(p, bank, day.AddDays(1));
            Assert.That(daily.Exercises(bank).Select(q => q.skill).Distinct(), Is.EquivalentTo(results.Where(t => !t.Value).Select(t => t.Key)));
        }

        [Test] public void DailyUsesOnlyThisChildsMistakesAndRotatesWeakTopics()
        {
            var catalog = LearningCatalog.Load();
            var bank = catalog.ChildDailyQuestions;
            var profile = JsonUtility.FromJson<LearningProfile>("{\"name\":\"Ece\"}");
            profile.Normalize();
            var daily = profile.dailyReview;
            var day = new DateTime(2026, 12, 30);
            var topics = catalog.ChildQuizQuestions.GroupBy(q => q.skill).Take(5).Select(g => g.First()).ToArray();
            profile.adult = true; Miss(profile, topics[4]);
            Assert.That(daily.Prepare(profile, bank, day), Is.False);
            profile.adult = false;
            profile.mistakes.Add(new LearningMistake { question = "Eski soru", mode = "child" });
            Assert.That(daily.Prepare(profile, bank, day), Is.False);
            foreach (var q in topics.Take(4)) Miss(profile, q);
            Miss(profile, topics[2]);
            profile.mistakes.Single(m => m.mode == "child" && m.questionId == topics[3].id).reviewWins = 2;
            Assert.That(daily.Prepare(profile, bank, day), Is.True);
            Assert.That(daily.cards.Select(c => c.sourceId), Is.EquivalentTo(topics.Take(3).Select(q => q.id)));
            Assert.That(daily.cards[0].sourceId, Is.EqualTo(topics[2].id));
            string frozen = JsonUtility.ToJson(daily);
            Miss(profile, topics[4]);
            Assert.That(daily.Prepare(profile, bank, day.AddHours(23)), Is.False);
            Assert.That(JsonUtility.ToJson(daily), Is.EqualTo(frozen));
            Assert.That(daily.Prepare(profile, bank, day.AddDays(1)), Is.True);
            Assert.That(daily.cards[0].sourceId, Is.EqualTo(topics[4].id));
            Assert.That(daily.cards.Any(c => c.sourceId == topics[3].id), Is.False);
        }

        [Test] public void EveryLessonAndQuizTopicHasFreshRecordedScenariosOnConsecutiveDays()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var recorded = LearningNarrationCatalog.Load().entries.Select(e => e.text).ToHashSet();
            var topics = bank.GroupBy(q => q.skill).ToArray();
            Assert.That(topics.Length, Is.GreaterThanOrEqualTo(45));
            foreach (var topic in topics)
            {
                var profile = new LearningProfile();
                var source = topic.First();
                Miss(profile, source);
                var daily = profile.dailyReview;
                var previous = Array.Empty<string>();
                // Yesterday's three settings may even have come from other, overlapping topics.
                var options = topic.Where(q => !q.IsChoicePractice).SelectMany(q => q.DailyScenarios().Select(scene => (q.id, scene))).ToArray();
                var settings = options.Select(o => o.scene).Distinct().ToArray();
                var originals = topic.Select(q => settings.Where(q.UsesScenario).ToArray())
                    .GroupBy(scenes => string.Join("\n", scenes)).Select(group => group.First());
                foreach (var original in originals)
                {
                    var eligible = options.Where(o => !original.Contains(o.scene)).ToArray();
                    Assert.That(eligible, Is.Not.Empty, topic.Key);
                    foreach (var first in eligible.Distinct())
                    {
                        // Four other settings on different cards guarantee a partner after any three were used yesterday.
                        var alternatives = eligible.Where(next => next.id != first.id && next.scene != first.scene)
                            .Select(next => next.scene).Distinct().Take(4);
                        Assert.That(alternatives.Count(), Is.EqualTo(4), topic.Key + " / " + first.id + " / " + first.scene);
                    }
                }
                for (int i = 0; i < 12; i++)
                {
                    var day = new DateTime(2026, 12, 25).AddDays(i);
                    Assert.That(daily.Prepare(profile, bank, day), Is.True);
                    var exercises = daily.Exercises(bank);
                    Assert.That(exercises.Length, Is.InRange(2, 3), topic.Key);
                    Assert.That(exercises.All(q => q.skill == topic.Key && recorded.Contains(q.situation)), Is.True, topic.Key);
                    Assert.That(exercises.Select(q => q.id).Distinct().Count(), Is.EqualTo(exercises.Length), topic.Key);
                    var scenes = exercises.Select(q => q.situation).ToArray();
                    Assert.That(scenes.Any(source.UsesScenario), Is.False);
                    Assert.That(scenes.Distinct().Count(), Is.EqualTo(scenes.Length));
                    Assert.That(scenes.Intersect(previous), Is.Empty, topic.Key + " / " + day);
                    previous = scenes;
                    for (int index = 0; index < exercises.Length; index++)
                    {
                        var original = topic.Single(q => q.id == daily.cards[index].ContentId);
                        Assert.That(original.DailyScenarios(), Does.Contain(scenes[index]));
                        var authored = original.dailyChoices?.Length > 0 ? original.dailyChoices : original.choices;
                        Assert.That(exercises[index].choices, Is.EquivalentTo(authored));
                        Assert.That(exercises[index].choices.Count(c => c.correct), Is.EqualTo(1));
                        Assert.That(recorded.Contains(exercises[index].prompt) && exercises[index].choices.All(c => recorded.Contains(c.label)), Is.True);
                        Assert.That(daily.Answer(profile, day, index, index != 0), Is.True);
                    }
                }
                Assert.That(profile.streak, Is.EqualTo(12));
                Assert.That(profile.todayActivities, Is.EqualTo(1));
            }
        }

        [Test] public void AnyChildQuestionCanStartPracticeWithADifferentSetting()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            Assert.That(bank.Select(q => q.id).Distinct().Count(), Is.EqualTo(bank.Length));
            Assert.That(bank.Count(q => !q.IsQuizQuestion && !q.IsChoicePractice), Is.GreaterThanOrEqualTo(189));
            var shelf = bank.Single(q => q.id == "child-24/q2");
            var originalText = JsonUtility.ToJson(shelf);
            var practice = shelf.ForDaily(shelf.DailyScenarios().First(), 24);
            Assert.That(shelf.choices.Single(c => c.correct).label, Is.EqualTo("Yanlış"));
            Assert.That(practice.choices.Single(c => c.correct).label, Is.EqualTo("Doğru"));
            Assert.That(JsonUtility.ToJson(shelf), Is.EqualTo(originalText));
            foreach (var original in bank.Where(q => !q.IsChoicePractice))
            {
                var p = new LearningProfile();
                Miss(p, original);
                Assert.That(p.dailyReview.Prepare(p, bank, DateTime.Today), Is.True, original.id);
                var cards = p.dailyReview.Exercises(bank);
                Assert.That(cards.Length, Is.InRange(2, 3), original.id);
                Assert.That(cards.All(q => q.skill == original.skill && !string.IsNullOrEmpty(q.situation) &&
                    q.situation != original.situation && !original.prompt.StartsWith(q.situation + " ", StringComparison.Ordinal)), Is.True, original.id);
            }
        }

        [Test] public void EveryTargetedWrongOptionLeadsToItsOwnVoicedPractice()
        {
            var catalog = LearningCatalog.Load(); var bank = catalog.ChildDailyQuestions;
            var ordinary = bank.Where(q => !q.IsChoicePractice && q.choices.Any(c => !string.IsNullOrEmpty(c.practiceId))).ToArray();
            Assert.That(ordinary.Count(q => q.IsQuizQuestion), Is.GreaterThanOrEqualTo(29));
            Assert.That(ordinary.Count(q => !q.IsQuizQuestion), Is.GreaterThanOrEqualTo(74));
            var byId = catalog.choicePractice.ToDictionary(q => q.id);
            foreach (var target in byId.Values)
            {
                var sources = bank.Where(q => !q.IsChoicePractice && q.skill == target.skill).ToArray();
                Assert.That(target.dailySituations.Distinct().Count(scene => !sources.Any(q => q.UsesScenario(scene))),
                    Is.GreaterThanOrEqualTo(6), target.id);
            }
            var day = new DateTime(2027, 3, 3);
            foreach (var source in ordinary)
                foreach (var choices in new[] { source.choices, source.dailyChoices }.Where(a => a?.Length > 0))
                {
                    Assert.That(choices.Single(c => c.correct).practiceId, Is.Null.Or.Empty, source.id);
                    var targets = choices.Where(c => !c.correct).Select(c => byId[c.practiceId]).ToArray();
                    Assert.That(targets.Distinct().Count(), Is.EqualTo(targets.Length), source.id);
                    foreach (var wrong in choices.Where(c => !c.correct))
                    {
                        var expected = byId[wrong.practiceId];
                        Assert.That(expected.dailySituations.Intersect(targets.Where(other => other != expected)
                            .SelectMany(other => other.dailySituations)), Is.Empty, source.id + "/" + wrong.label);
                        var p = new LearningProfile();
                        Miss(p, source, wrong);
                        p.dailyReview.Prepare(p, bank, day);
                        var first = p.dailyReview.Exercises(bank)[0];
                        Assert.That(first.id, Is.EqualTo(expected.id), source.id + "/" + wrong.label);
                        Assert.That(first.skill, Is.EqualTo(source.skill));
                        Assert.That(source.UsesScenario(first.situation), Is.False);
                        var card = p.dailyReview.cards[0];
                        if (card.ContentId == card.questionId)
                            Assert.That(first.choices.Single(c => !c.correct).practiceId, Is.EqualTo(expected.id));
                        else
                        {
                            Assert.That(bank.Single(q => q.id == card.ContentId).retryFor, Does.Contain(expected.id));
                            Assert.That(first.choices.Where(c => !c.correct).All(c =>
                                byId.TryGetValue(c.practiceId, out var next) && next.skill == source.skill), Is.True);
                        }
                    }
                }
            Assert.That(catalog.Questions(true).Concat(catalog.Questions(false)).Any(q => q.IsChoicePractice), Is.False);
            Assert.That(catalog.Questions(true).SelectMany(q => q.choices).Any(c => !string.IsNullOrEmpty(c.practiceId)), Is.False);
        }

        [Test] public void TwoMistakesOnOneShuffledQuestionSurviveReloadAndChangeOnlyTheUnopenedDeck()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var q = bank.Single(e => e.id == "child-1/q2").WithShuffledChoices(new System.Random(7));
            var calls = q.choices.Single(c => c.label == "Herkesi peş peşe aramak");
            var place = q.choices.Single(c => c.label == "Toplanma yerini olaydan sonra seçmek");
            var p = new LearningProfile(); var day = DateTime.Today;
            // A pre-feature save has only the shuffled answer's label.
            p.RecordMistake(q.prompt, calls.label, q.choices.Single(c => c.correct).label, q.id);
            var beforeOpening = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p));
            beforeOpening.Normalize(); Miss(beforeOpening, q, place);
            Assert.That(beforeOpening.mistakes.Single().pendingChoiceIds, Is.EqualTo(new[] { place.practiceId, calls.practiceId }));
            p.dailyReview.Prepare(p, bank, day);
            Assert.That(p.dailyReview.cards[0].questionId, Is.EqualTo(calls.practiceId));
            Miss(p, q, place);
            p = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p)); p.Normalize();
            var d = p.dailyReview; d.Prepare(p, bank, day);
            Assert.That(d.cards[0].questionId, Is.EqualTo(place.practiceId));
            Assert.That(d.cards.Select(c => c.questionId), Does.Contain(calls.practiceId));
            d.preview = false;
            var deck = d.cards.Select(c => (c.questionId, c.situation, c.shuffleSeed)).ToArray();
            Miss(p, q, calls); d.Prepare(p, bank, day);
            Assert.That(d.cards.Select(c => (c.questionId, c.situation, c.shuffleSeed)), Is.EqualTo(deck));
            for (int i = 0; i < d.cards.Count; i++) d.Answer(p, day, i, true);
            Assert.That(p.mistakes.Single().pendingChoiceIds, Is.Empty);
            d.Prepare(p, bank, day.AddDays(1)); Assert.That(d.cards, Is.Empty);
        }

        [Test] public void ANewWrongChoiceOnAGenericDailyCardDeterminesTomorrowsCaseAndThenRests()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var q = bank.Single(e => e.id == "safe-choice/q6");
            var p = new LearningProfile(); var day = DateTime.Today; var d = p.dailyReview;
            p.RecordMistake(q.prompt, "eski seçenek", q.choices.Single(c => c.correct).label, q.id);
            d.Prepare(p, bank, day);
            var firstDay = d.Exercises(bank);
            Assert.That(firstDay.All(e => !e.IsChoicePractice), Is.True);
            var wrong = firstDay[0].choices.First(c => !c.correct);
            Assert.That(wrong.practiceId, Is.Not.Null.And.Not.Empty);
            string nextCase = wrong.practiceId;
            d.Answer(p, day, 0, false, nextCase);
            // Leave the daily lesson midway, close the app, and come back the next morning.
            p = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p)); p.Normalize(); d = p.dailyReview;
            for (int n = 1; n <= 7; n++) {
                day = day.AddDays(1); d.Prepare(p, bank, day);
                var today = d.Exercises(bank);
                Assert.That(today[0].id, Is.EqualTo(nextCase));
                Assert.That(firstDay.Select(e => e.situation), Does.Not.Contain(today[0].situation));
                firstDay = today;
                if (n < 7) nextCase = today[0].choices.First(c => !c.correct).practiceId;
                d.Answer(p, day, 0, n == 7, n == 7 ? null : nextCase);
                for (int i = 1; i < today.Length; i++) d.Answer(p, day, i, true);
            }
            d.Prepare(p, bank, day.AddDays(1)); Assert.That(d.cards, Is.Empty);
            d.Prepare(p, bank, day.AddDays(2));
            Assert.That(d.cards, Is.Not.Empty);
            Assert.That(d.Exercises(bank).Select(e => e.id), Does.Contain(nextCase));
            for (int i = 0; i < d.cards.Count; i++) d.Answer(p, day.AddDays(2), i, true);
            d.Prepare(p, bank, day.AddDays(3)); Assert.That(d.cards, Is.Empty);
            Assert.That(d.DaysUntilNext(day.AddDays(3)), Is.EqualTo(3));
        }

        [Test] public void VaseReviewKeepsItsSpokenChoicesOnReloadAndFollowsTheRadioMistakeTomorrow()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var day = new DateTime(2027, 3, 7);
            var p = new LearningProfile();
            void PickWrong(string id, string label)
            {
                var q = bank.Single(e => e.id == id);
                Miss(p, q, q.choices.Single(c => c.label == label && !c.correct));
            }
            PickWrong("child-0/q1", "Vazo");
            PickWrong("child-1/q3", "Sadece babam");
            PickWrong("safe-choice/q6", "Görüntülü ara");
            var d = p.dailyReview; d.Prepare(p, bank, day); d.preview = false;
            var i = d.cards.FindIndex(c => c.ContentId == "safe-choice/uc-aracla-aydinlatma");
            Assert.That(i, Is.GreaterThanOrEqualTo(0));
            var vase = d.Exercises(bank)[i];
            var order = vase.choices.Select(c => c.label).ToArray();
            Assert.That(order, Is.EquivalentTo(new[] { "Düdük", "El feneri", "Radyo" }));
            Assert.That(bank.Single(q => q.id == d.cards[i].ContentId).dailySituations, Does.Contain(vase.situation));
            p = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p)); p.Normalize(); d = p.dailyReview;
            Assert.That(d.Prepare(p, bank, day), Is.False);
            Assert.That(d.Exercises(bank)[i].choices.Select(c => c.label), Is.EqualTo(order));
            var radio = vase.choices.Single(c => c.label == "Radyo");
            for (int j = 0; j < d.cards.Count; j++)
                Assert.That(d.Answer(p, day, j, j != i, j == i ? radio.practiceId : null), Is.True);
            d.Prepare(p, bank, day.AddDays(1));
            var next = d.Exercises(bank)[0];
            Assert.That(next.id, Is.EqualTo(radio.practiceId));
            Assert.That(d.cards[0].ContentId, Is.EqualTo("safe-choice/ses-mi-isik-mi"));
            Assert.That(next.situation, Is.Not.EqualTo(vase.situation));
            Assert.That(next.choices.Select(c => c.label), Is.Not.EquivalentTo(order));
            Assert.That(d.Exercises(bank).All(q => q.skill == vase.skill), Is.True);
        }

        [TestCase(false)] [TestCase(true)]
        public void UnopenedLessonMixesBothSourcesAndStartedLessonKeepsItsPlace(bool quizFirst)
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var lesson = bank.Single(q => q.id == "child-1/q3");
            var quiz = bank.Single(q => q.id == "safe-choice/q2");
            var p = new LearningProfile();
            var d = p.dailyReview; var day = DateTime.Today;
            Miss(p, quizFirst ? quiz : lesson);
            d.Prepare(p, bank, day);
            var yesterday = d.cards.Select(c => c.situation).ToArray();
            day = day.AddDays(1); d.Prepare(p, bank, day);
            Miss(p, quizFirst ? lesson : quiz);
            Assert.That(d.Prepare(p, bank, day), Is.True);
            Assert.That(d.cards.SelectMany(c => c.Sources).Distinct(), Is.EquivalentTo(new[] { quiz.id, lesson.id }));
            Assert.That(d.cards.Select(c => c.situation).Intersect(yesterday), Is.Empty);
            d.Answer(p, day, 0, true);
            string inProgress = JsonUtility.ToJson(d);
            Miss(p, bank.Single(q => q.id == "child-29/q1"));
            Assert.That(d.Prepare(p, bank, day), Is.False);
            Assert.That(JsonUtility.ToJson(d), Is.EqualTo(inProgress));
        }

        [TestCase(false)] [TestCase(true)]
        public void ALongListOfMistakesFromOneSourceLeavesRoomForTheOther(bool mostlyQuiz)
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var quizSkills = bank.Where(q => q.IsQuizQuestion).Select(q => q.skill).ToHashSet();
            var lessonOnly = bank.Where(q => !quizSkills.Contains(q.skill)).GroupBy(q => q.skill).Select(g => g.First()).ToArray();
            var quiz = bank.Where(q => q.IsQuizQuestion).GroupBy(q => q.skill).Select(g => g.First()).ToArray();
            var single = (mostlyQuiz ? lessonOnly : quiz)[0];
            var p = new LearningProfile(); Miss(p, single);
            p.dailyReview.Prepare(p, bank, DateTime.Today.AddDays(-1));
            foreach (var q in (mostlyQuiz ? quiz : lessonOnly).Take(8)) { Miss(p, q); Miss(p, q); }
            p.dailyReview.Prepare(p, bank, DateTime.Today);
            Assert.That(p.dailyReview.cards.Count, Is.EqualTo(3));
            Assert.That(p.dailyReview.cards.Select(c => c.sourceId).Distinct().Count(), Is.EqualTo(3));
            Assert.That(p.dailyReview.cards.Count(c => c.Sources.Contains(single.id)), Is.EqualTo(1));
        }

        [Test] public void SharedSkillCreditsBothRecordedMistakesOnceAndNeverCreditsAdultMode()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var p = new LearningProfile();
            var lesson = bank.Single(q => q.id == "child-0/q1");
            var quiz = bank.First(q => q.IsQuizQuestion && q.skill == lesson.skill);
            Miss(p, lesson); p.adult = true; Miss(p, quiz); p.adult = false;
            var daily = p.dailyReview; var day = DateTime.Today;
            daily.Prepare(p, bank, day); Miss(p, quiz); daily.Prepare(p, bank, day);
            foreach (var card in daily.cards) Assert.That(card.Sources, Is.EquivalentTo(new[] { lesson.id, quiz.id }));
            for (int i = 0; i < daily.cards.Count; i++) daily.Answer(p, day, i, true);
            Assert.That(p.mistakes.Where(m => m.mode == "child").Select(m => m.reviewWins), Is.EqualTo(new[] { 1, 1 }));
            Assert.That(p.mistakes.Single(m => m.mode == "adult").reviewWins, Is.Zero);
            Assert.That(p.todayActivities, Is.EqualTo(1));
            daily.Prepare(p, bank, day.AddDays(1));
            Assert.That(daily.cards, Is.Empty);
            day = day.AddDays(2); daily.Prepare(p, bank, day);
            for (int i = 0; i < daily.cards.Count; i++) daily.Answer(p, day, i, i != 0);
            Assert.That(p.mistakes.All(m => m.reviewWins == 0), Is.True);
        }

        [Test] public void LegacyQuizOnlyDailySaveFinishesBeforeNewLessonTopicsEnter()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var quiz = bank.Single(q => q.id == "safe-choice/q1");
            var p = new LearningProfile(); Miss(p, quiz);
            var day = new DateTime(2027, 1, 2);
            p.dailyReview = JsonUtility.FromJson<LearningDailyReview>(
                "{\"date\":\"2027-01-02\",\"cards\":[{\"sourceId\":\"safe-choice/q1\",\"questionId\":\"safe-choice/q1\",\"situation\":\"Yer sallanmaya başladı.\",\"shuffleSeed\":431}]}");
            p.Normalize();
            var daily = p.dailyReview;
            Miss(p, bank.Single(q => q.id == "child-1/q3"));
            Assert.That(daily.Prepare(p, bank, day), Is.False);
            Assert.That(daily.Exercises(bank).Single().choices.Select(c => c.label),
                Is.EqualTo(quiz.WithShuffledChoices(new System.Random(431)).choices.Select(c => c.label)));
            Assert.That(daily.Answer(p, day, 0, true), Is.True);
            Assert.That(p.mistakes.Single(m => m.questionId == quiz.id).reviewWins, Is.EqualTo(1));
            Assert.That(daily.Prepare(p, bank, day.AddDays(1)), Is.True);
            Assert.That(daily.cards.SelectMany(c => c.Sources), Does.Contain("child-1/q3"));
        }

        [Test] public void DailyReloadKeepsTheNextCardChoiceOrderAndCreditsOneRecallPerDay()
        {
            var directory = Path.Combine(Path.GetTempPath(), "DepremLearningTests", Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LearningProgress(Path.Combine(directory, "daily.json"));
                var bank = LearningCatalog.Load().ChildDailyQuestions;
                var day = new DateTime(2027, 1, 1);
                var p = store.Data.Active;
                p.resumeCourse = "child-0"; p.resumeExercise = 2; p.resumeMistakes = 1; p.xp = 60;
                Miss(p, bank[0]); var daily = p.dailyReview;
                daily.Prepare(p, bank, day);
                var first = daily.Exercises(bank);
                Assert.That(daily.Answer(p, day, 0, true), Is.True);
                Assert.That(daily.Answer(p, day, 0, false), Is.False);
                Assert.That(p.todayActivities, Is.Zero);
                Assert.That(store.Save(), Is.True);
                store = new LearningProgress(store.SavePath);
                p = store.Data.Active; daily = p.dailyReview;
                Assert.That(daily.Prepare(p, bank, day), Is.False);
                Assert.That(daily.Answered, Is.EqualTo(1));
                var resumed = daily.Exercises(bank);
                Assert.That(resumed.Select(q => q.situation), Is.EqualTo(first.Select(q => q.situation)));
                Assert.That(resumed.SelectMany(q => q.choices).Select(c => c.label),
                    Is.EqualTo(first.SelectMany(q => q.choices).Select(c => c.label)));
                Assert.That(daily.Answer(p, day.AddDays(1), 1, true), Is.False);
                Assert.That(daily.Answer(new LearningProfile(), day, 1, true), Is.False);
                for (int i = daily.Answered; i < daily.cards.Count; i++) Assert.That(daily.Answer(p, day, i, true), Is.True);
                Assert.That(daily.completed, Is.True);
                Assert.That(p.mistakes.Single().reviewWins, Is.EqualTo(1));
                Assert.That(daily.Answer(p, day, daily.cards.Count - 1, true), Is.False);
                Assert.That(store.Save(), Is.True);
                store = new LearningProgress(store.SavePath); p = store.Data.Active; daily = p.dailyReview;
                Assert.That(daily.Prepare(p, bank, day), Is.False);
                Assert.That(daily.completed, Is.True);
                Assert.That(p.todayActivities, Is.EqualTo(1));
                Assert.That(daily.Prepare(p, bank, day.AddDays(4)), Is.True);
                Assert.That(daily.Answered, Is.Zero);
                for (int i = 0; i < daily.cards.Count; i++) daily.Answer(p, day.AddDays(4), i, i != 0);
                Assert.That(p.mistakes.Single().reviewWins, Is.Zero);
                Assert.That(p.resumeCourse, Is.EqualTo("child-0")); Assert.That(p.resumeExercise, Is.EqualTo(2));
                Assert.That(p.resumeMistakes, Is.EqualTo(1)); Assert.That(p.xp, Is.EqualTo(60));
                Assert.That(p.streak, Is.EqualTo(1)); Assert.That(p.todayActivities, Is.EqualTo(1));
                store.AddProfile("Deniz");
                Assert.That(store.Data.Active.dailyReview.Prepare(store.Data.Active, bank, day), Is.False);
                p.ResetLearning(); Assert.That(p.dailyReview.cards, Is.Empty); Assert.That(p.dailyReview.recentScenes, Is.Empty);
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        [Test] public void SuccessfulDaysSpaceOneSkillAndAMixedDayReturnsItTomorrow()
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var p = new LearningProfile();
            var source = bank.Single(q => q.id == "child-1/q3");
            Miss(p, source);
            var daily = p.dailyReview;
            var day = new DateTime(2027, 3, 26, 23, 50, 0);
            daily.Prepare(p, bank, day);
            foreach (int interval in new[] { 2, 4, 7, 14, 30, 30 })
            {
                var previous = daily.cards.Select(c => c.situation).ToArray();
                Assert.That(previous.Length, Is.InRange(2, 3));
                for (int i = 0; i < previous.Length; i++) Assert.That(daily.Answer(p, day, i, true), Is.True);
                day = day.Date;
                for (int offset = 1; offset < interval; offset++)
                {
                    daily.Prepare(p, bank, day.AddDays(offset));
                    Assert.That(daily.cards, Is.Empty, $"Returned early at {offset}/{interval}");
                    Assert.That(daily.DaysUntilNext(day.AddDays(offset)), Is.EqualTo(interval - offset));
                    Assert.That(daily.Prepare(p, bank, day.AddDays(offset).AddHours(22)), Is.False);
                }
                day = day.AddDays(interval);
                Assert.That(daily.Prepare(p, bank, day), Is.True);
                Assert.That(daily.cards.Count, Is.InRange(2, 3));
                Assert.That(daily.cards.Select(c => c.situation).Intersect(previous), Is.Empty);
            }
            var failedDay = daily.cards.Select(c => c.situation).ToArray();
            for (int i = 0; i < daily.cards.Count; i++) daily.Answer(p, day, i, i != 0);
            day = day.AddDays(1); daily.Prepare(p, bank, day);
            Assert.That(daily.cards.Count, Is.InRange(2, 3));
            Assert.That(daily.cards.Select(c => c.situation).Intersect(failedDay), Is.Empty);
            for (int i = 0; i < daily.cards.Count; i++) daily.Answer(p, day, i, true);
            daily.Prepare(p, bank, day.AddDays(1));
            Assert.That(daily.cards, Is.Empty);
            Assert.That(daily.DaysUntilNext(day.AddDays(1)), Is.EqualTo(1));
        }

        [Test] public void AllThreeDailyMissesReturnAheadOfNewCourseAndQuizTopics()
        {
            var catalog = LearningCatalog.Load(); var bank = catalog.ChildDailyQuestions;
            var quiz = catalog.ChildQuizQuestions.GroupBy(q => q.skill).Select(g => g.First()).ToArray();
            var p = new LearningProfile(); var daily = p.dailyReview;
            var day = new DateTime(2026, 12, 31);
            foreach (var q in quiz.Take(3)) Miss(p, q);
            daily.Prepare(p, bank, day);
            var previous = daily.Exercises(bank);
            for (int i = 0; i < previous.Length; i++) daily.Answer(p, day, i, false);
            var lesson = bank.Single(q => q.id == "child-1/q3");
            Miss(p, lesson);
            foreach (var q in quiz.Skip(3).Take(6)) { Miss(p, q); Miss(p, q); }
            day = day.AddDays(1); daily.Prepare(p, bank, day);
            var retries = daily.Exercises(bank);
            Assert.That(retries.Select(q => q.skill), Is.EquivalentTo(quiz.Take(3).Select(q => q.skill)));
            Assert.That(retries.Select(q => q.situation).Intersect(previous.Select(q => q.situation)), Is.Empty);
            Assert.That(daily.Prepare(p, bank, day), Is.False);
            for (int i = 0; i < retries.Length; i++) daily.Answer(p, day, i, i != 1);
            daily.Prepare(p, bank, day.AddDays(1));
            var next = daily.Exercises(bank);
            Assert.That(next[0].skill, Is.EqualTo(retries[1].skill));
            Assert.That(next.Select(q => q.skill), Does.Contain(lesson.skill));
            Assert.That(next.Select(q => q.skill).Intersect(new[] { retries[0].skill, retries[2].skill }), Is.Empty);
        }

        [TestCase(false)] [TestCase(true)]
        public void AnotherOrdinaryMissReopensOnlyItsSkillAndRestartsItsInterval(bool afterQuietDay)
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var lesson = bank.Single(q => q.id == "child-0/q1");
            var quiz = bank.First(q => q.IsQuizQuestion && q.skill == lesson.skill);
            var other = bank.Single(q => q.id == "child-1/q3");
            var p = new LearningProfile(); var daily = p.dailyReview;
            var day = new DateTime(2027, 2, 1);
            Miss(p, lesson); Miss(p, other);
            daily.Prepare(p, bank, day);
            for (int i = 0; i < daily.cards.Count; i++) daily.Answer(p, day, i, true);
            if (afterQuietDay)
            {
                p.adult = true; Miss(p, quiz); p.adult = false;
                daily.Prepare(p, bank, day.AddDays(1));
                Assert.That(daily.cards, Is.Empty);
            }
            Miss(p, afterQuietDay ? quiz : lesson);
            day = day.AddDays(1); daily.Prepare(p, bank, day);
            Assert.That(daily.cards.Count, Is.InRange(2, 3));
            Assert.That(daily.Exercises(bank).All(q => q.skill == lesson.skill), Is.True);
            for (int i = 0; i < daily.cards.Count; i++) daily.Answer(p, day, i, true);
            daily.Prepare(p, bank, day.AddDays(1));
            Assert.That(daily.Exercises(bank).All(q => q.skill == other.skill), Is.True);
            daily.Prepare(p, bank, day.AddDays(2));
            Assert.That(daily.Exercises(bank).Select(q => q.skill), Does.Contain(lesson.skill));
        }

        [Test] public void ThreeMissedSkillsWithOverlappingSettingsEachGetADifferentCase()
        {
            var skills = new[] { "Çanta", "Aile planı", "Güvenli alan" };
            var scenes = new[] { new[] { "Dün evde", "Bahçede", "Otobüste" },
                new[] { "Dün okulda", "Parkta", "Gezide" }, new[] { "Dün yolda", "Bahçede", "Parkta" } };
            var bank = skills.Select((skill, i) => new LearningExercise { id = "child-test/q" + i, skill = skill,
                prompt = "Ne yaparsın?", dailySituations = scenes[i] }).ToArray();
            var p = new LearningProfile(); var daily = p.dailyReview;
            daily.date = "2027-01-01";
            daily.recentScenes.AddRange(new[] { "Bahçede", "Parkta", "Otobüste", "Gezide" });
            daily.recentTopics.AddRange(skills);
            for (int i = 0; i < bank.Length; i++)
            {
                p.RecordMistake(bank[i].prompt, "", "", bank[i].id);
                daily.cards.Add(new LearningDailyCard { questionId = bank[i].id, sourceId = bank[i].id,
                    situation = scenes[i][0], answered = true, correct = false });
            }
            daily.Prepare(p, bank, new DateTime(2027, 1, 2));
            Assert.That(daily.cards.Select(c => c.questionId), Is.EquivalentTo(bank.Select(q => q.id)));
            Assert.That(daily.cards.Select(c => c.situation).Distinct().Count(), Is.EqualTo(3));
        }

        [TestCase(false)] [TestCase(true)]
        public void ANewCourseMissBeforeTheDailyAnswerIsIncludedInThatRecall(bool interrupted)
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var original = bank.Single(q => q.id == "child-0/q1");
            var otherCase = bank.First(q => !q.IsQuizQuestion && q.skill == original.skill && q.id != original.id);
            var p = new LearningProfile(); var daily = p.dailyReview;
            var day = new DateTime(2027, 4, 1);
            Miss(p, original); daily.Prepare(p, bank, day);
            var offered = daily.cards.Select(c => (c.questionId, c.situation, c.shuffleSeed)).ToArray();
            if (interrupted) daily.Answer(p, day, 0, true);
            Miss(p, otherCase); daily.Prepare(p, bank, day);
            Assert.That(daily.cards.Select(c => (c.questionId, c.situation, c.shuffleSeed)), Is.EqualTo(offered));
            for (int i = daily.Answered; i < daily.cards.Count; i++) daily.Answer(p, day, i, true);
            daily.Prepare(p, bank, day.AddDays(1));
            Assert.That(daily.cards, Is.Empty);
            Assert.That(daily.DaysUntilNext(day.AddDays(1)), Is.EqualTo(1));
        }

        [TestCase(1)] [TestCase(6)]
        public void AnUnfinishedLegacyDeckKeepsItsMissUntilTheChildReturns(int elapsedDays)
        {
            var bank = LearningCatalog.Load().ChildDailyQuestions;
            var p = new LearningProfile(); var day = new DateTime(2027, 1, 1);
            var oldSources = bank.Where(q => q.IsQuizQuestion).GroupBy(q => q.skill).Take(3).Select(g => g.First()).ToArray();
            foreach (var q in oldSources) Miss(p, q);
            var daily = p.dailyReview; daily.Prepare(p, bank, day);
            var previous = daily.Exercises(bank);
            daily.Answer(p, day, 0, true); daily.Answer(p, day, 1, false);
            // The previous app saved each grade and shuffled card, with no calendar or source count.
            var legacy = System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(p), @"""sourceCount"":\d+,|""topicSchedule"":\[\],", "");
            Assert.That(legacy, Does.Not.Contain("topicSchedule").And.Not.Contain("sourceCount"));
            p = JsonUtility.FromJson<LearningProfile>(legacy); p.Normalize(); daily = p.dailyReview;
            var more = bank.Single(q => q.id == "child-1/q3");
            Miss(p, more);
            daily.Prepare(p, bank, day.AddDays(elapsedDays));
            var next = daily.Exercises(bank);
            Assert.That(next[0].skill, Is.EqualTo(previous[1].skill));
            Assert.That(next.Select(q => q.situation).Intersect(previous.Select(q => q.situation)), Is.Empty);
            if (elapsedDays == 1) Assert.That(next.Select(q => q.skill), Does.Not.Contain(previous[0].skill));
            Assert.That(p.todayActivities, Is.Zero);
            var reloaded = JsonUtility.FromJson<LearningProfile>(JsonUtility.ToJson(p)); reloaded.Normalize();
            Assert.That(reloaded.dailyReview.Prepare(reloaded, bank, day.AddDays(elapsedDays)), Is.False);
            Assert.That(reloaded.dailyReview.Exercises(bank).Select(q => q.situation), Is.EqualTo(next.Select(q => q.situation)));
            Assert.That(reloaded.dailyReview.topicSchedule.Count, Is.EqualTo(2));
            reloaded.ResetLearning();
            Assert.That(reloaded.dailyReview.topicSchedule, Is.Empty);
        }

        [Test] public void RoundContainsAtMostThreeDistinctSkillsAndPreservesAuthoredChoices()
        {
            var catalog = LearningCatalog.Load();
            foreach (bool adult in new[] { false, true })
            {
                var bank = catalog.Questions(adult);
                Assert.That(bank.All(q => !string.IsNullOrEmpty(q.id) && !string.IsNullOrEmpty(q.skill) &&
                    !string.IsNullOrEmpty(q.reviewSituation) && q.reviewSituation != q.situation), Is.True);
                Assert.That(bank.Select(q => q.id).Distinct().Count(), Is.EqualTo(bank.Length));
                var profile = new LearningProfile { adult = adult };
                foreach (var q in bank)
                    profile.RecordMistake(q.prompt, "yanlış", q.choices.Single(c => c.correct).label, q.id);
                var round = profile.ReviewQuestions(catalog, manual: true);
                Assert.That(round.Select(r => r.exercise.skill).Distinct().Count(), Is.EqualTo(3));
                Assert.That(round.Length, Is.EqualTo(3));
                var original = round[0].exercise;
                var before = JsonUtility.ToJson(original); var shuffled = original.ForReview();
                Assert.That(shuffled.choices, Is.Not.SameAs(original.choices));
                Assert.That(shuffled.choices, Is.EquivalentTo(original.choices));
                Assert.That(original.ForReview(true).situation, Is.EqualTo(original.reviewSituation));
                Assert.That(JsonUtility.ToJson(original), Is.EqualTo(before));
            }
        }
    }
}
