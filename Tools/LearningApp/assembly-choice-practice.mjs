// All spoken sentences and the words inside quotations come from the offline Nisa recordings.
const familyPoint = 'Önceden seçilen buluşma noktası', go = 'Buluşma noktasına giderim';
const open = 'Binalardan uzak açık alan', wait = 'Girmem, dışarıda beklerim', stay = 'Bir büyüğünle birlikte kal.';
const inspect = 'Dışarıda beklerim', away = 'Uzak durur, içine girmem';
const edge = 'Binanın dibine sığın', road = 'Yola otur', high = 'Yüksek bir binanın önü', below = 'Balkon altı';
const onto = 'Balkona çık', glass = 'Vitrin kenarı', bridge = 'Köprünün altında', pole = 'Elektrik direğine tutun';
const back = 'Binaya geri dön', fetch = 'Eşya almak için içeri girerim', alone = 'Tek başıma koşarım';
const elevator = 'Asansörle aşağı inerim', soon = 'Evet, hemen girerim', enter = 'Binaya geri girerim';
const planNow = 'Aile buluşma noktasını önceden seç.', later = 'Toplanma yerini olaydan sonra seçmek';
const area = 'Toplanma alanı', empty = 'Açık ve boş alan', hazards = 'Bina cepheleri ve enerji hatları';
const action = 'Ne yaparsın?', reunion = 'Aileni nasıl bulursun?', where = 'Buluşma noktası nasıl bir yer olmalı?';
const safe = 'Dışarıda güvenli yer hangisi?', avoid = 'Dışarıdaysan nereden uzak durursun?';
const broken = 'Çatlamış, hasarlı bir bina gördün.', shards = 'Yerde kırık camlar ve moloz var.';
const wire = 'Yerde kopmuş bir elektrik teli gördün.', worried = 'Anneni merak ediyorsun.';
const phone = 'Depremden sonra telefon hatları yoğun olabilir.', delayed = 'Mesajın ulaşması zaman alabilir.';
const aftershock = 'Depremden sonra yeniden sarsıntı olabilir.', apart = 'Deprem olduğunda farklı yerlerde olabilirsiniz.';
const practice = 'Öğrendiklerimizi küçük provalarla hatırlayabiliriz.', map = 'Buluşma yerinizi ve aile planınızı konuşun.';
const toy = 'Buluşma noktasında beklerken arkadaşın "içeri girip oyuncağını alalım" dedi.';
const friend = words => 'Bir arkadaşın “' + words + '” dedi.';
const toyOffer = friend('İçeri girip oyuncağını alalım');
const meetAdvice = 'Önceden belirlediğiniz yere git.', stayAdvice = 'Buluşma noktasında büyüklerinle bekle.';
const clearAdvice = 'Bina, balkon ve elektrik direklerinden uzak dur.';
const distance = 'Hasarlı binalardan uzak dur ve bir büyüğünle birlikte kal.';
const approval = 'Hasarlı binalardan uzak dur ve bir büyüğünle birlikte kal. Yetkili kontrolü gerekir.';
const path = 'Toplanma alanına giderken bina cepheleri ve enerji hatlarından uzak dur.';
const height = 'Yüksekten düşen ağır bir şey canımızı yakar.', pane = 'Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.';
const text = (...lines) => lines.join(' ');

