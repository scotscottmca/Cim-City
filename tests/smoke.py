import json, os, sys, pathlib, time
from playwright.sync_api import sync_playwright
from live import watch
OUT = pathlib.Path(__file__).parent / 'out'; OUT.mkdir(exist_ok=True)
# SMOKE_ARGS adds Chromium flags: SMOKE_ARGS="--font-render-hinting=full" draws text as the CI runner does.
ARGS = os.environ.get('SMOKE_ARGS', '').split()
url = 'file://' + str(pathlib.Path(str(pathlib.Path(__file__).parent.parent / 'web' / 'dist' / 'learn' / 'index.html')).resolve())
# PS 5.1-style quirks: single values instead of arrays, BOM, missing fields, external superclass
quirky = {"format":"cimcity/1","machine":"TESTPC","os":"Windows 11 Pro","exportedAt":"2026-11-06T10:00:00",
  "namespaces":{"name":"root\\cimv2","classes":[
    {"n":"CIM_ManagedSystemElement","s":None,"a":True,"as":False,"p":{"n":"Name","t":"String","k":False},"m":[],"c":-1,"i":[]},
    {"n":"Win32_Thing","s":"CIM_ManagedSystemElement","a":False,"as":False,"p":[{"n":"Name","t":"String","k":True}],"m":"Do","c":2,"i":{"Name":"<img src=x onerror=alert(1)>"}},
    {"n":"Win32_Orphan","s":"CIM_NotExported","a":False,"as":False,"p":[],"m":[],"c":0,"i":[]},
    {"n":"Win32_Link","s":"","a":False,"as":True,"p":[{"n":"A","t":"Reference","k":True,"r":"Win32_Thing"},{"n":"B","t":"Reference","k":True,"r":"Win32_Orphan"}],"m":[],"c":-1,"i":[]}]},
  "perf":{"Win32_Thing":{"metric":"CPU %","load":80,"top":{"name":"<b>x","value":80}}}}
(OUT / 'quirky.json').write_bytes(b'\xef\xbb\xbf' + json.dumps(quirky).encode())
errs = []
# region of towns. LAYOUT: everything placed, for "same data, same map". REGION: towns apart, every town reachable
# by road from the first (Downtown), and zoomed out to the whole region every town has a board or number at least 30 px tall.
RINGS = '''M.districts.flatMap(d => { const { w: a, e: b, n: c, s: e } = aveC(d), m = (a + b) / 2, n = (c + e) / 2;
  return [['north', m, c], ['south', m, e], ['west', a, n], ['east', b, n]].map(([side, i, j]) => [d.name, side, i, j]); })
  .filter(([, , i, j]) => !M.net.cells.has(ckey(Math.floor(i / 2) * 2, Math.floor(j / 2) * 2)))
  .map(([name, side]) => name + ' ' + side)'''
LAYOUT = "JSON.stringify([M.towns.map(t => [t.ns.name, t.num, t.i0, t.j0, t.i1, t.j1]), M.districts.map(d => [d.name, d.i0, d.j0, d.i1, d.j1]), M.roads.map(r => r.pts), M.blds.map(b => [b.c.n, b.i0, b.j0]), M.river && M.river.pts, M.rail && M.rail.pts, M.bridges, M.hills])"
# terrain: no road (and not the rail) crosses a third town; the bridges are exactly the cells where the river meets a road or the
# rail, and each is a straight piece; a river and, with two towns or more, a rail line.
TERRAIN = """(() => { const T = M.towns, hits = (s, t) => s[0] < t.i1 - .5 && s[2] > t.i0 + .5 && s[1] < t.j1 - .5 && s[3] > t.j0 + .5;
  const third = [...M.roads, ...(M.rail ? [M.rail] : [])].filter(r => r.strips.some(s => T.some(t => t !== r.a && t !== r.b && hits(s, t)))).map(r => r.a.ns.name + ' - ' + r.b.ns.name);
  const rail = new Set(M.rail ? routeCells(M.rail.pts, []) : []), want = (M.river ? M.river.cells : []).filter(k => M.net.cells.has(k) || rail.has(k)).sort();
  const got = M.bridges.map(b => ckey(b.i, b.j)).sort(), bent = M.bridges.filter(b => { const c = M.net.cells.get(ckey(b.i, b.j)); return c && c.piece !== 'straight'; }).length;
  return { third, river: !!M.river, rail: !!M.rail, towns: T.length, bridges: got.length, match: JSON.stringify(want) === JSON.stringify(got), bent }; })()"""
# towns added live (demo.town): none on the river, the rail or a hill, none moving a town or bridge that stood; TERRAIN after it covers
# their roads (a bridge wherever one meets the river, on a straight piece).
LIVE_TOWNS = """async n => { const at = () => JSON.stringify([M.towns.map(t => [t.ns.name, t.i0, t.j0, t.i1, t.j1]), M.bridges]), before = JSON.parse(at()), t0 = M.towns.length;
  for (let k = 0; k < n; k++) { demo.town('root\\\\Riverside' + k, 4 + 3 * k); await new Promise(r => setTimeout(r, 400)); }
  const now = JSON.parse(at()), wet = [...M.wet].map(k => k.split(',').map(Number));
  const onRiver = M.towns.slice(t0).filter(t => wet.some(([i, j]) => i < t.i1 && i + 2 > t.i0 && j < t.j1 && j + 2 > t.j0)).map(t => t.ns.name);
  const onHill = M.towns.slice(t0).filter(t => M.hills.some(h => h.i + h.r > t.i0 && h.i - h.r < t.i1 && h.j + h.r > t.j0 && h.j - h.r < t.j1)).map(t => t.ns.name);
  return { added: M.towns.length - t0, moved: JSON.stringify([now[0].slice(0, t0), now[1].slice(0, before[1].length)]) !== JSON.stringify(before), onRiver, onHill, bridges: now[1].length - before[1].length }; }"""
# at night, zoomed far out (draw's lite), the river's colour against a road's: the middle of river and road cells away from each
# other, each painted alone into one pixel; the most common colour of each. Light mode is left as it was.
NIGHT_RIVER = """() => { const dark = document.body.classList.contains('dark'); setTheme(true, false);
  const near = new Set(), rail = new Set(M.rail ? routeCells(M.rail.pts, []) : []), cell = k => k.split(',').map(Number);
  for (const k of [...M.net.cells.keys(), ...rail]) { const [i, j] = cell(k); for (let a = -4; a <= 4; a += 2) for (let b = -4; b <= 4; b += 2) near.add(ckey(i + a, j + b)); }
  const c = document.createElement('canvas'); c.width = c.height = 1; const g = c.getContext('2d', { alpha: false, willReadFrequently: true }), sc = .1;
  const at = ([i, j]) => { const [x, y] = P(i + 1, j + 1); draw(c, sc, .5 - x * sc, .5 - y * sc, sc, true); return [...g.getImageData(0, 0, 1, 1).data.slice(0, 3)]; };
  const mode = l => { const n = new Map(); for (const p of l) n.set(p.join(), (n.get(p.join()) || 0) + 1); return [...n].sort((a, b) => b[1] - a[1])[0][0].split(',').map(Number); };
  const lum = rgb => rgb.map(v => (v /= 255) <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4).reduce((s, v, k) => s + v * [.2126, .7152, .0722][k], 0);
  const river = mode(M.river.cells.filter(k => !near.has(k)).map(cell).map(at));
  const road = mode([...new Set(M.roads.flatMap(r => [...routeCells(r.pts, [r.a, r.b])]))].map(cell)
    .filter(([i, j]) => !M.river.cells.includes(ckey(i, j)) && M.towns.every(t => i + 2 <= t.i0 || i >= t.i1 || j + 2 <= t.j0 || j >= t.j1)).map(at));
  const [a, b] = [lum(river), lum(road)].sort((x, y) => y - x); setTheme(dark, false);
  return { river, road, contrast: +((a + .05) / (b + .05)).toFixed(2) }; }"""
REGION = """(() => { const T = M.towns, gap = (a, b) => Math.max(a.i0 - b.i1, b.i0 - a.i1, a.j0 - b.j1, b.j0 - a.j1);
  const minGap = Math.min(999, ...T.flatMap((a, x) => T.slice(x + 1).map(b => gap(a, b))));
  const seen = new Set([T[0]]); let grew = true;
  while (grew) { grew = false; for (const r of M.roads) for (const [u, v] of [[r.a, r.b], [r.b, r.a]]) if (seen.has(u) && !seen.has(v)) { seen.add(v); grew = true; } }
  const [x0, y0, x1, y1] = bboxOfTiles([[0, 0], [M.wi, 0], [M.wi, M.wj], [0, M.wj]], 150), w = Math.max(x1 - x0, (y1 - y0) * innerWidth / innerHeight, FAR_W * 1.2);
  anim++; vb = { x: x0, y: y0, w, h: w * innerHeight / innerWidth }; setVB();
  const px = r => (r[3] - r[1]) * innerWidth / vb.w, labelled = new Set(M.townSigns.filter(o => px(o.r) >= 30).map(o => o.t));
  const estates = M.towns.map(t => [t.ns.name, t.estates.length, Math.max(...t.estates.map(d => d.count)), t.estates.map(d => d.name)]);
  return { towns: T.length, first: T[0].ns.name, minGap, reach: seen.size, labelled: labelled.size, signs: document.querySelectorAll('#signs .sign').length, estates }; })()"""
def region(pg, tag, first='root\\cimv2'):
    r = pg.evaluate(REGION)
    print(tag, 'region:', {k: v for k, v in r.items() if k != 'estates'})
    if r['towns'] > 1 and r['minGap'] < 14: errs.append(f'{tag}: towns closer than 14 tiles ({r["minGap"]})')
    if r['reach'] != r['towns']: errs.append(f'{tag}: {r["towns"] - r["reach"]} towns not reachable by road from {r["first"]}')
    if r['labelled'] != r['towns']: errs.append(f'{tag}: far view labels {r["labelled"]} of {r["towns"]} towns')
    if first and r['first'] != first: errs.append(f'{tag}: town 1 is {r["first"]}, not {first}')
    t = pg.evaluate(TERRAIN); print(tag, 'terrain:', t)
    if t['third']: errs.append(f'{tag}: roads cross a third town: {t["third"]}')
    if not t['match'] or t['bent']: errs.append(f'{tag}: bridges are not where the river meets a road or the rail, or sit on a bend: {t}')
    if not t['river'] or (t['towns'] > 1 and not t['rail']): errs.append(f'{tag}: no river, or no rail line between towns: {t}')
    return r
def big_city():   # shaped like a real machine: root\wmi mostly ETW event classes, plus driver families
    c = lambda n, s='', a=False: {'n': n, 's': s, 'a': a, 'as': False, 'p': [{'n': 'Name', 't': 'String', 'k': True}], 'm': [], 'c': -1, 'i': []}
    wmi = [c('EventTrace', '__ExtrinsicEvent', True)]
    for k in range(60):
        wmi += [c(f'Prov{k:02}', 'EventTrace', True)] + [c(f'Prov{k:02}_Ev{e}', f'Prov{k:02}') for e in range(25)]
    wmi += [c(f'MSNdis_Thing{k}') for k in range(300)] + [c(f'MSStorageDriver_Thing{k}') for k in range(60)] + [c(f'Vendor{k % 9}_X{k}') for k in range(300)]
    cim = [c('CIM_ManagedSystemElement', a=True)] + [c(f'Win32_PerfRawData_P{k}', 'CIM_ManagedSystemElement') for k in range(200)] + [c(f'Win32_Thing{k}', 'CIM_ManagedSystemElement') for k in range(700)]
    small = [{'name': f'root\\Village{k}', 'classes': [c(f'V{k}_C{n}') for n in range(3 + k * 7)]} for k in range(8)]
    return {'format': 'cimcity/1', 'machine': 'BIGPC', 'namespaces': [{'name': 'root\\wmi', 'classes': wmi}, {'name': 'root\\cimv2', 'classes': cim}] + small}
# each page carries the policy, and script that markup or code adds does not run: a script element, an event
# handler attribute (the shape of a template that forgot esc()), a javascript: link, eval. watch() must see each one.
INJECT = """(() => { const s = document.createElement('script'); s.textContent = 'window.__ran = 1'; document.head.append(s);
  document.body.insertAdjacentHTML('beforeend', '<img src="data:," onerror="window.__ran = 2"><a id="__j" href="javascript:window.__ran = 3">x</a>');
  document.getElementById('__j').click();
  setTimeout(() => { try { eval('window.__ran = 4'); } catch (e) { /* blocked */ } });   // in a timer: eval is allowed inside a call the test itself makes
  return new Promise(r => setTimeout(() => r([window.__ran ?? 0, document.querySelectorAll('meta[http-equiv=Content-Security-Policy]').length]), 300)); })()"""
def csp_case(br, base, errs):   # errs: the list watch() writes to; what this case provokes is taken out of it again
    out = []
    for path in ('/learn/cim/', '/learn/configmgr/', '/', '/docs/', '/contact/', '/404.html'):
        n = len(errs); pg = br.new_context().new_page(); pg.goto(base + path); pg.wait_for_timeout(300)
        if errs[n:]: out.append(f'CSP {path}: a violation on a plain load: {errs[n:]}')
        got = pg.evaluate(INJECT); pg.wait_for_timeout(200); seen = errs[n:]; del errs[n:]
        kinds = [k for k in ('script-src-elem', 'script-src-attr', 'script-src') if any(f'CSP violation: {k} ' in t for t in seen)]
        if got != [0, 1] or len(kinds) != 3: out.append(f'CSP {path}: injected script ran or was not reported: {got}, reported {kinds} of {len(seen)}')
        pg.context.close()
    return out

