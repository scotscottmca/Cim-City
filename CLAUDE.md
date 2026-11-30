# Browsing

Use the built-in browser (`mcp__Claude_Browser__*` tools) for all web browsing and for previewing the site. Never use `mcp__claude-in-chrome__*` tools.

To preview the site, run `python web/build.py`, then `preview_start` with the `web` configuration in `.claude/launch.json` (it serves `web/dist/` on port 8765: `/` is the landing page, `/learn/` is the city).
