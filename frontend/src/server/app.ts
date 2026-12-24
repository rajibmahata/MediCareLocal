import express, { Express } from 'express';
import { healthRouter } from './routes/health';
import { authRouter } from './routes/auth';
import { clinicsRouter } from './routes/clinics';
import { doctorsRouter } from './routes/doctors';
import { slotsRouter } from './routes/slots';
import { bookingsRouter } from './routes/bookings';
import { privacyRouter } from './routes/privacy';
import { reviewsRouter } from './routes/reviews';
import { docsRouter } from './routes/docs';
import { logsRouter } from './routes/logs';
import { loggerService } from '../services/loggerService';

export function createBackendApp(): Express {
  const app = express();

  // Standard JSON & URL-encoded body parser middlewares
  app.use(express.json({ limit: '1mb' }));
  app.use(express.urlencoded({ extended: true, limit: '1mb' }));

  // Request timestamp, trace header, and centralized audit logging middleware
  app.use((req, res, next) => {
    const startTime = Date.now();
    const traceId = `tr_${Math.random().toString(36).substring(2, 9)}`;

    res.setHeader('X-Trace-Id', traceId);
    res.setHeader('X-Platform-Standard', 'DPDP-Act-2025');
    res.setHeader('X-Content-Type-Options', 'nosniff');

    // Capture response finish to log HTTP access metrics
    res.on('finish', () => {
      const durationMs = Date.now() - startTime;
      // Skip high-frequency polling on /api/logs to prevent feedback loop unless error
      if (req.originalUrl.startsWith('/api/logs') && res.statusCode < 400) {
        return;
      }
      
      const ip = (req.headers['x-forwarded-for'] as string) || req.socket.remoteAddress || '127.0.0.1';
      const userAgent = req.headers['user-agent'] || 'unknown';
      
      loggerService.http(
        req.method,
        req.originalUrl || req.url,
        res.statusCode,
        durationMs,
        ip,
        userAgent,
        {
          traceId,
          query: Object.keys(req.query).length > 0 ? req.query : undefined,
        }
      );
    });

    next();
  });

  // Mount API Endpoints
  app.use('/api/health', healthRouter);

  // This prototype API has no access checks, no real codes and invented data, so it is demo only.
  if (__DEMO__) mountDemoApi(app);

  // 404 handler for API routes
  app.use('/api/*', (req, res) => {
    res.status(404).json({ success: false, error: `API endpoint ${req.originalUrl} not found` });
  });

  return app;
}

function mountDemoApi(app: Express): void {
  app.use('/api/docs', docsRouter);
  app.use('/api/auth', authRouter);
  app.use('/api/clinics', clinicsRouter);
  app.use('/api/doctors', doctorsRouter);
  app.use('/api/slots', slotsRouter);
  app.use('/api/bookings', bookingsRouter);
  app.use('/api/privacy', privacyRouter);
  app.use('/api/reviews', reviewsRouter);
  app.use('/api/logs', logsRouter);
}
