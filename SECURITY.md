# Security

Report a vulnerability privately through [GitHub's private vulnerability reporting](../../security/advisories/new), not in a public issue. Include what you found, how to reproduce it, and the version (the desktop app's `hostVersion`, or the cimcity.app page date).

Supported: the desktop app built from the current `main` branch, and the current cimcity.app. The desktop app reads the machine it runs on, or another one only after you say Yes in its own dialog, and is read-only until you unlock its Services desk for a session, which calls CIM methods one at a time, each only after you say Yes in the app's own dialog; the site makes no calls to any server but its own.
