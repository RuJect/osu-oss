# Integrity Mode

Integrity Mode starts the client without loading the plugin subsystem or the JavaScript runtime. The
goal is to remove that surface from a session that should run as a plain client.

## When it is active

Integrity Mode is active for the whole process when either:

- the selected server requires it — the built-in official **g0v0** always does, and self-hosted
  profiles can set `requiresIntegrityMode: true` — or
- the user enabled **Settings → Special → Online → Integrity Mode**.

The decision is made once at startup. Changing the toggle or switching to a server with a different
requirement takes effect only after restarting the game. A server requirement cannot be overridden by
the user toggle.

A live server switch to a server that requires Integrity Mode is refused, even when the current
session already started in Integrity Mode. The selection is remembered for the next launch, but the
active connection stays on the current server. Switching between servers that do not require
Integrity Mode remains immediate.

If the client cannot read the configuration or the selected server profile at startup, it assumes
Integrity Mode is required rather than silently enabling plugins.

## What is disabled

In Integrity Mode the desktop host does not construct:

- the C# plugin host (no plugin discovery and no plugin manager),
- the JavaScript runtime and scripting console (`Ctrl+F4` does nothing),
- the shared event bus used only by plugins and scripts.

The command palette and other non-plugin features keep working. Existing plugin and scripting settings
are left untouched, so they apply again the next time the client starts without Integrity Mode.

## What it is not

Integrity Mode is not an anti-cheat, attestation, or server-side validation. It only removes the
plugin and scripting surface from an unmodified build. A modified client can still change its own
code, so a server that needs strong guarantees must validate submissions on its own side.

## Configuration

Enable it manually under **Settings → Special → Online → Integrity Mode**, or add the field to a
self-hosted profile:

```json
{
  "id": "my-g0v0",
  "apiUrl": "https://g0v0.example.com",
  "requiresIntegrityMode": true
}
```

The manual toggle is stored in `osu-oss/config.ini` as `IntegrityMode`. See [Servers](servers.md) for
the rest of the profile fields.
