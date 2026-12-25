import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Schemas } from '../shared/api/client';
import { addDays, indiaDay } from '../shared/day';
import en from '../shared/i18n/locales/en.json';
import { session } from '../shared/session/session';
import { openApp } from './page';

// UI-02: the screens P1 to P4 against the contract of the API.

type Answer = (query: URLSearchParams) => Response | Promise<Response>;
let app: Awaited<ReturnType<typeof openApp>>;
let handlers: Record<string, Answer>;
let calls: { path: string; query: URLSearchParams }[];
const asked = (path: string) => calls.filter((call) => call.path === path).map((call) => Object.fromEntries(call.query));
const refuse = (status: number, code: string) => Response.json({ error: { code, message: 'x', traceId: 't' } }, { status });
const text = (key: keyof typeof en, values: Record<string, string> = {}) => en[key].replace(/\{(\w+)\}/g, (_, name: string) => values[name]);

const TODAY = indiaDay();
const at = (day: string, time: string) => new Date(`${day}T${time}:00+05:30`).toISOString();
const DENTIST = '676a00000000000000000008';
const category = (id: string, name: string, parentId: string | null = null): Schemas['Category'] => ({
  id, name: { en: name }, description: { en: name }, parentId, active: true, sortOrder: 1,
});
const clinicCard = (n: number, more: Partial<Schemas['ClinicCard']> = {}): Schemas['ClinicCard'] => ({
  id: `c${n}`, slug: `clinic-${n}`, name: `Test Clinic ${n}`, distanceKm: 1.24, doctorCount: 3, specialties: [{ en: 'Dentist' }], nextFreeAt: null, ...more,
});
const doctorCard = (more: Partial<Schemas['DoctorCard']> = {}): Schemas['DoctorCard'] => ({
  id: 'd1', slug: 'dr-test', name: 'Dr. Test', category: { en: 'Dentist' }, ratingAverage: 4.6, ratingCount: 12, nextFreeAt: null, ...more,
});
const clinic = (more: Partial<Schemas['PublicClinic']> = {}): Schemas['PublicClinic'] => ({
  id: 'c1', slug: 'clinic-1', name: 'Test Clinic 1', phone: '+910000000001',
  address: { line1: '1 Test Road', city: 'Kolkata', district: 'Kolkata', state: 'West Bengal' }, location: { lat: 22.5, lng: 88.3 },
  openingHours: [], doctors: [doctorCard()], ...more,
});
const doctor = (more: Partial<Schemas['PublicDoctor']> = {}): Schemas['PublicDoctor'] => ({
  ...doctorCard(), qualification: 'BDS', specialisation: null, registrationNumber: 'REG-77', registrationCouncil: 'Test Dental Council',
  hiddenReviewCount: 2, consultationFee: null, clinics: [clinicCard(1)], ...more,
});
const page = (items: Schemas['ClinicCard'][], more: object = {}) => Response.json({ items, nearestAreas: [], matchedArea: null, nextCursor: null, ...more });

function stubLocation(answer: { lat: number; lng: number } | 'refused') {
  vi.stubGlobal('navigator', Object.create(navigator, {
    geolocation: {
      value: {
        getCurrentPosition: (ok: (p: unknown) => void, no: (e: unknown) => void) =>
          answer === 'refused' ? no({ code: 1 }) : ok({ coords: { latitude: answer.lat, longitude: answer.lng } }),
      },
    },
  }));
}

