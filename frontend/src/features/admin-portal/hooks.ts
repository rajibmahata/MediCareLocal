import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useSession } from '../../shared/session/session';
import { adminPortalData } from './data';

export function useAdminOverview() {
  const { user } = useSession();
  return useQuery({ queryKey: ['admin', user?.id], queryFn: adminPortalData.getOverview });
}

function useRefreshOverview() {
  const queries = useQueryClient();
  return () => queries.invalidateQueries({ queryKey: ['admin'] });
}

export const useApproveClinic = () => useMutation({ mutationFn: adminPortalData.approveClinic, onSettled: useRefreshOverview() });
export const useRejectClinic = () => useMutation({ mutationFn: adminPortalData.rejectClinic, onSettled: useRefreshOverview() });
