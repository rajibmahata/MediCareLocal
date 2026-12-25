import { expect, test, type Page } from '@playwright/test';
import { outsideTheScreen } from './screens';
import appConfig from '../app.config.json' with { type: 'json' };

const CLINIC = 'Demo Family Clinic';
const searchBox = (page: Page) => page.getByPlaceholder(/6-digit PIN code/);

const search = async (page: Page, text: string) => {
  await searchBox(page).fill(text);
  await page.getByRole('button', { name: 'Search', exact: true }).click();
};
const openClinic = async (page: Page) => {
  await search(page, '560034');
  await page.getByRole('button', { name: CLINIC }).click();
};
const freeTime = (page: Page) => page.getByRole('group', { name: 'Choose a time' }).getByRole('button').first();

test.beforeEach(async ({ page }) => {
  await page.goto('/');
});

// QA-MIG-01
test('a patient searches by PIN code and opens a clinic', async ({ page }) => {
  await expect(page.getByRole('heading', { name: appConfig.name })).toBeVisible();
  await expect(searchBox(page)).toHaveValue('');

  await search(page, '012345');
  await expect(page.getByText('A PIN code has 6 digits')).toBeVisible();

  await search(page, '560034');
  await expect(page).toHaveURL('/search?q=560034');
  await page.getByRole('button', { name: CLINIC }).click();
  await expect(searchBox(page)).toBeHidden();
  await expect(page.getByRole('main').getByText(CLINIC).first()).toBeVisible();
});

test('every portal opens without an error', async ({ page }) => {
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(error.message));

  await page.getByText('Demo tools').click();
  for (const person of ['Dr. Asha Demo', CLINIC, 'Demo Admin']) {
    await page.getByLabel('View as').selectOption({ label: person });
    await expect(searchBox(page)).toBeHidden();
    await expect(page.getByRole('main')).not.toBeEmpty();
  }
  await page.getByLabel('View as').selectOption({ label: 'Visitor, not signed in' });
  await expect(searchBox(page)).toBeVisible();
  expect(errors).toEqual([]);
});

// QA-MIG-03
test('a patient who opens an admin address is sent away', async ({ page }) => {
  await page.getByText('Demo tools').click();
  await page.getByLabel('View as').selectOption({ label: 'Demo Patient One' });
  // The demo forgets the person when the page loads again, so this goes there without loading.
  for (const address of ['/admin', '/clinic', '/doctor']) {
    await page.evaluate((to) => {
      history.pushState(null, '', to);
      dispatchEvent(new PopStateEvent('popstate'));
    }, address);
    await expect(page).toHaveURL('/');
    await expect(searchBox(page)).toBeVisible();
  }
});

test('every screen has an address, and the back button works', async ({ page }) => {
  await openClinic(page);
  await expect(page).toHaveURL(/\/clinics\/[^/]+$/);
  await page.getByRole('button', { name: 'Dr. Asha Demo' }).click();
  await expect(page).toHaveURL(/\/clinics\/[^/]+\/doctors\/[^/]+$/);
  const doctor = page.url();
  await page.goBack();
  await expect(page).toHaveURL(/\/clinics\/[^/]+$/);
  // The button of the app goes back to the results, with their search.
  await page.getByRole('main').getByRole('button', { name: 'Back', exact: true }).click();
  await expect(page).toHaveURL('/search?q=560034');
  await expect(page.getByRole('button', { name: CLINIC })).toBeVisible();

  await page.goto(doctor);
  await expect(freeTime(page)).toBeVisible();
  await page.goto('/there-is-no-such-page');
  await expect(page.getByRole('button', { name: 'Find a doctor' }).first()).toBeVisible();
});

