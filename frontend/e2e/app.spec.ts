import { expect, test } from '@playwright/test';

// QA-MIG-01: the app works as before after the move to frontend/.

test.beforeEach(async ({ page }) => {
  // Fonts and pictures come from other sites. The test must not depend on them.
  await page.route(/^https:\/\//, (route) => route.abort());
  await page.goto('/');
});

test('a patient searches by PIN code and opens a clinic', async ({ page }) => {
  await expect(page.getByRole('heading', { name: 'MediCareLocal' })).toBeVisible();
  const search = page.getByPlaceholder(/6-digit PIN code/);

  await search.fill('000000');
  await expect(page.getByRole('heading', { name: 'Aarogya Family Clinic & Daycare' })).toBeHidden();

  await search.fill('560034');
  await page.getByRole('heading', { name: 'Aarogya Family Clinic & Daycare' }).click();
  await expect(search).toBeHidden();
  await expect(page.getByText('Aarogya Family Clinic & Daycare').first()).toBeVisible();
});

test('every portal opens without an error', async ({ page }) => {
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(error.message));

  for (const portal of ['Doctor Chamber', 'Clinic Front-Desk', 'Admin Console']) {
    await page.getByRole('button', { name: portal }).click();
    await expect(page.getByPlaceholder(/6-digit PIN code/)).toBeHidden();
    await expect(page.getByRole('main')).not.toBeEmpty();
  }
  await page.getByRole('button', { name: 'Patient Discovery' }).click();
  await expect(page.getByPlaceholder(/6-digit PIN code/)).toBeVisible();
  expect(errors).toEqual([]);
});

test('the demo server still answers', async ({ request }) => {
  const clinics = await request.get('/api/clinics');
  expect(clinics.ok()).toBe(true);
  expect((await clinics.json()).data.length).toBeGreaterThan(0);
  expect((await request.get('/api/does-not-exist')).status()).toBe(404);
});
