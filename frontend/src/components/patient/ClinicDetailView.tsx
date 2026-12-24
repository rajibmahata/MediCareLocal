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
import { Clinic, Doctor } from '../../types';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { Avatar } from '../../shared/components/Avatar';
import { useI18n } from '../../shared/i18n/useI18n';

interface ClinicDetailViewProps {
  clinic: Clinic;
  onBack: () => void;
  onSelectDoctor: (doctor: Doctor, clinic: Clinic) => void;
}

export const ClinicDetailView: React.FC<ClinicDetailViewProps> = ({
  clinic,
  onBack,
  onSelectDoctor,
}) => {
  const { t, format } = useI18n();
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
        text: t('patient.clinic.shareText', { name: clinic.name, area: clinic.area, pin: clinic.pinCode }),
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
          <ArrowLeft className="w-4 h-4 text-teal-700" />
          <span>{t('common.action.back')}</span>
        </button>

        <button
          onClick={handleShare}
          className="bg-white hover:bg-slate-50 border border-slate-200 text-slate-700 p-2.5 rounded-2xl transition-all shadow-xs"
          title={t('patient.clinic.share')}
        >
          <Share2 className="w-4 h-4 text-teal-700" />
        </button>
      </div>

      {/* Clinic Main Card */}
      <div className="bg-white rounded-3xl border border-slate-200/90 overflow-hidden shadow-xs">
        <div className="h-36 w-full relative bg-slate-100 overflow-hidden">
          <img
            src={clinic.coverImage || '/images/clinic.svg'}
            alt=""
            referrerPolicy="no-referrer"
            className="w-full h-full object-cover"
          />
          <div className="absolute inset-0 bg-gradient-to-t from-slate-900/80 via-slate-900/20 to-transparent" />
          <div className="absolute bottom-3 left-3 right-3 flex items-center justify-between">
            <span className="bg-white/90 backdrop-blur-xs text-teal-800 text-[10px] font-extrabold px-2.5 py-0.5 rounded-full shadow-xs">
              {t('common.label.verifiedClinic')}
            </span>
            <span className="text-[11px] font-mono font-bold text-white bg-black/40 backdrop-blur-xs px-2 py-0.5 rounded-lg">
              {t('common.label.registration', { number: clinic.registrationNumber })}
            </span>
          </div>
        </div>

        <div className="p-4 space-y-3.5">
          <div>
            <h2 className="text-lg font-extrabold text-slate-900 tracking-tight">{clinic.name}</h2>
            <p className="text-xs text-slate-600 flex items-start space-x-1.5 mt-1 font-medium">
              <MapPin className="w-4 h-4 text-teal-700 shrink-0 mt-0.5" />
              <span>{t('common.label.addressPin', { address: clinic.address, pin: clinic.pinCode })}</span>
            </p>
          </div>

          <div className="grid grid-cols-2 gap-2.5 text-xs bg-slate-50 p-3.5 rounded-2xl border border-slate-200/80">
            <div>
              <span className="text-slate-600 text-[10px] font-bold uppercase tracking-wider">{t('common.field.openingHours')}</span>
              <p className="font-semibold text-slate-800 flex items-center space-x-1.5 mt-0.5">
                <Clock className="w-3.5 h-3.5 text-amber-800 shrink-0" />
                <span className="text-[11px]">{clinic.openingHours}</span>
              </p>
            </div>
            <div>
              <span className="text-slate-600 text-[10px] font-bold uppercase tracking-wider">{t('patient.clinic.phone')}</span>
              <p className="font-bold text-teal-700 flex items-center space-x-1.5 mt-0.5">
                <Phone className="w-3.5 h-3.5 text-teal-700 shrink-0" />
                <span className="text-[11px]">{clinic.phone}</span>
              </p>
            </div>
          </div>

          {/* Facilities */}
          <div>
            <h4 className="text-xs font-bold text-slate-800 mb-2">{t('patient.clinic.facilities')}</h4>
            <div className="flex flex-wrap gap-1.5">
              {clinic.facilities.map((fac) => (
                <span
                  key={fac}
                  className="bg-slate-100 text-slate-700 text-xs px-3 py-1 rounded-xl border border-slate-200/80 flex items-center space-x-1.5 font-semibold"
                >
                  <CheckCircle className="w-3.5 h-3.5 text-teal-700" />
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
          <Users className="w-4 h-4 text-teal-700" />
          <span>{t('patient.clinic.doctors', { count: format.number(doctors.length) })}</span>
        </h3>

        {doctors.map((doctor) => (
          <div
            key={doctor.id}
            className="bg-white border border-slate-200/90 rounded-3xl p-4 flex items-center justify-between hover:border-teal-300 hover:shadow-xs transition-all"
          >
            <div className="flex items-center space-x-3.5">
              <Avatar name={doctor.name} className="w-14 h-14 rounded-2xl text-base" />
              <div>
                <div className="flex items-center space-x-1.5">
                  <h4 className="text-xs font-extrabold text-slate-900">{doctor.name}</h4>
                  <span className="text-[9px] bg-slate-100 text-slate-600 font-mono font-bold px-1.5 py-0.2 rounded border border-slate-200">
                    {doctor.registrationNumber}
                  </span>
                </div>
                <p className="text-[11px] text-slate-600 font-semibold">{doctor.qualification} &bull; {doctor.specialization}</p>

                <div className="flex items-center space-x-2 text-[10px] text-slate-600 mt-1 font-medium">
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
              className="bg-teal-700 hover:bg-teal-800 text-white font-bold text-xs px-3.5 py-2 rounded-2xl shadow-sm shadow-teal-600/20 shrink-0 active:scale-95 transition-all"
            >
              {t('patient.home.book')}
            </button>
          </div>
        ))}
      </div>
    </div>
  );
};
