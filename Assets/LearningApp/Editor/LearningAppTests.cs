using System;
using System.IO;
using System.Linq;
using Deprem.Learning;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;

namespace Deprem.Learning.Tests
{
    public sealed class LearningAppTests
    {
        private string directory;
        [SetUp] public void Setup() { directory = Path.Combine(Path.GetTempPath(), "DepremLearningTests", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory); }
        [TearDown] public void Cleanup() { if (Directory.Exists(directory)) Directory.Delete(directory, true); }

        [Test] public void ReviewedCoursesAndAllGameModesLoad()
        {
            var data = LearningCatalog.Load();
            Assert.That(Resources.Load<UnityEngine.UIElements.StyleSheet>("LearningApp/LearningStyles"), Is.Not.Null);
            var child = data.Courses(false);
            Assert.That(child.Select(c => c.id), Is.EqualTo(Enumerable.Range(0, 63).Where(i => i != 16 && i != 55).Select(i => "child-" + i)));
            Assert.That(child.Select(c => c.chapter).Distinct().Count(), Is.EqualTo(21));
            Assert.That(child.Select(c => c.title).Distinct().Count(), Is.EqualTo(child.Length));
            Assert.That(child.All(c => c.exercises.Length >= 2 && c.exercises[0].kind == "info"), Is.True);
            Assert.That(data.Courses(true).Length, Is.EqualTo(26));
            Assert.That(data.Levels(false).Length, Is.EqualTo(8)); Assert.That(data.Levels(true).Length, Is.EqualTo(8));
            Assert.That(data.guides.Length, Is.EqualTo(15)); Assert.That(data.badges.Length, Is.EqualTo(26));
            Assert.That(data.bagHints.Length, Is.EqualTo(3));
            Assert.That(data.items.Count(i => !string.IsNullOrEmpty(i.reason)), Is.EqualTo(12));
            foreach (var badge in data.badges) Assert.That(Resources.Load<Texture2D>("LearningApp/Badges/" + badge.id), Is.Not.Null, badge.id);
            foreach (var c in data.courses)
            {
                Assert.That(c.exercises, Is.Not.Empty, c.id);
                foreach (var e in c.exercises.Where(e => e.kind != "info")) Assert.That(e.choices.Count(a => a.correct), Is.EqualTo(1), c.id + ": " + e.prompt);
            }
        }
        [Test] public void AllImportedArtAndGameItemReferencesResolve()
        {
            var data = LearningCatalog.Load();
            foreach (var art in data.art) Assert.That(Resources.Load<Texture2D>(art.resource), Is.Not.Null, art.key);
            foreach (var level in data.levels)
                foreach (string id in (level.items ?? Array.Empty<string>()).Concat(level.goodItems ?? Array.Empty<string>()).Concat(level.badItems ?? Array.Empty<string>()).Concat(level.memoryPads ?? Array.Empty<string>()))
                    Assert.That(data.Item(id), Is.Not.Null, level.id + ": " + id);
        }
        [Test] public void ChildLessonsAndQuizRetriesUseIllustrationsForTheDisplayedSetting()
        {
            var data = LearningCatalog.Load();
            var keys = data.art.Where(a => a.resource.StartsWith("LearningApp/ReviewScenes/")).Select(a => a.key).ToHashSet();
            var exercises = data.Courses(false).SelectMany(c => c.exercises).Concat(data.ChildQuizQuestions);
            foreach (var q in exercises)
            {
                Assert.That(keys.Contains(q.SceneArt), Is.True, q.id ?? q.title);
                foreach (var variant in q.sceneVariants ?? Array.Empty<LearningSceneVariant>())
                {
                    var supportedScenarios = q.DailyScenarios().Concat(q.previousDailySituations ?? Array.Empty<string>());
                    Assert.That(supportedScenarios, Does.Contain(variant.situation), q.id);
                    Assert.That(keys.Contains(variant.art), Is.True, q.id);
                }
            }
            var window = data.ChildQuizQuestions.Single(q => q.id == "safe-choice/indoor-cover-safety-window");
            var retry = window.WithShuffledChoices();
            retry.situation = window.reviewSituation;
            Assert.That(window.SceneArt, Is.EqualTo("story-room"));
            Assert.That(retry.SceneArt, Is.EqualTo("story-school"));
        }

