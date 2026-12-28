"""Live mode page tests: web/dist served over HTTP, /api/* stubbed with page.route (never file://).

    python3 web/build.py && python3 tests/live.py

Covers the page side of the live contract (docs/live-contract.md):
token capture, loading checklist, failure banners, first frame, interiors, every error code, races,
hidden command lines and escaping, the live ConfigMgr city, and one resident's full properties, paging and rides. Exits 1 on any failed check, page error or console error.
"""
import functools, http.server, json, pathlib, re, sys, threading
from urllib.parse import urlparse, parse_qs

TOKEN = 'T0K3N-test'
XSS = '<img src=x onerror="window.__xss=1">'
GONE = 'Couldn\u2019t reach CimCity. Restart the desktop app.'
LOST = 'Lost connection to CimCity. Restart the desktop app.'


def problem(code, status, detail=''):
    return (status, 'application/problem+json', {'type': 'https://cimcity.app/docs/live-contract/#' + code, 'title': code,
            'status': status, 'detail': detail, 'code': code, 'requestId': 'req-1'})


def ok(body):
    return (200, 'application/json; charset=utf-8', body)


def cls(n, s='', a=False, c=-1, p=None):
    return {'n': n, 's': s, 'a': a, 'as': False, 'p': p or [{'n': 'Name', 't': 'String', 'k': True}], 'm': [], 'c': c, 'i': []}


ERR_CLASSES = ['Win32_Denied', 'Win32_Slow', 'Win32_Skip', 'Win32_Missing', 'Win32_Failed', 'Win32_Internal', 'Win32_Http',
               'Win32_NoCode', 'Win32_Xss', 'Win32_Lost', 'Win32_Expired', 'Win32_Empty']
CIMV2 = {'name': 'root\\cimv2', 'classes': [
    cls('CIM_ManagedSystemElement', a=True), cls('CIM_LogicalElement', 'CIM_ManagedSystemElement', a=True),
    cls('CIM_Process', 'CIM_LogicalElement', a=True),
    cls('Win32_Process', 'CIM_Process', c=150, p=[{'n': 'Handle', 't': 'String', 'k': True}, {'n': 'Name', 't': 'String', 'k': False},
                                                  {'n': 'CommandLine', 't': 'String', 'k': False}]),
    cls('CIM_DataFile', 'CIM_LogicalElement'),        # concrete core class, not counted
    cls('Dell_Thing', 'CIM_LogicalElement'),          # vendor class in a city district
    cls('Win32_LogicalDisk', 'CIM_LogicalElement', c=3),
    cls('Win32_Service', 'CIM_LogicalElement'), cls('Win32_OperatingSystem', 'CIM_LogicalElement'),
] + [cls(n, 'CIM_LogicalElement') for n in ERR_CLASSES]}
STD = {'name': 'root\\StandardCimv2', 'classes': [cls('MSFT_NetAdapter')]}
NAMESPACES = {'format': 'cimcity/1', 'contract': 1, 'capabilities': ['counts'], 'hostVersion': '1.0', 'psVersion': '5.1',
              'machine': 'TESTPC', 'timeoutSec': 7, 'maxInstances': 200,
              'namespaces': [{'name': 'root\\wmi'}, {'name': 'root\\cimv2'}, {'name': 'root\\StandardCimv2'}]}
DEFAULT = {
    'namespaces': ok(NAMESPACES),
    'classes:root\\wmi': problem('denied', 403, 'Access denied'),
    'classes:root\\cimv2': ok(CIMV2),
    'classes:root\\StandardCimv2': ok(STD),
    'Win32_Process': ok({'c': 5000, 'cx': True, 'i': [
        {'Handle': '4', 'Name': XSS, 'CommandLine': 'C:\\x.exe ' + XSS},
        {'Handle': '1234', 'Name': 'notepad.exe', 'CommandLine': 'notepad.exe secret.txt'}]}),
    'Win32_Service': ok({'c': 2, 'cx': False, 'i': [{'Name': 'Spooler'}, {'Name': 'WinRM'}]}),
    'Win32_OperatingSystem': ok({'c': 1, 'cx': False, 'i': [{'Name': 'Windows 11'}]}),
    'Win32_Empty': ok({'c': 0, 'cx': False, 'i': []}),
    'Win32_Denied': problem('denied', 403, 'Access denied'),
    'Win32_Slow': problem('timeout', 504, 'Timed out'),
    'Win32_Skip': problem('skipped', 422, 'On the skip list'),
    'Win32_Missing': problem('notfound', 404, 'Invalid class'),
    'Win32_Failed': problem('failed', 502, 'Provider load failure'),
    'Win32_Internal': problem('internal', 500, 'NullReferenceException'),
    'Win32_Http': (503, 'text/plain', 'busy'),
    'Win32_NoCode': (500, 'application/problem+json', {'title': 'oops', 'status': 500}),
    'Win32_Xss': problem('failed', 502, XSS),
    'Win32_Lost': 'abort',
    'Win32_Expired': problem('bad_token', 401, 'Missing or wrong X-CimCity-Key'),
}


class Host:
    """Stub of the host's /api/*. Keys: 'namespaces', 'classes:<ns>', 'count:<class>', or the class name;
    'instance:<class>' (one resident by key), '<class>+<skip>' (a later page), 'where:<class>:<prop>=<value>' (a filter).
    A key in `hold` waits until release(key), so tests can check loading states and reply order."""
    def __init__(self, page, overrides=None, hold=()):
        self.r = dict(DEFAULT, **(overrides or {}))
        self.hold, self.held, self.reqs = set(hold), [], []
        page.route('**/api/**', self.handle)

    def handle(self, route):
        u = urlparse(route.request.url); q = parse_qs(u.query)
        ns, cl = q.get('ns', [''])[0], q.get('class', [''])[0]
        k = (cl if u.path.endswith('/instances') else 'classes:' + ns if u.path.endswith('/classes') else 'instance:' + cl if u.path.endswith('/instance')
             else 'count:' + cl if u.path.endswith('/count') else u.path.rsplit('/', 1)[-1])
        if 'prop' in q: k = f"where:{cl}:{q['prop'][0]}={q.get('value', [''])[0]}"
        if 'skip' in q: k += '+' + q['skip'][0]
        one = k + ':' + next((v[0] for a, v in q.items() if a.startswith('key.')), '')
        if one in self.r: k = one   # 'instance:<class>:<first key value>' when a test stubs one resident
        self.reqs.append({'k': k, 'key': route.request.headers.get('x-cimcity-key'), 'since': q.get('since', [None])[0], 'q': {a: b[0] for a, b in q.items()}, 'method': route.request.method})
        if k in self.hold: self.held.append((k, route))
        else: self.reply(k, route)

    def reply(self, k, route):
        r = self.r.get(k, problem('notfound', 404, 'no stub for ' + k))
        if callable(r): r = r()   # a reply that differs on every request
        if r == 'abort': return route.abort()
        status, ctype, body = r
        route.fulfill(status=status, content_type=ctype, body=body if isinstance(body, str) else json.dumps(body))

    def release(self, k):
        self.hold.discard(k)
        for item in [x for x in self.held if x[0] == k]:
            self.held.remove(item); self.reply(*item)

    def count(self, k):
        return sum(1 for r in self.reqs if r['k'] == k)


# a town's building list is open and focus is on a building button when background counts land and a
# Traffic reading is applied. The list is not rendered again: the same nodes, the same focus, the same scroll, only
# that building's words change, and nothing is announced. `counted` are the two stubs held until the list is open.
def list_case(pg, h, check, until, counted=('count:Win32_Service', 'count:Win32_Denied')):
    for _ in range(60):
        pg.keyboard.press('Tab')
        if pg.evaluate("document.activeElement.dataset.t === '0' && !document.activeElement.dataset.from"): break
    pg.keyboard.press('Enter')
    check('list: a live town lists its buildings, focus on the heading', pg.evaluate("document.activeElement.tagName === 'H3' && document.querySelectorAll('#side .blds [data-b]').length === M.blds.filter(b => b.d === M.towns[0].estates[0]).length"))
    for _ in range(60):
        pg.keyboard.press('Tab')
        if pg.evaluate("document.activeElement.textContent.startsWith('Win32_Service')"): break
    name = "document.activeElement.textContent"
    check('list: an uncounted building says so in its name', pg.evaluate(name) == 'Win32_Service Not visited yet: enter to count residents')
    pg.evaluate("(() => { const s = document.querySelector('#sideBody'); s.style.maxHeight = '200px'; document.activeElement.scrollIntoView({ block: 'center' }); window.__at = [document.activeElement, document.querySelector('#side .blds'), document.querySelector('#side .blds').lastElementChild, s.scrollTop, document.querySelector('#liveSay').textContent]; })()")
    # Rows get shorter as counts replace the hint, so "scroll kept" means the focused button is still in view in the scrolled list.
    same = "(() => { const [a, ul, last, top, said] = __at, s = document.querySelector('#sideBody'), inView = () => { const r = a.getBoundingClientRect(), o = s.getBoundingClientRect(); return s.scrollTop > 0 && r.top >= o.top && r.bottom <= o.bottom; }; return a === document.activeElement && a.isConnected && ul === document.querySelector('#side .blds') && last === ul.lastElementChild && top > 0 && inView() && said === document.querySelector('#liveSay').textContent; })()"
    for k in counted: h.release(k)   # one lane counts in the model's order, so both go at once
    until(pg, name + " === 'Win32_Service 40 residents'", 'list: a count that lands changes the building\u2019s words in place')
    until(pg, "[...document.querySelectorAll('#side .blds [data-b]')].some(n => n.textContent === 'Win32_Denied access denied')", 'list: a denied count says so in the list')
    check('list: focus, list and scroll kept when counts land', pg.evaluate(same))
    pg.evaluate("applyTraffic({ perf: { Win32_Process: { metric: 'CPU %', load: 90, top: [] } } })")
    check('list: focus, list and scroll kept when a Traffic reading is applied', pg.evaluate(same) and pg.evaluate("M.blds.find(b => b.c.n === 'Win32_Process').heat") == 90)
    pg.keyboard.press('Enter')
    check('list: Enter opens that building, focus in the panel', pg.evaluate("sel && sel.c.n === 'Win32_Service' && document.querySelector('#side').contains(document.activeElement) && document.querySelector('#side [data-res]').textContent === '40 residents'"))


# the count of the building whose panel is open is announced once when it lands ("Win32_Service: 40 residents."),
# with focus left on the panel's heading; a later update of the same count says nothing.
def count_case(pg, h, check, until, counted='count:Win32_Service'):
    for want in ("document.activeElement.dataset.t === '0'", "document.activeElement.textContent.startsWith('Win32_Service')"):
        for _ in range(60):
            pg.keyboard.press('Tab')
            if pg.evaluate(want): break
        pg.keyboard.press('Enter')
    said = "document.querySelector('#liveSay').textContent.trim()"
    check('count: the open building is announced as not visited, focus on its heading',
          pg.evaluate(said) == 'Win32_Service: Not visited yet: enter to count residents.' and pg.evaluate("document.activeElement.classList.contains('bh')"))
    h.release(counted)
    until(pg, said + " === 'Win32_Service: 40 residents.'", 'count: the open building’s count is announced when it lands')
    check('count: chip updated, focus still on the heading', pg.evaluate("document.querySelector('#side [data-res]').textContent === '40 residents' && document.activeElement.classList.contains('bh')"))
    pg.evaluate("window.__said = document.querySelector('#liveSay').textContent; mergeResidents(liveKey(sel), sel.c, { c: 41, cx: false, i: [] })")
    check('count: a later change of the count is shown and not announced', pg.evaluate("__said === document.querySelector('#liveSay').textContent && document.querySelector('#side [data-res]').textContent === '41 residents'"))


# a building opened while its residents are on their way (an interior cross-link does openInterior, then selectBuilding)
# is announced as loading, never as "unknown residents"; the first answer is announced once, a refusal too.
WATCH = "(() => { window.__says = 0; window.__obs?.disconnect(); (window.__obs = new MutationObserver(() => __says++)).observe(document.querySelector('#liveSay'), { childList: true, characterData: true, subtree: true }); })()"
def busy_case(pg, h, check, until):
    said = "document.querySelector('#liveSay').textContent.trim()"
    go = "n => { const b = M.blds.find(b => b.c.n === n); openInterior(b); selectBuilding(b); closeInterior(); return document.querySelector('#side [data-res]').textContent; }"
    chip = pg.evaluate(go, 'Win32_Service')
    check('busy: a building opened while loading says so, not "unknown"', pg.evaluate(said) == 'Win32_Service: Loading residents.' and chip == 'Loading residents\u2026')
    pg.evaluate(WATCH); h.release('Win32_Service')
    until(pg, said + " === 'Win32_Service: 2 residents.'", 'busy: the answer is announced when it lands')
    pg.evaluate("mergeResidents(liveKey(sel), sel.c, { c: 3, cx: false, i: [] })")
    check('busy: announced once, the chip follows', pg.evaluate("[__says, document.querySelector('#side [data-res]').textContent]") == [1, '3 residents'])
    pg.evaluate(go, 'Win32_Denied'); pg.evaluate(WATCH); h.release('Win32_Denied')
    until(pg, said + " === 'Win32_Denied: access denied.'", 'busy: a refused read is announced')
    check('busy: the refusal once, the chip says it', pg.evaluate("[__says, document.querySelector('#side [data-res]').textContent]") == [1, 'access denied'])


# the interior. Its focus, a shown command line, the three ways out, the wording of a failed read, and how often
# its watch speaks. `new` opens a live page (main()'s helper); nothing here sleeps: every wait is for a condition.
LIVE_OK = "document.querySelector('#sourceText').textContent === 'Live: TESTPC'"
ENTER = "n => { const b = M.blds.find(b => b.c.n === n); selectBuilding(b); openInterior(b); }"
FLOORS = "n => document.querySelectorAll('#interior .floor[data-r]:not(.lobby)').length === n"
SAID = "document.querySelector('#liveSay').textContent.trim()"
LINES = "(() => { window.__lines = []; window.__obs?.disconnect(); (window.__obs = new MutationObserver(() => __lines.push([performance.now(), document.querySelector('#liveSay').textContent.trim()]))).observe(document.querySelector('#liveSay'), { childList: true, characterData: true, subtree: true }); })()"
procs = lambda ks, c: ok({'c': c, 'cx': False, 'i': [{'Handle': str(k), 'Name': f'p{k}.exe', 'CommandLine': f'p{k}.exe /secret'} for k in ks]})
def polls(pg, h, k, more=2, timeout=4000):   # wait until the host has answered `more` further requests for k
    n = h.count(k) + more
    for _ in range(timeout // 20):
        if h.count(k) >= n and not any(x[0] == k for x in h.held): return True
        pg.wait_for_timeout(20)
    return False


# A: a polling re-render keeps focus on the control it was on (by its key) and keeps a shown command line shown; a poll
# or a call that changes nothing renders nothing.
def interior_focus_case(new, check, until):
    pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'paging'], maxInstances=3)), 'Win32_Process': procs([1, 2, 3], 9), 'Win32_Process+3': procs([4, 5], 9)})
    until(pg, LIVE_OK, 'focus: loaded'); pg.evaluate('POLL = 100')
    pg.evaluate(ENTER, 'Win32_Process'); until(pg, FLOORS, 'focus: three residents', arg=3)
    mark = "window.__body = document.querySelector('#interior .in-body')"; fresh = "!__body.isConnected"
    at = "(() => { const a = document.activeElement; return a.dataset.k || a.id || a.tagName; })()"
    pg.click('#interior [data-r="1"]'); pg.focus('#interior [data-cl]'); pg.keyboard.press('Enter')
    check('focus: Enter shows the command line', pg.evaluate("document.querySelector('#interior .cl').hidden") is False)
    pg.evaluate(mark); ok_polls = polls(pg, h, 'Win32_Process'); pg.evaluate('openInterior(inB, inRes)')
    check('focus: polls and a call that change nothing render nothing', ok_polls and not pg.evaluate(fresh))
    h.r['Win32_Process'] = procs([1, 2, 3, 7], 10); until(pg, FLOORS, 'focus: a resident arrives (cl)', arg=4)
    check('focus: stays on Show command line across a polling re-render, the value still shown',
          pg.evaluate("(() => { const a = document.activeElement, c = document.querySelector('#interior .cl'); return [__body.isConnected, a.dataset.cl, a.getAttribute('aria-expanded'), a.textContent, c.hidden, c.textContent, document.querySelector('#interior .cl-h').hidden]; })()")
          == [False, 'p2.exe', 'true', 'Hide', False, 'p2.exe /secret', True])
    pg.focus('#interior [data-copy]'); pg.evaluate(mark)
    h.r['Win32_Process'] = procs([1, 2, 3, 7, 8], 11); until(pg, FLOORS, 'focus: a resident arrives (Copy)', arg=5)
    check('focus: stays on Copy across a polling re-render', pg.evaluate(f"[{fresh}, document.activeElement.hasAttribute('data-copy'), document.activeElement.textContent]") == [True, True, 'Copy'])
    pg.focus('#interior [data-more]'); pg.evaluate(mark)
    h.r['Win32_Process'] = procs([1, 2, 3, 7, 8, 9], 12); until(pg, FLOORS, 'focus: a resident arrives (Show more)', arg=6)
    check('focus: stays on Show more residents across a polling re-render', pg.evaluate(f"[{fresh}, document.activeElement.hasAttribute('data-more'), document.activeElement.textContent]") == [True, True, 'Show more residents'])
    h.hold.add('Win32_Process+3'); pg.keyboard.press('Enter')
    until(pg, "document.activeElement.textContent === 'Loading…' && document.activeElement.getAttribute('aria-disabled') === 'true'", 'focus: Show more keeps focus while its page loads')
    h.release('Win32_Process+3'); until(pg, FLOORS, 'focus: the next page arrives', arg=8)
    check('focus: stays on Show more residents after its page arrived', pg.evaluate("[document.activeElement.hasAttribute('data-more'), document.activeElement.textContent]") == [True, 'Show more residents'])
    pg.click('#interior [data-r="-1"]'); pg.focus('#interior .lineage [data-go]'); pg.evaluate(mark); name = pg.evaluate('document.activeElement.textContent')
    h.r['Win32_Process'] = procs([1, 2, 3, 7, 8], 13); until(pg, fresh, 'focus: a resident leaves (lineage)')
    check('focus: stays on a lineage button across a polling re-render', pg.evaluate(at).startswith('go|') and pg.evaluate('document.activeElement.textContent') == name)
    # The open resident leaves: its controls are gone, so focus goes to the lobby, never to the top of the page or <body>.
    pg.click('#interior [data-r="0"]'); pg.focus('#interior [data-copy]')
    h.r['Win32_Process'] = procs([2, 3, 7, 8], 12); until(pg, "document.querySelector('#interior .lobby').getAttribute('aria-current') === 'true'", 'focus: the open resident leaves')
    check('focus: goes to the lobby when its resident left', pg.evaluate("document.activeElement.dataset.r") == '-1')


# B and C: the three ways out of an interior whose opener is gone end on a control of the panel as it is now, never on
# <body> and never on the button that collapses the panel.
def close_focus_case(new, check, until):
    pg, h = new(); until(pg, LIVE_OK, 'close: loaded')
    act = "(() => { const a = document.activeElement; return [a.tagName, a.id, a.dataset.act || '', a.classList.contains('bh'), a.textContent.trim(), document.querySelector('#side').classList.contains('collapsed'), document.querySelector('#side').contains(a)]; })()"
    def tab_to(want):
        for _ in range(80):
            pg.keyboard.press('Tab')
            if pg.evaluate(want): return
    tab_to("document.activeElement.dataset.t === '0' && !document.activeElement.dataset.from"); pg.keyboard.press('Enter')
    tab_to("document.activeElement.textContent.startsWith('Win32_Service')"); pg.keyboard.press('Enter')
    tab_to("document.activeElement.dataset.act === 'enter'"); pg.keyboard.press('Enter')
    until(pg, "!document.querySelector('#interior').hidden && document.activeElement.id === 'inBack'", 'close: entered by keyboard')
    pg.focus('#interior .lineage [data-go]'); up = pg.evaluate('document.activeElement.textContent'); pg.keyboard.press('Enter')
    check('close: a lineage button opens that building, focus at its top', pg.evaluate("[inB.c.n, sel.c.n, document.activeElement.id]") == [up, up, 'inBack'])
    pg.keyboard.press('Escape'); a = pg.evaluate(act)
    check('close: Escape after a lineage jump lands on Enter building of the building now selected', a[:3] == ['BUTTON', '', 'enter'] and a[6] and pg.evaluate('sel.c.n') == up)
    pg.keyboard.press('Enter'); until(pg, "!document.querySelector('#interior').hidden", 'close: entered again')
    pg.focus('#inRoute'); pg.keyboard.press('Enter'); a = pg.evaluate(act)
    check('close: Directions here in the interior lands on the directions heading', a[0] == 'H3' and a[3] and a[4] == 'Directions to ' + up and a[6] and pg.evaluate("document.querySelector('#interior').hidden"))
    pg.keyboard.press('Enter')
    check('close: Enter on that heading does not collapse the panel', not pg.evaluate(act)[5])
    pg.evaluate("n => { selectBuilding(M.blds.find(b => b.c.n === n)); document.querySelector('#side [data-act=route]').focus(); }", 'Win32_Service')
    pg.keyboard.press('Enter'); a = pg.evaluate(act); pg.keyboard.press('Enter')
    check('close: Directions here in the panel lands on the directions heading, not on the collapse button', a[:2] == ['H3', ''] and a[3] and a[4] == 'Directions to Win32_Service' and not pg.evaluate(act)[5])
    # Opened from the page itself (a click on the map leaves focus on <body>): closing lands in the panel all the same.
    pg.evaluate("document.activeElement.blur()"); pg.evaluate(ENTER, 'Win32_Service'); pg.keyboard.press('Escape')
    check('close: an interior opened with focus on the page closes onto Enter building', pg.evaluate(act)[:3] == ['BUTTON', '', 'enter'])


