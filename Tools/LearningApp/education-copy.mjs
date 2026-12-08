import { readFileSync } from 'node:fs';

const copy = JSON.parse(readFileSync(new URL('./education-copy.json', import.meta.url), 'utf8'));
const feedbackFields = ['text', 'tip', 'success'];
const recordedReadings = new Set(copy.recordedReadings);

export function restoreEducationImportSource(catalog) {
  const restore = (record, fields) => {
    for (const [key, [original, published]] of Object.entries(fields || {})) {
      if (JSON.stringify(record[key] ?? null) !== JSON.stringify(published)) continue;
      if (original === null) delete record[key];
      else record[key] = structuredClone(original);
    }
  };
  const source = copy.importSource;
  for (const course of catalog.courses) {
    for (const exercise of course.exercises) restore(exercise, source.questions[exercise.id || course.id]);
  }
  for (const level of catalog.levels) {
    for (const question of level.questions || []) {
      restore(question, (level.adult ? source.adultQuiz : source.childQuiz)[question.id]);
    }
  }
}

export function applyEducationCopy(catalog) {
  const get = (table, value) => Object.hasOwn(table, value) ? table[value] : value;

  function editScenario(value, skill) {
    if (!value) return value;
    const bySkill = copy.scenariosBySkill[skill] || {};
    let revised = get(copy.scenarios, get(bySkill, value));
    for (const [original, replacement] of Object.entries(copy.scenarioPhrases)) {
      revised = revised.replaceAll(original, replacement);
    }
    return revised;
  }

  function editQuestion(question, edits = {}, legacyLabels = []) {
    const oldPrompt = question.prompt;
    const oldScenes = question.id.startsWith('safe-choice/')
      ? [question.situation, question.reviewSituation, ...(question.dailySituations || [])]
      : question.dailySituations || [];
    const scene = value => editScenario(value, question.skill);

    const prompt = value => copy.promptsBySkill[question.skill]?.[value] ?? get(copy.prompts, value);
    question.prompt = edits.prompt ?? prompt(question.prompt);
    if (question.situation && question.prompt.startsWith(question.situation + ' ')) {
      question.prompt = question.prompt.slice(question.situation.length + 1);
    }
    if (oldPrompt !== question.prompt && oldPrompt) {
      question.previousPrompt ||= oldPrompt;
      if (question.previousPrompt !== oldPrompt) {
        question.promptAliases = [...new Set([...(question.promptAliases || []), oldPrompt])];
      }
    }
    if (question.dailyPrompt) question.dailyPrompt = prompt(question.dailyPrompt);
    if (question.situation || edits.situation) question.situation = edits.situation ?? scene(question.situation);
    if (question.reviewSituation || edits.reviewSituation) question.reviewSituation = edits.reviewSituation ?? scene(question.reviewSituation);
    if (question.dailySituations) question.dailySituations = [...new Set((edits.dailySituations ?? question.dailySituations).map(scene))];
    const newScenes = question.id.startsWith('safe-choice/')
      ? [question.situation, question.reviewSituation, ...(question.dailySituations || [])]
      : question.dailySituations || [];
    const retired = oldScenes.filter(value => value && !newScenes.includes(value));
    if (retired.length) question.previousDailySituations = [...new Set([...(question.previousDailySituations || []), ...retired])];
    if (question.sceneVariants) {
      // Saved daily cards still hold the original wording and need the original illustration.
      const existing = new Set(question.sceneVariants.map(variant => variant.situation));
      for (const variant of [...question.sceneVariants]) {
        const revised = scene(variant.situation);
        if (existing.has(revised)) continue;
        question.sceneVariants.push({ situation: revised, art: variant.art });
        existing.add(revised);
      }
    }
    for (const field of feedbackFields) {
      if (question[field] || edits.explanation) question[field] = edits.explanation ?? get(copy.feedback, question[field]);
    }
    if (question.hint || edits.hint) question.hint = edits.hint ?? get(copy.hints, question.hint);
    for (const choice of [...question.choices, ...(question.dailyChoices || [])]) {
      const original = choice.label;
      const option = edits.options?.[original];
      // Mistakes saved before stable IDs can still match on the literal answer label.
      if (!legacyLabels.includes(original)) choice.label = option?.[0] ?? get(copy.options, original);
      if (option?.[1] || choice.feedback) choice.feedback = option?.[1] ?? get(copy.feedback, choice.feedback);
    }
  }

  for (const course of catalog.courses) {
    const edits = copy.courses[course.id];
    if (edits?.title) course.title = edits.title;
    if (edits?.subtitle) course.subtitle = edits.subtitle;
    for (const exercise of course.exercises) {
      if (exercise.kind === 'question') {
        editQuestion(exercise, copy.questions[exercise.id], copy.legacyOptions.courses[exercise.id]);
      } else {
        if (edits?.reading) exercise.displayText = edits.reading;
        if (recordedReadings.has(course.id) && exercise.displayText) exercise.text = exercise.displayText;
        else if (edits?.reading && edits.narration) exercise.text = edits.narration;
      }
    }
  }
  for (const level of catalog.levels) {
    const legacyOptions = level.adult ? copy.legacyOptions.adultQuiz : copy.legacyOptions.childQuiz;
    for (const question of level.questions || []) {
      editQuestion(question, (level.adult ? copy.adultQuiz : copy.questions)[question.id], legacyOptions[question.id]);
    }
  }
  for (const question of catalog.choicePractice) editQuestion(question, copy.questions[question.id]);
  for (const line of catalog.dailySummaryLines) line.text = get(copy.feedback, line.text);
  for (const setting of catalog.reviewSettings) {
    setting.openings = [...new Set([...setting.openings, ...setting.openings.map(opening => editScenario(opening))])];
  }
}
