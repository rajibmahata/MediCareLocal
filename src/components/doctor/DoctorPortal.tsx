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
  Bell
} from 'lucide-react';
import { Doctor, Booking, Review, Slot, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

interface DoctorPortalProps {
  currentLanguage: LanguageCode;
}

export const DoctorPortal: React.FC<DoctorPortalProps> = ({ currentLanguage }) => {
  const t = TRANSLATIONS[currentLanguage];
  const [doctors, setDoctors] = useState<Doctor[]>([]);
  const [selectedDoctorId, setSelectedDoctorId] = useState<string>('doc-001');
  const [activeTab, setActiveTab] = useState<'today_queue' | 'slots' | 'reviews'>('today_queue');

  const [doctor, setDoctor] = useState<Doctor | null>(null);
  const [bookings, setBookings] = useState<Booking[]>([]);
  const [reviews, setReviews] = useState<Review[]>([]);
  const [slots, setSlots] = useState<Slot[]>([]);

  // Reply on review state
  const [replyingReviewId, setReplyingReviewId] = useState<string | null>(null);
  const [replyText, setReplyText] = useState<string>('');
  const [hideQuotaError, setHideQuotaError] = useState<string | null>(null);

  // New slot creation state
  const [newSlotTime, setNewSlotTime] = useState<string>('04:00 PM');
  const [newSlotDate, setNewSlotDate] = useState<string>(new Date().toISOString().split('T')[0]);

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

  const hiddenCount = reviews.filter((r) => !r.visible).length;

  return (
    <div className="space-y-4">
      {/* Doctor Selector Dropdown (Simulating Doctor Chamber Login) */}
      <div className="bg-slate-950 p-3 rounded-2xl border border-slate-800 flex items-center justify-between">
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
        <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 shadow-xl space-y-3">
          <div className="flex items-center justify-between">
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
                <p className="text-[11px] text-teal-300">{doctor.qualification}</p>
                <p className="text-[10px] text-slate-400 font-mono">Reg #{doctor.registrationNumber}</p>
              </div>
            </div>

            <div className="text-right">
              <span className="text-xs font-bold text-amber-300 flex items-center justify-end space-x-1">
                <Star className="w-3.5 h-3.5 fill-amber-400 text-amber-400" />
                <span>{doctor.rating}</span>
              </span>
              <span className="text-[10px] text-slate-400">({doctor.reviewCount} total reviews)</span>
            </div>
          </div>

          {/* Sub Navigation Tabs */}
          <div className="grid grid-cols-3 gap-1 bg-slate-900 p-1 rounded-xl text-xs font-semibold">
            <button
              onClick={() => { setActiveTab('today_queue'); nativeFeedback.tap(); }}
              className={`py-1.5 rounded-lg transition-all ${
                activeTab === 'today_queue' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
              }`}
            >
              Today OPD ({bookings.filter((b) => b.status === 'waiting' || b.status === 'in_progress').length})
            </button>
            <button
              onClick={() => { setActiveTab('slots'); nativeFeedback.tap(); }}
              className={`py-1.5 rounded-lg transition-all ${
                activeTab === 'slots' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
              }`}
            >
              Slots ({slots.length})
            </button>
            <button
              onClick={() => { setActiveTab('reviews'); nativeFeedback.tap(); }}
              className={`py-1.5 rounded-lg transition-all ${
                activeTab === 'reviews' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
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
            <span className="text-xs font-bold text-slate-200">Today&apos;s Patient Roster</span>
            <span className="text-[10px] text-teal-400 font-mono">Live Serial Tokens</span>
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
                  {booking.notes && <p className="text-slate-400"><strong>Note:</strong> {booking.notes}</p>}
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

      {/* TAB 2: Slot Management */}
      {activeTab === 'slots' && (
        <div className="space-y-3">
          <div className="bg-slate-950 p-3.5 rounded-2xl border border-slate-800 space-y-2">
            <span className="text-xs font-bold text-slate-200">Doctor Availability Slots</span>
            <p className="text-[11px] text-slate-400">
              Slots are generated automatically for your associated clinics. Booked slots cannot be deleted.
            </p>
          </div>

          <div className="grid grid-cols-2 gap-2">
            {slots.map((s) => (
              <div
                key={s.id}
                className="bg-slate-950 border border-slate-800 rounded-xl p-2.5 text-xs flex items-center justify-between"
              >
                <div>
                  <span className="font-bold text-white">{s.startTime}</span>
                  <p className="text-[10px] text-slate-400">{s.date}</p>
                </div>
                <span
                  className={`text-[9px] font-bold px-1.5 py-0.5 rounded ${
                    s.status === 'open'
                      ? 'bg-emerald-950 text-emerald-300 border border-emerald-800'
                      : 'bg-slate-800 text-slate-400'
                  }`}
                >
                  {s.status.toUpperCase()}
                </span>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* TAB 3: Reviews & 10-Hide Transparency Quota */}
      {activeTab === 'reviews' && (
        <div className="space-y-3">
          {/* Quota Tracker Banner */}
          <div className="bg-slate-950 border border-slate-800 p-3.5 rounded-2xl space-y-2">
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
    </div>
  );
};
