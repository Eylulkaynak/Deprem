import { hazardTopics, choiceFeedbackForTopics } from './hazard-choice-practice.mjs';
import { firstAidTopics } from './first-aid-choice-practice.mjs';

// Each scene is spoken by Nisa. An opening establishes when and where the child is acting.
// The following sentence focuses attention on the decision that was missed.
const indoors = [
  'Evde yer sallanmaya başladı.', 'Sınıfta ders sırasında deprem başladı.', 'Yer sallanmaya başladı.',
  'Kalabalıkta yer sallanmaya başladı.', 'Şimdi evimizdeki eşyalara bakalım. Yer sallanmaya başladı.',
  'Gece yer sallanmaya başladı.', 'Sınıfta ders sırasında yer sallanmaya başladı.',
  'Evde yer yine sallanmaya başladı.', 'Sınıfta ders sırasında yer yine sallanmaya başladı.',
  'Sarsıntıda korunma hareketlerini yaparken korktun.',
];
const school = [
  'Sınıfta ders sırasında deprem başladı.', 'Sınıfta ders sırasında yer sallanmaya başladı.',
  'Sınıfta ders sırasında yer yine sallanmaya başladı.', 'Sınıfta ders sırasında deprem başladı. Sarsıntıda korunma hareketlerini yaparken korktun.',
  'Yer sallanmaya başladı.', 'Öğrendiklerimizi küçük provalarla hatırlayabiliriz.', 'Yer yine sallanmaya başladı.',
  'Tatbikat prova etmektir ve gerçekten işe yarar.', 'Her provada biraz daha alışırsın.',
];
const leaving = [
  'Sarsıntı geçti.', 'Sallanma durdu.', 'Evde sarsıntı geçti.', 'Evde sallanma durdu.',
  'Kalabalıkta sallanma durdu.', 'Sınıfta ders sırasında sallanma durdu.', 'Gece sallanma durdu.',
  'Sınıfta ders sırasında deprem başladı. Sarsıntı geçti.', 'Sınıfta ders sırasında artçı bitti.', 'Artçı bitti.',
];
const again = [
  'Yer yine sallanmaya başladı.', 'Evde yer yine sallanmaya başladı.', 'Sınıfta ders sırasında yer yine sallanmaya başladı.',
  'Kalabalıkta yer yine sallanmaya başladı.', 'Gece yer yine sallanmaya başladı.',
  'Sınıfta ders sırasında deprem başladı. Yer yine sallanmaya başladı.', 'Artçı bitti. Yer yine sallanmaya başladı.',
  'Sarsıntı geçti. Yer yine sallanmaya başladı.', 'Sallanma durdu. Yer yine sallanmaya başladı.',
];
const outside = [
  'Açık alana çöktün.', 'Açık bir alanda yer sallanmaya başladı.', 'Açık bir alanda yer yine sallanmaya başladı.',
  'Toplanma alanında yer sallanmaya başladı.', 'Buluşma noktasında beklerken yer yine sallanmaya başladı.',
  'Sokakta yürürken deprem oldu.', 'Sokakta yürürken yer yine sallanmaya başladı.',
  'Deprem bitti, dışarı çıktın. Yer yine sallanmaya başladı.', 'Toplanma alanında yer yine sallanmaya başladı.',
];
const outsideAfter = [
  'Deprem bitti, dışarı çıktın.', 'Sarsıntı geçti.', 'Artçı bitti.', 'Sallanma durdu.',
  'Açık bir alanda sallanma durdu.', 'Kalabalıkta sallanma durdu.', 'Sokakta yürürken sallanma durdu.',
  'Artçı bitti. Deprem bitti, dışarı çıktın.', 'Gece deprem bitti, dışarı çıktın.',
];
const outsideAgain = ['Açık bir alanda yer yine sallanmaya başladı.', 'Buluşma noktasında beklerken yer yine sallanmaya başladı.',
  'Sokakta yürürken yer yine sallanmaya başladı.', 'Toplanma alanında yer yine sallanmaya başladı.',
  'Deprem bitti, dışarı çıktın. Yer yine sallanmaya başladı.', 'Açık alana çöktün. Yer yine sallanmaya başladı.',
  'Dışarı çıkarken yer yine sallanmaya başladı.', 'Yer yine sallanmaya başladı.', 'Kalabalıkta yer yine sallanmaya başladı.'];
