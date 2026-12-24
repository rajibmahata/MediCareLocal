// Shared helpers. Hooks are plain Node, so they run on Linux, macOS, WSL and Windows.
import { readFileSync } from 'node:fs';

export function readInput() {
  try { return JSON.parse(readFileSync(0, 'utf8')); } catch { return {}; }
}

// Exit code 2 stops the tool call, and stderr is shown to Claude.
export function block(reason) {
  console.error(`Blocked by project hook: ${reason}`);
  process.exit(2);
}
