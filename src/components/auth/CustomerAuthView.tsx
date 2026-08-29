import React, { useState } from 'react';
import { 
  User, 
  Smartphone, 
  Mail, 
  MapPin, 
  Heart, 
  AlertCircle, 
  CheckCircle2, 
  RotateCw, 
  Fingerprint, 
  Users, 
  Plus, 
  Trash2, 
  ShieldCheck, 
  Download, 
  Lock,
  Edit3,
  Calendar
} from 'lucide-react';
import { authService, UserProfile, DependentMember } from '../../services/authService';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';
import { BiometricAuthCard } from './BiometricAuthCard';

interface CustomerAuthViewProps {
  mode: 'login' | 'register' | 'account';
  onModeChange: (mode: 'login' | 'register' | 'account') => void;
  onSuccess: (user: UserProfile) => void;
}

export const CustomerAuthView: React.FC<CustomerAuthViewProps> = ({
  mode,
  onModeChange,
  onSuccess,
}) => {
  const currentUser = authService.getCurrentUser();

  // --- LOGIN STATE ---
  const [loginPhone, setLoginPhone] = useState<string>('9876543210');
  const [otpStep, setOtpStep] = useState<'phone' | 'verify'>('phone');
  const [otpValue, setOtpValue] = useState<string>('');
  const [isSendingOtp, setIsSendingOtp] = useState<boolean>(false);
  const [loginError, setLoginError] = useState<string | null>(null);

  // --- REGISTRATION STATE ---
  const [regName, setRegName] = useState<string>('');
  const [regPhone, setRegPhone] = useState<string>('');
  const [regEmail, setRegEmail] = useState<string>('');
  const [regAge, setRegAge] = useState<string>('30');
  const [regGender, setRegGender] = useState<string>('Male');
  const [regBloodGroup, setRegBloodGroup] = useState<string>('O+');
  const [regEmergencyContact, setRegEmergencyContact] = useState<string>('');
  const [regAllergies, setRegAllergies] = useState<string>('None');
  const [regMedicalHistory, setRegMedicalHistory] = useState<string>('');
  const [regAddress, setRegAddress] = useState<string>('');
  const [regPinCode, setRegPinCode] = useState<string>('560038');
  const [regErrors, setRegErrors] = useState<Record<string, string>>({});
  const [isSubmittingReg, setIsSubmittingReg] = useState<boolean>(false);

  // --- ACCOUNT MANAGEMENT STATE ---
  const [editProfile, setEditProfile] = useState<boolean>(false);
  const [accountName, setAccountName] = useState<string>(currentUser.name || '');
  const [accountEmail, setAccountEmail] = useState<string>(currentUser.email || '');
  const [accountAge, setAccountAge] = useState<string>(currentUser.age ? String(currentUser.age) : '34');
  const [accountGender, setAccountGender] = useState<string>(currentUser.gender || 'Male');
  const [accountBloodGroup, setAccountBloodGroup] = useState<string>(currentUser.bloodGroup || 'O+');
  const [accountEmergency, setAccountEmergency] = useState<string>(currentUser.emergencyContact || '');
  const [accountAllergies, setAccountAllergies] = useState<string>(currentUser.allergies || '');
  const [accountHistory, setAccountHistory] = useState<string>(currentUser.medicalHistory || '');
  const [accountAddress, setAccountAddress] = useState<string>(currentUser.address || '');
  const [accountPin, setAccountPin] = useState<string>(currentUser.pinCode || '');

  // Dependent Form State
  const [dependents, setDependents] = useState<DependentMember[]>(currentUser.dependents || []);
  const [newDepName, setNewDepName] = useState<string>('');
  const [newDepRelation, setNewDepRelation] = useState<string>('Son');
  const [newDepAge, setNewDepAge] = useState<string>('6');
  const [newDepGender, setNewDepGender] = useState<string>('Male');
  const [newDepBlood, setNewDepBlood] = useState<string>('O+');
  const [showAddDep, setShowAddDep] = useState<boolean>(false);

  // --- HANDLERS ---
  const handleSendOtp = () => {
    const val = validation.phone(loginPhone);
    if (!val.isValid) {
      setLoginError(val.error || 'Please enter a valid 10-digit mobile number');
      nativeFeedback.warning();
      return;
    }
    setLoginError(null);
    setIsSendingOtp(true);
    nativeFeedback.tap();
    setTimeout(() => {
      setIsSendingOtp(false);
      setOtpStep('verify');
      setOtpValue('123456'); // Pre-fill test OTP for immediate verification
      nativeFeedback.success();
    }, 400);
  };

  const handleVerifyOtp = (e: React.FormEvent) => {
    e.preventDefault();
    if (otpValue !== '123456' && otpValue.length !== 6) {
      setLoginError('Invalid OTP code. Use test OTP: 123456');
      nativeFeedback.error();
      return;
    }
    const res = authService.loginCustomer(loginPhone);
    if (res.user) {
      onSuccess(res.user);
    }
  };

  const handleRegister = (e: React.FormEvent) => {
    e.preventDefault();
    const errors: Record<string, string> = {};

    const nameVal = validation.name(regName);
    if (!nameVal.isValid) errors.name = nameVal.error || 'Enter a valid full name';

    const phoneVal = validation.phone(regPhone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error || 'Enter a valid 10-digit mobile number';

    const emailVal = validation.email(regEmail);
    if (!emailVal.isValid) errors.email = emailVal.error || 'Enter a valid email address';

    if (Object.keys(errors).length > 0) {
      setRegErrors(errors);
      nativeFeedback.warning();
      return;
    }

    setIsSubmittingReg(true);
    nativeFeedback.tap();

    setTimeout(() => {
      const user = authService.registerCustomer({
        name: regName,
        phone: regPhone,
        email: regEmail,
        age: parseInt(regAge) || 30,
        gender: regGender,
        bloodGroup: regBloodGroup,
        emergencyContact: regEmergencyContact,
        allergies: regAllergies,
        medicalHistory: regMedicalHistory,
        address: regAddress,
        pinCode: regPinCode,
      });

      setIsSubmittingReg(false);
      onSuccess(user);
    }, 500);
  };

  const handleSaveAccount = () => {
    const updated = authService.updateCurrentUser({
      name: accountName,
      email: accountEmail,
      age: parseInt(accountAge) || 30,
      gender: accountGender,
      bloodGroup: accountBloodGroup,
      emergencyContact: accountEmergency,
      allergies: accountAllergies,
      medicalHistory: accountHistory,
      address: accountAddress,
      pinCode: accountPin,
      dependents: dependents,
    });
    setEditProfile(false);
    nativeFeedback.success();
  };

  const handleAddDependent = () => {
    if (!newDepName.trim()) return;
    const newDep: DependentMember = {
      id: `dep-${Date.now()}`,
      name: newDepName.trim(),
      relation: newDepRelation,
      age: parseInt(newDepAge) || 5,
      gender: newDepGender,
      bloodGroup: newDepBlood,
    };
    const updatedDeps = [...dependents, newDep];
    setDependents(updatedDeps);
    authService.updateCurrentUser({ dependents: updatedDeps });
    setNewDepName('');
    setShowAddDep(false);
    nativeFeedback.success();
  };

  const handleRemoveDependent = (id: string) => {
    const updatedDeps = dependents.filter((d) => d.id !== id);
    setDependents(updatedDeps);
    authService.updateCurrentUser({ dependents: updatedDeps });
    nativeFeedback.tap();
  };

  return (
    <div className="space-y-4">
      {/* Sub Mode Switcher (Login / Register / Account) */}
      <div className="flex items-center justify-between border-b border-slate-100 pb-2">
        <div className="flex items-center space-x-1.5 bg-slate-100 p-1 rounded-xl text-xs font-bold">
          <button
            type="button"
            onClick={() => { onModeChange('login'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'login' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Customer Login
          </button>
          <button
            type="button"
            onClick={() => { onModeChange('register'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'register' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            New Registration
          </button>
          <button
            type="button"
            onClick={() => { onModeChange('account'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'account' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Account &amp; Health Profile
          </button>
        </div>
      </div>

      {/* 1. CUSTOMER LOGIN */}
      {mode === 'login' && (
        <div className="space-y-3.5">
          <div className="bg-[#eff4ff] p-3 rounded-2xl border border-[#d3e4fe] flex items-center justify-between">
            <div className="flex items-center space-x-2.5">
              <div className="w-8 h-8 rounded-xl bg-white text-[#003d9b] flex items-center justify-center font-bold text-xs shadow-xs">
                +91
              </div>
              <div>
                <h4 className="text-xs font-extrabold text-[#0b1c30]">Passwordless Phone OTP</h4>
                <p className="text-[11px] text-slate-600">Instant OTP for Indian mobile numbers</p>
              </div>
            </div>
            <span className="text-[10px] bg-white px-2 py-0.5 rounded-full font-mono text-[#003d9b] font-bold border border-[#d3e4fe]">
              Test OTP: 123456
            </span>
          </div>

          {otpStep === 'phone' ? (
            <div className="space-y-3 text-xs">
              <div>
                <label className="block text-slate-700 font-bold mb-1">Customer Mobile Number</label>
                <div className="flex items-center space-x-2">
                  <span className="bg-slate-100 border border-slate-200 px-3 py-2 rounded-xl text-slate-600 font-mono text-xs">+91</span>
                  <input
                    type="tel"
                    value={loginPhone}
                    onChange={(e) => setLoginPhone(e.target.value)}
                    placeholder="98765 43210"
                    className="flex-1 bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono font-bold focus:border-[#003d9b] focus:outline-none"
                  />
                </div>
              </div>

              {loginError && (
                <p className="text-rose-600 text-xs font-semibold">{loginError}</p>
              )}

              <button
                type="button"
                onClick={handleSendOtp}
                disabled={isSendingOtp}
                className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-2 shadow-sm cursor-pointer transition-all"
              >
                {isSendingOtp ? <RotateCw className="w-4 h-4 animate-spin" /> : <Smartphone className="w-4 h-4" />}
                <span>Send 6-Digit OTP</span>
              </button>
            </div>
          ) : (
            <form onSubmit={handleVerifyOtp} className="space-y-3 text-xs">
              <div>
                <label className="block text-slate-700 font-bold mb-1 text-center">Enter 6-Digit Verification Code</label>
                <input
                  type="text"
                  maxLength={6}
                  required
                  value={otpValue}
                  onChange={(e) => setOtpValue(e.target.value)}
                  placeholder="123456"
                  className="w-full bg-slate-50 border border-[#c3c6d6] rounded-xl px-3 py-2 text-center text-xl font-mono tracking-widest text-[#003d9b] font-bold focus:border-[#003d9b] focus:outline-none"
                />
              </div>

              {loginError && (
                <p className="text-rose-600 text-xs font-semibold text-center">{loginError}</p>
              )}

              <div className="flex items-center space-x-2">
                <button
                  type="button"
                  onClick={() => setOtpStep('phone')}
                  className="flex-1 bg-slate-100 hover:bg-slate-200 text-slate-700 font-semibold py-2 rounded-xl cursor-pointer"
                >
                  Change Mobile
                </button>
                <button
                  type="submit"
                  className="flex-1 bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2 rounded-xl flex items-center justify-center space-x-1.5 shadow-sm cursor-pointer"
                >
                  <CheckCircle2 className="w-4 h-4" />
                  <span>Verify &amp; Sign In</span>
                </button>
              </div>
            </form>
          )}

          {/* Biometric Passkey Alternative */}
          <div className="pt-2 border-t border-slate-100">
            <BiometricAuthCard
              targetRole="patient"
              onSuccess={(user) => onSuccess(user)}
            />
          </div>
        </div>
      )}

      {/* 2. CUSTOMER REGISTRATION */}
      {mode === 'register' && (
        <form onSubmit={handleRegister} className="space-y-3 text-xs max-h-96 overflow-y-auto pr-1">
          <div className="bg-[#eff4ff]/60 p-3 rounded-2xl border border-[#d3e4fe] text-slate-700">
            <h4 className="font-extrabold text-[#003d9b] flex items-center space-x-1.5">
              <User className="w-4 h-4" />
              <span>Create Customer / Patient Account</span>
            </h4>
            <p className="text-[11px] text-slate-600 mt-0.5">
              Instant registration with DPDP Act 2025 consent compliance &amp; EHR synchronization.
            </p>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <div>
              <label className="block text-slate-700 font-bold mb-1">Full Legal Name *</label>
              <input
                type="text"
                required
                value={regName}
                onChange={(e) => setRegName(e.target.value)}
                placeholder="e.g. Sanya Kapoor"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.name && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.name}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Mobile Number (+91) *</label>
              <input
                type="tel"
                required
                value={regPhone}
                onChange={(e) => setRegPhone(e.target.value)}
                placeholder="98765 12345"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.phone && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.phone}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Email Address *</label>
              <input
                type="email"
                required
                value={regEmail}
                onChange={(e) => setRegEmail(e.target.value)}
                placeholder="sanya.kapoor@example.com"
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
              {regErrors.email && <p className="text-rose-600 text-[10px] mt-0.5">{regErrors.email}</p>}
            </div>

            <div className="grid grid-cols-2 gap-2">
              <div>
                <label className="block text-slate-700 font-bold mb-1">Age</label>
                <input
                  type="number"
                  min="1"
                  max="120"
                  value={regAge}
                  onChange={(e) => setRegAge(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
                />
              </div>
              <div>
                <label className="block text-slate-700 font-bold mb-1">Gender</label>
                <select
                  value={regGender}
                  onChange={(e) => setRegGender(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
                >
                  <option value="Male">Male</option>
                  <option value="Female">Female</option>
                  <option value="Other">Other</option>
                </select>
              </div>
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Blood Group</label>
              <select
                value={regBloodGroup}
                onChange={(e) => setRegBloodGroup(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              >
                <option value="O+">O positive (O+)</option>
                <option value="O-">O negative (O-)</option>
                <option value="A+">A positive (A+)</option>
                <option value="A-">A negative (A-)</option>
                <option value="B+">B positive (B+)</option>
                <option value="B-">B negative (B-)</option>
                <option value="AB+">AB positive (AB+)</option>
                <option value="AB-">AB negative (AB-)</option>
              </select>
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Emergency Contact (Phone/Name)</label>
              <input
                type="text"
                value={regEmergencyContact}
                onChange={(e) => setRegEmergencyContact(e.target.value)}
                placeholder="Spouse/Parent +91 98..."
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
              />
            </div>
          </div>

          <div>
            <label className="block text-slate-700 font-bold mb-1">Known Drug Allergies / Sensitivities</label>
            <input
              type="text"
              value={regAllergies}
              onChange={(e) => setRegAllergies(e.target.value)}
              placeholder="e.g. Penicillin, Sulfa, Ibuprofen"
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 focus:border-[#003d9b] focus:outline-none"
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-2">
            <div className="sm:col-span-2">
              <label className="block text-slate-700 font-bold mb-1">Residential Address / Area</label>
              <input
                type="text"
                value={regAddress}
                onChange={(e) => setRegAddress(e.target.value)}
                placeholder="e.g. Indiranagar 100ft Road"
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

          <button
            type="submit"
            disabled={isSubmittingReg}
            className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-2 shadow-sm cursor-pointer transition-all mt-2"
          >
            {isSubmittingReg ? <RotateCw className="w-4 h-4 animate-spin" /> : <ShieldCheck className="w-4 h-4" />}
            <span>Complete Customer Registration</span>
          </button>
        </form>
      )}

      {/* 3. CUSTOMER ACCOUNT & PROFILE MANAGEMENT */}
      {mode === 'account' && (
        <div className="space-y-3.5 text-xs max-h-96 overflow-y-auto pr-1">
          {/* User Info Card */}
          <div className="bg-white border border-[#c3c6d6] rounded-2xl p-4 shadow-xs flex items-start justify-between">
            <div className="flex items-center space-x-3">
              <img
                src={currentUser.avatarUrl || 'https://images.unsplash.com/photo-1534528741775-53994a69daeb?auto=format&fit=crop&w=120&q=80'}
                alt={currentUser.name}
                referrerPolicy="no-referrer"
                className="w-12 h-12 rounded-2xl object-cover border border-slate-200"
              />
              <div>
                <div className="flex items-center space-x-1.5">
                  <h4 className="text-sm font-extrabold text-[#0b1c30]">{currentUser.name}</h4>
                  <span className="bg-[#eff4ff] text-[#003d9b] text-[10px] font-bold px-1.5 py-0.5 rounded border border-[#d3e4fe]">
                    {currentUser.bloodGroup || 'O+'}
                  </span>
                </div>
                <p className="text-slate-500 text-[11px]">{currentUser.phone} &bull; {currentUser.email}</p>
                <p className="text-slate-500 text-[10px] mt-0.5">
                  {currentUser.gender || 'Male'}, {currentUser.age || 34} yrs &bull; PIN: {currentUser.pinCode || '560038'}
                </p>
              </div>
            </div>

            <button
              onClick={() => { setEditProfile(!editProfile); nativeFeedback.tap(); }}
              className="p-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 cursor-pointer flex items-center space-x-1"
            >
              <Edit3 className="w-3.5 h-3.5" />
              <span className="text-[11px] font-bold">{editProfile ? 'Cancel' : 'Edit Profile'}</span>
            </button>
          </div>

          {/* Edit Form */}
          {editProfile && (
            <div className="bg-slate-50 border border-slate-200 rounded-2xl p-3.5 space-y-3 animate-in fade-in-50">
              <h5 className="font-bold text-[#0b1c30] flex items-center space-x-1.5">
                <Edit3 className="w-3.5 h-3.5 text-[#003d9b]" />
                <span>Update Customer Medical Profile</span>
              </h5>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Full Name</label>
                  <input
                    type="text"
                    value={accountName}
                    onChange={(e) => setAccountName(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Email Address</label>
                  <input
                    type="email"
                    value={accountEmail}
                    onChange={(e) => setAccountEmail(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Emergency Contact</label>
                  <input
                    type="text"
                    value={accountEmergency}
                    onChange={(e) => setAccountEmergency(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-600 font-semibold mb-0.5">Known Allergies</label>
                  <input
                    type="text"
                    value={accountAllergies}
                    onChange={(e) => setAccountAllergies(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                  />
                </div>
              </div>

              <button
                onClick={handleSaveAccount}
                className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2 rounded-xl flex items-center justify-center space-x-1.5 cursor-pointer shadow-xs"
              >
                <CheckCircle2 className="w-4 h-4" />
                <span>Save Profile Changes</span>
              </button>
            </div>
          )}

          {/* Family Members / Dependents Section */}
          <div className="bg-white border border-[#c3c6d6] rounded-2xl p-3.5 space-y-2.5 shadow-xs">
            <div className="flex items-center justify-between">
              <div className="flex items-center space-x-2">
                <Users className="w-4 h-4 text-[#003d9b]" />
                <h5 className="font-extrabold text-[#0b1c30]">Family Dependents ({dependents.length})</h5>
              </div>
              <button
                onClick={() => { setShowAddDep(!showAddDep); nativeFeedback.tap(); }}
                className="text-[11px] font-bold text-[#003d9b] bg-[#eff4ff] hover:bg-[#dbeafe] px-2.5 py-1 rounded-lg border border-[#d3e4fe] flex items-center space-x-1 cursor-pointer"
              >
                <Plus className="w-3.5 h-3.5" />
                <span>Add Family Member</span>
              </button>
            </div>

            {showAddDep && (
              <div className="bg-slate-50 border border-slate-200 p-3 rounded-xl space-y-2">
                <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
                  <input
                    type="text"
                    placeholder="Member Name"
                    value={newDepName}
                    onChange={(e) => setNewDepName(e.target.value)}
                    className="bg-white border border-[#c3c6d6] rounded-lg px-2 py-1 text-slate-800 col-span-2"
                  />
                  <select
                    value={newDepRelation}
                    onChange={(e) => setNewDepRelation(e.target.value)}
                    className="bg-white border border-[#c3c6d6] rounded-lg px-2 py-1 text-slate-800"
                  >
                    <option value="Son">Son</option>
                    <option value="Daughter">Daughter</option>
                    <option value="Spouse">Spouse</option>
                    <option value="Mother">Mother</option>
                    <option value="Father">Father</option>
                    <option value="Other">Other</option>
                  </select>
                  <input
                    type="number"
                    placeholder="Age"
                    value={newDepAge}
                    onChange={(e) => setNewDepAge(e.target.value)}
                    className="bg-white border border-[#c3c6d6] rounded-lg px-2 py-1 text-slate-800"
                  />
                </div>
                <button
                  onClick={handleAddDependent}
                  className="w-full bg-[#003d9b] text-white font-bold py-1.5 rounded-lg text-xs cursor-pointer"
                >
                  Confirm Add Member
                </button>
              </div>
            )}

            <div className="space-y-1.5">
              {dependents.map((dep) => (
                <div key={dep.id} className="flex items-center justify-between p-2 rounded-xl bg-slate-50 border border-slate-200 text-xs">
                  <div>
                    <span className="font-bold text-slate-800">{dep.name}</span>
                    <span className="text-slate-500 ml-1.5">({dep.relation}, {dep.age} yrs &bull; {dep.bloodGroup || 'O+'})</span>
                  </div>
                  <button
                    onClick={() => handleRemoveDependent(dep.id)}
                    className="text-rose-500 hover:text-rose-700 p-1 cursor-pointer"
                  >
                    <Trash2 className="w-3.5 h-3.5" />
                  </button>
                </div>
              ))}
            </div>
          </div>

          {/* Biometric Passkey Enclave */}
          <BiometricAuthCard
            targetRole="patient"
            onSuccess={(user) => onSuccess(user)}
          />
        </div>
      )}
    </div>
  );
};
