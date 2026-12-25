import React, { useState } from 'react';
import { FilterSheet } from '../../shared/components/FilterSheet';
import { SelectField } from '../../shared/components/SelectField';
import { localText } from '../../shared/i18n/localText';
import { useI18n } from '../../shared/i18n/useI18n';
import { useCategories } from './hooks';
import { AVAILABLE, countFilters, FEES, RATINGS, type Filters } from './searchAddress';

/** The filters in a sheet. Nothing changes until the person presses "Show results". */
export const SearchFilters: React.FC<{ filters: Filters; onChange: (filters: Filters) => void }> = ({ filters, onChange }) => {
  const { t, format, language } = useI18n();
  const { data: categories = [] } = useCategories();
  const [draft, setDraft] = useState(filters);
  const change = (part: Filters) => setDraft((now) => ({ ...now, ...part }));
  const any = { value: '', label: t('patient.filter.any') };
  const numberOf = (value: string) => (value ? Number(value) : undefined);

  return (
    <FilterSheet activeCount={countFilters(filters)} onOpen={() => setDraft(filters)} onApply={() => onChange(draft)} onReset={() => setDraft({})}>
      <SelectField
        label={t('patient.filter.specialty')}
        value={draft.categoryId ?? ''}
        onChange={(categoryId) => change({ categoryId: categoryId || undefined })}
        choices={[
          { value: '', label: t('patient.home.allSpecialties') },
          ...categories.map((c) => ({ value: c.id, label: `${c.parentId ? '– ' : ''}${localText(c.name, language)}` })),
        ]}
      />
      <SelectField
        label={t('patient.filter.available')}
        value={draft.available ?? ''}
        onChange={(value) => change({ available: AVAILABLE.find((choice) => choice === value) })}
        choices={[any, { value: 'today', label: t('common.label.today') }, { value: 'week', label: t('patient.filter.week') }]}
      />
      <SelectField
        label={t('patient.filter.fee')}
        value={String(draft.maxFee ?? '')}
        onChange={(value) => change({ maxFee: numberOf(value) })}
        choices={[any, ...FEES.map((fee) => ({ value: String(fee), label: t('patient.filter.feeUpTo', { fee: format.money(fee) }) }))]}
      />
      <SelectField
        label={t('patient.filter.rating')}
        value={String(draft.minRating ?? '')}
        onChange={(value) => change({ minRating: numberOf(value) })}
        choices={[any, ...RATINGS.map((rating) => ({ value: String(rating), label: t('patient.filter.ratingFrom', { rating: format.rating(rating) }) }))]}
      />
    </FilterSheet>
  );
};