beforeEach(async () => {
  calls = [];
  handlers = {
    '/categories': () => Response.json([category(DENTIST, 'Dentist'), category('sub', 'Child dentist', DENTIST)]),
    '/search/areas': () => Response.json([]),
    '/search/clinics': () => page([clinicCard(1)]),
    '/public/clinics/clinic-1': () => Response.json(clinic()),
    '/public/doctors/dr-test': () => Response.json(doctor()),
    '/public/doctors/dr-test/reviews': () => Response.json({ items: [], hiddenCount: 2, nextCursor: null }),
  };
  vi.stubGlobal('fetch', async (request: Request) => {
    const url = new URL(request.url);
    const path = decodeURIComponent(url.pathname.replace('/api/v1', ''));
    if (path === '/auth/refresh') return refuse(401, 'UNAUTHENTICATED');
    calls.push({ path, query: url.searchParams });
    return handlers[path]?.(url.searchParams) ?? refuse(404, 'NOT_FOUND');
  });
  await session.start();
});

afterEach(async () => {
  await app.close();
  vi.unstubAllGlobals();
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
  vi.stubGlobal('scrollTo', () => {});
});

const see = (...texts: string[]) => app.until(() => texts.forEach((one) => expect(app.text()).toContain(one)));
const box = () => app.field(en['patient.home.searchLabel']);
const search = async (typed: string) => {
  await app.type(box(), typed);
  await app.press(app.button(en['ui.search.button']));
};
const select = (label: string) => app.field(label) as unknown as HTMLSelectElement;

describe('P1: home', () => {
  it('searches by PIN code, for the specialty that was chosen before', async () => {
    app = await openApp('/');
    await see('Dentist');
    expect(app.button('Child dentist')).toBeUndefined();
    await app.press(app.button('Dentist'));
    expect(document.activeElement).toBe(box());
    await search(' 700 029 ');
    expect(app.address() + app.query()).toBe(`/search?q=700029&categoryId=${DENTIST}`);
    await see('Test Clinic 1', '1.2 km away', text('patient.search.forPin', { pin: '700029' }));
    expect(asked('/search/clinics')).toEqual([{ pinCode: '700029', categoryId: DENTIST }]);
  });

  it.each([['70002', en['common.validation.pinInvalid']], ['012345', en['common.validation.pinInvalid']], [' ', en['patient.home.searchEmpty']], ['?!', en['patient.home.searchEmpty']]])(
    'explains what is wrong with "%s" and asks nothing',
    async (typed, problem) => {
      app = await openApp('/');
      await search(typed);
      expect(app.text()).toContain(problem);
      expect(app.address()).toBe('/');
      expect(asked('/search/clinics')).toEqual([]);
    },
  );

  it('suggests places while the person types, and searches with the PIN code of the chosen one', async () => {
    handlers['/search/areas'] = () => Response.json([{ pinCode: '700029', area: 'Gariahat', district: 'Kolkata' }]);
    app = await openApp('/');
    await app.type(box(), 'Gari');
    await see('Gariahat, Kolkata, 700029');
    expect(asked('/search/areas')).toEqual([{ q: 'Gari' }]);
    await app.press(app.button('Gariahat, Kolkata, 700029'));
    expect(app.query()).toBe('?q=700029');
  });

  it('keeps the search when the specialties cannot be loaded', async () => {
    handlers['/categories'] = () => refuse(403, 'FORBIDDEN');
    app = await openApp('/');
    await see(en['ui.error.title']);
    await search('700029');
    await see('Test Clinic 1');
  });
});

describe('the place of the person', () => {
  it('is sent with 3 decimals, and is never in the address or in the browser storage', async () => {
    stubLocation({ lat: 22.518649, lng: 88.365412 });
    app = await openApp('/');
    await app.press(app.button(en['patient.home.detectLocation']));
    await see('Test Clinic 1', en['patient.search.nearYou']);
    expect(asked('/search/clinics')).toEqual([{ lat: '22.519', lng: '88.365' }]);
    expect(app.address() + app.query()).toBe('/search?near=me');
    expect(JSON.stringify({ ...localStorage, ...sessionStorage, state: window.history.state })).not.toMatch(/22\.5|88\.3/);
  });

  it('can be refused, and the PIN code still works', async () => {
    stubLocation('refused');
    app = await openApp('/');
    await app.press(app.button(en['patient.home.detectLocation']));
    await see(en['patient.home.locationFailed']);
    expect(app.address()).toBe('/');
    await search('700029');
    await see('Test Clinic 1');
    expect(app.text()).not.toContain(en['patient.home.locationFailed']);
  });

  it('is not searched when it is outside India', async () => {
    stubLocation({ lat: 51.5, lng: -0.12 });
    app = await openApp('/');
    await app.press(app.button(en['patient.home.detectLocation']));
    await see(en['patient.home.locationFailed']);
    expect(asked('/search/clinics')).toEqual([]);
  });

  it('is asked again when somebody opens a link to "near me"', async () => {
    app = await openApp('/search?near=me');
    await see(en['patient.search.noPlace']);
    expect(asked('/search/clinics')).toEqual([]);
  });
});

