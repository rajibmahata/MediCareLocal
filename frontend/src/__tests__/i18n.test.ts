import { act, createElement } from 'react';
import { createRoot } from 'react-dom/client';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { LanguageSwitch } from '../shared/components/LanguageSwitch';
import { findMessageProblems } from '../shared/i18n/checkMessages';
import { createFormatters } from '../shared/i18n/format';
import bn from '../shared/i18n/locales/bn.json';
import en from '../shared/i18n/locales/en.json';
import hi from '../shared/i18n/locales/hi.json';
import { chooseLanguage, getLanguage, startingLanguage, startLanguage, translate } from '../shared/i18n/store';

vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
afterEach(() => chooseLanguage('en'));

describe('texts (QA-I18N-01)', () => {
  it('has every text with the same values in Hindi and Bengali', () => {
    expect(findMessageProblems(en, { hi, bn })).toEqual([]);
  });

  it('finds a missing text, an empty text, an unknown key and a lost value', () => {
    const english = { a: 'Yes', b: 'No', c: '{count} days' };
    expect(findMessageProblems(english, { hi: { b: ' ', c: 'दिन', d: 'x' } })).toEqual([
      'hi: "a" is missing',
      'hi: "b" is missing',
      'hi: "c" must use the values {count}',
      'hi: "d" is not in English',
    ]);
  });

  it('leaves only the names of products in English', () => {
    const names = ['app.install.androidName', 'app.install.iphoneName', 'app.messages.channelWHATSAPP', 'patient.doctor.instagram', 'patient.doctor.linkedin', 'patient.doctor.twitter'];
    const stillEnglish = (texts: Record<string, string>) =>
      Object.entries(en).filter(([key, text]) => texts[key] === text && /[a-z]{4}/.test(text.replace(/\{\w+\}/g, ''))).map(([key]) => key);
    expect(stillEnglish(hi)).toEqual(names);
    expect(stillEnglish(bn)).toEqual(names);
  });
});

describe('digits', () => {
  it('are 0-9 in the texts too, as in every number and time the app shows', () => {
    expect([...Object.values(hi), ...Object.values(bn)].filter((text) => /[०-९০-৯]/.test(text))).toEqual([]);
  });
});

describe('language choice (QA-I18N-02)', () => {
  it('starts with the first language of the browser that the app has', () => {
    expect(startingLanguage(['ta-IN', 'bn-IN', 'hi'])).toBe('bn');
    expect(startingLanguage(['fr-FR'])).toBe('en');
  });

  it('keeps a language chosen by hand over the one of the browser', async () => {
    await chooseLanguage('hi');
    expect(startingLanguage(['bn-IN'])).toBe('hi');
    await startLanguage();
    expect(getLanguage()).toBe('hi');
    expect(document.documentElement.lang).toBe('hi');
    expect(translate('common.action.back')).toBe(hi['common.action.back']);
  });

  it('shows the last choice when two are made quickly', async () => {
    const first = chooseLanguage('bn');
    const second = chooseLanguage('hi');
    expect(await first).toBe(false);
    expect(await second).toBe(true);
    expect(startingLanguage(['en'])).toBe('hi');
  });

  it('changes the screen from the language switch', async () => {
    const page = document.body.appendChild(document.createElement('div'));
    const root = createRoot(page);
    await act(async () => root.render(createElement(LanguageSwitch)));
    const select = page.querySelector('select')!;
    await act(async () => {
      Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value')!.set!.call(select, 'bn');
      select.dispatchEvent(new Event('change', { bubbles: true }));
      await vi.waitFor(() => expect(getLanguage()).toBe('bn'));
    });
    expect(page.querySelector('label')?.textContent).toContain(bn['app.language.label']);
    await act(async () => root.unmount());
    page.remove();
  });
});

describe('dates and numbers', () => {
  it('uses Indian time and grouping, with the same digits in every language', () => {
    const midnightInIndia = Date.UTC(2026, 11, 23, 18, 30);
    expect(createFormatters('en').shortDate(midnightInIndia)).toBe('24 Dec');
    expect(createFormatters('en').number(125000)).toBe('1,25,000');
    for (const language of ['en', 'hi', 'bn'] as const) {
      const format = createFormatters(language);
      expect(format.money(800)).toBe('₹800');
      expect(format.time('04:30 PM')).toContain('04:30');
      expect(format.shortDate('2026-12-24')).toContain('24');
    }
  });

  it('shows a value it cannot read as it is', () => {
    expect(createFormatters('hi').time('soon')).toBe('soon');
    expect(createFormatters('hi').shortDate('soon')).toBe('soon');
  });
});
