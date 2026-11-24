"""Builds the static site into web/dist/:

    /               landing page (web/site/index.html) and its images
    web/chrome.html the one site header and footer, put into the landing page and the docs shell
    /learn/         the learn-mode app (web/index.html, export script inlined); on the site it redirects to
    /learn/cim/, /learn/configmgr/  the same page, which picks its city from the path (ConfigMgr gets its own meta)
    /docs/, /privacy/, /terms/  docs/guide.md, privacy.md and terms.md rendered into the web/docs.html shell
    /docs/live-contract/        docs/live-contract.md, the same way
    /contact/       web/contact.html in the same shell, its five mail links built from CONTACT
    /404.html       web/404.html in the same shell: GitHub Pages serves it for a path that is not there
    /robots.txt, /sitemap.xml  written from the pages built here
    /brand/         logo, favicon, icons, manifest, social preview
    /favicon.ico, /Export-CimCity.ps1

Export-CimCity.ps1 gets web/CimShared.ps1 inlined at its __CIM_SHARED__ line and is written as
UTF-8 with BOM, because Windows PowerShell 5.1 reads BOM-less scripts as the ANSI code page.

    python3 web/build.py               build; fails when a machine identifier is in dist (LEAKS, CIMCITY_LEAK_NAMES)
    python3 web/build.py --self-check  prove the marker, '@, site header and footer, placeholder, font, mail link, leak,
                                       skip-list parity with Program.cs and Content-Security-Policy checks fail when they should

Every page gets a Content-Security-Policy in a meta tag (GitHub Pages sends no header of ours): see csp_tag.

web/dist is removed first, so a file from an earlier build never ships.
"""
import base64, hashlib, html, json, os, pathlib, re, shutil, sys, tempfile
import xml.etree.ElementTree as ET
from urllib.parse import parse_qs, quote, urlsplit
here = pathlib.Path(__file__).parent
dist = here / 'dist'


def read(name):
    return (here / name).read_text(encoding='utf-8-sig')


def write(path, text, encoding='utf-8'):
    path.write_bytes(text.encode(encoding))  # bytes: no newline translation on Windows


def put(text, name, value, where, n=1):
    """Replaces a placeholder that a source file must hold exactly n times: a renamed or missing one fails the build."""
    if text.count(name) != n:
        sys.exit(f'expected {n} {name} in {where}, found {text.count(name)}')
    return text.replace(name, value)


def inline_shared(name, script, shared):
    n = script.count('__CIM_SHARED__')
    if n != 1:
        sys.exit(f"expected 1 '__CIM_SHARED__' marker in web/{name}, found {n}")
    return ''.join(shared if '__CIM_SHARED__' in line else line for line in script.splitlines(keepends=True))


def version(env=os.environ):
    """The version the desktop build reports: <Version> in the desktop csproj (the one place it is written), or
    the tag on a release build (v1.1.0 gives 1.1.0; a tag that is not v and a digit changes nothing), then + and the short commit when GitHub Actions says which
    (1.0.0+abc1234), so a bug report can be matched to a commit. desktop.yml gives the exe the same."""
    m = re.search(r'<Version>(\d+\.\d+\.\d+)</Version>', (here.parent / 'desktop' / 'CimCity.Desktop' / 'CimCity.Desktop.csproj').read_text(encoding='utf-8'))
    if not m: sys.exit('no <Version>x.y.z</Version> in desktop/CimCity.Desktop/CimCity.Desktop.csproj')
    tag = re.fullmatch(r'v(\d.*)', env.get('GITHUB_REF_NAME', '')) if env.get('GITHUB_REF_TYPE') == 'tag' else None   # one v, then a digit, as in desktop.yml
    base = tag[1] if tag else m[1]
    return base + ('+' + env['GITHUB_SHA'][:7] if env.get('GITHUB_SHA') else '')


PAGES = {'guide': 'docs', 'privacy': 'privacy', 'terms': 'terms', 'live-contract': 'docs/live-contract'}   # docs/<name>.md -> /<route>/
SITE = 'https://cimcity.app'   # where the site is published: canonical links, link previews, the sitemap
CITIES = ('/learn/cim/', '/learn/configmgr/')
MISSING = '/404.html'

# The prepared email, defined once: /contact/ shows it as text and every mail link there carries it.
CONTACT = {'to': 'hello@cimcity.app', 'subject': '[CimCity] - <Subject Line>', 'body': """Hi,

<Write your message here>

If something went wrong, these help:
- What you were doing:
- What you expected:
- What happened:
- Which CimCity (the website or the desktop app):
- Windows version:
- Browser:

Please don't attach an export or paste data from your machine.
For a security report, put "Security" in the subject."""}


def contact_fill():
    """The values for the __NAME__ placeholders in web/contact.html. Everything is percent-encoded (a space is %20,
    never +); a line break is %0D%0A in the mailto link, as RFC 6068 asks, and %0A for the webmail services."""
    q = lambda s: quote(s, safe='')
    to, subject, body = (q(CONTACT[k]) for k in ('to', 'subject', 'body'))
    return {'__ADDRESS__': CONTACT['to'], '__SUBJECT__': CONTACT['subject'], '__BODY__': CONTACT['body'],
            '__MAILTO__': f'mailto:{CONTACT["to"]}?subject={subject}&body=' + q(CONTACT['body'].replace('\n', '\r\n')),
            '__GMAIL__': f'https://mail.google.com/mail/?view=cm&fs=1&to={to}&su={subject}&body={body}',
            '__OUTLOOK__': f'https://outlook.live.com/mail/0/deeplink/compose?to={to}&subject={subject}&body={body}',
            '__OFFICE__': f'https://outlook.office.com/mail/deeplink/compose?to={to}&subject={subject}&body={body}',
            '__YAHOO__': f'https://compose.mail.yahoo.com/?to={to}&subject={subject}&body={body}'}


