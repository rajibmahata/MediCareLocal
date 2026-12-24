import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import App from './App.tsx';
import { registerServiceWorker } from './pwa/registerServiceWorker';
import { startLanguage } from './shared/i18n/store';
import './index.css';

if (import.meta.env.PROD) registerServiceWorker();

const root = createRoot(document.getElementById('root')!);

async function start() {
  await startLanguage();
  if (__DEMO__ && window.location.pathname === '/components') {
    const { ComponentsPage } = await import('./demo/ComponentsPage');
    root.render(<StrictMode><ComponentsPage /></StrictMode>);
    return;
  }
  root.render(<StrictMode><App /></StrictMode>);
}

void start();
