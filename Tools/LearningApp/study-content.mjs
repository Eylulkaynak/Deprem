import { addPracticeCourses, removeAuthoredPractice } from './practice-courses.mjs';
import { addQuizPractice, removeQuizPractice } from './quiz-practice.mjs';
import { applyChildLessons } from './child-lessons.mjs';
import { applyStudyScenes } from './study-scenes.mjs';
import { applyEducationCopy, restoreEducationImportSource } from './education-copy.mjs';
import { applyChoicePractice } from './choice-practice.mjs';
import { applyHazardIllustrations, trappedReviewOpenings } from './hazard-choice-practice.mjs';
import { firstAidSceneOpenings } from './first-aid-choice-practice.mjs';
import { bulletin, clarifyNewsSources, newsQuizIds, newsReviewSettings } from './news-choice-practice.mjs';
import { applyAssemblyReviews, assemblyQuizIds, assemblyReviewSettings } from './assembly-choice-practice.mjs';
import { safetyQuizIds } from './safety-choice-practice.mjs';
import { readFileSync } from 'node:fs';
import { readFile, writeFile, rename, rm } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';

const dailyLessonPractice = JSON.parse(readFileSync(new URL('./daily-lesson-practice.json', import.meta.url), 'utf8'));

// Each picture sets up a familiar situation before the child makes a decision.
const reviewSceneTopics = {
  'scene-family': ['family-plan', 'meeting', 'improve-plan', 'rehearse', 'access-needs', 'calm'],
  'scene-communication': ['contact', 'message-content', 'call-help', 'verify-info', 'emergency-call'],
  'scene-first-aid': ['bleeding'],
  'scene-bag': ['bag-access', 'bag-light', 'bag-radio', 'water', 'signal'],
  'scene-outdoors': ['aftershock', 'avoid-moving', 'damaged-building', 'dust', 'falling-debris', 'open-space', 'outdoor-cover', 'rubble', 'safe-help', 'wire'],
  'scene-school': ['school-cover', 'school-exit', 'orderly-exit'],
  'scene-travel': ['vehicle-stop', 'vehicle-wait'],
};

// When a recording opens in a specific place, keep a topic illustration only if it depicts that place.
// The first scene in each list is the default for that setting.
const reviewSettings = [
  { openings: trappedReviewOpenings, scenes: ['scene-rescue'] },
  { openings: firstAidSceneOpenings, scenes: ['scene-first-aid'] },
  ...assemblyReviewSettings,
  ...newsReviewSettings,
  { openings: ['Sınıfta '], scenes: ['scene-school'] },
  { openings: ['Araçta ', 'Araçtayken '], scenes: ['scene-travel'] },
  { openings: ['Evde '], scenes: ['scene-home', 'scene-family', 'scene-bag'] },
  { openings: ['Sokakta '], scenes: ['scene-communication', 'scene-travel', 'scene-outdoors'] },
  { openings: ['Açık bir alanda ', 'Açık alana '], scenes: ['scene-outdoors', 'scene-bag'] },
];

