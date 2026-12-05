import { safetyCases, safetyChoiceFeedback, safetyRoutes, safetyQuestionRoutes } from './safety-choice-practice.mjs';
import { sharedChoiceIllustrations } from './hazard-choice-practice.mjs';
import { firstAidPicture } from './first-aid-choice-practice.mjs';
import { newsCases, newsFeedbackFor, newsPicture, newsRoutes } from './news-choice-practice.mjs';
import { assemblyRoute, newAssemblyPractice } from './assembly-choice-practice.mjs';

// The keys are saved with children's progress. The Turkish lines are also the Nisa transcripts.
const plan = 'Ailenle küçük bir plan yapmaya ne dersin?';
const drill = 'Öğrendiklerimizi küçük provalarla hatırlayabiliriz.';
const apart = 'Deprem olduğunda farklı yerlerde olabilirsiniz.';
const packed = 'Haydi, çantamızı birlikte hazırlayalım.';
const items = 'Şimdi evimizdeki eşyalara bakalım.';
const home = 'Evde', school = 'Sınıfta ders sırasında', meeting = 'Toplanma alanında';
const outside = 'Deprem bitti, dışarı çıktın.', waiting = 'Buluşma noktasında beklerken';
const ended = 'Sarsıntı geçti.', mother = 'Deprem oldu, anneni merak ediyorsun.';
const busy = 'Depremden sonra telefon hatları yoğun olabilir.', delay = 'Mesajın ulaşması zaman alabilir.';
const rumour = 'Bir arkadaşın "yeni büyük deprem olacak" diye korkutucu bir şey söyledi.';
const heard = 'Duyduğumuz her haber doğru olmayabilir.';
const practice = 'Her provada biraz daha alışırsın.', packIntro = 'Haydi, acil durum çantamızı tanıyalım.';
const targetMeeting = 'Önceden seçilen buluşma noktası', sms = 'Kısa mesaj at';
const early = 'Aile buluşma noktasını önceden seç.', family = 'Ailedeki herkes';
const outdoor = 'Binalardan uzak açık alan', official = 'Resmi açıklamayı beklerim';
const where = 'Buluşma noktası nasıl bir yer olmalı?', act = 'Ne yapabilirsin?';
const short = 'Nerede olduğunu ve durumunu kısaca anlat.';
const lower = text => text[0].toLocaleLowerCase('tr') + text.slice(1);

// Each opening was selected for its ending. Sentence fragments use Turkish sentence case.
function settings(ending, ...openings) {
  return [ending, ...openings.map(start => start + ' ' + (/[.?!]$/.test(start) ? ending : lower(ending)))];
}

const cases = new Map();
function define(key, scenes, prompt, right, wrong, explanation) {
  if (cases.has(key) || new Set(scenes).size < 5 || right === wrong) throw Error('Invalid practice case: ' + key);
  cases.set(key, { scenes, prompt, right, wrong, explanation });
  return key;
}

// Who knows the plan, when to agree on a place, and how to reach someone are separate decisions.
const oneParent = define('one-parent', settings(apart, plan, drill, 'Buluşma yerinizi ve aile planınızı konuşun.', 'Güvenli yerleri önceden bir büyüğünle tanıyabilirsin.'),
  'Aile planını kimler bilmeli?', family, 'Sadece babam', 'Sadece bir kişi bilirse, diğerleri ne yapacağını bilemez.');
const noPlan = define('no-plan', settings(delay, apart, mother, outside, meeting, waiting),
  'Aileni nasıl bulursun?', targetMeeting, 'Tek başıma koşarım', 'Önceden konuştuğunuz buluşma noktasına gidersin. Herkes orayı bildiği için kolayca bir araya gelirsiniz.');
const planBefore = define('choose-before', settings(plan, home, practice, drill, 'Güvenli yerleri önceden bir büyüğünle tanıyabilirsin.'),
  'Ne yapabilirsin?', early, 'Toplanma yerini olaydan sonra seçmek', 'Toplanma alanı aile planında önceden belirlenmelidir.');
