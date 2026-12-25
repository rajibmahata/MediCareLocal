import type { components } from './schema';

/** The codes of the contract, and two that only the app itself gives. */
export type ErrorCode =
  | components['schemas']['ErrorCode']
  /** No answer: no internet, or the server cannot be reached. */
  | 'NO_CONNECTION'
  /** The API or the screen for this part is not built yet. */
  | 'NOT_CONNECTED';

/** Every failure of the data layer. Screens look at `code` only, never at `message`. */
export class ApiError extends Error {
  readonly code: ErrorCode;
  readonly status: number;
  /** For VALIDATION_FAILED: which fields are wrong. */
  readonly fields: Readonly<Record<string, string>>;
  /** Helps to find the request in the logs of the server. */
  readonly traceId?: string;

  constructor(code: ErrorCode, details: { status?: number; fields?: Record<string, string>; traceId?: string } = {}) {
    super(code);
    this.name = 'ApiError';
    this.code = code;
    this.status = details.status ?? 0;
    this.fields = details.fields ?? {};
    this.traceId = details.traceId;
  }
}

const statusCodes: Record<number, ErrorCode> = {
  401: 'UNAUTHENTICATED',
  403: 'FORBIDDEN',
  404: 'NOT_FOUND',
  429: 'RATE_LIMITED',
};

/** Reads the error of an answer. Nginx answers without the body of the contract, so the status is used then. */
export function toApiError(status: number, body: unknown): ApiError {
  const error = (body as Partial<components['schemas']['Error']> | undefined)?.error;
  return new ApiError(error?.code ?? statusCodes[status] ?? 'INTERNAL_ERROR', {
    status,
    fields: error?.fields,
    traceId: error?.traceId,
  });
}

export const hasCode = (error: unknown, ...codes: ErrorCode[]): boolean =>
  error instanceof ApiError && codes.includes(error.code);