// Each line is both the child's on-screen reminder and an offline Nisa recording.
const dailySummaryLines = {
  'access-needs': 'İlaç, cihaz, bakım ve beslenme ihtiyaçları kişiye göre değişir.',
  aftershock: 'Depremden sonra yeniden sarsıntı olabilir.',
  anchor: 'Dolap ve rafların sabitlenmesini bir büyüğünden iste.',
  'avoid-moving': 'Ağır yaralı birini kaldırmaya ya da sarsmaya çalışma.',
  'bag-access': 'Acil çantanı görünür bir yerde tut.',
  'bag-light': 'El feneri karanlıkta yolumuzu aydınlatır.',
  'bag-radio': bulletin,
  balcony: 'Balkon ve pencerelerden uzak dur.',
  bleeding: 'Kanayan yere temiz bir bezle bastırmak kanamayı yavaşlatır.',
  'call-help': 'Bir yetişkine haber ver ve yardım iste.',
  calm: 'Korunurken yavaşça nefes almaya çalış.',
  contact: 'Telefon meşgulse kısa mesaj gönder.',
  'damaged-building': 'Hasarlı binaya girmek çok riskli, uzak dur.',
  drop: 'Sarsıntı başladığında dizlerinin üzerine çök.',
  'emergency-call': 'Yanında ağır yaralı biri var ve kımıldayamıyor. Nerede olduğunu ve durumunu kısaca anlat.',
  dust: 'Ağzını ve burnunu bir bezle kapatmak seni korur.',
  'falling-debris': 'Bina, balkon ve elektrik direklerinden uzak dur.',
  'family-plan': 'Buluşma yerinizi ve aile planınızı konuşun.',
  'gas-alert': 'Gaz kokusu fark edersen bir büyüğüne haber ver.',
  'gas-spark': 'Gaz kokusu varsa çakmak yakma, düğmeye basma.',
  glass: 'Pencereden ve camdan uzak dur.',
  'heavy-shelf': 'Ağır eşyalar alt raflara konur.',
  hold: 'Masanın ayağına tutun.',
  'improve-plan': 'Tatbikat sonrası aksayan noktaları not alıp güncelle.',
  'indoor-cover': 'Çök, kapan, tutun',
  lift: 'Asansördeyken kapıyı zorlamaya çalışma.',
  meeting: 'Aile buluşma noktasını önceden seç.',
  'message-content': 'Nerede olduğunu ve durumunu kısaca anlat.',
  'open-space': 'Binalardan uzak açık alan',
  'orderly-exit': 'İtişmeden, koşmadan ilerleyin.',
  'outdoor-cover': 'Açık bir alanda yere çök.',
  overhead: 'Başının üstünde ağır bir şey olmayan yeri seç.',
  'protect-head': 'Başını ve enseni koru.',
  rehearse: 'Öğrendiklerimizi küçük provalarla hatırlayabiliriz.',
  rubble: 'Ayakkabı seni cam ve molozdan korur.',
  'safe-help': 'Ağır ve tehlikeli işleri büyükler ve kurtarma ekipleri yapar.',
  'school-cover': 'Sıranın altında kalırım',
  'school-exit': 'Öğretmenin sana güvenli çıkış yolunu sırayla gösterir.',
  shelter: 'Sağlam bir masanın altı seni düşen eşyalardan korur.',
  signal: 'Düdük çalmak bağırmaktan daha az yorar ve daha uzağa duyulur.',
  stairs: 'Sarsıntı bittiğinde güvenli çıkış yolunu izleyin.',
  'stay-covered': 'Sarsıntı bitene kadar korunmaya devam et.',
  'vehicle-stop': 'Araçtayken sürücünün güvenli bir yerde durmasını bekle.',
  'vehicle-wait': 'Sarsıntı bitene kadar araç içinde kal ve emniyet kemerini çözme.',
  'verify-info': 'Resmî kurumların açıklamalarını birlikte takip edin. Doğru olup olmadığını bilmediğin bir haberi paylaşma.',
  water: 'Çantada mutlaka su olmalı.',
  wire: 'Kopmuş kabloya dokunma ve su dökme.',
};

// Each skill describes the decision being practised. Questions with the same skill
// can be used as a second, differently worded check in the same age group.
// Preparedness guidance: https://www.afad.gov.tr/deprem-oncesi-ani-ve-sonrasi-alabileceginiz-onlemleri-biliyor-musunuz
// Trapped lifts: https://www.fdma.go.jp/relocation/bousai_manual/e/occ/occurrence180.html
const childUnits = [
  ['Çantada ışık, su ve yardım sinyali', 'bag-light water signal'],
  ['Ayrı yerlerdeyken buluşmak', 'meeting contact family-plan'],
  ['Odanı düşebilecek eşyalara karşı hazırla', 'anchor overhead heavy-shelf'],
  ['Başını koru, tutunduğun yerle birlikte hareket et', 'drop protect-head hold'],
  ['Cam ve raflardan uzak bir yer seç', 'shelter glass overhead'],
  ['Sarsıntı bitene kadar korun', 'indoor-cover stay-covered balcony'],
  ['Sokakta üzerine düşebilecek şeyleri fark et', 'open-space falling-debris outdoor-cover'],
  ['Sıranda korun, sınıfınla çık', 'school-cover orderly-exit school-exit'],
  ['Yolcu olarak güvenli yerde bekle', 'lift vehicle-stop vehicle-wait'],
  ['Artçıda yeniden korun', 'aftershock damaged-building damaged-building'],
  ['Sarsıntıdan sonra güvenli çıkış yolunu izle', 'falling-debris stairs meeting'],
  ['Gaz kokusunu fark edince yardım iste', 'gas-alert gas-spark gas-alert'],
  ['Nerede olduğunu kısa mesajla bildir', 'contact message-content contact'],
  ['Buluşma yerini önceden tanı', 'meeting open-space damaged-building'],
  ['Bir haberi paylaşmadan kaynağını bul', 'verify-info verify-info verify-info'],
  ['Gücünü koruyarak yerini belli et', 'signal dust signal'],
  ['Yaralıyı görünce güvenli yerden yardım çağır', 'call-help call-help avoid-moving'],
  ['Yardıma ihtiyacı olan birini büyüğüne bildir', 'call-help call-help safe-help'],
  ['Korktuğunda da korunmaya devam et', 'calm indoor-cover calm'],
  ['Kablo, cam ve hasarlı binadan uzak geç', 'wire damaged-building rubble'],
  ['Provada zor gelen adımı yeniden dene', 'rehearse indoor-cover improve-plan'],
];