# D: a read that failed is "couldn't be read" in the chip, the list and the announcement, never "unknown residents"; a retry
# says it is loading and its answer is announced once; "…" ends a sentence.
def failed_read_case(new, check, until):
    pg, h = new(hold={'Win32_Failed'}); until(pg, LIVE_OK, 'failed read: loaded')
    chip = "document.querySelector('#side [data-res]').textContent"
    pg.evaluate(ENTER, 'Win32_Failed'); pg.evaluate(LINES); h.release('Win32_Failed')
    until(pg, SAID + " === 'Win32_Failed: couldn’t be read.'", 'failed read: announced as "couldn’t be read"')
    got = pg.evaluate(f"[{chip}, document.querySelector('#interior .floor.vacant').innerText.split('\\n')[0], __lines.length, listText(inB.c), document.body.innerText.includes('unknown resident') || __lines.some(l => l[1].includes('unknown'))]")
    check('failed read: the chip agrees with the panel, said once, "unknown residents" nowhere', got == ['couldn’t be read', 'Couldn’t read this building: Provider load failure', 1, 'couldn’t be read', False])
    h.r['Win32_Failed'] = ok({'c': 2, 'cx': False, 'i': [{'Name': 'a'}, {'Name': 'b'}]}); h.hold.add('Win32_Failed')
    pg.evaluate(LINES); pg.focus('#interior [data-retry]'); pg.keyboard.press('Enter')
    until(pg, chip + " === 'Loading residents…'", 'failed read: the chip says loading while the retry is in flight')
    check('failed read: Retry keeps focus while it retries, and a second press asks nothing', pg.evaluate("[document.activeElement.textContent, document.activeElement.getAttribute('aria-disabled')]") == ['Retrying…', 'true']
          and (pg.keyboard.press('Enter') or h.count('Win32_Failed') == 2))
    h.release('Win32_Failed')
    until(pg, SAID + " === 'Win32_Failed: 2 residents.'", 'failed read: the count after a retry is announced')
    until(pg, FLOORS, 'failed read: residents shown', arg=2)
    check('failed read: the retry’s answer once, the chip follows, focus in the building', pg.evaluate(f"[__lines.map(l => l[1]), {chip}, document.activeElement.dataset.r]") == [['Win32_Failed: 2 residents.'], '2 residents', '-1'])
    pg.click('#inBack')
    for n, words in (('Win32_Slow', 'timed out'), ('Win32_Denied', 'access denied'), ('Win32_Skip', 'not read live')):
        pg.evaluate(ENTER, n); until(pg, f"{chip} === '{words}' && {SAID} === '{n}: {words}.'", f'failed read: {n} says "{words}"'); pg.click('#inBack')
    check('say: a line ending in … is a sentence', pg.evaluate("(() => { say('Loading residents…'); say('Next'); return document.querySelector('#liveSay').textContent; })()") == 'Loading residents… Next')


# E: the interior's watch says a change once, says nothing when nothing changed, and a building that changes on every
# poll speaks once per SAY_GAP with its arrivals and departures added up. The gap is 10 s; here 1 s, with polls 100 ms apart.
def watch_say_case(new, check, until):
    n = [3]; moving = [False]
    def svc():
        if moving[0]: n[0] += 1
        return ok({'c': 3, 'cx': False, 'i': [{'Name': f's{k}'} for k in (n[0] - 2, n[0] - 1, n[0])]})
    pg, h = new(overrides={'Win32_Service': svc}); until(pg, LIVE_OK, 'watch: loaded')
    check('watch: the gap between lines is 10 s', pg.evaluate('SAY_GAP') == 10000)
    pg.evaluate('POLL = 100; SAY_GAP = 1000'); pg.evaluate(ENTER, 'Win32_Service'); until(pg, FLOORS, 'watch: three residents', arg=3)
    pg.evaluate(LINES); quiet = polls(pg, h, 'Win32_Service', 8)
    check('watch: nothing changed over 8 polls, nothing said', quiet and pg.evaluate('__lines.length') == 0)
    moving[0] = True
    until(pg, '__lines.length >= 3', 'watch: a building that changes on every poll speaks', timeout=6000)
    moving[0] = False; asked = h.count('Win32_Service'); L = pg.evaluate('__lines.slice(0, 3)')
    gaps = [round(b[0] - a[0]) for a, b in zip(L, L[1:])]; print('INFO watch lines:', [l[1] for l in L], 'gaps ms', gaps, 'polls', asked)
    import re
    m = [re.fullmatch(r'Win32_Service: (\d+) arrived, (\d+) left, 3 residents\.', l[1]) for l in L]
    check('watch: one short line per change', all(m) and m[0].groups() == ('1', '1'))
    check(f'watch: not more often than the gap ({gaps} ms)', all(g >= 950 for g in gaps))
    check('watch: the changes of the polls between are added up in the next line', all(m) and int(m[1].group(1)) >= 2 and m[1].group(1) == m[1].group(2))
    # The last changes are still said once the gap is over, then silence while nothing changes.
    until(pg, "performance.now() - __lines[__lines.length - 1][0] > SAY_GAP + 300 && (!WATCH.moved)", 'watch: the last line is out', timeout=6000)
    k = pg.evaluate('__lines.length'); quiet = polls(pg, h, 'Win32_Service', 8)
    check('watch: silent again once nothing changes', quiet and pg.evaluate('__lines.length') == k and k <= 5)


# A shown command line may hold secrets: it stays shown only across the program's own render of the same open resident.
# Any other button hides it first, so another resident, building or view starts hidden, also when two residents share a key.
def command_line_case(new, check, until):
    row = lambda h, n: {'Handle': h, 'Name': n + '.exe', 'CommandLine': n + '.exe /pw ' + n}
    rows = [row('1', 'a'), row('2', 'b'), row('4', 'first'), row('4', 'second')]
    pg, h = new(overrides={'Win32_Process': ok({'c': 4, 'cx': False, 'i': rows})}); until(pg, LIVE_OK, 'command line: loaded'); pg.evaluate('POLL = 100')
    pg.evaluate(ENTER, 'Win32_Process'); until(pg, FLOORS, 'command line: four residents', arg=4)
    cl = "(() => { const c = document.querySelector('#interior .cl'), b = document.querySelector('#interior [data-cl]'); return [c.hidden, c.textContent, b.getAttribute('aria-expanded'), b.textContent, document.querySelector('#interior .cl-h').hidden]; })()"
    hidden = lambda n: [True, f'{n}.exe /pw {n}', 'false', 'Show command line', False]
    def reveal(r):
        pg.click(f'#interior [data-r="{r}"]'); pg.click('#interior [data-cl]')
        return pg.evaluate(cl)[0] is False
    check('command line: shown when asked (second of two residents with one key)', reveal(3))
    pg.click('#interior [data-r="2"]')
    check('command line: the other resident with the same key opens hidden', pg.evaluate(cl) == hidden('first'))
    check('command line: shown when asked (a)', reveal(0)); pg.click('#interior [data-r="1"]')
    check('command line: another resident opens hidden', pg.evaluate(cl) == hidden('b'))
    check('command line: shown when asked (a, again)', reveal(0)); pg.click('#interior [data-r="-1"]'); pg.click('#interior .lineage [data-go]')
    pg.evaluate(ENTER, 'Win32_Process'); pg.click('#interior [data-r="0"]')
    check('command line: hidden after another building and back', pg.evaluate(cl) == hidden('a'))
    check('command line: shown when asked (a, before a poll)', reveal(0))
    h.r['Win32_Process'] = ok({'c': 5, 'cx': False, 'i': rows + [row('7', 'new')]}); until(pg, FLOORS, 'command line: a resident arrives', arg=5)
    check('command line: still shown across a polling render of the same resident', pg.evaluate(cl) == [False, 'a.exe /pw a', 'true', 'Hide', True])
    check('command line: shown when asked (second, before a poll)', reveal(3))
    h.r['Win32_Process'] = ok({'c': 4, 'cx': False, 'i': rows}); until(pg, FLOORS, 'command line: a resident leaves', arg=4)
    check('command line: residents that share a key are never shown again unasked', pg.evaluate("[...document.querySelectorAll('#interior .cl')].every(c => c.hidden) && !document.querySelector('#interior [data-cl][aria-expanded=true]')"))


# A shown command line comes back shown after the program's own render only when it is the same text for the same key:
# a new process under the old key (Win32_Process reuses a Handle), or a changed value, comes back hidden.
def revealed_value_case(new, check, until):
    row = lambda h, n, pw: {'Handle': h, 'Name': n + '.exe', 'CommandLine': n + '.exe /pw ' + pw}
    reply = lambda rows: ok({'c': len(rows), 'cx': False, 'i': rows})
    cl = "(() => { const c = document.querySelector('#interior .cl'), b = document.querySelector('#interior [data-cl]'); return [c.hidden, c.textContent, b.getAttribute('aria-expanded'), document.querySelector('#interior .in-info h2').textContent]; })()"
    pg, h = new(overrides={'Win32_Process': reply([row('4', 'old', 'one'), row('5', 'b', 'b')])}); until(pg, LIVE_OK, 'revealed: loaded'); pg.evaluate('POLL = 100')
    pg.evaluate(ENTER, 'Win32_Process'); until(pg, FLOORS, 'revealed: two residents', arg=2)
    pg.click('#interior [data-r="0"]'); pg.click('#interior [data-cl]')
    h.r['Win32_Process'] = reply([row('4', 'old', 'one'), row('5', 'b', 'b'), row('6', 'c', 'c')]); until(pg, FLOORS, 'revealed: a resident arrives', arg=3)
    check('revealed: the same text for the same key is still shown after a polling render', pg.evaluate(cl) == [False, 'old.exe /pw one', 'true', 'old.exe'])
    h.r['Win32_Process'] = reply([row('4', 'new', 'two'), row('5', 'b', 'b'), row('6', 'c', 'c'), row('7', 'd', 'd')]); until(pg, FLOORS, 'revealed: another process under the key, and an arrival', arg=4)
    check('revealed: another process under the same key comes back hidden', pg.evaluate(cl) == [True, 'new.exe /pw two', 'false', 'new.exe'])
    pg.click('#interior [data-cl]'); check('revealed: shown when asked again', pg.evaluate(cl) == [False, 'new.exe /pw two', 'true', 'new.exe'])
    h.r['Win32_Process'] = reply([row('4', 'newer', 'three'), row('5', 'b', 'b'), row('6', 'c', 'c'), row('7', 'd', 'd')])
    until(pg, "document.querySelector('#interior .in-info h2').textContent === 'newer.exe'", 'revealed: only the open resident changed, and its card shows the new data')
    check('revealed: a changed command line with no arrival comes back hidden', pg.evaluate(cl) == [True, 'newer.exe /pw three', 'false', 'newer.exe'])
    # The same through a modified event, which changes the open resident in place.
    ev = lambda events, cursor: ok({'cursor': cursor, 'lost': False, 'events': events, 'modified': True})
    pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'events'])), 'events': ev([], 7), 'Win32_Process': reply([row('4', 'old', 'one'), row('5', 'b', 'b')])})
    until(pg, LIVE_OK, 'revealed: loaded (events)'); pg.evaluate('POLL = 100')
    pg.evaluate(ENTER, 'Win32_Process'); until(pg, FLOORS, 'revealed: two residents (events)', arg=2); until(pg, 'WATCH && WATCH.cursor === 7', 'revealed: watching events')
    pg.click('#interior [data-r="0"]'); pg.click('#interior [data-cl]')
    h.r['events'] = ev([{'t': 'modified', 'i': dict(row('4', 'old', 'one'), WorkingSetSize=1)}], 8)
    until(pg, "document.querySelector('#interior').innerText.includes('WorkingSetSize')", 'revealed: a modified event with the same command line')
    check('revealed: still shown when a modified event leaves the command line as it was', pg.evaluate(cl) == [False, 'old.exe /pw one', 'true', 'old.exe'])
    h.r['events'] = ev([{'t': 'modified', 'i': row('4', 'old', 'changed')}], 9)
    until(pg, "document.querySelector('#interior .cl').textContent === 'old.exe /pw changed'", 'revealed: a modified event changes the command line')
    check('revealed: a command line changed by a modified event comes back hidden', pg.evaluate(cl) == [True, 'old.exe /pw changed', 'false', 'old.exe'])


# The watch ends with what it watches: a line that is waiting for its turn is not said once the host is gone, the
# interior is closed, or the tab is hidden.
def stale_say_case(new, check, until):
    pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'instance'])), 'instance:Win32_Service': 'abort'}); until(pg, LIVE_OK, 'stale line: loaded')
    pg.evaluate('SAY_GAP = 3000')   # long enough that Back always lands before the waiting line is due, on a slow runner too
    two = "watchSay(WATCH, { came: 1, went: 0 }); watchSay(WATCH, { came: 2, went: 1 }); window.__t = performance.now(); window.__w = WATCH"
    waited = "performance.now() > __t + SAY_GAP + 300"
    def open_and_say():
        pg.evaluate(ENTER, 'Win32_Service'); until(pg, FLOORS, 'stale line: residents', arg=2); pg.evaluate(LINES); pg.evaluate(two)
        return pg.evaluate("__lines.length === 1 && WATCH.moved && WATCH.came === 2")
    check('stale line: one said, one waiting', open_and_say())
    pg.click('#inBack'); pg.wait_for_function(waited)
    said = lambda: print('  said:', pg.evaluate("JSON.stringify(__lines.map(l => l[1]))"))   # what a failed stale-line check heard
    if not check('stale line: none after the interior closed', pg.evaluate("__lines.length") == 1): said()
    open_and_say(); pg.evaluate("Object.defineProperty(document, 'hidden', { configurable: true, get: () => true })"); pg.wait_for_function(waited)
    pg.evaluate("delete document.hidden"); pg.evaluate("window.__t = performance.now()"); pg.wait_for_function(waited)
    check('stale line: none from a hidden tab, and none when it shows again', pg.evaluate("__lines.length") == 1)
    pg.click('#inBack'); open_and_say()
    pg.click('#interior [data-r="0"]'); until(pg, "LIVE.gone", 'stale line: a gone answer for one resident'); pg.wait_for_function(waited)
    # The toast that says the host is gone is said too; no line of the watch comes after it.
    if not check('stale line: none after the host is gone, and its watch has stopped', pg.evaluate("[__lines.map(l => l[1]), WATCH === __w, !!WATCH]") == [['Win32_Service: 1 arrived, 0 left, 2 residents.', LOST], False, False]): said()


# The Services desk (capability invoke): locked offers no call and sends none; an unlock the app refuses stays locked.
# Unlocked, the page has no dialog of its own: the host asks in its own Yes/No. Choosing a method shows its parameters and
# the same call in PowerShell; Call POSTs the resident's keys at once, the page says it is waiting for the app's dialog,
# then shows the result, or the No (declined), and says it once.
def services_desk_case(new, check, until):
    svc = dict(cls('Win32_Service', 'CIM_LogicalElement'), m=['StopService', 'Create'])
    sigs = {'m': [{'n': 'StopService', 'static': False, 'r': 'UInt32', 'in': [], 'out': []},
                  {'n': 'Create', 'static': True, 'r': 'UInt32', 'in': [{'n': 'Name', 't': 'String'}], 'out': []}]}
    pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'invoke'])),
                           'classes:root\\cimv2': ok(dict(CIMV2, classes=[svc if c['n'] == 'Win32_Service' else c for c in CIMV2['classes']])),
                           'methods': ok(sigs), 'unlock': problem('locked', 403, 'Not confirmed in the app.'),
                           'invoke': ok({'ReturnValue': 0, 'out': {'Note': XSS}})}, hold={'invoke'})
    until(pg, LIVE_OK, 'desk: loaded')
    pg.evaluate(ENTER, 'Win32_Service'); until(pg, FLOORS, 'desk: two residents', arg=2)
    pg.click('#interior [data-r="0"]')
    until(pg, "document.querySelector('#interior').innerText.includes('StopService() → UInt32')", 'desk: a resident’s method signature from /api/methods')
    pg.click('#interior [data-pick=StopService]')
    cmd = "Get-CimInstance -Namespace root/cimv2 -ClassName Win32_Service -Filter \"Name='Spooler'\" | Invoke-CimMethod -MethodName StopService"
    check('desk: locked shows the PowerShell call but offers no call', pg.evaluate("!document.querySelector('#interior [data-call]') && document.querySelector('#interior').innerText.includes('Locked: read-only.')")
          and pg.text_content('#interior .desk pre') == cmd)
    said = "document.querySelector('#liveSay').textContent.trim()"
    pg.click('#interior [data-desk="on"]')
    until(pg, said + " === 'Services desk still locked.'", 'desk: an unlock the app refuses stays locked')
    check('desk: unlock is a POST', [r['method'] for r in h.reqs if r['k'] == 'unlock'] == ['POST'])
    h.r['unlock'] = ok({'unlocked': True}); pg.click('#interior [data-desk="on"]')
    until(pg, "!!document.querySelector('#interior [data-call=StopService]')", 'desk: unlocked offers the chosen method')
    check('desk: unlocked says so plainly, focus kept, no static method on a resident', pg.evaluate("document.querySelector('#interior .in-top').innerText.includes('Services desk unlocked') && !document.querySelector('#interior [data-pick=Create]') && document.activeElement.dataset.k === 'desk'"))
    check('desk: the page has no confirmation dialog of its own', pg.evaluate("!document.querySelector('dialog#callDlg') && [...document.querySelectorAll('dialog')].every(d => !d.open)"))
    pg.evaluate("window.__lines = []; new MutationObserver(() => { const t = document.querySelector('#liveSay').textContent.trim(); if (t) __lines.push(t); }).observe(document.querySelector('#liveSay'), { childList: true, characterData: true, subtree: true })")
    pg.click('#interior [data-call=StopService]')
    until(pg, "document.querySelector('#interior .desk').innerText.includes('Win32_Service.StopService on Spooler: Waiting for your answer in CimCity…')", 'desk: waiting for the app’s dialog is shown')
    inv = [r for r in h.reqs if r['k'] == 'invoke']
    check('desk: Call POSTs the class, method and the resident’s keys at once, nothing said yet', len(inv) == 1 and inv[0]['method'] == 'POST'
          and inv[0]['q'] == {'ns': 'root\\cimv2', 'class': 'Win32_Service', 'method': 'StopService', 'key.Name': 'Spooler'} and pg.evaluate('__lines') == [])
    pg.evaluate("document.querySelector('#interior [data-call=StopService]').click()")   # aria-disabled while it waits
    check('desk: a second Call while waiting sends nothing', h.count('invoke') == 1)
    h.release('invoke')
    until(pg, "document.querySelector('#interior').innerText.includes('ReturnValue 0.')", 'desk: the result is shown in the interior')
    pg.wait_for_timeout(300)
    check('desk: the result is said once', pg.evaluate('__lines') == [f'Win32_Service.StopService on Spooler: ReturnValue 0. Note = {XSS}.'])
    check('desk: an out value is text, not markup', pg.evaluate('!window.__xss'))
    h.r['invoke'] = problem('declined', 403, 'You said No in CimCity’s dialog, so the method wasn’t called.')
    pg.evaluate('__lines.length = 0'); pg.click('#interior [data-call=StopService]')
    until(pg, "document.querySelector('#interior').innerText.includes('Win32_Service.StopService on Spooler: Not called: you said No in CimCity.')", 'desk: a No in the app’s dialog is shown')
    pg.wait_for_timeout(300)
    check('desk: the No is said once', pg.evaluate('__lines') == ['Win32_Service.StopService on Spooler: Not called: you said No in CimCity.'])
    pg.click('#interior [data-r="-1"]'); pg.click('#interior [data-pick=Create]')
    until(pg, "!!document.querySelector('#interior [data-call=Create]')", 'desk: the lobby offers the static method')
    pg.fill('#interior [data-arg="0"]', "it's")
    check('desk: a static call’s PowerShell follows its parameters', pg.text_content('#interior .desk pre') == "Invoke-CimMethod -Namespace root/cimv2 -ClassName Win32_Service -MethodName Create -Arguments @{ Name = 'it''s' }")
    h.r['invoke'] = problem('locked', 403, 'The Services desk is locked. Unlock it for this session first.')
    pg.click('#interior [data-call=Create]')
    until(pg, "document.querySelector('#interior').innerText.includes('Couldn’t call it: The Services desk is locked.')", 'desk: a refused call is shown')
    check('desk: a refused call sent the parameter, and the page is locked again', [r['q'].get('in.Name') for r in h.reqs if r['k'] == 'invoke'][-1] == "it's"
          and pg.evaluate("LIVE.unlocked === false && document.querySelector('#interior [data-desk=on]') !== null"))