describe('P2: results', () => {
  it('says which area the name was matched with', async () => {
    handlers['/search/clinics'] = () => page([clinicCard(1)], { matchedArea: { pinCode: '244901', area: 'Rampur', district: 'Rampur' } });
    app = await openApp('/search?q=rampur');
    await see('Clinics near Rampur, Rampur, 244901', en['patient.search.otherPlace']);
    expect(asked('/search/clinics')).toEqual([{ area: 'rampur' }]);
  });

  it('says that it does not know a place', async () => {
    handlers['/search/clinics'] = () => page([]);
    app = await openApp('/search?q=nowhere');
    await see(en['patient.search.unknownPlace']);
  });

  it('reads the filters from the address, and leaves out what the fields cannot show', async () => {
    app = await openApp(`/search?q=700029&categoryId=${DENTIST}&available=week&maxFee=500&minRating=4.5`);
    await see('Test Clinic 1', 'Filters (4)');
    expect(asked('/search/clinics')).toEqual([{ pinCode: '700029', categoryId: DENTIST, available: 'week', maxFee: '500', minRating: '4.5' }]);
    await app.goTo('/search?q=700029&available=never&maxFee=-1&minRating=9');
    await app.until(() => expect(asked('/search/clinics')).toHaveLength(2));
    expect(asked('/search/clinics')[1]).toEqual({ pinCode: '700029' });
  });

  it('puts chosen filters in the address, and only after "Show results"', async () => {
    app = await openApp('/search?q=700029');
    await see('Test Clinic 1');
    await app.press(app.button(en['ui.filter.open']));
    await app.choose(select(en['patient.filter.available']), 'today');
    await app.choose(select(en['patient.filter.fee']), '300');
    expect(app.query()).toBe('?q=700029');
    await app.press(app.button(en['ui.filter.apply']));
    expect(app.query()).toBe('?q=700029&available=today&maxFee=300');
    await app.until(() => expect(asked('/search/clinics').at(-1)).toEqual({ pinCode: '700029', available: 'today', maxFee: '300' }));
  });

  it('offers to clear the filters when only they hide the clinics', async () => {
    handlers['/search/clinics'] = (query) => page(query.has('maxFee') ? [] : [clinicCard(1)]);
    app = await openApp('/search?q=700029&maxFee=200');
    await see(en['patient.search.noneFit']);
    await app.press(app.button(en['ui.filter.reset']));
    await see('Test Clinic 1');
    expect(app.query()).toBe('?q=700029');
  });

  it('shows the nearest areas when there is no clinic here, and searches there', async () => {
    handlers['/search/clinics'] = (query) =>
      query.get('pinCode') === '700029' ? page([clinicCard(1)]) : page([], { nearestAreas: [{ pinCode: '700029', area: 'Gariahat', district: 'Kolkata', distanceKm: 12.34 }] });
    app = await openApp('/search?q=743372');
    await see(en['patient.search.noneHere'], 'Gariahat, Kolkata, 700029', '12.3 km away');
    await app.press([...app.element.querySelectorAll('button')].find((b) => b.textContent!.includes('Gariahat'))!);
    await see('Test Clinic 1');
    expect(app.query()).toBe('?q=700029');
  });

  it('goes on to the next page, also when a page with filters is empty', async () => {
    handlers['/search/clinics'] = (query) => (query.has('cursor') ? page([clinicCard(2)]) : page([], { nextCursor: 'next' }));
    app = await openApp('/search?q=700029&available=today');
    await see(en['patient.search.noneNear']);
    expect(app.text()).not.toContain(en['patient.search.noneFit']);
    await app.press(app.button(en['patient.search.more']));
    await see('Test Clinic 2');
    expect(app.button(en['patient.search.more'])).toBeUndefined();
    expect(asked('/search/clinics')[1]).toEqual({ pinCode: '700029', available: 'today', cursor: 'next' });
  });

  it('keeps the clinics it has when the next page fails', async () => {
    handlers['/search/clinics'] = (query) => (query.has('cursor') ? refuse(429, 'RATE_LIMITED') : page([clinicCard(1)], { nextCursor: 'next' }));
    app = await openApp('/search?q=700029');
    await see('Test Clinic 1');
    await app.press(app.button(en['patient.search.more']));
    await see('Test Clinic 1', en['common.error.tooMany']);
  });

  it('offers to try again after an error', async () => {
    handlers['/search/clinics'] = () => refuse(403, 'FORBIDDEN');
    app = await openApp('/search?q=700029');
    await see(en['ui.error.title']);
    handlers['/search/clinics'] = () => page([clinicCard(1)]);
    await app.press(app.button(en['common.action.retry']));
    await see('Test Clinic 1');
  });

  it('gets out of a link with a filter that the API refuses', async () => {
    handlers['/search/clinics'] = (query) => (query.has('categoryId') ? refuse(422, 'VALIDATION_FAILED') : page([clinicCard(1)]));
    app = await openApp('/search?q=700029&categoryId=old');
    await see(en['patient.search.badSearch']);
    await app.press(app.button(en['ui.filter.reset']));
    await see('Test Clinic 1');
  });
});