const contactPerson = define('one-contact', settings(apart, busy, delay, mother, 'Bazen uzaktaki birine ulaşmak daha kolay olur.'),
  act, 'Aile planında belirlenen şehir dışı kişiye durum bildirimi yap.', 'Herkesi peş peşe aramak', 'Yakın yerler meşgul olabilir; uzaktaki bir kişiye herkes haber verebilir.');
const sendAll = define('send-to-family', settings(mother, waiting, school, meeting, outside),
  act, 'Aile planında belirlenen şehir dışı kişiye durum bildirimi yap.', 'Hemen herkese iletmek', 'Buluşma yerinizi ve aile planınızı konuşun.');
const repeatedCalls = define('repeated-calls', settings(busy, mother, outside, 'Kalabalıkta', meeting, 'Gece'),
  'Telefon hatları yoğunsa ne yaparsın?', sms, 'Sürekli ara', 'Aramak hattı meşgul eder. Küçük bir mesaj daha kolay ulaşır.');
const videoCall = define('video-call', settings(mother, 'Açık bir alanda', 'Gece', apart, 'Kalabalıkta', home),
  act, 'Kısa ve net mesaj göndermek', 'Görüntülü arama yaparım', 'Doğru. Kısa mesaj, yoğun hatlarda sesli aramaya göre daha kolay ulaşabilir.');
const longMessage = define('long-message', settings(delay, ended, busy, school, 'Gece', 'Kalabalıkta'),
  'Mesajın nasıl olmalı?', short, 'Çok uzun, her şeyi anlatan', 'Evet. Kısa ve açık bir mesajla nerede olduğunu ve durumunu anlatabilirsin.');

const reenter = define('return-inside', settings('Buluşma noktasında beklerken arkadaşın "içeri girip oyuncağını alalım" dedi.', ended, outside, 'Sallanma durdu.', 'Artçı bitti.'),
  'Nasıl davranırsın?', 'Girmem, dışarıda beklerim', 'Eşya almak için içeri girerim', 'Binaya geri dönmek tehlikelidir, artçı sarsıntılar olabilir. Buluşma noktasında büyüklerinle bekle.');
const facade = define('beside-building', settings('Çatlamış, hasarlı bir bina gördün.', outside, 'Sokakta yürürken', 'Binadan çıkarken', 'Sarsıntı bittiğinde'),
  where, outdoor, 'Yüksek bir binanın önü', 'Binaların dibi güvenli değil. Açık alan daha iyi.');
const balcony = define('balcony', settings('Yüksekten düşen ağır bir şey canımızı yakar.', outside, 'Sokakta yürürken', 'Binadan çıkarken', 'Dışarı çıkarken'),
  where, outdoor, 'Balkon altı', 'Bina, balkon ve elektrik direklerinden uzak dur.');
const shopWindow = define('glass-front', settings('Yerde kırık camlar ve moloz var.', ended, outside, 'Sokakta yürürken', 'Binadan çıkarken'),
  where, outdoor, 'Vitrin kenarı', 'Binalardan uzak, açık ve güvenli bir alan olmalı. Açık alanda üstüne bir şey düşme tehlikesi azdır.');
const bridge = define('under-bridge', settings('Sokakta yürürken deprem oldu.', 'Gece', 'Kalabalıkta', apart, 'Köprünün altında'),
  where, outdoor, 'Köprünün altında', 'Köprü ve üst geçit altı tehlikeli; açık yerde durmalısın.');
const waitOnRoad = define('wait-on-road', settings('Sallanma durdu.', 'Sokakta yürürken', 'Kalabalıkta', 'Dışarı çıkarken', 'Açık bir alanda'),
  'Dışarı çıkınca nereye gidersin?', 'Buluşma noktasına giderim', 'Yola otur', 'Toplanma alanına sakin şekilde git.');
