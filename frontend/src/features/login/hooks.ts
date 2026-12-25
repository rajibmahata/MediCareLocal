import { useMutation, type UseMutationOptions } from '@tanstack/react-query';
import { showNotice } from '../../shared/notices/notices';
import { translate } from '../../shared/i18n/store';
import { errorText } from '../../shared/query/errorText';
import { session } from '../../shared/session/session';
import { patientLogin, staffLogin, type NewPatient, type PhoneProof } from './data';

/** The forms of the login show their own errors. A password or code is not kept after the answer. */
const useLoginStep = <Variables, Result>(mutationFn: UseMutationOptions<Result, Error, Variables>['mutationFn']) =>
  useMutation({ mutationFn, meta: { showsError: true }, gcTime: 0 });

export const useRequestCode = () => useLoginStep(patientLogin.requestCode);
export const usePatientSignIn = () =>
  useLoginStep(({ proof, profile }: { proof: PhoneProof; profile?: NewPatient }) => patientLogin.signIn(proof, profile));

interface StaffStep {
  email: string;
  password: string;
  code?: string;
}

export const useStaffSignIn = () => useLoginStep(({ code, ...details }: StaffStep) => staffLogin.signIn(details, code));
export const useStartSecondFactor = () => useLoginStep(({ email, password }: StaffStep) => staffLogin.startSecondFactor({ email, password }));

/** The code that confirms the second factor also works for the login. */
export const useConfirmSecondFactor = () =>
  useLoginStep(async ({ code = '', ...details }: StaffStep) => {
    await staffLogin.confirmSecondFactor(details, code);
    await staffLogin.signIn(details, code);
  });

export const useRequestPasswordReset = () => useLoginStep(staffLogin.requestPasswordReset);
export const useSetPassword = () =>
  useLoginStep(({ token, password }: { token: string; password: string }) => staffLogin.setPassword(token, password));

/** Signs out, and says so when that failed: the person is then still signed in. */
export const signOut = (options?: { everywhere?: boolean }): Promise<void> =>
  session.signOut(options).catch((error: unknown) => showNotice({ text: errorText(translate, error), tone: 'bad' }));
