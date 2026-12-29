# Servers

osu!oss can connect to several online servers. **Bancho**, **Development (dev.ppy.sh)**, and the official **g0v0** instance are built in. Additional g0v0-compatible or custom servers can be added with a JSON profile.

Log in from the usual account overlay. Each server keeps its own account, so switching servers does not reuse another server's username, token, or password.

> [!WARNING]
> The official Bancho server requires custom signing. osu!oss provides unofficial authentication modes that violate the osu! terms of service and may lead to account restrictions, including a permanent ban. See [Authentication](authentication.md) before enabling them.

![Server settings](../images/online/servers.png)

<!-- Screenshot: Settings -> Online -> Server with the Active server dropdown visible. -->

## Choosing a server

Open **Settings -> Online -> Server** and pick a server from **Active server**. The setting is stored as `SelectedServerId` in `config.ini`, inside the fixed `osu-oss` storage folder (`%LOCALAPPDATA%\osu-oss` on Windows or `~/.local/share/osu-oss` on Linux and macOS).

Changing the server takes effect immediately for API requests **only when the target server does not require Integrity Mode**. Switching between ordinary servers is free. Selecting a server that requires Integrity Mode is persisted for the next launch, but the active connection stays on the current server until the game is restarted with Integrity Mode enabled. Online clients (spectator, multiplayer, metadata) and proprietary auth are fixed when the process starts, so the setting also shows a restart note while the selected server differs from the one used at launch.

## Authentication

| Server | Authentication |
| --- | --- |
| Bancho (`bancho`) | Standard OAuth **and** the proprietary osu! request signing module. |
| Development (`dev`) | Standard OAuth. |
| Official g0v0 (`g0v0`) | Standard OAuth. |
| Self-hosted g0v0 / custom | Standard OAuth. |

The proprietary signing module is only loaded when the selected server advertises that it requires official auth and the matching [authentication mode](authentication.md) is enabled. Servers that only use OAuth never load it, so a custom or self-hosted server works without the official auth machinery.

The startup decision is recorded in `config.ini`. If the selection cannot be read, the game falls back to loading the signing module (the historical behavior).

## Integrity Mode

The built-in official **g0v0** profile always starts the client in Integrity Mode. Self-hosted profiles can request it with `requiresIntegrityMode: true`, and users can enable it manually under **Settings -> Online -> Integrity Mode**.

Integrity Mode prevents the plugin and JavaScript subsystems from being loaded at all for the whole session. The decision is made at startup, so changing the server or the toggle requires a restart. A server that requires Integrity Mode can never be activated by a live switch, even if the current session already started in Integrity Mode. It only removes the plugin and scripting surface from the client; it is not an anti-cheat and does not make a modified client trustworthy. See [Integrity Mode](integrity-mode.md) for details.

## `servers.json`

User-defined servers live in `servers/servers.json` inside the fixed `osu-oss` storage folder:

- Windows: `%LOCALAPPDATA%\osu-oss\servers\servers.json`
- Linux and macOS: `~/.local/share/osu-oss/servers/servers.json`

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

Per-server credentials are stored in `servers/accounts.json` inside the `osu-oss` storage folder:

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

On desktop, osu!oss reports the MD5 of its running `osu.Game.dll` in the `X-Osu-Version-Hash`
hub header and the `version_hash` field of score-token requests. When the assembly file is
unavailable, the client uses the same version-and-platform fallback as g0v0. Existing profiles
can still be loaded. The old `clientVersionHash` field is ignored.

### Custom rulesets

g0v0-compatible servers can advertise custom rulesets through the private API:

- `GET /api/private/gamemodes` lists the available rulesets and whether Relax/Autopilot are enabled.
- `GET /api/private/gamemodes/versions` adds version and assembly-hash information.

Set `supportsPrivateApi` and `supportsCustomRulesetMetadata` in the profile to let the client query them. The client only describes these rulesets for now; it does not download or load ruleset assemblies from the server.
