import { readFileSync } from 'node:fs';
import { sharedChoiceIllustrations } from './hazard-choice-practice.mjs';

const chapters = JSON.parse(readFileSync(new URL('./practice-courses.json', import.meta.url), 'utf8'));
const practice = chapters.flatMap(group => group.lessons);
const practiceIds = new Set(practice.map(lesson => lesson.id));
if (practiceIds.size !== practice.length) throw Error('Duplicate practice course ID');

export function removeAuthoredPractice(catalog) {
  catalog.courses = catalog.courses.filter(course => !practiceIds.has(course.id));
}

const originalChapters = [
  'Evde hazırlık', 'Sarsıntı sırasında', 'Okulda ve dışarıda', 'Sarsıntı sonrasında',
  'Haberleşme', 'Yardım ve ilk yardım', 'Tatbikat ve tekrar',
];

// Each pair is spoken verbatim in the archive. These are alternative contexts for the same decision.
const transfer = {
  'access-needs': "Deprem olduğunda farklı yerlerde olabilirsiniz. İlaç, cihaz, bakım ve beslenme ihtiyaçları kişiye göre değişir.",
  'aftershock': "Artçı bitti. Yer yine sallanmaya başladı.",
  'anchor': "Güvenli yerleri önceden bir büyüğünle tanıyabilirsin. Şimdi evimizdeki eşyalara bakalım.",
  'avoid-moving': "Sarsıntı geçti. Yanında ağır yaralı biri var ve kımıldayamıyor.",
  'bag-access': "Ailenle küçük bir plan yapmaya ne dersin? Haydi, çantamızı birlikte hazırlayalım.",
  'bag-light': "Şimdi evimizdeki eşyalara bakalım. Haydi, çantamızı birlikte hazırlayalım.",
  'bag-radio': "Haydi, çantamızı birlikte hazırlayalım. Resmî kurumların açıklamalarını birlikte takip edin.",
  'balcony': "Şimdi evimizdeki eşyalara bakalım. Yer sallanmaya başladı.",
  'bleeding': "Sallanma durdu. Birinin kolu kanıyor.",
  'call-help': "Sarsıntı geçti. Deprem bitti ve etrafta yardıma ihtiyacı olan insanlar var.",
  'calm': "Sınıfta ders sırasında deprem başladı. Sarsıntıda korunma hareketlerini yaparken korktun.",
  'contact': "Deprem oldu, anneni merak ediyorsun. Depremden sonra telefon hatları yoğun olabilir.",
  'damaged-building': "Deprem bitti, dışarı çıktın. Çatlamış, hasarlı bir bina gördün.",
  'drop': "Şimdi evimizdeki eşyalara bakalım. Yer sallanmaya başladı.",
  'dust': "Enkaz altında kaldın. Ortalık çok tozlu.",
  'falling-debris': "Sokakta yürürken deprem oldu. Yerde kırık camlar ve moloz var.",
  'family-plan': "Deprem olduğunda farklı yerlerde olabilirsiniz. Deprem oldu, anneni merak ediyorsun.",
  'gas-alert': "Sarsıntı geçti. Evde gaz kokusu var.",
  'gas-spark': "Sallanma durdu. Evde gaz kokusu var.",
  'glass': "Şimdi evimizdeki eşyalara bakalım. Yer sallanmaya başladı.",
  'heavy-shelf': "Şimdi evimizdeki eşyalara bakalım. Yüksekten düşen ağır bir şey canımızı yakar.",
  'hold': "Sınıfta ders sırasında deprem başladı. Yer yine sallanmaya başladı.",
  'improve-plan': "Ailenle küçük bir plan yapmaya ne dersin? Öğrendiklerimizi küçük provalarla hatırlayabiliriz.",
  'indoor-cover': "Şimdi evimizdeki eşyalara bakalım. Yer sallanmaya başladı.",
  'lift': "Asansördeyken deprem oldu. Asansör elektrik kesilince içinde mahsur bırakabilir.",
  'meeting': "Deprem olduğunda farklı yerlerde olabilirsiniz. Deprem bitti, dışarı çıktın.",
  'message-content': "Deprem oldu, anneni merak ediyorsun. Mesajın ulaşması zaman alabilir.",
  'open-space': "Sokakta yürürken deprem oldu. Açık alana çöktün.",
  'orderly-exit': "Sınıfta ders sırasında deprem başladı. Sarsıntı geçti.",
  'outdoor-cover': "Sokakta yürürken deprem oldu. Açık alana çöktün.",
  'overhead': "Şimdi evimizdeki eşyalara bakalım. Ağır raflar ve sarkan eşyalar sarsıntıda üstüne düşebilir.",
  'protect-head': "Sınıfta ders sırasında deprem başladı. Yer sallanmaya başladı.",
  'rehearse': "Ailenle küçük bir plan yapmaya ne dersin? Öğrendiklerimizi küçük provalarla hatırlayabiliriz.",
  'rubble': "Deprem bitti, dışarı çıktın. Yerde kırık camlar ve moloz var.",
  'safe-help': "Sallanma durdu. Yaşlı komşun kapısını açamıyor.",
  'school-cover': "Sınıfta ders sırasında deprem başladı. Sarsıntıda korunma hareketlerini yaparken korktun.",
  'school-exit': "Sınıfta ders sırasında deprem başladı. Sarsıntı geçti.",
  'shelter': "Şimdi evimizdeki eşyalara bakalım. Yer sallanmaya başladı.",
  'signal': "Enkaz altında kaldın. Ortalık çok tozlu.",
  'stairs': "Sallanma durdu. Yerde kırık camlar ve moloz var.",
  'stay-covered': "Sınıfta ders sırasında deprem başladı. Yer yine sallanmaya başladı.",
  'team-plan': "Ailenle küçük bir plan yapmaya ne dersin? Kalabalık yapılarda güvenlik, herkesin aynı planı bilmesine bağlıdır.",
  'vehicle-stop': "Araçtayken deprem oldu. Araç içindeyken amaç güvenli biçimde durmak ve çevre risklerinden uzaklaşmaktır.",
  'vehicle-wait': "Araçtayken deprem oldu. Araçta güvenli yerde durdun.",
  'verify-info': "Bir arkadaşın \"yeni büyük deprem olacak\" diye korkutucu bir şey söyledi. Duyduğumuz her haber doğru olmayabilir.",
  'water': "Deprem bitti, dışarı çıktın. Haydi, çantamızı birlikte hazırlayalım.",
  'wire': "Deprem bitti, dışarı çıktın. Yerde kopmuş bir elektrik teli gördün.",
};