const runAlone = define('run-alone', settings(outside, apart, 'Sallanma durdu.', mother, 'Artçı bitti.'),
  'Aileni nasıl bulursun?', targetMeeting, 'Tek başıma koşarım', 'Aklına gelen rastgele yere gitme. Önceden belirlediğiniz yere git.');
const goBack = define('go-back-inside', settings('Çatlamış, hasarlı bir bina gördün.', ended, waiting, 'Açık bir alanda', outside),
  'Nasıl davranırsın?', 'Girmem, dışarıda beklerim', 'Binaya geri girerim', 'Hasarlı binaya girmek çok riskli, uzak dur.');
const fetchItem = define('fetch-belongings', settings('Depremden sonra yeniden sarsıntı olabilir.', outside, ended, waiting, meeting),
  'Toplanma alanında ne yaparsın?', 'Ailenle buluş', 'Eşya almak için içeri girerim', 'Binaya geri dönmek tehlikelidir, artçı sarsıntılar olabilir. Buluşma noktasında büyüklerinle bekle.');

const postponeBag = define('pack-in-advance', settings(packed, plan, items, drill, home),
  'Afet çantası için en doğru yaklaşım hangisidir?', 'Çanta önceden hazır ve erişilebilir olmalıdır.', 'Çantayı sadece deprem olduktan sonra hazırlamak', 'Bu çantayı bir büyüğümüzle birlikte, deprem olmadan önce hazırlarız.');
const leaveDocuments = define('document-copies', settings(packIntro, plan, items, drill, home),
  'Afet çantası için en doğru yaklaşım hangisidir?', 'Acil çanta, evrak kopyaları ve ilaç listesini erişilebilir tut.', 'Belgeler çantada gereksiz yer kaplar', 'Önemli belge kopyaları afet sonrası işlemleri kolaylaştırabilir.');
const bagLocation = define('find-the-bag', settings('Çantamızın yerini ailece biliriz.', plan, drill, packed, items),
  'Afet çantası için en doğru yaklaşım hangisidir?', 'Çanta görünür ve erişilebilir yerde olmalıdır', 'Çantayı sadece deprem olduktan sonra hazırlamak', 'Acil çantanı görünür bir yerde tut.');
const childNeeds = define('include-children', settings('Deprem olduğunda farklı yerlerde olabilirsiniz.', packed, packIntro, items, 'Öğrendiklerimizi küçük provalarla hatırlayabiliriz.'),
  'Özel ihtiyaç planı hazırlanırken hangisi mutlaka düşünülmelidir?', 'İlaç, medikal cihaz ve bakım ihtiyaçları', 'Sadece yetişkinlerin ihtiyaçları', 'Bebek, yaşlı, engelli ve evcil hayvan ihtiyaçları da plana dahil edilmelidir.');
const sameNeeds = define('individual-needs', settings('İhtiyacımız olan eşyaları bul.', packed, packIntro, plan, items),
  'Özel ihtiyaç planı hazırlanırken hangisi mutlaka düşünülmelidir?', 'İlaç, medikal cihaz ve bakım ihtiyaçları', 'Herkesin aynı malzemeye ihtiyaç duyacağı', 'İlaç, cihaz, bakım ve beslenme ihtiyaçları kişiye göre değişir.');

const hearOnly = define('check-source', settings(heard, waiting, meeting, school, home),
  'Deprem haberlerini nereden öğrenmelisin?', 'AFAD ve radyodan', 'Kulaktan duyma söylentilerden', 'Herkesin söylediği doğru olmayabilir. Resmi kaynağa güven.');
const forward = define('forward-rumour', settings(rumour, home, school, waiting, meeting),
  'Nasıl davranırsın?', 'Resmi kaynak veya güvenilir kanal ile doğrulamak', 'Hemen herkese iletmek', 'Yanlış haber korkuyu artırır. Önce doğru mu diye kontrol et.');
const scare = define('alarmed-friend', settings('Korkmak normaldir.', 'Sallanma durdu.', heard, school, waiting, home),
  'Bir arkadaşın "yeni büyük deprem olacak" diye korkutucu bir şey söyledi. Ne yaparsın?', official, 'Korkup herkese hemen söylerim', 'Depremin zamanı önceden bilinemez. Söylentiye kapılma.');
