import React, { useId } from 'react';
import { Field } from './TextField';
import { inputBox } from './styles';

export interface Choice {
  value: string;
  label: string;
}

interface SelectFieldProps {
  label: string;
  value: string;
  choices: Choice[];
  onChange: (value: string) => void;
}

/** One choice from a list. The phone shows its own list, which works with every language and screen reader. */
export const SelectField: React.FC<SelectFieldProps> = ({ label, value, choices, onChange }) => {
  const id = useId();
  return (
    <Field id={id} label={label}>
      <select id={id} value={value} onChange={(e) => onChange(e.target.value)} className={inputBox}>
        {choices.map((choice) => (
          <option key={choice.value} value={choice.value}>{choice.label}</option>
        ))}
      </select>
    </Field>
  );
};