# an import is input that is not trusted. One crafted file holds each case that broke the page: namespaces and classes
# with the names of Object.prototype members, perf with a "__proto__" entry and classes named after perf's fields,
# residents whose values are objects, and markup in every string. It must load as a normal city. Files the page refuses
# (another format, too many namespaces, a name that is no text, JSON nested too deep, a city that cannot be built) must
# say so in plain words and leave the city that was there.
MARKUP = '<img src="data:," onerror="window.__ran = 1">'
def crafted():
    odd = {'toString': 1}
    c = lambda n, *i: {'n': n, 'p': [{'n': 'Name', 't': 'String', 'k': True}], 'm': [], 'c': len(i), 'i': list(i)}
    names = ['constructor', 'toString', '__proto__', 'hasOwnProperty', 'valueOf', 'metric', 'top', 'load']
    return {'format': 'cimcity/1', 'machine': 'PC' + MARKUP, 'os': '<script>window.__ran = 1</script>', 'namespaces': [
        {'name': 'constructor', 'classes': [c(n, {'Name': n + MARKUP, 'Odd': odd, 'List': [odd, 1], 'Deep': {'a': {'toString': None}}, '__proto__': {'x': 1}, 'Plain': ['a', 2]}) for n in names]},
        {'name': '__proto__', 'classes': [c('Win32_KeyIsObject', {'Name': odd}), c('X' + MARKUP, {'Name': 'x'})]},
        {'name': 'root\\cimv2', 'classes': [c('Win32_Plain', {'Name': 'ok'})]}],
        'perf': {'__proto__': {'metric': 'CPU %', 'load': 50, 'top': [{'name': 'x', 'value': 5}]}, 'constructor': {'metric': '<b>m', 'load': 90, 'top': []}}}
def import_case(br, base):
    out, perr = [], []
    pg = br.new_context(viewport={'width': 1280, 'height': 800}).new_page(); pg.on('pageerror', lambda e: perr.append(str(e)))
    pg.goto(base + '/learn/cim/'); pg.wait_for_function("typeof M === 'object' && !!M")
    def dialog():
        if not pg.evaluate("document.querySelector('#dataDlg').open"): pg.click('#tData')
    def imp(raw):
        dialog()
        pg.set_input_files('#file', files=[{'name': 'x.json', 'mimeType': 'application/json', 'buffer': raw if isinstance(raw, bytes) else json.dumps(raw).encode()}])
        pg.wait_for_function("/^(Imported|Couldn)/.test(document.querySelector('#importMsg').textContent)", timeout=60000)
        msg = pg.text_content('#importMsg')
        if msg.startswith('Imported'): pg.wait_for_function("!document.querySelector('#dataDlg').open")
        return msg
    city = "[tab, location.pathname, D.machine, M.blds.length, document.querySelector('#file').value]"
    sample = pg.evaluate(city)
    # A crafted link, no file: #constructor is no tab.
    pg.evaluate("location.hash = 'constructor'"); pg.wait_for_timeout(300)
    if pg.evaluate(city) != sample or perr: out.append(f'#constructor in the address: {pg.evaluate(city)}, {perr}')
    pg.evaluate("history.replaceState(null, '', location.pathname)")
    # The crafted file loads, and every building opens with its resident.
    msg = imp(crafted()); got = pg.evaluate(city)
    if not msg.startswith('Imported') or got[3:] != [11, ''] or perr: out.append(f'crafted file: {msg!r}, {got}, {perr}')
    heat = dict(pg.evaluate("M.blds.map(b => [b.c.n, b.heat])"))
    if {n: h for n, h in heat.items() if h} != {'constructor': 90, '__proto__': 50}: out.append(f'crafted file: traffic on {heat}')
    seen = ''
    for k in range(got[3] if not out else 0):   # only into a city that loaded
        pg.evaluate("k => { selectBuilding(M.blds[k]); openInterior(M.blds[k]); }", k); pg.click('#interior .floor[data-r="0"]'); pg.wait_for_timeout(50)
        seen += pg.inner_text('#interior') + pg.inner_text('#side'); pg.click('#inBack')
    marks = pg.evaluate("[window.__ran ?? 0, document.querySelectorAll('[onerror]').length, document.scripts.length]")
    if perr or marks != [0, 0, 3]: out.append(f'crafted file, inside the buildings: {perr}, script ran or markup kept: {marks}')
    for text in ('{"toString":1}', '[{"toString":1},1]', '{"a":{"toString":null}}', 'a,2', '{"x":1}'):
        if text not in seen: out.append(f'crafted file: a resident does not show {text}')
    dialog(); pg.click('#resetSample')
    if pg.evaluate(city) != sample: out.append(f'back to the sample city: {pg.evaluate(city)}')
    # Refused files: a plain message each, the sample city still there, no page error.
    ns = lambda n: [{'name': f'root\\n{k}', 'classes': [{'n': f'C{k}'}]} for k in range(n)]
    deep = b'{"namespaces":' + b'[' * 200000 + b']' * 200000 + b'}'
    unreadable = 'Couldn\u2019t import that file. It isn\u2019t a CimCity export this page can read.'
    for tag, raw, want in (('another format', {'format': 'cimcity/2', 'namespaces': ns(1)}, 'Couldn\u2019t import that file. This file says its format is "cimcity/2". This page reads "cimcity/1" only.'),
                           ('1000 namespaces', {'namespaces': ns(1000)}, 'Couldn\u2019t import that file. The export has 1000 namespaces. This page draws up to 500: export fewer namespaces.'),
                           ('501 namespaces', {'namespaces': ns(501)}, 'Couldn\u2019t import that file. The export has 501 namespaces. This page draws up to 500: export fewer namespaces.'),
                           ('a class name that is no text', {'namespaces': [{'name': 'root\\cimv2', 'classes': [{'n': {'toString': 1}}]}]}, unreadable),
                           ('JSON nested 200,000 deep', deep, (unreadable, 'Couldn\u2019t import that file. The export has no classes in it.')),   # whether the browser can parse it or not
                           ('not JSON', b'{"namespaces":', 'Couldn\u2019t import that file. It isn\u2019t valid JSON.')):
        t0 = time.monotonic(); msg = imp(raw); took = time.monotonic() - t0
        if msg not in (want if isinstance(want, tuple) else (want,)) or pg.evaluate(city) != sample or perr or took > 5: out.append(f'{tag}: {msg!r} in {took:.1f} s, city {pg.evaluate(city)}, {perr}')
    # A city that cannot be built (here: the builder made to throw) is not kept: the tab shows what it showed before.
    pg.evaluate("window.__build = buildModel; buildModel = () => { throw new TypeError('s.charCodeAt is not a function'); }; 0")
    msg = imp({'machine': 'BROKEN', 'namespaces': ns(2)}); pg.evaluate("buildModel = __build; 0")
    kept = pg.evaluate("[DATA.windows.machine, D.machine]"); dialog(); pg.click('#closeDlg'); pg.click('[data-tab=configmgr]'); pg.click('[data-tab=windows]')
    if msg != unreadable or kept != [sample[2]] * 2 or pg.evaluate(city) != sample or perr: out.append(f'a city that cannot be built: {msg!r}, kept {kept}, city {pg.evaluate(city)}, {perr}')
    # The limit itself is a city: 500 namespaces load.
    msg = imp({'machine': 'WIDE', 'namespaces': ns(500)})
    if not msg.startswith('Imported WIDE into the Windows CIM tab: 500 namespaces') or pg.evaluate('M.towns.length') != 500 or perr: out.append(f'500 namespaces: {msg!r}, {perr}')
    pg.context.close()
    return out

#. A modal dialog makes the rest of the page inert, so a toast raised with the Data dialog open must be inside it:
# on top (not covered), in the accessibility tree, and said one time in the one live region. A toast with no dialog
# open is as before. Escape closes the open phone menu and nothing else: focus goes to the menu button, the selection stays.
TOAST = """t => { const n = document.querySelector('#toast'), s = document.querySelector('#liveSay'), r = n.getBoundingClientRect(), d = document.querySelector('dialog[open]');
  const live = [...document.querySelectorAll('[aria-live], [role=status], [role=alert]')].filter(x => x.textContent.includes(t));
  return [n.textContent, !n.hidden && document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2) === n, [n, s].every(x => !x.closest('[inert]') && (!d || d.contains(x))), __lines.map(x => x.trim()), live.length === 1 && live[0] === s]; }"""
def toast_case(br, base):
    out = []
    ready = "() => typeof M === 'object' && M && document.querySelector('#side [data-t]') && document.fonts.status === 'loaded'"
    cx = br.new_context(viewport={'width': 1280, 'height': 800}); cx.grant_permissions(['clipboard-read', 'clipboard-write']); pg = cx.new_page()
    pg.goto(base + '/learn/cim/'); pg.wait_for_function(ready)
    pg.evaluate("(() => { window.__lines = []; const s = document.querySelector('#liveSay'); new MutationObserver(() => __lines.push(s.textContent)).observe(s, { childList: true, characterData: true, subtree: true }); })()")
    ax = cx.new_cdp_session(pg)
    def shown(tag, text, act):
        pg.evaluate('__lines.length = 0'); act(); pg.wait_for_function("t => document.querySelector('#toast').textContent === t && __lines.length", arg=text); pg.wait_for_timeout(100)
        got = pg.evaluate(TOAST, text)
        tree = sum(1 for n in ax.send('Accessibility.getFullAXTree')['nodes'] if not n.get('ignored') and n['role']['value'] == 'StaticText' and n.get('name', {}).get('value', '').strip() == text)
        if got != [text, True, True, [text], True] or tree != 2: out.append(f'toast, {tag} [text, on top, not inert, said, one live region]: {got}, in the accessibility tree {tree} of 2')
    none = 'No building called "No_Such_Class" in this city.'
    def search(): pg.fill('#q', 'No_Such_Class'); pg.keyboard.press('Enter')
    shown('no dialog', none, search)
    # The live region is empty when it moves, in and back: a screen reader has no old line to read in the new place.
    SAY = "(() => { const s = document.querySelector('#liveSay'); return [s.textContent, document.querySelector('#dataDlg').contains(s)]; })()"
    pg.evaluate("selectBuilding(M.blds.find(b => b.c.n === 'Win32_Process'))"); was = pg.evaluate(SAY)
    pg.click('#tData'); pg.wait_for_function("() => document.querySelector('#dataDlg').open"); got = pg.evaluate(SAY)
    if not was[0].startswith('Win32_Process') or got != ['', True]: out.append(f'the live region moved into the dialog with an old line [text, inside the dialog]: before {was}, open {got}')
    shown('Data dialog open', 'Script copied. Save it as Export-CimCity.ps1.', lambda: pg.click('#copyPs'))
    pg.keyboard.press('Escape')
    try: pg.wait_for_function("() => !document.querySelector('#dataDlg').open && document.querySelector('#liveSay').parentNode === document.body", timeout=3000)
    except Exception: out.append('3 s after Escape the dialog is still open or the live region is still inside it')
    got = pg.evaluate("[document.querySelector('#liveSay').textContent, document.querySelector('#toast').textContent, document.querySelector('#toast').hidden]")
    if got != ['', 'Script copied. Save it as Export-CimCity.ps1.', False]: out.append(f'after the dialog closed [live region text, toast text, toast hidden]: {got}')
    said = pg.evaluate("(async () => { __lines.length = 0; say('Script copied. Save it as Export-CimCity.ps1.'); await new Promise(r => setTimeout(r, 50)); return __lines.map(x => x.trim()); })()")
    if said != ['Script copied. Save it as Export-CimCity.ps1.']: out.append(f'the line from before the close, said again after it, is not a change of text: {said}')
    if not pg.evaluate("document.querySelector('#toast').nextElementSibling.id === 'stage' && document.querySelector('#stage').nextElementSibling.id === 'liveSay'"): out.append('the toast and the live region are not back in their place after the dialog closed')
    pg.evaluate("document.querySelector('#toast').textContent = ''"); shown('dialog closed again', none, search)
    cx.close()
    ph = br.new_context(viewport={'width': 390, 'height': 700}).new_page(); ph.goto(base + '/learn/cim/'); ph.wait_for_function(ready)
    ph.evaluate("selectBuilding(M.blds.find(b => b.c.n === 'Win32_Process'))"); ph.click('#menuBtn'); ph.focus('#tTraffic')
    state = "[document.activeElement.id, document.querySelector('#toggles').classList.contains('open'), document.querySelector('#menuBtn').getAttribute('aria-expanded'), sel ? sel.c.n : null]"
    before = ph.evaluate(state); ph.keyboard.press('Escape'); got = ph.evaluate(state); ph.keyboard.press('Escape'); after = ph.evaluate(state)
    if [before, got, after] != [['tTraffic', True, 'true', 'Win32_Process'], ['menuBtn', False, 'false', 'Win32_Process'], ['menuBtn', False, 'false', None]]:
        out.append(f'Escape in the phone menu [focus, menu open, aria-expanded, selection] before, after one Escape, after two: {[before, got, after]}')
    ph.context.close()
    return out

