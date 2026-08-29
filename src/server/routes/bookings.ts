import { Router, Request, Response } from 'express';
import { dbService } from '../../services/db';
import { validation } from '../../utils/validation';

export const bookingsRouter = Router();

// GET bookings by patient phone or clinic/doctor
bookingsRouter.get('/', async (req: Request, res: Response): Promise<void> => {
  try {
    const { phone, doctorId, clinicId } = req.query;

    if (phone && typeof phone === 'string') {
      const bookings = await dbService.getBookingsByPatient(phone);
      res.status(200).json({ success: true, count: bookings.length, data: bookings });
      return;
    }

    if (doctorId && typeof doctorId === 'string') {
      const bookings = await dbService.getBookingsByDoctor(doctorId);
      res.status(200).json({ success: true, count: bookings.length, data: bookings });
      return;
    }

    if (clinicId && typeof clinicId === 'string') {
      const bookings = await dbService.getBookingsByClinic(clinicId);
      res.status(200).json({ success: true, count: bookings.length, data: bookings });
      return;
    }

    const all = await dbService.getBookings();
    res.status(200).json({ success: true, count: all.length, data: all });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch bookings' });
  }
});

// GET single booking by ID
bookingsRouter.get('/:id', async (req: Request, res: Response): Promise<void> => {
  try {
    const booking = await dbService.getBookingById(req.params.id);
    if (!booking) {
      res.status(404).json({ success: false, error: 'Booking not found' });
      return;
    }
    res.status(200).json({ success: true, data: booking });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch booking' });
  }
});

// POST confirm appointment booking
bookingsRouter.post('/', async (req: Request, res: Response): Promise<void> => {
  try {
    const { slotId, holdToken, patientName, patientPhone, patientEmail, notes, age, gender } = req.body;

    if (!slotId || !holdToken) {
      res.status(400).json({ success: false, error: 'slotId and holdToken are required to confirm booking.' });
      return;
    }

    const nameVal = validation.isValidName(patientName || '');
    if (!nameVal.isValid) {
      res.status(400).json({ success: false, error: nameVal.error || 'Invalid name.' });
      return;
    }

    const phoneVal = validation.isValidIndianMobile(patientPhone || '');
    if (!phoneVal.isValid) {
      res.status(400).json({ success: false, error: phoneVal.error || 'Invalid mobile number.' });
      return;
    }

    const result = await dbService.confirmBooking({
      slotId,
      holdToken,
      patientName: patientName.trim(),
      patientPhone: patientPhone.trim(),
      patientEmail: patientEmail?.trim(),
      notes: notes?.trim(),
      age: Number(age) || undefined,
      gender,
    });

    if (!result.success) {
      res.status(409).json({ success: false, error: result.error });
      return;
    }

    res.status(201).json({
      success: true,
      message: 'OPD Appointment confirmed successfully.',
      booking: result.booking,
    });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Booking confirmation failed' });
  }
});

// PATCH update booking status (waiting -> in_progress -> done -> cancelled)
bookingsRouter.patch('/:id/status', async (req: Request, res: Response): Promise<void> => {
  try {
    const { status, operatorName } = req.body;
    if (!['waiting', 'in_progress', 'done', 'cancelled', 'no_show'].includes(status)) {
      res.status(400).json({
        success: false,
        error: 'Invalid status. Must be one of: waiting, in_progress, done, cancelled, no_show',
      });
      return;
    }

    const updated = await dbService.updateBookingStatus(req.params.id, status, operatorName || 'Desk Operator');
    if (!updated) {
      res.status(404).json({ success: false, error: 'Booking not found' });
      return;
    }

    res.status(200).json({ success: true, data: updated });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to update booking status' });
  }
});
