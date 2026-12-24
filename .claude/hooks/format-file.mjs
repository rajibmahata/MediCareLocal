// Formats one changed file with a tool that is already installed. Never blocks.
// C# is formatted by /verify-task, because dotnet format is slow on every edit.
import { execFileSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { readInput } from './lib.mjs';

const input = readInput();
const file = input.tool_input?.file_path ?? '';
const path = file.replaceAll('\\', '/');
const root = process.env.CLAUDE_PROJECT_DIR ?? input.cwd ?? process.cwd();

try {
  if (path.includes('/frontend/') && /\.(tsx?|css|json)$/.test(path)) {
    const prettier = join(root, 'frontend/node_modules/prettier/bin/prettier.cjs');
    if (existsSync(prettier)) execFileSync(process.execPath, [prettier, '--write', file], { stdio: 'ignore' });
  } else if (path.includes('/ai-service/') && path.endsWith('.py')) {
    execFileSync('ruff', ['format', file], { stdio: 'ignore' });
  }
} catch { /* A half written file cannot be formatted yet. That is fine. */ }