export function addPracticeCourses(catalog, skills, choiceFeedback) {
  const children = catalog.courses.filter(course => !course.adult);
  children.forEach((course, i) => { course.chapter = originalChapters[Math.floor(i / 3)]; });
  const courses = new Map(children.map(c => [c.id, c]));
  const exercises = new Map(children.flatMap(c => c.exercises.filter(q => q.id).map(q => [q.id, q])));
  const labels = new Map(Object.entries(skills).map(([key, [label]]) => [label, key]));
  const hints = new Map([...exercises.values()].map(q => [q.skill, q.hint]));
  hints.set(skills['bag-access'][0], 'Evden çıkman gerekirse çantaya nasıl ulaşırsın?');
  hints.set(skills['access-needs'][0], 'Ailendeki herkes günlük yaşamında aynı eşyaları mı kullanıyor?');
  const quiz = catalog.levels.find(l => !l.adult && l.type === 'quiz');
  const icons = sharedChoiceIllustrations([...exercises.values(), ...quiz.questions]);
  function tag(q, skill, scenario, reviewScene = transfer[skill]) {
    if (!skills[skill] || !transfer[skill]) throw Error('Unknown skill ' + skill);
    q.skill = skills[skill][0];
    q.situation = scenario;
    q.reviewSituation = reviewScene;
  }
  function options(labels, position) {
    const answers = labels.map((label, i) => ({
      label, correct: i === 0, icon: icons.get(label) || '', feedback: i === 0 ? '' : choiceFeedback[label] || '',
    }));
    if (answers.some(answer => !answer.icon)) answers.forEach(answer => { answer.icon = ''; });
    const correct = answers.shift();
    answers.splice(position % labels.length, 0, correct);
    return answers;
  }
  for (const q of [...catalog.courses.flatMap(c => c.exercises), ...catalog.levels.flatMap(l => l.questions || [])]) {
    if (q.kind === 'question') q.reviewSituation = transfer[labels.get(q.skill)];
  }
  const additions = [];
  for (const { chapter, lessons } of chapters) {
    for (const lesson of lessons) {
      const { id, decision, judgment } = lesson;
      const number = Number(id.slice('child-'.length));
      const icon = courses.get(lesson.artFrom).icon;
      const info = { kind: 'info', title: lesson.heading, text: lesson.reading, icon, choices: [] };
      const lead = { kind: 'question', id: id + '/q1', prompt: decision.prompt, hint: decision.hint,
        text: decision.feedback, tip: decision.feedback, success: decision.feedback,
        choices: options(decision.answers, number) };
      tag(lead, decision.skill, decision.scene, decision.reviewScene);
      const prefix = 'Doğru mu, yanlış mı? ';
      const statement = judgment.statement;
      const prompt = /^doğru mu[, ]/iu.test(statement) ? statement :
        prefix + statement + (/[.!?]$/.test(statement) ? '' : '.');
      const verdict = { kind: 'question', id: id + '/q2', prompt, hint: hints.get(skills[judgment.skill][0]),
        text: judgment.feedback, tip: judgment.feedback, success: judgment.feedback,
        choices: options(judgment.correct ? ['Doğru', 'Yanlış'] : ['Yanlış', 'Doğru'], number + 1) };
      tag(verdict, judgment.skill, judgment.scene);
      const recall = structuredClone(exercises.get(lesson.recall));
      if (!recall) throw Error('Unknown recall ' + lesson.recall);
      recall.id = id + '/q3';
      delete recall.previousPrompt;
      delete recall.promptAliases;
      delete recall.previousDailySituations;
      delete recall.previousRetryFor;
      // The old prompt belongs to its original lesson in pre-ID saves.
      if (!recall.situation) recall.situation = skills[labels.get(recall.skill)][1];
      additions.push({ id, title: lesson.title, subtitle: lesson.objective, chapter, icon,
        adult: false, exercises: [info, lead, verdict, recall] });
    }
  }
  const firstAdult = catalog.courses.findIndex(c => c.adult);
  catalog.courses.splice(firstAdult < 0 ? catalog.courses.length : firstAdult, 0, ...additions);
}
