import { Router, Request, Response } from 'express';
import { dbService } from '../../services/db';

export const doctorsRouter = Router();

// GET all doctors with filtering
doctorsRouter.get('/', async (req: Request, res: Response): Promise<void> => {
  try {
    const { categoryId, clinicId, search } = req.query;
    let doctors = await dbService.getDoctors();

    if (categoryId && typeof categoryId === 'string') {
      doctors = doctors.filter((d) => d.categoryId === categoryId);
    }
    if (clinicId && typeof clinicId === 'string') {
      doctors = doctors.filter((d) => d.associatedClinicIds.includes(clinicId));
    }
    if (search && typeof search === 'string') {
      const q = search.toLowerCase();
      doctors = doctors.filter(
        (d) =>
          d.name.toLowerCase().includes(q) ||
          d.specialization.toLowerCase().includes(q) ||
          d.qualification.toLowerCase().includes(q)
      );
    }

    res.status(200).json({ success: true, count: doctors.length, data: doctors });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch doctors' });
  }
});

// GET single doctor by ID
doctorsRouter.get('/:id', async (req: Request, res: Response): Promise<void> => {
  try {
    const doctor = await dbService.getDoctorById(req.params.id);
    if (!doctor) {
      res.status(404).json({ success: false, error: 'Doctor not found' });
      return;
    }
    const reviews = await dbService.getReviewsByDoctor(doctor.id, true);
    const slots = await dbService.getSlotsByDoctor(doctor.id);
    res.status(200).json({
      success: true,
      data: {
        ...doctor,
        reviews,
        slots,
      },
    });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch doctor profile' });
  }
});
