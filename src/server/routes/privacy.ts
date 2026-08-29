import { Router, Request, Response } from 'express';
import { dbService } from '../../services/db';
import { validation } from '../../utils/validation';

export const privacyRouter = Router();

// GET DPDP Act 2025 Data Export
privacyRouter.get('/export', async (req: Request, res: Response): Promise<void> => {
  try {
    const { phone } = req.query;
    if (!phone || typeof phone !== 'string') {
      res.status(400).json({ success: false, error: 'Query parameter phone is required for DPDP export.' });
      return;
    }

    const phoneVal = validation.isValidIndianMobile(phone);
    if (!phoneVal.isValid) {
      res.status(400).json({ success: false, error: phoneVal.error || 'Invalid mobile number.' });
      return;
    }

    const exportData = await dbService.exportAllUserData(phone.trim());
    res.status(200).json({
      success: true,
      message: 'DPDP Data package generated successfully in standardized portable format.',
      data: exportData,
    });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Data export failed' });
  }
});

// POST DPDP Act 2025 Right to Erasure (Pseudonymization of records)
privacyRouter.post('/erase', async (req: Request, res: Response): Promise<void> => {
  try {
    const { phone } = req.body;
    if (!phone) {
      res.status(400).json({ success: false, error: 'Phone number is required for erasure request.' });
      return;
    }

    const phoneVal = validation.isValidIndianMobile(phone);
    if (!phoneVal.isValid) {
      res.status(400).json({ success: false, error: phoneVal.error || 'Invalid mobile number.' });
      return;
    }

    const result = await dbService.eraseUserData(phone.trim());
    res.status(200).json({
      success: true,
      message: 'User data pseudonymized and erased successfully per DPDP Act Section 12.',
      result,
    });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Erasure request failed' });
  }
});

// GET Audit Logs (Platform Governance)
privacyRouter.get('/audit-logs', async (req: Request, res: Response): Promise<void> => {
  try {
    const logs = await dbService.getAuditLogs();
    res.status(200).json({
      success: true,
      count: logs.length,
      data: logs,
    });
  } catch (err: any) {
    res.status(500).json({ success: false, error: err.message || 'Failed to fetch audit logs' });
  }
});
