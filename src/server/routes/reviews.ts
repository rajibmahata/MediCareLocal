import { Router, Request, Response } from 'express';
import { dbService } from '../../services/db';
import { validation } from '../../utils/validation';

export const reviewsRouter = Router();

// GET reviews by doctor ID
reviewsRouter.get('/', async (req: Request, res: Response): Promise<void> => {
  try {
    const { doctorId, includeHidden } = req.query;
    if (!doctorId || typeof doctorId !== 'string') {
      res.status(400).json({ success: false, error: 'Query parameter doctorId is required.' });
      return;
    }

    const reviews = await dbService.getReviewsByDoctor(doctorId, includeHidden === 'true');
    res.status(200).json({ success: true, count: reviews.length, data: reviews });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch reviews' });
  }
});

// POST submit new verified review
reviewsRouter.post('/', async (req: Request, res: Response): Promise<void> => {
  try {
    const { bookingId, doctorId, clinicId, patientName, rating, text } = req.body;

    if (!bookingId || !doctorId || !clinicId) {
      res.status(400).json({
        success: false,
        error: 'bookingId, doctorId, and clinicId are required to submit review.',
      });
      return;
    }

    const reviewVal = validation.isValidReview(Number(rating), text || '');
    if (!reviewVal.isValid) {
      res.status(400).json({ success: false, error: reviewVal.error || 'Invalid review.' });
      return;
    }

    const review = await dbService.submitReview({
      bookingId,
      doctorId,
      clinicId,
      patientName: patientName?.trim() || 'Verified Patient',
      rating: Number(rating),
      text: text.trim(),
    });

    res.status(201).json({
      success: true,
      message: 'Review submitted and published successfully.',
      data: review,
    });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to submit review' });
  }
});

// PATCH toggle hide review (enforcing 10-hide quota cap for doctors)
reviewsRouter.patch('/:id/toggle-hide', async (req: Request, res: Response): Promise<void> => {
  try {
    const { doctorId, reason } = req.body;
    if (!doctorId) {
      res.status(400).json({ success: false, error: 'doctorId is required for review moderation.' });
      return;
    }

    const result = await dbService.toggleHideReview(req.params.id, doctorId, reason);
    if (!result.success) {
      res.status(403).json({
        success: false,
        error: result.error || 'Moderation quota exceeded or review not found',
        currentHiddenCount: result.currentHiddenCount,
        maxAllowed: result.maxAllowed,
      });
      return;
    }

    res.status(200).json({
      success: true,
      data: result.review,
      currentHiddenCount: result.currentHiddenCount,
      maxAllowed: result.maxAllowed,
    });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to moderate review' });
  }
});
