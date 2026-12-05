# Servers

osu!oss can connect to several online servers. **Bancho**, **Development (dev.ppy.sh)**, and the official **g0v0** instance are built in. Additional g0v0-compatible or custom servers can be added with a JSON profile.

Log in from the usual account overlay. Each server keeps its own account, so switching servers does not reuse another server's username, token, or password.

## Choosing a server

Open **Settings → Special → Server** and pick a server from **Active server**. The setting is stored in `osu-oss/config.ini` as `SelectedServerId`.

Changing the server takes effect immediately for API requests **only when the target server does not require Integrity Mode**. Switching between ordinary servers is free. Selecting a server that requires Integrity Mode is persisted for the next launch, but the active connection stays on the current server until the game is restarted with Integrity Mode enabled. Online clients (spectator, multiplayer, metadata) and proprietary auth are fixed when the process starts, so the setting also shows a restart note while the selected server differs from the one used at launch.

## Authentication

| Server | Authentication |
| --- | --- |
| Bancho (`bancho`) | Standard OAuth **and** the proprietary osu! request signing module. |
| Development (`dev`) | Standard OAuth. |
| Official g0v0 (`g0v0`) | Standard OAuth. |
| Self-hosted g0v0 / custom | Standard OAuth. |

The proprietary signing module is only loaded when the selected server advertises that it requires official auth. Servers that only use OAuth never load it, so a custom or self-hosted server works without the official auth machinery.

The startup decision is recorded in `osu-oss/config.ini`. If the selection cannot be read, the game falls back to loading the signing module (the historical behaviour).

## Integrity Mode

The built-in official **g0v0** profile always starts the client in Integrity Mode. Self-hosted profiles can request it with `requiresIntegrityMode: true`, and users can enable it manually under **Settings → Special → Online → Integrity Mode**.

Integrity Mode prevents the plugin and JavaScript subsystems from being loaded at all for the whole session. The decision is made at startup, so changing the server or the toggle requires a restart. A server that requires Integrity Mode can never be activated by a live switch, even if the current session already started in Integrity Mode. It only removes the plugin and scripting surface from the client; it is not an anti-cheat and does not make a modified client trustworthy. See [Integrity Mode](integrity-mode.md) for details.

## `servers.json`

User-defined servers live in `osu-oss/servers/servers.json`, inside the platform's local application data directory:

