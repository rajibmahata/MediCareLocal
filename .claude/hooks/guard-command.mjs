// Stops commands that are hard to undo or that show secrets.
// This catches accidents. It is not a security wall.
import { execFileSync } from 'node:child_process';
import { block, readInput } from './lib.mjs';

const input = readInput();
const full = input.tool_input?.command ?? '';

const branch = () => {
  try {
    return execFileSync('git', ['branch', '--show-current'], { cwd: input.cwd, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim();
  } catch { return ''; }
};

// Text inside a commit message or a heredoc is not a command.
const cleaned = full
  .replace(/<<-?\s*(['"]?)(\w+)\1[\s\S]*?\n\s*\2\b/g, ' ')
  .replace(/(\s(?:-m|--message|--title|--body)[ =])("(?:[^"\\]|\\.)*"|'[^']*')/g, '$1MSG');

for (const part of cleaned.split(/&&|\|\||[;|\n]/)) {
  const cmd = part.trim();
  const git = /^(?:\w+=\S+\s+)*git\s+(?:-\S+\s+\S+\s+)*?push\b(.*)$/.exec(cmd);
  if (git) {
    const words = git[1].trim().split(/\s+/).filter(Boolean);
    if (words.some((w) => /^(-f|--force|--force-with-lease.*|--mirror)$/.test(w) || w.startsWith('+'))) block('force push is not allowed.');
    const refs = words.filter((w) => !w.startsWith('-')).slice(1);
    const toMain = refs.some((r) => /^(?:.*:)?(?:refs\/heads\/)?(main|master)$/.test(r));
    const implicit = refs.length === 0 || refs.includes('HEAD');
    if (toMain || (implicit && /^(main|master)$/.test(branch()))) block('do not push to main. Push the task branch and open a pull request.');
  }
  if (/\bgit\b.*\s--no-verify\b/.test(cmd)) block('do not skip checks with --no-verify.');
  if (/\bgit\s+reset\s+--hard\b/.test(cmd) || /\bgit\s+clean\s+-\w*f/.test(cmd)) block('this throws away work. Ask the owner to run it.');
  if (/\bdocker[ -]compose\b.*\bdown\b.*(\s-v\b|--volumes\b)/.test(cmd) || /\bdocker\s+volume\s+(rm|prune)\b/.test(cmd) || /\bdocker\s+system\s+prune\b.*--volumes/.test(cmd)) block('this deletes the local database. Ask the owner first.');
  if (/\bdropDatabase\s*\(/.test(cmd)) block('dropping a database is not allowed.');
  if (/\brm\s+(?=.*(?:-\w*r|--recursive))/.test(cmd) && /\s(\/|~|\.|\.\.|\*|\.\/|\$HOME|\/\*|\.git|docs|infra|\.claude)\/?(?=\s|$)/.test(cmd)) block('this would delete too much. Name the exact folder of generated files.');
  if (/\binfra\/scripts\/(deploy|restore|server-setup|tls)\.sh\b/.test(cmd) && !/^(shellcheck|cat|head|tail|less|grep|sed -n|git|bash -n|wc|diff)\b/.test(cmd)) block('server scripts are run by the owner or by CI.');
  // .env.example is fine. .env, .env.local and .env.production are not.
  if (/(^|[\s/'"=<@])\.env(\.(local|production|prod))?(?=$|[\s'"):])/.test(cmd) && !/^cp\s+(-n\s+)?\.env\.example\s+\.env$/.test(cmd) && !/^(test|\[|git\s+check-ignore|ls)\b/.test(cmd) && !/--env-file/.test(cmd)) block('.env holds secrets. Use .env.example for names.');
}
