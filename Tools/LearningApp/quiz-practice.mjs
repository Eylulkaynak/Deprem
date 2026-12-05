import { readFileSync } from 'node:fs';
import { safetyQuizCards } from './safety-choice-practice.mjs';
import { sharedChoiceIllustrations } from './hazard-choice-practice.mjs';
import { firstAidPicture, firstAidReportTransfers, registerFirstAidArt } from './first-aid-choice-practice.mjs';
import { newsPicture, newsQuizCards, registerNewsArt } from './news-choice-practice.mjs';
import { assemblyCardPicture, assemblyQuizCards, registerAssemblyArt } from './assembly-choice-practice.mjs';

const cards = JSON.parse(readFileSync(new URL('./quiz-practice.json', import.meta.url), 'utf8')).concat(safetyQuizCards, firstAidReportTransfers, newsQuizCards, assemblyQuizCards);
const ids = new Set(cards.map(card => 'safe-choice/' + card.id));
if (ids.size !== cards.length) throw Error('Duplicate quiz question ID');

const illustrations = {
  'Eşya almak için içeri girerim': 'item-reenter-building',
  'İçine girip eşyalarıma bakarım': 'item-reenter-building',
  'Buluşma noktasına giderim': 'quiz-meet-family',
  'Uzak durur, içine girmem': 'item-stay-away',
  'Balkona çıkarım': 'quiz-balcony',
  'Çök-Kapan-Tutun yaparım': 'quiz-drop-cover-hold',
  'Önceden seçilen buluşma noktası': 'quiz-meet-family',
  'Yüksek bir binanın önü': 'quiz-beside-building',
  'Binalardan uzak açık alan': 'quiz-open-area',
  'Düdük': 'item-whistle',
  'Ses çıkarıp bekle': 'quiz-tap-pipe',
  'Başımı koruyup beklerim': 'quiz-protect-head',
  'Tek başıma koşarım': 'item-run-door',
  'Açık ve boş alan': 'quiz-open-area',
  'Oyuncak': 'item-toy',
  'Başımı ve ensemi kapatırım': 'quiz-protect-head',
  'Zıplarım': 'quiz-jump-inside',
  'Başını koru': 'quiz-protect-head',
  'Sağlam masanın altına': 'quiz-drop-cover-hold',
  'Pencere kenarına': 'quiz-stand-window',
  'Ağır dolabın yanına': 'quiz-hold-cabinet',
  'Girmem, dışarıda beklerim': 'quiz-stay-away',
  'Dikkatlice uzaktan dolaşırım': 'quiz-stay-away',
  'Panikle dışarı koşarım': 'item-run-door',
  'Üst geçitten uzak açık yerde': 'item-parked-car',
  'Arabada beklerim': 'item-parked-car',
  'Hemen dışarı fırlarım': 'item-run-door',
  'Bir büyük çağırırım': 'quiz-report-gas',
  'Büyüğe ve 112\'ye haber veririm': 'item-tablet',
  'Resmi açıklamayı beklerim': 'item-radio',
  'Hemen herkese iletmek': 'quiz-send-message',
  'Resmi kaynak veya güvenilir kanal ile doğrulamak': 'item-radio',
  'Herkesi peş peşe aramak': 'quiz-spam-call',
  'Kısa ve net mesaj göndermek': 'quiz-send-message',
  'Nerede olduğunu ve durumunu kısaca anlat.': 'quiz-send-message',
  'Aile planında belirlenen şehir dışı kişiye durum bildirimi yap.': 'quiz-send-message',
  'Kısa mesaj (SMS) atarım': 'quiz-send-message',
  'Durmadan telefonla ararım': 'quiz-spam-call',
  'Görüntülü arama yaparım': 'quiz-video-call',
  'Duvara sabitleriz': 'item-secure-shelf',
  'Üstüne ağır eşya koyarız': 'item-book',
  'Ağır dolapları duvara sabitlemek': 'item-secure-shelf',
  'Yere çökerim': 'quiz-drop-cover-hold',
  'Güvenli yerimde beklerim': 'quiz-drop-cover-hold',
  'Sıranın altında kalırım': 'quiz-crouch-near-desk',
  'Büyük aynanın altına': 'item-mirror',
  'Güvenli çıkış yolunu izleyin.': 'sequence-safe-exit',
  'İtişmeden, koşmadan ilerleyin.': 'sequence-safe-exit',
  'Masanın ayağına tutun.': 'quiz-drop-cover-hold',
  'Öğretmenimi dinlerim': 'quiz-listen-to-teacher',
  'Hemen içeri girerim': 'quiz-reenter-building',
  'Tüm düğmelere basıp açılan ilk katta inersin.': 'quiz-stop-and-exit',
};

