import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { createHash } from 'crypto';
import { readFileSync } from 'fs';
import path from 'path';
import { defineConfig, type Plugin } from 'vite';
import appConfig from './app.config.json';

const manifest = {
  name: appConfig.name,
  short_name: appConfig.name,
  description: 'Find clinics and doctors near you and book a serial number.',
  start_url: '/',
  scope: '/',
  display: 'standalone',
  background_color: '#f8f9ff',
  theme_color: '#003d9b',
  icons: [
    { src: '/icon-192.png', sizes: '192x192', type: 'image/png', purpose: 'any' },
    { src: '/icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'any' },
    { src: '/icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
  ],
};

/** Puts the product name in the page and the manifest, and the list of built files in the service worker. */
function appShell(): Plugin {
  const staticFiles = ['/icon-192.png', '/icon-512.png', '/images/clinic.svg'];
  return {
    name: 'app-shell',
    transformIndexHtml: (html) => html.replaceAll('%APP_NAME%', appConfig.name),
    configureServer(server) {
      server.middlewares.use('/manifest.webmanifest', (_req, res) => {
        res.setHeader('Content-Type', 'application/manifest+json');
        res.end(JSON.stringify(manifest));
      });
    },
    generateBundle: {
      order: 'post',
      handler(_options, bundle) {
        const manifestText = JSON.stringify(manifest, null, 2);
        const built = Object.keys(bundle).filter((file) => file.startsWith('assets/') && !file.endsWith('.map'));
        const files = ['/', '/manifest.webmanifest', ...staticFiles, ...built.map((file) => `/${file}`)];
        const worker = readFileSync(path.resolve(__dirname, 'src/pwa/sw.js'), 'utf8');

        const hash = createHash('sha256').update(worker).update(manifestText).update(files.join());
        hash.update(readFileSync(path.resolve(__dirname, 'index.html')));
        staticFiles.forEach((file) => hash.update(readFileSync(path.join(__dirname, 'public', file))));

        this.emitFile({ type: 'asset', fileName: 'manifest.webmanifest', source: manifestText });
        this.emitFile({
          type: 'asset',
          fileName: 'sw.js',
          source: worker
            .replace('__VERSION__', hash.digest('hex').slice(0, 12))
            .replace('__FILES__', JSON.stringify(files)),
        });
      },
    },
  };
}

export default defineConfig(({ mode }) => {
  const isDemo = mode === 'demo';
  return {
    plugins: [react(), tailwindcss(), appShell()],
    define: { __DEMO__: JSON.stringify(isDemo) },
    build: { outDir: isDemo ? 'dist-demo/client' : 'dist/client' },
    resolve: {
      alias: {
        '@': path.resolve(__dirname, '.'),
      },
    },
  };
});