        [Test] public void NativeAppStartsBeforeEveryIntegratedScene()
        {
            var enabled = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();
            Assert.That(enabled.Length, Is.EqualTo(MinigameSceneCatalog.OrderedScenePaths.Length));
            Assert.That(enabled[0].path, Is.EqualTo(Editor.LearningAppBuilder.ScenePath));
            foreach (string route in new[] { "esik", "next-wave" })
                Assert.That(enabled.Any(s => Path.GetFileNameWithoutExtension(s.path) == LearningGameBridge.RouteScene(route)), Is.True, route);
            Assert.That(enabled.Select(scene => scene.path), Is.EqualTo(MinigameSceneCatalog.OrderedScenePaths));
            Assert.That(enabled.Any(scene => scene.path == MinigameSceneCatalog.AdventurePath), Is.False);
            Assert.That(enabled.Any(scene => Path.GetFileNameWithoutExtension(scene.path) == "Minigame_AidDesk"), Is.False);
            Assert.That(enabled.Any(scene => scene.path == MinigameSceneCatalog.QuakeWorkshopPath), Is.False);
            Assert.That(LearningGameBridge.RouteScene("aid-desk"), Is.Null);
            Assert.That(LearningGameBridge.RouteScene("quake-workshop"), Is.Null);
            Assert.That(LearningGameBridge.RouteScene("seweriously-flooded"), Is.Null);
            Assert.That(LearningGameBridge.RouteScene("minigames"), Is.Null);
            Assert.That(enabled.Any(scene => scene.path == MinigameSceneCatalog.FiretruckPath), Is.False);
            Assert.That(enabled.Any(scene => scene.path.StartsWith("Assets/JamGames/SeweriouslyFlooded/", StringComparison.Ordinal)), Is.False);
            Assert.That(enabled.Count(scene => scene.path.StartsWith("Assets/Esik/Scenes/")), Is.EqualTo(5));
            Assert.That(enabled.Any(scene => scene.path.StartsWith("Assets/Esik3D/Scenes/")), Is.False);
            Assert.That(Resources.Load<TextAsset>("JamGames/KagitUstunde"), Is.Not.Null);
            Assert.That(Resources.Load<TextAsset>("JamGames/RewriteIt"), Is.Not.Null);
            Assert.That(LearningGameBridge.RouteScene("story"), Is.Null);
            Assert.That(LearningGameBridge.RouteScene("../../arbitrary"), Is.Null);
        }

        [Test] public void EsikPhoneControlsUseAStickAndKeepTheActionButtons()
        {
            var controls = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Esik/Prefabs/PhoneControls.prefab");
            var stick = controls.GetComponentsInChildren<OnScreenStick>().Single();
            Assert.That(stick.controlPath, Is.EqualTo("<Gamepad>/leftStick"));
            var buttons = controls.GetComponentsInChildren<OnScreenButton>().Select(button => button.controlPath).ToArray();
            Assert.That(buttons, Is.SupersetOf(new[] { "<Keyboard>/e", "<Keyboard>/space", "<Keyboard>/escape" }));
            Assert.That(buttons.Intersect(new[] { "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d" }), Is.Empty);
        }

