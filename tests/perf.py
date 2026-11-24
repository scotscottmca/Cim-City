"""Map rendering benchmark on a city the size of a real machine (~8,900 classes: root\\wmi 6,900, root\\cimv2 1,300,
root\\StandardCimv2 230 and a tail of small namespaces), served live so heights arrive while it is measured.

    python3 web/build.py && python3 tests/perf.py [--strict] [--why] [--dist <other web/dist>]

Chromium runs with the GPU disabled, like a VM without one. For far, mid and near zoom it drives a drag, a wheel
zoom and a two-finger pinch with real input events, then a commit (the redraw after a gesture), and with background
counts arriving (answered as the desktop app answers them on a GPU-less lab VM, six at a time: see LATENCY) a drag and an idle
spell at mid and far zoom, and the time until every height is in (--strict: 20 s, the brief's target). Each scenario gets, from a Chromium trace, the work per
drawn frame (renderer main-thread tasks + raster + draw between two DrawFrames, summed as if one core did it all):
median, p95 and max ms, frames, the longest main-thread task (the commit after a gesture), and tasks over 50 ms.
Then, per zoom, a drag and a burst of Ctrl+wheel notches split in two: the gesture's first frames with the settle held
back (nothing may repaint), and the settle redraw as its own task. And two Ctrl+wheel notches out from mid zoom,
screenshot before the settle: it has to look like the settled view (tests/out/zoomout-*.png), not plain ground.
While counts land, Ctrl+wheel notches 160 ms apart, as a device round sent them (reported, not asserted). Then the
renderer's memory with the city loaded and counted, at its peak while switching between it and a live ConfigMgr
city (with the longest task of a switch), and the svg node count per zoom (the canvas carries
the city; the svg only overlays). --strict asserts the targets in docs/map-context.md; the default asserts loose
ceilings, because CI machines vary. --dist benchmarks another build (for example the page before a change).
"""
import os
import base64, json, pathlib, statistics, subprocess, sys
from urllib.parse import urlparse, parse_qs
from live import serve, ok

STRICT = '--strict' in sys.argv
DIST = pathlib.Path(sys.argv[sys.argv.index('--dist') + 1]) if '--dist' in sys.argv else pathlib.Path(__file__).parent.parent / 'web' / 'dist'


def cls(n, s='', a=False):
    return {'n': n, 's': s, 'a': a, 'as': False, 'p': [{'n': 'Name', 't': 'String', 'k': True}], 'm': [], 'c': -1, 'i': []}


def city():
    wmi = [cls('EventTrace', '__ExtrinsicEvent', True)]   # ETW providers: event classes, 30 a provider
    for k in range(190):
        wmi += [cls(f'Prov{k:03}', 'EventTrace', True)] + [cls(f'Prov{k:03}_Ev{e}', f'Prov{k:03}') for e in range(30)]
    wmi += [cls(f'MSNdis_Thing{k}') for k in range(400)] + [cls(f'MSStorageDriver_Thing{k}') for k in range(120)] + [cls(f'Vendor{k % 9}_X{k}') for k in range(500)]
    cim = [cls('CIM_ManagedSystemElement', a=True), cls('CIM_LogicalElement', 'CIM_ManagedSystemElement', a=True)]
    cim += [cls(f'CIM_Base{k}', 'CIM_LogicalElement', True) for k in range(40)]
    cim += [cls(f'Win32_PerfRawData_P{k}', 'CIM_ManagedSystemElement') for k in range(400)] + [cls(f'Win32_Thing{k}', f'CIM_Base{k % 40}') for k in range(860)]
    std = [cls('CIM_ManagedElement', a=True)] + [cls(f'MSFT_Net{k}', 'CIM_ManagedElement') for k in range(230)]
    tail = [{'name': f'root\\Ns{k}', 'classes': [cls(f'N{k}_C{n}') for n in range(3 + k * 9)]} for k in range(10)]
    return [{'name': 'root\\wmi', 'classes': wmi}, {'name': 'root\\cimv2', 'classes': cim}, {'name': 'root\\StandardCimv2', 'classes': std}] + tail