// The two quiz incidents and the two daily incidents describe different decisions in context.
// A daily card can thus revisit the chosen mistake without replaying the quiz recording.
function caseFor(key, slug, prompt, right, wrong, other, tip, quiz, alternate, daily, next) {
  return { key, slug, prompt, right, wrong, other, tip, quiz, alternate, daily, next };
}
const meeting = [
  caseFor('wait-on-road', 'yolda-bekleme', reunion, go, road, back, text(stay, 'Toplanma alanına sakin şekilde git.'),
    text(worried, friend(road)), text(delayed, friend(road)),
    text(phone, friend(road)), text('Sokakta yürürken anneni merak ediyorsun.', delayed)),
  caseFor('beside-building', 'duvar-dibinde-bulusma', where, open, high, below, 'Binaların dibi güvenli değil. Açık alan daha iyi.',
    text(broken, friend('Bina dibinde bekle')), text(worried, friend(high)),
    text(shards, friend(edge)), text(delayed, friend(high))),
  caseFor('balcony', 'balkonun-altinda', where, open, below, high, clearAdvice,
    text(worried, friend(below)), text(height, friend('Bina dibinde bekle')),
    text(shards, friend(below)), text(apart, friend(below))),
  caseFor('go-to-balcony', 'balkona-cikip-arama', reunion, go, onto, alone, text(meetAdvice, clearAdvice),
    text(worried, friend(onto)), text(phone, friend('Balkona çıkarım')),
    text(delayed, friend(onto)), text(apart, friend('Balkona çıkarım'))),
  caseFor('return-inside', 'aileyi-iceride-arama', action, stayAdvice, back, road, text(stayAdvice, distance),
    text('Toplanma alanında anneni merak ediyorsun.', friend(back)), text('Buluşma noktasında beklerken mesajın ulaşması zaman alabilir.', friend(enter)),
    text('Toplanma alanında bir mesaj gördün.', friend('Hemen içeri girerim')), text('Buluşma noktasında beklerken anneni merak ediyorsun.', phone)),
  caseFor('fetch-belongings', 'bulusmada-esya', action, wait, fetch, back, text(distance, stayAdvice),
    text(toy, aftershock), text('Toplanma alanında anneni merak ediyorsun.', friend(fetch)),
    text(broken, toyOffer), text('Buluşma noktasında beklerken bir mesaj gördün.', friend('İçine girip eşyalarıma bakarım'))),
  caseFor('run-alone', 'aileyi-tek-basina-arama', reunion, go, alone, road, text(stay, meetAdvice),
    text(worried, friend(alone)), text(delayed, friend('Tek başıma koşarım')),
    text(phone, worried), text(apart, friend(alone))),
  caseFor('choose-before', 'bulusmayi-sonraya-birakma', 'Ne yapabilirsin?', planNow, later, alone, 'Toplanma alanı aile planında önceden belirlenmelidir.',
    text(practice, friend(later)), text(apart, friend('Toplanma alanını olaydan sonra aramak')),
    text(map, apart), text('Ailenle küçük bir plan yapmaya ne dersin?', friend(later))),
  caseFor('glass-front', 'vitrinde-bulusma', where, open, glass, below, pane,
    text(delayed, friend(glass)), text(shards, worried),
    text(apart, friend(glass)), text('Sokakta yürürken çatlamış, hasarlı bir bina gördün.', friend(glass))),
];
const outdoor = [
  caseFor('glass-front', 'vitrinli-sokak', safe, open, glass, edge, pane,
    text('Toplanma alanına giderken yerde kırık camlar ve moloz var.', friend(glass)), text(broken, friend(glass)),
    text(shards, friend(glass)), text('Sokakta yürürken anneni merak ediyorsun.', friend(glass))),
  caseFor('safety-belowBalcony', 'balkonlu-yol', safe, empty, below, pole, clearAdvice,
    text('Toplanma alanına giderken bir arkadaşın “Balkon altı” dedi.', height), text(shards, friend('Balkon altı')),
    text(broken, friend(below)), text('Sokakta yürürken yerde kırık camlar ve moloz var.', height)),
  caseFor('safety-pole', 'direkli-yol', safe, open, pole, below, path,
    text(wire, friend(pole)), text('Toplanma alanına giderken yerde kopmuş bir elektrik teli gördün.', worried),
    text('Sokakta yürürken yerde kopmuş bir elektrik teli gördün.', friend(pole)), text('Toplanma alanına giderken bir arkadaşın “Elektrik direğine tutun” dedi.', shards)),
  caseFor('beside-building', 'cepheli-yol', safe, open, edge, glass, path,
    text(broken, friend(edge)), text('Toplanma alanına giderken bir arkadaşın “Yüksek bir binanın önü” dedi.', height),
    text('Sokakta yürürken çatlamış, hasarlı bir bina gördün.', shards), text(wire, friend('Bina dibinde bekle'))),
  caseFor('under-bridge', 'kopru-altinda-bekleme', where, open, bridge, edge, 'Köprü ve üst geçitlerin altından uzak, açık bir yerde durursun.',
    text('Toplanma alanına giderken bir arkadaşın “Köprünün altında” dedi.', worried), text(apart, friend(bridge)),
    text(delayed, friend(bridge)), text('Sokakta yürürken anneni merak ediyorsun.', friend(bridge))),
];
const damaged = [
  caseFor('go-back-inside', 'catlak-eve-donus', action, away, enter, fetch, distance,
    text(broken, friend(enter)), text(toy, friend(back)),
    text(worried, broken, friend(back)), text('Toplanma alanında bir mesaj gördün.', friend('Hemen içeri girerim'), aftershock)),
  caseFor('fetch-belongings', 'esyalari-almaya-donus', action, wait, fetch, edge, distance,
    text(broken, friend(fetch)), text(toy, shards),
    text(shards, friend('İçine girip eşyalarıma bakarım')), text('Toplanma alanında bir mesaj gördün.', toyOffer)),
  caseFor('beside-building', 'catlak-duvarin-dibi', action, away, edge, fetch, 'Bina ve direklerin dibi tehlikelidir; üstüne parça düşebilir.',
    text(broken, friend('Bina dibinde bekle')), text(shards, friend(edge)),
    text('Toplanma alanına giderken çatlamış, hasarlı bir bina gördün.', friend(edge)), text(height, friend('Bina dibinde bekle'))),
  caseFor('run-alone', 'hasarli-sokakta-ayrilma', action, stay, alone, fetch, distance,
    text(broken, worried, friend(alone)), text(toy, friend(alone)),
    text('Sokakta yürürken çatlamış, hasarlı bir bina gördün.', worried), text(shards, worried, friend(alone))),
  caseFor('safety-lift', 'asansor-icin-donus', action, away, elevator, fetch, text(distance, 'Asansör elektrik kesilince içinde mahsur bırakabilir.'),
    text(broken, friend('Asansöre bin')), text(aftershock, friend(elevator)),
    text(shards, friend('Asansöre binerim')), text(toy, friend(elevator))),
  caseFor('safety-afterReturn', 'artci-sonrasi-donus', action, wait, soon, edge, text(aftershock, distance),
    text('Artçı bitti.', broken, friend(back)), text('Artçı bitti.', worried, friend(enter)),
    text('Artçı bitti.', toy), text('Artçı bitti.', shards, friend('Hemen içeri girerim'))),
  caseFor('without-clearance', 'kontrolu-bekleme', action, inspect, 'Hemen içeri girerim', fetch, approval,
    text(broken, friend('Hemen içeri girerim'), aftershock), text('Toplanma alanına giderken çatlamış, hasarlı bir bina gördün.', friend(enter)),
    text(shards, friend('Hemen içeri girerim'), aftershock), text(toyOffer, broken)),
];
const onRoute = [
  caseFor('safety-meeting', 'toplanma-isaretine-giderken', avoid, hazards, area, empty, path,
    text('Toplanma alanına giderken yerde kopmuş bir elektrik teli gördün.', broken), text('Dışarı çıkarken yerde kırık camlar ve moloz var.', worried),
    text('Sokakta yürürken yerde kopmuş bir elektrik teli gördün.', shards), text(broken, height)),
  caseFor('safety-open', 'meydana-giderken', avoid, hazards, empty, area, path,
    text('Toplanma alanına giderken yerde kırık camlar ve moloz var.', height), text('Dışarı çıkarken çatlamış, hasarlı bir bina gördün.', wire),
    text('Toplanma alanına giderken çatlamış, hasarlı bir bina gördün.', shards), text(wire, height)),
  caseFor('safety-facade', 'cepheden-uzak-yurume', avoid, hazards, empty, area, path,
    text('Toplanma alanına giderken çatlamış, hasarlı bir bina gördün.', friend(edge)), text(shards, friend('Yüksek bir binanın önü')),
    text(height, friend(edge)), text(broken, friend('Binanın dibine sığın'), wire)),
];

