import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { openIn, outsideTheScreen, texts, visitEveryScreen, type Language } from './screens';

// QA-UI-01: no serious problem on any screen, and everything works at 320 px, at 200 % zoom and by keyboard.

test.describe.configure({ mode: 'parallel' });
test.setTimeout(90_000);

async function expectNoSeriousProblem(page: Page, screen: string) {
  const { violations } = await new AxeBuilder({ page }).analyze();
  const serious = violations
    .filter((v) => v.impact === 'serious' || v.impact === 'critical')
    .flatMap((v) => v.nodes.map((node) => `${v.id}: ${node.html.slice(0, 160)} ${node.any[0]?.message ?? ''}`));
  expect.soft(serious, screen).toEqual([]);
}

async function expectFits(page: Page, screen: string) {
  expect.soft(await outsideTheScreen(page), screen).toEqual([]);
}

test('axe finds nothing serious on any screen', async ({ page }) => {
  await openIn(page, 'en');
  await visitEveryScreen(page, 'en', (screen) => expectNoSeriousProblem(page, screen));
});

for (const language of ['en', 'hi', 'bn'] as Language[]) {
  test(`every screen fits in 320 px and at 200 % zoom (${language})`, async ({ page, isMobile }) => {
    // A 1280 px window at 200 % zoom has room for 640 px.
    await page.setViewportSize(isMobile ? { width: 320, height: 640 } : { width: 640, height: 400 });
    await openIn(page, language);
    await visitEveryScreen(page, language, (screen) => expectFits(page, screen));
  });

  test(`the components page has no serious problem and fits (${language})`, async ({ page }) => {
    await openIn(page, language, '/components');
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(texts[language]['preview.page.title']);
    await expectNoSeriousProblem(page, 'components');
    await page.setViewportSize({ width: 320, height: 640 });
    await expectFits(page, 'components');
    const small = await page.locator('main button:visible, main select:visible, main input:visible:not([type="checkbox"])').evaluateAll((all) =>
      all.filter((e) => e.getBoundingClientRect().height < 47.5).map((e) => e.outerHTML.slice(0, 160)),
    );
    expect(small).toEqual([]);
  });
}

test('the shared window works by keyboard', async ({ page }) => {
  await openIn(page, 'en', '/components');
  const opener = page.getByRole('button', { name: 'Open it' });
  await opener.focus();
  await page.keyboard.press('Enter');
  const dialog = page.getByRole('alertdialog', { name: 'Cancel this booking?' });
  await expect(dialog).toBeVisible();
  for (let i = 0; i < 6; i++) {
    await page.keyboard.press('Tab');
    const place = await page.evaluate(() => (document.activeElement === document.body ? 'browser' : document.activeElement?.closest('dialog') ? 'dialog' : 'page'));
    expect(place).not.toBe('page');
  }
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();
  await expect(opener).toBeFocused();
});

test('a person can search and open a clinic by keyboard', async ({ page }) => {
  await openIn(page, 'en');
  await page.getByLabel(texts.en['patient.home.searchLabel']).focus();
  await page.keyboard.type('560034');
  await expect(page.getByRole('button', { name: texts.en['patient.home.viewClinic'] }).first()).toBeVisible();
  const reached = await (async () => {
    for (let i = 0; i < 60; i++) {
      await page.keyboard.press('Tab');
      const text = await page.evaluate(() => document.activeElement?.textContent?.trim() ?? '');
      if (text.includes(texts.en['patient.home.viewClinic'])) return true;
    }
    return false;
  })();
  expect(reached).toBe(true);
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Demo Family Clinic', level: 2 })).toBeVisible();
});

// QA-I18N-02
test('a language chosen by hand stays after a reload and when the location changes', async ({ page, context }) => {
  await page.goto('/');
  await page.getByLabel('Language').selectOption('bn');
  await expect(page.getByRole('button', { name: texts.bn['app.menu.findCare'] })).toBeVisible();

  await context.grantPermissions(['geolocation']);
  await context.setGeolocation({ latitude: 28.61, longitude: 77.21 });
  await page.getByRole('button', { name: texts.bn['patient.home.detectLocation'] }).click();
  await expect(page.locator('html')).toHaveAttribute('lang', 'bn');

  await page.reload();
  await expect(page.locator('html')).toHaveAttribute('lang', 'bn');
  await expect(page.getByRole('button', { name: texts.bn['app.menu.findCare'] })).toBeVisible();
});

test.describe('a browser in Hindi', () => {
  test.use({ locale: 'hi-IN' });
  test('starts in Hindi', async ({ page }) => {
    await page.goto('/');
    await expect(page.locator('html')).toHaveAttribute('lang', 'hi');
    await expect(page.getByRole('button', { name: texts.hi['app.menu.findCare'] })).toBeVisible();
  });
});
