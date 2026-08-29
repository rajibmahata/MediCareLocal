// Setup file for Vitest test runs
import { beforeEach } from 'vitest';
import { dbService } from '../services/db';
import { authService } from '../services/authService';

beforeEach(async () => {
  if (typeof window !== 'undefined' && window.localStorage) {
    window.localStorage.clear();
  }
  await dbService.resetToSeedData();
  authService.resetToDemoProfiles();
});

