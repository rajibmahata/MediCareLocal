import { expect, test, type Locator, type Page } from '@playwright/test';
import { expectNoSeriousProblem, openIn, outsideTheScreen, texts, visitEveryScreen, type Language } from './screens';

// QA-UI-01: no serious problem on any screen, and everything works at 320 px, at 200 % zoom and by keyboard.

test.describe.configure({ mode: 'parallel' });
test.setTimeout(90_000);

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
  await page.keyboard.press('Enter');
  await expect(page.getByRole('button', { name: 'Demo Family Clinic' })).toBeVisible();
  const reached = await (async () => {
    for (let i = 0; i < 60; i++) {
      await page.keyboard.press('Tab');
      const text = await page.evaluate(() => document.activeElement?.textContent?.trim() ?? '');
      if (text === 'Demo Family Clinic') return true;
    }
    return false;
  })();
  expect(reached).toBe(true);
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Demo Family Clinic', level: 2 })).toBeVisible();
});

test('a person can filter the clinics and choose a time by keyboard', async ({ page }) => {
  await openIn(page, 'en', '/search?q=560034');
  await page.getByRole('button', { name: 'Demo Family Clinic' }).waitFor();
  const tabTo = async (target: Locator) => {
    for (let i = 0; i < 80; i++) {
      if (await target.evaluate((e) => e === document.activeElement)) return;
      await page.keyboard.press('Tab');
    }
    await expect(target).toBeFocused({ timeout: 1 });
  };
  const filters = page.getByRole('button', { name: 'Filters' });
  await tabTo(filters);
  await page.keyboard.press('Enter');
  await tabTo(page.getByLabel(texts.en['patient.filter.available']));
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('ArrowDown');
  await tabTo(page.getByRole('button', { name: texts.en['ui.filter.apply'] }));
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL('/search?q=560034&available=week');
  await expect(filters).toBeFocused();

  await tabTo(page.getByRole('button', { name: 'Demo Family Clinic' }));
  await page.keyboard.press('Enter');
  await tabTo(page.getByRole('button', { name: 'Dr. Asha Demo' }));
  await page.keyboard.press('Enter');
  const time = page.getByRole('group', { name: texts.en['ui.slots.label'] }).getByRole('button').first();
  await time.waitFor();
  await tabTo(time);
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/book\//);
});

// QA-I18N-02
test('a language chosen by hand stays after a reload and when the location changes', async ({ page, context }) => {
  await page.goto('/');
  await page.getByLabel('Language').selectOption('bn');
  await expect(page.getByRole('button', { name: texts.bn['app.menu.findCare'], exact: true })).toBeVisible();

  await context.grantPermissions(['geolocation']);
  await context.setGeolocation({ latitude: 28.61, longitude: 77.21 });
  await page.getByRole('button', { name: texts.bn['patient.home.detectLocation'] }).click();
  await expect(page.locator('html')).toHaveAttribute('lang', 'bn');

  await page.reload();
  await expect(page.locator('html')).toHaveAttribute('lang', 'bn');
  await expect(page.getByRole('button', { name: texts.bn['app.menu.findCare'], exact: true })).toBeVisible();
});

test.describe('a browser in Hindi', () => {
  test.use({ locale: 'hi-IN' });
  test('starts in Hindi', async ({ page }) => {
    await page.goto('/');
    await expect(page.locator('html')).toHaveAttribute('lang', 'hi');
    await expect(page.getByRole('button', { name: texts.hi['app.menu.findCare'] })).toBeVisible();
  });
});
