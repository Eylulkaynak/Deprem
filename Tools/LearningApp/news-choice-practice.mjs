// Keep the published mistake IDs: daily schedules and unfinished quizzes refer to them.
const hearsay = 'Kulaktan duyma söylentilerden', forward = 'Hemen herkese iletmek', alarm = 'Korkup herkese hemen söylerim';
const panic = 'Panikle dışarı koşarım', nobody = 'Hiçbir şey yapmam', ignore = 'Önemsemeden oturup beklerim';
const chain = 'Herkesi peş peşe aramak', redial = 'Sürekli ara', occupy = 'Telefon hatlarını sürekli aramayla meşgul etmek';
const prediction = 'Yeni büyük deprem olacak', untrue = 'Depremin zamanı önceden bilinemez.';
const check = 'Önce doğru mu diye kontrol et.', listen = 'Resmi açıklamayı dinlerim', wait = 'Resmi açıklamayı beklerim';
const source = 'Resmi kaynaktan', ask = 'Güvendiğin bir büyüğüne sor.', withhold = 'Emin değilsen yayma.';
const where = 'Deprem haberlerini nereden öğrenmelisin?', what = 'Ne yaparsın?', how = 'Nasıl davranırsın?', say = 'Ne dersin?';
const caution = 'Doğru olup olmadığını bilmediğin bir haberi paylaşma.', adult = 'Kafanı karıştıran bir şey duyarsan güvendiğin bir büyüğüne sor.';
const verify = 'Herkesin söylediği doğru olmayabilir. Resmi kaynağa güven.';
export const bulletin = 'Resmî kurumların açıklamalarını birlikte takip edin.';
const calm = 'Kimse depremin ne zaman olacağını kesin bilemez. Böyle söylentilere inanma, sakin ol ve resmi açıklamaları bekle.';
const busy = 'Depremden sonra telefon hatları yoğun olabilir.', no = 'Hatları gereksiz meşgul etmek acil iletişimi zorlaştırır.';

// In a transfer the first answer is always correct. In daily practice the two wide
// cards contrast it with the child's particular mistake, even when the quiz used other distractors.
const mistakes = [
  ['check-source', hearsay, source, where, verify],
  ['forward-rumour', forward, withhold, how, 'Yanlış haber korkuyu artırır. Önce doğru mu diye kontrol et.', ['Hemen herkese ilet']],
  ['alarmed-friend', alarm, wait, what, 'Depremin zamanı önceden bilinemez. Söylentiye kapılma.'],
  ['run-on-rumour', panic, wait, what, calm, ['Panikle koşarak kaçarım']],
  ['ask-a-grownup', nobody, ask, what, adult, ['Hiç kimse']],
  ['verify-a-report', chain, check, how, no + ' ' + check],
  ['repeat-call', redial, check, how, 'Sürekli arama hatları meşgul eder ve iletişimi zorlaştırabilir. ' + check, ['Durmadan telefonla ararım']],
  ['keep-lines-free', occupy, listen, what, no + ' ' + bulletin],
  ['ignore-bulletin', ignore, listen, what, bulletin],
  ['prediction', prediction, untrue, say, 'Depremin zamanı önceden bilinemez. Söylentiye kapılma.'],
];
export const newsRoutes = {};
const corrections = {};
for (const [key, wrong, , , feedback, aliases = []] of mistakes) {
  for (const label of [wrong, ...aliases]) {
    newsRoutes[label] = key;
    corrections[label] = feedback;
  }
}

