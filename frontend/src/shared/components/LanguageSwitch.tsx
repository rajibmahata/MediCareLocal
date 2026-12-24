import React, { useState } from 'react';
import { Languages } from 'lucide-react';
import { isLanguageCode, LANGUAGES } from '../i18n/languages';
import { chooseLanguage } from '../i18n/store';
import { useI18n } from '../i18n/useI18n';
import { focusRing } from './styles';

/** Always in sight. The choice is remembered on this device. Each language is written in its own script. */
export const LanguageSwitch: React.FC = () => {
  const { language, t } = useI18n();
  const [hasFailed, setHasFailed] = useState(false);
  return (
    <div>
      <label className="relative inline-flex items-center">
        <span className="sr-only">{t('app.language.label')}</span>
        <Languages className="pointer-events-none absolute left-3 hidden h-5 w-5 text-on-surface-variant min-[360px]:block" aria-hidden="true" />
        <select
          value={language}
          onChange={async (e) => {
            if (isLanguageCode(e.target.value)) setHasFailed(!(await chooseLanguage(e.target.value)));
          }}
          className={`min-h-12 rounded-control border border-outline bg-clinical-white px-2 min-[360px]:pl-10 text-base font-semibold text-on-surface ${focusRing}`}
        >
          {LANGUAGES.map(({ code, name }) => <option key={code} value={code} lang={code}>{name}</option>)}
        </select>
      </label>
      {hasFailed && <p role="alert" className="text-sm font-semibold text-status-error-text">{t('app.language.failed')}</p>}
    </div>
  );
};
