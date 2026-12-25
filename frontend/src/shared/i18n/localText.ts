import type { Schemas } from '../api/client';
import type { LanguageCode } from './languages';

/** A text that is saved in several languages, such as the name of a specialty. English is always there. */
export const localText = (text: Schemas['LocalText'], language: LanguageCode): string => text[language] || text.en;