# ConfigMgr at the Services desk (#16): RequestRefresh on a collection, a client notification from a device (safe types only,
# chosen on its card, to that device alone), CCM_ClientUtilities in the ClientSDK town; a method the host marks call: false has
# no Call. The page only sends the request: the host asks in its own dialog, and a No comes back as declined.
def configmgr_desk_case(new, check, until):
    SITE, SDK = 'root\\SMS\\site_TST', 'root\\ccm\\ClientSDK'
    P = lambda *ps: [{'n': n.rstrip('!'), 't': t, 'k': n.endswith('!')} for n, t in (x.split(':') for x in ps)]
    host = lambda ns, classes, sigs: {'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'invoke'], unlocked=True, namespaces=[{'name': ns}])),
                                      'classes:' + ns: ok({'name': ns, 'classes': classes}), 'methods': ok({'m': sigs})}
    m = lambda n, static=False, i=(), o=(), call=True: dict({'n': n, 'static': static, 'r': 'SInt32', 'in': [{'n': a, 't': t} for a, t in i], 'out': [{'n': a, 't': t} for a, t in o]}, **({} if call else {'call': False}))
    inv = lambda h: [r for r in h.reqs if r['k'] == 'invoke']
    has = lambda t: f"document.querySelector('#interior').innerText.includes({t!r})"
    site = host(SITE, [dict(cls('SMS_Collection', p=P('CollectionID!:String', 'Name:String')), m=['RequestRefresh', 'DeleteAllMembers']),
                       cls('SMS_R_System', p=P('ResourceId!:UInt32', 'Name:String'))],
                [m('RequestRefresh', i=[('includesubcollections', 'Boolean')]), m('DeleteAllMembers', call=False)])
    pg, h = new(overrides=dict(site, **{'SMS_Collection': ok({'c': 1, 'cx': False, 'i': [{'CollectionID': 'LAB00014', 'Name': 'Pilot'}]}),
                                       'SMS_R_System': ok({'c': 1, 'cx': False, 'i': [{'ResourceId': 16777219, 'Name': 'PC0001'}]}),
                                       'invoke': ok({'ReturnValue': 0, 'out': {'OperationID': 16777300}})}))
    until(pg, LIVE_OK, 'cm desk: loaded')
    pg.evaluate(ENTER, 'SMS_Collection'); until(pg, FLOORS, 'cm desk: a collection', arg=1)
    pg.click('#interior [data-r="0"]')
    until(pg, "!!document.querySelector('#interior [data-pick=DeleteAllMembers]')", 'cm desk: a collection lists its methods')
    pg.click('#interior [data-pick=DeleteAllMembers]')
    check('cm desk: a method off the host’s list has no Call, and says why', pg.evaluate("!document.querySelector('#interior [data-call]')") and pg.evaluate(has('CimCity doesn’t call this method in Configuration Manager.')))
    pg.click('#interior [data-pick=RequestRefresh]'); pg.select_option('#interior [data-arg="0"]', 'true')
    check('cm desk: RequestRefresh shows its PowerShell call', pg.text_content('#interior .desk pre') == "Get-CimInstance -Namespace root/SMS/site_TST -ClassName SMS_Collection -Filter \"CollectionID='LAB00014'\" | Invoke-CimMethod -MethodName RequestRefresh -Arguments @{ includesubcollections = $true }")
    pg.click('#interior [data-call=RequestRefresh]')
    until(pg, has('SMS_Collection.RequestRefresh on LAB00014: ReturnValue 0.'), 'cm desk: the refresh result is shown')
    check('cm desk: RequestRefresh POSTs the collection’s key', inv(h)[-1]['q'] == {'ns': SITE, 'class': 'SMS_Collection', 'method': 'RequestRefresh', 'key.CollectionID': 'LAB00014', 'in.includesubcollections': 'true'})
    check('cm desk: a collection has no client notification (#49)', pg.evaluate("!document.querySelector('#interior [data-ntype], #interior [data-notify]')") and not pg.evaluate(has('Client notification to this device')))
    pg.click('#inBack'); pg.evaluate(ENTER, 'SMS_R_System'); until(pg, FLOORS, 'cm desk: a device', arg=1)
    pg.click('#interior [data-r="0"]')
    until(pg, "!!document.querySelector('#interior [data-notify]')", 'cm desk: a device offers a client notification')
    check('cm desk: only the safe types, machine policy first', pg.eval_on_selector_all('#interior [data-ntype] option', 'os => os.map(o => o.value)') == ['8', '9', '10', '11', '12']
          and pg.input_value('#interior [data-ntype]') == '8' and pg.evaluate(has('sent to ResourceID 16777219 only')))
    pg.click('#interior [data-notify]')
    until(pg, has('SMS_ClientOperation.InitiateClientOperation on PC0001 (ResourceId 16777219): ReturnValue 0. OperationID = 16777300.'), 'cm desk: the notification result is shown on the device')
    check('cm desk: the notification POSTs to that device alone, machine policy by default', inv(h)[-1]['q'] == {'ns': SITE, 'class': 'SMS_ClientOperation', 'method': 'InitiateClientOperation',
          'in.TargetCollectionID': 'SMS00001', 'in.TargetResourceIDs': '16777219', 'in.Type': '8'})
    h.r['invoke'] = problem('declined', 403, 'You said No in CimCity’s dialog, so the method wasn’t called.')
    pg.select_option('#interior [data-ntype]', '12'); pg.click('#interior [data-notify]')
    until(pg, has('(ResourceId 16777219): Not called: you said No in CimCity.'), 'cm desk: a No in the app’s dialog is shown')
    check('cm desk: the chosen type is sent', inv(h)[-1]['q']['in.Type'] == '12' and len(inv(h)) == 3)
    pg, h = new(overrides=dict(host(SDK, [dict(cls('CCM_ClientUtilities', p=[]), m=['DetermineIfRebootPending', 'RestartComputer'])],
                                    [m('DetermineIfRebootPending', static=True, o=[('RebootPending', 'Boolean')]), m('RestartComputer', static=True, call=False)]),
                               CCM_ClientUtilities=ok({'c': 0, 'cx': False, 'i': []}), invoke=ok({'ReturnValue': 0, 'out': {'RebootPending': False}})))
    until(pg, LIVE_OK, 'cm desk: ClientSDK loaded')
    pg.evaluate(ENTER, 'CCM_ClientUtilities')
    until(pg, "!!document.querySelector('#interior [data-pick=RestartComputer]')", 'cm desk: the ClientSDK lobby lists its methods')
    pg.click('#interior [data-pick=RestartComputer]')
    check('cm desk: no Call for RestartComputer', pg.evaluate("!document.querySelector('#interior [data-call]')"))
    pg.click('#interior [data-pick=DetermineIfRebootPending]')
    check('cm desk: DetermineIfRebootPending shows its PowerShell call', pg.text_content('#interior .desk pre') == 'Invoke-CimMethod -Namespace root/ccm/ClientSDK -ClassName CCM_ClientUtilities -MethodName DetermineIfRebootPending')
    pg.click('#interior [data-call=DetermineIfRebootPending]')
    until(pg, has('ReturnValue 0. RebootPending = false.'), 'cm desk: the reboot-pending answer is shown')
    check('cm desk: the ClientSDK call POSTs no key', inv(h)[-1]['q'] == {'ns': SDK, 'class': 'CCM_ClientUtilities', 'method': 'DetermineIfRebootPending'})


def watch(br, errs):
    """every page this browser opens from here on reports a Content-Security-Policy violation into errs, two ways:
    the line the browser writes to the console, and the page's own securitypolicyviolation event.
    The policy has no 'unsafe-eval', and Playwright polls a wait_for_function expression with eval: each page's
    wait_for_function gets an expression as a function instead, which Playwright calls without eval."""
    make = br.new_context
    is_function = re.compile(r'\s*(async\s+)?(function\b|\w+\s*=>|\([^()]*\)\s*=>)')
    def new_page(ctx_new_page, **kw):
        pg = ctx_new_page(**kw); wait = pg.wait_for_function
        pg.wait_for_function = lambda js, **kw: wait(js if is_function.match(js) else f'() => ({js})', **kw)
        return pg
    def new_context(**kw):
        ctx = make(**kw); ctx.new_page = functools.partial(new_page, ctx.new_page)
        ctx.add_init_script("addEventListener('securitypolicyviolation', e => console.error('CSP violation: ' + e.violatedDirective + ' blocked ' + (e.blockedURI || 'inline') + ' on ' + location.pathname))")
        ctx.on('console', lambda m: ('Content Security Policy' in m.text or m.text.startswith('CSP violation')) and errs.append('CSP: ' + m.text))
        return ctx
    br.new_context = new_context
    br.new_page = lambda **kw: new_context(**kw).new_page()


def serve(root):
    class Quiet(http.server.SimpleHTTPRequestHandler):
        def log_message(self, *a): pass
    srv = http.server.ThreadingHTTPServer(('127.0.0.1', 0), functools.partial(Quiet, directory=str(root)))
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    return srv


