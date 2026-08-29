import { Router, Request, Response } from 'express';
import { dbService } from '../../services/db';

export const clinicsRouter = Router();

// GET all approved clinics with optional filtering
clinicsRouter.get('/', async (req: Request, res: Response): Promise<void> => {
  try {
    const { includePending, city, facility } = req.query;
    const clinics = includePending === 'true' 
      ? await dbService.getClinics()
      : await dbService.getApprovedClinics();

    let filtered = clinics;
    if (city && typeof city === 'string') {
      const q = city.toLowerCase();
      filtered = filtered.filter((c) => 
        (c.area && c.area.toLowerCase().includes(q)) || 
        (c.address && c.address.toLowerCase().includes(q))
      );
    }
    if (facility && typeof facility === 'string') {
      const fq = facility.toLowerCase();
      filtered = filtered.filter((c) => c.facilities && c.facilities.some((f) => f.toLowerCase().includes(fq)));
    }

    res.status(200).json({ success: true, count: filtered.length, data: filtered });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch clinics' });
  }
});

// GET single clinic by ID
clinicsRouter.get('/:id', async (req: Request, res: Response): Promise<void> => {
  try {
    const clinic = await dbService.getClinicById(req.params.id);
    if (!clinic) {
      res.status(404).json({ success: false, error: 'Clinic not found' });
      return;
    }
    const doctors = await dbService.getDoctorsByClinic(clinic.id);
    res.status(200).json({ success: true, data: { ...clinic, doctors } });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch clinic' });
  }
});

// POST register new clinic
clinicsRouter.post('/', async (req: Request, res: Response): Promise<void> => {
  try {
    const {
      name,
      address,
      pinCode,
      areaName,
      city,
      state,
      phone,
      facilities,
      openingHours,
      operatingDays,
      licenseNumber,
      latitude,
      longitude,
    } = req.body;

    if (!name || !address || !pinCode || !phone) {
      res.status(400).json({ success: false, error: 'Missing required clinic fields: name, address, pinCode, phone.' });
      return;
    }

    const newClinic = await dbService.createClinic({
      name: name.trim(),
      address: address.trim(),
      pinCode: pinCode.trim(),
      areaName: areaName?.trim() || 'Central',
      city: city?.trim() || 'Bengaluru',
      state: state?.trim() || 'Karnataka',
      phone: phone.trim(),
      facilities: Array.isArray(facilities) ? facilities : ['OPD', 'Pharmacy'],
      openingHours: openingHours?.trim() || '08:00 AM - 09:00 PM',
      operatingDays: Array.isArray(operatingDays) ? operatingDays : ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'],
      licenseNumber: licenseNumber?.trim() || `CEA/REG/${Date.now().toString().slice(-4)}`,
      latitude: Number(latitude) || 12.9716,
      longitude: Number(longitude) || 77.5946,
    });

    res.status(201).json({ success: true, data: newClinic });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to create clinic' });
  }
});

// PATCH approve clinic (admin only)
clinicsRouter.patch('/:id/approve', async (req: Request, res: Response): Promise<void> => {
  try {
    const { approvedBy } = req.body;
    const updated = await dbService.approveClinic(req.params.id, approvedBy || 'RootAdmin');
    if (!updated) {
      res.status(404).json({ success: false, error: 'Clinic not found or could not be approved.' });
      return;
    }
    res.status(200).json({ success: true, data: updated });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to approve clinic' });
  }
});
