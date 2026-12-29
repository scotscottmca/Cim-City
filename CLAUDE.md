# Browsing

Use the built-in browser (`mcp__Claude_Browser__*` tools) for all web browsing and for previewing the site. Never use `mcp__claude-in-chrome__*` tools.

To preview the site, run `python web/build.py`, then `preview_start` with the `web` configuration in `.claude/launch.json` (it serves `web/dist/` on port 8765: `/` is the landing page, `/learn/` is the city).

# Before a pull request is done

Do both in the same pull request as the change, without being asked:

- **Update `docs/status.md`.** Move what shipped into Shipped, redo Recommended next steps, and take the open-issue table and count from `gh issue list`. Skip it only for a change that touches no issue and no plan, such as a typo.
- **Re-render the site's screenshots** when the change alters how the map, a panel or a building interior looks: `node web/site/make_shots.mjs`. It writes `web/site/img/*.webp` and `web/brand/og-image.png`. Look at every image, and check that the alt text in `web/site/index.html` and the map legend in `docs/guide.md` still describe them.

# The rewrite (`app/`)

Read `docs/godot-notes.md` before changing anything in `app/`: it lists the Godot and C# traps that compile and then go wrong. When a new one costs time, or a note there proves wrong, update it in the same pull request.

# Art

Everything on the map comes from Kenney's kits, baked with `tools/art/bake.mjs`: buildings, roads, track, vehicles, people, trees, props, water and anything new. Draw nothing in code.

The one exception is a thing no Kenney kit has. Before building it, stop and tell the owner what is missing and which kits were checked, and wait for the go-ahead. Do the same before keeping a drawn fallback, and for anything already drawn in code that a change touches.

# Scripts that drive a browser

Start Edge only through `tools/edge.mjs` (`launch`), in a repo script or a throwaway one. It stops Edge and deletes its temporary profile when the script ends, fails or is killed. Give a throwaway script a time limit of its own, and after a run check that no `msedge.exe` with a `cimcity-` profile is left.