const drill = [
  'Öğrendiklerimizi küçük provalarla hatırlayabiliriz.', 'Her provada biraz daha alışırsın.',
  'Evde öğrendiklerimizi küçük provalarla hatırlayabiliriz.', 'Sınıfta ders sırasında öğrendiklerimizi küçük provalarla hatırlayabiliriz.',
  'Ailenle küçük bir plan yapmaya ne dersin?', 'Buluşma yerinizi ve aile planınızı konuşun.',
  'Buluşma yerinizi ve aile planınızı konuşun. Öğrendiklerimizi küçük provalarla hatırlayabiliriz.',
  'Ailenle küçük bir plan yapmaya ne dersin? Öğrendiklerimizi küçük provalarla hatırlayabiliriz.',
];
const schoolExit = ['Sınıfta ders sırasında sallanma durdu.', 'Sınıfta ders sırasında deprem başladı. Sarsıntı geçti.',
  'Sınıfta ders sırasında artçı bitti.', 'Sarsıntı geçti.', 'Sallanma durdu.', 'Artçı bitti.',
  'Sallanma durdu. Güvenli çıkış yolunu izleyin.', 'Sarsıntı geçti. Güvenli çıkış yolunu izleyin.', 'Kalabalıkta sallanma durdu.'];
const rubble = ['Yerde kırık camlar ve moloz var.', 'Deprem bitti, dışarı çıktın. Yerde kırık camlar ve moloz var.',
  'Sallanma durdu. Yerde kırık camlar ve moloz var.', 'Binadan çıkarken yerde kırık camlar ve moloz var.',
  'Dışarı çıkarken yerde kırık camlar ve moloz var.', 'Sokakta yürürken yerde kırık camlar ve moloz var.',
  'Toplanma alanında yerde kırık camlar ve moloz var.', 'Açık bir alanda yerde kırık camlar ve moloz var.', 'Kalabalıkta yerde kırık camlar ve moloz var.'];
const damaged = ['Çatlamış, hasarlı bir bina gördün.', 'Artçı bitti. Çatlamış, hasarlı bir bina gördün.',
  'Sarsıntı geçti. Çatlamış, hasarlı bir bina gördün.', 'Deprem bitti, dışarı çıktın. Çatlamış, hasarlı bir bina gördün.',
  'Dışarı çıkarken çatlamış, hasarlı bir bina gördün.', 'Sokakta yürürken çatlamış, hasarlı bir bina gördün.',
  'Buluşma noktasında beklerken çatlamış, hasarlı bir bina gördün.', 'Açık bir alanda çatlamış, hasarlı bir bina gördün.',
  'Kalabalıkta çatlamış, hasarlı bir bina gördün.'];
const cabin = ['Asansördeyken deprem oldu.', 'Gece asansördeyken deprem oldu.', 'Asansördeyken deprem oldu. Yer yine sallanmaya başladı.',
  'Asansördeyken deprem oldu. Korkmak normaldir.', 'Asansördeyken deprem oldu. Sarsıntıda korunma hareketlerini yaparken korktun.',
  'Depremden sonra yeniden sarsıntı olabilir. Asansördeyken deprem oldu.', 'Kalabalıkta asansördeyken deprem oldu.',
  'Asansördeyken deprem oldu. Yer sallanmaya başladı.', 'Asansördeyken yer yine sallanmaya başladı.'];
const parked = ['Araçta güvenli yerde durdun.', 'Araçtayken deprem oldu. Araçta güvenli yerde durdun.',
  'Araçta güvenli yerde durdun. Yer yine sallanmaya başladı.', 'Gece araçta güvenli yerde durdun.',
  'Sarsıntı sürerken araçta güvenli yerde durdun.', 'Araçtayken yer yine sallanmaya başladı. Araçta güvenli yerde durdun.',
  'Araçta güvenli yerde durdun. Korkmak normaldir.', 'Araçta güvenli yerde durdun. Yer sallanmaya başladı.',
  'Araçta güvenli yerde durdun. Sarsıntı geçti. Yer yine sallanmaya başladı.'];
