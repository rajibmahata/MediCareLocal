import { safeStorage } from '../../services/safeStorage';
import { isLanguageCode, type LanguageCode, type MessageKey, type MessageParams, type Messages } from './languages';
import en from './locales/en.json';

const STORAGE_KEY = 'app_language';

// English is always there. The others are downloaded only by the people who read them.
const loaders: Record<Exclude<LanguageCode, 'en'>, () => Promise<{ default: Messages }>> = {
  hi: () => import('./locales/hi.json'),
  bn: () => import('./locales/bn.json'),
};

let language: LanguageCode = 'en';
let messages: Messages = en;
let lastRequest = 0;
const listeners = new Set<() => void>();

export const getLanguage = (): LanguageCode => language;

export function subscribeToLanguage(listener: () => void): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

/** Fills the {values} of a text in the language of the moment. In a component, use useI18n instead. */
export function translate(key: MessageKey, params: MessageParams = {}): string {
  return messages[key].replace(/\{(\w+)\}/g, (whole, name: string) => String(params[name] ?? whole));
}

async function show(next: LanguageCode): Promise<boolean> {
  const request = ++lastRequest;
  try {
    const loaded = next === 'en' ? en : (await loaders[next]()).default;
    if (request !== lastRequest) return false; // The person has already chosen another language.
    messages = loaded;
    language = next;
    document.documentElement.lang = next;
    listeners.forEach((listener) => listener());
    return true;
  } catch {
    return false; // No internet and not saved on this device yet: the old language stays.
  }
}

/** The language a person picks by hand. It is remembered on this device and always wins. */
export async function chooseLanguage(next: LanguageCode): Promise<boolean> {
  const shown = await show(next);
  if (shown) safeStorage.setItem(STORAGE_KEY, next);
  return shown;
}

/** The language for a visit: the one picked by hand, else the first one of the browser that the app has. */
export function startingLanguage(browserLanguages: readonly string[] = navigator.languages): LanguageCode {
  const saved = safeStorage.getItem(STORAGE_KEY);
  if (isLanguageCode(saved)) return saved;
  return browserLanguages.map((code) => code.toLowerCase().split('-')[0]).find(isLanguageCode) ?? 'en';
}

export const startLanguage = (): Promise<boolean> => show(startingLanguage());
