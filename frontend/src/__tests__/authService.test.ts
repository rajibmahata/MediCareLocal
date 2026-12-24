import { describe, expect, it } from 'vitest';
import { DEMO_CODE } from '../demo/demoCode';
import { authService } from '../services/authService';

describe('patient sign-in', () => {
  it('signs in with a phone number or email and the right code', () => {
    expect(authService.loginCustomer('+91 00000 00001', DEMO_CODE).success).toBe(true);
    expect(authService.getCurrentUser()?.id).toBe('pat-001');
    authService.logout();
    expect(authService.getCurrentUser()).toBeNull();
    expect(authService.loginCustomer('patient1@example.com', DEMO_CODE).success).toBe(true);
  });

  it('refuses a wrong or empty code, an unknown number and a part of a number', () => {
    expect(authService.loginCustomer('0000000001', '')).toEqual({ success: false, reason: 'wrong_details' });
    expect(authService.loginCustomer('0000000001', '000000')).toEqual({ success: false, reason: 'wrong_details' });
    expect(authService.loginCustomer('0000000099', DEMO_CODE)).toEqual({ success: false, reason: 'no_account' });
    expect(authService.loginCustomer('1', DEMO_CODE)).toEqual({ success: false, reason: 'no_account' });
    expect(authService.getCurrentUser()).toBeNull();
  });

  it('keeps only name, phone number and email for a new patient', () => {
    const user = authService.registerCustomer({ name: ' Test Person ', phone: '0000000099', email: 'test@example.com' });
    expect(user).toEqual({ id: 'pat-0000000099', name: 'Test Person', phone: '0000000099', email: 'test@example.com', role: 'patient' });
    authService.logout();
    expect(authService.loginCustomer('0000000099', DEMO_CODE).success).toBe(true);
  });

  it('writes nothing about the person to browser storage', () => {
    localStorage.clear();
    sessionStorage.clear();
    authService.loginCustomer('0000000001', DEMO_CODE);
    expect(localStorage.length + sessionStorage.length).toBe(0);
  });
});

describe('staff sign-in', () => {
  it('needs the registration number as well for a doctor', () => {
    expect(authService.loginDoctor('0000000201', 'WRONG', DEMO_CODE).success).toBe(false);
    expect(authService.loginDoctor('0000000201', 'DEMO-DOC-0001', DEMO_CODE).success).toBe(true);
    expect(authService.getCurrentUser()).toMatchObject({ role: 'doctor', id: 'doc-001' });
  });

  it('signs in a clinic and an admin only with the code', () => {
    expect(authService.loginClinic('0000000101', '111111').success).toBe(false);
    expect(authService.loginClinic('0000000101', DEMO_CODE).success).toBe(true);
    expect(authService.loginAdmin('admin@example.com', '111111').success).toBe(false);
    expect(authService.loginAdmin('admin@example.com', DEMO_CODE).success).toBe(true);
    expect(authService.getCurrentUser()?.role).toBe('admin');
  });

  it('does not let a patient in through a staff form', () => {
    expect(authService.loginAdmin('patient1@example.com', DEMO_CODE).success).toBe(false);
    expect(authService.loginClinic('0000000001', DEMO_CODE).success).toBe(false);
  });
});

describe('listeners', () => {
  it('hear about every change until they unsubscribe', () => {
    const seen: (string | null)[] = [];
    const stop = authService.subscribe((user) => seen.push(user?.id ?? null));
    authService.viewAsDemoPerson('doc-002');
    authService.viewAsDemoPerson(null);
    stop();
    authService.viewAsDemoPerson('doc-001');
    expect(seen).toEqual([null, 'doc-002', null]);
  });
});
