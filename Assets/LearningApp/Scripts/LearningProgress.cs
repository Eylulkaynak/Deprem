using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Deprem.Learning
{
    [Serializable] public sealed class LearningResult { public string id; public int stars, score; }
    [Serializable] public sealed class CourseScore { public string id; public int best; }
    [Serializable] public sealed class EarnedBadge { public string id; public long earnedAt; public bool seen; }
    [Serializable] public sealed class PracticeFriend { public string id, name; }
    [Serializable] public sealed class PracticeChallenge
    {
        public string friendId, levelId;
        public int target, score, seconds;
        public bool finished;
    }
    [Serializable] public sealed class LearningPlanValue { public string key, value; public bool done; }
    [Serializable] public sealed class LearningMistake
    {
        public string questionId, question, answer, correct, mode;
        public int count, reviewWins, reviewAfter;
        public long lastAt;
        public int choiceCount;
        public List<string> pendingChoiceIds;

        public void RememberChoice(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            pendingChoiceIds ??= new List<string>();
            pendingChoiceIds.Remove(id);
            pendingChoiceIds.Insert(0, id);
        }
        internal LearningChoice SavedChoice(LearningExercise source) =>
            source?.choices?.FirstOrDefault(c => !c.correct && c.label == answer);

        public bool RestoreChoice(LearningExercise source)
        {
            var choice = SavedChoice(source);
            if (string.IsNullOrEmpty(choice?.practiceId)) return false;
            int oldIndex = string.IsNullOrEmpty(choice.previousPracticeId) ? -1 : pendingChoiceIds?.IndexOf(choice.previousPracticeId) ?? -1;
            if (oldIndex >= 0)
            {
                if (pendingChoiceIds.Contains(choice.practiceId)) pendingChoiceIds.RemoveAt(oldIndex);
                else pendingChoiceIds[oldIndex] = choice.practiceId;
            }
            if (choiceCount >= count) return oldIndex >= 0;
            RememberChoice(choice.practiceId);
            choiceCount = count;
            return true;
        }
    }
    [Serializable] public sealed class LearningQuizRetry
    {
        public string skill, sourceId, sourceSituation, practiceId, presentedQuestionId;
        public int remaining;
    }
    [Serializable] public sealed class LearningQuizPractice
    {
        public List<string> seen = new List<string>();
        public List<LearningQuizRetry> retries = new List<LearningQuizRetry>();

        public void Normalize()
        {
            seen ??= new List<string>();
            retries ??= new List<LearningQuizRetry>();
            retries.RemoveAll(r => r == null || string.IsNullOrEmpty(r.sourceId));
        }

        public LearningExercise Next(LearningExercise[] bank, LearningExercise[] round, List<LearningMistake> childMistakes = null)
        {
            var used = round.Where(q => q != null).ToArray();
            var available = bank.Where(q => !used.Any(previous => previous.id == q.id)).ToArray();
            var ids = new HashSet<string>(bank.Select(q => q.id));
            seen.RemoveAll(id => !ids.Contains(id));
            retries.RemoveAll(r => !ids.Contains(r.sourceId));
            if (seen.Count >= bank.Length)
                seen.RemoveRange(0, seen.Count - Math.Min(round.Length, bank.Length / 2));

            LearningExercise Pick(IEnumerable<LearningExercise> candidates, string previousPrompt = null) => candidates
                .OrderBy(q => seen.IndexOf(q.id))
                .ThenBy(q => q.prompt == previousPrompt)
                .ThenBy(q => used.Count(previous => previous.skill == q.skill))
                .ThenBy(q => used.Any(previous => previous.situation == q.situation))
                .ThenBy(_ => UnityEngine.Random.value).FirstOrDefault();

            LearningExercise next = null;
            string retryScene = null;
            foreach (var retry in retries) retry.presentedQuestionId = null;
            foreach (var retry in retries.Where(r => r.remaining == 0))
            {
                var source = Array.Find(bank, q => q.id == retry.sourceId);
                if (string.IsNullOrEmpty(retry.practiceId))
                    retry.practiceId = childMistakes?.Find(m => m.mode == "child" && m.questionId == source.id)?.SavedChoice(source)?.practiceId;
                else
                    retry.practiceId = source.choices.FirstOrDefault(c => c.previousPracticeId == retry.practiceId)?.practiceId ?? retry.practiceId;
                string missedScene = string.IsNullOrEmpty(retry.sourceSituation) ? source.situation : retry.sourceSituation;
                var sameSkill = available.Where(q => q.skill == retry.skill && q.id != source.id);
                if (!string.IsNullOrEmpty(retry.practiceId))
                {
                    bool FitsChoice(LearningExercise q) => q.retryFor?.Contains(retry.practiceId) == true &&
                        q.DailyScenarios().Any(scene => scene != missedScene);
                    next = Pick(sameSkill.Where(FitsChoice), source.prompt);
                    // If this round already used the matching card, use another of its recorded settings.
                    next ??= Pick(bank.Where(q => q.id != source.id && q.skill == retry.skill && FitsChoice(q) &&
                        q.DailyScenarios().Any(scene => scene != missedScene && !used.Any(p => p.situation == scene))), source.prompt);
                    if (next != null)
                        retryScene = next.DailyScenarios().Where(scene => scene != missedScene)
                            .OrderBy(scene => used.Any(q => q.situation == scene)).First();
                    next ??= Pick(sameSkill.Where(q => q.situation != missedScene &&
                        q.choices.Any(choice => choice.practiceId == retry.practiceId)), source.prompt);
                }
                next ??= Pick(sameSkill.Where(q => q.situation != missedScene), source.prompt);
                if (next != null)
                {
                    retry.presentedQuestionId = next.id;
                    break;
                }
            }
            next ??= Pick(available.Where(q => !retries.Any(r => r.skill == q.skill))) ?? Pick(available);
            seen.Remove(next.id);
            seen.Add(next.id);
            var question = next.WithShuffledChoices();
            if (retryScene != null) question.situation = retryScene;
            return question;
        }

        public void Miss(LearningExercise question, string practiceId = null)
        {
            retries.RemoveAll(r => r.skill == question.skill && (string.IsNullOrEmpty(r.practiceId) || r.practiceId == practiceId));
            retries.Add(new LearningQuizRetry { skill = question.skill, sourceId = question.id,
                sourceSituation = question.situation, practiceId = practiceId, remaining = 2 });
        }

        public void Finish(LearningExercise question)
        {
            retries.RemoveAll(r => r.presentedQuestionId == question.id && r.skill == question.skill);
            foreach (var retry in retries)
            {
                if (retry.skill == question.skill) retry.remaining = 2;
                else if (retry.remaining > 0) retry.remaining--;
            }
        }
    }
    [Serializable] public sealed class LearningProfile
    {
        public string id = Guid.NewGuid().ToString("N"), name = "Oyuncu";
        public string avatar = "duo";
        public bool adult, useLessonMap, hasLessonViewChoice;
        public int adultReaderPage;
        public bool voiceEnabled = true, voiceAutoplay = true;
        public float voiceVolume = 0.9f;
        public int xp, streak, longestStreak, todayActivities;
        public string lastActivity = "", resumeCourse = "";
        public int resumeExercise, resumeMistakes;
        public List<string> completed = new List<string>();
        public List<LearningResult> results = new List<LearningResult>();
        public List<CourseScore> courseScores = new List<CourseScore>();
        public List<string> adultQuizAnswered = new List<string>(), adultQuizCorrect = new List<string>(), creditedRaces = new List<string>();
        public List<EarnedBadge> badges = new List<EarnedBadge>();
        public bool badgesInitialized;
        public List<PracticeFriend> practiceFriends = new List<PracticeFriend>();
        public List<PracticeChallenge> challenges = new List<PracticeChallenge>();
        public List<LearningPlanValue> plan = new List<LearningPlanValue>();
        public List<LearningMistake> mistakes = new List<LearningMistake>();
        public LearningQuizPractice childQuiz = new LearningQuizPractice(), adultQuiz = new LearningQuizPractice();
        public LearningDailyReview dailyReview = new LearningDailyReview();
        public LearningQuizPractice QuizPractice(bool forAdult) => forAdult ? adultQuiz : childQuiz;
        public int childStudyTurns, adultStudyTurns, childNextOffer, adultNextOffer;
        private int StudyTurn => adult ? adultStudyTurns : childStudyTurns;
        public bool CanOfferReview => StudyTurn >= (adult ? adultNextOffer : childNextOffer);
        public void MarkReviewOffered()
        {
            if (adult) adultNextOffer = adultStudyTurns + 2;
            else childNextOffer = childStudyTurns + 2;
        }
        public int TotalStars => results.Sum(r => r.stars);
        public int DisplayStreak(DateTime today) => DateTime.TryParseExact(lastActivity, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime previous) && (today.Date - previous).Days <= 1 ? streak : 0;
        public LearningPlanValue Plan(string key)
        {
            var value = plan.FirstOrDefault(p => p.key == key);
            if (value != null) return value;
            value = new LearningPlanValue { key = key, value = "" }; plan.Add(value); return value;
        }
        public void RecordActivity(DateTime date)
        {
            string today = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (lastActivity != today)
            {
                streak = DateTime.TryParseExact(lastActivity, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime previous) && (date.Date - previous).Days == 1 ? streak + 1 : 1;
                todayActivities = 0;
            }
            lastActivity = today; todayActivities++; longestStreak = Math.Max(longestStreak, streak);
        }
        public bool CompleteCourse(string id, DateTime date, int points = 0)
        {
            bool first = !completed.Contains(id);
            if (first) { completed.Add(id); xp += 30; }
            var score = courseScores.Find(s => s.id == id);
            if (score == null) { score = new CourseScore { id = id }; courseScores.Add(score); }
            score.best = Math.Max(score.best, points);
            if (resumeCourse == id || !id.StartsWith("adult-", StringComparison.Ordinal))
            { resumeCourse = ""; resumeExercise = 0; resumeMistakes = 0; }
            if (id.StartsWith("adult-", StringComparison.Ordinal)) adultStudyTurns++; else childStudyTurns++;
            RecordActivity(date); return first;
        }
        public void CompleteGame(string id, int stars, int score, DateTime date)
        {
            var best = results.FirstOrDefault(r => r.id == id);
            if (best == null) { best = new LearningResult { id = id }; results.Add(best); xp += 20; }
            best.stars = Math.Max(best.stars, Math.Clamp(stars, 1, 3));
            best.score = Math.Max(best.score, score); RecordActivity(date);
            if (id == "adult:safe-choice") adultStudyTurns++;
            if (id == "child:safe-choice") childStudyTurns++;
        }
        public int UnlockedGames(LearningLevel[] levels)
        {
            int last = Array.FindLastIndex(levels, l => results.Exists(r => r.id == l.SaveId));
            return Math.Min(levels.Length, last + 2);
        }
        public void RecordMistake(LearningExercise source, LearningChoice choice, bool? adultMode = null) =>
            StoreMistake(source.prompt, choice.label, source.choices.First(c => c.correct).label,
                source.id, adultMode ?? adult, source, choice.practiceId);
        public void RecordMistake(string question, string answer, string correct, string questionId = null, bool? adultMode = null) =>
            StoreMistake(question, answer, correct, questionId, adultMode ?? adult, null, null);

        private void StoreMistake(string question, string answer, string correct, string questionId, bool forAdult,
            LearningExercise source, string practiceId)
        {
            string mode = forAdult ? "adult" : "child";
            var entry = mistakes.FirstOrDefault(m => m.mode == mode && (string.IsNullOrEmpty(m.questionId) || string.IsNullOrEmpty(questionId)
                ? m.question == question : m.questionId == questionId));
            if (entry == null) { entry = new LearningMistake { question = question, mode = mode }; mistakes.Add(entry); }
            if (!string.IsNullOrEmpty(questionId)) entry.questionId = questionId;
            if (!forAdult) entry.RestoreChoice(source);
            entry.question = question;
            entry.answer = answer; entry.correct = correct; entry.count++;
            if (!forAdult && !string.IsNullOrEmpty(practiceId))
            {
                entry.RememberChoice(practiceId);
                entry.choiceCount = entry.count;
            }
            entry.reviewWins = 0; entry.reviewAfter = (forAdult ? adultStudyTurns : childStudyTurns) + 2;
            entry.lastAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
        public (LearningMistake mistake, LearningExercise exercise)[] ReviewQuestions(LearningCatalog catalog, bool manual = false)
        {
            var bank = catalog.Questions(adult);
            var topics = new HashSet<string>();
            var result = new List<(LearningMistake, LearningExercise)>();
            string mode = adult ? "adult" : "child";
            foreach (var mistake in mistakes.Where(m => m.mode == mode && m.reviewWins < 2 &&
                         (m.reviewAfter <= StudyTurn || (manual && m.reviewWins == 0)))
                     .OrderBy(m => m.reviewAfter).ThenByDescending(m => m.count).ThenByDescending(m => m.lastAt))
            {
                var original = LearningCatalog.FindSavedQuestion(bank, mistake);
                if (original == null || !topics.Add(original.skill ?? original.id)) continue;
                var question = original;
                if (mistake.reviewWins > 0 && !string.IsNullOrEmpty(original.skill))
                    question = Array.Find(bank, e => e.skill == original.skill && e.prompt != original.prompt) ?? original;
                result.Add((mistake, question));
                if (result.Count == 3) break;
            }
            return result.ToArray();
        }
        public void AnswerReview(LearningMistake mistake, bool correct)
        {
            mistake.reviewWins = correct ? Math.Min(2, mistake.reviewWins + 1) : 0;
            mistake.reviewAfter = StudyTurn + (correct ? 3 : 2);
        }
        public void Normalize()
        {
            completed ??= new List<string>(); results ??= new List<LearningResult>();
            courseScores ??= new List<CourseScore>(); badges ??= new List<EarnedBadge>();
            practiceFriends ??= new List<PracticeFriend>(); challenges ??= new List<PracticeChallenge>();
            adultQuizAnswered ??= new List<string>(); adultQuizCorrect ??= new List<string>(); creditedRaces ??= new List<string>();
            badges.RemoveAll(b => b == null || string.IsNullOrEmpty(b.id));
            courseScores.RemoveAll(s => s == null || string.IsNullOrEmpty(s.id));
            plan ??= new List<LearningPlanValue>(); mistakes ??= new List<LearningMistake>();
            (childQuiz ??= new LearningQuizPractice()).Normalize();
            (adultQuiz ??= new LearningQuizPractice()).Normalize();
            (dailyReview ??= new LearningDailyReview()).Normalize();
            completed = completed.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            results.RemoveAll(r => r == null || string.IsNullOrEmpty(r.id));
            plan.RemoveAll(p => p == null || p.key == "medicalNotes" || p.key == "firstAid:check");
            mistakes.RemoveAll(m => m == null);
            if (string.IsNullOrWhiteSpace(name)) name = "Oyuncu";
            voiceVolume = float.IsNaN(voiceVolume) || float.IsInfinity(voiceVolume) ? 0.9f : Mathf.Clamp01(voiceVolume);
        }
        public void ResetLearning()
        {
            xp = streak = longestStreak = todayActivities = resumeExercise = resumeMistakes = 0;
            childStudyTurns = adultStudyTurns = childNextOffer = adultNextOffer = 0;
            childQuiz = new LearningQuizPractice(); adultQuiz = new LearningQuizPractice();
            dailyReview = new LearningDailyReview();
            lastActivity = resumeCourse = "";
            adultReaderPage = 0;
            completed.Clear(); results.Clear(); plan.Clear(); mistakes.Clear(); courseScores.Clear(); badges.Clear();
            adultQuizAnswered.Clear(); adultQuizCorrect.Clear(); practiceFriends.Clear(); challenges.Clear();
        }
    }
    [Serializable] public sealed class LearningSave
    {
        public int version = 1;
        public int activeProfile;
        public float volume = 0.7f;
        public bool music = true, effects = true;
        public bool remindersEnabled;
        public int reminderHour = 19;
        public List<LearningProfile> profiles = new List<LearningProfile> { new LearningProfile() };
        public LearningProfile Active => profiles[activeProfile];
        public void Normalize()
        {
            if (version != 1) throw new InvalidDataException("Unsupported learning save version.");
            profiles ??= new List<LearningProfile>(); profiles.RemoveAll(p => p == null);
            if (profiles.Count == 0) profiles.Add(new LearningProfile());
            activeProfile = Math.Clamp(activeProfile, 0, profiles.Count - 1);
            volume = Mathf.Clamp01(volume);
            reminderHour = Math.Clamp(reminderHour, 7, 22);
            foreach (var profile in profiles) profile.Normalize();
        }
    }
    public sealed class LearningProgress
    {
        private static LearningProgress current;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
#if UNITY_EDITOR
        public static void UseVerificationStore(string path) => current = new LearningProgress(path);
#endif
        public static LearningProgress Current => current ??= new LearningProgress(Path.Combine(Application.persistentDataPath, "learning-progress-v1.json"));
        public string SavePath { get; }
        public LearningSave Data { get; private set; }
        public string LastError { get; private set; }
        public LearningProgress(string path)
        {
            SavePath = path;
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    var loaded = JsonUtility.FromJson<LearningSave>(File.ReadAllText(candidate));
                    if (loaded == null) throw new InvalidDataException("Empty save");
                    bool retiredPlanFields = loaded.profiles?.Any(profile => profile?.plan?.Any(
                        value => value?.key == "medicalNotes" || value?.key == "firstAid:check") == true) == true;
                    loaded.Normalize();
                    Data = loaded;
                    if (retiredPlanFields) Save();
                    break;
                }
                catch (Exception e) { LastError = e.Message; }
            }
            Data ??= new LearningSave();
        }
        private static readonly Regex RetiredMistakeText = new Regex(
            @"\bilk\s+yard[ıi]m\b|\b112\b|\byaral[ıi]\b|\bkanam|\bkan[ıi]yor\b|\bila[çc]|\bt[ıi]bbi\s+cihaz\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public void RecoverMistakeModes(LearningCatalog catalog)
        {
            var currentQuestions = new HashSet<string>(catalog.Questions(false).Concat(catalog.Questions(true))
                .Select(question => question.id));
            bool changed = false;
            foreach (var profile in Data.profiles)
                changed |= profile.mistakes.RemoveAll(mistake =>
                    (!string.IsNullOrEmpty(mistake.questionId) && !currentQuestions.Contains(mistake.questionId)) ||
                    RetiredMistakeText.IsMatch(mistake.question ?? "") || RetiredMistakeText.IsMatch(mistake.correct ?? "") ||
                    RetiredMistakeText.IsMatch(mistake.answer ?? "")) > 0;
            var unbound = Data.profiles.SelectMany(p => p.mistakes).Where(m => string.IsNullOrEmpty(m.questionId)).ToArray();
            if (unbound.Length == 0) { if (changed) Save(); return; }
            // Records without an age mode predate the revised children's questions.
            var prompts = catalog.courses.SelectMany(c => c.exercises.Select(e =>
                    (prompt: string.IsNullOrEmpty(e.previousPrompt) ? e.prompt : e.previousPrompt, c.adult)))
                .Concat(catalog.levels.Where(l => l.questions != null).SelectMany(l => l.questions.Select(e =>
                    (prompt: string.IsNullOrEmpty(e.previousPrompt) ? e.prompt : e.previousPrompt, l.adult))))
                .Where(e => !string.IsNullOrEmpty(e.prompt)).ToLookup(e => e.prompt, e => e.adult);
            foreach (var mistake in unbound.Where(m => string.IsNullOrEmpty(m.mode)))
            {
                var modes = prompts[mistake.question].Distinct().ToArray();
                if (modes.Length != 1) continue;
                mistake.mode = modes[0] ? "adult" : "child";
                changed = true;
            }
            foreach (bool adult in new[] { false, true })
            {
                var bank = catalog.Questions(adult);
                foreach (var mistake in unbound.Where(m => m.mode == (adult ? "adult" : "child")))
                {
                    var question = LearningCatalog.FindSavedQuestion(bank, mistake);
                    if (string.IsNullOrEmpty(question?.id)) continue;
                    mistake.questionId = question.id;
                    changed = true;
                }
            }
            if (changed) Save();
        }
        public bool Save()
        {
            try
            {
                Data.Normalize(); Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                string temp = SavePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(Data, true));
                if (File.Exists(SavePath))
                {
                    // Preserve only a valid previous generation as the recovery copy.
                    try
                    {
                        var prior = JsonUtility.FromJson<LearningSave>(File.ReadAllText(SavePath));
                        prior.Normalize();
                        File.WriteAllText(SavePath + ".bak", JsonUtility.ToJson(prior, true));
                    }
                    catch { File.Copy(SavePath, SavePath + ".corrupt", true); }
                    File.Delete(SavePath);
                }
                File.Move(temp, SavePath);
                LastError = null; return true;
            }
            catch (Exception e) { LastError = e.Message; Debug.LogWarning("Learning save failed: " + e.Message); return false; }
        }
        public void AddProfile(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.Length > 24) throw new ArgumentException("Ad 1–24 karakter olmalı.");
            Data.profiles.Add(new LearningProfile { name = name });
            Data.activeProfile = Data.profiles.Count - 1; Save();
        }
    }
}
