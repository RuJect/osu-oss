# osu!oss user documentation

osu!oss is an unofficial fork of osu!lazer with more control over the interface, gameplay presentation, and client scripting. The guides below cover the features added by osu!oss and the places where they change the stock osu!lazer experience.

> [!WARNING]
> osu!oss modifies the official client and bypasses its integrity checks so it can connect to the official osu! servers. This violates the osu! terms of service and may result in account restrictions, including a permanent ban. Use it at your own risk.

## Getting started

- [Getting started](getting-started/README.md) introduces the first steps and links the other setup guides.
- [Installation](getting-started/installation.md) covers downloads, platform requirements, and manual installs.
- [First launch](getting-started/first-launch.md) explains the upstream setup, the osu!oss authentication choice, and offline play.
- [Updating and troubleshooting](getting-started/updating-and-troubleshooting.md) covers updates, Android package changes, data locations, and common problems.

## Playing

- [Interface](interface.md) covers the toolbar, notifications, settings panel, layout editor, and command palette.
- [Settings](settings.md) maps the osu!oss settings sections and links the detailed guides.
- [Song select](song-select.md) covers favourites, sorting, backgrounds, legacy song select, and legacy results-related options.
- [Mods](mods.md) covers mod settings, presets, legacy mod select, and plugin mods.
- [osu!blender](blender.md) explains mixed-ruleset play, per-layer mods and opacity, and Blender replays.
- [Gameplay](gameplay.md) covers break skipping, visual effects, audio offset calibration, and camera effects.
- [Cursor](cursor.md) covers cursor trails, cursor effects, ghosting, and trail motion blur.
- [Results and replays](results-and-replays.md) covers replay actions, Highlight Reel, and replay export and import.

## Customizing

- [Themes](appearance/themes.md) shows how to select, install, and edit a theme.
- [Custom interface fonts](appearance/fonts.md) covers the built-in fonts and importing BMFont or vector fonts.
- [Skins](appearance/skins.md) covers per-ruleset skins, skin cursors, mod icons, hit circle numbers, and beatmap skin downloads.

## Online and account

- [Servers](online/servers.md) covers choosing a server, per-server accounts, and self-hosted profiles.
- [Authentication](online/authentication.md) explains authentication modes and the Bancho Authorization settings.
- [Score submission](online/score-submission.md) explains the local score submission controls.
- [Integrity Mode](online/integrity-mode.md) explains the mode that starts the client without plugins or JavaScript.

## Extending the client

- [JavaScript scripting](extending/scripting.md) starts with a script you can run in the console.
- [Plugins](extending/plugins.md) explains installing external plugins, built-in plugins, and the Plugin Manager.
- [Command palette](extending/commands.md) lists the built-in commands and argument syntax.

## Platform notes and reference

- [Android](android.md) covers installation details, scripting, and platform limitations.
- [Shortcuts and file locations](reference/shortcuts-and-paths.md) lists desktop shortcuts, startup options, and where osu!oss stores its files.

Developer documentation lives in [docs/dev](../dev/README.md).