const desk = 'Sağlam masanın altına', protect = 'Başımı ve ensemi kapatırım', cover = 'Çöker, kapanır, tutunurum';
const runWindow = 'Pencereye koşarım', look = 'Pencereden bakarım', door = 'Kapıya doğru koşarım';
const lift = 'Asansörle aşağı inerim', rail = 'Balkona çıkarım', stairs = 'Merdivene koş';
const wait = 'Güvenli yerimde beklerim', leave = 'Merdiveni kullanırım', away = 'Uzak durur, içine girmem';
const during = 'Sarsıntı sürerken ne yapmalısın?', act = 'Ne yaparsın?', how = 'Kendini nasıl korursun?';
const fall = 'Yüksekten düşen ağır bir şey canımızı yakar.', shake = 'Sarsıntı bitene kadar korunmaya devam et.';
const glass = 'Cam kırılabilir ve seni kesebilir. Pencereden ve camdan uzak dur.';
const route = 'Sarsıntı bittiğinde güvenli çıkış yolunu izleyin.', calmExit = 'İtişmeden, koşmadan ilerleyin.';
const after = 'Depremden sonra yeniden sarsıntı olabilir.', group = 'Öğretmenin sana güvenli çıkış yolunu sırayla gösterir.';
const shelves = 'Ağır raflar ve sarkan eşyalar sarsıntıda üstüne düşebilir.';
const hurt = 'Yerde kırık camlar ve moloz var.', damage = 'Çatlamış, hasarlı bir bina gördün.';
const equipment = 'Şimdi evimizdeki eşyalara bakalım.';
const place = 'Önceden konuştuğunuz güvenli yeri hatırla.', fear = 'Korkmak normaldir.';

// Groups are intentionally separate where both options occur on the same card.
const aliases = {
  window: [runWindow, 'Pencereye koş', 'Pencere kenarına', 'Camlı pencereden'],
  watch: [look, 'Pencere önünde dur', 'Pencere yanında beklemek'],
  door: [door, 'Dışarı koşarım', 'Panikle dışarı koşarım', 'Hemen dışarı fırlarım'],
  stairs: [stairs, 'Merdivene koşmak'], lift: [lift, 'Asansöre bin', 'Asansöre binerim', 'Asansörle aşağı inmek'],
  balcony: [rail, 'Balkona çık'], lean: ['Camdan sark'], stand: ['Olduğum yerde dikilirim'],
  ignore: ['Önemsemeden oturup beklerim'], pockets: ['Ellerimi cebime koyarım'], wave: ['Kollarımı sallarım'],
  jump: ['Zıpla', 'Zıplarım'], cabinet: ['Ağır dolabın yanına', 'Dolaba yaslan'],
  mirror: ['Büyük aynanın altına'], dropHold: ['Yanlış'], solo: ['Tek başıma koşarım', 'Koşarak uzaklaşırım'],
  rush: ['Panikle koşarak kaçarım', 'Çığlık atıp koşarım'], reenter: ['Binaya geri dön', 'Hemen içeri girerim', 'Binaya geri girerim', 'Evet, hemen girerim'],
  fetch: ['İçine girip eşyalarıma bakarım', 'Eşya almak için hızlıca geri dönmek', 'Eşya almak için içeri girerim'],
  facade: ['Binanın dibine sığın', 'Duvara yaslanırım'], underDesk: ['Sıranın altında kalırım'],
  ride: ['Asansörde kal', 'İçeride beklerim'], rideDown: [], forceDoor: ['Tek başıma kapıyı tekmelerim', door],
  barefoot: ['Çıplak ayak çıkarım'], step: ['Üstüne basarak geçerim'], road: ['Yola otur'],
  corner: ['Odanın iç köşesinden'], avoidDesk: [desk], open: ['Açık ve boş alan'], meeting: ['Toplanma alanı'],
  leaveCar: ['Hemen dışarı fırlarım'], drive: ['Hızla sürmeye devam ederim'],
  shopfront: ['Vitrin kenarı'], belowBalcony: ['Balkon altı'], pole: ['Elektrik direğine tutun'], bridge: ['Köprünün altında'],
};

