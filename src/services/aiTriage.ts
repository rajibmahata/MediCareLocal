/**
 * Smart Symptom Assistant & Specialty Triage
 * Works offline with instant clinical pattern matching & online with semantic guidance
 */

export interface TriageResult {
  suggestedCategoryId: string;
  categoryName: string;
  confidenceScore: number;
  reasoning: string;
  redFlags?: string[];
}

const SYMPTOM_MAP: { keywords: string[]; categoryId: string; categoryName: string; note: string }[] = [
  {
    keywords: ['chest pain', 'heart', 'palpitation', 'bp', 'blood pressure', 'hypertension', 'ecg', 'cholesterol', 'breathless on walking'],
    categoryId: 'cat-cardio',
    categoryName: 'Cardiologist',
    note: 'Cardiac, vascular and blood pressure health evaluation.',
  },
  {
    keywords: ['baby', 'infant', 'child', 'toddler', 'vaccine', 'vaccination', 'crying', 'milestone', 'pediatric'],
    categoryId: 'cat-ped',
    categoryName: 'Pediatrician',
    note: 'Specialized healthcare for infants, toddlers, and pediatric developmental assessments.',
  },
  {
    keywords: ['skin', 'rash', 'acne', 'itching', 'pimple', 'hairfall', 'dandruff', 'eczema', 'allergy on skin', 'patches'],
    categoryId: 'cat-derma',
    categoryName: 'Dermatologist',
    note: 'Cutaneous, hair, and dermatological care.',
  },
  {
    keywords: ['knee pain', 'joint', 'back pain', 'fracture', 'bone', 'spine', 'shoulder', 'arthritis', 'sprain', 'swelling on ankle'],
    categoryId: 'cat-ortho',
    categoryName: 'Orthopedic',
    note: 'Musculoskeletal, bone, joint, and spinal assessment.',
  },
  {
    keywords: ['ear pain', 'ear discharge', 'hearing', 'throat pain', 'tonsil', 'sinus', 'blocked nose', 'vertigo', 'dizziness'],
    categoryId: 'cat-ent',
    categoryName: 'ENT Specialist',
    note: 'Otorhinolaryngology consultations for ear, nose, throat and sinus passages.',
  },
  {
    keywords: ['period', 'pregnancy', 'pcos', 'menstrual', 'vaginal', 'ovary', 'uterus', 'cramps', 'conceive'],
    categoryId: 'cat-gyn',
    categoryName: 'Gynecologist',
    note: "Women's reproductive health, hormonal balance, and antenatal guidance.",
  },
  {
    keywords: ['tooth', 'toothache', 'gums', 'cavity', 'root canal', 'bleeding gums', 'molar', 'dental'],
    categoryId: 'cat-dent',
    categoryName: 'Dentist',
    note: 'Oral hygiene, tooth restoration, and dental pain relief.',
  },
  {
    keywords: ['eye', 'vision', 'blurry', 'redness in eye', 'watery eyes', 'dry eyes', 'spectacles', 'glasses'],
    categoryId: 'cat-eye',
    categoryName: 'Ophthalmologist',
    note: 'Visual acuity, ocular pressure, and eye health diagnostics.',
  },
  {
    keywords: ['anxiety', 'depression', 'insomnia', 'cant sleep', 'panic', 'stress', 'low mood', 'mental health'],
    categoryId: 'cat-psych',
    categoryName: 'Psychiatrist',
    note: 'Mental wellness, mood stability, and sleep health support.',
  },
  {
    keywords: ['fever', 'cold', 'cough', 'chills', 'weakness', 'vomiting', 'loose motion', 'diarrhea', 'flu', 'headache', 'infection'],
    categoryId: 'cat-gp',
    categoryName: 'General Physician',
    note: 'Common infectious / systemic symptoms are best evaluated first by a family general physician.',
  },
];

export function triageSymptomsOffline(query: string): TriageResult {
  const normalized = query.toLowerCase().trim();

  for (const item of SYMPTOM_MAP) {
    const match = item.keywords.some((k) => normalized.includes(k));
    if (match) {
      return {
        suggestedCategoryId: item.categoryId,
        categoryName: item.categoryName,
        confidenceScore: 0.95,
        reasoning: item.note,
      };
    }
  }

  // Default fallback
  return {
    suggestedCategoryId: 'cat-gp',
    categoryName: 'General Physician',
    confidenceScore: 0.7,
    reasoning: 'For ambiguous or multi-system symptoms, a verified General Physician provides an initial physical exam and referral.',
  };
}
