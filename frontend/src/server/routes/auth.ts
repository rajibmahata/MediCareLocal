import { Router, Request, Response } from 'express';
import { authService } from '../../services/authService';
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

  // Simulated instant OTP send (sandbox test code: 123456)
  res.status(200).json({
    success: true,
    message: 'OTP sent to mobile number',
    phone: phone.trim(),
    testOtp: '123456',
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

  if (otp !== '123456' && otp !== '999999') {
    res.status(401).json({ success: false, error: 'Invalid or expired OTP. Use test OTP: 123456' });
    return;
  }

  const cleaned = phone.replace(/\D/g, '');
  const existingUser = authService.getAllUsers().find(
    (u) => u.role === 'patient' && (u.phone.replace(/\D/g, '') === cleaned || (cleaned.length >= 10 && u.phone.includes(cleaned.slice(-10))))
  );

  if (existingUser) {
    authService.switchProfile(existingUser);
    res.status(200).json({
      success: true,
      user: existingUser,
      isNewUser: false,
    });
    return;
  }

  // Provision new user
  const newUser = authService.registerCustomer({
    name: name?.trim() || `Patient ${phone.slice(-4)}`,
    phone: phone.trim(),
    email: `${phone.trim()}@patient.carelocal.in`,
  });

  res.status(201).json({
    success: true,
    user: newUser,
    isNewUser: true,
  });
});

// 3. Doctor Login
authRouter.post('/doctor/login', (req: Request, res: Response): void => {
  const { phone, regNumber } = req.body;
  if (!phone || !regNumber) {
    res.status(400).json({ success: false, error: 'Phone number and Medical Registration Number are required.' });
    return;
  }

  const result = authService.loginDoctor(phone, regNumber);
  if (!result.success) {
    res.status(401).json({ success: false, error: result.error || 'Authentication failed' });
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
    name: name?.trim() || 'Dr. Practitioner',
    phone: phone.trim(),
    email: email?.trim() || `${phone.trim()}@doctor.carelocal.in`,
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
  const { phone, clinicNumber } = req.body;
  if (!phone) {
    res.status(400).json({ success: false, error: 'Clinic contact number is required.' });
    return;
  }

  const result = authService.loginClinic(phone);
  if (!result.success) {
    res.status(401).json({ success: false, error: result.error || 'Authentication failed' });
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
    name: name.trim(),
    phone: phone?.trim() || '08025531001',
    email: email?.trim() || `desk@${name.toLowerCase().replace(/[^a-z0-9]/g, '')}.com`,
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
  const { mfaCode } = req.body;
  if (!mfaCode) {
    res.status(400).json({ success: false, error: '6-digit TOTP MFA code is required.' });
    return;
  }

  const result = authService.loginAdmin(mfaCode);
  if (!result.success) {
    res.status(401).json({ success: false, error: result.error || 'Invalid MFA code' });
    return;
  }

  res.status(200).json({ success: true, user: result.user });
});
