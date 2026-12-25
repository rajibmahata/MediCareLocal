import React, { useState } from 'react';
import { AlertTriangle, Phone, Stethoscope } from 'lucide-react';
import { suggestSpecialty, type SpecialtySuggestion } from '../../services/specialtyHelper';
import { Button } from '../../shared/components/Button';
import { card, inputBox } from '../../shared/components/styles';
import { localText } from '../../shared/i18n/localText';
import { useI18n } from '../../shared/i18n/useI18n';
import type { Category } from './data';

interface SpecialtyHelperProps {
  /** Empty while they are loading, or when that failed. The warning signs work without them. */
  categories: Category[] | undefined;
  onChoose: (categoryId: string) => void;
}

/** Helps a person pick a kind of doctor. The words stay in this component and are never saved. */
export const SpecialtyHelper: React.FC<SpecialtyHelperProps> = ({ categories, onChoose }) => {
  const { t, language } = useI18n();
  const [text, setText] = useState('');
  const [result, setResult] = useState<SpecialtySuggestion | null>(null);
  const category = categories?.find((c) => c.id === result?.categoryId);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!text.trim()) return;
    setResult(suggestSpecialty(text));
  };

  return (
    <section aria-labelledby="helper-title" className={`${card} space-y-3 text-base`}>
      <h2 id="helper-title" className="flex items-center gap-2 text-lg font-bold">
        <Stethoscope className="h-5 w-5 shrink-0 text-primary" aria-hidden="true" />
        {t('patient.helper.title')}
      </h2>

      <form onSubmit={handleSubmit} className="space-y-2" autoComplete="off">
        <label htmlFor="helper-text" className="block font-semibold">{t('patient.helper.label')}</label>
        <div className="flex flex-wrap gap-2">
          <input
            id="helper-text"
            type="text"
            value={text}
            maxLength={120}
            onChange={(e) => {
              setText(e.target.value);
              setResult(null);
            }}
            placeholder={t('patient.helper.placeholder')}
            aria-describedby="helper-info"
            className={`${inputBox} flex-1 basis-44`}
          />
          <Button type="submit" variant="secondary">{t('patient.helper.button')}</Button>
        </div>
      </form>

      <div role="status" className="space-y-2">
        {result?.urgent && (
          <div className="space-y-2 rounded-card border-2 border-status-error bg-status-error-soft p-3 text-status-error-text">
            <p className="flex items-start gap-2 font-bold">
              <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0" aria-hidden="true" />
              {t('patient.helper.urgent')}
            </p>
            <a
              href="tel:112"
              className="flex min-h-12 items-center justify-center gap-2 rounded-control bg-status-error-text px-4 font-bold text-on-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-status-error-text"
            >
              <Phone className="h-5 w-5" aria-hidden="true" />
              {t('patient.helper.call')}
            </a>
          </div>
        )}
        {result && category && (
          <div className="space-y-2 rounded-card border border-outline-variant bg-surface-container-low p-3">
            <p>{t('patient.helper.result')} <strong>{localText(category.name, language)}</strong></p>
            <Button variant="secondary" onClick={() => onChoose(category.id)}>{t('patient.helper.choose')}</Button>
          </div>
        )}
        {result && !category && !result.urgent && (
          <p className="rounded-card border border-outline-variant bg-surface-container-low p-3">{!categories && result.categoryId ? t('ui.error.help') : t('patient.helper.noMatch')}</p>
        )}
      </div>

      <p id="helper-info" className="text-sm text-on-surface-variant">
        <strong>{t('patient.helper.notAdvice')}</strong> {t('patient.helper.private')}
      </p>
    </section>
  );
};
