import React, { useState, useEffect } from 'react';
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
import { Avatar } from '../shared/Avatar';
import { authService, UserProfile } from '../../services/authService';
import { dbService } from '../../services/db';
import { Clinic, DoctorCategory } from '../../types';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';
import type { TranslationDict } from '../../services/i18n';

interface DoctorAuthViewProps {
  t: TranslationDict;
  mode: 'login' | 'register' | 'account';
  onModeChange: (mode: 'login' | 'register' | 'account') => void;
  onSuccess: (user: UserProfile) => void;
}

export const DoctorAuthView: React.FC<DoctorAuthViewProps> = ({
  t,
  mode,
  onModeChange,
  onSuccess,
}) => {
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
      setLoginError('Enter doctor mobile number or email');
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
      setLoginError(res.reason === 'no_account' ? t.noAccountFound : t.codeWrong);
      nativeFeedback.error();
    }, 400);
  };

  const handleRegister = async (e: React.FormEvent) => {
    e.preventDefault();
    const errors: Record<string, string> = {};

    const nameVal = validation.name(regName);
    if (!nameVal.isValid) errors.name = nameVal.error || 'Enter a valid doctor name';

    const phoneVal = validation.phone(regPhone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error || 'Enter a valid 10-digit mobile number';

    const emailVal = validation.email(regEmail);
    if (!emailVal.isValid) errors.email = emailVal.error || 'Enter a valid email address';

    if (!regCouncilNumber.trim()) {
      errors.regCouncilNumber = 'Medical Council Registration Number (e.g. KMC/MCI/NMC) is mandatory';
    }

    if (!regExperience || !validation.isValidExperience(regExperience).isValid) errors.experience = 'Enter the years of experience';
    if (!regFee || !validation.isValidFee(regFee).isValid) errors.fee = 'Enter the consultation fee';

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
      name: regName.startsWith('Dr.') ? regName : `Dr. ${regName}`,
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
      name: accountName.startsWith('Dr.') ? accountName : `Dr. ${accountName}`,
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
            Doctor Login
          </button>
          <button
            type="button"
            onClick={() => { onModeChange('register'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'register' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Doctor Onboarding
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
                <h4 className="text-xs font-extrabold text-[#0b1c30]">Doctor Portal Gateway</h4>
                <p className="text-[11px] text-slate-600">Access Chamber OPD &amp; Live Patient Queue</p>
              </div>
            </div>
            <span className="text-[10px] bg-white px-2 py-0.5 rounded-full font-mono text-[#003d9b] font-bold border border-[#d3e4fe]">
              Reg Verification
            </span>
          </div>

          <form onSubmit={handleLogin} className="space-y-3 text-xs">
            <div>
              <label className="block text-slate-700 font-bold mb-1">Registered Doctor Mobile / Email</label>
              <input
                type="text"
                required
                value={loginIdentifier}
                onChange={(e) => setLoginIdentifier(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-medium focus:border-[#003d9b] focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Medical Council Reg #</label>
              <input
                type="text"
                required
                value={loginRegPin}
                onChange={(e) => setLoginRegPin(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus:outline-none"
              />
            </div>

            <div>
              <label htmlFor="doctor-login-code" className="block text-slate-700 font-bold mb-1">{t.codeLabel}</label>
              <input
                id="doctor-login-code"
                type="text"
                inputMode="numeric"
                autoComplete="one-time-code"
                required
                maxLength={6}
                value={loginCode}
                onChange={(e) => setLoginCode(e.target.value.replace(/\D/g, ''))}
                className="w-full min-h-12 bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus:outline-none"
              />
            </div>

            {loginError && (
              <p className="text-rose-600 text-xs font-semibold text-center">{loginError}</p>
            )}

            <button
              type="submit"
              disabled={isLoggingIn}
              className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-2 shadow-sm cursor-pointer transition-all"
            >
              {isLoggingIn ? <RotateCw className="w-4 h-4 animate-spin" /> : <Stethoscope className="w-4 h-4" />}
              <span>Authenticate Doctor Session</span>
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
              <span>Doctor Practitioner Onboarding</span>
            </h4>
            <p className="text-[11px] text-slate-600 mt-0.5">
              NMC / State Medical Council verification &amp; Chamber slot generator.
            </p>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <div>
              <label className="block text-slate-700 font-bold mb-1">Doctor Full Name *</label>
              <input
                type="text"
                required
                value={regName}
                onChange={(e) => setRegName(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.name && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.name}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Medical Council Reg # *</label>
              <input
                type="text"
                required
                value={regCouncilNumber}
                onChange={(e) => setRegCouncilNumber(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono font-bold focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.regCouncilNumber && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.regCouncilNumber}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Mobile (+91) *</label>
              <input
                type="tel"
                required
                value={regPhone}
                onChange={(e) => setRegPhone(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.phone && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.phone}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Official Email Address *</label>
              <input
                type="email"
                required
                value={regEmail}
                onChange={(e) => setRegEmail(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.email && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.email}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Medical Qualifications</label>
              <input
                type="text"
                required
                value={regQualification}
                onChange={(e) => setRegQualification(e.target.value)}
                placeholder="MBBS, MD, DNB, DM"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Primary Specialty / Discipline</label>
              <select
                required
                aria-label="Primary specialty"
                value={regSpecialty}
                onChange={(e) => setRegSpecialty(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              >
                <option value="">Choose a specialty</option>
                {categories.map((c) => (
                  <option key={c.id} value={c.id}>{c.name}</option>
                ))}
              </select>
            </div>

            <div className="grid grid-cols-2 gap-2">
              <div>
                <label className="block text-slate-700 font-bold mb-1">Experience (Yrs)</label>
                <input
                  type="number"
                  value={regExperience}
                  onChange={(e) => setRegExperience(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
                />
                {regErrors.experience && <p className="text-rose-700 text-sm mt-0.5">{regErrors.experience}</p>}
              </div>
              <div>
                <label className="block text-slate-700 font-bold mb-1">OPD Fee (₹)</label>
                <input
                  type="number"
                  value={regFee}
                  onChange={(e) => setRegFee(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus:outline-none"
                />
                {regErrors.fee && <p className="text-rose-700 text-sm mt-0.5">{regErrors.fee}</p>}
              </div>
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Affiliated Primary Clinic</label>
              <select
                value={regClinicId}
                onChange={(e) => setRegClinicId(e.target.value)}
                required
                aria-label="Primary clinic"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              >
                <option value="">Choose a clinic</option>
                {clinics.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name} ({c.area})
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div>
            <label className="block text-slate-700 font-bold mb-1">Languages Spoken</label>
            <input
              type="text"
              value={regLanguages}
              onChange={(e) => setRegLanguages(e.target.value)}
              placeholder="English, Hindi, Bengali, Kannada"
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
            />
          </div>

          <div>
            <label className="block text-slate-700 font-bold mb-1">Professional Bio &amp; Clinical Focus</label>
            <textarea
              rows={2}
              value={regBio}
              onChange={(e) => setRegBio(e.target.value)}
              placeholder="Brief summary of clinical expertise, hospital attachments, and research areas..."
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
            />
          </div>

          <button
            type="submit"
            disabled={isSubmittingReg}
            className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-2 shadow-sm cursor-pointer transition-all mt-2"
          >
            {isSubmittingReg ? <RotateCw className="w-4 h-4 animate-spin" /> : <ShieldCheck className="w-4 h-4" />}
            <span>Complete Doctor Registration</span>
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
                <p className="text-slate-500 text-[11px]">{currentUser?.qualification}</p>
                <p className="text-[#003d9b] font-mono text-[10px] mt-0.5">
                  Council Reg: {currentUser?.regNumber || '-'} &bull; Fee: ₹{currentUser?.consultationFee ?? '-'}
                </p>
              </div>
            </div>

            <button
              onClick={() => { setEditProfile(!editProfile); nativeFeedback.tap(); }}
              className="p-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 cursor-pointer flex items-center space-x-1"
            >
              <Edit3 className="w-3.5 h-3.5" />
              <span className="text-[11px] font-bold">{editProfile ? 'Cancel' : 'Edit Credentials'}</span>
            </button>
          </div>

          {/* Edit Form */}
          {editProfile && (
            <div className="bg-slate-50 border border-slate-200 rounded-2xl p-3.5 space-y-3">
              <h5 className="font-bold text-[#0b1c30] flex items-center space-x-1.5">
                <Edit3 className="w-3.5 h-3.5 text-[#003d9b]" />
                <span>Update Doctor Clinical Profile</span>
              </h5>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Doctor Display Name</label>
                  <input
                    type="text"
                    value={accountName}
                    onChange={(e) => setAccountName(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Consultation Fee (₹)</label>
                  <input
                    type="number"
                    value={accountFee}
                    onChange={(e) => setAccountFee(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800 font-mono"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Degrees / Qualifications</label>
                  <input
                    type="text"
                    value={accountQualification}
                    onChange={(e) => setAccountQualification(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Clinical Specialization</label>
                  <input
                    type="text"
                    value={accountSpecialty}
                    onChange={(e) => setAccountSpecialty(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
              </div>

              <div>
                <label className="block text-slate-600 font-semibold mb-0.5">Doctor Bio</label>
                <textarea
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
                <span>Save Doctor Credentials</span>
              </button>
            </div>
          )}

        </div>
      )}
    </div>
  );
};
