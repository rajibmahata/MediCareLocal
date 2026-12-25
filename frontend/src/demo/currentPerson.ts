import { authService, type UserProfile } from '../services/authService';
import { ApiError } from '../shared/api/errors';

/** The demo takes the person from the login, as the API takes the ids from the token. */
export function currentPerson(): UserProfile {
  const person = authService.getCurrentUser();
  if (!person) throw new ApiError('UNAUTHENTICATED');
  return person;
}
