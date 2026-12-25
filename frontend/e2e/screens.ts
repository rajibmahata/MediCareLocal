import AxeBuilder from '@axe-core/playwright';
import { expect, type Page } from '@playwright/test';
import bn from '../src/shared/i18n/locales/bn.json' with { type: 'json' };
import en from '../src/shared/i18n/locales/en.json' with { type: 'json' };
import hi from '../src/shared/i18n/locales/hi.json' with { type: 'json' };

export const texts = { en, hi, bn };
export type Language = keyof typeof texts;
type Key = keyof typeof en;

/** Opens the app in one language, as a person who chose it before. */
export async function openIn(page: Page, language: Language, path = '/') {
  page.setDefaultTimeout(8_000);
  await page.addInitScript((code) => localStorage.setItem('app_language', code), language);
  await page.goto(path);
  await page.locator(`html[lang="${language}"]`).waitFor();
}

/** Things that stick out of the screen, unless they are in a part that scrolls or cuts them off on its own. */
export const outsideTheScreen = (page: Page): Promise<string[]> =>
  // A phone browser makes the window wider when something sticks out, so the width comes from the test.
  page.evaluate((width) => {
    const isCut = (e: Element | null): boolean =>
      e !== null && e !== document.body && e !== document.documentElement && (getComputedStyle(e).overflowX !== 'visible' || isCut(e.parentElement));
    return [...document.querySelectorAll('body *')]
      .filter((e) => {
        const { left, right, width: own } = e.getBoundingClientRect();
        return own > 1 && (right > width + 1 || left < -1) && !isCut(e.parentElement);
      })
      .map((e) => e.outerHTML.slice(0, 160))
      .slice(-3);
  }, page.viewportSize()!.width);

export async function expectNoSeriousProblem(page: Page, screen: string) {
  const { violations } = await new AxeBuilder({ page }).analyze();
  const serious = violations
    .filter((v) => v.impact === 'serious' || v.impact === 'critical')
    .flatMap((v) => v.nodes.map((node) => `${v.id}: ${node.html.slice(0, 160)} ${node.any[0]?.message ?? ''}`));
  expect.soft(serious, screen).toEqual([]);
}