const family = [
  caseFor('run-alone', 'ayri-kalinca-tek-basina', reunion, go, alone, 'Herkesi peş peşe aramak', text(stay, meetAdvice),
    text(worried, delayed, friend(alone)), text(phone, friend(alone)),
    text('Açık bir alanda anneni merak ediyorsun.', phone), text('Buluşma noktasında beklerken bir mesaj gördün.', friend(alone))),
  caseFor('no-plan', 'aile-yerini-onceden-secme', 'Ne yapabilirsin?', map, later, 'Herkesi peş peşe aramak', text(map, 'Toplanma alanı aile planında önceden belirlenmelidir.'),
    text('Ailenle küçük bir plan yapmaya ne dersin?', apart), text(practice, apart),
    text('Güvenli yerleri önceden bir büyüğünle tanıyabilirsin.', friend(later)), text(map, friend('Toplanma alanını olaydan sonra aramak'))),
  caseFor('video-call', 'yolda-kisa-mesaj', 'Telefon hatları yoğunsa ne yaparsın?', 'Kısa mesaj (SMS) atarım',
    'Görüntülü arama yaparım', alone, 'Bir büyüğünün yardımıyla kısa bir mesaj gönderebilirsin.',
    text('Toplanma alanına giderken anneni merak ediyorsun.', phone),
    text('Buluşma noktasında beklerken bir mesaj gördün.', friend('Görüntülü arama yaparım')),
    text(apart, delayed), text('Sokakta yürürken anneni merak ediyorsun.', friend('Görüntülü ara'))),
];
// Each line describes its own incident. Two days must not differ just by adding
// “Sarsıntı geçti” to the same invitation. New standalone practices need six cases.
const extraIncidents = {
  'meeting/wait-on-road': [text(apart, friend(road)), text('Toplanma alanına giderken bir mesaj gördün.', worried)],
  'meeting/beside-building': [text('Sokakta yürürken yerde kırık camlar ve moloz var.', worried), text(apart, friend(edge)),
    text(delayed, friend('Bina dibinde bekle')), text(apart, friend('Bina dibinde bekle'))],
  'meeting/balcony': [text(height, worried), text('Toplanma alanına giderken bir arkadaşın “Balkon altı” dedi.', phone)],
  'meeting/go-to-balcony': [text('Dışarı çıkarken bir mesaj gördün.', friend(onto)), text(shards, worried, friend('Balkona çıkarım')),
    text(phone, apart), text('Sokakta yürürken anneni merak ediyorsun.', friend(onto))],
  'meeting/return-inside': [text(toy, worried), text('Buluşma noktasında beklerken bir mesaj gördün.', friend(back))],
  'meeting/fetch-belongings': [text(worried, friend(fetch)), text(shards, toyOffer),
    text('Artçı bitti.', friend('İçine girip eşyalarıma bakarım')), text('Buluşma noktasında beklerken anneni merak ediyorsun.', toyOffer)],
  'meeting/run-alone': [text('Dışarı çıkarken bir mesaj gördün.', friend(alone)), text(delayed, worried)],
  'meeting/choose-before': [text('Sınıfta öğrendiklerimizi küçük provalarla hatırlayabiliriz.', apart), text('Evde buluşma yerinizi ve aile planınızı konuşun.', friend(later))],
  'meeting/glass-front': [text('Toplanma alanına giderken yerde kırık camlar ve moloz var.', friend(glass)), text(worried, height)],
  'open-space/glass-front': [text('Dışarı çıkarken yerde kırık camlar ve moloz var.', friend(glass)), text(worried, broken)],
  'open-space/safety-belowBalcony': [text('Dışarı çıkarken çatlamış, hasarlı bir bina gördün.', friend(below)), text(wire, friend(below))],
  'open-space/safety-pole': [text(delayed, wire, friend(pole)), text('Dışarı çıkarken yerde kırık camlar ve moloz var.', wire)],
  'open-space/beside-building': [text(height, broken), text(worried, friend('Bina dibinde bekle')), text(shards, friend(edge)),
    text('Sokakta yürürken yerde kopmuş bir elektrik teli gördün.', friend(edge))],
  'open-space/under-bridge': [text('Toplanma alanına giderken yerde kırık camlar ve moloz var.', friend(bridge)), text(wire, friend(bridge))],
  'damaged-building/go-back-inside': [text('Dışarı çıkarken yerde kırık camlar ve moloz var.', friend(enter)), text(aftershock, toyOffer)],
  'damaged-building/fetch-belongings': [text('Dışarı çıkarken çatlamış, hasarlı bir bina gördün.', toyOffer), text(worried, friend('İçine girip eşyalarıma bakarım'))],
  'damaged-building/beside-building': [text(worried, friend('Bina dibinde bekle'), broken), text(wire, friend(edge))],
  'damaged-building/run-alone': [text('Toplanma alanına giderken yerde kırık camlar ve moloz var.', friend(alone)), text(delayed, broken, friend(alone))],
  'damaged-building/safety-lift': [text('Dışarı çıkarken çatlamış, hasarlı bir bina gördün.', friend(elevator)), text(worried, friend('Asansöre bin'))],
  'damaged-building/safety-afterReturn': [text('Artçı bitti.', friend(fetch), broken), text('Artçı bitti.', height, friend(back))],
  'damaged-building/without-clearance': [text('Toplanma alanında anneni merak ediyorsun.', broken), text(wire, friend(enter), broken),
    text('Dışarı çıkarken yerde kırık camlar ve moloz var.', friend('Hemen içeri girerim')), text(delayed, friend(back), aftershock)],
  'falling-debris/safety-meeting': [text('Dışarı çıkarken yerde kopmuş bir elektrik teli gördün.', height), text(worried, shards, wire)],
  'falling-debris/safety-open': [text('Sokakta yürürken yerde kırık camlar ve moloz var.', wire), text(delayed, broken, height)],
  'falling-debris/safety-facade': [text('Dışarı çıkarken yerde kırık camlar ve moloz var.', friend(edge)), text(wire, height, friend(edge))],
  'family-plan/run-alone': [text('Dışarı çıkarken anneni merak ediyorsun.', delayed), text(apart, broken, friend(alone))],
  'family-plan/no-plan': [text('Sınıfta güvenli yerleri önceden bir büyüğünle tanıyabilirsin.', apart), text(practice, friend('Toplanma alanını olaydan sonra aramak'))],
  'family-plan/video-call': [text('Toplanma alanında bir mesaj gördün.', phone, worried), text('Dışarı çıkarken anneni merak ediyorsun.', friend('Görüntülü arama yaparım'))],
};
const topics = { meeting, 'open-space': outdoor, 'damaged-building': damaged, 'falling-debris': onRoute, 'family-plan': family };
const definitions = new Map(), cardRules = new Map();
export const assemblyQuizCards = [];
// The two existing street transfers are used by older quiz rounds. Keep their IDs as
// the dedicated targets and add the corresponding new stories to the ordinary quiz.
const existingStreetTargets = new Set(['open-space/glass-front', 'open-space/safety-belowBalcony']);
const needsSecond = new Set(['meeting/choose-before', 'meeting/run-alone', 'meeting/go-to-balcony',
  'meeting/fetch-belongings', 'meeting/glass-front', 'damaged-building/without-clearance',
  'falling-debris/safety-meeting', 'falling-debris/safety-open', 'family-plan/run-alone', 'family-plan/no-plan']);
