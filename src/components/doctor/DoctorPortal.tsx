import React, { useState, useEffect } from 'react';
import { 
  Stethoscope, 
  Calendar, 
  Clock, 
  Star, 
  EyeOff, 
  Eye, 
  MessageSquare, 
  ShieldCheck, 
  Plus, 
  CheckCircle2, 
  AlertCircle, 
  User, 
  Building2,
  Lock,
  Send,
  RotateCw,
  Bell,
  Globe,
  Linkedin,
  Twitter,
  Instagram,
  Youtube,
  BookOpen,
  ExternalLink,
  Edit3,
  Trash2,
  CalendarClock,
  Ban,
  Save,
  Check,
  X,
  Share2,
  DollarSign,
  GraduationCap,
  Award,
  Fingerprint
} from 'lucide-react';
import { Doctor, Booking, Review, Slot, LanguageCode, DoctorSocialLinks } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';
import { BiometricAuthCard } from '../auth/BiometricAuthCard';

interface DoctorPortalProps {
  currentLanguage: LanguageCode;
}

export const DoctorPortal: React.FC<DoctorPortalProps> = ({ currentLanguage }) => {
  const t = TRANSLATIONS[currentLanguage];
  const [doctors, setDoctors] = useState<Doctor[]>([]);
  const [selectedDoctorId, setSelectedDoctorId] = useState<string>('doc-001');
  const [activeTab, setActiveTab] = useState<'today_queue' | 'slots' | 'profile_links' | 'reviews' | 'biometrics'>('today_queue');

  const [doctor, setDoctor] = useState<Doctor | null>(null);
  const [bookings, setBookings] = useState<Booking[]>([]);
  const [reviews, setReviews] = useState<Review[]>([]);
  const [slots, setSlots] = useState<Slot[]>([]);

  // Filter slots in doctor schedule
  const todayStr = new Date().toISOString().split('T')[0];
  const [selectedScheduleDate, setSelectedScheduleDate] = useState<string>(todayStr);

  // Reply on review state
  const [replyingReviewId, setReplyingReviewId] = useState<string | null>(null);
  const [replyText, setReplyText] = useState<string>('');
  const [hideQuotaError, setHideQuotaError] = useState<string | null>(null);

  // Reschedule Modal State
  const [reschedulingSlot, setReschedulingSlot] = useState<Slot | null>(null);
  const [alternateDate, setAlternateDate] = useState<string>(
    new Date(Date.now() + 86400000).toISOString().split('T')[0]
  );
  const [alternateStartTime, setAlternateStartTime] = useState<string>('10:00 AM');
  const [alternateEndTime, setAlternateEndTime] = useState<string>('10:30 AM');
  const [rescheduleReason, setRescheduleReason] = useState<string>('Emergency Clinical Consultation / Ward Round');
  const [rescheduleError, setRescheduleError] = useState<string | null>(null);
  const [isRescheduling, setIsRescheduling] = useState<boolean>(false);
  const [rescheduleSuccessMsg, setRescheduleSuccessMsg] = useState<string | null>(null);

  // Cancel Modal State
  const [cancellingSlot, setCancellingSlot] = useState<Slot | null>(null);
  const [cancelAlternateDate, setCancelAlternateDate] = useState<string>(
    new Date(Date.now() + 86400000).toISOString().split('T')[0]
  );
  const [cancelReason, setCancelReason] = useState<string>('Doctor on emergency surgical duty');
  const [cancelError, setCancelError] = useState<string | null>(null);
  const [isCancelling, setIsCancelling] = useState<boolean>(false);

  // Bulk Cancel Day Modal State
  const [isBulkCancelModalOpen, setIsBulkCancelModalOpen] = useState<boolean>(false);
  const [bulkCancelDate, setBulkCancelDate] = useState<string>(todayStr);
  const [bulkCancelAlternateDate, setBulkCancelAlternateDate] = useState<string>(
    new Date(Date.now() + 86400000).toISOString().split('T')[0]
  );
  const [bulkCancelReason, setBulkCancelReason] = useState<string>('Doctor unavailable due to medical seminar / emergency');

  // Add Slot State
  const [isAddSlotOpen, setIsAddSlotOpen] = useState<boolean>(false);
  const [newSlotDate, setNewSlotDate] = useState<string>(todayStr);
  const [newSlotStartTime, setNewSlotStartTime] = useState<string>('04:00 PM');
  const [newSlotEndTime, setNewSlotEndTime] = useState<string>('04:30 PM');
  const [newSlotPrice, setNewSlotPrice] = useState<number>(500);
  const [slotFormError, setSlotFormError] = useState<string | null>(null);

  // Profile & Links Edit State
  const [profileForm, setProfileForm] = useState<{
    name: string;
    specialization: string;
    qualification: string;
    experienceYears: number;
    consultationFee: number;
    contactNumber: string;
    bio: string;
    languages: string;
    website: string;
    linkedin: string;
    twitter: string;
    instagram: string;
    youtube: string;
    researchGate: string;
    other: string;
    educationText: string;
    awardsText: string;
  }>({
    name: '',
    specialization: '',
    qualification: '',
    experienceYears: 10,
    consultationFee: 500,
    contactNumber: '',
    bio: '',
    languages: '',
    website: '',
    linkedin: '',
    twitter: '',
    instagram: '',
    youtube: '',
    researchGate: '',
    other: '',
    educationText: '',
    awardsText: '',
  });
  const [profileErrors, setProfileErrors] = useState<Record<string, string>>({});
  const [isSavingProfile, setIsSavingProfile] = useState<boolean>(false);
  const [profileSaveSuccess, setProfileSaveSuccess] = useState<boolean>(false);

  useEffect(() => {
    loadAllDoctors();
  }, []);

  useEffect(() => {
    if (selectedDoctorId) {
      loadDoctorDashboard(selectedDoctorId);
    }
  }, [selectedDoctorId]);

  const loadAllDoctors = async () => {
    const list = await dbService.getDoctors();
    setDoctors(list);
    if (list.length > 0 && !selectedDoctorId) {
      setSelectedDoctorId(list[0].id);
    }
  };

  const loadDoctorDashboard = async (docId: string) => {
    const [docData, docBookings, docReviews, docSlots] = await Promise.all([
      dbService.getDoctorById(docId),
      dbService.getBookingsByDoctor(docId),
      dbService.getReviewsByDoctor(docId, true),
      dbService.getSlotsByDoctor(docId),
    ]);
    setDoctor(docData);
    setBookings(docBookings);
    setReviews(docReviews);
    setSlots(docSlots);

    if (docData) {
      const links = docData.socialLinks || {};
      setProfileForm({
        name: docData.name || '',
        specialization: docData.specialization || '',
        qualification: docData.qualification || '',
        experienceYears: docData.experienceYears || 5,
        consultationFee: docData.consultationFee || 500,
        contactNumber: docData.contactNumber || '',
        bio: docData.bio || '',
        languages: (docData.languages || []).join(', '),
        website: links.website || '',
        linkedin: links.linkedin || '',
        twitter: links.twitter || '',
        instagram: links.instagram || '',
        youtube: links.youtube || '',
        researchGate: links.researchGate || '',
        other: links.other || '',
        educationText: (docData.education || []).join('\n'),
        awardsText: (docData.awards || []).join('\n'),
      });
      setNewSlotPrice(docData.consultationFee || 500);
    }
  };

  const handleStatusChange = async (bookingId: string, newStatus: Booking['status']) => {
    nativeFeedback.tap();
    await dbService.updateBookingStatus(bookingId, newStatus, selectedDoctorId);
    nativeFeedback.success();
    loadDoctorDashboard(selectedDoctorId);
  };

  const handleToggleHideReview = async (reviewId: string) => {
    setHideQuotaError(null);
    nativeFeedback.tap();
    const result = await dbService.toggleHideReview(reviewId, selectedDoctorId);
    if (result.success) {
      nativeFeedback.success();
      loadDoctorDashboard(selectedDoctorId);
    } else {
      nativeFeedback.error();
      setHideQuotaError(result.error || 'Failed to toggle review visibility');
    }
  };

  const handlePostReply = async (reviewId: string) => {
    if (!replyText.trim() || !doctor) return;
    nativeFeedback.tap();
    await dbService.addReviewComment(reviewId, replyText.trim(), doctor.name);
    nativeFeedback.success();
    setReplyingReviewId(null);
    setReplyText('');
    loadDoctorDashboard(selectedDoctorId);
  };

  // Reschedule Slot Handler
  const handleExecuteReschedule = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!reschedulingSlot) return;

    setRescheduleError(null);
    const dateVal = validation.isDateNotPast(alternateDate, 'Alternate Date');
    if (!dateVal.isValid) {
      setRescheduleError(dateVal.error || 'Invalid alternate date');
      return;
    }

    const reasonVal = validation.isValidReason(rescheduleReason);
    if (!reasonVal.isValid) {
      setRescheduleError(reasonVal.error || 'Reason required');
      return;
    }

    setIsRescheduling(true);
    nativeFeedback.tap();

    const result = await dbService.rescheduleDoctorSlot(
      reschedulingSlot.id,
      alternateDate,
      alternateStartTime,
      alternateEndTime,
      rescheduleReason.trim()
    );

    setIsRescheduling(false);

    if (result.success) {
      nativeFeedback.success();
      setRescheduleSuccessMsg(
        `Slot successfully rescheduled to ${alternateDate} (${alternateStartTime}). ${result.affectedBookingsCount} patient appointment(s) updated and notified!`
      );
      setTimeout(() => {
        setRescheduleSuccessMsg(null);
        setReschedulingSlot(null);
        loadDoctorDashboard(selectedDoctorId);
      }, 1800);
    } else {
      nativeFeedback.error();
      setRescheduleError('Failed to reschedule slot.');
    }
  };

  // Cancel Slot Handler
  const handleExecuteCancel = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!cancellingSlot) return;

    setCancelError(null);
    const reasonVal = validation.isValidReason(cancelReason);
    if (!reasonVal.isValid) {
      setCancelError(reasonVal.error || 'Reason required');
      return;
    }

    setIsCancelling(true);
    nativeFeedback.tap();

    await dbService.cancelDoctorSlot(
      cancellingSlot.id,
      cancelReason.trim(),
      cancelAlternateDate || undefined
    );

    setIsCancelling(false);
    nativeFeedback.success();
    setCancellingSlot(null);
    loadDoctorDashboard(selectedDoctorId);
  };

  // Bulk Cancel Entire Day
  const handleExecuteBulkCancelDay = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!doctor) return;

    const reasonVal = validation.isValidReason(bulkCancelReason);
    if (!reasonVal.isValid) return;

    nativeFeedback.tap();
    const clinicId = doctor.associatedClinicIds?.[0] || 'cln-001';

    await dbService.bulkCancelSlotsByDate(
      doctor.id,
      clinicId,
      bulkCancelDate,
      bulkCancelReason.trim(),
      bulkCancelAlternateDate || undefined
    );

    nativeFeedback.success();
    setIsBulkCancelModalOpen(false);
    loadDoctorDashboard(selectedDoctorId);
  };

  // Add Custom Slot
  const handleAddSlot = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!doctor) return;

    setSlotFormError(null);
    const dateVal = validation.isDateNotPast(newSlotDate, 'Slot Date');
    if (!dateVal.isValid) {
      setSlotFormError(dateVal.error || 'Invalid date');
      return;
    }

    nativeFeedback.tap();
    const clinicId = doctor.associatedClinicIds?.[0] || 'cln-001';

    await dbService.createCustomSlot({
      doctorId: doctor.id,
      clinicId,
      date: newSlotDate,
      startTime: newSlotStartTime.trim(),
      endTime: newSlotEndTime.trim(),
      price: Number(newSlotPrice) || 500,
    });

    nativeFeedback.success();
    setIsAddSlotOpen(false);
    loadDoctorDashboard(selectedDoctorId);
  };

  // Save Profile & Web/Social Links
  const handleSaveProfile = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!doctor) return;

    const errors: Record<string, string> = {};

    // Validate Doctor Name
    const nameVal = validation.isValidName(profileForm.name, 'Doctor Name');
    if (!nameVal.isValid) errors.name = nameVal.error!;

    // Validate Contact Phone
    const phoneVal = validation.isValidIndianMobile(profileForm.contactNumber);
    if (!phoneVal.isValid) errors.contactNumber = phoneVal.error!;

    // Validate Fee
    const feeVal = validation.isValidFee(profileForm.consultationFee);
    if (!feeVal.isValid) errors.consultationFee = feeVal.error!;

    // Validate Experience
    const expVal = validation.isValidExperience(profileForm.experienceYears);
    if (!expVal.isValid) errors.experienceYears = expVal.error!;

    // Validate URLs if provided
    if (profileForm.website) {
      const urlVal = validation.isValidUrl(profileForm.website, false, 'Personal Website');
      if (!urlVal.isValid) errors.website = urlVal.error!;
    }
    if (profileForm.linkedin) {
      const urlVal = validation.isValidUrl(profileForm.linkedin, false, 'LinkedIn Profile');
      if (!urlVal.isValid) errors.linkedin = urlVal.error!;
    }
    if (profileForm.twitter) {
      const urlVal = validation.isValidUrl(profileForm.twitter, false, 'Twitter / X URL');
      if (!urlVal.isValid) errors.twitter = urlVal.error!;
    }
    if (profileForm.instagram) {
      const urlVal = validation.isValidUrl(profileForm.instagram, false, 'Instagram Profile');
      if (!urlVal.isValid) errors.instagram = urlVal.error!;
    }
    if (profileForm.youtube) {
      const urlVal = validation.isValidUrl(profileForm.youtube, false, 'YouTube Channel');
      if (!urlVal.isValid) errors.youtube = urlVal.error!;
    }
    if (profileForm.researchGate) {
      const urlVal = validation.isValidUrl(profileForm.researchGate, false, 'ResearchGate / Papers');
      if (!urlVal.isValid) errors.researchGate = urlVal.error!;
    }
    if (profileForm.other) {
      const urlVal = validation.isValidUrl(profileForm.other, false, 'Other Professional Site');
      if (!urlVal.isValid) errors.other = urlVal.error!;
    }

    if (Object.keys(errors).length > 0) {
      setProfileErrors(errors);
      nativeFeedback.warning();
      return;
    }

    setProfileErrors({});
    setIsSavingProfile(true);
    nativeFeedback.tap();

    const socialLinks: DoctorSocialLinks = {
      website: profileForm.website.trim() || undefined,
      linkedin: profileForm.linkedin.trim() || undefined,
      twitter: profileForm.twitter.trim() || undefined,
      instagram: profileForm.instagram.trim() || undefined,
      youtube: profileForm.youtube.trim() || undefined,
      researchGate: profileForm.researchGate.trim() || undefined,
      other: profileForm.other.trim() || undefined,
      practoOrHprUrl: doctor.socialLinks?.practoOrHprUrl,
    };

    const langs = profileForm.languages.split(',').map((l) => l.trim()).filter(Boolean);
    const education = profileForm.educationText.split('\n').map((e) => e.trim()).filter(Boolean);
    const awards = profileForm.awardsText.split('\n').map((a) => a.trim()).filter(Boolean);

    await dbService.updateDoctor(doctor.id, {
      name: profileForm.name.trim(),
      specialization: profileForm.specialization.trim(),
      qualification: profileForm.qualification.trim(),
      experienceYears: Number(profileForm.experienceYears) || 5,
      consultationFee: Number(profileForm.consultationFee) || 500,
      contactNumber: profileForm.contactNumber.trim(),
      bio: profileForm.bio.trim(),
      languages: langs,
      socialLinks,
      education,
      awards,
    });

    setIsSavingProfile(false);
    nativeFeedback.success();
    setProfileSaveSuccess(true);
    setTimeout(() => setProfileSaveSuccess(false), 3000);
    loadDoctorDashboard(selectedDoctorId);
  };

  const hiddenCount = reviews.filter((r) => !r.visible).length;
  const filteredSlots = slots.filter((s) => !selectedScheduleDate || s.date === selectedScheduleDate);

  return (
    <div className="space-y-4 max-w-4xl mx-auto pb-12 animate-in fade-in-50 duration-200">
      {/* Doctor Selector Dropdown (Chamber Context) */}
      <div className="bg-white border border-[#c3c6d6]/60 rounded-2xl p-3.5 shadow-xs flex items-center justify-between">
        <div className="flex items-center space-x-2">
          <Stethoscope className="w-4 h-4 text-[#003d9b]" />
          <span className="text-xs font-bold text-slate-700">Doctor Chamber:</span>
        </div>
        <select
          value={selectedDoctorId}
          onChange={(e) => { setSelectedDoctorId(e.target.value); nativeFeedback.tap(); }}
          className="bg-slate-50 border border-slate-200 text-[#003d9b] text-xs font-bold rounded-xl px-3 py-1.5 focus:outline-none focus:border-[#003d9b]"
        >
          {doctors.map((d) => (
            <option key={d.id} value={d.id}>
              {d.name} ({d.specialization})
            </option>
          ))}
        </select>
      </div>

      {doctor && (
        <div className="bg-white rounded-3xl border border-[#c3c6d6]/60 p-5 sm:p-6 shadow-xs space-y-4">
          <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-3">
            <div className="flex items-center space-x-3.5">
              <img
                src={doctor.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=150&q=80'}
                alt={doctor.name}
                referrerPolicy="no-referrer"
                className="w-14 h-14 rounded-2xl object-cover border border-slate-200 shadow-xs"
              />
              <div>
                <h2 className="text-base sm:text-lg font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
                  <span>{doctor.name}</span>
                  <ShieldCheck className="w-4 h-4 text-emerald-600" />
                </h2>
                <p className="text-xs text-[#003d9b] font-semibold">{doctor.qualification} &bull; {doctor.specialization}</p>
                <div className="flex flex-wrap items-center gap-x-2.5 gap-y-0.5 text-[11px] text-slate-500 font-mono mt-0.5">
                  <span>Reg #{doctor.registrationNumber}</span>
                  <span>&bull;</span>
                  <span className="text-slate-700 font-sans font-bold">OPD Fee: ₹{doctor.consultationFee}</span>
                </div>
              </div>
            </div>

            <div className="flex sm:flex-col items-center sm:items-end justify-between sm:justify-start">
              <span className="text-xs font-extrabold text-amber-600 bg-amber-50 px-2.5 py-1 rounded-xl border border-amber-200 flex items-center space-x-1">
                <Star className="w-3.5 h-3.5 fill-amber-400 text-amber-400" />
                <span>{doctor.rating} Rating</span>
              </span>
              <span className="text-[11px] text-slate-500 mt-1">({doctor.reviewCount} verified reviews)</span>
            </div>
          </div>

          {/* Sub Navigation Tabs */}
          <div className="grid grid-cols-2 sm:grid-cols-5 gap-1.5 bg-slate-100/90 p-1.5 rounded-2xl text-xs font-bold">
            <button
              onClick={() => { setActiveTab('today_queue'); nativeFeedback.tap(); }}
              className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center ${
                activeTab === 'today_queue'
                  ? 'bg-white text-[#003d9b] shadow-xs'
                  : 'text-slate-600 hover:text-[#0b1c30]'
              }`}
            >
              Today OPD ({bookings.filter((b) => b.status === 'waiting' || b.status === 'in_progress').length})
            </button>
            <button
              onClick={() => { setActiveTab('slots'); nativeFeedback.tap(); }}
              className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center ${
                activeTab === 'slots'
                  ? 'bg-white text-[#003d9b] shadow-xs'
                  : 'text-slate-600 hover:text-[#0b1c30]'
              }`}
            >
              Slots ({slots.length})
            </button>
            <button
              onClick={() => { setActiveTab('profile_links'); nativeFeedback.tap(); }}
              className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center ${
                activeTab === 'profile_links'
                  ? 'bg-white text-[#003d9b] shadow-xs'
                  : 'text-slate-600 hover:text-[#0b1c30]'
              }`}
            >
              Profile &amp; Links
            </button>
            <button
              onClick={() => { setActiveTab('reviews'); nativeFeedback.tap(); }}
              className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center ${
                activeTab === 'reviews'
                  ? 'bg-white text-[#003d9b] shadow-xs'
                  : 'text-slate-600 hover:text-[#0b1c30]'
              }`}
            >
              Reviews ({reviews.length})
            </button>
            <button
              onClick={() => { setActiveTab('biometrics'); nativeFeedback.tap(); }}
              className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center flex items-center justify-center space-x-1 ${
                activeTab === 'biometrics'
                  ? 'bg-white text-[#003d9b] shadow-xs'
                  : 'text-slate-600 hover:text-[#0b1c30]'
              }`}
            >
              <Fingerprint className="w-3.5 h-3.5" />
              <span>Biometric Key</span>
            </button>
          </div>
        </div>
      )}

      {/* TAB 1: Today OPD Queue */}
      {activeTab === 'today_queue' && (
        <div className="space-y-3">
          <div className="flex items-center justify-between px-1">
            <span className="text-xs font-bold text-slate-800">Today&apos;s Live Patient Queue</span>
            <span className="text-[11px] text-[#003d9b] font-mono font-semibold">Real-time Chamber Tokens</span>
          </div>

          {bookings.length === 0 ? (
            <div className="bg-white p-8 rounded-2xl border border-slate-200 text-center text-xs text-slate-500 shadow-xs">
              No appointments scheduled for Dr. {doctor?.name} today.
            </div>
          ) : (
            bookings.map((booking) => (
              <div
                key={booking.id}
                className="bg-white rounded-2xl border border-[#c3c6d6]/60 p-4 space-y-3 shadow-xs hover:border-[#003d9b]/40 transition-all"
              >
                <div className="flex items-center justify-between border-b border-slate-100 pb-2.5">
                  <div className="flex items-center space-x-2">
                    <span className="text-xs font-mono font-bold bg-[#eff4ff] text-[#003d9b] px-2.5 py-1 rounded-lg border border-[#d3e4fe]">
                      TOKEN #{booking.queueToken}
                    </span>
                    <h4 className="text-xs font-extrabold text-slate-800 font-mono">{booking.serialNumber}</h4>
                  </div>
                  <span
                    className={`text-[10px] font-bold px-2.5 py-1 rounded-full border uppercase ${
                      booking.status === 'in_progress'
                        ? 'bg-blue-50 text-blue-700 border-blue-200 animate-pulse'
                        : booking.status === 'waiting'
                        ? 'bg-amber-50 text-amber-700 border-amber-200'
                        : booking.status === 'done'
                        ? 'bg-emerald-50 text-emerald-700 border-emerald-200'
                        : 'bg-rose-50 text-rose-700 border-rose-200'
                    }`}
                  >
                    {booking.status.replace('_', ' ')}
                  </span>
                </div>

                <div className="text-xs text-slate-700 space-y-1">
                  <p><strong>Patient:</strong> <span className="text-slate-900 font-medium">{booking.patientName}</span> ({booking.patientPhone})</p>
                  <p><strong>Scheduled Slot:</strong> {booking.slotTime}, {booking.slotDate}</p>
                  {booking.notes && (
                    <p className="text-slate-600 bg-slate-50 border border-slate-200/80 p-2 rounded-xl text-[11px] mt-1">
                      <strong>Symptoms / Notes:</strong> {booking.notes}
                    </p>
                  )}
                </div>

                {/* Queue Transition Controls */}
                <div className="flex items-center space-x-2 pt-1 border-t border-slate-100">
                  <button
                    onClick={() => handleStatusChange(booking.id, 'in_progress')}
                    className="flex-1 bg-blue-600 hover:bg-blue-700 text-white font-bold py-2 rounded-xl text-xs flex items-center justify-center space-x-1 cursor-pointer transition-colors shadow-xs"
                  >
                    <span>Examine (In-Progress)</span>
                  </button>
                  <button
                    onClick={() => handleStatusChange(booking.id, 'done')}
                    className="flex-1 bg-[#003d9b] hover:bg-[#002d73] text-white font-bold py-2 rounded-xl text-xs flex items-center justify-center space-x-1 cursor-pointer transition-colors shadow-xs"
                  >
                    <span>Complete (Done)</span>
                  </button>
                  <button
                    onClick={() => handleStatusChange(booking.id, 'no_show')}
                    className="bg-slate-100 hover:bg-rose-50 text-slate-600 hover:text-rose-700 border border-slate-200 font-semibold px-3 py-2 rounded-xl text-xs cursor-pointer transition-colors"
                  >
                    <span>No Show</span>
                  </button>
                </div>
              </div>
            ))
          )}
        </div>
      )}

      {/* TAB 2: Slot & Schedule Management */}
      {activeTab === 'slots' && (
        <div className="space-y-3">
          {/* Scheduling Actions Header */}
          <div className="bg-white p-5 rounded-3xl border border-[#c3c6d6]/60 shadow-xs space-y-3">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
              <div>
                <span className="text-xs font-bold text-[#0b1c30] flex items-center space-x-1.5">
                  <Calendar className="w-4 h-4 text-[#003d9b]" />
                  <span>OPD Chamber Schedule &amp; Slots</span>
                </span>
                <p className="text-[11px] text-slate-500 mt-0.5">
                  Manage patient consultation slots, change schedules, or cancel with alternate date options.
                </p>
              </div>

              <div className="flex items-center space-x-2">
                <button
                  onClick={() => { setIsAddSlotOpen(true); nativeFeedback.tap(); }}
                  className="bg-[#003d9b] hover:bg-[#002d73] text-white text-xs font-bold px-3.5 py-2 rounded-xl flex items-center space-x-1.5 shadow-sm cursor-pointer transition-colors"
                >
                  <Plus className="w-3.5 h-3.5" />
                  <span>Add Slot</span>
                </button>

                <button
                  onClick={() => { setIsBulkCancelModalOpen(true); nativeFeedback.tap(); }}
                  className="bg-rose-50 hover:bg-rose-100 border border-rose-200 text-rose-700 text-xs font-bold px-3.5 py-2 rounded-xl flex items-center space-x-1.5 cursor-pointer transition-colors"
                >
                  <Ban className="w-3.5 h-3.5" />
                  <span>Cancel Day</span>
                </button>
              </div>
            </div>

            {/* Date Filter Bar */}
            <div className="flex items-center space-x-2 pt-2 border-t border-slate-100">
              <span className="text-[11px] text-slate-600 font-semibold">Filter Date:</span>
              <input
                type="date"
                value={selectedScheduleDate}
                onChange={(e) => setSelectedScheduleDate(e.target.value)}
                className="bg-slate-50 border border-slate-200 text-slate-800 text-xs rounded-xl px-3 py-1.5 focus:outline-none focus:border-[#003d9b]"
              />
              <button
                onClick={() => setSelectedScheduleDate('')}
                className="text-[11px] text-[#003d9b] font-bold hover:underline cursor-pointer"
              >
                Show All Dates
              </button>
            </div>
          </div>

          {/* Inline Add Custom Slot Panel */}
          {isAddSlotOpen && (
            <div className="bg-white border border-[#003d9b]/30 rounded-3xl p-5 shadow-sm space-y-4 animate-in fade-in-50 duration-200">
              <div className="flex items-center justify-between border-b border-slate-100 pb-3">
                <div className="flex items-center space-x-2">
                  <div className="w-8 h-8 rounded-xl bg-[#eff4ff] text-[#003d9b] border border-[#d3e4fe] flex items-center justify-center">
                    <Plus className="w-4 h-4" />
                  </div>
                  <div>
                    <h3 className="text-xs font-extrabold text-[#0b1c30]">Add Consultation Slot</h3>
                    <p className="text-[11px] text-slate-500">Publish open appointment hour for chamber</p>
                  </div>
                </div>
                <button
                  onClick={() => setIsAddSlotOpen(false)}
                  className="p-1.5 rounded-full text-slate-400 hover:text-slate-700 bg-slate-100 cursor-pointer"
                >
                  <X className="w-4 h-4" />
                </button>
              </div>

              <form onSubmit={handleAddSlot} className="space-y-3 text-xs">
                {slotFormError && (
                  <div className="bg-rose-50 border border-rose-200 p-2.5 rounded-xl text-rose-700 flex items-center space-x-2">
                    <AlertCircle className="w-4 h-4 text-rose-500 shrink-0" />
                    <span>{slotFormError}</span>
                  </div>
                )}

                <div>
                  <label className="block text-slate-700 font-semibold mb-1">Date *</label>
                  <input
                    type="date"
                    required
                    min={todayStr}
                    value={newSlotDate}
                    onChange={(e) => setNewSlotDate(e.target.value)}
                    className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                  />
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                  <div>
                    <label className="block text-slate-700 font-semibold mb-1">Start Time *</label>
                    <input
                      type="text"
                      required
                      value={newSlotStartTime}
                      onChange={(e) => setNewSlotStartTime(e.target.value)}
                      placeholder="04:00 PM"
                      className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                    />
                  </div>

                  <div>
                    <label className="block text-slate-700 font-semibold mb-1">End Time *</label>
                    <input
                      type="text"
                      required
                      value={newSlotEndTime}
                      onChange={(e) => setNewSlotEndTime(e.target.value)}
                      placeholder="04:30 PM"
                      className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                    />
                  </div>
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1">OPD Consultation Fee (₹)</label>
                  <input
                    type="number"
                    min="0"
                    value={newSlotPrice}
                    onChange={(e) => setNewSlotPrice(Number(e.target.value))}
                    className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                  />
                </div>

                <div className="flex items-center space-x-2 pt-2">
                  <button
                    type="submit"
                    className="flex-1 bg-[#003d9b] hover:bg-[#002d73] text-white font-bold py-2.5 rounded-xl flex items-center justify-center space-x-1.5 transition-colors shadow-sm cursor-pointer"
                  >
                    <Plus className="w-4 h-4" />
                    <span>Publish Slot</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setIsAddSlotOpen(false)}
                    className="bg-slate-100 hover:bg-slate-200 text-slate-700 font-semibold px-4 py-2.5 rounded-xl cursor-pointer"
                  >
                    Cancel
                  </button>
                </div>
              </form>
            </div>
          )}

          {/* Inline Reschedule Slot Panel */}
          {reschedulingSlot && (
            <div className="bg-white border border-[#003d9b]/40 rounded-3xl p-5 shadow-md space-y-4 animate-in fade-in-50 duration-200">
              <div className="flex items-center justify-between border-b border-slate-100 pb-3">
                <div className="flex items-center space-x-2">
                  <div className="w-8 h-8 rounded-xl bg-[#eff4ff] text-[#003d9b] border border-[#d3e4fe] flex items-center justify-center">
                    <CalendarClock className="w-4 h-4" />
                  </div>
                  <div>
                    <h3 className="text-xs font-extrabold text-[#0b1c30]">Reschedule Consultation Slot</h3>
                    <p className="text-[11px] text-[#003d9b] font-mono">Current: {reschedulingSlot.date} ({reschedulingSlot.startTime})</p>
                  </div>
                </div>
                <button
                  onClick={() => setReschedulingSlot(null)}
                  className="p-1.5 rounded-full text-slate-400 hover:text-slate-700 bg-slate-100 cursor-pointer"
                >
                  <X className="w-4 h-4" />
                </button>
              </div>

              {rescheduleSuccessMsg ? (
                <div className="bg-emerald-50 border border-emerald-200 p-4 rounded-2xl text-xs text-emerald-800 flex items-center space-x-3">
                  <CheckCircle2 className="w-6 h-6 text-emerald-600 shrink-0" />
                  <div>
                    <p className="font-bold text-emerald-900">Schedule Updated!</p>
                    <p className="text-[11px] text-emerald-700 mt-0.5">{rescheduleSuccessMsg}</p>
                  </div>
                </div>
              ) : (
                <form onSubmit={handleExecuteReschedule} className="space-y-3 text-xs">
                  {rescheduleError && (
                    <div className="bg-rose-50 border border-rose-200 p-2.5 rounded-xl text-rose-700 flex items-center space-x-2">
                      <AlertCircle className="w-4 h-4 text-rose-500 shrink-0" />
                      <span>{rescheduleError}</span>
                    </div>
                  )}

                  <div>
                    <label className="block text-slate-700 font-semibold mb-1">New / Alternate Date *</label>
                    <input
                      type="date"
                      required
                      min={todayStr}
                      value={alternateDate}
                      onChange={(e) => setAlternateDate(e.target.value)}
                      className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                    />
                  </div>

                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                    <div>
                      <label className="block text-slate-700 font-semibold mb-1">Start Time *</label>
                      <input
                        type="text"
                        required
                        value={alternateStartTime}
                        onChange={(e) => setAlternateStartTime(e.target.value)}
                        placeholder="e.g. 10:00 AM"
                        className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                      />
                    </div>
                    <div>
                      <label className="block text-slate-700 font-semibold mb-1">End Time *</label>
                      <input
                        type="text"
                        required
                        value={alternateEndTime}
                        onChange={(e) => setAlternateEndTime(e.target.value)}
                        placeholder="e.g. 10:30 AM"
                        className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                      />
                    </div>
                  </div>

                  <div>
                    <label className="block text-slate-700 font-semibold mb-1">Reason for Rescheduling *</label>
                    <input
                      type="text"
                      required
                      value={rescheduleReason}
                      onChange={(e) => setRescheduleReason(e.target.value)}
                      placeholder="e.g. Emergency ward round / Medical conference"
                      className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                    />
                    <p className="text-[10px] text-slate-500 mt-1">This explanation will be shared with the patient.</p>
                  </div>

                  <div className="flex items-center space-x-2 pt-2">
                    <button
                      type="submit"
                      disabled={isRescheduling}
                      className="flex-1 bg-[#003d9b] hover:bg-[#002d73] text-white font-bold py-2.5 rounded-xl flex items-center justify-center space-x-1.5 transition-colors shadow-sm cursor-pointer"
                    >
                      {isRescheduling ? <RotateCw className="w-4 h-4 animate-spin" /> : <CalendarClock className="w-4 h-4" />}
                      <span>{isRescheduling ? 'Rescheduling...' : 'Confirm Reschedule'}</span>
                    </button>
                    <button
                      type="button"
                      onClick={() => setReschedulingSlot(null)}
                      className="bg-slate-100 hover:bg-slate-200 text-slate-700 font-semibold px-4 py-2.5 rounded-xl cursor-pointer"
                    >
                      Cancel
                    </button>
                  </div>
                </form>
              )}
            </div>
          )}

          {/* Inline Cancel Slot Panel */}
          {cancellingSlot && (
            <div className="bg-white border border-rose-200 rounded-3xl p-5 shadow-md space-y-4 animate-in fade-in-50 duration-200">
              <div className="flex items-center justify-between border-b border-slate-100 pb-3">
                <div className="flex items-center space-x-2">
                  <div className="w-8 h-8 rounded-xl bg-rose-50 text-rose-700 border border-rose-200 flex items-center justify-center">
                    <Ban className="w-4 h-4" />
                  </div>
                  <div>
                    <h3 className="text-xs font-extrabold text-slate-900">Cancel Consultation Slot</h3>
                    <p className="text-[11px] text-rose-600 font-mono">{cancellingSlot.date} ({cancellingSlot.startTime})</p>
                  </div>
                </div>
                <button
                  onClick={() => setCancellingSlot(null)}
                  className="p-1.5 rounded-full text-slate-400 hover:text-slate-700 bg-slate-100 cursor-pointer"
                >
                  <X className="w-4 h-4" />
                </button>
              </div>

              <form onSubmit={handleExecuteCancel} className="space-y-3 text-xs">
                {cancelError && (
                  <div className="bg-rose-50 border border-rose-200 p-2.5 rounded-xl text-rose-700 flex items-center space-x-2">
                    <AlertCircle className="w-4 h-4 text-rose-500 shrink-0" />
                    <span>{cancelError}</span>
                  </div>
                )}

                <div>
                  <label className="block text-slate-700 font-semibold mb-1">Reason for Cancellation *</label>
                  <input
                    type="text"
                    required
                    value={cancelReason}
                    onChange={(e) => setCancelReason(e.target.value)}
                    placeholder="e.g. Doctor on emergency surgical duty"
                    className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-rose-500 focus:bg-white focus:outline-none"
                  />
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1">Suggest Alternate Available Date (Optional)</label>
                  <input
                    type="date"
                    min={todayStr}
                    value={cancelAlternateDate}
                    onChange={(e) => setCancelAlternateDate(e.target.value)}
                    className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                  />
                  <p className="text-[10px] text-slate-500 mt-1">Patients will receive this alternate date recommendation.</p>
                </div>

                <div className="flex items-center space-x-2 pt-2">
                  <button
                    type="submit"
                    disabled={isCancelling}
                    className="flex-1 bg-rose-600 hover:bg-rose-700 text-white font-bold py-2.5 rounded-xl flex items-center justify-center space-x-1.5 transition-colors shadow-sm cursor-pointer"
                  >
                    {isCancelling ? <RotateCw className="w-4 h-4 animate-spin" /> : <Ban className="w-4 h-4" />}
                    <span>{isCancelling ? 'Cancelling...' : 'Confirm Cancel'}</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setCancellingSlot(null)}
                    className="bg-slate-100 hover:bg-slate-200 text-slate-700 font-semibold px-4 py-2.5 rounded-xl cursor-pointer"
                  >
                    Close
                  </button>
                </div>
              </form>
            </div>
          )}

          {/* Inline Bulk Cancel Day Panel */}
          {isBulkCancelModalOpen && (
            <div className="bg-white border border-rose-200 rounded-3xl p-5 shadow-md space-y-4 animate-in fade-in-50 duration-200">
              <div className="flex items-center justify-between border-b border-slate-100 pb-3">
                <div className="flex items-center space-x-2">
                  <div className="w-8 h-8 rounded-xl bg-rose-50 text-rose-700 border border-rose-200 flex items-center justify-center">
                    <Ban className="w-4 h-4" />
                  </div>
                  <div>
                    <h3 className="text-xs font-extrabold text-slate-900">Cancel Entire Day Schedule</h3>
                    <p className="text-[11px] text-rose-600">Bulk cancel all appointments with alternate date notification</p>
                  </div>
                </div>
                <button
                  onClick={() => setIsBulkCancelModalOpen(false)}
                  className="p-1.5 rounded-full text-slate-400 hover:text-slate-700 bg-slate-100 cursor-pointer"
                >
                  <X className="w-4 h-4" />
                </button>
              </div>

              <form onSubmit={handleExecuteBulkCancelDay} className="space-y-3 text-xs">
                <div>
                  <label className="block text-slate-700 font-semibold mb-1">Target Date to Cancel *</label>
                  <input
                    type="date"
                    required
                    value={bulkCancelDate}
                    onChange={(e) => setBulkCancelDate(e.target.value)}
                    className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-rose-500 focus:bg-white focus:outline-none"
                  />
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1">Reason for Cancellation *</label>
                  <input
                    type="text"
                    required
                    value={bulkCancelReason}
                    onChange={(e) => setBulkCancelReason(e.target.value)}
                    placeholder="e.g. Doctor attending medical conference"
                    className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-rose-500 focus:bg-white focus:outline-none"
                  />
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1">Suggest Alternate Available Date *</label>
                  <input
                    type="date"
                    required
                    min={todayStr}
                    value={bulkCancelAlternateDate}
                    onChange={(e) => setBulkCancelAlternateDate(e.target.value)}
                    className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                  />
                </div>

                <div className="flex items-center space-x-2 pt-2">
                  <button
                    type="submit"
                    className="flex-1 bg-rose-600 hover:bg-rose-700 text-white font-bold py-2.5 rounded-xl flex items-center justify-center space-x-1.5 transition-colors shadow-sm cursor-pointer"
                  >
                    <Ban className="w-4 h-4" />
                    <span>Cancel Day &amp; Notify Patients</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setIsBulkCancelModalOpen(false)}
                    className="bg-slate-100 hover:bg-slate-200 text-slate-700 font-semibold px-4 py-2.5 rounded-xl cursor-pointer"
                  >
                    Close
                  </button>
                </div>
              </form>
            </div>
          )}

          {/* Slots Listing */}
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            {filteredSlots.length === 0 ? (
              <div className="col-span-full py-8 text-center bg-white border border-slate-200 rounded-2xl text-xs text-slate-500 shadow-xs">
                No slots found for date {selectedScheduleDate || 'all'}. Click &quot;Add Slot&quot; to publish new consultation hours.
              </div>
            ) : (
              filteredSlots.map((slot) => {
                const isCancelled = slot.status === 'cancelled';
                const isRescheduled = slot.status === 'rescheduled';
                const isOpen = slot.status === 'open';
                const isBooked = slot.status === 'booked';

                return (
                  <div
                    key={slot.id}
                    className={`bg-white border rounded-2xl p-4 text-xs space-y-2.5 shadow-xs transition-all ${
                      isCancelled
                        ? 'border-rose-200 bg-rose-50/30'
                        : isRescheduled
                        ? 'border-indigo-200 bg-indigo-50/30'
                        : 'border-[#c3c6d6]/60 hover:border-[#003d9b]/40'
                    }`}
                  >
                    <div className="flex items-center justify-between">
                      <div>
                        <span className="font-extrabold text-[#0b1c30] text-xs">{slot.startTime} - {slot.endTime}</span>
                        <p className="text-[11px] text-slate-500 font-mono">{slot.date}</p>
                      </div>

                      <span
                        className={`text-[10px] font-bold px-2.5 py-0.5 rounded-full uppercase border ${
                          isOpen
                            ? 'bg-emerald-50 text-emerald-700 border-emerald-200'
                            : isBooked
                            ? 'bg-blue-50 text-blue-700 border-blue-200'
                            : isCancelled
                            ? 'bg-rose-50 text-rose-700 border-rose-200'
                            : 'bg-indigo-50 text-indigo-700 border-indigo-200'
                        }`}
                      >
                        {slot.status}
                      </span>
                    </div>

                    {/* Rescheduled / Cancelled Notes */}
                    {isCancelled && (
                      <div className="bg-rose-50 border border-rose-200 p-2 rounded-xl text-[11px] text-rose-800 space-y-0.5">
                        <p><strong>Reason:</strong> {slot.cancellationReason || 'Doctor unavailable'}</p>
                        {slot.alternateDateNote && <p className="text-rose-700 font-bold">{slot.alternateDateNote}</p>}
                      </div>
                    )}

                    {isRescheduled && (
                      <div className="bg-indigo-50 border border-indigo-200 p-2 rounded-xl text-[11px] text-indigo-800 space-y-0.5">
                        <p><strong>Rescheduled to:</strong> {slot.rescheduledToDate} ({slot.rescheduledToTime})</p>
                        {slot.cancellationReason && <p><strong>Reason:</strong> {slot.cancellationReason}</p>}
                      </div>
                    )}

                    {/* Slot Actions (Change Schedule / Cancel) */}
                    {!isCancelled && !isRescheduled && (
                      <div className="flex items-center space-x-2 pt-1.5 border-t border-slate-100">
                        <button
                          onClick={() => {
                            setReschedulingSlot(slot);
                            setRescheduleError(null);
                            nativeFeedback.tap();
                          }}
                          className="flex-1 bg-slate-50 hover:bg-[#eff4ff] border border-slate-200 hover:border-[#d3e4fe] text-[#003d9b] text-[11px] font-bold py-1.5 rounded-xl flex items-center justify-center space-x-1 transition-colors cursor-pointer"
                        >
                          <CalendarClock className="w-3.5 h-3.5" />
                          <span>Reschedule Slot</span>
                        </button>

                        <button
                          onClick={() => {
                            setCancellingSlot(slot);
                            setCancelError(null);
                            nativeFeedback.tap();
                          }}
                          className="bg-slate-50 hover:bg-rose-50 border border-slate-200 hover:border-rose-200 text-slate-600 hover:text-rose-700 text-[11px] font-bold px-3 py-1.5 rounded-xl flex items-center space-x-1 transition-colors cursor-pointer"
                        >
                          <Ban className="w-3.5 h-3.5" />
                          <span>Cancel</span>
                        </button>
                      </div>
                    )}
                  </div>
                );
              })
            )}
          </div>
        </div>
      )}

      {/* TAB 3: Doctor Profile & Web/Social Links Editor */}
      {activeTab === 'profile_links' && (
        <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-5 sm:p-6 space-y-5 shadow-xs">
          <div className="flex items-center justify-between border-b border-slate-100 pb-3">
            <div>
              <h3 className="text-sm font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
                <Edit3 className="w-4 h-4 text-[#003d9b]" />
                <span>Doctor Profile &amp; Official Sites</span>
              </h3>
              <p className="text-[11px] text-slate-500 mt-0.5">
                Update credentials, website, social links (LinkedIn, Twitter/X, Instagram, YouTube, ResearchGate) with live validation.
              </p>
            </div>

            {profileSaveSuccess && (
              <span className="bg-emerald-50 text-emerald-700 border border-emerald-200 text-xs font-bold px-3 py-1 rounded-xl flex items-center space-x-1">
                <CheckCircle2 className="w-3.5 h-3.5" />
                <span>Profile Saved!</span>
              </span>
            )}
          </div>

          <form onSubmit={handleSaveProfile} className="space-y-4 text-xs">
            {/* Primary Details */}
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
              <div>
                <label className="block text-slate-700 font-semibold mb-1">Doctor Name *</label>
                <input
                  type="text"
                  required
                  value={profileForm.name}
                  onChange={(e) => setProfileForm({ ...profileForm, name: e.target.value })}
                  className={`w-full bg-slate-50 border ${profileErrors.name ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none`}
                />
                {profileErrors.name && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.name}</p>}
              </div>

              <div>
                <label className="block text-slate-700 font-semibold mb-1">Contact Mobile Number *</label>
                <input
                  type="tel"
                  required
                  value={profileForm.contactNumber}
                  onChange={(e) => setProfileForm({ ...profileForm, contactNumber: e.target.value })}
                  placeholder="+91 98450 12345"
                  className={`w-full bg-slate-50 border ${profileErrors.contactNumber ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none`}
                />
                {profileErrors.contactNumber && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.contactNumber}</p>}
              </div>

              <div>
                <label className="block text-slate-700 font-semibold mb-1">Specialization</label>
                <input
                  type="text"
                  value={profileForm.specialization}
                  onChange={(e) => setProfileForm({ ...profileForm, specialization: e.target.value })}
                  className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-semibold mb-1">Qualifications &amp; Degrees</label>
                <input
                  type="text"
                  value={profileForm.qualification}
                  onChange={(e) => setProfileForm({ ...profileForm, qualification: e.target.value })}
                  className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-semibold mb-1">Experience (Years) *</label>
                <input
                  type="number"
                  min="0"
                  max="60"
                  value={profileForm.experienceYears}
                  onChange={(e) => setProfileForm({ ...profileForm, experienceYears: Number(e.target.value) })}
                  className={`w-full bg-slate-50 border ${profileErrors.experienceYears ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none`}
                />
                {profileErrors.experienceYears && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.experienceYears}</p>}
              </div>

              <div>
                <label className="block text-slate-700 font-semibold mb-1">Consultation Fee (₹) *</label>
                <input
                  type="number"
                  min="0"
                  value={profileForm.consultationFee}
                  onChange={(e) => setProfileForm({ ...profileForm, consultationFee: Number(e.target.value) })}
                  className={`w-full bg-slate-50 border ${profileErrors.consultationFee ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none`}
                />
                {profileErrors.consultationFee && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.consultationFee}</p>}
              </div>
            </div>

            <div>
              <label className="block text-slate-700 font-semibold mb-1">Languages Spoken (comma separated)</label>
              <input
                type="text"
                value={profileForm.languages}
                onChange={(e) => setProfileForm({ ...profileForm, languages: e.target.value })}
                placeholder="English, Hindi, Bengali, Kannada"
                className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-700 font-semibold mb-1">Professional Bio</label>
              <textarea
                rows={3}
                value={profileForm.bio}
                onChange={(e) => setProfileForm({ ...profileForm, bio: e.target.value })}
                className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
              />
            </div>

            {/* Official Web & Social Profiles Section */}
            <div className="bg-[#eff4ff]/60 p-4 rounded-2xl border border-[#d3e4fe] space-y-3">
              <div className="flex items-center space-x-2 text-[#003d9b] font-bold">
                <Globe className="w-4 h-4" />
                <span>Doctor&apos;s Official Sites &amp; Social Links</span>
              </div>
              <p className="text-[11px] text-slate-600">
                Patients will see these verified links directly on your doctor profile. Valid URL format (`https://...`) is checked automatically.
              </p>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                    <Globe className="w-3.5 h-3.5 text-[#003d9b]" />
                    <span>Personal / Clinic Website</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.website}
                    onChange={(e) => setProfileForm({ ...profileForm, website: e.target.value })}
                    placeholder="https://drsharma.in"
                    className={`w-full bg-white border ${profileErrors.website ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none`}
                  />
                  {profileErrors.website && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.website}</p>}
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                    <Linkedin className="w-3.5 h-3.5 text-sky-600" />
                    <span>LinkedIn Profile</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.linkedin}
                    onChange={(e) => setProfileForm({ ...profileForm, linkedin: e.target.value })}
                    placeholder="https://linkedin.com/in/doctor-profile"
                    className={`w-full bg-white border ${profileErrors.linkedin ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none`}
                  />
                  {profileErrors.linkedin && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.linkedin}</p>}
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                    <Youtube className="w-3.5 h-3.5 text-rose-600" />
                    <span>YouTube Channel / Health Videos</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.youtube}
                    onChange={(e) => setProfileForm({ ...profileForm, youtube: e.target.value })}
                    placeholder="https://youtube.com/@DoctorHealthChannel"
                    className={`w-full bg-white border ${profileErrors.youtube ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none`}
                  />
                  {profileErrors.youtube && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.youtube}</p>}
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                    <Instagram className="w-3.5 h-3.5 text-pink-600" />
                    <span>Instagram Profile</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.instagram}
                    onChange={(e) => setProfileForm({ ...profileForm, instagram: e.target.value })}
                    placeholder="https://instagram.com/dr.clinic"
                    className={`w-full bg-white border ${profileErrors.instagram ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none`}
                  />
                  {profileErrors.instagram && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.instagram}</p>}
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                    <Twitter className="w-3.5 h-3.5 text-slate-700" />
                    <span>X / Twitter</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.twitter}
                    onChange={(e) => setProfileForm({ ...profileForm, twitter: e.target.value })}
                    placeholder="https://twitter.com/doctor_handle"
                    className={`w-full bg-white border ${profileErrors.twitter ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none`}
                  />
                  {profileErrors.twitter && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.twitter}</p>}
                </div>

                <div>
                  <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                    <BookOpen className="w-3.5 h-3.5 text-emerald-600" />
                    <span>ResearchGate / Academic Papers</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.researchGate}
                    onChange={(e) => setProfileForm({ ...profileForm, researchGate: e.target.value })}
                    placeholder="https://researchgate.net/profile/..."
                    className={`w-full bg-white border ${profileErrors.researchGate ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none`}
                  />
                  {profileErrors.researchGate && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.researchGate}</p>}
                </div>

                <div className="sm:col-span-2">
                  <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                    <ExternalLink className="w-3.5 h-3.5 text-indigo-600" />
                    <span>Other Portfolio / Medical Society Profile URL</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.other}
                    onChange={(e) => setProfileForm({ ...profileForm, other: e.target.value })}
                    placeholder="https://scholar.google.com/citations?user=..."
                    className={`w-full bg-white border ${profileErrors.other ? 'border-rose-500' : 'border-slate-200'} rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none`}
                  />
                  {profileErrors.other && <p className="text-[10px] text-rose-600 mt-1">{profileErrors.other}</p>}
                </div>
              </div>
            </div>

            {/* Education & Awards */}
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
              <div>
                <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                  <GraduationCap className="w-3.5 h-3.5 text-[#003d9b]" />
                  <span>Education &amp; Training (One per line)</span>
                </label>
                <textarea
                  rows={3}
                  value={profileForm.educationText}
                  onChange={(e) => setProfileForm({ ...profileForm, educationText: e.target.value })}
                  placeholder="MBBS - BMCRI&#10;MD Internal Medicine - MMC"
                  className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-semibold mb-1 flex items-center space-x-1">
                  <Award className="w-3.5 h-3.5 text-amber-600" />
                  <span>Awards &amp; Honors (One per line)</span>
                </label>
                <textarea
                  rows={3}
                  value={profileForm.awardsText}
                  onChange={(e) => setProfileForm({ ...profileForm, awardsText: e.target.value })}
                  placeholder="State Primary Care Award 2023&#10;IMA Fellowship Citation"
                  className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                />
              </div>
            </div>

            <div className="pt-2">
              <button
                type="submit"
                disabled={isSavingProfile}
                className="w-full bg-[#003d9b] hover:bg-[#002d73] text-white font-bold py-3 rounded-2xl flex items-center justify-center space-x-2 transition-all shadow-md active:scale-98 cursor-pointer"
              >
                {isSavingProfile ? <RotateCw className="w-4 h-4 animate-spin" /> : <Save className="w-4 h-4" />}
                <span>{isSavingProfile ? 'Saving Profile & Links...' : 'Save Profile Changes & Links'}</span>
              </button>
            </div>
          </form>
        </div>
      )}

      {/* TAB 4: Reviews & 10-Hide Transparency Quota */}
      {activeTab === 'reviews' && (
        <div className="space-y-3">
          {/* Quota Tracker Banner */}
          <div className="bg-white border border-[#c3c6d6]/60 p-5 rounded-3xl shadow-xs space-y-2.5">
            <div className="flex items-center justify-between">
              <span className="text-xs font-bold text-[#0b1c30]">10-Review Hide Quota</span>
              <span className={`text-xs font-mono font-bold px-2.5 py-1 rounded-xl border ${
                hiddenCount >= 10 ? 'bg-rose-50 text-rose-700 border-rose-200' : 'bg-[#eff4ff] text-[#003d9b] border-[#d3e4fe]'
              }`}>
                {hiddenCount} / 10 Hidden
              </span>
            </div>

            <div className="w-full bg-slate-100 h-2.5 rounded-full overflow-hidden">
              <div
                className={`h-full transition-all ${hiddenCount >= 10 ? 'bg-rose-500' : 'bg-[#003d9b]'}`}
                style={{ width: `${(hiddenCount / 10) * 100}%` }}
              />
            </div>

            <p className="text-[11px] text-slate-500 leading-relaxed">
              Under platform rules, you may hide up to 10 non-constructive reviews. <strong>Note: Your overall star rating ({doctor?.rating}★) remains computed over ALL reviews</strong> to maintain patient trust.
            </p>

            {hideQuotaError && (
              <div className="bg-rose-50 border border-rose-200 p-2.5 rounded-xl text-xs text-rose-700 flex items-start space-x-2">
                <AlertCircle className="w-4 h-4 text-rose-500 shrink-0 mt-0.5" />
                <span>{hideQuotaError}</span>
              </div>
            )}
          </div>

          {/* All Reviews list with Hide toggle & Reply actions */}
          <div className="space-y-3">
            {reviews.map((rev) => (
              <div
                key={rev.id}
                className={`bg-white rounded-2xl border p-4 space-y-2.5 shadow-xs transition-all ${
                  rev.visible ? 'border-[#c3c6d6]/60' : 'border-amber-200 bg-amber-50/20'
                }`}
              >
                <div className="flex items-center justify-between">
                  <div>
                    <span className="text-xs font-bold text-slate-900">{rev.patientName}</span>
                    <div className="flex items-center space-x-0.5 text-amber-500 mt-0.5">
                      {[...Array(rev.rating)].map((_, i) => (
                        <Star key={i} className="w-3.5 h-3.5 fill-amber-400 text-amber-400" />
                      ))}
                    </div>
                  </div>

                  <button
                    onClick={() => handleToggleHideReview(rev.id)}
                    className={`text-xs font-bold px-3 py-1.5 rounded-xl border flex items-center space-x-1.5 transition-all cursor-pointer ${
                      rev.visible
                        ? 'bg-slate-50 border-slate-200 text-slate-600 hover:text-amber-700 hover:bg-amber-50'
                        : 'bg-amber-50 text-amber-800 border-amber-300'
                    }`}
                  >
                    {rev.visible ? (
                      <>
                        <EyeOff className="w-3.5 h-3.5" />
                        <span>Hide from Public</span>
                      </>
                    ) : (
                      <>
                        <Eye className="w-3.5 h-3.5" />
                        <span>Hidden (Unhide)</span>
                      </>
                    )}
                  </button>
                </div>

                <p className="text-xs text-slate-700">{rev.text}</p>

                {rev.clinicComment && (
                  <div className="bg-[#eff4ff] border-l-3 border-[#003d9b] p-2.5 rounded-r-xl text-[11px] space-y-0.5">
                    <span className="font-bold text-[#003d9b]">Doctor / Clinic Response:</span>
                    <p className="text-slate-700">{rev.clinicComment}</p>
                  </div>
                )}

                {replyingReviewId === rev.id ? (
                  <div className="space-y-2 pt-1 border-t border-slate-100">
                    <textarea
                      rows={2}
                      value={replyText}
                      onChange={(e) => setReplyText(e.target.value)}
                      placeholder="Write your professional response to this review..."
                      className="w-full bg-slate-50 border border-slate-200 rounded-xl p-2.5 text-xs text-slate-800 focus:border-[#003d9b] focus:bg-white focus:outline-none"
                    />
                    <div className="flex items-center space-x-2">
                      <button
                        onClick={() => handlePostReply(rev.id)}
                        className="bg-[#003d9b] hover:bg-[#002d73] text-white text-xs font-bold px-3.5 py-1.5 rounded-xl flex items-center space-x-1 cursor-pointer transition-colors shadow-xs"
                      >
                        <Send className="w-3.5 h-3.5" />
                        <span>Post Response</span>
                      </button>
                      <button
                        onClick={() => { setReplyingReviewId(null); setReplyText(''); }}
                        className="bg-slate-100 hover:bg-slate-200 text-slate-600 text-xs font-semibold px-3 py-1.5 rounded-xl cursor-pointer"
                      >
                        Cancel
                      </button>
                    </div>
                  </div>
                ) : (
                  !rev.clinicComment && (
                    <button
                      onClick={() => { setReplyingReviewId(rev.id); setReplyText(''); nativeFeedback.tap(); }}
                      className="text-xs font-bold text-[#003d9b] hover:underline flex items-center space-x-1 pt-1 cursor-pointer"
                    >
                      <MessageSquare className="w-3.5 h-3.5" />
                      <span>Reply to Patient</span>
                    </button>
                  )
                )}
              </div>
            ))}
          </div>
        </div>
      )}

      {/* TAB 5: Web Authentication & Biometric Hardware Keys */}
      {activeTab === 'biometrics' && (
        <div className="space-y-4">
          <BiometricAuthCard
            targetRole="doctor"
            onSuccess={() => {
              loadDoctorDashboard(selectedDoctorId);
            }}
          />
        </div>
      )}
    </div>
  );
};
