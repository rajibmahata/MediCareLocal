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
          className="bg-white hover:bg-slate-50 border border-slate-200 text-slate-700 px-3 py-2 rounded-2xl text-xs font-bold flex items-center space-x-1.5 transition-all shadow-xs"
        >
          <ArrowLeft className="w-4 h-4 text-teal-600" />
          <span>Back</span>
        </button>

        <button
          onClick={handleShare}
          className="bg-white hover:bg-slate-50 border border-slate-200 text-slate-700 p-2.5 rounded-2xl transition-all shadow-xs"
          title="Share Clinic Details"
        >
          <Share2 className="w-4 h-4 text-teal-600" />
        </button>
      </div>

      {/* Clinic Main Card */}
      <div className="bg-white rounded-3xl border border-slate-200/90 overflow-hidden shadow-xs">
        <div className="h-36 w-full relative bg-slate-100 overflow-hidden">
          <img
            src={clinic.coverImage || 'https://images.unsplash.com/photo-1519494026892-80bbd2d6fd0d?auto=format&fit=crop&w=800&q=80'}
            alt={clinic.name}
            referrerPolicy="no-referrer"
            className="w-full h-full object-cover"
          />
          <div className="absolute inset-0 bg-gradient-to-t from-slate-900/80 via-slate-900/20 to-transparent" />
          <div className="absolute bottom-3 left-3 right-3 flex items-center justify-between">
            <span className="bg-white/90 backdrop-blur-xs text-teal-800 text-[10px] font-extrabold px-2.5 py-0.5 rounded-full shadow-xs">
              Municipal Verified Clinic
            </span>
            <span className="text-[11px] font-mono font-bold text-white bg-black/40 backdrop-blur-xs px-2 py-0.5 rounded-lg">
              Reg #{clinic.registrationNumber}
            </span>
          </div>
        </div>

        <div className="p-4 space-y-3.5">
          <div>
            <h2 className="text-lg font-extrabold text-slate-900 tracking-tight">{clinic.name}</h2>
            <p className="text-xs text-slate-500 flex items-start space-x-1.5 mt-1 font-medium">
              <MapPin className="w-4 h-4 text-teal-600 shrink-0 mt-0.5" />
              <span>{clinic.address}, PIN {clinic.pinCode}</span>
            </p>
          </div>

          <div className="grid grid-cols-2 gap-2.5 text-xs bg-slate-50 p-3.5 rounded-2xl border border-slate-200/80">
            <div>
              <span className="text-slate-400 text-[10px] font-bold uppercase tracking-wider">Opening Hours</span>
              <p className="font-semibold text-slate-800 flex items-center space-x-1.5 mt-0.5">
                <Clock className="w-3.5 h-3.5 text-amber-500 shrink-0" />
                <span className="text-[11px]">{clinic.openingHours}</span>
              </p>
            </div>
            <div>
              <span className="text-slate-400 text-[10px] font-bold uppercase tracking-wider">Contact Desk</span>
              <p className="font-bold text-teal-700 flex items-center space-x-1.5 mt-0.5">
                <Phone className="w-3.5 h-3.5 text-teal-600 shrink-0" />
                <span className="text-[11px]">{clinic.phone}</span>
              </p>
            </div>
          </div>

          {/* Facilities */}
          <div>
            <h4 className="text-xs font-bold text-slate-800 mb-2">Clinic Facilities & Accessibility</h4>
            <div className="flex flex-wrap gap-1.5">
              {clinic.facilities.map((fac) => (
                <span
                  key={fac}
                  className="bg-slate-100 text-slate-700 text-xs px-3 py-1 rounded-xl border border-slate-200/80 flex items-center space-x-1.5 font-semibold"
                >
                  <CheckCircle className="w-3.5 h-3.5 text-teal-600" />
                  <span>{fac}</span>
                </span>
              ))}
            </div>
          </div>
        </div>
      </div>

      {/* Doctors in this Clinic */}
      <div className="space-y-3">
        <h3 className="text-xs font-extrabold text-slate-800 flex items-center space-x-1.5 px-1 uppercase tracking-wider">
          <Users className="w-4 h-4 text-teal-600" />
          <span>Consulting Doctors at this Center ({doctors.length})</span>
        </h3>

        {doctors.map((doctor) => (
          <div
            key={doctor.id}
            className="bg-white border border-slate-200/90 rounded-3xl p-4 flex items-center justify-between hover:border-teal-300 hover:shadow-xs transition-all"
          >
            <div className="flex items-center space-x-3.5">
              <img
                src={doctor.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=150&q=80'}
                alt={doctor.name}
                referrerPolicy="no-referrer"
                className="w-14 h-14 rounded-2xl object-cover border border-slate-200 shrink-0"
              />
              <div>
                <div className="flex items-center space-x-1.5">
                  <h4 className="text-xs font-extrabold text-slate-900">{doctor.name}</h4>
                  <span className="text-[9px] bg-slate-100 text-slate-600 font-mono font-bold px-1.5 py-0.2 rounded border border-slate-200">
                    {doctor.registrationNumber}
                  </span>
                </div>
                <p className="text-[11px] text-slate-500 font-semibold">{doctor.qualification} &bull; {doctor.specialization}</p>

                <div className="flex items-center space-x-2 text-[10px] text-slate-500 mt-1 font-medium">
                  <span className="flex items-center space-x-0.5 text-amber-600 font-extrabold">
                    <Star className="w-3 h-3 fill-amber-400 text-amber-400" />
                    <span>{doctor.rating}</span>
                    <span className="text-slate-400 font-normal">({doctor.reviewCount})</span>
                  </span>
                  <span>&bull;</span>
                  <span>{doctor.experienceYears} yrs</span>
                  <span>&bull;</span>
                  <span className="text-emerald-700 font-extrabold">₹{doctor.consultationFee}</span>
                </div>
              </div>
            </div>

            <button
              onClick={() => { onSelectDoctor(doctor, clinic); nativeFeedback.tap(); }}
              className="bg-teal-600 hover:bg-teal-700 text-white font-bold text-xs px-3.5 py-2 rounded-2xl shadow-sm shadow-teal-600/20 shrink-0 active:scale-95 transition-all"
            >
              Book OPD
            </button>
          </div>
        ))}
      </div>
    </div>
  );
};
