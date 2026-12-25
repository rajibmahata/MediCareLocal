import { defineConfig, devices } from '@playwright/test';

// The demo build has invented clinics and people, so most tests use it.
// The standard build is what a person gets. The local stack has it too, together with the real API:
// docker compose up -d --build --wait
const demoURL = 'http://localhost:3001';
const standardURL = 'http://localhost:3000';
const stackURL = 'http://localhost:8080';
const desktop = { ...devices['Desktop Chrome'], viewport: { width: 1280, height: 800 } };
const phone = { ...devices['Pixel 7'], viewport: { width: 360, height: 740 } };

const server = (name: 'build' | 'build:demo', start: 'start' | 'start:demo', url: string) => ({
  command: `bun run ${name} && bun run ${start}`,
  url: `${url}/api/health`,
  env: { NODE_ENV: 'production', PORT: new URL(url).port },
  reuseExistingServer: !process.env.CI,
  timeout: 120_000,
});

export default defineConfig({
  testDir: './e2e',
  forbidOnly: !!process.env.CI,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: { trace: 'retain-on-failure' },
  projects: [
    { name: 'desktop', testMatch: ['app.spec.ts', 'accessibility.spec.ts'], use: { ...desktop, baseURL: demoURL } },
    { name: 'phone', testMatch: ['app.spec.ts', 'accessibility.spec.ts'], use: { ...phone, baseURL: demoURL } },
    { name: 'standard', testMatch: 'standard.spec.ts', use: { ...phone, baseURL: standardURL } },
    { name: 'stack', testMatch: 'stack.spec.ts', use: { ...phone, baseURL: stackURL } },
  ],
  webServer: [server('build:demo', 'start:demo', demoURL), server('build', 'start', standardURL)],
});