def main():
    from playwright.sync_api import sync_playwright
    root = pathlib.Path(__file__).parent.parent / 'web' / 'dist'
    out = pathlib.Path(__file__).parent / 'out'; out.mkdir(exist_ok=True)
    srv = serve(root)
    port = srv.server_address[1]
    BASE, LOCAL = f'http://127.0.0.1:{port}', f'http://localhost:{port}'
    fails, passed = [], [0]

    def check(name, cond):
        if cond: passed[0] += 1; print('PASS', name)
        else: fails.append(name); print('FAIL', name)
        return cond

    def until(pg, js, name, arg=None, timeout=4000):
        try: pg.wait_for_function(js, arg=arg, timeout=timeout); check(name, True)
        except Exception: check(name, False)

    text = lambda pg, sel: pg.evaluate("s => document.querySelector(s)?.innerText ?? ''", sel)
    chip = lambda pg: pg.text_content('#sourceText')
    enter = lambda pg, n: pg.evaluate("n => { const b = M.blds.find(b => b.c.n === n); selectBuilding(b); openInterior(b); }", n)
    live_ok = "document.querySelector('#sourceText').textContent === 'Live: TESTPC'"
    interior_has = "t => !document.querySelector('#interior').hidden && document.querySelector('#interior').innerText.includes(t)"

    with sync_playwright() as p:
        br = p.chromium.launch(); watch(br, fails)
        pages = []

        def new(path='/learn/#k=' + TOKEN, overrides=None, hold=(), base=None, stub=True):
            ctx = br.new_context(viewport={'width': 1440, 'height': 900})
            pg = ctx.new_page()
            pg.dialogs, pg.accept = [], True
            pg.on('pageerror', lambda e: fails.append('pageerror: ' + str(e)))
            pg.on('console', lambda m: m.type == 'error' and not m.text.startswith('Failed to load resource') and fails.append('console: ' + m.text))
            pg.on('dialog', lambda d: (pg.dialogs.append(d.message), d.accept() if pg.accept else d.dismiss()))
            host = Host(pg, overrides, hold) if stub else None
            pg.goto((base or LOCAL) + path)
            pages.append(ctx)
            return pg, host

        # --- token capture, loading checklist, guards, deferred ?route=, chip, reload ---
        pg, h = new('/learn/?route=Win32_Service#k=' + TOKEN, hold={'classes:root\\cimv2'})
        until(pg, "document.querySelector('#stage')?.innerText.includes('skipped (access denied)')", 'loading: skipped namespace listed with reason')
        check('token: hash replaced with #windows', pg.evaluate('location.hash') == '#windows')
        check('token: kept in sessionStorage', pg.evaluate("sessionStorage.getItem('cimcity-live-token')") == TOKEN)
        check('token: sent as X-CimCity-Key', h.reqs and all(r['key'] == TOKEN for r in h.reqs))
        check('loading: chip shows progress', chip(pg) == 'Loading TESTPC\u2026 (1 of 3)')
        check('loading: stage lists every namespace', all(n in text(pg, '#stage') for n in ['root\\wmi', 'root\\cimv2', 'root\\StandardCimv2']))
        check('loading: no sample city drawn', pg.evaluate("!M || !M.painted"))
        check('loading: aria-live announces the skip', 'root\\wmi skipped (access denied)' in pg.text_content('#liveSay'))
        check('loading: stage itself is not a live region', pg.get_attribute('#stage', 'aria-live') is None)
        pg.click('[data-tab=configmgr]'); pg.wait_for_timeout(300)
        check('loading: ConfigMgr tab still loads its sample', pg.evaluate("!!M && M.painted > 0") and pg.is_hidden('#stage'))
        check('live: no intro on the ConfigMgr sample', pg.locator('#side .intro').count() == 0)
        pg.click('[data-tab=windows]'); pg.wait_for_timeout(200)
        check('loading: Windows tab click shows the stage, not the sample', pg.is_visible('#stage') and pg.evaluate("!M || !M.painted"))
        pg.evaluate("location.hash = 'configmgr'"); pg.wait_for_timeout(200); pg.evaluate("location.hash = 'windows'"); pg.wait_for_timeout(200)
        check('loading: hashchange to #windows shows the stage', pg.is_visible('#stage') and pg.evaluate("!M || !M.painted"))
        check('loading: ?route= deferred', pg.locator('ol.dir li').count() == 0)
        h.release('classes:root\\cimv2')
        until(pg, live_ok, 'loaded: chip reads Live: TESTPC')
        check('live: no intro in the live city', pg.locator('#side .intro').count() == 0)
        check('loaded: chip counts skips', pg.text_content('#liveNs') == 'Loaded 2 of 3 (1 skipped)')
        check('loaded: aria-live announces completion', 'TESTPC is live' in pg.text_content('#liveSay'))
        check('loaded: deferred ?route= runs after load', pg.text_content('#sideTitle') == 'To Win32_Service' and pg.locator('ol.dir li').count() > 0)
        check('loaded: one classes request per namespace', h.count('classes:root\\cimv2') == 1 and h.count('namespaces') == 1)
        pg.click('#liveNs')
        check('loaded: skipped list with reasons', 'skipped (access denied)' in text(pg, '#sideBody') and 'root\\wmi' in text(pg, '#sideBody'))
        n = len(h.reqs); pg.reload(); until(pg, live_ok, 'reload: stored token reused')
        check('reload: requests carry the token', len(h.reqs) > n and all(r['key'] == TOKEN for r in h.reqs[n:]))

        # --- first frame ---
        pg, h = new()
        until(pg, live_ok, 'first frame: loaded')
        pg.wait_for_timeout(700)
        check('first frame: welcome sheet', pg.text_content('#sideTitle') == 'This is TESTPC, right now.'
              and 'Tall buildings were counted live. Enter any building to see who lives there.' in text(pg, '#sideBody'))
        check('first frame: legend copy', 'Tall = counted live. Pale, flat = not counted yet.' in text(pg, '#legend'))
        b = pg.evaluate("Object.fromEntries(M.blds.map(b => [b.c.n, [b.fl, b.unk]]))")
        check('first frame: unvisited core building pale (window-less) at unknown height', b['CIM_DataFile'] == [3, True])
        check('first frame: unvisited vendor building pale at unknown height', b['Dell_Thing'] == [3, True])
        check('first frame: abstract and MSFT buildings faded too', b['CIM_Process'][1] and b['MSFT_NetAdapter'][1])
        check('first frame: landmark heights from live counts', b['Win32_Process'] == [18, False] and b['Win32_LogicalDisk'] == [6, False])
        check('first frame: city painted', pg.evaluate('M.painted') > 0)
        check('first frame: camera on root\\cimv2', pg.evaluate("""(() => { const d = M.districts.find(d => d.ns.name === 'root\\\\cimv2');
            const [x, y] = P((d.i0 + d.i1) / 2, (d.j0 + d.j1) / 2); return x > vb.x && x < vb.x + vb.w && y > vb.y && y < vb.y + vb.h; })()"""))
        check('traffic: no /api/traffic without the capability', h.count('traffic') == 0)
        check('traffic: aria-disabled with a title', pg.get_attribute('#tTraffic', 'aria-disabled') == 'true' and pg.get_attribute('#tTraffic', 'title'))
        pg.click('#tTraffic', force=True)   # aria-disabled: Playwright won't click it otherwise
        check('traffic: click toasts, stays off', pg.text_content('#toast') == 'This host doesn’t report live traffic.' and not pg.evaluate("document.body.classList.contains('traffic')"))
        words = lambda: pg.evaluate("document.body.innerText.toLowerCase()")
        check('wording: no export/sample on the live city', 'export' not in words() and 'sample' not in words())
        enter(pg, 'Win32_Process'); pg.wait_for_timeout(300)
        check('wording: no export/sample in a live interior', 'export' not in words() and 'sample' not in words())
        check('tall building: no jump buttons on a short tower', pg.locator('#inTop').count() == 0)
        pg.evaluate("() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'); b.c.i = Array.from({ length: 60 }, (_, k) => ({ Handle: String(k), Name: 'p' + k })); openInterior(b); }")
        pg.click('#inLobby'); pg.wait_for_timeout(100)
        check('tall building: Lobby jumps down, Top floor jumps back', pg.evaluate("document.querySelector('#interior').scrollTop") > 500 and pg.evaluate("(() => { document.querySelector('#inTop').click(); return document.querySelector('#interior').scrollTop; })()") == 0)
        # above 20 residents a tower is 20 floors of apartments (60 residents: floors of 3), numbered from the lobby up
        stacks = lambda: pg.evaluate("[...document.querySelectorAll('#interior .floor.stack')].map(f => f.querySelector('.fno').textContent)")
        check('condensed: 60 residents are 20 floors of 3, each labelled with its apartments',
              len(stacks()) == 20 and stacks()[0] == 'Apartments 58-60' and stacks()[-1] == 'Apartments 1-3' and pg.locator('#interior .apt').count() == 60 and pg.locator('#interior .floor[data-r]:not(.lobby):not(.stack)').count() == 0)
        check('condensed: a floor is a named group, so a screen reader hears the floor too', pg.get_attribute('#interior .floor.stack', 'role') == 'group' and pg.get_attribute('#interior .floor.stack', 'aria-label') == 'Apartments 58-60, floor 20')
        check('condensed: the first resident is the top floor\'s last apartment, the last resident is apartment 1',
              pg.evaluate("(() => { const a = document.querySelector('#interior .apt[data-r=\"0\"]'), z = document.querySelector('#interior .apt[data-r=\"59\"]'); return [a.dataset.n, a.parentElement.querySelector('.fno').textContent, a.textContent, z.dataset.n]; })()") == ['60', 'Apartments 58-60', 'p0', '1'])
        check('condensed: an apartment is one element, with its number from data-n', pg.evaluate("document.querySelectorAll('#interior .apt *').length") == 0)
        pg.focus('#interior .apt[data-r="4"]'); pg.keyboard.press('Enter'); pg.wait_for_timeout(200)
        check('condensed: Enter on an apartment opens that resident and keeps focus on it',
              pg.evaluate("document.activeElement?.dataset.r") == '4' and pg.get_attribute('#interior .apt[data-r="4"]', 'aria-current') == 'true' and pg.locator('#interior .apt[aria-current=true]').count() == 1
              and 'Resident in apartment 56' in text(pg, '#interior .in-info') and pg.text_content('#interior .in-info h2') == 'p4')
        pg.keyboard.press('Tab')
        check('condensed: Tab walks a floor from its lowest apartment up (the label reads that way)', pg.evaluate("document.activeElement?.dataset.r") == '3')
        check('condensed: Top floor and Lobby still there', pg.locator('#inTop').count() == 1 and pg.locator('#inLobby').count() == 1)
        # The 5,000-resident building as the host lists it (200 loaded): 20 floors, not 200, and few elements. It was once 1,358 elements (200 floors).
        pg.evaluate("() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'); b.c.i = Array.from({ length: 200 }, (_, k) => ({ Handle: String(k), Name: 'p' + k })); b.c.c = 5000; openInterior(b); }")
        els = pg.evaluate("document.querySelectorAll('#interior *').length")
        print('INFO interior: 200 loaded of 5,000 -> %d floors, %d apartments, %d elements in the interior' % (pg.locator('#interior .floor.stack').count(), pg.locator('#interior .apt').count(), els))
        check('condensed: 200 residents are 20 floors, and the interior stays well under the 1,358 elements of 200 floors', pg.locator('#interior .floor.stack').count() == 20 and pg.locator('#interior .apt').count() == 200 and els < 650)
        pg.evaluate("() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'); b.c.i = Array.from({ length: 20 }, (_, k) => ({ Handle: String(k), Name: 'p' + k })); openInterior(b); }")
        check('condensed: 20 residents are still one per floor', pg.locator('#interior .floor.stack').count() == 0 and pg.locator('#interior .floor[data-r]:not(.lobby)').count() == 20)
        pg.evaluate("() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'); b.c.i = Array.from({ length: 21 }, (_, k) => ({ Handle: String(k), Name: 'p' + k })); openInterior(b); }")
        check('condensed: 21 residents are 11 floors of 2, the last holding one', len(stacks()) == 11 and stacks()[0] == 'Apartments 20-21' and stacks()[-1] == 'Apartment 1')
        enter(pg, 'CIM_DataFile'); pg.wait_for_timeout(300)
        check('wording: no export/sample in an error interior', 'export' not in words() and 'sample' not in words())
        pg.click('#inBack'); pg.click('#tData')
        check('wording: no export/sample in the Data dialog', 'export' not in text(pg, '#dataDlg').lower() and 'sample' not in text(pg, '#dataDlg').lower())
        check('data dialog: no desktop-app card in live mode', pg.is_hidden('#dataDlg .card'))
        pg.click('#closeDlg')

        # --- growth in place, focus kept, CommandLine, XSS ---
        pg, h = new(hold={'Win32_Process'})
        until(pg, live_ok, 'visit: loaded')
        idx = pg.evaluate("M.blds.find(b => b.c.n === 'Win32_Process').idx")
        pg.click('[data-act=visit]')
        until(pg, interior_has, 'visit: Visit Win32_Process opens it loading', arg='Loading residents\u2026')
        pg.wait_for_timeout(600)   # the camera has arrived (it may redraw the view), the count hasn't
        pg.evaluate("window.__paints = M.paints")
        check('visit: building selected', pg.evaluate(f"sel === M.blds[{idx}] && document.querySelectorAll('#sel polygon').length > 0"))
        pg.focus('#interior [data-r="-1"]')
        h.release('Win32_Process'); pg.wait_for_timeout(600)
        check('growth: canvas repainted', pg.evaluate("M.paints > __paints"))
        check('growth: building grew', pg.evaluate(f"M.blds[{idx}].fl") == 28 and pg.evaluate(f"M.blds[{idx}].h === 28 * FL && !M.blds[{idx}].unk"))
        check('growth: selection kept', pg.evaluate(f"sel === M.blds[{idx}] && document.querySelectorAll('#sel polygon').length > 0"))
        check('growth: focus kept', pg.evaluate("document.activeElement?.dataset.r") == '-1')
        check('partial: Showing 2 of 5,000+ residents', 'Showing 2 of 5,000+ residents' in text(pg, '#interior'))
        check('xss: Name renders as text', pg.locator('#interior img').count() == 0 and '<img src=x' in text(pg, '#interior'))
        pg.click('#interior [data-r="1"]')
        btn = '#interior [data-cl]'
        check('commandline: hidden by default', 'Hidden (may contain secrets)' in text(pg, '#interior') and pg.is_hidden('#interior .cl'))
        check('commandline: per-value button names the resident', pg.text_content(btn) == 'Show command line' and pg.get_attribute(btn, 'aria-label') == 'Show command line of notepad.exe')
        check('commandline: focus kept on the floor picked', pg.evaluate("document.activeElement?.dataset.r") == '1')
        pg.click(btn)
        check('commandline: Show reveals it', pg.is_visible('#interior .cl') and pg.text_content('#interior .cl') == 'notepad.exe secret.txt'
              and pg.text_content(btn) == 'Hide' and pg.get_attribute(btn, 'aria-expanded') == 'true')
        pg.click('#interior [data-r="0"]'); pg.click(btn)
        check('xss: CommandLine renders as text', pg.locator('#interior img').count() == 0 and XSS in pg.text_content('#interior .cl'))
        pg.click('#interior [data-r="1"]')
        check('commandline: not remembered', pg.is_hidden('#interior .cl'))
        check('visit: one request per building', h.count('Win32_Process') == 1)
        check('xss: nothing executed', pg.evaluate('window.__xss') is None)

        # --- every error code, delayed ---
        cases = [('Win32_Denied', 'Access denied. Run PowerShell as administrator to see residents here.', True, 'denied'),
                 ('Win32_Slow', 'This provider didn\u2019t answer in 7 s. Retry, or restart with -TimeoutSec 15.', True, ''),
                 ('Win32_Skip', 'This building isn\u2019t read live: reading it is slow or has side effects.', False, ''),
                 ('Win32_Missing', 'Couldn\u2019t read this building: Invalid class', True, 'notfound'),
                 ('Win32_Failed', 'Couldn\u2019t read this building: Provider load failure', True, 'failed'),
                 ('Win32_Internal', 'Couldn\u2019t read this building: NullReferenceException', True, 'internal'),
                 ('Win32_Http', 'Couldn\u2019t read this building: HTTP 503', True, ''),
                 ('Win32_NoCode', 'Couldn\u2019t read this building: HTTP 500', True, ''),
                 ('Win32_Xss', 'Couldn\u2019t read this building: ' + XSS, True, 'failed'),
                 ('Win32_Empty', 'Vacant: 0 residents on this machine.', False, '')]
        pg, h = new(hold={c[0] for c in cases})
        until(pg, live_ok, 'errors: loaded')
        for name, copy, retry, doc in cases:
            enter(pg, name)
            check(f'{name}: loading state while delayed', 'Loading residents\u2026' in text(pg, '#interior'))
            h.release(name)
            until(pg, interior_has, f'{name}: renders its copy', arg=copy)
            check(f'{name}: Retry {"shown" if retry else "absent"}', pg.locator('#interior [data-retry]').count() == (1 if retry else 0))
            href = pg.get_attribute('#interior .floor.vacant a', 'href') if pg.locator('#interior .floor.vacant a').count() else ''
            check(f'{name}: doc link', href == ('https://cimcity.app/docs/live-contract/#' + doc if doc else ''))
        check('xss: problem detail renders as text', pg.locator('#interior img').count() == 0 and pg.evaluate('window.__xss') is None)
        enter(pg, 'Win32_Slow')
        h.r['Win32_Slow'] = ok({'c': 1, 'i': [{'Name': 'slowpoke'}]}); h.hold.add('Win32_Slow')
        pg.click('#interior [data-retry]')
        check('retry: Retrying\u2026 disabled while in flight', pg.text_content('#interior [data-retry]') == 'Retrying\u2026' and pg.is_disabled('#interior [data-retry]'))
        h.release('Win32_Slow')
        until(pg, interior_has, 'retry: residents after a good reply', arg='slowpoke')
        enter(pg, 'CIM_Process'); pg.wait_for_timeout(200)
        check('abstract: never fetches', h.count('CIM_Process') == 0 and 'Blueprint building' in text(pg, '#interior'))
        enter(pg, 'Win32_Lost')
        until(pg, interior_has, 'gone: interior says the host is gone', arg=LOST)
        check('gone: one toast', pg.text_content('#toast') == LOST)
        check('gone: chip Disconnected', chip(pg) == 'Disconnected: TESTPC' and pg.evaluate("document.querySelector('#source .dot').classList.contains('off')"))
        pg.click('#inBack'); pg.fill('#q', 'Win32_Service'); pg.click('#searchForm button[type=submit]'); pg.wait_for_timeout(300)
        check('gone: city stays usable', pg.text_content('#sideTitle') == 'To Win32_Service')

        # --- bad_token ends live mode ---
        pg, h = new()
        until(pg, live_ok, 'expired: loaded')
        enter(pg, 'Win32_Expired')
        until(pg, "document.querySelector('#sourceText').textContent === 'Sample data'", 'expired: back to the sample')
        check('expired: toast', pg.text_content('#toast') == 'Session expired. Restart the desktop app.')
        check('expired: token cleared', pg.evaluate("sessionStorage.getItem('cimcity-live-token')") is None and pg.is_hidden('#interior'))

        # --- out-of-order replies, double-click dedupe ---
        pg, h = new(hold={'Win32_Service', 'Win32_OperatingSystem'})
        until(pg, live_ok, 'race: loaded')
        enter(pg, 'Win32_Service'); enter(pg, 'Win32_Service')
        check('dedupe: one request in flight per building', h.count('Win32_Service') == 1)
        enter(pg, 'Win32_OperatingSystem')
        h.release('Win32_OperatingSystem')
        until(pg, interior_has, 'race: B paints', arg='Windows 11')
        h.release('Win32_Service'); pg.wait_for_timeout(500)
        check('race: late A does not repaint B', pg.text_content('#inTitle') == 'Win32_OperatingSystem' and 'Spooler' not in text(pg, '#interior'))
        check('race: late A still merged into its building', pg.evaluate("(() => { const b = M.blds.find(b => b.c.n === 'Win32_Service'); return b.c.c === 2 && !b.unk; })()"))

        check('counts: no /api/count without the count-route capability', not any(r['k'].startswith('count:') for r in h.reqs))

        # --- background counts: heights in place, failures stay unknown, pause behind an interior, stop on leave ---
        COUNTED = dict(NAMESPACES, capabilities=['counts', 'count-route'])
        fl = "n => { const b = M.blds.find(b => b.c.n === n); return [b.fl, b.unk, b.c.c, b.c.seen || false, b.c.i.length]; }"
        pg, h = new(overrides={'namespaces': ok(COUNTED), 'count:Win32_Service': ok({'c': 40, 'cx': False}),
                               'count:Dell_Thing': problem('failed', 502, 'Not supported '), 'count:Win32_Empty': ok({'c': 0, 'cx': False}),
                               'count:Win32_Denied': problem('denied', 403, 'Access denied'), 'count:Win32_Skip': problem('skipped', 422, 'On the skip list'),
                               'count:Win32_Failed': problem('unsupported', 502, 'Nicht unterst\u00fctzt'), 'count:Win32_Slow': problem('timeout', 504, 'Timed out')})
        until(pg, live_ok, 'counts: loaded')
        layout = "JSON.stringify([M.towns.map(t => [t.ns.name, t.i0, t.j0, t.i1, t.j1]), M.roads.map(r => r.pts), M.blds.map(b => [b.c.n, b.i0, b.j0])])"
        before = pg.evaluate(layout)
        until(pg, "n => M.blds.find(b => b.c.n === n).fl === 14", 'counts: Win32_Service grows to its count', arg='Win32_Service')
        check('counts: height and count, residents not read', pg.evaluate(fl, 'Win32_Service') == [14, False, 40, False, 0])
        pg.evaluate("window.__paints = M.paints")
        until(pg, "() => !M.blds.find(b => b.c.n === 'Win32_Service').unk && M.paints > __paints", 'counts: grown and repainted, not faded')
        until(pg, "() => M.blds.find(b => b.c.n === 'Win32_Empty').c.c === 0", 'counts: zero count lands')
        check('counts: growing buildings never move a town, road or lot', pg.evaluate(layout) == before)
        pg.wait_for_timeout(600)
        check('counts: failed count stays unknown, quietly', pg.evaluate(fl, 'Dell_Thing')[:3] == [3, True, -1] and pg.is_hidden('#toast'))
        check('counts: one request per building, none for abstract or landmarks',
              h.count('count:Dell_Thing') == 1 and h.count('count:Win32_Service') == 1 and h.count('count:CIM_Process') == 0 and h.count('count:Win32_Process') == 0)
        check('counts: no instances read in the background', h.count('Win32_Service') == 0)
        until(pg, "() => residentsText(M.blds.find(b => b.c.n === 'Win32_Denied').c) === 'access denied'", 'counts: a denied count marks the building as denied')
        until(pg, "() => residentsText(M.blds.find(b => b.c.n === 'Win32_Skip').c) === 'not read live'", 'counts: a skipped count marks the building as not read live')
        until(pg, "() => residentsText(M.blds.find(b => b.c.n === 'Win32_Failed').c) === 'not supported here'", 'counts: an unsupported count says so without entering, by its code, not its text')
        until(pg, "() => residentsText(M.blds.find(b => b.c.n === 'Win32_Slow').c) === 'timed out'", 'counts: a timed-out count marks the building as timed out')
        pg.evaluate('showServices()')
        got = pg.evaluate("[[...document.querySelectorAll('#side [data-b]')].map(x => x.textContent), document.querySelector('#liveSay').textContent]")
        check('services: police lists the denied building; skipped and unsupported are no service (%s)' % got, any(t.startswith('Win32_Denied') for t in got[0])
              and not any(t.startswith(('Win32_Skip', 'Win32_Failed')) for t in got[0]) and 'City services: 1 building denied access, 1 couldn' in got[1])
        check('services: a count that timed out is healthcare, labelled timed out (%s)' % got[0], 'Win32_Slow timed out' in got[0])
        pg.evaluate('home()')
        enter(pg, 'Win32_Slow'); pg.wait_for_timeout(600)
        check('counts: entering a building whose count timed out reads it all the same, once', h.count('Win32_Slow') == 1 and 'didn’t answer' in text(pg, '#interior'))
        pg.click('#inBack')
        enter(pg, 'Win32_Skip'); pg.wait_for_timeout(300)
        check('counts: entering a skipped building explains without asking again', 'This building isn’t read live' in text(pg, '#interior') and h.count('Win32_Skip') == 0)
        pg.click('#inBack')
        enter(pg, 'Win32_Failed'); pg.wait_for_timeout(300)
        check('counts: entering an unsupported building explains without asking again', 'doesn’t support reading' in text(pg, '#interior') and h.count('Win32_Failed') == 0)
        pg.click('#inBack')
        check('counts: a failed count is still just unknown, even when its text says "Not supported"', pg.evaluate("residentsText(M.blds.find(b => b.c.n === 'Dell_Thing').c)") == 'Not visited yet: enter to count residents.')
        check('api: a rejection carries the HTTP status', pg.evaluate("api('/api/count?ns=root%5Ccimv2&class=Win32_Failed').then(() => 0, e => e.status)") == 502)
        enter(pg, 'Win32_Denied'); pg.wait_for_timeout(300)
        check('counts: entering a denied building explains, with Retry and the doc link, without asking again',
              'Access denied. Run PowerShell as administrator' in text(pg, '#interior') and pg.locator('#interior [data-retry]').count() == 1
              and pg.get_attribute('#interior .floor.vacant a', 'href').endswith('live-contract/#denied') and h.count('Win32_Denied') == 0)
        pg.click('#interior [data-retry]'); pg.wait_for_timeout(300)
        check('counts: Retry in a denied building reads it again', h.count('Win32_Denied') == 1)
        pg.click('#inBack')
        enter(pg, 'Win32_Service')
        until(pg, interior_has, 'counts: entering a counted building still reads residents', arg='WinRM')

        # A count for a building outside the drawing (the view and its overhang) grows it without repainting the view.
        pg, h = new(overrides={'namespaces': ok(COUNTED), 'count:Win32_Service': ok({'c': 40, 'cx': False})}, hold={'count:Win32_Service'})
        until(pg, live_ok, 'counts out of view: loaded')
        pg.wait_for_timeout(1500)
        pg.evaluate("vb.x += 1e5; setVB(); window.__p = M.paints")
        h.release('count:Win32_Service'); pg.wait_for_timeout(1500)
        check('counts out of view: the building grows, the view is not repainted',
              pg.evaluate("M.blds.find(b => b.c.n === 'Win32_Service').fl === 14 && M.paints === __p"))

        # counts are kept per machine; the next start draws them at once, marked as from the last start, and counts again.
        kept = "() => (JSON.parse(localStorage.getItem('cimcity-counts|TESTPC') || '{}')['root\\\\cimv2|Win32_Service'])"
        svc = "() => { const b = M.blds.find(b => b.c.n === 'Win32_Service'); return [b.fl, b.unk, b.c.c, !!b.c.last, residentsText(b.c)]; }"
        pg, h = new(overrides={'namespaces': ok(COUNTED), 'count:Win32_Service': ok({'c': 40, 'cx': False})})
        until(pg, live_ok, 'kept counts: loaded')
        until(pg, kept + " === 40", 'kept counts: a count is kept for the next start')
        h.r['count:Win32_Service'] = ok({'c': 3, 'cx': False}); h.hold.add('count:Win32_Service')
        pg.reload(); until(pg, live_ok, 'kept counts: started again')
        check('kept counts: the last start’s height is drawn at once and says so', pg.evaluate(svc) == [14, False, 40, True, '40 residents at the last start'])
        for _ in range(50):   # the count is asked once the city settles: up to 5 s on a slow runner, not a fixed 500 ms
            if any(k == 'count:Win32_Service' for k, _ in h.held): break
            pg.wait_for_timeout(100)
        check('kept counts: it is counted again', any(k == 'count:Win32_Service' for k, _ in h.held))
        h.release('count:Win32_Service')
        until(pg, "() => M.blds.find(b => b.c.n === 'Win32_Service').c.c === 3", 'kept counts: the new count replaces the kept one')
        check('kept counts: the new count is not marked as kept', pg.evaluate(svc)[3:] == [False, '3 residents'])
        until(pg, kept + " === 3", 'kept counts: the new count is kept')

        everything = {'count:' + c['n'] for c in CIMV2['classes'] + STD['classes']}
        # A host that says how many counts it runs at once (countLanes 3) gets that many.
        pg, h = new(overrides={'namespaces': ok(dict(COUNTED, countLanes=3))}, hold=everything)
        until(pg, live_ok, 'count lanes: loaded')
        pg.wait_for_timeout(300)
        check('count lanes: countLanes counts in flight at once', len([k for k, _ in h.held if k.startswith('count:')]) == 3)
        pg, h = new(overrides={'namespaces': ok(COUNTED)}, hold=everything | {'Win32_OperatingSystem'})
        until(pg, live_ok, 'counts pause: loaded')
        pg.wait_for_timeout(300)
        first = [k for k, _ in h.held if k.startswith('count:')]
        check('counts pause: one count in flight at a time', len(first) == 1)
        enter(pg, 'Win32_OperatingSystem')
        h.release(first[0]); n = len(h.reqs); pg.wait_for_timeout(900)
        check('counts pause: no count while an interior is loading', len(h.reqs) == n)
        h.release('Win32_OperatingSystem')
        until(pg, interior_has, 'counts pause: interior paints', arg='Windows 11')
        pg.wait_for_timeout(700)
        check('counts pause: none while the interior is open', [k for k in [r['k'] for r in h.reqs[n:]] if k.startswith('count:')] == [])
        pg.click('#inBack')
        pg.wait_for_timeout(700)
        check('counts pause: queue resumes after', sum(1 for k, _ in h.held if k.startswith('count:')) == 1 and len(h.reqs) > n)
        pg.click('#tData'); pg.click('#resetSample'); pg.wait_for_timeout(300)
        check('counts leave: back to the sample', chip(pg) == 'Sample data')
        n = len(h.reqs)
        for k in list(everything): h.release(k)
        pg.wait_for_timeout(1200)
        check('counts leave: queue stopped, late reply dropped', len(h.reqs) == n and pg.evaluate("!D.live"))

        # --- a count in flight when the tab changes still lands: both cities are live, and the class is counted once ---
        SITE = 'root\\SMS\\site_TST'
        two = dict(COUNTED, namespaces=[{'name': 'root\\cimv2'}, {'name': SITE}])
        pg, h = new(overrides=dict({k: ok({'c': 40, 'cx': False}) for k in everything}, namespaces=ok(two),
                                   **{'classes:' + SITE: ok({'name': SITE, 'classes': [cls('SMS_Collection')]})}), hold=everything)
        until(pg, live_ok, 'counts tab switch: loaded')
        pg.wait_for_timeout(400)
        first = [k for k, _ in h.held if k.startswith('count:')]
        check('counts tab switch: one count in flight', len(first) == 1)
        pg.click('[data-tab=configmgr]'); pg.wait_for_timeout(300)
        h.release(first[0]); pg.wait_for_timeout(300)
        pg.click('[data-tab=windows]'); pg.wait_for_timeout(600)
        check('counts tab switch: the reply that landed on the other tab counted its building',
              pg.evaluate("n => { const b = M.blds.find(b => b.c.n === n); return b.c.c === 40 && !b.unk && b.fl > 3; }", first[0][6:]))
        check('counts tab switch: asked once', h.count(first[0]) == 1)
        pg.evaluate("window.__m = M"); pg.click('[data-tab=configmgr]'); pg.wait_for_timeout(200); pg.click('[data-tab=windows]'); pg.wait_for_timeout(200)
        check('tab switch: a city keeps its model, not built again', pg.evaluate("M === window.__m && M.painted > 0"))
        check('tab switch: search suggestions wait for the search box', pg.evaluate("document.querySelector('#classList').children.length") == 0)
        pg.focus('#q')
        check('tab switch: search suggestions for this city once it is used', pg.evaluate("document.querySelector('#classList').children.length === M.blds.length"))
        for k in list(everything): h.release(k)

        # --- event classes are never counted; the queue moves past the view to the whole city ---
        EVENTS = dict(CIMV2, classes=CIMV2['classes'] + [cls('Win32_SystemTrace', '__ExtrinsicEvent'), cls('Win32_ProcessStartTrace', 'Win32_SystemTrace'),
                                                        cls('MSFT_Gone', '__InstanceOperationEvent'), cls('Win32_PrivilegesStatus', '__ExtendedStatus'),
                                                        dict(cls('Win32_PerfRawData_Tcpip_IPv4', 'CIM_LogicalElement'), skip=True)])
        pg, h = new(overrides={'namespaces': ok(COUNTED), 'classes:root\\cimv2': ok(EVENTS)})
        until(pg, live_ok, 'event classes: loaded')
        check('event classes: no residents, flagged, not faded', pg.evaluate("['Win32_SystemTrace', 'Win32_ProcessStartTrace', 'MSFT_Gone'].every(n => { const b = M.blds.find(b => b.c.n === n); return b.c.c === 0 && b.c.ev && !b.unk; })"))
        check('event classes: chip says so', pg.evaluate("residentsText(M.blds.find(b => b.c.n === 'Win32_SystemTrace').c)") == 'event class: no residents')
        pg.wait_for_timeout(1200)
        check('event classes: never counted', h.count('count:Win32_SystemTrace') + h.count('count:Win32_ProcessStartTrace') + h.count('count:MSFT_Gone') == 0)
        check('event classes: other __ system superclasses still counted', h.count('count:Win32_PrivilegesStatus') == 1)
        check('skip flag: a class the host never reads is never counted, and says so', h.count('count:Win32_PerfRawData_Tcpip_IPv4') == 0
              and pg.evaluate("residentsText(M.blds.find(b => b.c.n === 'Win32_PerfRawData_Tcpip_IPv4').c)") == 'not read live')
        enter(pg, 'Win32_ProcessStartTrace'); pg.wait_for_timeout(300)
        check('event classes: interior explains, reads nothing', 'Event class' in text(pg, '#interior') and h.count('Win32_ProcessStartTrace') == 0)
        pg.click('#inBack')
        # Nothing in view (the view moved off the map): the old queue waited for a pan; now it counts the whole city.
        pg, h = new(overrides={'namespaces': ok(COUNTED)}, hold={'classes:root\\StandardCimv2'})
        until(pg, "document.querySelector('#stage')?.innerText.includes('root\\\\cimv2')", 'past the view: loading')
        pg.evaluate("window.__away = setInterval(() => { vb.x = -1e6; vb.y = -1e6; }, 5)")
        h.release('classes:root\\StandardCimv2')
        until(pg, live_ok, 'past the view: loaded')
        until(pg, "() => ['Win32_Service', 'Dell_Thing', 'MSFT_NetAdapter'].every(n => M.blds.find(b => b.c.n === n).c.counted)", 'past the view: off-view buildings counted without panning', timeout=6000)
        pg.evaluate("clearInterval(window.__away)")

        # --- confirm, stale reply after Import, CommandLine in imports ---
        imp = {'format': 'cimcity/1', 'machine': 'IMPORTPC', 'namespaces': [{'name': 'root\\cimv2', 'classes': [
            {'n': 'Win32_Thing', 's': '', 'a': False, 'as': False, 'p': [{'n': 'Name', 't': 'String', 'k': True}], 'm': [], 'c': 1,
             'i': [{'Name': 'thing', 'CommandLine': 'thing.exe --password=hunter2'}]}]}]}
        (out / 'import.json').write_text(json.dumps(imp))
        pg, h = new(hold={'Win32_Service'})
        until(pg, live_ok, 'import: loaded')
        enter(pg, 'Win32_Service'); pg.click('#inBack')
        pg.accept = False; pg.click('#tData'); pg.click('#resetSample'); pg.wait_for_timeout(200)
        check('reset: confirm text', pg.dialogs[-1:] == ['This leaves live mode for TESTPC. Continue?'])
        check('reset: cancel stays live', chip(pg) == 'Live: TESTPC')
        pg.accept = True
        pg.set_input_files('#file', str(out / 'import.json')); pg.wait_for_timeout(600)
        check('import: confirms before leaving live mode', len(pg.dialogs) == 2 and pg.dialogs[-1] == 'This leaves live mode for TESTPC. Continue?')
        check('import: imported city shown, token cleared', chip(pg) == 'IMPORTPC' and pg.evaluate("sessionStorage.getItem('cimcity-live-token')") is None)
        h.release('Win32_Service'); pg.wait_for_timeout(500)
        check('import: stale live reply dropped', pg.evaluate("D.machine === 'IMPORTPC' && !D.live && M.blds.length === 1 && M.blds[0].c.c === 1"))
        check('import: Traffic enabled again', pg.get_attribute('#tTraffic', 'aria-disabled') is None)
        pg.evaluate("openInterior(M.blds[0], 0)")
        check('import: CommandLine hidden too', 'Hidden (may contain secrets)' in text(pg, '#interior') and 'hunter2' not in text(pg, '#interior'))

        # --- all-failed banner, Retry, empty list, Back to sample ---
        pg, h = new(overrides={'classes:root\\cimv2': problem('timeout', 504), 'classes:root\\StandardCimv2': problem('failed', 502, 'x')})
        until(pg, "document.querySelector('#stage')?.innerText.includes('Couldn\u2019t read any namespace on TESTPC.')", 'all-failed: banner')
        check('all-failed: Retry and Back to sample', [b.strip() for b in pg.locator('#stage button').all_inner_texts()] == ['Retry', 'Back to sample'])
        check('all-failed: announced', 'Couldn\u2019t read any namespace on TESTPC.' in pg.text_content('#liveSay'))
        h.r['classes:root\\cimv2'] = ok(CIMV2)
        pg.click('#stage [data-live=retry]')
        until(pg, live_ok, 'all-failed: Retry loads the city')
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, namespaces=[]))})
        until(pg, "document.querySelector('#stage')?.innerText.includes('Couldn\u2019t read any namespace on TESTPC.')", 'empty list: same banner')
        pg.click('#stage [data-live=back]'); pg.wait_for_timeout(300)
        check('back to sample: sample city, token cleared', chip(pg) == 'Sample data' and pg.evaluate("!!M && M.painted > 0")
              and pg.evaluate("sessionStorage.getItem('cimcity-live-token')") is None)

        # --- host unreachable: during load, and on reload ---
        pg, h = new(overrides={'namespaces': 'abort'})
        until(pg, "t => document.querySelector('#stage')?.innerText.includes(t)", 'unreachable: banner during load', arg=GONE)
        check('unreachable: only Back to sample', [b.strip() for b in pg.locator('#stage button').all_inner_texts()] == ['Back to sample'])
        pg, h = new()
        until(pg, live_ok, 'unreachable on reload: loaded first')
        h.r['namespaces'] = 'abort'; pg.reload()
        until(pg, "t => document.querySelector('#stage')?.innerText.includes(t)", 'unreachable on reload: banner', arg=GONE)
        pg.click('#stage [data-live=back]'); pg.wait_for_timeout(300)
        n = len(h.reqs); pg.reload(); pg.wait_for_timeout(500)
        check('unreachable: Back to sample sticks after reload', chip(pg) == 'Sample data' and all(r['key'] is None for r in h.reqs[n:]))   # 

        # --- learn mode unchanged ---
        pg, h = new('/learn/', base=BASE)
        pg.wait_for_timeout(500)
        check('learn: no /api requests', h.reqs == [])
        check('learn: sample chip and banner', chip(pg) == 'Sample data' and pg.is_visible('#banner') and 'Sample city' in pg.text_content('#banner'))
        check('learn: the intro shows off live mode', pg.locator('#side .intro').count() == 1)
        check('learn: Traffic works', pg.get_attribute('#tTraffic', 'aria-disabled') is None)
        pg.click('#tTraffic')
        check('learn: Traffic toggles on', pg.evaluate("document.body.classList.contains('traffic')"))
        pg.click('#tData')
        check('learn: Data dialog offers the desktop app, no script one-liner', pg.get_attribute('#dataDlg .card a', 'href') == 'https://cimcity.app/docs/#live-mode' and pg.locator('#liveCmd').count() == 0)
        pg.click('#closeDlg')
        pg.goto(LOCAL + '/learn/?route=Win32_Processor'); pg.wait_for_timeout(600)
        check('learn: ?route= hand-off unchanged', pg.text_content('#sideTitle') == 'To Win32_Processor')
        pg, h = new('/learn/#k=' + TOKEN, base=BASE)
        pg.wait_for_timeout(500)
        check('off localhost: #k= ignored, learn mode', h.reqs == [] and chip(pg) == 'Sample data'
              and pg.evaluate("sessionStorage.getItem('cimcity-live-token')") is None)

        # --- deferred ?route= while the ConfigMgr tab is showing ---
        pg, h = new('/learn/?route=Win32_Service#k=' + TOKEN, hold={'classes:root\\cimv2'})
        until(pg, "document.querySelector('#stage')?.innerText.includes('root\\\\cimv2')", 'route on ConfigMgr: loading')
        pg.click('[data-tab=configmgr]'); h.release('classes:root\\cimv2'); pg.wait_for_timeout(400)
        pg.click('[data-tab=windows]'); pg.wait_for_timeout(400)
        check('route on ConfigMgr: hand-off runs on the next Windows load', pg.text_content('#sideTitle') == 'To Win32_Service')

        # --- interior polling: residents arrive and leave, count and height follow, one request at a time ---
        pg, h = new()
        until(pg, live_ok, 'poll: loaded')
        pg.evaluate('POLL = 150')
        enter(pg, 'Win32_Service')
        until(pg, interior_has, 'poll: first residents', arg='WinRM')
        h.r['Win32_Service'] = ok({'c': 3, 'cx': False, 'i': [{'Name': 'Spooler'}, {'Name': 'BITS'}, {'Name': 'Dnscache'}]})
        until(pg, "t => document.querySelector('#interior').innerText.includes(t) && !document.querySelector('#interior').innerText.includes('WinRM')", 'poll: BITS arrives, WinRM leaves', arg='BITS')
        check('poll: arrivals animate', pg.evaluate("[...document.querySelectorAll('#interior .floor.arrive b')].map(n => n.textContent).sort().join()") == 'BITS,Dnscache')
        check('poll: count and height follow', pg.evaluate("(() => { const b = M.blds.find(b => b.c.n === 'Win32_Service'); return b.c.c === 3 && b.fl > 3; })()"))
        check('poll: announced', 'Win32_Service: 2 arrived, 1 left' in pg.text_content('#liveSay'))
        n = h.count('Win32_Service'); pg.wait_for_timeout(500)
        check('poll: unchanged replies do not repaint', h.count('Win32_Service') > n and pg.locator('#interior .floor.arrive').count() == 2)
        pg.click('#interior [data-r="1"]')   # BITS, then it moves to floor index 0
        h.r['Win32_Service'] = ok({'c': 2, 'cx': False, 'i': [{'Name': 'BITS'}, {'Name': 'Dnscache'}]})
        until(pg, "() => document.querySelectorAll('#interior .floor[data-r]:not(.lobby)').length === 2", 'poll: Spooler leaves')
        check('poll: picked resident and focus follow the move', pg.evaluate("document.activeElement?.dataset.r") == '0' and 'Resident on floor 2' in text(pg, '#interior') and 'BITS' in text(pg, '#interior .in-info h2'))
        # Count only once a poll is held: on a slow runner the next one can start later than any fixed wait (issue 113).
        h.hold.add('Win32_Service'); held = lambda: sum(1 for k, _ in h.held if k == 'Win32_Service')
        for _ in range(100):
            if held(): break
            pg.wait_for_timeout(50)
        pg.wait_for_timeout(600)
        check('poll: never overlaps a request in flight', held() == 1)
        h.release('Win32_Service')
        h.r['Win32_Service'] = problem('timeout', 504)
        until(pg, "() => WATCH && WATCH.delay >= 600", 'poll: backs off on errors')
        check('poll: an error keeps the residents shown', 'BITS' in text(pg, '#interior'))
        pg.evaluate("Object.defineProperty(document, 'hidden', { configurable: true, get: () => true })")
        pg.wait_for_timeout(300); n = h.count('Win32_Service'); pg.wait_for_timeout(1500)
        check('poll: paused while the tab is hidden', h.count('Win32_Service') == n)
        pg.evaluate("delete document.hidden")
        pg.click('#inBack'); n = h.count('Win32_Service'); pg.wait_for_timeout(1500)
        check('poll: stops when the interior closes', h.count('Win32_Service') == n and pg.evaluate("WATCH") is None)
        # --- apartments follow the poll: the picked resident keeps its place, arrivals animate ---
        names = ['svc%02d' % k for k in range(30)]
        svc = lambda l: ok({'c': len(l), 'cx': False, 'i': [{'Name': x} for x in l]})
        h.r['Win32_Service'] = svc(names)
        enter(pg, 'Win32_Service'); until(pg, "() => document.querySelectorAll('#interior .apt').length === 30", 'apartments: 30 services listed as 15 floors of 2')
        check('apartments: 15 floors', pg.locator('#interior .floor.stack').count() == 15)
        pg.click('#interior .apt[data-r="5"]')
        check('apartments: picking one opens that resident', pg.text_content('#interior .in-info h2') == 'svc05' and 'Resident in apartment 25' in text(pg, '#interior .in-info'))
        h.r['Win32_Service'] = svc(names[1:] + ['svcNEW'])   # svc00 leaves, a newcomer arrives at the bottom
        until(pg, "() => document.querySelectorAll('#interior .apt.arrive').length === 1", 'apartments: the newcomer arrives with the animation')
        check('apartments: the picked resident and focus follow the move', pg.evaluate("document.activeElement?.dataset.r") == '4' and 'Resident in apartment 26' in text(pg, '#interior .in-info') and pg.text_content('#interior .in-info h2') == 'svc05'
              and pg.text_content('#interior .apt.arrive') == 'svcNEW')
        pg.click('#inBack')
        enter(pg, 'CIM_Process'); pg.wait_for_timeout(400)
        check('poll: abstract buildings are not watched', pg.evaluate("WATCH") is None and h.count('CIM_Process') == 0)

        # --- events: the host says when residents change; the page re-reads only then ---
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'events'])),
                               'events': ok({'cursor': 7, 'lost': False, 'events': []})})
        until(pg, live_ok, 'events: loaded')
        pg.evaluate('POLL = 150')
        enter(pg, 'Win32_Service')
        until(pg, interior_has, 'events: first residents', arg='WinRM')
        pg.wait_for_timeout(600)
        ev = [r for r in h.reqs if r['k'] == 'events']
        check('events: subscribes, then asks since the cursor', len(ev) >= 2 and ev[0]['since'] is None and ev[-1]['since'] == '7')
        check('events: no re-read while nothing happens', h.count('Win32_Service') == 1)
        h.r['Win32_Service'] = ok({'c': 3, 'cx': False, 'i': [{'Name': 'Spooler'}, {'Name': 'WinRM'}, {'Name': 'notepad'}]})
        h.r['events'] = ok({'cursor': 8, 'lost': False, 'events': [{'t': 'created', 'i': {'Name': 'notepad'}}]})
        until(pg, interior_has, 'events: created resident walks in', arg='notepad')
        h.r['events'] = ok({'cursor': 8, 'lost': False, 'events': []})
        n = h.count('Win32_Service'); pg.wait_for_timeout(600)
        check('events: one re-read per change', h.count('Win32_Service') == n and pg.evaluate("WATCH.cursor") == 8)
        # past the host's instance cap: the re-read leaves the newcomer out, the event still shows it
        h.r['events'] = ok({'cursor': 9, 'lost': False, 'events': [{'t': 'created', 'i': {'Name': 'calc'}}]})
        until(pg, interior_has, 'events: arrival past the instance cap still shows', arg='calc')
        h.r['events'] = ok({'cursor': 9, 'lost': False, 'events': []})
        h.r['events'] = problem('denied', 403, 'Access denied')
        until(pg, "() => WATCH && !WATCH.ev", 'events: a refused subscription falls back to polling')
        n, ne = h.count('Win32_Service'), h.count('events'); pg.wait_for_timeout(700)
        check('events: fallback polls instances', h.count('Win32_Service') > n)
        check('events: denied is not asked again in this visit', h.count('events') == ne)
        until(pg, interior_has, 'events: the building says it is re-read instead', arg='can\u2019t watch this building for changes')
        pg.click('#inBack'); n = len(h.reqs); pg.wait_for_timeout(600)
        check('events: stop when the interior closes', len(h.reqs) == n)

        # --- failed events back off (a device round: Quota violation on every poll kept WmiPrvSE busy) ---
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'events'])),
                               'events': problem('failed', 502, 'Quota violation')})
        until(pg, live_ok, 'events backoff: loaded')
        pg.evaluate('POLL = 100; EV_RETRY = 100')
        enter(pg, 'Win32_Service')
        until(pg, interior_has, 'events backoff: first residents', arg='WinRM')
        pg.wait_for_timeout(3000)
        ne, ni = h.count('events'), h.count('Win32_Service')
        # without backoff about 30 asks in 3 s; with it at 0.1, 0.2, 0.4, 0.8, 1.6 s after the first
        check(f'events backoff: failed events asked {ne} times in 3 s (at most 7)', 3 <= ne <= 7)
        check(f'events backoff: residents re-read meanwhile ({ni})', ni >= 10)
        check('events backoff: each retry subscribes again (no since)', all(r['since'] is None for r in h.reqs if r['k'] == 'events'))
        check('events backoff: the building says it is re-read instead', 'can\u2019t watch this building for changes right now, so its residents are read again' in text(pg, '#interior'))
        h.r['events'] = ok({'cursor': 3, 'lost': False, 'events': [], 'modified': True})
        until(pg, "() => WATCH && WATCH.cursor === 3 && WATCH.evDelay === EV_RETRY", 'events backoff: events come back after a retry', timeout=6000)
        until(pg, "() => !document.querySelector('#interior .watch-note')", 'events backoff: the note goes once events work')
        pg.click('#inBack'); enter(pg, 'Win32_Service')
        check('events backoff: entering again starts over', pg.evaluate("WATCH.evDelay === EV_RETRY && WATCH.evAt === 0"))
        h.r['events'] = problem('timeout', 504, 'Timed out')
        until(pg, "() => WATCH && WATCH.evAt > performance.now()", 'events backoff: a timeout backs off too')
        check('events backoff: still watching events after a timeout', pg.evaluate("WATCH.ev"))
        pg.click('#inBack')

        # --- modifications turned off: the building says so ---
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'events'])),
                               'events': ok({'cursor': 7, 'lost': False, 'events': [], 'modified': True})})
        until(pg, live_ok, 'modified off: loaded')
        pg.evaluate('POLL = 150')
        enter(pg, 'Win32_Service')
        until(pg, interior_has, 'modified off: first residents', arg='WinRM')
        pg.wait_for_timeout(400)
        check('modified off: no note while modifications work', pg.locator('#interior .watch-note').count() == 0)
        h.r['events'] = ok({'cursor': 8, 'lost': True, 'events': [], 'modified': False})
        until(pg, interior_has, 'modified off: the building says changes aren\u2019t shown', arg='Changed residents aren\u2019t shown as they change')
        check('modified off: announced', 'Changed residents aren\u2019t shown' in pg.text_content('#liveSay'))
        pg.click('.floor[data-r="1"]')
        until(pg, interior_has, 'modified off: the note stays with a resident open', arg='Arrivals and departures still are.')
        check('modified off: the note does not ask the user to wait', 'wait' not in pg.text_content('#interior .watch-note').lower())
        h.r['events'] = ok({'cursor': 9, 'lost': False, 'events': []})   # a host that doesn't say: no change
        pg.wait_for_timeout(400)
        check('modified off: an answer without modified leaves the note', pg.locator('#interior .watch-note').count() == 1)
        # the host turns them back on after a quiet minute (lost once more): the note goes and the building is read again
        n = h.count('Win32_Service')
        h.r['events'] = ok({'cursor': 10, 'lost': True, 'events': [], 'modified': True})
        until(pg, "() => !document.querySelector('#interior .watch-note')", 'modified back: the note goes')
        check('modified back: lost re-reads the building', h.count('Win32_Service') > n)
        pg.click('#inBack')

        # --- modifications: a changed resident is patched in place and lit, with no re-read of the building ---
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'events', 'instance'])),
                               'events': ok({'cursor': 7, 'lost': False, 'events': []}),
                               'instance:Win32_Service': ok({'i': {'Name': 'WinRM', 'State': 'Running'}})})
        until(pg, live_ok, 'modified: loaded')
        pg.evaluate('POLL = 150')
        enter(pg, 'Win32_Service')
        until(pg, interior_has, 'modified: first residents', arg='WinRM')
        pg.click('.floor[data-r="1"]')
        until(pg, interior_has, 'modified: the open resident has its full properties', arg='Running')
        check('modified: the page asks for modifications', all(r['q'].get('modified') == '1' for r in h.reqs if r['k'] == 'events'))
        n, n1 = h.count('Win32_Service'), h.count('instance:Win32_Service')
        h.r['instance:Win32_Service'] = ok({'i': {'Name': 'WinRM', 'State': 'Stopped'}})
        h.r['events'] = ok({'cursor': 8, 'lost': False, 'events': [{'t': 'modified', 'i': {'Name': 'WinRM', 'State': 'Stopped'}}]})
        until(pg, "() => document.querySelector('.floor.changed[data-r=\"1\"]')", 'modified: the changed floor lights up')
        until(pg, interior_has, 'modified: the open resident shows the new value', arg='Stopped')
        h.r['events'] = ok({'cursor': 8, 'lost': False, 'events': []})
        pg.wait_for_timeout(400)
        check('modified: patched in place', pg.evaluate("M.blds.find(b => b.c.n === 'Win32_Service').c.i[1].State") == 'Stopped')
        check('modified: no re-read of the building', h.count('Win32_Service') == n)
        check('modified: the open resident is read again by key, once', h.count('instance:Win32_Service') == n1 + 1)
        check('modified: still on the same floor', pg.evaluate("inRes") == 1 and 'Running' not in text(pg, '#interior'))
        pg.wait_for_timeout(1500)
        check('modified: the light goes out', pg.evaluate("openInterior(inB, inRes), !document.querySelector('.floor.changed')"))
        check('modified: in a condensed tower the changed apartment lights up', pg.evaluate("""(() => {
            const b = inB, c = b.c, keep = c.i; c.i = Array.from({ length: 60 }, (_, k) => ({ Name: 'p' + k }));
            residentsChanged(b, [[rkey(c, c.i[4]), { Name: 'p4', State: 'x' }]]);
            const ok = !!document.querySelector('#interior .apt.changed[data-r="4"]') && document.querySelectorAll('#interior .changed').length === 1;
            c.i = keep; c.chg = null; openInterior(b, inRes); return ok; })()"""))
        pg.click('#inBack')

        # --- live traffic: /api/traffic re-tints in place while Traffic is on; one at a time; pause, hidden, off stop it ---
        def perf(load, mine):
            return ok({'perf': {'Win32_Processor': {'metric': 'CPU %', 'load': load, 'top': []},
                                'Win32_Process': {'metric': 'CPU %', 'load': load, 'top': [{'name': 'notepad', 'pid': 1234, 'value': mine}]},
                                'Win32_PhysicalMemory': {'metric': 'Memory used %', 'load': 15, 'top': [], 'used': 2576980378, 'total': 17179869184},
                                'Win32_Service': {'error': {'code': 'denied', 'detail': 'Access denied'}}}})   # an entry the host couldn't read
        procs = ok({'c': 2, 'cx': False, 'i': [{'Handle': '4', 'Name': 'System', 'ProcessId': 4}, {'Handle': '1234', 'Name': 'notepad.exe', 'ProcessId': 1234}]})
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'traffic'])), 'traffic': perf(5, 1.5), 'Win32_Process': procs})
        until(pg, live_ok, 'live traffic: loaded')
        check('live traffic: toggle enabled with the capability', pg.get_attribute('#tTraffic', 'aria-disabled') is None)
        pg.wait_for_timeout(300)
        check('live traffic: no polling while Traffic is off', h.count('traffic') == 0)
        pg.evaluate('TRAFFIC_MS = 150')
        hot = "() => band(M.blds.find(b => b.c.n === 'Win32_Process').heat) === 2"
        pg.click('#tTraffic')
        until(pg, "() => M.blds.find(b => b.c.n === 'Win32_Process').heat === 5", 'live traffic: first reading lands')
        check('live traffic: an error entry leaves its building untinted', pg.evaluate("(() => { const b = M.blds.find(b => b.c.n === 'Win32_Service'); return !b.perf && b.heat === 0; })()"))
        check('live traffic: calm Win32_Process does not glow', not pg.evaluate('(' + hot + ')()'))
        check('live traffic: legend says live, with a Pause button', 'Live, updates' in text(pg, '#legend') and pg.get_attribute('#trafficPause', 'aria-pressed') == 'false')
        check('live traffic: the weather in words, memory from the host\'s bytes (%s)' % text(pg, '#wxSay'), 'Clear skies: CPU 5%, memory 15% used (2.4 of 16.0 GB)' == text(pg, '#wxSay'))
        pg.evaluate('window.__paints = M.paints')
        h.r['traffic'] = perf(92, 88.4)
        until(pg, "() => (" + hot + ")() && M.paints > __paints", 'live traffic: a busy CPU makes Win32_Process glow (repainted) within one poll', timeout=1000)
        check('live traffic: one repaint per reading, not more', pg.evaluate('M.paints - __paints') <= 3)
        check('live traffic: its street glows too', pg.evaluate("""(() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'), k = M.rows.findIndex(r => r.d === b.d && r.sg === b.sg);
            return M.rows[k].hot; })()"""))
        enter(pg, 'Win32_Process')
        until(pg, interior_has, 'live traffic: per-resident load matched by pid', arg='88.4%')
        pg.evaluate("document.querySelector('#interior .floor[data-r=\"1\"]').__same = 1")
        h.r['traffic'] = perf(92, 61.2)
        until(pg, interior_has, 'live traffic: resident load updates', arg='61.2%')
        check('live traffic: resident updated in place', pg.evaluate("document.querySelector('#interior .floor[data-r=\"1\"]').__same") == 1)
        # a busy process the host's capped list left out still gets a floor, from the reading
        h.r['traffic'] = ok({'perf': {'Win32_Process': {'metric': 'CPU %', 'load': 92, 'top': [{'name': 'burner', 'pid': 9999, 'value': 77.0}, {'name': 'notepad', 'pid': 1234, 'value': 61.2}]}}})
        until(pg, interior_has, 'live traffic: busy process past the cap gets a floor', arg='77%')
        check('live traffic: added once, not every poll', pg.wait_for_timeout(2500) or pg.evaluate("M.blds.find(b => b.c.n === 'Win32_Process').c.i.filter(x => x.ProcessId === 9999).length") == 1)
        h.r['traffic'] = perf(92, 61.2)
        pg.click('#inBack')
        h.hold.add('traffic'); pg.wait_for_timeout(600)
        check('live traffic: one request in flight at a time', len(h.held) == 1)
        h.release('traffic'); pg.wait_for_timeout(300)
        pg.click('#trafficPause')
        check('live traffic: Pause is pressed, says so, keeps focus', pg.get_attribute('#trafficPause', 'aria-pressed') == 'true' and 'Paused' in text(pg, '#legend')
              and pg.evaluate('document.activeElement.id') == 'trafficPause')
        pg.wait_for_timeout(300); n = h.count('traffic'); pg.wait_for_timeout(600)
        check('live traffic: Pause stops polling', h.count('traffic') == n)
        pg.click('#trafficPause'); pg.wait_for_timeout(500)
        check('live traffic: unpause resumes', h.count('traffic') > n)
        pg.evaluate("Object.defineProperty(document, 'hidden', { configurable: true, get: () => true }); document.dispatchEvent(new Event('visibilitychange'))")
        pg.wait_for_timeout(300); n = h.count('traffic'); pg.wait_for_timeout(600)
        check('live traffic: hidden tab stops polling', h.count('traffic') == n)
        pg.evaluate("delete document.hidden; document.dispatchEvent(new Event('visibilitychange'))"); pg.wait_for_timeout(500)
        check('live traffic: visible again resumes', h.count('traffic') > n)
        pg.click('#tTraffic'); pg.wait_for_timeout(300); n = h.count('traffic'); pg.wait_for_timeout(600)
        check('live traffic: Traffic off stops polling', h.count('traffic') == n)
        pg.evaluate('vb.w = FAR_W * 2; vb.h = vb.w * innerHeight / innerWidth; setVB()')
        h.r['traffic'] = perf(3, 0.5); pg.click('#tTraffic')
        until(pg, "() => M.drawn.lite && M.blds.find(b => b.c.n === 'Win32_Process').heat === 3", 'live traffic: far view (canvas) takes readings too')

        # --- live activity and life on the map: what changes in buildings nobody has open ---
        pg.close()   # a page left open keeps polling: the reply lists below are shared
        K = 'root\\cimv2|'
        seq = []
        def activity():
            return seq.pop(0) if seq else ok({'since': 2, 'watching': 3, 'rates': {}, 'schema': [], 'refused': {}})
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'traffic', 'activity'])), 'traffic': perf(5, 1.5), 'Win32_Process': procs, 'activity': activity})
        until(pg, live_ok, 'activity: loaded')
        check('activity: the Life button shows in a live city, pressed', pg.is_visible('#tLife') and pg.get_attribute('#tLife', 'aria-pressed') == 'true')
        check('activity: nothing asked while Traffic is off', h.count('activity') == 0)
        pg.evaluate('TRAFFIC_MS = 150'); pg.click('#tTraffic')
        until(pg, "() => (window.__a = 0, true)", 'activity: ready')
        pg.wait_for_timeout(700)
        ask = [r['q'] for r in h.reqs if r['k'] == 'activity']
        wl = ask[0]['watch'].split(',') if ask and ask[0].get('watch') else []
        check('activity: asks for at most 6 classes, as ns|class', ask and 1 <= len(wl) <= 6 and all('|' in w for w in wl))
        check('activity: asks for at most 2 namespaces to watch for new classes', ask and len(ask[0]['schema'].split(',')) <= 2)
        check('activity: the lively class (Win32_Process) is watched wherever the view is centred', any(w.split('|')[1] == 'Win32_Process' for w in wl))
        check('activity: never a skipped or abstract class', all(w.split('|')[1] not in ('Win32_Skip', 'CIM_Process') for w in wl))
        busy = pg.evaluate("actPick().find(b => b.c.n === 'Win32_Process') ? 'Win32_Process' : actPick()[0].c.n")
        key = pg.evaluate("actKey(actPick().find(b => b.c.n === %r))" % busy)
        seq.append(ok({'since': 2, 'watching': 3, 'rates': {key: {'c': 2, 'd': 1, 'm': 4}}, 'refused': {},
                       'schema': [{'ns': 'root\\cimv2', 't': 'created', 'class': 'Win32_Brand_New'}]}))
        until(pg, "(n) => M.blds.find(b => b.c.n === n).glow > 0", 'activity: a building with news glows', arg=busy)
        check('activity: the glow is amber, not the red of heavy load', pg.evaluate("(n => { const b = M.blds.find(b => b.c.n === n); return b.glow > 0 && b.heat < 50; })", busy))
        check('activity: people walk, at most 8 at once, on an aria-hidden layer', pg.evaluate("document.querySelectorAll('#life .walker').length") <= 8 and pg.get_attribute('#life', 'aria-hidden') == 'true')
        check('activity: a new class is said in the live region', 'New building in root\\cimv2: Win32_Brand_New' in pg.text_content('#liveSay'))
        check('activity: a site marker names it', 'New: Win32_Brand_New' in pg.evaluate("document.querySelector('#life .site')?.textContent || ''"))
        until(pg, "(n) => !M.blds.find(b => b.c.n === n).glow", 'activity: the glow fades', arg=busy, timeout=6000)
        # a refused class is not asked again; a busy class's many events are still one number
        seq.append(ok({'since': 2, 'watching': 3, 'rates': {}, 'schema': [], 'refused': {key: 'skipped'}}))
        pg.wait_for_timeout(700)
        check('activity: a refused class is not asked again', all(key not in r['q'].get('watch', '').replace('%7C', '|').split(',') for r in h.reqs[-4:] if r['k'] == 'activity'))
        # the open building is not asked for (it has its own events), and moving the map asks for nothing
        pg.evaluate("moving = true"); pg.wait_for_timeout(100); n = h.count('activity'); pg.wait_for_timeout(600)
        check('activity: nothing asked while the map moves', h.count('activity') == n)
        pg.evaluate("moving = false")
        # Life off: no people, no sites; reduced motion: glow only
        pg.click('#tLife'); pg.wait_for_timeout(100)
        check('activity: Life off clears the layer', pg.evaluate("document.querySelector('#life').children.length") == 0 and pg.get_attribute('#tLife', 'aria-pressed') == 'false')
        seq.append(ok({'since': 2, 'watching': 3, 'rates': {key: {'c': 3, 'd': 0, 'm': 0}}, 'schema': [], 'refused': {}}))
        pg.wait_for_timeout(700)
        check('activity: Life off draws no people', pg.evaluate("document.querySelector('#life').children.length") == 0 and pg.evaluate("M.blds.find(b => actKey(b) === %r).glow" % key) > 0)
        # --- on a live host: a class that appears is read from the host and built, a namespace that appears is a new town, a count that
        # grows after arrivals adds floors under a crane ---
        pg.close()   # the page of the section above polls the same reply list
        K = 'root\\cimv2|'
        seq = []
        def activity():
            return seq.pop(0) if seq else ok({'since': 2, 'watching': 3, 'rates': {}, 'schema': [], 'spaces': [], 'refused': {}})
        counts = {'Win32_Process': 150}
        DEMO_NS = {'name': 'root\\Demo', 'classes': [cls('Demo_Base', a=True)] + [cls('Demo_Thing%d' % k, 'Demo_Base', c=2 + k) for k in range(8)]}
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'count-route', 'traffic', 'activity'])), 'traffic': perf(5, 1.5), 'Win32_Process': procs, 'activity': activity,
                               'count:Win32_Process': lambda: ok({'c': counts['Win32_Process'], 'cx': False}), 'classes:root\\Demo': ok(DEMO_NS)})
        until(pg, live_ok, 'live: loaded')
        pg.evaluate('TRAFFIC_MS = 150'); pg.click('#tTraffic'); pg.wait_for_timeout(500)
        asked = [r['q'] for r in h.reqs if r['k'] == 'activity']
        check('live: the page asks for namespace events too', asked and asked[0].get('spaces') == '1')
        # a class appears: the host's class list has it now
        h.r['classes:root\\cimv2'] = ok(dict(CIMV2, classes=CIMV2['classes'] + [cls('Win32_Brand_New', 'CIM_LogicalElement')]))
        h.r['count:Win32_Brand_New'] = ok({'c': 7, 'cx': False})
        n0, nc = pg.evaluate('M.blds.length'), h.count('classes:root\\cimv2')
        seq.append(ok({'since': 2, 'watching': 3, 'rates': {}, 'refused': {}, 'schema': [{'ns': 'root\\cimv2', 't': 'created', 'class': 'Win32_Brand_New'}], 'spaces': []}))
        until(pg, "(n) => M.blds.length === n + 1 && M.by.has('root\\\\cimv2|Win32_Brand_New')", 'live: a class that appears is built', arg=n0)
        check('live: the class list was read again for it', h.count('classes:root\\cimv2') == nc + 1)
        until(pg, "() => { const b = M.by.get('root\\\\cimv2|Win32_Brand_New'); return b && !b.rising && b.h === b.fl * FL; }", 'live: it rises to its height', timeout=8000)
        until(pg, "() => M.by.get('root\\\\cimv2|Win32_Brand_New').c.c === 7", 'live: the new building is counted like any other', timeout=8000)
        # a namespace appears: a town, from the host's class list for it
        nt = pg.evaluate('M.towns.length')
        seq.append(ok({'since': 2, 'watching': 3, 'rates': {}, 'refused': {}, 'schema': [], 'spaces': [{'ns': 'root\\Demo', 't': 'created'}]}))
        until(pg, "(n) => M.towns.length === n + 1", 'live: a namespace that appears is a new town', arg=nt)
        check('live: the town is of the right namespace and has its buildings', pg.evaluate("M.towns.at(-1).ns.name") == 'root\\Demo' and pg.evaluate("M.blds.filter(b => b.d.ns.name === 'root\\\\Demo').length") == 9)
        # arrivals, then a bigger count: the tower grows a floor at a time under a crane
        key = pg.evaluate("actKey(M.blds.find(b => b.c.n === 'Win32_Process'))")
        pg.evaluate("M.blds.find(b => b.c.n === 'Win32_Process').c.c = 150")
        fl0 = pg.evaluate("M.blds.find(b => b.c.n === 'Win32_Process').fl")
        counts['Win32_Process'] = 20000
        seq.append(ok({'since': 2, 'watching': 3, 'rates': {key: {'c': 4, 'd': 0, 'm': 0}}, 'schema': [], 'spaces': [], 'refused': {}}))
        until(pg, "(f) => { const b = M.blds.find(b => b.c.n === 'Win32_Process'); return b.fl > f && !b.rising; }", 'live: a bigger count adds floors', arg=fl0, timeout=8000)
        check('live: the floors were said', 'gained' in pg.text_content('#liveSay'))

        # a host without the capability is never asked
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'traffic'])), 'traffic': perf(5, 1.5), 'Win32_Process': procs})
        until(pg, live_ok, 'activity: no capability: loaded')
        pg.evaluate('TRAFFIC_MS = 150'); pg.click('#tTraffic'); pg.wait_for_timeout(700)
        check('activity: no capability, no request, no Life button', h.count('activity') == 0 and not pg.is_visible('#tLife'))

        # loads on apartments, matched by pid, updated in place from data-load
        many = ok({'c': 45, 'cx': False, 'i': [{'Handle': str(k), 'Name': 'proc%02d.exe' % k, 'ProcessId': 100 + k} for k in range(45)]})
        pf = lambda *tops: ok({'perf': {'Win32_Process': {'metric': 'CPU %', 'load': 60, 'top': [{'name': 'proc%02d.exe' % (k - 100), 'pid': k, 'value': v} for k, v in tops]}}})
        pg, h = new(overrides={'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'traffic'])), 'traffic': pf((107, 42.5)), 'Win32_Process': many})
        until(pg, live_ok, 'apartment traffic: loaded')
        pg.evaluate('TRAFFIC_MS = 150'); pg.click('#tTraffic')
        enter(pg, 'Win32_Process')
        until(pg, "() => document.querySelectorAll('#interior .apt').length === 45", 'apartment traffic: 45 processes as 15 floors of 3')
        until(pg, "() => document.querySelector('#interior .apt[data-r=\"7\"]')?.dataset.load === '42.5%'", 'apartment traffic: load matched by pid shows on its apartment')
        check('apartment traffic: hot above 20%, and only that one', pg.locator('#interior .apt.hot').count() == 1 and pg.get_attribute('#interior .apt.hot', 'data-r') == '7')
        pg.evaluate("document.querySelector('#interior .apt[data-r=\"7\"]').__same = 1")
        h.r['traffic'] = pf((107, 11.2), (109, 77.0))
        until(pg, "() => document.querySelector('#interior .apt[data-r=\"9\"]')?.dataset.load === '77%'", 'apartment traffic: a new load appears on its apartment')
        check('apartment traffic: updated in place, hot follows the load', pg.evaluate("document.querySelector('#interior .apt[data-r=\"7\"]').__same") == 1 and pg.get_attribute('#interior .apt[data-r="7"]', 'data-load') == '11.2%'
              and pg.get_attribute('#interior .apt.hot', 'data-r') == '9' and pg.locator('#interior .apt.hot').count() == 1)
        h.r['traffic'] = pf((109, 77.0))
        until(pg, "() => !document.querySelector('#interior .apt[data-r=\"7\"]').hasAttribute('data-load')", 'apartment traffic: a resident that goes quiet loses its pill')

        # --- live ConfigMgr city: a host that lists root\SMS namespaces fills the ConfigMgr tab, same contract ---
        SITE = 'root\\SMS\\site_TST'
        key = lambda n: [{'n': n, 't': 'String', 'k': True}, {'n': 'Name', 't': 'String', 'k': False}]
        CMSITE = {'name': SITE, 'classes': [
            cls('SMS_BaseClass', a=True), cls('SMS_Resource', 'SMS_BaseClass', a=True),
            cls('SMS_R_System', 'SMS_Resource', p=key('ResourceID')), cls('SMS_Collection', 'SMS_BaseClass', p=key('CollectionID')),
            cls('SMS_FullCollectionMembership', 'SMS_BaseClass'), cls('SMS_Application', 'SMS_BaseClass'), cls('SMS_SoftwareUpdate', 'SMS_BaseClass'),
            cls('SMS_DeploymentSummary', 'SMS_BaseClass'), cls('SMS_StatusMessage', 'SMS_BaseClass'), cls('SMS_Secret', 'SMS_BaseClass'),
            dict(cls('SMS_AppRelation'), **{'as': True})]}   # an association: a class the host serves, but underground, not a building
        CMNS = dict(NAMESPACES, capabilities=['counts', 'count-route'], namespaces=[{'name': 'root\\SMS'}, {'name': SITE}])
        CM = {'namespaces': ok(CMNS), 'classes:root\\SMS': ok({'name': 'root\\SMS', 'classes': [cls('SMS_ProviderLocation')]}), 'classes:' + SITE: ok(CMSITE),
              'count:SMS_R_System': ok({'c': 40, 'cx': False}),
              'SMS_Collection': ok({'c': 2, 'cx': False, 'i': [{'CollectionID': 'SMS00001', 'Name': 'All Systems'}, {'CollectionID': 'LAB00014', 'Name': 'Pilot ' + XSS}]}),
              'SMS_Application': ok({'c': 0, 'cx': False, 'i': []}),
              'SMS_StatusMessage': problem('skipped', 422, 'On the skip list'), 'SMS_Secret': problem('denied', 403, 'Access denied')}
        cm_tab = "document.querySelector('[data-tab=configmgr]').getAttribute('aria-current') === 'page'"
        pg, h = new(overrides=CM, hold={'classes:' + SITE})
        until(pg, "document.querySelector('#stage')?.innerText.includes('root\\\\SMS\\\\site_TST')", 'configmgr: loading checklist lists the site namespace')
        check('configmgr: opens on the ConfigMgr tab', pg.evaluate(cm_tab) and pg.evaluate('location.hash') == '#configmgr')
        check('configmgr: no sample city while loading', pg.is_visible('#stage') and pg.evaluate("!M || !M.painted") and chip(pg) == 'Loading TESTPC… (1 of 2)')
        pg.click('[data-tab=windows]'); pg.wait_for_timeout(300)
        check('configmgr: Windows tab keeps its sample', chip(pg) == 'Sample data' and pg.is_hidden('#stage') and pg.evaluate("M.painted > 0 && !D.live"))
        pg.click('[data-tab=configmgr]'); pg.wait_for_timeout(200)
        check('configmgr: back on its tab, still loading', pg.is_visible('#stage'))
        h.release('classes:' + SITE)
        until(pg, live_ok, 'configmgr: chip reads Live: TESTPC')
        check('configmgr: loaded count', pg.text_content('#liveNs') == 'Loaded 2 of 2')
        check('configmgr: only the listed namespaces asked for', sorted({r['k'] for r in h.reqs if r['k'].startswith('classes:')}) == ['classes:root\\SMS', 'classes:' + SITE])
        hoods = pg.evaluate("M.districts.filter(d => /site_TST$/.test(d.ns.name)).map(d => d.name)")
        check('configmgr: same neighborhoods as the learn tab', all(n in hoods for n in ['Collection Square', 'Device Heights', 'App Quarter', 'Update Docks', 'Deployment Exchange']))
        check('configmgr: the town board and the town list count every class the host serves, associations too',
              pg.evaluate("M.towns.find(t => /site_TST$/.test(t.ns.name)).count") == 10 and 'root\\SMS\\site_TST · 11 classes' in pg.text_content('#signs')
              and 'root\\SMS\\site_TST · 11' in text(pg, '#sideBody'))
        # Real site class names (a lab site): each feature area gets its own, and Site Hall keeps site administration.
        want = {'SMS_GH_System_DISK': 'Inventory Archive', 'SMS_GEH_System_DISK': 'Inventory Archive', 'SMS_G_System_DISK': 'Device Heights', 'SMS_CombinedUserResources': 'Device Heights',
                'SMS_AntimalwareSettings': 'Defender Watch', 'SMS_CM_RES_COLL_SMS00001': 'Collection Square', 'SMS_SUMDeploymentStatus': 'Update Docks', 'SMS_UpdateComplianceStatus': 'Update Docks',
                'SMS_AppDeploymentStatus': 'App Quarter', 'SMS_ImageInformation': 'Task Sequence Rail Yard', 'SMS_DPStatusInfo': 'Package Wharf', 'SMS_ClientAdvertisementStatus': 'Deployment Exchange',
                'SMS_ApplicationAssignment': 'Deployment Exchange', 'SMS_StatusMessage': 'Status Tower', 'SMS_CM_UpdatePackages': 'Status Tower', 'SMS_ClientSettings': 'Agent Depot',
                'SMS_HardwareInventoryAgentConfig': 'Agent Depot', 'SMS_DCMDeploymentCompliantStatus': 'Compliance Court', 'SMS_VpnConnectionSettings': 'Compliance Court', 'SMS_AAD_Tenant': 'Cloud Gate',
                'SMS_MeteredProductRule': 'Asset Ledger', 'SMS_AdminRole': 'Security Gate', 'SMS_SCI_SiteDefinition': 'Site Hall', 'SMS_Boundary': 'Site Hall', 'SMS_Site': 'Site Hall',
                'SMS_CIAssignmentBaseClass': 'Civic Center',
                # review of what Site Hall held on the real site (122 of 1,257): indications and error objects are not site administration,
                # SMS_SCI_SiteAssignment is site control (not a deployment), and the cloud settings classes are not compliance settings
                'CIM_Indication': 'Radio Tower Quarter', 'CIM_InstCreation': 'Radio Tower Quarter', 'CIM_ClassModification': 'Radio Tower Quarter', 'SMS_InstanceChangeNotification': 'Radio Tower Quarter',
                'CIM_Error': 'Status Tower', 'MSFT_WmiError': 'Status Tower', 'MSFT_ExtendedStatus': 'Status Tower', 'SMS_ExtendedStatus': 'Status Tower',
                'SMS_SCI_SiteAssignment': 'Site Hall', 'SMS_AAD_Discovery_Settings': 'Cloud Gate', 'SMS_CoManagementSettings': 'Cloud Gate', 'SMS_M365ASettings': 'Cloud Gate',
                'SMS_MigrationJob': 'Site Hall', 'SMS_ADForest': 'Site Hall', 'SMS_ST_NonRecurring': 'Site Hall', 'SMS_ConsoleUsageData': 'Site Hall'}
        got = pg.evaluate("ns => Object.fromEntries(ns.map(n => [n, AREAS.find(([re]) => re.test(n))[1]]))", list(want))
        check('configmgr: real site class names land in their feature area', got == want)
        check('configmgr: the indication classes make a radio quarter (a mast), site administration does not',
              pg.evaluate("estatesOf({ name: 'root\\\\SMS\\\\site_TST' }, [{ n: 'CIM_InstCreation' }, { n: 'SMS_Site' }]).map(e => [e.name, e.radio])") == [['Radio Tower Quarter', True], ['Site Hall', False]])
        # the town board counts every class the host serves; the neighborhoods count buildings; the list closes the gap with an Underground row
        board = pg.evaluate("""(() => { const li = [...document.querySelectorAll('#side .towns > li')].find(l => l.innerText.includes('site_TST')), sum = [...li.querySelectorAll('.estates li')].map(x => +x.lastElementChild.textContent.replace(/,/g, ''));
            return [sum.reduce((a, b) => a + b, 0), +li.querySelector('.row .mono').textContent.split('\u00b7')[1].replace(/,/g, ''), li.querySelector('.estates li:last-child').innerText]; })()""")
        check('configmgr: neighborhoods plus the Underground row add up to the town board', board[0] == board[1] == 11 and board[2].startswith('Underground (associations)') and board[2].strip().endswith('1'))
        check('configmgr: the welcome sheet says the city shows what the account may see, and no more than that for an account with a role',
              'You see what this account’s role, security scopes, and collections allow.' in text(pg, '#sideBody') and 'probably has no role' not in text(pg, '#sideBody'))
        check('configmgr: welcome sheet offers SMS_Collection', pg.text_content('#sideTitle') == 'This is TESTPC, right now.' and pg.text_content('#side [data-act=visit]') == 'Visit SMS_Collection')
        check('configmgr: unvisited buildings pale at unknown height', pg.evaluate("(() => { const b = M.blds.find(b => b.c.n === 'SMS_SoftwareUpdate'); return b.unk && b.fl === 3; })()"))
        check('configmgr: Traffic unavailable without the capability', pg.get_attribute('#tTraffic', 'aria-disabled') == 'true')
        until(pg, "() => { const b = M.blds.find(b => b.c.n === 'SMS_R_System'); return b.c.c === 40 && !b.unk && b.fl > 3; }", 'configmgr: background count grows SMS_R_System')
        check('configmgr: abstract classes not counted', h.count('count:SMS_BaseClass') == 0)
        pg.click('#side [data-act=visit]')
        until(pg, interior_has, 'configmgr: residents of SMS_Collection', arg='All Systems')
        check('configmgr: resident names render as text', pg.locator('#interior img').count() == 0 and pg.evaluate('window.__xss') is None)
        for name, copy in (('SMS_StatusMessage', 'This building isn’t read live: reading it is slow or has side effects.'),
                           ('SMS_Secret', 'Access denied. Use an account that has a role in Configuration Manager with read access to this site.'),
                           ('SMS_Application', 'Vacant: 0 residents in this site that this account can see.')):
            enter(pg, name)
            until(pg, interior_has, f'configmgr: {name} renders its copy', arg=copy)
        pg.click('#inBack'); pg.click('#tData')
        check('configmgr: Data dialog is live', pg.evaluate("document.querySelector('#dataDlg').classList.contains('live')"))
        pg.click('#closeDlg')
        pg.reload(); until(pg, "() => " + cm_tab + " && " + live_ok, 'configmgr: reload comes back live on the ConfigMgr tab')
        pg.click('#tData'); pg.click('#resetSample'); pg.wait_for_timeout(300)
        check('configmgr: Leave live mode confirms, then shows the sample site', pg.dialogs[-1:] == ['This leaves live mode for TESTPC. Continue?'] and chip(pg) == 'Sample data'
              and pg.evaluate(cm_tab) and pg.evaluate("M.blds.some(b => b.d.ns.name === 'root\\\\SMS\\\\site_PS1')"))
        # A host that says this account has no role in the site (siteRole: false): the city loads, and the welcome sheet says why it is empty.
        pg, h = new(overrides=dict(CM, namespaces=ok(dict(CMNS, siteRole=False))))
        until(pg, live_ok, 'no role: the site still loads live')
        check('no role: the welcome sheet says the account probably has no role, and what to do',
              'This account probably has no role in Configuration Manager.' in text(pg, '#sideBody') and 'SMS Admins group on TESTPC' in text(pg, '#sideBody')
              and 'most buildings will be empty' in text(pg, '#sideBody') and 'SMS_AdminRole' in text(pg, '#sideBody')
              and pg.locator('#side [role=note]').count() == 1)
        pg.click('[data-tab=windows]'); pg.wait_for_timeout(300)
        check('no role: nothing about roles on the Windows sample', 'role' not in text(pg, '#sideBody'))
        # A host that lists both kinds fills both cities; traffic keyed <namespace>|<class> tints the ConfigMgr city.
        BOTH = dict(CM, namespaces=ok(dict(CMNS, capabilities=['counts', 'traffic'], namespaces=[{'name': 'root\\cimv2'}, {'name': SITE}])),
                    traffic=ok({'perf': {SITE + '|SMS_DeploymentSummary': {'metric': 'Deployments in progress or failing %', 'load': 80, 'top': []}}}))
        pg, h = new(overrides=BOTH)
        until(pg, live_ok, 'both cities: loaded')
        check('both cities: opens on Windows CIM, live', pg.evaluate("tab === 'windows' && D.live && M.blds.some(b => b.c.n === 'Win32_Process')"))
        check('no client: no root\\ccm town and nothing said about it', pg.evaluate("!M.towns.some(t => /ccm/i.test(t.ns.name))") and 'ccm' not in text(pg, 'body').lower())
        pg.click('[data-tab=configmgr]'); pg.wait_for_timeout(300)
        check('both cities: ConfigMgr tab is live too', chip(pg) == 'Live: TESTPC' and pg.evaluate("D.live && D.namespaces.length === 1 && M.blds.some(b => b.c.n === 'SMS_Collection')"))
        pg.evaluate('TRAFFIC_MS = 150'); pg.click('#tTraffic')
        until(pg, "() => M.blds.find(b => b.c.n === 'SMS_DeploymentSummary').heat === 80", 'both cities: <namespace>|<class> traffic tints the ConfigMgr building')
        pg.click('#tTraffic')
        enter(pg, 'SMS_Collection')
        until(pg, interior_has, 'both cities: ConfigMgr residents', arg='All Systems')
        pg.click('#inBack'); pg.click('[data-tab=windows]'); pg.wait_for_timeout(300)
        enter(pg, 'Win32_Service')
        until(pg, interior_has, 'both cities: Windows residents', arg='WinRM')

        # --- a resident's full properties, more pages, rides between residents, ConfigMgr traffic; each needs its capability ---
        P = lambda *ps: [{'n': n.rstrip('!'), 't': t, 'k': n.endswith('!')} for n, t in (x.split(':') for x in ps)]
        SITE8 = {'name': SITE, 'classes': [
            cls('SMS_BaseClass', a=True, p=[]),
            # ResourceID has several sole-key classes on a real site; the one named after it (SMS_Resource) must own it.
            cls('SMS_MachineSettings', p=P('ResourceID!:UInt32')),
            cls('SMS_CollectionMember', 'SMS_BaseClass', a=True, p=P('ResourceID!:UInt32')),
            *[cls('SMS_CM_RES_COLL_' + x, 'SMS_CollectionMember', p=P('ResourceID!:UInt32')) for x in 'ABCD'],
            cls('SMS_Resource', 'SMS_BaseClass', a=True, p=P('ResourceId!:UInt32')),
            cls('SMS_R_User', 'SMS_Resource', p=P('ResourceId!:UInt32', 'Name:String')), cls('SMS_R_System', 'SMS_Resource', p=P('ResourceId!:UInt32', 'Name:String')),
            cls('SMS_Collection', 'SMS_BaseClass', p=P('CollectionID!:String', 'Name:String', 'LimitToCollectionID:String', 'CollectionRules:InstanceArray')),
            cls('SMS_FullCollectionMembership', 'SMS_BaseClass', p=P('CollectionID!:String', 'Name:String', 'ResourceID!:UInt32')),
            cls('SMS_CIAssignmentBaseClass', 'SMS_BaseClass', a=True, p=P('AssignmentID!:SInt32', 'AssignmentName:String', 'TargetCollectionID:String')),
            cls('SMS_ApplicationAssignment', 'SMS_CIAssignmentBaseClass', p=P('AssignmentID!:SInt32', 'AssignmentName:String', 'TargetCollectionID:String')),
            cls('SMS_Program', 'SMS_BaseClass', p=P('PackageID!:String', 'ProgramName!:String')),
            cls('SMS_CIRelation', 'SMS_BaseClass', p=P('FromCIID!:UInt32', 'ToCIID!:UInt32')),
            cls('SMS_Big', 'SMS_BaseClass', p=P('InsStrIndex!:UInt32', 'RecordID!:UInt64', 'InsStrValue:String', 'Size:UInt64', 'OwnerID:UInt64', 'Count:UInt32')),
            cls('SMS_Long', 'SMS_BaseClass', p=P('ObjectId!:String', 'Size:UInt64')),
            cls('SMS_Short', 'SMS_BaseClass', p=P('FromCIID!:UInt32', 'ToCIID!:UInt32')),
            cls('SMS_Advertisement', 'SMS_BaseClass', p=P('AdvertisementID!:String', 'AdvertisementName:String')),
            cls('SMS_Application', 'SMS_BaseClass', p=P('CI_ID!:UInt32', 'LocalizedDisplayName:String', 'SDMPackageXML:String')),
            cls('SMS_SoftwareUpdate', 'SMS_BaseClass', p=P('CI_ID!:UInt32', 'LocalizedDisplayName:String'))]}
        rel = lambda a, b: [{'FromCIID': k, 'ToCIID': 7} for k in range(a, b)]
        CAPS8 = ['counts', 'instance', 'paging', 'filter', 'traffic']
        NS8 = lambda caps: ok(dict(NAMESPACES, capabilities=caps, namespaces=[{'name': SITE}]))
        dev = {'ResourceId': 16777219, 'Name': 'PC0001'}
        CM8 = {'namespaces': NS8(CAPS8), 'classes:' + SITE: ok(SITE8),
               'SMS_Collection': ok({'c': 2, 'cx': False, 'i': [{'CollectionID': 'SMS00001', 'Name': 'All Systems'}, {'CollectionID': 'LAB00014', 'Name': 'Pilot ' + XSS, 'LimitToCollectionID': 'SMS00001'}]}),
               'instance:SMS_Collection': ok({'i': {'CollectionID': 'SMS00001', 'Name': 'All Systems', 'CollectionRules': 'SMS_CollectionRuleQuery{RuleName=All Systems; QueryID=1}'}}),
               'instance:SMS_Collection:LAB00014': ok({'i': {'CollectionID': 'LAB00014', 'Name': 'Pilot ' + XSS, 'LimitToCollectionID': 'SMS00001'}}),
               'SMS_Application': ok({'c': 1, 'cx': False, 'i': [{'CI_ID': 16782546, 'LocalizedDisplayName': 'Chrome'}]}),
               'instance:SMS_Application': ok({'i': {'CI_ID': 16782546, 'LocalizedDisplayName': 'Chrome', 'SDMPackageXML': XSS + '<AppMgmtDigest>' + 'x' * 5000}}),
               'SMS_Program': ok({'c': 2, 'cx': False, 'i': [{'PackageID': 'LAB00001', 'ProgramName': 'Install'}, {'PackageID': 'LAB00001', 'ProgramName': 'Uninstall'}]}),
               'instance:SMS_Program': problem('denied', 403, 'Access denied'),
               'SMS_CIRelation': ok({'c': 450, 'cx': False, 'i': rel(0, 200)}), 'SMS_CIRelation+200': ok({'c': 450, 'cx': False, 'i': rel(200, 400)}),
               'SMS_CIRelation+400': ok({'c': 450, 'cx': False, 'i': rel(400, 450)}),
               'where:SMS_FullCollectionMembership:CollectionID=SMS00001': ok({'c': 2, 'cx': False, 'i': [
                   {'CollectionID': 'SMS00001', 'Name': 'PC0001', 'ResourceID': 16777219}, {'CollectionID': 'SMS00001', 'Name': 'PC0002', 'ResourceID': 2097152001}]}),
               'where:SMS_R_User:ResourceId=16777219': ok({'c': 0, 'cx': False, 'i': []}), 'where:SMS_R_System:ResourceId=16777219': ok({'c': 1, 'cx': False, 'i': [dev]}),
               'SMS_R_System': ok({'c': 3, 'cx': False, 'i': [dev, {'ResourceId': 16777220, 'Name': 'PC0003'}, {'ResourceId': 2097152001, 'Name': 'PC0002'}]}),
               'instance:SMS_R_System': ok({'i': dev}),
               'SMS_ApplicationAssignment': ok({'c': 1, 'cx': False, 'i': [{'AssignmentID': 16777341, 'AssignmentName': 'Chrome_Install', 'TargetCollectionID': 'LAB00014'}]}),
               'instance:SMS_ApplicationAssignment': ok({'i': {}}),
               'where:SMS_Collection:CollectionID=LAB00014': ok({'c': 1, 'cx': False, 'i': [{'CollectionID': 'LAB00014', 'Name': 'Pilot ' + XSS}]}),
               'where:SMS_Collection:CollectionID=SMS00001': problem('denied', 403, 'Access denied'),
               'traffic': ok({'perf': {SITE + '|SMS_SoftwareUpdate': {'metric': 'Devices missing deployed updates %', 'load': 62, 'top': [{'name': 'KB5000001', 'value': 62}]}}})}
        floors = lambda: pg.evaluate("[...document.querySelectorAll('#interior .tower [data-r]:not(.lobby)')].sort((a, b) => a.dataset.r - b.dataset.r).map(n => (n.querySelector('b') || n).textContent)")   # residents in list order, floors or apartments
        title = lambda: pg.text_content('#inTitle')
        info = lambda: text(pg, '#interior .in-info')
        pg, h = new(overrides=CM8, hold={'instance:SMS_Collection'})
        until(pg, live_ok, 'resident: loaded')
        check('rides: the class named after an ID owns it (ResourceID -> SMS_Resource)', pg.evaluate("[...M.owners.values()][0].get('RESOURCEID').c.n") == 'SMS_Resource')
        enter(pg, 'SMS_Collection'); until(pg, interior_has, 'resident: collections listed', arg='All Systems')
        check('resident: nothing asked for until one is opened', h.count('instance:SMS_Collection') == 0)
        pg.click('#interior [data-r="0"]')
        until(pg, "() => document.querySelector('#interior .in-info').innerText.includes('Loading every property…')", 'resident: says it is loading every property')
        check('resident: asked for by key', [r['q'].get('key.CollectionID') for r in h.reqs if r['k'].startswith('instance:SMS_Collection')] == ['SMS00001'])
        h.release('instance:SMS_Collection')
        until(pg, "() => document.querySelector('#interior .in-info').innerText.includes('SMS_CollectionRuleQuery{RuleName=All Systems; QueryID=1}')", 'resident: lazy property fills in when opened')
        check('resident: the loading note is gone', 'Loading every property' not in info())
        props = lambda: pg.evaluate("[...document.querySelectorAll('#interior .in-info .dirtab tbody td:first-child')].map(n => n.textContent.replace(/^\\W+/, ''))")
        check('resident: key property first, the rest by name', props() == ['CollectionID', 'CollectionRules', 'Name'])
        pg.click('#interior [data-r="1"]'); pg.wait_for_timeout(200)
        check('resident: the same order whatever order the host sent', props() == ['CollectionID', 'LimitToCollectionID', 'Name'])
        pg.click('#interior [data-r="0"]'); pg.wait_for_timeout(200)
        pg.click('#interior [data-r="1"]'); pg.wait_for_timeout(200); pg.click('#interior [data-r="0"]'); pg.wait_for_timeout(200)
        check('resident: one request per resident per visit', len([r for r in h.reqs if r['k'] == 'instance:SMS_Collection' and r['q'].get('key.CollectionID') == 'SMS00001']) == 1
              and 'SMS_CollectionRuleQuery' in info())
        enter(pg, 'SMS_Application'); until(pg, interior_has, 'resident: applications listed', arg='Chrome'); pg.click('#interior [data-r="0"]')
        until(pg, "() => !!document.querySelector('#interior .long')", 'resident: a long value gets its own scrolling box')
        check('resident: the long value is whole, typed key sent, rendered as text', len(pg.text_content('#interior .long')) > 5000 and h.reqs[-1]['q'].get('key.CI_ID') == '16782546'
              and pg.locator('#interior img').count() == 0 and pg.evaluate('window.__xss') is None and pg.get_attribute('#interior .long', 'tabindex') == '0')
        enter(pg, 'SMS_Program'); until(pg, interior_has, 'program: residents listed', arg='Install')
        check('program: residents are labelled PackageID / ProgramName', floors() == ['LAB00001 / Install', 'LAB00001 / Uninstall'])
        pg.click('#interior [data-r="1"]')
        until(pg, "() => document.querySelector('#interior .in-info').innerText.includes('Couldn’t load every property: Access denied. Use an account that has a role in Configuration Manager with read access to this site. These are the ones the list returned.')", 'resident: a failed read says so and keeps the list values')
        check('resident: both keys sent', {k: v for k, v in h.reqs[-1]['q'].items() if k.startswith('key.')} == {'key.PackageID': 'LAB00001', 'key.ProgramName': 'Uninstall'} and 'Uninstall' in info())

        # paging
        pg.evaluate('POLL = 150')
        enter(pg, 'SMS_CIRelation'); until(pg, interior_has, 'paging: first page', arg='Showing 200 of 450 residents')
        check('paging: residents with two keys and no name are told apart', floors()[:2] == ['0 / 7', '1 / 7'])
        pg.click('#interior [data-more]')
        until(pg, interior_has, 'paging: the next page is added', arg='Showing 400 of 450 residents')
        check('paging: asked with skip=200', h.count('SMS_CIRelation+200') == 1 and len(floors()) == 400)
        pg.wait_for_timeout(600)
        check('paging: a re-read keeps the pages already shown', h.count('SMS_CIRelation') > 1 and len(floors()) == 400)
        check('paging: 400 residents are still 20 floors, of 20', pg.locator('#interior .floor.stack').count() == 20 and pg.locator('#interior .apt').count() == 400)
        pg.click('#interior .apt[data-r="3"]'); pg.wait_for_timeout(200)
        pg.click('#interior [data-more]')
        until(pg, "() => document.querySelectorAll('#interior .tower [data-r]:not(.lobby)').length === 450", 'paging: the last page')
        check('paging: 450 residents regroup into 20 floors of 23, and the picked resident stays picked',
              pg.locator('#interior .floor.stack').count() == 20 and pg.locator('#interior .apt[aria-current=true]').count() == 1 and pg.get_attribute('#interior .apt[aria-current=true]', 'data-r') == '3'
              and 'Resident in apartment 447' in text(pg, '#interior .in-info'))
        check('paging: nothing more to ask for', pg.locator('#interior [data-more]').count() == 0 and h.count('SMS_CIRelation+400') == 1)
        pg.evaluate('POLL = 5000')

        # 64-bit IDs arrive as text (a JSON number above 2^53 would round: these four differ only in the last digits)
        big = lambda a, b: [{'RecordID': str(72057594038579605 + k), 'InsStrIndex': 0} for k in range(a, b)]
        h.r.update({'SMS_Big': ok({'c': 400, 'cx': True, 'i': big(0, 200)}), 'SMS_Big+200': ok({'c': 400, 'cx': True, 'i': big(200, 400)}),
                    'instance:SMS_Big': ok({'i': {'RecordID': '72057594038579606', 'InsStrIndex': 0, 'InsStrValue': 'x', 'Size': '999033606144', 'OwnerID': '72057594038579606', 'Count': 1234567}}),
                    'SMS_Long': ok({'c': 1, 'cx': False, 'i': [{'ObjectId': 'k' * 300}]}), 'instance:SMS_Long': ok({'i': {'ObjectId': 'k' * 300, 'Size': '5'}}),
                    'SMS_Short': ok({'c': 400, 'cx': True, 'i': rel(0, 200)}), 'SMS_Short+200': ok({'c': 400, 'cx': True, 'i': rel(200, 250)}),
                    'SMS_Short+250': problem('denied', 403, 'Access denied')})
        enter(pg, 'SMS_Big'); until(pg, interior_has, '64-bit: first page', arg='Showing 200 of 400+ residents')
        check('64-bit: every resident keeps its own exact ID', floors()[:3] == ['0 / 72057594038579605', '0 / 72057594038579606', '0 / 72057594038579607'] and len(set(floors())) == 200)
        pg.click('#interior [data-r="1"]'); pg.wait_for_timeout(300)
        check('64-bit: a resident is asked for by its exact key', h.reqs[-1]['q'].get('key.RecordID') == '72057594038579606' and 'InsStrValue' in info())
        check('integers: a quantity is grouped for reading, 64-bit or not; a key and an ID are shown as they are',
              '999,033,606,144' in info() and '1,234,567' in info() and info().count('72057594038579606') >= 2 and '72,057' not in info())
        enter(pg, 'SMS_Long'); until(pg, interior_has, 'long key: listed', arg='kkkk'); pg.click('#interior [data-r="0"]'); pg.wait_for_timeout(300)
        check('long key: a key over 200 characters is sent whole to open its resident', h.reqs[-1]['k'] == 'instance:SMS_Long' and h.reqs[-1]['q'].get('key.ObjectId') == 'k' * 300)
        enter(pg, 'SMS_Big'); pg.wait_for_timeout(300)
        pg.click('#interior [data-more]')
        until(pg, interior_has, 'cap: the last page says only the first N can be shown', arg='Showing 400 of 400+ residents. More live here, but only the first 400 can be shown.')
        check('64-bit: paging drops nobody', len(set(floors())) == 400)
        check('cap: no button that would read nothing', pg.locator('#interior [data-more]').count() == 0 and h.count('SMS_Big+400') == 0)

        # a capped list that ends early, and a refused Show more
        enter(pg, 'SMS_Short'); until(pg, interior_has, 'cap, short: first page', arg='Showing 200 of 400+ residents')
        pg.click('#interior [data-more]'); until(pg, interior_has, 'cap, short: second page', arg='Showing 250 of 400+ residents')
        pg.click('#interior [data-more]')
        until(pg, "() => document.querySelector('#toast').textContent.includes('Couldn’t read more residents: Access denied. Use an account that has a role in Configuration Manager')", 'more: a refused page explains access denied')
        h.r['SMS_Short+250'] = ok({'c': 400, 'cx': True, 'i': []})
        pg.click('#interior [data-more]')
        until(pg, interior_has, 'cap, short: a list that ends before the cap says no more can be shown', arg='Showing 250 of 400+ residents. More live here, but no more can be shown.')

        # a class the host never reads by key, and a resident its key no longer finds
        h.r['instance:SMS_Short'] = problem('skipped', 422, 'This class is never read one resident at a time: that read crashes the SMS Provider.')
        pg.click('#interior [data-r="0"]')
        until(pg, "() => document.querySelector('#interior .in-info').innerText.includes('These are the properties the list returned. This class is never read one resident at a time')", 'resident: a class not read by key shows the list’s properties with a note')
        check('resident: that note is not an error', 'Couldn’t load' not in info())
        h.r['instance:SMS_Short'] = problem('notfound', 404, 'Not found')
        pg.click('#interior [data-r="1"]')
        until(pg, "() => document.querySelector('#interior .in-info').innerText.includes('Couldn’t load every property: this resident wasn’t found by its key. It has left, or this account’s role doesn’t show it. These are the ones the list returned.')", 'resident: a key that finds nobody says so, not that a class is missing')

        # a class the provider lists but never reads by key: no read is sent, and the note is not an error
        h.r['SMS_Advertisement'] = ok({'c': 1, 'cx': False, 'i': [{'AdvertisementID': 'LAB20000', 'AdvertisementName': 'Office'}]})
        enter(pg, 'SMS_Advertisement'); pg.wait_for_timeout(300); pg.click('#interior [data-r="0"]')
        until(pg, "() => document.querySelector('#interior .in-info').innerText.includes('These are the properties the list returned. The provider lists this class but doesn’t read one resident of it.')", 'resident: a class the provider never reads by key says so')
        check('resident: that class is not read by key and the note is not an error', h.count('instance:SMS_Advertisement') == 0 and 'Couldn’t load' not in info())

        # the ride: a collection, by train to its membership residents, on to the device
        enter(pg, 'SMS_Collection'); until(pg, interior_has, 'ride: collections listed', arg='All Systems'); pg.click('#interior [data-r="0"]')
        until(pg, "() => !!document.querySelector('#interior [data-ride]')", 'ride: a resident lists its rides')
        ride = lambda label: pg.click(f'#interior [data-ride] >> text="{label}"')
        check('ride: the train to the link class is offered, by the ID this building owns', 'SMS_FullCollectionMembership by CollectionID' in info() and 'Train line · CollectionID = SMS00001' in info())
        ride('SMS_FullCollectionMembership by CollectionID')
        until(pg, interior_has, 'ride: arrives in the link class with only that collection’s residents', arg='2 residents here with CollectionID = SMS00001, from SMS_Collection All Systems.')
        check('ride: the riders are the member devices', title() == 'SMS_FullCollectionMembership' and floors() == ['PC0001', 'PC0002'])
        check('ride: the host was asked with a property and a value, never a query', h.reqs[-1]['q'] == {'ns': SITE, 'class': 'SMS_FullCollectionMembership', 'prop': 'CollectionID', 'value': 'SMS00001'})
        check('ride: the building itself was not read', h.count('SMS_FullCollectionMembership') == 0)
        pg.click('#interior [data-r="0"]'); until(pg, "() => !!document.querySelector('#interior [data-ride]')", 'ride: a rider lists its rides')
        ride('ResourceID to SMS_Resource')
        until(pg, interior_has, 'ride: on to the device, found among the buildings built from SMS_Resource', arg='1 resident here with ResourceId = 16777219, from SMS_FullCollectionMembership PC0001.')
        check('ride: arrives at SMS_R_System, after looking in SMS_R_User', title() == 'SMS_R_System' and floors() == ['PC0001']
              and [r['k'] for r in h.reqs if r['k'].startswith('where:SMS_R_')] == ['where:SMS_R_User:ResourceId=16777219', 'where:SMS_R_System:ResourceId=16777219'])
        check('ride: the building behind is selected', pg.evaluate("sel && sel.c.n") == 'SMS_R_System')
        pg.click('#interior [data-r="0"]'); pg.wait_for_timeout(200)
        check('ride: the device opens with its properties, its 32-bit ID not grouped', '16777219' in info() and '16,777,219' not in info() and 'Resident on floor 1' in info())
        pg.click('#interior [data-allres]')
        until(pg, "() => document.querySelectorAll('#interior .floor[data-r]:not(.lobby)').length === 3", 'ride: Show all residents reads the whole building')
        # a deployment's TargetCollectionID (inherited from its base class) to its collection
        enter(pg, 'SMS_ApplicationAssignment'); until(pg, interior_has, 'ride: deployments listed', arg='Chrome_Install'); pg.click('#interior [data-r="0"]')
        until(pg, "() => !!document.querySelector('#interior [data-ride]')", 'ride: a deployment lists its rides')
        ride('TargetCollectionID to SMS_Collection')
        until(pg, interior_has, 'ride: a deployment drives to its collection', arg='1 resident here with CollectionID = LAB00014, from SMS_ApplicationAssignment Chrome_Install.')
        check('ride: names along the way render as text', title() == 'SMS_Collection' and pg.locator('#interior img').count() == 0 and pg.evaluate('window.__xss') is None)
        pg.click('#interior [data-r="0"]'); until(pg, "() => !!document.querySelector('#interior [data-ride]')", 'ride: the collection lists its rides')
        ride('LimitToCollectionID to SMS_Collection')
        until(pg, interior_has, 'ride: a refused read says why', arg='Access denied. Use an account that has a role in Configuration Manager with read access to this site.')
        check('ride: and what it was looking for', 'Couldn’t look for residents with CollectionID = SMS00001' in text(pg, '#interior'))
        pg.click('#inBack')
        check('ride: leaving the building ends the ride', pg.evaluate('RIDE') is None)
        # ConfigMgr traffic from a host that serves only the site
        check('site traffic: Traffic is available on the ConfigMgr tab', pg.get_attribute('#tTraffic', 'aria-disabled') is None)
        pg.evaluate('TRAFFIC_MS = 150'); pg.click('#tTraffic')
        until(pg, "() => band(M.blds.find(b => b.c.n === 'SMS_SoftwareUpdate').heat) === 2", 'site traffic: <namespace>|SMS_SoftwareUpdate makes the building glow')
        pg.click('#tTraffic')

        # --- the ConfigMgr client (root\ccm) in the Windows city, its objects riding to their site objects in the ConfigMgr city ---
        SDK, INV = 'root\\ccm\\ClientSDK', 'root\\ccm\\InvAgt'
        APP = {'Id': 'ScopeId_T/Application_1', 'Revision': 3, 'IsMachineTarget': True, 'Name': 'Chrome'}
        UPD = {'UpdateID': '6db7765f-39b2-4e24-b5aa-b05fd3c23f3b', 'ArticleID': '5000001', 'Name': 'KB5000001'}
        CLIENT = dict(CM8, **{
            'namespaces': ok(dict(NAMESPACES, capabilities=['counts', 'filter'], namespaces=[{'name': SDK}, {'name': INV}, {'name': SITE}])),
            'classes:' + SDK: ok({'name': SDK, 'classes': [cls('CCM_Application', p=P('Id!:String', 'Revision!:UInt32', 'IsMachineTarget!:Boolean', 'Name:String')),
                                                           cls('CCM_SoftwareUpdate', p=P('UpdateID!:String', 'ArticleID:String', 'Name:String'))]}),
            'classes:' + INV: ok({'name': INV, 'classes': [cls('InventoryActionStatus', p=P('InventoryActionID!:String'))]}),
            'CCM_Application': ok({'c': 1, 'cx': False, 'i': [APP]}), 'CCM_SoftwareUpdate': ok({'c': 1, 'cx': False, 'i': [UPD]}),
            'InventoryActionStatus': problem('denied', 403, 'Access denied'),
            'where:SMS_Application:CI_UniqueID=ScopeId_T/Application_1/3': ok({'c': 1, 'cx': False, 'i': [{'CI_ID': 16782546, 'LocalizedDisplayName': 'Chrome'}]}),
            'where:SMS_SoftwareUpdate:CI_UniqueID=' + UPD['UpdateID']: problem('denied', 403, 'Access denied')})
        pg, h = new(overrides=CLIENT)
        until(pg, live_ok, 'client: loaded')
        check('client: root\\ccm is in the Windows city, as the port, with the site in the ConfigMgr city',
              pg.evaluate("tab === 'windows' && M.towns.some(t => t.ns.name === 'root\\\\ccm\\\\ClientSDK' && t.kind === 'port') && DATA.configmgr && DATA.configmgr.live"))
        check('client: the inventory agent has its own district name', pg.evaluate("districtName('root\\\\ccm\\\\InvAgt')") == 'Inventory Docks')
        enter(pg, 'InventoryActionStatus')
        until(pg, interior_has, 'client: a building the account can’t read says why', arg='Access denied. Run PowerShell as administrator to see residents here.')
        enter(pg, 'CCM_Application'); until(pg, interior_has, 'client: applications listed', arg='Chrome'); pg.click('#interior [data-r="0"]')
        until(pg, "() => !!document.querySelector('#interior [data-ride]')", 'client: an application lists its ride to the site')
        check('client: the ride is by CI_UniqueID, its Id and Revision', 'CI_UniqueID = ScopeId_T/Application_1/3' in info())
        ride('CI_UniqueID to SMS_Application in the site')
        until(pg, interior_has, 'client: arrives at the site application', arg='1 resident here with CI_UniqueID = ScopeId_T/Application_1/3, from CCM_Application')
        check('client: the ride switched to the ConfigMgr city', pg.evaluate("tab") == 'configmgr' and title() == 'SMS_Application' and floors() == ['Chrome']
              and h.reqs[-1]['q'] == {'ns': SITE, 'class': 'SMS_Application', 'prop': 'CI_UniqueID', 'value': 'ScopeId_T/Application_1/3'})
        pg.click('#inBack'); pg.click('[data-tab=windows]'); pg.wait_for_timeout(300)
        enter(pg, 'CCM_SoftwareUpdate'); until(pg, interior_has, 'client: updates listed', arg='KB5000001'); pg.click('#interior [data-r="0"]')
        until(pg, "() => !!document.querySelector('#interior [data-ride]')", 'client: an update lists its ride to the site')
        ride('CI_UniqueID to SMS_SoftwareUpdate in the site')
        until(pg, interior_has, 'client: a site object the role doesn’t allow says so', arg='Access denied. Use an account that has a role in Configuration Manager with read access to this site.')
        # the client without the site city: no ride, nothing else changes
        pg, h = new(overrides=dict(CLIENT, namespaces=ok(dict(NAMESPACES, capabilities=['counts', 'filter'], namespaces=[{'name': SDK}]))))
        until(pg, live_ok, 'client only: loaded')
        enter(pg, 'CCM_Application'); until(pg, interior_has, 'client only: applications listed', arg='Chrome'); pg.click('#interior [data-r="0"]'); pg.wait_for_timeout(300)
        check('client only: no ride without the site city', pg.locator('#interior [data-ride]').count() == 0)

        # a host without the new capabilities: the page is as it was
        pg, h = new(overrides=dict(CM8, namespaces=NS8(['counts'])))
        until(pg, live_ok, 'no capabilities: loaded')
        enter(pg, 'SMS_Collection'); until(pg, interior_has, 'no capabilities: residents', arg='All Systems'); pg.click('#interior [data-r="0"]'); pg.wait_for_timeout(300)
        check('no capabilities: no full read, no rides', h.count('instance:SMS_Collection') == 0 and pg.locator('#interior [data-ride]').count() == 0 and 'Loading every property' not in info())
        enter(pg, 'SMS_CIRelation'); until(pg, interior_has, 'no capabilities: first page only', arg='Showing 200 of 450 residents')
        check('no capabilities: no Show more button, no extra requests', pg.locator('#interior [data-more]').count() == 0
              and not any('+' in r['k'] or r['k'].startswith(('where:', 'instance:')) for r in h.reqs))
        check('no capabilities: Traffic unavailable', pg.get_attribute('#tTraffic', 'aria-disabled') == 'true')
        # learn mode: the sample has no host to ask
        pg, h = new('/learn/#configmgr', base=BASE)
        pg.wait_for_timeout(400)
        pg.evaluate("openInterior(M.blds.find(b => b.c.n === 'SMS_Collection'), 0)")
        check('learn: sample residents have no rides or Show more', pg.locator('#interior [data-ride], #interior [data-more]').count() == 0 and h.reqs == [])

        # --- desktop app (WebView2): no token, api() goes over chrome.webview {id, path} -> {id, status, body} ---
        replies = {k: {'status': v[0], 'body': v[2]} for k, v in DEFAULT.items() if isinstance(v, tuple) and not isinstance(v[2], str)}
        events_wv = dict(replies, namespaces={'status': 200, 'body': dict(NAMESPACES, capabilities=['counts', 'events'])},
                         events={'status': 200, 'body': {'cursor': 1, 'lost': False, 'events': [], 'modified': True}})
        ctx = br.new_context(viewport={'width': 1440, 'height': 900}); pages.append(ctx)
        ctx.add_init_script('''(R => { const t = new EventTarget(); window.__wv = [];
          window.chrome = { webview: { addEventListener: (n, f) => t.addEventListener(n, f),
            postMessage: m => { window.__wv.push(m.path); const u = new URL(m.path, location.href), q = u.searchParams;
              const k = u.pathname.endsWith('/instances') ? q.get('class') : u.pathname.endsWith('/classes') ? 'classes:' + q.get('ns') : u.pathname.split('/').pop();
              const r = R[k] || { status: 404, body: { code: 'notfound', detail: 'no stub' } };
              setTimeout(() => { const e = new Event('message'); e.data = { id: m.id, ...r }; t.dispatchEvent(e); }, 5); } } }; })(''' + json.dumps(events_wv) + ')')
        pg = ctx.new_page(); pg.on('pageerror', lambda e: fails.append('pageerror: ' + str(e)))
        h = Host(pg)
        pg.goto(BASE + '/learn/'); pg.wait_for_timeout(300)
        until(pg, live_ok, 'desktop: live starts with no #k token')
        check('desktop: no HTTP /api calls', h.reqs == [])
        pg.click('[data-tab=configmgr]'); pg.wait_for_timeout(200)
        check('desktop: no intro on either tab', pg.locator('#side .intro').count() == 0)
        pg.click('[data-tab=windows]'); pg.wait_for_timeout(200)
        enter(pg, 'Win32_Service')
        until(pg, interior_has, 'desktop: interior residents over postMessage', 'WinRM')
        # Events go over the same bridge, for every building entered (a device round: none were seen for two classes).
        wv_ev = "c => window.__wv.filter(p => p.startsWith('/api/events?ns=root%5Ccimv2&class=' + c + '&modified=1'))"
        until(pg, "() => (" + wv_ev + ")('Win32_Service').some(p => p.endsWith('&since=1'))", 'desktop: events over postMessage, then since the cursor')
        enter(pg, 'Win32_OperatingSystem')
        until(pg, "() => (" + wv_ev + ")('Win32_OperatingSystem').length >= 2", 'desktop: events follow the building entered')
        enter(pg, 'Win32_Denied')
        until(pg, interior_has, 'desktop: problem body maps to its code', 'Access denied')

        # --- desktop counts: several in flight at once (MI is thread-safe), and they keep going ---
        ctx = br.new_context(viewport={'width': 1440, 'height': 900}); pages.append(ctx)
        ctx.add_init_script('''(R => { const t = new EventTarget(); window.__held = []; window.__max = 0; window.__t0 = 0; window.__early = 0;
          const send = (m, r) => setTimeout(() => { const e = new Event('message'); e.data = { id: m.id, ...r }; t.dispatchEvent(e); }, 5);
          window.__release = () => { const h = window.__held.splice(0); h.forEach(m => send(m, { status: 200, body: { c: 7, cx: false } })); };
          window.chrome = { webview: { addEventListener: (n, f) => t.addEventListener(n, f),
            postMessage: m => { const u = new URL(m.path, location.href), q = u.searchParams;
              if (u.pathname.endsWith('/count')) { window.__held.push(m); window.__max = Math.max(window.__max, window.__held.length);
                const now = performance.now(); if (!window.__t0) window.__t0 = now;   // before any count can let go of its lane (500 ms)
                if (now - window.__t0 < 400) window.__early = Math.max(window.__early, window.__held.length); return; }
              const k = u.pathname.endsWith('/classes') ? 'classes:' + q.get('ns') : u.pathname.split('/').pop();
              send(m, R[k] || { status: 404, body: { code: 'notfound', detail: 'no stub' } }); } } }; })(''' +
            json.dumps(dict(replies, namespaces={'status': 200, 'body': COUNTED})) + ')')
        pg = ctx.new_page(); pg.on('pageerror', lambda e: fails.append('pageerror: ' + str(e)))
        pg.goto(BASE + '/learn/')
        until(pg, live_ok, 'desktop counts: loaded')
        pg.wait_for_timeout(300)
        # Read in the first 400 ms of counting: a slow runner can be past the 500 ms let-go by the time it looks.
        check('desktop counts: 6 in flight at once', pg.evaluate('window.__early') == 6)
        # Unanswered after 500 ms, they let go of their lanes: six more go out, and no more than that.
        pg.wait_for_timeout(1200)
        check('desktop counts: slow counts let go of their lanes, 12 out at most', pg.evaluate('window.__max') == 12)
        pg.evaluate('window.__release()')
        until(pg, "() => window.__held.length > 0 && M.blds.filter(b => b.c.c === 7).length === 12", 'desktop counts: next batch follows the first')

        # --- a town's building list in live mode keeps its place while counts land ---
        pg, h = new(overrides={'namespaces': ok(COUNTED), 'count:Win32_Service': ok({'c': 40, 'cx': False}), 'count:Win32_Denied': problem('denied', 403, 'Access denied')},
                    hold={'count:Win32_Service', 'count:Win32_Denied'})
        until(pg, live_ok, 'list: loaded')
        list_case(pg, h, check, until)
        pg, h = new(overrides={'namespaces': ok(COUNTED), 'count:Win32_Service': ok({'c': 40, 'cx': False})}, hold={'count:Win32_Service'})
        until(pg, live_ok, 'count: loaded')
        count_case(pg, h, check, until)
        pg, h = new(hold={'Win32_Service', 'Win32_Denied'})
        until(pg, live_ok, 'busy: loaded')
        busy_case(pg, h, check, until)
        # Nothing is said that the reader did not cause: background counts land on an idle page in silence.
        pg, h = new(overrides={'namespaces': ok(COUNTED), 'count:Win32_Service': ok({'c': 40, 'cx': False}), 'count:Win32_Denied': problem('denied', 403, 'Access denied')})
        until(pg, live_ok, 'idle: loaded'); pg.evaluate(WATCH)
        until(pg, "M.blds.find(b => b.c.n === 'Win32_Service').c.c === 40 && !!M.blds.find(b => b.c.n === 'Win32_Denied').c.err", 'idle: background counts landed')
        pg.wait_for_timeout(1500)
        check('idle: nothing announced while counts land', pg.evaluate('__says') == 0)
        # --- the interior's focus, the ways out, a failed read, and how often the watch speaks ---
        for case in (interior_focus_case, close_focus_case, failed_read_case, watch_say_case, command_line_case, revealed_value_case, stale_say_case, services_desk_case, configmgr_desk_case): case(new, check, until)
        for c in pages: c.close()
        br.close()
    srv.shutdown()
    print(f'\n{passed[0]} passed, {len(fails)} failed')
    for f in fails: print('  FAIL', f)
    sys.exit(1 if fails else 0)


if __name__ == '__main__':
    main()
