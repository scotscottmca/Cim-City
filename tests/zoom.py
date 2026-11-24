# map zoom input. Ctrl+scroll and trackpad pinch (Chromium: wheel with ctrlKey) zoom the map, never the page;
# double-click zooms in; clicking a building centres it; + / - / 0 keys; zoom buttons visible wide and narrow.
import sys, pathlib
from playwright.sync_api import sync_playwright
from live import watch
url = (pathlib.Path(__file__).parent.parent / 'web' / 'dist' / 'learn' / 'index.html').resolve().as_uri()
errs = []
W = 'vb.w'
PAGE = '[visualViewport.scale, devicePixelRatio, scrollX, scrollY, document.scrollingElement.scrollTop]'
with sync_playwright() as p:
    br = p.chromium.launch(); watch(br, errs)   # no Content-Security-Policy violation
    for vw, vh in ((1280, 800), (420, 800)):
        pg = br.new_page(viewport={'width': vw, 'height': vh})
        pg.on('pageerror', lambda e: errs.append('pageerror: ' + str(e)))
        pg.goto(url); pg.wait_for_timeout(1200)
        tag = f'{vw}x{vh}'
        box = pg.locator('#zoom').bounding_box()
        if not all(pg.locator(s).is_visible() for s in ('#zIn', '#zOut', '#zFit')):
            errs.append(f'{tag}: zoom buttons hidden')
        elif box['x'] + box['width'] < vw * .7 or box['y'] + box['height'] > vh or box['x'] + box['width'] > vw:
            errs.append(f'{tag}: zoom control not bottom right: {box}')
        # Click a building on screen: it ends up centred in the free area.
        # A building on screen whose roof is what the canvas hit test finds there (nothing of the HUD over it).
        hit = pg.evaluate("""(() => { const s = vb.w / innerWidth;
            for (const b of M.blds) { const [x, y] = P((b.i0 + b.i1) / 2, (b.j0 + b.j1) / 2, b.h / 2), cx = (x - vb.x) / s, cy = (y - vb.y) / s;
              if (cx > 20 && cx < innerWidth - 80 && cy > 160 && cy < innerHeight * .6 && hitBld(x, y) === b && document.elementFromPoint(cx, cy)?.closest('#map')) return [b.idx, cx, cy]; }
            return null; })()""")
        if hit is None: errs.append(f'{tag}: no building on screen to click')
        else:
            bi = hit[0]
            pg.mouse.click(hit[1], hit[2]); pg.wait_for_timeout(900)
            got = pg.evaluate(f"""(() => {{ const b = M.blds[{bi}], [x, y] = P((b.i0 + b.i1) / 2, (b.j0 + b.j1) / 2, b.h / 2),
                {{ top, uw, uh }} = hudInsets(), s = vb.w / innerWidth; return [(x - vb.x) / s - uw / 2, (y - vb.y) / s - (top + uh / 2)]; }})()""")
            if max(abs(v) for v in got) > 4: errs.append(f'{tag}: clicked building off centre by {got}')
        if pg.evaluate('!sel') and hit: errs.append(f'{tag}: click did not select')
        pg.keyboard.press('Escape')
        if pg.evaluate('!!sel || !!document.querySelector("#sel polygon")'): errs.append(f'{tag}: Escape did not deselect the building')
        if hit:   # Directions lands at half the old zoom with the building in view
            pg.evaluate(f'showRoute(M.blds[{bi}])'); pg.wait_for_timeout(900)
            r = pg.evaluate(f"""(() => {{ const b = M.blds[{bi}], [x, y] = P((b.i0 + b.i1) / 2, (b.j0 + b.j1) / 2, b.h / 2);
                return [vb.w, x > vb.x && x < vb.x + vb.w && y > vb.y && y < vb.y + vb.h]; }})()""")
            print(tag, 'directions vb.w', r[0])
            if not r[1]: errs.append(f'{tag}: building out of view after Directions')
            pg.keyboard.press('Escape')
        page0 = pg.evaluate(PAGE)
        mx, my = vw * .3, vh * .35

        def wheel(dy, ctrl, pg=pg, mx=mx, my=my):
            w = pg.evaluate(W)
            pg.evaluate(f"document.elementFromPoint({mx},{my}).dispatchEvent(new WheelEvent('wheel', {{deltaY: {dy}, ctrlKey: {str(ctrl).lower()}, clientX: {mx}, clientY: {my}, bubbles: true, cancelable: true}}))")
            pg.wait_for_timeout(50)
            return pg.evaluate(W) / w
        r = wheel(-10, True)    # small pinch-out delta, 1:1 (exp(-0.1))
        if not .85 < r < .95: errs.append(f'{tag}: pinch wheel ratio {r}')
        r = wheel(100, True)    # Ctrl+mouse notch, capped at exp(0.5)
        if not 1.5 < r < 1.8: errs.append(f'{tag}: ctrl+wheel ratio {r}')
        # Real input through the browser: Ctrl+wheel must not page-zoom or scroll.
        pg.mouse.move(mx, my); pg.keyboard.down('Control'); pg.mouse.wheel(0, -100); pg.keyboard.up('Control'); pg.wait_for_timeout(100)
        if pg.evaluate(PAGE) != page0: errs.append(f'{tag}: page zoomed/scrolled: {page0} -> {pg.evaluate(PAGE)}')
        pg.evaluate('setVB()'); w = pg.evaluate(W)
        pg.mouse.dblclick(mx, my); pg.wait_for_timeout(700)
        if not .4 < pg.evaluate(W) / w < .6: errs.append(f'{tag}: dblclick ratio {pg.evaluate(W) / w}')
        pg.keyboard.press('Escape'); w = pg.evaluate(W)
        pg.keyboard.press('-'); pg.wait_for_timeout(700)
        if not pg.evaluate(W) > w * 1.5: errs.append(f'{tag}: "-" key did not zoom out')
        pg.keyboard.press('+'); pg.wait_for_timeout(700)
        if abs(pg.evaluate(W) / w - 1) > .02: errs.append(f'{tag}: "+" key did not zoom back in')
        pg.keyboard.press('Control+-'); pg.wait_for_timeout(300)
        if abs(pg.evaluate(W) / w - 1) > .02: errs.append(f'{tag}: Ctrl+- zoomed the map on the website (should stay browser zoom)')
        pg.keyboard.press('Escape'); w = pg.evaluate(W)
        pg.keyboard.press('0'); pg.wait_for_timeout(900)
        if abs(pg.evaluate(W) / w - 1) < .05: errs.append(f'{tag}: "0" did not fit the city')
        # with a tall tower open (200 residents, 20 floors of apartments) the map behind it stays where it is:
        # + - 0 and Ctrl+wheel over the apartments neither zoom it nor the page, and an apartment opens by keyboard.
        pg.evaluate("""(() => { const b = M.blds.find(b => b.c.n === 'Win32_Process'); b.c.i = Array.from({ length: 200 }, (_, k) => ({ Handle: String(k), Name: 'p' + k })); b.c.c = 200; openInterior(b); })()""")
        w, page1 = pg.evaluate(W), pg.evaluate(PAGE)
        pg.focus('#interior .apt[data-r="10"]')
        for key in ('+', '-', '0', '='): pg.keyboard.press(key)
        pg.mouse.move(vw * .3, vh * .5); pg.keyboard.down('Control'); pg.mouse.wheel(0, -100); pg.keyboard.up('Control'); pg.wait_for_timeout(200)
        if pg.evaluate(W) != w: errs.append(f'{tag}: zoom keys or Ctrl+wheel moved the map behind an open tower')
        if pg.evaluate(PAGE)[:2] != page1[:2]: errs.append(f'{tag}: page zoomed over an open tower: {page1} -> {pg.evaluate(PAGE)}')
        pg.keyboard.press('Enter'); pg.wait_for_timeout(200)
        if not pg.evaluate("document.activeElement?.dataset.r === '10' && !!document.querySelector('#interior .apt[aria-current=true]')"): errs.append(f'{tag}: Enter on an apartment did not open its resident')
        n = pg.evaluate("document.querySelectorAll('#interior .floor.stack').length")
        if n != 20: errs.append(f'{tag}: 200 residents are {n} floors, expected 20')
        pg.keyboard.press('Escape')
        print(tag, 'zoom box', box, '| page', pg.evaluate(PAGE))
        pg.close()
    br.close()
print('ERRORS:', errs or 'none')
sys.exit(1 if errs else 0)
