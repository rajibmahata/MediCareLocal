import { defineConfig, devices } from '@playwright/test';

// server.ts always listens on this port.
const baseURL = 'http://localhost:3000';

// Runs against the production build, so the test sees what a person would get.
export default defineConfig({
  testDir: './e2e',
  forbidOnly: !!process.env.CI,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: { baseURL, trace: 'retain-on-failure' },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'], viewport: { width: 1280, height: 800 } } },
    { name: 'phone', use: { ...devices['Pixel 7'], viewport: { width: 360, height: 740 } } },
  ],
  webServer: {
    command: 'bun run build && bun run start',
    url: `${baseURL}/api/health`,
    env: { NODE_ENV: 'production' },
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
  },
});