// A recorded correction only applies in its setting. Pouring water on a cable and
// pouring water on an injury, for example, need different feedback.
const explainedChoices = {
  'gas-alert': ['Çakmak yak', 'Düğmeye bas'],
  'gas-spark': ['Çakmak yak', 'Düğmeye bas'],
  wire: ['Dokun', 'Su dök'],
  signal: ['Sürekli bağır', 'Toz kaldır'],
  dust: ['Toz kaldır'],
  contact: ['Görüntülü ara', 'Sürekli ara'],
  'open-space': ['Vitrin kenarı', 'Balkon altı'],
  'indoor-cover': ['Pencereye koş', 'Merdivene koş', 'Asansöre bin'],
  'school-cover': ['Pencere önünde dur', 'Merdivene koş'],
};

export function removeQuizPractice(catalog) {
  for (const level of catalog.levels.filter(l => l.id === 'safe-choice'))
    level.questions = level.questions.filter(q => !ids.has(q.id));
}

export function addQuizPractice(catalog, skills, feedbackByLabel) {
  const levels = catalog.levels.filter(l => l.id === 'safe-choice');
  registerFirstAidArt(catalog);
  registerNewsArt(catalog);
  registerAssemblyArt(catalog);
  if (!catalog.art.some(a => a.key === 'quiz-listen-to-teacher'))
    catalog.art.push({ key: 'quiz-listen-to-teacher', resource: 'LearningApp/ReviewScenes/Sinif' });
  const art = new Map(catalog.art.map(a => [a.key, a.resource]));
  const icons = sharedChoiceIllustrations([...catalog.courses.flatMap(c => c.exercises), ...levels.flatMap(l => l.questions)]);
  for (const level of levels) {
    level.questionCount = 6;
    for (const [index, card] of cards.entries()) {
      if (card.childOnly && level.adult) continue;
      const makeChoice = (label, i) => {
        const icon = (!level.adult && (assemblyCardPicture(card, label) || newsPicture(card.skill, label) || firstAidPicture(card.skill, label))) || illustrations[label] || icons.get(label);
        if (!art.has(icon)) throw Error('Missing quiz illustration for ' + label);
        const feedback = card.feedbackByAnswer?.[label] ?? (explainedChoices[card.skill]?.includes(label) ? feedbackByLabel[label] : card.feedback);
        return { label, icon, correct: i === 0, feedback: i ? feedback : '' };
      };
      const choices = card.answers.map(makeChoice);
      if (new Set(choices.map(choice => art.get(choice.icon))).size !== 3)
        throw Error('Quiz choices need three different illustrations in ' + card.id);
      const correct = choices.shift();
      choices.splice(index % card.answers.length, 0, correct);
      level.questions.push({
        kind: 'question', id: level.id + '/' + card.id, skill: skills[card.skill][0],
        situation: card.situation, prompt: card.prompt, reviewSituation: card.reviewSituation,
        ...(!level.adult && card.retryFor ? { retryFor: card.retryFor.map(key => 'daily-choice/' + card.skill + '/' + key) } : {}),
        ...(!level.adult && card.previousRetryFor ? { previousRetryFor: card.previousRetryFor.map(key => 'daily-choice/' + card.skill + '/' + key) } : {}),
        ...(!level.adult && card.dailySituations ? { dailySituations: card.dailySituations } : {}),
        ...(!level.adult && card.dailyAnswers ? { dailyChoices: card.dailyAnswers.map(makeChoice) } : {}),
        ...(!level.adult && card.dailyPrompt ? { dailyPrompt: card.dailyPrompt } : {}),
        text: card.feedback, tip: card.feedback, success: card.feedback, choices,
      });
    }
  }
}