# A backstop for known shapes (default Windows machine names, account SIDs, local user paths, private addresses,
# links into the repository, other email addresses), not proof of a clean site. Not copied into dist.
# Machine or site names of your own go in CIMCITY_LEAK_NAMES, comma-separated, so they never land in the repo.
# The one allowed address must end there: a longer host that starts with it (cimcity.app.x.test, cimcity.app-x.test) is another address.
LEAKS = re.compile(r'(?i:\bWIN-[A-Z0-9]{8,})|S-1-5-21-|0105000000000005|192\.168\.\d'
                   r'|[A-Za-z]:\\Users\\|/Users/[a-z]'
                   r'|github\.com/scotscottmca|(?<![\w.+-])(?!hello@cimcity\.app(?![\w-]|\.\w))[\w.+-]+@[\w-]+(?:\.[\w-]+)*\.[A-Za-z]{2,}'
                   + ''.join('|(?i:' + re.escape(n.strip()) + ')' for n in os.environ.get('CIMCITY_LEAK_NAMES', '').split(',') if n.strip()))


def leak_check(root):
    """Fails the build when a text file under root matches LEAKS. The font licences keep their authors' addresses."""
    for f in sorted(root.rglob('*')):
        if not f.is_file() or f.name.startswith('OFL-'): continue
        try: text = f.read_text(encoding='utf-8')
        except UnicodeDecodeError: continue   # images and fonts
        # Inlined fonts are not text. An address inside a link's query string is written with %40, so read that as @.
        if m := LEAKS.search(re.sub(r'base64,[A-Za-z0-9+/=]+', '', text).replace('%40', '@')):
            sys.exit(f'lab identifier in {f.relative_to(root)}: {m[0]!r}')


def front(md):
    """Split YAML frontmatter (simple 'key: value' lines, as GitBook writes them) from the body."""
    m = re.match(r'---\n(.*?)\n---\n', md, re.S)
    if not m: return {}, md
    meta = {k.strip(): v.strip().strip('"\'') for k, v in (l.split(':', 1) for l in m[1].splitlines() if ':' in l)}
    return meta, md[m.end():]


def markdown(md):
    """The GitBook-flavoured Markdown subset docs/*.md use: # to #### headings (ids from their text, or a
    GitBook custom anchor '<a href="#x" id="x"></a>'), paragraphs, '- ' and '1. ' lists (a list that resumes after a code block keeps its number), ``` code blocks
    (language as a class), `code`, **bold**, *italic*, [text](url) (links to sibling .md pages become
    their routes) and {% hint style="..." %} callouts. Each ## opens a <section>, the # heading and its
    paragraphs are the lede, and the table of contents goes before the first ##."""
    out, para, items, toc, ids, kind = [], [], [], [], set(), ['ul', '']
    def href(url):
        m = re.fullmatch(r'(?:\./)?([\w-]+)\.md(#.*)?', url)
        return f'/{PAGES[m[1]]}/{m[2] or ""}' if m and m[1] in PAGES else url
    def inline(text):
        parts = re.split(r'(`[^`]*`)', text)
        for k, s in enumerate(parts):
            if k % 2:
                parts[k] = '<code>' + html.escape(s[1:-1], quote=False) + '</code>'
            else:
                s = re.sub(r'\*\*(.+?)\*\*', r'<b>\1</b>', html.escape(s, quote=False))
                s = re.sub(r'(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])', r'<em>\1</em>', s)
                parts[k] = re.sub(r'\[([^\]]+)\]\(([^)\s"]+)\)', lambda m: f'<a href="{href(m[2])}"'
                                  + (' download' if m[2].endswith('.ps1') else '') + f'>{m[1]}</a>', s)
        return ''.join(parts)
    def flush():
        if para: out.append(f'<p>{inline(" ".join(para))}</p>')
        if items: out.append(f'<{kind[0]}{kind[1]}>' + ''.join(f'<li>{inline(x)}</li>' for x in items) + f'</{kind[0]}>')
        para.clear(); items.clear()
    lines = iter(md.splitlines())
    for line in lines:
        if m := re.match(r'(`{3,})(\w*)\s*$', line):
            flush(); code = []
            for line in lines:
                if line.rstrip() == m[1]: break   # only the same fence closes it, so ```` can hold ```
                code.append(line)
            cls = f' class="language-{m[2]}"' if m[2] else ''
            out.append(f'<pre><code{cls}>' + html.escape('\n'.join(code), quote=False) + '</code></pre>')
        elif m := re.match(r'\{% hint style="(\w+)" %\}$', line.strip()):
            flush(); out.append(f'<aside class="hint hint-{m[1]}" role="note">')
        elif line.strip() == '{% endhint %}':
            flush(); out.append('</aside>')
        elif m := re.match(r'(#{1,4}) (.+?)(?: <a href="#([\w-]+)" id="\3"></a>)?$', line):
            flush(); n = len(m[1])
            slug = base = m[3] or re.sub(r'[^a-z0-9]+', '-', m[2].lower()).strip('-')
            i = 1
            while slug in ids: i += 1; slug = f'{base}-{i}'
            ids.add(slug)
            if n == 1: out.append('<div class="lede">')
            if n == 2:
                if not toc: out.append('</div>\n__TOC__')
                else: out.append('</section>')
                out.append(f'<section aria-labelledby="{slug}">'); toc.append((slug, m[2]))
            out.append(f'<h{n} id="{slug}">{inline(m[2])}</h{n}>')
        elif m := re.match(r'(- |(\d+)\. )(.*)', line):
            k = 'ul' if m[1] == '- ' else 'ol'
            if para or kind[0] != k: flush()
            if not items: kind[:] = k, f' start="{m[2]}"' if m[2] not in (None, '1') else ''
            items.append(m[3])
        elif not line.strip() or items:
            flush()
            if line.strip(): para.append(line)
        else:
            para.append(line)
    flush(); out.append('</section>' if toc else '</div>')
    nav = ('<nav class="toc" aria-labelledby="toc-title"><h2 id="toc-title">On this page</h2><ul id="toc-list">'
           + ''.join(f'<li><a href="#{s}">{inline(t)}</a></li>' for s, t in toc) + '</ul></nav>')
    return '\n'.join(out).replace('__TOC__', nav)