def site():   # a ConfigMgr site's two namespaces: the second city, for tab switching
    sms = [cls(f'SMS_ProviderLocation{k}') for k in range(13)]
    lab = [cls('SMS_BaseClass', a=True)] + [cls(f'SMS_{w}{k}', 'SMS_BaseClass') for k in range(250) for w in ('Collection', 'R_System', 'G_System_Disk', 'CI', 'Package', 'Advert')]
    return [{'name': 'root\\SMS', 'classes': sms}, {'name': 'root\\SMS\\site_TST', 'classes': lab}]


NS = city() + site()
# The host never reads its skip list (by name, here Win32_Perf*) and says so in the class list (`skip`).
for n in NS:
    for c in n['classes']:
        if c['n'].startswith('Win32_Perf'): c['skip'] = True
INFO = {'format': 'cimcity/1', 'contract': 1, 'hostVersion': '1.0', 'psVersion': '5.1', 'machine': 'BIGPC', 'timeoutSec': 7,
        'maxInstances': 200, 'namespaces': [{'name': n['name']} for n in NS]}

# Background counts as the desktop app answers them on a GPU-less lab VM (November 10, main): 8,360 counts took 118.8 s of
# count time, 70.6 s of it in the 60 slowest (up to 5 s, the timeout); the rest about 6 ms each. Here the same 60 slow counts
# land on classes in root\cimv2 and root\StandardCimv2 (where the lab VM's were), and the others share the remaining 48.2 s, so
# a city with fewer countable classes keeps the lab VM's total and its tail. Skip-list classes answer 422 at once, as the host does.
SLOW = [5021, 5011, 5011, 5010, 4932, 4003, 3675, 2912, 2809, 2225, 2023, 1984, 1926, 1851, 1772, 1766, 1685, 1505, 1502, 1311, 756, 734, 728, 649,
        579, 458, 434, 412, 407, 390, 377, 355, 352, 339, 338, 319, 268, 258, 256, 254, 253, 246, 239, 228, 226, 225, 219, 211, 211, 207, 206,
        200, 194, 190, 172, 169, 160, 158, 158, 156]
countable = [c['n'] for n in city() for c in n['classes'] if not c['a'] and not c['s'].startswith('Prov') and not c['n'].startswith('Win32_Perf')]
slowOn = [c for c in countable if c.startswith(('Win32_Thing', 'MSFT_Net'))][::18][:len(SLOW)]
LATENCY = dict(zip(slowOn, SLOW), _base=round((118775 - sum(SLOW)) / (len(countable) - len(SLOW)), 1))
# The desktop app's bridge (window.chrome.webview, as in tests/live.py): counts answered after LATENCY, everything else
# forwarded to the HTTP stub. __heights: when the first count was asked and the last one answered, and how many are out.
DESKTOP = '''(L => { const t = new EventTarget(), h = window.__heights = { t0: 0, last: 0, out: 0, n: 0, max: 0 };
  const send = (m, r) => { const e = new Event('message'); e.data = { id: m.id, ...r }; t.dispatchEvent(e); };
  window.chrome = { webview: { addEventListener: (n, f) => t.addEventListener(n, f), postMessage: async m => {
    const u = new URL(m.path, location.href), cl = u.searchParams.get('class') || '';
    if (!u.pathname.endsWith('/count')) { const r = await fetch(m.path, { headers: { 'X-CimCity-Key': 'perf' } }); return send(m, { status: r.status, body: await r.json() }); }
    if (!h.t0) h.t0 = performance.now();
    h.out++; h.n++; h.max = Math.max(h.max, h.out);
    const skip = cl.startsWith('Win32_Perf'), c = [...cl].reduce((s, ch) => s + ch.charCodeAt(0), 0) * 7 % 3000;
    setTimeout(() => { h.out--; h.last = performance.now();
      send(m, skip ? { status: 422, body: { code: 'skipped', detail: 'On the skip list' } } : { status: 200, body: { c, cx: false } }); }, skip ? 1 : L[cl] || L._base);
  } } }; })(LATENCY)'''.replace('LATENCY', json.dumps(LATENCY))
HEIGHTS_DONE = "__heights.n > 0 && __heights.out === 0 && performance.now() - __heights.last > 1500"

