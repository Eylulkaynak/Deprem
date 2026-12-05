import { decision, proposal, topic } from './hazard-choice-practice.mjs';

// The opening and clues are assembled from Nisa's own recordings. A report to 112 must
// describe the injury and the place in that particular story, even on a later review.
const injury = 'Yanında ağır yaralı biri var ve kımıldayamıyor.';
const bleeding = 'Birinin kolu kanıyor.', help = 'Yardıma ihtiyacı olan insanlar var.';
const door = 'Yaşlı komşun kapısını açamıyor.', damaged = 'Çatlamış, hasarlı bir bina gördün.';
function settings(event, places) {
  return places.map(place => !place ? event : place + ' ' + (place.endsWith('.') ? event : event[0].toLocaleLowerCase('tr') + event.slice(1)));
}
const places = ['', 'Sarsıntı geçti.', 'Toplanma alanında', 'Sınıfta', 'Açık bir alanda', 'Sokakta yürürken',
  'Sallanma durdu.', 'Evde', 'Buluşma noktasında beklerken'];
const injured = settings(injury, places), wounded = settings(bleeding, places), helping = settings(help, places);
const doorway = settings(door, ['', 'Sarsıntı geçti.', 'Evde', 'Sallanma durdu.', 'Artçı bitti.', 'Dışarı çıkarken',
  'Binadan çıkarken', 'Sarsıntı bittiğinde', 'Deprem bitti, dışarı çıktın.']);
const unsafe = settings(damaged, ['', 'Sarsıntı geçti.', 'Sokakta yürürken', 'Sallanma durdu.', 'Artçı bitti.',
  'Toplanma alanında', 'Buluşma noktasında beklerken', 'Dışarı çıkarken', 'Deprem bitti, dışarı çıktın.']);
const school = settings('Sınıfta yanında ağır yaralı biri var ve kımıldayamıyor.',
  ['', 'Sarsıntı geçti.', 'Sallanma durdu.', 'Artçı bitti.']);
const square = settings('Toplanma alanında yanında ağır yaralı biri var ve kımıldayamıyor.',
  ['', 'Deprem bitti, dışarı çıktın.', 'Sallanma durdu.', 'Artçı bitti.']);
const home = settings('Evde yanında ağır yaralı biri var ve kımıldayamıyor.',
  ['', 'Sarsıntı geçti.', 'Sallanma durdu.', 'Artçı bitti.']);
const street = settings('Sokakta yürürken yardıma ihtiyacı olan insanlar var.',
  ['', 'Deprem bitti, dışarı çıktın.', 'Sarsıntı geçti.', 'Sallanma durdu.', 'Artçı bitti.']);

const lift = 'Onu kaldırmaya çalışırım', shake = 'Sarsıp uyandırmaya çalışırım', pour = 'Su dök', woundWater = 'Yaranın üzerine su dökerim';
const run = 'Panikle koşarak kaçarım', legacyRun = 'Panikle dışarı koşarım', solo = 'Tek başıma koşarım', rush = 'Kapıya doğru koşarım';
const wave = 'Kollarımı sallarım', shout = 'Sürekli bağır', ignore = 'Hiçbir şey yapmam', kick = 'Tek başıma kapıyı tekmelerim';
const sit = 'Yola otur', enter = 'Hemen içeri girerim', untrained = 'Eğitimin yoksa ileri müdahale yapmak';
const adult = 'Bir büyük çağırırım', alert = 'Büyüğüme haber veririm', safe = 'Girmem, dışarıda beklerim';
const dial = "112'ye haber veririm", callTogether = "Büyüğe ve 112'ye haber veririm", keepStill = "Onu oynatmadan 112'ye haber veririm";
const calls = 'Herkesi peş peşe aramak', share = 'Hemen herkese iletmek', later = 'Sonra ararım';
const well = 'İyiyim', rumor = 'Yeni büyük deprem olacak', listen = 'İlk yardım bilen bir yetişkinin yönergelerini dinle.';
const describe = 'Nerede olduğunu ve durumunu kısaca anlat.', onPhone = "112'ye ne dersin?";
const reportAt = place => place + ' yaralı biri var ve kımıldayamıyor.';
const schoolReport = reportAt('Sınıfta'), squareReport = reportAt('Toplanma alanında'), homeReport = reportAt('Evde');
const first = 'İlk ne yaparsın?', what = 'Ne yaparsın?', how = 'Nasıl davranırsın?', can = 'Ne yapabilirsin?';
const feared = 'Korkmak normaldir.', waterNearby = 'Yanında su var.';
const tellAdult = 'Bir yetişkine haber ver ve yardım iste.', ownSafety = 'Kendi güvenliğin önce gelir. Gücünün yetmediği işi büyüklere bırak.';
const still = 'Ağır yaralı birini kaldırmaya ya da sarsmaya çalışma.', rocking = 'Sarsmak zarar verir. Onu sabit bırakıp büyüklere haber ver.';
const callNow = 'Ağır yaralıyı oynatmak yaralarını ağırlaştırabilir. En doğrusu bir büyüğe veya 112\'ye haber vermektir.';
const doorHelp = 'Tek başına ağır kapıyı zorlama. Bir büyük çağırmak daha güvenli.';
const pressure = 'Kanayan yere temiz bir bezle bastırmak kanamayı yavaşlatır.';
const wrongRun = 'Panikle koşmak düşüp yaralanmana neden olabilir.';
const rumorFeedback = 'Depremin zamanı önceden bilinemez. Söylentiye kapılma. ' + describe;

