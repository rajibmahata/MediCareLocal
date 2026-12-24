import { readdirSync, readFileSync, statSync } from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';
import appConfig from '../../app.config.json';
import { authService } from '../services/authService';
import { dbService } from '../services/db';

// QA-MIG-02: no medical data in screens, forms, types or saved data, and one product name.

const root = path.resolve(__dirname, '../..');

function filesIn(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const full = path.join(dir, name);
    if (name === '__tests__') return [];
    if (statSync(full).isDirectory()) return filesIn(full);
    return /\.(ts|tsx|css|html|js|json|webmanifest)$/.test(name) ? [full] : [];
  });
}

const sources = [
  ...filesIn(path.join(root, 'src')),
  ...filesIn(path.join(root, 'public')),
  path.join(root, 'index.html'),
  path.join(root, 'server.ts'),
];

function findLines(pattern: RegExp, except: string[] = []): string[] {
  return sources
    .filter((file) => !except.includes(path.relative(root, file)))
    .flatMap((file) =>
      readFileSync(file, 'utf8')
        .split('\n')
        .map((line, i) => ({ line, at: `${path.relative(root, file)}:${i + 1}` }))
        .filter(({ line }) => pattern.test(line))
        .map(({ line, at }) => `${at} ${line.trim()}`),
    );
}

const medical =
  /blood|allerg|medical ?(history|record|profile)|health ?(record|profile)|clinical history|emergencyContact|symptom|triage|\bnotes\b|\bage\b|patientAge|gender|\bdependents?\b|prescri|\bEHR\b|\bEMR\b/i;

describe('QA-MIG-02: no medical data', () => {
  it('finds no medical field or text in screens, forms, types and server code', () => {
    // The specialty helper has to recognise words such as "blood pressure". It saves and sends nothing.
    expect(findLines(medical, ['src/services/specialtyHelper.ts'])).toEqual([]);
  });

  it('saves no medical field, also when a caller sends one', async () => {
    const slot = (await dbService.getSlotsByDoctor('doc-001')).find((s) => s.status === 'open')!;
    const hold = await dbService.holdSlot(slot.id, 300);
    const extra = { notes: 'private text', age: 32, gender: 'female', symptoms: 'private text' };
    const booked = await dbService.confirmBooking({
      slotId: slot.id,
      holdToken: hold.holdToken,
      patientName: 'Test Person',
      patientPhone: '6000000009',
      ...extra,
    });
    expect(booked.success).toBe(true);

    const saved = JSON.stringify([await dbService.getBookings(), authService.getAllUsers()]);
    for (const field of ['notes', 'age', 'gender', 'symptoms', 'bloodGroup', 'allergies', 'medicalHistory', 'dependents', 'emergencyContact']) {
      expect(saved).not.toContain(`"${field}"`);
    }
    expect(saved).not.toContain('private text');
  });

  it('keeps the reason of a cancelled session on the session, not on the booking', async () => {
    const booking = (await dbService.getBookings())[0];
    await dbService.cancelDoctorSlot(booking.slotId, 'Doctor is travelling');

    const after = await dbService.getBookingById(booking.id);
    expect(after?.status).toBe('cancelled');
    expect(JSON.stringify(after)).not.toContain('Doctor is travelling');
    expect((await dbService.getSlotById(booking.slotId))?.cancellationReason).toBe('Doctor is travelling');
  });
});

describe('a new visitor', () => {
  it('is nobody until they sign in', () => {
    expect(authService.getCurrentUser()).toBeNull();
  });
});

describe('product name', () => {
  it('is written only in app.config.json', () => {
    expect(appConfig.name).toBeTruthy();
    // legacyStorage.ts must know the old database names to delete them.
    expect(findLines(/medi ?care ?local|carelocal|medlink|react-example|मेडीके|মেডিকেয়ার|மெடிகேர்|మెడికేర్/i, ['src/services/legacyStorage.ts'])).toEqual([]);
  });
});

describe('invented sample data and local pictures', () => {
  it('has no phone number in a real Indian range', () => {
    // 6000000000 to 6000000009 are examples for the validators. Everything else starts with 0.
    const real = /(?<!\d)(?!600000000\d)[6-9]\d{4}[ -]?\d{5}(?!\d)|(?<!\d)0(80|22|11|33|44)\d{8}(?!\d)/;
    expect(findLines(real)).toEqual([]);
  });

  it('loads no pictures from other sites', () => {
    expect(findLines(/unsplash|dicebear|placehold\.co/i)).toEqual([]);
  });
});

describe('page and service worker', () => {
  it('lets people zoom and select text', () => {
    const html = readFileSync(path.join(root, 'index.html'), 'utf8');
    expect(html).not.toMatch(/user-scalable|maximum-scale|select-none/);
    expect(readFileSync(path.join(root, 'src/index.css'), 'utf8')).not.toMatch(/user-select:\s*none/);
  });
});
