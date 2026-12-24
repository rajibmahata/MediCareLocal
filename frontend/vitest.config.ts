import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
import path from 'path';

export default defineConfig({
  plugins: [react()],
  test: {
    environment: 'happy-dom',
    globals: true,
    projects: [
      {
        extends: true,
        define: { __DEMO__: 'true' },
        test: {
          name: 'demo',
          include: ['src/**/*.test.{ts,tsx}'],
          exclude: ['src/**/*.standard.test.{ts,tsx}'],
          setupFiles: ['./src/__tests__/setup.ts'],
        },
      },
      {
        // The build that people get: no demo people, no demo code, no demo tools.
        extends: true,
        define: { __DEMO__: 'false' },
        test: { name: 'standard', include: ['src/**/*.standard.test.{ts,tsx}'] },
      },
    ],
  },
  resolve: {
    alias: {
      '@': path.resolve(__dirname, '.'),
    },
  },
});
