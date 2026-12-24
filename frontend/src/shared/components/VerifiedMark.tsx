import React from 'react';
import { BadgeCheck, Clock3 } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';

/** Says in words if we checked the registration of a clinic or a doctor. */
export const VerifiedMark: React.FC<{ isVerified: boolean; of: 'clinic' | 'doctor' }> = ({ isVerified, of }) => {
  const { t } = useI18n();
  if (!isVerified) {
    return (
      <span className="inline-flex items-center gap-1 text-sm font-semibold text-on-surface-variant">
        <Clock3 className="h-4 w-4 shrink-0" aria-hidden="true" />
        {t('common.label.notVerified')}
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1 text-sm font-semibold text-status-verified-text">
      <BadgeCheck className="h-4 w-4 shrink-0" aria-hidden="true" />
      {of === 'clinic' ? t('common.label.verifiedClinic') : t('common.label.verifiedDoctor')}
    </span>
  );
};
