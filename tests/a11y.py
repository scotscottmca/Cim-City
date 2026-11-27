"""WCAG 2.2 AA audit of the built site with axe-core.

    npm install --prefix /tmp/axe axe-core@4
    python3 web/build.py && python3 tests/a11y.py [path/to/axe.min.js]

Serves web/dist on localhost, runs axe on the landing page and on the city in several states
(dark and light, desktop, phone and a 320x256 window, the side panel's lists, directions, interior, transit, data dialog) and in live mode with
/api/* stubbed as in tests/live.py (loading, loaded, interiors, banners), prints each
violation once with the states it appeared in, and exits 1 if there are any. Then it measures what axe does not
reach: the focus ring of each control, the borders of the search field, the source chip and the drop zone, and
the key mark, in both themes.
"""
import base64, functools, http.server, json, os, pathlib, sys, threading
from playwright.sync_api import sync_playwright
from live import Host, problem, ok, watch

AXE = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else '/tmp/axe/node_modules/axe-core/axe.min.js').read_text()
ROOT = pathlib.Path(__file__).parent.parent / 'web' / 'dist'
TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice']

class Quiet(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *a): pass
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 0), functools.partial(Quiet, directory=str(ROOT)))
threading.Thread(target=srv.serve_forever, daemon=True).start()
BASE = f'http://localhost:{srv.server_address[1]}'   # live mode only runs on localhost, like the host

BIG = "(() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'); b.c.i = Array.from({ length: 200 }, (_, k) => ({ Handle: String(k), Name: k %% 9 ? 'process' + k + '.exe' : 'a-very-long-process-name-' + k + '-with-a-long-tail.exe', ProcessId: k })); b.c.c = 5000; b.perf = { metric: 'CPU %%', load: 40, top: [{ name: 'x', pid: 3, value: 42.5 }, { name: 'y', pid: 4, value: 6 }] }; %s })()"
# City services with every list filled: 80 more buildings, all but the last read in error (one in 60 denied, the rest timed out: past LIST_PAGE with the fewer spare lots of block quarters), the last boarded up
SVC = "(() => { for (let k = 0; k < 80; k++) demo.create(D.namespaces[0].name, 'Win32_Fill' + k, 'Win32_Service'); M.blds.slice(0, -1).forEach((b, k) => { b.c.c = -1; b.c.err = { code: k %% 60 ? 'timeout' : 'denied', detail: '' }; }); M.blds.at(-1).boarded = 1; showServices(); %s })()"
GATE = ("document.querySelector('#tData').click(); document.querySelector('#gate').style.display = 'flex'; document.querySelector('#gateName').value = 'cm01.lab.local'; "
        "document.querySelector('#gateMsg').textContent = 'Neither WinRM nor DCOM answered on cm01.lab.local. On cm01.lab.local, turn on WinRM (winrm quickconfig, as administrator), or allow Windows Management Instrumentation (WMI-In) in its firewall.\\n\\n"
        "WinRM: WinRM cannot complete the operation. (0x80338126)\\nDCOM: The RPC server is unavailable. (0x800706BA)'")
