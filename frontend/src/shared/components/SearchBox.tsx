import React, { useId } from 'react';
import { Search, X } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { Button } from './Button';
import { focusRing, inputBox } from './styles';

interface SearchBoxProps {
  label: string;
  value: string;
  onChange: (value: string) => void;
  onSearch: () => void;
  placeholder?: string;
  isBusy?: boolean;
  error?: string | null;
}

export const SearchBox: React.FC<SearchBoxProps> = ({ label, value, onChange, onSearch, placeholder, isBusy, error }) => {
  const { t } = useI18n();
  const id = useId();
  return (
    <form
      role="search"
      onSubmit={(e) => {
        e.preventDefault();
        onSearch();
      }}
    >
      <label htmlFor={id} className="mb-1 block text-base font-bold text-on-surface">{label}</label>
      <div className="flex flex-wrap gap-2">
        <div className="relative min-w-0 flex-1 basis-48">
          <input
            id={id}
            type="text"
            inputMode="search"
            enterKeyHint="search"
            autoComplete="off"
            maxLength={80}
            value={value}
            aria-invalid={error ? true : undefined}
            aria-describedby={error ? `${id}-error` : undefined}
            placeholder={placeholder}
            onChange={(e) => onChange(e.target.value)}
            className={`${inputBox} pr-12`}
          />
          {value && (
            <button
              type="button"
              onClick={() => onChange('')}
              aria-label={t('common.action.clear')}
              className={`absolute top-0 right-0 flex h-12 w-12 items-center justify-center rounded-control text-on-surface-variant ${focusRing}`}
            >
              <X className="h-5 w-5" aria-hidden="true" />
            </button>
          )}
        </div>
        <Button type="submit" isBusy={isBusy} icon={<Search className="h-5 w-5 shrink-0" aria-hidden="true" />}>
          {t('ui.search.button')}
        </Button>
      </div>
      {error && <p id={`${id}-error`} role="alert" className="mt-1 text-sm font-semibold text-status-error-text">{error}</p>}
    </form>
  );
};