describe('after the code review', () => {
  /** The browser finds the person only when the test says so. */
  const stubSlowLocation = () => {
    let arrive!: () => void;
    const getCurrentPosition = (ok: (p: unknown) => void) => {
      arrive = () => ok({ coords: { latitude: 22.5, longitude: 88.3 } });
    };
    vi.stubGlobal('navigator', Object.create(navigator, { geolocation: { value: { getCurrentPosition } } }));
    return () => arrive();
  };

  it('does not leave a newer search when the location arrives late', async () => {
    const arrive = stubSlowLocation();
    app = await openApp('/');
    await app.press(app.button(en['patient.home.detectLocation']));
    await search('700029');
    await see('Test Clinic 1');
    arrive();
    await app.until(() => expect(app.button(en['patient.home.detectLocation'])).toBeTruthy());
    expect(app.query()).toBe('?q=700029');
  });

  it('keeps the filters that were chosen while the location was on its way', async () => {
    const arrive = stubSlowLocation();
    app = await openApp('/search?q=700029');
    await see('Test Clinic 1');
    await app.press(app.button(en['patient.home.detectLocation']));
    await app.press(app.button(en['ui.filter.open']));
    await app.choose(select(en['patient.filter.fee']), '300');
    await app.press(app.button(en['ui.filter.apply']));
    arrive();
    await app.until(() => expect(app.query()).toBe('?near=me&maxFee=300'));
  });

  it.each(['date=' + TODAY, 'date=soon', ''])('says that a time is not free any more, and leads back to the doctor (%s)', async (date) => {
    handlers['/public/doctors/dr-test/slots'] = (query) => (/^\d{4}-\d\d-\d\d$/.test(query.get('date') ?? '') ? Response.json([]) : refuse(422, 'VALIDATION_FAILED'));
    app = await openApp(`/clinics/clinic-1/doctors/dr-test/book/gone?${date}`);
    await see(en['patient.booking.notFree']);
    await app.press(app.button(en['patient.booking.backToDoctor']));
    expect(app.address()).toBe('/clinics/clinic-1/doctors/dr-test');
  });

  it('reads a PIN code in Hindi and Bengali digits', async () => {
    app = await openApp('/');
    await search('७०००२९');
    expect(app.query()).toBe('?q=700029');
    await search('৫৬০০৩৪');
    expect(app.query()).toBe('?q=560034');
  });

  it('shows 112 for a warning sign also when the specialties cannot be loaded', async () => {
    handlers['/categories'] = () => refuse(403, 'FORBIDDEN');
    app = await openApp('/');
    await app.type(app.field(en['patient.helper.label']), 'chest pain');
    await app.press(app.button(en['patient.helper.button']));
    expect(app.element.querySelector('a[href="tel:112"]')).toBeTruthy();
    await app.type(app.field(en['patient.helper.label']), 'tooth');
    await app.press(app.button(en['patient.helper.button']));
    expect(app.text()).not.toContain(en['patient.helper.noMatch']);
  });

  it('says that every review is hidden', async () => {
    handlers['/public/doctors/dr-test'] = () => Response.json(doctor({ ratingCount: 2 }));
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see(en['patient.doctor.allHidden']);
  });

  it('keeps only digits and plus in the phone link of a doctor', async () => {
    handlers['/public/doctors/dr-test'] = () => Response.json(doctor({ contactNumber: '+91 00000-00001;x' }));
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see('REG-77');
    expect(app.element.querySelector('a[href="tel:+910000000001"]')).toBeTruthy();
  });
});