STATES = [
    ('landing desktop', '/', 'desktop', None),
    ('landing phone', '/', 'phone', None),
    ('privacy', '/privacy/', 'desktop', None),
    ('privacy phone', '/privacy/', 'phone', None),
    ('terms', '/terms/', 'desktop', None),
    ('terms phone', '/terms/', 'phone', None),
    ('docs', '/docs/', 'desktop', None),
    ('docs phone', '/docs/', 'phone', None),
    ('live contract', '/docs/live-contract/', 'desktop', None),
    ('live contract phone', '/docs/live-contract/', 'phone', None),
    # the site menu with a group open, and on a phone with the whole menu open
    ('landing, menu group open', '/', 'desktop', "document.querySelector('.site-top details').open = true"),
    ('landing phone, menu open', '/', 'phone', "document.querySelector('.site-top .menu-btn').click(); document.querySelector('.site-top details').open = true"),
    ('docs, menu group open', '/docs/', 'desktop', "document.querySelector('.site-top details').open = true"),
    ('docs phone, menu open', '/docs/', 'phone', "document.querySelector('.site-top .menu-btn').click(); document.querySelector('.site-top details').open = true"),
    # the text pages above are two columns on desktop; on a phone the contents list opens from its button
    ('privacy phone, contents open', '/privacy/', 'phone', "document.querySelector('.toc button').click()"),
    ('live contract phone, contents open', '/docs/live-contract/', 'phone', "document.querySelector('.toc button').click()"),
    # the contact page, and after Copy address has put its confirmation in the live region
    ('contact', '/contact/', 'desktop', None),
    ('contact phone, address copied', '/contact/', 'phone', "document.querySelector('#copy').click()"),
    # the page GitHub Pages serves for a path that is not there
    ('not found', '/404.html', 'desktop', None),
    ('not found phone', '/404.html', 'phone', None),
    ('city dark', '/learn/', 'desktop', None),
    ('cim page', '/learn/cim/', 'desktop', None),
    ('configmgr page', '/learn/configmgr/', 'desktop', None),
    ('configmgr page phone', '/learn/configmgr/', 'phone', None),
    ('cim page phone', '/learn/cim/', 'phone', None),
    # the side panel's drill-down. A town of one neighborhood opens its buildings; Downtown (first in the list) has two
    # quarters, and the ConfigMgr site its feature areas, so those open their neighborhoods first.
    ('cim, building list', '/learn/cim/', 'desktop', "document.querySelector('#side [data-t]').click(); document.querySelector('#side .lvl [data-d]').click()"),
    ('cim, building list, light phone', '/learn/cim/', 'phone', "setTheme(false, false); document.querySelector('#side [data-t]').click(); document.querySelector('#side .lvl [data-d]').click()"),
    ('configmgr, neighborhood list', '/learn/configmgr/', 'desktop', "document.querySelector('#side [data-t]').click()"),
    ('configmgr, neighborhood list, phone', '/learn/configmgr/', 'phone', "document.querySelector('#side [data-t]').click()"),
    ('configmgr, building list', '/learn/configmgr/', 'desktop', "document.querySelector('#side [data-t]').click(); document.querySelector('#side .lvl [data-d]').click()"),
    ('configmgr, building list, light', '/learn/configmgr/', 'desktop', "setTheme(false, false); document.querySelector('#side [data-t]').click(); document.querySelector('#side .lvl [data-d]').click()"),
    ('configmgr, building list, phone', '/learn/configmgr/', 'phone', "document.querySelector('#side [data-t]').click(); document.querySelector('#side .lvl [data-d]').click()"),
    ('region of towns', '/learn/cim/', 'desktop', "anim++; vb.w = FAR_W * 2; vb.h = vb.w * innerHeight / innerWidth; setVB()"),
    ('region of towns phone', '/learn/configmgr/', 'phone', "anim++; vb.w = FAR_W * 2; vb.h = vb.w * innerHeight / innerWidth; setVB()"),
    ('cim intro light', '/learn/cim/', 'desktop', "setTheme(false, false)"),
    ('configmgr intro light phone', '/learn/configmgr/', 'phone', "setTheme(false, false)"),
    ('city light', '/learn/', 'desktop', "setTheme(false, false)"),
    ('city phone', '/learn/', 'phone', None),
    ('city phone menu', '/learn/', 'phone', "document.querySelector('#menuBtn').click()"),
    ('directions', '/learn/?route=Win32_Processor', 'desktop', None),
    ('directions light', '/learn/?route=Win32_Processor', 'desktop', "setTheme(false, false)"),
    ('building', '/learn/', 'desktop', "selectBuilding(M.blds.find(b => b.c.n === 'Win32_Process'))"),
    ('interior lobby', '/learn/', 'desktop', "openInterior(M.blds.find(b => b.c.n === 'Win32_Process'))"),
    ('interior resident', '/learn/', 'desktop', "openInterior(M.blds.find(b => b.c.n === 'Win32_Process'), 0)"),
    ('interior light', '/learn/', 'desktop', "setTheme(false, false); openInterior(M.blds.find(b => b.c.n === 'Win32_LogicalDisk'))"),
    # a tower of 200 residents is 20 floors of apartments; a load on some, one picked, long names, light and phone
    ('interior, big tower', '/learn/', 'desktop', BIG % "openInterior(b);"),
    ('interior, big tower, apartment picked', '/learn/', 'desktop', BIG % "openInterior(b, 3);"),
    ('interior, big tower, apartment picked, light', '/learn/', 'desktop', "setTheme(false, false); " + BIG % "openInterior(b, 3);"),
    ('interior, big tower, phone', '/learn/', 'phone', BIG % "openInterior(b, 3);"),
    ('interior, big tower, phone light', '/learn/', 'phone', "setTheme(false, false); " + BIG % "openInterior(b);"),
    ('traffic', '/learn/', 'desktop', "setToggle('traffic', true)"),
    ('zoning', '/learn/', 'desktop', "setToggle('zoning', true)"),
    ('transit configmgr', '/learn/#configmgr', 'desktop', "setToggle('under', true); showLine(M.lines.find(L => L.type === 'train'))"),
    ('data dialog', '/learn/', 'desktop', "document.querySelector('#tData').click()"),
    ('data dialog light', '/learn/', 'desktop', "setTheme(false, false); document.querySelector('#tData').click()"),
    # the City Gate shows only in the desktop app: shown here by hand, with an unreachable message of three lines
    ('data dialog, City Gate', '/learn/', 'desktop', GATE),
    ('data dialog, City Gate light phone', '/learn/', 'phone', "setTheme(false, false); " + GATE),
    ('settings dialog', '/learn/', 'desktop', "document.querySelector('#tSettings').click()"),
    ('settings dialog light', '/learn/', 'desktop', "setTheme(false, false); document.querySelector('#tSettings').click()"),
    # a 1280x1024 window at 400% zoom is 320x256: the home view (its sheet closed, then open, and a legend), and an interior
    ('home at 320x256', '/learn/cim/', 'short', None),
    ('home at 320x256, sheet open, light', '/learn/cim/', 'short', "setTheme(false, false); setSheet(true)"),
    ('home at 320x256, zoning legend', '/learn/cim/', 'short', "setToggle('zoning', true)"),
    ('interior at 320x256', '/learn/', 'short', "openInterior(M.blds.find(b => b.c.n === 'Win32_Process'))"),
    ('interior resident at 320x256, light', '/learn/', 'short', "setTheme(false, false); openInterior(M.blds.find(b => b.c.n === 'Win32_Process'), 0)"),
    # the directions and transit line panels start with a heading that takes focus
    ('directions, heading focused', '/learn/', 'desktop', "selectBuilding(M.blds.find(b => b.c.n === 'Win32_Process')); document.querySelector('#side [data-act=route]').click()"),
    # City services with entries in every list, and long enough lists for Show more (once pressed in the light one)
    ('city services', '/learn/', 'desktop', SVC % ''),
    ('city services, Show more, light', '/learn/', 'desktop', "setTheme(false, false); " + SVC % "document.querySelector('#side [data-act=more]').click()"),
    ('city services, phone', '/learn/', 'phone', SVC % ''),
]
# Live mode: (name, path, size, setup, Host kwargs). Setups may be async; axe runs after they settle.
LIVE = '/learn/#k=a11y'
# a live site whose host offers instance, paging and filter. The welcome sheet's Visit button opens SMS_Collection.
SITE = 'root\\SMS\\site_TST'
def site_class(n, *ps):
    return {'n': n, 's': '', 'a': False, 'as': False, 'm': [], 'c': -1, 'i': [], 'p': [{'n': x.rstrip('!'), 't': 'String', 'k': x.endswith('!')} for x in ps]}
