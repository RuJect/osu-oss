# Integrity Mode

Integrity Mode starts the desktop client without the C# plugin host, JavaScript runtime,
scripting console or shared plugin event bus. Only built-in rulesets are loaded.

## When it is active

At startup, the client enables Integrity Mode if the selected server requires it or the
manual toggle is on. Official **g0v0** always requires it. If startup cannot determine
whether the mode is required, it enables it.

Toggle changes take effect after restart. Selecting a server that requires Integrity Mode
saves the selection for the next launch and keeps the current connection until restart.
Other server switches take effect immediately.

## Configuration

Use **Settings → Special → Online → Integrity Mode** to enable it manually. The toggle is
stored as `IntegrityMode` in `osu-oss/config.ini`.

Self-hosted servers can set `"requiresIntegrityMode": true` in their profile. Built-in server
hosts and their subdomains are reserved. See [Servers](servers.md) for the profile format.
