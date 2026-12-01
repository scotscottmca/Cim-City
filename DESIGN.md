---
name: CimCity
description: A WMI/CIM repository drawn as an isometric city you can walk into.
colors:
  civic-blue: "#1E4E8C"
  civic-blue-night: "#2F64B5"
  signal-amber: "#E8A33D"
  signal-red: "#E5533A"
  transit-teal: "#2FA897"
  brick: "#C9705A"
  brick-light: "#E39A80"
  ink: "#1E2A3A"
  ink-on-amber: "#1A1306"
  slate-muted: "#475163"
  sand-line: "#D6D0C4"
  sand-edge: "#8A8474"
  paper-panel: "#FFFDF8"
  paper-soft: "#EEE9DF"
  meter-track: "#E7E2D8"
  white: "#FFFFFF"
  night-text: "#E6EDF3"
  night-muted: "#A3ADBB"
  night-line: "#2E3A4B"
  night-edge: "#66758A"
  night-panel: "#141B25"
  night-card: "#111821"
  night-field: "#0F151D"
  night-soft: "#243041"
  night-link: "#8FB8FF"
  night-code: "#0A1017"
  site-bg: "#0E141C"
  site-bg2: "#121A24"
  site-line: "#243041"
  site-line2: "#3A4759"
  site-soft: "#C9D3E0"
  zone-core: "#8C96A3"
  zone-win: "#E8A33D"
  zone-msft: "#6F9BE0"
  zone-vend: "#2FA897"
  zone-sms: "#9B7BD6"
  zone-inv: "#D9608F"
  grass-day: "#7FAE52"
  grass-night: "#26382A"
  water-day: "#3F8FB8"
  water-night: "#122C42"
  asphalt-day: "#6F7283"   # Kenney City Kit Roads asphalt, as baked under the map's light
  asphalt-night: "#1D253E"
  gutter-day: "#595B69"    # the road kit's curb band
  gutter-night: "#161C31"
  sidewalk-day: "#CACFF1"  # the road kit's sidewalk band
  sidewalk-night: "#3D4B78"
  avenue-yellow: "#F4D35E"
  sign-cream: "#FFE7B0"
  outline-dark: "#10161F"
typography:
  display:
    fontFamily: "'Bricolage Grotesque', sans-serif"
    fontSize: "clamp(44px, 6.2vw, 72px)"
    fontWeight: 800
    lineHeight: 1.02
    letterSpacing: "-0.02em"
  headline:
    fontFamily: "'Bricolage Grotesque', sans-serif"
    fontSize: "clamp(30px, 4vw, 42px)"
    fontWeight: 800
    lineHeight: 1.1
  title:
    fontFamily: "'Bricolage Grotesque', sans-serif"
    fontSize: "17px"
    fontWeight: 700
  brand:
    fontFamily: "'Bricolage Grotesque', sans-serif"
    fontSize: "22px"
    fontWeight: 800
  body-app:
    fontFamily: "'IBM Plex Sans', system-ui, -apple-system, 'Segoe UI', sans-serif"
    fontSize: "14px"
    fontWeight: 400
  body-site:
    fontFamily: "'IBM Plex Sans', system-ui, sans-serif"
    fontSize: "17px"
    fontWeight: 400
    lineHeight: 1.55
  label:
    fontFamily: "'IBM Plex Sans', system-ui, sans-serif"
    fontSize: "12px"
    fontWeight: 400
  mono:
    fontFamily: "'IBM Plex Mono', ui-monospace, Consolas, monospace"
    fontSize: "13px"
    fontWeight: 600
rounded:
  swatch: "2px"
  sm: "6px"
  md: "8px"
  control: "10px"
  card: "12px"
  panel: "14px"
  sheet: "16px"
  site-xl: "24px"
  pill: "999px"
spacing:
  hair: "4px"
  xs: "6px"
  sm: "8px"
  md: "12px"
  lg: "16px"
  xl: "24px"
components:
  button:
    backgroundColor: "{colors.white}"
    textColor: "{colors.ink}"
    rounded: "{rounded.control}"
    height: "40px"
    padding: "0 14px"
  button-primary:
    backgroundColor: "{colors.civic-blue}"
    textColor: "{colors.white}"
    rounded: "{rounded.control}"
    height: "40px"
    padding: "0 14px"
  button-amber:
    backgroundColor: "{colors.signal-amber}"
    textColor: "{colors.ink-on-amber}"
    rounded: "{rounded.control}"
    height: "40px"
  button-small:
    rounded: "{rounded.control}"
    height: "32px"
    padding: "0 10px"
  site-button-primary:
    backgroundColor: "{colors.signal-amber}"
    textColor: "{colors.ink-on-amber}"
    rounded: "{rounded.card}"
    height: "52px"
    padding: "0 22px"
  chip:
    backgroundColor: "{colors.white}"
    textColor: "{colors.ink}"
    rounded: "{rounded.pill}"
    padding: "3px 10px"
  tab-selected:
    backgroundColor: "{colors.ink}"
    textColor: "{colors.white}"
    rounded: "{rounded.control}"
    height: "40px"
  toggle-pressed:
    backgroundColor: "{colors.civic-blue}"
    textColor: "{colors.white}"
    rounded: "{rounded.pill}"
    height: "40px"
  panel:
    backgroundColor: "{colors.paper-panel}"
    rounded: "{rounded.panel}"
  side-sheet:
    backgroundColor: "{colors.paper-panel}"
    rounded: "{rounded.panel}"
    width: "370px"
  card:
    backgroundColor: "{colors.white}"
    rounded: "{rounded.card}"
    padding: "12px"
  dialog:
    backgroundColor: "{colors.white}"
    rounded: "{rounded.sheet}"
    padding: "22px"
  toast:
    backgroundColor: "{colors.ink}"
    textColor: "{colors.white}"
    rounded: "{rounded.control}"
    padding: "10px 16px"
---

# Design System: CimCity

## Overview

**Creative North Star: "The Lit City Map"**

The product is a map first. A full-bleed isometric city (one canvas at every zoom, SVG only for overlays) fills the window; every piece of UI floats over it as a rounded, near-opaque panel with one soft shadow. Chrome is quiet so the city carries the colour: zoning hues, brick and glass facades, lit windows at night. Text is plain IBM Plex Sans; names that come from the machine (classes, namespaces, keys) are IBM Plex Mono; Bricolage Grotesque is reserved for the brand word and headings.

Two themes ship. Night is the default (nothing stored), day is the alternative, and a third choice, **auto** (Settings, "Day and night follow the clock", stored as `auto`), follows the viewer's local clock: day from 07:00 to 19:00, night the rest. The clock drives the cycle, not a timer or the data: it is what the viewer's own day looks like, it needs no setting, and it changes the map twice a day, so it costs nothing. `followClock` sets one timeout to the next boundary and calls `setTheme` there; nothing runs per frame. A fixed choice (Dark mode in the menu stores `dark` or `light`) wins over the clock. Auto is not the default: a visitor who stored nothing has always seen night, and the accessibility and smoke suites read that default, which would then hang on the time CI runs. A theme change is one repaint with no transition, in any motion setting, so reduced motion needs nothing more; it is never said in the live region. The first paint is already in the right theme: the HTML starts as night (`<body class="dark">`, `theme-color` `#141B25`), and a one-line script right after `<body>` takes the class off for a visitor who chose day, or chose auto between 07:00 and 19:00. Both themes swap UI tokens on `body` and map colours in `THEME_MAP`. The marketing site (`web/site/`) is night-only and reuses the same type, amber and link blue.

**Key Characteristics:**
- Map full-bleed, UI as floating panels (radius 14px, `0 4px 16px var(--shadow)`).
- Data names in mono, prose in sans, headings and brand in Bricolage.
- Colour encodes data (zone, traffic, transit line, counted/not counted), not decoration.
- Height encodes resident count; "pale, flat" means not counted yet.
- Every animation has a reduced-motion path.

## Colors

A sand-and-ink day palette and a blue-black night palette, with saturated data colours reserved for the map.

### Primary
- **Civic Blue** (civic-blue; night: civic-blue-night): primary buttons, pressed toggles, direction step numbers, day link colour.

### Secondary
- **Signal Amber** (signal-amber): the site's primary CTA, the app's amber button, Win32 zoning; text on it is ink-on-amber (8.5:1).
- **Brick** (brick / brick-light; `--brick` in the app, on `body` and `body.dark`, and on the site): the brand word "City" and logo roof. brick on day panel is 3.5:1, acceptable only at the 22px/800 brand size.

