import type { PublicDoctor, SearchData } from '../features/search/data';
import { dbService } from '../services/db';
import { ApiError } from '../shared/api/errors';
import type { Schemas } from '../shared/api/client';
import { indiaDay } from '../shared/day';
import bn from '../shared/i18n/locales/bn.json';
import en from '../shared/i18n/locales/en.json';
import hi from '../shared/i18n/locales/hi.json';
import type { Clinic, Doctor, DoctorCategory, Slot } from '../types';

// The invented clinics in the shape of the contract. In the demo, the slug of a clinic or a doctor is its id.

const KM_FOR_A_DEGREE = 111;
type Point = Schemas['GeoPoint'];

function kmBetween(a: Point, b: Point): number {
  const lng = (a.lng - b.lng) * Math.cos((a.lat * Math.PI) / 180);
  return Math.round(Math.hypot(a.lat - b.lat, lng) * KM_FOR_A_DEGREE * 10) / 10;
}

/** The specialties have the ids of the starter categories of the real database, in the same order. */
const realId = (categories: DoctorCategory[], id: string) =>
  `676a${(categories.findIndex((c) => c.id === id) + 1).toString(16).padStart(20, '0')}`;

function nameOf(category: DoctorCategory, about: 'name' | 'about' = 'name'): Schemas['LocalText'] {
  const key = `specialty.${category.id}.${about}`;
  const textIn = (texts: Record<string, string>) => texts[key];
  return { en: textIn(en) ?? (about === 'name' ? category.name : category.description), hi: textIn(hi), bn: textIn(bn) };
}

/** "2026-12-24" and "09:30 AM" in India, as a moment. */
function momentOf(date: string, time: string): string {
  const [, hour, minute, half] = /^(\d{1,2}):(\d{2})\s*([AP]M)$/i.exec(time)!;
  const hours = (Number(hour) % 12) + (half.toUpperCase() === 'PM' ? 12 : 0);
  return new Date(`${date}T${String(hours).padStart(2, '0')}:${minute}:00+05:30`).toISOString();
}

const toFreeSlots = (slots: Slot[]): Schemas['Slot'][] =>
  slots
    .filter((slot) => slot.status === 'open')
    .map((slot) => ({ id: slot.id, startAt: momentOf(slot.date, slot.startTime), endAt: momentOf(slot.date, slot.endTime) }))
    .filter((slot) => Date.parse(slot.startAt) > Date.now())
    .sort((a, b) => a.startAt.localeCompare(b.startAt));

const nextFreeAt = async (doctorId: string, clinicId?: string) =>
  toFreeSlots(await dbService.getSlotsByDoctor(doctorId, clinicId))[0]?.startAt ?? null;

async function doctorCard(doctor: Doctor, clinicId?: string): Promise<Schemas['DoctorCard']> {
  const category = (await dbService.getCategories()).find((c) => c.id === doctor.categoryId);
  return {
    id: doctor.id,
    slug: doctor.id,
    name: doctor.name,
    category: category ? nameOf(category) : null,
    ratingAverage: doctor.reviewCount > 0 ? doctor.rating : null,
    ratingCount: doctor.reviewCount,
    nextFreeAt: await nextFreeAt(doctor.id, clinicId),
  };
}

async function clinicCard(clinic: Clinic, matching: Doctor[], distanceKm: number | null): Promise<Schemas['ClinicCard']> {
  const [doctors, categories] = await Promise.all([dbService.getDoctorsByClinic(clinic.id), dbService.getCategories()]);
  const free = await Promise.all(matching.map((doctor) => nextFreeAt(doctor.id, clinic.id)));
  return {
    id: clinic.id,
    slug: clinic.id,
    name: clinic.name,
    distanceKm,
    doctorCount: doctors.length,
    specialties: categories.filter((c) => doctors.some((d) => d.categoryId === c.id)).map((c) => nameOf(c)),
    nextFreeAt: free.filter((at) => at !== null).sort()[0] ?? null,
  };
}

const areaOf = ({ pinCode, area }: Clinic): Schemas['Area'] => {
  const [name, district = name] = area.split(', ');
  return { pinCode, area: name, district };
};

const EVERY_DAY = [1, 2, 3, 4, 5, 6, 7];

function openingHoursOf(clinic: Clinic): Schemas['OpeningHours'][] {
  const to24 = (time: string) => {
    const [, hour, minute, half] = /(\d{1,2}):(\d{2}) ([AP]M)/.exec(time)!;
    return `${String((Number(hour) % 12) + (half === 'PM' ? 12 : 0)).padStart(2, '0')}:${minute}`;
  };
  const parts = clinic.openingHours.split(', ').map((part) => part.split(' - ')).filter((part) => part.length === 2);
  return EVERY_DAY.flatMap((weekday) => parts.map(([opens, closes]) => ({ weekday, opens: to24(opens), closes: to24(closes) })));
}

async function findDoctor(id: string): Promise<Doctor> {
  const doctor = (await dbService.getDoctors()).find((d) => d.id === id);
  if (!doctor) throw new ApiError('NOT_FOUND');
  return doctor;
}

