import React from 'react';
import { LoaderCircle } from 'lucide-react';
import { focusRing } from './styles';

interface ButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  /** One primary button for each screen. */
  variant?: 'primary' | 'secondary' | 'danger' | 'quiet';
  /** Shows that the work is going on and stops a second press. */
  isBusy?: boolean;
  icon?: React.ReactNode;
}

const variants = {
  primary: 'border-primary bg-primary text-on-primary hover:bg-primary-hover',
  secondary: 'border-primary bg-clinical-white text-primary hover:bg-surface-container-low',
  danger: 'border-status-error-text bg-status-error-text text-on-primary hover:brightness-90',
  quiet: 'border-transparent bg-transparent text-primary underline hover:bg-surface-container-low',
};

export const Button: React.FC<ButtonProps> = ({ variant = 'primary', isBusy = false, icon, className = '', disabled, children, ...rest }) => (
  <button
    type="button"
    {...rest}
    disabled={disabled || isBusy}
    aria-busy={isBusy || undefined}
    className={`inline-flex min-h-12 min-w-12 items-center justify-center gap-2 rounded-control border px-4 py-2 text-base font-bold disabled:cursor-not-allowed disabled:border-outline disabled:bg-surface-container disabled:text-on-surface-variant disabled:no-underline ${variants[variant]} ${focusRing} ${className}`}
  >
    {isBusy ? <LoaderCircle className="h-5 w-5 shrink-0 motion-safe:animate-spin" aria-hidden="true" /> : icon}
    {children}
  </button>
);
