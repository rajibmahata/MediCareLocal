import React, { useState, useEffect } from 'react';
import { 
  Fingerprint, 
  ShieldCheck, 
  Lock, 
  Smartphone, 
  Laptop, 
  Key, 
  CheckCircle2, 
  AlertCircle, 
  Trash2, 
  Plus, 
  RefreshCw, 
  UserCheck,
  Stethoscope,
  User,
  Sparkles,
  Zap,
  Info
} from 'lucide-react';
import { 
  webAuthnService, 
  PasskeyCredentialRecord 
} from '../../services/webAuthnService';
import { authService, UserProfile, DEMO_PRESET_PROFILES } from '../../services/authService';
import { PortalRole, LanguageCode } from '../../types';
import { nativeFeedback } from '../../services/nativeFeedback';

interface BiometricAuthCardProps {
  currentLanguage?: LanguageCode;
  onSuccess?: (user: UserProfile, role: PortalRole) => void;
  targetRole?: PortalRole;
  compact?: boolean;
}

export const BiometricAuthCard: React.FC<BiometricAuthCardProps> = ({
  currentLanguage = 'en',
  onSuccess,
  targetRole,
  compact = false,
}) => {
  const [isSupported, setIsSupported] = useState<boolean>(true);
  const [isPlatformAvailable, setIsPlatformAvailable] = useState<boolean>(true);
  const [sensorLabel, setSensorLabel] = useState<string>('Biometric Sensor');
  const [credentials, setCredentials] = useState<PasskeyCredentialRecord[]>([]);
  const [isAuthenticating, setIsAuthenticating] = useState<boolean>(false);
  const [isRegistering, setIsRegistering] = useState<boolean>(false);
  const [statusMessage, setStatusMessage] = useState<{ text: string; type: 'success' | 'error' | 'info' } | null>(null);
  const [customDeviceName, setCustomDeviceName] = useState<string>('');
  const [showAddPasskey, setShowAddPasskey] = useState<boolean>(false);
  const [selectedUserToEnroll, setSelectedUserToEnroll] = useState<string>(
    targetRole === 'doctor' ? 'doc-001' : 'pat-001'
  );

  const currentUser = authService.getCurrentUser();

  useEffect(() => {
    checkHardwareSupport();
    loadCredentials();
  }, [targetRole]);

  const checkHardwareSupport = async () => {
    const supported = webAuthnService.isWebAuthnSupported();
    setIsSupported(supported);
    setSensorLabel(webAuthnService.getBiometricSensorLabel());
    if (supported) {
      const platformAvail = await webAuthnService.isPlatformAuthenticatorAvailable();
      setIsPlatformAvailable(platformAvail);
    }
  };

  const loadCredentials = () => {
    const list = targetRole 
      ? webAuthnService.getCredentialsByRole(targetRole)
      : webAuthnService.getCredentials();
    setCredentials(list);
  };

  const handleBiometricSignIn = async (roleToUse?: PortalRole, credId?: string) => {
    setIsAuthenticating(true);
    setStatusMessage({
      text: `Verifying ${sensorLabel}... Place finger or look at camera.`,
      type: 'info',
    });
    nativeFeedback.tap();

    try {
      const result = await webAuthnService.authenticateWithBiometrics(roleToUse || targetRole, credId);
      setIsAuthenticating(false);

      if (result.success && result.user) {
        nativeFeedback.success();
        setStatusMessage({
          text: `Hardware biometric verified! Signed in as ${result.user.name} (${result.user.role.toUpperCase()}).`,
          type: 'success',
        });
        loadCredentials();
        if (onSuccess) {
          onSuccess(result.user, result.user.role);
        }
      } else {
        nativeFeedback.error();
        setStatusMessage({
          text: result.error || 'Biometric authentication failed or was cancelled.',
          type: 'error',
        });
      }
    } catch (e: any) {
      setIsAuthenticating(false);
      nativeFeedback.error();
      setStatusMessage({
        text: e?.message || 'Error communicating with Web Authentication hardware.',
        type: 'error',
      });
    }
  };

  const handleEnrollPasskey = async () => {
    const profileToEnroll = DEMO_PRESET_PROFILES.find((p) => p.id === selectedUserToEnroll) || currentUser;
    setIsRegistering(true);
    setStatusMessage({
      text: `Registering ${sensorLabel} for ${profileToEnroll.name}...`,
      type: 'info',
    });
    nativeFeedback.tap();

    try {
      const result = await webAuthnService.registerBiometricPasskey(
        profileToEnroll,
        customDeviceName.trim() || undefined
      );
      setIsRegistering(false);

      if (result.success && result.credential) {
        nativeFeedback.success();
        setStatusMessage({
          text: `Biometric passkey registered successfully for ${result.credential.userName}!`,
          type: 'success',
        });
        setCustomDeviceName('');
        setShowAddPasskey(false);
        loadCredentials();
      } else {
        nativeFeedback.error();
        setStatusMessage({
          text: result.error || 'Failed to register biometric passkey.',
          type: 'error',
        });
      }
    } catch (e: any) {
      setIsRegistering(false);
      nativeFeedback.error();
      setStatusMessage({
        text: e?.message || 'Failed to enroll biometric passkey.',
        type: 'error',
      });
    }
  };

  const handleDeletePasskey = (credId: string) => {
    webAuthnService.deleteCredential(credId);
    nativeFeedback.warning();
    loadCredentials();
    setStatusMessage({
      text: 'Biometric passkey removed from local browser vault.',
      type: 'info',
    });
  };

  const getDeviceIcon = (type: PasskeyCredentialRecord['deviceType']) => {
    switch (type) {
      case 'fingerprint':
      case 'touch_id':
        return <Fingerprint className="w-4 h-4 text-[#003d9b]" />;
      case 'face_id':
        return <UserCheck className="w-4 h-4 text-[#003d9b]" />;
      case 'windows_hello':
      case 'platform_biometric':
        return <ShieldCheck className="w-4 h-4 text-[#003d9b]" />;
      default:
        return <Key className="w-4 h-4 text-[#003d9b]" />;
    }
  };

  if (compact) {
    return (
      <div className="bg-white rounded-2xl border border-[#c3c6d6]/60 p-3.5 space-y-2.5 shadow-xs">
        <div className="flex items-center justify-between">
          <div className="flex items-center space-x-2">
            <div className="w-8 h-8 rounded-xl bg-[#eff4ff] border border-[#d3e4fe] flex items-center justify-center text-[#003d9b]">
              <Fingerprint className="w-4 h-4" />
            </div>
            <div>
              <h4 className="text-xs font-extrabold text-[#0b1c30]">Biometric Hardware Sign-In</h4>
              <p className="text-[10px] text-slate-500">{sensorLabel}</p>
            </div>
          </div>
          <span className="text-[10px] bg-emerald-50 text-emerald-700 font-bold px-2 py-0.5 rounded-full border border-emerald-200">
            FIDO2 / WebAuthn
          </span>
        </div>

        <button
          onClick={() => handleBiometricSignIn(targetRole)}
          disabled={isAuthenticating}
          className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2 px-3 rounded-xl text-xs flex items-center justify-center space-x-2 transition-all shadow-sm cursor-pointer disabled:opacity-70"
        >
          {isAuthenticating ? (
            <>
              <RefreshCw className="w-3.5 h-3.5 animate-spin" />
              <span>Scanning Biometric Sensor...</span>
            </>
          ) : (
            <>
              <Fingerprint className="w-3.5 h-3.5" />
              <span>1-Tap Biometric Sign-In</span>
            </>
          )}
        </button>
      </div>
    );
  }

  return (
    <div className="bg-white rounded-3xl border border-[#c3c6d6]/60 p-5 sm:p-6 space-y-5 shadow-xs">
      {/* Header Banner */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 pb-4 border-b border-slate-100">
        <div className="flex items-center space-x-3.5">
          <div className="w-11 h-11 rounded-2xl bg-[#eff4ff] border border-[#d3e4fe] flex items-center justify-center text-[#003d9b] shadow-xs">
            <Fingerprint className="w-6 h-6" />
          </div>
          <div>
            <div className="flex items-center space-x-2">
              <h3 className="text-base font-extrabold text-[#0b1c30]">Web Authentication (WebAuthn)</h3>
              <span className="bg-emerald-50 text-emerald-700 text-[10px] font-bold px-2 py-0.5 rounded-full border border-emerald-200">
                FIDO2 Verified
              </span>
            </div>
            <p className="text-xs text-slate-500 mt-0.5">
              Secure passwordless access with {sensorLabel}
            </p>
          </div>
        </div>

        <div className="flex items-center space-x-2">
          <span className="text-[11px] font-medium text-slate-600 bg-slate-100 px-2.5 py-1 rounded-xl flex items-center space-x-1.5">
            <ShieldCheck className="w-3.5 h-3.5 text-[#003d9b]" />
            <span>Hardware Enclave</span>
          </span>
        </div>
      </div>

      {/* Status Feedback Banner */}
      {statusMessage && (
        <div
          className={`p-3.5 rounded-2xl text-xs flex items-start space-x-2.5 border transition-all ${
            statusMessage.type === 'success'
              ? 'bg-emerald-50 text-emerald-900 border-emerald-200'
              : statusMessage.type === 'error'
              ? 'bg-rose-50 text-rose-900 border-rose-200'
              : 'bg-[#eff4ff] text-[#003d9b] border-[#d3e4fe]'
          }`}
        >
          {statusMessage.type === 'success' ? (
            <CheckCircle2 className="w-4 h-4 text-emerald-600 shrink-0 mt-0.5" />
          ) : statusMessage.type === 'error' ? (
            <AlertCircle className="w-4 h-4 text-rose-600 shrink-0 mt-0.5" />
          ) : (
            <RefreshCw className="w-4 h-4 text-[#003d9b] shrink-0 mt-0.5 animate-spin" />
          )}
          <span className="font-semibold">{statusMessage.text}</span>
        </div>
      )}

      {/* Main Action Triggers */}
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        {/* Doctor 1-Touch Biometric Sign-In */}
        <button
          onClick={() => handleBiometricSignIn('doctor')}
          disabled={isAuthenticating}
          className="bg-[#eff4ff] hover:bg-[#dbe9fe] border border-[#d3e4fe] p-4 rounded-2xl text-left space-y-2 transition-all cursor-pointer group disabled:opacity-60 shadow-xs"
        >
          <div className="flex items-center justify-between">
            <div className="w-9 h-9 rounded-xl bg-white text-[#003d9b] flex items-center justify-center border border-[#d3e4fe] shadow-xs group-hover:scale-105 transition-transform">
              <Stethoscope className="w-5 h-5" />
            </div>
            <span className="text-[10px] font-bold text-[#003d9b] uppercase tracking-wider bg-white px-2 py-0.5 rounded-md border border-[#d3e4fe]">
              Doctor Portal
            </span>
          </div>
          <div>
            <h4 className="text-xs font-extrabold text-[#0b1c30] group-hover:text-[#003d9b] transition-colors">
              Doctor Biometric Sign-In
            </h4>
            <p className="text-[11px] text-slate-500">
              Instant Touch ID / Face ID chamber access
            </p>
          </div>
          <div className="text-[11px] font-bold text-[#003d9b] flex items-center space-x-1 pt-1">
            <span>Scan Device Biometrics</span>
            <span>&rarr;</span>
          </div>
        </button>

        {/* Patient 1-Touch Biometric Sign-In */}
        <button
          onClick={() => handleBiometricSignIn('patient')}
          disabled={isAuthenticating}
          className="bg-white hover:bg-slate-50 border border-[#c3c6d6]/60 hover:border-[#003d9b]/40 p-4 rounded-2xl text-left space-y-2 transition-all cursor-pointer group disabled:opacity-60 shadow-xs"
        >
          <div className="flex items-center justify-between">
            <div className="w-9 h-9 rounded-xl bg-[#eff4ff] text-[#003d9b] flex items-center justify-center border border-[#d3e4fe] shadow-xs group-hover:scale-105 transition-transform">
              <User className="w-5 h-5" />
            </div>
            <span className="text-[10px] font-bold text-slate-600 uppercase tracking-wider bg-slate-100 px-2 py-0.5 rounded-md border border-slate-200">
              Patient Portal
            </span>
          </div>
          <div>
            <h4 className="text-xs font-extrabold text-[#0b1c30] group-hover:text-[#003d9b] transition-colors">
              Patient Biometric Sign-In
            </h4>
            <p className="text-[11px] text-slate-500">
              1-touch booking history &amp; prescription access
            </p>
          </div>
          <div className="text-[11px] font-bold text-slate-700 group-hover:text-[#003d9b] flex items-center space-x-1 pt-1">
            <span>Scan Device Biometrics</span>
            <span>&rarr;</span>
          </div>
        </button>
      </div>

      {/* Registered Passkeys List */}
      <div className="space-y-3 pt-2">
        <div className="flex items-center justify-between">
          <span className="text-xs font-bold text-slate-800 flex items-center space-x-1.5">
            <Key className="w-3.5 h-3.5 text-[#003d9b]" />
            <span>Registered Hardware Biometric Credentials ({credentials.length})</span>
          </span>

          <button
            onClick={() => {
              setShowAddPasskey(!showAddPasskey);
              nativeFeedback.tap();
            }}
            className="text-[11px] font-bold text-[#003d9b] hover:text-[#002f78] bg-[#eff4ff] hover:bg-[#dbe9fe] px-2.5 py-1 rounded-xl border border-[#d3e4fe] flex items-center space-x-1 transition-colors cursor-pointer"
          >
            <Plus className="w-3.5 h-3.5" />
            <span>{showAddPasskey ? 'Cancel' : 'Enroll Passkey'}</span>
          </button>
        </div>

        {/* Enrollment Form */}
        {showAddPasskey && (
          <div className="bg-[#eff4ff]/60 border border-[#d3e4fe] rounded-2xl p-4 space-y-3 text-xs animate-in fade-in-50">
            <h4 className="font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
              <Sparkles className="w-4 h-4 text-[#003d9b]" />
              <span>Enroll This Hardware Device as a Passkey</span>
            </h4>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
              <div>
                <label className="block text-[11px] font-semibold text-slate-700 mb-1">
                  Assign Persona to Passkey
                </label>
                <select
                  value={selectedUserToEnroll}
                  onChange={(e) => setSelectedUserToEnroll(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6]/80 rounded-xl px-3 py-2 text-xs text-slate-800 font-medium focus:outline-none focus:border-[#003d9b]"
                >
                  {DEMO_PRESET_PROFILES.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.name} ({p.role.toUpperCase()})
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className="block text-[11px] font-semibold text-slate-700 mb-1">
                  Device Hardware Nickname (Optional)
                </label>
                <input
                  type="text"
                  placeholder={`e.g. My ${sensorLabel}`}
                  value={customDeviceName}
                  onChange={(e) => setCustomDeviceName(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6]/80 rounded-xl px-3 py-2 text-xs text-slate-800 placeholder-slate-400 focus:outline-none focus:border-[#003d9b]"
                />
              </div>
            </div>

            <div className="flex items-center justify-end space-x-2 pt-1">
              <button
                onClick={() => setShowAddPasskey(false)}
                className="px-3 py-1.5 rounded-xl border border-slate-300 text-slate-600 hover:bg-slate-100 font-semibold cursor-pointer"
              >
                Cancel
              </button>
              <button
                onClick={handleEnrollPasskey}
                disabled={isRegistering}
                className="bg-[#003d9b] hover:bg-[#002f78] text-white px-4 py-1.5 rounded-xl font-bold flex items-center space-x-1.5 shadow-sm cursor-pointer disabled:opacity-70"
              >
                {isRegistering ? (
                  <>
                    <RefreshCw className="w-3.5 h-3.5 animate-spin" />
                    <span>Communicating with Authenticator...</span>
                  </>
                ) : (
                  <>
                    <Fingerprint className="w-3.5 h-3.5" />
                    <span>Register Biometric Hardware</span>
                  </>
                )}
              </button>
            </div>
          </div>
        )}

        {/* List of Registered Credentials */}
        {credentials.length === 0 ? (
          <div className="bg-slate-50 border border-slate-200/80 rounded-2xl p-4 text-center text-xs text-slate-500">
            No biometric passkeys enrolled yet. Click &quot;Enroll Passkey&quot; above to bind this device.
          </div>
        ) : (
          <div className="space-y-2">
            {credentials.map((cred) => (
              <div
                key={cred.id}
                className="bg-white border border-[#c3c6d6]/60 rounded-2xl p-3.5 flex flex-col sm:flex-row sm:items-center justify-between gap-2.5 shadow-xs hover:border-[#003d9b]/40 transition-all"
              >
                <div className="flex items-center space-x-3">
                  <div className="w-9 h-9 rounded-xl bg-[#eff4ff] border border-[#d3e4fe] flex items-center justify-center shrink-0">
                    {getDeviceIcon(cred.deviceType)}
                  </div>
                  <div>
                    <div className="flex items-center space-x-2">
                      <h5 className="text-xs font-extrabold text-[#0b1c30]">{cred.userName}</h5>
                      <span className="text-[10px] font-bold uppercase tracking-wider bg-slate-100 text-slate-700 px-2 py-0.5 rounded-md border border-slate-200">
                        {cred.userRole}
                      </span>
                    </div>
                    <p className="text-[11px] text-slate-500">
                      {cred.deviceName} &bull; Used {cred.counter} times &bull; Last: {new Date(cred.lastUsedAt).toLocaleDateString()}
                    </p>
                  </div>
                </div>

                <div className="flex items-center space-x-2 self-end sm:self-center">
                  <button
                    onClick={() => handleBiometricSignIn(cred.userRole, cred.id)}
                    className="bg-[#003d9b] hover:bg-[#002f78] text-white text-xs font-bold px-3 py-1.5 rounded-xl flex items-center space-x-1 shadow-xs transition-colors cursor-pointer"
                  >
                    <Fingerprint className="w-3.5 h-3.5" />
                    <span>Quick Sign-In</span>
                  </button>

                  <button
                    onClick={() => handleDeletePasskey(cred.id)}
                    className="p-1.5 rounded-xl text-slate-400 hover:text-rose-600 hover:bg-rose-50 border border-slate-200 transition-colors cursor-pointer"
                    title="Remove biometric credential"
                  >
                    <Trash2 className="w-3.5 h-3.5" />
                  </button>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      {/* Security Info Card */}
      <div className="bg-slate-50 rounded-2xl border border-slate-200/80 p-3.5 text-[11px] text-slate-600 space-y-1">
        <div className="flex items-center space-x-1.5 font-bold text-slate-800">
          <Info className="w-3.5 h-3.5 text-[#003d9b]" />
          <span>FIDO2 / WebAuthn Cryptographic Security</span>
        </div>
        <p className="leading-relaxed">
          Biometric templates never leave your local hardware enclave. MediCareLocal only validates asymmetric public key cryptographic signatures (ECDSA P-256 / SHA-256), immune to phishing and remote credential breaches.
        </p>
      </div>
    </div>
  );
};
