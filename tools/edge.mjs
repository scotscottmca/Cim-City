// Starts Edge (or EDGE=<path to a Chromium>) for a script to drive, and makes sure it is gone when the script is:
//   const { cdp, js, close } = await launch({ size: [1400, 1200], tag: 'art' });
//
// On Windows msedge.exe hands over to another process and exits, so killing what was spawned stops nothing: the browser is
// found by its temporary profile folder instead, which is in the command line of every process of it. It is stopped
//   - by close(), and when the script exits for any reason of its own (the end, an error, Ctrl+C);
//   - by a small watcher process, when the script is killed from outside and never gets to say so.
// The debugging port is one the browser picks, so two runs cannot meet on one, nor a run on a browser left by another.
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, join } from 'node:path';

export const nap = ms => new Promise(r => setTimeout(r, ms));

// Stops every process whose command line names the profile, then deletes the profile. Run as its own script it is the
// watcher: it waits for the process that started it to go, then does the same.
const SWEEP = `
const { spawnSync } = require('node:child_process'), { rmSync } = require('node:fs');
const [profile, parent] = process.argv.slice(-2), name = require('node:path').basename(profile);
const sweep = () => {
  if (process.platform === 'win32') spawnSync('powershell', ['-NoProfile', '-NonInteractive', '-Command',
    "Get-CimInstance Win32_Process -Filter \\"CommandLine LIKE '%" + name + "%' AND Name <> 'node.exe' AND Name <> 'powershell.exe'\\" | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }"], { stdio: 'ignore' });
  else spawnSync('pkill', ['-9', '-f', name], { stdio: 'ignore' });
  try { rmSync(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 200 }); } catch { }
};
if (parent === 'now') sweep();
else setInterval(() => { try { process.kill(+parent, 0); } catch { sweep(); process.exit(0); } }, 1000);
`;

export async function launch({ size = [1400, 1200], tag = 'edge', headless = false, args = [] } = {}) {
  const exe = process.env.EDGE || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
  const profile = mkdtempSync(join(tmpdir(), `cimcity-${tag}-`));
  let done = false;
  const close = () => { if (done) return; done = true; spawnSync(process.execPath, ['-e', SWEEP, profile, 'now'], { stdio: 'ignore' }); };
  process.on('exit', close);
  for (const s of ['SIGINT', 'SIGTERM', 'SIGHUP', 'SIGBREAK']) process.on(s, () => process.exit(1));
  // The watcher is started by a process that exits at once, so it is no descendant of this script and outlives its tree.
  spawnSync(process.execPath, ['-e', `require('node:child_process').spawn(process.execPath, ['-e', ${JSON.stringify(SWEEP)}, ${JSON.stringify(profile)}, '${process.pid}'], { detached: true, stdio: 'ignore', windowsHide: true }).unref()`], { stdio: 'ignore' });

  spawn(exe, ['--remote-debugging-port=0', `--user-data-dir=${profile}`, '--no-first-run', '--no-default-browser-check', ...(headless ? ['--headless=new'] : []),
    '--disable-features=CalculateNativeWinOcclusion', '--disable-backgrounding-occluded-windows', '--disable-renderer-backgrounding', `--window-size=${size[0]},${size[1]}`, ...args, 'about:blank'],
    { stdio: 'ignore' }).on('error', () => { });
  // The browser writes the port it chose, and its own address, into its profile.
  const file = join(profile, 'DevToolsActivePort'); let at;
  for (let k = 0; k < 100 && !at; k++) { await nap(200); if (existsSync(file)) { const [port, path] = readFileSync(file, 'utf8').trim().split('\n'); if (path) at = `ws://127.0.0.1:${port.trim()}${path.trim()}`; } }
  if (!at) { close(); throw new Error(`${basename(exe)} did not start`); }
  const ws = new WebSocket(at); await new Promise((res, rej) => { ws.onopen = res; ws.onerror = () => rej(new Error('no answer from the browser')); });
  const wait = new Map(); let id = 0;
  ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id && wait.has(m.id)) { wait.get(m.id)(m); wait.delete(m.id); } };
  ws.onclose = () => { for (const f of wait.values()) f({ error: { message: 'the browser closed' } }); wait.clear(); };
  const send = (method, params, sessionId) => new Promise((res, rej) => { const i = ++id; wait.set(i, m => m.error ? rej(new Error(method + ': ' + m.error.message)) : res(m.result)); ws.send(JSON.stringify({ id: i, method, params, sessionId })); });

  let page;
  for (let k = 0; k < 50 && !page; k++) { page = (await send('Target.getTargets', {})).targetInfos.find(t => t.type === 'page'); if (!page) await nap(200); }
  if (!page) { close(); throw new Error('the browser opened no page'); }
  const session = (await send('Target.attachToTarget', { targetId: page.targetId, flatten: true })).sessionId;
  const cdp = (method, params = {}) => send(method, params, session);
  const js = async e => { const r = await cdp('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text); return r.result.value; };
  return { cdp, js, close, profile };
}