def site_chrome(shell, route, chrome):
    """Puts the site header, footer and their CSS (the parts of web/chrome.html) at the shell's __SITE_*__ lines,
    with aria-current="page" on the links to this page."""
    bits = re.split(r'^<!-- (__SITE_[A-Z]+__) -->\n', chrome, flags=re.M)   # [notes, name, part, name, part, ...]
    for name, part in zip(bits[1::2], bits[2::2]):
        shell = put(shell, name, part.replace(f' href="{route}"', f' href="{route}" aria-current="page"').rstrip('\n'), f'the shell of {route}')
    return shell


def page_check(route, page):
    """Fails the build when a site page lacks the site header or footer, or ships a leftover __NAME__ placeholder."""
    for part in ('<header class="wrap site-top">', '<footer class="site-foot">'):
        if page.count(part) != 1:
            sys.exit(f'site page {route}: expected 1 {part}, found {page.count(part)}')
    if m := re.search(r'__[A-Z][A-Z0-9_]*__', page):
        sys.exit(f'site page {route}: placeholder {m[0]} left in the page')


def head_tags(route, title):
    """The canonical link and the link preview tags of a text page, the ones the landing page and the city write by hand.
    The page for a missing path has no address of its own: it gets none of them and stays out of search results."""
    if route == MISSING: return '<meta name="robots" content="noindex">'
    return '\n'.join((f'<link rel="canonical" href="{SITE}{route}">', '<meta property="og:type" content="website">',
                      '<meta property="og:site_name" content="CimCity">', f'<meta property="og:title" content="{html.escape(title)} - CimCity">',
                      f'<meta property="og:url" content="{SITE}{route}">', f'<meta property="og:image" content="{SITE}/brand/og-image.png">',
                      '<meta property="og:image:width" content="1200">', '<meta property="og:image:height" content="630">',
                      '<meta property="og:image:alt" content="The CimCity logo beside an isometric city of Windows CIM classes">',
                      '<meta name="twitter:card" content="summary_large_image">'))


def crawler_files(routes):
    """robots.txt and sitemap.xml for the routes the build wrote, so they list what is there."""
    urls = ''.join(f'<url><loc>{SITE}{route}</loc></url>\n' for route in routes)
    return {'robots.txt': f'User-agent: *\nAllow: /\n\nSitemap: {SITE}/sitemap.xml\n',
            'sitemap.xml': f'<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n{urls}</urlset>\n'}


def site_pages(read=read):
    """(route, html) for the landing page, for each docs/<name>.md in PAGES in the web/docs.html shell, and for
    /contact/ and /404.html (web/contact.html and web/404.html in the same shell). --self-check passes its own read
    to change a source file."""
    chrome, shell = read('chrome.html'), read('docs.html')
    def page(route, title, description, body):
        text = put(site_chrome(shell, route, chrome), '__TITLE__', html.escape(title), 'web/docs.html')
        text = put(text, '__META__', head_tags(route, title), 'web/docs.html')
        text = put(text, '__DESCRIPTION__', html.escape(description), 'web/docs.html', 2)
        return route, csp(put(text, '__DOCS__', body, 'web/docs.html'), route)   # __DOCS__ last: the text of a page is not searched for the others
    yield '/', csp(site_chrome(read('site/index.html'), '/', chrome), '/')
    for name, route in PAGES.items():
        meta, md = front((here.parent / 'docs' / f'{name}.md').read_text(encoding='utf-8'))
        yield page(f'/{route}/', re.search(r'^# (.+)$', md, re.M)[1], meta['description'], markdown(md))
    body = read('contact.html')
    for name, value in contact_fill().items():
        body = put(body, name, html.escape(value), 'web/contact.html')
    yield page('/contact/', 'Contact', 'How to reach CimCity by email, with a prepared message for your mail app or webmail.', body)
    yield page(MISSING, 'Page not found', "There's no page at this address. Go to the home page, the guide, or the city.", read('404.html'))


def configmgr_page(page):
    # Same app, ConfigMgr's title and URLs for crawlers and link previews; the script picks the tab from the path.
    for a, b in (('<title>CimCity: Windows CIM city</title>', '<title>CimCity: ConfigMgr city</title>'),
                 ('content="CimCity: Windows CIM and WMI as a city"', 'content="CimCity: ConfigMgr as a city"'),
                 ('content="Explore Windows CIM and WMI as a city:', 'content="Explore the ConfigMgr SMS Provider as a city:'),
                 ('https://cimcity.app/learn/cim/', 'https://cimcity.app/learn/configmgr/')):
        if a not in page: sys.exit(f'{a!r} not in web/index.html; update build.py')
        page = page.replace(a, b)
    return page


def app_page(page, exporter):
    """web/index.html as it ships: the export script, the icon and the fonts inlined, then the Content-Security-Policy."""
    page = put(page, '"__PS_SCRIPT__"', json.dumps(exporter).replace('</', '<\\/'), 'web/index.html')
    # The desktop app serves only the page and /api/, so the page carries its icon inline (no favicon 404s).
    icons = '<link rel="icon" href="/brand/favicon.svg" type="image/svg+xml">\n<link rel="icon" href="/favicon.ico" sizes="48x48">'
    svg = 'data:image/svg+xml;base64,' + base64.b64encode((here / 'brand' / 'favicon.svg').read_bytes()).decode()
    page = put(page, icons, f'<link rel="icon" href="{svg}" type="image/svg+xml">', 'web/index.html (the favicon links; update build.py)')
    # Same for the fonts: inline them, so the page needs nothing but itself (desktop app, offline).
    font = lambda m: 'url(data:font/woff2;base64,' + base64.b64encode((here / 'brand' / 'fonts' / m[1]).read_bytes()).decode() + ')'
    page, n = re.subn(r'url\(/brand/fonts/([\w.-]+\.woff2)\)', font, page)
    if not n: sys.exit('no url(/brand/fonts/<name>.woff2) in web/index.html: no font was inlined')
    return csp(page, 'web/index.html')