const panic = define('run-on-rumour', settings(heard, rumour, 'Kalabalıkta', 'Açık bir alanda', outside),
  act, official, 'Panikle dışarı koşarım', 'Kimse depremin ne zaman olacağını kesin bilemez. Böyle söylentilere inanma, sakin ol ve resmi açıklamaları bekle.');
const askNoOne = define('ask-a-grownup', settings(rumour, 'Kalabalıkta', 'Açık bir alanda', 'Gece', outside),
  act, 'Büyüğüme haber veririm', 'Hiçbir şey yapmam', 'Kafanı karıştıran bir şey duyarsan güvendiğin bir büyüğüne sor.');
const checkByCalling = define('verify-a-report', settings(busy, heard, rumour, home, waiting),
  'Afet sonrası teyitsiz bir yardım çağrısı gördüğünde ne yapmalısın?', 'Resmi kaynak veya güvenilir kanal ile doğrulamak', 'Herkesi peş peşe aramak', 'Yanlış haber korkuyu artırır. Önce doğru mu diye kontrol et.');
// Older daily decks can still be resumed with their original wording and scenes.
for (const { key, scenes, prompt, right, wrong, explanation } of newsCases) {
  if (!cases.has(key)) define(key, scenes, prompt, right, wrong, explanation);
}

const windowSignal = define('lean-from-window', settings('Yardım etmek, her işi tek başına yapmak demek değildir.', home, school, 'Kalabalıkta', ended),
  'Yardım isterken ne kullanırsın?', 'Düdük çal', 'Camdan sark', 'Düdük çalmak bağırmaktan daha az yorar ve daha uzağa duyulur.');
const shout = define('constant-shouting', settings('Enkaz altında kaldın.', 'Gece', home, 'Kalabalıkta', 'Sarsıntı bittiğinde'),
  'Kurtarma ekibine sesini en iyi nasıl duyurursun?', 'Boruya veya duvara vur', 'Sürekli bağır', 'Boruya veya duvara vurmak ya da düdük çalmak, az enerjiyle çok ses çıkarır.');
const wave = define('wave-unseen', settings('Enkaz altında kaldın.', 'Karanlıkta', ended, 'Sallanma durdu.', 'Sınıfta ders sırasında'),
  'Yardım isterken ne kullanırsın?', 'Düdük çal', 'Kollarımı sallarım', 'Düdük, enkaz altında sesimizi duyurmak için çantaya konur.');
const dust = define('raise-dust', settings('Ortalık çok tozlu.', 'Enkaz altında kaldın.', 'Sıkışıp kaldığında', 'Sarsıntı bittiğinde', ended),
  'Kurtarma ekibine sesini en iyi nasıl duyurursun?', 'Boruya veya duvara vur', 'Toz kaldır', 'Düdük veya sert bir zemine vurma sesi kullan.');
const jump = define('jump-to-signal', settings('Sallanma durdu.', 'Enkaz altında kaldın.', 'Sıkışıp kaldığında', 'Gece', home),
  'Kurtarma ekibine sesini en iyi nasıl duyurursun?', 'Boruya veya duvara vur', 'Zıpla', 'Boruya veya duvara vurmak ya da düdük çalmak, az enerjiyle çok ses çıkarır.');

const updatePlan = define('update-plan', settings(practice, plan, drill, school, home),
  'Tatbikat sonrası yapılması gereken en faydalı adım hangisidir?', 'Aksayan noktaları not edip planı güncellemek', 'Planı hiç değiştirmeden bırakmak', 'Tatbikat sonrası aksayan noktaları not alıp güncelle.');
const checkBag = define('regular-bag-check', settings(packed, practice, 'Buluşma yerinizi ve aile planınızı konuşun.', 'Güvenli yerleri önceden bir büyüğünle tanıyabilirsin.', 'Sınıfta ders sırasında'),
  'Ne yapabilirsin?', 'Planı ve çantayı düzenli kontrol etmek', 'Çanta kontrolünü takvime bağlamamak', 'Periyodik kontrol çantanın güncel kalmasını sağlar.');
