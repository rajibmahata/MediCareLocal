import React from 'react';
import { Star } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';

interface RatingSummaryProps {
  /** Empty when nobody has given one. */
  rating: number | null | undefined;
  /** All reviews, with the hidden ones. */
  count: number;
  hiddenCount?: number;
}

export const RatingSummary: React.FC<RatingSummaryProps> = ({ rating, count, hiddenCount = 0 }) => {
  const { t, format } = useI18n();
  if (count === 0 || rating == null) return <p className="text-sm text-on-surface-variant">{t('ui.rating.none')}</p>;
  return (
    <p className="flex flex-wrap items-center gap-x-2 text-sm text-on-surface">
      <span className="inline-flex items-center gap-1 font-bold">
        <Star className="h-4 w-4 shrink-0 fill-status-pending text-status-pending" aria-hidden="true" />
        {t('ui.rating.value', { rating: format.rating(rating), count: format.number(count) })}
      </span>
      {hiddenCount > 0 && <span className="text-on-surface-variant">{t('ui.rating.hidden', { count: format.number(hiddenCount) })}</span>}
    </p>
  );
};
