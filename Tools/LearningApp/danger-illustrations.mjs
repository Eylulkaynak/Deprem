const cards = {
  'use-elevator': {
    label: 'Sarsıntıda asansöre binmek', safeLabel: 'Çök-Kapan-Tutun', safeTextureKey: 'quiz-drop-cover-hold',
    safetyTip: 'Asansör tehlikelidir. Sarsıntı bitene kadar yerinde kal.',
  },
  'run-window': {
    label: 'Sarsıntıda pencereye koşmak', safeLabel: 'Başını koru', safeTextureKey: 'quiz-protect-head',
    safetyTip: 'Cam kırılabilir ve seni kesebilir. Pencereden ve camdan uzak dur.',
  },
  'light-match': {
    label: 'Gaz kokusu varken çakmak yakmak', safeLabel: 'Yetkiliye haber ver', safeTextureKey: 'quiz-report-gas',
    safetyTip: 'Gaz kokusu varsa çakmak yakma, düğmeye basma.',
  },
  'touch-wire': {
    label: 'Kopmuş kabloya dokunmak', safeLabel: 'Uzak dur', safeTextureKey: 'quiz-stay-away',
    safetyTip: 'Kopmuş kabloya dokunma ve su dökme.',
  },
  'run-stairs': {
    label: 'Sarsıntıda merdivene koşmak', safeLabel: 'Çök-Kapan-Tutun', safeTextureKey: 'quiz-drop-cover-hold',
    safetyTip: 'Koşmak düşmene yol açar. Sallanma durana kadar güvenli yerinde kal.',
  },
  'drop-cover-hold': { label: 'Çök-kapan-tutun yapmak' },
  'meet-family': { label: 'Toplanma alanında aileyle buluşmak' },
  'stay-away': { label: 'Kopmuş kablodan uzak durmak' },
};

export function applyDangerIllustrations(catalog) {
  for (const level of catalog.levels.filter(level => level.type === 'danger')) {
    level.previewTextureKey = 'quiz-run-window';
    for (const action of level.actions) {
      const card = cards[action.id];
      if (!card) throw new Error('Missing illustrated hazard card: ' + action.id);
      Object.assign(action, card, { textureKey: 'quiz-' + action.id });
    }
  }
}