const practiseAgain = define('practise-again', settings(drill, plan, home, school, 'Buluşma yerinizi ve aile planınızı konuşun.'),
  'Tatbikatı ne sıklıkla yapmak iyidir?', 'Belli aralıklarla tekrar tekrar', 'Hayatta sadece bir kez', 'Tatbikatı tekrar tekrar yapmak adımları alışkanlık hâline getirir.');

// A second situation for the same decision lets the next lesson change more than the location.
const extraSettings = new Map([
  [oneParent, settings('Buluşma yerinizi ve aile planınızı konuşun.', plan, drill, home, apart)],
  [noPlan, settings(mother, outside, meeting, waiting, 'Sarsıntı bittiğinde')],
  [planBefore, settings(apart, items, home, 'Buluşma yerinizi ve aile planınızı konuşun.', practice)],
  [contactPerson, [...settings(delay, busy, waiting, meeting, outside), ...settings(busy, waiting, 'Gece', home, outside, meeting)]],
  [sendAll, settings(delay, apart, 'Kalabalıkta', home, 'Sarsıntı bittiğinde')],
  [repeatedCalls, settings(delay, mother, school, meeting, busy, outside)],
  [videoCall, settings(delay, 'Gece', 'Sarsıntı bittiğinde', ended, apart, home)],
  [longMessage, settings(mother, meeting, outside, busy, waiting)],
  [reenter, settings('Depremden sonra yeniden sarsıntı olabilir.', outside, waiting, ended, meeting)],
  [facade, settings('Yerde kırık camlar ve moloz var.', 'Kalabalıkta', 'Açık bir alanda', 'Gece', 'Sarsıntı bittiğinde', home)],
  [balcony, settings('Yerde kırık camlar ve moloz var.', 'Dışarı çıkarken', 'Sallanma durdu.', 'Açık bir alanda', 'Gece')],
  [shopWindow, settings('Çatlamış, hasarlı bir bina gördün.', 'Kalabalıkta', 'Gece', ended, 'Dışarı çıkarken')],
  [bridge, settings('Sallanma durdu.', 'Köprünün altında', 'Sokakta yürürken', 'Dışarı çıkarken', 'Gece')],
  [waitOnRoad, settings(outside, 'Kalabalıkta', 'Sarsıntı bittiğinde', 'Gece', apart)],
  [runAlone, [...settings(mother, 'Kalabalıkta', 'Açık bir alanda', home), 'Sarsıntı bittiğinde anneni merak ediyorsun.']],
  [goBack, settings('Depremden sonra yeniden sarsıntı olabilir.', 'Sallanma durdu.', 'Artçı bitti.', 'Binadan çıkarken', 'Dışarı çıkarken')],
  [fetchItem, settings('Çatlamış, hasarlı bir bina gördün.', 'Dışarı çıkarken', 'Sarsıntı bittiğinde', 'Kalabalıkta', 'Gece')],
  [postponeBag, settings(items, plan, drill, 'Güvenli yerleri önceden bir büyüğünle tanıyabilirsin.', practice)],
  [leaveDocuments, settings('İhtiyacımız olan eşyaları bul.', plan, home, packed, packIntro)],
  [bagLocation, settings(items, 'Çantamızın yerini ailece biliriz.', packed, packIntro, home)],
  [childNeeds, settings(packed, 'Buluşma yerinizi ve aile planınızı konuşun.', practice, home, plan)],
  [sameNeeds, settings(packIntro, items, drill, home, practice)],
  [hearOnly, settings(rumour, 'Gece', outside, 'Sokakta yürürken', 'Açık bir alanda', ended, busy, delay, 'Artçı bitti.', 'Sallanma durdu.')],
  [forward, settings(heard, 'Gece', 'Sarsıntı bittiğinde', ended, busy, apart)],
  [scare, settings(heard, 'Sallanma durdu.', practice, outside, 'Sokakta yürürken')],
  [panic, settings(rumour, 'Sarsıntı bittiğinde', 'Binadan çıkarken', 'Dışarı çıkarken', 'Sallanma durdu.')],
  [askNoOne, settings(heard, home, school, waiting, 'Sokakta yürürken', 'Sallanma durdu.')],
  [checkByCalling, settings(delay, heard, meeting, 'Kalabalıkta', waiting)],
  [windowSignal, settings('Korkmak normaldir.', 'Dışarı çıkarken', 'Sarsıntı bittiğinde', school, home)],
  [shout, settings('Ortalık çok tozlu.', 'Gece', home, 'Kalabalıkta', school, 'Dışarı çıkarken')],
  [wave, settings('Ortalık çok tozlu.', 'Karanlıkta', 'Açık bir alanda', 'Binadan çıkarken', 'Gece')],
  [dust, settings('Enkaz altında kaldın.', 'Binadan çıkarken', 'Sallanma durdu.', 'Dışarı çıkarken', 'Artçı bitti.', 'Sokakta yürürken')],
  [jump, settings('Enkaz altında kaldın.', 'Sarsıntı bittiğinde', 'Artçı bitti.', 'Sokakta yürürken', 'Açık bir alanda')],
  [updatePlan, settings(drill, 'Buluşma yerinizi ve aile planınızı konuşun.', practice, home, plan)],
  [checkBag, settings(items, packIntro, packed, practice, plan)],
  [practiseAgain, settings(practice, 'Buluşma yerinizi ve aile planınızı konuşun.', school, home, drill, apart,
    'Tatbikat prova etmektir ve gerçekten işe yarar.', 'Güvenli yerleri önceden bir büyüğünle tanıyabilirsin.', packed)],
]);

