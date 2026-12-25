/** What a person looks for. It is kept in the address of the results, so a link and the back button work. */
export interface Search {
  /**
   * A PIN code or the name of an area. "here" is the place of the person. The address says only that it
   * is "here", and never where that is.
   */
  place: { text: string } | 'here' | null;
  filters: Filters;
}

export interface Filters {
  categoryId?: string;
  available?: 'today' | 'week';
  maxFee?: number;
  minRating?: number;
}

export const AVAILABLE = ['today', 'week'] as const;
export const FEES = [200, 300, 500, 1000];
export const RATINGS = [3, 4, 4.5];

export const countFilters = (filters: Filters): number => Object.values(filters).filter((value) => value !== undefined).length;

/** Reads an address. Anything that the filter fields cannot show is left out. */
export function readSearch(address: URLSearchParams): Search {
  const text = address.get('q')?.trim().slice(0, 80);
  const oneOf = <T,>(name: string, choices: readonly T[]) => choices.find((choice) => String(choice) === address.get(name));
  const filters: Filters = {
    categoryId: address.get('categoryId') || undefined,
    available: oneOf('available', AVAILABLE),
    maxFee: oneOf('maxFee', FEES),
    minRating: oneOf('minRating', RATINGS),
  };
  return { place: text ? { text } : address.get('near') === 'me' ? 'here' : null, filters };
}

export function writeSearch({ place, filters }: Search): string {
  const address = new URLSearchParams();
  if (place === 'here') address.set('near', 'me');
  else if (place) address.set('q', place.text);
  for (const name of ['categoryId', 'available', 'maxFee', 'minRating'] as const) {
    if (filters[name] !== undefined) address.set(name, String(filters[name]));
  }
  return address.toString();
}

/** What people type: "700 029" is a PIN code, "70002" is a wrong one, and words are the name of an area. Hindi and Bengali digits count too. */
export function readPlace(typed: string): { text: string; kind: 'pinCode' | 'area' } | 'wrongPin' | 'tooShort' {
  const text = typed.trim().replace(/[०-९০-৯]/g, (digit) => String((digit.charCodeAt(0) - 0x0966) % 0x80));
  const digits = text.replace(/[\s-]/g, '');
  if (/^\d+$/.test(digits)) return /^[1-9]\d{5}$/.test(digits) ? { text: digits, kind: 'pinCode' } : 'wrongPin';
  return text.length >= 2 && /\p{L}/u.test(text) ? { text, kind: 'area' } : 'tooShort';
}
