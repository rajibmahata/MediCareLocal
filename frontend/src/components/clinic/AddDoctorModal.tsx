import React, { useState } from 'react';
import { 
  X, 
  ArrowLeft,
  Stethoscope, 
  FileText, 
  CheckCircle2, 
  RotateCw, 
  UploadCloud, 
  DollarSign, 
  Plus, 
  Globe, 
  AlertCircle, 
  Linkedin, 
  Youtube, 
  GraduationCap, 
  Award 
} from 'lucide-react';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';

interface AddDoctorModalProps {
  isOpen?: boolean;
  onClose: () => void;
  clinicId: string;
  clinicName: string;
  onSuccess: () => void;
}

export const AddDoctorModal: React.FC<AddDoctorModalProps> = ({
  isOpen = true,
  onClose,
  clinicId,
  clinicName,
  onSuccess,
}) => {
  const [name, setName] = useState<string>('');
  const [phone, setPhone] = useState<string>('');
  const [specialization, setSpecialization] = useState<string>('');
  const [categoryId, setCategoryId] = useState<string>('');
  const [regNumber, setRegNumber] = useState<string>('');
  const [councilName, setCouncilName] = useState<string>('');
  const [experienceYears, setExperienceYears] = useState<string>('');
  const [qualification, setQualification] = useState<string>('');
  const [consultationFee, setConsultationFee] = useState<string>('');
  const [languages, setLanguages] = useState<string>('');
  const [bio, setBio] = useState<string>('');
  
  // Optional links & credentials
  const [website, setWebsite] = useState<string>('');
  const [linkedin, setLinkedin] = useState<string>('');
  const [youtube, setYoutube] = useState<string>('');
  const [educationText, setEducationText] = useState<string>('');
  const [awardsText, setAwardsText] = useState<string>('');

  const [formErrors, setFormErrors] = useState<Record<string, string>>({});
  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);
  const [successMsg, setSuccessMsg] = useState<string | null>(null);

  if (isOpen === false) return null;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const errors: Record<string, string> = {};

    const nameVal = validation.name(name);
    if (!nameVal.isValid) errors.name = nameVal.error || 'Enter a valid doctor name';

    if (!regNumber.trim() || regNumber.trim().length < 4) {
      errors.regNumber = 'Medical registration number is required (min 4 characters)';
    }

    const phoneVal = validation.phone(phone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error || 'Enter a valid 10-digit mobile number';
    if (!categoryId) errors.category = 'Choose a specialty';
    if (!experienceYears || !validation.isValidExperience(experienceYears).isValid) {
      errors.experience = 'Enter the years of experience';
    }

    if (!consultationFee || Number(consultationFee) < 0) {
      errors.fee = 'Enter the consultation fee';
    }

    if (website && !validation.url(website).isValid) {
      errors.website = 'Enter a valid website URL (http/https)';
    }
    if (linkedin && !validation.url(linkedin).isValid) {
      errors.linkedin = 'Enter a valid LinkedIn URL';
    }
    if (youtube && !validation.url(youtube).isValid) {
      errors.youtube = 'Enter a valid YouTube URL';
    }

    if (Object.keys(errors).length > 0) {
      setFormErrors(errors);
      nativeFeedback.warning();
      return;
    }

    setIsSubmitting(true);
    nativeFeedback.tap();

    const eduArray = educationText.split('\n').map((s) => s.trim()).filter(Boolean);
    const awardArray = awardsText.split('\n').map((s) => s.trim()).filter(Boolean);
    const langArray = languages.split(',').map((s) => s.trim()).filter(Boolean);

    await dbService.registerDoctor({
      name: name.startsWith('Dr.') ? name.trim() : `Dr. ${name.trim()}`,
      categoryId,
      categoryName: specialization,
      qualification: qualification.trim(),
      specialization: `${specialization} • ${qualification.trim()}`,
      experienceYears: Number(experienceYears),
      registrationNumber: councilName.trim() ? `${regNumber.trim()} (${councilName.trim()})` : regNumber.trim(),
      contactNumber: phone.trim(),
      verificationStatus: 'verified',
      consultationFee: Number(consultationFee),
      rating: 0,
      reviewCount: 0,
      hiddenReviewCount: 0,
      associatedClinicIds: [clinicId],
      bio: bio.trim(),
      languages: langArray,
      socialLinks: {
        website: website.trim() || undefined,
        linkedin: linkedin.trim() || undefined,
        youtube: youtube.trim() || undefined,
      },
      education: eduArray,
      awards: awardArray,
    });

    setIsSubmitting(false);
    nativeFeedback.success();
    setSuccessMsg('Doctor successfully onboarded and linked to chamber schedule!');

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
          Add Consultant Doctor
        </h2>

        <span className="text-[10px] font-bold uppercase tracking-wider text-[#003d9b] bg-[#eff4ff] px-2.5 py-1 rounded-full border border-[#d3e4fe]">
          {clinicName}
        </span>
      </div>

      <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-5 sm:p-6 text-[#0b1c30] shadow-xs space-y-4">
        {successMsg ? (
          <div className="text-center py-8 space-y-3">
            <div className="w-16 h-16 rounded-full bg-emerald-50 text-emerald-600 border border-emerald-200 flex items-center justify-center mx-auto">
              <CheckCircle2 className="w-8 h-8" />
            </div>
            <h3 className="text-base font-extrabold text-[#0b1c30]">{successMsg}</h3>
            <p className="text-xs text-slate-500">Redirecting to clinic roster...</p>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className="space-y-4 text-xs">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-slate-700 font-bold mb-1">Doctor Full Name *</label>
                <input
                  type="text"
                  required
                  value={name}
                  onChange={(e) => {
                    setName(e.target.value);
                    if (formErrors.name) setFormErrors({ ...formErrors, name: '' });
                  }}
                  className={`w-full bg-slate-50 border ${formErrors.name ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none`}
                />
                {formErrors.name && <p className="text-[10px] text-rose-600 mt-1">{formErrors.name}</p>}
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Specialty &bull; Category *</label>
                <select
                  value={categoryId}
                  onChange={(e) => {
                    setCategoryId(e.target.value);
                    const names: Record<string, string> = {
                      'cat-gp': 'General Physician',
                      'cat-ped': 'Pediatrician',
                      'cat-cardio': 'Cardiologist',
                      'cat-ortho': 'Orthopedic Surgeon',
                      'cat-gyn': 'Gynecologist',
                      'cat-dent': 'Dentist',
                      'cat-derm': 'Dermatologist',
                    };
                    setSpecialization(names[e.target.value] ?? '');
                  }}
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                >
                  <option value="">Choose a specialty</option>
                  <option value="cat-gp">General Physician</option>
                  <option value="cat-ped">Pediatrician</option>
                  <option value="cat-cardio">Cardiologist</option>
                  <option value="cat-ortho">Orthopedic Surgeon</option>
                  <option value="cat-gyn">Gynecologist</option>
                  <option value="cat-dent">Dentist</option>
                  <option value="cat-derm">Dermatologist</option>
                </select>
                {formErrors.category && <p className="text-sm text-rose-700 mt-1">{formErrors.category}</p>}
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <div>
                <label className="block text-slate-700 font-bold mb-1">Medical Reg # *</label>
                <input
                  type="text"
                  required
                  value={regNumber}
                  onChange={(e) => setRegNumber(e.target.value)}
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">Qualifications *</label>
                <input
                  type="text"
                  required
                  value={qualification}
                  onChange={(e) => setQualification(e.target.value)}
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-slate-700 font-bold mb-1">OPD Fee (₹) *</label>
                <input
                  type="number"
                  min="0"
                  required
                  value={consultationFee}
                  onChange={(e) => setConsultationFee(e.target.value)}
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                />
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label htmlFor="add-doctor-phone" className="block text-slate-700 font-bold mb-1">Doctor mobile number *</label>
                <input
                  id="add-doctor-phone"
                  type="tel"
                  value={phone}
                  onChange={(e) => setPhone(e.target.value)}
                  className="w-full min-h-12 bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                />
                {formErrors.phone && <p className="text-sm text-rose-700 mt-1">{formErrors.phone}</p>}
              </div>
              <div>
                <label htmlFor="add-doctor-council" className="block text-slate-700 font-bold mb-1">Medical council</label>
                <input
                  id="add-doctor-council"
                  type="text"
                  value={councilName}
                  onChange={(e) => setCouncilName(e.target.value)}
                  className="w-full min-h-12 bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                />
              </div>
              <div>
                <label htmlFor="add-doctor-experience" className="block text-slate-700 font-bold mb-1">Years of experience *</label>
                <input
                  id="add-doctor-experience"
                  type="number"
                  min="0"
                  value={experienceYears}
                  onChange={(e) => setExperienceYears(e.target.value)}
                  className="w-full min-h-12 bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                />
                {formErrors.experience && <p className="text-sm text-rose-700 mt-1">{formErrors.experience}</p>}
              </div>
              <div>
                <label htmlFor="add-doctor-languages" className="block text-slate-700 font-bold mb-1">Languages, separated by commas</label>
                <input
                  id="add-doctor-languages"
                  type="text"
                  value={languages}
                  onChange={(e) => setLanguages(e.target.value)}
                  className="w-full min-h-12 bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus:outline-none"
                />
              </div>
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">Short Clinical Bio</label>
              <textarea
                rows={2}
                value={bio}
                onChange={(e) => setBio(e.target.value)}
                className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl p-3 text-slate-800 focus:outline-none"
              />
            </div>

            {/* Links */}
            <div className="border-t border-slate-200 pt-3 space-y-3">
              <span className="text-xs font-bold text-[#0b1c30] block">Online &amp; Professional Links (Optional)</span>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <input
                  type="url"
                  value={website}
                  onChange={(e) => setWebsite(e.target.value)}
                  placeholder="Doctor Website URL (https://...)"
                  className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3.5 py-2 text-slate-800 focus:outline-none"
                />
                <input
                  type="url"
                  value={linkedin}
                  onChange={(e) => setLinkedin(e.target.value)}
                  placeholder="LinkedIn Profile URL"
                  className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3.5 py-2 text-slate-800 focus:outline-none"
                />
              </div>
            </div>

            <div className="flex items-center space-x-3 pt-3">
              <button
                type="submit"
                disabled={isSubmitting}
                className="flex-1 bg-[#003d9b] hover:bg-[#002d73] text-white font-bold py-3 rounded-2xl flex items-center justify-center space-x-2 shadow-md shadow-[#003d9b]/20 cursor-pointer"
              >
                {isSubmitting ? <RotateCw className="w-4 h-4 animate-spin" /> : <Plus className="w-4 h-4" />}
                <span>{isSubmitting ? 'Registering...' : 'Add Doctor to Roster'}</span>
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
