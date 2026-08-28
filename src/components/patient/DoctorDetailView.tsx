import React, { useState, useEffect } from 'react';
import { 
  ArrowLeft, 
  Star, 
  ShieldCheck, 
  Award, 
  Globe, 
  Clock, 
  Calendar, 
  CheckCircle2, 
  MessageSquare, 
  Building2, 
  MapPin, 
  AlertCircle,
  HelpCircle,
  Ticket
} from 'lucide-react';
import { Doctor, Clinic, Slot, Review, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

interface DoctorDetailViewProps {
  doctor: Doctor;
  clinic: Clinic;
  currentLanguage: LanguageCode;
  onBack: () => void;
  onBookSlot: (slot: Slot) => void;
}

export const DoctorDetailView: React.FC<DoctorDetailViewProps> = ({
  doctor,
  clinic,
  currentLanguage,
  onBack,
  onBookSlot,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [slots, setSlots] = useState<Slot[]>([]);
  const [reviews, setReviews] = useState<Review[]>([]);
  const [selectedDate, setSelectedDate] = useState<string>(new Date().toISOString().split('T')[0]);
  const [showTransparencyInfo, setShowTransparencyInfo] = useState<boolean>(false);

  const today = new Date().toISOString().split('T')[0];
  const tomorrow = new Date(Date.now() + 86400000).toISOString().split('T')[0];

  useEffect(() => {
    loadDoctorData();
  }, [doctor.id, clinic.id, selectedDate]);

  const loadDoctorData = async () => {
    const [slotList, reviewList] = await Promise.all([
      dbService.getSlotsByDoctor(doctor.id, clinic.id, selectedDate),
      dbService.getReviewsByDoctor(doctor.id, false), // Public view shows only visible reviews
    ]);
    setSlots(slotList);
    setReviews(reviewList);
  };

  const handleSlotSelect = (slot: Slot) => {
    if (slot.status !== 'open') {
      nativeFeedback.warning();
      return;
    }
    nativeFeedback.tap();
    onBookSlot(slot);
  };

  return (
    <div className="space-y-4">
      {/* Top Back Navigation */}
      <div className="flex items-center justify-between">
        <button
          onClick={() => { onBack(); nativeFeedback.tap(); }}
          className="bg-slate-800 hover:bg-slate-700 text-slate-200 p-2 rounded-xl text-xs flex items-center space-x-1 transition-colors"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back to List</span>
        </button>

        <span className="bg-teal-950 text-teal-300 text-xs font-mono font-bold px-2.5 py-1 rounded-lg border border-teal-800">
          Fee: ₹{doctor.consultationFee}
        </span>
      </div>

      {/* Doctor Main Profile Card */}
      <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 shadow-xl space-y-3">
        <div className="flex items-start space-x-3.5">
          <img
            src={doctor.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=200&q=80'}
            alt={doctor.name}
            referrerPolicy="no-referrer"
            className="w-16 h-16 rounded-2xl object-cover border border-slate-700 shadow-md"
          />

          <div className="flex-1">
            <div className="flex items-center space-x-1.5">
              <h2 className="text-base font-extrabold text-white">{doctor.name}</h2>
              <ShieldCheck className="w-4 h-4 text-teal-400 shrink-0" title="State Medical Council Verified Doctor" />
            </div>

            <p className="text-xs text-teal-300 font-semibold">{doctor.qualification}</p>
            <p className="text-xs text-slate-400">{doctor.specialization}</p>

            <div className="flex items-center space-x-2 text-[10px] text-slate-400 mt-1 font-mono">
              <span className="bg-slate-900 px-1.5 py-0.5 rounded text-teal-300 border border-slate-800">
                Reg: {doctor.registrationNumber}
              </span>
              {doctor.hprId && (
                <span className="bg-indigo-950/80 px-1.5 py-0.5 rounded text-indigo-300 border border-indigo-800">
                  ABDM HPR Active
                </span>
              )}
            </div>
          </div>
        </div>

        {/* Experience, Languages, Rating Stats Grid */}
        <div className="grid grid-cols-3 gap-2 bg-slate-900/90 p-3 rounded-xl border border-slate-800 text-center">
          <div>
            <span className="text-[10px] text-slate-400">Experience</span>
            <p className="text-xs font-bold text-slate-200 mt-0.5">{doctor.experienceYears} Years</p>
          </div>

          <div className="border-x border-slate-800">
            <span className="text-[10px] text-slate-400">Patient Rating</span>
            <p className="text-xs font-bold text-amber-300 flex items-center justify-center space-x-0.5 mt-0.5">
              <Star className="w-3.5 h-3.5 fill-amber-400 text-amber-400" />
              <span>{doctor.rating}</span>
            </p>
          </div>

          <div>
            <span className="text-[10px] text-slate-400">Languages</span>
            <p className="text-xs font-bold text-slate-200 truncate mt-0.5">
              {doctor.languages.join(', ')}
            </p>
          </div>
        </div>

        {/* Doctor Bio */}
        <p className="text-xs text-slate-300 leading-relaxed bg-slate-900/40 p-2.5 rounded-xl border border-slate-900">
          {doctor.bio}
        </p>

        {/* Consulting Clinic Location */}
        <div className="flex items-center space-x-2 text-xs text-slate-300 bg-teal-950/40 border border-teal-900/80 p-2.5 rounded-xl">
          <Building2 className="w-4 h-4 text-teal-400 shrink-0" />
          <div className="truncate">
            <span className="font-bold text-white">{clinic.name}</span>
            <p className="text-[10px] text-slate-400 truncate">{clinic.address}</p>
          </div>
        </div>
      </div>

      {/* Appointment Slots Calendar */}
      <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 space-y-3 shadow-xl">
        <div className="flex items-center justify-between">
          <h3 className="text-xs font-bold text-slate-200 flex items-center space-x-1.5">
            <Calendar className="w-4 h-4 text-teal-400" />
            <span>Select OPD Appointment Slot</span>
          </h3>

          <div className="flex items-center space-x-1 bg-slate-900 p-1 rounded-xl border border-slate-800 text-[11px]">
            <button
              onClick={() => { setSelectedDate(today); nativeFeedback.tap(); }}
              className={`px-2.5 py-1 rounded-lg font-semibold transition-all ${
                selectedDate === today ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
              }`}
            >
              Today
            </button>
            <button
              onClick={() => { setSelectedDate(tomorrow); nativeFeedback.tap(); }}
              className={`px-2.5 py-1 rounded-lg font-semibold transition-all ${
                selectedDate === tomorrow ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
              }`}
            >
              Tomorrow
            </button>
          </div>
        </div>

        {/* Slots Grid */}
        <div className="grid grid-cols-2 sm:grid-cols-3 gap-2">
          {slots.length === 0 ? (
            <div className="col-span-full py-6 text-center text-slate-400 text-xs">
              No open slots available for this date.
            </div>
          ) : (
            slots.map((slot) => {
              const isAvailable = slot.status === 'open';
              const isHeld = slot.status === 'held';
              const isBooked = slot.status === 'booked';

              return (
                <button
                  key={slot.id}
                  disabled={!isAvailable}
                  onClick={() => handleSlotSelect(slot)}
                  className={`p-2.5 rounded-xl border text-left flex flex-col justify-between transition-all ${
                    isAvailable
                      ? 'bg-slate-900 border-slate-700 hover:border-teal-400 hover:bg-slate-800/80 active:scale-95 shadow-md cursor-pointer'
                      : isHeld
                      ? 'bg-amber-950/40 border-amber-800/60 text-amber-300 opacity-60 cursor-not-allowed'
                      : 'bg-slate-950 border-slate-900 text-slate-600 opacity-40 cursor-not-allowed'
                  }`}
                >
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-bold text-slate-100">{slot.startTime}</span>
                    <span
                      className={`text-[9px] font-bold px-1.5 py-0.2 rounded ${
                        isAvailable
                          ? 'bg-emerald-950 text-emerald-300 border border-emerald-800'
                          : isHeld
                          ? 'bg-amber-900 text-amber-200'
                          : 'bg-slate-800 text-slate-400'
                      }`}
                    >
                      {isAvailable ? 'Available' : isHeld ? 'Held' : 'Booked'}
                    </span>
                  </div>
                  <span className="text-[10px] text-teal-400 font-semibold mt-1">₹{slot.price} (Pay at Clinic)</span>
                </button>
              );
            })
          )}
        </div>
      </div>

      {/* Patient Reviews with 10-Hide Cap Transparency */}
      <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 space-y-3 shadow-xl">
        <div className="flex items-center justify-between">
          <div className="flex items-center space-x-1.5">
            <MessageSquare className="w-4 h-4 text-amber-400" />
            <h3 className="text-xs font-bold text-slate-200">Patient Verified Reviews ({reviews.length})</h3>
          </div>

          <button
            onClick={() => setShowTransparencyInfo(!showTransparencyInfo)}
            className="text-[10px] text-teal-400 flex items-center space-x-0.5 hover:underline"
          >
            <HelpCircle className="w-3 h-3" />
            <span>Rating Policy</span>
          </button>
        </div>

        {/* Transparency Rule Callout */}
        {showTransparencyInfo && (
          <div className="bg-indigo-950/80 border border-indigo-800/80 p-2.5 rounded-xl text-[11px] text-indigo-200 space-y-1">
            <span className="font-bold text-white">DPDP & Transparency Guarantee:</span>
            <p>
              Under platform rules, doctors can hide at most 10 non-constructive reviews. 
              <strong> The doctor&apos;s overall star rating ({doctor.rating}★) is always computed across ALL submitted reviews (both hidden &amp; visible)</strong> to prevent rating manipulation.
            </p>
          </div>
        )}

        {/* Reviews List */}
        <div className="space-y-2.5">
          {reviews.length === 0 ? (
            <p className="text-xs text-slate-400 text-center py-3">No reviews published yet for this doctor.</p>
          ) : (
            reviews.map((rev) => (
              <div
                key={rev.id}
                className="bg-slate-900/80 border border-slate-800/90 rounded-xl p-3 space-y-1.5"
              >
                <div className="flex items-center justify-between">
                  <span className="text-xs font-bold text-slate-200">{rev.patientName}</span>
                  <div className="flex items-center space-x-0.5 text-amber-400">
                    {[...Array(rev.rating)].map((_, i) => (
                      <Star key={i} className="w-3 h-3 fill-amber-400" />
                    ))}
                  </div>
                </div>

                <p className="text-xs text-slate-300 leading-relaxed">{rev.text}</p>

                {/* Clinic Official Comment */}
                {rev.clinicComment && (
                  <div className="bg-slate-950 border-l-2 border-teal-500 p-2 rounded-r-lg mt-2 text-[11px] space-y-0.5">
                    <span className="font-bold text-teal-300">Clinic Response:</span>
                    <p className="text-slate-300">{rev.clinicComment}</p>
                  </div>
                )}
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
};
