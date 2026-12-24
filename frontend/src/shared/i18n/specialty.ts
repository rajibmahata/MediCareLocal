import type { MessageKey } from './languages';
import en from './locales/en.json';
import { translate } from './store';

const isMessageKey = (key: string): key is MessageKey => key in en;

/** The name of a specialty in the chosen language, or the saved name for one that an admin added. */
export function specialtyName(category: { id: string; name: string }): string {
  const key = `specialty.${category.id}.name`;
  return isMessageKey(key) ? translate(key) : category.name;
}

export function specialtyAbout(category: { id: string; description: string }): string {
  const key = `specialty.${category.id}.about`;
  return isMessageKey(key) ? translate(key) : category.description;
}