# The one policy of every page. A script runs only when its SHA-256 is in script-src, so markup that reaches
# innerHTML without esc() runs nothing. Why each source:
#   style-src 'unsafe-inline'  the pages' own <style> and the style="" attributes in the app's templates (about 100)
#   style-src 'self'           /brand/fonts/fonts.css on the site pages
#   img-src 'self' data:       the site's images and icons; the app's inlined favicon
#   font-src 'self' data:      the site's font files; the app's inlined fonts
#   connect-src 'self'         the desktop app's /api/, same origin
#   manifest-src 'self'        /brand/site.webmanifest
#   form-action 'self'         the landing page's search form
# frame-ancestors, report-uri and sandbox do nothing in a meta tag, so they are not here.
CSP = ("default-src 'none'; script-src {}; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; "
       "connect-src 'self'; manifest-src 'self'; base-uri 'none'; form-action 'self'")


def csp_tag(page, where):
    """The policy's meta tag for this page, with the hash of each inline script as the page holds it now. A script the
    hashes cannot cover (src, type or any other attribute) fails the build."""
    scripts = re.findall(r'<script>(.*?)</script>', page, re.S)
    if len(scripts) != page.count('<script'):
        sys.exit(f'{where}: expected plain inline <script> only, found a script tag with attributes: the Content-Security-Policy hashes cannot cover it')
    hashes = ["'sha256-" + base64.b64encode(hashlib.sha256(s.encode()).digest()).decode() + "'" for s in scripts]
    return f'<meta http-equiv="Content-Security-Policy" content="{CSP.format(" ".join(hashes) or chr(39) + "none" + chr(39))}">\n'


def csp(page, where):
    """Puts the policy right after the charset line, before every script. Call it last: a later change to a script breaks its hash."""
    return put(page, '<meta charset="utf-8">\n', '<meta charset="utf-8">\n' + csp_tag(page, where), where)


def csp_check(where, page):
    """Fails the build when a page ships without the policy, with a policy that is not the one its scripts hash to now
    (a script changed after csp()), or with a script before the policy."""
    tag = csp_tag(page, where)
    if page.count(tag) != 1 or page.count('http-equiv="Content-Security-Policy"') != 1 or -1 < page.find('<script') < page.find(tag):
        sys.exit(f'{where}: the Content-Security-Policy is missing, is not first, or does not match the inline scripts of the page')


def statement(src, name, cs=False):
    """The one statement that sets name (a PowerShell variable or a C# field), comments removed, read to its real end:
    the ; that ends a line in C#; in PowerShell the line where the brackets are closed and nothing (+ or ,) continues.
    Fails when name is set nowhere or more than once: only one would be read. What counts, anywhere on a line: a second
    =, a +=, a write to one entry (name[...] =, name[...][...] =, in PowerShell name.Key = too), and .Add, .Remove or
    .Clear; in PowerShell in any letter case, as PowerShell reads names. A read (name[...] ==, .Count, .ContainsKey) is none. A string that only mentions the name does not count: strings are blanked for this search."""
    quoted = r'@?"[^"\n]*"' if cs else r'''"[^"\n]*"|'[^'\n]*[']'''
    src = re.sub(rf'({quoted})|' + ('//.*' if cs else '#.*'), lambda m: m[1] or '', src)
    blank = re.sub(quoted, lambda m: ' ' * len(m[0]), src)   # same length: what is found here is at the same place in src
    found = [m.start() for m in re.finditer(rf'\b{name}(?:\s*(?:\[[^\]\n]*\]\s*)*\+?=(?![=>])|\.(?:Add|Remove|Clear|UnionWith)\()' if cs
                                            else rf'(?i)(?<![\w$:]){re.escape(name)}(?![\w:])(?:\s*(?:\[[^\]\n]*\]\s*)*(?:\.\w+\s*)?\+?=|\.(?:Add|Remove|Clear)\()', blank)]
    if len(found) != 1: sys.exit(f'{name} must be set in one statement, found {len(found)}')
    if cs: return src[found[0]:re.compile(r';[ \t]*$', re.M).search(src, found[0]).end()]
    out = ''
    for line in src[found[0]:].splitlines():
        out += line + '\n'; bare = re.sub(r"'[^']*'", "''", out).rstrip()   # brackets inside a quoted pattern do not count
        if sum(map(bare.count, '([{')) == sum(map(bare.count, ')]}')) and bare[-1] not in '+,': break
    return out


def host_lists(shared, cs):
    """(name in PowerShell, name in Program.cs, the two values) for each list the desktop app copies by hand from
    CimShared.ps1, each read from its whole statement (see statement). What is compared:
      the two skip patterns: the quoted pieces joined; a plain alternation ^(a|b|c)$ as the set of its members in lower
        case, anything else as its text; and whether the match ignores case (PowerShell: no -cmatch on the variable;
        C#: RegexOptions.IgnoreCase), so a case-sensitive Regex in C# is a difference;
      the classes never read by key: the set of names in lower case (-contains, the HashSet and the
        Contains call all ignore case), so order and letter case may differ;
      the filters: class name in lower case (both tables ignore case) to its WQL text, which is compared exactly."""
    ps = shared
    def pattern(text, ignore_case):
        m = re.fullmatch(r'\^\(([^()\[\]\\]*)\)\$', text)
        return (sorted(set(m[1].lower().split('|'))) if m and ignore_case else text, 'ignores case' if ignore_case else 'case-sensitive')
    def pair(p, c, kind):
        sp, sc = statement(ps, p), statement(cs, c, cs=True)
        if kind == 'pattern':
            return (pattern(''.join(re.findall(r"'([^']*)'", sp)), not re.search(rf'-c(?:not)?match\s+{re.escape(p)}\b', ps)),
                    pattern(''.join(re.findall(r'"([^"]*)"', sc)), 'RegexOptions.IgnoreCase' in sc))
        if kind == 'filters':
            return ({k.lower(): v for k, v in re.findall(r"(\w+)\s*=\s*'([^']*)'", sp)}, {k.lower(): v for k, v in re.findall(r'\["(\w+)"\]\s*=\s*"([^"]*)"', sc)})
        return sorted({n.lower() for n in re.findall(r"'([^']*)'", sp)}), sorted({n.lower() for n in re.findall(r'"([^"]*)"', sc)})
    return [(p, c, *pair(p, c, kind)) for p, c, kind in (('$skipInstances', 'Skip', 'pattern'), ('$skipProviders', 'SkipProvider', 'pattern'),
                                                         ('$skipByKey', 'SkipByKey', 'names'), ('$filters', 'Filters', 'filters'))]