describe('P3: clinic', () => {
  it('shows the address, a call button, a map link and the doctors, and opens a doctor', async () => {
    app = await openApp('/clinics/clinic-1');
    await see('1 Test Road, Kolkata, West Bengal', 'Dr. Test', '4.6 from 12 reviews', en['patient.clinic.noHours']);
    expect(app.element.querySelector('a[href="tel:+910000000001"]')).toBeTruthy();
    expect(app.element.querySelector('a[href^="https://www.google.com/maps/"]')!.getAttribute('rel')).toContain('noreferrer');
    await app.press(app.button('Dr. Test'));
    expect(app.address()).toBe('/clinics/clinic-1/doctors/dr-test');
  });

  it('says when it is open today, or that it is closed today', async () => {
    const weekday = new Date(`${TODAY}T00:00:00Z`).getUTCDay() || 7;
    handlers['/public/clinics/clinic-1'] = () =>
      Response.json(clinic({ openingHours: [{ weekday, opens: '17:00', closes: '20:30' }, { weekday, opens: '09:00', closes: '13:00' }] }));
    app = await openApp('/clinics/clinic-1');
    await see('Open today: 09:00 am – 01:00 pm, 05:00 pm – 08:30 pm');
    await app.close();

    handlers['/public/clinics/clinic-1'] = () => Response.json(clinic({ openingHours: [{ weekday: (weekday % 7) + 1, opens: '09:00', closes: '13:00' }] }));
    app = await openApp('/clinics/clinic-1');
    await see(en['ui.clinic.closed']);
  });

  it('says that an unknown clinic does not exist', async () => {
    app = await openApp('/clinics/gone');
    await see(en['ui.notFound.title']);
  });
});