// Both objects can belong in an emergency bag. The question always specifies the job to do.
const equipment = {
  'bag-light': ['El feneri', 'Karanlıkta ne kullanırsın?', 'El feneri karanlıkta yolumuzu aydınlatır.'],
  'bag-radio': ['Radyo', 'Deprem haberlerini nereden öğrenmelisin?', 'AFAD ve radyo gibi resmi kaynaklar doğru bilgi verir.'],
  water: ['Su', 'Yardım gelmeden önce en çok neye ihtiyacımız olur?', 'Susuz kalmamak için içecek bir şey lazım.'],
  signal: ['Düdük', 'Yardım isterken ne kullanırsın?', 'Düdük, enkaz altında sesimizi duyurmak için çantaya konur.'],
};
const objectKeys = { Vazo: 'vase', Parfüm: 'perfume', Oyuncak: 'toy', Radyo: 'radio', 'El feneri': 'torch', Düdük: 'whistle' };
function equipmentCase(skill, wrong) {
  const key = skill + '-' + objectKeys[wrong];
  if (!cases.has(key)) {
    const [right, prompt, explanation] = equipment[skill];
    const extra = { 'bag-light': ['Dışarı çıkarken', 'Binadan çıkarken'], 'bag-radio': [waiting, 'Sarsıntı bittiğinde'],
      water: [waiting, 'Dışarı çıkarken'], signal: ['Sıkışıp kaldığında', 'Karanlıkta'] };
    const places = ['Evde', 'Sınıfta', 'Toplanma alanında', 'Gece', 'Açık bir alanda', ...extra[skill].map(p => p + ' yanında')];
    const scenes = places.map((place, i) =>
      place + ' ' + (i % 2 ? lower(right) + ' ve ' + lower(wrong) : lower(wrong) + ' ve ' + lower(right)) + ' var.');
    define(key, scenes, prompt, right, wrong, explanation);
  }
  return key;
}