def lists_check(shared, cs):
    """Fails when one of the lists in host_lists is missing, set twice, or differs between CimShared.ps1 and the desktop app."""
    for ps_name, cs_name, ps, c in host_lists(shared, cs):
        if not (ps[0] if isinstance(ps, tuple) else ps) or ps != c:   # empty (a pattern is a pair) or different
            sys.exit(f'{ps_name} in CimShared.ps1 is {ps!r}, {cs_name} in Program.cs is {c!r}: they must be the same')


def clean(dist):
    """Removes dist, so nothing from an earlier build ships (a local desktop publish copies all of dist). Fails when it
    is a symbolic link (the files behind it would stay) or is still there afterwards (a file in it that is read-only or open, a missing right)."""
    if dist.is_symlink(): sys.exit(f'{dist} is a symbolic link: remove it, the build writes a real folder')
    shutil.rmtree(dist, ignore_errors=True)
    if dist.exists(): sys.exit(f'could not remove {dist}: a file in it is read-only or open. Delete {dist} by hand (or clear the read-only flag), then build again')


def build():
    clean(dist)
    shared = read('CimShared.ps1')
    exporter = inline_shared('Export-CimCity.ps1', read('Export-CimCity.ps1'), shared)
    page = app_page(read('index.html'), exporter)

    for sub, text in (('', page), ('cim', page), ('configmgr', configmgr_page(page))):
        (dist / 'learn' / sub).mkdir(parents=True, exist_ok=True)
        csp_check(f'/learn/{sub}', text)   # the desktop app serves the first of these, byte for byte
        write(dist / 'learn' / sub / 'index.html', text)
    shutil.copytree(here / 'site', dist, dirs_exist_ok=True, ignore=shutil.ignore_patterns('*.py', '*.mjs'))
    shutil.copytree(here / 'brand', dist / 'brand', dirs_exist_ok=True, ignore=shutil.ignore_patterns('*.py'))
    shutil.copy(here / 'brand' / 'favicon.ico', dist / 'favicon.ico')
    shutil.copy(here.parent / 'LICENSE', dist / 'LICENSE.txt')   # linked from the terms page
    write(dist / 'Export-CimCity.ps1', exporter, 'utf-8-sig')
    routes = []
    for route, text in site_pages():
        page_check(route, text); csp_check(route, text)
        file = dist / (route[1:] + 'index.html' if route.endswith('/') else route[1:])   # /docs/ -> docs/index.html, /404.html -> 404.html
        file.parent.mkdir(parents=True, exist_ok=True)
        write(file, text)
        routes.append(route)
    for name, text in crawler_files([r for r in routes if r != MISSING] + list(CITIES)).items():
        write(dist / name, text)
    leak_check(dist)
    print('built', dist)


