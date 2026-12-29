# Updating and troubleshooting

## Updates

Windows and Linux builds use Velopack and can update from inside the client. Nightly builds use the nightly release stream and have `-nightly.` in the version.

On macOS, download the newer archive and replace the application. On Android, install the newer APK. Because osu!oss uses the package ID `org.ruject.osu`, an update can be installed over an existing copy of the same package without removing your data.

If an update fails, include the exact version, operating system, and error message in your report.

## Where your files are

osu!oss keeps fork-specific files in a fixed `osu-oss` folder, independent of the active osu! data path:

- Windows: `%LOCALAPPDATA%\osu-oss`
- Linux and macOS: `~/.local/share/osu-oss`

This folder contains `config.ini`, `auth-blobs`, `scripts`, `plugins`, `themes`, `fonts`, `servers`, and `logs`. Beatmaps, skins, scores, and screenshots stay in the normal osu! data directory. See [Shortcuts and file locations](../reference/shortcuts-and-paths.md) for the full list.

You can reset the osu!oss folder from **Settings -> Extras -> Maintenance -> Reset osu!oss data**.

> [!WARNING]
> Resetting deletes the entire `osu-oss` storage folder, including fork settings, downloaded authentication files, themes, scripts, plugins, fonts, and server profiles. This cannot be undone. Beatmaps, skins, scores, and screenshots are not deleted. Restart the client after resetting so defaults and first-launch setup apply.

## Common problems

If the client does not start, check that you downloaded the build for your operating system and architecture. On Linux, also check that the AppImage is executable.

If online play does not work, check the selected server and authentication mode under **Settings -> Online -> Server** and **Settings -> Extras -> Bancho Authorization**. Some features also require a restart after changing these settings.

If a plugin or script causes a problem, start the client in [Integrity Mode](../online/integrity-mode.md) or disable the plugin from the Plugin Manager. Integrity Mode starts the client without plugins or JavaScript and can be enabled under **Settings -> Online -> Integrity Mode**.

If you need help, follow the [contribution guide](../../../CONTRIBUTING.md) and report the issue on [Forgejo](https://git.ruject.fun/RuJect/osu-oss/issues).
