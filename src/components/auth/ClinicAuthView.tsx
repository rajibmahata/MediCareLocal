import React, { useState } from 'react';
import { 
  Building2, 
  MapPin, 
  Phone, 
  Clock, 
  ShieldCheck, 
  CheckCircle2, 
  RotateCw, 
  Fingerprint, 
  FileText, 
  UploadCloud, 
  Edit3, 
  Layers, 
  Plus, 
  AlertCircle 
} from 'lucide-react';
import { authService, UserProfile } from '../../services/authService';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';
import { BiometricAuthCard } from './BiometricAuthCard';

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
  const currentUser = authService.getCurrentUser();

  // --- LOGIN STATE ---
  const [loginIdentifier, setLoginIdentifier] = useState<string>('08025531001');
  const [loginPin, setLoginPin] = useState<string>('560034');
  const [loginError, setLoginError] = useState<string | null>(null);
  const [isLoggingIn, setIsLoggingIn] = useState<boolean>(false);

  // --- REGISTRATION STATE ---
  const [regName, setRegName] = useState<string>('');
  const [regPhone, setRegPhone] = useState<string>('');
  const [regEmail, setRegEmail] = useState<string>('');
  const [regLicense, setRegLicense] = useState<string>('CEA/KA/BLR/2025/1402');
  const [regAddress, setRegAddress] = useState<string>('');
  const [regArea, setRegArea] = useState<string>('Indiranagar, Bengaluru');
  const [regPinCode, setRegPinCode] = useState<string>('560038');
  const [regFacilities, setRegFacilities] = useState<string>('Pharmacy Attached, ECG, Digital X-Ray, Wheelchair Access, Pathology Lab');
  const [regHours, setRegHours] = useState<string>('08:00 AM - 09:00 PM');
  const [regManagerName, setRegManagerName] = useState<string>('Desk Officer');
  const [regChambers, setRegChambers] = useState<string>('4');
  const [regDocName, setRegDocName] = useState<string | null>(null);
  const [regErrors, setRegErrors] = useState<Record<string, string>>({});
  const [isSubmittingReg, setIsSubmittingReg] = useState<boolean>(false);

  // --- ACCOUNT MANAGEMENT STATE ---
  const [editProfile, setEditProfile] = useState<boolean>(false);
  const [accountName, setAccountName] = useState<string>(currentUser.name || '');
  const [accountEmail, setAccountEmail] = useState<string>(currentUser.email || '');
  const [accountAddress, setAccountAddress] = useState<string>(currentUser.address || '');
  const [accountPin, setAccountPin] = useState<string>(currentUser.pinCode || '');
  const [accountHours, setAccountHours] = useState<string>(currentUser.openingHours || '08:00 AM - 09:00 PM');
  const [accountManager, setAccountManager] = useState<string>(currentUser.deskManagerName || 'Operations Desk');
  const [accountChambers, setAccountChambers] = useState<string>(currentUser.chamberCount ? String(currentUser.chamberCount) : '4');

  // --- HANDLERS ---
  const handleLogin = (e: React.FormEvent) => {
    e.preventDefault();
    if (!loginIdentifier.trim()) {
      setLoginError('Enter clinic landline/mobile number or desk email');
      nativeFeedback.warning();
      return;
    }

    setIsLoggingIn(true);
    nativeFeedback.tap();
    setTimeout(() => {
      setIsLoggingIn(false);
      const res = authService.loginClinic(loginIdentifier);
      if (res.user) {
        onSuccess(res.user);
      }
    }, 400);
  };

  const handleRegister = async (e: React.FormEvent) => {
    e.preventDefault();
    const errors: Record<string, string> = {};

    const nameVal = validation.name(regName);
    if (!nameVal.isValid) errors.name = nameVal.error || 'Enter a valid clinic establishment name';

    const phoneVal = validation.phone(regPhone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error || 'Enter a valid 10-digit clinic contact number';

    const emailVal = validation.email(regEmail);
    if (!emailVal.isValid) errors.email = emailVal.error || 'Enter a valid clinic email address';

    if (!regLicense.trim()) {
      errors.regLicense = 'Clinical Establishment Act Registration Number is mandatory';
    }

    if (!regAddress.trim() || regAddress.length < 5) {
      errors.regAddress = 'Street address is required';
    }

    if (Object.keys(errors).length > 0) {
      setRegErrors(errors);
      nativeFeedback.warning();
      return;
    }

    setIsSubmittingReg(true);
    nativeFeedback.tap();

    const facilitiesArray = regFacilities.split(',').map((f) => f.trim()).filter(Boolean);

    // Save in dbService
    await dbService.registerClinic({
      name: regName.trim(),
      email: regEmail.trim(),
      phone: `+91 ${regPhone.trim()}`,
      geo: { lat: 12.9716, lng: 77.5946 },
      address: regAddress.trim(),
      area: regArea.trim() || 'Bengaluru, Karnataka',
      pinCode: regPinCode.trim(),
      serviceRadiusKm: 6,
      facilities: facilitiesArray.length > 0 ? facilitiesArray : ['General OPD', 'ECG Room'],
      openingHours: regHours,
      registrationNumber: regLicense.trim(),
      licenseDocUrl: regDocName ? 'https://example.com/license.pdf' : undefined,
    });

    // Save in authService user profile
    const user = authService.registerClinicUser({
      name: regName,
      phone: regPhone,
      email: regEmail,
      clinicRegistrationNumber: regLicense,
      address: regAddress,
      pinCode: regPinCode,
      facilities: facilitiesArray,
      openingHours: regHours,
      deskManagerName: regManagerName,
      chamberCount: parseInt(regChambers) || 4,
    });

    setIsSubmittingReg(false);
    onSuccess(user);
  };

  const handleSaveAccount = () => {
    const updated = authService.updateCurrentUser({
      name: accountName,
      email: accountEmail,
      address: accountAddress,
      pinCode: accountPin,
      openingHours: accountHours,
      deskManagerName: accountManager,
      chamberCount: parseInt(accountChambers) || 4,
    });
    setEditProfile(false);
    nativeFeedback.success();
  };

  return (
    <div className="space-y-4">
      {/* Mode Switcher */}
      <div className="flex items-center justify-between border-b border-slate-100 pb-2">
        <div className="flex items-center space-x-1.5 bg-slate-100 p-1 rounded-xl text-xs font-bold">
          <button
            type="button"
            onClick={() => { onModeChange('login'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'login' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Clinic Desk Login
          </button>
          <button
            type="button"
            onClick={() => { onModeChange('register'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'register' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Register Establishment
          </button>
          <button
            type="button"
            onClick={() => { onModeChange('account'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'account' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Clinic Account &amp; Licensing
          </button>
        </div>
      </div>

      {/* 1. CLINIC LOGIN */}
      {mode === 'login' && (
        <div className="space-y-3.5">
          <div className="bg-[#eff4ff] p-3 rounded-2xl border border-[#d3e4fe] flex items-center justify-between">
            <div className="flex items-center space-x-2.5">
              <div className="w-8 h-8 rounded-xl bg-white text-[#003d9b] flex items-center justify-center font-bold text-xs shadow-xs">
                <Building2 className="w-4 h-4" />
              </div>
              <div>
                <h4 className="text-xs font-extrabold text-[#0b1c30]">Front Desk &amp; Operations Portal</h4>
                <p className="text-[11px] text-slate-600">Manage Chambers, Doctor Rosters &amp; Walk-ins</p>
              </div>
            </div>
            <span className="text-[10px] bg-white px-2 py-0.5 rounded-full font-mono text-[#003d9b] font-bold border border-[#d3e4fe]">
              Establishment Gate
            </span>
          </div>

          <form onSubmit={handleLogin} className="space-y-3 text-xs">
            <div>
              <label className="block text-slate-700 font-bold mb-1">Clinic Desk Phone / Official Email</label>
              <input
                type="text"
                required
                value={loginIdentifier}
                onChange={(e) => setLoginIdentifier(e.target.value)}
                placeholder="08025531001 or frontdesk.koramangala@apolloclinic.com"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-medium focus:border-[#003d9b] focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Desk Security PIN / PIN Code</label>
              <input
                type="password"
                required
                value={loginPin}
                onChange={(e) => setLoginPin(e.target.value)}
                placeholder="••••••"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono tracking-wider focus:border-[#003d9b] focus:outline-none"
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
              {isLoggingIn ? <RotateCw className="w-4 h-4 animate-spin" /> : <Building2 className="w-4 h-4" />}
              <span>Authenticate Clinic Desk</span>
            </button>
          </form>

          {/* Biometric Passkey Chamber Enclave */}
          <div className="pt-2 border-t border-slate-100">
            <BiometricAuthCard
              targetRole="clinic"
              onSuccess={(user) => onSuccess(user)}
            />
          </div>
        </div>
      )}

      {/* 2. CLINIC REGISTRATION */}
      {mode === 'register' && (
        <form onSubmit={handleRegister} className="space-y-3 text-xs max-h-96 overflow-y-auto pr-1">
          <div className="bg-[#eff4ff]/60 p-3 rounded-2xl border border-[#d3e4fe] text-slate-700">
            <h4 className="font-extrabold text-[#003d9b] flex items-center space-x-1.5">
              <Building2 className="w-4 h-4" />
              <span>Register Healthcare Establishment</span>
            </h4>
            <p className="text-[11px] text-slate-600 mt-0.5">
              Clinical Establishment Act 2010 verification &amp; multi-doctor chamber management.
            </p>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <div>
              <label className="block text-slate-700 font-bold mb-1">Establishment / Clinic Name *</label>
              <input
                type="text"
                required
                value={regName}
                onChange={(e) => setRegName(e.target.value)}
                placeholder="e.g. Fortis MedCentre Koramangala"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.name && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.name}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Establishment License # *</label>
              <input
                type="text"
                required
                value={regLicense}
                onChange={(e) => setRegLicense(e.target.value)}
                placeholder="CEA/KA/BLR/2025/1402"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono font-bold focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.regLicense && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.regLicense}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Front Desk Landline/Mobile *</label>
              <input
                type="tel"
                required
                value={regPhone}
                onChange={(e) => setRegPhone(e.target.value)}
                placeholder="98200 45678"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.phone && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.phone}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Official Clinic Email *</label>
              <input
                type="email"
                required
                value={regEmail}
                onChange={(e) => setRegEmail(e.target.value)}
                placeholder="desk@fortismedcentre.in"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.email && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.email}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Chief Desk Officer Name</label>
              <input
                type="text"
                value={regManagerName}
                onChange={(e) => setRegManagerName(e.target.value)}
                placeholder="Rajesh Nair"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Number of Chambers / OPD Rooms</label>
              <input
                type="number"
                min="1"
                max="50"
                value={regChambers}
                onChange={(e) => setRegChambers(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
            </div>
          </div>

          <div>
            <label className="block text-slate-700 font-bold mb-1">Full Street Address *</label>
            <input
              type="text"
              required
              value={regAddress}
              onChange={(e) => setRegAddress(e.target.value)}
              placeholder="e.g. 100ft Road, HAL 2nd Stage, Indiranagar"
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
            />
            {regErrors.regAddress && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.regAddress}</p>}
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <div>
              <label className="block text-slate-700 font-bold mb-1">Area / Locality</label>
              <input
                type="text"
                value={regArea}
                onChange={(e) => setRegArea(e.target.value)}
                placeholder="Indiranagar, Bengaluru"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
            </div>
            <div>
              <label className="block text-slate-700 font-bold mb-1">PIN Code</label>
              <input
                type="text"
                maxLength={6}
                value={regPinCode}
                onChange={(e) => setRegPinCode(e.target.value)}
                placeholder="560038"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus:outline-none"
              />
            </div>
          </div>

          <div>
            <label className="block text-slate-700 font-bold mb-1">Facility Amenities (Comma Separated)</label>
            <input
              type="text"
              value={regFacilities}
              onChange={(e) => setRegFacilities(e.target.value)}
              placeholder="Pharmacy, ECG, X-Ray, Wheelchair Access, Lab"
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
            />
          </div>

          <div>
            <label className="block text-slate-700 font-bold mb-1">Operating Hours</label>
            <input
              type="text"
              value={regHours}
              onChange={(e) => setRegHours(e.target.value)}
              placeholder="08:00 AM - 09:00 PM (Mon-Sat)"
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
            />
          </div>

          <button
            type="submit"
            disabled={isSubmittingReg}
            className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-2 shadow-sm cursor-pointer transition-all mt-2"
          >
            {isSubmittingReg ? <RotateCw className="w-4 h-4 animate-spin" /> : <ShieldCheck className="w-4 h-4" />}
            <span>Complete Establishment Registration</span>
          </button>
        </form>
      )}

      {/* 3. CLINIC ACCOUNT MANAGEMENT */}
      {mode === 'account' && (
        <div className="space-y-3.5 text-xs max-h-96 overflow-y-auto pr-1">
          {/* Info Card */}
          <div className="bg-white border border-[#c3c6d6] rounded-2xl p-4 shadow-xs flex items-start justify-between">
            <div className="flex items-center space-x-3">
              <img
                src={currentUser.avatarUrl || 'https://images.unsplash.com/photo-1519494026892-80bbd2d6fd0d?auto=format&fit=crop&w=120&q=80'}
                alt={currentUser.name}
                referrerPolicy="no-referrer"
                className="w-12 h-12 rounded-2xl object-cover border border-slate-200"
              />
              <div>
                <div className="flex items-center space-x-1.5">
                  <h4 className="text-sm font-extrabold text-[#0b1c30]">{currentUser.name}</h4>
                  <span className="bg-emerald-50 text-emerald-700 text-[10px] font-bold px-1.5 py-0.5 rounded border border-emerald-200">
                    Licensed
                  </span>
                </div>
                <p className="text-slate-500 text-[11px]">{currentUser.address || '80 Feet Road, Koramangala'}</p>
                <p className="text-[#003d9b] font-mono text-[10px] mt-0.5">
                  License: {currentUser.clinicRegistrationNumber || 'CEA/KA/BLR/2024/0981'} &bull; Chambers: {currentUser.chamberCount || 6}
                </p>
              </div>
            </div>

            <button
              onClick={() => { setEditProfile(!editProfile); nativeFeedback.tap(); }}
              className="p-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 cursor-pointer flex items-center space-x-1"
            >
              <Edit3 className="w-3.5 h-3.5" />
              <span className="text-[11px] font-bold">{editProfile ? 'Cancel' : 'Edit Info'}</span>
            </button>
          </div>

          {/* Edit Form */}
          {editProfile && (
            <div className="bg-slate-50 border border-slate-200 rounded-2xl p-3.5 space-y-3">
              <h5 className="font-bold text-[#0b1c30] flex items-center space-x-1.5">
                <Edit3 className="w-3.5 h-3.5 text-[#003d9b]" />
                <span>Update Clinic Establishment Profile</span>
              </h5>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Clinic Name</label>
                  <input
                    type="text"
                    value={accountName}
                    onChange={(e) => setAccountName(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Desk Officer Name</label>
                  <input
                    type="text"
                    value={accountManager}
                    onChange={(e) => setAccountManager(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Street Address</label>
                  <input
                    type="text"
                    value={accountAddress}
                    onChange={(e) => setAccountAddress(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Operating Hours</label>
                  <input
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
                <span>Save Establishment Details</span>
              </button>
            </div>
          )}

          {/* Biometric Passkey Chamber Enclave */}
          <BiometricAuthCard
            targetRole="clinic"
            onSuccess={(user) => onSuccess(user)}
          />
        </div>
      )}
    </div>
  );
};
