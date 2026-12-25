import { MutationCache, QueryClient } from '@tanstack/react-query';
import { hasCode } from '../api/errors';
import { translate } from '../i18n/store';
import { showNotice } from '../notices/notices';
import { session } from '../session/session';
import { errorText } from './errorText';

declare module '@tanstack/react-query' {
  interface Register {
    /** The screen shows this failure itself, so no notice is needed. */
    mutationMeta: { showsError?: boolean };
  }
}

export function createQueryClient(): QueryClient {
  return new QueryClient({
    // A failed press must never go unnoticed.
    mutationCache: new MutationCache({
      onError: (error, _variables, _result, mutation) => {
        if (!mutation.meta?.showsError) showNotice({ text: errorText(translate, error), tone: 'bad' });
      },
    }),
    defaultOptions: {
      // Without a connection a request fails at once, and the screen can say so.
      queries: {
        networkMode: 'always',
        // With "always" the library does not do this by itself, and an offline screen would stay.
        refetchOnReconnect: true,
        retry: (count, error) => count < 2 && hasCode(error, 'NO_CONNECTION', 'INTERNAL_ERROR'),
      },
      mutations: { networkMode: 'always' },
    },
  });
}

/** Saved answers belong to one person. The next one on this device must not see them. */
export function forgetWithPerson(client: QueryClient): () => void {
  let person = session.getState().user?.id;
  return session.subscribe(() => {
    const next = session.getState().user?.id;
    if (person !== undefined && person !== next) client.clear();
    person = next;
  });
}
