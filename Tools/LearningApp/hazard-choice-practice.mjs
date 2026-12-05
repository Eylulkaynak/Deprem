// The child hears the setting and the detail before choosing what to do.
// Each detail belongs to one misconception and uses words recorded by Nisa.
const gas = ['Evde gaz kokusu var.', 'Sınıfta gaz kokusu var.', 'Binadan çıkarken gaz kokusu var.',
  'Sarsıntı geçti. Evde gaz kokusu var.', 'Dışarı çıkarken gaz kokusu var.', 'Sallanma durdu. Gaz kokusu var.',
  'Sınıfta ders sırasında gaz kokusu var.', 'Artçı bitti. Evde gaz kokusu var.', 'Gece evde gaz kokusu var.'];
const wire = ['Sokakta yürürken yerde kopmuş bir elektrik teli gördün.', 'Toplanma alanında yerde kopmuş bir elektrik teli gördün.',
  'Dışarı çıkarken yerde kopmuş bir elektrik teli gördün.', 'Deprem bitti, dışarı çıktın. Yerde kopmuş bir elektrik teli gördün.',
  'Açık bir alanda yerde kopmuş bir elektrik teli gördün.', 'Binadan çıkarken yerde kopmuş bir elektrik teli gördün.',
  'Buluşma noktasında beklerken yerde kopmuş bir elektrik teli gördün.', 'Sallanma durdu. Yerde kopmuş bir elektrik teli gördün.',
  'Gece yerde kopmuş bir elektrik teli gördün.'];
const trapped = ['Enkaz altında kaldın.', 'Evde enkaz altında kaldın.', 'Sınıfta enkaz altında kaldın.',
  'Sallanma durdu. Enkaz altında kaldın.', 'Sınıfta ders sırasında enkaz altında kaldın.',
  'Artçı bitti. Enkaz altında kaldın.', 'Karanlıkta enkaz altında kaldın.', 'Sarsıntı geçti. Enkaz altında kaldın.',
  'Gece enkaz altında kaldın.'];
export const trappedReviewOpenings = [...trapped, 'Binadan çıkarken enkaz altında kaldın.', 'Dışarı çıkarken enkaz altında kaldın.',
  'Kalabalıkta enkaz altında kaldın.', 'Sarsıntı bittiğinde enkaz altında kaldın.', 'Sıkışıp kaldığında '];
const dusty = ['Enkaz altında kaldın. Ortalık çok tozlu.', 'Sıkışıp kaldığında ortalık çok tozlu.',
  'Binadan çıkarken ortalık çok tozlu.', 'Sokakta yürürken ortalık çok tozlu.', 'Sallanma durdu. Ortalık çok tozlu.',
  'Dışarı çıkarken ortalık çok tozlu.', 'Evde ortalık çok tozlu.', 'Sınıfta ortalık çok tozlu.',
  'Gece ortalık çok tozlu.'];

export const proposal = words => 'Bir arkadaşın “' + words + '” dedi.';
export function decision(key, wrong, settings, details, prompt, right, feedback) {
  return { key, wrong, prompt, right, feedback,
    situations: settings.map((place, i) => place + ' ' + details[i % details.length]) };
}
export function topic(skill, decisions, pictured, extraLabels = {}) {
  return { skill, decisions, pictured,
    overrides: { ...Object.fromEntries(decisions.map(d => [d.wrong, d.key])), ...extraLabels } };
}

const report = 'Büyüğüme haber veririm', backAway = 'Dokunmadan uzaklaşırım';
const moveOut = 'En önemlisi bir büyüğüne haber verip birlikte dışarı çıkmak.';
const smell = 'Gaz kokusu alırsan ne yaparsın?', what = 'Ne yaparsın?', how = 'Nasıl davranırsın?';
const lighter = 'Çakmak yak', match = 'Kibrit yakarım', lightSwitch = 'Düğmeye bas', watch = 'Pencereden bakarım';
const gasDecisions = [
  decision('lighter', lighter, gas, [proposal(lighter), 'Açık alev, hasarlı tesisat ve riskli yapılardan uzak dur.'],
    smell, report, 'Alev veya kıvılcım gazı tutuşturabilir; asla yakma.'),
  decision('switch', lightSwitch, gas, [proposal(lightSwitch), 'Düğmeye dokunmak kıvılcım yapar, çok tehlikelidir.'],
    what, backAway, 'Düğmeye dokunmak kıvılcım yapar, çok tehlikelidir. Gaz kokusu fark edersen bir büyüğüne haber ver.'),
  decision('match', match, gas, [proposal(match), 'Gaz varken kibrit veya çakmak alev çıkarır ve patlamaya yol açabilir.'],
    'Ne yapabilirsin?', backAway, 'Gaz kokusu varsa elektrik düğmesi, çakmak ve açık alev kullanma.'),
  decision('window', watch, gas, [proposal(watch), 'Güvenli çıkış yolunu izleyin.'], how, backAway, moveOut),
];
const alert = [
  ...gasDecisions,
  decision('stove', 'Ocağı yakıp bakarım', gas, [proposal('Ocağı yakıp bakarım')], 'Gaz kokusunu alınca ilk önce ne yapmalısın?',
    report, 'Açık alev, hasarlı tesisat ve riskli yapılardan uzak dur. Gaz kokusu fark edersen bir büyüğüne haber ver.'),
  decision('ignore', 'Hiçbir şey yapmam', gas, [proposal('Hiçbir şey yapmam'), 'Bir yetişkine haber ver ve yardım iste.'],
    how, report, moveOut),
];

