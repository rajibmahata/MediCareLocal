import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useSession } from '../../shared/session/session';
import { doctorPortalData } from './data';

export function useDoctorOverview() {
  const { user } = useSession();
  return useQuery({ queryKey: ['doctor', user?.id], queryFn: doctorPortalData.getOverview });
}

/** Any change can touch the overview, so all of it is read again. */
function useDoctorChange<Variables, Result>(mutationFn: (variables: Variables) => Promise<Result>, showsError = false) {
  const queries = useQueryClient();
  return useMutation({ mutationFn, meta: { showsError }, onSettled: () => queries.invalidateQueries({ queryKey: ['doctor'] }) });
}

export const useSetVisitStatus = () => useDoctorChange(doctorPortalData.setStatus);
export const useToggleReview = () => useDoctorChange(doctorPortalData.toggleReview, true);
export const useReplyToReview = () => useDoctorChange(doctorPortalData.replyToReview);
export const useMoveSlot = () => useDoctorChange(doctorPortalData.moveSlot, true);
export const useCancelSlot = () => useDoctorChange(doctorPortalData.cancelSlot);
export const useCancelDay = () => useDoctorChange(doctorPortalData.cancelDay);
export const useAddSlot = () => useDoctorChange(doctorPortalData.addSlot);
export const useUpdateDoctorProfile = () => useDoctorChange(doctorPortalData.updateProfile);