// The article's longer recorded version remains available from the listen control.
const articles = {
  0: 'Yataktan kapıya giden yolu gözden geçir. Sarsıntıda dolap devrilirse çıkış kapanır mı? Ağır eşyaları alt raflara al. Büyük eşyaları uygun bağlantılarla sabitlet.\n\nBugün sabitlenmesi gereken bir eşyayı ve bu işi kimin yapacağını belirle.',
  2: 'Herkes farklı bir yerdeyken işleyecek bir plan kurun. Buluşma alanını, bölge dışındaki irtibat kişisini ve çocukları kimin karşılayacağını birlikte belirleyin.\n\nTelefonlar meşgulken göndereceğiniz kısa bir yer ve durum mesajını birlikte yazın.',
  4: 'Çantayı evdekilerin ulaşabileceği bir yerde tutun. İlk 72 saat için su, dayanıklı gıda, fener, radyo ve pil hazırlayın. Kişisel ilaçları, temel ilk yardım malzemelerini ve belge kopyalarını da hesaba katın.\n\nÇantayı açıp bir eksik malzemeyi ve yaklaşan bir son kullanma tarihini bulun.',
  6: 'Bulunduğun odada camlardan ve devrilecek eşyalardan uzak, yakın bir korunma yeri seç. Sarsıntıda çök, baş ve boynunu koru, tutun. Sarsıntı dinene kadar korunmayı sürdür.\n\nBugün oturduğun yerden hangi sağlam masaya ulaşabileceğini kontrol et.',
  7: 'Yürürken cam, cephe, duvar ve elektrik hatlarından uzak bir açıklık ara. Araç kullanırken trafiği gözeterek köprü, üst geçit ve tellerden uzakta dur. Güvenli yerde durduysan kemerin takılı olarak araçta bekle.\n\nSık kullandığın yoldaki bir üst geçidi ve ondan uzak bir durma yerini düşün.',
  9: 'Kalabalık bir yerde sarsıntı başlarsa çıkışa yönelen kalabalığa katılma. Cam ve raflardan uzak bir noktada korun. Sarsıntı dinince görevlilerin yönlendirmesiyle itişmeden ilerle.\n\nBir sonraki ziyaretinde marketin veya sinemanın çıkış işaretlerini bul.',
  11: 'Sarsıntı bitince yaralanma ve çevredeki tehlikeleri kontrol et. Çıkış güvenliyse merdivenleri kullanıp toplanma alanına git. Hasar şüphesinde yetkililer izin verene kadar dışarıda kal.\n\nBugün ilk çıkış kapanırsa hangi güvenli yolu izleyebileceğini öğren.',
  13: 'Gaz kokusu varsa düğmelere, fişlere ve ateş kaynaklarına dokunma. Ortamdan uzaklaş, bildirimini güvenli bir yerden yap. Hasarlı tesisatın kontrolünü yetkililere bırak.\n\nEvdekilerle dışarı çıktığınızda nereden yardım isteyeceğinizi konuşun.',
  15: 'Ailene yerini ve durumunu kısa bir mesajla bildir. Sana ulaşan yardım çağrılarında ilk kaynağı, konumu ve zamanı kontrol et. Doğrulanmamış iletileri paylaşma.\n\nBölgenin resmî afet duyurularına nereden ulaşacağını telefonuna kaydet.',
  17: 'Evde kimlerin suya, özel gıdaya veya düzenli ilaca ihtiyacı olduğunu listele. Güvenli içme suyu ve dayanıklı gıda ayır. İlaçları kendi saklama koşullarına göre planla.\n\nBugün bir kişinin günlük ihtiyacından başlayıp ilk 72 saatlik listeyi çıkar.',
  18: 'Yaralıya yaklaşmadan önce çevrenin güvenliğini kontrol et. 112’ye konumu ve gördüklerini bildir. Ciddi dış kanamada korunarak temiz bezle doğrudan bası uygula. Acil tehlike yoksa ağır yaralıyı hareket ettirme.\n\nBir yakınınla deneme yap. Biriniz adresi tarif etsin, diğeri eksik bilgiyi sorsun.',
  20: 'Desteğe ihtiyaç duyan kişiyle planı birlikte yap. Hareket, iletişim, ilaç ve tıbbi cihaz ihtiyaçlarını kendisine sor. Ulaşım ve cihazlar için bir yedek seçenek belirleyin.\n\nPlanı uygulayacak ikinci kişinin de ne yapacağını bildiğini kontrol edin.',
  22: 'Apartman veya iş yerinde çıkış yollarını, buluşma alanını ve sorumluları önceden belirleyin. Sayımın nasıl yapılacağını ve bilgi aktarımını kimin üstleneceğini konuşun.\n\nSorumlulardan biri orada değilse yerine kimin geçeceğini planınıza yazın.',
  24: 'Tatbikatta korunma, çıkış ve buluşma adımlarını sırayla deneyin. Sonunda bir aksaklık seçin. Kimin neyi düzelteceğini ve sonraki provayı kararlaştırın.\n\nÖrneğin koridorda yolunuzu kapatan bir eşya gördüyseniz bugün yerini değiştirin.',
  26: 'Planı baştan sona kendi sözlerinle anlat. Sarsıntıda nerede korunacaksın? Sonrasında nerede buluşup nasıl haberleşeceksin?\n\nBir yanıt belirsizse bugün netleştir. Çantayı ve planı bir sonraki kontrol edeceğin tarihi belirle.',
};

