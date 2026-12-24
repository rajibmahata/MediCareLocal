import { afterEach, describe, expect, it, vi } from 'vitest';
import { DEFAULT_CATEGORIES } from '../services/categories';
import { suggestSpecialty } from '../services/specialtyHelper';

describe('specialty helper', () => {
  afterEach(() => vi.restoreAllMocks());

  it.each([
    ['tooth hurts', 'cat-dent'],
    ['Skin rash', 'cat-derma'],
    ['my baby has fever', 'cat-ped'],
    ['बुखार', 'cat-gp'],
    ['দাঁত', 'cat-dent'],
    ['কান', 'cat-ent'],
    ['பல் வலி', 'cat-dent'],
    ['చర్మం', 'cat-derma'],
    ['गुडघा', 'cat-ortho'],
  ])('suggests a kind of doctor for "%s"', (text, categoryId) => {
    expect(suggestSpecialty(text).categoryId).toBe(categoryId);
    expect(DEFAULT_CATEGORIES.some((c) => c.id === categoryId)).toBe(true);
  });

  it('does not find a word inside another word', () => {
    expect(suggestSpecialty('heart').categoryId).toBe('cat-cardio');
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
