import { Router, Request, Response } from 'express';
import { dbService } from '../../services/db';

export const slotsRouter = Router();

// GET slots by doctor or date
slotsRouter.get('/', async (req: Request, res: Response): Promise<void> => {
  try {
    const { doctorId } = req.query;
    if (!doctorId || typeof doctorId !== 'string') {
      res.status(400).json({ success: false, error: 'Query parameter doctorId is required.' });
      return;
    }

    const slots = await dbService.getSlotsByDoctor(doctorId);
    res.status(200).json({ success: true, count: slots.length, data: slots });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch slots' });
  }
});

// POST hold a slot (Atomic Hold with Mutex)
slotsRouter.post('/hold', async (req: Request, res: Response): Promise<void> => {
  try {
    const { slotId, ttlSeconds } = req.body;
    if (!slotId) {
      res.status(400).json({ success: false, error: 'slotId is required.' });
      return;
    }

    const result = await dbService.holdSlot(slotId, ttlSeconds || 300);
    if (!result.success) {
      res.status(409).json({ success: false, error: result.error });
      return;
    }

    res.status(200).json({
      success: true,
      holdToken: result.holdToken,
      expiresAt: result.expiresAt,
      message: 'Slot held successfully for checkout.',
    });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Slot hold failed' });
  }
});

// POST release held slot
slotsRouter.post('/release', async (req: Request, res: Response): Promise<void> => {
  try {
    const { slotId, holdToken } = req.body;
    if (!slotId) {
      res.status(400).json({ success: false, error: 'slotId is required.' });
      return;
    }

    await dbService.releaseSlot(slotId, holdToken);
    res.status(200).json({ success: true, message: 'Slot released successfully.' });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to release slot' });
  }
});
