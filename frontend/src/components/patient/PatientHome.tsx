import React, { useCallback, useState, useEffect } from 'react';
import { 
  Search, 
  MapPin, 
  Star, 
  Clock, 
  ShieldCheck, 
  ChevronRight, 
  Filter, 
  Crosshair, 
  Calendar, 
  Phone, 
  Stethoscope,
  UserRound,
  AlertCircle,
  Ticket
} from 'lucide-react';
import { Clinic, Doctor, DoctorCategory, Booking } from '../../types';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import type { UserProfile } from '../../services/authService';
import { Avatar } from '../../shared/components/Avatar';
import { SpecialtyHelper } from './SpecialtyHelper';
import { specialtyName } from '../../shared/i18n/specialty';
import { focusRing } from '../../shared/components/styles';
import { useI18n } from '../../shared/i18n/useI18n';

type Point = Clinic['geo'];

/** Straight-line distance is enough to pick the nearest clinic. */
function distance(a: Point, b: Point): number {
  const lng = (a.lng - b.lng) * Math.cos((a.lat * Math.PI) / 180);
  return Math.hypot(a.lat - b.lat, lng);
}

interface PatientHomeProps {
  user: UserProfile | null;
  onSelectClinic: (clinic: Clinic) => void;
  onSelectDoctor: (doctor: Doctor, clinic: Clinic) => void;
  onOpenMyBookings: () => void;
  onOpenAccount: () => void;
}

