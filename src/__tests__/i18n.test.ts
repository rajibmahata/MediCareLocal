import { describe, it, expect } from 'vitest';
import { TRANSLATIONS, SUPPORTED_LANGUAGES, TranslationDict } from '../services/i18n';

describe('Localization & Multilingual Integrity (i18n)', () => {
  const referenceKeys = Object.keys(TRANSLATIONS['en']) as (keyof TranslationDict)[];

  it('should support all 6 required Indian languages', () => {
    const codes = SUPPORTED_LANGUAGES.map((l) => l.code);
    expect(codes).toContain('en');
    expect(codes).toContain('hi');
    expect(codes).toContain('bn');
    expect(codes).toContain('ta');
    expect(codes).toContain('te');
    expect(codes).toContain('mr');
    expect(SUPPORTED_LANGUAGES.length).toBe(6);
  });

  SUPPORTED_LANGUAGES.forEach((lang) => {
    describe(`Language: ${lang.label} (${lang.code})`, () => {
      it(`should have complete dictionary parity with English reference (${referenceKeys.length} keys)`, () => {
        const dict = TRANSLATIONS[lang.code];
        expect(dict).toBeDefined();

        const missingKeys: string[] = [];
        const emptyKeys: string[] = [];

        referenceKeys.forEach((key) => {
          if (dict[key] === undefined || dict[key] === null) {
            missingKeys.push(String(key));
          } else if (typeof dict[key] === 'string' && (dict[key] as string).trim() === '') {
            emptyKeys.push(String(key));
          }
        });

        expect(missingKeys).toEqual([]);
        expect(emptyKeys).toEqual([]);
      });
    });
  });
});
