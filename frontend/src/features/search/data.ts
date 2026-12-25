import { demoSearch } from '../../demo/demoSearch';
import { publicApi, read, type Schemas } from '../../shared/api/client';
import type { paths } from '../../shared/api/schema';
import type { Filters } from './searchAddress';

export type Area = Schemas['Area'];
export type Category = Schemas['Category'];
export type PublicClinic = Schemas['PublicClinic'];
export type PublicDoctor = Schemas['PublicDoctor'];
export type FreeSlot = Schemas['Slot'];
export type ClinicPage = paths['/search/clinics']['get']['responses'][200]['content']['application/json'];
export type ReviewPage = paths['/public/doctors/{slug}/reviews']['get']['responses'][200]['content']['application/json'];

export type SearchPlace = { pinCode: string } | { area: string } | Schemas['GeoPoint'];

export interface SlotDay {
  doctorSlug: string;
  clinicId: string;
  /** YYYY-MM-DD, in India */
  date: string;
}

/** What everybody may see without a login: approved clinics and verified doctors. */
export interface SearchData {
  searchClinics: (place: SearchPlace, filters: Filters, cursor?: string) => Promise<ClinicPage>;
  suggestAreas: (text: string) => Promise<Area[]>;
  getCategories: () => Promise<Category[]>;
  getClinic: (slug: string) => Promise<PublicClinic>;
  getDoctor: (slug: string) => Promise<PublicDoctor>;
  getSlots: (day: SlotDay) => Promise<FreeSlot[]>;
  getReviews: (doctorSlug: string, cursor?: string) => Promise<ReviewPage>;
}

const apiSearch: SearchData = {
  searchClinics: (place, filters, cursor) => read(publicApi.GET('/search/clinics', { params: { query: { ...place, ...filters, cursor } } })),
  suggestAreas: (q) => read(publicApi.GET('/search/areas', { params: { query: { q } } })),
  getCategories: () => read(publicApi.GET('/categories')),
  getClinic: (slug) => read(publicApi.GET('/public/clinics/{slug}', { params: { path: { slug } } })),
  getDoctor: (slug) => read(publicApi.GET('/public/doctors/{slug}', { params: { path: { slug } } })),
  getSlots: ({ doctorSlug, clinicId, date }) =>
    read(publicApi.GET('/public/doctors/{slug}/slots', { params: { path: { slug: doctorSlug }, query: { clinicId, date } } })),
  getReviews: (slug, cursor) => read(publicApi.GET('/public/doctors/{slug}/reviews', { params: { path: { slug }, query: { cursor } } })),
};

export const searchData: SearchData = __DEMO__ ? demoSearch : apiSearch;
