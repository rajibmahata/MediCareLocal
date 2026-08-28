import React, { useState, useEffect } from 'react';
import { 
  Search, 
  MapPin, 
  Sparkles, 
  Star, 
  Clock, 
  ShieldCheck, 
  ChevronRight, 
  Filter, 
  Crosshair, 
  Calendar, 
  Phone, 
  CheckCircle2,
  Stethoscope,
  Activity,
  AlertCircle,
  Ticket
} from 'lucide-react';
import { Clinic, Doctor, DoctorCategory, Booking, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { triageSymptomsOffline } from '../../services/aiTriage';

interface PatientHomeProps {
  currentLanguage: LanguageCode;
  onSelectClinic: (clinic: Clinic) => void;
  onSelectDoctor: (doctor: Doctor, clinic: Clinic) => void;
  onOpenMyBookings: () => void;
}

export const PatientHome: React.FC<PatientHomeProps> = ({
  currentLanguage,
  onSelectClinic,
  onSelectDoctor,
  onOpenMyBookings,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [clinics, setClinics] = useState<Clinic[]>([]);
  const [doctors, setDoctors] = useState<Doctor[]>([]);
  const [categories, setCategories] = useState<DoctorCategory[]>([]);
  const [activeBookings, setActiveBookings] = useState<Booking[]>([]);

  // Search & Filters State
  const [searchQuery, setSearchQuery] = useState<string>('560034');
  const [selectedCategory, setSelectedCategory] = useState<string>('all');
  const [symptomInput, setSymptomInput] = useState<string>('');
  const [triageSuggestion, setTriageSuggestion] = useState<string | null>(null);
  const [isLocating, setIsLocating] = useState<boolean>(false);
  const [filterRating4Plus, setFilterRating4Plus] = useState<boolean>(false);
  const [filterBudgetUnder500, setFilterBudgetUnder500] = useState<boolean>(false);

  useEffect(() => {
    loadData();
  }, []);

  const loadData = async () => {
    const [cList, dList, catList, bList] = await Promise.all([
      dbService.getApprovedClinics(),
      dbService.getDoctors(),
      dbService.getCategories(),
      dbService.getBookings(),
    ]);
    setClinics(cList);
    setDoctors(dList);
    setCategories(catList);
    setActiveBookings(bList.filter((b) => b.status === 'waiting' || b.status === 'in_progress' || b.status === 'booked'));
  };

  const handleSymptomTriage = () => {
    if (!symptomInput.trim()) return;
    nativeFeedback.tap();
    const result = triageSymptomsOffline(symptomInput);
    setSelectedCategory(result.suggestedCategoryId);
    setTriageSuggestion(`${result.categoryName} (${result.reasoning})`);
  };

  const handleDetectLocation = () => {
    nativeFeedback.tap();
    setIsLocating(true);
    if ('geolocation' in navigator) {
      navigator.geolocation.getCurrentPosition(
        () => {
          setIsLocating(false);
          setSearchQuery('560034'); // Koramangala Bengaluru sample PIN
          nativeFeedback.success();
        },
        () => {
          // Simulated fallback location
          setTimeout(() => {
            setIsLocating(false);
            setSearchQuery('560034');
            nativeFeedback.success();
          }, 600);
        }
      );
    } else {
      setIsLocating(false);
      setSearchQuery('560034');
    }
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
          className="bg-gradient-to-r from-teal-900/90 to-slate-900 border border-teal-500/50 p-3 rounded-2xl flex items-center justify-between shadow-xl cursor-pointer hover:border-teal-400 transition-all"
        >
          <div className="flex items-center space-x-3">
            <div className="w-10 h-10 rounded-xl bg-teal-500/20 text-teal-300 flex items-center justify-center border border-teal-500/30 shrink-0">
              <Ticket className="w-5 h-5" />
            </div>
            <div>
              <div className="flex items-center space-x-2">
                <span className="text-xs font-extrabold text-teal-200">
                  {activeBookings[0].serialNumber} (Token #{activeBookings[0].queueToken})
                </span>
                <span className="bg-emerald-950 text-emerald-300 text-[10px] font-bold px-1.5 py-0.2 rounded border border-emerald-700/50 uppercase">
                  {activeBookings[0].status.replace('_', ' ')}
                </span>
              </div>
              <p className="text-[11px] text-slate-300">
                {activeBookings[0].doctorName} &bull; {activeBookings[0].clinicName}
              </p>
            </div>
          </div>
          <ChevronRight className="w-5 h-5 text-teal-400" />
        </div>
      )}

      {/* Hero Search Box */}
      <div className="bg-slate-950/80 p-3.5 rounded-2xl border border-slate-800 space-y-2.5">
        <div className="flex items-center justify-between">
          <label className="text-xs font-bold text-slate-200 flex items-center space-x-1.5">
            <MapPin className="w-3.5 h-3.5 text-teal-400" />
            <span>Search Clinics by PIN Code / Area</span>
          </label>
          <button
            onClick={handleDetectLocation}
            disabled={isLocating}
            className="text-[11px] text-teal-400 hover:text-teal-300 font-semibold flex items-center space-x-1 transition-colors"
          >
            <Crosshair className={`w-3 h-3 ${isLocating ? 'animate-spin' : ''}`} />
            <span>{isLocating ? t.locating : t.detectLocation}</span>
          </button>
        </div>

        <div className="relative">
          <input
            type="text"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder={t.searchPlaceholder}
            className="w-full bg-slate-900 border border-slate-700 focus:border-teal-500 rounded-xl px-3.5 py-2.5 pl-9 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none shadow-inner"
          />
          <Search className="w-4 h-4 text-slate-400 absolute left-3 top-3" />
          {searchQuery && (
            <button
              onClick={() => setSearchQuery('')}
              className="text-[10px] text-slate-400 hover:text-white absolute right-3 top-3 font-semibold"
            >
              Clear
            </button>
          )}
        </div>

        {/* Quick Indian Metros PIN Shortcuts */}
        <div className="flex items-center space-x-1.5 overflow-x-auto no-scrollbar text-[10px] pt-0.5">
          <span className="text-slate-400 font-medium whitespace-nowrap">Try PIN:</span>
          {[
            { pin: '560034', label: 'Bengaluru' },
            { pin: '110016', label: 'Delhi' },
            { pin: '700029', label: 'Kolkata' },
            { pin: '400050', label: 'Mumbai' },
            { pin: '600018', label: 'Chennai' },
          ].map((item) => (
            <button
              key={item.pin}
              onClick={() => { setSearchQuery(item.pin); nativeFeedback.tap(); }}
              className={`px-2 py-0.5 rounded-full border whitespace-nowrap font-medium transition-all ${
                searchQuery === item.pin
                  ? 'bg-teal-600 text-white border-teal-500'
                  : 'bg-slate-900 text-slate-300 border-slate-700 hover:border-slate-600'
              }`}
            >
              {item.label} ({item.pin})
            </button>
          ))}
        </div>
      </div>

      {/* AI Smart Symptom Assistant Triage Bar */}
      <div className="bg-gradient-to-r from-teal-950/60 via-slate-900 to-indigo-950/60 p-3 rounded-2xl border border-teal-800/40 space-y-2 shadow-lg">
        <div className="flex items-center space-x-1.5">
          <Sparkles className="w-4 h-4 text-amber-400 animate-pulse" />
          <span className="text-xs font-bold text-slate-100">AI Symptom Assistant & Specialty Matcher</span>
          <span className="text-[9px] bg-teal-900/90 text-teal-300 font-bold px-1 rounded">Offline Ready</span>
        </div>

        <div className="flex items-center space-x-1.5">
          <input
            type="text"
            value={symptomInput}
            onChange={(e) => setSymptomInput(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && handleSymptomTriage()}
            placeholder="Type symptoms (e.g. fever & cough, knee joint swelling, baby fever)..."
            className="flex-1 bg-slate-950/90 border border-slate-700/80 focus:border-teal-400 rounded-xl px-3 py-1.5 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none"
          />
          <button
            onClick={handleSymptomTriage}
            className="bg-teal-600 hover:bg-teal-500 text-white font-bold px-3 py-1.5 rounded-xl text-xs flex items-center space-x-1 shrink-0"
          >
            <span>Match</span>
          </button>
        </div>

        {triageSuggestion && (
          <div className="bg-teal-950/90 border border-teal-700/60 p-2 rounded-xl text-[11px] text-teal-200 flex items-start space-x-2">
            <CheckCircle2 className="w-3.5 h-3.5 text-teal-400 shrink-0 mt-0.5" />
            <div>
              <span className="font-bold text-white">Recommended Specialty: </span>
              <span>{triageSuggestion}</span>
            </div>
          </div>
        )}
      </div>

      {/* Specialties Horizontal Scroll Chips */}
      <div className="space-y-1.5">
        <div className="flex items-center justify-between px-1">
          <span className="text-xs font-bold text-slate-200">Select Specialty</span>
          {selectedCategory !== 'all' && (
            <button
              onClick={() => setSelectedCategory('all')}
              className="text-[11px] text-teal-400 font-semibold hover:underline"
            >
              Reset to All
            </button>
          )}
        </div>

        <div className="flex items-center space-x-2 overflow-x-auto no-scrollbar pb-1">
          <button
            onClick={() => { setSelectedCategory('all'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-xl text-xs font-semibold whitespace-nowrap border transition-all ${
              selectedCategory === 'all'
                ? 'bg-teal-600 text-white border-teal-500 shadow-md'
                : 'bg-slate-950 text-slate-300 border-slate-800 hover:border-slate-700'
            }`}
          >
            {t.allSpecialties}
          </button>

          {categories.map((cat) => (
            <button
              key={cat.id}
              onClick={() => { setSelectedCategory(cat.id); nativeFeedback.tap(); }}
              className={`px-3 py-1.5 rounded-xl text-xs font-semibold whitespace-nowrap border transition-all flex items-center space-x-1.5 ${
                selectedCategory === cat.id
                  ? 'bg-teal-600 text-white border-teal-500 shadow-md'
                  : 'bg-slate-950 text-slate-300 border-slate-800 hover:border-slate-700'
              }`}
            >
              <Stethoscope className="w-3 h-3 text-teal-400" />
              <span>{cat.name}</span>
            </button>
          ))}
        </div>
      </div>

      {/* Quick Filter Buttons */}
      <div className="flex items-center space-x-2 text-[11px]">
        <button
          onClick={() => { setFilterRating4Plus(!filterRating4Plus); nativeFeedback.tap(); }}
          className={`px-2.5 py-1 rounded-lg border flex items-center space-x-1 font-semibold transition-all ${
            filterRating4Plus
              ? 'bg-amber-950 text-amber-300 border-amber-600'
              : 'bg-slate-950 text-slate-400 border-slate-800'
          }`}
        >
          <Star className="w-3 h-3 fill-amber-400 text-amber-400" />
          <span>Top Rated (4.8+)</span>
        </button>

        <button
          onClick={() => { setFilterBudgetUnder500(!filterBudgetUnder500); nativeFeedback.tap(); }}
          className={`px-2.5 py-1 rounded-lg border font-semibold transition-all ${
            filterBudgetUnder500
              ? 'bg-emerald-950 text-emerald-300 border-emerald-600'
              : 'bg-slate-950 text-slate-400 border-slate-800'
          }`}
        >
          <span>Under ₹500 Fee</span>
        </button>

        <span className="text-slate-500 text-[10px] ml-auto font-medium">
          {filteredClinics.length} clinics found
        </span>
      </div>

      {/* Clinics & Doctors List */}
      <div className="space-y-3.5">
        {filteredClinics.length === 0 ? (
          <div className="bg-slate-950 p-6 rounded-2xl border border-slate-800 text-center space-y-2">
            <AlertCircle className="w-8 h-8 text-amber-400 mx-auto" />
            <h4 className="text-sm font-bold text-slate-200">No clinics found in PIN &quot;{searchQuery}&quot;</h4>
            <p className="text-xs text-slate-400">
              Try searching a nearby PIN code (e.g. 560034 Koramangala or 110016 Hauz Khas) or reset filters.
            </p>
            <button
              onClick={() => { setSearchQuery('560034'); setSelectedCategory('all'); }}
              className="bg-teal-600 text-white text-xs font-bold px-3 py-1.5 rounded-xl mt-2"
            >
              Reset to 560034 (Bengaluru)
            </button>
          </div>
        ) : (
          filteredClinics.map((clinic) => {
            const clinicDoctors = doctors.filter((d) => d.associatedClinicIds.includes(clinic.id));
            return (
              <div
                key={clinic.id}
                className="bg-slate-950 rounded-2xl border border-slate-800/90 overflow-hidden shadow-xl hover:border-slate-700 transition-all"
              >
                {/* Clinic Header Banner */}
                <div 
                  onClick={() => { onSelectClinic(clinic); nativeFeedback.tap(); }}
                  className="p-3.5 border-b border-slate-800/80 cursor-pointer hover:bg-slate-900/60 transition-colors"
                >
                  <div className="flex items-start justify-between">
                    <div>
                      <div className="flex items-center space-x-1.5">
                        <h3 className="text-sm font-bold text-white tracking-tight hover:text-teal-300 transition-colors">
                          {clinic.name}
                        </h3>
                        <ShieldCheck className="w-4 h-4 text-teal-400 shrink-0" title="Verified by Municipal Health Authority" />
                      </div>

                      <p className="text-xs text-slate-400 flex items-center space-x-1 mt-0.5">
                        <MapPin className="w-3 h-3 text-slate-400 shrink-0" />
                        <span>{clinic.address}, PIN {clinic.pinCode}</span>
                      </p>
                    </div>

                    <span className="bg-teal-950 text-teal-300 text-[10px] font-bold px-2 py-0.5 rounded-full border border-teal-800 shrink-0">
                      {clinic.serviceRadiusKm} km radius
                    </span>
                  </div>

                  {/* Facilities Badges */}
                  <div className="flex flex-wrap gap-1 mt-2.5">
                    {clinic.facilities.map((fac) => (
                      <span
                        key={fac}
                        className="bg-slate-900 text-slate-300 text-[10px] px-2 py-0.5 rounded-md border border-slate-800"
                      >
                        {fac}
                      </span>
                    ))}
                  </div>

                  <div className="flex items-center justify-between mt-2.5 text-[11px] text-slate-400 pt-2 border-t border-slate-900">
                    <span className="flex items-center space-x-1">
                      <Clock className="w-3 h-3 text-amber-400" />
                      <span>{clinic.openingHours}</span>
                    </span>
                    <span className="text-teal-400 font-semibold flex items-center space-x-0.5">
                      <span>View Details</span>
                      <ChevronRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </div>

                {/* Available Doctors Roster in this Clinic */}
                <div className="p-3 bg-slate-900/40 space-y-2">
                  <div className="flex items-center justify-between text-[11px] font-bold text-slate-400 px-1">
                    <span>AVAILABLE DOCTORS ({clinicDoctors.length})</span>
                    <span className="text-teal-400 font-normal">State Reg. Verified</span>
                  </div>

                  {clinicDoctors.map((doctor) => (
                    <div
                      key={doctor.id}
                      className="bg-slate-950/90 border border-slate-800 rounded-xl p-3 flex items-center justify-between hover:border-teal-700/60 transition-all"
                    >
                      <div className="flex items-center space-x-3">
                        <img
                          src={doctor.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=120&q=80'}
                          alt={doctor.name}
                          referrerPolicy="no-referrer"
                          className="w-11 h-11 rounded-xl object-cover border border-slate-700"
                        />
                        <div>
                          <div className="flex items-center space-x-1.5">
                            <h4 className="text-xs font-bold text-slate-100">{doctor.name}</h4>
                            <span className="text-[9px] bg-slate-800 text-teal-300 font-mono px-1 rounded">
                              {doctor.registrationNumber}
                            </span>
                          </div>

                          <p className="text-[11px] text-slate-400 font-medium">
                            {doctor.qualification} &bull; {doctor.specialization}
                          </p>

                          <div className="flex items-center space-x-2 text-[10px] text-slate-400 mt-0.5">
                            <span className="flex items-center space-x-0.5 text-amber-300 font-bold">
                              <Star className="w-3 h-3 fill-amber-400 text-amber-400" />
                              <span>{doctor.rating}</span>
                              <span className="text-slate-500">({doctor.reviewCount})</span>
                            </span>
                            <span>&bull;</span>
                            <span>{doctor.experienceYears} yrs exp</span>
                            <span>&bull;</span>
                            <span className="text-emerald-400 font-bold">₹{doctor.consultationFee}</span>
                          </div>
                        </div>
                      </div>

                      <button
                        onClick={() => { onSelectDoctor(doctor, clinic); nativeFeedback.tap(); }}
                        className="bg-teal-600 hover:bg-teal-500 text-white text-xs font-bold px-3 py-1.5 rounded-xl shadow-md shadow-teal-950 shrink-0 active:scale-95 transition-transform"
                      >
                        Book Token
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
