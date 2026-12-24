#!/usr/bin/env node
// Checks that documents, tasks, agents, skills and hooks agree with each other.
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const read = (p) => readFileSync(join(root, p), 'utf8');
const errors = [];
const check = (ok, msg) => { if (!ok) errors.push(msg); };

const front = (path) => {
  const m = read(path).match(/^---\r?\n([\s\S]*?)\r?\n---/);
  if (!m) { errors.push(`${path}: no frontmatter`); return {}; }
  return Object.fromEntries(m[1].split(/\r?\n/).filter((l) => /^[\w-]+:/.test(l)).map((l) => {
    const i = l.indexOf(':');
    return [l.slice(0, i), l.slice(i + 1).trim()];
  }));
};

// Agents and skills
const agents = readdirSync(join(root, '.claude/agents')).filter((f) => f.endsWith('.md'));
const agentNames = new Set();
const skills = readdirSync(join(root, '.claude/skills'));
for (const f of agents) {
  const fm = front(`.claude/agents/${f}`);
  check(fm.name === f.replace('.md', ''), `agent ${f}: name does not match the file`);
  check(fm.description, `agent ${f}: no description`);
  agentNames.add(fm.name);
}
for (const s of skills) {
  const fm = front(`.claude/skills/${s}/SKILL.md`);
  check(fm.name === s, `skill ${s}: name does not match the folder`);
  check(fm.description, `skill ${s}: no description`);
}

// Tasks
const { tasks } = JSON.parse(read('docs/backlog/tasks.json'));
const ids = new Set(tasks.map((t) => t.id));
const qaDoc = read('docs/QA_TESTING_STRATEGY.md');
const qaIds = new Set([...qaDoc.matchAll(/^\| (QA-[A-Z0-9]+-\d+) \|/gm)].map((m) => m[1]));
const used = new Set();
check(ids.size === tasks.length, 'two tasks have the same id');
for (const t of tasks) {
  t.deps.forEach((d) => {
    check(ids.has(d), `${t.id}: unknown task ${d}`);
    const dep = tasks.find((x) => x.id === d);
    check(!dep || dep.phase <= t.phase, `${t.id}: needs ${d} from a later phase`);
  });
  t.docs.forEach((d) => check(existsSync(join(root, 'docs', d)), `${t.id}: missing document ${d}`));
  t.qa.forEach((q) => { check(qaIds.has(q), `${t.id}: unknown QA case ${q}`); used.add(q); });
  check(agentNames.has(t.agent), `${t.id}: unknown agent ${t.agent}`);
  check(t.acceptance.length > 0, `${t.id}: no acceptance criteria`);
}
qaIds.forEach((q) => check(used.has(q), `${q}: no task covers this QA case`));

const state = new Map();
const visit = (id, path) => {
  if (state.get(id) === 'ok') return;
  if (path.includes(id)) { errors.push(`circle: ${[...path, id].join(' > ')}`); return; }
  tasks.find((t) => t.id === id)?.deps.forEach((d) => visit(d, [...path, id]));
  state.set(id, 'ok');
};
ids.forEach((id) => visit(id, []));

// Files named in the index, and hooks
for (const m of read('docs/INDEX.md').matchAll(/^\| `([^`]+)` \|/gm)) {
  check(existsSync(join(root, 'docs', m[1])), `INDEX.md: missing ${m[1]}`);
}
const settings = JSON.parse(read('.claude/settings.json'));
for (const h of Object.values(settings.hooks).flat().flatMap((x) => x.hooks)) {
  const p = (h.args?.[0] ?? '').replace('${CLAUDE_PROJECT_DIR}/', '');
  check(existsSync(join(root, p)), `settings.json: missing hook ${p}`);
}
JSON.parse(read('.mcp.json'));

if (errors.length) {
  console.error(`${errors.length} problem(s):\n- ${errors.join('\n- ')}`);
  process.exit(1);
}
console.log(`OK: ${tasks.length} tasks, ${qaIds.size} QA cases, ${agents.length} agents, ${skills.length} skills`);
