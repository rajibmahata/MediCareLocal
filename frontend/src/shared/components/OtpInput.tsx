import React, { useId } from 'react';
import { useI18n } from '../i18n/useI18n';
import { describedBy, Field } from './TextField';
import { inputBox } from './styles';

export const CODE_LENGTH = 6;

interface OtpInputProps {
  value: string;
  onChange: (code: string) => void;
  error?: string | null;
  disabled?: boolean;
}

/** One field for the whole code, so that pasting, filling in from a message and screen readers work. */
export const OtpInput: React.FC<OtpInputProps> = ({ value, onChange, error, disabled }) => {
  const { t } = useI18n();
  const id = useId();
  return (
    <Field id={id} label={t('auth.code.label')} error={error}>
      <input
        id={id}
        type="text"
        inputMode="numeric"
        autoComplete="one-time-code"
        value={value}
        disabled={disabled}
        onChange={(e) => onChange(e.target.value.replace(/\D/g, '').slice(0, CODE_LENGTH))}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(id, undefined, error)}
        className={`${inputBox} max-w-60 text-center text-heading font-bold tracking-[0.35em] tabular-nums`}
      />
    </Field>
  );
};