CATS = ['devtools.timeline', 'disabled-by-default-devtools.timeline', 'cc', 'viz', 'toplevel']


def stats(trace):
    ev = json.loads(trace)['traceEvents']
    if '--why' in sys.argv:   # where the time goes
        from collections import Counter
        c = Counter()
        for e in ev:
            if e.get('ph') == 'X': c[e['name']] += e.get('dur', 0)
        print('  ', ', '.join(f'{n} {v // 1000}' for n, v in c.most_common(14)))
    main = {(e['pid'], e['tid']) for e in ev if e.get('ph') == 'M' and e['name'] == 'thread_name' and e['args'].get('name') == 'CrRendererMain'}
    work, draws, tasks = [], [], []
    for e in ev:
        if e.get('ph') != 'X': continue
        n = e['name']
        if n == 'DirectRenderer::DrawFrame': draws.append(e['ts'] + e['dur']); work.append((e['ts'], e['dur']))
        elif n == 'RasterTask': work.append((e['ts'], e['dur']))
        elif n == 'RunTask' and (e['pid'], e['tid']) in main: work.append((e['ts'], e['dur'])); tasks.append(e['dur'] / 1000)
    draws.sort(); work.sort()
    f, k = [], 0
    for t in draws:
        s = 0
        while k < len(work) and work[k][0] < t: s += work[k][1]; k += 1
        f.append(s / 1000)
    f = sorted(f) or [0]
    return {'med': round(statistics.median(f), 1), 'p95': round(f[max(0, int(len(f) * .95) - 1)], 1), 'max': round(f[-1], 1),
            'frames': len(f), 'maxtask': round(max(tasks, default=0), 1), 'lt': sum(1 for t in tasks if t > 50)}


