import type { AccountData, ConsentData } from '../features/account/data';
import { authService } from '../services/authService';
import { dbService } from '../services/db';
import { translate } from '../shared/i18n/store';
import type { ConsentPurpose } from '../types';
import { currentPerson } from './currentPerson';

const consents: ConsentData = {
  async list() {
    const saved = await dbService.getConsentsBySubject(currentPerson().id);
    // Agreeing again adds a record, so only the newest one of each purpose counts.
    const newest = new Map(saved.sort((a, b) => a.grantedAt - b.grantedAt).map((consent) => [consent.purpose, consent]));
    return [...newest.values()].map((consent) => ({
      purpose: consent.purpose,
      title: translate(`privacy.purpose.${consent.purpose}`),
      text: translate(`privacy.notice.${consent.purpose}`),
      version: consent.version,
      isActive: !consent.withdrawnAt,
      grantedAt: consent.grantedAt,
    }));
  },
  async set({ purpose, granted }) {
    const { id } = currentPerson();
    if (granted) {
      await dbService.grantConsent(id, purpose as ConsentPurpose);
      return;
    }
    const active = (await dbService.getConsentsBySubject(id)).filter((c) => c.purpose === purpose && !c.withdrawnAt);
    for (const consent of active) await dbService.withdrawConsent(consent.id, id);
  },
};

export const demoAccount: AccountData & { consents: ConsentData } = {
  consents,
  async getProfile() {
    const { name, phone, email } = currentPerson();
    return { name, phone, email };
  },
  async updateProfile(changes) {
    authService.updateCurrentUser(changes);
  },
  exportData: async () => dbService.exportAllUserData(currentPerson().phone),
  async eraseData() {
    const { id, name, phone, email } = currentPerson();
    await dbService.submitDataRequest({ subjectId: id, subjectName: name, subjectPhone: phone, subjectEmail: email, type: 'erase' });
    return (await dbService.eraseUserData(phone)).erasedRecordsCount;
  },
};