// Key, cue for the new setting, question, correct action, representative mistake, and recorded explanation.
const card = (key, cue, prompt, right, wrong, feedback) => ({ key, cue, prompt, right, wrong, feedback });
const windowCase = card('window', fall, 'Sarsıntıda nereye sığınırsın?', desk, 'Pencere kenarına', glass);
const watchCase = card('watch', 'Pencereden ve camdan uzak dur.', how, protect, look, 'Başını ve enseni iki kolunla kapatmak, düşen küçük eşyalardan korur.');
const doorCase = card('door', fear, during, wait, door, 'Koşmak düşmene yol açar. Sallanma durana kadar güvenli yerinde kal.');
const stairsCase = card('stairs', 'Asansör ve merdivene koşma.', 'Sarsıntı başlayınca en güvenlisi ne?', cover, stairs, 'Merdivenler sarsıntı sırasında risklidir; koşmak yaralanma riskini artırır.');
const liftCase = card('lift', 'Asansör elektrik kesilince içinde mahsur bırakabilir.', act, cover, lift, shake);
const balconyCase = card('balcony', 'Balkon ve pencerelerden uzak dur.', during, wait, rail, 'Balkonlar sarsıntıda zarar görebilir. İçeride sağlam bir yerde kalmak daha güvenlidir.');
const standCase = card('stand', place, 'İlk ne yaparsın?', 'Yere çökerim', 'Olduğum yerde dikilirim', 'Sarsıntı başladığında dizlerinin üzerine çök.');
const drillCase = card('ignore', 'Tatbikat prova etmektir ve gerçekten işe yarar.', 'Tatbikat sireninde doğru hareket hangisi?', cover, 'Önemsemeden oturup beklerim', 'Tatbikatı ciddiye al ve doğru adımları uygula.');
const headCase = card('pockets', 'Başını ve enseni koru.', 'Çöktükten sonra başını nasıl korursun?', protect, 'Ellerimi cebime koyarım', 'Başını ve enseni iki kolunla kapatmak, düşen küçük eşyalardan korur.');
const waveCase = card('wave', 'Korkmak normaldir.', how, protect, 'Kollarımı sallarım', 'Başını ve boynunu kollarınla koruyup sarsıntının geçmesini beklersin.');
const jumpCase = card('jump', 'Sarsıntı başladığında dizlerinin üzerine çök.', 'Çöktükten sonra başını nasıl korursun?', protect, 'Zıplarım', 'Başını ve enseni koru.');
const holdCase = card('dropHold', 'Masanın ayağına tutun.', during, 'Başını koruyup sağlam bir eşyanın yanında kal.', door, 'Tutunmak masanın altında kalmanı sağlar. Masa kaysa bile bırakma.');
const cabinetCase = card('cabinet', shelves, 'Sarsıntıda nereye sığınırsın?', desk, 'Ağır dolabın yanına', 'Sağlam bir masanın altı seni düşen eşyalardan korur.');
const mirrorCase = { ...card('mirror', equipment, 'Sarsıntıda nereye sığınırsın?', desk, 'Büyük aynanın altına', 'Pencere, dolap ve ağır eşyalardan uzaklaş.'), situations: drill };
const schoolDoor = card('door', fear, 'Okulda sarsıntı anında ne yaparsın?', 'Sıranın yanına çök-kapan-tutun', door, 'Çıkışlara hücum tehlikelidir; önce çök-kapan-tutun yap ve öğretmeni dinle.');
const schoolWindow = card('window', fall, how, protect, runWindow, glass);
const schoolStairs = card('stairs', place, during, 'Sıranın altında kalırım', stairs, shake);
const schoolWatch = card('watch', 'Cam tehlikelidir. Pencere kenarı güvenli değildir.', 'Okulda sarsıntı anında ne yaparsın?', 'Sıranın yanına çök-kapan-tutun', look, 'Başını ve enseni koru.');

