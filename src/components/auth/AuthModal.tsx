import React, { useState } from 'react';
import { 
  X, 
  Smartphone, 
  Lock, 
  ShieldCheck, 
  CheckCircle2, 
  User, 
  Stethoscope, 
  Building2, 
  RotateCw, 
  ArrowRight,
  Sparkles
} from 'lucide-react';
import { authService, DEMO_PRESET_PROFILES, UserProfile } from '../../services/authService';
import { PortalRole } from '../../types';
import { nativeFeedback } from '../../services/nativeFeedback';

interface AuthModalProps {
  isOpen: boolean;
  onClose: () => void;
  onRoleChange: (role: PortalRole) => void;
}

export const AuthModal: React.FC<AuthModalProps> = ({
  isOpen,
  onClose,
  onRoleChange,
}) => {
  const [activeTab, setActiveTab] = useState<'presets' | 'phone_otp' | 'mfa_login'>('presets');
  const [currentUser, setCurrentUser] = useState<UserProfile>(authService.getCurrentUser());

  // Phone OTP Flow State
  const [phone, setPhone] = useState<string>('9876543210');
  const [name, setName] = useState<string>('Rahul Sharma');
  const [otpStep, setOtpStep] = useState<'phone' | 'verify'>('phone');
  const [otpValue, setOtpValue] = useState<string>('');
  const [isSendingOtp, setIsSendingOtp] = useState<boolean>(false);
  const [otpError, setOtpError] = useState<string | null>(null);

  // MFA Challenge State
  const [mfaCode, setMfaCode] = useState<string>('');
  const [mfaError, setMfaError] = useState<string | null>(null);

  if (!isOpen) return null;

  const handleSelectPreset = (profile: UserProfile) => {
    authService.switchProfile(profile);
    setCurrentUser(profile);
    onRoleChange(profile.role);
    onClose();
  };

  const handleSendOtp = () => {
    if (!phone.trim() || phone.length < 10) {
      nativeFeedback.warning();
      alert('Please enter a valid 10-digit mobile number');
      return;
    }
    setIsSendingOtp(true);
    nativeFeedback.tap();
    setTimeout(() => {
      setIsSendingOtp(false);
      setOtpStep('verify');
      setOtpValue('123456'); // Auto-fill test OTP for instantaneous testability
      nativeFeedback.success();
    }, 600);
  };

  const handleVerifyOtp = (e: React.FormEvent) => {
    e.preventDefault();
    if (otpValue !== '123456' && otpValue.length !== 6) {
      setOtpError('Invalid OTP code. Use test OTP: 123456');
      nativeFeedback.error();
      return;
    }
    const user = authService.loginWithPhoneOtp(name, phone);
    setCurrentUser(user);
    onRoleChange('patient');
    onClose();
  };

  const handleVerifyMfa = (e: React.FormEvent) => {
    e.preventDefault();
    if (mfaCode !== '894021' && mfaCode.length !== 6) {
      setMfaError('Invalid TOTP Authenticator code. Use test code: 894021');
      nativeFeedback.error();
      return;
    }
    const adminProfile = DEMO_PRESET_PROFILES.find((p) => p.role === 'admin')!;
    authService.switchProfile(adminProfile);
    onRoleChange('admin');
    onClose();
  };

  return (
    <div className="fixed inset-0 bg-black/80 backdrop-blur-sm z-50 flex items-center justify-center p-3 sm:p-4 overflow-y-auto">
      <div className="bg-slate-900 border border-slate-800 rounded-3xl w-full max-w-md p-5 text-slate-100 shadow-2xl relative my-auto space-y-4">
        {/* Header */}
        <div className="flex items-center justify-between border-b border-slate-800 pb-3">
          <div className="flex items-center space-x-2">
            <div className="w-8 h-8 rounded-xl bg-teal-950 text-teal-300 border border-teal-700 flex items-center justify-center">
              <ShieldCheck className="w-4 h-4" />
            </div>
            <div>
              <h3 className="text-sm font-extrabold text-white">Identity &amp; Session Manager</h3>
              <p className="text-[11px] text-teal-400">Multi-Persona Simulation &bull; OTP &bull; MFA</p>
            </div>
          </div>

          <button
            onClick={onClose}
            className="p-1.5 rounded-full text-slate-400 hover:text-white bg-slate-800 transition-colors"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Tab Buttons */}
        <div className="grid grid-cols-3 gap-1 bg-slate-950 p-1 rounded-xl text-xs font-semibold">
          <button
            onClick={() => { setActiveTab('presets'); nativeFeedback.tap(); }}
            className={`py-1.5 rounded-lg transition-all ${
              activeTab === 'presets' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
            }`}
          >
            Quick Personas
          </button>
          <button
            onClick={() => { setActiveTab('phone_otp'); nativeFeedback.tap(); }}
            className={`py-1.5 rounded-lg transition-all ${
              activeTab === 'phone_otp' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
            }`}
          >
            Phone OTP
          </button>
          <button
            onClick={() => { setActiveTab('mfa_login'); nativeFeedback.tap(); }}
            className={`py-1.5 rounded-lg transition-all ${
              activeTab === 'mfa_login' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
            }`}
          >
            Admin MFA
          </button>
        </div>

        {/* TAB 1: Quick Preset Personas */}
        {activeTab === 'presets' && (
          <div className="space-y-2.5">
            <p className="text-xs text-slate-400">
              Select any pre-configured identity to instantly test their respective portal:
            </p>

            <div className="space-y-2 max-h-72 overflow-y-auto pr-1">
              {DEMO_PRESET_PROFILES.map((p) => {
                const isSelected = currentUser.id === p.id;
                return (
                  <div
                    key={p.id}
                    onClick={() => handleSelectPreset(p)}
                    className={`p-3 rounded-2xl border cursor-pointer flex items-center justify-between transition-all ${
                      isSelected
                        ? 'bg-teal-950/70 border-teal-500 shadow-md'
                        : 'bg-slate-950 border-slate-800/80 hover:border-slate-700'
                    }`}
                  >
                    <div className="flex items-center space-x-3">
                      <img
                        src={p.avatarUrl}
                        alt={p.name}
                        referrerPolicy="no-referrer"
                        className="w-10 h-10 rounded-xl object-cover border border-slate-700"
                      />
                      <div>
                        <div className="flex items-center space-x-1.5">
                          <h4 className="text-xs font-bold text-white">{p.name}</h4>
                          <span className="text-[9px] uppercase px-1.5 py-0.2 rounded font-bold bg-slate-800 text-teal-300">
                            {p.role}
                          </span>
                        </div>
                        <p className="text-[11px] text-slate-400">{p.phone} &bull; {p.email}</p>
                        {p.specialtyOrClinicName && (
                          <p className="text-[10px] text-teal-300 font-mono mt-0.5">{p.specialtyOrClinicName}</p>
                        )}
                      </div>
                    </div>

                    <ArrowRight className={`w-4 h-4 ${isSelected ? 'text-teal-400' : 'text-slate-600'}`} />
                  </div>
                );
              })}
            </div>
          </div>
        )}

        {/* TAB 2: Phone OTP Authentication */}
        {activeTab === 'phone_otp' && (
          <div className="space-y-3">
            <div className="bg-slate-950 p-3 rounded-xl border border-slate-800 text-xs text-slate-300 space-y-1">
              <span className="font-bold text-white flex items-center space-x-1">
                <Smartphone className="w-3.5 h-3.5 text-teal-400" />
                <span>Simulated Passwordless Phone OTP Login</span>
              </span>
              <p className="text-slate-400 text-[11px]">
                Enter any 10-digit Indian mobile number. Test OTP is pre-populated as <strong className="text-teal-300 font-mono">123456</strong>.
              </p>
            </div>

            {otpStep === 'phone' ? (
              <div className="space-y-3 text-xs">
                <div>
                  <label className="block text-slate-300 font-semibold mb-1">Your Full Name</label>
                  <input
                    type="text"
                    value={name}
                    onChange={(e) => setName(e.target.value)}
                    placeholder="e.g. Vikram Malhotra"
                    className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 focus:border-teal-500 focus:outline-none"
                  />
                </div>

                <div>
                  <label className="block text-slate-300 font-semibold mb-1">Mobile Number (10 Digits) *</label>
                  <div className="flex items-center space-x-2">
                    <span className="bg-slate-950 border border-slate-700 px-2.5 py-2 rounded-xl text-slate-400 font-mono text-xs">+91</span>
                    <input
                      type="tel"
                      value={phone}
                      onChange={(e) => setPhone(e.target.value)}
                      placeholder="98765 43210"
                      className="flex-1 bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-slate-100 font-mono focus:border-teal-500 focus:outline-none"
                    />
                  </div>
                </div>

                <button
                  onClick={handleSendOtp}
                  disabled={isSendingOtp}
                  className="w-full bg-teal-600 hover:bg-teal-500 text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 shadow-lg shadow-teal-950"
                >
                  {isSendingOtp ? <RotateCw className="w-4 h-4 animate-spin" /> : <Smartphone className="w-4 h-4" />}
                  <span>Get Verification OTP</span>
                </button>
              </div>
            ) : (
              <form onSubmit={handleVerifyOtp} className="space-y-3 text-xs">
                <div>
                  <label className="block text-slate-300 font-semibold mb-1">Enter 6-Digit OTP</label>
                  <input
                    type="text"
                    maxLength={6}
                    required
                    value={otpValue}
                    onChange={(e) => setOtpValue(e.target.value)}
                    placeholder="123456"
                    className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-center text-lg font-mono tracking-widest text-teal-300 focus:border-teal-500 focus:outline-none"
                  />
                  <span className="text-[10px] text-slate-500 mt-1 block text-center">
                    Simulated OTP received via SMS: <strong className="text-teal-400 font-mono">123456</strong>
                  </span>
                </div>

                {otpError && (
                  <p className="text-rose-400 text-xs text-center">{otpError}</p>
                )}

                <div className="flex items-center space-x-2 pt-1">
                  <button
                    type="button"
                    onClick={() => setOtpStep('phone')}
                    className="flex-1 bg-slate-800 text-slate-300 font-semibold py-2 rounded-xl"
                  >
                    Change Phone
                  </button>
                  <button
                    type="submit"
                    className="flex-1 bg-teal-600 hover:bg-teal-500 text-white font-bold py-2 rounded-xl flex items-center justify-center space-x-1"
                  >
                    <CheckCircle2 className="w-4 h-4" />
                    <span>Verify &amp; Enter</span>
                  </button>
                </div>
              </form>
            )}
          </div>
        )}

        {/* TAB 3: Admin MFA Challenge */}
        {activeTab === 'mfa_login' && (
          <form onSubmit={handleVerifyMfa} className="space-y-3 text-xs">
            <div className="bg-slate-950 p-3 rounded-xl border border-slate-800 space-y-1">
              <span className="font-bold text-white flex items-center space-x-1">
                <Lock className="w-3.5 h-3.5 text-amber-400" />
                <span>Time-based One-Time Password (TOTP)</span>
              </span>
              <p className="text-slate-400 text-[11px]">
                Root Admin access requires mandatory MFA. Use sample authenticator token <strong className="text-amber-300 font-mono">894021</strong>.
              </p>
            </div>

            <div>
              <label className="block text-slate-300 font-semibold mb-1">Authenticator TOTP Code</label>
              <input
                type="text"
                maxLength={6}
                required
                value={mfaCode}
                onChange={(e) => setMfaCode(e.target.value)}
                placeholder="894021"
                className="w-full bg-slate-950 border border-slate-700 rounded-xl px-3 py-2 text-center text-lg font-mono tracking-widest text-amber-300 focus:border-amber-500 focus:outline-none"
              />
            </div>

            {mfaError && (
              <p className="text-rose-400 text-xs text-center">{mfaError}</p>
            )}

            <button
              type="submit"
              className="w-full bg-amber-600 hover:bg-amber-500 text-slate-950 font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 shadow-lg shadow-amber-950"
            >
              <ShieldCheck className="w-4 h-4" />
              <span>Authenticate Root Admin</span>
            </button>
          </form>
        )}
      </div>
    </div>
  );
};