members = ok({'c': 450, 'cx': False, 'i': [{'CollectionID': 'SMS00001', 'ResourceID': str(k), 'Name': f'PC{k:03}'} for k in range(200)]})
RIDES = {'overrides': {
    'namespaces': ok({'format': 'cimcity/1', 'contract': 1, 'capabilities': ['counts', 'instance', 'paging', 'filter'], 'machine': 'TESTPC', 'timeoutSec': 5, 'maxInstances': 200, 'namespaces': [{'name': SITE}]}),
    'classes:' + SITE: ok({'name': SITE, 'classes': [site_class('SMS_Collection', 'CollectionID!', 'Name', 'CollectionRules'), site_class('SMS_R_System', 'ResourceID!', 'Name'),
                                                     site_class('SMS_FullCollectionMembership', 'CollectionID!', 'ResourceID!', 'Name')]}),
    'SMS_Collection': ok({'c': 1, 'cx': False, 'i': [{'CollectionID': 'SMS00001', 'Name': 'All Systems'}]}),
    'instance:SMS_Collection': ok({'i': {'CollectionID': 'SMS00001', 'Name': 'All Systems', 'CollectionRules': 'SMS_CollectionRuleQuery{RuleName=All Systems; QueryExpression=select * from sms_r_system} ' * 12}}),
    'where:SMS_FullCollectionMembership:CollectionID=SMS00001': members}}
