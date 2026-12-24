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
import { AiTriageAssistantModal } from '../ai/AiTriageAssistantModal';

interface PatientHomeProps {
  currentLanguage: LanguageCode;
  onSelectClinic: (clinic: Clinic) => void;
  onSelectDoctor: (doctor: Doctor, clinic: Clinic) => void;
  onOpenMyBookings: () => void;
  onOpenAccount?: () => void;
}

export const PatientHome: React.FC<PatientHomeProps> = ({
  currentLanguage,
  onSelectClinic,
  onSelectDoctor,
  onOpenMyBookings,
  onOpenAccount,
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
  const [showAiModal, setShowAiModal] = useState<boolean>(false);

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

  if (showAiModal) {
    return (
      <AiTriageAssistantModal
        onClose={() => setShowAiModal(false)}
        onSelectDoctor={(doc) => {
          const cln = clinics.find((c) => doc.associatedClinicIds.includes(c.id)) || clinics[0];
          onSelectDoctor(doc, cln);
        }}
      />
    );
  }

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
                  {activeBookings[0].serialNumber} (Token #{activeBookings[0].queueToken})
                </span>
                <span className="bg-white/20 text-white text-[10px] font-bold px-2 py-0.5 rounded-full uppercase tracking-wider">
                  {activeBookings[0].status.replace('_', ' ')}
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

      {/* Patient Health Profile & My Bookings Quick Navigation Bar */}
      <div className="grid grid-cols-2 gap-2">
        <button
          onClick={() => { onOpenMyBookings(); nativeFeedback.tap(); }}
          className="bg-white border border-slate-200/80 hover:border-teal-500/40 p-3 rounded-2xl flex items-center space-x-2.5 text-left transition-all cursor-pointer shadow-xs group"
        >
          <div className="w-8 h-8 rounded-xl bg-teal-50 text-teal-700 flex items-center justify-center group-hover:bg-teal-600 group-hover:text-white transition-colors">
            <Ticket className="w-4 h-4" />
          </div>
          <div>
            <h4 className="text-xs font-extrabold text-slate-900 leading-tight">My OPD Tokens</h4>
            <p className="text-[10px] text-slate-500">Live queue &amp; appointments</p>
          </div>
        </button>

        <button
          onClick={() => { if (onOpenAccount) onOpenAccount(); nativeFeedback.tap(); }}
          className="bg-white border border-slate-200/80 hover:border-[#003d9b]/40 p-3 rounded-2xl flex items-center space-x-2.5 text-left transition-all cursor-pointer shadow-xs group"
        >
          <div className="w-8 h-8 rounded-xl bg-[#eff4ff] text-[#003d9b] flex items-center justify-center group-hover:bg-[#003d9b] group-hover:text-white transition-colors">
            <Activity className="w-4 h-4" />
          </div>
          <div>
            <h4 className="text-xs font-extrabold text-slate-900 leading-tight">Customer Account</h4>
            <p className="text-[10px] text-slate-500">Family &amp; Health Records</p>
          </div>
        </button>
      </div>

      {/* Hero Search Box */}
      <div className="bg-white p-4 rounded-3xl border border-slate-200/80 shadow-xs space-y-3">
        <div className="flex items-center justify-between">
          <label className="text-xs font-bold text-slate-800 flex items-center space-x-1.5">
            <MapPin className="w-4 h-4 text-teal-600" />
            <span>Search Verified Clinics by PIN / Area</span>
          </label>
          <button
            onClick={handleDetectLocation}
            disabled={isLocating}
            className="text-[11px] text-teal-700 hover:text-teal-800 font-bold flex items-center space-x-1 transition-colors"
          >
            <Crosshair className={`w-3.5 h-3.5 ${isLocating ? 'animate-spin text-teal-600' : 'text-teal-600'}`} />
            <span>{isLocating ? t.locating : t.detectLocation}</span>
          </button>
        </div>

        <div className="relative">
          <input
            type="text"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder={t.searchPlaceholder}
            className="w-full bg-slate-50 border border-slate-200 focus:border-teal-500 focus:bg-white rounded-2xl px-3.5 py-3 pl-10 text-xs text-slate-800 placeholder:text-slate-400 focus:outline-none transition-all shadow-xs"
          />
          <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-3.5" />
          {searchQuery && (
            <button
              onClick={() => setSearchQuery('')}
              className="text-[10px] text-slate-400 hover:text-slate-700 absolute right-3.5 top-3.5 font-bold bg-slate-200/80 px-1.5 py-0.5 rounded-full"
            >
              Clear
            </button>
          )}
        </div>

        {/* Quick Indian Metros PIN Shortcuts */}
        <div className="flex items-center space-x-1.5 overflow-x-auto no-scrollbar text-[11px] pt-0.5">
          <span className="text-slate-400 font-semibold text-[10px] whitespace-nowrap uppercase tracking-wider">Quick PIN:</span>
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
              className={`px-2.5 py-1 rounded-full border whitespace-nowrap font-semibold transition-all ${
                searchQuery === item.pin
                  ? 'bg-teal-600 text-white border-teal-600 shadow-xs'
                  : 'bg-slate-50 text-slate-600 border-slate-200 hover:bg-slate-100 hover:border-slate-300'
              }`}
            >
              {item.label} ({item.pin})
            </button>
          ))}
        </div>
      </div>

      {/* AI Smart Symptom Assistant Triage Bar */}
      <div className="bg-gradient-to-br from-teal-50 via-white to-emerald-50 p-4 rounded-3xl border border-teal-100 space-y-2.5 shadow-xs">
        <div className="flex items-center justify-between">
          <div className="flex items-center space-x-2">
            <div className="w-6 h-6 rounded-lg bg-teal-100 flex items-center justify-center text-teal-700">
              <Sparkles className="w-3.5 h-3.5" />
            </div>
            <span className="text-xs font-extrabold text-slate-800">AI Symptom Assistant & Specialist Matcher</span>
          </div>
          <button
            onClick={() => { setShowAiModal(true); nativeFeedback.tap(); }}
            className="bg-white hover:bg-teal-50 border border-teal-200 text-teal-700 text-[10px] font-bold px-2.5 py-1 rounded-xl flex items-center space-x-1 transition-all shadow-xs"
          >
            <span>Guided Chat</span>
            <Sparkles className="w-3 h-3 text-teal-600" />
          </button>
        </div>

        <div className="flex items-center space-x-2">
          <input
            type="text"
            value={symptomInput}
            onChange={(e) => setSymptomInput(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && handleSymptomTriage()}
            placeholder="Type symptoms (e.g. fever & cough, knee joint swelling, baby rash)..."
            className="flex-1 bg-white border border-slate-200 focus:border-teal-500 rounded-2xl px-3.5 py-2 text-xs text-slate-800 placeholder:text-slate-400 focus:outline-none shadow-xs"
          />
          <button
            onClick={handleSymptomTriage}
            className="bg-teal-600 hover:bg-teal-700 text-white font-bold px-3.5 py-2 rounded-2xl text-xs flex items-center space-x-1 shrink-0 shadow-xs active:scale-95 transition-all"
          >
            <span>Match</span>
          </button>
        </div>

        {triageSuggestion && (
          <div className="bg-teal-50 border border-teal-200 p-2.5 rounded-2xl text-[11px] text-teal-900 flex items-start space-x-2">
            <CheckCircle2 className="w-4 h-4 text-teal-600 shrink-0 mt-0.5" />
            <div>
              <span className="font-bold">Recommended Specialist: </span>
              <span>{triageSuggestion}</span>
            </div>
          </div>
        )}
      </div>

      {/* Specialties Horizontal Scroll Chips */}
      <div className="space-y-2">
        <div className="flex items-center justify-between px-1">
          <span className="text-xs font-bold text-slate-800">Select Specialty</span>
          {selectedCategory !== 'all' && (
            <button
              onClick={() => setSelectedCategory('all')}
              className="text-[11px] text-teal-600 font-bold hover:underline"
            >
              Reset to All
            </button>
          )}
        </div>

        <div className="flex items-center space-x-2 overflow-x-auto no-scrollbar pb-1">
          <button
            onClick={() => { setSelectedCategory('all'); nativeFeedback.tap(); }}
            className={`px-3.5 py-2 rounded-2xl text-xs font-bold whitespace-nowrap border transition-all ${
              selectedCategory === 'all'
                ? 'bg-teal-600 text-white border-teal-600 shadow-sm shadow-teal-600/20'
                : 'bg-white text-slate-700 border-slate-200 hover:bg-slate-50 hover:border-slate-300'
            }`}
          >
            {t.allSpecialties}
          </button>

          {categories.map((cat) => (
            <button
              key={cat.id}
              onClick={() => { setSelectedCategory(cat.id); nativeFeedback.tap(); }}
              className={`px-3.5 py-2 rounded-2xl text-xs font-bold whitespace-nowrap border transition-all flex items-center space-x-1.5 ${
                selectedCategory === cat.id
                  ? 'bg-teal-600 text-white border-teal-600 shadow-sm shadow-teal-600/20'
                  : 'bg-white text-slate-700 border-slate-200 hover:bg-slate-50 hover:border-slate-300'
              }`}
            >
              <Stethoscope className="w-3.5 h-3.5 text-teal-600" />
              <span>{cat.name}</span>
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
          <span>Top Rated (4.8+)</span>
        </button>

        <button
          onClick={() => { setFilterBudgetUnder500(!filterBudgetUnder500); nativeFeedback.tap(); }}
          className={`px-3 py-1.5 rounded-xl border font-bold transition-all ${
            filterBudgetUnder500
              ? 'bg-emerald-50 text-emerald-900 border-emerald-300 shadow-xs'
              : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-50'
          }`}
        >
          <span>Under ₹500 Fee</span>
        </button>

        <span className="text-slate-400 text-[11px] ml-auto font-semibold">
          {filteredClinics.length} clinics
        </span>
      </div>

      {/* Clinics & Doctors List */}
      <div className="space-y-4">
        {filteredClinics.length === 0 ? (
          <div className="bg-white p-8 rounded-3xl border border-slate-200 text-center space-y-3 shadow-xs">
            <AlertCircle className="w-10 h-10 text-amber-500 mx-auto" />
            <h4 className="text-sm font-bold text-slate-800">No clinics found in PIN &quot;{searchQuery}&quot;</h4>
            <p className="text-xs text-slate-500 max-w-sm mx-auto">
              Try searching another nearby PIN code (e.g. 560034 Koramangala or 110016 Hauz Khas) or reset filters.
            </p>
            <button
              onClick={() => { setSearchQuery('560034'); setSelectedCategory('all'); }}
              className="bg-teal-600 hover:bg-teal-700 text-white text-xs font-bold px-4 py-2 rounded-2xl shadow-xs transition-all"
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
                        <ShieldCheck className="w-4 h-4 text-teal-600 shrink-0" aria-label="Verified by Municipal Health Authority" />
                      </div>

                      <p className="text-xs text-slate-500 flex items-center space-x-1 mt-1 font-medium">
                        <MapPin className="w-3.5 h-3.5 text-slate-400 shrink-0" />
                        <span>{clinic.address}, PIN {clinic.pinCode}</span>
                      </p>
                    </div>

                    <span className="bg-teal-50 text-teal-700 text-[10px] font-extrabold px-2.5 py-1 rounded-full border border-teal-200 shrink-0">
                      {clinic.serviceRadiusKm} km radius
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

                  <div className="flex items-center justify-between mt-3 text-[11px] text-slate-500 pt-2.5 border-t border-slate-100 font-medium">
                    <span className="flex items-center space-x-1.5">
                      <Clock className="w-3.5 h-3.5 text-amber-500" />
                      <span>{clinic.openingHours}</span>
                    </span>
                    <span className="text-teal-700 font-bold flex items-center space-x-0.5 hover:translate-x-0.5 transition-transform">
                      <span>View Clinic Details</span>
                      <ChevronRight className="w-3.5 h-3.5" />
                    </span>
                  </div>
                </div>

                {/* Available Doctors Roster in this Clinic */}
                <div className="p-3.5 bg-slate-50/60 space-y-2.5">
                  <div className="flex items-center justify-between text-[11px] font-extrabold text-slate-500 px-1 tracking-wider uppercase">
                    <span>Doctors in Chamber ({clinicDoctors.length})</span>
                    <span className="text-teal-700 font-bold lowercase">State Verified</span>
                  </div>

                  {clinicDoctors.map((doctor) => (
                    <div
                      key={doctor.id}
                      className="bg-white border border-slate-200/80 rounded-2xl p-3.5 flex items-center justify-between hover:border-teal-300 hover:shadow-xs transition-all"
                    >
                      <div className="flex items-center space-x-3">
                        <img
                          src={doctor.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=120&q=80'}
                          alt={doctor.name}
                          referrerPolicy="no-referrer"
                          className="w-12 h-12 rounded-2xl object-cover border border-slate-200 shrink-0"
                        />
                        <div>
                          <div className="flex items-center space-x-1.5">
                            <h4 className="text-xs font-extrabold text-slate-900">{doctor.name}</h4>
                            <span className="text-[9px] bg-slate-100 text-slate-600 font-mono font-bold px-1.5 py-0.2 rounded border border-slate-200">
                              {doctor.registrationNumber}
                            </span>
                          </div>

                          <p className="text-[11px] text-slate-500 font-semibold">
                            {doctor.qualification} &bull; {doctor.specialization}
                          </p>

                          <div className="flex items-center space-x-2 text-[10px] text-slate-500 mt-0.5 font-medium">
                            <span className="flex items-center space-x-0.5 text-amber-600 font-extrabold">
                              <Star className="w-3 h-3 fill-amber-400 text-amber-400" />
                              <span>{doctor.rating}</span>
                              <span className="text-slate-400 font-normal">({doctor.reviewCount})</span>
                            </span>
                            <span>&bull;</span>
                            <span>{doctor.experienceYears} yrs exp</span>
                            <span>&bull;</span>
                            <span className="text-emerald-700 font-extrabold">₹{doctor.consultationFee}</span>
                          </div>
                        </div>
                      </div>

                      <button
                        onClick={() => { onSelectDoctor(doctor, clinic); nativeFeedback.tap(); }}
                        className="bg-teal-600 hover:bg-teal-700 text-white text-xs font-bold px-3.5 py-2 rounded-xl shadow-sm shadow-teal-600/20 shrink-0 active:scale-95 transition-transform"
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
