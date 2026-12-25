import { demoAccount } from '../../demo/demoAccount';
import { read, type Schemas } from '../../shared/api/client';
import { findNotice, loadNotices } from '../../shared/consent/notices';
import type { LanguageCode } from '../../shared/i18n/languages';
import { notConnected } from '../../shared/query/notConnected';
import { api } from '../../shared/session/session';

export interface Profile {
  name: string;
  phone: string;
  email: string;
}

/** One thing the person agreed to, with the words of the notice. */
export interface ConsentItem {
  purpose: string;
  title: string;
  text: string;
  version: string;
  isActive: boolean;
  grantedAt: string | number;
  /** What happens after withdrawing, when that ends the account. The person must confirm it first. */
  closesAccount?: string;
}

/** Name, phone, email and the rights of the person over their data. */
export interface AccountData {
  getProfile: () => Promise<Profile>;
  updateProfile: (changes: Pick<Profile, 'name' | 'email'>) => Promise<void>;
  exportData: () => Promise<unknown>;
  /** Gives the number of bookings from which the personal details were removed. */
  eraseData: () => Promise<number>;
}

export interface ConsentData {
  list: (language: LanguageCode) => Promise<ConsentItem[]>;
  set: (change: { purpose: string; granted: boolean; language: LanguageCode }) => Promise<void>;
}

type Purpose = Schemas['ConsentPurpose'];

const apiConsents: ConsentData = {
  async list(language) {
    const [consents, notices] = await Promise.all([read(api.GET('/me/consents')), loadNotices()]);
    return consents.map((consent) => {
      const notice = findNotice(notices, consent.purpose, language);
      return {
        purpose: consent.purpose,
        title: notice?.title ?? consent.purpose,
        text: [notice?.data, notice?.use].filter(Boolean).join(' '),
        version: consent.noticeVersion,
        isActive: consent.granted,
        grantedAt: consent.grantedAt ?? '',
        closesAccount: consent.purpose === 'account_booking' ? notice?.withdraw : undefined,
      };
    });
  },
  async set({ purpose, granted, language }) {
    const notice = findNotice(await loadNotices(), purpose as Purpose, language);
    await read(
      api.PUT('/me/consents/{purpose}', {
        params: { path: { purpose: purpose as Purpose } },
        body: { granted, noticeVersion: notice?.version ?? '', locale: notice?.locale },
      }),
    );
  },
};

export const accountData: AccountData = __DEMO__ ? demoAccount : notConnected('UI-07');
export const consentData: ConsentData = __DEMO__ ? demoAccount.consents : apiConsents;
