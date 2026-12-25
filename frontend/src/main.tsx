import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { QueryClientProvider } from '@tanstack/react-query';
import { createBrowserRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { routes } from './app/routes';
import { registerServiceWorker } from './pwa/registerServiceWorker';
import { removeLegacyData } from './services/legacyStorage';
import { startLanguage } from './shared/i18n/store';
import { createQueryClient, forgetWithPerson } from './shared/query/queryClient';
import { session } from './shared/session/session';
import './index.css';

if (import.meta.env.PROD) registerServiceWorker();
removeLegacyData();

const root = createRoot(document.getElementById('root')!);

async function start() {
  const queryClient = createQueryClient();
  forgetWithPerson(queryClient);
  void session.start();
  await startLanguage();
  root.render(
    <StrictMode>
      <QueryClientProvider client={queryClient}>
        <RouterProvider router={createBrowserRouter(routes)} />
      </QueryClientProvider>
    </StrictMode>,
  );
}

void start();
