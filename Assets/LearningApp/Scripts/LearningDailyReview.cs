using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Deprem.Learning
{
    [Serializable] public sealed class LearningDailyCard
    {
        public string sourceId, questionId, variantId, situation, missedChoiceId;
        public string[] relatedSourceIds;
        public int shuffleSeed, sourceCount;
        public bool answered, correct;
        public IEnumerable<string> Sources => new[] { sourceId }.Concat(relatedSourceIds ?? Array.Empty<string>());
        public string ContentId => string.IsNullOrEmpty(variantId) ? questionId : variantId;
    }

    [Serializable] public sealed class LearningDailyTopic
    {
        public string skill, retryChoiceId;
        public string[] recalledChoiceIds;
        public int nextDay, correctDays, sourceCount;
    }

    [Serializable] public sealed class LearningDailyReview
    {
        // Index zero is a missed recall. Each successful practice day advances one step.
        private static readonly int[] Intervals = { 1, 2, 4, 7, 14, 30 };
        public string date;
        public bool completed, preview;
        public string[] previousScenes, previousContentIds, previewChoiceIds;
        public List<LearningDailyCard> cards = new List<LearningDailyCard>();
        public List<LearningDailyTopic> topicSchedule = new List<LearningDailyTopic>();
        public List<string> recentScenes = new List<string>(), recentTopics = new List<string>();
        public int Answered => cards.Count(card => card.answered);
        public int Correct => cards.Count(card => card.correct && card.answered);
        public bool IsDay(DateTime day) => date == DayKey(day);
        private static string DayKey(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        private static int DayNumber(DateTime day) => (int)(day.Date.Ticks / TimeSpan.TicksPerDay);
        public int DaysUntilNext(DateTime day) => topicSchedule.Count == 0 ? 0 :
            Math.Max(0, topicSchedule.Min(topic => topic.nextDay) - DayNumber(day));

        public void Normalize()
        {
            cards ??= new List<LearningDailyCard>();
            cards.RemoveAll(card => card == null || string.IsNullOrEmpty(card.questionId));
            topicSchedule ??= new List<LearningDailyTopic>();
            topicSchedule.RemoveAll(topic => string.IsNullOrEmpty(topic?.skill));
            recentScenes ??= new List<string>(); recentTopics ??= new List<string>();
        }

        private static void Remember(List<string> history, string value)
        {
            history.Remove(value);
            history.Add(value);
        }

        public (string skill, bool recalled, int sourceCount)[] TopicResults(LearningExercise[] bank) =>
            TopicResults(bank.ToDictionary(q => q.id)).ToArray();

        private IEnumerable<(string skill, bool recalled, int sourceCount)> TopicResults(Dictionary<string, LearningExercise> byId) =>
            cards.Where(c => c.answered && byId.ContainsKey(c.questionId)).GroupBy(c => byId[c.questionId].skill)
                .Select(group => (group.Key, group.All(c => c.correct), group.Last().sourceCount));

        private void ScheduleAnsweredTopics(Dictionary<string, LearningExercise> byId,
            Dictionary<string, LearningMistake[]> byTopic, DateTime practiceDay)
        {
            // Answers are saved as they are given. Retire the dated deck once, even if the child left it unfinished.
            foreach (var result in TopicResults(byId))
            {
                if (!byTopic.TryGetValue(result.skill, out var records)) continue;
                var topic = topicSchedule.Find(t => t.skill == result.skill);
                if (topic == null) { topic = new LearningDailyTopic { skill = result.skill }; topicSchedule.Add(topic); }
                int sourceCount = result.sourceCount;
                // Saves made before calendar scheduling only contain the graded cards.
                if (sourceCount == 0) sourceCount = records.Sum(m => m.count);
                if (sourceCount > topic.sourceCount) topic.correctDays = 0;
                topic.correctDays = result.recalled ? Math.Min(topic.correctDays + 1, Intervals.Length - 1) : 0;
                topic.sourceCount = sourceCount;
                topic.nextDay = DayNumber(practiceDay) + Intervals[topic.correctDays];
                topic.retryChoiceId = cards.LastOrDefault(c => c.answered && !c.correct && !string.IsNullOrEmpty(c.missedChoiceId) &&
                    byId.TryGetValue(c.questionId, out var q) && q.skill == result.skill)?.missedChoiceId;
                if (result.recalled)
                    topic.recalledChoiceIds = cards.Where(c => c.answered && byId.TryGetValue(c.questionId, out var q) &&
                        q.IsChoicePractice && q.skill == result.skill).Select(c => c.questionId).Distinct().ToArray();
            }
        }

        public bool Prepare(LearningProfile profile, LearningExercise[] bank, DateTime day)
        {
            bool sameDay = IsDay(day);
            if (profile.adult || (sameDay && completed)) return false;
            var byId = bank.ToDictionary(q => q.id);
            int removed = 0;
            if (sameDay)
            {
                // A content update can retire a card overnight. Keep the other answers.
                removed = cards.RemoveAll(c => !byId.ContainsKey(c.questionId) || !byId.TryGetValue(c.ContentId, out var content) ||
                    !content.CanResumeDaily(c.questionId, c.situation));
                if (cards.Count > 0 && removed > 0 && Answered == cards.Count) { Complete(profile, day); return true; }
            }

            var byTopic = profile.mistakes.Where(m => m.mode == "child" && m.questionId != null &&
                    byId.TryGetValue(m.questionId, out var original) && !original.IsChoicePractice)
                .GroupBy(m => byId[m.questionId].skill).ToDictionary(g => g.Key,
                g => g.OrderBy(m => m.reviewWins).ThenByDescending(m => m.count).ThenByDescending(m => m.lastAt).ToArray());
            if (!sameDay && cards.Count > 0)
            {
                previousScenes = cards.Select(c => c.situation).ToArray();
                previousContentIds = cards.Select(c => c.ContentId).ToArray();
                if (DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var practiceDay))
                    ScheduleAnsweredTopics(byId, byTopic, practiceDay);
            }
            int pruned = topicSchedule.RemoveAll(t => !byTopic.ContainsKey(t.skill));
            var counts = byTopic.ToDictionary(pair => pair.Key, pair => pair.Value.Sum(m => m.count));
            bool changed = removed > 0 || pruned > 0;
            // Older saves keep the actual selected label, even when the options were shuffled.
            foreach (var record in byTopic.Values.SelectMany(records => records))
                changed |= record.RestoreChoice(byId[record.questionId]);
            if (sameDay && cards.Count > 0)
            {
                // A quiz or course between visits precedes the next answer. Keep already graded cards' snapshots.
                foreach (var card in cards.Where(c => !c.answered && c.sourceCount > 0))
                {
                    if (!counts.TryGetValue(byId[card.questionId].skill, out int count) || count == card.sourceCount) continue;
                    card.sourceCount = count; changed = true;
                }
                if (!preview || Answered > 0) return changed;
            }
            var schedule = topicSchedule.ToDictionary(t => t.skill);
            int today = DayNumber(day);
            bool RetryDue(string skill) => schedule.TryGetValue(skill, out var t) && t.correctDays == 0 && t.nextDay <= today;
            var focus = byTopic.Keys.Where(skill => !schedule.TryGetValue(skill, out var t) || t.nextDay <= today || counts[skill] > t.sourceCount)
                .OrderByDescending(RetryDue).ThenBy(skill => byTopic[skill][0].reviewWins >= 2)
                .ThenBy(skill => recentTopics.IndexOf(skill)).ThenBy(skill => byTopic[skill][0].reviewWins)
                .ThenByDescending(skill => counts[skill]).ThenByDescending(skill => byTopic[skill][0].lastAt).ToList();
            if (focus.Count == 0)
            {
                changed |= !string.IsNullOrEmpty(date) || cards.Count > 0;
                cards.Clear(); completed = preview = false; date = null;
                return changed;
            }
            int retryCount = focus.TakeWhile(RetryDue).Count();
            var pending = focus.ToDictionary(skill => skill, skill =>
            {
                var ids = byTopic[skill].OrderByDescending(m => m.lastAt)
                    .SelectMany(m => m.pendingChoiceIds ?? Enumerable.Empty<string>()).Distinct();
                if (RetryDue(skill)) ids = new[] { schedule[skill].retryChoiceId }.Concat(ids).Distinct();
                else if (schedule.TryGetValue(skill, out var prior) && prior.nextDay <= today && prior.sourceCount == counts[skill])
                    ids = ids.Concat(prior.recalledChoiceIds ?? Array.Empty<string>()).Distinct();
                return ids.Where(id => id != null && byId.TryGetValue(id, out var q) && q.IsChoicePractice && q.skill == skill).ToArray();
            });
            if (sameDay && cards.Count > 0)
            {
                var represented = cards.SelectMany(c => c.Sources).Where(byId.ContainsKey).Select(id => byId[id].IsQuizQuestion);
                var availableTopics = retryCount >= 3 ? focus.Take(3) : focus;
                var eligibleSources = availableTopics.SelectMany(skill => byTopic[skill]).Select(m => byId[m.questionId].IsQuizQuestion);
                var representedSkills = cards.Select(c => byId[c.questionId].skill).Distinct();
                bool newChoices = representedSkills.Any(skill => pending.TryGetValue(skill, out var ids) &&
                    !ids.SequenceEqual((previewChoiceIds ?? Array.Empty<string>()).Where(id =>
                        byId.TryGetValue(id, out var q) && q.skill == skill)));
                if (!newChoices && !eligibleSources.Except(represented).Any()) return changed;
            }
            // Reserve room for the other source after all of yesterday's missed topics.
            var firstSources = byTopic[focus[0]].Select(m => byId[m.questionId].IsQuizQuestion).Distinct().ToArray();
            if (firstSources.Length == 1)
            {
                int other = focus.FindIndex(skill => byTopic[skill].Any(m => byId[m.questionId].IsQuizQuestion != firstSources[0]));
                int slot = Math.Max(1, retryCount);
                if (other > slot) { var skill = focus[other]; focus.RemoveAt(other); focus.Insert(slot, skill); }
            }
            var previous = new HashSet<string>(previousScenes ?? Array.Empty<string>());
            var previousContent = new HashSet<string>(previousContentIds ?? Array.Empty<string>());
            var selectedScenes = new HashSet<string>();
            var selectedIds = new HashSet<string>();
            var wanted = pending.Values.SelectMany(ids => ids).ToHashSet();
            // An illustrated daily lesson can have its own recorded settings for the same quiz decision.
            IEnumerable<string> Settings(LearningExercise q) => q.retryFor?.Length > 0 && q.dailySituations?.Length > 0
                ? q.dailySituations : q.DailyScenarios();
            // A transfer uses an existing question's wording and choices. Its saved topic keeps the original mistake's ID.
            var transfers = bank.Where(q => q.retryFor?.Length > 0).SelectMany(form => form.retryFor.Where(wanted.Contains)
                .SelectMany(id => Settings(form).Select(scene => (question: byId[id], scene, variantId: form.id))));
            var options = bank.Where(q => !q.IsChoicePractice || wanted.Contains(q.id))
                .SelectMany(q => Settings(q).Select(scene => (question: q, scene, variantId: (string)null))).Concat(transfers)
                .ToLookup(option => option.question.skill);
            var remainingRetries = focus.Take(Math.Min(3, retryCount)).ToDictionary(skill => skill,
                skill => options[skill].Select(o => o.scene).Where(scene => !previous.Contains(scene) &&
                    !byId[byTopic[skill][0].questionId].UsesScenario(scene)).ToHashSet());
            var random = new System.Random(UnityEngine.Random.Range(0, int.MaxValue));
            cards.Clear(); completed = false; preview = true; date = DayKey(day);
            // Give each weak topic a turn before adding a second case from the same topic.
            for (int pass = 0; pass < 3 && cards.Count < 3; pass++)
            {
                int before = cards.Count;
                foreach (var skill in focus)
                {
                    remainingRetries.Remove(skill);
                    var records = byTopic[skill];
                    var source = byId[records[0].questionId];
                    var topic = options[skill];
                    // Keep enough different settings for the next lesson, even with just one weak topic.
                    int todayLimit = Math.Max(1, topic.Select(o => o.scene).Distinct().Count() / 2);
                    if (cards.Count(c => c.sourceId == source.id) >= todayLimit) continue;
                    var pick = topic.Where(o => !source.UsesScenario(o.scene) && !previous.Contains(o.scene) &&
                            !selectedScenes.Contains(o.scene) && !selectedIds.Contains(o.question.id) &&
                            (o.variantId == null || (!selectedIds.Contains(o.variantId) && !records.Any(m => m.questionId == o.variantId))) &&
                            (!o.question.IsChoicePractice || !records.Any(m => m.pendingChoiceIds?.Contains(o.question.id) == true &&
                                byId[m.questionId].UsesScenario(o.scene))))
                        .OrderBy(o => o.question.IsChoicePractice ? Array.IndexOf(pending[skill], o.question.id) : int.MaxValue)
                        .ThenBy(o => o.variantId == null ? 1 : previousContent.Contains(o.variantId) ? 2 : 0)
                        // When retry topics share settings, leave the later ones a fresh case of their own.
                        .ThenBy(o => remainingRetries.Values.Count(settings => settings.Contains(o.scene)))
                        .ThenBy(o => records.Any(m => byId[m.questionId].UsesScenario(o.scene)))
                        .ThenBy(o => recentScenes.IndexOf(o.scene)).ThenBy(o => o.question.id == source.id)
                        .ThenBy(_ => random.Next()).FirstOrDefault();
                    if (pick.question == null) continue;
                    cards.Add(new LearningDailyCard { sourceId = source.id, questionId = pick.question.id, variantId = pick.variantId,
                        relatedSourceIds = records.Skip(1).Select(m => m.questionId).ToArray(), situation = pick.scene,
                        shuffleSeed = random.Next(), sourceCount = counts[skill] });
                    selectedScenes.Add(pick.scene); selectedIds.Add(pick.question.id);
                    if (pick.variantId != null) selectedIds.Add(pick.variantId);
                    if (cards.Count == 3) break;
                }
                if (before == cards.Count) break;
            }
            previewChoiceIds = cards.Select(c => byId[c.questionId].skill).Distinct().SelectMany(skill => pending[skill]).ToArray();
            foreach (var card in cards)
            {
                Remember(recentScenes, card.situation);
                Remember(recentTopics, byId[card.questionId].skill);
            }
            return true;
        }

        public LearningExercise[] Exercises(LearningExercise[] bank)
        {
            var byId = bank.ToDictionary(q => q.id);
            return cards.Select(card => {
                var exercise = byId[card.ContentId].ForDaily(card.situation, card.shuffleSeed);
                exercise.id = card.questionId;
                return exercise;
            }).ToArray();
        }

        public bool Answer(LearningProfile profile, DateTime day, int index, bool correct, string practiceId = null)
        {
            if (profile.dailyReview != this || profile.adult || !IsDay(day) || completed || index != Answered || index >= cards.Count) return false;
            preview = false;
            var card = cards[index];
            card.answered = true; card.correct = correct;
            if (!correct)
            {
                card.missedChoiceId = practiceId;
                profile.mistakes.Find(m => m.mode == "child" && m.questionId == card.sourceId)?.RememberChoice(practiceId);
            }
            else if (!cards.Any(c => c.missedChoiceId == card.questionId))
            {
                foreach (var m in profile.mistakes.Where(m => m.mode == "child" && card.Sources.Contains(m.questionId)))
                    m.pendingChoiceIds?.Remove(card.questionId);
            }
            if (Answered == cards.Count) Complete(profile, day);
            return true;
        }

        private void Complete(LearningProfile profile, DateTime day)
        {
            completed = true; preview = false;
            // Several cases on one topic count as one day's recall.
            foreach (var topic in cards.GroupBy(c => c.sourceId))
            {
                var ids = topic.SelectMany(c => c.Sources).ToHashSet();
                bool correct = topic.All(c => c.correct);
                foreach (var missed in profile.mistakes.Where(m => m.mode == "child" && ids.Contains(m.questionId)))
                    profile.AnswerReview(missed, correct);
            }
            profile.RecordActivity(day);
        }
    }
}