describe('P4: doctor', () => {
  const free = at(addDays(TODAY, 2), '09:30');
  const withTimes = (nextFreeAt: string) => {
    handlers['/public/doctors/dr-test'] = () => Response.json(doctor({ clinics: [clinicCard(1, { nextFreeAt })], consultationFee: 500 }));
    handlers['/public/doctors/dr-test/slots'] = (query) =>
      Response.json(query.get('date') === indiaDay(nextFreeAt) ? [{ id: 's1', startAt: nextFreeAt, endAt: nextFreeAt }] : []);
  };

  it('shows the registration, the rating with the hidden count, and the fee', async () => {
    withTimes(free);
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see(en['common.label.verifiedDoctor'], 'BDS', 'Reg. no. REG-77', 'Test Dental Council', '4.6 from 12 reviews', '2 hidden, still counted', '₹500, pay at the clinic');
  });

  it('starts with the first day that has a free time, and opens the booking of a time', async () => {
    withTimes(free);
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see('09:30 am');
    expect(asked('/public/doctors/dr-test/slots')).toEqual([{ clinicId: 'c1', date: addDays(TODAY, 2) }]);
    const days = [...app.element.querySelectorAll<HTMLButtonElement>(`[aria-label="${en['ui.days.label']}"] button`)];
    expect(days).toHaveLength(14);
    expect(days.slice(0, 4).map((day) => day.disabled)).toEqual([true, true, false, false]);

    await app.press(days[3]);
    await see(en['ui.slots.none']);
    // The first free day is before this one, so it is not the next one.
    expect(app.text()).not.toContain('Next free day');
    await app.press(days[2]);
    await app.until(() => expect(app.button('09:30 am')).toBeTruthy());
    await app.press(app.button('09:30 am'));
    expect(app.address() + app.query()).toBe(`/clinics/clinic-1/doctors/dr-test/book/s1?date=${addDays(TODAY, 2)}`);
    // Booking comes with UI-03. Until then it asks for no personal details.
    await see(en['ui.notReady.title']);
    expect(app.element.querySelector('input')).toBeNull();
  });

  it('starts the days at the first free time when that is weeks away', async () => {
    withTimes(at(addDays(TODAY, 40), '10:00'));
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see('10:00 am');
    expect(app.element.querySelector<HTMLButtonElement>(`[aria-label="${en['ui.days.label']}"] button`)!.getAttribute('aria-pressed')).toBe('true');
  });

  it('says that there is no free time here, and shows the other clinic', async () => {
    handlers['/public/doctors/dr-test'] = () => Response.json(doctor({ clinics: [clinicCard(1), clinicCard(2, { nextFreeAt: free })] }));
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see(en['patient.doctor.noFree'], en['patient.doctor.askFee'], en['patient.doctor.otherClinics']);
    expect(asked('/public/doctors/dr-test/slots')).toEqual([]);
    await app.press([...app.element.querySelectorAll('button')].find((b) => b.textContent!.startsWith('Test Clinic 2'))!);
    expect(app.address()).toBe('/clinics/clinic-2/doctors/dr-test');
    await app.until(() => expect(asked('/public/doctors/dr-test/slots')).toHaveLength(1));
  });

  it('shows the reviews with the answer of the clinic, and asks for none when there are none', async () => {
    handlers['/public/doctors/dr-test/reviews'] = () =>
      Response.json({ items: [{ id: 'r1', rating: 4, text: 'Short wait', author: 'Test P.', createdAt: free, visible: true, reply: { text: 'Thank you', at: free } }], hiddenCount: 2, nextCursor: null });
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see('Short wait', 'Test P.', 'Thank you');
    await app.close();

    calls = [];
    handlers['/public/doctors/dr-test'] = () => Response.json(doctor({ ratingAverage: null, ratingCount: 0, hiddenReviewCount: 0 }));
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see(en['patient.doctor.noReviews']);
    expect(asked('/public/doctors/dr-test/reviews')).toEqual([]);
  });

  it('makes a link only from an https address', async () => {
    handlers['/public/doctors/dr-test'] = () =>
      Response.json(doctor({ links: [{ label: 'Good site', url: 'https://example.com/me' }, { label: 'Bad site', url: 'javascript:alert(1)' }] }));
    app = await openApp('/clinics/clinic-1/doctors/dr-test');
    await see('Good site');
    expect(app.text()).not.toContain('Bad site');
  });

  it('says that a doctor who does not work at this clinic is not there', async () => {
    app = await openApp('/clinics/clinic-9/doctors/dr-test');
    await see(en['ui.notFound.title']);
  });
});