def self_check():
    if sys.flags.optimize: sys.exit('--self-check is made of assert statements, which python -O removes: run it without -O')
    def fails(fn, *args, says):
        try:
            fn(*args)
        except SystemExit as e:
            assert says in str(e), e
            return
        raise AssertionError(f'{fn.__name__} should have failed with: {says}')
    fails(inline_shared, 'Export-CimCity.ps1', 'no marker here\n', 'x', says="found 0")
    fails(inline_shared, 'Export-CimCity.ps1', '# __CIM_SHARED__\n# __CIM_SHARED__\n', 'x', says="found 2")
    # The version: the csproj's alone, with the short commit in CI, and the tag's on a release build.
    base = version({})
    assert re.fullmatch(r'\d+\.\d+\.\d+', base) and version({'GITHUB_SHA': 'abc1234def', 'GITHUB_REF_TYPE': 'branch', 'GITHUB_REF_NAME': 'v9'}) == base + '+abc1234', base
    tagged = lambda name: version({'GITHUB_SHA': 'abc1234def', 'GITHUB_REF_TYPE': 'tag', 'GITHUB_REF_NAME': name})
    assert [tagged(t) for t in ('v1.2.3', 'v1.2.3-rc1', 'vv1.2.3', 'vnext', 'v', 'V1.2.3', '1.2.3')] == ['1.2.3+abc1234', '1.2.3-rc1+abc1234'] + [base + '+abc1234'] * 5
    md = markdown('# T\n\nLede <x>\n\n## A b\n\n- `-X`: **y** [z](/f.ps1)\nafter\n\n```\n<&>\n```\n\n### A b\n')
    assert md.startswith('<div class="lede">\n<h1 id="t">T</h1>\n<p>Lede &lt;x&gt;</p>\n</div>\n<nav class="toc"'), md
    assert '<li><a href="#a-b">A b</a></li></ul></nav>\n<section aria-labelledby="a-b">\n<h2 id="a-b">A b</h2>' in md, md
    assert '<li><code>-X</code>: <b>y</b> <a href="/f.ps1" download>z</a></li></ul>\n<p>after</p>' in md, md
    assert '<pre><code>&lt;&amp;&gt;</code></pre>\n<h3 id="a-b-2">A b</h3>\n</section>' in md, md
    assert front('---\ndescription: "a: b"\n---\n# T\n') == ({'description': 'a: b'}, '# T\n')
    assert front('# T\n') == ({}, '# T\n')
    # The lists the desktop app copies by hand (the skip patterns, the classes never read by key, the filters)
    # are the same in CimShared.ps1 and Program.cs. A change on one side only, or a list that is not found, fails and names the list.
    shared, cs = read('CimShared.ps1'), (here.parent / 'desktop' / 'CimCity.Desktop' / 'Program.cs').read_text(encoding='utf-8')
    lists_check(shared, cs)
    assert host_lists(shared, cs)[0][2] == host_lists(shared, cs)[0][3] and len(host_lists(shared, cs)[0][2][0]) == 15, 'the skip pattern is read whole, as its members'
    def swap(text, a, b):
        assert text.count(a) == 1, a
        return text.replace(a, b)
    for ps_name, cs_name, word in (('$skipInstances', 'Skip', 'SMS_StatAttr'), ('$skipProviders', 'SkipProvider', 'MSIProv'), ('$skipByKey', 'SkipByKey', 'SMS_OSDeploymentKitSupportedPlatforms'),
                                   ('$filters', 'Filters', 'Win32_Group')):
        fails(lists_check, shared.replace(word, word + 'X'), cs, says=f'{ps_name} in CimShared.ps1 is ')
        fails(lists_check, shared, cs.replace(word, word + 'X'), says=f', {cs_name} in Program.cs is ')
    fails(lists_check, swap(shared, "Win32_Group = 'LocalAccount=TRUE'", "Win32_Group = 'LocalAccount=1'"), cs, says='$filters in CimShared.ps1 is ')
    fails(lists_check, swap(shared, '$skipProviders =', '$skipProvider ='), cs, says='$skipProviders must be set in one statement, found 0')
    # Differences that must fail: a name on a second line of the list, a later +=, .Add in C#, a case-sensitive Regex or -cmatch.
    fails(lists_check, swap(shared, "'SMS_OSDeploymentKitSupportedPlatforms')", "'SMS_OSDeploymentKitSupportedPlatforms',\n    'Win32_Fake')"), cs, says="'win32_fake'], SkipByKey in Program.cs is ")
    fails(lists_check, shared + "\n$skipByKey += 'Win32_Fake'\n", cs, says='$skipByKey must be set in one statement, found 2')
    fails(lists_check, shared, cs + '\n    static void More() { SkipByKey.Add("Win32_Fake"); }\n', says='SkipByKey must be set in one statement, found 2')
    # And these: the name in another letter case, a += that is not at the start of its line, a write to one entry (PowerShell, C#).
    fails(lists_check, shared + "\n$SkipByKey += 'Win32_Fake'\n", cs, says='$skipByKey must be set in one statement, found 2')
    fails(lists_check, shared + "\nif ($true) { $skipByKey += 'Win32_Fake' }\n", cs, says='$skipByKey must be set in one statement, found 2')
    fails(lists_check, shared + "\n$filters['Win32_Fake'] = 'A=1'\n", cs, says='$filters must be set in one statement, found 2')
    fails(lists_check, shared, cs + '\n    static void More() { Filters["Win32_Fake"] = "A=1"; }\n', says='Filters must be set in one statement, found 2')
    # And a method that changes the table, a write to one key by name, a write two entries deep, and C# with no space before =.
    for more in ("$filters.Add('Win32_Fake', 'A=1')", "$filters.Remove('Win32_Group')", '$filters.Clear()', "$filters.Win32_Fake = 'A=1'", "$filters['a']['b'] = 1"):
        fails(lists_check, shared + f'\n{more}\n', cs, says='$filters must be set in one statement, found 2')
    fails(lists_check, shared, cs + '\n    static void More() { Filters= new(); }\n', says='Filters must be set in one statement, found 2')
    # A string or a comment that only mentions a name is no second statement, and neither is a read.
    lists_check(shared + '\nWrite-Verbose "skipped by key = see $skipByKey"   # see $skipByKey += and $filters[0] =\n'
                '$c = \'x\'; if ($skipByKey -contains $c -or $filters.Keys -contains $c -or $filters[$c] -eq 1 -or $filters.Count -ge 1 -or $filters.ContainsKey($c)) { $y = $filters[$c] }\n',
                cs + '\n    static string Note() => "Filters[0] = see SkipByKey = x";   // SkipByKey = x, Filters["a"] = "b"\n'
                '    static bool Read(string c) => Filters[c] == "x" || Filters[c] != null || Filters.TryGetValue(c, out _) || Filters.Count >= 1 || Filters.ContainsKey(c);\n')
    fails(lists_check, shared, swap(cs, '|__.*)$", RegexOptions.IgnoreCase', '|__.*)$", RegexOptions.None'), says="'case-sensitive'): they must be the same")
    fails(lists_check, shared.replace('-match $skipProviders', '-cmatch $skipProviders'), cs, says="$skipProviders in CimShared.ps1 is ('^(MSIProv)$', 'case-sensitive')")
    # The same lists written another way must pass: a list over several lines, a comment with a quoted word, another order, another letter case.
    lists_check(swap(shared, "@{ Win32_Account = 'LocalAccount=TRUE'; Win32_UserAccount", "@{\n    Win32_Account = 'LocalAccount=TRUE'\n    Win32_UserAccount"), cs)
    lists_check(shared, swap(cs, 'Win32_ShortcutFile|" +', 'Win32_ShortcutFile|" +   // not "Win32_Fake"'))
    lists_check(swap(shared, "$skipByKey = @('SMS_Supp", "$skipByKey = @(   # not 'Win32_Fake'\n    'SMS_Supp"), cs)
    lists_check(swap(shared, "'^(Win32_Product|CIM_DataFile|", "'^(CIM_DataFile|Win32_Product|"), cs)
    lists_check(swap(shared, "@{ Win32_Account =", "@{ win32_account ="), cs)
    # dist: a symbolic link, and something rmtree cannot remove (here a file), stop the build; a folder is removed.
    with tempfile.TemporaryDirectory() as d:
        real, link, file = pathlib.Path(d) / 'real', pathlib.Path(d) / 'link', pathlib.Path(d) / 'file'
        real.mkdir(); (real / 'stale.txt').write_text('x'); link.symlink_to(real); file.write_text('x')
        fails(clean, link, says='is a symbolic link')
        fails(clean, file, says='a file in it is read-only or open. Delete')
        assert (real / 'stale.txt').exists()
        clean(real); assert not real.exists()
    md = markdown('# T\n\n## X <a href="#keep" id="keep"></a>\n\n1. One *it* **b**\n2. Two\n- u\n\n'
                  '{% hint style="warning" %}\nCareful.\n{% endhint %}\n\n#### Four\n\n```powershell\nGet-X\n```\n'
                  '[P](privacy.md#a) [G](guide.md) [E](https://x.test/a.md) a*b `c*`\n')
    assert '<li><a href="#keep">X</a></li>' in md and '<h2 id="keep">X</h2>' in md, md
    assert '<ol><li>One <em>it</em> <b>b</b></li><li>Two</li></ol>\n<ul><li>u</li></ul>' in md, md
    assert '<aside class="hint hint-warning" role="note">\n<p>Careful.</p>\n</aside>' in md, md
    assert '<h4 id="four">Four</h4>' in md and '<pre><code class="language-powershell">Get-X</code></pre>' in md, md
    md = markdown('1. a\n\n```powershell\nx\n```\n\n2. b\n')
    assert '<ol><li>a</li></ol>' in md and '<ol start="2"><li>b</li></ol>' in md, md
    md = markdown('````markdown\n```powershell\nx\n```\n````\nafter\n')
    assert md.endswith('<pre><code class="language-markdown">```powershell\nx\n```</code></pre>\n<p>after</p>\n</div>'), md
    md = markdown('# T\n\n[P](privacy.md#a) [G](guide.md) [E](https://x.test/a.md) a*b `c*`\n')
    assert '<a href="/privacy/#a">P</a> <a href="/docs/">G</a> <a href="https://x.test/a.md">E</a> a*b <code>c*</code>' in md, md
    assert '<a href="/docs/live-contract/#denied">C</a>' in markdown('[C](live-contract.md#denied)\n')
    # Every site page, from the real sources: one header and one footer from web/chrome.html, no placeholder left.
    chrome = read('chrome.html')
    for part in ('<header class="wrap site-top">', '<footer class="site-foot">'):
        assert chrome.count(part) == 1, part
    pages = dict(site_pages())
    assert set(pages) == {'/', '/contact/', MISSING} | {f'/{route}/' for route in PAGES.values()}, set(pages)
    for route, text in pages.items():
        page_check(route, text); csp_check(route, text)
        marked = set(re.findall(r'<a href="([^"]+)" aria-current="page"', text))
        assert marked == {route} - {MISSING}, f'{route}: aria-current on {marked}'
        # one canonical, the page's own address, and the preview tags with an image that is in web/brand. None on the 404 page.
        tag = lambda pat: re.findall(pat + r'="([^"]*)">', text)
        got = [tag('<link rel="canonical" href'), tag('<meta property="og:url" content'), tag('<meta property="og:image" content'),
               len(tag('<meta property="og:title" content')), len(tag('<meta name="twitter:card" content')), tag('<meta name="robots" content')]
        assert got == ([[], [], [], 0, 0, ['noindex']] if route == MISSING else [[SITE + route], [SITE + route], [SITE + '/brand/og-image.png'], 1, 1, []]), (route, got)
    assert (here / 'brand' / 'og-image.png').is_file() and not re.search(r'(href|src)="(?![/#]|https:)', pages[MISSING]), 'the 404 page works from any path'
    for href in re.findall(r'<a href="(/[^"#]*)', pages[MISSING]):
        assert href in set(pages) | set(CITIES) | {'/learn/'}, f'{MISSING} links to {href}, which is not built'
    # robots.txt and sitemap.xml: the public pages and the two cities, not the 404 page.
    crawl = crawler_files([r for r in pages if r != MISSING] + list(CITIES))
    locs = [e.text for e in ET.fromstring(crawl['sitemap.xml']).iter('{http://www.sitemaps.org/schemas/sitemap/0.9}loc')]
    assert locs == [SITE + r for r in ('/', '/docs/', '/privacy/', '/terms/', '/docs/live-contract/', '/contact/', '/learn/cim/', '/learn/configmgr/')], locs
    assert crawl['robots.txt'].splitlines() == ['User-agent: *', 'Allow: /', '', f'Sitemap: {SITE}/sitemap.xml'], crawl['robots.txt']
    # The manifest: an installed app opens the city, the whole site is in scope, the splash is the site's dark background, the icons are there.
    app, bg = json.loads(read('brand/site.webmanifest')), re.search(r'--bg:(#\w+)', read('chrome.html'))[1]
    assert [app['start_url'], app['scope'], app['display'], app['background_color'], app['theme_color']] == [CITIES[0], '/', 'standalone', bg, bg], app
    assert len(app['icons']) == 3 and all((here / 'brand' / icon['src']).is_file() for icon in app['icons']), app['icons']
    assert all(page.count('<link rel="manifest" href="/brand/site.webmanifest">') == 1 for page in (pages['/'], read('index.html')))
    # /contact/: each of the five mail links decodes back to CONTACT, and no other site page has a mail link.
    mail = lambda text: [html.unescape(h) for h in re.findall(r'href="((?:mailto:|https://(?:mail\.google|outlook\.|compose\.mail)\b)[^"]*)"', text)]
    links = mail(pages['/contact/'])
    assert [urlsplit(h).netloc or 'mailto' for h in links] == ['mailto', 'mail.google.com', 'outlook.live.com', 'outlook.office.com', 'compose.mail.yahoo.com'], links
    for h in links:
        assert '+' not in h and ' ' not in h and '<' not in h and ('%0D%0A' in h) == h.startswith('mailto:'), h
        got = parse_qs(urlsplit(h).query, keep_blank_values=True, strict_parsing=True)
        got = [urlsplit(h).path if h.startswith('mailto:') else got['to'][0], (got.get('subject') or got['su'])[0], got['body'][0].replace('\r\n', '\n')]
        assert got == [CONTACT['to'], CONTACT['subject'], CONTACT['body']], (h, got)
    assert not any(mail(text) for route, text in pages.items() if route != '/contact/')
    assert CONTACT['subject'] == '[CimCity] - <Subject Line>', 'the subject format is part of the request'   # the one place that pins it
    assert CONTACT['body'].count('\n') < 15 and f'<code id="subject">{html.escape(CONTACT["subject"])}</code>' in pages['/contact/']
    # A shell whose header or footer line is never filled (web/chrome.html without that part): the part is missing.
    shell, header, footer = read('docs.html'), '<header class="wrap site-top">', '<footer class="site-foot">'
    for name, part in (('__SITE_HEADER__', header), ('__SITE_FOOTER__', footer)):
        bad = site_chrome(shell, '/x/', re.sub(rf'^<!-- {name} -->\n.*?(?=^<!-- |\Z)', '', chrome, flags=re.M | re.S))
        assert name in bad and bad.count(part) == 0 and bad.count(header) + bad.count(footer) == 1, name
        fails(page_check, '/x/', bad, says=f'expected 1 {part}, found 0')
    # A built page with the header twice, with no footer, and with a placeholder left.
    good = pages['/privacy/']
    fails(page_check, '/x/', good.replace(header, header + '</header>' + header), says=f'expected 1 {header}, found 2')
    fails(page_check, '/x/', re.sub(r'<footer class="site-foot">.*?</footer>', '', good, flags=re.S), says=f'expected 1 {footer}, found 0')
    fails(page_check, '/x/', good + '__TITLE__', says='placeholder __TITLE__ left')
    # A placeholder renamed, missing or doubled in a source file, and a page with no font to inline.
    changed = lambda name, a, b: lambda n: read(n).replace(a, b) if n == name else read(n)
    for name, a, b, says in (('docs.html', '__DOCS__', '__DOC__', 'expected 1 __DOCS__ in web/docs.html, found 0'),
                             ('docs.html', '<title>__TITLE__', '<title>__TITLE__ __TITLE__', 'expected 1 __TITLE__ in web/docs.html, found 2'),
                             ('docs.html', '__META__\n', '', 'expected 1 __META__ in web/docs.html, found 0'),
                             ('docs.html', '<meta name="description" content="__DESCRIPTION__">\n', '', 'expected 2 __DESCRIPTION__ in web/docs.html, found 1'),
                             ('docs.html', '__SITE_CSS__', '', 'expected 1 __SITE_CSS__ in the shell of /docs/, found 0'),
                             ('site/index.html', '__SITE_FOOTER__', '__SITE_FOOT__', 'expected 1 __SITE_FOOTER__ in the shell of /, found 0'),
                             ('contact.html', '__MAILTO__', '__MAIL__', 'expected 1 __MAILTO__ in web/contact.html, found 0')):
        assert a in read(name), (name, a)
        fails(lambda: list(site_pages(changed(name, a, b))), says=says)
    app = read('index.html')
    assert app_page(app, 'x').count('url(data:font/woff2;base64,') > 1 and '/brand/fonts/' not in app_page(app, 'x')
    fails(app_page, app.replace('"__PS_SCRIPT__"', '"__PS__"'), 'x', says='expected 1 "__PS_SCRIPT__" in web/index.html, found 0')
    fails(app_page, app.replace('href="/favicon.ico"', 'href="/favicon.png"'), 'x', says='(the favicon links; update build.py), found 0')
    fails(app_page, app.replace('url(/brand/fonts/', 'url(/brand/font/'), 'x', says='no font was inlined')
    fails(configmgr_page, app.replace('<title>CimCity: Windows CIM city</title>', '<title>CimCity</title>'), says='not in web/index.html')
    # The Content-Security-Policy: each inline script's hash is in it, and it is the same text on every page but for the hashes.
    b64 = lambda js: base64.b64encode(hashlib.sha256(js.encode()).digest()).decode()
    tiny = csp('<head>\n<meta charset="utf-8">\n<script>a()</script>\n<script>\nb("é")\n</script>', 'x')
    assert CSP.format(f"'sha256-{b64('a()')}' 'sha256-{b64(chr(10) + 'b(' + chr(34) + 'é' + chr(34) + ')' + chr(10))}'") in tiny and tiny.index('http-equiv') < tiny.index('<script>'), tiny
    csp_check('x', tiny)
    assert "script-src 'none';" in csp('<meta charset="utf-8">\n', 'x')
    built = app_page(app, 'x')
    csp_check('learn', built); csp_check('configmgr', configmgr_page(built))
    assert built.count("'sha256-") == 3 and all(text.count("'sha256-") == text.count('<script>') >= 1 for text in pages.values())
    for word in ('unsafe-eval', 'frame-ancestors', 'report-uri', 'sandbox', 'http:', '*'): assert word not in CSP, word
    assert CSP.count("'unsafe-inline'") == 1 and "style-src 'self' 'unsafe-inline';" in CSP, 'inline is allowed for styles only'
    # What must fail: a script changed after hashing, a script added after, a script with src, a page with no policy,
    # with two, and one whose policy comes after a script.
    says = 'the Content-Security-Policy is missing, is not first, or does not match the inline scripts'
    fails(csp_check, 'x', built.replace("'use strict';", "'use strict';alert(1);"), says=says)
    fails(csp_check, 'x', tiny.replace('a()', 'c()'), says=says)
    fails(csp_check, 'x', tiny + '<script>c()</script>', says=says)
    fails(csp_check, 'x', app, says=says)
    fails(csp_check, 'x', tiny + csp_tag(tiny, 'x'), says=says)
    fails(csp_check, 'x', '<script>a()</script>' + tiny, says=says)
    fails(csp, tiny + '<script src="/x.js"></script>', 'x', says='found a script tag with attributes')
    fails(csp, tiny.replace('<meta charset="utf-8">\n', ''), 'x', says='expected 1 <meta charset="utf-8">')
    with tempfile.TemporaryDirectory() as d:
        f = pathlib.Path(d) / 'page.html'
        f.write_text('Mail hello@cimcity.app. <a>hello@cimcity.app</a> mailto:hello@cimcity.app?subject=x hello@cimcity.app, ?to=hello%40cimcity.app&su=x CimCity-win-arm64.zip 10.0.26100 site_<code> url(data:font/woff2;base64,WIN/ABCDEFGH12)')
        leak_check(pathlib.Path(d))
        for plant in ('WIN-ABCDEFGH12', 'win-abcdefgh12', '192.168.1.5', 'S-1-5-21-1', 'C:\\Users\\x',
                      '/Users/x', 'github.com/scotscottmca/x', 'a.b@example.com', '?to=a.b%40example.com&su=x',
                      'hello@cimcity.app.evil.com', 'hello@cimcity.app-evil.com', '?to=hello%40cimcity.app.evil.com&su=x', 'url(data:x;base64,AAAA" data-x="WIN-ABCDEFGH12"'):
            f.write_text('<p>' + plant + '</p>')
            fails(leak_check, pathlib.Path(d), says='lab identifier in page.html')
    print('self-check ok')


if __name__ == '__main__':
    self_check() if '--self-check' in sys.argv else build()