const exitLift = card('lift', 'Asansör elektrik kesilince içinde mahsur bırakabilir.', 'Binadan çıkarken neyi kullanırsın?', leave, lift, route);
const exitBalcony = card('balcony', 'Balkon ve pencerelerden uzak dur.', 'Nasıl davranırsın?', 'Güvenli çıkış yolunu izleyin.', rail, route);
const exitWindow = card('lean', 'Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.', 'Binadan çıkarken neyi kullanırsın?', leave, 'Camdan sark', glass);
const exitSolo = { ...card('solo', 'Önceden konuştuğunuz güvenli yeri hatırla.', 'Nasıl davranırsın?', 'Öğretmenimi dinlerim', 'Tek başıma koşarım', group), scenes: schoolExit };
const orderly = card('rush', fear, 'Nasıl davranırsın?', calmExit, 'Panikle koşarak kaçarım', 'Sarsıntı bitince hızlı değil, kontrollü hareket edilir.');
const exitBack = card('reenter', after, act, 'Girmem, dışarıda beklerim', 'Binaya geri dön', 'Hasarlı binaya girmek çok riskli, uzak dur.');
const exitDesk = card('underDesk', 'Güvenli çıkış yolunu izleyin.', 'Ne yapabilirsin?', 'Öğretmenimi dinlerim', 'Sıranın altında kalırım', group);
const clearWay = card('cabinet', 'Kapı önü, koridor ve çıkış yollarını eşya ile kapatma.', 'Ne yapabilirsin?', 'Güvenli çıkış yolunu izleyin.', 'Dolaba yaslan', route);
const outsideSolo = card('solo', fall, how, 'Başımı koruyup beklerim', 'Tek başıma koşarım', 'Açık bir alanda yere çök.');
const outsideWall = card('facade', 'Bina ve direklerin dibi tehlikelidir; üstüne parça düşebilir.', 'Nerede durmak en güvenli?', 'Binalardan uzak açık alan', 'Binanın dibine sığın', 'Bina, balkon ve elektrik direklerinden uzak dur.');
const noReturn = card('reenter', 'Bina sağlam görünse de tekrar sallanabilir. İçeri girme.', 'Nasıl davranırsın?', 'Girmem, dışarıda beklerim', 'Binaya geri dön', 'Hasarlı binaya girmek çok riskli, uzak dur.');
const checkDamage = card('damage', damage, 'Ne yapabilirsin?', away, 'Binaya geri dön', 'Hasarlı binaya dönüş yetkili değerlendirmesi olmadan yapılmamalıdır.');
const barefoot = card('barefoot', 'Yerde kırık cam ve moloz olabilir; ayakkabı ayağını korur.', 'Dışarı çıkmadan önce ayağına ne giyersin?', 'Dışarı çıkarken ayakkabını giy.', 'Çıplak ayak çıkarım', 'Ayakkabı seni cam ve molozdan korur.');
const step = card('step', hurt, 'Nasıl davranırsın?', 'Dikkatlice uzaktan dolaşırım', 'Üstüne basarak geçerim', 'Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.');
const glassAction = { ...windowCase, prompt: 'İlk ne yaparsın?', right: cover, wrong: runWindow };
const chooseShelter = { ...glassAction, quizPrompt: 'Sarsıntıda nereye sığınırsın?', quizRight: desk, pictured: ['Pencere kenarına', 'Ağır dolabın yanına'] };
const deskHold = { ...holdCase, cue: shake, prompt: 'Doğru mu, yanlış mı? Tutunduğun şey hareket ederse onunla birlikte hareket edersin.',
  right: 'Doğru', wrong: 'Yanlış', quizPrompt: during, quizRight: 'Masanın ayağına tutun.' };
const daylight = scenes => scenes.filter(s => !s.startsWith('Gece '));

const topics = [];
// The short list of pictured distractors also gives new quiz cards alternative actions to compare.
function topic(skill, scenes, decisions, pictured = [], overrides = {}) {
  topics.push({ skill, scenes, decisions, pictured, overrides });
}
topic('indoor-cover', indoors, [chooseShelter, watchCase, doorCase, stairsCase,
  { ...liftCase, pictured: [door, stairs] }, balconyCase, standCase, { ...drillCase, scenes: drill },
  { ...cabinetCase, prompt: 'Kendini nasıl korursun?', right: cover, pictured: [look, rail] }],
  [runWindow, lift, door, rail, stairs, look], { 'Doğru': 'door', 'Pencere kenarına': 'watch' });
topic('school-cover', school, [schoolDoor, schoolWindow, schoolStairs, schoolWatch], [door, runWindow, stairs, look]);
topic('protect-head', indoors, [headCase, waveCase, jumpCase, schoolWindow, watchCase], ['Zıplarım', runWindow, look],
  { 'Yanlış': 'pockets' });
topic('shelter', indoors, [windowCase, cabinetCase, mirrorCase], ['Pencere kenarına', 'Ağır dolabın yanına', 'Büyük aynanın altına']);
topic('drop', indoors, [standCase, glassAction, doorCase, stairsCase], [runWindow, door, stairs]);
topic('hold', indoors, [deskHold, doorCase, watchCase, stairsCase], [door, look, stairs]);
topic('stay-covered', indoors, [doorCase, balconyCase, stairsCase]);
topic('balcony', indoors, [balconyCase, windowCase], [], { 'Doğru': 'balcony' });
topic('glass', indoors, [card('corner', fall, 'Hangi yerden uzak durmalısın?', 'Camlı pencereden', 'Odanın iç köşesinden', glass),
  { ...card('avoidDesk', equipment, 'Hangi yerden uzak durmalısın?', 'Camlı pencereden', desk, 'Sağlam bir masanın altı seni düşen eşyalardan korur.'), situations: drill }, watchCase, balconyCase]);
