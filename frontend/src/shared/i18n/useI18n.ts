import { useMemo, useSyncExternalStore } from 'react';
import { createFormatters } from './format';
import { getLanguage, subscribeToLanguage, translate } from './store';

/** Texts, dates and numbers in the chosen language. The screen is drawn again when the language changes. */
export function useI18n() {
  const language = useSyncExternalStore(subscribeToLanguage, getLanguage);
  return useMemo(() => ({ language, t: translate, format: createFormatters(language) }), [language]);
}

export type Translate = typeof translate;
