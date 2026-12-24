import React, { useCallback, useState, useEffect } from 'react';
import { 
  ArrowLeft, 
  Ticket, 
  Clock, 
  Calendar, 
  Building2, 
  User, 
  CheckCircle2, 
  XCircle, 
  Star, 
  MessageSquare, 
  RotateCw, 
  AlertCircle,
  Activity,
  Share2
} from 'lucide-react';
import { Booking, LanguageCode, Slot } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import type { UserProfile } from '../../services/authService';

interface MyBookingsViewProps {
  user: UserProfile | null;
  onSignIn: () => void;
  currentLanguage: LanguageCode;
  onBack: () => void;
}

export const MyBookingsView: React.FC<MyBookingsViewProps> = ({
  user,
  onSignIn,
  currentLanguage,
  onBack,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [bookings, setBookings] = useState<Booking[]>([]);
  const [slots, setSlots] = useState<Record<string, Slot | null>>({});
  const [selectedBookingForReview, setSelectedBookingForReview] = useState<Booking | null>(null);

  // Review form state
  const [rating, setRating] = useState<number>(5);
  const [reviewText, setReviewText] = useState<string>('');
  const [isSubmittingReview, setIsSubmittingReview] = useState<boolean>(false);
  const [reviewSuccessMsg, setReviewSuccessMsg] = useState<string | null>(null);

  const loadBookings = useCallback(async () => {
    if (!user) return;
    const list = await dbService.getBookingsByPatient(user.phone);
    // The doctor's reason for a change is kept on the slot, not on the patient's booking.
    const found = await Promise.all(list.map(async (b) => [b.slotId, await dbService.getSlotById(b.slotId)] as const));
    setSlots(Object.fromEntries(found));
    setBookings(list.sort((a, b) => b.createdAt - a.createdAt));
  }, [user]);

  useEffect(() => {
    loadBookings();
  }, [loadBookings]);

  const handleCancelBooking = async (booking: Booking) => {
    if (!confirm(`Cancel appointment ${booking.serialNumber}? Your slot will be released.`)) return;

    nativeFeedback.tap();
    await dbService.updateBookingStatus(booking.id, 'cancelled', booking.patientId);
    nativeFeedback.warning();
    loadBookings();
  };

  const handleSubmitReview = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedBookingForReview || !reviewText.trim()) return;

    setIsSubmittingReview(true);
    nativeFeedback.tap();

    await dbService.submitReview({
      bookingId: selectedBookingForReview.id,
      doctorId: selectedBookingForReview.doctorId,
      clinicId: selectedBookingForReview.clinicId,
      patientName: selectedBookingForReview.patientName,
      rating,
      text: reviewText.trim(),
    });

    setIsSubmittingReview(false);
    nativeFeedback.success();
    setReviewSuccessMsg('Review submitted successfully! Your rating has been updated.');
    setTimeout(() => {
      setSelectedBookingForReview(null);
      setReviewSuccessMsg(null);
      setReviewText('');
    }, 2000);
  };

  if (!user) {
    return (
      <div className="space-y-4 rounded-3xl border border-slate-200 bg-white p-6 text-center">
        <Ticket className="mx-auto h-12 w-12 text-slate-400" aria-hidden="true" />
        <h2 className="text-lg font-bold">{t.myBookings}</h2>
        <p>{t.signInForBookings}</p>
        <button
          type="button"
          onClick={onSignIn}
          className="min-h-12 w-full rounded-2xl bg-teal-700 px-4 font-bold text-white hover:bg-teal-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-teal-700"
        >
          {t.signIn}
        </button>
      </div>
    );
  }

  return (
    <div className="space-y-4">
      {/* Top Header */}
      <div className="flex items-center justify-between">
        <button
          onClick={() => { onBack(); nativeFeedback.tap(); }}
          className="bg-white hover:bg-slate-50 border border-slate-200 text-slate-700 px-3 py-2 rounded-2xl text-xs font-bold flex items-center space-x-1.5 transition-all shadow-xs"
        >
          <ArrowLeft className="w-4 h-4 text-teal-600" />
          <span>Back to Search</span>
        </button>

        <span className="text-xs font-extrabold text-teal-800 bg-teal-50 px-3 py-1.5 rounded-full border border-teal-200">
          My OPD Passes ({bookings.length})
        </span>
      </div>

      {/* Bookings List */}
      <div className="space-y-3.5">
        {bookings.length === 0 ? (
          <div className="bg-white p-8 rounded-3xl border border-slate-200 text-center space-y-3 shadow-xs">
            <Ticket className="w-12 h-12 text-slate-300 mx-auto" />
            <h4 className="text-sm font-bold text-slate-800">No Appointments Booked Yet</h4>
            <p className="text-xs text-slate-500 max-w-xs mx-auto font-medium">
              Select a doctor and book an instant OPD token with zero advance waiting fees.
            </p>
            <button
              onClick={onBack}
              className="bg-teal-600 hover:bg-teal-700 text-white text-xs font-bold px-4 py-2 rounded-2xl shadow-xs active:scale-95 transition-all"
            >
              Find Doctors
            </button>
          </div>
        ) : (
          bookings.map((booking) => {
            const isWaiting = booking.status === 'waiting';
            const isInProgress = booking.status === 'in_progress';
            const isDone = booking.status === 'done';
            const isCancelled = booking.status === 'cancelled';

            // Calculate active queue simulation
            const currentServingToken = isWaiting ? Math.max(1, booking.queueToken - 2) : booking.queueToken;
            const patientsAhead = isWaiting ? Math.max(0, booking.queueToken - currentServingToken) : 0;

            return (
              <div
                key={booking.id}
                className="bg-white rounded-3xl border border-slate-200/90 p-5 space-y-3.5 shadow-xs relative overflow-hidden"
              >
                {/* Header with Serial and Status */}
                <div className="flex items-start justify-between border-b border-slate-100 pb-3">
                  <div>
                    <span className="text-[10px] font-mono font-bold text-slate-400 uppercase tracking-wider">SERIAL NUMBER</span>
                    <h3 className="text-base font-extrabold text-teal-800 font-mono">{booking.serialNumber}</h3>
                  </div>

                  <div className="text-right">
                    <span
                      className={`text-[10px] font-extrabold px-2.5 py-0.5 rounded-full border uppercase tracking-wider ${
                        isWaiting
                          ? 'bg-amber-50 text-amber-800 border-amber-200'
                          : isInProgress
                          ? 'bg-emerald-50 text-emerald-800 border-emerald-300 animate-pulse'
                          : isDone
                          ? 'bg-slate-100 text-slate-700 border-slate-200'
                          : 'bg-rose-50 text-rose-800 border-rose-200'
                      }`}
                    >
                      {booking.status.replace('_', ' ')}
                    </span>
                    <p className="text-xs font-mono font-extrabold text-slate-700 mt-1">
                      Token #{booking.queueToken}
                    </p>
                  </div>
                </div>

                {/* Live OPD Queue Position Tracker (If waiting) */}
                {isWaiting && (
                  <div className="bg-gradient-to-r from-amber-50 to-orange-50 border border-amber-200 p-3.5 rounded-2xl space-y-1.5 shadow-xs">
                    <div className="flex items-center justify-between text-xs text-amber-900">
                      <span className="font-extrabold flex items-center space-x-1.5">
                        <Activity className="w-4 h-4 text-amber-600 animate-spin" />
                        <span>Live OPD Queue Status</span>
                      </span>
                      <span className="font-mono text-slate-600 text-[11px] font-bold">Doctor seeing Token #{currentServingToken}</span>
                    </div>

                    <div className="flex items-center justify-between text-xs pt-1.5 border-t border-amber-200/60">
                      <span className="text-slate-600 font-semibold">Patients ahead of you:</span>
                      <span className="font-extrabold text-amber-700 text-sm bg-white px-2 py-0.5 rounded-xl border border-amber-200 shadow-xs">
                        {patientsAhead} Patient{patientsAhead === 1 ? '' : 's'}
                      </span>
                    </div>
                  </div>
                )}

                {/* Appointment details */}
                <div className="grid grid-cols-2 gap-2.5 text-xs text-slate-700 bg-slate-50 p-3.5 rounded-2xl border border-slate-200/80">
                  <div>
                    <span className="text-[10px] text-slate-400 font-bold uppercase tracking-wider">Doctor</span>
                    <p className="font-extrabold text-slate-900 truncate">{booking.doctorName}</p>
                    <p className="text-[11px] text-slate-500 truncate mt-0.5">{booking.doctorSpecialization}</p>
                  </div>
                  <div>
                    <span className="text-[10px] text-slate-400 font-bold uppercase tracking-wider">Clinic</span>
                    <p className="font-extrabold text-slate-900 truncate">{booking.clinicName}</p>
                    <p className="text-[11px] text-slate-500 truncate mt-0.5">{booking.slotTime}, {booking.slotDate}</p>
                  </div>
                </div>

                {isCancelled && slots[booking.slotId]?.cancellationReason && (
                  <p className="rounded-2xl border border-rose-200 bg-rose-50 p-3 text-sm text-rose-900">
                    <strong>{t.doctorReason}</strong> {slots[booking.slotId]?.cancellationReason}
                  </p>
                )}
                {slots[booking.slotId]?.movedFrom && (
                  <p className="rounded-2xl border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900">
                    <strong>{t.sessionMoved}</strong> {slots[booking.slotId]?.movedFrom?.date}, {slots[booking.slotId]?.movedFrom?.time}.{' '}
                    {slots[booking.slotId]?.movedFrom?.reason}
                  </p>
                )}

                {/* Actions (Cancel or Review) */}
                <div className="flex items-center justify-between pt-1 border-t border-slate-100 text-xs">
                  {booking.isOfflineCreated && (
                    <span className="text-[10px] text-amber-700 font-mono font-bold bg-amber-50 px-2 py-0.5 rounded-full border border-amber-200">
                      Offline Token (Synced)
                    </span>
                  )}

                  <div className="flex items-center space-x-2 ml-auto">
                    {/* If done, allow posting verified review */}
                    {isDone && (
                      <button
                        onClick={() => {
                          setSelectedBookingForReview(booking);
                          nativeFeedback.tap();
                        }}
                        className="bg-teal-50 hover:bg-teal-100 border border-teal-200 text-teal-800 px-3.5 py-1.5 rounded-xl text-xs font-extrabold flex items-center space-x-1.5 transition-all shadow-xs"
                      >
                        <Star className="w-3.5 h-3.5 text-amber-500 fill-amber-400" />
                        <span>Leave Review</span>
                      </button>
                    )}

                    {/* If waiting or booked, allow cancel */}
                    {(isWaiting || booking.status === 'booked') && (
                      <button
                        onClick={() => handleCancelBooking(booking)}
                        className="text-rose-600 hover:text-rose-700 font-bold px-2 py-1 text-xs"
                      >
                        Cancel Token
                      </button>
                    )}
                  </div>
                </div>
              </div>
            );
          })
        )}
      </div>

      {/* Verified Review Modal */}
      {selectedBookingForReview && (
        <div className="fixed inset-0 bg-slate-900/60 backdrop-blur-xs z-50 flex items-center justify-center p-4">
          <div className="bg-white border border-slate-200 rounded-3xl w-full max-w-md p-6 text-slate-800 shadow-2xl relative">
            <h3 className="text-base font-extrabold text-slate-900 mb-0.5">Post Verified Review</h3>
            <p className="text-xs text-slate-500 mb-4 font-medium">
              Review for {selectedBookingForReview.doctorName} at {selectedBookingForReview.clinicName}
            </p>

            {reviewSuccessMsg ? (
              <div className="bg-emerald-50 border border-emerald-200 p-3.5 rounded-2xl text-xs text-emerald-800 flex items-center space-x-2 font-bold">
                <CheckCircle2 className="w-4 h-4 text-emerald-600 shrink-0" />
                <span>{reviewSuccessMsg}</span>
              </div>
            ) : (
              <form onSubmit={handleSubmitReview} className="space-y-3.5 text-xs">
                <div>
                  <label className="block text-slate-700 font-bold mb-1.5">Star Rating</label>
                  <div className="flex items-center space-x-2">
                    {[1, 2, 3, 4, 5].map((star) => (
                      <button
                        type="button"
                        key={star}
                        onClick={() => { setRating(star); nativeFeedback.tap(); }}
                        className="p-1"
                      >
                        <Star
                          className={`w-7 h-7 transition-transform hover:scale-110 ${
                            star <= rating
                              ? 'text-amber-400 fill-amber-400'
                              : 'text-slate-300'
                          }`}
                        />
                      </button>
                    ))}
                    <span className="text-amber-700 font-extrabold ml-2">{rating} / 5 Stars</span>
                  </div>
                </div>

                <div>
                  <label className="block text-slate-700 font-bold mb-1.5">
                    Your Experience &amp; Feedback
                  </label>
                  <textarea
                    rows={3}
                    required
                    value={reviewText}
                    onChange={(e) => setReviewText(e.target.value)}
                    placeholder="Waiting time, cleanliness, how you were treated. Do not write about your health."
                    className="w-full bg-slate-50 border border-slate-200 focus:border-teal-500 focus:bg-white rounded-2xl p-3 text-slate-800 placeholder:text-slate-400 focus:outline-none transition-all shadow-xs"
                  />
                </div>

                <div className="flex items-center space-x-2.5 pt-2">
                  <button
                    type="button"
                    onClick={() => setSelectedBookingForReview(null)}
                    className="flex-1 bg-slate-100 hover:bg-slate-200 text-slate-700 font-bold py-2.5 rounded-2xl transition-all"
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    disabled={isSubmittingReview}
                    className="flex-1 bg-teal-600 hover:bg-teal-700 text-white font-bold py-2.5 rounded-2xl flex items-center justify-center space-x-1.5 shadow-sm shadow-teal-600/20 active:scale-95 transition-all"
                  >
                    {isSubmittingReview && <RotateCw className="w-3.5 h-3.5 animate-spin" />}
                    <span>Submit Review</span>
                  </button>
                </div>
              </form>
            )}
          </div>
        </div>
      )}
    </div>
  );
};
