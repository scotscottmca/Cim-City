# Security

Report a vulnerability privately through [GitHub's private vulnerability reporting](../../security/advisories/new), not in a public issue. Include what you found, how to reproduce it, and the version (the desktop app's `hostVersion`, or the cimcity.app page date).

Supported: the latest release of the desktop app and the current cimcity.app. The desktop app reads only the machine it runs on and is read-only until you unlock its Services desk for a session, which calls CIM methods one at a time after you confirm each; the site makes no calls to any server but its own.
