# Shortcuts and file locations

This page lists the shortcuts and startup options added by osu!oss, and where the client stores its files.

## Desktop shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+Space` | Open the command palette |
| `Ctrl+F4` | Open the scripting console |
| `F2` | Export the selected replay from the results screen |

Break skipping uses the skip button on screen or the configured skip cutscene key. Screenshots and gameplay keys use the normal game key bindings.

## Startup options

The desktop client accepts these options when launched from a terminal:

- `--data-path=PATH` stores the osu! game data in `PATH` for that run.
- `--shared` uses the official osu!lazer data directory when `--data-path` is not set.
- `--no-network` starts without network access and skips network-dependent startup.

The `osu-oss` folder is always stored in the fixed location described below, even when the game data path changes. Passing `--shared` shares beatmaps, skins, and scores with official osu!lazer, but not osu!oss settings.

## osu!oss files

The fork-specific folder is stored in the platform's local application data directory:

- Windows: `%LOCALAPPDATA%\osu-oss`
- Linux and macOS: `~/.local/share/osu-oss`

| Path | Contents |
| --- | --- |
| `config.ini` | osu!oss settings and the selected server |
| `auth-blobs` | Downloaded official authentication files |
| `scripts` | Global JavaScript scripts |
| `plugins` | Installed plugins and plugin data |
| `themes` | Custom theme JSON files |
| `fonts` | Imported fonts and generated font caches |
| `servers` | Server profiles and per-server accounts |
| `logs` | osu!oss diagnostic logs |

Beatmaps, skins, screenshots, local scores, collections, and other game data stay in the normal osu! data directory. On Android, app data is stored inside the app's private storage; scripts can be placed in the app's `files/osu-oss/scripts` folder. See [Android](../android.md).

## Resetting osu!oss data

**Settings -> Extras -> Maintenance -> Reset osu!oss data** deletes the `osu-oss` folder, including settings, downloaded authentication files, themes, fonts, scripts, plugins, and server profiles.

> [!WARNING]
> This reset is permanent and cannot be undone. Beatmaps, skins, scores, and screenshots are not deleted. The client must be restarted after a reset so the default settings and setup can be applied.