const routes = {
  ...safetyRoutes,
  'family-plan': { 'Sadece babam': oneParent, 'Hiç kimse': noPlan, 'Yanlış': oneParent,
    'Herkesi peş peşe aramak': contactPerson, 'Hemen herkese iletmek': sendAll, 'Görüntülü arama yaparım': videoCall,
    'Tek başıma koşarım': runAlone, 'Balkon altı': balcony, 'Vitrin kenarı': shopWindow },
  meeting: { 'Binaya geri girerim': reenter, 'Eşya almak için içeri girerim': fetchItem, 'Hemen içeri girerim': reenter, 'Binaya geri dön': reenter,
    'Yüksek bir binanın önü': facade, 'Binanın dibine sığın': facade, 'Bina dibinde bekle': facade, 'Balkon altı': balcony,
    'Balkona çık': 'go-to-balcony', 'Vitrin kenarı': shopWindow, 'Köprünün altında': bridge, 'Yola otur': waitOnRoad, 'Tek başıma koşarım': runAlone, 'Yanlış': planBefore },
  contact: { 'Herkesi peş peşe aramak': repeatedCalls, 'Durmadan telefonla ararım': repeatedCalls, 'Sürekli ara': repeatedCalls,
    'Doğru': repeatedCalls, 'Yanlış': repeatedCalls, 'Görüntülü arama yaparım': videoCall, 'Görüntülü ara': videoCall,
    'Toplanma yerini olaydan sonra seçmek': planBefore, 'Tek başıma koşarım': runAlone },
  'message-content': { 'Çok uzun, her şeyi anlatan': longMessage, 'Görüntülü ara': videoCall },
  'bag-access': { 'Çantayı sadece deprem olduktan sonra hazırlamak': postponeBag, 'Doğru': postponeBag,
    'Belgeler çantada gereksiz yer kaplar': leaveDocuments, 'Yanlış': bagLocation },
  'access-needs': { 'Sadece yetişkinlerin ihtiyaçları': childNeeds, 'Herkesin aynı malzemeye ihtiyaç duyacağı': sameNeeds, 'Doğru': sameNeeds },
  'verify-info': newsRoutes,
  'improve-plan': { 'Planı hiç değiştirmeden bırakmak': updatePlan, 'Yanlış': updatePlan, 'Çanta kontrolünü takvime bağlamamak': checkBag, 'Bir kez okuyup bırakmak': practiseAgain },
};

// A few meeting-point and family-drill questions also appear in broader safety units.
const waitingWithFamily = { ...routes.meeting, 'Eşya almak için içeri girerim': fetchItem,
  'Hemen içeri girerim': goBack, 'Binaya geri girerim': goBack };
const familyDrill = { 'Hayatta sadece bir kez': practiseAgain, 'Yanlış': practiseAgain };
const questionRoutes = new Map([
  ...safetyQuestionRoutes,
  ...['child-23/q2', 'child-51/q2'].map(id => [id, { ...newsRoutes, 'Doğru': 'forward-rumour' }]),
  ['child-52/q2', { ...newsRoutes, 'Yanlış': 'ignore-bulletin' }],
  ...['child-13/q2', 'child-35/q3', 'safe-choice/toplanma-yeri-sec'].map(id => [id, routes.meeting]),
  ...['child-13/q3', 'child-44/q1', 'child-46/q3', 'safe-choice/oyuncak-iceride'].map(id => [id, waitingWithFamily]),
  ...['child-20/q1', 'child-60/q2', 'child-62/q2'].map(id => [id, familyDrill]),
]);