with sync_playwright() as p:
    br = p.chromium.launch(args=ARGS); watch(br, errs)   # no Content-Security-Policy violation in any state below
    pg = br.new_page(viewport={'width':1440,'height':900})
    pg.on('pageerror', lambda e: errs.append('pageerror: ' + str(e)))
    # The build inlines the fonts, so this page asks for no /brand/fonts/ file.
    pg.on('console', lambda m: m.type == 'error' and errs.append('console: ' + m.text))
    pg.on('dialog', lambda d: (errs.append('DIALOG ' + d.message), d.dismiss()))
    pg.goto(url); pg.wait_for_timeout(800)
    lay = pg.evaluate(LAYOUT); pg.reload(); pg.wait_for_timeout(800)
    if pg.evaluate(LAYOUT) != lay: errs.append('sample city: layout differs between two loads')
    # every side of every estate has its avenue: the side's midpoint is on a road cell. bare: the sides with none.
    for tab in ('windows', 'configmgr'):
        pg.evaluate(f"showTab('{tab}')"); pg.wait_for_timeout(300)
        bare = pg.evaluate(RINGS)
        if bare: errs.append(f'{tab}: estate sides with no road: {bare[:5]} ({len(bare)} in all)')
    pg.evaluate("showTab('windows')"); pg.wait_for_timeout(300)
    pg.screenshot(path=str(OUT / '1-overview.png'))
    region(pg, 'sample'); pg.screenshot(path=str(OUT / '0-region.png'))
    nr = pg.evaluate(NIGHT_RIVER); print('river at night, far out:', nr)
    if nr['contrast'] < 3: errs.append(f'night, far out: the river is too like a road (contrast {nr["contrast"]}:1, under 3:1): {nr}')
    pg.reload(); pg.wait_for_timeout(800)
    n = pg.evaluate('M.painted'); print('buildings painted', n)
    # a selected building gets the outline class and a beacon; both survive a pan redraw and clear on deselect.
    bi = pg.evaluate("(hitBld(vb.x + vb.w / 2, vb.y + vb.h / 2) || M.blds[0]).idx"); pg.evaluate(f"selectBuilding(M.blds.find(b => b.idx === {bi}))")
    pg.evaluate("vb.x += vb.w * 2; setVB(); vb.x -= vb.w * 2; setVB()")
    selok = pg.evaluate("[sel ? sel.idx : -1, document.querySelectorAll('#sel polygon').length > 0, document.querySelectorAll('#sel path').length]")
    pg.click('#side [data-act=home]'); selgone = pg.evaluate("(sel ? 1 : 0) + document.querySelectorAll('#sel *').length")
    print('selection after pan:', selok, '| after close:', selgone)
    if selok != [bi, True, 2] or selgone: errs.append(f'selection marker: {selok} then {selgone}')
    pg.fill('#q', 'Win32_Processor'); pg.click('#searchForm button[type=submit]'); pg.wait_for_timeout(900)
    print('route stops', pg.locator('ol.dir li').count(), '| onroute', pg.evaluate("document.querySelectorAll('#route .marks polygon').length"))
    pg.screenshot(path=str(OUT / '2-route.png'))
    pg.click('[data-act=enter]'); pg.wait_for_timeout(300)
    pg.screenshot(path=str(OUT / '3-interior-lobby.png'), full_page=False)
    pg.click('#inBack')
    pg.fill('#q', 'Win32_Process (root\\cimv2)'); pg.click('#searchForm button[type=submit]'); pg.wait_for_timeout(600)
    pg.click('[data-act=enter]'); pg.wait_for_timeout(200)
    pg.click('.floor[data-r="0"]'); pg.wait_for_timeout(200)
    pg.screenshot(path=str(OUT / '4-interior-resident.png'))
    pg.click('#inBack')
    pg.click('#tTraffic'); pg.wait_for_timeout(300); pg.screenshot(path=str(OUT / '5-traffic.png')); pg.click('#tTraffic')
    pg.click('#tZoning'); pg.wait_for_timeout(300); pg.screenshot(path=str(OUT / '6-zoning.png')); pg.click('#tZoning')
    pg.click('#tUnder'); pg.wait_for_timeout(300)
    print('lines', pg.locator('#subway .line').count())
    pg.fill('#q', 'Win32_DiskDrive'); pg.click('#searchForm button[type=submit]'); pg.wait_for_timeout(300)
    pg.click('#tUnder'); pg.wait_for_timeout(300)
    pg.screenshot(path=str(OUT / '7-underground.png'))
    pg.click('#tUnder')
    pg.click('#tData'); pg.wait_for_timeout(200); pg.screenshot(path=str(OUT / '8-data.png'))
    pg.set_input_files('#file', str(OUT / 'quirky.json')); pg.wait_for_timeout(1500)
    print('import msg:', pg.text_content('#importMsg'), '| source:', pg.text_content('#sourceText'))
    print('quirky buildings', pg.evaluate('M.blds.length'), 'painted', pg.evaluate('M.painted'), 'lines', pg.locator('#subway .line').count())
    pg.fill('#q', 'Win32_Thing'); pg.click('#searchForm button[type=submit]'); pg.wait_for_timeout(500)
    pg.click('[data-act=enter]'); pg.wait_for_timeout(200); pg.click('.floor[data-r="0"]'); pg.wait_for_timeout(200)
    print('xss img present:', pg.locator('#interior img').count())
    pg.screenshot(path=str(OUT / '9-quirky.png'))
    pg.click('#inBack')
    # ConfigMgr tab
    pg.click('[data-tab=configmgr]'); pg.wait_for_timeout(800)
    print('cm hash', pg.evaluate('location.hash'), '| buildings painted', pg.evaluate('M.painted'),
          '| lines', pg.evaluate("[...document.querySelectorAll('#subway .line title')].length"))
    pg.screenshot(path=str(OUT / '10-cm-overview.png'))
    r = region(pg, 'configmgr', first='root\\SMS\\site_PS1')
    if r['estates'][0][1] < 5: errs.append(f'configmgr: site campus not split into feature-area estates: {r["estates"][0]}')
    pg.click('[data-tab=windows]'); pg.wait_for_timeout(300); pg.click('[data-tab=configmgr]'); pg.wait_for_timeout(600)
    pg.fill('#q', 'SMS_Application'); pg.click('#searchForm button[type=submit]'); pg.wait_for_timeout(900)
    print('cm route steps', pg.locator('ol.dir li').count(), '| pins', pg.locator('#pins circle').count())
    pg.screenshot(path=str(OUT / '11-cm-route.png'))
    pg.fill('#q', 'SMS_CollectionMember'); pg.click('#searchForm button[type=submit]'); pg.wait_for_timeout(500)
    pg.evaluate("selectBuilding(M.blds.find(b => b.c.n === 'SMS_CollectionMember'))")
    pg.locator('#side button[data-l]').first.click(); pg.wait_for_timeout(700)
    print('line card:', pg.text_content('#side .kicker'))
    pg.screenshot(path=str(OUT / '12-cm-transit.png'))
    pg.click('#tUnder')
    pg.evaluate("openInterior(M.blds.find(b => b.c.n === 'SMS_Collection'))"); pg.wait_for_timeout(300)
    pg.click('.floor[data-r="2"]'); pg.wait_for_timeout(200)
    pg.screenshot(path=str(OUT / '13-cm-interior.png'))
    pg.click('#inBack')
    pg.goto(url + '#configmgr'); pg.wait_for_timeout(600)
    print('deep link tab:', pg.get_attribute('[data-tab=configmgr]', 'aria-current'))
    # A big machine: root\wmi and root\cimv2 split into named estates, none of them huge; same layout on a second load.
    big = big_city(); load_big = "raw => { const d = normalize(raw); DATA.windows = d; showTab('windows'); }"
    pg.goto(url); pg.wait_for_timeout(600); pg.evaluate(load_big, big); pg.wait_for_timeout(600); lay = pg.evaluate(LAYOUT)
    r = region(pg, 'big'); pg.screenshot(path=str(OUT / '14-big-region.png'))
    est = {n: (k, m, names) for n, k, m, names in r['estates']}
    print('big estates:', {n: v[2] for n, v in est.items() if v[0] > 1})
    wmi, cim = est['root\\wmi'], est['root\\cimv2']
    if wmi[0] < 4 or wmi[1] > 1500 or 'Network Docks' not in wmi[2] or 'Radio Tower Quarter' not in wmi[2]: errs.append(f'big: root\\wmi estates {wmi}')
    if cim[0] < 2 or 'Counter Exchange' not in cim[2]: errs.append(f'big: root\\cimv2 estates {cim}')
    if any(v[0] > 1 for n, v in est.items() if 'Village' in n): errs.append('big: a small town was split')
    pg.goto(url); pg.wait_for_timeout(600); pg.evaluate(load_big, big); pg.wait_for_timeout(600)
    if pg.evaluate(LAYOUT) != lay: errs.append('big: layout differs between two loads')
    # Far away, a click on a small town zooms to it.
    pg.evaluate(REGION)
    t = pg.evaluate("(() => { const t = M.towns[M.towns.length - 1], [x, y] = P((t.i0 + t.i1) / 2, (t.j0 + t.j1) / 2), s = innerWidth / vb.w; return [t.num, (x - vb.x) * s, (y - vb.y) * s]; })()")
    pg.mouse.click(t[1], t[2]); pg.wait_for_timeout(900)
    if not pg.evaluate(f"(() => {{ const t = M.towns[{t[0] - 1}], [x, y] = P((t.i0 + t.i1) / 2, (t.j0 + t.j1) / 2); return vb.w < 3000 && x > vb.x && x < vb.x + vb.w && y > vb.y && y < vb.y + vb.h; }})()"):
        errs.append('big: clicking a far-away town did not zoom to it')
    # Towns added live keep off the river and the rail, move nothing, and their roads cross the river on bridges as at load.
    lt = pg.evaluate(LIVE_TOWNS, 8); print('big: live towns:', lt)
    if lt['added'] != 8 or lt['moved'] or lt['onRiver'] or lt['onHill']: errs.append(f'big: towns added live: {lt}')
    region(pg, 'big + live towns', first=None)
    br.close()

