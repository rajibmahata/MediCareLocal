import type en from './locales/en.json';

/** Languages people can choose. Add one here only when a reader of that language has checked its texts. */
export const LANGUAGES = [
  { code: 'en', name: 'English', locale: 'en-IN' },
  { code: 'hi', name: 'हिन्दी', locale: 'hi-IN' },
  { code: 'bn', name: 'বাংলা', locale: 'bn-IN' },
] as const;

export type LanguageCode = (typeof LANGUAGES)[number]['code'];
export type MessageKey = keyof typeof en;
export type Messages = Record<MessageKey, string>;
export type MessageParams = Record<string, string | number>;

export const isLanguageCode = (code: unknown): code is LanguageCode => LANGUAGES.some((l) => l.code === code);
