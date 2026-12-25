/**
 * Suggests a kind of doctor from a few words. It compares words on the device: nothing is sent,
 * nothing is saved, and it gives no diagnosis and no score.
 */

export interface SpecialtySuggestion {
  /** The category to show, or null when no word matched. */
  categoryId: string | null;
  /** True when the words can mean an emergency. The screen then shows 112 first. */
  urgent: boolean;
}

/** The ids of the specialties that every new database starts with (StarterCategories.cs). */
export const SPECIALTY = {
  general: '676a00000000000000000001',
  children: '676a00000000000000000002',
  heart: '676a00000000000000000003',
  skin: '676a00000000000000000004',
  bones: '676a00000000000000000005',
  earNoseThroat: '676a00000000000000000006',
  women: '676a00000000000000000007',
  teeth: '676a00000000000000000008',
  eyes: '676a00000000000000000009',
  mind: '676a0000000000000000000a',
};

const WARNING_WORDS = [
  'chest pain', 'chest tightness', 'cannot breathe', "can't breathe", 'cant breathe', 'not breathing', 'trouble breathing',
  'difficulty breathing', 'breathless', 'unconscious', 'fainted', 'not waking', 'heavy bleeding', 'bleeding a lot', 'stroke',
  'face drooping', 'slurred speech', 'seizure', 'fits', 'poison', 'poisoning', 'overdose', 'snake bite', 'snakebite',
  'severe burn', 'heart attack', 'suicide', 'suicidal', 'kill myself', 'end my life', 'hurt myself', 'head injury', 'accident',
  'सीने में दर्द', 'सांस नहीं', 'साँस नहीं', 'बेहोश', 'दौरा', 'आत्महत्या',
  'বুকে ব্যথা', 'বুকে ব্যাথা', 'শ্বাসকষ্ট', 'অজ্ঞান', 'খিঁচুনি', 'আত্মহত্যা',
  'மார்பு வலி', 'நெஞ்சு வலி', 'மூச்சு திணறல்', 'மயக்கம்', 'தற்கொலை',
  'ఛాతీ నొప్పి', 'ఊపిరి ఆడటం లేదు', 'స్పృహ', 'ఆత్మహత్య',
  'छातीत दुखणे', 'छातीत दुखत', 'श्वास घेता येत नाही', 'बेशुद्ध', 'आत्महत्या',
];

// The first match wins, so a child with fever is sent to the children's doctor.
const SPECIALTY_WORDS: { categoryId: string; words: string[] }[] = [
  { categoryId: SPECIALTY.children, words: ['baby', 'infant', 'child', 'children', 'kid', 'toddler', 'newborn', 'vaccine', 'vaccination', 'बच्चा', 'बच्चे', 'শিশু', 'বাচ্চা', 'குழந்தை', 'పిల్లలు', 'పాప', 'मूल', 'बाळ'] },
  { categoryId: SPECIALTY.women, words: ['period', 'periods', 'pregnancy', 'pregnant', 'pcos', 'menstrual', 'ovary', 'uterus', 'गर्भ', 'गर्भवती', 'माहवारी', 'গর্ভবতী', 'মাসিক', 'கர்ப்பம்', 'மாதவிடாய்', 'గర్భం', 'గర్భవతి', 'पाळी'] },
  { categoryId: SPECIALTY.teeth, words: ['tooth', 'teeth', 'toothache', 'gum', 'gums', 'cavity', 'braces', 'दांत', 'दाँत', 'দাঁত', 'பல்', 'పన్ను', 'దంతాలు', 'दात'] },
  { categoryId: SPECIALTY.eyes, words: ['eye', 'eyes', 'vision', 'blurry', 'glasses', 'आंख', 'आँख', 'চোখ', 'கண்', 'కన్ను', 'కళ్ళు', 'डोळा', 'डोळे'] },
  { categoryId: SPECIALTY.earNoseThroat, words: ['ear', 'ears', 'hearing', 'throat', 'tonsil', 'tonsils', 'sinus', 'nose', 'कान', 'गला', 'नाक', 'কান', 'গলা', 'নাক', 'காது', 'தொண்டை', 'மூக்கு', 'చెవి', 'గొంతు', 'ముక్కు', 'घसा'] },
  { categoryId: SPECIALTY.skin, words: ['skin', 'rash', 'acne', 'itching', 'itchy', 'pimple', 'pimples', 'hair fall', 'hairfall', 'dandruff', 'eczema', 'त्वचा', 'खुजली', 'ত্বক', 'চুলকানি', 'தோல்', 'அரிப்பு', 'చర్మం', 'దురద', 'खाज'] },
  { categoryId: SPECIALTY.bones, words: ['knee', 'joint', 'joints', 'back pain', 'fracture', 'bone', 'bones', 'spine', 'shoulder', 'sprain', 'ankle', 'घुटना', 'घुटने', 'कमर', 'हड्डी', 'হাঁটু', 'কোমর', 'হাড়', 'முழங்கால்', 'முதுகு', 'எலும்பு', 'మోకాలు', 'నడుము', 'ఎముక', 'गुडघा', 'गुडघे', 'हाड'] },
  { categoryId: SPECIALTY.heart, words: ['heart', 'palpitation', 'palpitations', 'blood pressure', 'bp', 'cholesterol', 'दिल', 'हृदय', 'হার্ট', 'হৃদয়', 'இதயம்', 'గుండె'] },
  { categoryId: SPECIALTY.mind, words: ['anxiety', 'depression', 'insomnia', 'cannot sleep', "can't sleep", 'cant sleep', 'panic', 'stress', 'low mood', 'तनाव', 'चिंता', 'উদ্বেগ', 'মানসিক চাপ', 'கவலை', 'மன அழுத்தம்', 'ఆందోళన', 'ఒత్తిడి', 'ताण'] },
  { categoryId: SPECIALTY.general, words: ['fever', 'cold', 'cough', 'chills', 'weakness', 'vomiting', 'loose motion', 'diarrhea', 'diarrhoea', 'flu', 'headache', 'infection', 'बुखार', 'खांसी', 'सर्दी', 'জ্বর', 'কাশি', 'সর্দি', 'காய்ச்சல்', 'இருமல்', 'சளி', 'జ్వరం', 'దగ్గు', 'జలుబు', 'ताप', 'खोकला'] },
];

/** True when the text has the word on its own, so "ear" is not found in "heart". */
function hasWord(text: string, word: string): boolean {
  let from = text.indexOf(word);
  while (from !== -1) {
    const before = text.slice(0, from).at(-1) ?? ' ';
    const after = text.slice(from + word.length).at(0) ?? ' ';
    const isLetter = /[\p{L}\p{M}\p{N}]/u;
    // Indian scripts add endings to a word, so only the start has to match there.
    const endsHere = /[^\x00-\x7F]/.test(word) || !isLetter.test(after);
    if (!isLetter.test(before) && endsHere) return true;
    from = text.indexOf(word, from + 1);
  }
  return false;
}

export function suggestSpecialty(input: string): SpecialtySuggestion {
  const text = input.toLowerCase().replace(/’/g, "'").replace(/\s+/g, ' ').trim();
  return {
    categoryId: SPECIALTY_WORDS.find(({ words }) => words.some((word) => hasWord(text, word)))?.categoryId ?? null,
    urgent: WARNING_WORDS.some((word) => hasWord(text, word)),
  };
}
