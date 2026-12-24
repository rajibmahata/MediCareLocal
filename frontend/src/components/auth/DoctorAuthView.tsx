import React, { useId, useState, useEffect } from 'react';
import { 
  Stethoscope, 
  ShieldCheck, 
  FileText, 
  CheckCircle2, 
  RotateCw, 
  Award, 
  DollarSign, 
  Clock, 
  Building2, 
  Globe, 
  Phone, 
  Mail, 
  Edit3,
  Calendar,
  Lock,
  UploadCloud
} from 'lucide-react';
import { Avatar } from '../../shared/components/Avatar';
import { authService, UserProfile } from '../../services/authService';
import { dbService } from '../../services/db';
import { Clinic, DoctorCategory } from '../../types';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation, withDoctorTitle } from '../../utils/validation';
import { specialtyName } from '../../shared/i18n/specialty';
import { useI18n } from '../../shared/i18n/useI18n';

interface DoctorAuthViewProps {
  mode: 'login' | 'register' | 'account';
  onModeChange: (mode: 'login' | 'register' | 'account') => void;
  onSuccess: (user: UserProfile) => void;
}

export const DoctorAuthView: React.FC<DoctorAuthViewProps> = ({
  mode,
  onModeChange,
  onSuccess,
}) => {
  const { t, format } = useI18n();
  const fieldId = useId();
  const currentUser = authService.getCurrentUser();
  const [clinics, setClinics] = useState<Clinic[]>([]);
  const [categories, setCategories] = useState<DoctorCategory[]>([]);

  useEffect(() => {
    dbService.getClinics().then(setClinics);
    dbService.getCategories().then(setCategories);
  }, []);

  // --- LOGIN STATE ---
  const [loginIdentifier, setLoginIdentifier] = useState<string>('');
  const [loginRegPin, setLoginRegPin] = useState<string>('');
  const [loginCode, setLoginCode] = useState<string>('');
  const [loginError, setLoginError] = useState<string | null>(null);
  const [isLoggingIn, setIsLoggingIn] = useState<boolean>(false);

  // --- REGISTRATION STATE ---
  const [regName, setRegName] = useState<string>('');
  const [regPhone, setRegPhone] = useState<string>('');
  const [regEmail, setRegEmail] = useState<string>('');
  const [regCouncilNumber, setRegCouncilNumber] = useState<string>('');
  const [regQualification, setRegQualification] = useState<string>('');
  const [regSpecialty, setRegSpecialty] = useState<string>('');
  const [regExperience, setRegExperience] = useState<string>('');
  const [regFee, setRegFee] = useState<string>('');
  const [regClinicId, setRegClinicId] = useState<string>('');
  const [regBio, setRegBio] = useState<string>('');
  const [regLanguages, setRegLanguages] = useState<string>('');
  const [regErrors, setRegErrors] = useState<Record<string, string>>({});
  const [isSubmittingReg, setIsSubmittingReg] = useState<boolean>(false);

  // --- ACCOUNT MANAGEMENT STATE ---
  const [editProfile, setEditProfile] = useState<boolean>(false);
  const [accountName, setAccountName] = useState<string>(currentUser?.name || '');
  const [accountEmail, setAccountEmail] = useState<string>(currentUser?.email || '');
  const [accountFee, setAccountFee] = useState<string>(currentUser?.consultationFee ? String(currentUser?.consultationFee) : '');
  const [accountQualification, setAccountQualification] = useState<string>(currentUser?.qualification || '');
  const [accountSpecialty, setAccountSpecialty] = useState<string>(currentUser?.specialization || '');
  const [accountExperience, setAccountExperience] = useState<string>(currentUser?.experienceYears ? String(currentUser?.experienceYears) : '');
  const [accountBio, setAccountBio] = useState<string>(currentUser?.bio || '');

  // --- HANDLERS ---
  const handleLogin = (e: React.FormEvent) => {
    e.preventDefault();
    if (!loginIdentifier.trim()) {
      setLoginError(t('common.validation.loginRequired'));
      nativeFeedback.warning();
      return;
    }

    setIsLoggingIn(true);
    nativeFeedback.tap();
    setTimeout(() => {
      setIsLoggingIn(false);
      const res = authService.loginDoctor(loginIdentifier, loginRegPin, loginCode);
      if (res.success) {
        onSuccess(res.user);
        return;
      }
      setLoginError(res.reason === 'no_account' ? t('auth.signIn.noAccount') : t('auth.code.wrong'));
      nativeFeedback.error();
    }, 400);
  };

  const handleRegister = async (e: React.FormEvent) => {
    e.preventDefault();
    const errors: Record<string, string> = {};

    const nameVal = validation.name(regName);
    if (!nameVal.isValid) errors.name = nameVal.error;

    const phoneVal = validation.phone(regPhone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error;

    const emailVal = validation.email(regEmail);
    if (!emailVal.isValid) errors.email = emailVal.error;

    if (!regCouncilNumber.trim()) {
      errors.regCouncilNumber = t('common.validation.registrationRequired');
    }

    if (!regExperience || !validation.isValidExperience(regExperience).isValid) errors.experience = t('common.validation.experienceRequired');
    if (!regFee || !validation.isValidFee(regFee).isValid) errors.fee = t('common.validation.feeRequired');

    if (Object.keys(errors).length > 0) {
      setRegErrors(errors);
      nativeFeedback.warning();
      return;
    }

    const clinic = clinics.find((c) => c.id === regClinicId);
    const category = categories.find((c) => c.id === regSpecialty);
    if (!clinic || !category) return;

    setIsSubmittingReg(true);
    nativeFeedback.tap();

    const languagesArray = regLanguages.split(',').map((l) => l.trim()).filter(Boolean);

    const doctor = await dbService.createDoctor({
      name: withDoctorTitle(regName),
      categoryId: category.id,
      contactNumber: regPhone,
      specialization: category.name,
      regNumber: regCouncilNumber.trim(),
      councilName: 'State Medical Council / National Medical Commission',
      experienceYears: Number(regExperience),
      qualification: regQualification,
      consultationFee: Number(regFee),
      languages: languagesArray,
      bio: regBio.trim(),
      clinicId: clinic.id,
      clinicName: clinic.name,
      availableDays: ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'],
    });

    // Register in authService user profile
    const user = authService.registerDoctorUser({
      id: doctor.id,
      name: regName,
      phone: regPhone,
      email: regEmail,
      regNumber: regCouncilNumber.trim(),
      qualification: regQualification,
      specialization: category.name,
      experienceYears: Number(regExperience),
      consultationFee: Number(regFee),
      bio: regBio,
      languages: languagesArray,
      associatedClinicId: clinic.id,
    });

    setIsSubmittingReg(false);
    onSuccess(user);
  };

  const handleSaveAccount = () => {
    authService.updateCurrentUser({
      name: withDoctorTitle(accountName),
      email: accountEmail,
      consultationFee: Number(accountFee) || undefined,
      qualification: accountQualification,
      specialization: accountSpecialty,
      experienceYears: Number(accountExperience) || undefined,
      bio: accountBio,
    });
    setEditProfile(false);
    nativeFeedback.success();
  };

  return (
    <div className="space-y-4">
      {/* Mode Switcher */}
      {mode !== 'account' && <div className="flex items-center justify-between border-b border-slate-100 pb-2">
        <div className="flex items-center space-x-1.5 bg-slate-100 p-1 rounded-xl text-xs font-bold">
          <button
            type="button"
            onClick={() => { onModeChange('login'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'login' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            {t('auth.doctor.login')}
          </button>
          <button
            type="button"
            onClick={() => { onModeChange('register'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'register' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            {t('auth.doctor.register')}
          </button>
        </div>
      </div>}

      {/* 1. DOCTOR LOGIN */}
      {mode === 'login' && (
        <div className="space-y-3.5">
          <div className="bg-[#eff4ff] p-3 rounded-2xl border border-[#d3e4fe] flex items-center justify-between">
            <div className="flex items-center space-x-2.5">
              <div className="w-8 h-8 rounded-xl bg-white text-[#003d9b] flex items-center justify-center font-bold text-xs shadow-xs">
                <Stethoscope className="w-4 h-4" />
              </div>
              <div>
                <h4 className="text-xs font-extrabold text-[#0b1c30]">{t('auth.doctor.welcome')}</h4>
                <p className="text-[11px] text-slate-600">{t('auth.doctor.welcomeAbout')}</p>
              </div>
            </div>
            <span className="text-[10px] bg-white px-2 py-0.5 rounded-full font-mono text-[#003d9b] font-bold border border-[#d3e4fe]">
              {t('auth.doctor.regBadge')}
            </span>
          </div>

          <form onSubmit={handleLogin} className="space-y-3 text-xs">
            <div>
              <label htmlFor={`${fieldId}-identifier`} className="block text-slate-700 font-bold mb-1">{t('auth.doctor.identifier')}</label>
              <input
                id={`${fieldId}-identifier`}
                type="text"
                required
                value={loginIdentifier}
                onChange={(e) => setLoginIdentifier(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-medium focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
            </div>

            <div>
              <label htmlFor={`${fieldId}-regNumber`} className="block text-slate-700 font-bold mb-1">{t('auth.doctor.regNumber')}</label>
              <input
                id={`${fieldId}-regNumber`}
                type="text"
                required
                value={loginRegPin}
                onChange={(e) => setLoginRegPin(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
            </div>

            <div>
              <label htmlFor="doctor-login-code" className="block text-slate-700 font-bold mb-1">{t('auth.code.label')}</label>
              <input
                id="doctor-login-code"
                type="text"
                inputMode="numeric"
                autoComplete="one-time-code"
                required
                maxLength={6}
                value={loginCode}
                onChange={(e) => setLoginCode(e.target.value.replace(/\D/g, ''))}
                className="w-full min-h-12 bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
            </div>

            {loginError && (
              <p className="text-rose-700 text-xs font-semibold text-center">{loginError}</p>
            )}

            <button
              type="submit"
              disabled={isLoggingIn}
              className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-2 shadow-sm cursor-pointer transition-all"
            >
              {isLoggingIn ? <RotateCw className="w-4 h-4 animate-spin" /> : <Stethoscope className="w-4 h-4" />}
              <span>{t('auth.signIn.button')}</span>
            </button>
          </form>

        </div>
      )}

      {/* 2. DOCTOR REGISTRATION */}
      {mode === 'register' && (
        <form onSubmit={handleRegister} className="space-y-3 text-xs max-h-96 overflow-y-auto pr-1">
          <div className="bg-[#eff4ff]/60 p-3 rounded-2xl border border-[#d3e4fe] text-slate-700">
            <h4 className="font-extrabold text-[#003d9b] flex items-center space-x-1.5">
              <Award className="w-4 h-4" />
              <span>{t('auth.doctor.registerTitle')}</span>
            </h4>
            <p className="text-[11px] text-slate-600 mt-0.5">
              {t('auth.doctor.registerAbout')}
            </p>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <div>
              <label htmlFor={`${fieldId}-doctorNameRequired`} className="block text-slate-700 font-bold mb-1">{t('common.field.doctorNameRequired')}</label>
              <input
                id={`${fieldId}-doctorNameRequired`}
                type="text"
                required
                value={regName}
                onChange={(e) => setRegName(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
              {regErrors.name && <p className="text-rose-700 text-[10px] mt-0.5">{regErrors.name}</p>}
            </div>

            <div>
              <label htmlFor={`${fieldId}-registrationRequired`} className="block text-slate-700 font-bold mb-1">{t('common.field.registrationRequired')}</label>
              <input
                id={`${fieldId}-registrationRequired`}
                type="text"
                required
                value={regCouncilNumber}
                onChange={(e) => setRegCouncilNumber(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono font-bold focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
              {regErrors.regCouncilNumber && <p className="text-rose-700 text-[10px] mt-0.5">{regErrors.regCouncilNumber}</p>}
            </div>

            <div>
              <label htmlFor={`${fieldId}-mobile`} className="block text-slate-700 font-bold mb-1">{t('auth.doctor.mobile')}</label>
              <input
                id={`${fieldId}-mobile`}
                type="tel"
                required
                value={regPhone}
                onChange={(e) => setRegPhone(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
              {regErrors.phone && <p className="text-rose-700 text-[10px] mt-0.5">{regErrors.phone}</p>}
            </div>

            <div>
              <label htmlFor={`${fieldId}-email`} className="block text-slate-700 font-bold mb-1">{t('auth.doctor.email')}</label>
              <input
                id={`${fieldId}-email`}
                type="email"
                required
                value={regEmail}
                onChange={(e) => setRegEmail(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
              {regErrors.email && <p className="text-rose-700 text-[10px] mt-0.5">{regErrors.email}</p>}
            </div>

            <div>
              <label htmlFor={`${fieldId}-qualifications`} className="block text-slate-700 font-bold mb-1">{t('common.field.qualifications')}</label>
              <input
                id={`${fieldId}-qualifications`}
                type="text"
                required
                value={regQualification}
                onChange={(e) => setRegQualification(e.target.value)}
                placeholder={t('auth.doctor.qualificationExample')}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
            </div>

            <div>
              <label htmlFor={`${fieldId}-specialty`} className="block text-slate-700 font-bold mb-1">{t('auth.doctor.specialty')}</label>
              <select
                required
                id={`${fieldId}-specialty`}
                value={regSpecialty}
                onChange={(e) => setRegSpecialty(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              >
                <option value="">{t('common.field.chooseSpecialty')}</option>
                {categories.map((c) => (
                  <option key={c.id} value={c.id}>{specialtyName(c)}</option>
                ))}
              </select>
            </div>

            <div className="grid grid-cols-2 gap-2">
              <div>
                <label htmlFor={`${fieldId}-experience`} className="block text-slate-700 font-bold mb-1">{t('common.field.experience')}</label>
                <input
                  id={`${fieldId}-experience`}
                  type="number"
                  value={regExperience}
                  onChange={(e) => setRegExperience(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
                />
                {regErrors.experience && <p className="text-rose-700 text-sm mt-0.5">{regErrors.experience}</p>}
              </div>
              <div>
                <label htmlFor={`${fieldId}-feeRupees`} className="block text-slate-700 font-bold mb-1">{t('common.field.feeRupees')}</label>
                <input
                  id={`${fieldId}-feeRupees`}
                  type="number"
                  value={regFee}
                  onChange={(e) => setRegFee(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
                />
                {regErrors.fee && <p className="text-rose-700 text-sm mt-0.5">{regErrors.fee}</p>}
              </div>
            </div>

            <div>
              <label htmlFor={`${fieldId}-clinic`} className="block text-slate-700 font-bold mb-1">{t('auth.doctor.clinic')}</label>
              <select
                value={regClinicId}
                onChange={(e) => setRegClinicId(e.target.value)}
                required
                id={`${fieldId}-clinic`}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              >
                <option value="">{t('common.field.chooseClinic')}</option>
                {clinics.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name} ({c.area})
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div>
            <label htmlFor={`${fieldId}-languagesComma`} className="block text-slate-700 font-bold mb-1">{t('common.field.languagesComma')}</label>
            <input
              id={`${fieldId}-languagesComma`}
              type="text"
              value={regLanguages}
              onChange={(e) => setRegLanguages(e.target.value)}
              placeholder={t('common.field.languagesExample')}
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
            />
          </div>

          <div>
            <label htmlFor={`${fieldId}-bio`} className="block text-slate-700 font-bold mb-1">{t('common.field.bio')}</label>
            <textarea
              id={`${fieldId}-bio`}
              rows={2}
              value={regBio}
              onChange={(e) => setRegBio(e.target.value)}
              placeholder={t('auth.doctor.bioHint')}
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
            />
          </div>

          <button
            type="submit"
            disabled={isSubmittingReg}
            className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-2 shadow-sm cursor-pointer transition-all mt-2"
          >
            {isSubmittingReg ? <RotateCw className="w-4 h-4 animate-spin" /> : <ShieldCheck className="w-4 h-4" />}
            <span>{t('auth.doctor.finish')}</span>
          </button>
        </form>
      )}

      {/* 3. DOCTOR ACCOUNT MANAGEMENT */}
      {mode === 'account' && (
        <div className="space-y-3.5 text-xs max-h-96 overflow-y-auto pr-1">
          {/* Info Card */}
          <div className="bg-white border border-[#c3c6d6] rounded-2xl p-4 shadow-xs flex items-start justify-between">
            <div className="flex items-center space-x-3">
              <Avatar name={currentUser?.name ?? ''} />
              <div>
                <div className="flex items-center space-x-1.5">
                  <h4 className="text-sm font-extrabold text-[#0b1c30]">{currentUser?.name}</h4>
                  <span className="bg-[#eff4ff] text-[#003d9b] text-[10px] font-bold px-1.5 py-0.5 rounded border border-[#d3e4fe]">
                    {currentUser?.specialization}
                  </span>
                </div>
                <p className="text-slate-600 text-[11px]">{currentUser?.qualification}</p>
                <p className="text-[#003d9b] font-mono text-[10px] mt-0.5">
                  {t('auth.doctor.summary', {
                    number: currentUser?.regNumber || '-',
                    fee: currentUser?.consultationFee === undefined ? '-' : format.money(currentUser.consultationFee),
                  })}
                </p>
              </div>
            </div>

            <button
              onClick={() => { setEditProfile(!editProfile); nativeFeedback.tap(); }}
              className="p-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 cursor-pointer flex items-center space-x-1"
            >
              <Edit3 className="w-3.5 h-3.5" />
              <span className="text-[11px] font-bold">{editProfile ? t('common.action.cancel') : t('auth.doctor.editDetails')}</span>
            </button>
          </div>

          {/* Edit Form */}
          {editProfile && (
            <div className="bg-slate-50 border border-slate-200 rounded-2xl p-3.5 space-y-3">
              <h5 className="font-bold text-[#0b1c30] flex items-center space-x-1.5">
                <Edit3 className="w-3.5 h-3.5 text-[#003d9b]" />
                <span>{t('auth.doctor.editTitle')}</span>
              </h5>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                <div>
                  <label htmlFor={`${fieldId}-doctorName`} className="block text-slate-600 font-semibold mb-0.5">{t('common.field.doctorName')}</label>
                  <input
                    id={`${fieldId}-doctorName`}
                    type="text"
                    value={accountName}
                    onChange={(e) => setAccountName(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label htmlFor={`${fieldId}-feeRupees2`} className="block text-slate-600 font-semibold mb-0.5">{t('common.field.feeRupees')}</label>
                  <input
                    id={`${fieldId}-feeRupees2`}
                    type="number"
                    value={accountFee}
                    onChange={(e) => setAccountFee(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800 font-mono"
                  />
                </div>
                <div>
                  <label htmlFor={`${fieldId}-qualifications2`} className="block text-slate-600 font-semibold mb-0.5">{t('common.field.qualifications')}</label>
                  <input
                    id={`${fieldId}-qualifications2`}
                    type="text"
                    value={accountQualification}
                    onChange={(e) => setAccountQualification(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label htmlFor={`${fieldId}-specialization`} className="block text-slate-600 font-semibold mb-0.5">{t('common.field.specialization')}</label>
                  <input
                    id={`${fieldId}-specialization`}
                    type="text"
                    value={accountSpecialty}
                    onChange={(e) => setAccountSpecialty(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
              </div>

              <div>
                <label htmlFor={`${fieldId}-bio2`} className="block text-slate-600 font-semibold mb-0.5">{t('common.field.bio')}</label>
                <textarea
                  id={`${fieldId}-bio2`}
                  rows={2}
                  value={accountBio}
                  onChange={(e) => setAccountBio(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                />
              </div>

              <button
                onClick={handleSaveAccount}
                className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2 rounded-xl flex items-center justify-center space-x-1.5 cursor-pointer shadow-xs"
              >
                <CheckCircle2 className="w-4 h-4" />
                <span>{t('auth.doctor.saveDetails')}</span>
              </button>
            </div>
          )}

        </div>
      )}
    </div>
  );
};
