import { describe, it, expect } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';

const app = createBackendApp();

describe('Backend API: AI & Offline Clinical Symptom Triage', () => {
  it('POST /api/triage - should correctly categorize cardiac symptoms and suggest Cardiologist', async () => {
    const res = await request(app)
      .post('/api/triage')
      .send({ symptoms: 'Patient reports severe chest pain radiating to left arm and palpitation' });

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.suggestedCategoryId).toBe('cat-cardio');
    expect(res.body.data.categoryName).toBe('Cardiologist');
  });

  it('POST /api/triage - should identify pediatric symptoms for infant/toddler queries', async () => {
    const res = await request(app)
      .post('/api/triage')
      .send({ symptoms: 'My 1 year old infant baby is crying continuously and needs vaccination' });

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.suggestedCategoryId).toBe('cat-ped');
    expect(res.body.data.categoryName).toBe('Pediatrician');
  });

  it('POST /api/triage - should identify skin/dermatology symptoms', async () => {
    const res = await request(app)
      .post('/api/triage')
      .send({ symptoms: 'Severe itching skin rash, redness, and acne on face' });

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.suggestedCategoryId).toBe('cat-derma');
    expect(res.body.data.categoryName).toBe('Dermatologist');
  });

  it('POST /api/triage - should default general infections/fever to General Physician', async () => {
    const res = await request(app)
      .post('/api/triage')
      .send({ symptoms: 'Mild viral fever, cold, body ache for 2 days' });

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.suggestedCategoryId).toBe('cat-gp');
    expect(res.body.data.categoryName).toBe('General Physician');
  });

  it('POST /api/triage - should reject empty or short symptom queries with 400', async () => {
    const res = await request(app)
      .post('/api/triage')
      .send({ symptoms: 'hi' });

    expect(res.status).toBe(400);
    expect(res.body.success).toBe(false);
    expect(res.body.error).toContain('at least 3 characters');
  });
});