# Served site: /privacy/, /terms/, /docs/ and /contact/ load, every page footer links all three, the site menu works by keyboard,
# and no page asks Google for fonts.
import functools, http.server, threading
class Quiet(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *a): pass
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 0), functools.partial(Quiet, directory=str(pathlib.Path(__file__).parent.parent / 'web' / 'dist')))
threading.Thread(target=srv.serve_forever, daemon=True).start()
base = f'http://127.0.0.1:{srv.server_address[1]}'
with sync_playwright() as p:
    br = p.chromium.launch(args=ARGS); watch(br, errs); pg = br.new_page()
    reqs = []; pg.on('request', lambda r: reqs.append(r.url))
    fonts = {}; pg.on('response', lambda r: '/brand/fonts/' in r.url and fonts.__setitem__(r.url, r.status))
    for path in ('/', '/privacy/', '/terms/', '/docs/', '/docs/live-contract/', '/contact/', '/learn/'):
        r = pg.goto(base + path); pg.wait_for_timeout(500)
        if not r or r.status != 200: errs.append(f'{path} -> {r and r.status}')
        if not pg.evaluate("document.fonts.check('16px \"IBM Plex Sans\"')"): errs.append(f'{path}: IBM Plex Sans not loaded')
        if path == '/learn/': continue
        links = pg.evaluate("[...document.querySelectorAll('footer a')].map(a => new URL(a.href).pathname)")
        missing = [t for t in ('/privacy/', '/terms/', '/docs/') if t not in links]
        print(f'{path} h1: {pg.text_content("h1")!r} | footer {links}')
        if missing: errs.append(f'{path} footer missing {missing}')
    # one site header and one footer on every site page. The current page is marked, and apart from that mark the
    # six pages carry the same header and footer. By keyboard only: the skip link comes first, each group opens with
    # Enter or Space and closes with Escape (focus back on its toggle), and at 320 px the menu button does the same for
    # the whole menu, where Tab follows the drawn order. Nothing scrolls sideways, and an open dropdown is on top of the page.
    MENU = {'How it works': ['/learn/', '/#how', '/docs/', '/docs/live-contract/'], 'Cities': ['/learn/cim/', '/learn/configmgr/'],
            'About': ['/privacy/', '/terms/', '/contact/']}
    FOOT = ['/learn/cim/', '/#byo', '/docs/', '/docs/live-contract/', '/privacy/', '/terms/', '/contact/']
    mp = br.new_page(); mp.on('pageerror', lambda e: errs.append('pageerror: ' + str(e)))
    same = {}
    SITE = ('/', '/docs/', '/docs/live-contract/', '/privacy/', '/terms/', '/contact/')
    for path in SITE:
        mp.goto(base + path)
        cur, foot, *same[path] = mp.evaluate('''[[...document.querySelectorAll('[aria-current=page]')].map(a => a.closest('.site-top, .site-foot') && a.getAttribute('href')),
            [...document.querySelectorAll('.site-foot nav a')].map(a => a.getAttribute('href')),
            ...[...document.querySelectorAll('.site-top, .site-foot')].map(n => n.outerHTML.replaceAll(' aria-current="page"', ''))]''')
        if cur != [path] * (1 if path == '/' else 2): errs.append(f'{path}: aria-current="page" is on {cur}')   # '/': the logo; others: menu and footer
        if foot != FOOT: errs.append(f'{path}: footer links {foot}')
    if len(same['/']) != 2 or any(v != same['/'] for v in same.values()): errs.append('the site header or footer differs between pages')
    seen = "[...document.querySelectorAll('%s')].filter(a => a.checkVisibility()).map(a => a.getAttribute('href'))"
    fits = 'document.documentElement.scrollWidth <= document.documentElement.clientWidth'
    state = "[document.querySelectorAll('.site-top details[open]').length, document.activeElement.textContent.trim() || document.activeElement.className]"
    for path in ('/', '/privacy/'):
        for width in (1280, 320):
            tag = f'{path} menu at {width} px'; narrow = width == 320
            mp.set_viewport_size({'width': width, 'height': 800}); mp.goto(base + path)
            mp.keyboard.press('Tab')
            if mp.evaluate("[document.activeElement.className, document.activeElement.hash, !!document.querySelector('main#main')]") != ['skip', '#main', True]: errs.append(f'{tag}: the skip link is not first')
            if mp.evaluate("[...document.querySelectorAll('.site-top nav[aria-label=Main] summary')].map(s => s.textContent)") != list(MENU): errs.append(f'{tag}: groups')
            if not mp.evaluate(fits): errs.append(f'{tag}: scrolls sideways when closed')
            if mp.evaluate(seen % '.site-top .cta') != ([] if narrow else ['/learn/cim/']) or mp.locator('.site-top .menu-btn').is_visible() != narrow: errs.append(f'{tag}: button or menu button shown at the wrong width')
            reach = []
            if narrow:
                mp.focus('.site-top .menu-btn'); mp.keyboard.press('Enter')
                # Tab walks the open menu in the order it is drawn: the three groups, then the button, each below the last.
                walk = [mp.evaluate("[document.activeElement.textContent.trim(), document.activeElement.getBoundingClientRect().top]")]
                for _ in range(4): mp.keyboard.press('Tab'); walk.append(mp.evaluate("[document.activeElement.textContent.trim(), document.activeElement.getBoundingClientRect().top]"))
                if [t for t, _ in walk] != ['', *MENU, 'Open the city'] or [y for _, y in walk] != sorted(y for _, y in walk): errs.append(f'{tag}: Tab order in the open menu is {walk}')
                if mp.get_attribute('.site-top .menu-btn', 'aria-expanded') != 'true' or not mp.evaluate(fits): errs.append(f'{tag}: menu button did not open the menu, or it scrolls sideways')
            for k, (name, want) in enumerate(MENU.items()):
                mp.locator('.site-top summary').nth(k).focus(); mp.keyboard.press('Space' if k == 1 else 'Enter')
                got = mp.evaluate(seen % '.site-top details[open] a'); reach += got
                mp.keyboard.press('Tab')
                top = mp.evaluate("(() => { const a = document.activeElement, r = a.getBoundingClientRect(); return [a.getAttribute('href'), document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2) === a, r.width >= 24 && r.height >= 24]; })()")
                if got != want or top != [want[0], True, True] or not mp.evaluate(fits): errs.append(f'{tag}: {name} opened to {got}, first link {top}')
                mp.keyboard.press('Escape')
                if mp.evaluate(state) != [0, name]: errs.append(f'{tag}: Escape in {name} left {mp.evaluate(state)}')
            if narrow:
                if reach + mp.evaluate(seen % '.site-top .cta') != sum(MENU.values(), []) + ['/learn/cim/']: errs.append(f'{tag}: reached {reach}')
                mp.keyboard.press('Escape')
                if mp.evaluate(state) != [0, 'menu-btn'] or mp.get_attribute('.site-top .menu-btn', 'aria-expanded') != 'false' or mp.evaluate(seen % '.site-top nav a'): errs.append(f'{tag}: Escape did not close the menu')
            else:   # a click outside closes the open group, and so does moving focus out of it
                mp.locator('.site-top summary').first.click(); mp.mouse.click(640, 700); a = mp.evaluate(state)[0]
                mp.locator('.site-top summary').first.click(); mp.focus('.site-top .cta'); b = mp.evaluate(state)[0]
                if [a, b] != [0, 0]: errs.append(f'{tag}: open groups after a click outside and a focus move: {[a, b]}')
            print(tag, 'ok' if not any(e.startswith(tag) for e in errs) else 'FAILED')
    # Following Overview on the landing page stays on the page, so the menu has to close itself.
    frames = 'new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))'   # the next rendering, no fixed wait
    shown = "[document.querySelector('.site-top .menu-btn').getAttribute('aria-expanded'), document.querySelector('.site-menu').checkVisibility(), document.querySelectorAll('.site-top details[open]').length]"
    mp.set_viewport_size({'width': 320, 'height': 800}); mp.goto(base + '/')
    mp.focus('.site-top .menu-btn'); mp.keyboard.press('Enter'); mp.locator('.site-top summary').first.focus(); mp.keyboard.press('Enter')
    mp.focus('.site-top a[href="/#how"]'); mp.keyboard.press('Enter'); mp.evaluate(frames)
    got = [mp.evaluate('location.hash')] + mp.evaluate(shown); print('Overview from the open menu:', got)
    if got != ['#how', 'false', False, 0]: errs.append(f'Overview from the open menu at 320 px left {got}')
    # Widening past 720 px with the menu open: the menu button goes, the groups show, focus stays in the menu; narrowing
    # again, aria-expanded says what is shown.
    mp.goto(base + '/privacy/'); mp.focus('.site-top .menu-btn'); mp.keyboard.press('Enter')
    mp.set_viewport_size({'width': 1000, 'height': 800}); mp.evaluate(frames)
    wide = mp.evaluate("[document.querySelector('.site-top .menu-btn').checkVisibility(), [...document.querySelectorAll('.site-top summary')].filter(s => s.checkVisibility()).length, document.activeElement.textContent.trim().slice(0, 20), document.querySelector('.site-top .menu-btn').getAttribute('aria-expanded')]") + [mp.evaluate(fits)]
    mp.set_viewport_size({'width': 320, 'height': 800}); mp.evaluate(frames)
    back = mp.evaluate(shown); print('menu open, then 1000 px:', wide, 'back at 320 px:', back)
    if wide != [False, 3, 'How it works', 'false', True]: errs.append(f'menu open at 320 px, then 1000 px wide: {wide}')
    if (back[0] == 'true') != back[1] or not mp.evaluate(fits): errs.append(f'back at 320 px: aria-expanded and the menu disagree, or it scrolls sideways: {back}')
    # the text pages. From 1080 px wide the contents list is a column to the right of the text and stays in view;
    # the text is 72ch wide, as before. 72ch is measured in the page, because its pixel width depends on how the machine
    # renders the font (734.39 px, or 720 px with full hinting, which rounds each glyph to whole pixels). Below 1080 px there is one column and
    # the list is closed behind an "On this page" button. Nothing overlaps or scrolls sideways at any width.
    BP = 1080
    measure = "(() => { const d = document.createElement('div'); d.style.cssText = 'position:absolute;width:72ch'; document.querySelector('article').append(d); const w = d.getBoundingClientRect().width; d.remove(); return w; })()"
    def go(page, path):   # every measurement below is taken with the fonts in
        page.goto(base + path); page.evaluate('document.fonts.ready')
    TEXT = ('/docs/', '/docs/live-contract/', '/privacy/', '/terms/')
    geo = """(() => { const r = s => { const b = document.querySelector(s).getBoundingClientRect(); return [b.left, b.top, b.right, b.bottom]; }, b = document.querySelector('.toc button');
        return { toc: r('.toc'), text: r('article section p'), first: r('article p'), button: b && b.getAttribute('aria-expanded'), vh: innerHeight,
                 links: [...document.querySelectorAll('.toc a')].filter(a => a.checkVisibility()).length }; })()"""
    # Nothing in the text is wider than its column (long names and URLs, lists; code blocks wrap, and the spaces that hang
    # at their line ends do not count), the page does not scroll sideways.
    inside = """(() => { const c = document.querySelector('article section') || document.querySelector('article'), right = c.getBoundingClientRect().right + .5;
        return [...document.querySelectorAll('article section *, article > *:not(.toc)')].filter(n => n.getBoundingClientRect().right > right && !n.closest('pre code') || n.scrollWidth > n.clientWidth + 1 && n.matches('pre')).map(n => n.outerHTML.slice(0, 60)); })()"""
    ontop = "(() => { const a = %s, r = a.getBoundingClientRect(), t = document.elementFromPoint(r.x + r.width / 2, r.y + Math.min(r.height, innerHeight - r.y) / 2); return a.contains(t); })()"
    mp.emulate_media(reduced_motion='reduce')   # in-page links jump, so the checks need no wait
    for path in TEXT:
        for width in (280, 320, 390, 768, BP - 1, BP, 1280, 1920):
            mp.set_viewport_size({'width': width, 'height': 800}); go(mp, path)
            g, out = mp.evaluate(geo), mp.evaluate(inside); two = g['toc'][0] >= g['text'][2] and g['button'] is None and g['links'] > 0
            one = g['toc'][3] <= g['text'][1] and g['button'] == 'false' and g['links'] == 0
            if not mp.evaluate(fits) or out: errs.append(f'{path} at {width} px: scrolls sideways or overflows its column: {out}')
            if width >= 1280 and abs(g['toc'][2] - g['toc'][0] - 300) > .5: errs.append(f'{path} at {width} px: the contents column is {g["toc"][2] - g["toc"][0]} px wide, not 300')
            if not (two if width >= BP else one): errs.append(f'{path} at {width} px: expected {"two columns" if width >= BP else "one column, contents closed"}: {g}')
            if width >= BP and abs(g['text'][2] - g['text'][0] - mp.evaluate(measure)) > .5: errs.append(f'{path} at {width} px: text column is {g["text"][2] - g["text"][0]} px, and 72ch is {mp.evaluate(measure)} px')
    for path in ('/docs/live-contract/', '/privacy/'):
        tag = f'{path} layout'
        mp.set_viewport_size({'width': 1280, 'height': 800}); go(mp, path); g = mp.evaluate(geo)
        print(tag, 'at 1280 px: text', round(g['text'][0], 2), 'to', round(g['text'][2], 2), '=', round(g['text'][2] - g['text'][0], 2), 'px, 72ch =', round(mp.evaluate(measure), 2), 'px | contents', round(g['toc'][0], 2), 'to', round(g['toc'][2], 2))
        # The About dropdown opens over the contents column and stays on top of it.
        mp.locator('.site-top summary').nth(2).click()
        if not all(mp.evaluate(ontop % f"document.querySelectorAll('.site-top details[open] a')[{k}]") for k in range(3)): errs.append(f'{tag}: the open About dropdown is under the contents column')
        mp.keyboard.press('Escape')
        mp.evaluate("scrollTo({ top: 2000, behavior: 'instant' })"); s = mp.evaluate(geo)
        if not (mp.evaluate('scrollY') > 1000 and s['toc'][1] >= 0 and s['toc'][3] <= s['vh'] and s['toc'][0] >= s['text'][2]): errs.append(f'{tag}: contents not in view after scrolling 2000 px: {s}')
        for k in (2, -1):   # a contents link lands with its heading in view and nothing over it
            link = mp.locator('.toc a').nth(k); link.click(); mp.evaluate(frames)
            y = mp.evaluate("document.querySelector(location.hash).getBoundingClientRect().top")
            if link.get_attribute('href') != mp.evaluate('location.hash') or not 0 <= y < 800 - 40 or not mp.evaluate(ontop % 'document.querySelector(location.hash)'): errs.append(f'{tag}: contents link {k} left its heading at {y}')
        # The contents list ends above the footer.
        mp.evaluate("scrollTo({ top: document.documentElement.scrollHeight, behavior: 'instant' })")
        if mp.evaluate("document.querySelector('.toc').getBoundingClientRect().bottom > document.querySelector('.site-foot').getBoundingClientRect().top"): errs.append(f'{tag}: contents column over the footer')
        # 320 px: the list is closed, so the text starts early; Tab reaches the button, Enter opens it, Tab goes on to the first link.
        mp.set_viewport_size({'width': 320, 'height': 700}); go(mp, path); g = mp.evaluate(geo)
        print(tag, 'at 320 px: contents closed,', round(g['toc'][3] - g['toc'][1]), 'px tall | first paragraph at', round(g['first'][1]), 'px | first section paragraph at', round(g['text'][1]), 'px')
        if g['first'][1] > 1.5 * 700 or g['toc'][3] - g['toc'][1] > 64: errs.append(f'{tag} at 320 px: the text starts late or the closed contents are tall: {g}')
        if path == '/privacy/' and g['text'][1] > 1.5 * 700: errs.append(f'{tag} at 320 px: the first section starts at {g["text"][1]} px')
        for _ in range(12):
            mp.keyboard.press('Tab')
            if mp.evaluate("!!document.activeElement.closest('.toc')"): break
        ring = "(() => { const c = getComputedStyle(document.activeElement); return [c.outlineStyle, c.outlineWidth, c.outlineColor, c.outlineOffset]; })()"
        got = [mp.evaluate("document.activeElement.textContent"), mp.evaluate(ring)]; mp.keyboard.press('Enter'); o = mp.evaluate(geo)
        mp.keyboard.press('Tab'); got += [mp.evaluate("document.activeElement.getAttribute('href')"), mp.evaluate(ring), mp.evaluate(ontop % 'document.activeElement')]
        want = ['solid', '2px', 'rgb(232, 163, 61)', '2px']   # the site menu's focus ring
        if got != ['On this page', want, mp.locator('.toc a').first.get_attribute('href'), want, True] or o['button'] != 'true' or o['links'] < 6 or o['toc'][3] > o['text'][1] or not mp.evaluate(fits) or mp.evaluate(inside):
            errs.append(f'{tag} at 320 px: opening the contents by keyboard: {got} {o}')
        mp.keyboard.press('Shift+Tab'); mp.keyboard.press('Space')
        if mp.evaluate(geo)['links'] or mp.get_attribute('.toc button', 'aria-expanded') != 'false': errs.append(f'{tag} at 320 px: Space did not close the contents')
        print(tag, 'ok' if not any(e.startswith(tag) for e in errs) else 'FAILED')
    # Widening past 1080 px with the "On this page" button focused: focus goes to the first contents link, not to the page.
    mp.set_viewport_size({'width': 320, 'height': 700}); go(mp, '/privacy/')
    for _ in range(12):
        mp.keyboard.press('Tab')
        if mp.evaluate("!!document.activeElement.closest('.toc')"): break
    mp.set_viewport_size({'width': 1280, 'height': 700}); mp.evaluate(frames); a = mp.evaluate("[document.activeElement.tagName, document.activeElement.getAttribute('href')]")
    mp.set_viewport_size({'width': 320, 'height': 700}); mp.evaluate(frames); b = mp.evaluate("[document.activeElement.tagName, document.activeElement.getAttribute('aria-expanded')]")
    print('contents button focused, then 1280 px:', a, 'back at 320 px:', b)
    if a != ['A', mp.locator('.toc a').first.get_attribute('href')] or b != ['BUTTON', 'false']: errs.append(f'/privacy/: focus after widening with the contents button focused: {a}, then {b}')
    # Without JavaScript the contents list is open at every width, and the nav has its own name.
    nj = br.new_context(java_script_enabled=False, viewport={'width': 320, 'height': 700}).new_page(); go(nj, '/docs/live-contract/')
    if nj.locator('.toc a').count() < 6 or not all(a.is_visible() for a in nj.locator('.toc a').all()) or nj.locator('.toc button').count(): errs.append('/docs/live-contract/ without JavaScript: contents links not all shown')
    if nj.locator('nav').evaluate_all("ns => ns.map(n => n.getAttribute('aria-label') || document.getElementById(n.getAttribute('aria-labelledby')).textContent)") != ['Main', 'On this page', 'Footer']: errs.append('/docs/live-contract/: nav names')
    nj.context.close()
    # /contact/. No contents list. Each of the five links carries the one prepared email (taken
    # here from build.py's CONTACT; build.py --self-check pins the subject format), the page shows the same text, the webmail
    # links say in their names that they open a new tab, Copy address works, and no other page has a mail link.
    from urllib.parse import parse_qs, urlsplit
    sys.path.insert(0, str(pathlib.Path(__file__).parent.parent / 'web')); from build import CONTACT
    HOSTS = ['', 'mail.google.com', 'outlook.live.com', 'outlook.office.com', 'compose.mail.yahoo.com']
    PATHS = [CONTACT['to'], '/mail/', '/mail/0/deeplink/compose', '/mail/deeplink/compose', '/']
    mail = "[...document.querySelectorAll('a')].filter(a => /^mailto:|mail\\.google|outlook\\.|mail\\.yahoo/.test(a.getAttribute('href'))).map(a => [a.getAttribute('href'), a.target, a.rel, a.textContent])"
    cp = br.new_context(viewport={'width': 1280, 'height': 800}, permissions=['clipboard-read', 'clipboard-write']).new_page()
    cp.on('pageerror', lambda e: errs.append('pageerror: ' + str(e)))
    go(cp, '/contact/'); links = cp.evaluate(mail); print('/contact/ links:', [t for *_, t in links])
    if [(urlsplit(h).netloc, urlsplit(h).path) for h, *_ in links] != list(zip(HOSTS, PATHS)): errs.append(f'/contact/: mail links {[h[:50] for h, *_ in links]}')
    for h, target, rel, text in links:
        u = urlsplit(h); q = parse_qs(u.query, keep_blank_values=True, strict_parsing=True); web = u.scheme == 'https'
        got = [q['to'][0] if web else u.path, q['su' if 'google' in u.netloc else 'subject'][0], q['body'][0].replace('\r\n', '\n')]
        if got != [CONTACT['to'], CONTACT['subject'], CONTACT['body']]: errs.append(f'/contact/ {text}: carries {got}')
        if ('new tab' in text) != web: errs.append(f'/contact/ {text}: only the webmail links say they open in a new tab')
        if u.scheme not in ('https', 'mailto') or '+' in h or ('%0D%0A' in h) == web or sorted(q) != sorted(['to'] * web + ['su' if 'google' in u.netloc else 'subject', 'body'] + ['view', 'fs'] * ('google' in u.netloc)): errs.append(f'/contact/ {text}: encoding or parameters of {h[:80]}')
        if [target, rel] != (['_blank', 'noopener'] if web else ['', '']): errs.append(f'/contact/ {text}: target and rel are {[target, rel]}')
    shown = [cp.text_content('#address'), cp.text_content('#subject'), cp.text_content('#body')]
    if shown != [CONTACT['to'], CONTACT['subject'], CONTACT['body']] or len(CONTACT) != 3: errs.append(f'/contact/: the page shows {shown}')
    for _ in range(12):   # the copy button by keyboard
        cp.keyboard.press('Tab')
        if cp.evaluate("document.activeElement.id") == 'copy': break
    before = cp.text_content('#copied'); cp.keyboard.press('Enter'); cp.wait_for_function("document.querySelector('#copied').textContent")
    got = [before, cp.text_content('#copied'), cp.evaluate('navigator.clipboard.readText()'), cp.get_attribute('#copied', 'aria-live')]; print('/contact/ copy:', got)
    if got != ['', 'Copied.', CONTACT['to'], 'polite']: errs.append(f'/contact/: Copy address: {got}')
    cp.evaluate("() => { navigator.clipboard.writeText = () => Promise.reject(new Error('blocked')); }"); cp.click('#copy'); cp.wait_for_function("document.querySelector('#copied').textContent.startsWith(\"Couldn't copy\")")
    if cp.evaluate("[...document.querySelectorAll('.site-top [aria-current=page]')].map(a => a.textContent)") != ['Contact']: errs.append('/contact/: the menu does not mark Contact')
    for width in (280, 320, 390, 768, BP - 1, BP, 1280, 1920):
        cp.set_viewport_size({'width': width, 'height': 800}); go(cp, '/contact/')
        if not cp.evaluate(fits) or width < BP and cp.evaluate(inside) or cp.locator('.toc').count() or cp.evaluate("document.querySelector('.send').getBoundingClientRect().width") > cp.evaluate(measure) + .5: errs.append(f'/contact/ at {width} px: scrolls sideways, has a contents list, or is wider than the text measure')
    # The template is a card in the right column from 1080 px: 440 px wide, its right edge on the container's, at least
    # 48 px clear of the options (the left column gives way where 72ch does not fit), top in line with the title, nothing
    # wider than the card. Under 1080 px it is below the options.
    card = """(() => { const r = s => document.querySelector(s).getBoundingClientRect(), c = r('.side'), o = r('.send');
        return { right: c.left >= o.right, below: c.top >= o.bottom && c.left === o.left, top: Math.abs(c.top - r('h1').top), fit: [...document.querySelectorAll('.side > *')].every(n => n.getBoundingClientRect().right <= c.right && n.scrollWidth <= n.clientWidth + 1), w: [o.width, c.width], gap: c.left - o.right, edge: Math.abs(c.right - r('article').right) + Math.abs(c.right - (r('main').right - 24)) }; })()"""
    for width in (390, BP - 1, BP, 1150, 1200, 1280, 1440, 1920):
        cp.set_viewport_size({'width': width, 'height': 800}); go(cp, '/contact/'); c = cp.evaluate(card)
        if width >= BP and (abs(c['w'][1] - 440) > 1 or c['edge'] > .5 or c['gap'] < 48 or c['w'][0] < 480 or c['w'][0] > cp.evaluate(measure) + .5): errs.append(f'/contact/ at {width} px: card width, right edge, gap or left column: {c}')
        if not (c['fit'] and cp.evaluate(fits) and (c['right'] and c['top'] <= 3 and not c['below'] if width >= BP else c['below'] and not c['right'])): errs.append(f'/contact/ at {width} px: template card: {c}')
        if width >= BP: print(f'/contact/ at {width} px: options {round(c["w"][0], 2)} px wide, gap {round(c["gap"], 2)} px, template card {round(c["w"][1], 2)} px wide')
    for path in SITE[:-1]:
        go(cp, path)
        if cp.evaluate(mail): errs.append(f'{path}: has a mail link: {cp.evaluate(mail)}')
        if path != '/' and not cp.locator('main a[href="/contact/"]', has_text=CONTACT['to']).count(): errs.append(f'{path}: its contact sentence does not link to /contact/')
    cp.context.close()
    # Without JavaScript the copy button is not shown and the five links are.
    nj = br.new_context(java_script_enabled=False, viewport={'width': 390, 'height': 844}).new_page(); go(nj, '/contact/')
    if nj.locator('#copy').is_visible() or not nj.locator('#address').is_visible() or [a.is_visible() for a in nj.locator('.send a').all()] != [True] * 5: errs.append('/contact/ without JavaScript: copy button shown or links missing')
    nj.context.close()
    mp.close()
    pg.goto(base + '/docs/#export-your-machine'); pg.wait_for_timeout(300)
    if not pg.evaluate("!!document.getElementById('export-your-machine') && !!document.querySelector('.toc a[href=\"#export-your-machine\"]')"):
        errs.append('/docs/: heading anchor #export-your-machine or its TOC link missing')
    # ---- site basics (this block only) ----
    # /404.html has the site header and footer, marks no menu link, and its links load. Served for a deep missing path,
    # as GitHub Pages does, it still gets its fonts and its logo. Each site page has one canonical for its own address and
    # a preview image that is in the build. sitemap.xml lists exactly the public pages, robots.txt points to it, and the
    # manifest opens the city with icons that are there.
    import re, urllib.request, xml.etree.ElementTree as ET
    from urllib.parse import urljoin
    ORIGIN = 'https://cimcity.app'
    def fetch(path):   # no proxy: the server is on this machine
        try: return urllib.request.build_opener(urllib.request.ProxyHandler({})).open(base + path).read().decode('utf-8', 'replace')
        except Exception as e: errs.append(f'GET {path}: {e}'); return ''
    PAGE404 = "[document.querySelectorAll('header.site-top').length, document.querySelectorAll('footer.site-foot').length, document.querySelectorAll('[aria-current]').length, document.fonts.check('16px \"IBM Plex Sans\"'), [...document.images].every(i => i.complete && i.naturalWidth > 0), document.querySelector('h1').textContent]"
    r = pg.goto(base + '/404.html'); pg.evaluate('document.fonts.ready')
    links = pg.evaluate("[...document.querySelectorAll('a[href]')].map(a => a.getAttribute('href'))"); main = pg.evaluate("[...document.querySelectorAll('main a')].map(a => a.getAttribute('href'))")
    got = pg.evaluate(PAGE404); print('/404.html:', r.status, got, 'main links', main, '| links on the page:', len(links))
    if r.status != 200 or got != [1, 1, 0, True, True, 'Page not found'] or main != ['/', '/docs/', '/learn/cim/']: errs.append(f'/404.html: status {r.status}, {got}, main links {main}')
    links = [h for h in links if not h.startswith('https://')]   # credits off the site (Kenney): not ours to load
    if [h for h in links if h[0] not in '/#']: errs.append(f'/404.html: links that depend on the path: {[h for h in links if h[0] not in "/#"]}')
    for href in sorted({h.split('#')[0] for h in links} - {''}): fetch(href)
    pg.route('**/old/deep/link/', lambda route: route.fulfill(status=404, content_type='text/html', body=fetch('/404.html')))
    r = pg.goto(base + '/old/deep/link/'); pg.evaluate('document.fonts.ready'); got = pg.evaluate(PAGE404); print('/404.html served for /old/deep/link/:', r.status, got)
    if r.status != 404 or got != [1, 1, 0, True, True, 'Page not found']: errs.append(f'/404.html served for a deep path: status {r.status}, {got}')
    pg.unroute('**/old/deep/link/')
    PUBLIC = ['/', '/docs/', '/docs/live-contract/', '/privacy/', '/terms/', '/contact/']
    for path in PUBLIC:
        text = fetch(path); tag = lambda pat: re.findall(pat + r'="([^"]*)">', text)
        got = [tag('<link rel="canonical" href'), tag('<meta property="og:url" content'), len(tag('<meta property="og:title" content')), tag('<meta name="twitter:card" content')]
        image = tag('<meta property="og:image" content')
        if got != [[ORIGIN + path], [ORIGIN + path], 1, ['summary_large_image']]: errs.append(f'{path}: canonical, og:url, og:title count, twitter:card are {got}')
        if len(image) != 1 or not image[0].startswith(ORIGIN + '/') or not fetch(image[0][len(ORIGIN):]): errs.append(f'{path}: og:image {image} is not one file in the build')
    if 'rel="canonical"' in fetch('/404.html') or 'content="noindex"' not in fetch('/404.html'): errs.append('/404.html: has a canonical link or lacks noindex')
    locs = [e.text for e in ET.fromstring(fetch('/sitemap.xml') or '<x/>').iter('{http://www.sitemaps.org/schemas/sitemap/0.9}loc')]; print('sitemap.xml:', locs)
    if sorted(locs) != sorted(ORIGIN + p for p in PUBLIC + ['/learn/cim/', '/learn/configmgr/']): errs.append(f'sitemap.xml lists {locs}')
    for loc in locs: fetch(loc[len(ORIGIN):])
    robots = fetch('/robots.txt').splitlines(); print('robots.txt:', robots)
    if robots != ['User-agent: *', 'Allow: /', '', f'Sitemap: {ORIGIN}/sitemap.xml']: errs.append(f'robots.txt is {robots}')
    app = json.loads(fetch('/brand/site.webmanifest') or '{}'); print('manifest:', {k: v for k, v in app.items() if k != 'icons'}, [i['src'] for i in app.get('icons', [])])
    if [app.get('start_url'), app.get('scope'), app.get('background_color'), app.get('theme_color')] != ['/learn/cim/', '/', '#0E141C', '#0E141C'] or len(app.get('icons', [])) != 3: errs.append(f'manifest: {app}')
    for path in [app.get('start_url', '/')] + [urljoin('/brand/site.webmanifest', i['src']) for i in app.get('icons', [])]:
        if not fetch(path): errs.append(f'manifest: {path} is not in the build')
    # ---- end of site basics ----
    # each city has its own URL; /learn/ and old hash links land on the right one; the tab switch swaps the path.
    city = "[location.pathname, document.querySelector('.tab[aria-current=page]').dataset.tab, document.title, document.querySelector('link[rel=canonical]').href, M.blds.some(b => b.c.n === 'SMS_Collection')]"
    for path, want in (('/learn/cim/', ['/learn/cim/', 'windows', False]), ('/learn/configmgr/', ['/learn/configmgr/', 'configmgr', True]),
                       ('/learn/', ['/learn/cim/', 'windows', False]), ('/learn/#windows', ['/learn/cim/', 'windows', False]),
                       ('/learn/#configmgr', ['/learn/configmgr/', 'configmgr', True]), ('/#configmgr', ['/learn/configmgr/', 'configmgr', True])):
        pg.goto(base + path); pg.wait_for_url('**/learn/*/'); pg.wait_for_timeout(500)
        got = pg.evaluate(city); print(path, '->', got)
        title = 'CimCity: ' + ('ConfigMgr' if want[2] else 'Windows CIM') + ' city'
        if [got[0], got[1], got[4]] != want or got[2] != title or not got[3].endswith(want[0]): errs.append(f'{path}: {got}')
    pg.click('[data-tab=windows]'); pg.wait_for_timeout(500)
    if pg.evaluate(city)[:3] != ['/learn/cim/', 'windows', 'CimCity: Windows CIM city']: errs.append(f'tab switch: {pg.evaluate(city)}')
    pg.go_back(); pg.wait_for_timeout(500)
    if pg.evaluate(city)[:2] != ['/learn/configmgr/', 'configmgr']: errs.append(f'back: {pg.evaluate(city)}')
    # each city opens with its own intro; Hide remembers it per city (across reloads), the other city keeps its own.
    pg2 = br.new_context().new_page(); intro = "document.querySelector('#side .intro h3')?.textContent ?? ''"
    pg2.goto(base + '/learn/cim/'); pg2.wait_for_timeout(500); first = pg2.evaluate(intro)
    pg2.click('[data-act=intro]'); hid = pg2.evaluate(intro); foc = pg2.evaluate('document.activeElement.id')
    pg2.reload(); pg2.wait_for_timeout(500); after = pg2.evaluate(intro)
    pg2.goto(base + '/learn/configmgr/'); pg2.wait_for_timeout(500); other = pg2.evaluate(intro)
    got = [first, hid, foc, after, other]; print('intro:', got)
    if got != ['What is CIM?', '', 'sideToggle', '', 'What is the SMS Provider?']: errs.append(f'intro: {got}')
    # Imports route by namespace: anything with root\SMS opens the ConfigMgr page.
    pg2.goto(base + '/learn/cim/'); pg2.wait_for_timeout(500); pg2.click('#tData')
    cm = {'format': 'cimcity/1', 'machine': 'SITE1', 'namespaces': [{'name': 'root\\SMS\\site_AB1', 'classes': [{'n': 'SMS_Thing', 'p': [], 'm': [], 'c': 0, 'i': []}]}]}
    pg2.set_input_files('#file', files=[{'name': 'cm.json', 'mimeType': 'application/json', 'buffer': json.dumps(cm).encode()}]); pg2.wait_for_timeout(1500)
    got = pg2.evaluate('[location.pathname, tab]'); print('root\\SMS import ->', got)
    if got != ['/learn/configmgr/', 'configmgr']: errs.append(f'root\\SMS import: {got}')
    # every building can be reached and opened from the side panel with Tab, Shift+Tab, Enter and Space alone:
    # home panel -> town -> neighborhood (where the town has more than one) -> building -> the building's own panel.
    # Focus stays in the panel at every step, Back returns to the control that opened the level, and the number of
    # building buttons (following "Show more") equals the model's count, for one town by keyboard and for all by script.
    ACT = "(() => { const a = document.activeElement, d = a.dataset || {}; return { tag: a.tagName, inside: document.querySelector('#side').contains(a), t: d.t, d: d.d, b: d.b, act: d.act, k: d.k, from: d.from, bh: !!a.classList && a.classList.contains('bh'), id: a.id, text: a.textContent.trim(), title: document.querySelector('#sideTitle').textContent, said: document.querySelector('#liveSay').textContent.trim(), collapsed: document.querySelector('#side').classList.contains('collapsed') }; })()"
    LISTED = "[...document.querySelectorAll('#side .blds [data-b]')].map(n => +n.dataset.b)"
    def tab_to(page, tag, want, key='Tab', limit=400):   # press Tab until the focused control matches; focus never rests on <body>
        for _ in range(limit):
            page.keyboard.press(key); a = page.evaluate(ACT)
            if a['tag'] == 'BODY': errs.append(f'{tag}: focus fell to <body>'); return a
            if want(a): return a
        errs.append(f'{tag}: no such control by {key}'); return a
    def press(page, tag, key):
        page.keyboard.press(key); a = page.evaluate(ACT)
        if not a['inside']: errs.append(f'{tag}: after {key} focus is on {a["tag"]}, outside the side panel')
        return a
    def all_listed(page, tag):   # the buildings a neighborhood lists, with every "Show more" pressed by keyboard
        while page.locator('#side [data-act=more]').count():
            n = len(page.evaluate(LISTED)); tab_to(page, tag + ' show more', lambda a: a['act'] == 'more'); a = press(page, tag + ' show more', 'Enter')
            if len(page.evaluate(LISTED)) <= n or a['b'] != str(page.evaluate(LISTED)[n]): errs.append(f'{tag}: Show more added nothing, or focus is not on the first new building: {a}')
        return page.evaluate(LISTED)
    WALK = """(() => { const side = document.querySelector('#side'), got = [], click = q => side.querySelector(q).click();
        home(); M.towns.forEach((t, k) => { click(`[data-t="${k}"]`);
          for (const d of t.estates) { if (t.estates.length > 1) click(`[data-d="${d.idx}"]`);
            while (side.querySelector('[data-act=more]')) click('[data-act=more]');
            got.push(...[...side.querySelectorAll('.blds [data-b]')].map(n => +n.dataset.b));
            if (t.estates.length > 1) click('.lvl [data-t]'); }
          click('[data-act=towns]'); });
        return [got.length, new Set(got).size, M.blds.length]; })()"""
    def drill(page, tag, town, estate):
        T = page.evaluate(f"(() => {{ const t = M.towns[{town}], d = t.estates[{estate}]; return {{ name: t.name, split: t.estates.length > 1, estates: t.estates.length, count: t.count, d: d.idx, dname: d.name, blds: M.blds.filter(b => b.d === d).map(b => b.idx), town: M.blds.filter(b => b.d.town === t).length }}; }})()")
        tab_to(page, tag + ' town', lambda a: a['t'] == str(town) and a['from'] is None); a = press(page, tag + ' town', 'Enter')
        if T['split']:
            if a['tag'] != 'H3' or a['title'] != T['name'] or page.locator('#side .lvl [data-d]').count() != T['estates'] or f"{T['estates']} neighborhoods" not in a['said']: errs.append(f'{tag}: town level: {a}')
            tab_to(page, tag + ' estate', lambda a: a['d'] == str(T['d'])); a = press(page, tag + ' estate', 'Space')
        if a['tag'] != 'H3' or a['text'] != 'Buildings in ' + T['dname'] or a['title'] != T['dname'] or f"{len(T['blds'])} buildings" not in a['said']: errs.append(f'{tag}: building level: {a}')
        listed = all_listed(page, tag)
        if listed != T['blds']: errs.append(f'{tag}: {T["dname"]} lists {len(listed)} buildings, the model has {len(T["blds"])}')
        # Back, by Shift+Tab and Enter: one level up, focus on the control that opened this level; then in again
        tab_to(page, tag + ' back', lambda a: a['text'].startswith('←'), key='Shift+Tab'); a = press(page, tag + ' back', 'Enter')
        if (a['d'] != str(T['d']) or a['title'] != T['name']) if T['split'] else (a['t'] != str(town) or not a['title'].startswith('Welcome')): errs.append(f'{tag}: Back did not return one level to its control: {a}')
        if T['split']:   # and from the town level back to all towns, onto that town's button
            tab_to(page, tag + ' back to towns', lambda a: a['act'] == 'towns', key='Shift+Tab'); a = press(page, tag + ' back to towns', 'Space')
            if a['t'] != str(town) or not a['title'].startswith('Welcome') or not a['said'].startswith('Welcome'): errs.append(f'{tag}: Back to all towns: {a}')
        bi = T['blds'][min(2, len(T['blds']) - 1)]
        def to_building():   # from the town's button: into the town, its neighborhood, and the building
            press(page, tag, 'Enter')
            if T['split']: tab_to(page, tag + ' estate again', lambda a: a['d'] == str(T['d'])); press(page, tag, 'Enter')
            tab_to(page, tag + ' building', lambda a: a['b'] == str(bi)); return page.evaluate(ACT)['text'], press(page, tag + ' building', 'Enter')
        name, a = to_building()
        st = page.evaluate("[sel ? sel.idx : -1, sel ? sel.c.n : '', document.querySelectorAll('#sel polygon').length > 0, !!document.querySelector('#side [data-act=enter]'), document.querySelector('#side [data-res]')?.textContent]")
        if st[:4] != [bi, a['title'], True, True] or name != f'{st[1]} {st[4]}' or a['said'] != f'{st[1]}: {st[4]}.': errs.append(f'{tag}: the building panel did not open as a canvas click opens it, or was not announced: {st} {a} name {name!r}')
        # Focus is on the building's own heading, not on the button that collapses the panel: Enter again changes nothing.
        b = press(page, tag + ' enter again', 'Enter')
        if not a['bh'] or a['tag'] != 'H3' or not a['text'].startswith(st[1] + ', ') or a['id'] == 'sideToggle' or b['collapsed'] or not b['bh'] or page.evaluate('sel ? sel.idx : -1') != bi: errs.append(f'{tag}: focus after opening a building from the list: {a} then Enter: {b}')
        # Escape from a control in the building's panel: back at the towns list, focus on its first town, never on <body>.
        tab_to(page, tag + ' enter', lambda a: a['act'] == 'enter'); page.keyboard.press('Escape'); a = page.evaluate(ACT)
        if a['tag'] == 'BODY' or a['t'] != '0' or not a['inside'] or not a['said'].startswith('Welcome') or page.evaluate('!!sel'): errs.append(f'{tag}: Escape in a building panel: {a}')
        if town: tab_to(page, tag + ' town', lambda a: a['t'] == str(town) and a['from'] is None)
        name, a = to_building()
        tab_to(page, tag + ' all buildings', lambda a: a['from'] == str(bi)); a = press(page, tag + ' all buildings', 'Enter')   # the way back to the list
        if a['b'] != str(bi): errs.append(f'{tag}: back from the building, focus is not on its button: {a}')
        press(page, tag, 'Enter'); tab_to(page, tag + ' enter', lambda a: a['act'] == 'enter'); page.keyboard.press('Space')
        if page.evaluate("document.querySelector('#interior').hidden || !document.querySelector('#interior').contains(document.activeElement)"): errs.append(f'{tag}: Enter building by keyboard did not open the interior')
        page.keyboard.press('Escape'); a = page.evaluate(ACT)
        if a['act'] != 'enter': errs.append(f'{tag}: focus after leaving the building: {a}')
        tab_to(page, tag + ' close', lambda a: a['act'] == 'home', key='Shift+Tab'); a = press(page, tag + ' close', 'Enter')
        if a['t'] != '0' or not a['said'].startswith('Welcome'): errs.append(f'{tag}: Close: focus on the first town and the towns list announced: {a}')
        # Every panel change the reader causes is said in one line: directions, a transit line, a search; a repeated line is said again.
        said = lambda js: page.evaluate(f"(() => {{ {js}; return document.querySelector('#liveSay').textContent.trim(); }})()")
        lb = page.evaluate("(M.lines[0].A || M.lines[0].S).idx"); want = page.evaluate("[`Directions to ${M.blds[%d].c.n}: `, `${lineName(M.lines[0])}: ${LINE_TYPES[M.lines[0].type]} in ${M.lines[0].d.name}.`]" % lb)
        page.evaluate(f'selectBuilding(M.blds[{lb}])'); got = [said("document.querySelector('#side [data-act=route]').click()")]
        # Directions and a transit line put focus on the new panel's heading (named for the panel), not on the button that collapses it.
        a = page.evaluate(ACT); b = press(page, tag + ' directions heading', 'Enter')
        if a['tag'] != 'H3' or not a['bh'] or a['text'] != 'Directions to ' + page.evaluate(f'M.blds[{lb}].c.n') or b['collapsed'] or not b['bh']: errs.append(f'{tag}: focus after Directions here: {a} then Enter: {b}')
        page.evaluate(f'selectBuilding(M.blds[{lb}])'); got.append(said("document.querySelector('#side [data-l=\"0\"]').click()"))
        a = page.evaluate(ACT); b = press(page, tag + ' line heading', 'Enter'); hn = page.evaluate("(() => { const h = document.activeElement.cloneNode(true); h.querySelectorAll('[aria-hidden]').forEach(n => n.remove()); return [h.textContent, `${lineName(M.lines[0])}, ${LINE_TYPES[M.lines[0].type]} in ${M.lines[0].d.name}`]; })()")
        if a['tag'] != 'H3' or not a['bh'] or hn[0] != hn[1] or b['collapsed'] or not b['bh']: errs.append(f'{tag}: focus after a transit line: {a} {hn} then Enter: {b}')
        page.fill('#q', page.evaluate(f'M.blds[{lb}].c.n')); page.keyboard.press('Enter'); got.append(said(''))
        # A theme change draws the route again in place: nothing is said. The building heading's name has no separator dot.
        page.evaluate("window.__said = document.querySelector('#liveSay').textContent; setTheme(!document.body.classList.contains('dark'), false)")
        if not page.evaluate("__said === document.querySelector('#liveSay').textContent && document.body.classList.contains('routing')"): errs.append(f'{tag}: a theme change announced the route again')
        page.evaluate("setTheme(!document.body.classList.contains('dark'), false)")
        hn = page.evaluate(f"(() => {{ const b = M.blds[{lb}]; selectBuilding(b, true); const h = document.querySelector('#side .bh').cloneNode(true); h.querySelectorAll('[aria-hidden]').forEach(n => n.remove()); return [h.textContent, `${{b.c.n}}, ${{b.d.name}} (${{b.d.ns.name}}), ${{streetLabel(b.s.base, b.s.cls.length >= 12)}}`, document.querySelector('#side .bh').innerText.includes(' \u00b7 ')]; }})()")
        if hn[0] != hn[1] or not hn[2]: errs.append(f'{tag}: building heading name {hn}')
        if not got[0].startswith(want[0]) or ' stop' not in got[0] or got[1] != want[1] or got[2] != got[0]: errs.append(f'{tag}: announced {got}, expected {want}')
        if not page.evaluate("(async () => { const n = document.querySelector('#liveSay'); say('same'); const a = n.textContent; await 0; say('same'); const b = n.textContent; await 0; say('one'); say(''); say('  '); say('two.'); say('three'); return a !== b && b.trim() === 'same' && n.textContent === 'one. two. three'; })()"): errs.append(f'{tag}: a repeated line is not said again, or lines in one run are not joined as sentences')
        page.evaluate('home()')
        print(tag, 'by keyboard:', T['dname'], len(listed), 'of', len(T['blds']), 'buildings | town', T['town'])
        return T
    for path, town, estate in (('/learn/cim/', 0, 0), ('/learn/configmgr/', 0, 1)):
        kb = br.new_context(viewport={'width': 1280, 'height': 800}).new_page(); kb.on('pageerror', lambda e: errs.append('pageerror: ' + str(e)))
        kb.goto(base + path); kb.wait_for_function("typeof M === 'object' && M && document.querySelector('#side [data-t]')")
        if 'Every town and building' in kb.text_content('#mapHelp') or 'open its town in the side panel, then its neighborhood if the town has several' not in kb.text_content('#mapHelp') or kb.get_attribute('#sideBody', 'aria-live') is not None: errs.append(f'{path}: the map help text or the panel live region')
        # Nothing is said on an idle page: after the load's one line, no change to #liveSay.
        kb.evaluate("(() => { window.__says = 0; new MutationObserver(() => __says++).observe(document.querySelector('#liveSay'), { childList: true, characterData: true, subtree: true }); })()"); kb.wait_for_timeout(2000)
        if kb.evaluate('__says') or not kb.text_content('#liveSay').startswith('Welcome to the sample '): errs.append(f'{path}: said while idle: {kb.evaluate("__says")} changes, {kb.text_content("#liveSay")!r}')
        T = drill(kb, path, town, estate)
        if T['split']:   # the whole town by keyboard: every neighborhood's list, added up
            tab_to(kb, path + ' town', lambda a: a['t'] == str(town) and a['from'] is None); press(kb, path, 'Enter'); n = 0
            for k in range(T['estates']):
                d = kb.evaluate(f'M.towns[{town}].estates[{k}].idx'); tab_to(kb, path + ' estate', lambda a: a['d'] == str(d)); press(kb, path, 'Enter'); n += len(all_listed(kb, path))
                tab_to(kb, path + ' back', lambda a: a['t'] == str(town), key='Shift+Tab'); press(kb, path, 'Enter')
            if n != T['town']: errs.append(f'{path}: {T["name"]} reaches {n} buildings by keyboard, the model has {T["town"]}')
            print(path, 'whole town by keyboard:', n, 'of', T['town'])
            tab_to(kb, path + ' back to towns', lambda a: a['act'] == 'towns', key='Shift+Tab'); press(kb, path, 'Enter')
        got = kb.evaluate(WALK); print(path, 'all towns [buttons, distinct, model]:', got)
        if len(set(got)) != 1: errs.append(f'{path}: the panel lists {got[0]} buildings ({got[1]} distinct), the model has {got[2]}')
        # Mouse: a click on a town still moves the map (and now lists the town); a click on the map still selects a building.
        v0 = kb.evaluate('[vb.x, vb.y, vb.w]'); kb.click(f'#side [data-t="{1 if kb.evaluate("M.towns.length") > 1 else 0}"]')
        kb.wait_for_function("v => vb.x !== v[0] || vb.y !== v[1] || vb.w !== v[2]", arg=v0)
        if not kb.locator('#side .lvl').count(): errs.append(f'{path}: a clicked town did not list its buildings')
        kb.wait_for_function("(() => { const k = [vb.x, vb.y, vb.w].join(), same = window.__vb === k; window.__vb = k; return same; })()", polling=200)   # the fly-in is over
        hit = kb.evaluate("""(() => { const s = vb.w / innerWidth;
            for (const b of M.blds) { const [x, y] = P((b.i0 + b.i1) / 2, (b.j0 + b.j1) / 2, b.h / 2), cx = (x - vb.x) / s, cy = (y - vb.y) / s;
              if (cx > 20 && cx < innerWidth - 400 && cy > 160 && cy < innerHeight * .8 && hitBld(x, y) === b && document.elementFromPoint(cx, cy)?.closest('#map')) return [b.idx, cx, cy]; }
            return null; })()""")
        if not hit: errs.append(f'{path}: no building on screen to click')
        else:
            kb.mouse.click(hit[1], hit[2])
            if kb.evaluate('[sel ? sel.idx : -1, !!document.querySelector("#side [data-act=enter]"), document.querySelectorAll("#side .lvl").length]') != [hit[0], True, 0]: errs.append(f'{path}: a click on the map did not select the building over an open list')
        kb.context.close()
    # A deep link says the city and the route as two sentences.
    kb = br.new_context().new_page(); kb.goto(base + '/learn/cim/?route=Win32_Service'); kb.wait_for_function("typeof M === 'object' && M && !!sel")
    if kb.text_content('#liveSay') != 'Welcome to the sample city. Directions to Win32_Service: 5 stops.': errs.append(f'deep link said {kb.text_content("#liveSay")!r}')
    kb.context.close()
    # a mistyped ?route= stays in the city it was asked in (tab, URL, history) and says so; a class of the other city still opens there.
    for path, q, want in (('cim', 'NoSuchClass_zz', ['windows', '/learn/cim/', 'windows', 'No building called "NoSuchClass_zz" in the sample cities.', False]),
                          ('configmgr', 'NoSuchClass_zz', ['configmgr', '/learn/configmgr/', 'configmgr', 'No building called "NoSuchClass_zz" in the sample cities.', False]),
                          ('cim', 'SMS_Collection', ['configmgr', '/learn/configmgr/', 'configmgr', '', True]),
                          ('configmgr', 'Win32_Service', ['windows', '/learn/cim/', 'windows', '', True])):
        kb = br.new_context().new_page(); kb.goto(base + '/learn/'); n0 = kb.evaluate('history.length')
        kb.goto(f'{base}/learn/{path}/?route={q}'); kb.wait_for_function("typeof M === 'object' && M")
        got = kb.evaluate("[tab, location.pathname, document.querySelector('.tab[aria-current]').dataset.tab, document.querySelector('#toast').textContent, !!sel && document.querySelectorAll('ol.dir li').length > 0]")
        if got != want or kb.evaluate('history.length') - n0 != 1 + want[4]: errs.append(f'/learn/{path}/?route={q}: {got}, {kb.evaluate("history.length") - n0} history entries')
        kb.context.close()
    # the first paint is in the theme setTheme will choose. The page cut off before its main script is night, and day for a visitor who chose day.
    cut = pathlib.Path(url[7:]).read_text(encoding='utf-8'); cut = cut[:cut.index("<script>\n'use strict'")]
    # Auto follows the clock (faked here): day from 07:00 to 19:00, night the rest.
    NIGHT, DAY = ['dark', 'rgb(38, 56, 42)', '#141B25', 'undefined'], ['', 'rgb(127, 174, 82)', '#1E2A3A', 'undefined']
    for stored, want in ((None, NIGHT), ('light', DAY), ('auto 12', DAY), ('auto 6', NIGHT), ('auto 19', NIGHT)):
        ctx = br.new_context(); fp = ctx.new_page(); fp.route('**/learn/cim/', lambda r: r.fulfill(body=cut, content_type='text/html; charset=utf-8'))
        if stored: ctx.add_init_script("try { localStorage.setItem('cimcity-theme', '%s') } catch (e) {} %s" % (stored.split()[0], f'Date.prototype.getHours = () => {stored.split()[1]};' if ' ' in stored else ''))
        fp.goto(base + '/learn/cim/')
        got = fp.evaluate("[document.body.className, getComputedStyle(document.body).backgroundColor, document.querySelector('meta[name=theme-color]').content, typeof setTheme]")
        if got != want: errs.append(f'first paint, stored theme {stored}: {got}')
        ctx.close()
    # Auto on the whole page: the boundary changes the theme, a fixed choice (Dark mode) wins over the clock, the Settings
    # switch goes back to the clock, and none of it is said.
    ctx = br.new_context(); ctx.add_init_script("try { localStorage.setItem('cimcity-theme', 'auto') } catch (e) {} window.__h = 12; Date.prototype.getHours = () => __h;")
    ck = ctx.new_page(); ck.goto(base + '/learn/cim/'); ck.wait_for_function("typeof M === 'object' && M && document.querySelector('#side [data-t]')")
    ck.evaluate("(() => { window.__says = 0; new MutationObserver(() => __says++).observe(document.querySelector('#liveSay'), { childList: true, characterData: true, subtree: true }); })()")
    DARK = "document.body.classList.contains('dark')"
    got = [ck.evaluate(DARK), ck.evaluate(f"(() => {{ __h = 19; followClock(); return {DARK}; }})()"),
           ck.evaluate(f"(() => {{ document.querySelector('#tTheme').click(); __h = 22; followClock(); return [{DARK}, localStorage.getItem('cimcity-theme')]; }})()"),
           ck.evaluate(f"(() => {{ document.querySelector('#swClock').click(); return [{DARK}, localStorage.getItem('cimcity-theme')]; }})()"), ck.evaluate('__says')]
    if got != [False, True, [False, 'light'], [True, 'auto'], 0]: errs.append(f'auto theme [noon, 19:00, Dark mode then 22:00, clock switch, lines said]: {got}')
    ctx.close()
    # A long list comes 200 at a time: "Show more" by keyboard reaches the rest, and the list above keeps its place.
    kb = br.new_context(viewport={'width': 1280, 'height': 800}).new_page(); kb.goto(base + '/learn/cim/'); kb.wait_for_function("typeof M === 'object' && M && document.querySelector('#side [data-t]')")
    kb.evaluate("raw => { const d = normalize(raw); DATA.windows = d; showTab('windows'); }", big_city())
    bigd = kb.evaluate("(() => { const d = M.districts.reduce((a, b) => b.count > a.count ? b : a); return [M.towns.indexOf(d.town), d.idx, d.count, d.name, Math.max(...M.towns.map(t => t.count))]; })()")
    tab_to(kb, 'big town', lambda a: a['t'] == str(bigd[0]) and a['from'] is None); press(kb, 'big', 'Enter'); tab_to(kb, 'big estate', lambda a: a['d'] == str(bigd[1])); press(kb, 'big', 'Enter')
    first = len(kb.evaluate(LISTED)); got = all_listed(kb, 'big')
    print('big: largest neighborhood', bigd[3], bigd[2], '| first page', first, '| listed', len(got), '| largest town', bigd[4])
    if first != 200 or len(got) != bigd[2] or bigd[2] <= 200: errs.append(f'big: {bigd[3]} shows {first} first and {len(got)} of {bigd[2]} in all')
    got = kb.evaluate(WALK); print('big: all towns [buttons, distinct, model]:', got)
    if len(set(got)) != 1: errs.append(f'big: the panel lists {got[0]} buildings ({got[1]} distinct), the model has {got[2]}')
    # City services' lists come 200 at a time too: every building timed out, so Healthcare has a Show more, by keyboard.
    ILL = "[...[...document.querySelectorAll('#side .card')].find(c => c.querySelector('h3').textContent === 'Healthcare').querySelectorAll('[data-b]')].map(n => n.dataset.b)"
    kb.evaluate("M.blds.forEach(b => { b.c.c = -1; b.c.err = { code: 'timeout', detail: '' }; }); showServices()")
    n = len(kb.evaluate(ILL)); tab_to(kb, 'services show more', lambda a: a['act'] == 'more'); a = press(kb, 'services show more', 'Enter'); ill = kb.evaluate(ILL)
    if n != 200 or len(ill) <= n or a['b'] != ill[n] or 'timed out' not in a['text']: errs.append(f'services: Healthcare shows {n} first, {len(ill)} after Show more, focus {a}')
    # A town whose classes are all associations has no buildings: its level says so, in the panel and in the announcement.
    assoc = lambda n: {'n': n, 's': '', 'a': False, 'as': True, 'p': [], 'm': [], 'c': -1, 'i': []}
    kb.evaluate("raw => { const d = normalize(raw); DATA.windows = d; showTab('windows'); }", {'format': 'cimcity/1', 'machine': 'X', 'namespaces': [{'name': 'root\\cimv2', 'classes': [dict(assoc('Win32_Thing'), **{'as': False})]}, {'name': 'root\\empty', 'classes': [assoc('Only_Link')]}]})
    kb.click('#side [data-t="1"]'); got = kb.evaluate("[document.querySelector('#side .lvl .card').innerText.replace(/\\s+/g, ' '), document.querySelector('#liveSay').textContent.trim(), document.activeElement.tagName, document.querySelectorAll('#side .blds').length]")
    if got != ['Buildings in empty Quarter No buildings here. Its classes are associations: see Underground.', 'empty Quarter: no buildings.', 'H3', 0]: errs.append(f'a town without buildings: {got}')
    kb.context.close()
    # On a phone the lists scroll inside the bottom sheet, never sideways, and every button is at least 40 px tall.
    for path in ('/learn/cim/', '/learn/configmgr/'):
        ph = br.new_context(viewport={'width': 390, 'height': 844}, is_mobile=True, has_touch=True).new_page(); ph.goto(base + path); ph.wait_for_function("typeof M === 'object' && M && document.querySelector('#side [data-t]')")
        if ph.evaluate("document.querySelector('#side').classList.contains('collapsed')"): ph.tap('#sideToggle')
        hm = ph.evaluate("Math.min(...[...document.querySelectorAll('#side .list.towns button')].map(n => n.getBoundingClientRect().height))")
        if hm < 40: errs.append(f'{path} phone: a home list button is {hm} px tall')
        ph.tap('#side [data-t="0"]'); lists = 1
        if ph.locator('#side .lvl [data-d]').count(): ph.tap('#side .lvl [data-d]'); lists = 2
        m = ph.evaluate("(() => { const s = document.querySelector('#sideBody'), bs = [...s.querySelectorAll('button')].map(n => n.getBoundingClientRect()); return [s.scrollWidth <= s.clientWidth, document.documentElement.scrollWidth <= innerWidth, Math.min(...bs.map(r => r.height)) >= 40, Math.min(...bs.map(r => r.width)) >= 24, s.querySelectorAll('.blds [data-b]').length > 0, s.getBoundingClientRect().bottom <= innerHeight, getComputedStyle(s).overflowY]; })()")
        if m != [True, True, True, True, True, True, 'auto']: errs.append(f'{path} phone: building list in the bottom sheet [no sideways scroll, page fits, 40 px tall, 24 px wide, listed, in view, scrolls]: {m}')
        ph.context.close()
    # a 1280x1024 window at 400% zoom is 320x256. Search, both city tabs, the menu button and the zoom control are in the
    # window, on top at their centres, and work by keyboard and pointer; the sheet starts closed, opens and closes, and never covers the search field.
    READY = "typeof M === 'object' && M && document.querySelector('#side [data-t]') && document.fonts.status === 'loaded'"
    SEEN = "qs => qs.filter(q => { const n = document.querySelector(q), r = n.getBoundingClientRect(), e = document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2); return !(r.width > 0 && r.left >= 0 && r.top >= 0 && r.right <= innerWidth && r.bottom <= innerHeight && e && n.contains(e)); })"
    # The search field: what is on top at nine points of it belongs to the search form.
    FIELD = "(() => { const r = document.querySelector('#q').getBoundingClientRect(), bad = new Set(); for (const fx of [.05, .5, .95]) for (const fy of [.1, .5, .9]) { const e = document.elementFromPoint(r.x + r.width * fx, r.y + r.height * fy); if (!e || !e.closest('#searchForm')) bad.add(e ? e.tagName + '#' + (e.closest('[id]') || {}).id : 'nothing'); } return [...bad]; })()"
    TOPBAR = ['#q', '#searchForm button', '[data-tab=windows]', '[data-tab=configmgr]', '#menuBtn', '#sideToggle']; ZOOM = ['#zIn', '#zOut', '#zFit']
    sm = br.new_context(viewport={'width': 320, 'height': 256}).new_page(); sm.on('pageerror', lambda e: errs.append('pageerror: ' + str(e)))
    sm.goto(base + '/learn/cim/'); sm.wait_for_function(READY)
    sm.wait_for_function(f"({SEEN})(['#zFit']).length === 0"); got = [sm.evaluate(SEEN, TOPBAR + ZOOM), sm.evaluate(FIELD), sm.evaluate("document.querySelector('#side').classList.contains('collapsed')"), sm.evaluate('[document.documentElement.scrollWidth, document.documentElement.scrollHeight]')]
    print('320x256 home [hidden or covered, over the search field, sheet closed, page size]:', got)
    if got != [[], [], True, [320, 256]]: errs.append(f'320x256: controls hidden or covered {got[0]}, over the search field {got[1]}, sheet closed {got[2]}, page {got[3]}')
    sm.focus('#sideToggle'); sm.keyboard.press('Enter'); sm.wait_for_function("document.querySelector('#sideBody').offsetHeight > 40")
    got = [sm.evaluate(SEEN, TOPBAR), sm.evaluate(FIELD), sm.evaluate("document.querySelector('#side').getBoundingClientRect().top >= document.querySelector('#top').getBoundingClientRect().bottom")]
    if got != [[], [], True]: errs.append(f'320x256, sheet open: controls hidden or covered {got[0]}, over the search field {got[1]}, sheet below the bar {got[2]}')
    sm.keyboard.press('Enter'); sm.wait_for_function(f"({SEEN})(['#zIn', '#zOut', '#zFit']).length === 0")   # closed again: the zoom control is back above it
    if sm.evaluate(SEEN, TOPBAR + ZOOM) or sm.evaluate(FIELD): errs.append('320x256: the sheet did not close again by keyboard')
    w0 = sm.evaluate('vb.w'); sm.focus('#zIn'); sm.keyboard.press('Enter'); sm.wait_for_function('w => vb.w < w', arg=w0)   # zoom by keyboard, then by pointer
    w1 = sm.evaluate('anim++, setVB(), vb.w'); sm.click('#zOut'); sm.wait_for_function('w => vb.w > w', arg=w1)
    sm.click('#menuBtn'); sm.focus('#tTheme')   # the menu is taller than the window: it scrolls, so its last entry is reachable
    if sm.evaluate(SEEN, ['#tTheme']): errs.append('320x256: the last menu entry cannot be reached')
    dark = sm.evaluate("document.body.classList.contains('dark')"); sm.keyboard.press('Enter')
    if sm.evaluate("document.body.classList.contains('dark')") == dark or sm.evaluate("document.querySelector('#toggles').classList.contains('open')"): errs.append('320x256: the menu did not work by keyboard')
    sm.click('#q'); sm.keyboard.type('Win32_Process'); sm.keyboard.press('Enter'); sm.wait_for_function("sel && sel.c.n === 'Win32_Process' && document.body.classList.contains('routing')")
    if sm.evaluate(SEEN, TOPBAR[:5]) or sm.evaluate(FIELD): errs.append(f'320x256: a route covers the bar: {sm.evaluate(SEEN, TOPBAR[:5])} {sm.evaluate(FIELD)}')
    sm.click('[data-tab=configmgr]'); sm.wait_for_function("tab === 'configmgr' && M && document.querySelector('#side [data-t]')")
    sm.click('[data-tab=windows]'); sm.wait_for_function("tab === 'windows' && M && document.querySelector('#side [data-t]')")
    # The interior there: its header scrolls away (or is at most a third of the window), and nothing scrolls sideways.
    INT = "(() => { const i = document.querySelector('#interior'), t = i.querySelector('.in-top'); return [getComputedStyle(t).position !== 'sticky' || t.offsetHeight <= innerHeight / 3, i.scrollWidth <= i.clientWidth, i.scrollHeight > i.clientHeight]; })()"
    sm.evaluate("openInterior(M.blds.find(b => b.c.n === 'Win32_Process'))"); got = sm.evaluate(INT)
    if got != [True, True, True]: errs.append(f'320x256 interior [header leaves room, no sideways scroll, scrolls down]: {got}')
    sm.context.close()
    # At 320 and 390 px wide no interior scrolls sideways: every building of both sample cities, lobby and first resident.
    WIDEST = "(() => { const i = document.querySelector('#interior'), out = []; for (const b of M.blds) for (const r of b.c.i.length ? [-1, 0] : [-1]) { openInterior(b, r); if (i.scrollWidth > i.clientWidth) out.push([b.c.n, r, i.scrollWidth]); } closeInterior(); return [M.blds.length, out.slice(0, 5)]; })()"
    for w, h in ((320, 568), (390, 844)):
        for path in ('/learn/cim/', '/learn/configmgr/'):
            ph = br.new_context(viewport={'width': w, 'height': h}).new_page(); ph.goto(base + path); ph.wait_for_function(READY); got = ph.evaluate(WIDEST)
            if not got[0] or got[1]: errs.append(f'{path} {w} px: interiors wider than the window [class, resident, scrollWidth]: {got[1]}')
            ph.context.close()
    print('interiors at 320 and 390 px: no sideways scroll')
    # A 120-character value with no break in it wraps inside its cell: no sideways scroll, and no property name is split over two lines.
    # Lines are counted, not text boxes: a glyph from a fallback font (the key mark) has a box of its own height on the same line,
    # so a new line is a box whose middle lies below everything before it.
    LONGV = "(() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'), i = document.querySelector('#interior'); b.c.i[0] = { ...b.c.i[0], ExecutablePath: 'C:' + 'x'.repeat(118), ParentProcessId: 4 }; openInterior(b, 0); const names = [...i.querySelectorAll('.dirtab tbody td:first-child')];\n      const lines = td => { const r = document.createRange(); r.selectNodeContents(td); let n = 0, low = -1e9; for (const x of [...r.getClientRects()].filter(x => x.width > 0).sort((a, b) => a.top - b.top)) { if (x.top + x.height / 2 > low) n++; low = Math.max(low, x.bottom); } return n; };\n      const split = names.filter(td => lines(td) !== 1).map(td => td.textContent); return [names.length > 3, i.scrollWidth <= i.clientWidth, split]; })()"
    for w in (320, 390, 1280):
        ph = br.new_context(viewport={'width': w, 'height': 800}).new_page(); ph.goto(base + '/learn/cim/'); ph.wait_for_function(READY); got = ph.evaluate(LONGV)
        if got != [True, True, []]: errs.append(f'{w} px: a long value [table shown, no sideways scroll, names split]: {got}')
        # and a long unbroken name in the lobby's Traffic report wraps in its cell
        got = ph.evaluate("(() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'), i = document.querySelector('#interior'); b.perf.top[0].name = 'y'.repeat(90) + '.exe'; openInterior(b); return [i.innerText.includes('y'.repeat(20)), i.scrollWidth <= i.clientWidth]; })()")
        if got != [True, True]: errs.append(f'{w} px: a long Traffic name [shown, no sideways scroll]: {got}')
        ph.context.close()
    # The sample banner covers no control of the top bar and none of the side panel, at any width (below 821 px it is hidden).
    BANNER = "(() => { const n = document.querySelector('#banner'), b = n.getBoundingClientRect(), on = !n.hidden && getComputedStyle(n).display !== 'none'; return [on, on ? [...document.querySelectorAll('#top button, #top input, #side button')].filter(c => { const r = c.getBoundingClientRect(); return r.width && b.left < r.right && r.left < b.right && b.top < r.bottom && r.top < b.bottom; }).map(c => c.id || c.textContent.trim().slice(0, 20)) : [], b.left >= 0 && b.right <= innerWidth]; })()"
    bn = br.new_context(viewport={'width': 1280, 'height': 800}).new_page(); bn.goto(base + '/learn/cim/'); bn.wait_for_function(READY); shown = []
    for w in (320, 390, 820, 821, 1024, 1180, 1280, 1300, 1366, 1440, 1920):
        bn.set_viewport_size({'width': w, 'height': 800}); bn.wait_for_function("getComputedStyle(document.documentElement).getPropertyValue('--top-h') === Math.ceil(document.querySelector('#top').getBoundingClientRect().bottom) + 'px'")
        got = bn.evaluate(BANNER); shown.append(got[0])
        if got[1] or (got[0] and not got[2]) or got[0] != (w > 820): errs.append(f'{w} px: the banner [shown, covers, in the window]: {got}')
    print('banner covers no control at 11 widths; shown at', sum(shown))
    bn.context.close()
    # keyboard and screen reader gaps that axe does not find.
    kb = br.new_context(viewport={'width': 1280, 'height': 800}).new_page(); kb.on('pageerror', lambda e: errs.append('pageerror: ' + str(e)))
    kb.goto(base + '/learn/cim/'); kb.wait_for_function(READY)
    # Headings: one h1 (the brand), then the panel's title as an h2 round its button, then the panel's h3s.
    got = kb.evaluate("[[...document.querySelectorAll('h1')].map(n => n.textContent), document.querySelector('#sideToggle').parentElement.tagName, [...document.querySelectorAll('h1, h2, h3')].filter(n => n.checkVisibility()).slice(0, 3).map(n => n.tagName).join(' ')]")
    if got != [['CimCity'], 'H2', 'H1 H2 H3']: errs.append(f'headings [h1s, the title button is in, first three]: {got}')
    # The city tabs are two links in a nav, the one showing marked aria-current; nothing claims the tab pattern.
    TABS = "[document.querySelectorAll('[role=tab], [role=tablist], [aria-selected]').length, [...document.querySelectorAll('nav[aria-label=Cities] a')].map(a => [a.getAttribute('href'), a.getAttribute('aria-current')]), location.pathname, window.__same, [...document.querySelectorAll('.tab')].map(a => [a.innerText, a.offsetHeight])]"
    kb.evaluate('window.__same = 1'); got = kb.evaluate(TABS)
    if got != [0, [['../cim/', 'page'], ['../configmgr/', None]], '/learn/cim/', 1, [['Windows CIM', 40], ['ConfigMgr', 40]]]: errs.append(f'tabs: {got}')
    kb.focus('[data-tab=configmgr]'); kb.keyboard.press('Enter'); kb.wait_for_function("tab === 'configmgr' && M && document.querySelector('#side [data-t]')"); got = kb.evaluate(TABS)   # swapped in place: same document
    if got[:4] != [0, [['../cim/', None], ['../configmgr/', 'page']], '/learn/configmgr/', 1] or kb.evaluate("document.activeElement.dataset.tab") != 'configmgr': errs.append(f'tabs after Enter on ConfigMgr: {got}')
    kb.click('[data-tab=windows]'); kb.wait_for_function("tab === 'windows' && M && document.querySelector('#side [data-t]')")
    if kb.evaluate(TABS)[2:4] != ['/learn/cim/', 1]: errs.append(f'tabs after a click on Windows CIM: {kb.evaluate(TABS)}')
    # Ctrl+click is the browser's (a new tab): the city here stays.
    kb.click('[data-tab=configmgr]', modifiers=['Control']); got = kb.evaluate("[tab, location.pathname, document.querySelector('.tab[aria-current]').dataset.tab]")
    if got != ['windows', '/learn/cim/', 'windows']: errs.append(f'Ctrl+click on a city link switched the city in place: {got}')
    # In the desktop app (WebView2, faked by window.chrome.webview) there is no new tab: Ctrl+click, Shift+click and a
    # middle click swap the city in place, in the same document. 50 rounds, there and back.
    app = br.new_context(viewport={'width': 1280, 'height': 800}); app.add_init_script('window.chrome = { webview: { addEventListener() {}, postMessage() {} } }')
    ap = app.new_page(); ap.on('pageerror', lambda e: errs.append('pageerror: ' + str(e))); ap.goto(base + '/learn/cim/'); ap.wait_for_function("typeof showTab === 'function'"); ap.evaluate('window.__same = 1')
    for i in range(50):
        for t, how in (('configmgr', {'modifiers': ['Control']}), ('windows', {'modifiers': ['Shift']}), ('configmgr', {'button': 'middle'}), ('windows', {'modifiers': ['Control']})):
            ap.click(f'[data-tab={t}]', **how); got = ap.evaluate("[tab, location.pathname, [...document.querySelectorAll('.tab[aria-current]')].map(a => a.dataset.tab), window.__same]")
            if got != [t, f"/learn/{'cim' if t == 'windows' else 'configmgr'}/", [t], 1] or len(app.pages) != 1: errs.append(f'desktop app, round {i}: {how} on the {t} link did not swap the city in place: {got}, pages {len(app.pages)}'); break
        else: continue
        break
    print('desktop app: Ctrl, Shift and middle click on a city link swap in place, 50 rounds')
    app.close()
    # Escape in the search field leaves the selected building alone; anywhere else it still clears it.
    kb.evaluate("selectBuilding(M.blds.find(b => b.c.n === 'Win32_Process'))"); kb.focus('#q'); kb.keyboard.type('Win'); kb.keyboard.press('Escape'); kb.keyboard.press('Escape')
    if kb.evaluate("sel ? sel.c.n : null") != 'Win32_Process': errs.append('Escape in the search field cleared the selection')
    kb.focus('#side [data-act=enter]'); kb.keyboard.press('Escape')
    if kb.evaluate('!!sel'): errs.append('Escape outside the search field no longer clears the selection')
    # A toast is also said (#liveSay), and #toast is no live region of its own, so it is not read twice.
    kb.fill('#q', 'No_Such_Class'); kb.keyboard.press('Enter'); got = kb.evaluate("[document.querySelector('#toast').textContent, document.querySelector('#liveSay').textContent.trim(), document.querySelector('#toast').hidden, document.querySelector('#toast').getAttribute('role'), document.querySelector('#toast').getAttribute('aria-live')]")
    if got != ['No building called "No_Such_Class" in this city.'] * 2 + [False, None, None]: errs.append(f'toast [shown, said, hidden, role, aria-live]: {got}')
    # + - 0 do nothing behind the Data dialog (WCAG 2.1.4), and work again when it is closed.
    kb.evaluate('document.activeElement.blur(); anim++; setVB()'); w0 = kb.evaluate('vb.w'); kb.click('#tData'); kb.wait_for_function("document.querySelector('#dataDlg').open")
    for k in ('-', '+', '0', '='): kb.keyboard.press(k)
    kb.wait_for_timeout(500)
    if kb.evaluate('vb.w') != w0: errs.append(f'a zoom key behind the Data dialog changed the view: {w0} to {kb.evaluate("vb.w")}')
    # The file chooser is inside its label, and with keyboard focus on it the label shows the focus ring.
    kb.focus('#closeDlg'); kb.keyboard.press('Shift+Tab'); kb.keyboard.press('Tab')   # keyboard focus, then to the chooser
    for _ in range(12):
        if kb.evaluate("document.activeElement.id") == 'file': break
        kb.keyboard.press('Tab')
    got = kb.evaluate("(() => { const d = document.querySelector('#drop'), c = getComputedStyle(d); return [document.activeElement.id, d.contains(document.activeElement), c.outlineStyle, parseFloat(c.outlineWidth) >= 2, c.boxShadow !== 'none']; })()")
    if got != ['file', True, 'solid', True, True]: errs.append(f'file chooser [focused, inside the label, outline, 2 px, inner ring]: {got}')
    kb.keyboard.press('Escape'); kb.wait_for_function("!document.querySelector('#dataDlg').open"); kb.evaluate('document.activeElement.blur()'); kb.keyboard.press('-'); kb.wait_for_function('w => vb.w > w', arg=w0)
    # The interior's title is a heading, and it names the dialog.
    kb.evaluate("openInterior(M.blds.find(b => b.c.n === 'Win32_Process'))"); got = kb.evaluate("[document.querySelector('#inTitle').tagName, document.querySelector('#inTitle').textContent, document.querySelector('#interior').getAttribute('aria-labelledby')]")
    if got != ['H2', 'Win32_Process', 'inTitle']: errs.append(f'interior title: {got}')
    print('headings, tabs as links, Escape in search, toast said, keys behind the dialog, file chooser focus: checked')
    kb.context.close()
    for case, got in (('injected script', csp_case(br, base, errs)), ('crafted imports', import_case(br, base)), ('toast in the dialog, Escape in the phone menu', toast_case(br, base))):
        print(case + ':', got or 'ok'); errs += got
    print('font files', sorted(set(fonts.values())))
    # 304: a later page revalidated a cached file (still served).
    if any(s not in (200, 304) for s in fonts.values()) or not fonts: errs.append(f'font files: {fonts}')
    bad = [u for u in reqs if 'fonts.googleapis.com' in u or 'fonts.gstatic.com' in u]
    if bad: errs.append(f'Google Fonts requests: {bad}')
    br.close()
srv.shutdown()
print('ERRORS:', errs or 'none')
sys.exit(1 if errs else 0)
