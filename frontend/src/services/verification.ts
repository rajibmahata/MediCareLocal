import { DEMO_CODE } from '../demo/demoCode';

/**
 * Checks a one-time code. Nothing sends real codes yet, so outside a demo build no code is right.
 */
export function isCodeCorrect(code: string): boolean {
  return __DEMO__ && code.trim() === DEMO_CODE;
}
