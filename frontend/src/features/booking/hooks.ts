import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useSession } from '../../shared/session/session';
import { bookingData } from './data';

/**
 * Holds a slot when the booking screen opens. It is a query and not a mutation, so that drawing the
 * screen twice does not hold twice. Nothing repeats it, except the person with "try again".
 */
export const useHold = (slotId: string) =>
  useQuery({
    queryKey: ['hold', slotId],
    queryFn: () => bookingData.hold(slotId),
    staleTime: Infinity,
    gcTime: 0,
    retry: false,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  });

export function useConfirmBooking() {
  const queries = useQueryClient();
  return useMutation({
    mutationFn: bookingData.confirm,
    meta: { showsError: true },
    onSuccess: () => {
      void queries.invalidateQueries({ queryKey: ['bookings'] });
      void queries.invalidateQueries({ queryKey: ['public', 'slots'] });
    },
  });
}

export function useMyBookings() {
  const { user } = useSession();
  return useQuery({ queryKey: ['bookings', user?.id], queryFn: bookingData.getMine, enabled: user?.portal === 'patient' });
}

export function useCancelBooking() {
  const queries = useQueryClient();
  return useMutation({ mutationFn: bookingData.cancel, onSettled: () => queries.invalidateQueries({ queryKey: ['bookings'] }) });
}

export function useSendReview() {
  const queries = useQueryClient();
  return useMutation({ mutationFn: bookingData.review, onSuccess: () => queries.invalidateQueries({ queryKey: ['public', 'reviews'] }) });
}
