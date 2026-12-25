import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { BookingFlowModal } from '../components/patient/BookingFlowModal';
import { DEMO_CODE } from '../demo/demoCode';
import { demoSearch } from '../demo/demoSearch';
import { authService } from '../services/authService';
import { dbService } from '../services/db';
import { indiaDay } from '../shared/day';
import en from '../shared/i18n/locales/en.json';
import { show } from './page';

// QA-MIG-02: a new visitor sees empty fields, no code and no ticked consent.

vi.mock('canvas-confetti', () => ({ default: vi.fn() }));

let page: Awaited<ReturnType<typeof show>>;
const consent = () => page.element.querySelector<HTMLInputElement>('input[type="checkbox"]')!;

async function openForm() {
  const doctor = await demoSearch.getDoctor('doc-001');
  const clinic = doctor.clinics![0];
  const [slot] = await demoSearch.getSlots({ doctorSlug: doctor.slug, clinicId: clinic.id, date: indiaDay(clinic.nextFreeAt!) });
  page = await show(<BookingFlowModal slot={slot} doctor={doctor} clinic={clinic} onClose={() => {}} onBookingSuccess={() => {}} />);
  await page.until(() => expect(page.button(en['patient.booking.confirm']).disabled).toBe(false));
}

describe('booking form of a new visitor', () => {
  beforeEach(openForm);
  afterEach(async () => {
    await page.close();
    vi.restoreAllMocks();
  });

  it('starts empty, without a code and without a ticked consent', () => {
    const inputs = [...page.element.querySelectorAll('input')];
    expect(inputs.filter((i) => i.type !== 'checkbox').map((i) => i.value)).toEqual(['', '', '']);
    expect(consent().checked).toBe(false);
    expect(page.field(en['auth.code.label'])).toBeFalsy();
    expect(page.text()).not.toContain(en['auth.code.confirmed']);
    expect(page.text()).not.toContain(DEMO_CODE);
  });

  it('does not book without a confirmed phone number and consent', async () => {
    const before = (await dbService.getBookings()).length;
    await page.type(page.field(en['common.field.fullName']), 'Test Person');
    await page.type(page.field(en['common.field.mobile']), '0000000099');
    await page.press(page.button(en['patient.booking.confirm']));
    expect(page.text()).toContain(en['patient.booking.confirmPhoneFirst']);
    expect(page.text()).toContain(en['patient.booking.agreeFirst']);

    await page.press(page.button(en['auth.code.send']));
    await page.until(() => expect(page.field(en['auth.code.label'])).toBeTruthy());
    await page.type(page.field(en['auth.code.label']), '000000');
    await page.press(page.button(en['auth.code.check']));
    await page.until(() => expect(page.text()).toContain(en['auth.code.wrong']));
    await page.press(page.button(en['patient.booking.confirm']));
    expect((await dbService.getBookings()).length).toBe(before);
  });

  it('asks for a new code when the phone number changes', async () => {
    await page.type(page.field(en['common.field.mobile']), '0000000099');
    await page.press(page.button(en['auth.code.send']));
    await page.until(() => expect(page.field(en['auth.code.label'])).toBeTruthy());
    await page.type(page.field(en['auth.code.label']), DEMO_CODE);
    await page.press(page.button(en['auth.code.check']));
    await page.until(() => expect(page.text()).toContain(en['auth.code.confirmed']));
    await page.type(page.field(en['common.field.mobile']), '0000000098');
    expect(page.text()).not.toContain(en['auth.code.confirmed']);
  });

  it('does not book while offline', async () => {
    const before = (await dbService.getBookings()).length;
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    await page.press(page.button(en['patient.booking.confirm']));
    expect(page.text()).toContain(en['patient.booking.offline']);
    expect((await dbService.getBookings()).length).toBe(before);
  });

  it('books after the code and the consent, and saves only the details of the booking', async () => {
    await page.type(page.field(en['common.field.fullName']), 'Test Person');
    await page.type(page.field(en['common.field.mobile']), '0000000099');
    await page.press(page.button(en['auth.code.send']));
    await page.until(() => expect(page.field(en['auth.code.label'])).toBeTruthy());
    await page.type(page.field(en['auth.code.label']), DEMO_CODE);
    await page.press(page.button(en['auth.code.check']));
    await page.until(() => expect(page.text()).toContain(en['auth.code.confirmed']));
    await page.press(consent());
    await page.press(page.button(en['patient.booking.confirm']));
    await vi.waitFor(async () => expect(await dbService.getBookingsByPatient('0000000099')).toHaveLength(1));

    expect(authService.getCurrentUser()?.phone).toBe('0000000099');
    const [booking] = await dbService.getBookingsByPatient('0000000099');
    expect(Object.keys(booking)).not.toContain('notes');
  });
});
