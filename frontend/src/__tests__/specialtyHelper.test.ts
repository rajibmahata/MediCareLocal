import { readFileSync } from 'node:fs';
import path from 'node:path';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { suggestSpecialty, SPECIALTY } from '../services/specialtyHelper';

describe('specialty helper', () => {
  afterEach(() => vi.restoreAllMocks());

  it.each([
    ['tooth hurts', SPECIALTY.teeth],
    ['Skin rash', SPECIALTY.skin],
    ['my baby has fever', SPECIALTY.children],
    ['बुखार', SPECIALTY.general],
    ['দাঁত', SPECIALTY.teeth],
    ['কান', SPECIALTY.earNoseThroat],
    ['பல் வலி', SPECIALTY.teeth],
    ['చర్మం', SPECIALTY.skin],
    ['गुडघा', SPECIALTY.bones],
  ])('suggests a kind of doctor for "%s"', (text, categoryId) => {
    expect(suggestSpecialty(text).categoryId).toBe(categoryId);
  });

  it('knows the specialties that a new database starts with', () => {
    const starters = readFileSync(path.resolve(__dirname, '../../../backend/src/MediCareLocal.Infrastructure/Mongo/Migrations/StarterCategories.cs'), 'utf8');
    expect(Object.values(SPECIALTY)).toEqual(starters.match(/676a[0-9a-f]{20}/g));
  });

  it('does not find a word inside another word', () => {
    expect(suggestSpecialty('heart').categoryId).toBe(SPECIALTY.heart);
    expect(suggestSpecialty('hello there')).toEqual({ categoryId: null, urgent: false });
  });

  it('marks warning signs as urgent', () => {
    for (const text of ['chest pain', 'cannot  breathe', 'can’t breathe', 'सीने में दर्द', 'বুকে ব্যথা']) {
      expect(suggestSpecialty(text).urgent).toBe(true);
    }
    expect(suggestSpecialty('fever').urgent).toBe(false);
  });

  it('gives no score, sends nothing and saves nothing', () => {
    const send = vi.spyOn(globalThis, 'fetch');
    localStorage.clear();
    expect(Object.keys(suggestSpecialty('fever')).sort()).toEqual(['categoryId', 'urgent']);
    expect(send).not.toHaveBeenCalled();
    expect(localStorage.length).toBe(0);
  });
});
