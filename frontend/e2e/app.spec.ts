import { expect, test, type Page } from '@playwright/test';
import { outsideTheScreen } from './screens';
import appConfig from '../app.config.json' with { type: 'json' };

const CLINIC = 'Demo Family Clinic';
const searchBox = (page: Page) => page.getByPlaceholder(/6-digit PIN code/);

test.beforeEach(async ({ page }) => {
  await page.goto('/');
});

// QA-MIG-01
test('a patient searches by PIN code and opens a clinic', async ({ page }) => {
  await expect(page.getByRole('heading', { name: appConfig.name })).toBeVisible();
  await expect(searchBox(page)).toHaveValue('');

  await searchBox(page).fill('000000');
  await expect(page.getByRole('heading', { name: CLINIC })).toBeHidden();

  await searchBox(page).fill('560034');
  await page.getByRole('heading', { name: CLINIC }).click();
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
  await page.getByRole('heading', { name: CLINIC }).click();
  await expect(page).toHaveURL(/\/clinics\/[^/]+$/);
  await page.getByRole('main').getByRole('button', { name: 'Book', exact: true }).first().click();
  await expect(page).toHaveURL(/\/clinics\/[^/]+\/doctors\/[^/]+$/);
  const doctor = page.url();
  await page.goBack();
  await expect(page).toHaveURL(/\/clinics\/[^/]+$/);

  await page.goto(doctor);
  await expect(page.getByRole('button', { name: 'Tomorrow' })).toBeVisible();
  await page.goto('/there-is-no-such-page');
  await expect(page.getByRole('button', { name: 'Find a doctor' }).first()).toBeVisible();
});

// QA-MIG-02
test('a visitor books from an empty form and then sees only that booking', async ({ page }) => {
  await expect(page.getByText('Every person and clinic here is invented')).toBeVisible();
  await page.getByRole('button', { name: 'My bookings', exact: true }).click();
  await expect(page.getByText('Sign in to see your bookings.')).toBeVisible();
  await page.getByRole('button', { name: 'Find a doctor' }).click();

  await page.getByRole('button', { name: 'Book', exact: true }).first().click();
  await page.locator('button:enabled', { hasText: /\d{2}:\d{2} [ap]m/i }).first().click();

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
  await page.getByRole('button', { name: 'Show doctors' }).click();
  await expect(page.getByRole('link', { name: 'Call 112' })).toHaveAttribute('href', 'tel:112');
  await expect(page.getByText('This is not medical advice.')).toBeVisible();
  expect(sent.filter((text) => /chest/i.test(text))).toEqual([]);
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
