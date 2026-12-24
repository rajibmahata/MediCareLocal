import express from 'express';
import { existsSync } from 'fs';
import path from 'path';
import { APP_NAME } from './src/config';
import { createBackendApp } from './src/server/app';

async function startServer() {
  const app = createBackendApp();
  const port = Number(process.env.PORT) || 3000;

  // The build puts the web files beside this file. Without them, Vite serves the source files.
  const clientPath = path.join(__dirname, 'client');
  if (existsSync(path.join(clientPath, 'index.html'))) {
    app.use(express.static(clientPath));
    app.get('*', (_req, res) => {
      res.sendFile(path.join(clientPath, 'index.html'));
    });
  } else {
    const { createServer } = await import('vite');
    const vite = await createServer({
      mode: __DEMO__ ? 'demo' : 'development',
      server: { middlewareMode: true },
      appType: 'spa',
    });
    app.use(vite.middlewares);
  }

  app.listen(port, '0.0.0.0', () => {
    console.log(`${APP_NAME} ${__DEMO__ ? '(demo) ' : ''}is running on http://localhost:${port}`);
  });
}

startServer();
