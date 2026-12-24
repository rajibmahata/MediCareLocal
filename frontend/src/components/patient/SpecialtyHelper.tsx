import React, { useState } from 'react';
import { AlertTriangle, Phone, Stethoscope } from 'lucide-react';
import type { DoctorCategory } from '../../types';
import { suggestSpecialty, type SpecialtySuggestion } from '../../services/specialtyHelper';
import { specialtyName } from '../../shared/i18n/specialty';
import { useI18n } from '../../shared/i18n/useI18n';

interface SpecialtyHelperProps {
  categories: DoctorCategory[];
  onSuggest: (categoryId: string) => void;
}

/** Helps a person pick a kind of doctor. The words stay in this component and are never saved. */
export const SpecialtyHelper: React.FC<SpecialtyHelperProps> = ({ categories, onSuggest }) => {
  const { t } = useI18n();
  const [text, setText] = useState('');
  const [result, setResult] = useState<SpecialtySuggestion | null>(null);
  const category = categories.find((c) => c.id === result?.categoryId);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!text.trim()) return;
    const suggestion = suggestSpecialty(text);
    setResult(suggestion);
    if (suggestion.categoryId) onSuggest(suggestion.categoryId);
  };

  return (
    <section aria-labelledby="helper-title" className="space-y-3 rounded-3xl border border-teal-100 bg-white p-4 text-sm text-slate-800 shadow-xs">
      <h2 id="helper-title" className="flex items-center gap-2 text-base font-bold">
        <Stethoscope className="h-5 w-5 shrink-0 text-teal-700" aria-hidden="true" />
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
            className="min-h-12 min-w-0 flex-1 basis-44 rounded-2xl border border-slate-400 bg-white px-3 text-base focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-teal-700"
          />
          <button
            type="submit"
            className="min-h-12 rounded-2xl bg-teal-700 px-4 font-bold text-white hover:bg-teal-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-teal-700"
          >
            {t('patient.helper.button')}
          </button>
        </div>
      </form>

      <div role="status" className="space-y-2">
        {result?.urgent && (
          <div className="space-y-2 rounded-2xl border-2 border-rose-700 bg-rose-50 p-3 text-rose-900">
            <p className="flex items-start gap-2 font-bold">
              <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0" aria-hidden="true" />
              {t('patient.helper.urgent')}
            </p>
            <a
              href="tel:112"
              className="flex min-h-12 items-center justify-center gap-2 rounded-2xl bg-rose-700 px-4 font-bold text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-rose-700"
            >
              <Phone className="h-5 w-5" aria-hidden="true" />
              {t('patient.helper.call')}
            </a>
          </div>
        )}
        {result && category && (
          <p className="rounded-2xl border border-teal-200 bg-teal-50 p-3">
            {t('patient.helper.result')} <strong>{specialtyName(category)}</strong>
          </p>
        )}
        {result && !category && !result.urgent && (
          <p className="rounded-2xl border border-slate-200 bg-slate-50 p-3">{t('patient.helper.noMatch')}</p>
        )}
      </div>

      <p id="helper-info" className="text-slate-600">
        <strong>{t('patient.helper.notAdvice')}</strong> {t('patient.helper.private')}
      </p>
    </section>
  );
};
