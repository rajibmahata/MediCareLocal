import React, { useId, useState } from 'react';
import { 
  Building2, 
  MapPin, 
  Phone, 
  Clock, 
  ShieldCheck, 
  CheckCircle2, 
  RotateCw, 
  FileText, 
  UploadCloud, 
  Edit3, 
  Layers, 
  Plus, 
  AlertCircle 
} from 'lucide-react';
import { Avatar } from '../../shared/components/Avatar';
import { authService, UserProfile } from '../../services/authService';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';
import { useI18n } from '../../shared/i18n/useI18n';

interface ClinicAuthViewProps {
  mode: 'login' | 'register' | 'account';
  onModeChange: (mode: 'login' | 'register' | 'account') => void;
  onSuccess: (user: UserProfile) => void;
}

export const ClinicAuthView: React.FC<ClinicAuthViewProps> = ({
  mode,
  onModeChange,
  onSuccess,
}) => {
  const { t } = useI18n();
  const fieldId = useId();
  const currentUser = authService.getCurrentUser();

  // --- LOGIN STATE ---
  const [loginIdentifier, setLoginIdentifier] = useState<string>('');
  const [loginCode, setLoginCode] = useState<string>('');
  const [loginError, setLoginError] = useState<string | null>(null);
  const [isLoggingIn, setIsLoggingIn] = useState<boolean>(false);

  // --- REGISTRATION STATE ---
  const [regName, setRegName] = useState<string>('');
  const [regPhone, setRegPhone] = useState<string>('');
  const [regEmail, setRegEmail] = useState<string>('');
  const [regLicense, setRegLicense] = useState<string>('');
  const [regAddress, setRegAddress] = useState<string>('');
  const [regArea, setRegArea] = useState<string>('');
  const [regPinCode, setRegPinCode] = useState<string>('');
  const [regFacilities, setRegFacilities] = useState<string>('');
  const [regHours, setRegHours] = useState<string>('');
  const [regManagerName, setRegManagerName] = useState<string>('');
  const [regChambers, setRegChambers] = useState<string>('');
  const [regErrors, setRegErrors] = useState<Record<string, string>>({});
  const [isSubmittingReg, setIsSubmittingReg] = useState<boolean>(false);

  // --- ACCOUNT MANAGEMENT STATE ---
  const [editProfile, setEditProfile] = useState<boolean>(false);
  const [accountName, setAccountName] = useState<string>(currentUser?.name || '');
  const [accountEmail, setAccountEmail] = useState<string>(currentUser?.email || '');
  const [accountAddress, setAccountAddress] = useState<string>(currentUser?.address || '');
  const [accountPin, setAccountPin] = useState<string>(currentUser?.pinCode || '');
  const [accountHours, setAccountHours] = useState<string>(currentUser?.openingHours || '');
  const [accountManager, setAccountManager] = useState<string>(currentUser?.deskManagerName || '');
  const [accountChambers, setAccountChambers] = useState<string>(currentUser?.chamberCount ? String(currentUser?.chamberCount) : '');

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
      const res = authService.loginClinic(loginIdentifier, loginCode);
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

    if (!regLicense.trim()) {
      errors.regLicense = t('auth.clinic.licenseMissing');
    }

    if (!regAddress.trim() || regAddress.length < 5) {
      errors.regAddress = t('auth.clinic.addressMissing');
    }

    if (!/^[1-9]\d{5}$/.test(regPinCode.trim())) errors.pinCode = t('common.validation.pinRequired');
    if (!regArea.trim()) errors.area = t('auth.clinic.areaMissing');
    if (!regHours.trim()) errors.hours = t('auth.clinic.hoursMissing');

    if (Object.keys(errors).length > 0) {
      setRegErrors(errors);
      nativeFeedback.warning();
      return;
    }

    setIsSubmittingReg(true);
    nativeFeedback.tap();

    const facilitiesArray = regFacilities.split(',').map((f) => f.trim()).filter(Boolean);

    // Save in dbService
    const clinic = await dbService.registerClinic({
      name: regName.trim(),
      email: regEmail.trim(),
      phone: `+91 ${regPhone.trim()}`,
      geo: { lat: 12.9716, lng: 77.5946 },
      address: regAddress.trim(),
      area: regArea.trim(),
      pinCode: regPinCode.trim(),
      serviceRadiusKm: 6,
      facilities: facilitiesArray,
      openingHours: regHours.trim(),
      registrationNumber: regLicense.trim(),
    });

    // Save in authService user profile
    const user = authService.registerClinicUser({
      id: clinic.id,
      name: regName,
      phone: regPhone,
      email: regEmail,
      clinicRegistrationNumber: regLicense,
      address: regAddress,
      pinCode: regPinCode,
      facilities: facilitiesArray,
      openingHours: regHours,
      deskManagerName: regManagerName,
      chamberCount: Number(regChambers) || undefined,
    });

    setIsSubmittingReg(false);
    onSuccess(user);
  };

  const handleSaveAccount = () => {
    authService.updateCurrentUser({
      name: accountName,
      email: accountEmail,
      address: accountAddress,
      pinCode: accountPin,
      openingHours: accountHours,
      deskManagerName: accountManager,
      chamberCount: Number(accountChambers) || undefined,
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
            {t('auth.clinic.login')}
          </button>
          <button
            type="button"
            onClick={() => { onModeChange('register'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'register' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            {t('auth.clinic.register')}
          </button>
        </div>
      </div>}

      {/* 1. CLINIC LOGIN */}
      {mode === 'login' && (
        <div className="space-y-3.5">
          <div className="bg-[#eff4ff] p-3 rounded-2xl border border-[#d3e4fe] flex items-center justify-between">
            <div className="flex items-center space-x-2.5">
              <div className="w-8 h-8 rounded-xl bg-white text-[#003d9b] flex items-center justify-center font-bold text-xs shadow-xs">
                <Building2 className="w-4 h-4" />
              </div>
              <div>
                <h4 className="text-xs font-extrabold text-[#0b1c30]">{t('auth.clinic.welcome')}</h4>
                <p className="text-[11px] text-slate-600">{t('auth.clinic.welcomeAbout')}</p>
              </div>
            </div>
            <span className="text-[10px] bg-white px-2 py-0.5 rounded-full font-mono text-[#003d9b] font-bold border border-[#d3e4fe]">
              {t('auth.clinic.badge')}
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
              <label htmlFor="clinic-login-code" className="block text-slate-700 font-bold mb-1">{t('auth.code.label')}</label>
              <input
                id="clinic-login-code"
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
              {isLoggingIn ? <RotateCw className="w-4 h-4 animate-spin" /> : <Building2 className="w-4 h-4" />}
              <span>{t('auth.signIn.button')}</span>
            </button>
          </form>

        </div>
      )}

      {/* 2. CLINIC REGISTRATION */}
      {mode === 'register' && (
        <form onSubmit={handleRegister} className="space-y-3 text-xs max-h-96 overflow-y-auto pr-1">
          <div className="bg-[#eff4ff]/60 p-3 rounded-2xl border border-[#d3e4fe] text-slate-700">
            <h4 className="font-extrabold text-[#003d9b] flex items-center space-x-1.5">
              <Building2 className="w-4 h-4" />
              <span>{t('auth.clinic.registerTitle')}</span>
            </h4>
            <p className="text-[11px] text-slate-600 mt-0.5">
              {t('auth.clinic.registerAbout')}
            </p>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <div>
              <label htmlFor={`${fieldId}-nameRequired`} className="block text-slate-700 font-bold mb-1">{t('auth.clinic.nameRequired')}</label>
              <input
                id={`${fieldId}-nameRequired`}
                type="text"
                required
                value={regName}
                onChange={(e) => setRegName(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
              {regErrors.name && <p className="text-rose-700 text-[10px] mt-0.5">{regErrors.name}</p>}
            </div>

            <div>
              <label htmlFor={`${fieldId}-license`} className="block text-slate-700 font-bold mb-1">{t('auth.clinic.license')}</label>
              <input
                id={`${fieldId}-license`}
                type="text"
                required
                value={regLicense}
                onChange={(e) => setRegLicense(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono font-bold focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
              {regErrors.regLicense && <p className="text-rose-700 text-[10px] mt-0.5">{regErrors.regLicense}</p>}
            </div>

            <div>
              <label htmlFor={`${fieldId}-phone`} className="block text-slate-700 font-bold mb-1">{t('auth.clinic.phone')}</label>
              <input
                id={`${fieldId}-phone`}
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
              <label htmlFor={`${fieldId}-manager`} className="block text-slate-700 font-bold mb-1">{t('auth.clinic.manager')}</label>
              <input
                id={`${fieldId}-manager`}
                type="text"
                value={regManagerName}
                onChange={(e) => setRegManagerName(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
            </div>

            <div>
              <label htmlFor={`${fieldId}-rooms`} className="block text-slate-700 font-bold mb-1">{t('auth.clinic.rooms')}</label>
              <input
                id={`${fieldId}-rooms`}
                type="number"
                min="1"
                max="50"
                value={regChambers}
                onChange={(e) => setRegChambers(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
            </div>
          </div>

          <div>
            <label htmlFor={`${fieldId}-addressRequired`} className="block text-slate-700 font-bold mb-1">{t('auth.clinic.addressRequired')}</label>
            <input
              id={`${fieldId}-addressRequired`}
              type="text"
              required
              value={regAddress}
              onChange={(e) => setRegAddress(e.target.value)}
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
            />
            {regErrors.regAddress && <p className="text-rose-700 text-[10px] mt-0.5">{regErrors.regAddress}</p>}
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <div>
              <label htmlFor={`${fieldId}-area`} className="block text-slate-700 font-bold mb-1">{t('common.field.area')}</label>
              <input
                id={`${fieldId}-area`}
                type="text"
                value={regArea}
                onChange={(e) => setRegArea(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
              {regErrors.area && <p className="text-rose-700 text-sm mt-0.5">{regErrors.area}</p>}
            </div>
            <div>
              <label htmlFor={`${fieldId}-pinCode`} className="block text-slate-700 font-bold mb-1">{t('common.field.pinCode')}</label>
              <input
                id={`${fieldId}-pinCode`}
                type="text"
                maxLength={6}
                value={regPinCode}
                onChange={(e) => setRegPinCode(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
              />
              {regErrors.pinCode && <p className="text-rose-700 text-sm mt-0.5">{regErrors.pinCode}</p>}
            </div>
          </div>

          <div>
            <label htmlFor={`${fieldId}-facilities`} className="block text-slate-700 font-bold mb-1">{t('auth.clinic.facilities')}</label>
            <input
              id={`${fieldId}-facilities`}
              type="text"
              value={regFacilities}
              onChange={(e) => setRegFacilities(e.target.value)}
              placeholder={t('auth.clinic.facilitiesExample')}
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
            />
          </div>

          <div>
            <label htmlFor={`${fieldId}-openingHours`} className="block text-slate-700 font-bold mb-1">{t('common.field.openingHours')}</label>
            <input
              id={`${fieldId}-openingHours`}
              type="text"
              value={regHours}
              onChange={(e) => setRegHours(e.target.value)}
              placeholder={t('auth.clinic.hoursExample')}
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus-visible:outline-2 focus-visible:outline-primary"
            />
            {regErrors.hours && <p className="text-rose-700 text-sm mt-0.5">{regErrors.hours}</p>}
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

      {/* 3. CLINIC ACCOUNT MANAGEMENT */}
      {mode === 'account' && (
        <div className="space-y-3.5 text-xs max-h-96 overflow-y-auto pr-1">
          {/* Info Card */}
          <div className="bg-white border border-[#c3c6d6] rounded-2xl p-4 shadow-xs flex items-start justify-between">
            <div className="flex items-center space-x-3">
              <Avatar name={currentUser?.name ?? ''} />
              <div>
                <div className="flex items-center space-x-1.5">
                  <h4 className="text-sm font-extrabold text-[#0b1c30]">{currentUser?.name}</h4>
                  
                </div>
                <p className="text-slate-600 text-[11px]">{currentUser?.address}</p>
                <p className="text-[#003d9b] font-mono text-[10px] mt-0.5">
                  {t('auth.clinic.summary', { number: currentUser?.clinicRegistrationNumber || '-', rooms: currentUser?.chamberCount ?? '-' })}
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
                <span>{t('auth.clinic.editTitle')}</span>
              </h5>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                <div>
                  <label htmlFor={`${fieldId}-name`} className="block text-slate-600 font-semibold mb-0.5">{t('auth.clinic.name')}</label>
                  <input
                    id={`${fieldId}-name`}
                    type="text"
                    value={accountName}
                    onChange={(e) => setAccountName(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label htmlFor={`${fieldId}-manager2`} className="block text-slate-600 font-semibold mb-0.5">{t('auth.clinic.manager')}</label>
                  <input
                    id={`${fieldId}-manager2`}
                    type="text"
                    value={accountManager}
                    onChange={(e) => setAccountManager(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label htmlFor={`${fieldId}-address`} className="block text-slate-600 font-semibold mb-0.5">{t('auth.clinic.address')}</label>
                  <input
                    id={`${fieldId}-address`}
                    type="text"
                    value={accountAddress}
                    onChange={(e) => setAccountAddress(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label htmlFor={`${fieldId}-openingHours2`} className="block text-slate-600 font-semibold mb-0.5">{t('common.field.openingHours')}</label>
                  <input
                    id={`${fieldId}-openingHours2`}
                    type="text"
                    value={accountHours}
                    onChange={(e) => setAccountHours(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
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
