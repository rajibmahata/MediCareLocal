import React, { useState, useEffect } from 'react';
import { 
  Building2, 
  Users, 
  Clock, 
  CheckCircle2, 
  AlertCircle, 
  Plus, 
  Volume2, 
  Ticket, 
  Search, 
  ShieldCheck, 
  MapPin, 
  Phone,
  RotateCw,
  UserCheck
} from 'lucide-react';
import { Clinic, Doctor, Booking, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

interface ClinicPortalProps {
  currentLanguage: LanguageCode;
}

export const ClinicPortal: React.FC<ClinicPortalProps> = ({ currentLanguage }) => {
  const t = TRANSLATIONS[currentLanguage];
  const [clinics, setClinics] = useState<Clinic[]>([]);
  const [selectedClinicId, setSelectedClinicId] = useState<string>('cln-001');
  const [clinic, setClinic] = useState<Clinic | null>(null);
  const [doctors, setDoctors] = useState<Doctor[]>([]);
  const [bookings, setBookings] = useState<Booking[]>([]);

  // Walk-in quick token modal
  const [showWalkinModal, setShowWalkinModal] = useState<boolean>(false);
  const [walkinName, setWalkinName] = useState<string>('');
  const [walkinPhone, setWalkinPhone] = useState<string>('');
  const [walkinDocId, setWalkinDocId] = useState<string>('');
  const [isSubmittingWalkin, setIsSubmittingWalkin] = useState<boolean>(false);

  useEffect(() => {
    loadAllClinics();
  }, []);

  useEffect(() => {
    if (selectedClinicId) {
      loadClinicData(selectedClinicId);
    }
  }, [selectedClinicId]);

  const loadAllClinics = async () => {
    const list = await dbService.getApprovedClinics();
    setClinics(list);
    if (list.length > 0 && !selectedClinicId) {
      setSelectedClinicId(list[0].id);
    }
  };

  const loadClinicData = async (cid: string) => {
    const [cData, dList, bList] = await Promise.all([
      dbService.getClinicById(cid),
      dbService.getDoctorsByClinic(cid),
      dbService.getBookingsByClinic(cid),
    ]);
    setClinic(cData);
    setDoctors(dList);
    setBookings(bList);
    if (dList.length > 0 && !walkinDocId) {
      setWalkinDocId(dList[0].id);
    }
  };

  const handleStatusTransition = async (bookingId: string, newStatus: Booking['status']) => {
    nativeFeedback.tap();
    await dbService.updateBookingStatus(bookingId, newStatus, selectedClinicId);
    nativeFeedback.success();
    loadClinicData(selectedClinicId);
  };

  const handleCallNextPatient = async () => {
    const waitingList = bookings.filter((b) => b.status === 'waiting');
    if (waitingList.length === 0) {
      nativeFeedback.warning();
      alert('No patients currently in waiting queue.');
      return;
    }

    const nextPatient = waitingList[0];
    nativeFeedback.success();
    await dbService.updateBookingStatus(nextPatient.id, 'in_progress', selectedClinicId);
    loadClinicData(selectedClinicId);
  };

  const handleCreateWalkin = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!walkinName.trim() || !walkinPhone.trim() || !walkinDocId) return;

    setIsSubmittingWalkin(true);
    nativeFeedback.tap();

    const targetDoc = doctors.find((d) => d.id === walkinDocId);
    const slots = await dbService.getSlotsByDoctor(walkinDocId, selectedClinicId);
    const targetSlotId = slots.length > 0 ? slots[0].id : `slot-walkin-${Date.now()}`;

    await dbService.confirmBooking({
      slotId: targetSlotId,
      patientName: walkinName.trim(),
      patientPhone: walkinPhone.trim(),
      patientEmail: 'walkin@carelocal.in',
      notes: 'Walk-in desk registration',
      isOffline: !navigator.onLine,
    });

    setIsSubmittingWalkin(false);
    setShowWalkinModal(false);
    setWalkinName('');
    setWalkinPhone('');
    nativeFeedback.success();
    loadClinicData(selectedClinicId);
  };

  const inProgressBooking = bookings.find((b) => b.status === 'in_progress');
  const waitingBookings = bookings.filter((b) => b.status === 'waiting');
  const completedBookings = bookings.filter((b) => b.status === 'done' || b.status === 'no_show');

  return (
    <div className="space-y-4">
      {/* Clinic Selector Dropdown (Simulates Clinic Front Desk Login) */}
      <div className="bg-slate-950 p-3 rounded-2xl border border-slate-800 flex items-center justify-between">
        <div className="flex items-center space-x-2">
          <Building2 className="w-4 h-4 text-teal-400" />
          <span className="text-xs font-bold text-slate-300">Front Desk:</span>
        </div>
        <select
          value={selectedClinicId}
          onChange={(e) => { setSelectedClinicId(e.target.value); nativeFeedback.tap(); }}
          className="bg-slate-900 border border-slate-700 text-teal-300 text-xs font-semibold rounded-lg px-2.5 py-1 focus:outline-none"
        >
          {clinics.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name} ({c.pinCode})
            </option>
          ))}
        </select>
      </div>

      {clinic && (
        <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 shadow-xl space-y-3">
          <div className="flex items-start justify-between">
            <div>
              <h2 className="text-base font-extrabold text-white flex items-center space-x-1.5">
                <span>{clinic.name}</span>
                <ShieldCheck className="w-4 h-4 text-teal-400" />
              </h2>
              <p className="text-xs text-slate-400 flex items-center space-x-1 mt-0.5">
                <MapPin className="w-3 h-3 text-slate-500" />
                <span>{clinic.address}, PIN {clinic.pinCode}</span>
              </p>
            </div>

            <button
              onClick={() => { setShowWalkinModal(true); nativeFeedback.tap(); }}
              className="bg-teal-600 hover:bg-teal-500 text-white font-bold text-xs px-3 py-1.5 rounded-xl flex items-center space-x-1 shadow-lg shadow-teal-950 shrink-0"
            >
              <Plus className="w-3.5 h-3.5" />
              <span>Walk-in Token</span>
            </button>
          </div>

          {/* OPD Live Control Banner */}
          <div className="bg-gradient-to-r from-teal-950 to-slate-900 border border-teal-700/60 p-3.5 rounded-xl flex items-center justify-between shadow-inner">
            <div>
              <span className="text-[10px] text-teal-300 font-mono uppercase tracking-wider">CURRENTLY IN CONSULTATION</span>
              {inProgressBooking ? (
                <div>
                  <h3 className="text-sm font-extrabold text-white">
                    Token #{inProgressBooking.queueToken} - {inProgressBooking.patientName}
                  </h3>
                  <p className="text-[11px] text-teal-200">{inProgressBooking.doctorName}</p>
                </div>
              ) : (
                <p className="text-xs text-slate-400 italic">Doctor chamber is currently idle.</p>
              )}
            </div>

            <button
              onClick={handleCallNextPatient}
              className="bg-emerald-600 hover:bg-emerald-500 text-white font-bold text-xs px-3 py-2 rounded-xl flex items-center space-x-1.5 shadow-lg shadow-emerald-950 shrink-0 active:scale-95 transition-transform"
            >
              <Volume2 className="w-4 h-4" />
              <span>Call Next Token</span>
            </button>
          </div>
        </div>
      )}

      {/* Live Queue Boards */}
      <div className="space-y-3">
        <div className="flex items-center justify-between px-1">
          <span className="text-xs font-bold text-slate-200">
            Waiting Queue ({waitingBookings.length})
          </span>
          <span className="text-[11px] text-amber-400 font-semibold">
            {completedBookings.length} Completed Today
          </span>
        </div>

        {waitingBookings.length === 0 ? (
          <div className="bg-slate-950 p-6 rounded-2xl border border-slate-800 text-center text-xs text-slate-400">
            No patients waiting in queue right now.
          </div>
        ) : (
          waitingBookings.map((b) => (
            <div
              key={b.id}
              className="bg-slate-950 rounded-2xl border border-slate-800 p-3.5 flex items-center justify-between shadow-md"
            >
              <div className="flex items-center space-x-3">
                <div className="w-10 h-10 rounded-xl bg-amber-950 text-amber-300 border border-amber-700 flex items-center justify-center font-mono font-extrabold text-sm shrink-0">
                  #{b.queueToken}
                </div>
                <div>
                  <div className="flex items-center space-x-1.5">
                    <h4 className="text-xs font-bold text-white">{b.patientName}</h4>
                    <span className="text-[10px] text-teal-300 font-mono">{b.serialNumber}</span>
                  </div>
                  <p className="text-[11px] text-slate-400">{b.doctorName} &bull; {b.slotTime}</p>
                </div>
              </div>

              <div className="flex items-center space-x-1.5">
                <button
                  onClick={() => handleStatusTransition(b.id, 'in_progress')}
                  className="bg-teal-600 hover:bg-teal-500 text-white font-bold text-xs px-2.5 py-1.5 rounded-xl shadow"
                >
                  Send In
                </button>
                <button
                  onClick={() => handleStatusTransition(b.id, 'no_show')}
                  className="bg-slate-900 hover:bg-slate-800 text-slate-400 hover:text-rose-400 text-xs px-2 py-1.5 rounded-xl border border-slate-800"
                >
                  No Show
                </button>
              </div>
            </div>
          ))
        )}
      </div>

      {/* Completed Patients Log */}
      {completedBookings.length > 0 && (
        <div className="space-y-2 pt-2">
          <span className="text-xs font-bold text-slate-400 px-1">Completed / Consulted Log</span>
          <div className="space-y-1.5">
            {completedBookings.map((b) => (
              <div
                key={b.id}
                className="bg-slate-950/60 border border-slate-900 rounded-xl p-2.5 flex items-center justify-between text-xs text-slate-400"
              >
                <span>Token #{b.queueToken} - {b.patientName} ({b.doctorName})</span>
                <span className="text-[10px] font-semibold text-emerald-400 uppercase">
                  {b.status.replace('_', ' ')}
                </span>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Walk-in Modal */}
      {showWalkinModal && (
        <div className="fixed inset-0 bg-black/80 backdrop-blur-sm z-50 flex items-center justify-center p-4">
          <div className="bg-slate-900 border border-slate-800 rounded-2xl w-full max-w-md p-5 text-slate-100 shadow-2xl relative">
            <h3 className="text-sm font-extrabold text-white mb-1">Issue Walk-in OPD Token</h3>
            <p className="text-xs text-slate-400 mb-3">For patients visiting the clinic desk directly.</p>

            <form onSubmit={handleCreateWalkin} className="space-y-3 text-xs">
              <div>
                <label className="block text-slate-300 font-semibold mb-1">Select Doctor</label>
                <select
                  value={walkinDocId}
                  onChange={(e) => setWalkinDocId(e.target.value)}
                  className="w-full bg-slate-950 border border-slate-700 focus:border-teal-500 rounded-xl px-3 py-2 text-slate-100 focus:outline-none"
                >
                  {doctors.map((d) => (
                    <option key={d.id} value={d.id}>
                      {d.name} ({d.specialization}) - ₹{d.consultationFee}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">Patient Full Name *</label>
                <input
                  type="text"
                  required
                  value={walkinName}
                  onChange={(e) => setWalkinName(e.target.value)}
                  placeholder="e.g. Anand Kumar"
                  className="w-full bg-slate-950 border border-slate-700 focus:border-teal-500 rounded-xl px-3 py-2 text-slate-100 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">Mobile Number *</label>
                <input
                  type="tel"
                  required
                  value={walkinPhone}
                  onChange={(e) => setWalkinPhone(e.target.value)}
                  placeholder="98450 11223"
                  className="w-full bg-slate-950 border border-slate-700 focus:border-teal-500 rounded-xl px-3 py-2 text-slate-100 focus:outline-none"
                />
              </div>

              <div className="flex items-center space-x-2 pt-2">
                <button
                  type="button"
                  onClick={() => setShowWalkinModal(false)}
                  className="flex-1 bg-slate-800 text-slate-300 font-semibold py-2 rounded-xl"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={isSubmittingWalkin}
                  className="flex-1 bg-teal-600 hover:bg-teal-500 text-white font-bold py-2 rounded-xl flex items-center justify-center space-x-1"
                >
                  {isSubmittingWalkin ? <RotateCw className="w-4 h-4 animate-spin" /> : <Ticket className="w-4 h-4" />}
                  <span>Issue Pass</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};
