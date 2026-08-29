import React, { useState } from 'react';
import { 
  X, 
  ArrowLeft,
  Building2, 
  FileText, 
  MapPin, 
  Phone, 
  Clock, 
  CheckCircle2, 
  RotateCw, 
  UploadCloud, 
  ShieldCheck, 
  Plus, 
  AlertCircle 
} from 'lucide-react';
import { dbService } from '../../services/db';
import { authService } from '../../services/authService';
import { notificationService } from '../../services/notificationService';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';

interface ClinicRegistrationModalProps {
  isOpen?: boolean;
  onClose: () => void;
  onSuccess: () => void;
}

export const ClinicRegistrationModal: React.FC<ClinicRegistrationModalProps> = ({
  isOpen = true,
  onClose,
  onSuccess,
}) => {
  const [name, setName] = useState<string>('');
  const [address, setAddress] = useState<string>('');
  const [pinCode, setPinCode] = useState<string>('400050');
  const [areaName, setAreaName] = useState<string>('Bandra West, Mumbai');
  const [phone, setPhone] = useState<string>('9820012345');
  const [emergencyPhone, setEmergencyPhone] = useState<string>('108');
  const [licenseNumber, setLicenseNumber] = useState<string>('');
  const [facilities, setFacilities] = useState<string>('Pharmacy Attached, ECG, Basic Diagnostics, Wheelchair Ramps');
  const [openingHours, setOpeningHours] = useState<string>('08:00 AM - 09:00 PM');
  
  // Document simulation
  const [uploadedDocName, setUploadedDocName] = useState<string | null>(null);
  const [formErrors, setFormErrors] = useState<Record<string, string>>({});
  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  if (isOpen === false) return null;

  const handleFileUpload = (e: React.ChangeEvent<HTMLInputElement>) => {
    if (e.target.files && e.target.files[0]) {
      const file = e.target.files[0];
      setUploadedDocName(file.name);
      nativeFeedback.success();
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const errors: Record<string, string> = {};

    const nameVal = validation.name(name);
    if (!nameVal.isValid) errors.name = nameVal.error || 'Enter a valid clinic name';

    if (!address.trim() || address.trim().length < 5) {
      errors.address = 'Clinic street address is required';
    }

    const pinVal = validation.pincode(pinCode);
    if (!pinVal.isValid) errors.pinCode = pinVal.error || 'Enter a valid 6-digit PIN code';

    const phoneVal = validation.phone(phone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error || 'Enter a valid 10-digit mobile number';

    if (!licenseNumber.trim()) {
      errors.licenseNumber = 'Clinical Establishment Act License number is required';
    }

    if (Object.keys(errors).length > 0) {
      setFormErrors(errors);
      nativeFeedback.warning();
      return;
    }

    setIsSubmitting(true);
    nativeFeedback.tap();

    const facilitiesArray = facilities.split(',').map((f) => f.trim()).filter(Boolean);

    await dbService.registerClinic({
      name: name.trim(),
      email: `admin@${name.toLowerCase().replace(/[^a-z0-9]/g, '')}.com`,
      phone: `+91 ${phone.trim()}`,
      geo: { lat: 19.0596, lng: 72.8295 },
      address: address.trim(),
      area: areaName.trim() || 'Mumbai, Maharashtra',
      pinCode: pinCode.trim(),
      serviceRadiusKm: 5,
      facilities: facilitiesArray.length > 0 ? facilitiesArray : ['General OPD', 'Emergency Vitals'],
      openingHours: openingHours.trim() || '08:00 AM - 09:00 PM',
      registrationNumber: licenseNumber.trim(),
      coverImage: 'https://images.unsplash.com/photo-1519494026892-80bbd2d6fd0d?auto=format&fit=crop&w=600&q=80',
    });

    // Also register in authService for multi-entity account management
    authService.registerClinicUser({
      name: name.trim(),
      phone: phone.trim(),
      email: `admin@${name.toLowerCase().replace(/[^a-z0-9]/g, '')}.com`,
      clinicRegistrationNumber: licenseNumber.trim(),
      address: address.trim(),
      pinCode: pinCode.trim(),
      facilities: facilitiesArray,
      openingHours: openingHours.trim() || '08:00 AM - 09:00 PM',
      deskManagerName: 'Front Desk Officer',
      chamberCount: 4,
    });

    setIsSubmitting(false);
    nativeFeedback.success();
    setSuccessMessage('Clinic registered successfully! Sent to Root Admin for verification.');

    setTimeout(() => {
      onSuccess();
    }, 1200);
  };

  return (
    <div className="w-full max-w-2xl mx-auto space-y-4 pb-12 animate-in fade-in-50 duration-200">
      {/* Top Header */}
      <div className="flex items-center justify-between bg-white border border-[#c3c6d6]/60 rounded-2xl px-4 py-3 shadow-xs">
        <button
          onClick={() => {
            onClose();
            nativeFeedback.tap();
          }}
          className="flex items-center space-x-2 text-slate-700 hover:text-[#003d9b] font-bold text-xs transition-colors cursor-pointer"
        >
          <ArrowLeft className="w-4 h-4 text-[#003d9b]" />
          <span>Back</span>
        </button>

        <h2 className="text-sm font-extrabold text-[#0b1c30]">
          Register Health Facility
        </h2>

        <span className="text-[10px] font-bold uppercase tracking-wider text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
          Govt CEA Compliance
        </span>
      </div>

      <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-5 sm:p-6 text-[#0b1c30] shadow-xs space-y-4">
        {successMessage ? (
          <div className="text-center py-8 space-y-3">
            <div className="w-16 h-16 rounded-full bg-emerald-50 text-emerald-600 border border-emerald-200 flex items-center justify-center mx-auto">
              <CheckCircle2 className="w-8 h-8" />
            </div>
            <h3 className="text-base font-extrabold text-[#0b1c30]">{successMessage}</h3>
            <p className="text-xs text-slate-500">Updating verified registry...</p>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className="space-y-4 text-xs">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-slate-700 font-bold mb-1">Clinic / Health Center Name *</label>
                <input
                  type="text"
                  required
                  value={name}
                  onChange={(e) => {
                    setName(e.target.value);
                    if (formErrors.name) setFormErrors({ ...formErrors, name: '' });
                  }}
                  placeholder="e.g. Apex Multi-Specialty Clinic"
                  className={`w-full bg-slate-50 border ${formErrors.name ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none`}
                />
                {formErrors.name && <p className="text-[10px] text-rose-600 mt-1">{formErrors.name}</p>}
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Area / Locality *</label>
                <input
                  type="text"
                  required
                  value={areaName}
                  onChange={(e) => setAreaName(e.target.value)}
                  placeholder="e.g. Bandra West, Mumbai"
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none"
                />
              </div>
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Street Address *</label>
              <input
                type="text"
                required
                value={address}
                onChange={(e) => {
                  setAddress(e.target.value);
                  if (formErrors.address) setFormErrors({ ...formErrors, address: '' });
                }}
                placeholder="e.g. Shop 4, Hill Road, Opposite St. Andrews"
                className={`w-full bg-slate-50 border ${formErrors.address ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none`}
              />
              {formErrors.address && <p className="text-[10px] text-rose-600 mt-1">{formErrors.address}</p>}
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <div>
                <label className="block text-slate-700 font-bold mb-1">PIN Code (6-Digit) *</label>
                <input
                  type="text"
                  required
                  maxLength={6}
                  value={pinCode}
                  onChange={(e) => {
                    setPinCode(e.target.value);
                    if (formErrors.pinCode) setFormErrors({ ...formErrors, pinCode: '' });
                  }}
                  placeholder="400050"
                  className={`w-full bg-slate-50 border ${formErrors.pinCode ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none`}
                />
                {formErrors.pinCode && <p className="text-[10px] text-rose-600 mt-1">{formErrors.pinCode}</p>}
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Official Mobile # *</label>
                <input
                  type="tel"
                  required
                  maxLength={10}
                  value={phone}
                  onChange={(e) => {
                    setPhone(e.target.value);
                    if (formErrors.phone) setFormErrors({ ...formErrors, phone: '' });
                  }}
                  placeholder="9820012345"
                  className={`w-full bg-slate-50 border ${formErrors.phone ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none`}
                />
                {formErrors.phone && <p className="text-[10px] text-rose-600 mt-1">{formErrors.phone}</p>}
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Establishment License # *</label>
                <input
                  type="text"
                  required
                  value={licenseNumber}
                  onChange={(e) => {
                    setLicenseNumber(e.target.value);
                    if (formErrors.licenseNumber) setFormErrors({ ...formErrors, licenseNumber: '' });
                  }}
                  placeholder="MH-MUM-CLN-2023-4412"
                  className={`w-full bg-slate-50 border ${formErrors.licenseNumber ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none`}
                />
                {formErrors.licenseNumber && <p className="text-[10px] text-rose-600 mt-1">{formErrors.licenseNumber}</p>}
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-slate-700 font-bold mb-1">OPD Timings</label>
                <input
                  type="text"
                  value={openingHours}
                  onChange={(e) => setOpeningHours(e.target.value)}
                  placeholder="09:00 AM - 01:00 PM, 05:00 PM - 09:00 PM"
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Key Facilities (Comma-separated)</label>
                <input
                  type="text"
                  value={facilities}
                  onChange={(e) => setFacilities(e.target.value)}
                  placeholder="Pharmacy Attached, ECG, Basic Diagnostics, Digital Token Screen"
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                />
              </div>
            </div>

            {/* Document Upload Simulation */}
            <div className="bg-slate-50 border border-dashed border-slate-300 p-4 rounded-2xl text-center space-y-2">
              <UploadCloud className="w-8 h-8 text-[#003d9b] mx-auto" />
              <div>
                <p className="font-bold text-slate-700 text-xs">
                  {uploadedDocName ? uploadedDocName : 'Upload Clinical License / Registration Certificate'}
                </p>
                <p className="text-[10px] text-slate-400">PDF, JPG, PNG (Max 5MB)</p>
              </div>
              <label className="inline-block bg-[#eff4ff] hover:bg-[#dce9ff] text-[#003d9b] font-bold text-xs px-4 py-2 rounded-xl cursor-pointer transition-colors border border-[#d3e4fe]">
                Browse File
                <input
                  type="file"
                  accept=".pdf,.jpg,.jpeg,.png"
                  onChange={handleFileUpload}
                  className="hidden"
                />
              </label>
            </div>

            <div className="flex items-center space-x-3 pt-3">
              <button
                type="submit"
                disabled={isSubmitting}
                className="flex-1 bg-[#003d9b] hover:bg-[#002d73] text-white font-bold py-3 rounded-2xl flex items-center justify-center space-x-2 shadow-md shadow-[#003d9b]/20 cursor-pointer"
              >
                {isSubmitting ? <RotateCw className="w-4 h-4 animate-spin" /> : <Plus className="w-4 h-4" />}
                <span>{isSubmitting ? 'Registering...' : 'Submit Clinic for Verification'}</span>
              </button>
              <button
                type="button"
                onClick={onClose}
                className="bg-slate-100 hover:bg-slate-200 text-slate-700 font-bold px-5 py-3 rounded-2xl cursor-pointer"
              >
                Cancel
              </button>
            </div>
          </form>
        )}
      </div>
    </div>
  );
};
