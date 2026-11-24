"""Builds the CimCity logo, favicon and app icons into web/brand/.

    python3 web/brand/make_brand.py path/to/BricolageGrotesque[opsz,wdth,wght].ttf

Needs fonttools, Pillow and Playwright (Chromium). The font is the variable Bricolage Grotesque
from github.com/google/fonts (OFL); the wordmark is converted to paths so no font is needed to view it.
"""
import io, json, pathlib, sys
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from PIL import Image
from playwright.sync_api import sync_playwright

OUT = pathlib.Path(__file__).parent
INK, CREAM, BRICK = '#1E2A3A', '#FFFDF8', '#C9705A'

# Concept 1, "iso skyline": brick tower, amber low block, ink mid block. Drawn on a 64 grid,
# cropped to the 48x48 square at (9, 8) so it fills small icons. Solid faces only (no see-through).
BOX = '9 8 48 48'
THEMES = {'light': ('#1E2A3A', '#3B4656', '#6B7480'), 'dark': ('#F2EEE5', '#D2CEC4', '#FFFFFF')}
def mark(theme):
    left, right, top = THEMES[theme] if isinstance(theme, str) else theme
    return f'''<polygon points="36,8 46,13 36,18 26,13" fill="#E39A80"/>
<polygon points="26,13 36,18 36,50 26,45" fill="#C9705A"/>
<polygon points="36,18 46,13 46,45 36,50" fill="#9E4F3E"/>
<polygon points="46,30 54,34 46,38 38,34" fill="{top}"/>
<polygon points="38,34 46,38 46,56 38,52" fill="{left}"/>
<polygon points="46,38 54,34 54,52 46,56" fill="{right}"/>
<polygon points="20,26 28,30 20,34 12,30" fill="#F3C47A"/>
<polygon points="12,30 20,34 20,54 12,50" fill="#E8A33D"/>
<polygon points="20,34 28,30 28,50 20,54" fill="#C2832A"/>'''

def svg(w, h, body, extra='', box=None):
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{box or f'0 0 {w} {h}'}" width="{w}" height="{h}">{extra}{body}</svg>\n'

def wordmark(font_path):
    """'CimCity' as SVG paths in Bricolage Grotesque ExtraBold. Returns (paths for 'Cim', paths for 'City', width) in font units."""
    f = instantiateVariableFont(TTFont(font_path), {'wght': 800, 'opsz': 96, 'wdth': 100})
    cmap, gs, hmtx = f.getBestCmap(), f.getGlyphSet(), f['hmtx']
    x, parts = 0, {'Cim': '', 'City': ''}
    for word, sep in (('Cim', ''), ('City', '')):
        for ch in word:
            g = cmap[ord(ch)]
            pen = SVGPathPen(gs)
            gs[g].draw(TransformPen(pen, (1, 0, 0, -1, x, 0)))
            parts[word] += pen.getCommands()
            x += hmtx[g][0]
        if sep: x += hmtx[cmap[ord(sep)]][0]
    return parts, x, f['head'].unitsPerEm

