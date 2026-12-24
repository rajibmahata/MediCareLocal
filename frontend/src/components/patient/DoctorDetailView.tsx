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
  Ticket,
  ExternalLink,
  Linkedin,
  Twitter,
  Instagram,
  Youtube,
  BookOpen,
  GraduationCap,
  Copy,
  Check,
  Sparkles,
  Phone,
  Share2
} from 'lucide-react';
import { Doctor, Clinic, Slot, Review } from '../../types';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { Avatar } from '../../shared/components/Avatar';
import { validation } from '../../utils/validation';
import { useI18n } from '../../shared/i18n/useI18n';

interface DoctorDetailViewProps {
  doctor: Doctor;
  clinic: Clinic;
  onBack: () => void;
  onBookSlot: (slot: Slot) => void;
}

export const DoctorDetailView: React.FC<DoctorDetailViewProps> = ({
  doctor,
  clinic,
  onBack,
  onBookSlot,
}) => {
  const { t, format } = useI18n();
  const [slots, setSlots] = useState<Slot[]>([]);
  const [reviews, setReviews] = useState<Review[]>([]);
  const [selectedDate, setSelectedDate] = useState<string>(new Date().toISOString().split('T')[0]);
  const [showTransparencyInfo, setShowTransparencyInfo] = useState<boolean>(false);
  const [copiedLinkKey, setCopiedLinkKey] = useState<string | null>(null);

  const today = new Date().toISOString().split('T')[0];
  const tomorrow = new Date(Date.now() + 86400000).toISOString().split('T')[0];
  const dayAfterTomorrow = new Date(Date.now() + 86400000 * 2).toISOString().split('T')[0];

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

  const copyToClipboard = (text: string, key: string) => {
    if (!text) return;
    navigator.clipboard.writeText(text);
    nativeFeedback.success();
    setCopiedLinkKey(key);
    setTimeout(() => setCopiedLinkKey(null), 2000);
  };

  const socialLinks = doctor.socialLinks || {};
  const hasSocialLinks = Boolean(
    socialLinks.website ||
    socialLinks.linkedin ||
    socialLinks.twitter ||
    socialLinks.instagram ||
    socialLinks.youtube ||
    socialLinks.researchGate ||
    socialLinks.practoOrHprUrl ||
    socialLinks.other
  );

  return (
    <div className="space-y-4">
      {/* Top Back Navigation & Pricing Banner */}
      <div className="flex items-center justify-between">
        <button
          onClick={() => { onBack(); nativeFeedback.tap(); }}
          className="bg-white hover:bg-slate-50 border border-slate-200 text-slate-700 px-3.5 py-2 rounded-2xl text-xs font-bold flex items-center space-x-1.5 transition-all shadow-xs"
        >
          <ArrowLeft className="w-4 h-4 text-teal-700" />
          <span>{t('common.action.backToSearch')}</span>
        </button>

        <div className="flex items-center space-x-2">
          <span className="bg-emerald-50 text-emerald-800 text-xs font-mono font-extrabold px-3 py-1.5 rounded-xl border border-emerald-200 shadow-xs flex items-center space-x-1">
            <span>{t('common.label.feeAmount', { fee: format.money(doctor.consultationFee) })}</span>
          </span>
        </div>
      </div>

      {/* Doctor Main Profile Hero Card */}
      <div className="bg-white rounded-3xl border border-slate-200/90 p-5 shadow-xs space-y-4 relative overflow-hidden">
        {/* Decorative Top subtle gradient band */}
        <div className="absolute top-0 left-0 right-0 h-2 bg-gradient-to-r from-teal-500 via-emerald-400 to-cyan-500 opacity-90" />

        <div className="flex flex-col sm:flex-row sm:items-start gap-4 pt-1">
          <div className="relative shrink-0 mx-auto sm:mx-0">
            <Avatar name={doctor.name} className="w-20 h-20 sm:w-24 sm:h-24 rounded-2xl text-2xl" />
            <span className="absolute -bottom-1 -right-1 bg-teal-700 text-white p-1 rounded-full border-2 border-white shadow-xs" title={t('common.label.verifiedDoctor')}>
              <ShieldCheck className="w-3.5 h-3.5" />
            </span>
          </div>

          <div className="flex-1 text-center sm:text-left">
            <div className="flex flex-wrap items-center justify-center sm:justify-start gap-1.5">
              <h2 className="text-lg font-extrabold text-slate-900">{doctor.name}</h2>
              <span className="bg-teal-50 text-teal-700 text-[10px] font-bold px-2 py-0.5 rounded-md border border-teal-200 inline-flex items-center space-x-0.5">
                <CheckCircle2 className="w-3 h-3 text-teal-700" />
                <span>{t('common.label.verifiedDoctor')}</span>
              </span>
            </div>

            <p className="text-xs text-teal-800 font-bold mt-0.5">{doctor.qualification}</p>
            <p className="text-xs text-slate-600 font-medium">{doctor.specialization}</p>

            <div className="flex flex-wrap items-center justify-center sm:justify-start gap-2 text-[10px] text-slate-600 mt-2 font-mono">
              <span className="bg-slate-100 px-2.5 py-1 rounded-lg text-slate-700 border border-slate-200 font-bold">
                {t('common.label.registration', { number: doctor.registrationNumber })}
              </span>
              {doctor.hprId && (
                <span className="bg-emerald-50 px-2.5 py-1 rounded-lg text-emerald-800 border border-emerald-200 font-bold flex items-center space-x-1">
                  <ShieldCheck className="w-3 h-3 text-emerald-700" />
                  <span>{t('patient.doctor.hpr', { number: doctor.hprId })}</span>
                </span>
              )}
            </div>
          </div>
        </div>

        {/* Experience, Languages, Rating Stats Grid */}
        <div className="grid grid-cols-3 gap-2 bg-slate-50/80 p-3.5 rounded-2xl border border-slate-200/80 text-center">
          <div>
            <span className="text-[10px] text-slate-600 font-bold uppercase tracking-wider">{t('patient.doctor.experience')}</span>
            <p className="text-xs font-extrabold text-slate-800 mt-0.5">{t('common.label.years', { count: format.number(doctor.experienceYears) })}</p>
          </div>

          <div className="border-x border-slate-200">
            <span className="text-[10px] text-slate-600 font-bold uppercase tracking-wider">{t('patient.doctor.rating')}</span>
            <p className="text-xs font-extrabold text-amber-800 flex items-center justify-center space-x-1 mt-0.5">
              <Star className="w-3.5 h-3.5 fill-amber-400 text-amber-400" />
              <span>{format.rating(doctor.rating)}</span>
              <span className="text-[10px] text-slate-600 font-normal">({format.number(doctor.reviewCount)})</span>
            </p>
          </div>

          <div>
            <span className="text-[10px] text-slate-600 font-bold uppercase tracking-wider">{t('common.field.languages')}</span>
            <p className="text-xs font-bold text-slate-800 truncate mt-0.5">
              {doctor.languages.join(', ')}
            </p>
          </div>
        </div>

        {/* Doctor Bio */}
        <div className="space-y-1">
          <span className="text-[11px] font-bold text-slate-700 uppercase tracking-wider">{t('common.field.bio')}</span>
          <p className="text-xs text-slate-600 leading-relaxed bg-slate-50/60 p-3 rounded-2xl border border-slate-200/60 font-medium">
            {doctor.bio}
          </p>
        </div>

        {/* Doctor Official Sites & Social Presence */}
        {hasSocialLinks && (
          <div className="space-y-2 pt-1 border-t border-slate-100">
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-bold text-slate-800 uppercase tracking-wider flex items-center space-x-1.5">
                <Globe className="w-3.5 h-3.5 text-teal-700" />
                <span>{t('patient.doctor.sites')}</span>
              </span>
              <span className="text-[10px] text-teal-700 font-semibold">{t('patient.doctor.sitesFrom')}</span>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
              {socialLinks.website && (
                <div className="flex items-center justify-between p-2.5 bg-teal-50/40 hover:bg-teal-50 border border-teal-100 rounded-xl transition-all">
                  <a
                    href={validation.formatUrl(socialLinks.website)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="flex items-center space-x-2 text-xs font-bold text-teal-800 hover:text-teal-900 truncate flex-1 mr-2"
                  >
                    <Globe className="w-4 h-4 text-teal-700 shrink-0" />
                    <span className="truncate">{t('patient.doctor.website')}</span>
                    <ExternalLink className="w-3 h-3 text-teal-700 shrink-0" />
                  </a>
                  <button
                    type="button"
                    onClick={() => copyToClipboard(validation.formatUrl(socialLinks.website), 'website')}
                    title={t('common.action.copyLink')}
                    className="p-1 rounded-lg hover:bg-teal-100 text-teal-700 transition-colors"
                  >
                    {copiedLinkKey === 'website' ? <Check className="w-3.5 h-3.5 text-emerald-700" /> : <Copy className="w-3.5 h-3.5" />}
                  </button>
                </div>
              )}

              {socialLinks.linkedin && (
                <div className="flex items-center justify-between p-2.5 bg-sky-50/40 hover:bg-sky-50 border border-sky-100 rounded-xl transition-all">
                  <a
                    href={validation.formatUrl(socialLinks.linkedin)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="flex items-center space-x-2 text-xs font-bold text-sky-800 hover:text-sky-900 truncate flex-1 mr-2"
                  >
                    <Linkedin className="w-4 h-4 text-sky-700 shrink-0" />
                    <span className="truncate">{t('patient.doctor.linkedin')}</span>
                    <ExternalLink className="w-3 h-3 text-sky-700 shrink-0" />
                  </a>
                  <button
                    type="button"
                    onClick={() => copyToClipboard(validation.formatUrl(socialLinks.linkedin), 'linkedin')}
                    title={t('common.action.copyLink')}
                    className="p-1 rounded-lg hover:bg-sky-100 text-sky-700 transition-colors"
                  >
                    {copiedLinkKey === 'linkedin' ? <Check className="w-3.5 h-3.5 text-emerald-700" /> : <Copy className="w-3.5 h-3.5" />}
                  </button>
                </div>
              )}

              {socialLinks.youtube && (
                <div className="flex items-center justify-between p-2.5 bg-rose-50/40 hover:bg-rose-50 border border-rose-100 rounded-xl transition-all">
                  <a
                    href={validation.formatUrl(socialLinks.youtube)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="flex items-center space-x-2 text-xs font-bold text-rose-800 hover:text-rose-900 truncate flex-1 mr-2"
                  >
                    <Youtube className="w-4 h-4 text-rose-700 shrink-0" />
                    <span className="truncate">{t('patient.doctor.youtube')}</span>
                    <ExternalLink className="w-3 h-3 text-rose-700 shrink-0" />
                  </a>
                  <button
                    type="button"
                    onClick={() => copyToClipboard(validation.formatUrl(socialLinks.youtube), 'youtube')}
                    title={t('common.action.copyLink')}
                    className="p-1 rounded-lg hover:bg-rose-100 text-rose-700 transition-colors"
                  >
                    {copiedLinkKey === 'youtube' ? <Check className="w-3.5 h-3.5 text-emerald-700" /> : <Copy className="w-3.5 h-3.5" />}
                  </button>
                </div>
              )}

              {socialLinks.instagram && (
                <div className="flex items-center justify-between p-2.5 bg-pink-50/40 hover:bg-pink-50 border border-pink-100 rounded-xl transition-all">
                  <a
                    href={validation.formatUrl(socialLinks.instagram)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="flex items-center space-x-2 text-xs font-bold text-pink-800 hover:text-pink-900 truncate flex-1 mr-2"
                  >
                    <Instagram className="w-4 h-4 text-pink-600 shrink-0" />
                    <span className="truncate">{t('patient.doctor.instagram')}</span>
                    <ExternalLink className="w-3 h-3 text-pink-500 shrink-0" />
                  </a>
                  <button
                    type="button"
                    onClick={() => copyToClipboard(validation.formatUrl(socialLinks.instagram), 'instagram')}
                    title={t('common.action.copyLink')}
                    className="p-1 rounded-lg hover:bg-pink-100 text-pink-700 transition-colors"
                  >
                    {copiedLinkKey === 'instagram' ? <Check className="w-3.5 h-3.5 text-emerald-700" /> : <Copy className="w-3.5 h-3.5" />}
                  </button>
                </div>
              )}

              {socialLinks.twitter && (
                <div className="flex items-center justify-between p-2.5 bg-slate-100/60 hover:bg-slate-100 border border-slate-200 rounded-xl transition-all">
                  <a
                    href={validation.formatUrl(socialLinks.twitter)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="flex items-center space-x-2 text-xs font-bold text-slate-800 hover:text-slate-900 truncate flex-1 mr-2"
                  >
                    <Twitter className="w-4 h-4 text-slate-700 shrink-0" />
                    <span className="truncate">{t('patient.doctor.twitter')}</span>
                    <ExternalLink className="w-3 h-3 text-slate-600 shrink-0" />
                  </a>
                  <button
                    type="button"
                    onClick={() => copyToClipboard(validation.formatUrl(socialLinks.twitter), 'twitter')}
                    title={t('common.action.copyLink')}
                    className="p-1 rounded-lg hover:bg-slate-200 text-slate-700 transition-colors"
                  >
                    {copiedLinkKey === 'twitter' ? <Check className="w-3.5 h-3.5 text-emerald-700" /> : <Copy className="w-3.5 h-3.5" />}
                  </button>
                </div>
              )}

              {socialLinks.researchGate && (
                <div className="flex items-center justify-between p-2.5 bg-emerald-50/40 hover:bg-emerald-50 border border-emerald-100 rounded-xl transition-all">
                  <a
                    href={validation.formatUrl(socialLinks.researchGate)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="flex items-center space-x-2 text-xs font-bold text-emerald-800 hover:text-emerald-900 truncate flex-1 mr-2"
                  >
                    <BookOpen className="w-4 h-4 text-emerald-700 shrink-0" />
                    <span className="truncate">{t('patient.doctor.papers')}</span>
                    <ExternalLink className="w-3 h-3 text-emerald-700 shrink-0" />
                  </a>
                  <button
                    type="button"
                    onClick={() => copyToClipboard(validation.formatUrl(socialLinks.researchGate), 'research')}
                    title={t('common.action.copyLink')}
                    className="p-1 rounded-lg hover:bg-emerald-100 text-emerald-700 transition-colors"
                  >
                    {copiedLinkKey === 'research' ? <Check className="w-3.5 h-3.5 text-emerald-700" /> : <Copy className="w-3.5 h-3.5" />}
                  </button>
                </div>
              )}

              {socialLinks.other && (
                <div className="flex items-center justify-between p-2.5 bg-indigo-50/40 hover:bg-indigo-50 border border-indigo-100 rounded-xl transition-all sm:col-span-2">
                  <a
                    href={validation.formatUrl(socialLinks.other)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="flex items-center space-x-2 text-xs font-bold text-indigo-800 hover:text-indigo-900 truncate flex-1 mr-2"
                  >
                    <ExternalLink className="w-4 h-4 text-indigo-700 shrink-0" />
                    <span className="truncate">{t('patient.doctor.otherSite')}</span>
                  </a>
                  <button
                    type="button"
                    onClick={() => copyToClipboard(validation.formatUrl(socialLinks.other), 'other')}
                    title={t('common.action.copyLink')}
                    className="p-1 rounded-lg hover:bg-indigo-100 text-indigo-700 transition-colors"
                  >
                    {copiedLinkKey === 'other' ? <Check className="w-3.5 h-3.5 text-emerald-700" /> : <Copy className="w-3.5 h-3.5" />}
                  </button>
                </div>
              )}
            </div>
          </div>
        )}

        {/* Education & Awards if available */}
        {((doctor.education && doctor.education.length > 0) || (doctor.awards && doctor.awards.length > 0)) && (
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-1 border-t border-slate-100 text-xs">
            {doctor.education && doctor.education.length > 0 && (
              <div className="bg-slate-50/60 p-3 rounded-2xl border border-slate-200/60 space-y-1.5">
                <span className="font-bold text-slate-800 flex items-center space-x-1.5">
                  <GraduationCap className="w-4 h-4 text-teal-700" />
                  <span>{t('patient.doctor.education')}</span>
                </span>
                <ul className="space-y-1 text-slate-600 text-[11px]">
                  {doctor.education.map((edu, i) => (
                    <li key={i} className="flex items-start space-x-1.5">
                      <span className="text-teal-700 font-bold">&bull;</span>
                      <span>{edu}</span>
                    </li>
                  ))}
                </ul>
              </div>
            )}

            {doctor.awards && doctor.awards.length > 0 && (
              <div className="bg-slate-50/60 p-3 rounded-2xl border border-slate-200/60 space-y-1.5">
                <span className="font-bold text-slate-800 flex items-center space-x-1.5">
                  <Award className="w-4 h-4 text-amber-800" />
                  <span>{t('patient.doctor.awards')}</span>
                </span>
                <ul className="space-y-1 text-slate-600 text-[11px]">
                  {doctor.awards.map((awd, i) => (
                    <li key={i} className="flex items-start space-x-1.5">
                      <span className="text-amber-800 font-bold">&bull;</span>
                      <span>{awd}</span>
                    </li>
                  ))}
                </ul>
              </div>
            )}
          </div>
        )}

        {/* Consulting Clinic Location */}
        <div className="flex items-center space-x-2.5 text-xs text-slate-700 bg-teal-50/60 border border-teal-100 p-3 rounded-2xl">
          <Building2 className="w-4 h-4 text-teal-700 shrink-0" />
          <div className="truncate flex-1">
            <span className="font-extrabold text-slate-900">{clinic.name}</span>
            <p className="text-[11px] text-slate-600 truncate mt-0.5">{t('common.label.addressPin', { address: clinic.address, pin: clinic.pinCode })}</p>
          </div>
          {doctor.opdScheduleInfo && (
            <span className="hidden sm:inline-block text-[10px] text-teal-800 font-mono font-bold bg-white px-2 py-1 rounded-lg border border-teal-200">
              {doctor.opdScheduleInfo}
            </span>
          )}
        </div>
      </div>

      {/* Appointment Slots Calendar */}
      <div className="bg-white rounded-3xl border border-slate-200/90 p-5 space-y-3.5 shadow-xs">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
          <h3 className="text-xs font-extrabold text-slate-800 flex items-center space-x-1.5 uppercase tracking-wider">
            <Calendar className="w-4 h-4 text-teal-700" />
            <span>{t('patient.doctor.pickTime')}</span>
          </h3>

          <div className="flex items-center space-x-1 bg-slate-100 p-1 rounded-xl border border-slate-200 text-[11px]">
            <button
              onClick={() => { setSelectedDate(today); nativeFeedback.tap(); }}
              className={`px-3 py-1 rounded-lg font-bold transition-all ${
                selectedDate === today ? 'bg-teal-700 text-white shadow-xs' : 'text-slate-600 hover:text-slate-900'
              }`}
            >
              {t('common.label.today')}
            </button>
            <button
              onClick={() => { setSelectedDate(tomorrow); nativeFeedback.tap(); }}
              className={`px-3 py-1 rounded-lg font-bold transition-all ${
                selectedDate === tomorrow ? 'bg-teal-700 text-white shadow-xs' : 'text-slate-600 hover:text-slate-900'
              }`}
            >
              {t('common.label.tomorrow')}
            </button>
            <button
              onClick={() => { setSelectedDate(dayAfterTomorrow); nativeFeedback.tap(); }}
              className={`px-3 py-1 rounded-lg font-bold transition-all ${
                selectedDate === dayAfterTomorrow ? 'bg-teal-700 text-white shadow-xs' : 'text-slate-600 hover:text-slate-900'
              }`}
            >
              {t('common.label.dayAfter')}
            </button>
          </div>
        </div>

        {/* Slots Grid */}
        <div className="grid grid-cols-2 sm:grid-cols-3 gap-2.5">
          {slots.length === 0 ? (
            <div className="col-span-full py-8 text-center bg-slate-50 rounded-2xl border border-dashed border-slate-200 text-slate-600 text-xs font-medium">
              <Calendar className="w-6 h-6 text-slate-600 mx-auto mb-1.5" />
              {t('patient.doctor.noTimes', { date: format.date(selectedDate) })}
            </div>
          ) : (
            slots.map((slot) => {
              const isAvailable = slot.status === 'open';
              const isHeld = slot.status === 'held';
              const isBooked = slot.status === 'booked';
              const isCancelled = slot.status === 'cancelled';
              const isRescheduled = slot.status === 'rescheduled';

              return (
                <button
                  key={slot.id}
                  disabled={!isAvailable}
                  onClick={() => handleSlotSelect(slot)}
                  className={`p-3 rounded-2xl border text-left flex flex-col justify-between transition-all ${
                    isAvailable
                      ? 'bg-white border-slate-200 hover:border-teal-400 hover:shadow-sm active:scale-95 cursor-pointer'
                      : isHeld
                      ? 'bg-amber-50/60 border-amber-200 text-amber-800 opacity-80 cursor-not-allowed'
                      : isCancelled
                      ? 'bg-rose-50/60 border-rose-200 text-rose-800 opacity-80 cursor-not-allowed'
                      : isRescheduled
                      ? 'bg-indigo-50/60 border-indigo-200 text-indigo-800 opacity-80 cursor-not-allowed'
                      : 'bg-slate-50 border-slate-200 text-slate-600 opacity-60 cursor-not-allowed'
                  }`}
                >
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-extrabold text-slate-800">{format.time(slot.startTime)}</span>
                    <span
                      className={`text-[9px] font-extrabold px-2 py-0.5 rounded-full ${
                        isAvailable
                          ? 'bg-emerald-50 text-emerald-700 border border-emerald-200'
                          : isHeld
                          ? 'bg-amber-100 text-amber-800'
                          : isCancelled
                          ? 'bg-rose-100 text-rose-800'
                          : isRescheduled
                          ? 'bg-indigo-100 text-indigo-800'
                          : 'bg-slate-200 text-slate-600'
                      }`}
                    >
                      {t(`common.status.${slot.status}`)}
                    </span>
                  </div>

                  {isCancelled && slot.alternateDate && (
                    <p className="text-[9px] text-rose-700 font-semibold mt-1 truncate">
                      {t('patient.doctor.suggestedDate', { date: format.date(slot.alternateDate) })}
                    </p>
                  )}

                  {isRescheduled && slot.rescheduledToDate && (
                    <p className="text-[9px] text-indigo-700 font-semibold mt-1 truncate">
                      {slot.rescheduledToTime
                          ? t('patient.doctor.movedTo', { date: format.date(slot.rescheduledToDate), time: format.time(slot.rescheduledToTime) })
                          : t('patient.doctor.movedToDate', { date: format.date(slot.rescheduledToDate) })}
                    </p>
                  )}

                  <span className="text-[10px] text-teal-700 font-bold mt-1.5">{t('patient.doctor.payAtClinic', { fee: format.money(slot.price) })}</span>
                </button>
              );
            })
          )}
        </div>
      </div>

      {/* Patient Reviews with 10-Hide Cap Transparency */}
      <div className="bg-white rounded-3xl border border-slate-200/90 p-5 space-y-3.5 shadow-xs">
        <div className="flex items-center justify-between">
          <div className="flex items-center space-x-1.5">
            <MessageSquare className="w-4 h-4 text-amber-800" />
            <h3 className="text-xs font-extrabold text-slate-800 uppercase tracking-wider">{t('patient.doctor.reviews', { count: format.number(reviews.length) })}</h3>
          </div>

          <button
            onClick={() => setShowTransparencyInfo(!showTransparencyInfo)}
            className="text-[10px] text-teal-700 font-bold flex items-center space-x-0.5 hover:underline"
          >
            <HelpCircle className="w-3.5 h-3.5" />
            <span>{t('patient.doctor.policy')}</span>
          </button>
        </div>

        {/* Transparency Rule Callout */}
        {showTransparencyInfo && (
          <div className="bg-teal-50 border border-teal-200 p-3 rounded-2xl text-[11px] text-teal-900 space-y-1">
            <span className="font-bold">{t('patient.doctor.policy')}</span>
            <p className="leading-relaxed">
              {t('patient.doctor.policyHide')} <strong>{t('patient.doctor.policyCount', { rating: format.rating(doctor.rating) })}</strong>
            </p>
          </div>
        )}

        {/* Reviews List */}
        <div className="space-y-2.5">
          {reviews.length === 0 ? (
            <p className="text-xs text-slate-600 text-center py-4 font-medium">{t('patient.doctor.noReviews')}</p>
          ) : (
            reviews.map((rev) => (
              <div
                key={rev.id}
                className="bg-slate-50 border border-slate-200/80 rounded-2xl p-3.5 space-y-1.5"
              >
                <div className="flex items-center justify-between">
                  <span className="text-xs font-bold text-slate-800">{rev.patientName}</span>
                  <div className="flex items-center space-x-0.5 text-amber-800">
                    {[...Array(rev.rating)].map((_, i) => (
                      <Star key={i} className="w-3 h-3 fill-amber-400" />
                    ))}
                  </div>
                </div>

                <p className="text-xs text-slate-600 leading-relaxed font-medium">{rev.text}</p>

                {/* Clinic Official Comment */}
                {rev.clinicComment && (
                  <div className="bg-white border-l-2 border-teal-600 p-2.5 rounded-r-xl mt-2 text-[11px] space-y-0.5 shadow-xs">
                    <span className="font-bold text-teal-800">{t('common.label.response')}</span>
                    <p className="text-slate-600">{rev.clinicComment}</p>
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
