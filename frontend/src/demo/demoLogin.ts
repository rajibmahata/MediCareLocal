import type { PatientLogin } from '../features/login/data';
import { authService } from '../services/authService';
import { isCodeCorrect } from '../services/verification';
import { ApiError } from '../shared/api/errors';

/** Login of patients in the demo. Every phone number gets the same code, and the phone is the id of the challenge. */
export const demoLogin: PatientLogin = {
  requestCode: async (phone) => ({ challengeId: phone }),
  signIn: async ({ challengeId: phone, code }, profile) => {
    if (!isCodeCorrect(code)) throw new ApiError('OTP_INVALID');
    if (authService.loginCustomer(phone, code).success) return;
    if (!profile) throw new ApiError('PROFILE_REQUIRED');
    authService.registerCustomer({ name: profile.name, phone, email: profile.email });
  },
};
