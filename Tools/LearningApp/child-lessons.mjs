import { sharedChoiceIllustrations } from './hazard-choice-practice.mjs';

// Each row is one existing checkpoint: a short introduction, then three decisions.
// Prompts, answers and feedback use the offline Turkish recordings shipped with the app.
// The short, optional clues are displayed only when a child asks for one.
const keep = (hint, ...extra) => ({ hint, extra });
const quiz = (source, hint, explanation) => ({ source, hint, explanation });
const ask = (prompt, answers, hint, explanation) => ({ prompt, answers, hint, explanation });

const lessons = [
  [
    'Çantanı bir büyüğünle aç. Elektrikler kesilse el fenerini bulabilir misin? Suyun ve düdüğün yerini de birlikte seçin.',
    ask('Acil çantana hangisini koyarsın?', ['El feneri','Vazo','Parfüm'],
      'Elektrikler kesilirse önünü nasıl göreceğini düşün.', 'Karanlıkta görmek için el feneri çok işe yarar.'),
    keep('Çok susadığını ve musluktan su akmadığını düşün.'),
    quiz('game-2', 'Uzaktaki biri seni göremese bile nasıl fark edebilir?', 'Düdük çalmak bağırmaktan daha az yorar ve daha uzağa duyulur.'),
  ],
  [
    'Sen okuldayken evdekilere ulaşamadığını düşün. Bir büyüğünle nerede buluşacağınızı ve kime haber vereceğinizi konuş. Planı kendi sözlerinle anlat.',
    keep('Herkesin aynı yere gidebilmesi için orası ne zaman seçilmiş olmalı?', 'Yüksek bir binanın önü'),
    quiz('adult-3', 'Herkes aynı anda ararsa hatlara ne olur?'),
    keep('Evde olup biteni görmeyen kardeşin de planı uygulayabilmeli.'),
  ],
  [
    'Odanı kapıdan yatağına kadar gözlerinle tara. Üst raftaki ağır bir eşyayı bir büyüğüne göster. Aşağı taşımayı ve dolabı sabitlemeyi ona bırak.',
    keep('Sallanan dolabı yerinde tutacak şeyi düşün.', 'Dolaba yaslan'),
    keep('Yatarken başının üstüne ne düşebilir?', 'Pencere kenarına'),
    quiz('adult-1', 'Evin içinde sallanınca yerinden oynayabilecek bir eşya düşün.'),
  ],
  [
    'Bir büyüğünle sağlam bir masanın yanında prova yap. Çök, masanın altında başını ve enseni koru. Bir elinle masanın ayağına tutun.',
    keep('Zemin sallanırken dengen hangi durumda daha iyi olur?', 'Olduğum yerde dikilirim'),
    keep('Yukarıdan bir şey düşerse vücudunun hangi bölgesi açıkta kalır?'),
    keep('Seni örten masa birkaç santim kayarsa nerede kalırsın?'),
  ],
  [
    'Oturduğun yerden etrafına bak. Yakınındaki sağlam masayı bul. Cam veya ağır bir rafın altında kalmayacağın yeri bir büyüğüne göster.',
    keep('Yanındaki eşyalardan hangisi düşen küçük parçaları üstünde tutar?', 'Büyük aynanın altına'),
    keep('Hangisi sarsılınca kırılıp keskin parçalara ayrılabilir?', 'Sağlam masanın altına'),
    keep('Başının üstünde sabitlenmemiş eşyalar varsa sallanınca nereye düşerler?'),
  ],
  [
    'Yer sallanırken kapıya ulaşmak için odayı geçmek tehlikelidir. Yakınında korun. Sarsıntı bitince çıkış için bir büyüğünü dinle.',
    quiz('adult-10', 'Yer hâlâ hareket ederken ayakta koşmak dengeni nasıl etkiler?'),
    keep('Kapıya varmak için sallanan odanın içinden geçmen gerekir.'),
    keep('Balkonun üstünden ya da yanından neler düşebilir?'),
  ],
  [
    'Bir büyüğünle sokağını düşün. Kaldırımın üstünde balkon ya da elektrik teli var mı? Binalardan ve tellerden uzaktaki açıklığı birlikte bulun.',
    keep('Yukarıdan üzerine bir şey düşmeyecek yeri ara.', 'Vitrin kenarı'),
    quiz('adult-8', 'Gökyüzüyle aranda kablo ya da balkon kalan bir yer düşün.'),
    keep('Açıklığa ulaştın. Sallantı bitmeden ayağa kalkarsan ne olur?'),
  ],
  [
    'Sıranda otururken çantan kapının yanında kalmış olabilir. Sarsıntıda eşyaların bekleyebilir. Başını ve enseni koruyup sırana tutun. Sarsıntı bitince öğretmenini dinle.',
    keep('Sana en yakın korunma yeri kapıda mı, oturduğun yerde mi?'),
    keep('Dar bir çıkışa herkes aynı anda ulaşmaya çalışırsa ne olur?'),
    keep('Çıkış yolunu hangi kişi sınıfla birlikte takip ediyor?'),
  ],
  [
    'Araçta kemerin takılı kalsın. Köprü ve tellerden uzakta duracak yeri sürücü seçer. Asansördeysen kat düğmelerine bas. Kapı bir katta açılırsa çık, kapalı kalırsa alarm düğmesiyle yardım iste.',
    keep('Elektrik kesilmeden önce kabinden güvenli biçimde nasıl ayrılabilirsin?'),
    keep('Yukarıda düşebilecek bir yapı ya da kablo var mı?', 'Yüksek bir binanın önü'),
    keep('Sürücü güvenli bir yerde durdu. Kemerin seni nerede korur?'),
  ],
  [
    'İlk sarsıntı dursa da bir artçı gelebilir. Yeniden sallanırsa bulunduğun yerde korun. Hasarlı binanın dışında bir büyüğünle bekle.',
    keep('İlk sarsıntıda seni koruyan hareketi hatırla.', 'Merdivene koş'),
    quiz('adult-12', 'Binanın içindeki bir çatlağı dışarıdan görebilir misin?'),
    keep('Sarsıntının bitmesi, duvarların sağlam olduğunu gösterir mi?'),
  ],
  [
    'Sarsıntı durdu. Bir büyüğünle kapalı ayakkabını giy ve çıkış yoluna bak. Güvenli merdivenden itişmeden inip toplanma alanına yürüyün.',
    ask('Dışarıdaysan nereden uzak durursun?', ['Bina cepheleri ve enerji hatları','Toplanma alanı','Açık ve boş alan'],
      'Binadan çıktığında, yukarıdan parça düşebilecek yerlere bak.', 'Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.'),
    keep('Elektrik kesilirse çıkış yollarından hangisi durabilir?'),
    ask('Dışarı çıkınca nereye gidersin?', ['Buluşma noktasına giderim','Binanın dibine sığın','Yola otur'],
      'Ailenin de bulabileceği güvenli bir yeri hatırla.', 'Toplanma alanı sarsıntı sonrası güvenli buluşma için kullanılır.'),
  ],
  [
    'Gaz kokusu alırsan ışığı açma ve ateş yakma. Bir büyüğüne hemen söyle. Birlikte dışarı çıkın. Yardımı güvenli bir yerden isteyin.',
    keep('Küçük bir alev ya da kıvılcımın ne yapabileceğini düşün.', 'Düğmeye bas'),
    ask('Gaz kokusu alırsan ne yaparsın?', ['Yetkiliye haber ver','Çakmak yak','Düğmeye bas'],
      'Bir tesisat sorununu kim güvenle kontrol edebilir?', 'Yetkililere haber ver ve bölgeden uzaklaş.'),
    keep('Tesisatı kendi başına kontrol etmen gerekir mi?'),
  ],
  [
    'Ailenle bir örnek mesaj kur. “İyiyim, öğretmenimle okulun toplanma alanındayım.” Bu kısa mesaj hem durumunu hem yerini anlatır.',
    keep('Haber verirken hattı uzun süre meşgul eden şey ne?'),
    keep('Ailen mesajı okuduğunda hemen ne öğrenmek ister?'),
    quiz('game-5', 'Yoğun bir hatta hangi haberleşme daha az yer kaplar?', 'Sürekli arama hatları meşgul eder ve iletişimi zorlaştırabilir.'),
  ],
  [
    'Bir büyüğünle toplanma alanınıza gidin. Yolda gördüğün bir işareti hatırla. Alana ulaşınca beraber kalın. Oyuncak veya çanta için eve dönmeyin.',
    keep('Ailen seni arayacaksa ikiniz de hangi yeri biliyorsunuz?', 'Bina dibinde bekle'),
    keep('Beklerken yukarıdan taş ya da cam düşebilecek mi?', 'Köprünün altında'),
    keep('Binanın içine girildiğinde bir artçı olursa ne olur?', 'Tek başıma koşarım'),
  ],
  [
    'Bir arkadaşın kaygı verici bir mesaj gösterdi. Bir büyüğünle ilk duyuruyu kimin yaptığını kontrol et. KKTC’de Sivil Savunma Teşkilatının duyurularına bakabilirsin. Haberi doğrulayana kadar iletme.',
    keep('Bilgiyi ilk açıklayan kişi ya da kurum belli mi?'),
    quiz('adult-16', 'Bir paylaşımın çok kez iletilmiş olması doğru olduğunu gösterir mi?'),
    keep('Arkadaşın bunu nereden biliyor? Açıklamanın kaynağını düşün.', 'Panikle dışarı koşarım'),
  ],
  [
    'Sıkıştıysan kendini zorlayarak çıkmaya çalışma. Ulaşabildiğin bir bezle ağzını ve burnunu ört. Düdük çalabilir ya da yakındaki boruya vurup cevap dinleyebilirsin.',
    keep('Sana ulaşmaya çalışan kişiler en az yorularak çıkardığın hangi sesi duyabilir?', 'Kollarımı sallarım'),
    keep('Tozun ağzına ve burnuna ulaşmasına ne engel olur?', 'Durmadan yüksek sesle bağır'),
    quiz('game-7', 'Uzun süre beklemen gerekirse gücünü nasıl korursun?', 'Bağırmak enerjini hızla bitirir ve toz yutturur. Bağırmak son çaredir.'),
  ],
  [
    'Yaralı birini gördüğünde önce çevrene bak. Güvenli bir yerden bir büyüğe haber ver. Acil yardım gerektiğinde 112’ye nerede olduğunu söyle. Ağır yaralıyı kaldırmaya çalışma.',
    keep('Birini yerinden oynatmak görünmeyen bir yarayı nasıl etkileyebilir?', 'Eğitimin yoksa ileri müdahale yapmak'),
    keep('Yardım çağrıldı. Kanamanın azalmasına ne yardımcı olur?', 'Onu kaldırmaya çalışırım'),
    keep('Onu hareket ettirmeden çağırabileceğin yardımı düşün.'),
  ],
  [
    'Komşunun sana seslendiğini düşün. Güvenli yerde kalıp bir büyüğe kimin, nerede yardıma ihtiyacı olduğunu söyle. Ağır eşyaları taşımayı ekiplere bırak.',
    keep('Yardım edecek birinin önce güvende olması neden önemli?', 'Hiçbir şey yapmam'),
    keep('Kapıyı zorlamadan kimin yardımını isteyebilirsin?', 'Hiçbir şey yapmam'),
    keep('Haber vermek de yardım sayılır mı?'),
  ],
  [
    'Sallanırken korkman çok doğal. Başını ve enseni korurken yavaşça nefes al. Güvene kavuşunca nasıl hissettiğini yanında olan birine anlatabilirsin.',
    keep('Başını korurken nefesini yavaşlatabilir misin?', 'Kapıya doğru koşarım'),
    keep('Ayakta kaldığında mı, yere yaklaştığında mı dengeni korumak kolay?'),
    keep('Acele ettiğinde öğrendiğin sırayı hatırlamak kolaylaşıyor mu?'),
  ],
  [
    'Önündeki yolu gözlerinle izle. Kopuk bir tel, kırık cam veya hasarlı bir duvar görürsen dur. Bir büyüğüne gösterip güvenli yolu birlikte seçin.',
    keep('Kabloda elektrik olup olmadığını bakarak anlayabilir misin?', 'Su dök'),
    keep('Çatlağı görmek için binaya yaklaşman gerekir mi?', 'Binanın dibine sığın'),
    keep('Güvenli bir yol varsa parçaların üzerinden atlamaya gerek var mı?', 'Çıplak ayak çıkarım'),
  ],
  [
    'Evde kısa bir prova yapın. Sonunda herkes kolay bulduğu bir adımı ve zorlandığı bir adımı söylesin. Bir dahaki provada o adımı birlikte deneyin.',
    keep('Bir hareketi hatırlamak için onu kaç kez çalışmak işine yarar?'),
    keep('Bu ses gerçek bir sarsıntıda uygulayacağın hangi hareketi hatırlatıyor?', 'Pencereye koşarım'),
    quiz('adult-25', 'Prova sırasında bir aksaklık fark ettiniz. Sonraki provaya ne taşırsınız?'),
  ],
];