VISIT = "(async () => { document.querySelector('[data-act=visit]').click(); await new Promise(r => setTimeout(r, 400)); %s })()"
RIDE = VISIT % "openInterior(inB, 0); await new Promise(r => setTimeout(r, 300)); %s"
STATES += [
    ('live loading', LIVE, 'desktop', None, {'hold': {'classes:root\\cimv2'}}),
    ('live loading light', LIVE, 'desktop', "setTheme(false, false)", {'hold': {'classes:root\\cimv2'}}),
    ('live city', LIVE, 'desktop', None, {}),
    ('live city light', LIVE, 'desktop', "setTheme(false, false)", {}),
    ('live city phone', LIVE, 'phone', None, {}),
    ('live skipped list', LIVE, 'desktop', "document.querySelector('#liveNs').click()", {}),
    ('live interior loading', LIVE, 'desktop', "document.querySelector('[data-act=visit]').click()", {'hold': {'Win32_Process'}}),
    ('live resident', LIVE, 'desktop', VISIT % "openInterior(inB, 1);", {}),
    ('live command line shown', LIVE, 'desktop', VISIT % "openInterior(inB, 1); document.querySelector('#interior [data-cl]').click();", {}),
    ('live interior error', LIVE, 'desktop', "openInterior(M.blds.find(b => b.c.n === 'Win32_Failed'))", {}),
    ('live interior error light', LIVE, 'desktop', "setTheme(false, false); openInterior(M.blds.find(b => b.c.n === 'Win32_Slow'))", {}),
    ('live all failed', LIVE, 'desktop', None, {'overrides': {'classes:root\\cimv2': problem('failed', 502), 'classes:root\\StandardCimv2': problem('failed', 502)}}),
    ('live unreachable', LIVE, 'desktop', None, {'overrides': {'namespaces': 'abort'}}),
    ('live resident, every property and rides', LIVE, 'desktop', RIDE % '', RIDES),
    ('live resident, every property and rides light phone', LIVE, 'phone', "setTheme(false, false); " + RIDE % '', RIDES),
    ('live after a ride, with Show more', LIVE, 'desktop', RIDE % "document.querySelector('#interior [data-ride]').click(); await new Promise(r => setTimeout(r, 400));", RIDES),
    ('live after a ride, light', LIVE, 'desktop', "setTheme(false, false); " + RIDE % "document.querySelector('#interior [data-ride]').click(); await new Promise(r => setTimeout(r, 400));", RIDES),
    # the welcome sheet's role note card on a site whose account has no role
    ('live site, no role note', LIVE, 'desktop', None, {'overrides': dict(RIDES['overrides'], namespaces=ok({'format': 'cimcity/1', 'contract': 1, 'capabilities': ['counts'], 'machine': 'TESTPC', 'timeoutSec': 5, 'maxInstances': 200, 'siteRole': False, 'namespaces': [{'name': SITE}]}))}),
    ('live site, no role note light', LIVE, 'desktop', "setTheme(false, false)", {'overrides': dict(RIDES['overrides'], namespaces=ok({'format': 'cimcity/1', 'contract': 1, 'capabilities': ['counts'], 'machine': 'TESTPC', 'timeoutSec': 5, 'maxInstances': 200, 'siteRole': False, 'namespaces': [{'name': SITE}]}))}),
    # a live tower with a full page of residents (a ride's 200), one apartment picked
    ('live big tower, apartment picked', LIVE, 'desktop', RIDE % "document.querySelector('#interior [data-ride]').click(); await new Promise(r => setTimeout(r, 400)); openInterior(inB, 5); await new Promise(r => setTimeout(r, 200));", RIDES),
    ('live big tower, apartment picked, light phone', LIVE, 'phone', "setTheme(false, false); " + RIDE % "document.querySelector('#interior [data-ride]').click(); await new Promise(r => setTimeout(r, 400)); openInterior(inB, 5); await new Promise(r => setTimeout(r, 200));", RIDES),
    ('live data dialog', LIVE, 'desktop', "document.querySelector('#tData').click()", {}),
    ('live building list', LIVE, 'desktop', "document.querySelector('#side [data-t]').click()", {}),
]

