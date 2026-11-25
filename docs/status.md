---
description: "Where CimCity stands as of November 25, 2026: what's shipped, what's open, and the recommended next steps."
---

# Project status

**November 25, 2026.** This repository started fresh on November 24 from the archive repository's main. The archive keeps the full history, the old issue numbers (#1 to #184) and the long status notes with every measurement. Open issues were filed again here with new numbers; the table below maps them.

Nothing waits on the owner.

## Shipped since the move

- **#21:** clicks pass through faded buildings, one center line on shared roads, a cab you can see.
- **#23:** Kenney roads: one 2-tile road width, only Kenney's pieces, drawn in City Kit Roads' look.
- **#22:** security hardening before going public: an elevated run drops `WEBVIEW2_*` variables, CI signs only on `v*` tags, every action pinned to a SHA, the art bake checks each kit's SHA-256, `SECURITY.md`.
- Dependabot: #1, #2, #3, #20.

Last done in the archive before the move: one construction yard for the region (old #157), crowded towns show their name zoomed out (old #108), Kenney kits for buildings, vehicles and people (old #105), towns of quarters, fresh landing images (old #152), and PixiJS investigated and not adopted (old #158).

## Recommended next steps

1. **#9, WMI host growth.** A watcher on the lab site server wrote a CSV until November 22. Read it, then close or narrow the issue. This unblocks #10.
2. **#6, signing.** Releases and zips work; signing needs the `WINDOWS_CERT_PFX` and `WINDOWS_CERT_PASSWORD` secrets. Also decide whether the .NET runtime and WebView2 SDK license texts ship in the zip.
3. **A device round on current main.** Nothing since November 12 has run on a lab device with measurements, including #21, #22 and #23.
4. **#10, live city from events.** Built and verified on the lab site server. Left: the CPU and memory budget of `WmiPrvSE` with activity on (after #9), the SMS Provider crash-log count once its folder is known, and an event rate as a Traffic section of its own.
5. **#8, map speed.** Settle is 200 ms; long animation frames of 54 to 62 ms remain in about half of slow Ctrl+wheel bursts (the canvas flush).

Not tested anywhere: a real screen reader, a real phone, the Content-Security-Policy on the PowerShell host on a real machine, app memory before and after the CIM disposal fixes, closing the window while a provider hangs.

## Open issues

| # | Old # | Priority | Issue | Notes |
|---|---|---|---|---|
| #6 | #7 | P3 | Desktop: packaging and signing for Windows 11 | Needs the signing secrets. |
| #8 | #42 | P3 | Map: rendering is still slow with hundreds of buildings | See step 5. |
| #9 | #62 | P3 | WMI provider host grows to 1 GiB over days | Read the watcher's CSV. |
| #10 | #72 | P3 | Live city: traffic and changes from WMI events | See step 4. |
| #4 | #5 | P4 | Desktop: connect to remote machines (CimSession) | Not started. |
| #5 | #6 | P4 | Desktop: Services desk, CIM methods with confirmation | Not started. |
| #7 | #38 | P4 | Map: city services | Not started. |
| #11 | #99 | P4 | ConfigMgr: neighborhood grouping reviewed by a product expert | Needs an expert. |
| #12 | #100 | P4 | ConfigMgr live: large site, more Site Traffic, non-ASCII data, remote SMS Provider | Needs a larger lab. |
| #13 | #106 | P4 | Region: hills, rivers, bridges, a rail line, better roads | Not started. |
| #14 | #107 | P4 | Map: day/night cycle | Not started. |
| #15 | #109 | P4 | ConfigMgr phase 2: client side (`root\ccm`) | Not started. |
| #16 | #110 | P4 | ConfigMgr phase 3: actions behind the Services desk | After #5. |
| #17 | #139 | P4 | Desktop: publish the win-arm64 zip again, tested | Not started. |
| #18 | #141 | P4 | Investigate OpenStreetMap data for the city layout | Investigation only. |
| #19 | #155 | P4 | Show the machine's CPU and memory in the city | Not started. |
| #24 | #54 | P4 | Housekeeping after the test rounds | Lab logs, archive branches, Mac worktree. |

17 open.
