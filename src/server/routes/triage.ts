import { Router, Request, Response } from 'express';
import { triageSymptomsOffline } from '../../services/aiTriage';

export const triageRouter = Router();

const handleTriage = (req: Request, res: Response): void => {
  const { symptoms, query } = req.body;
  const text = symptoms || query;

  if (!text || typeof text !== 'string' || text.trim().length < 3) {
    res.status(400).json({
      success: false,
      error: 'Please provide symptoms with at least 3 characters for clinical triage.',
    });
    return;
  }

  const triageResult = triageSymptomsOffline(text.trim());
  res.status(200).json({
    success: true,
    data: triageResult,
  });
};

triageRouter.post('/', handleTriage);
triageRouter.post('/assess', handleTriage);
