type Listener = (updateReady: boolean) => void;

let waitingWorker: ServiceWorker | null = null;
const listeners = new Set<Listener>();

function announce(worker: ServiceWorker): void {
  waitingWorker = worker;
  listeners.forEach((listener) => listener(true));
}

/** Tells the app when a new version is downloaded and waiting. */
export function onUpdateReady(listener: Listener): () => void {
  listeners.add(listener);
  listener(waitingWorker !== null);
  return () => {
    listeners.delete(listener);
  };
}

/** Starts the new version. Call it only when the person asks for it. */
export function applyUpdate(): void {
  if (!waitingWorker) return;
  navigator.serviceWorker.addEventListener('controllerchange', () => window.location.reload(), { once: true });
  waitingWorker.postMessage({ type: 'START_NEW_VERSION' });
}

export function registerServiceWorker(): void {
  if (!('serviceWorker' in navigator)) return;
  window.addEventListener('load', async () => {
    try {
      const registration = await navigator.serviceWorker.register('/sw.js');
      if (registration.waiting && navigator.serviceWorker.controller) announce(registration.waiting);
      registration.addEventListener('updatefound', () => {
        const worker = registration.installing;
        worker?.addEventListener('statechange', () => {
          // Without a controller this is the first visit, so there is no old version to replace.
          if (worker.state === 'installed' && navigator.serviceWorker.controller) announce(worker);
        });
      });
    } catch {
      // The app works without the offline copy.
    }
  });
}
