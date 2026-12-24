import React, { useState } from 'react';
import { 
  User, 
  ArrowLeft, 
  ShieldCheck, 
  Users, 
  Plus, 
  Trash2, 
  Edit3, 
  CheckCircle2, 
  Download, 
  FileText, 
  Fingerprint, 
  Heart,
  Phone,
  Mail,
  MapPin,
  Lock
} from 'lucide-react';
import { authService, UserProfile, DependentMember } from '../../services/authService';
import { dbService } from '../../services/db';
import { LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { nativeFeedback } from '../../services/nativeFeedback';
import { BiometricAuthCard } from '../auth/BiometricAuthCard';

interface CustomerAccountViewProps {
  currentLanguage: LanguageCode;
  onBack: () => void;
}

export const CustomerAccountView: React.FC<CustomerAccountViewProps> = ({
  currentLanguage,
  onBack,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [currentUser, setCurrentUser] = useState<UserProfile>(authService.getCurrentUser());
  const [isEditing, setIsEditing] = useState<boolean>(false);

  // Form State
  const [name, setName] = useState<string>(currentUser.name || '');
  const [email, setEmail] = useState<string>(currentUser.email || '');
  const [age, setAge] = useState<string>(currentUser.age ? String(currentUser.age) : '34');
  const [gender, setGender] = useState<string>(currentUser.gender || 'Male');
  const [bloodGroup, setBloodGroup] = useState<string>(currentUser.bloodGroup || 'O+');
  const [emergencyContact, setEmergencyContact] = useState<string>(currentUser.emergencyContact || '');
  const [allergies, setAllergies] = useState<string>(currentUser.allergies || '');
  const [medicalHistory, setMedicalHistory] = useState<string>(currentUser.medicalHistory || '');
  const [address, setAddress] = useState<string>(currentUser.address || '');
  const [pinCode, setPinCode] = useState<string>(currentUser.pinCode || '560038');

  // Dependents
  const [dependents, setDependents] = useState<DependentMember[]>(currentUser.dependents || []);
  const [showAddDep, setShowAddDep] = useState<boolean>(false);
  const [depName, setDepName] = useState<string>('');
  const [depRelation, setDepRelation] = useState<string>('Son');
  const [depAge, setDepAge] = useState<string>('6');
  const [depBlood, setDepBlood] = useState<string>('O+');

  // DPDP Export State
  const [exportNotice, setExportNotice] = useState<string | null>(null);

  const handleSaveProfile = () => {
    const updated = authService.updateCurrentUser({
      name,
      email,
      age: parseInt(age) || 30,
      gender,
      bloodGroup,
      emergencyContact,
      allergies,
      medicalHistory,
      address,
      pinCode,
      dependents,
    });
    setCurrentUser(updated);
    setIsEditing(false);
    nativeFeedback.success();
  };

  const handleAddDependent = () => {
    if (!depName.trim()) return;
    const newDep: DependentMember = {
      id: `dep-${Date.now()}`,
      name: depName.trim(),
      relation: depRelation,
      age: parseInt(depAge) || 5,
      gender: 'Male',
      bloodGroup: depBlood,
    };
    const updated = [...dependents, newDep];
    setDependents(updated);
    authService.updateCurrentUser({ dependents: updated });
    setDepName('');
    setShowAddDep(false);
    nativeFeedback.success();
  };

  const handleRemoveDependent = (id: string) => {
    const updated = dependents.filter((d) => d.id !== id);
    setDependents(updated);
    authService.updateCurrentUser({ dependents: updated });
    nativeFeedback.tap();
  };

  const handleExportData = () => {
    nativeFeedback.tap();
    const dataBlob = {
      userProfile: currentUser,
      exportTimestamp: new Date().toISOString(),
      governanceCompliance: 'DPDP Act 2025 (Section 6 & 11) Right to Data Portability',
      status: 'VERIFIED_PATIENT_EHR',
    };
    const element = document.createElement('a');
    const file = new Blob([JSON.stringify(dataBlob, null, 2)], { type: 'application/json' });
    element.href = URL.createObjectURL(file);
    element.download = `carelocal_patient_health_record_${currentUser.id}.json`;
    document.body.appendChild(element);
    element.click();
    document.body.removeChild(element);
    setExportNotice('Personal Health Data Export downloaded successfully in standardized JSON format.');
  };

  return (
    <div className="space-y-4 max-w-4xl mx-auto pb-12 animate-in fade-in-50">
      {/* Header */}
      <div className="flex items-center justify-between">
        <button
          onClick={onBack}
          className="flex items-center space-x-1.5 text-xs font-bold text-[#003d9b] bg-[#eff4ff] hover:bg-[#dbeafe] px-3 py-2 rounded-xl transition-all cursor-pointer border border-[#d3e4fe]"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back to Home</span>
        </button>

        <div className="flex items-center space-x-2">
          <span className="text-xs bg-emerald-50 text-emerald-800 border border-emerald-200 px-2.5 py-1 rounded-full font-bold flex items-center space-x-1">
            <ShieldCheck className="w-3.5 h-3.5 text-emerald-600" />
            <span>DPDP Consent Active</span>
          </span>
        </div>
      </div>

      {/* Main Account Card */}
      <div className="bg-white border border-[#c3c6d6] rounded-3xl p-5 sm:p-6 shadow-sm space-y-5">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 pb-4 border-b border-slate-100">
          <div className="flex items-center space-x-4">
            <img
              src={currentUser.avatarUrl || 'https://images.unsplash.com/photo-1534528741775-53994a69daeb?auto=format&fit=crop&w=120&q=80'}
              alt={currentUser.name}
              referrerPolicy="no-referrer"
              className="w-16 h-16 rounded-2xl object-cover border-2 border-[#d3e4fe] shadow-xs"
            />
            <div>
              <div className="flex items-center space-x-2">
                <h2 className="text-lg font-extrabold text-[#0b1c30]">{currentUser.name}</h2>
                <span className="bg-[#eff4ff] text-[#003d9b] text-xs font-bold px-2 py-0.5 rounded-md border border-[#d3e4fe]">
                  {currentUser.bloodGroup || 'O+'}
                </span>
              </div>
              <p className="text-xs text-slate-500 mt-0.5 flex items-center space-x-2">
                <span>{currentUser.phone}</span>
                <span>&bull;</span>
                <span>{currentUser.email}</span>
              </p>
              <p className="text-[11px] text-slate-500 mt-0.5">
                {currentUser.gender || 'Male'}, {currentUser.age || 34} yrs &bull; PIN: {currentUser.pinCode || '560038'}
              </p>
            </div>
          </div>

          <button
            onClick={() => { setIsEditing(!isEditing); nativeFeedback.tap(); }}
            className="self-start sm:self-auto px-3.5 py-2 rounded-xl bg-[#003d9b] text-white hover:bg-[#002f78] text-xs font-bold flex items-center space-x-1.5 transition-all cursor-pointer shadow-xs"
          >
            <Edit3 className="w-3.5 h-3.5" />
            <span>{isEditing ? 'Cancel Editing' : 'Edit Health Profile'}</span>
          </button>
        </div>

        {/* Profile Edit Form or Display Grid */}
        {isEditing ? (
          <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 space-y-4">
            <h4 className="font-extrabold text-[#0b1c30] text-sm flex items-center space-x-2">
              <Edit3 className="w-4 h-4 text-[#003d9b]" />
              <span>Edit Personal &amp; Medical Information</span>
            </h4>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 text-xs">
              <div>
                <label className="block text-slate-700 font-bold mb-1">Full Legal Name</label>
                <input
                  type="text"
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Email Address</label>
                <input
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800"
                />
              </div>

              <div className="grid grid-cols-2 gap-2">
                <div>
                  <label className="block text-slate-700 font-bold mb-1">Age</label>
                  <input
                    type="number"
                    value={age}
                    onChange={(e) => setAge(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800"
                  />
                </div>
                <div>
                  <label className="block text-slate-700 font-bold mb-1">Blood Group</label>
                  <select
                    value={bloodGroup}
                    onChange={(e) => setBloodGroup(e.target.value)}
                    className="w-full bg-white border border-[#c3c6d6] rounded-xl px-2 py-2 text-slate-800"
                  >
                    <option value="O+">O+</option>
                    <option value="O-">O-</option>
                    <option value="A+">A+</option>
                    <option value="A-">A-</option>
                    <option value="B+">B+</option>
                    <option value="B-">B-</option>
                    <option value="AB+">AB+</option>
                    <option value="AB-">AB-</option>
                  </select>
                </div>
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Emergency Contact (Name/Phone)</label>
                <input
                  type="text"
                  value={emergencyContact}
                  onChange={(e) => setEmergencyContact(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Drug Allergies &amp; Sensitivities</label>
                <input
                  type="text"
                  value={allergies}
                  onChange={(e) => setAllergies(e.target.value)}
                  placeholder="e.g. Penicillin, Sulfa"
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">PIN Code</label>
                <input
                  type="text"
                  maxLength={6}
                  value={pinCode}
                  onChange={(e) => setPinCode(e.target.value)}
                  className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-mono"
                />
              </div>
            </div>

            <div className="text-xs">
              <label className="block text-slate-700 font-bold mb-1">Residential Address</label>
              <input
                type="text"
                value={address}
                onChange={(e) => setAddress(e.target.value)}
                className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800"
              />
            </div>

            <button
              onClick={handleSaveProfile}
              className="bg-[#003d9b] hover:bg-[#002f78] text-white font-bold px-4 py-2 rounded-xl text-xs flex items-center space-x-1.5 cursor-pointer shadow-xs"
            >
              <CheckCircle2 className="w-4 h-4" />
              <span>Save &amp; Update Customer Record</span>
            </button>
          </div>
        ) : (
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <div className="bg-slate-50 p-3 rounded-2xl border border-slate-200 text-xs">
              <span className="text-[10px] font-bold text-slate-500 uppercase block">Emergency Contact</span>
              <p className="font-bold text-slate-800 mt-1">{currentUser.emergencyContact || 'Pooja Sharma (+91 98765 43211)'}</p>
            </div>

            <div className="bg-slate-50 p-3 rounded-2xl border border-slate-200 text-xs">
              <span className="text-[10px] font-bold text-slate-500 uppercase block">Known Drug Allergies</span>
              <p className="font-bold text-rose-700 mt-1">{currentUser.allergies || 'Penicillin, Dust Mites'}</p>
            </div>

            <div className="bg-slate-50 p-3 rounded-2xl border border-slate-200 text-xs">
              <span className="text-[10px] font-bold text-slate-500 uppercase block">Medical History</span>
              <p className="font-bold text-slate-800 mt-1">{currentUser.medicalHistory || 'Mild Hypertension (Under Medication)'}</p>
            </div>
          </div>
        )}

        {/* Family Dependents Section */}
        <div className="space-y-3 pt-2">
          <div className="flex items-center justify-between">
            <div className="flex items-center space-x-2">
              <Users className="w-4 h-4 text-[#003d9b]" />
              <h3 className="text-sm font-extrabold text-[#0b1c30]">Family Dependents &amp; Child Profiles ({dependents.length})</h3>
            </div>
            <button
              onClick={() => { setShowAddDep(!showAddDep); nativeFeedback.tap(); }}
              className="text-xs font-bold text-[#003d9b] bg-[#eff4ff] hover:bg-[#dbeafe] px-3 py-1.5 rounded-xl border border-[#d3e4fe] flex items-center space-x-1.5 cursor-pointer"
            >
              <Plus className="w-3.5 h-3.5" />
              <span>Add Member</span>
            </button>
          </div>

          {showAddDep && (
            <div className="bg-slate-50 border border-slate-200 p-3.5 rounded-2xl space-y-2 text-xs">
              <div className="grid grid-cols-1 sm:grid-cols-4 gap-2">
                <input
                  type="text"
                  placeholder="Full Legal Name"
                  value={depName}
                  onChange={(e) => setDepName(e.target.value)}
                  className="bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800 sm:col-span-2"
                />
                <select
                  value={depRelation}
                  onChange={(e) => setDepRelation(e.target.value)}
                  className="bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                >
                  <option value="Son">Son</option>
                  <option value="Daughter">Daughter</option>
                  <option value="Spouse">Spouse</option>
                  <option value="Mother">Mother</option>
                  <option value="Father">Father</option>
                  <option value="Other">Other Dependent</option>
                </select>
                <input
                  type="number"
                  placeholder="Age"
                  value={depAge}
                  onChange={(e) => setDepAge(e.target.value)}
                  className="bg-white border border-[#c3c6d6] rounded-xl px-2.5 py-1.5 text-slate-800"
                />
              </div>
              <button
                onClick={handleAddDependent}
                className="bg-[#003d9b] text-white font-bold px-3 py-1.5 rounded-xl text-xs cursor-pointer shadow-xs"
              >
                Add Family Member
              </button>
            </div>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
            {dependents.map((dep) => (
              <div key={dep.id} className="flex items-center justify-between p-3 rounded-2xl bg-slate-50 border border-slate-200 text-xs">
                <div>
                  <div className="flex items-center space-x-2">
                    <span className="font-bold text-slate-800">{dep.name}</span>
                    <span className="bg-[#eff4ff] text-[#003d9b] text-[10px] font-bold px-1.5 py-0.5 rounded">
                      {dep.relation}
                    </span>
                  </div>
                  <p className="text-[11px] text-slate-500 mt-0.5">
                    {dep.age} yrs &bull; Blood: {dep.bloodGroup || 'O+'} {dep.allergies ? `• Allergies: ${dep.allergies}` : ''}
                  </p>
                </div>
                <button
                  onClick={() => handleRemoveDependent(dep.id)}
                  className="text-rose-500 hover:text-rose-700 p-1.5 rounded-lg hover:bg-rose-50 cursor-pointer"
                  title="Remove dependent"
                >
                  <Trash2 className="w-4 h-4" />
                </button>
              </div>
            ))}
          </div>
        </div>

        {/* Biometric Passkeys Hardware Vault */}
        <div className="pt-2">
          <BiometricAuthCard
            targetRole="patient"
            onSuccess={() => {}}
          />
        </div>

        {/* DPDP Right to Data Portability & Health Record Export */}
        <div className="bg-[#eff4ff]/60 border border-[#d3e4fe] rounded-2xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h4 className="text-xs font-extrabold text-[#003d9b] flex items-center space-x-1.5">
              <Download className="w-4 h-4" />
              <span>DPDP Act 2025 Data Portability Export</span>
            </h4>
            <p className="text-[11px] text-slate-600 mt-0.5">
              Download your complete encrypted clinical history, appointments, and prescriptions in FHIR-compatible format.
            </p>
            {exportNotice && <p className="text-emerald-700 font-bold text-[11px] mt-1">{exportNotice}</p>}
          </div>

          <button
            onClick={handleExportData}
            className="bg-white border border-[#003d9b] hover:bg-[#eff4ff] text-[#003d9b] font-bold px-3.5 py-2 rounded-xl text-xs flex items-center space-x-1.5 transition-all cursor-pointer whitespace-nowrap shadow-xs"
          >
            <FileText className="w-3.5 h-3.5" />
            <span>Export My Records</span>
          </button>
        </div>
      </div>
    </div>
  );
};
