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
  UserCheck,
  UserPlus,
  ArrowLeft
} from 'lucide-react';
import { Clinic, Doctor, Booking } from '../../types';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { AddDoctorModal } from './AddDoctorModal';
import { specialtyName } from '../../shared/i18n/specialty';
import { useI18n } from '../../shared/i18n/useI18n';

interface ClinicPortalProps {
  /** The signed-in clinic. A clinic sees only its own desk. */
  clinicId: string;
}

export const ClinicPortal: React.FC<ClinicPortalProps> = ({ clinicId }) => {
  const { t, format } = useI18n();
  const [clinic, setClinic] = useState<Clinic | null>(null);
  const [doctors, setDoctors] = useState<Doctor[]>([]);
  const [bookings, setBookings] = useState<Booking[]>([]);

  // In-flow subview management (No popup modals)
  const [activeSubView, setActiveSubView] = useState<'queue' | 'add_doctor'>('queue');
  const [isWalkinExpanded, setIsWalkinExpanded] = useState<boolean>(false);
  const [queueNotice, setQueueNotice] = useState<string | null>(null);

  // Walk-in form
  const [walkinName, setWalkinName] = useState<string>('');
  const [walkinPhone, setWalkinPhone] = useState<string>('');
  const [walkinDocId, setWalkinDocId] = useState<string>('');
  const [isSubmittingWalkin, setIsSubmittingWalkin] = useState<boolean>(false);

  useEffect(() => {
    loadClinicData(clinicId);
  }, [clinicId]);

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
    await dbService.updateBookingStatus(bookingId, newStatus, clinicId);
    nativeFeedback.success();
    loadClinicData(clinicId);
  };

  const handleCallNextPatient = async () => {
    const waitingList = bookings.filter((b) => b.status === 'waiting');
    if (waitingList.length === 0) {
      nativeFeedback.warning();
      setQueueNotice(t('clinic.desk.nobodyWaiting'));
      setTimeout(() => setQueueNotice(null), 3000);
      return;
    }

    const nextPatient = waitingList[0];
    nativeFeedback.success();
    await dbService.updateBookingStatus(nextPatient.id, 'in_progress', clinicId);
    loadClinicData(clinicId);
  };

  const handleCreateWalkin = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!walkinName.trim() || !walkinPhone.trim() || !walkinDocId) return;

    setIsSubmittingWalkin(true);
    nativeFeedback.tap();

    const today = new Date().toISOString().split('T')[0];
    const slots = await dbService.getSlotsByDoctor(walkinDocId, clinicId);
    const freeSlot = slots.find((s) => s.status === 'open' && s.date >= today);
    const hold = freeSlot ? await dbService.holdSlot(freeSlot.id) : null;
    const result =
      freeSlot && hold?.success
        ? await dbService.confirmBooking({
            slotId: freeSlot.id,
            holdToken: hold.holdToken,
            patientName: walkinName.trim(),
            patientPhone: walkinPhone.trim(),
          })
        : null;

    setIsSubmittingWalkin(false);
    if (!result?.success) {
      nativeFeedback.error();
      setQueueNotice(result?.error ?? hold?.error ?? t('clinic.desk.noFreeTime'));
      setTimeout(() => setQueueNotice(null), 5000);
      return;
    }
    setIsWalkinExpanded(false);
    setWalkinName('');
    setWalkinPhone('');
    nativeFeedback.success();
    loadClinicData(clinicId);
  };

  if (activeSubView === 'add_doctor' && clinic) {
    return (
      <AddDoctorModal
        clinicId={clinic.id}
        clinicName={clinic.name}
        onClose={() => setActiveSubView('queue')}
        onSuccess={() => {
          setActiveSubView('queue');
          loadClinicData(clinic.id);
        }}
      />
    );
  }

  const inProgressBooking = bookings.find((b) => b.status === 'in_progress');
  const waitingBookings = bookings.filter((b) => b.status === 'waiting');
  const completedBookings = bookings.filter((b) => b.status === 'done' || b.status === 'no_show');

  return (
    <div className="space-y-4 max-w-4xl mx-auto pb-12 animate-in fade-in-50 duration-200">
      {/* Clinic Selector & Quick Action Bar */}
      <div className="bg-white border border-[#c3c6d6]/60 rounded-2xl p-3.5 shadow-xs space-y-3">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2.5">
          <div className="flex items-center space-x-2">
            <Building2 className="w-4 h-4 text-[#003d9b]" />
            <span className="text-xs font-bold text-slate-700">{t('clinic.desk.title')}</span>
            <span className="text-xs font-bold text-[#003d9b]">{clinic?.name}</span>
          </div>

          {/* Inline Navigation Buttons */}
          <div className="flex items-center space-x-2">
            <button
              onClick={() => { setActiveSubView('add_doctor'); nativeFeedback.tap(); }}
              className="bg-[#eff4ff] hover:bg-[#dce9ff] border border-[#d3e4fe] text-[#003d9b] text-xs font-bold py-1.5 px-3 rounded-xl flex items-center space-x-1.5 transition-colors cursor-pointer"
            >
              <UserPlus className="w-3.5 h-3.5" />
              <span>{t('clinic.desk.addDoctor')}</span>
            </button>
          </div>
        </div>
      </div>

      {queueNotice && (
        <div className="bg-amber-50 border border-amber-200 text-amber-900 px-4 py-2.5 rounded-2xl text-xs flex items-center space-x-2 animate-in fade-in-50">
          <AlertCircle className="w-4 h-4 text-amber-800 shrink-0" />
          <span>{queueNotice}</span>
        </div>
      )}

      {clinic && (
        <div className="bg-white rounded-3xl border border-[#c3c6d6]/60 p-5 sm:p-6 shadow-xs space-y-4">
          <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-3">
            <div>
              <h2 className="text-base sm:text-lg font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
                <span>{clinic.name}</span>
                <ShieldCheck className="w-4 h-4 text-emerald-700" />
              </h2>
              <p className="text-xs text-slate-600 flex items-center space-x-1 mt-0.5">
                <MapPin className="w-3.5 h-3.5 text-slate-600" />
                <span>{t('common.label.addressPin', { address: clinic.address, pin: clinic.pinCode })}</span>
              </p>
            </div>

            <button
              onClick={() => { setIsWalkinExpanded(!isWalkinExpanded); nativeFeedback.tap(); }}
              className="bg-[#003d9b] hover:bg-[#002d73] text-white font-bold text-xs px-3.5 py-2 rounded-xl flex items-center space-x-1.5 shadow-md shadow-[#003d9b]/20 shrink-0 cursor-pointer"
            >
              <Plus className="w-3.5 h-3.5" />
              <span>{isWalkinExpanded ? t('clinic.desk.closeForm') : t('clinic.desk.walkin')}</span>
            </button>
          </div>

          {/* Inline Walk-in Issuance Panel */}
          {isWalkinExpanded && (
            <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 space-y-3 animate-in slide-in-from-top-2 duration-200">
              <div className="flex items-center justify-between border-b border-slate-200 pb-2">
                <span className="text-xs font-bold text-[#0b1c30] flex items-center space-x-1.5">
                  <Ticket className="w-4 h-4 text-[#003d9b]" />
                  <span>{t('clinic.desk.walkin')}</span>
                </span>
                <span className="text-[10px] text-slate-600">{t('clinic.desk.walkinAbout')}</span>
              </div>

              <form onSubmit={handleCreateWalkin} className="grid grid-cols-1 sm:grid-cols-3 gap-2.5 text-xs">
                <input
                  type="text"
                  required
                  value={walkinName}
                  onChange={(e) => setWalkinName(e.target.value)}
                  placeholder={t('common.field.patientName')}
                  className="bg-white border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary focus:border-[#003d9b]"
                />
                <input
                  type="tel"
                  required
                  maxLength={10}
                  value={walkinPhone}
                  onChange={(e) => setWalkinPhone(e.target.value)}
                  placeholder={t('common.field.mobileShort')}
                  className="bg-white border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary focus:border-[#003d9b]"
                />
                <select
                  value={walkinDocId}
                  onChange={(e) => setWalkinDocId(e.target.value)}
                  className="bg-white border border-slate-200 rounded-xl px-3 py-2 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary focus:border-[#003d9b]"
                >
                  {doctors.map((d) => (
                    <option key={d.id} value={d.id}>
                      {t('clinic.desk.doctorOption', { name: d.name, specialty: specialtyName({ id: d.categoryId, name: d.categoryName }) })}
                    </option>
                  ))}
                </select>
                <div className="sm:col-span-3 flex justify-end space-x-2 pt-1">
                  <button
                    type="button"
                    onClick={() => setIsWalkinExpanded(false)}
                    className="bg-slate-200 hover:bg-slate-300 text-slate-700 font-bold px-3 py-1.5 rounded-xl text-xs cursor-pointer"
                  >
                    {t('common.action.cancel')}
                  </button>
                  <button
                    type="submit"
                    disabled={isSubmittingWalkin}
                    className="bg-[#003d9b] hover:bg-[#002d73] text-white font-bold px-4 py-1.5 rounded-xl text-xs flex items-center space-x-1.5 cursor-pointer shadow-xs"
                  >
                    {isSubmittingWalkin ? <RotateCw className="w-3.5 h-3.5 animate-spin" /> : <Ticket className="w-3.5 h-3.5" />}
                    <span>{t('clinic.desk.giveToken')}</span>
                  </button>
                </div>
              </form>
            </div>
          )}

          {/* OPD Live Control Banner */}
          <div className="bg-[#eff4ff] border border-[#d3e4fe] p-4 rounded-2xl flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <div>
              <span className="text-[10px] text-[#003d9b] font-mono uppercase tracking-wider font-extrabold">{t('clinic.desk.now')}</span>
              {inProgressBooking ? (
                <div>
                  <h3 className="text-sm font-extrabold text-[#0b1c30]">
                    {t('clinic.desk.nowPatient', { token: inProgressBooking.queueToken, name: inProgressBooking.patientName })}
                  </h3>
                  <p className="text-xs text-slate-600">{inProgressBooking.doctorName}</p>
                </div>
              ) : (
                <p className="text-xs text-slate-600 italic mt-0.5">{t('clinic.desk.ready')}</p>
              )}
            </div>

            <button
              onClick={handleCallNextPatient}
              className="bg-[#003d9b] hover:bg-[#002d73] text-white font-bold text-xs px-4 py-2.5 rounded-xl flex items-center justify-center space-x-1.5 shadow-md shadow-[#003d9b]/20 shrink-0 active:scale-95 transition-transform cursor-pointer"
            >
              <Volume2 className="w-4 h-4" />
              <span>{t('clinic.desk.callNext')}</span>
            </button>
          </div>
        </div>
      )}

      {/* Live Queue Boards */}
      <div className="space-y-3">
        <div className="flex items-center justify-between px-1">
          <span className="text-xs font-bold text-slate-800">
            {t('clinic.desk.waiting', { count: format.number(waitingBookings.length) })}
          </span>
          <span className="text-xs text-emerald-700 font-bold">
            {t('clinic.desk.doneToday', { count: format.number(completedBookings.length) })}
          </span>
        </div>

        {waitingBookings.length === 0 ? (
          <div className="bg-white p-6 rounded-2xl border border-[#c3c6d6]/60 text-center text-xs text-slate-600 shadow-xs">
            {t('clinic.desk.nobodyWaiting')}
          </div>
        ) : (
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            {waitingBookings.map((b) => (
              <div
                key={b.id}
                className="bg-white border border-[#c3c6d6]/60 rounded-2xl p-3.5 flex items-center justify-between shadow-xs hover:border-[#003d9b]/40 transition-colors"
              >
                <div className="space-y-0.5">
                  <div className="flex items-center space-x-2">
                    <span className="bg-[#eff4ff] text-[#003d9b] font-extrabold text-xs px-2 py-0.5 rounded-md border border-[#d3e4fe]">
                      #{b.queueToken}
                    </span>
                    <span className="font-extrabold text-xs text-[#0b1c30]">{b.patientName}</span>
                  </div>
                  <p className="text-[11px] text-slate-600">{b.doctorName}</p>
                </div>

                <div className="flex items-center space-x-1.5">
                  <button
                    onClick={() => handleStatusTransition(b.id, 'in_progress')}
                    className="bg-[#003d9b] hover:bg-[#002d73] text-white text-[11px] font-bold px-2.5 py-1.5 rounded-xl transition-colors cursor-pointer"
                  >
                    {t('clinic.desk.start')}
                  </button>
                  <button
                    onClick={() => handleStatusTransition(b.id, 'done')}
                    className="bg-emerald-50 hover:bg-emerald-100 text-emerald-700 border border-emerald-200 text-[11px] font-bold px-2 py-1.5 rounded-xl transition-colors cursor-pointer"
                  >
                    {t('clinic.desk.finish')}
                  </button>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
};
