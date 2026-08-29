import { describe, it, expect, beforeEach } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';
import { loggerService } from '../../services/loggerService';

const app = createBackendApp();

describe('Application System & HTTP Logs Test Suite (/api/logs)', () => {
  beforeEach(() => {
    loggerService.resetToDefault();
  });

  describe('GET /api/logs', () => {
    it('should return initial logs with success=true and count', async () => {
      const res = await request(app).get('/api/logs');

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(Array.isArray(res.body.logs)).toBe(true);
      expect(res.body.count).toBeGreaterThanOrEqual(1);
    });

    it('should filter logs by level (e.g. INFO, AUDIT, ACCESS)', async () => {
      loggerService.info('SYSTEM', 'Specific info test log message');
      loggerService.error('SECURITY', 'Specific error test log message');

      const resInfo = await request(app).get('/api/logs?level=INFO');
      expect(resInfo.status).toBe(200);
      expect(resInfo.body.logs.every((l: any) => l.level === 'INFO')).toBe(true);

      const resError = await request(app).get('/api/logs?level=ERROR');
      expect(resError.status).toBe(200);
      expect(resError.body.logs.every((l: any) => l.level === 'ERROR')).toBe(true);
    });

    it('should filter logs by category (e.g. SYSTEM, AUTH, CLINICAL)', async () => {
      loggerService.info('CLINICAL', 'Doctor slot allocation update');

      const res = await request(app).get('/api/logs?category=CLINICAL');
      expect(res.status).toBe(200);
      expect(res.body.logs.length).toBeGreaterThanOrEqual(1);
      expect(res.body.logs.every((l: any) => l.category === 'CLINICAL')).toBe(true);
    });

    it('should search logs by keyword or traceId', async () => {
      loggerService.log({
        level: 'WARN',
        category: 'SECURITY',
        message: 'UniqueSecurityAnomalyDetectedX99',
        source: 'server',
        traceId: 'tr_spec_search_99',
      });

      const res = await request(app).get('/api/logs?search=UniqueSecurityAnomalyDetectedX99');
      expect(res.status).toBe(200);
      expect(res.body.logs.length).toBe(1);
      expect(res.body.logs[0].traceId).toBe('tr_spec_search_99');
    });

    it('should respect the limit parameter', async () => {
      const res = await request(app).get('/api/logs?limit=2');
      expect(res.status).toBe(200);
      expect(res.body.logs.length).toBeLessThanOrEqual(2);
    });
  });

  describe('GET /api/logs/stats', () => {
    it('should return aggregated log metrics and category distribution', async () => {
      loggerService.info('SYSTEM', 'Metric 1');
      loggerService.warn('AUTH', 'Metric 2');
      loggerService.error('SYSTEM', 'Metric 3');

      const res = await request(app).get('/api/logs/stats');

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.stats).toBeDefined();
      expect(res.body.stats.totalCount).toBeGreaterThan(0);
      expect(typeof res.body.stats.errorRatePercent).toBe('number');
      expect(res.body.stats.categoryBreakdown).toBeDefined();
    });
  });

  describe('POST /api/logs/ingest', () => {
    it('should successfully ingest client-side diagnostic log entries', async () => {
      const payload = {
        level: 'WARN',
        category: 'CLIENT',
        message: 'Patient device network switched to offline mode',
        source: 'client',
        metadata: {
          browser: 'Mobile Safari',
          online: false,
        },
      };

      const res = await request(app)
        .post('/api/logs/ingest')
        .send(payload);

      expect(res.status).toBe(201);
      expect(res.body.success).toBe(true);
      expect(res.body.data.message).toBe(payload.message);
      expect(res.body.data.level).toBe('WARN');
      expect(res.body.data.category).toBe('CLIENT');
      expect(res.body.data.traceId).toBeDefined();
    });

    it('should reject ingestion requests without a message', async () => {
      const res = await request(app)
        .post('/api/logs/ingest')
        .send({ level: 'INFO' });

      expect(res.status).toBe(400);
      expect(res.body.success).toBe(false);
      expect(res.body.error).toContain('message is required');
    });
  });

  describe('POST /api/logs/simulate', () => {
    it('should generate simulated log entries for admin testing', async () => {
      const resError = await request(app)
        .post('/api/logs/simulate')
        .send({ type: 'error' });

      expect(resError.status).toBe(200);
      expect(resError.body.simulated.level).toBe('ERROR');

      const resAudit = await request(app)
        .post('/api/logs/simulate')
        .send({ type: 'audit' });

      expect(resAudit.status).toBe(200);
      expect(resAudit.body.simulated.level).toBe('AUDIT');
    });
  });

  describe('DELETE /api/logs', () => {
    it('should clear logs and reset count', async () => {
      const clearRes = await request(app).delete('/api/logs');
      expect(clearRes.status).toBe(200);
      expect(clearRes.body.success).toBe(true);

      const queryRes = await request(app).get('/api/logs');
      expect(queryRes.body.logs.length).toBe(0);
    });
  });

  describe('Automatic HTTP Logging Middleware', () => {
    it('should log incoming API requests and set trace headers', async () => {
      const res = await request(app).get('/api/health');

      expect(res.status).toBe(200);
      expect(res.headers['x-trace-id']).toBeDefined();
      expect(res.headers['x-platform-standard']).toBe('DPDP-Act-2025');
    });
  });
});
