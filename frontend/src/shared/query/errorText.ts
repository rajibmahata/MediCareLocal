import { ApiError, type ErrorCode } from '../api/errors';
import type { MessageKey } from '../i18n/languages';
import type { Translate } from '../i18n/useI18n';

const keys: Partial<Record<ErrorCode, MessageKey>> = {
  NO_CONNECTION: 'common.error.noConnection',
  NOT_CONNECTED: 'common.error.notReady',
  UNAUTHENTICATED: 'common.error.signInAgain',
  FORBIDDEN: 'common.error.forbidden',
  NOT_FOUND: 'common.error.notFound',
  RATE_LIMITED: 'common.error.tooMany',
  OTP_INVALID: 'auth.code.wrong',
  LOGIN_FAILED: 'auth.staff.failed',
  LINK_INVALID: 'auth.password.linkInvalid',
  PASSWORD_LEAKED: 'auth.password.leaked',
  VALIDATION_FAILED: 'common.error.checkFields',
  SLOT_UNAVAILABLE: 'common.error.slotTaken',
  HOLD_INVALID: 'common.error.holdExpired',
  HOLD_EXPIRED: 'common.error.holdExpired',
  HIDE_LIMIT_REACHED: 'common.error.hideLimit',
};

/** What to tell people about a failure. */
export function errorText(t: Translate, error: unknown): string {
  return t((error instanceof ApiError && keys[error.code]) || 'common.error.generic');
}
