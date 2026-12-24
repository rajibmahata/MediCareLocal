import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { BookingFlowModal } from '../components/patient/BookingFlowModal';
import { DEMO_CODE } from '../demo/demoCode';
import { authService } from '../services/authService';
import { dbService } from '../services/db';
import { TRANSLATIONS } from '../services/i18n';

// QA-MIG-02: a new visitor sees empty fields, no code and no ticked consent.

vi.mock('canvas-confetti', () => ({ default: vi.fn() }));
vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);

const t = TRANSLATIONS.en;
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
      <BookingFlowModal slot={slot} doctor={doctor} clinic={clinic} currentLanguage="en" onClose={() => {}} onBookingSuccess={() => {}} />,
    );
  });
  await vi.waitFor(() => expect(button('Confirm Booking').disabled).toBe(false));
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
    expect(field(t.codeLabel)).toBeNull();
    expect(page.textContent).not.toContain(t.phoneConfirmed);
    expect(page.textContent).not.toContain(DEMO_CODE);
  });

  it('does not book without a confirmed phone number and consent', async () => {
    const before = (await dbService.getBookings()).length;
    await type(field(t.fullName), 'Test Person');
    await type(field(t.mobileNumber), '0000000099');
    await press(button('Confirm Booking'));
    expect(page.textContent).toContain(t.confirmPhoneFirst);
    expect(page.textContent).toContain(t.agreeFirst);

    await press(button(t.sendCode));
    await type(field(t.codeLabel), '000000');
    await press(button(t.checkCode));
    expect(page.textContent).toContain(t.codeWrong);
    await press(button('Confirm Booking'));
    expect((await dbService.getBookings()).length).toBe(before);
  });

  it('asks for a new code when the phone number changes', async () => {
    await type(field(t.mobileNumber), '0000000099');
    await press(button(t.sendCode));
    await type(field(t.codeLabel), DEMO_CODE);
    await press(button(t.checkCode));
    expect(page.textContent).toContain(t.phoneConfirmed);
    await type(field(t.mobileNumber), '0000000098');
    expect(page.textContent).not.toContain(t.phoneConfirmed);
  });

  it('does not book while offline', async () => {
    const before = (await dbService.getBookings()).length;
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    await press(button('Confirm Booking'));
    expect(page.textContent).toContain(t.offlineNoBooking);
    expect((await dbService.getBookings()).length).toBe(before);
  });

  it('books after the code and the consent, and saves only the details of the booking', async () => {
    await type(field(t.fullName), 'Test Person');
    await type(field(t.mobileNumber), '0000000099');
    await press(button(t.sendCode));
    await type(field(t.codeLabel), DEMO_CODE);
    await press(button(t.checkCode));
    await press(consent());
    await press(button('Confirm Booking'));
    await vi.waitFor(async () => expect(await dbService.getBookingsByPatient('0000000099')).toHaveLength(1));

    expect(authService.getCurrentUser()?.phone).toBe('0000000099');
    const [booking] = await dbService.getBookingsByPatient('0000000099');
    expect(Object.keys(booking)).not.toContain('notes');
  });
});
