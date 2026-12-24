import React from 'react';
import { CircleAlert, SearchX, WifiOff, type LucideIcon } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { Button } from './Button';

interface EmptyStateProps {
  title: string;
  /** What the person can do next. */
  text: string;
  icon?: LucideIcon;
  action?: { label: string; onPress: () => void };
}

export const EmptyState: React.FC<EmptyStateProps> = ({ title, text, icon: Icon = SearchX, action }) => (
  <div className="flex flex-col items-center gap-2 rounded-card border border-outline-variant bg-clinical-white p-6 text-center text-on-surface">
    <Icon className="h-8 w-8 text-on-surface-variant" aria-hidden="true" />
    <p className="text-lg font-bold">{title}</p>
    <p className="text-base text-on-surface-variant">{text}</p>
    {action && <Button className="mt-2" onClick={action.onPress}>{action.label}</Button>}
  </div>
);

/** Something could not be loaded, and the person can try again. */
export const ErrorState: React.FC<{ onRetry: () => void }> = ({ onRetry }) => {
  const { t } = useI18n();
  return (
    <div role="alert">
      <EmptyState
        icon={CircleAlert}
        title={t('ui.error.title')}
        text={t('ui.error.help')}
        action={{ label: t('common.action.retry'), onPress: onRetry }}
      />
    </div>
  );
};

export const OfflineState: React.FC = () => {
  const { t } = useI18n();
  return <EmptyState icon={WifiOff} title={t('ui.offline.title')} text={t('ui.offline.help')} />;
};

/** Grey shapes in the place of cards that are still loading. */
export const LoadingCards: React.FC<{ count?: number }> = ({ count = 1 }) => {
  const { t } = useI18n();
  return (
    <div role="status" className="space-y-4">
      <span className="sr-only">{t('common.label.loading')}</span>
      {Array.from({ length: count }, (_, i) => (
        <div key={i} aria-hidden="true" className="flex gap-3 rounded-card border border-outline-variant bg-clinical-white p-4 motion-safe:animate-pulse">
          <div className="h-12 w-12 shrink-0 rounded-card bg-surface-container-high" />
          <div className="flex-1 space-y-3 py-1">
            <div className="h-4 w-3/4 rounded bg-surface-container-high" />
            <div className="h-4 w-1/2 rounded bg-surface-container-high" />
            <div className="h-4 w-2/3 rounded bg-surface-container-high" />
          </div>
        </div>
      ))}
    </div>
  );
};
