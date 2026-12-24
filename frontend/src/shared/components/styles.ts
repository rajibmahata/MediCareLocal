/** Classes that several shared components use. Every colour is a token from src/index.css. */
export const focusRing = 'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary';

export const card = 'rounded-card border border-outline-variant bg-clinical-white p-4 text-on-surface';

export const inputBox =
  `min-h-12 w-full min-w-0 rounded-control border border-outline bg-clinical-white px-3 text-base text-on-surface ` +
  `placeholder:text-on-surface-variant disabled:bg-surface-container-low aria-invalid:border-status-error ${focusRing}`;

export type Tone = 'good' | 'waiting' | 'bad' | 'held' | 'info' | 'plain';

export const toneClass: Record<Tone, string> = {
  good: 'border-status-verified bg-status-verified-soft text-status-verified-text',
  waiting: 'border-status-pending bg-status-pending-soft text-status-pending-text',
  bad: 'border-status-error bg-status-error-soft text-status-error-text',
  held: 'border-status-held bg-status-held-soft text-status-held-text',
  info: 'border-primary bg-surface-container-low text-primary',
  plain: 'border-outline bg-clinical-white text-on-surface-variant',
};
