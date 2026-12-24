import React, { useId, useState } from 'react';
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
import { validation, withDoctorTitle } from '../../utils/validation';
import { DEFAULT_CATEGORIES } from '../../services/categories';
import { specialtyName } from '../../shared/i18n/specialty';
import { useI18n } from '../../shared/i18n/useI18n';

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
  const { t } = useI18n();
  const fieldId = useId();
  const [name, setName] = useState<string>('');
  const [phone, setPhone] = useState<string>('');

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
    if (!nameVal.isValid) errors.name = nameVal.error;

    if (!regNumber.trim() || regNumber.trim().length < 4) {
      errors.regNumber = t('common.validation.registrationRequired');
    }

    const phoneVal = validation.phone(phone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error;
    if (!categoryId) errors.category = t('common.validation.specialtyRequired');
    if (!experienceYears || !validation.isValidExperience(experienceYears).isValid) {
      errors.experience = t('common.validation.experienceRequired');
    }

    if (!consultationFee || Number(consultationFee) < 0) {
      errors.fee = t('common.validation.feeRequired');
    }

    if (website && !validation.url(website).isValid) {
      errors.website = t('clinic.addDoctor.websiteInvalid');
    }
    if (linkedin && !validation.url(linkedin).isValid) {
      errors.linkedin = t('clinic.addDoctor.linkedinInvalid');
    }
    if (youtube && !validation.url(youtube).isValid) {
      errors.youtube = t('clinic.addDoctor.youtubeInvalid');
    }

    if (Object.keys(errors).length > 0) {
      setFormErrors(errors);
      nativeFeedback.warning();
      return;
    }

    setIsSubmitting(true);
    nativeFeedback.tap();
    const specialization = DEFAULT_CATEGORIES.find((category) => category.id === categoryId)?.name ?? '';

    const eduArray = educationText.split('\n').map((s) => s.trim()).filter(Boolean);
    const awardArray = awardsText.split('\n').map((s) => s.trim()).filter(Boolean);
    const langArray = languages.split(',').map((s) => s.trim()).filter(Boolean);

    await dbService.registerDoctor({
      name: withDoctorTitle(name),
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
    setSuccessMsg(t('clinic.addDoctor.done'));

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
          <span>{t('common.action.back')}</span>
        </button>

        <h2 className="text-sm font-extrabold text-[#0b1c30]">
          {t('clinic.addDoctor.title')}
        </h2>

        <span className="text-[10px] font-bold uppercase tracking-wider text-[#003d9b] bg-[#eff4ff] px-2.5 py-1 rounded-full border border-[#d3e4fe]">
          {clinicName}
        </span>
      </div>

      <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-5 sm:p-6 text-[#0b1c30] shadow-xs space-y-4">
        {successMsg ? (
          <div className="text-center py-8 space-y-3">
            <div className="w-16 h-16 rounded-full bg-emerald-50 text-emerald-700 border border-emerald-200 flex items-center justify-center mx-auto">
              <CheckCircle2 className="w-8 h-8" />
            </div>
            <h3 className="text-base font-extrabold text-[#0b1c30]">{successMsg}</h3>
            <p className="text-xs text-slate-600">{t('clinic.addDoctor.returning')}</p>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className="space-y-4 text-xs">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label htmlFor={`${fieldId}-doctorNameRequired`} className="block text-slate-700 font-bold mb-1">{t('common.field.doctorNameRequired')}</label>
                <input
                  id={`${fieldId}-doctorNameRequired`}
                  type="text"
                  required
                  value={name}
                  onChange={(e) => {
                    setName(e.target.value);
                    if (formErrors.name) setFormErrors({ ...formErrors, name: '' });
                  }}
                  className={`w-full bg-slate-50 border ${formErrors.name ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-600 focus-visible:outline-2 focus-visible:outline-primary`}
                />
                {formErrors.name && <p className="text-[10px] text-rose-700 mt-1">{formErrors.name}</p>}
              </div>

              <div>
                <label htmlFor={`${fieldId}-specialty`} className="block text-slate-700 font-bold mb-1">{t('clinic.addDoctor.specialty')}</label>
                <select
                  id={`${fieldId}-specialty`}
                  value={categoryId}
                  onChange={(e) => setCategoryId(e.target.value)}
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
                >
                  <option value="">{t('common.field.chooseSpecialty')}</option>
                  {DEFAULT_CATEGORIES.map((category) => (
                    <option key={category.id} value={category.id}>{specialtyName(category)}</option>
                  ))}
                </select>
                {formErrors.category && <p className="text-sm text-rose-700 mt-1">{formErrors.category}</p>}
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <div>
                <label htmlFor={`${fieldId}-registrationRequired`} className="block text-slate-700 font-bold mb-1">{t('common.field.registrationRequired')}</label>
                <input
                  id={`${fieldId}-registrationRequired`}
                  type="text"
                  required
                  value={regNumber}
                  onChange={(e) => setRegNumber(e.target.value)}
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-600 focus-visible:outline-2 focus-visible:outline-primary"
                />
              </div>

              <div>
                <label htmlFor={`${fieldId}-qualificationsRequired`} className="block text-slate-700 font-bold mb-1">{t('common.field.qualificationsRequired')}</label>
                <input
                  id={`${fieldId}-qualificationsRequired`}
                  type="text"
                  required
                  value={qualification}
                  onChange={(e) => setQualification(e.target.value)}
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
                />
              </div>

              <div>
                <label htmlFor={`${fieldId}-feeRupeesRequired`} className="block text-slate-700 font-bold mb-1">{t('common.field.feeRupeesRequired')}</label>
                <input
                  id={`${fieldId}-feeRupeesRequired`}
                  type="number"
                  min="0"
                  required
                  value={consultationFee}
                  onChange={(e) => setConsultationFee(e.target.value)}
                  className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
                />
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label htmlFor="add-doctor-phone" className="block text-slate-700 font-bold mb-1">{t('clinic.addDoctor.mobile')}</label>
                <input
                  id="add-doctor-phone"
                  type="tel"
                  value={phone}
                  onChange={(e) => setPhone(e.target.value)}
                  className="w-full min-h-12 bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
                />
                {formErrors.phone && <p className="text-sm text-rose-700 mt-1">{formErrors.phone}</p>}
              </div>
              <div>
                <label htmlFor="add-doctor-council" className="block text-slate-700 font-bold mb-1">{t('clinic.addDoctor.council')}</label>
                <input
                  id="add-doctor-council"
                  type="text"
                  value={councilName}
                  onChange={(e) => setCouncilName(e.target.value)}
                  className="w-full min-h-12 bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
                />
              </div>
              <div>
                <label htmlFor="add-doctor-experience" className="block text-slate-700 font-bold mb-1">{t('common.field.experienceRequired')}</label>
                <input
                  id="add-doctor-experience"
                  type="number"
                  min="0"
                  value={experienceYears}
                  onChange={(e) => setExperienceYears(e.target.value)}
                  className="w-full min-h-12 bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
                />
                {formErrors.experience && <p className="text-sm text-rose-700 mt-1">{formErrors.experience}</p>}
              </div>
              <div>
                <label htmlFor="add-doctor-languages" className="block text-slate-700 font-bold mb-1">{t('common.field.languagesComma')}</label>
                <input
                  id="add-doctor-languages"
                  type="text"
                  value={languages}
                  onChange={(e) => setLanguages(e.target.value)}
                  className="w-full min-h-12 bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl px-3.5 py-2.5 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
                />
              </div>
            </div>

            <div>
              <label htmlFor={`${fieldId}-bio`} className="block text-slate-700 font-bold mb-1">{t('common.field.bio')}</label>
              <textarea
                id={`${fieldId}-bio`}
                rows={2}
                value={bio}
                onChange={(e) => setBio(e.target.value)}
                className="w-full bg-slate-50 border border-slate-200 focus:border-[#003d9b] rounded-xl p-3 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
              />
            </div>

            {/* Links */}
            <div className="border-t border-slate-200 pt-3 space-y-3">
              <span className="text-xs font-bold text-[#0b1c30] block">{t('clinic.addDoctor.links')}</span>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <input
                  type="url"
                  value={website}
                  onChange={(e) => setWebsite(e.target.value)}
                  placeholder={t('clinic.addDoctor.websiteHint')}
                  className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3.5 py-2 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
                />
                <input
                  type="url"
                  value={linkedin}
                  onChange={(e) => setLinkedin(e.target.value)}
                  placeholder={t('clinic.addDoctor.linkedinHint')}
                  className="w-full bg-slate-50 border border-slate-200 rounded-xl px-3.5 py-2 text-slate-800 focus-visible:outline-2 focus-visible:outline-primary"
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
                <span>{isSubmitting ? t('clinic.addDoctor.saving') : t('clinic.desk.addDoctor')}</span>
              </button>
              <button
                type="button"
                onClick={onClose}
                className="bg-slate-100 hover:bg-slate-200 text-slate-700 font-bold px-5 py-3 rounded-2xl cursor-pointer"
              >
                {t('common.action.cancel')}
              </button>
            </div>
          </form>
        )}
      </div>
    </div>
  );
};