# the states whose controls are checked for a focus ring, each in both themes (setup runs after the theme is set).
FOCUS = [
    ('home', '/learn/cim/', 'desktop', None),
    ('building list', '/learn/configmgr/', 'desktop', "document.querySelector('#side [data-t]').click(); document.querySelector('#side .lvl [data-d]').click()"),
    ('building', '/learn/', 'desktop', "selectBuilding(M.blds.find(b => b.c.n === 'Win32_Process'))"),
    ('directions', '/learn/?route=Win32_Processor', 'desktop', None),
    ('transit line', '/learn/#configmgr', 'desktop', "setToggle('under', true); showLine(M.lines.find(L => L.type === 'train'))"),
    ('interior lobby', '/learn/', 'desktop', "openInterior(M.blds.find(b => b.c.n === 'Win32_Process'))"),
    ('interior resident', '/learn/', 'desktop', "openInterior(M.blds.find(b => b.c.n === 'Win32_Process'), 0)"),
    ('interior, big tower', '/learn/', 'desktop', BIG % "openInterior(b, 3);"),
    ('data dialog, script shown', '/learn/', 'desktop', "document.querySelector('#tData').click(); document.querySelector('#showPs').click()"),
    ('phone menu', '/learn/', 'phone', "document.querySelector('#menuBtn').click()"),
    ('phone building', '/learn/', 'phone', "selectBuilding(M.blds.find(b => b.c.n === 'Win32_Process'))"),
    ('phone interior resident', '/learn/', 'phone', "openInterior(M.blds.find(b => b.c.n === 'Win32_Process'), 0)"),
    ('home at 320x256, sheet open', '/learn/cim/', 'short', "setSheet(true)"),
    ('home at 320x256, zoning legend', '/learn/cim/', 'short', "setToggle('zoning', true)"),
    ('live resident and rides', '/learn/#k=a11y', 'desktop', "(async () => { document.querySelector('[data-act=visit]').click(); await new Promise(r => setTimeout(r, 400)); openInterior(inB, 0); await new Promise(r => setTimeout(r, 300)); })()", 'RIDES'),
]
# The controls that take focus now, each marked data-fr: of each kind (tag, classes, the nearest parent with an id) the first and the last.
CONTROLS = """(() => { const kinds = new Map(), dlg = document.querySelector('dialog[open]');
  for (const n of document.querySelectorAll('a[href], button, input, [tabindex]')) {
    if (!n.checkVisibility({ visibilityProperty: true }) || n.closest('[inert]') || n.disabled || (dlg && !dlg.contains(n))) continue;
    const k = n.id ? '#' + n.id : `${n.parentElement.closest('[id]').id} ${n.tagName.toLowerCase()}.${n.className}`; kinds.set(k, [...(kinds.get(k) || []).slice(0, 1), n]); }
  let i = 0; return [...kinds].flatMap(([k, ns]) => ns.map((n, j) => { n.dataset.fr = i; return [i++, k + (j ? ' (last)' : '')]; })); })()"""
# Takes focus away, scrolls the control into view and says whether all of it is on top (the middle of each side of its box).
SHOWN = """i => { document.activeElement.blur(); const n = document.querySelector(`[data-fr="${i}"]`); n.scrollIntoView({ block: 'center', inline: 'center' });
  const t = n.closest('label.drop') || n, r = t.getBoundingClientRect(), on = (x, y) => t.contains(document.elementFromPoint(x, y));
  return on(r.x + r.width / 2, r.y + 1) && on(r.x + r.width / 2, r.bottom - 1) && on(r.x + 1, r.y + r.height / 2) && on(r.right - 1, r.y + r.height / 2); }"""
DECODE = "const im = async s => { const i = await createImageBitmap(await (await fetch('data:image/png;base64,' + s)).blob()), x = new OffscreenCanvas(i.width, i.height).getContext('2d'); x.drawImage(i, 0, 0); return x.getImageData(0, 0, i.width, i.height); };"
PIXELS = "async ([a, pts]) => { %s const A = await im(a); return pts.map(([x, y]) => [...A.data.slice((Math.round(y) * A.width + Math.round(x)) * 4).slice(0, 3)]); }" % DECODE
RING = """async ([a, b, r]) => { %s const A = await im(a), B = await im(b), W = A.width, H = A.height;
  const lum = (d, k) => [.2126, .7152, .0722].reduce((s, w, c) => { const v = d[k + c] / 255; return s + w * (v <= .03928 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4); }, 0);
  const on = (x, y) => { if (x < 0 || y < 0 || x >= W || y >= H) return false; const k = (y * W + x) * 4, p = lum(A.data, k), q = lum(B.data, k); return (Math.max(p, q) + .05) / (Math.min(p, q) + .05) >= 3; };
  const near = (x, y, dx, dy) => { for (let k = -6; k <= 6; k++) if (on(x + k * dx, y + k * dy)) return true; return false; };
  const side = (from, to, at, across) => { const c = Math.max(0, Math.min(12, (to - from) / 2 - 1)); let n = 0, hit = 0; for (let v = Math.ceil(from + c); v <= to - c - 1; v++) { n++; if (across ? near(v, at, 0, 1) : near(at, v, 1, 0)) hit++; } return n ? hit / n : 1; };
  return [side(r.x, r.x + r.w, Math.round(r.y), true), side(r.x, r.x + r.w, Math.round(r.y + r.h), true), side(r.y, r.y + r.h, Math.round(r.x), false), side(r.y, r.y + r.h, Math.round(r.x + r.w), false)]; }""" % DECODE

