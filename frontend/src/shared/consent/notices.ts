import { useQuery } from '@tanstack/react-query';
import { publicApi, read, type Schemas } from '../api/client';
import type { LanguageCode } from '../i18n/languages';
import { translate } from '../i18n/store';
import { useI18n } from '../i18n/useI18n';

export type ConsentNotice = Schemas['ConsentNotice'];

const demoNotices = async (): Promise<ConsentNotice[]> => [
  {
    purpose: 'account_booking',
    version: 'demo',
    locale: 'en',
    title: translate('privacy.purpose.APPOINTMENT_BOOKING'),
    data: translate('privacy.notice.APPOINTMENT_BOOKING'),
    use: '',
    withdraw: '',
    complain: '',
  },
];

export const loadNotices = (): Promise<ConsentNotice[]> =>
  __DEMO__ ? demoNotices() : read(publicApi.GET('/public/consent-notices'));

/** The notice in the chosen language, or in English when that one is not written yet. */
export const findNotice = (notices: ConsentNotice[], purpose: ConsentNotice['purpose'], language: LanguageCode) =>
  notices.find((n) => n.purpose === purpose && n.locale === language) ?? notices.find((n) => n.purpose === purpose && n.locale === 'en');

/** What a person must be able to read before they agree. */
export function useNotice(purpose: ConsentNotice['purpose']) {
  const { language } = useI18n();
  return useQuery({
    queryKey: ['consent-notices', __DEMO__ ? language : 'all'],
    queryFn: loadNotices,
    staleTime: 60 * 60 * 1000,
    select: (notices) => findNotice(notices, purpose, language) ?? null,
  });
}
