---
description: "Where CimCity stands as of November 27, 2026: what's shipped, what's open, and the recommended next steps."
---

# Project status

**November 27, 2026.** This repository started fresh on November 24 from the archive repository's main. The archive keeps the full history, the old issue numbers (#1 to #184) and the long status notes with every measurement.

**The owner's rule for now:** no performance or device testing until feature work is done. Functional suites (smoke, live, zoom, a11y, story) still run on every PR.

## Shipped

November 26 and 27:
- **#45** (issue #4, closed): the City Gate in the Data dialog opens another machine by name over WinRM, falling back to DCOM. Windows sign-in first, the Windows credential box on a refusal, no passwords stored, eight recent names, and plain errors for a wrong name, TrustedHosts, WinRM off and access denied. Remote cities are read-only; the Services desk stays on this PC.
- **#44** (issue #17): CI builds, self-tests and releases a win-arm64 zip on an arm64 runner.

November 25:
- **#27** (issue #14): day and night can follow the clock, 07:00 to 19:00, beside fixed Day and Night. Night stays the default.
- **#28** (issue #7): city services. Police = access denied, healthcare = failed reads, public transport = transit lines, garbage = deleted classes. A panel lists them; with Life on, vehicles drive out.
- **#29** (issue #19): CPU as the sky (clear, cloud, smog, storm) and memory as a water tower in the Traffic legend. `/api/traffic` gains memory `used` and `total`.
- **#30** (issue #13): hills, a river, bridges, a rail line and roads around towns in the way, all seeded from names.
- **#32** (issue #15): the client's `root\ccm` namespaces as towns in the Windows CIM tab, with rides to their site objects when the ConfigMgr city is loaded.
- **#33** (issues #5 and #16, with #34): the Services desk. A session unlock and a native Yes/No box before every call, enforced by the host and logged to `invoke.log`. In ConfigMgr namespaces only four methods can be called: `RequestRefresh`, a one-device client notification (types 8 to 12), and two `CCM_ClientUtilities` methods.
- **#38, #42** (issue #13): a town added live keeps off the river and hills, its roads get bridges, and the river at night zoomed far out no longer reads as a road.
- **#39** (issue #19): the weather text is in the side panel too, and the exporter writes memory `used` and `total`.
- **#41** (issue #7): a count that times out is listed under healthcare as timed out; lists over 200 get **Show more**; the panel is in `tests/a11y.py`.
- **#26, #37:** a PR that changes only Markdown runs no tests. **#40:** the desktop selftest waits for a closing subscription instead of racing it. **#31, #35:** smoke runs on Windows; the stale-line check no longer races.

November 24: #21, #22 (security hardening), #23 (Kenney roads), and Dependabot (#1, #2, #3, #20).

The machine this is developed on is a ConfigMgr site server with the client installed, so #15 and #16 can be checked on real data there.

## Recommended next steps

1. **The owner's real-site checks for #16:** RequestRefresh on a test collection, a machine-policy notification to a test device, `DetermineIfRebootPending` locally, a No, and a refused type 17. The list is on the issue.
2. **A real ride for #15:** deploy one application or update to the lab client and follow it to the site.
3. **Close #17** once the owner is happy with the arm64 zip from #44.
4. **Then the performance phase:** #8, #9, #10, and the performance boxes left on #13, #14 and #19.

## Open issues

| # | Priority | Issue | Left |
|---|---|---|---|
| #6 | P3 | Desktop: packaging and signing | The signing secrets. |
| #8 | P3 | Map: rendering slow with hundreds of buildings | Performance phase. |
| #9 | P3 | WMI provider host grows to 1 GiB | Performance phase: read the watcher's CSV. |
| #10 | P3 | Live city from WMI events | Performance phase: the `WmiPrvSE` budget. |
| #5 | P4 | Services desk | The owner's call on a test instance. |
| #7 | P4 | City services | Performance only. |
| #13 | P4 | Region terrain | Performance only. |
| #14 | P4 | Day/night cycle | Performance only. |
| #15 | P4 | ConfigMgr phase 2: client side | A real ride; policy as administrator. |
| #16 | P4 | ConfigMgr phase 3: actions | The owner's real-site checks. |
| #19 | P4 | CPU and memory in the city | Performance only. |
| #11 | P4 | ConfigMgr grouping reviewed by an expert | Needs an expert. |
| #12 | P4 | ConfigMgr live on a large site | Needs a larger lab. |
| #17 | P4 | Desktop: win-arm64 zip | Built by #44; the owner's close. |
| #24 | P4 | Housekeeping after the test rounds | Lab logs, archive branches, Mac worktree. |

15 open. Closed since the move: #4 (remote machines), #18 (OpenStreetMap investigation, not planned).
