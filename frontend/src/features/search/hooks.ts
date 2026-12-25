import { useEffect, useState } from 'react';
import { skipToken, useInfiniteQuery, useQuery } from '@tanstack/react-query';
import { searchData, type SearchPlace, type SlotDay } from './data';
import { findMe } from './findMe';
import { readPlace, type Search } from './searchAddress';

const MINUTE = 60_000;

export const useCategories = () =>
  useQuery({ queryKey: ['public', 'categories'], queryFn: searchData.getCategories, staleTime: 10 * MINUTE });

/**
 * The place of the person, after they pressed the button for it. It stays in the memory of this page,
 * and it is forgotten when the page closes or the person signs out.
 */
export const useMyPlace = () => useQuery({ queryKey: ['my-place'], queryFn: findMe, enabled: false, staleTime: Infinity, gcTime: Infinity });

function placeOf(search: Search, here: SearchPlace | undefined): SearchPlace | undefined {
  if (search.place === 'here') return here;
  const place = search.place && readPlace(search.place.text);
  if (!place || typeof place === 'string') return undefined;
  return place.kind === 'pinCode' ? { pinCode: place.text } : { area: place.text };
}

/** Clinics around a place, page by page. Without a place, nothing is asked and it stays pending. */
export function useClinicSearch(search: Search) {
  const place = placeOf(search, useMyPlace().data);
  const query = useInfiniteQuery({
    queryKey: ['public', 'clinics', place, search.filters],
    queryFn: place ? ({ pageParam }) => searchData.searchClinics(place, search.filters, pageParam) : skipToken,
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextCursor ?? undefined,
    staleTime: MINUTE,
  });
  return { hasPlace: place !== undefined, query };
}

/** Places that fit what a person is typing, once they pause. */
export function useAreaSuggestions(typed: string) {
  const text = typed.trim();
  const [settled, setSettled] = useState('');
  useEffect(() => {
    const timer = setTimeout(() => setSettled(text), 300);
    return () => clearTimeout(timer);
  }, [text]);
  const isUseful = settled === text && /[\p{L}\d]/u.test(text) && text.length >= 2;
  return useQuery({
    queryKey: ['public', 'areas', settled],
    queryFn: isUseful ? () => searchData.suggestAreas(settled) : skipToken,
    staleTime: 10 * MINUTE,
    retry: false,
  });
}

export const useClinic = (slug: string) =>
  useQuery({ queryKey: ['public', 'clinic', slug], queryFn: () => searchData.getClinic(slug) });

export const useDoctor = (slug: string) =>
  useQuery({ queryKey: ['public', 'doctor', slug], queryFn: () => searchData.getDoctor(slug) });

/** Times go fast, so a page never starts with times from an earlier visit. */
export const useSlots = (day: SlotDay) =>
  useQuery({
    queryKey: ['public', 'slots', day.doctorSlug, day.clinicId, day.date],
    queryFn: () => searchData.getSlots(day),
    gcTime: 0,
  });

/** The time that a person is booking. A held or booked time is not in the list of free times any more, so it is read once. */
export const useChosenSlot = (day: SlotDay | null, slotId: string) =>
  useQuery({
    queryKey: ['chosen-slot', slotId],
    queryFn: day ? async () => (await searchData.getSlots(day)).find((slot) => slot.id === slotId) ?? null : skipToken,
    staleTime: Infinity,
    gcTime: 0,
  });

export const useReviews = (doctorSlug: string) =>
  useInfiniteQuery({
    queryKey: ['public', 'reviews', doctorSlug],
    queryFn: ({ pageParam }) => searchData.getReviews(doctorSlug, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextCursor ?? undefined,
  });
