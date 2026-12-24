/**
 * Earlier versions of the prototype kept sample people with medical details in the browser.
 * This removes that data the first time the new version runs.
 */
const OLD_DATABASE = 'CareLocal_DB_v1';
const OLD_KEY_PREFIX = 'carelocal_';

export function removeLegacyData(): void {
  try {
    window.indexedDB?.deleteDatabase(OLD_DATABASE);
    Object.keys(window.localStorage)
      .filter((key) => key.toLowerCase().startsWith(OLD_KEY_PREFIX))
      .forEach((key) => window.localStorage.removeItem(key));
  } catch {
    // Storage is blocked in this browser, so there is nothing to remove.
  }
}