### Tertiary (data only)
- **Signal Red** (signal-red, `--red`): arrival step, selection pin, busy traffic, subway lines, the moving route marker.
- **Traffic reds**: warm `--warm` `#F08A3C` (load of 20% or more), hot load pill `--hot` `#B13A22`, a street with a hot building `--hot-street` `#B5503B`, ground glow `--glow` `rgba(255,90,54,.45)`. Every red is written once, in the app's `:root` rule. The canvas cannot read `var()`, so the script reads the four it draws from that rule (`RED`, `WARM`, `HOT_STREET`, `GLOW`). The brick facades in `PAL` and the logo's roof are artwork, not tokens.
- **Transit Teal** (transit-teal): the live/source dot and train lines.
- **Zone hues** (zone-core ... zone-inv): one per class prefix (`ZONES` in `web/index.html`). Buildings draw them at `shade(c, 1.15 / .9 / .7)` for top/left/right faces; the legend swatch is the base `c`.
- **Line colours**: `LINE_COLORS` (8 hues) cycle across transit lines.

### Neutral
- Day: ink text (14.3:1 on panel), slate-muted secondary text (7.9:1), sand-line borders (cards and dividers), sand-edge borders for the search field, chips and the drop zone (`--edge`, 3.5:1 or more on white, the panel and the drop fill), paper-soft/meter-track fills, white cards and fields, translucent paper panel `rgba(255,253,248,.97)`.
- Night: night-text (14.7:1 on night-panel), night-muted (7.6:1), night-line borders, night-edge control borders (`--edge`, 3.6:1 or more on the field, the panel and the card), night-card/field surfaces, night-link (8.9:1), panel `rgba(20,27,37,.96)`.
- Site: site-bg, site-bg2 bands, site-line/line2 borders, site-soft body copy (12.2:1), night-muted (8.2:1).