const adultChecks = {
  1: ['anchor', 'Yüksekten düşen ağır bir şey canımızı yakar.'],
  3: ['contact', 'Deprem oldu, anneni merak ediyorsun.'],
  5: ['bag-access', 'Haydi, çantamızı birlikte hazırlayalım.'],
  8: ['falling-debris', 'Yer sallanmaya başladı.'],
  10: ['indoor-cover', 'Sınıfta ders sırasında deprem başladı.'],
  12: ['damaged-building', 'Buluşma noktasında beklerken arkadaşın "içeri girip oyuncağını alalım" dedi.'],
  14: ['gas-spark', 'Sallanma durdu.'],
  16: ['verify-info', 'Bir arkadaşın "yeni büyük deprem olacak" diye korkutucu bir şey söyledi.'],
  19: ['bleeding', 'Deprem bitti ve etrafta yardıma ihtiyacı olan insanlar var.'],
  21: ['access-needs', 'Bebek, yaşlı, engelli ve evcil hayvan ihtiyaçları da plana dahil edilmelidir.'],
  23: ['team-plan', 'Ailenle küçük bir plan yapmaya ne dersin?'],
  25: ['improve-plan', 'Öğrendiklerimizi küçük provalarla hatırlayabiliriz.'],
  27: ['rehearse', 'Bilgi zamanla unutulur; düzenli tekrar ve prova gerekir.'],
};

// These prompts, answer labels and explanations all have recordings in the offline library.
// The online game's grading depends on the order of its choices.
const quizCards = [
  ['indoor-cover', 'Yer sallanmaya başladı. İlk ne yaparsın?', 'Sarsıntı başladığında en güvenli davranış hangisidir?', 'Başını ve boynunu kollarınla koruyup sarsıntının geçmesini beklersin.'],
  ['meeting', 'Deprem bitti, dışarı çıktın. Aileni nasıl bulursun?', null, 'Toplanma alanı sarsıntı sonrası güvenli buluşma için kullanılır.', 'Buluşma noktasına giderim'],
  ['signal', null, null, 'Düdük çalmak bağırmaktan daha az yorar ve daha uzağa duyulur.'],
  ['aftershock', 'Yer yine sallanmaya başladı. Ne yaparsın?', null, 'Artçı geldiğinde tıpkı ilk depremdeki gibi davran: çök, kapan, tutun.', 'Çök, kapan, tutun'],
  ['gas-alert', 'Evde gaz kokusu var. Karanlıkta ne yaparsın?', null, 'Gaz kokusu varsa elektrik düğmesi, çakmak ve açık alev kullanma.'],
  ['contact', 'Deprem oldu, anneni merak ediyorsun. Ne yaparsın?', 'Telefon hatları yoğunken aileye ulaşmak için en uygun ilk yöntem hangisidir?', 'Aramak hattı meşgul eder. Küçük bir mesaj daha kolay ulaşır.'],
  ['meeting', null, null, 'Önceden seçtiğimiz güvenli buluşma noktasında buluşuruz.'],
  ['signal', null, null, 'Boruya veya duvara vurmak ya da düdük çalmak, az enerjiyle çok ses çıkarır.', 'Boruya veya duvara vur'],
  ['school-cover', 'Sınıfta ders sırasında deprem başladı. Ne yaparsın?', null, 'Başını ve boynunu kollarınla koruyup sarsıntının geçmesini beklersin.'],
  ['open-space', null, null, 'Bina, balkon ve elektrik direklerinden uzak dur.'],
  ['wire', 'Yerde kopmuş bir elektrik teli gördün. Ne yaparsın?', null, 'Kopmuş tel hâlâ elektrik taşıyor olabilir. Asla dokunma, uzak dur.'],
  ['lift', 'Asansördeyken deprem oldu. Ne yaparsın?', null, 'Asansörde kalma; tüm düğmelere basıp en yakın katta in.'],
  ['bag-radio', 'Acil çantana hangisini koyarsın?', null, 'Resmi kurum duyurularını takip et, doğrulanmamış bilgiyi yayma.'],
];

