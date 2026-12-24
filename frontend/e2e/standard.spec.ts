import { expect, test } from '@playwright/test';
import appConfig from '../app.config.json' with { type: 'json' };

// The build people get: no demo people, no demo code, no demo tools.

test('shows no demo tools and offers no pretend sign-in', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { name: appConfig.name })).toBeVisible();
  await expect(page.getByText(/demo/i)).toHaveCount(0);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByText('Sign-in is not available yet.')).toBeVisible();
  await expect(page.getByRole('dialog').getByRole('textbox')).toHaveCount(0);
});

test('the built files hold no demo person and no demo code', async ({ page, request }) => {
  await page.goto('/');
  const scripts = await page.locator('script[src]').evaluateAll((all) => all.map((s) => s.getAttribute('src') ?? ''));
  expect(scripts.length).toBeGreaterThan(0);
  for (const src of scripts) {
    const code = await (await request.get(src)).text();
    expect(code).not.toMatch(/Demo Patient|Dr\. Asha|DEMO-DOC|123456/);
  }
});

test('the app can be installed: name and icons are there', async ({ page, request }) => {
  await page.goto('/');
  const href = await page.locator('link[rel="manifest"]').getAttribute('href');
  const manifest = await (await request.get(href ?? '')).json();
  expect(manifest.name).toBe(appConfig.name);
  for (const icon of manifest.icons) {
    const answer = await request.get(icon.src);
    expect(answer.headers()['content-type']).toContain('image/');
  }
});

test('opens without internet and keeps no answer from the API', async ({ page, context }) => {
  await page.goto('/');
  await page.evaluate(async () => {
    await navigator.serviceWorker.ready;
    await fetch('/api/health');
  });
  await page.reload();
  const saved = await page.evaluate(async () => {
    const names = await caches.keys();
    const lists = await Promise.all(names.map(async (name) => (await caches.open(name)).keys()));
    return lists.flat().map((r) => new URL(r.url).pathname);
  });
  expect(saved).toContain('/');
  expect(saved.filter((path) => path.startsWith('/api'))).toEqual([]);

  await context.setOffline(true);
  await page.reload();
  await expect(page.getByRole('heading', { name: appConfig.name })).toBeVisible();
  await expect(page.getByText(/You are offline/)).toBeVisible();
});

test('asks no other site for anything, fonts included', async ({ page, baseURL }) => {
  const others: string[] = [];
  page.on('request', (request) => {
    if (/^https?:/.test(request.url()) && !request.url().startsWith(baseURL!)) others.push(request.url());
  });
  await page.goto('/');
  await page.getByLabel('Language').selectOption('bn');
  await expect(page.locator('html')).toHaveAttribute('lang', 'bn');
  await page.waitForLoadState('networkidle');
  expect(others).toEqual([]);
});
