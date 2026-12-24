import { describe, it, expect } from 'vitest';
import { triageSymptomsOffline } from '../services/aiTriage';

describe('AI & Offline Clinical Triage Engine', () => {
  it('should triage cardiac symptoms to Cardiologist', () => {
    const res = triageSymptomsOffline('Having severe chest pain and high blood pressure with palpitations');
    expect(res.suggestedCategoryId).toBe('cat-cardio');
    expect(res.categoryName).toBe('Cardiologist');
    expect(res.confidenceScore).toBeGreaterThanOrEqual(0.9);
  });

  it('should triage pediatric queries to Pediatrician', () => {
    const res = triageSymptomsOffline('My 2 year old toddler baby is crying with high fever and missed vaccine');
    expect(res.suggestedCategoryId).toBe('cat-ped');
    expect(res.categoryName).toBe('Pediatrician');
  });

  it('should triage skin and rash complaints to Dermatologist', () => {
    const res = triageSymptomsOffline('Severe skin itching, acne pimples, and red patches on neck');
    expect(res.suggestedCategoryId).toBe('cat-derma');
    expect(res.categoryName).toBe('Dermatologist');
  });

  it('should triage orthopedic joint pain to Orthopedic', () => {
    const res = triageSymptomsOffline('Extreme knee pain, back pain, and ankle swelling after a sprain');
    expect(res.suggestedCategoryId).toBe('cat-ortho');
    expect(res.categoryName).toBe('Orthopedic');
  });

  it('should triage dental issues to Dentist', () => {
    const res = triageSymptomsOffline('Severe toothache and bleeding gums with cavity');
    expect(res.suggestedCategoryId).toBe('cat-dent');
    expect(res.categoryName).toBe('Dentist');
  });

  it('should gracefully fallback to General Physician for general or ambiguous symptoms', () => {
    const res = triageSymptomsOffline('Feeling uncharacteristically tired and uneasy today');
    expect(res.suggestedCategoryId).toBe('cat-gp');
    expect(res.categoryName).toBe('General Physician');
  });
});
