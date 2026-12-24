// Gives Claude the current position in a few lines, so it does not need to explore.
import { execFileSync } from 'node:child_process';
import { join } from 'node:path';

const root = process.env.CLAUDE_PROJECT_DIR ?? process.cwd();
const run = (cmd, args) => {
  try { return execFileSync(cmd, args, { cwd: root, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim(); } catch { return ''; }
};
const tasks = join(root, 'scripts/tasks.mjs');
const changed = run('git', ['status', '--porcelain']).split('\n').filter(Boolean).length;

console.log([
  `Branch: ${run('git', ['branch', '--show-current']) || 'none'}, ${changed} changed files`,
  run(process.execPath, [tasks, 'status']),
  run(process.execPath, [tasks, 'next']),
].join('\n'));