def main(font_path):
    words, width, upm = wordmark(font_path)
    size = 31  # wordmark font size in logo units, next to the 48-unit mark
    k = size / upm
    tw = width * k

    lw = round(56 + tw + 2)
    def logo(theme, ink, city=BRICK):
        body = (f'<g transform="translate(-9 -8)">{mark(theme)}</g>'
                f'<g transform="translate(56 37) scale({k:.5f})"><path d="{words["Cim"]}" fill="{ink}"/><path d="{words["City"]}" fill="{city}"/></g>')
        return svg(lw, 48, body)

    files = {
        'cimcity-mark.svg': svg(48, 48, mark('light'), box=BOX),
        'cimcity-mark-dark.svg': svg(48, 48, mark('dark'), box=BOX),
        'cimcity-logo.svg': logo('light', INK),
        'cimcity-logo-dark.svg': logo('dark', CREAM, '#E39A80'),
        # Browser tab icon: the ink block turns light when the browser UI is dark.
        'favicon.svg': svg(48, 48, mark(('L', 'R', 'T')).replace('fill="L"', 'class="l"').replace('fill="R"', 'class="r"').replace('fill="T"', 'class="t"'),
                           '<style>.l{fill:#1E2A3A}.r{fill:#3B4656}.t{fill:#6B7480}@media (prefers-color-scheme:dark){.l{fill:#F2EEE5}.r{fill:#D2CEC4}.t{fill:#FFFFFF}}</style>', box=BOX),
    }
    for name, text in files.items():
        (OUT / name).write_text(text)

    # PNGs rendered by Chromium so they match the SVGs exactly.
    def page_for(svg_text, w, h, bg=None, pad=0):
        inner = svg_text.replace('<svg ', f'<svg style="display:block;width:{w - 2 * pad}px;height:{h - 2 * pad}px" ', 1)
        return f'<html><body style="margin:0;background:{bg or "transparent"}"><div style="width:{w}px;height:{h}px;display:flex;align-items:center;justify-content:center">{inner}</div></body></html>'

    shots = [
        ('cimcity-mark-512.png', files['cimcity-mark.svg'], 512, 512, None, 0),
        ('icon-192.png', files['cimcity-mark.svg'], 192, 192, CREAM, 14),
        ('icon-512.png', files['cimcity-mark.svg'], 512, 512, CREAM, 36),
        ('icon-512-maskable.png', files['cimcity-mark.svg'], 512, 512, CREAM, 80),
        ('apple-touch-icon.png', files['cimcity-mark.svg'], 180, 180, CREAM, 14),
        ('cimcity-logo.png', files['cimcity-logo.svg'], lw * 5, 240, None, 0),
        ('cimcity-logo-dark.png', files['cimcity-logo-dark.svg'], lw * 5, 240, None, 0),
    ]
    ico = {}
    with sync_playwright() as p:
        b = p.chromium.launch()
        for name, text, w, h, bg, pad in shots:
            pg = b.new_page(viewport={'width': w, 'height': h})
            pg.set_content(page_for(text, w, h, bg, pad))
            pg.screenshot(path=str(OUT / name), omit_background=bg is None)
            pg.close()
        for s in (16, 32, 48):
            pg = b.new_page(viewport={'width': s, 'height': s})
            pg.set_content(page_for(files['cimcity-mark.svg'], s, s))
            ico[s] = Image.open(io.BytesIO(pg.screenshot(omit_background=True)))
            pg.close()
        b.close()
    ico[48].save(OUT / 'favicon.ico', sizes=[(16, 16), (32, 32), (48, 48)], append_images=[ico[16], ico[32]])
    # Windows app icon for the desktop app: every size Windows asks for, each rendered at its own size.
    app = {}
    with sync_playwright() as p:
        b = p.chromium.launch()
        for n in (16, 20, 24, 32, 40, 48, 64, 128, 256):
            pg = b.new_page(viewport={'width': n, 'height': n})
            pg.set_content(page_for(files['cimcity-mark.svg'], n, n))
            app[n] = Image.open(io.BytesIO(pg.screenshot(omit_background=True)))
            pg.close()
        b.close()
    app[256].save(OUT / 'cimcity-app.ico', sizes=[(n, n) for n in app], append_images=[app[n] for n in app if n != 256])

    (OUT / 'site.webmanifest').write_text(json.dumps({
        'name': 'CimCity', 'short_name': 'CimCity', 'start_url': '/learn/cim/', 'scope': '/', 'display': 'standalone',
        'background_color': '#0E141C', 'theme_color': '#0E141C',   # the site's --bg; web/build.py --self-check compares
        'icons': [{'src': 'icon-192.png', 'sizes': '192x192', 'type': 'image/png'},
                  {'src': 'icon-512.png', 'sizes': '512x512', 'type': 'image/png'},
                  {'src': 'icon-512-maskable.png', 'sizes': '512x512', 'type': 'image/png', 'purpose': 'maskable'}]
    }, indent=2) + '\n')
    print('wrote', sorted(x.name for x in OUT.iterdir() if x.suffix != '.py'))

if __name__ == '__main__':
    main(sys.argv[1])