topic('outdoor-cover', outside, [outsideSolo, outsideWall]);
topic('stairs', leaving, [exitLift, exitBalcony, exitWindow], [lift, rail, 'Camdan sark'], { 'Yanlış': 'lift' });
topic('orderly-exit', leaving, [orderly, exitSolo, exitBack, clearWay], ['Tek başıma koşarım', 'Binaya geri dön', 'Dolaba yaslan'], { 'Doğru': 'rush' });
topic('school-exit', schoolExit, [exitSolo, exitDesk, exitBack], ['Tek başıma koşarım', 'Sıranın altında kalırım', 'Hemen içeri girerim']);
topic('aftershock', again, [chooseShelter, watchCase, doorCase, stairsCase, liftCase,
  { ...cabinetCase, prompt: 'Artçı sarsıntıda ne yaparsın?', right: cover, wrong: 'Dolaba yaslan', pictured: [runWindow, door] },
  { ...outsideSolo, scenes: outsideAgain, pictured: ['Tek başıma koşarım', 'Binaya geri dön', door] },
  { ...noReturn, scenes: outsideAfter, pictured: ['Tek başıma koşarım', 'Binaya geri dön', 'Dolaba yaslan'] },
  { ...checkDamage, scenes: outsideAfter, prompt: 'Doğru mu, yanlış mı? Artçılar hasarlı yerleri daha çok yıkabilir; uzak dur.',
    right: 'Doğru', wrong: 'Yanlış', quizPrompt: checkDamage.prompt, quizRight: away, pictured: ['Binaya geri dön', 'Tek başıma koşarım', 'Dolaba yaslan'] }],
  [runWindow, 'Dolaba yaslan', door, stairs, lift, look], { 'Yanlış': 'damage', 'Pencere kenarına': 'watch' });
topic('rubble', rubble, [{ ...step, cue: 'Dışarı çıkarken ayakkabını giy.' }, { ...barefoot, practiceSituations: leaving, quizPrompt: 'Nasıl davranırsın?', quizRight: 'Dikkatlice uzaktan dolaşırım' },
  card('jump', 'Yerde kırık cam ve moloz olabilir; ayakkabı ayağını korur.', 'Nasıl davranırsın?', 'Dikkatlice uzaktan dolaşırım', 'Zıpla', 'Ayakkabı seni cam ve molozdan korur.'),
  card('door', 'Sarsıntı bitince hızlı değil, kontrollü hareket edilir.', act, 'Dikkatlice uzaktan dolaşırım', 'Panikle dışarı koşarım', calmExit),
  card('road', 'Toplanma alanına sakin şekilde git.', 'Nasıl davranırsın?', 'Dikkatlice uzaktan dolaşırım', 'Yola otur', route)],
  ['Zıpla', 'Yola otur', 'Panikle dışarı koşarım'], { 'Yanlış': 'barefoot' });
topic('damaged-building', damaged, [
  { ...noReturn, pictured: ['Eşya almak için içeri girerim', 'Binanın dibine sığın'] },
  { ...card('fetch', 'Buluşma noktasında beklerken arkadaşın "içeri girip oyuncağını alalım" dedi.', 'Nasıl davranırsın?', 'Girmem, dışarıda beklerim', 'Eşya almak için içeri girerim', 'Hasarlı binaya girmek çok riskli, uzak dur.'), pictured: ['Binaya geri dön', 'Tek başıma koşarım'] },
  { ...outsideWall, pictured: ['Tek başıma koşarım', 'Binaya geri dön'], prompt: 'Ne yapabilirsin?', right: away },
  { ...outsideSolo, pictured: ['Eşya almak için içeri girerim', 'Binanın dibine sığın'], cue: place, prompt: 'Ne yapabilirsin?', right: 'Girmem, dışarıda beklerim' },
  { ...exitLift, cue: after, prompt: 'Nasıl davranırsın?', right: away, pictured: ['Binaya geri dön', 'Tek başıma koşarım'] },
  { ...noReturn, key: 'afterReturn', cue: 'Artçılar hasarlı yerleri daha çok yıkabilir; uzak dur.', pictured: ['Eşya almak için içeri girerim', 'Binanın dibine sığın'] },
], ['Binaya geri dön', 'Tek başıma koşarım', 'Binanın dibine sığın'], { 'Yanlış': 'reenter' });
const cabinExit = 'Tüm düğmelere basıp açılan ilk katta inersin.';
const inLift = [card('ride', 'Asansör elektrik kesilince içinde mahsur bırakabilir.', 'Ne yaparsın?', cabinExit, 'Asansörde kal', 'Kapıyı zorlamaya çalışma.'),
  card('rideDown', 'Depremden sonra yeniden sarsıntı olabilir.', 'Ne yapabilirsin?', 'En yakın katta çık', lift, cabinExit),
  card('jump', fear, 'Nasıl davranırsın?', 'En yakın katta çık', 'Zıpla', cabinExit),
  card('forceDoor', 'Kapıyı zorlamaya çalışma.', 'Ne yapabilirsin?', cabinExit, 'Tek başıma kapıyı tekmelerim', 'Asansördeyken kapıyı zorlamaya çalışma.')];