const scenesByTheme = new Map();
function recordScene(theme, line) {
  if (!scenesByTheme.has(theme)) scenesByTheme.set(theme, new Set());
  scenesByTheme.get(theme).add(line);
}
const bridgeWalk = text('Sokakta yürürken yerde kırık camlar ve moloz var.', friend(bridge));
recordScene('scene-outdoors', bridgeWalk);
for (const [skill, cases] of Object.entries(topics)) {
  for (const c of cases) {
    const key = skill + '/' + c.key, practiceId = 'daily-choice/' + key;
    const planning = c.key === 'choose-before' || c.key === 'no-plan';
    const dailyScenes = [c.daily, c.next, ...extraIncidents[key]];
    const theme = planning ? 'scene-family' : skill === 'damaged-building' ? 'scene-damaged-house' :
      (skill === 'meeting' || skill === 'family-plan') && !['balcony', 'glass-front', 'beside-building'].includes(c.key) ? 'scene-assembly' : 'scene-outdoors';
    for (const scene of [c.quiz, c.alternate, ...dailyScenes]) {
      const atAssembly = scene.startsWith('Toplanma alanında ') || scene.startsWith('Buluşma noktasında ');
      recordScene(scene.startsWith('Sınıfta ') ? 'scene-school' : atAssembly ? 'scene-assembly' : theme, scene);
    }
    const rule = { ...c, dailyScenes, skill, practiceId };
    // This case tests a child's route past a wall; the daily comparison asks where to stand.
    if (key === 'falling-debris/safety-facade') {
      rule.dailyPrompt = safe;
      rule.dailyRight = open;
      rule.dailyWrong = edge;
    }
    definitions.set(practiceId, rule);
    for (const second of needsSecond.has(key) ? [false, true] : [false]) {
      const id = 'bulusma-' + c.slug + (second ? '-ikinci' : '');
      const card = { id, skill, childOnly: true, situation: second ? c.alternate : c.quiz,
        reviewSituation: second ? c.quiz : c.alternate, dailySituations: dailyScenes,
        prompt: c.prompt, answers: [c.right, c.wrong, c.other], feedback: c.tip,
        dailyPrompt: rule.dailyPrompt || c.prompt, dailyAnswers: [rule.dailyRight || c.right, rule.dailyWrong || c.wrong] };
      if (!existingStreetTargets.has(key)) card.retryFor = [c.key];
      cardRules.set('safe-choice/' + id, rule);
      assemblyQuizCards.push(card);
    }
  }
}
export const assemblyQuizIds = new Set(cardRules.keys());
export const assemblyReviewSettings = [...scenesByTheme].map(([theme, lines]) => ({ openings: [...lines], scenes: [theme] }));
const addedCases = new Set(['daily-choice/meeting/go-to-balcony', 'daily-choice/meeting/fetch-belongings', 'daily-choice/damaged-building/without-clearance']);
export function newAssemblyPractice(id) {
  if (!addedCases.has(id)) return null;
  const c = definitions.get(id);
  return { scenes: c.dailyScenes, prompt: c.prompt, right: c.right, wrong: c.wrong, explanation: c.tip };
}

