type Texts = Record<string, string>;

const paramsOf = (text: string) => [...new Set(text.match(/\{\w+\}/g) ?? [])].sort().join(' ');

/**
 * Compares every language with English and lists what is wrong: a missing, empty or unknown key,
 * or a text without the same {values}. The build stops when this list is not empty.
 */
export function findMessageProblems(english: Texts, others: Record<string, Texts>): string[] {
  return Object.entries({ en: english, ...others }).flatMap(([language, texts]) => [
    ...Object.entries(english).flatMap(([key, text]) => {
      if (!texts[key]?.trim()) return [`${language}: "${key}" is missing`];
      if (paramsOf(texts[key]) !== paramsOf(text)) return [`${language}: "${key}" must use the values ${paramsOf(text) || '(none)'}`];
      return [];
    }),
    ...Object.keys(texts).filter((key) => !(key in english)).map((key) => `${language}: "${key}" is not in English`),
  ]);
}