- Windows: `%LOCALAPPDATA%\osu-oss\servers\servers.json`
- Linux (and .NET's XDG mapping on macOS): `~/.local/share/osu-oss/servers/servers.json`

If the file does not exist, only the built-in servers are available. The file can be either a top-level object with a `servers` array or a bare array:

```json
{
  "servers": [
    {
      "id": "my-g0v0",
      "name": "My g0v0",
      "description": "Self-hosted g0v0 instance",
      "apiUrl": "https://g0v0.example.com",
      "supportsPrivateApi": true,
      "supportsCustomRulesetMetadata": true
    }
  ]
}
```

Only `id` and one of `apiUrl` / `websiteUrl` are required. Missing endpoints are derived from the base URL:

| Derived endpoint | Value |
| --- | --- |
| Website / API | the supplied base URL |
| Spectator | `{base}/signalr/spectator` |
| Multiplayer | `{base}/signalr/multiplayer` |
| Metadata | `{base}/signalr/metadata` |
| Beatmap submission | `{base}/beatmap-submission` |

### Profile fields

| Field | Description |
| --- | --- |
| `id` | Unique, stable identifier. Must not be a reserved built-in id (`bancho`, `dev`, `g0v0`). |
| `name` | Display name. Defaults to `id`. |
| `description` | Optional description. |
| `websiteUrl` | Website root. Used when `apiUrl` is omitted. |
| `apiUrl` | API root. Used as the base for derived endpoints. |
| `apiRequestRoute` | API route segment. Defaults to `v2`. |
| `clientId` | OAuth client ID. Defaults to the g0v0 client ID. |
| `clientSecret` | OAuth client secret. Defaults to the g0v0 client secret. |
| `spectatorUrl`, `multiplayerUrl`, `metadataUrl`, `beatmapSubmissionServiceUrl` | Override individual derived endpoints. |
| `livenessProbeUrl` | Optional liveness probe. |
| `trustedHosts` | Extra host names (and their subdomains) allowed to serve online assets. The profile's website, API and beatmap submission hosts are always trusted. |
| `clientVersionHash` | Client version hash reported to the server. Defaults to the hash of the running game assembly. |
| `requiresOfficialAuth` | Set to `true` only for servers that need proprietary signing. Defaults to `false`. |
| `requiresIntegrityMode` | Set to `true` to make the client start without plugins or JavaScript. Defaults to `false`. |
| `supportsPrivateApi` | Advertises the `/api/private` route. |
| `supportsCustomRulesetMetadata` | Lets the client describe the server's custom rulesets. |

Entries with a reserved ID, an endpoint host owned by a built-in server, an invalid base URL, or a missing ID are logged and skipped. Reserved endpoints include the hosts used by Bancho, dev and the official g0v0 instance (and their subdomains), so a profile cannot point a different ID at a built-in server. The game must be restarted after editing the file.

### Online assets

The client only downloads online assets from trusted hosts. `ppy.sh` is always trusted, and the active server's website, API and beatmap submission hosts are trusted automatically. If a server serves assets from a different domain (for example a CDN), list that domain in `trustedHosts`:

```json
{
  "id": "my-g0v0",
  "apiUrl": "https://g0v0.example.com",
  "trustedHosts": ["cdn.example.com"]
}
```

Each entry also trusts its subdomains, so `g0v0.top` covers `lazer-data.g0v0.top`. The built-in official **g0v0** profile already trusts `g0v0.top`. Without this, lookups are blocked with `Blocking resource lookup from external website` in the network log.

## `accounts.json`

Per-server credentials are stored in `osu-oss/servers/accounts.json`:

```json
{
  "version": 1,
  "accounts": [
    {
      "serverId": "my-g0v0",
      "username": "player",
      "password": "",
      "token": "...",
      "userId": 1234
    }
  ]
}
```

- Accounts are keyed by the server's `id`.
- The OAuth token is preferred. The password is only used to sign in again when the token can no longer be refreshed, and only while **Remember password** (`SavePassword`) is enabled.
- On Linux and macOS the file is written with mode `600` (user read/write only). On Windows the file inherits the user profile's access control.
- **The password is currently stored as plain text.** Encryption is planned but not implemented. Keep the file private.
- Logging out clears the stored password for the active server, so the next start does not silently sign back in. The username and token are kept.

Disabling **Remember password** stops the token and password from being loaded or persisted for any server. Disabling **Remember username** clears the legacy Bancho username setting.

## Official g0v0 and client hashes

g0v0-compatible servers verify score submissions against a whitelist of accepted client hashes. The client reports the hash in the `X-Osu-Version-Hash` hub header and in the `version_hash` field of score-token requests. A fork cannot produce a matching hash from its own assembly.

The built-in **official g0v0** profile therefore reports the hash of the official [`v2026.1111.1-g0v0`](https://github.com/g0v0-team/g0v0/releases/tag/v2026.1111.1-g0v0) Linux build:

```
e29c6f4c71bae15d0f946c95bc1089eb
```

This is only a value sent to the server. No official binaries or proprietary modules are used.

A custom or self-hosted profile can report its own accepted hash with `clientVersionHash`:

```json
{
  "id": "my-g0v0",
  "apiUrl": "https://g0v0.example.com",
  "clientVersionHash": "0123456789abcdef0123456789abcdef"
}
```

A **self-hosted** g0v0 instance can also accept custom builds by configuring the server:

- `CHECK_CLIENT_VERSION=false` disables the client hash check entirely.
- `CLIENT_VERSION_URLS` points at a list of accepted client versions, if the server supports loading one.
- `CHECK_RULESET_VERSION=false` disables custom ruleset hash verification.
- The ruleset hash whitelist (or `CLIENT_VERSION_URLS`-style configuration) can alternatively be populated with the hashes the client reports.

Configuration key names can vary between g0v0 versions; check the instance's own documentation.

### Custom rulesets

g0v0-compatible servers can advertise custom rulesets through the private API:

- `GET /api/private/gamemodes` lists the available rulesets and whether Relax/Autopilot are enabled.
- `GET /api/private/gamemodes/versions` adds version and assembly-hash information.

Set `supportsPrivateApi` and `supportsCustomRulesetMetadata` in the profile to let the client query them. The client only describes these rulesets for now; it does not download or load ruleset assemblies from the server.