### Map colours (`THEME_MAP`)
Day: grass-day, beach `#E2D2A4`, water-day, asphalt-day, gutter-day, sidewalk-day, park `#7DAA4E`, lane dash `#F4F4F8` (the road kit's blue-grey and lilac palette), avenue-yellow. District ground by kind (`THEME_MAP.light.ground`): city `#C8C2B4`, suburb `#8DB45E`, industrial `#B9A88A`, port `#A9AEB3`. Night darkens each (grass-night, water-night, asphalt-night, gutter-night, sidewalk-night, ground `#3D3C3E`/`#2E4127`/`#463F34`/`#383E46`), multiplies facades by 0.7 and lights windows amber `rgba(255,205,110,.35-.84)`. Facade palettes per zone and district live in `PAL`; interior wall triples in `WALL`.

### Named Rules
**The Data Colour Rule.** Saturated hues mean something on the map (zone, heat, line, selection). UI chrome stays neutral except civic blue for "primary/on" and amber for the one main CTA.

**The Two Themes Rule.** Any new UI colour needs a day value and a night value as `body` / `body.dark` custom properties, and any new map colour needs both `THEME_MAP` entries.

## Typography

**Display Font:** Bricolage Grotesque (variable 200-800, fallback system-ui/sans-serif)
**Body Font:** IBM Plex Sans 400/500/600
**Label/Mono Font:** IBM Plex Mono 400/500/600

**Character:** A characterful grotesque for names and headings against a neutral engineering sans; mono marks anything that is literally a WMI identifier.

All three are self-hosted latin subsets in `web/brand/fonts/` (SIL OFL). The app declares `@font-face` inline (build.py inlines the woff2); site pages link `/brand/fonts/fonts.css`. No request goes to Google.

### Hierarchy
- **Display** (800, clamp(44px, 6.2vw, 72px), 1.02, -0.02em): site hero h1 only. Docs h1 is clamp(40px, 6vw, 60px)/1.05.
- **Headline** (800, clamp(30px, 4vw, 42px), 1.1): site section h2. Docs h2 26px.
- **Title** (700, 17px): side-sheet title; 15px/600 mono when the title is a class name. Stage h2 20px, interior card h2 18px.
- **Brand** (800, 22px; 18px on phones): the "CimCity" wordmark in the top bar.
- **Body** (app 14px; site 17px/1.55, docs 1.6, articles max 72ch): running text.
- **Label** (400, 12px, muted): chips, legend, table headers, meta lines; buttons and tabs at 600.
- **Mono** (600, 12-15px): floor numbers, resident names, load pills, addresses, lineage, code blocks (12px/1.55).

### Named Rules
**The Mono Means Machine Rule.** Class, namespace, property and instance names render in IBM Plex Mono; human prose never does.

## Layout

The app is one viewport (`html, body { overflow: hidden }`). Fixed overlays sit 12px from the window edges (8px under 820px): top bar (brand, source chip, search, tabs, toggles), side sheet at right (370px, below the top bar via `--top-h`), legend bottom-left, zoom bottom-right, banner 12px below the top bar (via `--top-h`, however many rows the bar has) and centred in the room left of the side sheet, toast centred 90px from the bottom, live stage centred (min(460px, 100% - 32px)). Internal gaps step 4/6/8/10/12/14/16px. The search field's flex-basis is 200px, so the top bar is one row from about 1180px wide (sample city); narrower, the toggles wrap to a second row and the banner and the side sheet move down with it.

Interior (`#interior`) is a full-screen scroll view: sky gradient, a tower column (flex 0 1 460px) and an info column (flex 1 1 420px), 24px gap, max 1400px. It never scrolls sideways, down to 320px wide: a resident's values, the directory table's cells, the Traffic report's names, the address, lineage buttons and line chips wrap anywhere (`overflow-wrap: anywhere`), and a resident's property names stay whole beside their values, and on phones the street line ends at the window's edges.

**Phones (max-width 820px):** search drops to its own row, layer toggles move into a menu (`.menu-btn`, 48px), banner hides, the side sheet becomes a bottom sheet (left/right/bottom 8px, max 58% height, radius 16px), zoom stacks vertically, the legend shows only when a layer is on and the sheet is closed. The overlay menu scrolls when it is taller than the window, and the top bar lies over the zoom control and the sheet (`z-index:6`), so the open menu is never under them.

**Short windows (max-height 420px; a 1280x1024 window at 400% zoom is 320x256):** the interior's header is not sticky, so it scrolls away with the page. With the phone layout as well (max-width 820px): the brand is its mark alone (the name stays for screen readers), so the top bar is two rows; the home sheet starts closed, and an open sheet ends 16px below the top bar instead of at 58%; the zoom control is a row above the closed sheet, the legend beside it (scrolling), and both give way to the open sheet; the top bar is above them, so its open menu covers them. Search, the city tabs, the menu button and the zoom control stay visible and uncovered at 320x256.

**Site:** `.wrap` max 1280px with 24px gutters; sections 80px vertical (56px under 640px); flex-wrap tiles/cards (gap 16/24px); three breakpoints: 640px for the page layout, 720px where the site menu collapses, and 1080px where the text pages and the contact page go to two columns. The app (820px wide, 420px tall) and the site keep their own breakpoints on purpose: the app is one viewport of floating panels and switches where the side sheet no longer fits beside the map; the site is a scrolling page and switches where its columns and its menu stop fitting.

## Elevation & Depth

UI is flat panels with one ambient shadow; the map supplies the real depth through isometric extrusion.

### Shadow Vocabulary
- **Panel** (`0 4px 16px var(--shadow)`; shadow `rgba(20,30,40,.25)` day, `rgba(0,0,0,.5)` night): every floating panel.
- **Sticky bar / interior card** (`0 2px 10px var(--shadow)`).
- **Dialog** (`0 10px 40px rgba(0,0,0,.35)`, backdrop `rgba(10,15,22,.55)`).
- **Site form card** (`0 20px 50px rgba(0,0,0,.45)`).
- **Map**: no filters and no shadows. A busy building gets a red or orange face (`#E5533A`, `#F08A3C`); the selected building gets a two-ring outline (white inside dark `#10161F`), brighter faces and a pin, drawn by `markSel()`.

## Shapes

Rounded rectangles throughout, radius growing with container size: swatch 2px, lineage/fno 4-6px, code and chevron 8px, controls 10px, cards 12px, panels 14px, dialogs and bottom sheet 16px; pills (999px) for chips, badges and load counts. Borders are 1px `--line`; the search field and chips take 1px `--edge` and the import drop zone a 2px dashed `--edge` border. The site steps larger on purpose (buttons 12px, tiles 16px, cards 20px, hero image and form 24px): its text is 17px against the app's 14px, and its blocks are bigger. Map geometry is strict 2:1 isometric diamonds.

## Components

### Buttons
- **Default** (`.btn`): field background, 1px line border, 600 weight, 40px min height. Hover darkens the border to `--text`.
- **Primary** (`.btn.primary`): civic blue fill, white text. **Amber** (`.btn.amber`): amber fill, ink-on-amber text. **Small** (`.btn.small`): 32px, 13px.
- **Link button** (`.linkish`): link colour, 600, underlined, offset 2px.
- **Disabled**: native `disabled` (Retry while busy shows "Retrying…").

### Tabs and toggles
- **Tabs** (`.tab`): two links in the `Cities` nav, not ARIA tabs. Transparent; the city showing has `aria-current="page"` and the `--on-bg` fill with `--on-fg` text (inverts per theme). On `/learn/cim/` and `/learn/configmgr/` each link points at the other page; a click swaps the city in place.
- **Toggles** (`.tog`, `aria-pressed`): pill, pressed = civic blue fill. A toggle that is unavailable keeps `aria-disabled="true"` and answers with a toast (Traffic on a live city without the `traffic` capability).

### Chips
- **Chip** (`.chip`): pill, 1px `--edge` border, field background, 12px, 3px 10px. The source chip carries a status dot: teal = data/live, hollow muted ring (`.dot.off`) = disconnected.
- **Zone badge** (`.zbadge`): pill tinted with the zone colour, ink text.
- **Line chip** (`.lchip`, interior platform): 40px, dark `#222B37` with a bullet ringed in the line colour; hover border sign-cream.

### Cards / Containers
- **Panel** (`.panel`): translucent panel colour, radius 14px, panel shadow.
- **Card** (`.card`): 1px line border, radius 12px, 12px padding, `--card` fill. Inside the interior, cards drop the border and take the panel fill and the small shadow, 16px padding.
- **Meter** (`.meter`): 8px track, radius 4px.
- **Code** (`pre.code`): `--code` fill, `#E6EDF3` mono 12px/1.55, radius 8px.
- **Kicker** (`.kicker`): the 12px muted meta line. It has two uses, and both are part of the system. As data: an address, a namespace, a line's type, the live source. As a label: the small line that names the block below it ("Directions", "Built on (inheritance)", "Resident on floor n"). In the side sheet a view's kicker is its `h3` (`.kicker.bh`), which takes focus when the view opens; in the interior it is a `span` directly above the `h2` or the block it names. A kicker never carries the title: the name is in `#sideTitle` or in the card's `h2`.
- **Status glyphs** (live stage only): `✓` loaded, `–` skipped, `…` loading. They are text, `aria-hidden`, and the words beside them or the heading say the state. These three are the whole set: a new state gets words, not a new glyph, and the glyphs are not used outside the stage.

### Side sheet
Right-hand panel (370px) with a header button (`#sideToggle`, min 50px) holding the title and a 30px chevron that rotates 180deg when collapsed (`.collapsed` hides the body). Body scrolls, 12px gaps. Bottom sheet on phones. The body is not a live region. Every panel change goes through `setSide`, which says one line in `#liveSay`: the line its caller passes ("Downtown: 94 buildings.", "Win32_Process: 214 residents.", "Directions to Win32_Process: 4 stops.", "Win32_SessionProcess: Subway in Downtown."), else the panel title (the towns list says its title, also when a city loads or the tab changes); an empty line says nothing, which is how a panel drawn again in place stays silent (a route after a theme change, a building after a ride). Text changed in place afterwards is silent, with one exception: a live building opened before its count is known ("Win32_Service: Not visited yet: enter to count residents." or "Win32_Service: Loading residents.") has its first answer said once ("Win32_Service: 40 residents.", "Win32_Denied: access denied."). A read that failed (a timeout, a provider failure) is "couldn’t be read" in the chip, the list and the line ("Win32_Slow: couldn’t be read."), never "unknown residents"; beside it are "access denied", "not read live" and "not supported here". While a retry is in flight the chip says "Loading residents…", and the retry's answer is said once. Lines said in one run of script are joined as sentences ("Welcome to the sample city. Directions to Win32_Service: 5 stops."; a line ending in "…" is a sentence too), and a repeated line is said again.

**Drill-down (`.lvl`):** the home panel's town list opens a town (title = the town, a small **← All towns** button, a card headed "Neighborhoods in ..."), a neighborhood opens its buildings ("Buildings in ...", a `ul` of `.linkish.mono` buttons, each with its residents text in a muted `.cnt` inside the button, so it is part of the name), and a town that is one neighborhood opens its buildings at once. Lists longer than 200 show 200 and a **Show n more** button with "200 of 300 shown". A neighborhood with no buildings says "No buildings here." (and, when its classes are all associations, where they are). A building's own panel starts with a small heading (`h3.bh`, `tabindex="-1"`: the visible address, read as class name, town and namespace, street, without the separator dot) and ends with **All buildings in ...**, the way back to its list. The directions panel and a transit line's panel start with the same kind of heading ("Directions to Win32_Process"; "Win32_SessionProcess, Subway in Downtown"). A click on a town or neighborhood button still moves the map there. The drill-down's buttons are at least 24px tall (WCAG 2.5.8), 40px on phones (max-width 820px), and long class names wrap.

### Dialog
Native `<dialog>`: radius 16px, max min(720px, 100% - 24px), body `.dlg` 22px padding, max 85vh. `.onlylive` / `.nolive` swap content when the dialog has `.live`. Import drop zone `.drop`: 110px min, dashed `--edge` border, highlighted `.over` with link colour. The file chooser (`#file`, screen-reader only) is inside the label, so the label shows the focus ring when the chooser has focus.

### Banner, toast, stage
- **Banner** (`#banner`): panel of at most 640px, 13px, one line of context about the city, below the top bar and centred in the room left of the side sheet, so it covers no control at any width; hidden on phones.
- **Toast** (`#toast`): inverted (`--on-bg`/`--on-fg`), 13px, auto-hides after 3.2s. Used for blocked/empty actions and lost connection. It is for the eye: `toast()` also says its text in `#liveSay`, so `#toast` is no live region of its own. While the Data dialog is open, `#toast` and `#liveSay` are inside it (moved in after `showModal()`, moved back on `close`; `#liveSay` is emptied before each move, so no old line is read in its new place): a modal dialog makes the rest of the page inert, so outside it a toast is neither seen nor announced.
- **Stage** (`#stage`): centred panel during live loading; while `body.staging`, side, legend, zoom and banner hide.

### Text pages
`/docs/`, `/docs/live-contract/`, `/privacy/` and `/terms/` share the `web/docs.html` shell. From 1080px wide the article is two columns inside `.wrap`: the text at its 72ch measure on the left (title, lede and date included), and the **On this page** list (a `<nav>`, at most 300px wide, flush with the right edge of `.wrap`) sticky 24px from the top, scrolling on its own when it is taller than the viewport. 1080px is the narrowest width where 72ch, a 48px gap and a list of at least 220px fit with a 15px scrollbar. Below 1080px there is one column and the list is closed behind a 44px **On this page** button (open at every width without JavaScript); when the width crosses 1080px with focus on the button, focus moves to the first link in the list. A page with no `##` headings and no `.side` card has no right column. Focus ring in `main`: the same 2px amber outline as the menu. No scroll-spy.

`/contact/` (`web/contact.html` in the same shell, no list; from 1080px its template section is a card in the right column, with the list's look but 440px wide and not sticky, its right edge on the container's; between 1080px and about 1270px the left column narrows (544px at 1080px, 529px with a classic 15px scrollbar) to keep a 48px gap; and below 1080px it follows the options in one column) is the only page with mail links: the address in Plex Mono 20px with a **Copy address** button (hidden without JavaScript, answer in an `aria-live` line), then five 44px link rows as wide as the text column (the four webmail ones carry a visually hidden "(opens in a new tab)") (site-bg2, site-line2 border, radius 12px): the default mail app, Gmail, Outlook.com, Outlook for work or school and Yahoo Mail. All five carry the one prepared email from `CONTACT` in `build.py`, which the page also shows as text. The menu, the footer and the docs link to `/contact/`, never to `mailto:`.

### Site menu and footer
One header and one footer on every site page (`/`, `/docs/`, `/docs/live-contract/`, `/privacy/`, `/terms/`, `/contact/`), defined once in `web/chrome.html` and put into both shells by `build.py`; the app has neither. `/404.html` (`web/404.html` in the docs shell, served for a path that is not there) has both and marks no link. Header: logo, three groups (`<details name>` disclosures: How it works, Cities, About; 15px, site-soft, 44px tall, dropdown on site-bg2 with a site-line2 border and the form-card shadow) and the amber **Open the city** button. Up to 720px a 44px menu button opens the whole menu in the page flow: the three groups, then the button, in the same order as the markup and the Tab key. The current page has `aria-current="page"` (bold, amber bar). Focus ring: 2px amber outline, offset 2px (near-white on the amber button). No animation.

### Live-mode states
- **Source chip text:** `Connecting…` → `Loading <machine>… (n of N)` → `Live: <machine>` (+ link button `Loaded n of N (k skipped)`) → `Disconnected: <machine>` (dot goes hollow).
- **Stage:** per-namespace list (loaded / skipped (why) / pending); all failed → message + Retry (primary) + Back to sample; host gone → message + Back to sample.
- **Building, not counted:** fixed 3-floor height, fill = building colour mixed 70% toward `#E4E6EA` (day) / `#5A6170` (night), no windows or roof details. Where Kenney's art is drawn, its model at that height in greyscale under a 60% wash of the same pale colour (cut once per model and theme), with no roof tint or crown. Flat fills only, no opacity or dashed outlines (performance). Legend reads "Tall = counted live. Pale, flat = not counted yet."
- **Building, counted:** grows to its floor height (`floorsOf`); an entered building animates the growth over 200ms ease-out cubic; background counts and far views jump.
- **Interior status:** `Loading residents…`; denied (run as administrator), timeout (names the timeout, offers Retry), skipped (not read live), gone (lost connection); unknown errors show the detail, Retry and a "What this means" link to `docs/live-contract.md`.
- **Resident arrivals:** new floors slide in from the left (`arrive` .5s ease-out), leaving floors slide right and fade (`leave` .3s ease-in); focus follows its resident or falls back to the lobby. A resident whose key stayed and whose values changed between two polls (another process under the old Handle) is drawn again like an arrival, without a line said.
- **Interior watch lines:** what changed in the open building is said in `#liveSay` in one short line ("Win32_Process: 3 arrived, 2 left, 151 residents."; a count alone: "Win32_Process: 152 residents."), at most once every 10 seconds (`SAY_GAP`): a building that changes on every poll adds its arrivals and departures up into the next line, the last changes are said when the 10 seconds are over, and a poll that changes nothing says nothing. A line still waiting is dropped when the interior closes, the host is gone or the tab is hidden.
- **Resident changes:** a resident whose properties changed is updated in place; its floor gets a GOLD `#F2C14E` border and 3px glow that fades out (`changed` 1.5s ease-out, kept across re-renders by a negative delay). The open resident's table shows the new values at once and is read again by key; `#liveSay` says "<resident> changed." only for the open resident, under the same 10-second rule.

### Interior tower (signature)
A building opened as a vertical tower: sign (ink, sign-cream mono text, 3px avenue-yellow border), mast, wall from `WALL[zone]`, floors as 52px dark translucent rows (floor number, resident name, load pill; `.load.hot` red `#B13A22`), lobby with doors, street line, and a dark platform of line chips. Current floor: sign-cream border. A tower has at most 20 floors (`TOWER_FLOORS`): above 20 residents a floor is an apartment block (`.floor.stack`, a mono label such as "Apartments 41-48" over a grid of 150px-minimum `.apt` buttons, 40px tall, number then name, load pill from `data-load`), one resident per apartment, current apartment sign-cream border.

## Do's and Don'ts

### Do:
- **Do** take colours from `body` / `body.dark` custom properties in the app and from the page `:root` on the site.
- **Do** put WMI names in IBM Plex Mono.
- **Do** keep touch targets at 40px+ (44px zoom buttons, 48px menu button on phones; the side panel's town, neighborhood and building buttons, on the home list and in the drill-down, are 40px on phones and at least 22px with a pointer: 24px in the drill-down).
- **Do** give every animation a `prefers-reduced-motion` path (CSS media query or the `matchMedia` checks in JS).
- **Do** announce state changes through the existing live regions (`#liveSay`, which `toast()` also writes to, and `#importMsg`).

### Don't:
- **Don't** add an SVG node or a DOM element per building; the canvas paints every building (about 9,000 on a big machine), with zone colours from `ZONES`.
- **Don't** use saturated data colours for UI chrome.
- **Don't** add a fourth font family or load fonts from a CDN.

## Map rendering

Constants in `web/index.html`:
- Tile half-width `W = 20`, half-height `H = 10` (2:1 isometric), floor height `FL = 6`. Projection `P(i, j, z) = [(i - j) * W, (i + j) * H - z]`.
- Floors: `2 + round(log2(count + 1) * 2.2)`, max 28; CIM_ fixed at 4; suburbs max 3, industrial/port max 5; vendor in city min 14; unknown 3.
- Faces: left `shade(col, .86)`, right `.68`, top `1.12`, times `TM.face` (1 day, .7 night).
- **Kenney art:** at street and mid zoom the map draws sprites baked from [Kenney](https://kenney.nl)'s CC0 kits: City Kit Commercial, Suburban and Industrial, City Kit Roads (site props, and the curbs' bands and colours), Car Kit, Mini Characters, Nature Kit (trees, bushes and the ground's small things), Train Kit (the trains and the track), Building Kit, Retro Urban Kit and Factory Kit (the station and the goods yard), Watercraft Pack (boats, buoys and cargo), Pirate Kit (the piers' platforms and a port's sand), Fantasy Town Kit (hedges, a fountain, a cart) and Survival Kit (a camp, barrels, a signpost).
  - **Baking:** `node tools/art/bake.mjs` unpacks the kits from the owner's own zips from kenney.nl into `tools/art/kits` (git ignores it): the licensed Kenney Game Assets All-in-1 3.8.0, and Mini Characters 2.0 by itself, because the pack still has 1.0 with no worker. Both are SHA-256 pinned. Set `KENNEY_PACK` and `KENNEY_MINI` to their paths the first time and whenever a kit is added; nothing is downloaded, and neither a build nor the exe needs the zips. `tools/art/bake.html` then renders every model with three.js at the map's own projection (2:1, elevation 30°, from +i +j) and light (from −i +j, so shadows fall to +i −j), on a shadow-catching ground. It packs the results into sheets in `web/brand/art/`: `<sheet>.png` and `art.json` (`{ sheet: { sprite: [x, y, w, h, anchor x, anchor y, height] } }`). Commit both; the build copies them with `brand/`.
  - **Sheets:**
    - `city-<zone>-<day|night>`: the commercial kit's 19 buildings with their walls repainted in the zone's colour (`core`, `win`, `win2`, `msft`, `vend`, `sms`, `inv`).
    - `sub-*` and `ind-*`: houses and industry, in the kits' own colours.
    - `indp-*`: the Industrial kit's 17 other models (tanks, a water tower, chimneys, containers, solar panels, windmills), at the buildings' scale.
    - `nat-*`: 12 trees and 3 bushes at one scale, and 17 flowers, tufts, rocks, mushrooms, a stump and a log half as big again. The kit's mint leaves and grass are repainted in the map's greens, and its all-metal materials are made matt.
    - `rail-*`: everything that pulls a train, in 4 headings (3 steam engines, 3 diesels, a boxcab, 3 trams, and the cab car of 5 electric passenger sets); everything pulled, in 2 (11 wagons, 2 coaches, the boxcab's 2 cars, and each set's 2 other cars); the track as tiles (a straight along i and along j, the small corner in its 4 turns, and the kit's bare rails along i and along j for a road crossing); and the station and the goods yard, each by the side its track is on (4). All at the buildings' scale. The Train Kit has neither a station nor a yard, so each is a scene of other kits' pieces. The station: the Building Kit's floor tiles for a platform, its columns and flat roof for a canopy, the Industrial kit's vaulted hall, the Retro Urban kit's bench, and two people. The goods yard: the Building Kit's floor tiles for an apron, the Factory Kit's crane with its jib over the track, its crates, a conveyor, a hopper and a warning light, the Industrial kit's containers, and two workers.
    - `port-*`: 14 boats and 4 houseboats small enough to moor, a tow boat and 3 cargo ships, each in 4 headings and cut off at the waterline so they sit in the water; 2 buoys; 5 pieces of cargo; and a pier 4 and 5 tiles long. The Watercraft Pack has no dock: a pier is its ramp and the Pirate Kit's platforms in a row.
    - `veh-*`: crew truck, van, sedan, taxi, police car, ambulance, garbage truck and SUV, each in 4 headings.
    - `ppl-*`: 7 people in 4 headings.
    - `site-*`: a lot going up in six stages, and the yard.
    - Night: the glass glows and every other part is unlit.
  - **Choosing a model:** the kit comes from the type (`KIT_OF`: houses from suburban, sheds, factories and works from industrial, the rest from commercial). The model is picked by the class name (`artFor`) from every model within a floor of the data's height, or two floors when the class has no count, and never from fewer than eight (downtown: three with a count, six without). So a quarter of equal heights still shows a mix.
  - **Town edges** (`townEdges`, the `edge-*` sheets): a town has no wall or pavement round it. What lies round it is Kenney's pieces, placed last from a seed of their own, and none of it is a class: nothing there can be opened.
    - **Tree line:** a broken line of trees and bushes along the outside of the outer road, from the open ground before its curb to two tiles out, further at the corners. Here and there the Fantasy Town kit's hedge runs along it, repainted in the map's leaf green as the Nature Kit's leaves are. Sparse where a port meets its sand.
    - **Land by kind:** in the three cells out from a town, each piece a 2 × 2 cell (a lot, `M.lots`) holding one baked scene. A suburb has fenced fields: the Nature Kit's dirt rows, crops and rail fence, with the Fantasy Town kit's cart or the Car Kit's tractor. An industrial town and a port's landward sides have rough ground: the Nature Kit's grey stones, the Industrial kit's solar panels or tanks, the Survival Kit's barrels. A port's seaward side has sand to the beach: the Pirate Kit's sand patch and rocks with the Nature Kit's palms. A city has one or two parks: the Fantasy Town kit's fountain, low hedge and benches.
    - **Outskirts:** a Suburban kit house in a fenced garden here and there beside a straight road within 8 tiles of a city or a suburb; a Survival Kit signpost at the first cell of a road out of any town; and a camp or two (the Survival Kit's tents, fire and logs) where the woods are, away from every town.
    - **Rules:** a lot is open, level, dry ground: no road, track, river, hill or beach, in no town or depot, off every platform, yard, pier and other lot. With no room there is none. Wild trees and ground props make way for a lot. A town added while the map is open clears the lots, hedges and signposts under it and its road.
  - **Trees and yards:** `natOf` picks a tree's sprite by its seed: broadleaf in towns and parks, bushes for shrubs, and woods that are mostly pine with broadleaf stands. In a park lot of an industrial estate or the port, two of the three trees are a big and a small `indp` model. Lamps stay drawn. The drawn tree stands in far out and until the sheet loads.
  - **Ground:** `M.props` scatters the small Nature Kit models by seed: tufts over open country, flowers in meadows, parks and town greens, a few rocks, and stumps, logs and mushrooms in the woods; never on a road, a lot, the river, the rail or the beach. They are painted under everything that stands, at street and mid zoom only.
  - **Rail and port** (`railPort`, after the terrain, from a seed of its own; all of it in `m.art`, painted as items in the buildings' order, at street and mid zoom only):
    - **Lines** (`railLines`, in `terrain`, after the roads and before the river): each is a run of 2-tile cells.
        - **Passenger line:** from the centre (the biggest town of kind city) to where people live: the nearest suburb town, or with no suburb the next biggest town. At each town it ends in a quarter's square, the paved space with shrubs at the top of a quarter: for a quarter on the town's west or east edge, up to four cells along the lower half of the square (short of a radio mast), straight over the edge avenue and three cells on. A town with no square it can use has a stub three cells straight out of a side instead.
        - **Freight line:** from the port town to the nearest industrial town, between stubs three cells straight out of a side of each. A region with no such pair has none.
        - **Branch:** a second passenger line, laid after the freight line: from another square of the centre, straight through the square of a town no line serves yet (a square that spans the town from its west avenue to its east one, with no radio mast), and on to a square of another such town, or a stub outside it. It has three stations: one at each end and one in the square it runs through. The through town is one of the three nearest the centre and the far end one of the two nearest that; with no such way there is no branch.
        - **Loops:** a ring round a town that no line serves after the branch, as close to it as it fits (3, 5 or 7 tiles out), its station on the side of the track nearest the town. One loop to about five towns, four at most; a city of one town has a loop and nothing else.
        - **Rules:** but for a passenger line's end in a square, a line keeps a cell clear of every town, depot and other line, and off the beach. It may cross a straight piece of road straight across; it never runs along a road or turns on one. The way between two ends is the cheapest by cells, turns and road crossings. The river is laid afterwards and crosses a line as it crosses a road: straight across a straight cell, with a bridge.
    - **Track:** the Train Kit's, a tile on every cell of a line. At the train's scale (half a tile a unit) a straight is exactly one cell, and the small corner is a quarter turn of 1 tile about the cell's corner, so each is baked round the cell's middle and they join with no gap. The kit has no bed: the track lies on the grass, or on a square's paving. It has no level crossing either: on a road cell the tile is the kit's bare rails (`xing-*`), so the asphalt shows between them. A line's `path` is the middle of its track, round each bend: where its train runs. Far out, and until the sheet is in, a line is one stroke. A rail bridge's deck is still drawn in code.
    - **Furniture** (kind `post`): the kit has no crossing gate, signal or buffer stop, so other kits' pieces stand in until it has (#75). At a road crossing, on each side of the track and beside the road: the Retro Urban kit's striped barricade (`gate-*`) and City Kit Roads' warning sign with its traffic light (`xsign`). At each end of a line between two places: the Retro Urban kit's concrete block across the track (`buffer-*`). Beside the track three cells from each end, or two cells before a loop's station, where the track is straight, off a road and clear of a platform: the traffic light alone (`signal`).
    - **Stations and yards:** a passenger line has a station at each end, beside its first two cells, and a branch one more in the square it runs through; a loop has one, at the middle of a side; a freight line has a goods yard (3.2 by 1.6 tiles) at each end instead. The platform (3.1 by 1.2 tiles) is on the side of the track away from the eye, or else the other, never on a road, on another platform or yard, or within reach of any track. It is in no town, but where its line ends in a square it is in that square, and the square's shrubs make way for it and the track. An end or a loop with no room has none. Trees and ground props keep off both.
    - **Trains:** one a line, its cars `CAR` (1.5 tiles) apart on the line's path, standing at the start of the line or at the loop's station. A train between two places is no longer than the track from an end of its line to the first road there, so it never stands across one. What it is follows from its line:
        - **Passenger line:** one of Kenney's five electric sets, a cab car at each end facing out and two or three of the set's own cars between.
        - **Freight line:** the same diesel at each end, facing out, and three or four wagons between.
        - **Loop:** one engine, in front: a steam engine with two or three coaches, the boxcab with its own cars, or a tram by itself.
      A line between two places is run both ways with no car turning round, which is why it has an engine at each end; a loop is run one way round.
    - **Piers:** a port is a town of kind `port`, or a port estate (ConfigMgr's wharves and docks). When its town's seaward edge is within `DOCK_REACH` (14 tiles) of the coast, it gets a pier to about 5 tiles of its width on the shore due south of it: its foot on the wet sand, its head over the shallows, and never within `MOUTH` + 2 tiles of the river mouth. At each pier one or two boats are moored beside the head, one or two pieces of cargo lie on the sand at the foot, and a buoy floats off the end.
    - **Boats at sea:** four to nine by the region's width, with or without a port: small boats 3 tiles or more off the shore, ships 6 or more, each wholly on the water, clear of the river mouth, the piers and each other. No boat is on the river, so none is at a bridge. Each has a round to sail (`route`): four legs from where it lies, ahead first and turning the same way at each corner, the widest that keeps it off the shore and the piers and clear of the other boats and their rounds. A boat with no room for one lies still.
    - **Running** (`ridesSync`, `runTrain`, `sail`): with Life on and animation effects on, the trains and the boats at sea move, as Kenney's sprites on a layer of their own under the crews' (`#rides`), at the map's own scale; the standing ones are then left out of the picture. Nothing in the data drives them. A train on a line between two places runs to the far end, waits 5 s, and runs back, the engine at that end leading; a train on a loop runs once round to its station, waits, and goes round again. Each gathers speed over 5 tiles and slows over as many, and buildings in front of it hide it. A boat sails its round over and over: speedboats fast, ships slow. Far out the layer is hidden. Life off, animation effects off (as the screenshots are taken), another theme or another city: they stand where the model put them.
    - **Boathouses:** the pack's four "boat-house" models are houseboats, so they are moored at the piers and not stood in the port's yards.
  - **Water, in code:** the kit's river tiles are square and flat and the road kit's bridge is a raised deck, so neither fits a curved river and flat roads. The river is strokes (dark bank, sand bank, shallows, water, two faint lines of flow) that flare to a mouth; the shore is sand, wet sand, shallows and a line of foam; a bridge is a stone wall under a coping between two piers a side, with the deck's shadow on the water. Far out only the banks, the water and the shore's bands are drawn.
  - **Drawing it:** `stamp` draws the sprite and stretches only its band of plain wall, so a tower reaches the data's height while its roof and ground stay true; a sprite with no such band is drawn as it is. The height drawn (`b.vh`) is what the outline, hover, clicks and the Life masks follow.
  - **What stays as before:**
    - Overlays and states: a busy or landmark flat city roof is tinted over the sprite (a pitched roof keeps its flag and the ground glow), and antennas and flags (`crown`) stand on it. Zoning, boarded-up buildings and the far view keep the drawn blocks; an unknown height is the pale model (see Building, not counted).
    - Fallback: until a sheet arrives, or if it never does, the drawn buildings stand in.
    - Construction: a building going up is the site sprite for its stage, and there is no crane anywhere.
  - **Memory:** a sheet is fetched the first time something on screen needs it. A theme switch drops the other theme's building, rail and port sheets, but Life's sheets stay in both themes (under 1 MB). Sprites are baked at `ART_S = 3` px per map unit: sharp to mid zoom, a little soft at the closest. All sheets decode to about 95 MB, one theme's to 47 MB, and a Windows city uses about 39 MB (the rail and port sheets are 9 MB of it). Options if that is too much:
    1. Bake at `ART_S = 2`: about 55% less, softer up close.
    2. Bake only the zone colours a city has, and keep the walls' colour by a mask pass at run time instead of a sheet per zone (`sms` and `inv` are ConfigMgr only).
    3. Split each sheet into a near (`ART_S = 3`) and a mid (`ART_S = 1.5`) copy, and hold only the one the zoom needs.
    4. Drop the night sheets and darken the day ones at run time (a dark layer clipped to each sprite), losing the lit windows.
- **Building types:** `typeOf(b)` picks the type from the district and the floor count at paint time. It is never stored, so a recount changes a building's type in place and nothing moves. The class name picks between types that fit equally.

  | District | Floors | Type |
  |---|---|---|
  | Industrial, port | up to 2 / 3 to 4 / 5 | shed (ribbed cladding, a roll-up door, roof skylights) / factory (ribbed walls with a high band of glazing, two loading docks, a sawtooth roof glazed toward +i, a vent) / works (the same walls, a roof tank, two stacks banded red with smoke drifting right) |
  | City, suburb | 2 | bungalow (one tall storey, a low hipped roof) or house |
  | Suburb | 3 | house (a gable roof and a chimney) or terrace (two houses a lot, a lower gable along the street) |
  | City | 3 | house, shop or terrace |
  | City | 4 to 8 | apartments (balconies, a water tank), office (ribbon windows), or, up to 5 floors, a shop (striped awnings over a lit front) |
  | City | 9 to 16 / 17 and up | high-rise (punched windows, a roof box) / skyscraper (a curtain wall, a setback crown, a mast with a red light) |

  **Facades** (`kit()`): a dozen small window patterns, drawn once per theme at `SU = 128` px a tile and `SV = 16` px a height unit, and laid on each face with a skew. They are see-through over the face's own colour, so one pattern serves every colour and overlay.
  - By day the glass is dark with a light pane.
  - At night about half the windows are lit, and each building has its own brightness.
  - Houses and terraces have doors on the street face.
  - Windows sit in the wall: a reveal in shadow along the top and left, a lintel above and a sill below. Grid and apartment walls show their floor slabs.

  **Light and depth** (from `px ≥ .4`): every building casts a shadow on the ground, falling to the right (+i, −j) as long as its height / 40 tiles, all in one fill (`rgba(24,34,48,.24)` by day, `rgba(0,0,0,.18)` at night); walls darken in two steps over the bottom 3 units; a flat roof has a parapet (its inside 13% darker); the near corner has a 16% white edge.

  **Roofs** (`roofOf`) take the Traffic or landmark colour when a building has one. Zoning, a building going up and a boarded-up building stay plain blocks.
- **Street lamps and shrubs:**
  - A lamp at every other lot corner along each street, with a warm pool of light at night.
  - Two shrubs in each suburb front yard, and a planter in front of a third of city lots.

  They show from `px ≥ .4` and are painted in order with the trees.
- **Shop signs:** a shop has a sign board over its awning on both street faces. It shows the class's short name in capitals (`CIM_Battery` becomes BATTERY), drawn in the face's skew, in one of five board and lettering pairs picked by the name. It shows from `px ≥ .9`.
- **Streets and sidewalks: Kenney roads.** Every road is City Kit Roads' road, one Kenney tile = 2 map tiles = a lot (`ROW_W = AVE = 2`): row streets, closes, avenues, ring roads, roads between towns, the yard's and the rank's roads. No other width exists.
  - **The network** (`roadNet`, `M.net`): roads are 2 × 2 cells on a lattice (even corners; an estate's edges are even, a town's edge is one tile (`RIM = 1`) of open ground outside its ring road, so its edges are odd; a town has no plate, wall or pavement round it). A cell's road neighbours are its arms (+i, +j, −i, −j); their pattern is the piece drawn there (`pieceOf`): straight, bend, T, crossroads or end. Nothing else exists on any map: two roads never lie side by side (no 2 × 2 block of road cells), and the tests build both samples, 20 generated regions and a town added live to check it.
  - **Drawn in code** (`roadPaint`), from `px ≥ .4` in full, asphalt only further out: asphalt (`asphalt-*`); on every side that is not an arm a gutter band (.2 tile) and over it a lilac kerb band (.2 tile, `sidewalk-*`) raised `KERB_H = 1.5` map units with its face toward the viewer; a corner square of each between two arms; thin white centre dashes (`lane dash`) on straights only, a tile long and a tile apart; a bend is a quarter circle about its inner corner; an end is closed by a kerb (Kenney's square road-end). Proportions read off City Kit Roads' `road-straight` rendered at the map's projection. Drawn rather than baked, so traffic (`--hot-street` on a hot row's cells), zoning, night and the underground view work on them and they stay sharp at any zoom.
    - Why not tile sprites: the roads are flat colours; drawn pieces look the same as the baked tiles and keep every map mode.
  - A street row with no buildings is park and no road (no junction into it, no zebra, no lamps). A building that later takes a lot there makes it a road (the network is rebuilt).
  - One street, one name: a street is a base class, and it has a row (or rows) of its own, so no road carries two streets. Each street (or close) carries its name once, centred on the houses of its first row; a name too long for its row gets smaller type (down to 6 px from 8.5), then wraps onto more lines, breaking at `_`, spaces and CamelCase (a word longer than the row is broken mid-word), never cut short. A zebra crossing and a stop line mark where each row meets the avenue on the quarter's west side, on the row's first cell (from `px ≥ .4`).
  - A close is a dead end: its road runs from the avenue to an end piece where its turning head was, park beyond.
- **Renderer:** one `<canvas id="city">` (2D) paints everything that stands still, in painter's order, for the window plus its overhang: land, streets, parks, street names, buildings, trees, masts (`paint()`). The svg `#map` on top holds only overlays: transit lines, route, signs, pins, hover and selection. During a drag, wheel, pinch or fly-to both move under one CSS transform on `#mapMove` (a bitmap blit per frame, no vector re-raster); `setVB()` repaints on the commit. Under `#city`, `#far` holds the whole region painted small (4 megapixels at most, refreshed in bands): it shows through, blurred, where a gesture leaves the drawn area, and at the whole-region zoom it is the view and `#city` is hidden. Traffic calls `dirty()`: one repaint per 300 ms, never mid-gesture. Background counts repaint once a second, and only when the building is in `#city`'s drawing; otherwise (and at the whole-region zoom) they wait for the backdrop's next refresh in bands. A switched-away city keeps its model, so switching back builds nothing. No DOM per building: `hitBld()` finds the building under a point (bbox, then the silhouette), so clicks and hover cost the same at every zoom.
- **Level of detail** (`px` = CSS px per map unit): wider than `FAR_W = 3200` is far (lite): flat blocks, no windows, roof details or street names, trees as dabs, masts grown with the zoom; at `px < .2` a block’s two side faces are one fill. Facades from `px ≥ .9`; roofs by type, lamps and shrubs from `.4`, street names from `.6`, tree trunks and shadows from `.4`.
- **Region of towns:** each namespace is a town (`makeTown`) on a shared landscape: a raised plate (sidewalk rim, a 2-tile ring road, `RING = 3` the two together, park filling any leftover), its estates shelf-packed inside with 2-tile avenues between them. Every estate in a shelf is as deep as the shelf (park bands above its bottom band), so one avenue runs under the whole shelf; a shelf exactly one avenue narrower than the town gets a column of park on its last estate, so its east avenue is the ring road. `placeTowns`: Downtown (`root\cimv2`) at the centre, bigger towns first, each pushed out along its bearing until it clears the others by `GAP` (14 tiles, or 10% of the region's side if more, always even), on the lattice; the industrial zone and port head for the coast (+j, a wavy beach and sea), inland bearings spread by the golden ratio, villages start further out. Layout reads only namespace and class names: same machine, same map; live counts never move anything.
- **Roads between towns** (`M.roads`; not the ConfigMgr "highway" transit lines): a minimum spanning tree plus the two shortest other links, gate to gate (side midpoints on the lattice), each leaving its gate 4 tiles straight out; L-routes that cross fewest towns, and when none is clean a route with a jog at a lattice step. A route that would lie beside another road is used only if nothing else joins the two towns (and an extra link never); routes that share a stretch share its cells. The yard's, the rank's and a live town's road are routed the same way. Kenney roads, a T into the ring road at each gate.
- **Quarters (estates):** a town of `SPLIT = 60` classes or more splits into quarters: event classes into radio quarters (`RADIO`, an antenna on every roof and a broadcast mast on the square), the named families of 40+ (`FAMILIES`: Counter Exchange `Win32_Perf*`, Standards Square `CIM_*`, Network Docks `MSNdis_*`, Storage Yards, Hardware Row…), and the rest by family key (the vendor prefix and the first CamelCase word: `MSFT_NetAdapter…` → `MSFT_Net`); a family under `QMIN = 20` classes joins its vendor's group, a vendor group under 20 one catch-all, and any group still under 20 folds into the largest group of its vendor. Each group is cut into pieces of about a ninth of the town, named from `LOTS`, WMI words that never end in Close or Square (Namespace Heights, Provider Park, Qualifier Court…), numbered so no name shows twice; radio quarters take `RADIO`'s event words (Radio Tower Quarter, Event Consumer Quarter, Filter Heights…). A town that comes out as one group keeps its own name, unless that group is more than one quarter's worth: then it is cut like any other.
- **Inside a quarter (`makeParcel`):** rows of 2-deep lots over a 2-tile street, 4 tiles apart (`PITCH`), entered from the avenue on the west. The bottom band has no street of its own: its houses face the avenue below the estate, which is their street (their fronts, crew stops and traffic colour are on it). Top to bottom: a square (paved in the theme's walk colour, a shrub every other tile round its edge, no road of its own: it opens onto the avenue above); a row or rows of its own for every street of 3+ classes, the landmark's street first, then by size and name (the rest of a street's last row is park); closes of up to 8 houses gathering the 1- and 2-class streets by close key (the family key plus the next word; a key with under 3 houses falls back to the family key, the vendor, then one Corner Close), named `<key> Close` and numbered; spare rows at the bottom, always last (an empty row, spare or not, draws as park: no road, zebra or lamps until a class takes a lot). The row width is the one (from half of about square to all of it) whose street and close rows are most houses, ties to the wider; a close never holds more houses than its row has room for beside its turning head and a park lot. A ConfigMgr site is a walled campus (wall `#B7A98F`, a gate per side) whose estates are its feature areas (`AREAS`). Each estate's most-inherited-from class is its landmark (`landmarkOf`, ties to the first name; the layout and the flag use the same rule): gold roof (`GOLD #F2C14E`) and a red flag.
- **Signs (`drawSigns`):** far, every town gets a number badge (amber `#F4D35E` on the ink sign colour) at a free corner, then the biggest towns grow it into a full board (name, namespace, class count) where one fits; estates of split towns get boards once they have room. Near, a board per estate and one per split town. Boards scale `max(1, svg-units-per-px × 1.05)` (estates .75 far, .7 near) to stay readable; redrawn on zoom changes only. The side panel's numbered "Towns and neighborhoods" list is the legend and the keyboard route. Far away, a click on a board or a small town zooms to it (`townAt`).
- **Overhang:** `MAP_PAD = .125` (canvas and svg are 125% of the window, offset -12.5%; canvas DPR capped at 2) so short pans show city before the repaint; past it the `#far` backdrop shows until the settle. `#mapMove` must not clip (`overflow`), or the overhang moves out of sight with it.
- **Hover (mouse):** the building under the pointer gets a white roof rim and its class name in `#hover`, scaled with the zoom; the cursor turns to a pointer. Captions only: not a tap target.
- **Selection:** `#sel` draws the building's silhouette ringed ink `#10161F` (5px) then white (2px), its three faces at brightness 1.3, a pulsing white ellipse at the roof and a red pin (`#E5533A`, outline-dark then white stroke), all scaled `max(1.3, vb.w / 1200)` so it stays visible zoomed out; redrawn on every commit and when its height changes. See-through: every building painted after it whose outline overlaps its own (`frontOf`) is drawn at 10% while it is selected (not at the far zoom), so a building behind towers still shows. A click goes through the faded buildings too (`hitBld`): it finds the building behind, and a faded one only where nothing stands behind it.
- **Route:** avenue-yellow 2px roof rim on route buildings (`#route .marks`, redrawn with the route and after repaints); dashed path `14 10` flowing 1s linear; a red marker rides the path (skipped under reduced motion).
- **Layers:** traffic (hot ≥50%: top face (or roof) `#E5533A`, a red ground glow `rgba(255,90,54,.45)` an ellipse 1.5 footprints wide; warm ≥20% `#F08A3C`; a street with a hot building `#B5503B`), zoning (faces per zone `ZC`, ground tint `shade(zone, TM.zg)`), underground (background `#1A2430`, land at .35, buildings at .13, subway shown). Each toggle repaints the canvas once.

### Change on the map

- **Life** (`#tLife`, a `.tog`): on by default, shown only in a live city whose host offers `activity`. Off: no people, no crews, no site markers; the amber glow and the end states stay.
- **Amber glow** (`--amber-glow` `rgba(232,163,61,.55)`): the ground ellipse of a building with news, 4 s, like the red glow but never for load. People are dots on the `#life` svg layer (`aria-hidden`): arrivals avenue-yellow `#F4D35E`, departures `#9FD3C7`; at most 8 at once. Crews and vans are vehicles in the map's projection (`vehParts`): a yellow crew truck (cab, flatbed and load, a beacon) and a teal box van, with wheels, glass and a shadow. They turn with each leg of the trip (`face`) and keep to the right-hand lane of a 2-tile road (`LANE = .5` tiles). They stay on the svg layer, and each moves inside a still wrapper masked by the silhouettes of the buildings in front of it on its current leg (`hiders`, `maskFor`; a building is in front when the line of sight from the vehicle toward the viewer crosses its footprint, and its roof counts by type, `ROOF_UP`), so they pass behind buildings. A building's crane is masked the same way from its foot. At most 4 are out at once (`CREW_MAX`), driving the avenues and the street of the estate at 170 map units a second. A trip (`tripTo`, `vanPath`) drives the road network (`drive`: the fewest cells from start to end, breadth first over the cells' arms), so every leg is on a road on any map.
- **Taxi rank and Call a cab:** one rank for the region (`placeYard` places it with the yard, by the same rule: the free spot nearest Downtown, 10 tiles clear of every town, the yard and their roads), a 6 × 4 paved stand with its own road to the nearest town, four white bay lines, three parked CIMTaxis (Kenney's taxi, yellow `#F2C14E`) and TAXI painted on it; a dashed yellow outline at the far zoom. In Directions, **Call a cab** sends a taxi from the rank to the route's first stop, the class's ultimate parent (where the real walk up its inheritance starts), then along the route, stopping 1.6 s at each stop. It drives at 60 map units a second (the trip to you takes 12 s at most), drawn 1.5 times a parked car's size, with a soft yellow glow under it, a beam of headlights on the road ahead (`.beam`) and a yellow TAXI roof sign. The view follows it close in (a 480 × 300 box round each piece of road, long legs cut at `CAB_STEP` = 220 map units, clear of the panels). At a stop the selection ring and see-through move to that building, its line in the directions turns yellow (`li.here`) and the stop is said ("Stop 3 of 5: CIM_LogicalDevice."). While it runs, the button gives way to one line saying where the ride is ("CIMTaxi · stop 2 of 5"). No steering and no controls. Reduced motion: the cab jumps from stop to stop. Closing the directions or opening another route ends the ride.
- **Spare lots and the construction yard:** a spare lot is a park until a class takes it. They fill whole rows at the bottom of each quarter (15% of its classes, at least 3), and classes added live share one unnamed street there. There is one yard for the whole region, an 8 × 6 gravel depot (`yard` in each theme map) on open ground at least 10 tiles from every town, with a chain-link fence (posts, a top rail and see-through mesh) and a gate where its road comes in. Inside are:
  - a site office of two stacked cabins and a welfare cabin, with windows lit at night;
  - three containers (one stacked on another), pipes, timber, precast slabs, and heaps of sand and gravel;
  - four parked crew trucks and two vans;
  - cones by the gate.

  It has a lattice tower crane (`towerCrane`: mast, cab, jib with a trolley and hook, counter-jib and counterweight, ties from the peak) that grows when zoomed out, as a mast does. The far view keeps the dashed `--amber` outline; in the far view it also has a crane badge among the town boards. Crews drive from it to the lot along the roads (at most 5 s each way) and back. A new building rises in six stages of 320 ms as a concrete frame: open floors between slabs and columns, steel scaffolding on the faces you see with green netting over its upper half, and the same tower crane standing at its front corner with its hook over the roof. It has no windows until the last stage; floors added by a recount rise a floor each 350 ms under a crane. When every spare lot has a building, the buildings in a lot are a quarter of the lot each.
- **Boarded up:** grey faces (`#8A8579` shaded as any face), no lit windows, planks as two crossed lines on each face; demolished 30 s later to a park.
- **Street traffic:** four cars on the street at the bottom of a building, two lanes, `--amber`, `--red`, `--teal` and white; reduced motion parks them.
- **Settings** (`#tSettings`, a `.tog`, opens `#settingsDlg`): rows of a label, a one-line hint and a **slide switch** (`.switch`, `role="switch"`, `aria-checked`; a 50 by 30 pill that fills `--btn` when on, the knob 20px, moving 150 ms, still under `body.calm`). **Animation effects** starts at what Windows says (`prefers-reduced-motion`) and keeps what is chosen (`localStorage` `cimcity-animations`, `on` or `off`; **Use the Windows setting** clears it); **Life** is the toolbar toggle again. `reduced()` is the one test every animation makes, and `body.calm` is the same answer for the CSS, so the setting reaches the whole app. The dialog holds the toast and the live region while it is open, as the Data dialog does.
- **Graphics** (a row in Settings, with a **Copy** button): the WebGL renderer this window draws with, read once, marked *Software* (Direct3D WARP, SwiftShader, llvmpipe: no GPU) or *Hardware*, with the screen size and thread count; **Copy** puts it and the user agent on the clipboard for a bug report.
- With animation effects off, a change shows as the amber glow and a marker at the door (`+3 −2`, 3 s), and the first one says how to turn them on.
- Every one of these has a reduced-motion path: the end state at once.

## Motion

- Fly-to: 450ms ease-out cubic (`animateTo`). Height growth: 200ms ease-out cubic. Floor arrive .5s ease-out, leave .3s ease-in, changed 1.5s ease-out. Selection pulse 1.6s ease-out infinite. Route flow 1s linear infinite. Chevron .2s, map background .3s.
- While the map moves, hit-testing is off and pulse/route animations pause (`#map.moving`).
- Reduced motion: route flow off, chevron instant, pulse static at .8 opacity, floors appear without animation, a changed floor holds its border for 1.5s without the fade, fly-to jumps, height jumps, route marker omitted; site disables smooth scroll.

## Accessibility

- The moving map (`#mapMove`) is `aria-hidden`, and the side panel is the keyboard and screen-reader route to every building (towns, then neighborhoods, then buildings, by Tab, Enter and Space); overlays are labelled regions; the interior sets the rest of the page `inert` and restores focus on close.
- Interior focus: the interior is rendered again only when its HTML changed, so a poll, a Traffic reading or a reply that changes nothing leaves focus, scroll and a shown command line alone. When it is rendered again, focus returns to the same control by its key: an `id`, a `data-k` (control, resident key, property: `cl|["1234"]`, `copy`, `more`, `go|12`), or a floor's `data-r`, which moves with its resident. A command line that was shown stays shown only across the program's own render of the same open resident (a poll, a reply), and only when it is the same value: the same building, the same key and the very same text. Another process under that key (a reused Handle, two residents with one key) or a changed value comes back hidden, and any other button in the building hides it first, so another resident, building or view starts hidden. A control that is gone leaves focus on the open floor or the lobby; another building (a lineage button, a line, a ride) starts at **Back to the street**. **Show more residents** and **Retry** stay focusable while they load (`aria-disabled`, not `disabled`). Closing returns focus to the control that opened the interior; when that control is gone (a lineage jump drew the panel again) or was the page itself, to the panel's **Enter building**, else its first button, else its title button.
- Side panel focus: when a control in the panel replaces the panel, focus moves into the new content, never to the top of the page: a level's heading; the control that opened the level on the way back; the first new building after **Show more**; a building's own heading when it is opened from a list (Enter again does nothing); the first town after **Close** or Escape, or the panel's title button when the towns list is collapsed (the default on phones); the panel's own heading after **Directions here** (in the panel or in the interior) and after a transit line, never the title button, which would collapse the panel on a second Enter; else the panel's title button. A building opened from the map or from search moves no focus. A change the reader did not cause (a live count, a Traffic reading) moves no focus and renders no list again: the one button's text changes in place.
- Live regions: `#liveSay` (polite, screen-reader only; toasts are said here too; inside the Data dialog while it is open), `#importMsg` (status).
- State through ARIA: `aria-current="page"` on the city link that is showing, `aria-pressed` toggles, `aria-expanded` menu, `aria-current` floor, `aria-disabled` unavailable toggle.
- Headings: the brand is the page's `h1`, the side panel's title an `h2` round its button, the cards below it `h3`; the interior's sign (`#inTitle`) is an `h2` and names the dialog.
- Focus ring: one `:focus-visible` rule for every control, last in the stylesheet: the site's 2px amber outline, offset 2px, with a 2px ring of `--text` inside it, so one of the two is at 3:1 or more on any panel, card or button in both themes. Drawn inside the control where a parent would clip or cover it: the panel's title button, and a floor or apartment of the tower (white inner ring, since a floor is dark in both themes). A panel that takes focus itself (the menu button, a scrolling legend) lies on the map, whose ground can turn from a pale sign edge to a dark plate within a few pixels, so its rings are striped: 1px `--text` and 1px `--on-fg` inside the amber and again outside it, a dark and a light line on every side whatever lies under it. The scrolling lists leave 4px of room for the ring (`#sideBody`, `ul.rides`). The drop zone shows the same ring while its file chooser has focus.
- Keys: `+`, `-` and `0` zoom the map except in a text field, behind the interior or behind the Data dialog. Escape closes the top-most thing only: the interior, else the open phone menu (focus returns to the menu button), else it clears the selection; in a text field it belongs to the field, and with the Data dialog open it closes the dialog.
- Site pages have a skip link (amber, revealed on focus) and the finder input has a 2px amber focus outline. The site menu works by keyboard alone (Tab, Enter or Space; Escape closes and returns focus to the toggle) and has the same amber outline on `:focus-visible`. With JavaScript off every link stays reachable: the groups still open and the narrow menu is always open; closing with Escape or by a click or focus move outside needs the script.
- Text contrast meets AA in both themes (ratios in Colors). The key mark (`.key`) is `#8F6412` by day (5.1:1 on the panel) and `#F3C47A` by night.

## Where tokens live

| Token | File / symbol |
|---|---|
| UI colours, day/night | `web/index.html` `body`, `body.dark` |
| Data colours shared by both themes (amber, teal, the reds) | `web/index.html` `:root`; the script's `RED`, `WARM`, `HOT_STREET`, `GLOW` read it |
| Fonts | `web/brand/fonts/` (`fonts.css`; app `@font-face` in `web/index.html`, inlined by `web/build.py`) |
| Zone colours | `ZONES` |
| Facade palettes | `PAL`, `WALL` |
| Map ground/water/road, night factors | `THEME_MAP` |
| Transit line colours | `LINE_COLORS` |
| Isometric constants | `W`, `H`, `FL`, `P()`, `FAR_W`, `MAP_PAD` |
| Not-counted colour | `unkCol()`, `floorsOf()` |
| Selection | `markSel()` (SVG overlay `#sel`) |
| theme-color meta | the HTML (`#141B25`, night) and `setTheme()` (`#1E2A3A` day) |
| First paint theme | `<body class="dark">` and the script right after it |
| Site tokens | `:root` in `web/chrome.html` (one copy; `build.py` puts it into every site page) |
| Site header and footer | `web/chrome.html` (HTML, CSS and script, one copy) |
| Logo / favicon | `web/brand/*.svg` (generated by `make_brand.py`) |

## Known inconsistencies

1. Inline styles in JS templates: about 100 `style` attributes for one-off spacing and sizes (`style="margin:0"`, `style="font-size:12px"`) bypass the stylesheet. Type comes from classes (`.mono`, `.muted`, `.kicker`). Moving the rest to classes is not done: it changes no pixel, and the Content-Security-Policy allows `style` attributes.
