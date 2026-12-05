const guideArt = {
  preparedness: 'item-emergency-bag',
  quake: 'item-drop-cover-hold',
  evacuation: 'sequence-safe-exit',
  communication: 'item-radio',
  supplies: 'item-water',
  home: 'item-secure-shelf',
  workplace: 'item-map',
  vehicle: 'item-parked-car',
  utility: 'item-report-gas',
  firstAid: 'item-first-aid',
  community: 'item-meet-family',
};

const courseArt = {
  'child-2': 'item-secure-shelf', 'child-8': 'item-parked-car', 'child-10': 'sequence-safe-exit',
  'child-19': 'item-stay-away',
  'adult-0': 'item-secure-shelf', 'adult-1': 'field-house', 'adult-3': 'item-tablet',
  'adult-7': 'item-parked-car', 'adult-8': 'item-map', 'adult-9': 'item-protect-head',
  'adult-10': 'field-house', 'adult-12': 'field-house', 'adult-14': 'item-report-gas',
  'adult-16': 'item-tablet', 'adult-19': 'item-first-aid', 'adult-21': 'item-first-aid',
  'adult-23': 'item-map', 'adult-25': 'item-whistle',
};

const choiceArt = {
  'Kapıya doğru koşarım': 'item-run-door',
  'Duvara sabitleriz': 'item-secure-shelf',
  'Zıplarım': 'item-jump-inside',
  'Açık bir alana geç': 'quiz-open-area',
  'Binanın dibine sığın': 'quiz-beside-building',
  'Merdiveni kullanırım': 'item-walk-stairs',
  'Panikle dışarı koşarım': 'item-run-door',
};

export function applyAppIllustrations(catalog, itemFiles, choiceFiles) {
  if (!catalog.art.some(entry => entry.key === 'fire-engine'))
    catalog.art.push({ key: 'fire-engine', resource: 'LearningApp/JourneyArt/engine' });
  if (!catalog.art.some(entry => entry.key === 'field-house'))
    catalog.art.push({ key: 'field-house', resource: 'LearningApp/JourneyArt/house' });
  for (const key of ['item-run-door', 'item-parked-car', 'item-secure-shelf', 'item-walk-stairs']) {
    if (!catalog.art.some(entry => entry.key === key)) catalog.art.push({ key, resource: '' });
  }
  for (const entry of catalog.art) {
    if (itemFiles.has(entry.key)) entry.resource = 'LearningApp/FieldItems/' + entry.key;
    else if (entry.key.startsWith('item-') && choiceFiles.has(entry.key.slice(5)))
      entry.resource = 'LearningApp/FieldChoices/' + entry.key.slice(5);
    else if (entry.key === 'item-emergency-bag-open') entry.resource = 'LearningApp/SourceSkin/bag-interior';
  }
  for (const guide of catalog.guides) {
    if (guide.adult && guideArt[guide.iconType]) guide.iconKey = guideArt[guide.iconType];
  }
  for (const course of catalog.courses) {
    if (courseArt[course.id]) course.icon = courseArt[course.id];
    for (const exercise of course.exercises) {
      for (const choice of exercise.choices) {
        if (choiceArt[choice.label]) choice.icon = choiceArt[choice.label];
      }
    }
  }
}