export function assemblyRoute(id, field, label) {
  if (id === 'child-44/q2' && label === 'Yanlış') return 'without-clearance';
  if ((id === 'child-46/q2' && label === 'Yanlış') || (id === 'child-9/q3' && label === soon)) return 'safety-afterReturn';
  const rule = cardRules.get(id);
  if (rule && label === (field === 'dailyChoices' ? rule.dailyWrong || rule.wrong : rule.wrong)) {
    if (rule.skill !== 'falling-debris' || rule.key !== 'safety-facade' || field === 'dailyChoices') return rule.key;
  }
}

const pictures = {
  [go]: 'quiz-assembly-point', [familyPoint]: 'quiz-assembly-point', [area]: 'quiz-assembly-point',
  [stayAdvice]: 'quiz-meet-family', [stay]: 'quiz-meet-family', [planNow]: 'quiz-assembly-plan', [map]: 'quiz-assembly-plan', [later]: 'quiz-assembly-late',
  [road]: 'quiz-sit-road', [alone]: 'quiz-aid-run', [high]: 'quiz-beside-building', [edge]: 'quiz-beside-building',
  'Bina dibinde bekle': 'quiz-beside-building', [open]: 'quiz-open-area', [empty]: 'quiz-open-area',
  [glass]: 'quiz-shop-window', [pole]: 'quiz-hold-pole', [bridge]: 'quiz-assembly-bridge', [hazards]: 'quiz-assembly-overhead',
  [below]: 'quiz-under-balcony', [onto]: 'quiz-balcony', [inspect]: 'quiz-assembly-clearance',
  [fetch]: 'quiz-assembly-fetch', 'Eşya almak için hızlıca geri dönmek': 'quiz-assembly-fetch', 'İçine girip eşyalarıma bakarım': 'quiz-assembly-fetch',
  'Binadan uzaklaşıp yetkili değerlendirmesini beklemek': 'quiz-assembly-clearance', 'Hayır, uzak dururum': 'quiz-stay-away',
  [wait]: 'quiz-stay-away', [away]: 'quiz-stay-away', [back]: 'quiz-reenter-building', [enter]: 'quiz-reenter-building',
  [soon]: 'quiz-reenter-building', 'Hemen içeri girerim': 'quiz-reenter-building', [elevator]: 'item-use-elevator',
  'Asansörle aşağı inmek': 'item-use-elevator',
  'Görüntülü arama yaparım': 'quiz-video-call', 'Kısa mesaj (SMS) atarım': 'quiz-send-message',
};
export function assemblyCardPicture(card, label) {
  return (topics[card.skill] && card.skill !== 'family-plan') || cardRules.has('safe-choice/' + card.id) ? pictures[label] : undefined;
}
export function registerAssemblyArt(catalog) {
  for (const key of new Set(Object.values(pictures).filter(k => k.startsWith('quiz-assembly-'))))
    if (!catalog.art.some(a => a.key === key)) catalog.art.push({ key, resource: 'LearningApp/FieldChoices/' + key.slice(5) });
}
// Older profiles stored the same decision for going onto a balcony and sheltering below one.
// Only these original questions had a broader decision before their answers were separated.
const oldDecision = new Map([
  ['safe-choice/q2', ['meeting/go-to-balcony', 'meeting/balcony']],
  ...['safe-choice/okuldan-haber', 'child-13/q1', 'child-43/q3', 'child-48/q3'].map(id =>
    [id, ['meeting/fetch-belongings', 'meeting/return-inside']]),
  ['child-44/q2', ['damaged-building/without-clearance', 'damaged-building/go-back-inside']],
  ...['child-9/q3', 'child-46/q2'].map(id =>
    [id, ['damaged-building/safety-afterReturn', 'damaged-building/go-back-inside']]),
]);
const savedFamilyScenes = {
  'daily-choice/family-plan/no-plan': 'Buluşma noktasında beklerken deprem oldu, anneni merak ediyorsun.',
  'daily-choice/family-plan/one-contact': 'Buluşma noktasında beklerken mesajın ulaşması zaman alabilir.',
};
export function applyAssemblyReviews(catalog, skills, questions) {
  const byName = new Map(Object.keys(topics).map(k => [skills[k][0], k]));
  for (const q of [...questions, ...catalog.choicePractice]) {
    const skill = byName.get(q.skill);
    if (!skill) continue;
    if (savedFamilyScenes[q.id]) q.previousDailySituations = [savedFamilyScenes[q.id]];
    const renamed = oldDecision.get(q.id);
    if (renamed) q.choices.find(c => c.practiceId === 'daily-choice/' + renamed[0]).previousPracticeId = 'daily-choice/' + renamed[1];
    const direct = definitions.get(q.id);
    const transfer = q.retryFor?.length === 1 ? definitions.get(q.retryFor[0]) : undefined;
    const daily = direct || transfer;
    if (daily) {
      const right = daily.dailyRight || daily.right, wrong = daily.dailyWrong || daily.wrong;
      const choices = [{ label: right, correct: true, icon: pictures[right], feedback: '' },
        { label: wrong, correct: false, icon: pictures[wrong], feedback: daily.tip, practiceId: daily.practiceId }];
      if (direct) {
        q.prompt = daily.dailyPrompt || daily.prompt;
        q.choices = choices;
        q.text = q.tip = q.success = daily.tip;
      } else {
        q.dailyPrompt = daily.dailyPrompt || daily.prompt;
        q.dailyChoices = choices;
        if (!assemblyQuizIds.has(q.id)) {
          const previous = [...(q.dailySituations || [])];
          if (q.id.startsWith('safe-choice/')) {
            previous.push(q.situation);
            q.situation = q.id === 'safe-choice/open-space-safety-bridge' ? bridgeWalk : daily.alternate;
          }
          q.dailySituations = daily.dailyScenes;
          const archived = [...new Set(previous)].filter(s => s !== q.situation && s !== q.reviewSituation && !q.dailySituations.includes(s));
          if (archived.length) q.previousDailySituations = archived;
        }
      }
    }
    for (const choice of [...q.choices, ...(q.dailyChoices || [])]) {
      if ((skill !== 'family-plan' || daily || assemblyQuizIds.has(q.id)) && pictures[choice.label]) choice.icon = pictures[choice.label];
      const reason = definitions.get(choice.practiceId);
      if (reason) choice.feedback = reason.tip;
    }
  }
}
