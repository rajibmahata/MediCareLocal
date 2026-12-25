export interface Notice {
  text: string;
  tone: 'good' | 'bad' | 'info';
}

let notice: Notice | null = null;
const listeners = new Set<() => void>();

/** Shows one short message over the screen. A new one takes the place of the old one. */
export function showNotice(next: Notice | null): void {
  notice = next;
  listeners.forEach((listener) => listener());
}

export const getNotice = (): Notice | null => notice;

export function subscribeToNotice(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
