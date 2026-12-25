import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useI18n } from '../../shared/i18n/useI18n';
import { useSession } from '../../shared/session/session';
import { accountData, consentData } from './data';

export function useProfile() {
  const { user } = useSession();
  return useQuery({ queryKey: ['account', user?.id, 'profile'], queryFn: accountData.getProfile, enabled: user !== null });
}

export function useUpdateProfile() {
  const queries = useQueryClient();
  return useMutation({ mutationFn: accountData.updateProfile, onSuccess: () => queries.invalidateQueries({ queryKey: ['account'] }) });
}

export const useExportData = () => useMutation({ mutationFn: accountData.exportData });
export function useEraseData() {
  const queries = useQueryClient();
  return useMutation({ mutationFn: accountData.eraseData, onSuccess: () => queries.invalidateQueries({ queryKey: ['bookings'] }) });
}

export function useConsents() {
  const { user } = useSession();
  const { language } = useI18n();
  return useQuery({
    queryKey: ['account', user?.id, 'consents', language],
    queryFn: () => consentData.list(language),
    enabled: user !== null,
  });
}

export function useSetConsent() {
  const queries = useQueryClient();
  const { language } = useI18n();
  return useMutation({
    mutationFn: (change: { purpose: string; granted: boolean }) => consentData.set({ ...change, language }),
    onSuccess: () => queries.invalidateQueries({ queryKey: ['account'] }),
  });
}
