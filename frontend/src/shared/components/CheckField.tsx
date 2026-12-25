import React, { useId } from 'react';
import { focusRing } from './styles';

interface CheckFieldProps {
  label: string;
  checked: boolean;
  onChange: (checked: boolean) => void;
  error?: string;
}

/** A tick box with its text. The whole line can be pressed. */
export const CheckField: React.FC<CheckFieldProps> = ({ label, checked, onChange, error }) => {
  const id = useId();
  return (
    <div>
      <label className="flex min-h-12 cursor-pointer items-center gap-3">
        <input
          type="checkbox"
          checked={checked}
          onChange={(e) => onChange(e.target.checked)}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? id : undefined}
          className={`h-6 w-6 shrink-0 accent-primary ${focusRing}`}
        />
        <span className="min-w-0">{label}</span>
      </label>
      {error && <p id={id} role="alert" className="text-sm font-semibold text-status-error-text">{error}</p>}
    </div>
  );
};
