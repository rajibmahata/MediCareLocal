import { demoSearch } from '../../demo/demoSearch';
import { notConnected } from '../../shared/query/notConnected';
import type { Clinic, Doctor, DoctorCategory, Review, Slot } from '../../types';

export interface Directory {
  clinics: Clinic[];
  doctors: Doctor[];
  categories: DoctorCategory[];
}

export interface SlotDay {
  doctorId: string;
  clinicId: string;
  /** YYYY-MM-DD */
  date: string;
}

/** What everybody may see without a login: approved clinics and their doctors. */
export interface SearchData {
  getDirectory: () => Promise<Directory>;
  getClinic: (clinicId: string) => Promise<{ clinic: Clinic; doctors: Doctor[] }>;
  getSlots: (day: SlotDay) => Promise<Slot[]>;
  getReviews: (doctorId: string) => Promise<Review[]>;
}

export const searchData: SearchData = __DEMO__ ? demoSearch : notConnected('UI-02');