/** Goes through every screen of the app and calls `look` on each one. */
export async function visitEveryScreen(page: Page, language: Language, look: (screen: string) => Promise<void>) {
  const t = (key: Key) => texts[language][key];
  const press = (key: Key) => page.getByRole('button', { name: t(key), exact: true }).first().click();
  // A tab may end with a number, such as "Today ({count})".
  const openTabs = async (tabs: Key[]) => {
    for (const tab of tabs) {
      await page.getByRole('main').getByRole('button', { name: t(tab).split('{')[0].trim() }).first().click();
      await look(tab);
    }
  };
  const viewAs = async (name: string) => {
    await page.getByLabel(t('demo.bar.viewAs')).selectOption({ label: name });
    await page.getByRole('main').waitFor();
  };

  await page.getByText(t('demo.bar.tools')).click();
  await page.getByRole('heading', { name: t('patient.home.chooseSpecialty') }).waitFor();
  await page.getByRole('main').locator('button[aria-pressed]').first().click();
  await look('home');
  const searchFor = async (text: string) => {
    await page.getByLabel(t('patient.home.searchLabel')).fill(text);
    await press('ui.search.button');
  };
  const openDoctor = async () => {
    await searchFor('560034');
    await page.getByRole('button', { name: 'Demo Family Clinic' }).click();
    await page.getByRole('button', { name: 'Dr. Asha Demo' }).click();
    await page.getByRole('group', { name: t('ui.slots.label') }).waitFor();
  };
  await searchFor('1');
  await look('home with a wrong PIN code');
  await searchFor('743372');
  await page.getByText(t('patient.search.nearestAreas')).waitFor();
  await look('nearest areas');
  await page.getByRole('button', { name: t('ui.filter.open') }).click();
  await look('filters');
  await page.getByRole('dialog').getByRole('button', { name: t('ui.filter.reset') }).click();
  await page.getByRole('dialog').getByRole('button', { name: t('ui.filter.apply') }).click();
  await page.getByLabel(t('patient.home.searchLabel')).fill('Kora');
  await page.getByRole('list', { name: t('patient.home.choosePlace') }).waitFor();
  await look('places while typing');
  await searchFor('560034');
  await page.getByRole('button', { name: 'Demo Family Clinic' }).waitFor();
  await look('results');
  await page.getByRole('button', { name: 'Demo Family Clinic' }).click();
  await page.getByText(t('patient.clinic.allHours')).click();
  await look('clinic');
  await page.getByRole('button', { name: 'Dr. Asha Demo' }).click();
  await page.getByRole('group', { name: t('ui.slots.label') }).waitFor();
  await look('doctor');
  await page.getByRole('group', { name: t('ui.slots.label') }).getByRole('button').first().click();
  await page.getByRole('timer').waitFor();
  await look('booking');
  await page.getByRole('button', { name: t('patient.booking.confirm') }).click();
  await look('booking with errors');

  await press('auth.signIn.button');
  for (const role of ['auth.signIn.patient', 'auth.signIn.doctor', 'auth.signIn.clinic'] as const) {
    await page.getByRole('dialog').getByRole('button', { name: t(role), exact: true }).click();
    await look(`sign in, ${role}`);
  }
  await page.getByRole('dialog').getByRole('button', { name: t('auth.doctor.register') }).or(page.getByRole('dialog').getByRole('button', { name: t('auth.clinic.register') })).first().click();
  await look('register');
  await page.getByRole('dialog').getByRole('button', { name: t('common.action.close') }).first().click();

  for (const [button, screen] of [['app.menu.privacy', 'privacy of a visitor'], ['app.menu.myBookings', 'bookings of a visitor']] as const) {
    await press(button);
    await look(screen);
  }
  await press('app.install.button');
  await look('install');
  await page.getByRole('dialog').getByRole('button', { name: t('common.action.close') }).first().click();

  await viewAs('Demo Patient One');
  await press('app.menu.privacy');
  await look('privacy');
  await page.getByRole('navigation').getByRole('button', { name: t('app.menu.findCare') }).click();
  await openDoctor();
  await page.getByRole('group', { name: t('ui.slots.label') }).getByRole('button').first().click();
  await page.getByRole('checkbox').check();
  await press('patient.booking.confirm');
  await page.getByRole('heading', { name: t('patient.booking.confirmed') }).waitFor();
  await look('booking confirmed');
  await press('patient.booking.seeBookings');
  await look('bookings');
  await page.getByRole('button', { name: t('patient.bookings.cancel') }).first().click();
  await look('question before cancelling');
  await page.getByRole('alertdialog').getByRole('button', { name: t('patient.bookings.cancelNo') }).click();
  await page.getByRole('navigation').getByRole('button', { name: t('app.menu.myAccount') }).click();
  await look('account');

  await viewAs('Dr. Asha Demo');
  await openTabs(['doctor.portal.tabToday', 'doctor.portal.tabSlots', 'doctor.portal.tabProfile', 'doctor.portal.tabReviews']);
  await openTabs(['doctor.portal.tabSlots']);
  for (const button of ['doctor.slots.add', 'doctor.slots.cancelDay'] as const) {
    await press(button);
    await look(button);
    await page.getByRole('button', { name: t('common.action.cancel'), exact: true }).or(page.getByRole('button', { name: t('common.action.close'), exact: true })).first().click();
  }
  await openTabs(['doctor.portal.tabToday']);
  await press('doctor.queue.finish');

  await viewAs('Demo Patient One');
  await page.getByRole('navigation').getByRole('button', { name: t('app.menu.myBookings') }).click();
  await press('patient.bookings.leaveReview');
  await look('review form');

  await viewAs('Demo Family Clinic');
  await look('clinic desk');
  await page.getByRole('button', { name: t('clinic.desk.addDoctor') }).first().click();
  await look('add a doctor');

  await viewAs('Demo Admin');
  await openTabs(['admin.portal.tabApprovals', 'admin.portal.tabSpecialties', 'admin.portal.tabRequests', 'admin.portal.tabAudit', 'admin.portal.tabLogs', 'admin.portal.tabApi']);
  await openTabs(['admin.portal.tabApprovals']);
  await page.getByRole('button', { name: t('common.action.reject') }).first().click();
  await look('question before rejecting');
  await page.getByRole('alertdialog').getByRole('button', { name: t('common.action.cancel') }).click();

  await page.getByRole('button', { name: t('app.menu.messages') }).or(page.getByRole('button', { name: t('app.menu.openMessages').split('{')[0].trim() })).first().click();
  await look('messages');
}
