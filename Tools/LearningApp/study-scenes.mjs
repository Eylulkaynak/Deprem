// Scene keys are catalogue art keys. The importer pairs each recording with its illustration.
const scenes = {
  family: 'AilePlani', home: 'EvdeHazirlik', room: 'OturmaOdasi', school: 'Sinif',
  bag: 'AcilCanta', night: 'GeceCanta', news: 'Duyuru', message: 'Haberlesme',
  plaza: 'AcikAlan', assembly: 'Toplanma', damage: 'HasarliEv', travel: 'Yolculuk',
  rescue: 'Enkaz', aid: 'IlkYardim', kitchen: 'MutfakEsigi', stairs: 'MerdivenSahanligi', wire: 'KopukKablo',
  bedroom: 'GeceOda', lift: 'AsansorKabini', 'night-square': 'GeceMeydan',
};

const topics = {
  room: ['aftershock', 'anchor', 'balcony', 'drop', 'glass', 'heavy-shelf', 'hold', 'indoor-cover',
    'overhead', 'protect-head', 'shelter', 'stay-covered'],
  family: ['access-needs', 'family-plan', 'improve-plan', 'rehearse'],
  home: ['calm', 'safe-help'],
  bag: ['bag-access', 'bag-light', 'water'], news: ['bag-radio', 'verify-info'],
  message: ['contact', 'message-content'], rescue: ['dust', 'signal'],
  aid: ['avoid-moving', 'bleeding', 'call-help', 'emergency-call'],
  school: ['school-cover', 'school-exit'], stairs: ['orderly-exit', 'stairs'], lift: ['lift'],
  plaza: ['falling-debris', 'open-space', 'outdoor-cover'], assembly: ['meeting'],
  damage: ['damaged-building', 'rubble'], kitchen: ['gas-alert', 'gas-spark'],
  travel: ['vehicle-stop', 'vehicle-wait'], wire: ['wire'],
};

// Each lesson's opening illustration also appears on its preview and completion card.
const lessons = {
  bag: [0, 21, 29], family: [1, 20, 27, 28, 50, 60, 62], room: [2, 3, 4, 5, 24, 30, 31, 32, 45],
  plaza: [6, 36, 38], school: [7, 33, 35], travel: [8, 39, 40], damage: [9, 42, 44, 46, 47],
  stairs: [10, 26, 34, 43], kitchen: [11, 58], message: [12, 48, 49], bedroom: [25], lift: [41],
  assembly: [13, 61], news: [14, 23, 51, 52, 53], rescue: [15, 56, 57], aid: [16, 17, 55],
  home: [18, 54, 59], wire: [19, 37], night: [22],
};

function settingFor(question, situation, topic, courseScene) {
  // A quoted distractor can mention a place that the child is only being invited to visit.
  const opening = (situation || '').split(/Bir arkadaşın [“"]/i)[0].toLocaleLowerCase('tr');
  const prompt = question.prompt.toLocaleLowerCase('tr');
  if (topic === 'wire' || topic === 'aid' || topic === 'travel') return topic;
  if (topic === 'rescue') {
    if (/enkaz|sıkışıp/.test(opening) || /enkaz/.test(prompt)) return 'rescue';
    if (/tozlu/.test(opening)) {
      if (/sınıfta/.test(opening)) return 'school';
      if (/sokakta|dışarı|açık alan/.test(opening)) return 'damage';
      if (/binadan çıkarken/.test(opening)) return 'stairs';
      return 'rescue';
    }
    if (/çanta/.test(opening + ' ' + prompt) || courseScene === 'bag' || courseScene === 'night')
      return /gece|karanlık/.test(opening) || courseScene === 'night' ? 'night' : 'bag';
    return 'rescue';
  }
  if (topic === 'damage' && /hasarlı|çatlak|çatlamış|moloz|kırık cam/.test(opening + ' ' + prompt)) return 'damage';
  if (topic === 'lift') return /asansörde|kabinde|kabini/.test(opening + ' ' + prompt) ? 'lift' : 'stairs';
  if (/sınıf|okulda|okulun/.test(opening) || (!opening && /sınıf|okulda/.test(prompt))) return 'school';
  if (/araçta|yolculukta/.test(opening)) return 'travel';
  if (topic === 'bag' && /gece/.test(opening) && /dışarı|sokakta|açık alan|toplanma/.test(opening + ' ' + prompt)) return 'night-square';
  if (topic === 'bag' && (/gece|karanlık|elektrikler kesil/.test(opening) || courseScene === 'night')) return 'night';
  if (/buluşma noktasında|toplanma alanında|toplanma yerinde/.test(opening)) return 'assembly';
  if (/sokakta|açık bir alanda|açık alanda|açık alana/.test(opening)) return topic === 'message' ? 'message' : 'plaza';
  if (topic === 'stairs') return courseScene === 'school' ? 'school' : 'stairs';
  if (topic === 'room' && (courseScene === 'school' || /sınıfta/.test(prompt))) return 'school';
  if (topic === 'room' && (courseScene === 'bedroom' || /gece|yatağ|uyand/.test(opening + ' ' + prompt))) return 'bedroom';
  if (topic === 'family' && courseScene === 'bag') return 'bag';
  if (topic === 'assembly' && /planı|belirle|prova/.test(opening) && !/dışarı|sokak/.test(opening)) return 'family';
  if (topic === 'news' && /radyo/.test(opening) && /çanta/.test(prompt)) return 'bag';
  return topic;
}

export function applyStudyScenes(catalog, skills) {
  const bySkill = new Map(Object.entries(topics).flatMap(([scene, keys]) => keys.map(key => [skills[key][0], scene])));
  const byCourse = new Map(Object.entries(lessons).flatMap(([scene, ids]) => ids.map(id => ['child-' + id, scene])));
  const artKey = name => 'story-' + name;
  for (const [scene, file] of Object.entries(scenes)) {
    if (!catalog.art.some(a => a.key === artKey(scene)))
      catalog.art.push({ key: artKey(scene), resource: 'LearningApp/ReviewScenes/' + file });
  }
  function illustrate(question, courseScene, alternateSettings = []) {
    const topic = bySkill.get(question.skill);
    if (!topic) throw Error('Missing illustrated topic: ' + question.id);
    const choose = situation => artKey(settingFor(question, situation, topic, courseScene));
    question.sceneArt = choose(question.situation);
    const variants = [...new Set(alternateSettings.filter(Boolean))]
      .map(situation => ({ situation, art: choose(situation) })).filter(v => v.art !== question.sceneArt);
    if (variants.length) question.sceneVariants = variants;
    else delete question.sceneVariants;
  }
  for (const course of catalog.courses.filter(c => !c.adult)) {
    const scene = byCourse.get(course.id);
    if (!scene) throw Error('Missing illustrated lesson: ' + course.id);
    for (const exercise of course.exercises) {
      if (exercise.kind === 'info') exercise.sceneArt = artKey(scene);
      else illustrate(exercise, scene);
    }
  }
  for (const level of catalog.levels.filter(l => !l.adult && l.type === 'quiz'))
    for (const q of level.questions) illustrate(q, null, [q.reviewSituation, ...(q.dailySituations || [])]);
}