export function applyChoicePractice(catalog, skills, questions) {
  const byName = new Map(Object.entries(skills).map(([key, [name]]) => [name, key]));
  const bank = new Map();
  const siblings = [];
  const safety = new Map(safetyCases.map(c => [c.id, { scenes: c.situations, prompt: c.prompt, right: c.right,
    wrong: c.wrong, explanation: c.feedback }]));
  const icons = sharedChoiceIllustrations(questions);
  for (const q of questions) {
    const skill = byName.get(q.skill);
    const mapping = questionRoutes.get(q.id) || routes[skill];
    for (const field of ['choices', 'dailyChoices']) {
      if (!q[field]) continue;
      const seen = new Set();
      q[field] = q[field].map(choice => {
        const { practiceId: previous, ...clean } = choice;
        if (choice.correct || (!mapping && !equipment[skill])) return clean;
        const key = equipment[skill] && objectKeys[choice.label] ? equipmentCase(skill, choice.label) :
          assemblyRoute(q.id, field, choice.label) || mapping?.[choice.label];
        if (!key || seen.has(key)) throw Error('Missing or ambiguous choice route: ' + q.id + ' / ' + choice.label);
        seen.add(key);
        const id = 'daily-choice/' + skill + '/' + key;
        if (!bank.has(id)) {
          const { scenes, prompt, right, wrong, explanation } = newAssemblyPractice(id) || safety.get(skill + '/' + key) || cases.get(key);
          const picture = label => newsPicture(skill, label) || firstAidPicture(skill, label) || icons.get(label) || '';
          bank.set(id, { id, kind: 'question', skill: q.skill, dailySituations: scenes, prompt,
            choices: [{ label: right, correct: true, icon: picture(right) },
              { label: wrong, correct: false, icon: picture(wrong), practiceId: id }],
            text: explanation, tip: explanation, success: explanation });
        }
        const feedback = skill === 'verify-info' ? newsFeedbackFor(key) : safetyChoiceFeedback[skill]?.[choice.label];
        return { ...clean, ...(feedback ? { feedback } : {}), practiceId: id };
      });
      const ids = q[field].filter(c => c.practiceId).map(c => c.practiceId);
      if (ids.length > 1) siblings.push(ids);
    }
  }
  // Two different mistakes on the same question must lead to distinguishable settings as well as decisions.
  const shared = new Map([...bank.keys()].map(id => [id, new Set()]));
  for (const ids of siblings)
    for (const id of ids)
      for (const other of ids.filter(key => key !== id))
        for (const scene of bank.get(id).dailySituations)
          if (bank.get(other).dailySituations.includes(scene)) shared.get(id).add(scene);
  for (const [id, q] of bank) {
    q.dailySituations = q.dailySituations.filter(s => !shared.get(id).has(s));
  }
  for (const [id, q] of bank) {
    const sources = questions.filter(source => source.skill === q.skill);
    const isNew = scene => !sources.some(source => source.situation === scene || source.prompt.startsWith(scene + ' '));
    const related = new Set(siblings.filter(ids => ids.includes(id)).flat().filter(other => other !== id));
    let fresh = q.dailySituations.filter(isNew).length;
    for (const scene of extraSettings.get(id.split('/').at(-1)) || []) {
      if (fresh >= 6) break;
      if (!isNew(scene) || q.dailySituations.includes(scene) || [...related].some(other => bank.get(other).dailySituations.includes(scene))) continue;
      q.dailySituations.push(scene);
      fresh++;
    }
    // Three scenes may have been used yesterday and two already picked for today.
    if (fresh < 6) throw Error('Too few fresh choice scenarios for ' + id);
  }
  catalog.choicePractice = [...bank.values()];
  const lessonTransfers = {
    'child-1/q1': ['choose-before'], 'child-27/q2': ['one-parent'],
    'child-12/q2': ['video-call'], 'child-49/q1': ['long-message'], 'child-50/q1': ['send-to-family'],
    'child-21/q1': ['document-copies'], 'child-22/q2': ['pack-in-advance', 'find-the-bag'],
    'child-60/q2': ['practise-again'],
  };
  for (const q of questions) {
    if (lessonTransfers[q.id]) q.retryFor = lessonTransfers[q.id].map(key => 'daily-choice/' + byName.get(q.skill) + '/' + key);
    for (const id of q.retryFor || []) {
      if (bank.get(id)?.skill !== q.skill) throw Error('Invalid transfer for ' + q.id + ': ' + id);
    }
    if (q.retryFor && siblings.some(ids => ids.filter(id => q.retryFor.includes(id)).length > 1))
      throw Error('The same transfer answers two mistakes on one question: ' + q.id);
  }
}
