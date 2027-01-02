// Drives the real desktop app over CDP. No dependencies: Node 22+ (fetch, WebSocket).
//   node tests/desktop.mjs [--exe C:\CimCity\CimCity.Desktop.exe] [--port 9333] [--no-configmgr] [--input]
// Not elevated, it runs its own copy of the app beside any CimCity already open: WebView2 reads WEBVIEW2_USER_DATA_FOLDER
// over the app's fixed profile folder, so the copy gets a fresh profile in a temporary folder.
// Elevated (as on a hosted runner), the app drops every WEBVIEW2_* variable and WebView2 honors overrides from HKLM only.
// So the test sets one policy value there, named after the exe, and removes it as soon as the port answers and again on
// any way out. The app then uses its own profile folder, so an elevated run refuses to start beside an open CimCity.
// --input adds the checks that need real input (F12, right-click, an external link, Save). They take over the mouse and
// the keyboard for about half a minute and need an unlocked desktop. The external link opens the default browser.
// Writes tests/out/desktop.json and screenshots; exits 1 if any check fails. Timings are reported, never gated.
import { spawn, spawnSync, execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { createHash } from 'node:crypto';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const EXE = path.resolve(arg('--exe', 'C:\\CimCity\\CimCity.Desktop.exe')), PORT = +arg('--port', 9333);
const OUT = path.join(path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1')), 'out');
fs.mkdirSync(OUT, { recursive: true });
const sleep = ms => new Promise(r => setTimeout(r, ms));
// Nothing may hang the run: a wait for an answer that never comes fails by name instead.
const within = (p, ms, what) => { let t; return Promise.race([p, new Promise((_, no) => { t = setTimeout(() => no(new Error(`no answer in ${ms / 1000} s: ${what}`)), ms); })]).finally(() => clearTimeout(t)); };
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

const INPUT = process.argv.includes('--input');
const elevated = ps(`([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)`) === 'True';
result.elevated = elevated;
const TEMP_PROFILE = fs.mkdtempSync(path.join(os.tmpdir(), 'cimcity-desktop-test-'));
const PROFILE = elevated ? path.join(process.env.LOCALAPPDATA, 'CimCity', 'WebView2') : TEMP_PROFILE;

// The one machine-wide value of an elevated run. A value that isn't this test's own is left alone and stops the run.
const POLICY = 'HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge\\WebView2\\AdditionalBrowserArguments', POLICY_NAME = path.basename(EXE);
const reg = (...a) => { const r = spawnSync('reg', a, { encoding: 'utf8' }); return { ok: r.status === 0, out: `${r.stdout}${r.stderr}`.trim() }; };
const policyValue = () => { const q = reg('query', POLICY, '/v', POLICY_NAME); return q.ok ? q.out.match(/REG_\w+\s+(.*)$/m)?.[1].trim() ?? '' : null; };
let policySet = false;
const setPolicy = () => {
  const old = policyValue();
  if (old !== null && !/^--remote-debugging-port=\d+$/.test(old)) throw new Error(`${POLICY} already has ${POLICY_NAME} = ${old}, not set by this test`);
  policySet = true;
  const w = reg('add', POLICY, '/v', POLICY_NAME, '/t', 'REG_SZ', '/d', `--remote-debugging-port=${PORT}`, '/f');
  if (!w.ok) throw new Error(`could not set the policy value: ${w.out}`);
};
const clearPolicy = () => { if (!policySet) return; if (policyValue() !== null) reg('delete', POLICY, '/v', POLICY_NAME, '/f'); if (policyValue() === null) policySet = false; };
process.on('exit', clearPolicy);
for (const sig of ['SIGINT', 'SIGTERM', 'SIGHUP', 'SIGBREAK']) process.on(sig, () => { try { app && process.kill(app.pid); } catch {} process.exit(1); });

// Real input, and what only Windows can see. Node has neither, so one PowerShell runs for the whole test: a JSON line in,
// a JSON line out. It never sends a click or a key that would land in another program's window.
const HELPER = String.raw`
$ProgressPreference = 'SilentlyContinue'
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class W {
  public struct Pt { public int X, Y; }
  public struct Rc { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rc r);
  [StructLayout(LayoutKind.Sequential)] public struct Mi { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] public struct Ki { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Explicit)] public struct U { [FieldOffset(0)] public Mi m; [FieldOffset(0)] public Ki k; }
  [StructLayout(LayoutKind.Sequential)] public struct In { public uint type; public U u; }
  public delegate bool Cb(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] static extern bool EnumWindows(Cb c, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Pt p);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Pt p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out Pt p);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, In[] i, int size);
  public static string[] Windows() { var r = new List<string>(); EnumWindows((h, l) => { if (IsWindowVisible(h)) { uint p; GetWindowThreadProcessId(h, out p); var c = new StringBuilder(200); GetClassName(h, c, 200); var t = new StringBuilder(200); GetWindowText(h, t, 200); r.Add(h.ToInt64() + "|" + p + "|" + c + "|" + t); } return true; }, IntPtr.Zero); return r.ToArray(); }
  public static void Top(IntPtr h, bool on) { SetWindowPos(h, new IntPtr(on ? -1 : -2), 0, 0, 0, 0, 0x13); }
  public static string Click(IntPtr h, int x, int y, bool right) {
    var p = new Pt { X = x, Y = y }; ClientToScreen(h, ref p);
    IntPtr at = IntPtr.Zero;
    for (int i = 0; i < 30 && at != h; i++) { if (i > 0) System.Threading.Thread.Sleep(100); at = GetAncestor(WindowFromPoint(p), 2); }
    if (at != h) { uint o; GetWindowThreadProcessId(at, out o); var c = new StringBuilder(200); GetClassName(at, c, 200); return "another window is at " + p.X + "," + p.Y + ": " + c + " of " + System.Diagnostics.Process.GetProcessById((int)o).ProcessName; }
    return Press(p, right); }
  public static string ClickOn(int x, int y, int[] pids) {
    var p = new Pt { X = x, Y = y }; uint o; GetWindowThreadProcessId(GetAncestor(WindowFromPoint(p), 2), out o);
    return Array.IndexOf(pids, (int)o) < 0 ? "a window of process " + o + " is at that point" : Press(p, false); }
  public static string Front() { uint o; GetWindowThreadProcessId(GetForegroundWindow(), out o); try { return System.Diagnostics.Process.GetProcessById((int)o).ProcessName; } catch { return ""; } }
  public static void Escape() { var a = new In[2]; a[0].type = a[1].type = 1; a[0].u.k.vk = a[1].u.k.vk = 0x1B; a[1].u.k.flags = 2; SendInput(2, a, Marshal.SizeOf(typeof(In))); }
  static string Press(Pt p, bool right) {
    if (!SetCursorPos(p.X, p.Y)) return "the pointer could not be moved (locked or disconnected desktop?)";
    System.Threading.Thread.Sleep(60);
    var a = new In[2]; a[0].u.m.flags = right ? 8u : 2u; a[1].u.m.flags = right ? 16u : 4u;
    return SendInput(2, a, Marshal.SizeOf(typeof(In))) == 2 ? "" : "SendInput failed: " + Marshal.GetLastWin32Error(); }
  public static string Key(IntPtr h, ushort vk) {
    if (GetForegroundWindow() != h) return "the app is not in the foreground";
    var a = new In[2]; a[0].type = a[1].type = 1; a[0].u.k.vk = a[1].u.k.vk = vk; a[1].u.k.flags = 2;
    return SendInput(2, a, Marshal.SizeOf(typeof(In))) == 2 ? "" : "SendInput failed: " + Marshal.GetLastWin32Error(); }
}
'@
[void][W]::SetProcessDPIAware()
$was = New-Object W+Pt; [void][W]::GetCursorPos([ref]$was)
while ($null -ne ($line = [Console]::In.ReadLine())) {
  $c = $line | ConvertFrom-Json; $r = $null
  try {
    switch ($c.do) {
      'windows' { $r = @([W]::Windows()) }
      'top'     { [W]::Top([IntPtr][long]$c.h, [bool]$c.on); $r = '' }
      'click'   { $r = [W]::Click([IntPtr][long]$c.h, $c.x, $c.y, [bool]$c.right) }
      'key'     { $r = [W]::Key([IntPtr][long]$c.h, $c.vk) }
      # An open Start or Search panel covers every window, and on a fresh Windows 11 runner it can be open from the start.
      'panel'   { $f = [W]::Front(); $r = $f; if ($f -match '^(StartMenuExperienceHost|SearchHost|ShellExperienceHost)$') { [W]::Escape(); Start-Sleep 1 } }
      'close'   { $r = [W]::PostMessage([IntPtr][long]$c.h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }
      'tree'    { $all = @(Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId, Name); $ids = @([int]$c.pid); do { $n = $ids.Count; $ids = @($ids + @($all | ? { $_.ParentProcessId -in $ids -and $_.Name -eq 'msedgewebview2.exe' } | % { [int]$_.ProcessId }) | Select-Object -Unique) } while ($ids.Count -gt $n); $r = $ids }
      'names'   { $r = @(Get-Process | % { "$($_.Id)|$($_.ProcessName)" }) }
      'opened'  { $end = (Get-Date).AddSeconds($c.sec); do { $p = @(Get-CimInstance Win32_Process | ? { $_.CommandLine -and $_.CommandLine.Contains($c.url) -and $_.ProcessId -notin $c.not }) } while (-not $p.Count -and (Get-Date) -lt $end); $r = @($p | % { "$($_.ProcessId)|$($_.Name)" }) }
      'stop'    { foreach ($i in $c.pids) { $q = Get-Process -Id $i -ErrorAction SilentlyContinue; try { if ($q -and $q.MainWindowHandle -ne 0) { [void]$q.CloseMainWindow() } } catch { } }; Start-Sleep 2; foreach ($i in $c.pids) { Stop-Process -Id $i -Force -ErrorAction SilentlyContinue }; $r = '' }
      'button'  { Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, WindowsBase; $A = [Windows.Automation.AutomationElement]; $r = 'not found'
                  $is = New-Object Windows.Automation.AndCondition (New-Object Windows.Automation.PropertyCondition $A::NameProperty, $c.name), (New-Object Windows.Automation.PropertyCondition $A::ControlTypeProperty, ([Windows.Automation.ControlType]::Button))
                  foreach ($w in [W]::Windows()) { $f = $w.Split('|'); if ([int]$f[1] -notin $c.pids) { continue }
                    $b = $A::FromHandle([IntPtr][long]$f[0]).FindFirst([Windows.Automation.TreeScope]::Descendants, $is)
                    if ($b) { $q = $b.Current.BoundingRectangle; $r = [W]::ClickOn([int]($q.X + $q.Width / 2), [int]($q.Y + $q.Height / 2), [int[]]$c.pids); break } } }
      'shot'    { $q = New-Object W+Rc; [void][W]::GetWindowRect([IntPtr][long]$c.h, [ref]$q); Add-Type -AssemblyName System.Drawing; $b = New-Object Drawing.Bitmap ($q.R - $q.L), ($q.B - $q.T); $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($q.L, $q.T, 0, 0, $b.Size); $g.Dispose(); $b.Save($c.file); $b.Dispose(); $r = '' }
      'downloads' { $r = (New-Object -ComObject Shell.Application).NameSpace('shell:Downloads').Self.Path }
      'end'     { [void][W]::SetCursorPos($was.X, $was.Y); $r = '' }
    }
    $o = @{ r = $r }
  } catch { $o = @{ e = $_.Exception.Message } }
  [Console]::Out.WriteLine((ConvertTo-Json $o -Compress -Depth 4))
}`;
let helper;
const win = async (what, args = {}) => {
  if (!helper) {
    helper = spawn('powershell', ['-NoProfile', '-NonInteractive', '-EncodedCommand', Buffer.from(HELPER, 'utf16le').toString('base64')], { stdio: ['pipe', 'pipe', 'inherit'] });
    helper.waiting = []; let buf = '';
    helper.stdout.setEncoding('utf8').on('data', d => { buf += d; for (let n; (n = buf.indexOf('\n')) >= 0; buf = buf.slice(n + 1)) helper.waiting.shift()?.(buf.slice(0, n)); });
    helper.on('exit', () => { for (const w of helper.waiting) w('{"e":"the PowerShell helper stopped"}'); });
  }
  const line = await within(new Promise(ok => { helper.waiting.push(ok); helper.stdin.write(JSON.stringify({ do: what, ...args }) + '\n'); }), 60000, `helper ${what}`);
  const o = JSON.parse(line); if (o.e) throw new Error(`${what}: ${o.e}`); return o.r;
};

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
  if (elevated) {
    const open = ps(`(Get-Process '${POLICY_NAME.replace(/\.exe$/i, '')}' -ErrorAction SilentlyContinue).Id -join ', '; exit 0`);
    if (open) throw new Error(`CimCity is already open (pid ${open}); an elevated run shares its profile, so close it first`);
    setPolicy();
  }
  app = spawn(EXE, [], { cwd: path.dirname(EXE), detached: true, stdio: 'ignore',
    env: elevated ? process.env : { ...process.env, WEBVIEW2_USER_DATA_FOLDER: PROFILE, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: `--remote-debugging-port=${PORT}` } });
  app.unref();
  let spawnErr = null; app.on('error', e => spawnErr = e.message);
  let ver;
  // The port Chromium opened is in DevToolsActivePort in the profile; ask that one, or PORT until it is written.
  // A file older than this run is another run's: an elevated run shares the app's own profile.
  const active = () => { try { const f = path.join(PROFILE, 'EBWebView', 'DevToolsActivePort'); return fs.statSync(f).mtimeMs >= t0 && +fs.readFileSync(f, 'utf8').split(/\r?\n/)[0] || PORT; } catch { return PORT; } };
  let port = PORT;
  for (let i = 0; i < 180 && !ver && app.exitCode === null && !spawnErr; i++) { await sleep(500); port = active(); ver = await fetch(`http://127.0.0.1:${port}/json/version`).then(r => r.json(), () => null); }
  clearPolicy();   // read once, when WebView2 starts
  check('the app starts and its debugging port answers (DevTools off in Release)', ver, ver && `${ver.Browser}${elevated ? ', elevated' : ''}`);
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

  let id = 0, s, target; const wait = new Map();
  const send = (method, params = {}, sessionId) => within(new Promise(r => { const i = ++id; wait.set(i, r); ws.send(JSON.stringify({ id: i, method, params, sessionId })); }), 60000, `${method} ${params.expression?.slice(0, 80) ?? ''}`);
  const attach = async () => {
    ws = new WebSocket((await fetch(`http://127.0.0.1:${port}/json/version`).then(r => r.json())).webSocketDebuggerUrl);
    ws.onmessage = e => { const m = JSON.parse(e.data); if (wait.has(m.id)) { wait.get(m.id)(m); wait.delete(m.id); } };
    await new Promise((ok, no) => { ws.onopen = ok; ws.onerror = no; });
    target = null;
    for (let i = 0; i < 40 && !target; i++) { target = (await send('Target.getTargets')).result.targetInfos.find(t => t.type === 'page' && t.url.startsWith('https://cimcity.example/')); if (!target) await sleep(250); }
    if (target) s = (await send('Target.attachToTarget', { targetId: target.targetId, flatten: true })).result.sessionId;
  };
  await attach();
  check('the window holds the city page', target && target.url.startsWith('https://cimcity.example/'), target && target.url);
  const ev = async e => { const r = (await send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }, s)).result; if (r.exceptionDetails) throw new Error(`${e}: ${r.exceptionDetails.exception?.description}`); return r.result.value; };
  const until = async (e, ms = 120000) => { const end = Date.now() + ms; while (Date.now() < end) { if (await ev(e).catch(() => false)) return true; await sleep(250); } return false; };
  const shot = async name => fs.writeFileSync(path.join(OUT, `desktop-${name}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' }, s)).result.data, 'base64'));
  const click = async sel => { const p = await ev(`(() => { const r = document.querySelector(${JSON.stringify(sel)}).getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2 }; })()`);
    for (const type of ['mousePressed', 'mouseReleased']) await send('Input.dispatchMouseEvent', { type, ...p, button: 'left', clickCount: 1 }, s); };

  // Install the counter, then reload so the first count is seen. Not before the first load is done: a reload that lands
  // before it commits reloads the empty page instead, and the city never comes.
  check('the page loads', await until(`location.href.startsWith('https://cimcity.example/') && document.readyState === 'complete' && !!document.querySelector('#sourceText')`, 60000));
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

  // A script navigation is not a click or a key: the window cancels it and opens no browser (Program.cs, Ours). Chromium
  // counts one as the user's for about 5 s after a real click or key, and then the app does open the browser, so this waits.
  const quiet = await until('!navigator.userActivation.isActive', 15000), offsite = 'https://example.com/?cimcity-desktop-test';
  const already = (await win('names')).map(n => +n.split('|')[0]);
  await ev(`setTimeout(() => location.href = '${offsite}', 0), 1`);
  const browser = await win('opened', { url: offsite, sec: 3, not: already });
  check('a script navigation off cimcity.example is cancelled', (await ev('location.href')).startsWith('https://cimcity.example/'));
  check('a script navigation opens no browser', quiet && !browser.length, quiet ? `${browser.length} processes were given the address` : 'the last click still counted');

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

  // ---------- the host's own behavior: real input, then the window closing ----------
  const mine = async () => { const ids = new Set((await win('tree', { pid: app.pid })).map(String)); return (await win('windows')).filter(w => ids.has(w.split('|')[1])); };
  const main = (await mine()).find(w => w.split('|')[1] === String(app.pid) && w.endsWith('|CimCity'));
  if (!main) throw new Error('the app has no visible window named CimCity');
  const hwnd = main.split('|')[0];
  if (INPUT) {
    // Every event the page gets, and whether it came from real input. A dialog the page opens can't hide one from the window.
    await ev(`(() => { window.__in = []; for (const t of ['keydown', 'contextmenu', 'click']) addEventListener(t, e => __in.push({ t, key: e.key, trusted: e.isTrusted, on: e.target.closest?.('a')?.href || e.target.closest?.('[id]')?.id || '' }), true); })()`);
    const got = () => ev('__in.splice(0)');
    const sent = async (what, args) => { let e = await win(what, { h: hwnd, ...args });
      if (e && what === 'click') { const front = await win('panel'); await win('top', { h: hwnd, on: true }); e = await win(what, { h: hwnd, ...args }); if (e) e += ` (in front: ${front})`; }
      if (e) { await win('shot', { h: hwnd, file: path.join(OUT, 'desktop-blocked.png') }); throw new Error(`real input was not sent: ${e}`); }
      await sleep(400); };
    const press = vk => sent('key', { vk });
    const point = sel => ev(`(() => { const e = document.querySelector(${JSON.stringify(sel)}); e.scrollIntoView({ block: 'center' }); const r = e.getBoundingClientRect(); return { x: Math.round((r.x + r.width / 2) * devicePixelRatio), y: Math.round((r.y + r.height / 2) * devicePixelRatio) }; })()`);
    const onMap = await ev('({ x: Math.round(innerWidth * .35 * devicePixelRatio), y: Math.round(innerHeight * .55 * devicePixelRatio) })');
    const fresh = async before => (await mine()).filter(w => !before.includes(w) && !w.includes('|tooltips_class32|')).map(w => w.split('|').slice(2).join(' '));
    const PLUS = 0x6B, F12 = 0x7B;
    console.log('INPUT the mouse and keyboard are in use from here');
    try {
      await win('top', { h: hwnd, on: true });
      await sent('click', onMap);   // the page takes the keyboard
      await got();

      // If DevTools opens, it has the keyboard and the second + never reaches the page. Another program can take the
      // foreground too (seen once on the arm64 runner): only then, with no new window or DevTools of the app's, try again.
      let before = await mine(), keys, extra, dev, taker = '';
      for (let i = 0; i < 3; i++) {
        let front = '';
        const refused = async () => { front ||= await win('panel') || 'nothing'; };
        await press(PLUS).catch(refused); await press(F12).catch(refused); await sleep(1500); await press(PLUS).catch(refused);
        keys = (await got()).filter(e => e.t === 'keydown' && e.trusted).map(e => e.key).join(' ');
        extra = await fresh(before);
        dev = (await send('Target.getTargets')).result.targetInfos.filter(t => t.url.startsWith('devtools:')).length;
        if (!front || extra.length || dev || /^(CimCity|msedgewebview2)/i.test(front)) break;
        taker += `; ${front} was in front in round ${i + 1}`;
        await sleep(2000); await win('top', { h: hwnd, on: true }); await sent('click', onMap); await got();
      }
      keys = keys || 'no keys';
      check('control: real keys reach the page before and after F12', keys === '+ F12 +', keys + taker);
      check('F12 opens no DevTools', keys === '+ F12 +' && !extra.length && !dev, `${extra.length} new windows${extra.length ? `: ${extra.join('; ')}` : ''}, ${dev} DevTools targets`);

      before = await mine();
      await sent('click', { ...onMap, right: true }); await sleep(1000);
      extra = await fresh(before);
      const menu = (await got()).filter(e => e.t === 'contextmenu' && e.trusted).length;
      await sent('click', onMap);   // an open menu would take this one
      const after = (await got()).filter(e => e.t === 'click' && e.trusted).length;
      check('control: the right-click reaches the page, and so does the next click', menu === 1 && after === 1, `${menu} contextmenu, then ${after} click`);
      check('a right-click shows no browser menu', menu === 1 && !extra.length, `${extra.length} new windows${extra.length ? `: ${extra.join('; ')}` : ''}`);

      // The Guide link in the Data dialog. The browser is stopped by process id, and only if it wasn't running already.
      const URL_ = 'https://cimcity.app/docs/', link = `#dataDlg a[href="${URL_}"]`;
      if (!await ev(`document.querySelector('#dataDlg').open`)) await click('#tData');
      const names = await win('names'), at = await ev('location.href');
      const not = names.map(n => +n.split('|')[0]);
      const to = await point(link);
      await got();
      await sent('click', to);
      const opened = await win('opened', { url: URL_, sec: 20, not });
      const hit = (await got()).filter(e => e.t === 'click' && e.trusted).map(e => e.on).join(' ');
      check('control: the click lands on the external link', hit === URL_, hit || 'no click');
      check('an external link opens in the default browser', hit === URL_ && opened.length > 0, opened.map(o => o.split('|')[1]).join(', ') || 'no new process was given the address');
      await sleep(1500);
      check('the app stays on its page after an external link', await ev('location.href') === at, at);
      if (opened.length) {
        const exe = opened[0].split('|')[1].replace(/\.exe$/i, '');
        if (names.some(n => n.endsWith(`|${exe}`))) console.log(`${exe} was already running, so its new tab is left open`);
        else await win('stop', { pids: (await win('names')).filter(n => n.endsWith(`|${exe}`)).map(n => +n.split('|')[0]) });
      }

      // Save is only offered outside live mode. A driver attached over CDP takes the download, so this lets go first.
      await win('top', { h: hwnd, on: true });
      if (!await ev(`document.querySelector('#dataDlg').open`)) await click('#tData');
      const leaving = click('#resetSample'); leaving.catch(() => {});   // the page asks first, and the click waits for the answer
      await sleep(1000);
      await send('Page.handleJavaScriptDialog', { accept: true }, s);
      await leaving;
      await until(`!document.querySelector('#sourceText').textContent.startsWith('Live: ')`, 20000);
      if (!await ev(`document.querySelector('#dataDlg').open`)) await click('#tData');
      await sleep(500);
      const want = await ev(`crypto.subtle.digest('SHA-256', new TextEncoder().encode(PS_SCRIPT)).then(b => [...new Uint8Array(b)].map(x => x.toString(16).padStart(2, '0')).join(''))`);
      const dir = await win('downloads'), had = fs.readdirSync(dir), added = () => fs.readdirSync(dir).filter(f => !had.includes(f));
      const save = await point('#savePs');
      await got();
      ws.close(); await sleep(500);
      await sent('click', save);
      // In a fresh profile the browser holds a .ps1 back: "could harm your device. Do you want to keep it anyway?"
      const saved = async s => { for (let i = 0; i < s * 4; i++) { const f = added().find(f => /^Export-CimCity.*\.ps1$/i.test(f)); if (f) return f; await sleep(250); } };
      let file = await saved(4), kept = '';
      if (!file && added().some(f => f.endsWith('.crdownload'))) {
        const pids = await win('tree', { pid: app.pid });
        for (let i = 0; i < 5 && kept !== 'Keep pressed'; i++) { const e = await win('button', { name: 'Keep', pids }); kept = e ? `Keep not pressed: ${e}` : 'Keep pressed'; if (e) await sleep(500); }
        file = await saved(10);
      }
      const others = added().filter(f => f !== file).join(', ');
      await win('shot', { h: hwnd, file: path.join(OUT, 'desktop-save.png') });   // the whole window: a CDP screenshot leaves out the browser's own download flyout
      await attach();
      const pressed = (await got()).filter(e => e.t === 'click' && e.trusted).map(e => e.on);
      check('control: the click lands on Save', pressed.includes('savePs'), pressed.join(' ') || 'no click');
      const body = file && fs.readFileSync(path.join(dir, file));
      check('Save Export-CimCity.ps1 saves the script', body && createHash('sha256').update(body).digest('hex') === want, file ? `${file}, ${body.length} bytes, the same as the page's script${kept ? `; the browser warned first, ${kept}` : ''}` : `no script in ${dir}; new there: ${others || 'nothing'}; ${kept || 'no warning'}; see desktop-save.png`);
      if (file) fs.rmSync(path.join(dir, file));   // this run's own copy
    } finally { await win('top', { h: hwnd, on: false }).catch(() => {}); await win('end').catch(() => {}); console.log('INPUT the mouse and keyboard are free again'); }
  }

  ws.close();
  const family = await win('tree', { pid: app.pid }), tClose = Date.now(), alive = app.exitCode === null;
  await win('close', { h: hwnd });
  for (let i = 0; i < 100 && app.exitCode === null; i++) await sleep(100);
  result.timings.closeS = (Date.now() - tClose) / 1000;
  check('closing the window ends the app', alive && app.exitCode === 0, `exit code ${app.exitCode} after ${result.timings.closeS} s`);
  let left = family;
  const still = now => now.filter(n => family.some(p => n === `${p}|msedgewebview2` || n.startsWith(`${p}|CimCity`)));
  // On a slow machine WebView2's last helpers can take more than 10 s to end. They do have to end.
  const tGone = Date.now();
  while (left.length && Date.now() - tGone < 45000) { await sleep(500); left = still(await win('names')); }
  check('closing leaves no process of the app behind', family.length > 1 && !left.length, `${family.length} before, ${left.length} after ${((Date.now() - tGone) / 1000).toFixed(1)} s${left.length ? `: ${left.join(', ')}` : ''}`);
  result.timings.totalS = (Date.now() - t0) / 1000;
} catch (e) {
  check('the run finished', false, e.message);
} finally {
  ws?.close();
  helper?.stdin.end();
  try { if (app?.exitCode === null) process.kill(app.pid); } catch {}
  await sleep(1500);   // its WebView2 processes let go of the profile
  try { fs.rmSync(TEMP_PROFILE, { recursive: true, force: true }); } catch {}
  if (elevated) { clearPolicy(); check('the policy value is gone', policyValue() === null, `${POLICY}, ${POLICY_NAME}`); }
  if (smsLogs) { const after = crashes(); check('no new SMS Provider crash logs', after === crashBefore, `${crashBefore} before, ${after} after, in ${smsLogs}`); }
  result.timings && console.log('timings', JSON.stringify(result.timings));
  fs.writeFileSync(path.join(OUT, 'desktop.json'), JSON.stringify(result, null, 1));
  process.exitCode = result.checks.every(c => c.ok) ? 0 : 1;
}
