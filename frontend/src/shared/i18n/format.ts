import { LANGUAGES, type LanguageCode } from './languages';

const INDIA = 'Asia/Kolkata';

// Digits stay 0-9 in every language, so a number on the screen looks like the one on a ticket,
// a phone and a price board.
const localeOf = (language: LanguageCode) => `${LANGUAGES.find((l) => l.code === language)!.locale}-u-nu-latn`;

/** A calendar day such as "2026-12-24" has no time zone. A moment is shown in Indian time. */
function toDate(value: string | number): { date: Date; timeZone: string } {
  if (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return { date: new Date(`${value}T00:00:00Z`), timeZone: 'UTC' };
  }
  return { date: new Date(value), timeZone: INDIA };
}

export function createFormatters(language: LanguageCode) {
  const locale = localeOf(language);
  const format = (value: string | number, options: Intl.DateTimeFormatOptions) => {
    const { date, timeZone } = toDate(value);
    return Number.isNaN(date.getTime()) ? String(value) : new Intl.DateTimeFormat(locale, { ...options, timeZone }).format(date);
  };
  const number = (value: number, options?: Intl.NumberFormatOptions) => new Intl.NumberFormat(locale, options).format(value);

  return {
    number,
    money: (rupees: number) => number(rupees, { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }),
    rating: (value: number) => number(value, { minimumFractionDigits: 1, maximumFractionDigits: 1 }),
    date: (value: string | number) => format(value, { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' }),
    shortDate: (value: string | number) => format(value, { day: 'numeric', month: 'short' }),
    longWeekday: (value: string | number) => format(value, { weekday: 'long' }),
    weekday: (value: string | number) => format(value, { weekday: 'short' }),
    dateTime: (value: number) =>
      format(value, { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: true }),
    clock: (value: string | number) => format(value, { hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: true }),
    timeOfDay: (moment: string | number) => format(moment, { hour: '2-digit', minute: '2-digit', hour12: true }),
    /** A time on the clock: "09:30 AM", or "09:30" with 24 hours. */
    time: (value: string) => {
      const parts = /^(\d{1,2}):(\d{2})\s*([AP]M)?$/i.exec(value.trim());
      if (!parts) return value;
      const hour = parts[3] ? (Number(parts[1]) % 12) + (parts[3].toUpperCase() === 'PM' ? 12 : 0) : Number(parts[1]);
      return new Intl.DateTimeFormat(locale, { hour: '2-digit', minute: '2-digit', hour12: true, timeZone: 'UTC' }).format(
        Date.UTC(2000, 0, 1, hour, Number(parts[2])),
      );
    },
  };
}
