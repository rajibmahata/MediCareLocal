import React, { useId } from 'react';
import { CircleAlert } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { inputBox } from './styles';

interface FieldProps {
  id: string;
  label: string;
  hint?: string;
  error?: string | null;
  isOptional?: boolean;
  children: React.ReactNode;
}

/** The id list for aria-describedby of an input inside a Field. */
export const describedBy = (id: string, hint?: string, error?: string | null) =>
  [hint && `${id}-hint`, error && `${id}-error`].filter(Boolean).join(' ') || undefined;

/** Label, hint and error around one input. */
export const Field: React.FC<FieldProps> = ({ id, label, hint, error, isOptional, children }) => {
  const { t } = useI18n();
  return (
    <div className="min-w-0 text-on-surface">
      <label htmlFor={id} className="mb-1 block text-base font-bold">
        {label}
        {isOptional && <span className="font-normal text-on-surface-variant"> ({t('ui.field.optional')})</span>}
      </label>
      {hint && <p id={`${id}-hint`} className="mb-1 text-sm text-on-surface-variant">{hint}</p>}
      {children}
      {error && (
        <p id={`${id}-error`} role="alert" className="mt-1 flex items-start gap-1 text-sm font-semibold text-status-error-text">
          <CircleAlert className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />
          <span>{error}</span>
        </p>
      )}
    </div>
  );
};

interface TextFieldProps extends Omit<React.InputHTMLAttributes<HTMLInputElement>, 'onChange' | 'value' | 'id'> {
  label: string;
  value: string;
  onChange: (value: string) => void;
  hint?: string;
  error?: string | null;
  isOptional?: boolean;
}

export const TextField: React.FC<TextFieldProps> = ({ label, value, onChange, hint, error, isOptional, className = '', ...rest }) => {
  const id = useId();
  return (
    <Field id={id} label={label} hint={hint} error={error} isOptional={isOptional}>
      <input
        type="text"
        {...rest}
        id={id}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(id, hint, error)}
        className={`${inputBox} ${className}`}
      />
    </Field>
  );
};