const quizScenes = [
  'Yer sallanmaya başladı.', 'Deprem bitti, dışarı çıktın.', 'Enkaz altında kaldın.',
  'Yer yine sallanmaya başladı.', 'Evde gaz kokusu var.', 'Deprem oldu, anneni merak ediyorsun.',
  'Buluşma noktasında beklerken arkadaşın "içeri girip oyuncağını alalım" dedi.', 'Ortalık çok tozlu.',
  'Sınıfta ders sırasında deprem başladı.', 'Sokakta yürürken deprem oldu.',
  'Yerde kopmuş bir elektrik teli gördün.', 'Asansördeyken deprem oldu.', 'Resmî kurumların açıklamalarını birlikte takip edin.',
];

const choiceFeedback = {
  'Pencereye koş': 'Cam kırılabilir ve seni kesebilir. Pencereden ve camdan uzak dur.',
  'Pencere önünde dur': 'Cam tehlikelidir. Pencere kenarı güvenli değildir.',
  'Asansöre bin': 'Asansör elektrik kesilince içinde mahsur bırakabilir.',
  'Bina dibinde bekle': 'Bina ve direklerin dibi tehlikelidir; üstüne parça düşebilir.',
  'Balkona çık': 'Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.',
  'Camdan sark': 'Cam kırılabilir ve seni kesebilir. Pencereden ve camdan uzak dur.',
  'Sürekli bağır': 'Sürekli bağırmak enerjini bitirir ve toz yutturur. Vurmayı veya düdüğü dene.',
  'Dolaba yaslan': 'Pencere, dolap ve ağır eşyalardan uzaklaş.',
  'Çakmak yak': 'Alev veya kıvılcım gazı tutuşturabilir; asla yakma.',
  'Düğmeye bas': 'Elektrik düğmesi küçük bir kıvılcım çıkarır; bu kıvılcım gazı patlatabilir.',
  'Görüntülü ara': 'Hatları gereksiz meşgul etmek acil iletişimi zorlaştırır.',
  'Sürekli ara': 'Sürekli arama hatları meşgul eder ve iletişimi zorlaştırabilir.',
  'Binaya geri dön': 'Hasarlı binaya dönüş yetkili değerlendirmesi olmadan yapılmamalıdır.',
  'Toz kaldır': 'Tozu havalandırmak nefes almanı zorlaştırır. Ağzını kapatmayı düşün.',
  'Merdivene koş': 'Merdivenler sarsıntı sırasında risklidir; koşmak yaralanma riskini artırır.',
  'Vitrin kenarı': 'Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.',
  'Balkon altı': 'Bina ve direklerin dibi tehlikelidir; üstüne parça düşebilir.',
  'Dokun': 'Kopmuş tel hâlâ elektrik taşıyor olabilir. Asla dokunma, uzak dur.',
  'Su dök': 'Kopmuş kabloya dokunma ve su dökme.',
};