const aid = [
  decision('water', pour, wounded, [waterNearby, proposal(woundWater)], first, adult, 'Su dökmek yardımcı olmaz. ' + tellAdult),
  decision('lift', lift, injured, [proposal(lift), 'Kolu kanıyor.'], what, keepStill, still + ' ' + tellAdult),
  decision('untrained', untrained, wounded, [listen, 'Yardım etmek, her işi tek başına yapmak demek değildir.'], can, adult,
    'İleri müdahale eğitim gerektirir; acil ekip desteği beklenmelidir.'),
  decision('panic', run, injured, [feared, proposal(run)], how, dial, wrongRun + ' ' + tellAdult),
  decision('wave', wave, injured, [proposal(wave)], how, callTogether, tellAdult + ' ' + describe),
  { ...decision('solo', solo, helping, [proposal(solo), 'Yerde kırık camlar ve moloz var.'], first, adult, ownSafety), pictured: [solo, wave, shout] },
  { ...decision('road', sit, street, [proposal(sit)], can, alert, ownSafety + ' ' + tellAdult),
    situations: street.flatMap(s => [s + ' ' + proposal(sit), s + ' Yerde kırık camlar ve moloz var.']), pictured: [sit, solo, wave] },
  { ...decision('ignore', ignore, helping, [proposal(ignore), 'Afet sonrası ilk destek çoğu zaman yakın çevreden gelir.'], what, adult, tellAdult), pictured: [wave, solo, shout] },
  { ...decision('door', rush, doorway, [proposal(rush)], how, adult, doorHelp), pictured: [rush, kick, shout] },
  { ...decision('kick', kick, doorway, [proposal(kick)], can, alert, doorHelp), pictured: [shout, kick, rush] },
  { ...decision('shout', shout, doorway, [proposal(shout)], what, adult, 'En önemli adım sakin kalıp bir yetişkine haber vermektir. Büyükler doğru yardımı düzenler.'), pictured: [rush, shout, kick] },
];
const protect = [
  decision('lift', lift, injured, [proposal(lift), 'Korkmak normaldir.'], what, keepStill, still + ' ' + tellAdult),
  decision('shake', shake, injured, [proposal(shake)], can, keepStill, rocking),
  decision('water', woundWater, injured, [waterNearby, proposal(woundWater)], first, callTogether, callNow),
  decision('panic', run, injured, [proposal(run), 'Kolu kanıyor.'], how, dial, wrongRun + ' ' + tellAdult),
];
const supervised = wounded.map(s => s + ' ' + listen);
const firstAid = [
  decision('water', woundWater, supervised, [waterNearby, proposal(woundWater)], can, 'Temiz bezle bastırırım', pressure),
  decision('lift', lift, wounded, [proposal(lift), 'Yanında ağır yaralı biri var ve kımıldayamıyor.'], first, adult, still + ' ' + tellAdult),
  decision('panic', run, wounded, [feared, proposal(run)], what, adult, wrongRun + ' ' + tellAdult),
  decision('wave', wave, wounded, [proposal(wave)], how, alert, tellAdult + ' ' + listen),
];
const safeHelp = [
  { ...decision('load', lift, helping, ['Ağır eşyalar var.'], first, adult, 'Ağır ve tehlikeli işleri büyükler ve kurtarma ekipleri yapar.'),
    pictured: [lift, solo, enter] },
  { ...decision('door', kick, doorway, [proposal(kick)], can, alert, doorHelp), pictured: [kick, rush, enter] },
  { ...decision('rush', rush, doorway, [proposal(rush)], how, adult, doorHelp), pictured: [rush, kick, enter] },
  { ...decision('enter', enter, unsafe, [proposal(enter)], what, safe, 'Hasarlı binaya girmek çok riskli, uzak dur. ' + tellAdult),
    pictured: [enter, solo, kick] },
  { ...decision('solo', solo, helping.map(s => s + ' Ağır eşyalar var.'), [proposal(solo)], first, alert, ownSafety),
    pictured: [solo, lift, rush] },
];

