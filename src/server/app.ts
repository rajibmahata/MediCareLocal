import express, { Express } from 'express';
import { healthRouter } from './routes/health';
import { authRouter } from './routes/auth';
import { clinicsRouter } from './routes/clinics';
import { doctorsRouter } from './routes/doctors';
import { slotsRouter } from './routes/slots';
import { bookingsRouter } from './routes/bookings';
import { triageRouter } from './routes/triage';
import { privacyRouter } from './routes/privacy';
import { reviewsRouter } from './routes/reviews';
import { docsRouter } from './routes/docs';

export function createBackendApp(): Express {
  const app = express();

  // Standard JSON & URL-encoded body parser middlewares
  app.use(express.json({ limit: '1mb' }));
  app.use(express.urlencoded({ extended: true, limit: '1mb' }));

  // Request timestamp and logging headers
  app.use((req, res, next) => {
    res.setHeader('X-Platform-Standard', 'DPDP-Act-2025');
    res.setHeader('X-Content-Type-Options', 'nosniff');
    next();
  });

  // Mount API Endpoints
  app.use('/api/docs', docsRouter);
  app.use('/api/health', healthRouter);
  app.use('/api/auth', authRouter);
  app.use('/api/clinics', clinicsRouter);
  app.use('/api/doctors', doctorsRouter);
  app.use('/api/slots', slotsRouter);
  app.use('/api/bookings', bookingsRouter);
  app.use('/api/triage', triageRouter);
  app.use('/api/privacy', privacyRouter);
  app.use('/api/reviews', reviewsRouter);

  // 404 handler for API routes
  app.use('/api/*', (req, res) => {
    res.status(404).json({ success: false, error: `API endpoint ${req.originalUrl} not found` });
  });

  return app;
}
