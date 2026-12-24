import { Router } from 'express';

export const healthRouter = Router();

healthRouter.get('/', (req, res) => {
  res.status(200).json({
    status: 'ok',
    service: 'MediCareLocal Backend API Engine',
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