const talk = 'Bir arkadaşın “Yeni büyük deprem olacak” dedi.';
const send = 'Bir arkadaşın “Hemen herkese ilet” dedi.', call = 'Bir arkadaşın “Sürekli ara” dedi.';
const worried = 'Bir arkadaşın “Korkup herkese hemen söylerim” dedi.';
const rush = 'Bir arkadaşın “Panikle dışarı koşarım” dedi.';
const manyCalls = 'Bir arkadaşın “Durmadan telefonla ararım” dedi.';
const message = 'Bir mesaj gördün.', post = 'Sosyal medyada bir mesaj gördün.';
const appeal = 'Bir yardım çağrısı gördün.', onlineAppeal = 'Sosyal medyada bir yardım çağrısı gördün.';
const radio = 'Yanında radyo var.', officialMessage = 'Resmi kaynaktan bir mesaj gördün.';
const bulletinAndRadio = officialMessage + ' ' + radio, fear = 'Korkmak normaldir.';
const places = ['Evde', 'Toplanma alanında', 'Sınıfta', 'Buluşma noktasında beklerken', 'Sokakta yürürken', 'Açık bir alanda', 'Gece evde', 'Kalabalıkta'];
const inside = ['Sınıfta', 'Evde', 'Sınıfta ders sırasında', 'Gece evde', 'Sarsıntı geçti. Evde', 'Sallanma durdu. Sınıfta', 'Artçı bitti. Evde', 'Artçı bitti. Sınıfta'];
function inPlace(place, line) {
  return place + ' ' + line[0].toLocaleLowerCase('tr') + line.slice(1);
}
const newsStories = [
  // Two different incidents for each misconception allow the same choice to recur in an entirely different story.
  ['check-source', 'fisilti', talk + ' ' + radio, what, [wait, alarm, forward], places],
  ['check-source', 'mesajin-kaynagi', post + ' ' + send, how, [check, forward, chain], places],
  ['forward-rumour', 'ilet-tusu', onlineAppeal + ' ' + send, how, [withhold, forward, redial], places],
  ['forward-rumour', 'arkadasin-mesaji', message + ' ' + talk, what, [check, alarm, forward], inside],
  ['alarmed-friend', 'korkan-arkadas', talk + ' ' + fear, what, [wait, alarm, panic], inside],
  ['alarmed-friend', 'sozden-soze', talk + ' ' + worried, say, [untrue, prediction, 'Hemen herkese ilet'], places],
  ['run-on-rumour', 'sinifta-soz', talk + ' ' + rush, how, [wait, panic, alarm], inside],
  ['run-on-rumour', 'mesaji-okuyunca', post + ' ' + talk + ' ' + fear, what, [ask, panic, forward], inside],
  ['ask-a-grownup', 'kime-sorarsin', talk + ' ' + message, what, [ask, nobody, alarm], places],
  ['ask-a-grownup', 'kafani-karistiran-cagri', appeal + ' ' + send, how, [ask, redial, nobody], places],
  ['verify-a-report', 'herkesi-aramak', onlineAppeal + ' ' + manyCalls, how, [check, chain, forward], places],
  ['verify-a-report', 'aranacak-kisi', message + ' ' + busy, what, [check, chain, redial], places],
  ['repeat-call', 'yeniden-aramak', post + ' ' + call, how, [check, redial, forward], places],
  ['repeat-call', 'mesgul-hat', appeal + ' ' + manyCalls + ' ' + busy, what, [check, redial, chain], places],
  ['keep-lines-free', 'hatlar-doluyken', radio + ' ' + busy, what, [listen, occupy, chain], places],
  ['keep-lines-free', 'radyodan-dogrula', bulletinAndRadio + ' ' + call, how, [listen, occupy, forward], places],
  ['ignore-bulletin', 'duyuru-basladi', bulletinAndRadio + ' ' + talk, what, [listen, ignore, alarm], places],
  ['ignore-bulletin', 'telefondaki-soz', onlineAppeal + ' ' + radio + ' ' + send, how, [listen, ignore, forward], places],
  ['prediction', 'kesin-diye-anlatma', talk, say, [untrue, prediction, 'Hemen herkese ilet'], places],
  ['prediction', 'soylentiye-yanit', message + ' ' + worried + ' ' + talk, say, [untrue, prediction, 'Sürekli ara'], inside],
];
// Each quiz incident is paired with a different event for the same decision in
// daily practice. Both have their own recorded settings across the island.
const dailyIncidentFor = {
  'fisilti': 'telefondaki-soz', 'mesajin-kaynagi': 'kime-sorarsin',
  'ilet-tusu': 'mesajin-kaynagi', 'arkadasin-mesaji': 'kafani-karistiran-cagri',
  'korkan-arkadas': 'soylentiye-yanit', 'sozden-soze': 'kesin-diye-anlatma',
  'sinifta-soz': 'korkan-arkadas', 'mesaji-okuyunca': 'arkadasin-mesaji',
  'kime-sorarsin': 'mesaji-okuyunca', 'kafani-karistiran-cagri': 'ilet-tusu',
  'herkesi-aramak': 'yeniden-aramak', 'aranacak-kisi': 'mesgul-hat',
  'yeniden-aramak': 'herkesi-aramak', 'mesgul-hat': 'aranacak-kisi',
  'hatlar-doluyken': 'duyuru-basladi', 'radyodan-dogrula': 'fisilti',
  'duyuru-basladi': 'hatlar-doluyken', 'telefondaki-soz': 'radyodan-dogrula',
  'kesin-diye-anlatma': 'sozden-soze', 'soylentiye-yanit': 'sinifta-soz',
};
const settingsByStory = new Map(newsStories.map(([, id, event, , , settings]) =>
  [id, settings.map(place => inPlace(place, event))]));
