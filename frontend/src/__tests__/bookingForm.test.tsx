import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { BookingFlowModal } from '../components/patient/BookingFlowModal';
import { DEMO_CODE } from '../demo/demoCode';
import { authService } from '../services/authService';
import { dbService } from '../services/db';
import en from '../shared/i18n/locales/en.json';

// QA-MIG-02: a new visitor sees empty fields, no code and no ticked consent.

vi.mock('canvas-confetti', () => ({ default: vi.fn() }));
vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);

let root: Root;
let page: HTMLElement;

async function openForm() {
  const slot = (await dbService.getSlotsByDoctor('doc-001')).find((s) => s.status === 'open')!;
  const doctor = (await dbService.getDoctorById('doc-001'))!;
  const clinic = (await dbService.getClinicById(slot.clinicId))!;
  page = document.body.appendChild(document.createElement('div'));
  root = createRoot(page);
  await act(async () => {
    root.render(
      <BookingFlowModal slot={slot} doctor={doctor} clinic={clinic} onClose={() => {}} onBookingSuccess={() => {}} />,
    );
  });
  await vi.waitFor(() => expect(button(en['patient.booking.confirm']).disabled).toBe(false));
}

const field = (label: string): HTMLInputElement => {
  const found = [...page.querySelectorAll('label')].find((l) => l.textContent === label);
  return page.querySelector<HTMLInputElement>(`[id="${found?.htmlFor}"]`)!;
};
const button = (text: string) => [...page.querySelectorAll('button')].find((b) => b.textContent?.trim() === text)!;
const consent = () => page.querySelector<HTMLInputElement>('input[type="checkbox"]')!;

const type = (input: HTMLInputElement, value: string) =>
  act(async () => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, value);
    input.dispatchEvent(new Event('input', { bubbles: true }));
  });
const press = (element: HTMLElement) => act(async () => element.click());

describe('booking form of a new visitor', () => {
  beforeEach(openForm);
  afterEach(async () => {
    await act(async () => root.unmount());
    page.remove();
    vi.restoreAllMocks();
  });

  it('starts empty, without a code and without a ticked consent', () => {
    const inputs = [...page.querySelectorAll('input')];
    expect(inputs.filter((i) => i.type !== 'checkbox').map((i) => i.value)).toEqual(['', '', '']);
    expect(consent().checked).toBe(false);
    expect(field(en['auth.code.label'])).toBeNull();
    expect(page.textContent).not.toContain(en['auth.code.confirmed']);
    expect(page.textContent).not.toContain(DEMO_CODE);
  });

  it('does not book without a confirmed phone number and consent', async () => {
    const before = (await dbService.getBookings()).length;
    await type(field(en['common.field.fullName']), 'Test Person');
    await type(field(en['common.field.mobile']), '0000000099');
    await press(button(en['patient.booking.confirm']));
    expect(page.textContent).toContain(en['patient.booking.confirmPhoneFirst']);
    expect(page.textContent).toContain(en['patient.booking.agreeFirst']);

    await press(button(en['auth.code.send']));
    await type(field(en['auth.code.label']), '000000');
    await press(button(en['auth.code.check']));
    expect(page.textContent).toContain(en['auth.code.wrong']);
    await press(button(en['patient.booking.confirm']));
    expect((await dbService.getBookings()).length).toBe(before);
  });

  it('asks for a new code when the phone number changes', async () => {
    await type(field(en['common.field.mobile']), '0000000099');
    await press(button(en['auth.code.send']));
    await type(field(en['auth.code.label']), DEMO_CODE);
    await press(button(en['auth.code.check']));
    expect(page.textContent).toContain(en['auth.code.confirmed']);
    await type(field(en['common.field.mobile']), '0000000098');
    expect(page.textContent).not.toContain(en['auth.code.confirmed']);
  });

  it('does not book while offline', async () => {
    const before = (await dbService.getBookings()).length;
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    await press(button(en['patient.booking.confirm']));
    expect(page.textContent).toContain(en['patient.booking.offline']);
    expect((await dbService.getBookings()).length).toBe(before);
  });

  it('books after the code and the consent, and saves only the details of the booking', async () => {
    await type(field(en['common.field.fullName']), 'Test Person');
    await type(field(en['common.field.mobile']), '0000000099');
    await press(button(en['auth.code.send']));
    await type(field(en['auth.code.label']), DEMO_CODE);
    await press(button(en['auth.code.check']));
    await press(consent());
    await press(button(en['patient.booking.confirm']));
    await vi.waitFor(async () => expect(await dbService.getBookingsByPatient('0000000099')).toHaveLength(1));

    expect(authService.getCurrentUser()?.phone).toBe('0000000099');
    const [booking] = await dbService.getBookingsByPatient('0000000099');
    expect(Object.keys(booking)).not.toContain('notes');
  });
});
