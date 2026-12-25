import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useSession } from '../../shared/session/session';
import { clinicPortalData } from './data';

export function useClinicDesk() {
  const { user } = useSession();
  return useQuery({ queryKey: ['clinic', user?.id], queryFn: clinicPortalData.getDesk });
}

/** Any change can touch the desk, so all of it is read again. */
function useRefreshDesk() {
  const queries = useQueryClient();
  return () => queries.invalidateQueries({ queryKey: ['clinic'] });
}

export const useSetQueueStatus = () => useMutation({ mutationFn: clinicPortalData.setStatus, onSettled: useRefreshDesk() });
export const useAddWalkIn = () =>
  useMutation({ mutationFn: clinicPortalData.addWalkIn, meta: { showsError: true }, onSettled: useRefreshDesk() });
export const useAddDoctor = () => useMutation({ mutationFn: clinicPortalData.addDoctor, onSuccess: useRefreshDesk() });