const definitions = new Map(mistakes.map(row => [row[0], row]));
export const newsCases = mistakes.map(([key, wrong, right, prompt, explanation]) => ({
  key, wrong, right, prompt, explanation, scenes: [],
}));
const caseByKey = new Map(newsCases.map(c => [c.key, c]));
export function newsFeedbackFor(key) {
  return caseByKey.get(key)?.explanation;
}
export const newsQuizCards = newsStories.map(([key, id, , prompt, answers], index) => {
  const [, wrong, right, dailyPrompt, feedback] = definitions.get(key);
  const scenes = settingsByStory.get(id);
  const dailySituations = settingsByStory.get(dailyIncidentFor[id]);
  caseByKey.get(key).scenes.push(...dailySituations);
  const offset = index % scenes.length;
  const situation = scenes[offset], reviewSituation = scenes[(offset + 1) % scenes.length];
  return { id: 'haber-' + id, skill: 'verify-info', childOnly: true, retryFor: [key], situation, reviewSituation,
    dailySituations, prompt, answers, dailyPrompt, dailyAnswers: [right, wrong], feedback, feedbackByAnswer: corrections };
});

const newsRadioOpenings = ['Evde', 'Gece evde'].flatMap(p => [radio, bulletinAndRadio, onlineAppeal + ' ' + radio].map(e => inPlace(p, e)));
for (const [key, item, other] of [['torch', 'El feneri', 'Oyuncak'], ['perfume', 'Parfüm', 'Vazo'],
  ['vase', 'Vazo', 'El feneri'], ['toy', 'Oyuncak', 'Parfüm']]) {
  const name = item.toLocaleLowerCase('tr');
  const scenes = places.map(p => inPlace(p, 'Yanında ' + name + ' ve radyo var.') + ' ' + bulletin);
  const [situation, reviewSituation, ...dailySituations] = scenes;
  newsQuizCards.push({ id: 'duyuruyu-dinle-' + key, skill: 'bag-radio', childOnly: true, retryFor: ['bag-radio-' + key],
    situation, reviewSituation, dailySituations, prompt: 'Ne kullanırsın?', answers: ['Radyo', item, other], dailyAnswers: ['Radyo', item],
    feedback: bulletin, feedbackByAnswer: { [item]: bulletin, [other]: bulletin } });
}
export const newsQuizIds = new Set(newsQuizCards.map(c => 'safe-choice/' + c.id));
const newsSettings = newsQuizCards.flatMap(c => [c.situation, c.reviewSituation, ...c.dailySituations]);
function settingsStartingWith(...prefixes) {
  const openings = new Set();
  for (const s of newsSettings) {
    const prefix = prefixes.find(p => s.startsWith(p));
    if (prefix) openings.add(s.slice(0, s.indexOf('.', prefix.length) + 1));
  }
  return [...openings];
}
export const newsReviewSettings = [
  { openings: newsRadioOpenings, scenes: ['scene-news'] },
  { openings: settingsStartingWith('Toplanma alanında ', 'Buluşma noktasında ', 'Kalabalıkta '), scenes: ['scene-outdoors'] },
  { openings: settingsStartingWith('Gece evde ', 'Artçı bitti. Evde ', 'Sarsıntı geçti. Evde '), scenes: ['scene-home', 'scene-bag'] },
  { openings: settingsStartingWith('Artçı bitti. Sınıfta ', 'Sallanma durdu. Sınıfta '), scenes: ['scene-school'] },
];

