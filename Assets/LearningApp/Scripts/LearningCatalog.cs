using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Deprem.Learning
{
    [Serializable] public sealed class LearningCatalog
    {
        public int version;
        public LearningCourse[] courses;
        public LearningArt[] art;
        public LearningGuide[] guides;
        public LearningField[] planFields, checklist;
        public LearningItem[] items;
        public LearningLevel[] levels;
        public string[] bagHints;
        public LearningBadge[] badges;
        public LearningDailySummaryLine[] dailySummaryLines;
        public LearningReviewSetting[] reviewSettings;
        public LearningExercise[] choicePractice;
        public static LearningCatalog Load() => JsonUtility.FromJson<LearningCatalog>(Resources.Load<TextAsset>("LearningApp/catalog").text);
        public LearningCourse[] Courses(bool adult) => courses.Where(c => c.adult == adult).ToArray();
        public LearningLevel[] Levels(bool adult) => levels.Where(c => c.adult == adult).ToArray();
        public LearningExercise[] ChildQuizQuestions => levels?.FirstOrDefault(l => !l.adult && l.id == "safe-choice")?.questions ?? Array.Empty<LearningExercise>();
        private LearningExercise[] childDailyQuestions;
        public LearningExercise[] ChildDailyQuestions => childDailyQuestions ??= Courses(false)
            .SelectMany(c => c.exercises).Where(e => e.kind == "question").Concat(ChildQuizQuestions)
            .Concat(choicePractice ?? Array.Empty<LearningExercise>()).ToArray();
        public LearningItem Item(string id) => items.FirstOrDefault(i => i.id == id);
        public string ReviewSceneFor(LearningExercise exercise)
        {
            var theme = dailySummaryLines?.FirstOrDefault(line => line.skill == exercise.skill)?.reviewScene ?? "scene-home";
            var setting = reviewSettings?.FirstOrDefault(place => place.openings.Any(opening =>
                exercise.situation?.StartsWith(opening, StringComparison.Ordinal) == true));
            return setting == null || setting.scenes.Contains(theme) ? theme : setting.scenes[0];
        }
        public LearningExercise[] Questions(bool adult) => Courses(adult).SelectMany(c => c.exercises)
            .Concat(Levels(adult).SelectMany(l => l.questions ?? Array.Empty<LearningExercise>()))
            .Where(e => !string.IsNullOrEmpty(e.prompt)).ToArray();

        internal static LearningExercise FindSavedQuestion(LearningExercise[] bank, LearningMistake mistake)
        {
            if (!string.IsNullOrEmpty(mistake.questionId))
                return Array.Find(bank, e => e.id == mistake.questionId);
            var matches = bank.Where(e => e.MatchesPrompt(mistake.question)).ToArray();
            if (matches.Length <= 1) return matches.FirstOrDefault();
            return matches.FirstOrDefault(e => e.choices?.Any(a => a.correct && a.label == mistake.correct) == true);
        }
    }
    [Serializable] public sealed class LearningArt { public string key, resource; }
    [Serializable] public sealed class LearningSceneVariant { public string situation, art; }
    [Serializable] public sealed class LearningDailySummaryLine { public string skill, text, reviewScene; }
    [Serializable] public sealed class LearningReviewSetting { public string[] openings, scenes; }
    [Serializable] public sealed class LearningBadge { public string id, title, description; }
    [Serializable] public sealed class LearningCourse
    {
        public string id, title, subtitle, chapter, icon;
        public bool adult;
        public LearningExercise[] exercises;
    }
    [Serializable] public sealed class LearningExercise
    {
        public string id, skill, situation, reviewSituation, dailyPrompt;
        public string sceneArt;
        public LearningSceneVariant[] sceneVariants;
        public string SceneArt => sceneVariants?.FirstOrDefault(v => v.situation == situation)?.art ?? sceneArt;
        public string[] promptAliases;
        public string[] dailySituations, retryFor, previousDailySituations, previousRetryFor;
        public LearningChoice[] dailyChoices;
        public string kind, title, prompt, previousPrompt, text, displayText, hint, tip, success, icon;
        public LearningChoice[] choices;
        public bool MatchesPrompt(string saved) => !string.IsNullOrEmpty(saved) &&
            (prompt == saved || previousPrompt == saved || (promptAliases != null && Array.IndexOf(promptAliases, saved) >= 0));
        public bool IsQuizQuestion => id?.StartsWith("safe-choice/", StringComparison.Ordinal) == true;
        public bool IsChoicePractice => id?.StartsWith("daily-choice/", StringComparison.Ordinal) == true;
        public bool UsesScenario(string scene) => situation == scene || prompt?.StartsWith(scene + " ", StringComparison.Ordinal) == true;
        public IEnumerable<string> DailyScenarios()
        {
            var scenes = dailySituations ?? Array.Empty<string>();
            return IsQuizQuestion ? new[] { situation, reviewSituation }.Concat(scenes).Where(s => !string.IsNullOrEmpty(s)).Distinct() : scenes;
        }
        public bool CanResumeDaily(string savedId, string scene) =>
            (savedId == id || retryFor?.Contains(savedId) == true || previousRetryFor?.Contains(savedId) == true) &&
            (DailyScenarios().Contains(scene) || previousDailySituations?.Contains(scene) == true);
        public LearningExercise WithShuffledChoices(System.Random random = null, LearningChoice[] options = null)
        {
            var copy = (LearningExercise)MemberwiseClone();
            copy.choices = (options ?? choices).OrderBy(_ => random?.NextDouble() ?? UnityEngine.Random.value).ToArray();
            return copy;
        }
        public LearningExercise ForDaily(string scene, int seed)
        {
            var copy = WithShuffledChoices(new System.Random(seed), dailyChoices?.Length > 0 ? dailyChoices : null);
            copy.situation = scene;
            if (!string.IsNullOrEmpty(dailyPrompt)) copy.prompt = dailyPrompt;
            return copy;
        }
        public LearningExercise ForReview(bool anotherSituation = false)
        {
            var copy = WithShuffledChoices();
            if ((anotherSituation || string.IsNullOrEmpty(situation)) && !string.IsNullOrEmpty(reviewSituation))
                copy.situation = reviewSituation;
            return copy;
        }
    }
    [Serializable] public sealed class LearningChoice { public string label, icon, feedback, practiceId, previousPracticeId; public bool correct; }
    [Serializable] public sealed class LearningGuide { public string title, tag, summary, iconKey; public bool adult; public string[] points; }
    [Serializable] public sealed class LearningField { public string key, label, placeholder; }
    [Serializable] public sealed class LearningItem { public string id, label, textureKey, sortZone, purpose, reason; }
    [Serializable] public sealed class LearningTarget
    {
        public string id, label, accepts, textureKey;
        public bool dangerous;
        public string safetyTip, safeLabel, safeTextureKey;
    }
    [Serializable] public sealed class LearningRound { public LearningTarget[] steps; public string prompt, hint; }
    [Serializable] public sealed class LearningPair { public string itemId, targetLabel; }
    [Serializable] public sealed class LearningCatchSpawn { public string id; public float x, at; public bool good; }
    [Serializable] public sealed class LearningLevel
    {
        public string id, type, title, shortTitle, instruction, previewTextureKey, successMessage;
        public bool adult;
        public string[] items, correctItems, packItems, goodItems, badItems, memoryPads, sequence;
        public string[] correctPool, packPool, negativePool;
        public LearningPair[] pairPool;
        public LearningCatchSpawn[] catchSpawns;
        public int catchTarget, sequenceLength, correctCount, packCount, negativeCount, matchCount, questionCount;
        public int catchSpawnDelay, catchMinSpawnDelay, catchSpawnStep, catchMaxOnScreen;
        public float catchGoodChance;
        public LearningTarget[] targets, actions, steps;
        public LearningRound[] rounds;
        public LearningExercise[] questions;
        public string SaveId => (adult ? "adult:" : "child:") + id;
        public int ActionPoints => type switch
        {
            "bag" => 120, "sort" or "catch" => 95, "match" or "quiz" or "memory" => 110,
            "sequence" => 115, "danger" => 125, _ => 100
        };
        public (int stars, int score, int speed, int accuracy) ScoreRound(int actions, int mistakes, int seconds)
        {
            seconds = Math.Max(1, seconds);
            int target = type == "catch" ? 42 : 10 + actions * (type == "sort" ? 4 : 5);
            int speed = Math.Max(0, (target - seconds) * 18);
            int accuracy = Math.Max(0, 180 - mistakes * 60);
            int stars = mistakes == 0 && seconds <= target ? 3 :
                mistakes <= 1 && seconds <= (int)Math.Floor(target * 1.35 + 0.5) ? 2 : 1;
            return (stars, actions * ActionPoints + speed + accuracy, speed, accuracy);
        }
        public LearningLevel CreatePracticeQuiz()
        {
            var round = (LearningLevel)MemberwiseClone();
            int count = questionCount > 0 ? Math.Min(questionCount, questions.Length) : questions.Length;
            round.questions = new LearningExercise[count];
            return round;
        }
        public LearningLevel CreateRound()
        {
            var round = JsonUtility.FromJson<LearningLevel>(JsonUtility.ToJson(this));
            T[] Pick<T>(T[] pool, int count) => pool.OrderBy(_ => UnityEngine.Random.value).Take(Math.Max(0, count)).ToArray();
            if (type == "bag")
            {
                round.correctItems = Pick(correctPool, correctCount);
                round.items = round.correctItems.Concat(Pick(negativePool, negativeCount)).OrderBy(_ => UnityEngine.Random.value).ToArray();
            }
            if (type == "sort")
            {
                round.packItems = Pick(packPool, packCount);
                round.items = round.packItems.Concat(Pick(negativePool, negativeCount)).OrderBy(_ => UnityEngine.Random.value).ToArray();
            }
            if (type == "match")
            {
                var pairs = Pick(pairPool, matchCount); round.items = pairs.Select(p => p.itemId).ToArray();
                round.targets = pairs.Select(p => new LearningTarget { id = p.itemId, accepts = p.itemId, label = p.targetLabel }).ToArray();
            }
            if (type == "quiz")
            {
                round.questions = Pick(round.questions, questionCount > 0 ? questionCount : questions.Length);
                foreach (var question in round.questions) question.choices = Pick(question.choices, question.choices.Length);
            }
            return round;
        }
    }
}
