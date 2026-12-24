import { Router, Request, Response } from 'express';
import { authService } from '../../services/authService';
import { isCodeCorrect } from '../../services/verification';
import { validation } from '../../utils/validation';

export const authRouter = Router();

// 1. Patient OTP Send / Request
const handleOtpSend = (req: Request, res: Response): void => {
  const { phone } = req.body;
  const phoneValidation = validation.isValidIndianMobile(phone || '');
  if (!phoneValidation.isValid) {
    res.status(400).json({ success: false, error: phoneValidation.error || 'Invalid mobile number.' });
    return;
  }

  // Nothing is sent. The demo code is shown only in the demo bar of the app.
  res.status(200).json({
    success: true,
    message: 'Demo: no message is sent',
    phone: phone.trim(),
    expiresInSeconds: 300,
  });
};

authRouter.post('/otp/send', handleOtpSend);
authRouter.post('/otp/request', handleOtpSend);

// 2. Patient OTP Verify & Login/Register
authRouter.post('/otp/verify', (req: Request, res: Response): void => {
  const { phone, otp, name } = req.body;
  const phoneValidation = validation.isValidIndianMobile(phone || '');
  if (!phoneValidation.isValid) {
    res.status(400).json({ success: false, error: phoneValidation.error || 'Invalid mobile number.' });
    return;
  }

  if (typeof otp !== 'string' || !isCodeCorrect(otp)) {
    res.status(401).json({ success: false, error: 'The code is wrong or has expired.' });
    return;
  }

  const existing = authService.loginCustomer(phone, otp);
  if (existing.success) {
    res.status(200).json({ success: true, user: existing.user, isNewUser: false });
    return;
  }

  const nameVal = validation.isValidName(name || '');
  if (!nameVal.isValid) {
    res.status(400).json({ success: false, error: nameVal.error });
    return;
  }

  res.status(201).json({ success: true, user: authService.registerCustomer({ name, phone }), isNewUser: true });
});

// 3. Doctor Login
authRouter.post('/doctor/login', (req: Request, res: Response): void => {
  const { phone, regNumber, otp } = req.body;
  if (!phone || !regNumber) {
    res.status(400).json({ success: false, error: 'Phone number and Medical Registration Number are required.' });
    return;
  }

  const result = authService.loginDoctor(phone, regNumber, String(otp ?? ''));
  if (!result.success) {
    res.status(401).json({ success: false, error: 'Sign-in failed' });
    return;
  }

  res.status(200).json({ success: true, user: result.user });
});

// 4. Doctor Register
authRouter.post('/doctor/register', (req: Request, res: Response): void => {
  const {
    name,
    phone,
    email,
    regNumber,
    qualification,
    specialization,
    experienceYears,
    consultationFee,
    languages,
    associatedClinicId,
  } = req.body;

  const phoneVal = validation.isValidIndianMobile(phone || '');
  if (!phoneVal.isValid) {
    res.status(400).json({ success: false, error: phoneVal.error || 'Invalid mobile number.' });
    return;
  }

  const regVal = validation.isValidRegistrationNumber(regNumber || '');
  if (!regVal.isValid) {
    res.status(400).json({ success: false, error: regVal.error || 'Invalid medical registration number.' });
    return;
  }

  const feeVal = validation.isValidFee(consultationFee);
  if (!feeVal.isValid) {
    res.status(400).json({ success: false, error: feeVal.error || 'Invalid consultation fee.' });
    return;
  }

  const doctor = authService.registerDoctorUser({
    id: `doc-${Date.now()}`,
    name: name?.trim() || 'Dr. Practitioner',
    phone: phone.trim(),
    email: email?.trim() || '',
    regNumber: regNumber.trim(),
    qualification: qualification?.trim() || 'MBBS',
    specialization: specialization?.trim() || 'General Physician',
    experienceYears: Number(experienceYears) || 5,
    consultationFee: Number(consultationFee) || 500,
    languages: Array.isArray(languages) ? languages : ['English', 'Hindi'],
    associatedClinicId: associatedClinicId || 'cln-001',
  });

  res.status(201).json({ success: true, user: doctor });
});

// 5. Clinic Login
authRouter.post('/clinic/login', (req: Request, res: Response): void => {
  const { phone, otp } = req.body;
  if (!phone) {
    res.status(400).json({ success: false, error: 'Clinic contact number is required.' });
    return;
  }

  const result = authService.loginClinic(phone, String(otp ?? ''));
  if (!result.success) {
    res.status(401).json({ success: false, error: 'Sign-in failed' });
    return;
  }

  res.status(200).json({ success: true, user: result.user });
});

// 6. Clinic Register
authRouter.post('/clinic/register', (req: Request, res: Response): void => {
  const {
    name,
    phone,
    email,
    clinicRegistrationNumber,
    address,
    pinCode,
    facilities,
    openingHours,
    chamberCount,
  } = req.body;

  if (!name || name.trim().length < 3) {
    res.status(400).json({ success: false, error: 'Clinic name must be at least 3 characters.' });
    return;
  }

  const pinVal = validation.isValidPinCode(pinCode || '');
  if (!pinVal.isValid) {
    res.status(400).json({ success: false, error: pinVal.error || 'Invalid PIN code.' });
    return;
  }

  const clinic = authService.registerClinicUser({
    id: `cln-${Date.now()}`,
    name: name.trim(),
    phone: phone?.trim() || '',
    email: email?.trim() || '',
    clinicRegistrationNumber: clinicRegistrationNumber?.trim() || `CEA/KA/BLR/${Date.now().toString().slice(-4)}`,
    address: address?.trim() || 'Main Road',
    pinCode: pinCode.trim(),
    facilities: Array.isArray(facilities) ? facilities : ['OPD', 'Pharmacy'],
    openingHours: openingHours?.trim() || '08:00 AM - 09:00 PM',
    chamberCount: Number(chamberCount) || 4,
  });

  res.status(201).json({ success: true, user: clinic });
});

// 7. Admin MFA Login
authRouter.post('/admin/mfa', (req: Request, res: Response): void => {
  const { username, mfaCode } = req.body;
  if (!username || !mfaCode) {
    res.status(400).json({ success: false, error: 'Username and 6-digit code are required.' });
    return;
  }

  const result = authService.loginAdmin(username, String(mfaCode));
  if (!result.success) {
    res.status(401).json({ success: false, error: 'Sign-in failed' });
    return;
  }

  res.status(200).json({ success: true, user: result.user });
});
