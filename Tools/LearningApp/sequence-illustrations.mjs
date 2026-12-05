const steps = {
  'drop-cover-hold': ['Çök-Kapan-Tutun', 'quiz-drop-cover-hold'],
  'safe-exit': ['Sarsıntı bitince güvenle çık', 'sequence-safe-exit'],
  'take-bag': ['Yanındaki acil çantayı al', 'sequence-take-bag'],
  'meet-family': ['Toplanma alanında ailenle buluş', 'quiz-meet-family'],
  'protect-head': ['Başını koru', 'quiz-protect-head'],
  'stay-away': ['Kopmuş telden uzaklaş', 'quiz-stay-away'],
  'report-gas': ['Güvenli yerden haber ver', 'quiz-report-gas'],
  'send-message': ['Kısa mesaj at', 'quiz-send-message'],
};
const situations = [
  ['Evde sarsıntı başladı.', 'Sarsıntı bitince hızlı değil, kontrollü hareket edilir.'],
  ['Dışarıda sarsıntı başladı.', 'Direkler ve teller devrilebilir, bu yüzden onlardan uzak dur.'],
  ['Sarsıntı bitti. Çantan yanında.', 'Telefonu kısa mesaj ve acil durum iletişimi için kullan.'],
];

export function applySequenceIllustrations(catalog) {
  for (const id of ['safe-exit', 'take-bag']) {
    const key = 'sequence-' + id;
    if (!catalog.art.some(a => a.key === key)) catalog.art.push({ key, resource: 'LearningApp/FieldChoices/' + id });
  }
  for (const level of catalog.levels.filter(l => l.type === 'sequence')) {
    level.title = 'Adımları Sırala';
    level.previewTextureKey = 'sequence-safe-exit';
    if (!level.adult) level.instruction = 'Önce ne yaparız, sonra ne yaparız?';
    level.rounds.forEach((round, i) => {
      [round.prompt, round.hint] = situations[i];
      for (const step of round.steps) {
        [step.label, step.textureKey] = steps[step.id];
        if (i === 0 && step.id === 'take-bag') step.label = 'Sarsıntı bitince yanındaki çantayı al';
        if ((level.adult || i === 2) && step.id === 'safe-exit') step.label = 'Evden güvenle çık';
      }
    });
  }
  catalog.badges.find(b => b.id === 'mech-sequence').description = 'Adımları Sırala bölümünü bitir.';
}