// QA-MIG-02
test('the back button of the app works after a direct link, and never gets stuck', async ({ page }) => {
  await page.goto('/');
  await page.goto('/search?q=560034');
  await page.getByRole('button', { name: 'Demo Family Clinic' }).click();
  await page.getByRole('button', { name: 'Dr. Bina Demo' }).click();
  await expect(page).toHaveURL(/\/doctors\//);
  const link = page.url();

  // A new tab has no page before this one.
  const tab = await page.context().newPage();
  await tab.goto(link);
  const back = tab.getByRole('button', { name: 'Back', exact: true });
  await tab.getByRole('button', { name: /^Demo Hill Road Clinic/ }).click();
  await expect(tab.getByRole('button', { name: 'Demo Hill Road Clinic', exact: true })).toBeVisible();
  await back.click();
  await expect(tab.getByRole('heading', { name: 'Demo Hill Road Clinic', level: 2 })).toBeVisible();
  await back.click();
  await expect(tab).toHaveURL('/');
});

test('the same search again adds no page to go back to', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: /560034/ }).click();
  await expect(page).toHaveURL('/search?q=560034');
  await page.getByRole('button', { name: 'Search', exact: true }).click();
  await page.goBack();
  await expect(page).toHaveURL('/');
});

test('a visitor books from an empty form and then sees only that booking', async ({ page }) => {
  await expect(page.getByText('Every person and clinic here is invented')).toBeVisible();
  await page.getByRole('button', { name: 'My bookings', exact: true }).click();
  await expect(page.getByText('Sign in to see your bookings.')).toBeVisible();
  await page.getByRole('button', { name: 'Find a doctor' }).click();

  await openClinic(page);
  await page.getByRole('button', { name: 'Dr. Asha Demo' }).click();
  await freeTime(page).click();

  await expect(page.getByLabel('Full name')).toHaveValue('');
  await expect(page.getByLabel('10-digit mobile number')).toHaveValue('');
  await expect(page.getByLabel('Email (optional)')).toHaveValue('');
  await expect(page.getByLabel('6-digit code')).toHaveCount(0);
  await expect(page.getByRole('checkbox')).not.toBeChecked();

  await page.getByLabel('Full name').fill('Test Person');
  await page.getByLabel('10-digit mobile number').fill('0000000099');
  await page.getByRole('button', { name: 'Send code' }).click();
  await page.getByLabel('6-digit code').fill('123456');
  await page.getByRole('button', { name: 'Check code' }).click();
  await page.getByRole('checkbox').check();
  await page.getByRole('button', { name: 'Confirm booking' }).click();
  await expect(page.getByRole('heading', { name: 'Booking confirmed' })).toBeVisible();

  await page.getByRole('button', { name: 'My bookings', exact: true }).click();
  await expect(page.getByText('Serial number')).toHaveCount(1);
});

test('the specialty helper shows 112 for a warning sign and sends nothing', async ({ page }) => {
  const sent: string[] = [];
  page.on('request', (request) => sent.push(request.url() + (request.postData() ?? '')));
  await page.getByLabel('What do you need help with?').fill('chest pain');
  await page.getByRole('button', { name: 'Find the kind of doctor' }).click();
  await expect(page.getByRole('link', { name: 'Call 112' })).toHaveAttribute('href', 'tel:112');
  await expect(page.getByText('This is not medical advice.')).toBeVisible();
  expect(sent.filter((text) => /chest/i.test(text))).toEqual([]);
});

test('filters stay in the address, and the place of the person never does', async ({ page, context }) => {
  await context.grantPermissions(['geolocation']);
  await context.setGeolocation({ latitude: 12.935249, longitude: 77.624512 });
  await page.getByRole('button', { name: 'Use my location' }).click();
  await expect(page.getByRole('button', { name: CLINIC })).toBeVisible();
  await page.getByRole('button', { name: 'Filters' }).click();
  await page.getByLabel('Rating').selectOption('4.5');
  await page.getByRole('button', { name: 'Show results' }).click();
  await expect(page).toHaveURL('/search?near=me&minRating=4.5');
  await page.goBack();
  await expect(page).toHaveURL('/search?near=me');
  await expect(page.getByRole('button', { name: 'Filters', exact: true })).toBeVisible();
});

test('no page is wider than the screen', async ({ page }) => {
  await page.getByText('Demo tools').click();
  for (const person of ['Demo Patient One', 'Dr. Asha Demo', CLINIC, 'Demo Admin']) {
    await page.getByLabel('View as').selectOption({ label: person });
    expect(await outsideTheScreen(page), person).toEqual([]);
  }
});

test('the demo server still answers', async ({ request }) => {
  const clinics = await request.get('/api/clinics');
  expect(clinics.ok()).toBe(true);
  expect((await clinics.json()).data.length).toBeGreaterThan(0);
  expect((await request.get('/api/does-not-exist')).status()).toBe(404);
});