// For spoken reports, keep the caller's location consistent with the correct answer.
// Each of the four openings has two different pieces of information from the scene.
function reportCase(key, wrong, openings, details, right, feedback) {
  const card = decision(key, wrong, openings, details, onPhone, right, feedback);
  return { ...card, situations: openings.flatMap(s => details.map(detail => s + ' ' + detail)),
    pictured: [well, rumor, later], dailyAnswers: [right, wrong] };
}
const dispatch = [
  decision('chain', calls, injured, [proposal('Durmadan telefonla ararım')], first, dial, callNow),
  decision('broadcast', share, injured, [proposal('Korkup herkese hemen söylerim')], what, dial, callNow + ' ' + describe),
  decision('delay', later, injured, [proposal(later), feared], how, keepStill, callNow),
  reportCase('only-self', well, school, [proposal(well), 'Kolu kanıyor.', proposal(later)],
    schoolReport, describe),
  reportCase('rumor', rumor, square, [proposal(rumor), 'Duyduğumuz her haber doğru olmayabilir.', 'Kolu kanıyor.'],
    squareReport, rumorFeedback),
];
export const firstAidTopics = [
  topic('call-help', aid, [pour, lift, run, wave], { [woundWater]: 'water', [legacyRun]: 'panic' }),
  topic('avoid-moving', protect, [lift, shake, woundWater, run], { 'Doğru': 'shake', [legacyRun]: 'panic' }),
  topic('bleeding', firstAid, [woundWater, lift, run, wave], { [legacyRun]: 'panic' }),
  topic('safe-help', safeHelp, [lift, kick, solo, enter], { 'Doğru': 'load' }),
  topic('emergency-call', dispatch, [calls, share, later]),
];

const firstAidSkills = new Set(firstAidTopics.map(t => t.skill));
// A child who repeatedly omits the location also practises reporting from a different place.
export const firstAidReportTransfers = [
  { key: 'only-self', place: 'square', settings: square, reply: squareReport, missed: well,
    details: [proposal(well), waterNearby], wrong: [rumor, later], feedback: describe },
  { key: 'rumor', place: 'home', settings: home, reply: homeReport, missed: rumor,
    details: [proposal(rumor), 'Kolu kanıyor.'], wrong: [later, well], feedback: rumorFeedback },
].map(({ key, place, settings, reply, missed, details, wrong, feedback }) => {
  const [situation, reviewSituation, ...dailySituations] = settings.flatMap(s => details.map(detail => s + ' ' + detail));
  return { id: 'emergency-call-report-' + place, childOnly: true, skill: 'emergency-call', retryFor: ['safety-' + key],
    situation, reviewSituation, dailySituations, prompt: onPhone, answers: [reply, ...wrong], dailyAnswers: [reply, missed], feedback,
    feedbackByAnswer: { [later]: callNow, [well]: describe, [rumor]: rumorFeedback } };
});
const pictures = {
  [dial]: 'aid-call', [callTogether]: 'aid-call', [keepStill]: 'aid-call', [lift]: 'aid-lift', [shake]: 'aid-shake',
  [woundWater]: 'aid-water', [pour]: 'aid-water', 'Temiz bezle bastırırım': 'aid-cloth',
  [schoolReport]: 'aid-report-place', [squareReport]: 'aid-report-place', [homeReport]: 'aid-report-place',
  [well]: 'aid-well', [rumor]: 'aid-rumor', [kick]: 'aid-kick-door', [later]: 'aid-delay',
  [run]: 'aid-run',
};
export function firstAidPicture(skill, label) {
  if (!firstAidSkills.has(skill)) return '';
  if (skill === 'safe-help' && label === lift) return 'quiz-aid-heavy-box';
  if (label === wave) return 'quiz-wave-arms';
  return pictures[label] ? 'quiz-' + pictures[label] : '';
}
export function registerFirstAidArt(catalog) {
  for (const file of new Set([...Object.values(pictures), 'aid-heavy-box'])) {
    const key = 'quiz-' + file;
    if (!catalog.art.some(a => a.key === key)) catalog.art.push({ key, resource: 'LearningApp/FieldChoices/' + file });
  }
}

// A close-up fits an incident in a classroom, doorway or square. Match the incident
// itself so a nearby locked door or a family phone message keeps its own setting.
export const firstAidSceneOpenings = [...new Set([...injured, ...wounded, ...school, ...square, ...home])];
