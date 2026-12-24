#!/usr/bin/env node
// Small task tracker. Keeps agents from loading the whole backlog.
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const file = join(root, 'docs/backlog/tasks.json');
const out = join(root, 'docs/backlog/BACKLOG.md');
const data = JSON.parse(readFileSync(file, 'utf8'));
const { tasks } = data;
const byId = new Map(tasks.map((t) => [t.id, t]));
const [cmd = 'next', id] = process.argv.slice(2);

const fail = (msg) => { console.error(msg); process.exit(1); };
const get = () => byId.get((id ?? '').toUpperCase()) ?? fail(`Unknown task: ${id ?? '(none)'}`);
const waiting = (t) => t.deps.filter((d) => byId.get(d)?.status !== 'done');
const ready = () => {
  const open = tasks.filter((t) => t.status === 'todo' && waiting(t).length === 0);
  const phase = Math.min(...tasks.filter((t) => t.status !== 'done' && t.status !== 'blocked').map((t) => t.phase));
  return open.filter((t) => t.phase === phase);
};

// Changes one status in place, so the hand-written layout of the file is kept.
function setStatus(t, status) {
  const text = readFileSync(file, 'utf8');
  const at = text.indexOf(`"id": "${t.id}"`);
  const next = text.slice(at).replace(/"status": "[a-z-]+"/, `"status": "${status}"`);
  writeFileSync(file, text.slice(0, at) + next);
  t.status = status;
  render();
}

function render() {
  const mark = { todo: 'To do', 'in-progress': 'In progress', done: 'Done', blocked: 'Blocked' };
  const lines = ['# Backlog', '', 'Generated from `tasks.json` by `node scripts/tasks.mjs render`. Do not edit.', ''];
  for (const phase of [...new Set(tasks.map((t) => t.phase))].sort()) {
    lines.push(`## Phase ${phase}`, '', '| ID | Task | Agent | Needs | QA | Status |', '|---|---|---|---|---|---|');
    for (const t of tasks.filter((x) => x.phase === phase)) {
      lines.push(`| ${t.id} | ${t.title} | ${t.agent} | ${t.deps.join(', ') || '-'} | ${t.qa.join(', ')} | ${mark[t.status]} |`);
    }
    lines.push('');
  }
  lines.push('## Acceptance criteria', '');
  for (const t of tasks) {
    lines.push(`### ${t.id}: ${t.title}`, '', ...t.acceptance.map((a) => `- [${t.status === 'done' ? 'x' : ' '}] ${a}`), '');
  }
  writeFileSync(out, lines.join('\n'));
}

switch (cmd) {
  case 'next': {
    const active = tasks.filter((t) => t.status === 'in-progress');
    if (active.length) console.log('In progress: ' + active.map((t) => `${t.id} ${t.title}`).join('; '));
    const list = ready();
    console.log(list.length ? 'Ready:' : 'Nothing is ready.');
    list.forEach((t) => console.log(`  ${t.id}  ${t.title}  [${t.agent}]`));
    break;
  }
  case 'show': {
    const t = get();
    const w = waiting(t);
    console.log([
      `${t.id}: ${t.title}`,
      `Phase ${t.phase}, status ${t.status}, agent ${t.agent}`,
      `Waiting for: ${w.join(', ') || 'nothing'}`,
      ...(t.blockedBy ? [`Blocked by: ${t.blockedBy}`] : []),
      'Acceptance:', ...t.acceptance.map((a) => `  - ${a}`),
      'Read:', ...t.docs.map((d) => `  - docs/${d}`),
      `QA cases in docs/QA_TESTING_STRATEGY.md: ${t.qa.join(', ')}`,
    ].join('\n'));
    break;
  }
  case 'start': {
    const t = get();
    if (waiting(t).length) fail(`${t.id} is waiting for ${waiting(t).join(', ')}`);
    if (t.status !== 'todo') fail(`${t.id} is ${t.status}`);
    setStatus(t, 'in-progress');
    console.log(`${t.id} is in progress`);
    break;
  }
  case 'done': {
    const t = get();
    if (t.status !== 'in-progress') fail(`${t.id} is ${t.status}. Start it first.`);
    setStatus(t, 'done');
    console.log(`${t.id} is done`);
    break;
  }
  case 'reopen': {
    const t = get();
    setStatus(t, 'todo');
    console.log(`${t.id} is open again`);
    break;
  }
  case 'status': {
    for (const phase of [...new Set(tasks.map((t) => t.phase))].sort()) {
      const p = tasks.filter((t) => t.phase === phase);
      const n = (s) => p.filter((t) => t.status === s).length;
      console.log(`Phase ${phase}: ${n('done')}/${p.length} done, ${n('in-progress')} in progress, ${n('blocked')} blocked`);
    }
    break;
  }
  case 'render': render(); console.log('BACKLOG.md written'); break;
  default: fail('Use: next | show ID | start ID | done ID | reopen ID | status | render');
}
