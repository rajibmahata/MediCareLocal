import { useQuery } from '@tanstack/react-query';
import { searchData, type SlotDay } from './data';

export const useDirectory = () => useQuery({ queryKey: ['public', 'directory'], queryFn: searchData.getDirectory });

export const useClinic = (clinicId: string) =>
  useQuery({ queryKey: ['public', 'clinic', clinicId], queryFn: () => searchData.getClinic(clinicId) });

/** Times go fast, so a page never starts with times from an earlier visit. */
export const useSlots = (day: SlotDay) =>
  useQuery({
    queryKey: ['public', 'slots', day.doctorId, day.clinicId, day.date],
    queryFn: () => searchData.getSlots(day),
    gcTime: 0,
  });

export const useReviews = (doctorId: string) =>
  useQuery({ queryKey: ['public', 'reviews', doctorId], queryFn: () => searchData.getReviews(doctorId) });