def main():
    from playwright.sync_api import sync_playwright
    srv = serve(DIST)
    url = f'http://localhost:{srv.server_address[1]}/learn/#k=perf'
    rows, errs, nodes, paint = [], [], {}, {}

    with sync_playwright() as p:
        # PERF_ARGS adds Chromium flags, e.g. --force-renderer-accessibility to match a machine with a screen reader or UI Automation client.
        br = p.chromium.launch(args=['--disable-gpu', *os.environ.get('PERF_ARGS', '').split()])

        def page(counts):
            pg = br.new_page(viewport={'width': 1440, 'height': 900})
            pg.on('pageerror', lambda e: errs.append(str(e)))
            if counts: pg.add_init_script(DESKTOP)   # counting is measured as the desktop app does it
            info = dict(INFO, capabilities=['counts', 'count-route'] if counts else ['counts'])

            def handle(route):
                u = urlparse(route.request.url); q = parse_qs(u.query)
                if u.path.endswith('/namespaces'): body = info
                elif u.path.endswith('/classes'): body = next(n for n in NS if n['name'] == q['ns'][0])
                elif u.path.endswith('/count'): body = {'c': sum(map(ord, q['class'][0])) * 7 % 3000, 'cx': False}
                else: body = {'c': 0, 'cx': False, 'i': []}
                s, t, b = ok(body); route.fulfill(status=s, content_type=t, body=json.dumps(b))
            pg.route('**/api/**', handle)
            pg.goto(url)
            pg.wait_for_function("() => document.querySelector('#sourceText').textContent === 'Live: BIGPC'", timeout=60000)   # a function: the page's policy stops a polled expression
            pg.evaluate("document.querySelector('#side [data-act=home]')?.click(); setSheet(false)")
            pg.wait_for_timeout(800)
            # The first mouse move under a trace costs a 30-50 ms BeginMainFrame that an untraced one does not (no gap
            # between animation frames without the trace): spend it here, not in the first scenario.
            br.start_tracing(page=pg, categories=CATS); pg.mouse.move(700, 450); pg.wait_for_timeout(200); br.stop_tracing()
            return pg

        def view(pg, w):
            # Centre of root\\cimv2 at width w (w=None: the whole city), no animation.
            pg.evaluate("""w => { const d = M.districts.find(d => d.ns.name === 'root\\\\cimv2');
              if (w === null) { const [x0, y0, x1, y1] = bboxOfTiles([[0, 0], [M.wi, 0], [M.wi, M.wj], [0, M.wj]], 150); w = Math.max(x1 - x0, (y1 - y0) * innerWidth / innerHeight) * 1.1; }
              const [x, y] = P((d.i0 + d.i1) / 2, (d.j0 + d.j1) / 2); vb = { x: x - w / 2, y: y - w * innerHeight / innerWidth / 2, w, h: w * innerHeight / innerWidth }; setVB(); }""", w)
            pg.wait_for_timeout(600)
            return pg.evaluate("document.querySelectorAll('#map *').length")

        def drag(pg, dx, dy, steps=40):
            pg.mouse.move(700, 450); pg.mouse.down()
            for k in range(1, steps + 1):
                pg.mouse.move(700 + dx * k / steps, 450 + dy * k / steps); pg.wait_for_timeout(16)
            pg.mouse.up()

        def wheel(pg, n=12, dy=60):
            pg.mouse.move(700, 450)
            for k in range(n):
                pg.mouse.wheel(0, dy if k < n // 2 else -dy); pg.wait_for_timeout(16)

        def pinch(pg, n=24):   # two touch pointers spreading, then closing, through the page's own pointer handlers
            pg.evaluate("""async n => { const ev = (t, id, x, y, el) => el.dispatchEvent(new PointerEvent(t, { pointerId: id, pointerType: 'touch', clientX: x, clientY: y, bubbles: true, isPrimary: id === 1 }));
              const svg = document.querySelector('#map'), cx = 700, cy = 450; let d = 90;
              ev('pointerdown', 1, cx - d, cy, svg); ev('pointerdown', 2, cx + d, cy, svg);
              for (let k = 0; k < n; k++) { d += k < n / 2 ? 9 : -9; ev('pointermove', 1, cx - d, cy, window); ev('pointermove', 2, cx + d, cy, window); await new Promise(r => setTimeout(r, 16)); }
              ev('pointerup', 1, cx - d, cy, window); ev('pointerup', 2, cx + d, cy, window); }""", n)

        def notches(pg, n, dy):   # Ctrl+wheel, as a mouse sends it
            pg.mouse.move(700, 450); pg.keyboard.down('Control')
            for k in range(n): pg.mouse.wheel(0, dy); pg.wait_for_timeout(16)
            pg.keyboard.up('Control')

        def gesture(pg, name, act, release):
            # The first frames of a gesture, the settle held back: nothing may repaint. Then the settle redraw, its own task.
            n = pg.evaluate("M.paints")
            measure(pg, name + ' start', lambda: (act(), pg.wait_for_timeout(50), pg.evaluate("clearTimeout(settleT)")), settle=0)
            if pg.evaluate("M.paints") != n: errs.append(f'{name}: repainted in the first frames of the gesture')
            measure(pg, name + ' settle', release, settle=300)

        def cells(png):   # a screenshot as 48 x 30 averaged cells, [r, g, b, a] each (decoded by the browser: no image library)
            return calc.evaluate("""async b => { const i = new Image(); i.src = 'data:image/png;base64,' + b; await i.decode();
              const c = Object.assign(document.createElement('canvas'), { width: 48, height: 30 }), x = c.getContext('2d');
              x.imageSmoothingQuality = 'high'; x.drawImage(i, 0, 0, 48, 30); return [...x.getImageData(0, 0, 48, 30).data]; }""", base64.b64encode(png).decode())

        def zoomout(pg):
            # Two notches out (about 2.7x): what was drawn is the middle of the window. Around it the city must already
            # show, blurred: cells that are plain ground now but something else once settled are the failure (signs are
            # hidden for the comparison: they change with the zoom).
            out = pathlib.Path(__file__).parent / 'out'; out.mkdir(exist_ok=True)
            notches(pg, 2, 100); pg.wait_for_timeout(50); pg.evaluate("clearTimeout(settleT)"); pg.wait_for_timeout(100)
            pg.screenshot(path=str(out / 'zoomout-mid-gesture.png'))
            pg.evaluate("document.querySelector('#signs').style.visibility = 'hidden'")
            a = cells(pg.screenshot())
            measure(pg, 'mid wheel out settle', lambda: pg.evaluate("setTimeout(setVB, 0)"), settle=300)
            b = cells(pg.screenshot())
            pg.evaluate("document.querySelector('#signs').style.visibility = ''")
            pg.screenshot(path=str(out / 'zoomout-settled.png'))
            g = [int(pg.evaluate("TM.grass")[k:k + 2], 16) for k in (1, 3, 5)]
            far = lambda px, k: max(abs(px[k + c] - g[c]) for c in range(3))
            bare = sum(1 for k in range(0, len(a), 4) if far(a, k) <= 4 and far(b, k) > 8) / (len(a) / 4)
            print(f'zoom-out mid-gesture: {bare:.1%} of the window is plain ground where the settled view has city')
            if bare > .05: errs.append(f'zoom-out mid-gesture: {bare:.0%} of the window is plain ground where the settled view has city')

        def measure(pg, name, act, settle=400):
            br.start_tracing(page=pg, categories=CATS)
            act(); pg.wait_for_timeout(settle)
            r = stats(br.stop_tracing()); r['name'] = name; rows.append(r)
            return r

        def rss():   # the renderer's resident memory, MB
            cdp = br.new_browser_cdp_session()
            pids = [x['id'] for x in cdp.send('SystemInfo.getProcessInfo')['processInfo'] if x['type'] == 'renderer']
            return max(int(subprocess.check_output(['ps', '-o', 'rss=', '-p', str(pid)]).split()[0]) // 1024 for pid in pids)

        mem = {}
        calc = br.new_page()
        try:   # the sample city's page first: what the renderer costs before the big city
            pg = br.new_page(viewport={'width': 1440, 'height': 900}); pg.goto(url.split('#')[0]); pg.wait_for_timeout(1500); mem['sample'] = rss(); pg.close()
        except Exception as e: errs.append(f'memory: {e}') if STRICT else None
        pg = page(False)
        for label, w in [('far', None), ('mid', 3000), ('near', 1200)]:
            nodes[label] = view(pg, w)
            if label == 'far' and pg.evaluate("M.townSigns.length !== M.towns.length"): errs.append('far view: a town without a board')
            measure(pg, f'{label} drag', lambda: (drag(pg, 500, 250), drag(pg, -500, -250)))
            view(pg, w)
            measure(pg, f'{label} wheel', lambda: wheel(pg))
            view(pg, w)
            measure(pg, f'{label} pinch', lambda: pinch(pg))
            view(pg, w)
            gesture(pg, f'{label} drag', lambda: (pg.mouse.move(700, 450), pg.mouse.down(), [pg.mouse.move(700 + 12 * k, 450 + 6 * k) for k in range(1, 6)]), lambda: pg.mouse.up())
            view(pg, w)
            gesture(pg, f'{label} wheel in', lambda: notches(pg, 3, -100), lambda: pg.evaluate("setTimeout(setVB, 0)"))
            view(pg, w)
            if label == 'mid': zoomout(pg); view(pg, w)
            paint[label] = pg.evaluate("typeof paint === 'function' ? (paint(), Math.round(M.paintMs * 10) / 10) : null")
            measure(pg, f'{label} commit', lambda: pg.evaluate("vb.x += vb.w / 2; setVB()"), settle=300)
        pg.close()

        pg = page(True)
        view(pg, 3000)
        # Ctrl+wheel while counts land, notches 160 ms apart as a device round sent them: 6 in, then 6 out.
        slow = lambda n, dy: [notches(pg, 1, dy) or pg.wait_for_timeout(144) for _ in range(n)]
        measure(pg, 'mid ctrl+wheel, counting', lambda: (slow(6, -100), slow(6, 100)))
        view(pg, 1200)
        measure(pg, 'near ctrl+wheel, counting', lambda: (slow(6, -100), slow(6, 100)))
        view(pg, 3000)
        measure(pg, 'mid drag, counting', lambda: [drag(pg, d, d / 2) for d in (400, -400, 400, -400)])
        measure(pg, 'mid idle, counting', lambda: pg.wait_for_timeout(2000), settle=0)
        view(pg, None)
        measure(pg, 'far drag, counting', lambda: [drag(pg, d, d / 2) for d in (400, -400)])
        measure(pg, 'far idle, counting', lambda: pg.wait_for_timeout(2000), settle=0)
        pg.wait_for_function(f'() => ({HEIGHTS_DONE})', timeout=300000, polling=500)   # the whole city counted
        h = pg.evaluate("__heights")
        heights = {'s': round((h['last'] - h['t0']) / 1000, 1), 'counts': h['n'], 'most at once': h['max']}
        nodes['counted'] = pg.evaluate("M.blds.filter(b => b.c.c >= 0).length")
        view(pg, 3000)   # counting is done: what is left is the city changing under the hand
        # crews, new buildings rising and arrivals walking while the map is dragged (asserted like any drag: no task over 50 ms)
        life = "(() => { const ns = D.namespaces[0].name; for (let k = 0; k < 4; k++) applyActivity({ schema: [{ ns, t: 'created', class: 'PerfNew' + k, raw: { n: 'PerfNew' + k, p: [] } }] }); const bs = M.blds.slice(0, 3); applyActivity({ rates: Object.fromEntries(bs.map(b => [actKey(b), { c: 8, d: 2, m: 0 }])) }); })()"
        measure(pg, 'mid drag, crews + walkers', lambda: (pg.evaluate(life), [drag(pg, d, d / 2) for d in (400, -400, 400, -400)]))
        measure(pg, 'mid idle, crews + walkers', lambda: (pg.evaluate(life.replace("'PerfNew'", "'PerfMore'").replace("'PerfNew' + k", "'PerfMore' + k")), pg.wait_for_timeout(2500)), settle=0)
        view(pg, 3000)
        try: mem['city'] = rss()   # with the whole city counted
        except Exception as e: errs.append(f'memory: {e}') if STRICT else None
        # Both cities live and counted, then eight tab switches: the switch's longest task, and memory at its peak.
        pg.click('[data-tab=configmgr]')
        pg.wait_for_function(f'() => D.live && ({HEIGHTS_DONE})', timeout=300000, polling=500)
        pg.click('[data-tab=windows]'); pg.wait_for_timeout(1500)
        peak = []

        def switches():
            for k in range(8):
                pg.click('[data-tab=%s]' % ('configmgr' if k % 2 == 0 else 'windows'))
                for _ in range(3): pg.wait_for_timeout(250); peak.append(rss())
        measure(pg, 'tab switch', switches, settle=0)
        mem['tabs'] = max(peak)
        pg.close()
        br.close()

    print('svg nodes', nodes, '| canvas paint ms', paint, '| renderer MB', mem)   # a headless Chromium renderer starts well above a WebView2 one
    print('all heights', heights)
    print(f"{'scenario':22} {'med':>6} {'p95':>6} {'max':>6} {'frames':>6} {'maxtask':>8} {'>50ms':>6}")
    for r in rows:
        print(f"{r['name']:22} {r['med']:6} {r['p95']:6} {r['max']:6} {r['frames']:6} {r['maxtask']:8} {r['lt']:6}")
    # Targets (docs/map-context.md): every gesture frame at the 31 ms floor, no task over 50 ms during a gesture, the
    # commit after a gesture under 50 ms, renderer under 300 MB. --strict asserts them; the default is loose (CI varies).
    def over(r):
        if r['name'].endswith('ctrl+wheel, counting'): return False   # reported, not asserted: each notch commits, and the canvas raster is most of it
        lim = 50 if STRICT else 150
        return r['maxtask'] > lim or (r['p95'] > lim and r['name'] != 'tab switch')   # a switch isn't a gesture: its long tasks only
    bad = [r['name'] for r in rows if over(r)]
    bad += [f'{k} view has {v} svg nodes (overlays only expected)' for k, v in nodes.items() if k != 'counted' and v > 2000]
    # Under 300 MB is the desktop-app target; headless Chromium's own baseline differs, so the city's share is what is asserted.
    if max(mem.get('city', 0), mem.get('tabs', 0)) - mem.get('sample', 0) > (220 if STRICT else 400): bad.append(f'renderer {mem} MB')
    if STRICT and heights['s'] > 20: bad.append(f"all heights took {heights['s']} s")
    if errs: print('page errors:', errs)
    if bad or errs: print('FAIL:', bad); sys.exit(1)
    print('PASS')


if __name__ == '__main__':
    main()