export const PatientHome: React.FC<PatientHomeProps> = ({
  user,
  onSelectClinic,
  onSelectDoctor,
  onOpenMyBookings,
  onOpenAccount,
}) => {
  const { t, format } = useI18n();
  const [clinics, setClinics] = useState<Clinic[]>([]);
  const [doctors, setDoctors] = useState<Doctor[]>([]);
  const [categories, setCategories] = useState<DoctorCategory[]>([]);
  const [activeBookings, setActiveBookings] = useState<Booking[]>([]);

  // Search & Filters State
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [selectedCategory, setSelectedCategory] = useState<string>('all');
  const [locationFailed, setLocationFailed] = useState<boolean>(false);
  const [isLocating, setIsLocating] = useState<boolean>(false);
  const [filterRating4Plus, setFilterRating4Plus] = useState<boolean>(false);
  const [filterBudgetUnder500, setFilterBudgetUnder500] = useState<boolean>(false);

  const loadData = useCallback(async () => {
    const [cList, dList, catList, bList] = await Promise.all([
      dbService.getApprovedClinics(),
      dbService.getDoctors(),
      dbService.getCategories(),
      user ? dbService.getBookingsByPatient(user.phone) : [],
    ]);
    setClinics(cList);
    setDoctors(dList);
    setCategories(catList);
    setActiveBookings(bList.filter((b) => b.status === 'waiting' || b.status === 'in_progress' || b.status === 'booked'));
  }, [user]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  const handleDetectLocation = () => {
    nativeFeedback.tap();
    setLocationFailed(false);
    if (!('geolocation' in navigator) || clinics.length === 0) {
      setLocationFailed(true);
      return;
    }
    setIsLocating(true);
    navigator.geolocation.getCurrentPosition(
      ({ coords }) => {
        const here = { lat: coords.latitude, lng: coords.longitude };
        const nearest = clinics.reduce((a, b) => (distance(here, b.geo) < distance(here, a.geo) ? b : a));
        setIsLocating(false);
        setSearchQuery(nearest.pinCode);
        nativeFeedback.success();
      },
      () => {
        setIsLocating(false);
        setLocationFailed(true);
      },
      { timeout: 10_000 },
    );
  };

  // Filter logic
  const filteredClinics = clinics.filter((clinic) => {
    // PIN or Area search match
    const q = searchQuery.toLowerCase().trim();
    const matchesSearch = 
      !q || 
      clinic.pinCode.includes(q) || 
      clinic.area.toLowerCase().includes(q) || 
      clinic.name.toLowerCase().includes(q);

    if (!matchesSearch) return false;

    // Doctor category filter
    if (selectedCategory !== 'all') {
      const clinicDoctorCategories = doctors
        .filter((d) => d.associatedClinicIds.includes(clinic.id))
        .map((d) => d.categoryId);
      if (!clinicDoctorCategories.includes(selectedCategory)) return false;
    }

    // Rating filter
    if (filterRating4Plus) {
      const clinicDoctors = doctors.filter((d) => d.associatedClinicIds.includes(clinic.id));
      const hasHighRating = clinicDoctors.some((d) => d.rating >= 4.8);
      if (!hasHighRating) return false;
    }

    // Budget filter
    if (filterBudgetUnder500) {
      const clinicDoctors = doctors.filter((d) => d.associatedClinicIds.includes(clinic.id));
      const hasBudgetDoctor = clinicDoctors.some((d) => d.consultationFee <= 500);
      if (!hasBudgetDoctor) return false;
    }

    return true;
  });

  return (
    <div className="space-y-4">
      {/* Sticky Active Queue Banner if user has live tokens */}
      {activeBookings.length > 0 && (
        <div 
          onClick={() => { onOpenMyBookings(); nativeFeedback.tap(); }}
          className="bg-gradient-to-r from-teal-600 to-emerald-600 text-white p-3.5 rounded-2xl flex items-center justify-between shadow-lg shadow-teal-600/20 cursor-pointer hover:opacity-95 transition-all"
        >
          <div className="flex items-center space-x-3">
            <div className="w-10 h-10 rounded-xl bg-white/20 text-white flex items-center justify-center backdrop-blur-xs shrink-0">
              <Ticket className="w-5 h-5" />
            </div>
            <div>
              <div className="flex items-center space-x-2">
                <span className="text-xs font-extrabold text-white">
                  {t('patient.home.activeToken', { serial: activeBookings[0].serialNumber, token: activeBookings[0].queueToken })}
                </span>
                <span className="bg-white/20 text-white text-[10px] font-bold px-2 py-0.5 rounded-full uppercase tracking-wider">
                  {t(`common.status.${activeBookings[0].status}`)}
                </span>
              </div>
              <p className="text-[11px] text-teal-50 font-medium">
                {activeBookings[0].doctorName} &bull; {activeBookings[0].clinicName}
              </p>
            </div>
          </div>
          <ChevronRight className="w-5 h-5 text-white/80" />
        </div>
      )}

      {/* My Bookings and Account Quick Navigation Bar */}
      <div className="grid grid-cols-2 gap-2">
        <button
          onClick={() => { onOpenMyBookings(); nativeFeedback.tap(); }}
          className="bg-white border border-slate-200/80 hover:border-teal-500/40 p-3 rounded-2xl flex items-center space-x-2.5 text-left transition-all cursor-pointer shadow-xs group"
        >
          <div className="w-8 h-8 rounded-xl bg-teal-50 text-teal-700 flex items-center justify-center group-hover:bg-teal-700 group-hover:text-white transition-colors">
            <Ticket className="w-4 h-4" />
          </div>
          <div>
            <h4 className="text-xs font-extrabold text-slate-900 leading-tight">{t('app.menu.myBookings')}</h4>
            <p className="text-[10px] text-slate-600">{t('patient.home.bookingsAbout')}</p>
          </div>
        </button>

        <button
          onClick={() => { onOpenAccount(); nativeFeedback.tap(); }}
          className="bg-white border border-slate-200/80 hover:border-[#003d9b]/40 p-3 rounded-2xl flex items-center space-x-2.5 text-left transition-all cursor-pointer shadow-xs group"
        >
          <div className="w-8 h-8 rounded-xl bg-[#eff4ff] text-[#003d9b] flex items-center justify-center group-hover:bg-[#003d9b] group-hover:text-white transition-colors">
            <UserRound className="w-4 h-4" />
          </div>
          <div>
            <h4 className="text-xs font-extrabold text-slate-900 leading-tight">{t('app.menu.myAccount')}</h4>
            <p className="text-[10px] text-slate-600">{t('patient.account.about')}</p>
          </div>
        </button>
      </div>

      {/* Hero Search Box */}
      <div className="bg-white p-4 rounded-3xl border border-slate-200/80 shadow-xs space-y-3">
        <div className="flex items-center justify-between">
          <label htmlFor="home-search" className="text-xs font-bold text-slate-800 flex items-center space-x-1.5">
            <MapPin className="w-4 h-4 text-teal-700" />
            <span>{t('patient.home.searchLabel')}</span>
          </label>
          <button
            onClick={handleDetectLocation}
            disabled={isLocating}
            className="text-[11px] text-teal-700 hover:text-teal-800 font-bold flex items-center space-x-1 transition-colors"
          >
            <Crosshair className={`w-3.5 h-3.5 ${isLocating ? 'animate-spin text-teal-700' : 'text-teal-700'}`} />
            <span>{isLocating ? t('patient.home.locating') : t('patient.home.detectLocation')}</span>
          </button>
        </div>

        <div className="relative">
          <input
            id="home-search"
            type="text"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder={t('patient.home.searchPlaceholder')}
            className="w-full bg-slate-50 border border-slate-200 focus:border-teal-500 focus:bg-white rounded-2xl px-3.5 py-3 pl-10 text-xs text-slate-800 placeholder:text-slate-600 focus-visible:outline-2 focus-visible:outline-primary transition-all shadow-xs"
          />
          <Search className="w-4 h-4 text-slate-600 absolute left-3.5 top-3.5" />
          {searchQuery && (
            <button
              onClick={() => setSearchQuery('')}
              className="text-[10px] text-slate-600 hover:text-slate-700 absolute right-3.5 top-3.5 font-bold bg-slate-200/80 px-1.5 py-0.5 rounded-full"
            >
              {t('common.action.clear')}
            </button>
          )}
        </div>

        {locationFailed && <p role="alert" className="text-sm font-semibold text-rose-700">{t('patient.home.locationFailed')}</p>}

        {/* PIN codes that have invented clinics */}
        {__DEMO__ && <div className="flex items-center space-x-1.5 overflow-x-auto no-scrollbar text-[11px] pt-0.5">
          <span className="text-slate-600 font-semibold text-[10px] whitespace-nowrap uppercase tracking-wider">{t('patient.home.quickPin')}</span>
          {[
            { pin: '560034', label: t('patient.home.cityBengaluru') },
            { pin: '110016', label: t('patient.home.cityDelhi') },
            { pin: '700029', label: t('patient.home.cityKolkata') },
            { pin: '400050', label: t('patient.home.cityMumbai') },
            { pin: '600018', label: t('patient.home.cityChennai') },
          ].map((item) => (
            <button
              key={item.pin}
              onClick={() => { setSearchQuery(item.pin); nativeFeedback.tap(); }}
              className={`px-2.5 py-1 rounded-full border whitespace-nowrap font-semibold transition-all ${
                searchQuery === item.pin
                  ? 'bg-teal-700 text-white border-teal-600 shadow-xs'
                  : 'bg-slate-50 text-slate-600 border-slate-200 hover:bg-slate-100 hover:border-slate-300'
              }`}
            >
              {t('patient.home.cityPin', { city: item.label, pin: item.pin })}
            </button>
          ))}
        </div>}
      </div>

      <SpecialtyHelper categories={categories} onSuggest={setSelectedCategory} />

      {/* Specialties Horizontal Scroll Chips */}
      <div className="space-y-2">
        <div className="flex items-center justify-between px-1">
          <span className="text-xs font-bold text-slate-800">{t('patient.home.chooseSpecialty')}</span>
          {selectedCategory !== 'all' && (
            <button
              onClick={() => setSelectedCategory('all')}
              className="text-[11px] text-teal-700 font-bold hover:underline"
            >
              {t('patient.home.resetSpecialty')}
            </button>
          )}
        </div>

        <div className="flex items-center space-x-2 overflow-x-auto no-scrollbar pb-1">
          <button
            onClick={() => { setSelectedCategory('all'); nativeFeedback.tap(); }}
            className={`px-3.5 py-2 rounded-2xl text-xs font-bold whitespace-nowrap border transition-all ${
              selectedCategory === 'all'
                ? 'bg-teal-700 text-white border-teal-600 shadow-sm shadow-teal-600/20'
                : 'bg-white text-slate-700 border-slate-200 hover:bg-slate-50 hover:border-slate-300'
            }`}
          >
            {t('patient.home.allSpecialties')}
          </button>

          {categories.map((cat) => (
            <button
              key={cat.id}
              onClick={() => { setSelectedCategory(cat.id); nativeFeedback.tap(); }}
              className={`px-3.5 py-2 rounded-2xl text-xs font-bold whitespace-nowrap border transition-all flex items-center space-x-1.5 ${
                selectedCategory === cat.id
                  ? 'bg-teal-700 text-white border-teal-600 shadow-sm shadow-teal-600/20'
                  : 'bg-white text-slate-700 border-slate-200 hover:bg-slate-50 hover:border-slate-300'
              }`}
            >
              <Stethoscope className="w-3.5 h-3.5 text-teal-700" />
              <span>{specialtyName(cat)}</span>
            </button>
          ))}
        </div>
      </div>

      {/* Quick Filter Buttons */}
      <div className="flex items-center space-x-2 text-[11px]">
        <button
          onClick={() => { setFilterRating4Plus(!filterRating4Plus); nativeFeedback.tap(); }}
          className={`px-3 py-1.5 rounded-xl border flex items-center space-x-1 font-bold transition-all ${
            filterRating4Plus
              ? 'bg-amber-50 text-amber-900 border-amber-300 shadow-xs'
              : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-50'
          }`}
        >
          <Star className="w-3.5 h-3.5 fill-amber-400 text-amber-400" />
          <span>{t('patient.home.topRated')}</span>
        </button>

        <button
          onClick={() => { setFilterBudgetUnder500(!filterBudgetUnder500); nativeFeedback.tap(); }}
          className={`px-3 py-1.5 rounded-xl border font-bold transition-all ${
            filterBudgetUnder500
              ? 'bg-emerald-50 text-emerald-900 border-emerald-300 shadow-xs'
              : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-50'
          }`}
        >
          <span>{t('patient.home.lowFee', { fee: format.money(500) })}</span>
        </button>

        <span className="text-slate-600 text-[11px] ml-auto font-semibold">
          {t('patient.home.clinicCount', { count: format.number(filteredClinics.length) })}
        </span>
      </div>

      {/* Clinics & Doctors List */}
      <div className="space-y-4">
        {filteredClinics.length === 0 ? (
          <div className="bg-white p-8 rounded-3xl border border-slate-200 text-center space-y-3 shadow-xs">
            <AlertCircle className="w-10 h-10 text-amber-800 mx-auto" />
            <h4 className="text-sm font-bold text-slate-800">{t('patient.home.noClinics')}</h4>
            <p className="text-xs text-slate-600 max-w-sm mx-auto">
              {t('patient.home.noClinicsHelp')}
            </p>
            <button
              onClick={() => { setSearchQuery(''); setSelectedCategory('all'); setFilterRating4Plus(false); setFilterBudgetUnder500(false); }}
              className="bg-teal-700 hover:bg-teal-800 text-white text-xs font-bold px-4 py-2 rounded-2xl shadow-xs transition-all"
            >
              {t('patient.home.clearSearch')}
            </button>
          </div>
        ) : (
          filteredClinics.map((clinic) => {
            const clinicDoctors = doctors.filter((d) => d.associatedClinicIds.includes(clinic.id));
            return (
              <div
                key={clinic.id}
                className="bg-white rounded-3xl border border-slate-200/90 overflow-hidden shadow-xs hover:shadow-md hover:border-teal-200 transition-all"
              >
                {/* Clinic Header Banner */}
                <div 
                  onClick={() => { onSelectClinic(clinic); nativeFeedback.tap(); }}
                  className="p-4 border-b border-slate-100 cursor-pointer hover:bg-slate-50/70 transition-colors"
                >
                  <div className="flex items-start justify-between">
                    <div>
                      <div className="flex items-center space-x-2">
                        <h3 className="text-base font-extrabold text-slate-900 tracking-tight hover:text-teal-700 transition-colors">
                          {clinic.name}
                        </h3>
                        <ShieldCheck className="w-4 h-4 text-teal-700 shrink-0" aria-label={t('common.label.verified')} />
                      </div>

                      <p className="text-xs text-slate-600 flex items-center space-x-1 mt-1 font-medium">
                        <MapPin className="w-3.5 h-3.5 text-slate-600 shrink-0" />
                        <span>{t('common.label.addressPin', { address: clinic.address, pin: clinic.pinCode })}</span>
                      </p>
                    </div>

                    <span className="bg-teal-50 text-teal-700 text-[10px] font-extrabold px-2.5 py-1 rounded-full border border-teal-200 shrink-0">
                      {t('patient.home.radius', { km: format.number(clinic.serviceRadiusKm) })}
                    </span>
                  </div>

                  {/* Facilities Badges */}
                  <div className="flex flex-wrap gap-1.5 mt-3">
                    {clinic.facilities.map((fac) => (
                      <span
                        key={fac}
                        className="bg-slate-100 text-slate-700 text-[10px] font-semibold px-2.5 py-0.5 rounded-full border border-slate-200/60"
                      >
                        {fac}
                      </span>
                    ))}
                  </div>

                  <div className="flex items-center justify-between mt-3 text-[11px] text-slate-600 pt-2.5 border-t border-slate-100 font-medium">
                    <span className="flex items-center space-x-1.5">
                      <Clock className="w-3.5 h-3.5 text-amber-800" />
                      <span>{clinic.openingHours}</span>
                    </span>
                    {/* The press also reaches the card around this button, which opens the clinic. */}
                    <button type="button" className={`text-teal-800 font-bold flex min-h-12 shrink-0 items-center space-x-0.5 ${focusRing}`}>
                      <span>{t('patient.home.viewClinic')}</span>
                      <span className="sr-only">{clinic.name}</span>
                      <ChevronRight className="w-3.5 h-3.5" aria-hidden="true" />
                    </button>
                  </div>
                </div>

                {/* Available Doctors Roster in this Clinic */}
                <div className="p-3.5 bg-slate-50/60 space-y-2.5">
                  <div className="flex items-center justify-between text-[11px] font-extrabold text-slate-600 px-1 tracking-wider uppercase">
                    <span>{t('patient.home.doctorsHere', { count: format.number(clinicDoctors.length) })}</span>
                    <span className="text-teal-700 font-bold lowercase">{t('common.label.verified')}</span>
                  </div>

                  {clinicDoctors.map((doctor) => (
                    <div
                      key={doctor.id}
                      className="bg-white border border-slate-200/80 rounded-2xl p-3.5 flex items-center justify-between hover:border-teal-300 hover:shadow-xs transition-all"
                    >
                      <div className="flex items-center space-x-3">
                        <Avatar name={doctor.name} />
                        <div>
                          <div className="flex items-center space-x-1.5">
                            <h4 className="text-xs font-extrabold text-slate-900">{doctor.name}</h4>
                            <span className="text-[9px] bg-slate-100 text-slate-600 font-mono font-bold px-1.5 py-0.2 rounded border border-slate-200">
                              {doctor.registrationNumber}
                            </span>
                          </div>

                          <p className="text-[11px] text-slate-600 font-semibold">
                            {doctor.qualification} &bull; {doctor.specialization}
                          </p>

                          <div className="flex items-center space-x-2 text-[10px] text-slate-600 mt-0.5 font-medium">
                            <span className="flex items-center space-x-0.5 text-amber-800 font-extrabold">
                              <Star className="w-3 h-3 fill-amber-400 text-amber-400" />
                              <span>{format.rating(doctor.rating)}</span>
                              <span className="text-slate-600 font-normal">({format.number(doctor.reviewCount)})</span>
                            </span>
                            <span>&bull;</span>
                            <span>{t('common.label.years', { count: format.number(doctor.experienceYears) })}</span>
                            <span>&bull;</span>
                            <span className="text-emerald-700 font-extrabold">{format.money(doctor.consultationFee)}</span>
                          </div>
                        </div>
                      </div>

                      <button
                        onClick={() => { onSelectDoctor(doctor, clinic); nativeFeedback.tap(); }}
                        className="bg-teal-700 hover:bg-teal-800 text-white text-xs font-bold px-3.5 py-2 rounded-xl shadow-sm shadow-teal-600/20 shrink-0 active:scale-95 transition-transform"
                      >
                        {t('patient.home.book')}
                      </button>
                    </div>
                  ))}
                </div>
              </div>
            );
          })
        )}
      </div>
    </div>
  );
};
