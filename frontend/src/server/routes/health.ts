import { Router } from 'express';
import { APP_NAME } from '../../config';

export const healthRouter = Router();

healthRouter.get('/', (req, res) => {
  res.status(200).json({
    status: 'ok',
    service: `${APP_NAME} API`,
    version: '2.1.0',
    timestamp: new Date().toISOString(),
    compliance: {
      dpdpAct: '2025-Compliant',
      medicalEstablishmentAct: 'CEA-Verified',
      nmcCode: 'NMC-Practitioner-Standard',
    },
    uptimeSeconds: Math.floor(process.uptime()),
  });
});