// Every screen needs loading, error with retry, and offline (DESIGN_BRIEF, part 4). A screen has one row for each thing it loads.
describe('while there is no answer yet, or none at all', () => {
  const soon = at(addDays(TODAY, 2), '09:30');
  const doctorAddress = '/clinics/clinic-1/doctors/dr-test';
  const review = { id: 'r1', rating: 4, text: 'Short wait', author: 'Test P.', createdAt: soon, visible: true };
  const parts: [string, string, string, () => Response, string][] = [
    ['P1, the specialties', '/', '/categories', () => Response.json([category(DENTIST, 'Dentist')]), 'Dentist'],
    ['P2, the clinics', '/search?q=700029', '/search/clinics', () => page([clinicCard(1)]), 'Test Clinic 1'],
    ['P3, the clinic', '/clinics/clinic-1', '/public/clinics/clinic-1', () => Response.json(clinic()), '1 Test Road'],
    ['P4, the doctor', doctorAddress, '/public/doctors/dr-test', () => Response.json(doctor()), 'REG-77'],
    ['P4, the times', doctorAddress, '/public/doctors/dr-test/slots', () => Response.json([{ id: 's1', startAt: at(addDays(TODAY, 2), '09:50'), endAt: at(addDays(TODAY, 2), '10:00') }]), '09:50 am'],
    ['P4, the reviews', doctorAddress, '/public/doctors/dr-test/reviews', () => Response.json({ items: [review], hiddenCount: 0, nextCursor: null }), 'Short wait'],
  ];
  const isLoading = () => [...app.element.querySelectorAll('[role="status"]')].some((one) => one.textContent === en['common.label.loading']);
  const prepare = (path: string) => {
    if (path.endsWith('/slots')) handlers['/public/doctors/dr-test'] = () => Response.json(doctor({ clinics: [clinicCard(1, { nextFreeAt: soon })] }));
  };

  it.each(parts)('%s: shows that it is loading', async (_name, address, path, answer, content) => {
    prepare(path);
    let give!: (response: Response) => void;
    handlers[path] = () => new Promise<Response>((resolve) => { give = resolve; });
    app = await openApp(address);
    await app.until(() => expect(asked(path)).toHaveLength(1));
    expect(isLoading()).toBe(true);
    expect(app.text()).not.toContain(content);
    give(answer());
    await see(content);
    expect(isLoading()).toBe(false);
  });

  it.each(parts)('%s: says that it failed, and tries again', async (_name, address, path, answer, content) => {
    prepare(path);
    handlers[path] = () => refuse(429, 'RATE_LIMITED');
    app = await openApp(address);
    await see(en['ui.error.title']);
    expect(app.element.querySelector('[role="alert"]')!.textContent).toContain(en['ui.error.title']);
    handlers[path] = answer;
    await app.press(app.button(en['common.action.retry']));
    await see(content);
    expect(app.text()).not.toContain(en['ui.error.title']);
  });

  it.each(parts)('%s: says that there is no internet', async (_name, address, path) => {
    prepare(path);
    vi.stubGlobal('navigator', Object.create(navigator, { onLine: { value: false } }));
    handlers[path] = () => Promise.reject(new TypeError('Failed to fetch'));
    app = await openApp(address);
    // The app tries three times before it gives up.
    await vi.waitFor(() => see(en['ui.offline.title'], en['ui.offline.help']), { timeout: 8000 });
    expect(app.text()).not.toContain(en['ui.error.title']);
  }, 12_000);

  it('P3: says what to do when the clinic has no doctors', async () => {
    handlers['/public/clinics/clinic-1'] = () => Response.json(clinic({ doctors: [] }));
    app = await openApp('/clinics/clinic-1');
    await see(en['patient.clinic.noDoctors'], en['patient.clinic.noDoctorsHelp']);
  });
});