// A second context is available even when this age group has only one recorded question for a skill.
const skills = {
  'access-needs': ['Kişisel destek', 'İlaç, cihaz, bakım ve beslenme ihtiyaçları kişiye göre değişir.'],
  aftershock: ['Artçı sarsıntı', 'Depremden sonra yeniden sarsıntı olabilir.'],
  anchor: ['Eşyaları sabitleme', 'Şimdi evimizdeki eşyalara bakalım.'],
  'avoid-moving': ['Yaralıyı koruma', 'Yanında ağır yaralı biri var ve kımıldayamıyor.'],
  'bag-access': ['Çantanın yeri', 'Haydi, acil durum çantamızı tanıyalım.'],
  'bag-light': ['Çantada aydınlatma', 'Haydi, çantamızı birlikte hazırlayalım.'],
  'bag-radio': ['Radyodan haber alma', 'Duyduğumuz her haber doğru olmayabilir.'],
  balcony: ['Balkondan uzak durma', 'Yer sallanmaya başladı.'],
  bleeding: ['Kanamada ilk yardım', 'Birinin kolu kanıyor.'],
  'call-help': ['Yardım çağırma', 'Deprem bitti ve etrafta yardıma ihtiyacı olan insanlar var.'],
  calm: ['Korkuyla baş etme', 'Korkmak normaldir.'],
  contact: ['Kısa mesajla haberleşme', 'Depremden sonra telefon hatları yoğun olabilir.'],
  'damaged-building': ['Hasarlı binadan uzak durma', 'Çatlamış, hasarlı bir bina gördün.'],
  drop: ['Çökme', 'Sınıfta ders sırasında deprem başladı.'],
  'emergency-call': ["112'yi arama", 'Yanında ağır yaralı biri var ve kımıldayamıyor.'],
  dust: ['Tozdan korunma', 'Enkaz altında kaldın.'],
  'falling-debris': ['Düşen parçalardan korunma', 'Sokakta yürürken deprem oldu.'],
  'family-plan': ['Ailece plan yapma', 'Deprem olduğunda farklı yerlerde olabilirsiniz.'],
  'gas-alert': ['Gaz kokusunu bildirme', 'Sarsıntı geçti.'],
  'gas-spark': ['Gaz ve kıvılcım', 'Evde gaz kokusu var.'],
  glass: ['Camdan uzak durma', 'Şimdi evimizdeki eşyalara bakalım.'],
  'heavy-shelf': ['Ağır eşyaların yeri', 'Ağır raflar ve sarkan eşyalar sarsıntıda üstüne düşebilir.'],
  hold: ['Tutunma', 'Yer yine sallanmaya başladı.'],
  'improve-plan': ['Provadan sonra planı düzeltme', 'Aksayan noktalar güncellenmezse aynı sorun tekrar eder.'],
  'indoor-cover': ['Çök, kapan, tutun', 'Yer sallanmaya başladı.'],
  lift: ['Asansörde korunma', 'Yer yine sallanmaya başladı.'],
  meeting: ['Buluşma yeri', 'Deprem olduğunda farklı yerlerde olabilirsiniz.'],
  'message-content': ['Yerini ve durumunu bildirme', 'Mesajın ulaşması zaman alabilir.'],
  'open-space': ['Açık alan seçimi', 'Sokakta yürürken deprem oldu.'],
  'orderly-exit': ['İtişmeden çıkma', 'Sarsıntı geçti.'],
  'outdoor-cover': ['Açık alanda korunma', 'Açık alana çöktün.'],
  overhead: ['Yukarıdaki eşyalar', 'Yüksekten düşen ağır bir şey canımızı yakar.'],
  'protect-head': ['Baş ve enseyi koruma', 'Yer sallanmaya başladı.'],
  rehearse: ['Düzenli prova', 'Öğrendiklerimizi küçük provalarla hatırlayabiliriz.'],
  rubble: ['Cam ve moloz', 'Deprem bitti, dışarı çıktın.'],
  'safe-help': ['Güvenli yardım', 'Yaşlı komşun kapısını açamıyor.'],
  'school-cover': ['Sınıfta korunma', 'Yer sallanmaya başladı.'],
  'school-exit': ['Sınıfla çıkış', 'Sarsıntı geçti.'],
  shelter: ['Korunma yeri', 'Sınıfta ders sırasında deprem başladı.'],
  signal: ['Yerini sesle duyurma', 'Enkaz altında kaldın.'],
  stairs: ['Merdivenle tahliye', 'Sallanma durdu.'],
  'stay-covered': ['Sarsıntının geçmesini bekleme', 'Yer yine sallanmaya başladı.'],
  'team-plan': ['Görev paylaşımı', 'Kalabalık yapılarda güvenlik, herkesin aynı planı bilmesine bağlıdır.'],
  'vehicle-stop': ['Araç için güvenli durak', 'Araçtayken deprem oldu.'],
  'vehicle-wait': ['Araçta bekleme', 'Araçta güvenli yerde durdun.'],
  'verify-info': ['Haberi doğrulama', 'Duyduğumuz her haber doğru olmayabilir.'],
  water: ['İçme suyu', 'Haydi, çantamızı birlikte hazırlayalım.'],
  wire: ['Kopuk kablo', 'Deprem bitti, dışarı çıktın.'],
};

function setPrompt(question, prompt) {
  if (!prompt || question.prompt === prompt) return;
  if (!question.previousPrompt) question.previousPrompt = question.prompt;
  else if (question.previousPrompt !== question.prompt)
    question.promptAliases = [...new Set([...(question.promptAliases || []), question.prompt])];
  question.prompt = prompt;
}

function prepareSignalQuestion(question) {
  question.situation = "Enkaz altında kaldın.";
  const shout = question.choices.find(c => c.label === 'Asansörü dene' || c.label === 'Sürekli bağır');
  shout.label = 'Sürekli bağır'; shout.icon = 'quiz-waste-energy';
}

