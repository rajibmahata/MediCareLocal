import createClient, { type Client } from 'openapi-fetch';
import { ApiError, toApiError } from './errors';
import type { components, paths } from './schema';

export type Schemas = components['schemas'];
export type ApiClient = Client<paths>;

type Fetch = (request: Request) => Promise<Response>;

// Longer than the 30 seconds of Nginx, so the server always answers first.
const TIMEOUT = 35_000;

async function send(request: Request): Promise<Response> {
  const stop = new AbortController();
  const timer = setTimeout(() => stop.abort(), TIMEOUT);
  request.signal.addEventListener('abort', () => stop.abort(), { once: true });
  try {
    return await fetch(request, { signal: stop.signal });
  } catch (error) {
    // The screen is gone and nobody waits for the answer.
    if (request.signal.aborted) throw error;
    throw new ApiError('NO_CONNECTION');
  } finally {
    clearTimeout(timer);
  }
}

/** A client for the addresses of the contract. The cookie of the login goes along by itself. */
export function createApiClient(fetcher: Fetch = send): ApiClient {
  return createClient<paths>({
    baseUrl: `${window.location.origin}/api/v1`,
    credentials: 'same-origin',
    fetch: fetcher,
  });
}

interface Answer<T> {
  data?: T;
  error?: unknown;
  response: Response;
}

/** Gives the data of an answer, or throws an ApiError. */
export async function read<T>(answer: Promise<Answer<T>>): Promise<T> {
  const { data, error, response } = await answer;
  if (!response.ok) throw toApiError(response.status, error);
  return data as T;
}

interface TokenSource {
  getToken: () => Promise<string | null>;
  /** The API refused this token. Gives a new one, or null when the session is over. */
  replaceToken: (refused: string) => Promise<string | null>;
}

/** Adds the access token. When the API refuses it, gets a new one and tries once more. */
export function withToken({ getToken, replaceToken }: TokenSource, next: Fetch = send): Fetch {
  return async (request) => {
    const token = await getToken();
    if (!token) return next(request);

    const again = request.clone();
    request.headers.set('Authorization', `Bearer ${token}`);
    const response = await next(request);
    if (response.status !== 401) return response;

    const newToken = await replaceToken(token);
    if (!newToken) return response;
    again.headers.set('Authorization', `Bearer ${newToken}`);
    return next(again);
  };
}

/** For addresses that need no login. It never sends who the person is. */
export const publicApi = /* @__PURE__ */ createApiClient();