topic('lift', leaving, [exitLift, exitWindow, exitBalcony, ...inLift.map(d => ({ ...d, scenes: cabin,
  pictured: ['Asansörde kal', 'Zıpla', door, lift] }))], [lift, 'Camdan sark', rail]);
const belted = 'Sarsıntı bitene kadar araç içinde kal ve emniyet kemerini çözme.', inCar = 'Arabada beklerim';
topic('vehicle-wait', parked, [
  card('leaveCar', fall, during, inCar, 'Hemen dışarı fırlarım', 'Dışarı fırlamak yerine arabada beklemek daha güvenli.'),
  card('jump', belted, how, inCar, 'Zıplarım', 'Sarsıntı geçene kadar emniyet kemerli, arabada beklersin.'),
  card('watch', 'Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.', act, inCar, look, belted),
  card('drive', 'Araçtayken sürücünün güvenli bir yerde durmasını bekle.', 'Ne yapabilirsin?', inCar, 'Hızla sürmeye devam ederim', belted),
  { ...card('seatbelt', after, 'Doğru mu, yanlış mı? ' + belted, 'Doğru', 'Yanlış', belted), quizPrompt: during, quizRight: inCar },
], ['Hemen dışarı fırlarım', 'Zıplarım', look], { 'Yanlış': 'seatbelt' });
const clearArea = 'Binalardan uzak açık alan', whereOutside = 'Dışarıda güvenli yer hangisi?';
topic('open-space', outside, [
  card('shopfront', 'Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.', whereOutside, clearArea, 'Vitrin kenarı', glass),
  card('belowBalcony', fall, 'Nerede durmak en güvenli?', 'Açık ve boş alan', 'Balkon altı', 'Bina, balkon ve elektrik direklerinden uzak dur.'),
  card('pole', 'Toplanma alanına giderken bina cepheleri ve enerji hatlarından uzak dur.', whereOutside, clearArea, 'Elektrik direğine tutun', 'Bina, balkon ve elektrik direklerinden uzak dur.'),
  outsideWall,
  card('bridge', 'Köprü ve üst geçit altı tehlikeli; açık yerde durmalısın.', 'Buluşma noktası nasıl bir yer olmalı?', clearArea, 'Köprünün altında', 'Köprü ve üst geçitlerin altından uzak, açık bir yerde durursun.'),
], ['Vitrin kenarı', 'Balkon altı', 'Elektrik direğine tutun', 'Binanın dibine sığın'], { 'Yanlış': 'facade' });
topic('falling-debris', outsideAfter, [
  card('open', fall, 'Dışarıdaysan nereden uzak durursun?', 'Bina cepheleri ve enerji hatları', 'Açık ve boş alan', 'Bina, balkon ve elektrik direklerinden uzak dur.'),
  card('meeting', 'Toplanma alanına sakin şekilde git.', 'Dışarıdaysan nereden uzak durursun?', 'Bina cepheleri ve enerji hatları', 'Toplanma alanı', 'Toplanma alanına giderken bina cepheleri ve enerji hatlarından uzak dur.'),
  outsideWall,
], [], { 'Yanlış': 'facade' });
topic('calm', indoors, [
  card('rush', 'Sarsıntıda korunma hareketlerini yaparken korktun.', 'Ne yapabilirsin?', 'Korunmaya devam edip yavaşça nefes alırım', 'Çığlık atıp koşarım', 'Korunurken yavaşça nefes almaya çalış.'),
  doorCase,
], [], { 'Doğru': 'rush' });

