import { readdirSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { expect, it } from 'vitest';

// QA-MIG-03: no screen reaches the browser database. Only the demo behind the hooks does, until MIG-03.

it('no screen, hook or page imports the browser database', () => {
  const src = path.resolve(__dirname, '..');
  const mayImport = ['demo', 'services', 'server', '__tests__'];
  const files = readdirSync(src, { recursive: true, encoding: 'utf8' })
    .filter((file) => /\.tsx?$/.test(file) && !mayImport.includes(file.split(path.sep)[0]));
  expect(files.length).toBeGreaterThan(50);
  const wrong = files.filter((file) => /services\/(db|authService)'|\b(dbService|authService)\b/.test(readFileSync(path.join(src, file), 'utf8')));
  expect(wrong).toEqual([]);
});
