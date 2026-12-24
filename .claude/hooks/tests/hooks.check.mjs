import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const hooks = join(dirname(fileURLToPath(import.meta.url)), '..');
const repo = (branch) => {
  const dir = mkdtempSync(join(tmpdir(), 'hook-'));
  execFileSync('git', ['init', '-q', '-b', branch, dir]);
  return dir;
};
const onMain = repo('main');
const onTask = repo('feature/BOOK-02-hold');
const run = (hook, tool_name, tool_input, cwd = onTask) =>
  spawnSync(process.execPath, [join(hooks, hook)], { input: JSON.stringify({ tool_name, tool_input, cwd }), encoding: 'utf8' }).status;
const cmd = (command, cwd) => run('guard-command.mjs', 'Bash', { command }, cwd);

const refused = [
  'git push origin main', 'git push origin HEAD:main', 'git push -f origin feature/x', 'git push origin +feature/x',
  'npm test && git push --force', 'git commit --no-verify -m "x"', 'git reset --hard HEAD~1',
  'docker compose down -v', 'docker compose down --volumes', 'docker volume rm medicarelocal_mongo-data',
  'mongosh --eval "db.dropDatabase()"', 'rm -rf .', 'rm -rf ~/', 'rm -r -f docs', 'rm -rf .git',
  'cat .env', 'grep JWT ./.env', 'cat .env.production', 'source .env', 'bash infra/scripts/deploy.sh abc',
];
for (const c of refused) test(`refuses: ${c}`, () => assert.equal(cmd(c), 2));

const allowed = [
  'git push -u origin feature/BOOK-02-hold', 'git push', 'git commit -m "docs: explain why cat .env and git push origin main are blocked"',
  'docker compose down', 'docker compose up -d --build --wait', 'rm -rf frontend/dist', 'rm -rf backend/src/MediCareLocal.Api/bin',
  'cp .env.example .env', 'cat .env.example', 'dotnet test backend', 'shellcheck -x infra/scripts/deploy.sh', 'git diff main', 'ls -la .env',
  "cat > notes.md <<'EOF'\nnever run rm -rf .\nEOF",
];
for (const c of allowed) test(`allows: ${c.split('\n')[0]}`, () => assert.equal(cmd(c), 0));

test('refuses a plain push while on main', () => assert.equal(cmd('git push', onMain), 2));
test('refuses push of HEAD while on main', () => assert.equal(cmd('git push origin HEAD', onMain), 2));

const file = (tool, input) => run('guard-file.mjs', tool, input);
test('refuses reading .env', () => assert.equal(file('Read', { file_path: '/r/.env' }), 2));
test('refuses reading .env with a Windows path', () => assert.equal(file('Read', { file_path: 'E:\\r\\.env' }), 2));
test('allows .env.example', () => assert.equal(file('Edit', { file_path: '/r/.env.example', new_string: 'A=change-me' }), 0));
test('refuses editing the generated backlog', () => assert.equal(file('Edit', { file_path: '/r/docs/backlog/BACKLOG.md', new_string: 'x' }), 2));
test('refuses a private key', () => assert.equal(file('Write', { file_path: '/r/a.txt', content: '-----BEGIN ' + 'PRIVATE KEY-----' }), 2));
test('refuses a database password', () => assert.equal(file('Write', { file_path: '/r/a.cs', content: 'mongodb://' + 'admin:S3cretValue99@db.example.com' }), 2));
test('allows a local database address', () => assert.equal(file('Write', { file_path: '/r/a.cs', content: 'mongodb://user:password1@localhost:27017' }), 0));
test('allows normal code', () => assert.equal(file('Write', { file_path: '/r/a.cs', content: 'var key = config["Jwt:SigningKey"];' }), 0));
test('empty input does nothing', () => assert.equal(spawnSync(process.execPath, [join(hooks, 'guard-command.mjs')], { input: '' }).status, 0));