const water = 'Su dök', touch = 'Dokun', jump = 'Zıpla', pole = 'Elektrik direğine tutun';
const live = 'Kopmuş tel hâlâ elektrik taşıyor olabilir. Asla dokunma, uzak dur.';
const wireCases = [
  decision('touch', touch, wire, [proposal('Eğilip tele dokunurum'), 'Tele dokunmak çok tehlikeli. Hemen uzaklaş.'],
    'Kopmuş elektrik kablosu görürsen ne yaparsın?', backAway, live),
  { ...decision('water', water, wire, ['Yanında su var.', proposal(water)], what, 'Uzak dur', 'Kopmuş kabloya dokunma ve su dökme.'),
    pictured: [pole, jump] },
  decision('cross', jump, wire, [proposal(jump), 'Yerde kırık camlar ve moloz var.'], how, 'Dikkatlice uzaktan dolaşırım', live),
  { ...decision('pole', pole, wire, [proposal(pole), 'Direkler ve teller devrilebilir, bu yüzden onlardan uzak dur.'],
    'Ne yapabilirsin?', backAway, 'Teller ve direkler tehlikelidir; uzak durmalısın.'), pictured: [water, jump, touch] },
];

const whistle = 'Düdük çal', tap = 'Boruya veya duvara vur', shout = 'Sürekli bağır', wave = 'Kollarımı sallarım';
const raiseDust = 'Toz kaldır', lean = 'Camdan sark', flashlight = 'El feneri', radio = 'Radyo';
const signal = 'Kurtarma ekibine sesini en iyi nasıl duyurursun?', request = 'Enkaz altındaysan nasıl yardım istersin?';
const tapping = 'Boruya veya duvara vurmak ya da düdük çalmak, az enerjiyle çok ses çıkarır.';
const breath = 'Sürekli bağırmak enerjini bitirir ve toz yutturur. Vurmayı veya düdüğü dene.';
const cloth = 'Ağzımı bezle kapatırım', mask = 'Ağzını ve burnunu bir bezle kapatmak seni korur.';
const noise = 'Düdük veya sert bir zemine vurma sesi kullan.';
const rescue = [
  decision('lean', lean, trapped, ['Cam kırıkları ve dış cephe parçaları ciddi risk oluşturur.', 'Pencereden ve camdan uzak dur.'],
    signal, tap, 'Pencereden ve camdan uzak dur. Düdük veya sert bir zemine vurma sesi kullan.'),
  decision('shout', shout, trapped, ['Ortalık çok tozlu.', proposal(shout)],
    request, 'Ses çıkarıp bekle', breath),
  decision('wave', wave, trapped, ['Yanında düdük var.', 'Düdük çalmak bağırmaktan daha az yorar ve daha uzağa duyulur.'],
    signal, whistle, tapping),
  decision('dust', raiseDust, trapped, ['Tozu havalandırmak nefes almanı zorlaştırır. Ağzını kapatmayı düşün.', mask],
    request, tap, noise),
  decision('jump', jump, trapped, ['Koşmak ve panik tehlikelidir; sakin kalıp beklemelisin.', 'Korkmak normaldir.'],
    signal, tap, tapping),
  { ...decision('torch', flashlight, trapped, ['Yanında el feneri ve düdük var.', 'Yanında düdük ve el feneri var.'],
    signal, 'Düdük', 'El feneri karanlıkta yolumuzu aydınlatır. Düdük, enkaz altında sesimizi duyurmak için çantaya konur.'), pictured: [radio, shout, wave] },
  { ...decision('radio', radio, trapped, ['Yanında düdük ve radyo var.', 'Yanında radyo ve düdük var.'],
    'Yardım isterken ne kullanırsın?', 'Düdük', 'Düdük, enkaz altında sesimizi duyurmak için çantaya konur.'), pictured: [flashlight, lean, jump] },
];
const dustCases = [
  decision('wave', wave, dusty, [proposal(wave), 'Ağzını ve burnunu bir bezle kapatmak seni korur.'],
    'Kendini nasıl korursun?', cloth, 'Tozu havalandırmak nefes almanı zorlaştırır. Ağzını kapatmayı düşün.'),
  decision('shout', shout, dusty, ['Bağırmak enerjini hızla bitirir ve toz yutturur. Bağırmak son çaredir.', proposal(shout)],
    how, cloth, 'Bağırmak enerjini hızla bitirir ve toz yutturur. Bağırmak son çaredir.'),
  decision('dust', raiseDust, dusty, ['Toz ciğerlerine kaçabilir. Ağzını ve burnunu bir bezle kapatmak seni korur.', 'Korkmak normaldir.'],
    'Ne yapabilirsin?', cloth, mask),
  decision('run', 'Panikle dışarı koşarım', dusty, [proposal('Panikle dışarı koşarım'), 'Panik düşünmeyi zorlaştırır. Sakin kalmak doğru adımları atmanı sağlar.'],
    'Kendini nasıl korursun?', cloth, 'Tozu havalandırmak nefes almanı zorlaştırır. Ağzını kapatmayı düşün.'),
];
export const hazardTopics = [
  topic('gas-alert', alert, [lightSwitch, lighter, watch]),
  topic('gas-spark', gasDecisions, [lightSwitch, match, watch], { 'Doğru': 'switch' }),
  topic('wire', wireCases, [touch, water, jump], { 'Eğilip tele dokunurum': 'touch', 'Doğru': 'pole', 'Yanlış': 'touch' }),
  topic('signal', rescue, [shout, lean, wave, jump, raiseDust], { 'Durmadan yüksek sesle bağır': 'shout', 'Doğru': 'shout', 'Yanlış': 'shout' }),
  topic('dust', dustCases, [wave, shout, 'Panikle dışarı koşarım'], { 'Durmadan yüksek sesle bağır': 'shout' }),
];

