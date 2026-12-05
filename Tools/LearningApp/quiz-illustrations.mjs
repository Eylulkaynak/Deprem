const illustratedPlaces = {
  'Açık alana git': 'open-area',
  'Bina dibinde bekle': 'beside-building',
  'Balkona çık': 'balcony',
  'Camdan sark': 'lean-window',
  'Asansörü dene': 'use-elevator',
  'Vitrin kenarı': 'shop-window',
  'Balkon altı': 'under-balcony',
};

export function applyQuizIllustrations(catalog) {
  const art = new Map(catalog.art.map(entry => [entry.key, entry.resource]));
  for (const level of catalog.levels.filter(level => level.type === 'quiz')) {
    level.previewTextureKey = 'quiz-drop-cover-hold';
    for (const question of level.questions) {
      if (question.prompt === 'Dışarıdaysan nereden uzak durursun?') {
        question.prompt = 'Dışarıda güvenli yer hangisi?';
        question.choices.find(choice => choice.correct).label = 'Açık alana git';
      }
      for (const choice of question.choices) {
        if (choice.icon?.startsWith('quiz-')) continue;
        const whistle = choice.icon === 'item-whistle';
        if (!whistle && art.get(choice.icon)?.startsWith('LearningApp/FieldItems/')) continue;
        const scene = choice.icon ? choice.icon.replace(/^item-/, '') : illustratedPlaces[choice.label];
        if (!scene) throw new Error('Missing quiz illustration for ' + choice.label);
        const key = 'quiz-' + scene;
        if (!art.has(key)) {
          const resource = whistle ? 'LearningApp/FieldUses/whistle' : 'LearningApp/FieldChoices/' + scene;
          catalog.art.push({ key, resource });
          art.set(key, resource);
        }
        choice.icon = key;
      }
    }
  }
}