// Keep the practice IDs already present in saved daily lessons.
const savedKeys = {
  'damaged-building': { reenter: 'go-back-inside', fetch: 'fetch-belongings', facade: 'beside-building', solo: 'run-alone' },
  'open-space': { facade: 'beside-building', shopfront: 'glass-front', bridge: 'under-bridge' },
  signal: { lean: 'lean-from-window', shout: 'constant-shouting', wave: 'wave-unseen', dust: 'raise-dust',
    jump: 'jump-to-signal', torch: 'signal-torch', radio: 'signal-radio' },
};
export const safetyQuestionRoutes = new Map();

export const safetyRoutes = {};
export const safetyCases = [];
export const safetyQuizCards = [];
const extendedTopics = [...hazardTopics, ...firstAidTopics];
export const safetyChoiceFeedback = choiceFeedbackForTopics(extendedTopics);
const usedPrompts = new Set();
for (const { skill, scenes, decisions, pictured, overrides } of [...topics, ...extendedTopics]) {
  const routes = {};
  const keyFor = key => savedKeys[skill]?.[key] || 'safety-' + key;
  for (const decision of decisions)
    for (const label of aliases[decision.key] || []) routes[label] = keyFor(decision.key);
  for (const [label, key] of Object.entries(overrides)) routes[label] = keyFor(key);
  safetyRoutes[skill] = routes;
  // Selecting a lower floor while already riding is a different mistake from boarding to evacuate.
  const cabinRoutes = { ...routes, [lift]: keyFor('rideDown') };
  if (skill === 'lift') safetyQuestionRoutes.set('child-8/q1', cabinRoutes);
  if (skill === 'damaged-building') safetyQuestionRoutes.set('safe-choice/artci-bittiginde', { ...routes, 'Binaya geri dön': keyFor('afterReturn') });
  for (const [index, d] of decisions.entries()) {
    const key = keyFor(d.key);
    const settings = d.scenes || scenes;
    const situations = d.situations || settings.filter(s => !s.includes(d.cue)).map(s => s + ' ' + d.cue);
    const id = skill + '/' + key;
    if (key.startsWith('safety-')) safetyCases.push({ ...d, id, situations: daylight(d.practiceSituations || situations) });
    if (!pictured.length) continue;
    const quizId = skill + '-safety-' + d.key;
    const mapping = settings === cabin ? cabinRoutes : routes;
    if (settings === cabin) safetyQuestionRoutes.set('safe-choice/' + quizId, mapping);
    const illustrated = d.pictured || pictured;
    const options = illustrated.slice(index % illustrated.length).concat(illustrated.slice(0, index % illustrated.length))
      .filter(label => mapping[label] !== key);
    if (options.length < 2 || !mapping[options[0]] || !mapping[options[1]] || mapping[options[0]] === mapping[options[1]])
      throw Error('Need two different follow-up decisions for ' + id);
    const prompt = d.quizPrompt || d.prompt;
    const ordered = situations.slice(index % situations.length).concat(situations.slice(0, index % situations.length));
    const unused = ordered.filter(s => !usedPrompts.has(s + '\n' + prompt));
    const primary = unused.find(s => s.length <= 110) || unused[0];
    if (!primary) throw Error('Repeated safety scenario for ' + id);
    usedPrompts.add(primary + '\n' + prompt);
    const review = ordered.find(s => s !== primary);
    const wrongAnswers = options.slice(0, 2);
    const feedbackByAnswer = Object.fromEntries(wrongAnswers.map(label =>
      [label, decisions.find(other => keyFor(other.key) === mapping[label]).feedback]));
    safetyQuizCards.push({ id: quizId, skill, childOnly: true, retryFor: [key], situation: primary,
      reviewSituation: review, dailySituations: daylight(situations).filter(s => s !== primary && s !== review),
      prompt, answers: [d.quizRight || d.right, ...wrongAnswers], feedback: d.feedback, feedbackByAnswer,
      ...(d.dailyAnswers ? { dailyAnswers: d.dailyAnswers } : {}) });
  }
}
export const safetyQuizIds = new Set(safetyQuizCards.map(q => 'safe-choice/' + q.id));
