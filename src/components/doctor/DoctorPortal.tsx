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
  Award
} from 'lucide-react';
import { Doctor, Booking, Review, Slot, LanguageCode, DoctorSocialLinks } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';

interface DoctorPortalProps {
  currentLanguage: LanguageCode;
}

export const DoctorPortal: React.FC<DoctorPortalProps> = ({ currentLanguage }) => {
  const t = TRANSLATIONS[currentLanguage];
  const [doctors, setDoctors] = useState<Doctor[]>([]);
  const [selectedDoctorId, setSelectedDoctorId] = useState<string>('doc-001');
  const [activeTab, setActiveTab] = useState<'today_queue' | 'slots' | 'profile_links' | 'reviews'>('today_queue');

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
      dbService.getReviewsByDoctor(docId, true), // Doctor sees all reviews including hidden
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

  // Bulk Cancel Entire Day Schedule
  const handleExecuteBulkCancelDay = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!doctor) return;

    const reasonVal = validation.isValidReason(bulkCancelReason);
    if (!reasonVal.isValid) {
      alert(reasonVal.error || 'Reason required');
      return;
    }

    nativeFeedback.tap();
    await dbService.bulkCancelDoctorDay(
      doctor.id,
      bulkCancelDate,
      bulkCancelReason.trim(),
      bulkCancelAlternateDate || undefined
    );
    nativeFeedback.success();
    setIsBulkCancelModalOpen(false);
    loadDoctorDashboard(selectedDoctorId);
  };

  // Add Single Slot Handler
  const handleAddSlot = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!doctor) return;

    setSlotFormError(null);
    const dateVal = validation.isDateNotPast(newSlotDate, 'Slot Date');
    if (!dateVal.isValid) {
      setSlotFormError(dateVal.error || 'Date invalid');
      return;
    }

    const feeVal = validation.isValidFee(newSlotPrice);
    if (!feeVal.isValid) {
      setSlotFormError(feeVal.error || 'Fee invalid');
      return;
    }

    nativeFeedback.tap();
    const primaryClinicId = doctor.associatedClinicIds[0] || 'cln-001';
    await dbService.createSingleDoctorSlot(
      doctor.id,
      primaryClinicId,
      newSlotDate,
      newSlotStartTime,
      newSlotEndTime,
      Number(newSlotPrice) || 500
    );

    nativeFeedback.success();
    setIsAddSlotOpen(false);
    loadDoctorDashboard(selectedDoctorId);
  };

  // Profile Form Save Handler with Full Validation
  const handleSaveProfile = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!doctor) return;

    const errors: Record<string, string> = {};

    // Validate Name
    const nameVal = validation.isValidName(profileForm.name, 'Doctor Name');
    if (!nameVal.isValid) errors.name = nameVal.error!;

    // Validate Phone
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
    <div className="space-y-4">
      {/* Doctor Selector Dropdown (Chamber Context) */}
      <div className="bg-slate-950 p-3 rounded-2xl border border-slate-800 flex items-center justify-between shadow-xs">
        <div className="flex items-center space-x-2">
          <Stethoscope className="w-4 h-4 text-teal-400" />
          <span className="text-xs font-bold text-slate-300">Doctor Chamber:</span>
        </div>
        <select
          value={selectedDoctorId}
          onChange={(e) => { setSelectedDoctorId(e.target.value); nativeFeedback.tap(); }}
          className="bg-slate-900 border border-slate-700 text-teal-300 text-xs font-semibold rounded-lg px-2.5 py-1 focus:outline-none"
        >
          {doctors.map((d) => (
            <option key={d.id} value={d.id}>
              {d.name} ({d.specialization})
            </option>
          ))}
        </select>
      </div>

      {doctor && (
        <div className="bg-slate-950 rounded-3xl border border-slate-800 p-4 shadow-xl space-y-3">
          <div className="flex items-start justify-between">
            <div className="flex items-center space-x-3">
              <img
                src={doctor.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=150&q=80'}
                alt={doctor.name}
                referrerPolicy="no-referrer"
                className="w-12 h-12 rounded-xl object-cover border border-slate-700"
              />
              <div>
                <h2 className="text-sm font-extrabold text-white flex items-center space-x-1.5">
                  <span>{doctor.name}</span>
                  <ShieldCheck className="w-3.5 h-3.5 text-teal-400" />
                </h2>
                <p className="text-[11px] text-teal-300 font-medium">{doctor.qualification}</p>
                <div className="flex items-center space-x-2 text-[10px] text-slate-400 font-mono mt-0.5">
                  <span>Reg #{doctor.registrationNumber}</span>
                  <span>&bull;</span>
                  <span>Fee: ₹{doctor.consultationFee}</span>
                </div>
              </div>
            </div>

            <div className="text-right">
              <span className="text-xs font-bold text-amber-300 flex items-center justify-end space-x-1">
                <Star className="w-3.5 h-3.5 fill-amber-400 text-amber-400" />
                <span>{doctor.rating}</span>
              </span>
              <span className="text-[10px] text-slate-400">({doctor.reviewCount} reviews)</span>
            </div>
          </div>

          {/* Sub Navigation Tabs */}
          <div className="grid grid-cols-4 gap-1 bg-slate-900 p-1 rounded-2xl text-[11px] font-semibold">
            <button
              onClick={() => { setActiveTab('today_queue'); nativeFeedback.tap(); }}
              className={`py-2 rounded-xl transition-all ${
                activeTab === 'today_queue' ? 'bg-teal-600 text-white shadow-xs' : 'text-slate-400 hover:text-white'
              }`}
            >
              Today OPD ({bookings.filter((b) => b.status === 'waiting' || b.status === 'in_progress').length})
            </button>
            <button
              onClick={() => { setActiveTab('slots'); nativeFeedback.tap(); }}
              className={`py-2 rounded-xl transition-all ${
                activeTab === 'slots' ? 'bg-teal-600 text-white shadow-xs' : 'text-slate-400 hover:text-white'
              }`}
            >
              Schedule &amp; Slots ({slots.length})
            </button>
            <button
              onClick={() => { setActiveTab('profile_links'); nativeFeedback.tap(); }}
              className={`py-2 rounded-xl transition-all ${
                activeTab === 'profile_links' ? 'bg-teal-600 text-white shadow-xs' : 'text-slate-400 hover:text-white'
              }`}
            >
              Profile &amp; Links
            </button>
            <button
              onClick={() => { setActiveTab('reviews'); nativeFeedback.tap(); }}
              className={`py-2 rounded-xl transition-all ${
                activeTab === 'reviews' ? 'bg-teal-600 text-white shadow-xs' : 'text-slate-400 hover:text-white'
              }`}
            >
              Reviews &amp; Quota
            </button>
          </div>
        </div>
      )}

      {/* TAB 1: Today OPD Queue */}
      {activeTab === 'today_queue' && (
        <div className="space-y-3">
          <div className="flex items-center justify-between px-1">
            <span className="text-xs font-bold text-slate-200">Today&apos;s Live Patient Queue</span>
            <span className="text-[10px] text-teal-400 font-mono">Real-time Tokens</span>
          </div>

          {bookings.length === 0 ? (
            <div className="bg-slate-950 p-6 rounded-2xl border border-slate-800 text-center text-xs text-slate-400">
              No appointments scheduled for this doctor today.
            </div>
          ) : (
            bookings.map((booking) => (
              <div
                key={booking.id}
                className="bg-slate-950 rounded-2xl border border-slate-800 p-3.5 space-y-2.5 shadow-md"
              >
                <div className="flex items-center justify-between border-b border-slate-800/80 pb-2">
                  <div>
                    <span className="text-[10px] font-mono text-slate-400">TOKEN #{booking.queueToken}</span>
                    <h4 className="text-xs font-extrabold text-teal-300 font-mono">{booking.serialNumber}</h4>
                  </div>
                  <span
                    className={`text-[10px] font-bold px-2 py-0.5 rounded-full border uppercase ${
                      booking.status === 'in_progress'
                        ? 'bg-emerald-950 text-emerald-300 border-emerald-700 animate-pulse'
                        : booking.status === 'waiting'
                        ? 'bg-amber-950 text-amber-300 border-amber-700'
                        : booking.status === 'done'
                        ? 'bg-slate-900 text-slate-300 border-slate-700'
                        : 'bg-rose-950 text-rose-300 border-rose-800'
                    }`}
                  >
                    {booking.status.replace('_', ' ')}
                  </span>
                </div>

                <div className="text-xs text-slate-300 space-y-0.5">
                  <p><strong>Patient:</strong> {booking.patientName} ({booking.patientPhone})</p>
                  <p><strong>Slot:</strong> {booking.slotTime}, {booking.slotDate}</p>
                  {booking.notes && (
                    <p className="text-slate-400 bg-slate-900/60 p-2 rounded-lg text-[11px]">
                      <strong>Note / Reason:</strong> {booking.notes}
                    </p>
                  )}
                </div>

                {/* Queue Transition Controls */}
                <div className="flex items-center space-x-1.5 pt-1">
                  <button
                    onClick={() => handleStatusChange(booking.id, 'in_progress')}
                    className="flex-1 bg-emerald-700 hover:bg-emerald-600 text-white font-bold py-1.5 rounded-xl text-[11px]"
                  >
                    Examine (In-Progress)
                  </button>
                  <button
                    onClick={() => handleStatusChange(booking.id, 'done')}
                    className="flex-1 bg-teal-600 hover:bg-teal-500 text-white font-bold py-1.5 rounded-xl text-[11px]"
                  >
                    Complete (Done)
                  </button>
                  <button
                    onClick={() => handleStatusChange(booking.id, 'no_show')}
                    className="bg-slate-800 hover:bg-slate-700 text-slate-400 hover:text-rose-400 font-semibold px-2.5 py-1.5 rounded-xl text-[11px]"
                  >
                    No Show
                  </button>
                </div>
              </div>
            ))
          )}
        </div>
      )}

      {/* TAB 2: Slot & Schedule Management (Change Scheduling / Cancel with Alternate Date) */}
      {activeTab === 'slots' && (
        <div className="space-y-3">
          {/* Scheduling Actions Header */}
          <div className="bg-slate-950 p-4 rounded-3xl border border-slate-800 space-y-3">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
              <div>
                <span className="text-xs font-bold text-white flex items-center space-x-1.5">
                  <Calendar className="w-4 h-4 text-teal-400" />
                  <span>OPD Chamber Schedule &amp; Slots</span>
                </span>
                <p className="text-[11px] text-slate-400">
                  Manage patient consultation slots, change schedules, or cancel with alternate date options.
                </p>
              </div>

              <div className="flex items-center space-x-2">
                <button
                  onClick={() => { setIsAddSlotOpen(true); nativeFeedback.tap(); }}
                  className="bg-teal-600 hover:bg-teal-500 text-white text-xs font-bold px-3 py-1.5 rounded-xl flex items-center space-x-1 shadow-xs"
                >
                  <Plus className="w-3.5 h-3.5" />
                  <span>Add Slot</span>
                </button>

                <button
                  onClick={() => { setIsBulkCancelModalOpen(true); nativeFeedback.tap(); }}
                  className="bg-rose-950 hover:bg-rose-900 border border-rose-800 text-rose-300 text-xs font-bold px-3 py-1.5 rounded-xl flex items-center space-x-1"
                >
                  <Ban className="w-3.5 h-3.5" />
                  <span>Cancel Day</span>
                </button>
              </div>
            </div>

            {/* Date Filter Bar */}
            <div className="flex items-center space-x-2 pt-1 border-t border-slate-900">
              <span className="text-[11px] text-slate-400 font-semibold">Filter Date:</span>
              <input
                type="date"
                value={selectedScheduleDate}
                onChange={(e) => setSelectedScheduleDate(e.target.value)}
                className="bg-slate-900 border border-slate-700 text-slate-200 text-xs rounded-xl px-2.5 py-1 focus:outline-none"
              />
              <button
                onClick={() => setSelectedScheduleDate('')}
                className="text-[11px] text-teal-400 hover:underline"
              >
                Show All Dates
              </button>
            </div>
          </div>

          {/* Slots Listing */}
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            {filteredSlots.length === 0 ? (
              <div className="col-span-full py-8 text-center bg-slate-950 border border-slate-800 rounded-2xl text-xs text-slate-400">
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
                    className={`bg-slate-950 border rounded-2xl p-3 text-xs space-y-2 transition-all ${
                      isCancelled
                        ? 'border-rose-900/60 bg-rose-950/20'
                        : isRescheduled
                        ? 'border-indigo-900/60 bg-indigo-950/20'
                        : 'border-slate-800'
                    }`}
                  >
                    <div className="flex items-center justify-between">
                      <div>
                        <span className="font-extrabold text-white text-xs">{slot.startTime} - {slot.endTime}</span>
                        <p className="text-[10px] text-slate-400 font-mono">{slot.date}</p>
                      </div>

                      <span
                        className={`text-[9px] font-bold px-2 py-0.5 rounded-full uppercase border ${
                          isOpen
                            ? 'bg-emerald-950 text-emerald-300 border-emerald-800'
                            : isBooked
                            ? 'bg-sky-950 text-sky-300 border-sky-800'
                            : isCancelled
                            ? 'bg-rose-950 text-rose-300 border-rose-800'
                            : 'bg-indigo-950 text-indigo-300 border-indigo-800'
                        }`}
                      >
                        {slot.status}
                      </span>
                    </div>

                    {/* Rescheduled / Cancelled Notes */}
                    {isCancelled && (
                      <div className="bg-rose-950/60 border border-rose-900 p-2 rounded-xl text-[10px] text-rose-200 space-y-0.5">
                        <p><strong>Reason:</strong> {slot.cancellationReason || 'Doctor unavailable'}</p>
                        {slot.alternateDateNote && <p className="text-rose-300 font-bold">{slot.alternateDateNote}</p>}
                      </div>
                    )}

                    {isRescheduled && (
                      <div className="bg-indigo-950/60 border border-indigo-900 p-2 rounded-xl text-[10px] text-indigo-200 space-y-0.5">
                        <p><strong>Rescheduled to:</strong> {slot.rescheduledToDate} ({slot.rescheduledToTime})</p>
                        {slot.cancellationReason && <p><strong>Reason:</strong> {slot.cancellationReason}</p>}
                      </div>
                    )}

                    {/* Slot Actions (Change Schedule / Cancel) */}
                    {!isCancelled && !isRescheduled && (
                      <div className="flex items-center space-x-1.5 pt-1 border-t border-slate-900">
                        <button
                          onClick={() => {
                            setReschedulingSlot(slot);
                            setRescheduleError(null);
                            nativeFeedback.tap();
                          }}
                          className="flex-1 bg-slate-900 hover:bg-slate-800 border border-slate-700 text-teal-300 text-[11px] font-bold py-1 rounded-xl flex items-center justify-center space-x-1 transition-colors"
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
                          className="bg-slate-900 hover:bg-rose-950 border border-slate-700 hover:border-rose-800 text-slate-400 hover:text-rose-300 text-[11px] font-bold px-2.5 py-1 rounded-xl flex items-center space-x-1 transition-colors"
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
        <div className="bg-slate-950 border border-slate-800 rounded-3xl p-5 space-y-4 shadow-xl">
          <div className="flex items-center justify-between border-b border-slate-800 pb-3">
            <div>
              <h3 className="text-sm font-extrabold text-white flex items-center space-x-1.5">
                <Edit3 className="w-4 h-4 text-teal-400" />
                <span>Doctor Profile &amp; Official Sites</span>
              </h3>
              <p className="text-[11px] text-slate-400">
                Update credentials, website, social links (LinkedIn, Twitter/X, Instagram, YouTube, ResearchGate) with live validation.
              </p>
            </div>

            {profileSaveSuccess && (
              <span className="bg-emerald-950 text-emerald-300 border border-emerald-700 text-xs font-bold px-3 py-1 rounded-xl flex items-center space-x-1 animate-pulse">
                <CheckCircle2 className="w-3.5 h-3.5" />
                <span>Profile Saved!</span>
              </span>
            )}
          </div>

          <form onSubmit={handleSaveProfile} className="space-y-4 text-xs">
            {/* Primary Details */}
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-slate-300 font-semibold mb-1">Doctor Name *</label>
                <input
                  type="text"
                  required
                  value={profileForm.name}
                  onChange={(e) => setProfileForm({ ...profileForm, name: e.target.value })}
                  className={`w-full bg-slate-900 border ${profileErrors.name ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                />
                {profileErrors.name && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.name}</p>}
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">Contact Mobile Number *</label>
                <input
                  type="tel"
                  required
                  value={profileForm.contactNumber}
                  onChange={(e) => setProfileForm({ ...profileForm, contactNumber: e.target.value })}
                  placeholder="+91 98450 12345"
                  className={`w-full bg-slate-900 border ${profileErrors.contactNumber ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                />
                {profileErrors.contactNumber && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.contactNumber}</p>}
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">Specialization</label>
                <input
                  type="text"
                  value={profileForm.specialization}
                  onChange={(e) => setProfileForm({ ...profileForm, specialization: e.target.value })}
                  className="w-full bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">Qualifications &amp; Degrees</label>
                <input
                  type="text"
                  value={profileForm.qualification}
                  onChange={(e) => setProfileForm({ ...profileForm, qualification: e.target.value })}
                  className="w-full bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">Experience (Years) *</label>
                <input
                  type="number"
                  min="0"
                  max="60"
                  value={profileForm.experienceYears}
                  onChange={(e) => setProfileForm({ ...profileForm, experienceYears: Number(e.target.value) })}
                  className={`w-full bg-slate-900 border ${profileErrors.experienceYears ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                />
                {profileErrors.experienceYears && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.experienceYears}</p>}
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">Consultation Fee (₹) *</label>
                <input
                  type="number"
                  min="0"
                  value={profileForm.consultationFee}
                  onChange={(e) => setProfileForm({ ...profileForm, consultationFee: Number(e.target.value) })}
                  className={`w-full bg-slate-900 border ${profileErrors.consultationFee ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                />
                {profileErrors.consultationFee && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.consultationFee}</p>}
              </div>
            </div>

            <div>
              <label className="block text-slate-300 font-semibold mb-1">Languages Spoken (comma separated)</label>
              <input
                type="text"
                value={profileForm.languages}
                onChange={(e) => setProfileForm({ ...profileForm, languages: e.target.value })}
                placeholder="English, Hindi, Bengali, Kannada"
                className="w-full bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-300 font-semibold mb-1">Professional Bio</label>
              <textarea
                rows={3}
                value={profileForm.bio}
                onChange={(e) => setProfileForm({ ...profileForm, bio: e.target.value })}
                className="w-full bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
              />
            </div>

            {/* Official Web & Social Profiles Section */}
            <div className="bg-slate-900/60 p-4 rounded-2xl border border-slate-800/80 space-y-3">
              <div className="flex items-center space-x-2 text-teal-400 font-bold">
                <Globe className="w-4 h-4" />
                <span>Doctor&apos;s Official Sites &amp; Social Links</span>
              </div>
              <p className="text-[11px] text-slate-400">
                Patients will see these verified links directly on your doctor profile. Valid URL format (`https://...`) is checked automatically.
              </p>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                    <Globe className="w-3.5 h-3.5 text-teal-400" />
                    <span>Personal / Clinic Website</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.website}
                    onChange={(e) => setProfileForm({ ...profileForm, website: e.target.value })}
                    placeholder="https://drsharma.in"
                    className={`w-full bg-slate-950 border ${profileErrors.website ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                  />
                  {profileErrors.website && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.website}</p>}
                </div>

                <div>
                  <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                    <Linkedin className="w-3.5 h-3.5 text-sky-400" />
                    <span>LinkedIn Profile</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.linkedin}
                    onChange={(e) => setProfileForm({ ...profileForm, linkedin: e.target.value })}
                    placeholder="https://linkedin.com/in/doctor-profile"
                    className={`w-full bg-slate-950 border ${profileErrors.linkedin ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                  />
                  {profileErrors.linkedin && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.linkedin}</p>}
                </div>

                <div>
                  <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                    <Youtube className="w-3.5 h-3.5 text-rose-400" />
                    <span>YouTube Channel / Health Videos</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.youtube}
                    onChange={(e) => setProfileForm({ ...profileForm, youtube: e.target.value })}
                    placeholder="https://youtube.com/@DoctorHealthChannel"
                    className={`w-full bg-slate-950 border ${profileErrors.youtube ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                  />
                  {profileErrors.youtube && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.youtube}</p>}
                </div>

                <div>
                  <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                    <Instagram className="w-3.5 h-3.5 text-pink-400" />
                    <span>Instagram Profile</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.instagram}
                    onChange={(e) => setProfileForm({ ...profileForm, instagram: e.target.value })}
                    placeholder="https://instagram.com/dr.clinic"
                    className={`w-full bg-slate-950 border ${profileErrors.instagram ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                  />
                  {profileErrors.instagram && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.instagram}</p>}
                </div>

                <div>
                  <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                    <Twitter className="w-3.5 h-3.5 text-slate-400" />
                    <span>X / Twitter</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.twitter}
                    onChange={(e) => setProfileForm({ ...profileForm, twitter: e.target.value })}
                    placeholder="https://twitter.com/doctor_handle"
                    className={`w-full bg-slate-950 border ${profileErrors.twitter ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                  />
                  {profileErrors.twitter && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.twitter}</p>}
                </div>

                <div>
                  <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                    <BookOpen className="w-3.5 h-3.5 text-emerald-400" />
                    <span>ResearchGate / Academic Papers</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.researchGate}
                    onChange={(e) => setProfileForm({ ...profileForm, researchGate: e.target.value })}
                    placeholder="https://researchgate.net/profile/..."
                    className={`w-full bg-slate-950 border ${profileErrors.researchGate ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                  />
                  {profileErrors.researchGate && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.researchGate}</p>}
                </div>

                <div className="sm:col-span-2">
                  <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                    <ExternalLink className="w-3.5 h-3.5 text-indigo-400" />
                    <span>Other Portfolio / Medical Society Profile URL</span>
                  </label>
                  <input
                    type="url"
                    value={profileForm.other}
                    onChange={(e) => setProfileForm({ ...profileForm, other: e.target.value })}
                    placeholder="https://scholar.google.com/citations?user=..."
                    className={`w-full bg-slate-950 border ${profileErrors.other ? 'border-rose-500' : 'border-slate-700'} rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none`}
                  />
                  {profileErrors.other && <p className="text-[10px] text-rose-400 mt-1">{profileErrors.other}</p>}
                </div>
              </div>
            </div>

            {/* Education & Awards */}
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                  <GraduationCap className="w-3.5 h-3.5 text-teal-400" />
                  <span>Education &amp; Training (One per line)</span>
                </label>
                <textarea
                  rows={3}
                  value={profileForm.educationText}
                  onChange={(e) => setProfileForm({ ...profileForm, educationText: e.target.value })}
                  placeholder="MBBS - BMCRI&#10;MD Internal Medicine - MMC"
                  className="w-full bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1 flex items-center space-x-1">
                  <Award className="w-3.5 h-3.5 text-amber-400" />
                  <span>Awards &amp; Honors (One per line)</span>
                </label>
                <textarea
                  rows={3}
                  value={profileForm.awardsText}
                  onChange={(e) => setProfileForm({ ...profileForm, awardsText: e.target.value })}
                  placeholder="State Primary Care Award 2023&#10;IMA Fellowship Citation"
                  className="w-full bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                />
              </div>
            </div>

            <div className="pt-2">
              <button
                type="submit"
                disabled={isSavingProfile}
                className="w-full bg-teal-600 hover:bg-teal-500 text-white font-bold py-2.5 rounded-2xl flex items-center justify-center space-x-2 transition-all shadow-md active:scale-98"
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
          <div className="bg-slate-950 border border-slate-800 p-4 rounded-3xl space-y-2">
            <div className="flex items-center justify-between">
              <span className="text-xs font-bold text-slate-200">10-Review Hide Quota</span>
              <span className={`text-xs font-mono font-bold px-2 py-0.5 rounded ${
                hiddenCount >= 10 ? 'bg-rose-950 text-rose-300 border border-rose-800' : 'bg-teal-950 text-teal-300 border border-teal-800'
              }`}>
                {hiddenCount} / 10 Hidden
              </span>
            </div>

            <div className="w-full bg-slate-900 h-2 rounded-full overflow-hidden">
              <div
                className={`h-full transition-all ${hiddenCount >= 10 ? 'bg-rose-500' : 'bg-teal-500'}`}
                style={{ width: `${(hiddenCount / 10) * 100}%` }}
              />
            </div>

            <p className="text-[11px] text-slate-400 leading-relaxed">
              Under platform rules, you may hide up to 10 non-constructive reviews. <strong>Note: Your overall star rating ({doctor?.rating}★) remains computed over ALL reviews</strong> to maintain patient trust.
            </p>

            {hideQuotaError && (
              <div className="bg-rose-950 border border-rose-800 p-2.5 rounded-xl text-xs text-rose-200 flex items-start space-x-2">
                <AlertCircle className="w-4 h-4 text-rose-400 shrink-0 mt-0.5" />
                <span>{hideQuotaError}</span>
              </div>
            )}
          </div>

          {/* All Reviews list with Hide toggle & Reply actions */}
          <div className="space-y-2.5">
            {reviews.map((rev) => (
              <div
                key={rev.id}
                className={`bg-slate-950 rounded-2xl border p-3.5 space-y-2 ${
                  rev.visible ? 'border-slate-800' : 'border-amber-900/60 opacity-80'
                }`}
              >
                <div className="flex items-center justify-between">
                  <div>
                    <span className="text-xs font-bold text-slate-200">{rev.patientName}</span>
                    <div className="flex items-center space-x-0.5 text-amber-400">
                      {[...Array(rev.rating)].map((_, i) => (
                        <Star key={i} className="w-3 h-3 fill-amber-400" />
                      ))}
                    </div>
                  </div>

                  <button
                    onClick={() => handleToggleHideReview(rev.id)}
                    className={`text-xs font-semibold px-2.5 py-1 rounded-lg border flex items-center space-x-1 transition-all ${
                      rev.visible
                        ? 'bg-slate-900 border-slate-700 text-slate-300 hover:text-amber-400'
                        : 'bg-amber-950 text-amber-300 border-amber-800'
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

                <p className="text-xs text-slate-300">{rev.text}</p>

                {rev.clinicComment && (
                  <div className="bg-slate-900 border-l-2 border-teal-500 p-2 rounded-r-lg text-[11px] space-y-0.5">
                    <span className="font-bold text-teal-300">Public Response:</span>
                    <p className="text-slate-300">{rev.clinicComment}</p>
                  </div>
                )}

                {replyingReviewId === rev.id ? (
                  <div className="space-y-1.5 pt-1">
                    <textarea
                      rows={2}
                      value={replyText}
                      onChange={(e) => setReplyText(e.target.value)}
                      placeholder="Write a courteous public reply to the patient..."
                      className="w-full bg-slate-900 border border-slate-700 focus:border-teal-500 rounded-xl p-2 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none"
                    />
                    <div className="flex items-center space-x-1.5">
                      <button
                        onClick={() => handlePostReply(rev.id)}
                        className="bg-teal-600 text-white font-bold text-xs px-3 py-1.5 rounded-lg flex items-center space-x-1"
                      >
                        <Send className="w-3 h-3" />
                        <span>Post Response</span>
                      </button>
                      <button
                        onClick={() => setReplyingReviewId(null)}
                        className="bg-slate-800 text-slate-400 text-xs px-3 py-1.5 rounded-lg"
                      >
                        Cancel
                      </button>
                    </div>
                  </div>
                ) : (
                  !rev.clinicComment && (
                    <button
                      onClick={() => {
                        setReplyingReviewId(rev.id);
                        nativeFeedback.tap();
                      }}
                      className="text-[11px] text-teal-400 font-semibold hover:underline flex items-center space-x-1"
                    >
                      <MessageSquare className="w-3 h-3" />
                      <span>Reply to Patient</span>
                    </button>
                  )
                )}
              </div>
            ))}
          </div>
        </div>
      )}

      {/* --- INLINE RESCHEDULE SLOT PANEL --- */}
      {reschedulingSlot && (
        <div className="bg-slate-900 border border-teal-800/80 rounded-3xl p-5 text-slate-100 shadow-xl space-y-4 animate-in fade-in-50 duration-200">
          <div className="flex items-center justify-between border-b border-slate-800 pb-3">
            <div className="flex items-center space-x-2">
              <div className="w-8 h-8 rounded-xl bg-teal-950 text-teal-300 border border-teal-700 flex items-center justify-center">
                <CalendarClock className="w-4 h-4" />
              </div>
              <div>
                <h3 className="text-sm font-extrabold text-white">Reschedule Consultation Slot</h3>
                <p className="text-[11px] text-teal-400 font-mono">Current: {reschedulingSlot.date} ({reschedulingSlot.startTime})</p>
              </div>
            </div>
            <button
              onClick={() => setReschedulingSlot(null)}
              className="p-1.5 rounded-full text-slate-400 hover:text-white bg-slate-800"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          {rescheduleSuccessMsg ? (
            <div className="bg-emerald-950 border border-emerald-700 p-4 rounded-2xl text-xs text-emerald-200 flex items-center space-x-3">
              <CheckCircle2 className="w-6 h-6 text-emerald-400 shrink-0" />
              <div>
                <p className="font-bold text-emerald-100">Schedule Updated!</p>
                <p className="text-[11px] text-emerald-300/80 mt-0.5">{rescheduleSuccessMsg}</p>
              </div>
            </div>
          ) : (
            <form onSubmit={handleExecuteReschedule} className="space-y-3 text-xs">
              {rescheduleError && (
                <div className="bg-rose-950 border border-rose-800 p-2.5 rounded-xl text-rose-200 flex items-center space-x-2">
                  <AlertCircle className="w-4 h-4 text-rose-400 shrink-0" />
                  <span>{rescheduleError}</span>
                </div>
              )}

              <div>
                <label className="block text-slate-300 font-semibold mb-1">New / Alternate Date *</label>
                <input
                  type="date"
                  required
                  min={todayStr}
                  value={alternateDate}
                  onChange={(e) => setAlternateDate(e.target.value)}
                  className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                />
                <p className="text-[10px] text-slate-400 mt-1">Select the alternate date for affected patients.</p>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                <div>
                  <label className="block text-slate-300 font-semibold mb-1">Start Time *</label>
                  <input
                    type="text"
                    required
                    value={alternateStartTime}
                    onChange={(e) => setAlternateStartTime(e.target.value)}
                    placeholder="e.g. 10:00 AM"
                    className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                  />
                </div>
                <div>
                  <label className="block text-slate-300 font-semibold mb-1">End Time *</label>
                  <input
                    type="text"
                    required
                    value={alternateEndTime}
                    onChange={(e) => setAlternateEndTime(e.target.value)}
                    placeholder="e.g. 10:30 AM"
                    className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                  />
                </div>
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">Reason for Rescheduling *</label>
                <input
                  type="text"
                  required
                  value={rescheduleReason}
                  onChange={(e) => setRescheduleReason(e.target.value)}
                  placeholder="e.g. Emergency ward round / Medical conference"
                  className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                />
                <p className="text-[10px] text-slate-400 mt-1">This explanation will be shared with the patient.</p>
              </div>

              <div className="flex items-center space-x-2 pt-2">
                <button
                  type="submit"
                  disabled={isRescheduling}
                  className="flex-1 bg-teal-600 hover:bg-teal-500 text-white font-bold py-2.5 rounded-2xl flex items-center justify-center space-x-1.5 transition-colors shadow-md cursor-pointer"
                >
                  {isRescheduling ? <RotateCw className="w-4 h-4 animate-spin" /> : <CalendarClock className="w-4 h-4" />}
                  <span>{isRescheduling ? 'Rescheduling...' : 'Confirm Reschedule'}</span>
                </button>
                <button
                  type="button"
                  onClick={() => setReschedulingSlot(null)}
                  className="bg-slate-800 hover:bg-slate-700 text-slate-300 font-semibold px-4 py-2.5 rounded-2xl cursor-pointer"
                >
                  Cancel
                </button>
              </div>
            </form>
          )}
        </div>
      )}

      {/* --- INLINE CANCEL SLOT PANEL --- */}
      {cancellingSlot && (
        <div className="bg-slate-900 border border-rose-800/80 rounded-3xl p-5 text-slate-100 shadow-xl space-y-4 animate-in fade-in-50 duration-200">
          <div className="flex items-center justify-between border-b border-slate-800 pb-3">
            <div className="flex items-center space-x-2">
              <div className="w-8 h-8 rounded-xl bg-rose-950 text-rose-300 border border-rose-700 flex items-center justify-center">
                <Ban className="w-4 h-4" />
              </div>
              <div>
                <h3 className="text-sm font-extrabold text-white">Cancel Consultation Slot</h3>
                <p className="text-[11px] text-rose-400 font-mono">{cancellingSlot.date} ({cancellingSlot.startTime})</p>
              </div>
            </div>
            <button
              onClick={() => setCancellingSlot(null)}
              className="p-1.5 rounded-full text-slate-400 hover:text-white bg-slate-800"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          <form onSubmit={handleExecuteCancel} className="space-y-3 text-xs">
            {cancelError && (
              <div className="bg-rose-950 border border-rose-800 p-2.5 rounded-xl text-rose-200 flex items-center space-x-2">
                <AlertCircle className="w-4 h-4 text-rose-400 shrink-0" />
                <span>{cancelError}</span>
              </div>
            )}

            <div>
              <label className="block text-slate-300 font-semibold mb-1">Reason for Cancellation *</label>
              <input
                type="text"
                required
                value={cancelReason}
                onChange={(e) => setCancelReason(e.target.value)}
                placeholder="e.g. Doctor on emergency surgical duty"
                className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-rose-500 focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-300 font-semibold mb-1">Suggest Alternate Available Date (Optional)</label>
              <input
                type="date"
                min={todayStr}
                value={cancelAlternateDate}
                onChange={(e) => setCancelAlternateDate(e.target.value)}
                className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
              />
              <p className="text-[10px] text-slate-400 mt-1">Patients will receive this alternate date recommendation.</p>
            </div>

            <div className="flex items-center space-x-2 pt-2">
              <button
                type="submit"
                disabled={isCancelling}
                className="flex-1 bg-rose-600 hover:bg-rose-500 text-white font-bold py-2.5 rounded-2xl flex items-center justify-center space-x-1.5 transition-colors shadow-md cursor-pointer"
              >
                {isCancelling ? <RotateCw className="w-4 h-4 animate-spin" /> : <Ban className="w-4 h-4" />}
                <span>{isCancelling ? 'Cancelling...' : 'Confirm Cancel'}</span>
              </button>
              <button
                type="button"
                onClick={() => setCancellingSlot(null)}
                className="bg-slate-800 hover:bg-slate-700 text-slate-300 font-semibold px-4 py-2.5 rounded-2xl cursor-pointer"
              >
                Close
              </button>
            </div>
          </form>
        </div>
      )}

      {/* --- INLINE BULK CANCEL DAY PANEL --- */}
      {isBulkCancelModalOpen && (
        <div className="bg-slate-900 border border-rose-800/80 rounded-3xl p-5 text-slate-100 shadow-xl space-y-4 animate-in fade-in-50 duration-200">
          <div className="flex items-center justify-between border-b border-slate-800 pb-3">
            <div className="flex items-center space-x-2">
              <div className="w-8 h-8 rounded-xl bg-rose-950 text-rose-300 border border-rose-700 flex items-center justify-center">
                <Ban className="w-4 h-4" />
              </div>
              <div>
                <h3 className="text-sm font-extrabold text-white">Cancel Entire Day Schedule</h3>
                <p className="text-[11px] text-rose-400">Bulk cancel all appointments with alternate date notification</p>
              </div>
            </div>
            <button
              onClick={() => setIsBulkCancelModalOpen(false)}
              className="p-1.5 rounded-full text-slate-400 hover:text-white bg-slate-800"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          <form onSubmit={handleExecuteBulkCancelDay} className="space-y-3 text-xs">
            <div>
              <label className="block text-slate-300 font-semibold mb-1">Target Date to Cancel *</label>
              <input
                type="date"
                required
                value={bulkCancelDate}
                onChange={(e) => setBulkCancelDate(e.target.value)}
                className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-rose-500 focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-300 font-semibold mb-1">Reason for Cancellation *</label>
              <input
                type="text"
                required
                value={bulkCancelReason}
                onChange={(e) => setBulkCancelReason(e.target.value)}
                placeholder="e.g. Doctor attending medical conference"
                className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-rose-500 focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-300 font-semibold mb-1">Suggest Alternate Available Date *</label>
              <input
                type="date"
                required
                min={todayStr}
                value={bulkCancelAlternateDate}
                onChange={(e) => setBulkCancelAlternateDate(e.target.value)}
                className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
              />
            </div>

            <div className="flex items-center space-x-2 pt-2">
              <button
                type="submit"
                className="flex-1 bg-rose-600 hover:bg-rose-500 text-white font-bold py-2.5 rounded-2xl flex items-center justify-center space-x-1.5 transition-colors shadow-md cursor-pointer"
              >
                <Ban className="w-4 h-4" />
                <span>Cancel Day &amp; Notify Patients</span>
              </button>
              <button
                type="button"
                onClick={() => setIsBulkCancelModalOpen(false)}
                className="bg-slate-800 hover:bg-slate-700 text-slate-300 font-semibold px-4 py-2.5 rounded-2xl cursor-pointer"
              >
                Close
              </button>
            </div>
          </form>
        </div>
      )}

      {/* --- INLINE ADD CUSTOM SLOT PANEL --- */}
      {isAddSlotOpen && (
        <div className="bg-slate-900 border border-teal-800/80 rounded-3xl p-5 text-slate-100 shadow-xl space-y-4 animate-in fade-in-50 duration-200">
          <div className="flex items-center justify-between border-b border-slate-800 pb-3">
            <div className="flex items-center space-x-2">
              <div className="w-8 h-8 rounded-xl bg-teal-950 text-teal-300 border border-teal-700 flex items-center justify-center">
                <Plus className="w-4 h-4" />
              </div>
              <div>
                <h3 className="text-sm font-extrabold text-white">Add Consultation Slot</h3>
                <p className="text-[11px] text-teal-400">Publish open appointment hour for chamber</p>
              </div>
            </div>
            <button
              onClick={() => setIsAddSlotOpen(false)}
              className="p-1.5 rounded-full text-slate-400 hover:text-white bg-slate-800"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          <form onSubmit={handleAddSlot} className="space-y-3 text-xs">
            {slotFormError && (
              <div className="bg-rose-950 border border-rose-800 p-2.5 rounded-xl text-rose-200 flex items-center space-x-2">
                <AlertCircle className="w-4 h-4 text-rose-400 shrink-0" />
                <span>{slotFormError}</span>
              </div>
            )}

            <div>
              <label className="block text-slate-300 font-semibold mb-1">Date *</label>
              <input
                type="date"
                required
                min={todayStr}
                value={newSlotDate}
                onChange={(e) => setNewSlotDate(e.target.value)}
                className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
              />
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
              <div>
                <label className="block text-slate-300 font-semibold mb-1">Start Time *</label>
                <input
                  type="text"
                  required
                  value={newSlotStartTime}
                  onChange={(e) => setNewSlotStartTime(e.target.value)}
                  placeholder="04:00 PM"
                  className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">End Time *</label>
                <input
                  type="text"
                  required
                  value={newSlotEndTime}
                  onChange={(e) => setNewSlotEndTime(e.target.value)}
                  placeholder="04:30 PM"
                  className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                />
              </div>
            </div>

            <div>
              <label className="block text-slate-300 font-semibold mb-1">OPD Consultation Fee (₹)</label>
              <input
                type="number"
                min="0"
                value={newSlotPrice}
                onChange={(e) => setNewSlotPrice(Number(e.target.value))}
                className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
              />
            </div>

            <div className="flex items-center space-x-2 pt-2">
              <button
                type="submit"
                className="flex-1 bg-teal-600 hover:bg-teal-500 text-white font-bold py-2.5 rounded-2xl flex items-center justify-center space-x-1.5 transition-colors shadow-md cursor-pointer"
              >
                <Plus className="w-4 h-4" />
                <span>Publish Slot</span>
              </button>
              <button
                type="button"
                onClick={() => setIsAddSlotOpen(false)}
                className="bg-slate-800 hover:bg-slate-700 text-slate-300 font-semibold px-4 py-2.5 rounded-2xl cursor-pointer"
              >
                Cancel
              </button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
};
