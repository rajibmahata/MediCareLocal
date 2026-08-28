import React, { useState, useEffect } from 'react';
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
import { Booking, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

interface MyBookingsViewProps {
  currentLanguage: LanguageCode;
  onBack: () => void;
}

export const MyBookingsView: React.FC<MyBookingsViewProps> = ({
  currentLanguage,
  onBack,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [bookings, setBookings] = useState<Booking[]>([]);
  const [selectedBookingForReview, setSelectedBookingForReview] = useState<Booking | null>(null);

  // Review form state
  const [rating, setRating] = useState<number>(5);
  const [reviewText, setReviewText] = useState<string>('');
  const [isSubmittingReview, setIsSubmittingReview] = useState<boolean>(false);
  const [reviewSuccessMsg, setReviewSuccessMsg] = useState<string | null>(null);

  useEffect(() => {
    loadBookings();
  }, []);

  const loadBookings = async () => {
    const list = await dbService.getBookings();
    setBookings(list.sort((a, b) => b.createdAt - a.createdAt));
  };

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

  return (
    <div className="space-y-4">
      {/* Top Header */}
      <div className="flex items-center justify-between">
        <button
          onClick={() => { onBack(); nativeFeedback.tap(); }}
          className="bg-slate-800 hover:bg-slate-700 text-slate-200 p-2 rounded-xl text-xs flex items-center space-x-1 transition-colors"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back to Search</span>
        </button>

        <span className="text-xs font-bold text-teal-300">
          My OPD Passes ({bookings.length})
        </span>
      </div>

      {/* Bookings List */}
      <div className="space-y-3">
        {bookings.length === 0 ? (
          <div className="bg-slate-950 p-8 rounded-2xl border border-slate-800 text-center space-y-2">
            <Ticket className="w-10 h-10 text-slate-600 mx-auto" />
            <h4 className="text-sm font-bold text-slate-300">No Appointments Booked Yet</h4>
            <p className="text-xs text-slate-500">
              Select a doctor and book an instant OPD token with zero waiting fees.
            </p>
            <button
              onClick={onBack}
              className="bg-teal-600 text-white text-xs font-bold px-4 py-2 rounded-xl mt-2 shadow-lg shadow-teal-950"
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
                className="bg-slate-950 rounded-2xl border border-slate-800 p-4 space-y-3 shadow-xl relative overflow-hidden"
              >
                {/* Header with Serial and Status */}
                <div className="flex items-start justify-between border-b border-slate-800/80 pb-2.5">
                  <div>
                    <span className="text-[10px] font-mono text-slate-400">SERIAL NUMBER</span>
                    <h3 className="text-base font-extrabold text-teal-300 font-mono">{booking.serialNumber}</h3>
                  </div>

                  <div className="text-right">
                    <span
                      className={`text-[10px] font-bold px-2 py-0.5 rounded-full border uppercase ${
                        isWaiting
                          ? 'bg-amber-950/90 text-amber-300 border-amber-700'
                          : isInProgress
                          ? 'bg-emerald-950/90 text-emerald-300 border-emerald-700 animate-pulse'
                          : isDone
                          ? 'bg-slate-900 text-slate-300 border-slate-700'
                          : 'bg-rose-950/80 text-rose-300 border-rose-800'
                      }`}
                    >
                      {booking.status.replace('_', ' ')}
                    </span>
                    <p className="text-xs font-mono font-bold text-slate-300 mt-1">
                      Token #{booking.queueToken}
                    </p>
                  </div>
                </div>

                {/* Live OPD Queue Position Tracker (If waiting) */}
                {isWaiting && (
                  <div className="bg-gradient-to-r from-amber-950/70 to-slate-900 border border-amber-700/60 p-3 rounded-xl space-y-1.5 shadow-inner">
                    <div className="flex items-center justify-between text-xs text-amber-200">
                      <span className="font-bold flex items-center space-x-1">
                        <Activity className="w-3.5 h-3.5 text-amber-400 animate-spin" />
                        <span>Live OPD Queue Status</span>
                      </span>
                      <span className="font-mono text-slate-300 text-[11px]">Doctor seeing Token #{currentServingToken}</span>
                    </div>

                    <div className="flex items-center justify-between text-xs pt-1 border-t border-amber-900/60">
                      <span className="text-slate-300 font-medium">Patients ahead of you:</span>
                      <span className="font-bold text-amber-300 text-sm">{patientsAhead} Patient{patientsAhead === 1 ? '' : 's'}</span>
                    </div>
                  </div>
                )}

                {/* Appointment details */}
                <div className="grid grid-cols-2 gap-2 text-xs text-slate-300 bg-slate-900/60 p-2.5 rounded-xl">
                  <div>
                    <span className="text-[10px] text-slate-400">Doctor</span>
                    <p className="font-bold text-slate-100 truncate">{booking.doctorName}</p>
                    <p className="text-[10px] text-slate-400 truncate">{booking.doctorSpecialization}</p>
                  </div>
                  <div>
                    <span className="text-[10px] text-slate-400">Clinic</span>
                    <p className="font-bold text-slate-100 truncate">{booking.clinicName}</p>
                    <p className="text-[10px] text-slate-400 truncate">{booking.slotTime}, {booking.slotDate}</p>
                  </div>
                </div>

                {/* Actions (Cancel or Review) */}
                <div className="flex items-center justify-between pt-1 border-t border-slate-900 text-xs">
                  {booking.isOfflineCreated && (
                    <span className="text-[10px] text-amber-400 font-mono">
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
                        className="bg-teal-600/20 hover:bg-teal-600/30 border border-teal-500/40 text-teal-300 px-3 py-1.5 rounded-lg text-xs font-bold flex items-center space-x-1"
                      >
                        <Star className="w-3.5 h-3.5 text-amber-400 fill-amber-400" />
                        <span>Leave Review</span>
                      </button>
                    )}

                    {/* If waiting or booked, allow cancel */}
                    {(isWaiting || booking.status === 'booked') && (
                      <button
                        onClick={() => handleCancelBooking(booking)}
                        className="text-rose-400 hover:text-rose-300 font-semibold px-2 py-1 text-xs"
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
        <div className="fixed inset-0 bg-black/80 backdrop-blur-sm z-50 flex items-center justify-center p-4">
          <div className="bg-slate-900 border border-slate-800 rounded-2xl w-full max-w-md p-5 text-slate-100 shadow-2xl relative">
            <h3 className="text-sm font-extrabold text-white mb-1">Post Verified Review</h3>
            <p className="text-xs text-slate-400 mb-3">
              Review for {selectedBookingForReview.doctorName} at {selectedBookingForReview.clinicName}
            </p>

            {reviewSuccessMsg ? (
              <div className="bg-emerald-950 border border-emerald-700 p-3 rounded-xl text-xs text-emerald-200 flex items-center space-x-2">
                <CheckCircle2 className="w-4 h-4 text-emerald-400" />
                <span>{reviewSuccessMsg}</span>
              </div>
            ) : (
              <form onSubmit={handleSubmitReview} className="space-y-3 text-xs">
                <div>
                  <label className="block text-slate-300 font-semibold mb-1">Star Rating</label>
                  <div className="flex items-center space-x-2">
                    {[1, 2, 3, 4, 5].map((star) => (
                      <button
                        type="button"
                        key={star}
                        onClick={() => { setRating(star); nativeFeedback.tap(); }}
                        className="p-1"
                      >
                        <Star
                          className={`w-6 h-6 transition-transform hover:scale-110 ${
                            star <= rating
                              ? 'text-amber-400 fill-amber-400'
                              : 'text-slate-700'
                          }`}
                        />
                      </button>
                    ))}
                    <span className="text-amber-300 font-bold ml-2">{rating} / 5 Stars</span>
                  </div>
                </div>

                <div>
                  <label className="block text-slate-300 font-semibold mb-1">
                    Your Experience &amp; Feedback
                  </label>
                  <textarea
                    rows={3}
                    required
                    value={reviewText}
                    onChange={(e) => setReviewText(e.target.value)}
                    placeholder="Describe the doctor's consultation, clinic cleanliness, and waiting time..."
                    className="w-full bg-slate-950 border border-slate-700 focus:border-teal-500 rounded-xl p-2.5 text-slate-100 placeholder:text-slate-500 focus:outline-none"
                  />
                </div>

                <div className="flex items-center space-x-2 pt-2">
                  <button
                    type="button"
                    onClick={() => setSelectedBookingForReview(null)}
                    className="flex-1 bg-slate-800 hover:bg-slate-700 text-slate-300 font-semibold py-2 rounded-xl"
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    disabled={isSubmittingReview}
                    className="flex-1 bg-teal-600 hover:bg-teal-500 text-white font-bold py-2 rounded-xl flex items-center justify-center space-x-1"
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
