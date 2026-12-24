import { Router, Request, Response } from 'express';
import { loggerService } from '../../services/loggerService';
import { AppLogLevel, AppLogCategory } from '../../types';

export const logsRouter = Router();

// 1. Query application logs with filters
logsRouter.get('/', (req: Request, res: Response): void => {
  const { level, category, search, limit, since } = req.query;

  const logs = loggerService.getLogs({
    level: level ? (String(level).toUpperCase() as AppLogLevel) : undefined,
    category: category ? (String(category).toUpperCase() as AppLogCategory) : undefined,
    search: search ? String(search) : undefined,
    limit: limit ? parseInt(String(limit), 10) : 100,
    sinceMs: since ? parseInt(String(since), 10) : undefined,
  });

  res.status(200).json({
    success: true,
    count: logs.length,
    logs,
  });
});

// 2. Query aggregate logging statistics
logsRouter.get('/stats', (_req: Request, res: Response): void => {
  const stats = loggerService.getStats();
  res.status(200).json({
    success: true,
    stats,
  });
});

// 3. Ingest log entry from client or external service
logsRouter.post('/ingest', (req: Request, res: Response): void => {
  const { level, category, message, source, metadata, stackTrace, traceId } = req.body;

  if (!message || typeof message !== 'string') {
    res.status(400).json({
      success: false,
      error: 'Log message is required',
    });
    return;
  }

  const validLevels: AppLogLevel[] = ['DEBUG', 'INFO', 'WARN', 'ERROR', 'AUDIT', 'ACCESS'];
  const sanitizedLevel: AppLogLevel = validLevels.includes(level) ? level : 'INFO';
  
  const validCategories: AppLogCategory[] = [
    'HTTP', 'AUTH', 'BOOKING', 'CLINICAL', 'TRIAGE', 'DPDP_PRIVACY', 'SYSTEM', 'SECURITY', 'SYNC', 'CLIENT'
  ];
  const sanitizedCategory: AppLogCategory = validCategories.includes(category) ? category : 'CLIENT';

  const logEntry = loggerService.log({
    level: sanitizedLevel,
    category: sanitizedCategory,
    message,
    source: source === 'client' ? 'client' : 'server',
    metadata,
    stackTrace,
    traceId,
    ip: req.ip || req.socket.remoteAddress,
    userAgent: req.headers['user-agent'],
  });

  res.status(201).json({
    success: true,
    data: logEntry,
  });
});

// 4. Simulate sample log generation for live UI diagnostics
logsRouter.post('/simulate', (req: Request, res: Response): void => {
  const { type } = req.body;
  let simulated;

  if (type === 'error') {
    simulated = loggerService.error(
      'SYSTEM',
      'Simulated database replica sync latency exceeded 250ms threshold',
      'Error: DatabaseTimeout at ClusterSync (replica_mumbai_02:5432)',
      { node: 'mumbai-az-2', replicaLagMs: 278 }
    );
  } else if (type === 'audit') {
    simulated = loggerService.audit(
      'DPDP_PRIVACY',
      'DPDP Data Portability SAR export dispatched for Patient P-99120',
      'admin_root_01',
      'admin',
      { dataRequestId: 'dr_9921', encryption: 'AES-256-GCM' }
    );
  } else if (type === 'auth') {
    simulated = loggerService.warn(
      'AUTH',
      'Failed OTP verification attempt for mobile +91-9876543210 (Attempt 2 of 3)',
      { phoneMasked: '98****3210', attemptsRemaining: 1 }
    );
  } else {
    simulated = loggerService.info(
      'BOOKING',
      'Queue slot #14 confirmed for Dr. Anita Roy (Clinic: Dr. Sen PolyClinic)',
      { slotId: 's102', tokenNumber: 14 }
    );
  }

  res.status(200).json({
    success: true,
    simulated,
  });
});

// 5. Export logs in JSON format
logsRouter.get('/export', (_req: Request, res: Response): void => {
  const logs = loggerService.getLogs({ limit: 1000 });
  res.setHeader('Content-Type', 'application/json');
  res.setHeader('Content-Disposition', 'attachment; filename="medicare_application_logs.json"');
  res.status(200).json({
    exportedAt: new Date().toISOString(),
    totalEntries: logs.length,
    logs,
  });
});

// 6. Clear / purge application logs
logsRouter.delete('/', (_req: Request, res: Response): void => {
  loggerService.clearLogs();
  res.status(200).json({
    success: true,
    message: 'Application logs successfully cleared',
  });
});