export const demoSearch: SearchData = {
  async searchClinics(place, { categoryId, available, maxFee, minRating }) {
    const [clinics, categories] = await Promise.all([dbService.getApprovedClinics(), dbService.getCategories()]);
    const named = 'area' in place && clinics.find((c) => `${c.area} ${c.name}`.toLowerCase().includes(place.area.toLowerCase()));
    if ('area' in place && !named) return { items: [], nearestAreas: [], matchedArea: null, nextCursor: null };

    const pinCode = 'pinCode' in place ? place.pinCode : named ? named.pinCode : null;
    const centre = 'lat' in place ? place : clinics.find((c) => c.pinCode === pinCode)?.geo;
    const distance = (clinic: Clinic) => (centre ? kmBetween(centre, clinic.geo) : null);
    const byDistance = [...clinics].sort((a, b) => (distance(a) ?? 0) - (distance(b) ?? 0));
    const here = byDistance.filter((c) => c.pinCode === pinCode || (distance(c) ?? Infinity) <= c.serviceRadiusKm);

    const lastDay = available === 'week' ? Date.now() + 6 * 86_400_000 : Date.now();
    const items: Schemas['ClinicCard'][] = [];
    for (const clinic of here) {
      const matching = (await dbService.getDoctorsByClinic(clinic.id)).filter(
        (d) =>
          (!categoryId || realId(categories, d.categoryId) === categoryId) &&
          (maxFee === undefined || d.consultationFee <= maxFee) &&
          (minRating === undefined || (d.reviewCount > 0 && d.rating >= minRating)),
      );
      const card = await clinicCard(clinic, matching, distance(clinic));
      const isFree = !available || (card.nextFreeAt != null && indiaDay(card.nextFreeAt) <= indiaDay(lastDay));
      if (matching.length > 0 && isFree) items.push(card);
    }

    const areas = here.length > 0 ? [] : byDistance.map((c) => ({ ...areaOf(c), distanceKm: distance(c) ?? undefined }));
    return {
      items,
      nearestAreas: areas.filter((area, i) => areas.findIndex((other) => other.pinCode === area.pinCode) === i).slice(0, 5),
      matchedArea: named ? areaOf(named) : null,
      nextCursor: null,
    };
  },
  async suggestAreas(text) {
    const areas = (await dbService.getApprovedClinics()).map(areaOf);
    const found = areas.filter((a) => a.pinCode.startsWith(text) || `${a.area} ${a.district}`.toLowerCase().includes(text.toLowerCase()));
    return found.filter((area, i) => found.findIndex((other) => other.pinCode === area.pinCode && other.area === area.area) === i);
  },
  async getCategories() {
    const categories = await dbService.getCategories();
    return categories.map((c, i) => ({
      id: realId(categories, c.id), name: nameOf(c), description: nameOf(c, 'about'), parentId: null, active: true, sortOrder: i,
    }));
  },
  async getClinic(slug) {
    const clinic = (await dbService.getApprovedClinics()).find((c) => c.id === slug);
    if (!clinic) throw new ApiError('NOT_FOUND');
    const doctors = await dbService.getDoctorsByClinic(slug);
    const { area, district } = areaOf(clinic);
    return {
      id: clinic.id,
      slug: clinic.id,
      name: clinic.name,
      phone: clinic.phone,
      address: { line1: clinic.address, city: area, district, state: district },
      location: clinic.geo,
      openingHours: openingHoursOf(clinic),
      doctors: await Promise.all(doctors.map((doctor) => doctorCard(doctor, slug))),
    };
  },
  async getDoctor(slug): Promise<PublicDoctor> {
    const doctor = await findDoctor(slug);
    const clinics = (await dbService.getApprovedClinics()).filter((c) => doctor.associatedClinicIds.includes(c.id));
    return {
      ...(await doctorCard(doctor)),
      qualification: doctor.qualification,
      specialisation: doctor.specialization,
      experienceYears: doctor.experienceYears,
      registrationNumber: doctor.registrationNumber,
      registrationCouncil: 'Demo Medical Council',
      contactNumber: null,
      consultationFee: doctor.consultationFee,
      bio: doctor.bio,
      education: doctor.education ?? [],
      awards: doctor.awards ?? [],
      links: Object.entries(doctor.socialLinks ?? {}).filter(([, url]) => /^https:/.test(url ?? '')).map(([label, url]) => ({ label, url: url! })),
      languages: doctor.languages,
      hiddenReviewCount: doctor.hiddenReviewCount,
      clinics: await Promise.all(clinics.map((clinic) => clinicCard(clinic, [doctor], null))),
    };
  },
  getSlots: async ({ doctorSlug, clinicId, date }) => toFreeSlots(await dbService.getSlotsByDoctor(doctorSlug, clinicId, date)),
  async getReviews(doctorSlug) {
    const { hiddenReviewCount } = await findDoctor(doctorSlug);
    const reviews = await dbService.getReviewsByDoctor(doctorSlug, false);
    return {
      items: reviews.map((r) => ({
        id: r.id, rating: r.rating, text: r.text, author: r.patientName, createdAt: new Date(r.createdAt).toISOString(), visible: true,
        reply: r.clinicComment ? { text: r.clinicComment, at: new Date(r.clinicCommentAt ?? r.createdAt).toISOString() } : null,
      })),
      hiddenCount: hiddenReviewCount,
      nextCursor: null,
    };
  },
};