const pictures = {
  [hearsay]: 'quiz-aid-rumor', [prediction]: 'quiz-aid-rumor', [alarm]: 'quiz-news-tell',
  [forward]: 'quiz-news-forward', 'Hemen herkese ilet': 'quiz-news-forward', [chain]: 'quiz-news-chain',
  [redial]: 'quiz-spam-call', [occupy]: 'quiz-spam-call', [panic]: 'quiz-aid-run', [ignore]: 'quiz-news-ignore',
  [nobody]: 'quiz-news-alone', 'Hiç kimse': 'quiz-news-alone', [ask]: 'quiz-report-gas',
  [source]: 'quiz-news-check', [check]: 'quiz-news-check', [withhold]: 'quiz-news-pause',
  [untrue]: 'quiz-news-time', [listen]: 'quiz-news-listen', [wait]: 'quiz-news-listen',
  'Resmi kaynak veya güvenilir kanal ile doğrulamak': 'quiz-news-check',
};
export function newsPicture(skill, label) {
  return skill === 'verify-info' ? pictures[label] : undefined;
}
// Radio carries the announcement. The institution issuing it is what the child checks.
export function clarifyNewsSources(questions, skills) {
  const byId = new Map(questions.map(q => [q.id, q]));
  for (const q of questions) {
    const radio = q.skill === skills['bag-radio'][0];
    if (!radio && q.skill !== skills['verify-info'][0]) continue;
    // This published lesson has both original distractors. Saves predating
    // question IDs use its prompt and correct label to recover the selected one.
    const legacySource = q.id === 'child-52/q1';
    if (legacySource) q.situation = bulletin;
    // Older radio transfers also have the selected object in view. Keep both
    // of their published settings valid for daily lessons already in progress.
    if (radio && q.retryFor?.length && !newsQuizIds.has(q.id)) {
      const paired = byId.get(q.retryFor[0]);
      q.dailySituations = [...paired.dailySituations, q.situation];
      q.dailyChoices = paired.choices.map(choice => ({ ...choice, feedback: choice.correct ? '' : bulletin }));
      q.situation = busy + ' ' + paired.dailySituations[0];
    }
    for (const field of ['text', 'tip', 'success'])
      if (q[field]?.includes('AFAD')) q[field] = bulletin;
    for (const choice of [...q.choices, ...(q.dailyChoices || [])]) {
      if (choice.correct && choice.label === 'AFAD ve radyodan') {
        choice.icon = pictures[source];
        if (!legacySource) choice.label = source;
      }
      if (!radio && pictures[choice.label]) choice.icon = pictures[choice.label];
      if (choice.feedback?.includes('AFAD')) choice.feedback = bulletin;
    }
  }
}
export function registerNewsArt(catalog) {
  for (const key of new Set(Object.values(pictures).filter(k => k.startsWith('quiz-news-')))) {
    if (!catalog.art.some(a => a.key === key)) catalog.art.push({ key, resource: 'LearningApp/FieldChoices/' + key.slice(5) });
  }
}