        [Test] public void ReadingAnAdultArticlePreservesTheChildsUnfinishedExercise()
        {
            var profile = new LearningProfile { resumeCourse = "child-1", resumeExercise = 2, resumeMistakes = 1 };
            profile.CompleteCourse("adult-0", new DateTime(2026, 10, 1));
            Assert.That((profile.resumeCourse, profile.resumeExercise, profile.resumeMistakes), Is.EqualTo(("child-1", 2, 1)));
        }
        [Test] public void CourseReplayDoesNotFarmXpOrDuplicateCompletion()
        {
            var p = new LearningProfile(); var now = new DateTime(2026, 10, 1);
            Assert.That(p.CompleteCourse("child-0", now), Is.True); Assert.That(p.CompleteCourse("child-0", now), Is.False);
            Assert.That(p.xp, Is.EqualTo(30)); Assert.That(p.completed.Count, Is.EqualTo(1)); Assert.That(p.streak, Is.EqualTo(1));
        }
        [TestCase("bag", 120)] [TestCase("sort", 95)] [TestCase("match", 110)] [TestCase("quiz", 110)]
        [TestCase("danger", 125)] [TestCase("catch", 95)] [TestCase("sequence", 115)] [TestCase("memory", 110)]
        public void SourceScoringUsesActionSpeedAccuracyAndStarBoundaries(string type, int actionPoints)
        {
            var level = new LearningLevel { type = type };
            int target = type == "catch" ? 42 : type == "sort" ? 26 : 30;
            var fast = level.ScoreRound(4, 0, target - 1);
            Assert.That(fast, Is.EqualTo((3, actionPoints * 4 + 18 + 180, 18, 180)));
            int grace = (int)Math.Floor(target * 1.35 + .5);
            Assert.That(level.ScoreRound(4, 1, grace), Is.EqualTo((2, actionPoints * 4 + 120, 0, 120)));
            Assert.That(level.ScoreRound(4, 0, grace + 1).stars, Is.EqualTo(1));
            Assert.That(level.ScoreRound(4, 4, target).accuracy, Is.Zero);
        }
        [Test] public void OldOutOfOrderGamesRetainAccessAndModesAreIndependent()
        {
            var catalog = LearningCatalog.Load(); var child = catalog.Levels(false); var adult = catalog.Levels(true);
            var p = new LearningProfile(); Assert.That(p.UnlockedGames(child), Is.EqualTo(1));
            p.CompleteGame(child[4].SaveId, 2, 600, DateTime.Today);
            Assert.That(p.UnlockedGames(child), Is.EqualTo(6)); Assert.That(p.UnlockedGames(adult), Is.EqualTo(1));
            p.CompleteGame(child[7].SaveId, 2, 600, DateTime.Today);
            Assert.That(p.UnlockedGames(child), Is.EqualTo(8));
        }
        [Test] public void BestLessonRewardAndProfileScopedResetSurviveReopening()
        {
            var path = Path.Combine(directory, "receipt.json"); var s = new LearningProgress(path);
            s.Data.Active.CompleteCourse("child-0", DateTime.Today, 60);
            s.Data.Active.CompleteCourse("child-0", DateTime.Today, 20);
            Assert.That(s.Data.Active.courseScores.Single().best, Is.EqualTo(60));
            s.AddProfile("Efe"); s.Data.Active.CompleteCourse("adult-0", DateTime.Today, 20);
            var id = s.Data.Active.id;
            s.Data.Active.ResetLearning(); Assert.That(s.Save(), Is.True);
            var read = new LearningProgress(path).Data;
            Assert.That(read.Active.id, Is.EqualTo(id)); Assert.That(read.Active.name, Is.EqualTo("Efe"));
            Assert.That(read.Active.xp, Is.Zero); Assert.That(read.Active.courseScores, Is.Empty);
            Assert.That(read.profiles[0].xp, Is.EqualTo(30)); Assert.That(read.profiles[0].courseScores.Single().best, Is.EqualTo(60));
        }
        [Test] public void StreakHandlesSameDayConsecutiveDayAndMissedDay()
        {
            var p = new LearningProfile(); var start = new DateTime(2026, 9, 29);
            p.RecordActivity(start); p.RecordActivity(start); p.RecordActivity(start.AddDays(1));
            Assert.That(p.streak, Is.EqualTo(2)); Assert.That(p.DisplayStreak(start.AddDays(3)), Is.EqualTo(0));
            p.RecordActivity(start.AddDays(3)); Assert.That(p.streak, Is.EqualTo(1)); Assert.That(p.longestStreak, Is.EqualTo(2));
        }
        [Test] public void ModeResultsStaySeparateAndBestScoreNeverRegresses()
        {
            var p = new LearningProfile(); p.CompleteGame("child:bag-packing", 3, 1000, DateTime.Now);
            p.CompleteGame("child:bag-packing", 1, 100, DateTime.Now); p.CompleteGame("adult:bag-packing", 2, 850, DateTime.Now);
            Assert.That(p.results.Count, Is.EqualTo(2)); Assert.That(p.results[0].stars, Is.EqualTo(3)); Assert.That(p.results[0].score, Is.EqualTo(1000)); Assert.That(p.xp, Is.EqualTo(40));
        }
        [Test] public void RestartRestoresProfilePlanLessonCheckpointAndMistakes()
        {
            string path = Path.Combine(directory, "save.json"); var store = new LearningProgress(path);
            store.AddProfile("İdil"); var p = store.Data.Active;
            p.adult = true; p.Plan("meetingPoint").value = "Okul bahçesi"; p.Plan("bag:check").done = true;
            p.resumeCourse = "adult-3"; p.resumeExercise = 1; p.resumeMistakes = 1;
            p.RecordMistake("Soru?", "Yanlış", "Doğru"); Assert.That(store.Save(), Is.True);
            var restored = new LearningProgress(path).Data.Active;
            Assert.That(restored.name, Is.EqualTo("İdil")); Assert.That(restored.adult, Is.True);
            Assert.That(restored.Plan("meetingPoint").value, Is.EqualTo("Okul bahçesi")); Assert.That(restored.Plan("bag:check").done, Is.True);
            Assert.That(restored.resumeCourse, Is.EqualTo("adult-3")); Assert.That(restored.resumeMistakes, Is.EqualTo(1)); Assert.That(restored.mistakes[0].correct, Is.EqualTo("Doğru"));
            Assert.That(new LearningProgress(path).Data.profiles[0].plan.Count, Is.EqualTo(0));
        }
        [Test] public void LegacyMistakeReportOnlyAssignsUnambiguousQuestionsToAnAgeMode()
        {
            var store = new LearningProgress(Path.Combine(directory, "mistakes.json"));
            var child = new LearningExercise { prompt = "Yetişkin sorusu", previousPrompt = "Eski çocuk sorusu" };
            var parent = new LearningExercise { prompt = "Yetişkin sorusu" };
            var shared = new LearningExercise { prompt = "Ortak soru" };
            var catalog = new LearningCatalog {
                courses = new[] { new LearningCourse { exercises = new[] { child, shared } } },
                levels = new[] { new LearningLevel { adult = true, questions = new[] { parent, shared } } }
            };
            foreach (var prompt in new[] { child.previousPrompt, parent.prompt, shared.prompt })
                store.Data.Active.mistakes.Add(new LearningMistake { question = prompt, count = 2 });
            store.RecoverMistakeModes(catalog);
            var saved = new LearningProgress(store.SavePath).Data.Active.mistakes;
            Assert.That(saved[0].mode, Is.EqualTo("child"));
            Assert.That(saved[1].mode, Is.EqualTo("adult"));
            Assert.That(saved[2].mode, Is.Null.Or.Empty);
            Assert.That(saved[0].lastAt, Is.Zero);
        }
        [Test] public void DamagedPrimaryRecoversPreviousValidGeneration()
        {
            string path = Path.Combine(directory, "save.json"); var store = new LearningProgress(path);
            store.Data.Active.name = "Ada"; store.Save(); store.Data.Active.xp = 30; store.Save();
            File.WriteAllText(path, "{broken"); var restored = new LearningProgress(path);
            Assert.That(restored.Data.Active.name, Is.EqualTo("Ada")); Assert.That(restored.Save(), Is.True);
            Assert.That(File.Exists(path + ".corrupt"), Is.True);
            Assert.That(new LearningProgress(path).Data.Active.name, Is.EqualTo("Ada"));
        }
        [Test] public void OldLocalSavesLoseHealthNotesWithoutLosingProgress()
        {
            string path = Path.Combine(directory, "old-save.json");
            const string legacy = @"{""version"":1,""profiles"":[{
                ""name"":""Ada"",""xp"":90,""plan"":[{""key"":""medicalNotes"",""value"":""legacy-health-note""},
                {""key"":""firstAid:check"",""done"":true},{""key"":""meetingPoint"",""value"":""Park""}],
                ""mistakes"":[{""questionId"":""child-16/q1"",""question"":""Eski soru"",""mode"":""child""}]
            }]}";
            File.WriteAllText(path, legacy);
            var store = new LearningProgress(path);
            store.RecoverMistakeModes(LearningCatalog.Load());
            Assert.That(store.Data.Active.xp, Is.EqualTo(90));
            Assert.That(store.Data.Active.plan.Single().value, Is.EqualTo("Park"));
            Assert.That(store.Data.Active.mistakes, Is.Empty);
            Assert.That(File.ReadAllText(path), Does.Not.Contain("legacy-health-note"));
            Assert.That(File.ReadAllText(path + ".bak"), Does.Not.Contain("legacy-health-note"));
        }

        [Test] public void EmptyProfileNameIsRejectedWithoutChangingActiveProfile()
        {
            var store = new LearningProgress(Path.Combine(directory, "save.json"));
            Assert.Throws<ArgumentException>(() => store.AddProfile("   "));
            Assert.That(store.Data.profiles.Count, Is.EqualTo(1));
        }
        [Test] public void RandomizedRoundsUseOriginalPoolsWithoutMutatingCatalog()
        {
            var data = LearningCatalog.Load();
            foreach (var level in data.levels)
            {
                string original = JsonUtility.ToJson(level); var round = level.CreateRound();
                Assert.That(JsonUtility.ToJson(level), Is.EqualTo(original));
                if (level.type == "bag") { Assert.That(round.correctItems.Length, Is.EqualTo(level.correctCount)); Assert.That(round.correctItems.All(i => level.correctPool.Contains(i)), Is.True); }
                if (level.type == "sort") Assert.That(round.packItems.Length, Is.EqualTo(level.packCount));
                if (level.type == "match") Assert.That(round.targets.Length, Is.EqualTo(level.matchCount));
                if (level.type == "quiz") Assert.That(round.questions.Length, Is.EqualTo(level.questionCount > 0 ? Math.Min(level.questionCount, level.questions.Length) : level.questions.Length));
            }
        }

        [Test] public void NarrationCoversEveryLessonChoiceFeedbackAndGuideWithPlayableAudio()
        {
            var voices = LearningNarrationCatalog.Load();
            Assert.That(voices, Is.Not.Null);
            Assert.That(voices.voice, Does.StartWith("Nisa - Encouraging, Friendly and Soft"));
            Assert.That(voices.synthetic, Is.True);
            var entries = voices.entries.ToDictionary(e => e.text, StringComparer.Ordinal);
            void Covered(string text) { if (!string.IsNullOrWhiteSpace(text)) Assert.That(entries.ContainsKey(text), Is.True, text); }
            var catalog = LearningCatalog.Load();
            foreach (var course in catalog.courses)
                foreach (var exercise in course.exercises)
                {
                    foreach (string text in new[] { exercise.title, exercise.text, exercise.situation, exercise.reviewSituation, exercise.prompt, exercise.tip, exercise.success }) Covered(text);
                    Covered(exercise.dailyPrompt);
                    foreach (var scene in exercise.DailyScenarios()) Covered(scene);
                    foreach (var choice in exercise.dailyChoices ?? Array.Empty<LearningChoice>()) Covered(choice.label);
                    foreach (var choice in exercise.choices) { Covered(choice.label); Covered(choice.feedback); }
                }
            foreach (var level in catalog.levels)
            {
                Covered(level.instruction);
                foreach (var question in level.questions ?? Array.Empty<LearningExercise>())
                {
                    Covered(question.situation); Covered(question.reviewSituation); Covered(question.prompt); Covered(question.tip);
                    foreach (var scenario in question.DailyScenarios()) Covered(scenario);
                    foreach (var choice in question.choices) { Covered(choice.label); Covered(choice.feedback); }
                }
            }
            foreach (var question in catalog.choicePractice)
            {
                Covered(question.prompt); Covered(question.tip); Covered(question.success);
                foreach (var scene in question.DailyScenarios()) Covered(scene);
                foreach (var choice in question.choices) Covered(choice.label);
            }
            foreach (var guide in catalog.guides)
            { Covered(guide.title); Covered(guide.summary); foreach (string point in guide.points) Covered(point); }
            Covered("Dışarıda güvenli yer hangisi?");
            foreach (var entry in voices.entries.GroupBy(e => e.resource).Select(g => g.First()))
            {
                var clip = Resources.Load<AudioClip>(entry.resource);
                Assert.That(clip, Is.Not.Null, entry.resource);
                Assert.That(clip.length, Is.GreaterThan(.15f), entry.text);
                Assert.That(clip.channels, Is.EqualTo(1), entry.resource);
                Resources.UnloadAsset(clip);
            }
        }

        [Test] public void NarrationPreferencesMigrateOldSavesAndRemainPerProfile()
        {
            string path = Path.Combine(directory, "old-save.json");
            File.WriteAllText(path, "{\"version\":1,\"profiles\":[{\"name\":\"Ada\",\"xp\":90,\"completed\":[\"child-0\"]}]}");
            var store = new LearningProgress(path);
            Assert.That(store.Data.Active.voiceEnabled, Is.True);
            Assert.That(store.Data.Active.voiceAutoplay, Is.True);
            Assert.That(store.Data.Active.voiceVolume, Is.EqualTo(.9f).Within(.001f));
            store.Data.Active.voiceEnabled = false; store.Data.Active.voiceAutoplay = false; store.Data.Active.voiceVolume = .4f;
            store.AddProfile("Can");
            Assert.That(store.Data.Active.voiceEnabled, Is.True);
            Assert.That(store.Save(), Is.True);
            var saved = new LearningProgress(path).Data;
            Assert.That(saved.profiles[0].xp, Is.EqualTo(90));
            Assert.That(saved.profiles[0].completed, Does.Contain("child-0"));
            Assert.That(saved.profiles[0].voiceEnabled, Is.False);
            Assert.That(saved.profiles[0].voiceAutoplay, Is.False);
            Assert.That(saved.profiles[0].voiceVolume, Is.EqualTo(.4f).Within(.001f));
            Assert.That(saved.profiles[1].voiceEnabled, Is.True);
        }
    }
}