found = {}
def fail(rule, target, text, state, html=''):
    found.setdefault((rule, target), {'impact': 'serious', 'help': text, 'html': html, 'why': [], 'states': []})['states'].append(state)
with sync_playwright() as p:
    b = p.chromium.launch(args=os.environ.get('SMOKE_ARGS', '').split())   # as in smoke.py: --font-render-hinting=full draws text as the CI runner does
    blocked = []; watch(b, blocked)   # no state breaks the Content-Security-Policy
    for name, path, size, setup, *stub in STATES:
        ctx = b.new_context(**({'viewport': {'width': 390, 'height': 844}, 'is_mobile': True, 'has_touch': True} if size == 'phone' else {'viewport': {'width': 320, 'height': 256}} if size == 'short' else {'viewport': {'width': 1440, 'height': 900}}))
        pg = ctx.new_page()
        host = Host(pg, **stub[0]) if stub else None
        pg.goto(BASE + path); pg.wait_for_timeout(900)
        if setup: pg.evaluate(setup); pg.wait_for_timeout(500)
        # WCAG 2.5.8: a map caption that takes pointer or keyboard input must be at least 24x24 CSS px on screen.
        for t in pg.evaluate("""[...document.querySelectorAll('#signs > g, #pins > g, .lbl')].filter(n => getComputedStyle(n).pointerEvents !== 'none' || n.tabIndex >= 0)
            .map(n => { const r = n.getBoundingClientRect(); return [n.outerHTML.slice(0, 80), Math.round(r.width), Math.round(r.height)]; }).filter(([, w, h]) => w < 24 || h < 24)"""):
            found.setdefault(('target-size-map', t[0]), {'impact': 'serious', 'help': f'Map sign target {t[1]}x{t[2]} px is under 24x24', 'html': t[0], 'why': [], 'states': []})['states'].append(name)
        if 'menu' in name and '/learn/' not in path and not pg.evaluate("document.querySelectorAll('.site-top details[open] a').length && [...document.querySelectorAll('.site-top a')].filter(a => a.checkVisibility()).length") == 6:
            found.setdefault(('state', name), {'impact': 'serious', 'help': 'The site menu state did not open the menu', 'html': '', 'why': [], 'states': []})['states'].append(name)
        if 'contents open' in name and not pg.evaluate("[...document.querySelectorAll('.toc a')].filter(a => a.checkVisibility()).length >= 6"):
            found.setdefault(('state', name), {'impact': 'serious', 'help': 'The contents state did not open the list', 'html': '', 'why': [], 'states': []})['states'].append(name)
        if 'copied' in name and not pg.evaluate("document.querySelector('#copied').textContent.length > 0"):
            found.setdefault(('state', name), {'impact': 'serious', 'help': 'The copy state shows no message', 'html': '', 'why': [], 'states': []})['states'].append(name)
        if ('building list' in name or 'neighborhood list' in name) and not pg.evaluate("n => document.querySelectorAll(n ? '#side .lvl [data-d]' : '#side .lvl .blds [data-b]').length > 3 && !document.querySelector('#side').classList.contains('collapsed')", 'neighborhood' in name):
            found.setdefault(('state', name), {'impact': 'serious', 'help': 'The list state did not open its list', 'html': '', 'why': [], 'states': []})['states'].append(name)
        if '320x256' in name and not pg.evaluate("n => innerWidth === 320 && innerHeight === 256 && (n.includes('interior') ? !document.querySelector('#interior').hidden : n.includes('legend') ? document.querySelector('#legend').offsetHeight > 0 : document.querySelector('#side').classList.contains('collapsed') !== n.includes('sheet open'))", name):
            found.setdefault(('state', name), {'impact': 'serious', 'help': 'The 320x256 state is not what it is named for', 'html': '', 'why': [], 'states': []})['states'].append(name)
        if 'heading focused' in name and not pg.evaluate("document.activeElement.matches('#side h3.bh')"):
            found.setdefault(('state', name), {'impact': 'serious', 'help': 'The directions heading is not focused', 'html': '', 'why': [], 'states': []})['states'].append(name)
        if 'city services' in name and not pg.evaluate("(!!document.querySelector('#side .lvl [data-act=more]') || [...document.querySelectorAll('#side .lvl ul')].some(u => u.children.length > LIST_PAGE)) && !!document.querySelector('#side .lvl [data-l]')"):
            found.setdefault(('state', name), {'impact': 'serious', 'help': 'The City services state did not list its lines and a list past LIST_PAGE', 'html': '', 'why': [], 'states': []})['states'].append(name)
        if 'big tower' in name and not pg.evaluate("document.querySelectorAll('#interior .floor.stack .apt').length >= 100"):   # the state must show what it is named for
            found.setdefault(('state', name), {'impact': 'serious', 'help': 'The big tower state did not render its apartments', 'html': '', 'why': [], 'states': []})['states'].append(name)
        pg.evaluate(AXE + ';0')   # not a script tag: the page's Content-Security-Policy would block it
        res = pg.evaluate("tags => axe.run(document, { runOnly: { type: 'tag', values: tags }, rules: { 'target-size': { enabled: true } }, resultTypes: ['violations'] })", TAGS)
        for v in res['violations']:
            for n in v['nodes']:
                key = (v['id'], n['target'][0] if len(n['target']) == 1 else json.dumps(n['target']))
                e = found.setdefault(key, {'impact': v['impact'], 'help': v['help'], 'html': n['html'][:140], 'why': (n.get('failureSummary') or '').split('\n')[1:3], 'states': []})
                e['states'].append(name)
        for k in list(host.hold if host else ()): host.release(k)
        ctx.close()
    # what axe does not reach, measured on the pixels. Each control is drawn without focus and with keyboard
    # focus. The ring passes when, on each of the control's four sides, 90% of the side has a pixel within 6 px of the edge
    # that changed by 3:1 or more (WCAG 1.4.11, 2.4.7): a ring that a parent clips, or that is lost on its ground, fails.
    # Of many controls of one kind (a list's buttons) the first and the last are measured.
    cmp = b.new_page()
    def ratio(p, q):
        lum = lambda c: sum(k * (v / 3294.6 if v <= 10 else ((v / 255 + .055) / 1.055) ** 2.4) for k, v in zip((.2126, .7152, .0722), c))
        hi, lo = sorted((lum(p), lum(q)), reverse=True); return (hi + .05) / (lo + .05)
    def box(pg, sel, pad=8):   # (clip around the element, its rect inside the clip), whole pixels, inside the window
        r, v = pg.evaluate("s => { const r = (typeof s === 'number' ? (n => n.closest('label.drop') || n)(document.querySelector(`[data-fr=\"${s}\"]`)) : document.querySelector(s)).getBoundingClientRect(); return { x: r.x, y: r.y, w: r.width, h: r.height }; }", sel), pg.viewport_size
        x0, y0 = max(0, int(r['x']) - pad), max(0, int(r['y']) - pad); x1, y1 = min(v['width'], int(r['x'] + r['w']) + pad + 1), min(v['height'], int(r['y'] + r['h']) + pad + 1)
        return {'x': x0, 'y': y0, 'width': max(1, x1 - x0), 'height': max(1, y1 - y0)}, {'x': r['x'] - x0, 'y': r['y'] - y0, 'w': r['w'], 'h': r['h']}
    def pixels(pg, clip, pts):   # the colours drawn at points of a clip
        return cmp.evaluate(PIXELS, [base64.b64encode(pg.screenshot(clip=clip)).decode(), pts])
    rings = [0, 0, 0]; borders = 0
    for name, path, size, setup, *stub in FOCUS:
        for light in (False, True):
            tag = f"{name}, {'light' if light else 'dark'}"
            ctx = b.new_context(**({'viewport': {'width': 390, 'height': 844}, 'is_mobile': True, 'has_touch': True} if size == 'phone' else {'viewport': {'width': 320, 'height': 256}} if size == 'short' else {'viewport': {'width': 1440, 'height': 900}}))
            pg = ctx.new_page(); host = Host(pg, **RIDES) if stub else None
            pg.goto(BASE + path); pg.wait_for_function("typeof M === 'object' && M && document.querySelector('#side [data-t], #side .bh') && document.fonts.status === 'loaded'")
            if light: pg.evaluate('setTheme(false, false)')
            if setup: pg.evaluate(setup)
            pg.evaluate('anim++'); pg.wait_for_timeout(500); pg.keyboard.press('Tab')   # the map stands still; focus is keyboard focus from here on
            ids = pg.evaluate(CONTROLS); rings[0] += 1
            if len(ids) < 4: fail('state', tag, 'The focus state lists fewer than 4 controls', tag)
            for i, what in ids:
                if not pg.evaluate(SHOWN, i): rings[2] += 1; continue   # under an open menu or a sticky bar, or a link over two lines: not this check
                clip, r = box(pg, i); off = base64.b64encode(pg.screenshot(clip=clip)).decode()
                seen = pg.evaluate("i => { const n = document.querySelector(`[data-fr=\"${i}\"]`); n.focus({ preventScroll: true }); return n.matches(':focus-visible'); }", i)
                sides = cmp.evaluate(RING, [off, base64.b64encode(pg.screenshot(clip=clip)).decode(), r]); rings[1] += 1
                if not seen or min(sides) < .9: fail('focus-ring', what, 'A control with keyboard focus shows no ring at 3:1 on each side [top, bottom, left, right]: ' + ('not :focus-visible' if not seen else str([round(v, 2) for v in sides])), tag, what)
            pg.evaluate('document.activeElement.blur()')
            # Borders of the search field, the source chip and the drop zone: 3:1 against the fill inside and the ground outside.
            for sel in ('#q', '#source', '#drop'):
                if not pg.evaluate("s => { const n = document.querySelector(s), r = n.getBoundingClientRect(); return n.contains(document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2)); }", sel): continue   # hidden, or under the interior or the dialog
                borders += 1
                clip, r = box(pg, sel); mid = r['y'] + r['h'] / 2
                edge = pg.evaluate("s => getComputedStyle(document.querySelector(s)).borderLeftColor.match(/[\\d.]+/g).map(Number)", sel)
                inside, outside = pixels(pg, clip, [[r['x'] + 5, mid], [r['x'] - 4, mid]]); got = [round(ratio(edge, inside), 2), round(ratio(edge, outside), 2)]
                if len(edge) != 3 or min(got) < 3: fail('border-contrast', sel, f'A control border is under 3:1 [against its fill, against the ground outside]: {got}', tag, sel)
            # The key mark in the interior's tables: 4.5:1 on its cell (axe skips a symbol).
            if pg.evaluate("!!document.querySelector('#interior .key')"):
                clip, r = box(pg, '#interior .key'); ink = pg.evaluate("getComputedStyle(document.querySelector('#interior .key')).color.match(/[\\d.]+/g).map(Number)")
                got = round(ratio(ink, pixels(pg, clip, [[r['x'] - 3, r['y'] + r['h'] / 2]])[0]), 2); rings.append(got)
                if len(ink) != 3 or got < 4.5: fail('key-contrast', '.key', f'The key mark is {got}:1 on its cell, under 4.5:1', tag, '.key')
            ctx.close()
    if borders < 20: fail('state', 'borders', f'Only {borders} borders were measured', 'focus states')
    print(f'focus rings: {rings[1]} controls in {rings[0]} states ({rings[2]} more lay under a menu or a bar, or wrap); {borders} borders at 3:1 or more; key mark {min(rings[3:])}:1 at the least')
    for text in blocked: fail('content-security-policy', text[:160], 'The page broke its Content-Security-Policy', 'some state')
    b.close()
srv.shutdown()

order = {'critical': 0, 'serious': 1, 'moderate': 2, 'minor': 3}
for (rule, target), e in sorted(found.items(), key=lambda kv: (order.get(kv[1]['impact'], 9), kv[0])):
    print(f"[{e['impact']}] {rule}: {e['help']}\n   {target}\n   {e['html']}\n   {' '.join(x.strip() for x in e['why'])[:220]}\n   in: {', '.join(e['states'])}\n")
print(f'{len(found)} distinct violations across {len(STATES)} states')
sys.exit(1 if found else 0)
