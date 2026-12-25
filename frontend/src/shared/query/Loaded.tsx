import React from 'react';
import type { UseQueryResult } from '@tanstack/react-query';
import { Hourglass } from 'lucide-react';
import { hasCode } from '../api/errors';
import { EmptyState, ErrorState, LoadingCards, OfflineState } from '../components/ScreenState';
import { useI18n } from '../i18n/useI18n';

interface LoadedProps<T> {
  query: Pick<UseQueryResult<T>, 'data' | 'isPending' | 'error'> & { refetch: () => unknown };
  children: (data: T) => React.ReactNode;
}

/** Shows the data of a query, or why there is none yet: loading, offline, not built or failed. */
export function Loaded<T>({ query, children }: LoadedProps<T>): React.ReactNode {
  const { t } = useI18n();
  if (query.data !== undefined) return children(query.data);
  if (query.isPending) return <LoadingCards />;
  if (hasCode(query.error, 'NOT_CONNECTED')) {
    return <EmptyState icon={Hourglass} title={t('ui.notReady.title')} text={t('ui.notReady.help')} />;
  }
  if (hasCode(query.error, 'NOT_FOUND')) return <EmptyState title={t('ui.notFound.title')} text={t('ui.notFound.help')} />;
  if (hasCode(query.error, 'NO_CONNECTION') && !navigator.onLine) return <OfflineState />;
  return <ErrorState onRetry={() => void query.refetch()} />;
}