export function applyStudyContent(catalog) {
  removeQuizPractice(catalog);
  removeAuthoredPractice(catalog);
  for (const course of catalog.courses) {
    const index = Number(course.id.split('-')[1]);
    const questions = course.exercises.filter(e => e.kind === 'question');
    if (!course.adult) {
      const [objective, skillKeys] = childUnits[index];
      course.subtitle = objective;
      const tags = skillKeys.split(' ');
      if (tags.length !== questions.length) throw Error('Unexpected questions in ' + course.id);
      questions.forEach((q, i) => { q.id = course.id + '/q' + (i + 1); q.skill = tags[i]; });
    } else if (questions.length) {
      const q = questions[0];
      [q.skill, q.situation] = adultChecks[index];
      q.id = course.id + '/q1';
      const correct = q.choices.find(c => c.correct);
      const others = q.choices.filter(c => !c.correct);
      others.splice(Object.keys(adultChecks).indexOf(String(index)) % q.choices.length, 0, correct);
      q.choices = others;
    } else course.exercises[0].displayText = articles[index];
  }
  const child = (unit, question) => catalog.courses.find(c => c.id === 'child-' + unit).exercises[question];
  // Revisit shelf placement and switches as separate decisions from anchoring and alerting an adult.
  function trueFalse(q, prompt, explanation, hint) {
    setPrompt(q, prompt);
    q.choices = ['Doğru', 'Yanlış'].map(label => ({ label, correct: label === 'Yanlış', icon: '', feedback: '' }));
    q.text = q.success = q.tip = explanation; q.hint = hint;
  }
  trueFalse(child(2, 3), 'Ağır kitapları en üst rafa koymak deprem için güvenlidir.',
    'Ağır eşyalar alt raflara konur; üstte olursa depremde başımıza düşebilir.', 'Raf sallanırsa ağır kitapların nereye düşeceğini düşün.');
  trueFalse(child(11, 2), 'Gaz kokusu varken elektrik düğmesine basmak güvenlidir.',
    'Elektrik düğmesi küçük bir kıvılcım çıkarır; bu kıvılcım gazı patlatabilir.', 'Düğmeye dokunmadan dışarı çıkabilir misin?');
  for (const [unit, step, prompt] of [
    [1, 2, 'Telefon hatları yoğunsa ne yaparsın?'],
    [5, 1, 'Sarsıntı başlayınca en güvenlisi ne?'],
    [6, 2, 'Dışarıdaysan nereden uzak durursun?'],
    [9, 2, 'Çatlamış, hasarlı bir bina gördün. Ne yapmalısın?'],
  ]) {
    const q = child(unit, step);
    setPrompt(q, prompt);
    q.text = q.success = q.tip = q.choices.find(c => c.correct).feedback;
  }
  // These lessons borrow quiz choices. Keep the lesson wording independent of a later quiz import.
  child(10, 3).choices.find(c => c.correct).icon = 'quiz-meet-family';
  child(12, 3).prompt = 'Telefon hatları yoğunsa ne yaparsın?';
  child(15, 3).choices.find(c => c.correct).label = 'Boruya veya duvara vur';
  child(0, 2).situation = "Deprem bitti, dışarı çıktın.";
  prepareSignalQuestion(child(0, 3));
  child(5, 2).situation = "Yer sallanmaya başladı.";
  child(8, 3).situation = "Araçtayken deprem oldu.";
  child(14, 1).situation = "Bir arkadaşın \"yeni büyük deprem olacak\" diye korkutucu bir şey söyledi.";
  const firstAid = child(16, 2);
  firstAid.situation = "Sarsıntı geçti.";
  firstAid.choices.find(c => c.correct).label = 'Bir büyük çağırırım';
  firstAid.hint = 'Yakınında yardım isteyebileceğin kim var?';
  firstAid.text = firstAid.success = firstAid.tip = 'En önemli adım sakin kalıp bir yetişkine haber vermektir. Büyükler doğru yardımı düzenler.';

  for (const level of catalog.levels.filter(l => l.type === 'quiz')) {
    if (level.questions.length !== quizCards.length) throw Error('Unexpected quiz bank in ' + level.id);
    level.questions.forEach((q, i) => {
      const [skill, childPrompt, adultPrompt, explanation, answer] = quizCards[i];
      q.id = level.id + '/q' + (i + 1); q.skill = skill;
      const scene = quizScenes[i];
      const original = level.adult ? adultPrompt : childPrompt;
      if (original?.startsWith(scene + ' ')) {
        q.promptAliases = [...new Set([...(q.promptAliases || []), original])];
        setPrompt(q, original.slice(scene.length + 1));
      } else setPrompt(q, original);
      q.situation = scene;
      const correct = q.choices.find(c => c.correct);
      if (answer) correct.label = answer;
      if (i === 1) correct.icon = 'quiz-meet-family';
      if (i === 3) correct.icon = 'quiz-drop-cover-hold';
      if (i === 4 && !level.adult) correct.label = 'Büyüğüme haber veririm';
      if (i === 9) q.previousPrompt = 'Dışarıdaysan nereden uzak durursun?';
      if (i === 2) prepareSignalQuestion(q);
      if (i === 12) q.situation = "Resmî kurumların açıklamalarını birlikte takip edin.";
      q.text = q.tip = q.success = explanation;
    });
  }
  for (const q of [...catalog.courses.flatMap(c => c.exercises), ...catalog.levels.flatMap(l => l.questions || [])]) {
    if (q.kind === 'question') {
      if (!skills[q.skill]) throw Error('Missing skill for ' + q.id);
      [q.skill, q.reviewSituation] = skills[q.skill];
    }
    for (const choice of q.choices)
      if (!choice.correct && !choice.feedback && choiceFeedback[choice.label]) choice.feedback = choiceFeedback[choice.label];
  }
  addPracticeCourses(catalog, skills, choiceFeedback);
  addQuizPractice(catalog, skills, choiceFeedback);
  const lessonQuestions = new Map(catalog.courses.filter(c => !c.adult)
    .flatMap(c => c.exercises.filter(q => q.kind === 'question').map(q => [q.id, q])));
  const childQuiz = catalog.levels.find(l => !l.adult && l.id === 'safe-choice').questions;
  const childSkills = new Set([...lessonQuestions.values(), ...childQuiz].map(q => q.skill));
  catalog.dailySummaryLines = Object.entries(dailySummaryLines).map(([key, text]) => {
    const reviewScene = Object.keys(reviewSceneTopics).find(scene => reviewSceneTopics[scene].includes(key)) ?? 'scene-home';
    return { skill: skills[key][0], text, reviewScene };
  });
  catalog.reviewSettings = reviewSettings;
  if (catalog.dailySummaryLines.length !== childSkills.size || catalog.dailySummaryLines.some(line => !childSkills.delete(line.skill)))
    throw Error('Daily summary recordings must cover each child skill exactly once.');
  for (const q of lessonQuestions.values()) { delete q.dailySituations; delete q.dailyPrompt; delete q.dailyChoices; }
  for (const { skill, questions, scenarios, quizScenes, prompts, answers } of dailyLessonPractice) {
    // Only general prompts can use every quiz setting. Inside a lift, for example, the choices differ from leaving a building.
    const settings = quizScenes ? [...new Set(childQuiz.filter(q => q.skill === skills[skill][0] && !safetyQuizIds.has(q.id) && !newsQuizIds.has(q.id) && !assemblyQuizIds.has(q.id))
      .flatMap(q => [q.situation, q.reviewSituation, ...(q.dailySituations || [])]))] : scenarios;
    if (!settings?.length) throw Error('No daily scenarios for ' + skill);
    for (const id of questions) {
      const q = lessonQuestions.get(id);
      if (!q || q.skill !== skills[skill][0] || q.dailySituations) throw Error('Invalid daily lesson question: ' + id);
      q.dailySituations = settings;
      if (prompts?.[id]) q.dailyPrompt = prompts[id];
      if (answers?.[id]) q.dailyChoices = answers[id].map((label, i) => ({ label, correct: i === 0, icon: '', feedback: '' }));
    }
  }
  const childQuestions = [...lessonQuestions.values(), ...childQuiz];
  applyChoicePractice(catalog, skills, childQuestions);
  clarifyNewsSources([...childQuestions, ...catalog.choicePractice], skills);
  applyAssemblyReviews(catalog, skills, childQuestions);
  applyHazardIllustrations(catalog, skills, [...childQuestions, ...catalog.choicePractice]);
  applyStudyScenes(catalog, skills);
  applyEducationCopy(catalog);
}

if (process.argv[1] && pathToFileURL(process.argv[1]).href === import.meta.url) {
  const file = new URL('../../Assets/LearningApp/Resources/LearningApp/catalog.json', import.meta.url);
  const input = await readFile(file, 'utf8');
  const catalog = JSON.parse(input);
  if (process.argv.includes('--copy-only')) {
    applyEducationCopy(catalog);
  } else {
    restoreEducationImportSource(catalog);
    removeQuizPractice(catalog);
    applyChildLessons(catalog);
    applyStudyContent(catalog);
  }
  const output = JSON.stringify(catalog, null, 2);
  if (output !== input) {
    const staged = new URL('catalog.' + process.pid + '.tmp', file);
    try {
      await writeFile(staged, output);
      if (await readFile(file, 'utf8') !== input) throw Error('Catalog changed during import');
      await rename(staged, file);
    } finally {
      await rm(staged, { force: true });
    }
  }
  const quiz = catalog.levels.find(l => !l.adult && l.type === 'quiz');
  console.log(catalog.courses.filter(c => !c.adult).length + ' child lessons and ' + quiz.questions.length + ' quiz questions ready.');
}
