import { demoLogin } from '../../demo/demoLogin';
import { publicApi, read, type Schemas } from '../../shared/api/client';
import { apiSession } from '../../shared/session/session';
import { normalizePhone } from '../../shared/phone';

export type NewPatient = NonNullable<Schemas['OtpVerify']['profile']>;

/** Shows that a person has the phone: the code that was sent to it. */
export interface PhoneProof {
  challengeId: string;
  code: string;
}

export interface PatientLogin {
  /** Sends a code. The answer is the same for known and unknown phone numbers. */
  requestCode: (phone: string) => Promise<{ challengeId: string }>;
  /** Fails with PROFILE_REQUIRED for a new person. Call it again with the same code and the profile then. */
  signIn: (proof: PhoneProof, profile?: NewPatient) => Promise<void>;
}

const apiLogin: PatientLogin = {
  requestCode: (phone) => read(publicApi.POST('/auth/otp', { body: { phone: `+91${normalizePhone(phone)}` } })),
  signIn: (proof, profile) => apiSession.signIn(() => read(publicApi.POST('/auth/otp/verify', { body: { ...proof, profile } }))),
};

export const patientLogin: PatientLogin = __DEMO__ ? demoLogin : apiLogin;

interface StaffDetails {
  email: string;
  password: string;
}

/** Doctors, clinic staff and admins. Only with the real API: the demo has its own list of people. */
export const staffLogin = {
  /** Fails with TOTP_REQUIRED or TOTP_SETUP_REQUIRED when a second factor is needed. */
  signIn: (details: StaffDetails, totpCode?: string): Promise<void> =>
    apiSession.signIn(() => read(publicApi.POST('/auth/staff/login', { body: { ...details, totpCode } }))),
  /** Gives the address for the QR code of the authenticator app. */
  startSecondFactor: async (details: StaffDetails): Promise<string> =>
    (await read(publicApi.POST('/auth/staff/totp', { body: details }))).otpauthUri ?? '',
  confirmSecondFactor: async (details: StaffDetails, code: string): Promise<void> => {
    await read(publicApi.POST('/auth/staff/totp', { body: { ...details, code } }));
  },
  requestPasswordReset: (email: string): Promise<unknown> => read(publicApi.POST('/auth/password-reset', { body: { email } })),
  setPassword: (token: string, password: string): Promise<unknown> =>
    read(publicApi.POST('/auth/invitations/accept', { body: { token, password } })),
};
