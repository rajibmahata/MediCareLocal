// Protects secret files, generated files, and stops real looking secrets from being written.
import { basename } from 'node:path';
import { block, readInput } from './lib.mjs';

const { tool_name: tool, tool_input: args = {} } = readInput();
const path = (args.file_path ?? '').replaceAll('\\', '/');
const name = basename(path);

const secretFile = (/^\.env(\..+)?$/.test(name) && name !== '.env.example') || /\.(pem|pfx|p12|key)$/i.test(name) || /^id_(rsa|ed25519)$/.test(name);
if (secretFile) block(`${name} can hold secrets. Use .env.example for names.`);

if (tool !== 'Read') {
  if (path.endsWith('docs/backlog/BACKLOG.md')) block('BACKLOG.md is generated. Change tasks.json, then run: node scripts/tasks.mjs render');

  const text = `${args.content ?? ''}\n${args.new_string ?? ''}`;
  const secrets = [
    [/-----BEGIN [A-Z ]*PRIVATE KEY-----/, 'a private key'],
    [/\bAKIA[0-9A-Z]{16}\b/, 'an AWS key'],
    [/\bgh[pousr]_[A-Za-z0-9]{30,}\b/, 'a GitHub token'],
    [/\bsk-[A-Za-z0-9_-]{24,}\b/, 'an API key'],
    [/mongodb(\+srv)?:\/\/[^\s:/$<{]+:(?!pass|change|test|local)[^\s@$<{]{8,}@(?!localhost|127\.0\.0\.1|mongodb)/i, 'a database address with a password'],
  ];
  for (const [pattern, what] of secrets) {
    if (pattern.test(text)) block(`this text looks like it contains ${what}. Read it from configuration instead.`);
  }
}
