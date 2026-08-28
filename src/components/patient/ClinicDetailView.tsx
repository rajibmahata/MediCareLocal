import React, { useState, useEffect } from 'react';
import { 
  ArrowLeft, 
  MapPin, 
  Phone, 
  Mail, 
  Clock, 
  ShieldCheck, 
  Building2, 
  Star, 
  Users, 
  Calendar, 
  Award,
  CheckCircle,
  Share2
} from 'lucide-react';
import { Clinic, Doctor, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

interface ClinicDetailViewProps {
  clinic: Clinic;
  currentLanguage: LanguageCode;
  onBack: () => void;
  onSelectDoctor: (doctor: Doctor, clinic: Clinic) => void;
}

export const ClinicDetailView: React.FC<ClinicDetailViewProps> = ({
  clinic,
  currentLanguage,
  onBack,
  onSelectDoctor,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [doctors, setDoctors] = useState<Doctor[]>([]);

  useEffect(() => {
    loadDoctors();
  }, [clinic.id]);

  const loadDoctors = async () => {
    const list = await dbService.getDoctorsByClinic(clinic.id);
    setDoctors(list);
  };

  const handleShare = () => {
    nativeFeedback.tap();
    if (navigator.share) {
      navigator.share({
        title: clinic.name,
        text: `Visit ${clinic.name} in ${clinic.area}, PIN ${clinic.pinCode}. Verified doctors & digital OPD tokens.`,
        url: window.location.href,
      }).catch(() => {});
    }
  };

  return (
    <div className="space-y-4">
      {/* Top Header Bar */}
      <div className="flex items-center justify-between">
        <button
          onClick={() => { onBack(); nativeFeedback.tap(); }}
          className="bg-slate-800 hover:bg-slate-700 text-slate-200 p-2 rounded-xl text-xs flex items-center space-x-1 transition-colors"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back</span>
        </button>

        <button
          onClick={handleShare}
          className="bg-slate-800 hover:bg-slate-700 text-slate-300 p-2 rounded-xl transition-colors"
          title="Share Clinic Details"
        >
          <Share2 className="w-4 h-4" />
        </button>
      </div>

      {/* Clinic Main Card */}
      <div className="bg-slate-950 rounded-2xl border border-slate-800 overflow-hidden shadow-2xl">
        <div className="h-32 w-full relative bg-slate-900 overflow-hidden">
          <img
            src={clinic.coverImage || 'https://images.unsplash.com/photo-1519494026892-80bbd2d6fd0d?auto=format&fit=crop&w=800&q=80'}
            alt={clinic.name}
            referrerPolicy="no-referrer"
            className="w-full h-full object-cover opacity-70"
          />
          <div className="absolute inset-0 bg-gradient-to-t from-slate-950 via-slate-950/40 to-transparent" />
          <div className="absolute bottom-3 left-3 right-3 flex items-center justify-between">
            <span className="bg-emerald-950/90 text-emerald-300 border border-emerald-700 text-[10px] font-bold px-2 py-0.5 rounded-full">
              Municipal Verified Clinic
            </span>
            <span className="text-[11px] font-mono text-slate-300 bg-slate-900/80 px-2 py-0.5 rounded">
              Reg #{clinic.registrationNumber}
            </span>
          </div>
        </div>

        <div className="p-4 space-y-3">
          <div>
            <h2 className="text-base font-extrabold text-white tracking-tight">{clinic.name}</h2>
            <p className="text-xs text-slate-300 flex items-start space-x-1.5 mt-1">
              <MapPin className="w-4 h-4 text-teal-400 shrink-0 mt-0.5" />
              <span>{clinic.address}, PIN {clinic.pinCode}</span>
            </p>
          </div>

          <div className="grid grid-cols-2 gap-2 text-xs bg-slate-900/80 p-3 rounded-xl border border-slate-800">
            <div>
              <span className="text-slate-400 text-[10px]">Opening Hours</span>
              <p className="font-semibold text-slate-200 flex items-center space-x-1 mt-0.5">
                <Clock className="w-3.5 h-3.5 text-amber-400 shrink-0" />
                <span className="text-[11px]">{clinic.openingHours}</span>
              </p>
            </div>
            <div>
              <span className="text-slate-400 text-[10px]">Contact Desk</span>
              <p className="font-semibold text-teal-300 flex items-center space-x-1 mt-0.5">
                <Phone className="w-3.5 h-3.5 text-teal-400 shrink-0" />
                <span className="text-[11px]">{clinic.phone}</span>
              </p>
            </div>
          </div>

          {/* Facilities */}
          <div>
            <h4 className="text-xs font-bold text-slate-300 mb-1.5">Clinic Facilities & Accessibility</h4>
            <div className="flex flex-wrap gap-1.5">
              {clinic.facilities.map((fac) => (
                <span
                  key={fac}
                  className="bg-slate-900 text-teal-300 text-xs px-2.5 py-1 rounded-lg border border-slate-800 flex items-center space-x-1 font-medium"
                >
                  <CheckCircle className="w-3 h-3 text-teal-400" />
                  <span>{fac}</span>
                </span>
              ))}
            </div>
          </div>
        </div>
      </div>

      {/* Doctors in this Clinic */}
      <div className="space-y-2.5">
        <h3 className="text-xs font-bold text-slate-200 flex items-center space-x-1.5 px-1">
          <Users className="w-4 h-4 text-teal-400" />
          <span>Consulting Doctors at this Center ({doctors.length})</span>
        </h3>

        {doctors.map((doctor) => (
          <div
            key={doctor.id}
            className="bg-slate-950 border border-slate-800 rounded-2xl p-3.5 flex items-center justify-between hover:border-teal-600 transition-all shadow-md"
          >
            <div className="flex items-center space-x-3">
              <img
                src={doctor.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=150&q=80'}
                alt={doctor.name}
                referrerPolicy="no-referrer"
                className="w-14 h-14 rounded-2xl object-cover border border-slate-700"
              />
              <div>
                <div className="flex items-center space-x-1.5">
                  <h4 className="text-xs font-bold text-white">{doctor.name}</h4>
                  <span className="text-[9px] bg-slate-900 text-teal-300 font-mono px-1 py-0.5 rounded border border-slate-800">
                    {doctor.registrationNumber}
                  </span>
                </div>
                <p className="text-[11px] text-slate-400 font-medium">{doctor.qualification} &bull; {doctor.specialization}</p>

                <div className="flex items-center space-x-2 text-[10px] text-slate-400 mt-1">
                  <span className="flex items-center space-x-0.5 text-amber-300 font-bold">
                    <Star className="w-3 h-3 fill-amber-400 text-amber-400" />
                    <span>{doctor.rating}</span>
                    <span className="text-slate-500">({doctor.reviewCount})</span>
                  </span>
                  <span>&bull;</span>
                  <span>{doctor.experienceYears} yrs</span>
                  <span>&bull;</span>
                  <span className="text-emerald-400 font-bold">₹{doctor.consultationFee}</span>
                </div>
              </div>
            </div>

            <button
              onClick={() => { onSelectDoctor(doctor, clinic); nativeFeedback.tap(); }}
              className="bg-teal-600 hover:bg-teal-500 text-white font-bold text-xs px-3 py-2 rounded-xl shadow-lg shadow-teal-950 shrink-0"
            >
              Book OPD
            </button>
          </div>
        ))}
      </div>
    </div>
  );
};