export const choiceFeedbackForTopics = topics => Object.fromEntries(topics.map(({ skill, decisions, overrides }) => {
  const feedback = new Map(decisions.map(d => [d.key, d.feedback]));
  return [skill, Object.fromEntries(Object.entries(overrides).map(([label, key]) => [label, feedback.get(key)]))];
}));

// The same action label can appear in a lift, on a street or inside a room with a gas smell.
const gasArt = { [match]: 'quiz-wooden-match', [backAway]: 'sequence-safe-exit' };
const artBySkill = {
  'gas-alert': gasArt, 'gas-spark': gasArt,
  wire: { [jump]: 'quiz-hop', [pole]: 'quiz-hold-pole' },
  signal: { [jump]: 'quiz-hop', [wave]: 'quiz-wave-arms' },
  dust: { [wave]: 'quiz-wave-arms', [cloth]: 'quiz-cover-nose-mouth' },
};

// A catalog can be imported again after its child-specific illustrations have been applied.
// Use the shared artwork when borrowing an answer for another lesson or for the adult quiz.
const sharedArt = {
  [match]: 'item-light-match', [backAway]: 'item-stay-away', [jump]: 'quiz-jump-inside',
  [pole]: 'item-touch-wire', [wave]: 'item-raise-dust', [cloth]: 'item-mask',
};
export function sharedChoiceIllustrations(questions) {
  const icons = new Map();
  for (const question of questions)
    for (const { label, icon } of question.choices)
      if (icon && !icon.startsWith('quiz-aid-') && !icon.startsWith('quiz-news-') && !icon.startsWith('quiz-assembly-')) icons.set(label, sharedArt[label] ?? icon);
  return icons;
}

export function applyHazardIllustrations(catalog, skills, childQuestions) {
  for (const file of ['wooden-match', 'hop', 'hold-pole', 'wave-arms', 'cover-nose-mouth']) {
    const key = 'quiz-' + file;
    if (!catalog.art.some(a => a.key === key)) catalog.art.push({ key, resource: 'LearningApp/FieldChoices/' + file });
  }
  const byName = new Map(Object.entries(artBySkill).map(([skill, art]) => [skills[skill][0], art]));
  for (const q of childQuestions) {
    const art = byName.get(q.skill);
    if (!art) continue;
    for (const choice of [...q.choices, ...(q.dailyChoices || [])])
      if (choice.icon && art[choice.label]) choice.icon = art[choice.label];
  }
}
