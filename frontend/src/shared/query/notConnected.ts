import { ApiError } from '../api/errors';

/**
 * Stands in for the data of a feature whose API and screens are connected by a later task. Every call
 * says NOT_CONNECTED, and the screen tells people that this part is not ready. Nothing is made up.
 */
export function notConnected<T extends object>(_task: `UI-${string}`): T {
  return new Proxy({} as T, { get: () => () => Promise.reject(new ApiError('NOT_CONNECTED')) });
}
