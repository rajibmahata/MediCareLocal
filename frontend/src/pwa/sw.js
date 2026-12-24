// Offline copy of the app. The build fills in the version and the file list (see vite.config.ts).
//
// Only the app's own files are kept. Answers from /api are never kept, because they can hold
// personal data or free times that are out of date.
const CACHE = 'app-shell-__VERSION__';
const FILES = __FILES__;

self.addEventListener('install', (event) => {
  event.waitUntil(caches.open(CACHE).then((cache) => cache.addAll(FILES)));
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((names) => Promise.all(names.filter((name) => name !== CACHE).map((name) => caches.delete(name))))
      .then(() => self.clients.claim()),
  );
});

// The new version waits until the person asks for it, so a booking is never interrupted.
self.addEventListener('message', (event) => {
  if (event.data && event.data.type === 'START_NEW_VERSION') self.skipWaiting();
});

self.addEventListener('fetch', (event) => {
  const { request } = event;
  const url = new URL(request.url);
  if (request.method !== 'GET' || url.origin !== self.location.origin || url.pathname.startsWith('/api')) return;

  if (request.mode === 'navigate') {
    event.respondWith(fetch(request).catch(() => caches.match('/', { cacheName: CACHE })));
    return;
  }

  if (FILES.includes(url.pathname)) {
    event.respondWith(caches.match(url.pathname, { cacheName: CACHE }).then((saved) => saved || fetch(request)));
  }
});
