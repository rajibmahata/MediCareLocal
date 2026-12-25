import React from 'react';
import { Star } from 'lucide-react';
import { Button } from '../../shared/components/Button';
import { card, focusRing } from '../../shared/components/styles';
import { useI18n } from '../../shared/i18n/useI18n';
import { errorText } from '../../shared/query/errorText';
import { Loaded } from '../../shared/query/Loaded';
import type { PublicDoctor } from './data';
import { useReviews } from './hooks';

/** The reviews of a doctor, with the rule about hidden ones. */
export const DoctorReviews: React.FC<{ doctor: PublicDoctor }> = ({ doctor }) => {
  const { t, format } = useI18n();
  const count = doctor.ratingCount ?? 0;
  return (
    <section className={`${card} space-y-3`} aria-labelledby="doctor-reviews">
      <h3 id="doctor-reviews" className="text-lg font-bold">{t('patient.doctor.reviews', { count: format.number(count) })}</h3>
      {count === 0 ? <p>{t('patient.doctor.noReviews')}</p> : <ReviewList doctorSlug={doctor.slug} />}
      <details>
        <summary className={`flex min-h-12 cursor-pointer items-center font-bold text-primary underline ${focusRing}`}>{t('patient.doctor.policy')}</summary>
        <p>{t('patient.doctor.policyHide')} {t('patient.doctor.policyCount')}</p>
      </details>
    </section>
  );
};

const ReviewList: React.FC<{ doctorSlug: string }> = ({ doctorSlug }) => {
  const { t, format } = useI18n();
  const query = useReviews(doctorSlug);
  return (
    <Loaded query={query}>
      {({ pages }) => (
        <>
          {!query.hasNextPage && pages.every((page) => page.items.length === 0) && <p>{t('patient.doctor.allHidden')}</p>}
          <ul className="divide-y divide-outline-variant">
            {pages.flatMap((page) => page.items).map((review) => (
              <li key={review.id} className="space-y-1 py-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="min-w-0 font-bold break-words">{review.author}</span>
                  <span className="flex" role="img" aria-label={t('common.label.stars', { rating: format.number(review.rating) })}>
                    {Array.from({ length: 5 }, (_, i) => (
                      <Star key={i} className={`h-4 w-4 text-status-pending ${i < review.rating ? 'fill-status-pending' : ''}`} aria-hidden="true" />
                    ))}
                  </span>
                </div>
                <p className="text-sm text-on-surface-variant">{format.date(review.createdAt)}</p>
                {review.text && <p className="break-words whitespace-pre-line">{review.text}</p>}
                {review.reply?.text && (
                  <div className="border-l-4 border-primary bg-surface-container-low p-3">
                    <p className="text-sm font-bold">{t('common.label.response')}</p>
                    <p className="break-words whitespace-pre-line">{review.reply.text}</p>
                  </div>
                )}
              </li>
            ))}
          </ul>
          {query.isFetchNextPageError && <p role="alert" className="font-semibold text-status-error-text">{errorText(t, query.error)}</p>}
          {query.hasNextPage && (
            <Button variant="secondary" isBusy={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>{t('patient.doctor.moreReviews')}</Button>
          )}
        </>
      )}
    </Loaded>
  );
};
