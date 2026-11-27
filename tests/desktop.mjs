// Drives the real desktop app over CDP. No dependencies: Node 22+ (fetch, WebSocket).
//   node tests/desktop.mjs [--exe C:\CimCity\CimCity.Desktop.exe] [--port 9333] [--no-configmgr]
// Runs its own copy of the app beside any CimCity already open: WebView2 reads WEBVIEW2_USER_DATA_FOLDER over the app's
// fixed profile folder, so the copy gets a fresh profile in a temporary folder and only that copy is stopped at the end.
// Writes tests/out/desktop.json and screenshots; exits 1 if any check fails. Timings are reported, never gated.
import { spawn, execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const EXE = path.resolve(arg('--exe', 'C:\\CimCity\\CimCity.Desktop.exe')), PORT = +arg('--port', 9333);
const OUT = path.join(path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1')), 'out');
fs.mkdirSync(OUT, { recursive: true });
const sleep = ms => new Promise(r => setTimeout(r, ms));
const ps = c => execFileSync('powershell', ['-NoProfile', '-Command', c], { encoding: 'utf8' }).trim();
const result = { started: new Date().toISOString(), machine: process.env.COMPUTERNAME, checks: [], timings: {} };
const check = (name, ok, detail) => { result.checks.push({ name, ok: !!ok, detail }); console.log(`${ok ? 'PASS' : 'FAIL'} ${name}${detail ? ` (${detail})` : ''}`); };

// The SMS Provider crash logs live in <ConfigMgr install>\Logs; found through the SMS_EXECUTIVE service, which a
// non-elevated account can read (the SMS registry key it cannot). No service: not a site server, no gate.
const smsLogs = (() => {
  const p = ps(`(Get-CimInstance Win32_Service -Filter "Name='SMS_EXECUTIVE'" -ErrorAction SilentlyContinue).PathName`).replace(/"/g, '');
  return p ? path.join(path.dirname(p), '..', '..', 'Logs') : null;
})();
const crashes = () => smsLogs ? fs.readdirSync(smsLogs).filter(f => f.startsWith('SMSProv.log_CRASH_')).length : null;
const crashBefore = crashes();
const site = !!ps(`Get-CimInstance -Namespace root -ClassName __Namespace -Filter "Name='SMS'" -ErrorAction SilentlyContinue | % Name`) && !process.argv.includes('--no-configmgr');

const PROFILE = fs.mkdtempSync(path.join(os.tmpdir(), 'cimcity-desktop-test-'));

// Counts in flight, seen on the app's bridge: when the first was asked, the last answered, how many are out.
const HEIGHTS = `(() => { const wv = window.chrome && window.chrome.webview; if (!wv) return;
  const ids = new Set(), reset = () => window.__heights = { t0: 0, last: 0, out: 0, n: 0 }; reset(); window.__resetHeights = reset;
  const post = wv.postMessage.bind(wv);
  wv.postMessage = m => { if (String(m && m.path).startsWith('/api/count')) { const h = __heights; h.t0 ||= performance.now(); h.out++; h.n++; ids.add(m.id); } return post(m); };
  wv.addEventListener('message', e => { if (ids.delete(e.data && e.data.id)) { __heights.out--; __heights.last = performance.now(); } }); })()`;
const HEIGHTS_DONE = '__heights.n > 0 && __heights.out === 0 && performance.now() - __heights.last > 1500';

let app, ws;
try {
  const t0 = Date.now();
  app = spawn(EXE, [], { cwd: path.dirname(EXE), detached: true, stdio: 'ignore',
    env: { ...process.env, WEBVIEW2_USER_DATA_FOLDER: PROFILE, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: `--remote-debugging-port=${PORT}` } });
  app.unref();
  let spawnErr = null; app.on('error', e => spawnErr = e.message);
  let ver;
  // The port Chromium opened is in DevToolsActivePort in the profile; ask that one, or PORT until it is written.
  const active = () => { try { return +fs.readFileSync(path.join(PROFILE, 'EBWebView', 'DevToolsActivePort'), 'utf8').split(/\r?\n/)[0] || PORT; } catch { return PORT; } };
  let port = PORT;
  for (let i = 0; i < 180 && !ver && app.exitCode === null && !spawnErr; i++) { await sleep(500); port = active(); ver = await fetch(`http://127.0.0.1:${port}/json/version`).then(r => r.json(), () => null); }
  check('the app starts and its debugging port answers (DevTools off in Release)', ver, ver && ver.Browser);
  if (!ver) {   // say why: did the app exit, did WebView2 start, which session (0 has no desktop to show a window on)
    const files = (() => { try { return fs.readdirSync(path.join(PROFILE, 'EBWebView')).join(', '); } catch (e) { return e.code; } })();
    const policy = ps(String.raw`'HKLM:\SOFTWARE\Policies\Microsoft\Edge', 'HKLM:\SOFTWARE\Policies\Microsoft\Edge\WebView2', 'HKCU:\SOFTWARE\Policies\Microsoft\Edge' | ? { Test-Path $_ } | % { "$_ " + (((Get-ItemProperty $_).PSObject.Properties | ? Name -notlike 'PS*' | % { "$($_.Name)=$($_.Value)" }) -join ' ') }; exit 0`);
    const appProfile = path.join(process.env.LOCALAPPDATA || '', 'CimCity', 'WebView2', 'EBWebView', 'DevToolsActivePort');
    const runtime = ps(String.raw`(Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}' -ErrorAction SilentlyContinue).pv; exit 0`);
    console.log(`started pid ${app.pid}; WebView2 runtime ${runtime || 'not found'}; the app's own profile has DevToolsActivePort: ${fs.existsSync(appProfile) ? fs.readFileSync(appProfile, 'utf8').split(/\r?\n/)[0] : 'no'}`);
    console.log(`port tried: ${port}; profile EBWebView: ${files}
policies: ${policy || 'none'}
WEBVIEW2 env: ${Object.keys(process.env).filter(k => k.startsWith('WEBVIEW2')).join(', ') || 'none'}`);
    const seen = ps(`Get-Process CimCity.Desktop, msedgewebview2 -ErrorAction SilentlyContinue | % { "$($_.Name) pid $($_.Id) session $($_.SessionId) window '$($_.MainWindowTitle)'" }; exit 0`);
    console.log(`app exit code: ${app.exitCode}${spawnErr ? `, start failed: ${spawnErr}` : ''}; this script's session: ${ps('(Get-Process -Id $PID).SessionId')}
${seen || 'no CimCity or WebView2 process'}`);
    throw new Error('no debugging port');
  }

  ws = new WebSocket(ver.webSocketDebuggerUrl);
  let id = 0; const wait = new Map();
  ws.onmessage = e => { const m = JSON.parse(e.data); if (wait.has(m.id)) { wait.get(m.id)(m); wait.delete(m.id); } };
  await new Promise((ok, no) => { ws.onopen = ok; ws.onerror = no; });
  const send = (method, params = {}, sessionId) => new Promise(r => { const i = ++id; wait.set(i, r); ws.send(JSON.stringify({ id: i, method, params, sessionId })); });
  let target;
  for (let i = 0; i < 40 && !target; i++) { target = (await send('Target.getTargets')).result.targetInfos.find(t => t.type === 'page' && t.url.startsWith('https://cimcity.example/')); if (!target) await sleep(250); }
  check('the window holds the city page', target && target.url.startsWith('https://cimcity.example/'), target && target.url);
  const s = (await send('Target.attachToTarget', { targetId: target.targetId, flatten: true })).result.sessionId;
  const ev = async e => { const r = (await send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }, s)).result; if (r.exceptionDetails) throw new Error(`${e}: ${r.exceptionDetails.exception?.description}`); return r.result.value; };
  const until = async (e, ms = 120000) => { const end = Date.now() + ms; while (Date.now() < end) { if (await ev(e).catch(() => false)) return true; await sleep(250); } return false; };
  const shot = async name => fs.writeFileSync(path.join(OUT, `desktop-${name}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' }, s)).result.data, 'base64'));
  const click = async sel => { const p = await ev(`(() => { const r = document.querySelector(${JSON.stringify(sel)}).getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2 }; })()`);
    for (const type of ['mousePressed', 'mouseReleased']) await send('Input.dispatchMouseEvent', { type, ...p, button: 'left', clickCount: 1 }, s); };

  // The page loaded before we attached: install the counter, then reload so the first count is seen.
  await send('Page.enable', {}, s);
  await send('Page.addScriptToEvaluateOnNewDocument', { source: HEIGHTS }, s);
  const tLoad = Date.now();
  await send('Page.reload', {}, s);
  await sleep(500);
  const live = await until(`document.querySelector('#sourceText').textContent.startsWith('Live: ')`);
  result.timings.windowsLiveS = (Date.now() - tLoad) / 1000;
  check('the Windows city goes live', live, await ev(`document.querySelector('#sourceText').textContent + ' · ' + document.querySelector('#liveNs').textContent`));
  const heights = await until(HEIGHTS_DONE, 300000);
  const h = await ev('__heights');
  result.timings.windowsHeights = { s: heights ? +((h.last - h.t0) / 1000).toFixed(1) : null, counts: h.n, target: 20 };
  check('all heights of the Windows city land', heights, `${result.timings.windowsHeights.s} s for ${h.n} counts, target 20 s`);
  await shot('windows');

  // Ctrl+wheel bursts of 4 notches, 150 ms apart (a slow scroll), at the zoom of Downtown's biggest estate: the
  // long tasks and the commits (setVB) each burst costs. The map brief's target: no task over 50 ms in a gesture.
  // A window that another window covers renders less: read the frame numbers only from a run with nothing on top of it.
  await ev(`(() => { window.__lt = []; window.__laf = [];   // long tasks miss the canvas flush in the rendering step; long animation frames see it
    new PerformanceObserver(l => __lt.push(...l.getEntries().map(e => [e.startTime, e.duration]))).observe({ type: 'longtask' });
    new PerformanceObserver(l => __laf.push(...l.getEntries().map(e => [e.startTime, e.duration]))).observe({ type: 'long-animation-frame' });
    const set = window.setVB; window.__commits = 0; window.__paints = []; window.setVB = (...a) => { __commits++; const r = set(...a); __paints.push(M.paintMs); return r; };
    fitDistrict(M.districts.filter(d => d.town === M.towns[0]).reduce((a, b) => b.count > a.count ? b : a), true); })()`);
  await sleep(1500);
  const at = await ev('({ x: Math.round(innerWidth * .35), y: Math.round(innerHeight * .55) })'), bursts = [];
  for (const dir of [-1, -1, 1, 1]) {
    const t = await ev('(__commits = 0, __paints = [], performance.now())');
    for (let n = 0; n < 4; n++) { await send('Input.dispatchMouseEvent', { type: 'mouseWheel', ...at, deltaX: 0, deltaY: dir * 100, modifiers: 2 }, s); await sleep(150); }
    await sleep(800);
    bursts.push(await ev(`(() => { const lt = __lt.filter(e => e[0] >= ${t}).map(e => Math.round(e[1])); const lf = __laf.filter(e => e[0] >= ${t}).map(e => Math.round(e[1]));
      return { dir: ${dir} < 0 ? 'in' : 'out', commits: __commits, paintMs: __paints.map(Math.round), longTasks: lt.length, maxMs: Math.max(0, ...lt), longFrames: lf.length, maxFrameMs: Math.max(0, ...lf) }; })()`));
  }
  result.timings.wheel = { settleMs: await ev(`+moveVB.toString().match(/settle = (\\d+)/)[1]`), bursts };
  console.log('wheel', JSON.stringify(result.timings.wheel));
  check('Ctrl+wheel bursts zoom the map', bursts.every(b => b.commits > 0), bursts.map(b => `${b.dir}: ${b.commits} commits, paint ${b.paintMs.join('/')} ms, ${b.longTasks} long tasks (max ${b.maxMs} ms), ${b.longFrames} long frames (max ${b.maxFrameMs} ms)`).join('; '));

  await click('#q');
  await send('Input.insertText', { text: 'Win32_Processor' }, s);
  await click('#q ~ button[type=submit], form:has(#q) button[type=submit]');
  check('Route draws directions to Win32_Processor', await until(`document.querySelector('#side').innerText.includes('Arrive at Win32_Processor')`, 10000));
  await shot('route');

  await ev(`(() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'); selectBuilding(b); openInterior(b); })()`);
  // Above 20 residents the floors are blocks of apartments, so count residents by their data-r, not floors.
  const RES = `document.querySelectorAll('#interior [data-r]:not([data-r="-1"])').length`;
  check('Win32_Process opens with its residents', await until(`${RES} > 0`, 30000), `${await ev(RES)} shown`);
  await shot('interior');
  await ev(`document.querySelector('#interior') && closeInterior?.()`).catch(() => {});

  // A script navigation is not a click or a key: the window cancels it and opens no browser (Program.cs, Ours).
  await ev(`setTimeout(() => location.href = 'https://example.com/', 0), 1`);
  await sleep(2000);
  check('a navigation off cimcity.example is cancelled', (await ev('location.href')).startsWith('https://cimcity.example/'));

  // The City Gate (#4): a name the host refuses answers in the gate, before any dialog; This PC swaps in a new host for
  // this machine, with no dialog, and the city goes live again. Another machine asks in a native Yes/No: not driven here.
  await click('#tData');
  check('the City Gate shows in the Data dialog', await until(`document.querySelector('#gate')?.checkVisibility()`, 5000));
  await ev(`document.querySelector('#gateName').value = 'not a name'`);
  await click('#gateOpen');
  check('the City Gate refuses a bad name', await until(`document.querySelector('#gateMsg').textContent.includes('computer name')`, 5000), await ev(`document.querySelector('#gateMsg').textContent`));
  await click('#gateHome');
  check('This PC reopens the city live', await until(`!document.querySelector('#dataDlg').open && document.querySelector('#sourceText').textContent.startsWith('Live: ')`), await ev(`document.querySelector('#sourceText').textContent`));

  if (site) {
    await ev('__resetHeights()');
    await click('a[data-tab=configmgr]');
    const cm = await until(`location.hash === '#configmgr' && document.querySelector('#sourceText').textContent.startsWith('Live: ')`);
    check('the ConfigMgr tab goes live', cm, await ev(`document.querySelector('#liveNs').textContent`));
    const ch = await until(HEIGHTS_DONE, 300000), hc = await ev('__heights');
    result.timings.configmgrHeights = { s: ch ? +((hc.last - hc.t0) / 1000).toFixed(1) : null, counts: hc.n };
    check('all heights of the ConfigMgr tab land', ch, `${result.timings.configmgrHeights.s} s for ${hc.n} counts`);
    await shot('configmgr');
  }

  await send('Performance.enable', {}, s);
  result.timings.jsHeapMB = Math.round((await send('Performance.getMetrics', {}, s)).result.metrics.find(m => m.name === 'JSHeapUsedSize').value / 2 ** 20);
  result.timings.totalS = (Date.now() - t0) / 1000;
} catch (e) {
  check('the run finished', false, e.message);
} finally {
  ws?.close();
  try { process.kill(app.pid); } catch {}
  await sleep(1500);   // its WebView2 processes let go of the profile
  try { fs.rmSync(PROFILE, { recursive: true, force: true }); } catch {}
  if (smsLogs) { const after = crashes(); check('no new SMS Provider crash logs', after === crashBefore, `${crashBefore} before, ${after} after, in ${smsLogs}`); }
  result.timings && console.log('timings', JSON.stringify(result.timings));
  fs.writeFileSync(path.join(OUT, 'desktop.json'), JSON.stringify(result, null, 1));
  process.exitCode = result.checks.every(c => c.ok) ? 0 : 1;
}