export function applyChildLessons(catalog) {
  const children = catalog.courses.filter(c => !c.adult).slice(0, lessons.length);
  const questions = catalog.levels.find(l => !l.adult && l.id === 'safe-choice').questions;
  const choices = sharedChoiceIllustrations([...children.flatMap(c => c.exercises), ...questions]);
  function choice(label, correct) {
    return { label, correct, icon: choices.get(label) || '', feedback: '' };
  }
  for (const [i, [intro, ...decisions]] of lessons.entries()) {
    const course = children.find(c => c.id === 'child-' + i);
    if (course?.exercises.length !== decisions.length + 1) throw Error('Unexpected lesson steps: child-' + i);
    course.exercises[0].displayText = intro;
    for (const [j, revision] of decisions.entries()) {
      const e = course.exercises[j + 1];
      const oldPrompt = e.prompt;
      if (revision.source) {
        const source = revision.source.startsWith('game-')
          ? questions[Number(revision.source.slice(5))]
          : catalog.courses.find(c => c.id === revision.source).exercises[0];
        e.prompt = source.prompt;
        e.choices = source.choices.map(a => ({ ...a }));
      } else if (revision.answers) {
        e.prompt = revision.prompt;
        e.choices = revision.answers.map((answer, k) => choice(answer, k === 0));
      } else {
        for (const extra of revision.extra)
          if (!e.choices.some(a => a.label === extra)) e.choices.push(choice(extra, false));
      }
      if (oldPrompt !== e.prompt && !e.previousPrompt) e.previousPrompt = oldPrompt;
      if (revision.explanation) e.text = e.success = e.tip = revision.explanation;
      e.hint = revision.hint;
      // Use an illustrated set only when every answer can be illustrated equally.
      if (e.choices.some(a => !a.icon))
        for (const answer of e.choices) if (answer.icon) answer.icon = '';
      // Preserve deterministic answer order on retry and after loading a checkpoint.
      const correct = e.choices.find(a => a.correct);
      const others = e.choices.filter(a => !a.correct);
      others.splice((i + j) % e.choices.length, 0, correct);
      e.choices = others;
    }
  }
}
