const INDIA_AHEAD = 5.5 * 60 * 60 * 1000;
const DAY = 24 * 60 * 60 * 1000;

/** The calendar day in India at a moment, such as "2026-12-24". */
export const indiaDay = (moment: string | number = Date.now()): string =>
  new Date(new Date(moment).getTime() + INDIA_AHEAD).toISOString().slice(0, 10);

/** The day some days after a calendar day. */
export const addDays = (day: string, days: number): string =>
  new Date(Date.parse(`${day}T00:00:00Z`) + days * DAY).toISOString().slice(0, 10);

/** 1 is Monday and 7 is Sunday, as in the API. */
export const weekdayOf = (day: string): number => new Date(`${day}T00:00:00Z`).getUTCDay() || 7;

/** True for a real date such as "2026-12-24", and not for "2026-02-30". */
export const isDay = (text: string): boolean => {
  const date = new Date(`${text}T00:00:00Z`);
  return /^\d{4}-\d{2}-\d{2}$/.test(text) && !Number.isNaN(date.getTime()) && date.toISOString().startsWith(text);
};
