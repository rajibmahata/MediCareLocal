import type { DoctorCategory } from '../types';

export const DEFAULT_CATEGORIES: DoctorCategory[] = [
  { id: 'cat-gp', name: 'General Physician', description: 'Fever, cough, cold, infections & general health', iconName: 'Stethoscope', specialtyTag: 'General Medicine' },
  { id: 'cat-ped', name: 'Pediatrician', description: 'Child health, immunization & infant development', iconName: 'Baby', specialtyTag: 'Pediatrics' },
  { id: 'cat-cardio', name: 'Cardiologist', description: 'Heart health, hypertension & ECG assessments', iconName: 'HeartPulse', specialtyTag: 'Cardiology' },
  { id: 'cat-derma', name: 'Dermatologist', description: 'Skin, hair & nail care', iconName: 'Sparkles', specialtyTag: 'Dermatology' },
  { id: 'cat-ortho', name: 'Orthopedic', description: 'Joint pains, fractures, spine & bone care', iconName: 'Bone', specialtyTag: 'Orthopedics' },
  { id: 'cat-ent', name: 'ENT Specialist', description: 'Ear, nose, throat, sinusitis & hearing', iconName: 'Ear', specialtyTag: 'ENT' },
  { id: 'cat-gyn', name: 'Gynecologist', description: "Women's wellness, pregnancy & PCOS care", iconName: 'Flower2', specialtyTag: 'Gynecology' },
  { id: 'cat-dent', name: 'Dentist', description: 'Toothache, root canal, cleaning & braces', iconName: 'Smile', specialtyTag: 'Dentistry' },
  { id: 'cat-eye', name: 'Ophthalmologist', description: 'Eye vision check, dry eyes & cataract consult', iconName: 'Eye', specialtyTag: 'Ophthalmology' },
  { id: 'cat-psych', name: 'Psychiatrist', description: 'Stress, anxiety, mood & sleep wellness', iconName: 'Brain', specialtyTag: 'Psychiatry' },
];
