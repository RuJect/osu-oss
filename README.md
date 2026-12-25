<p align="center">
  <img src="assets/osu-oss/osu-oss-banner.svg" alt="osu!oss — unofficial osu!lazer fork">
</p>

# osu!oss

osu!oss is an unofficial fork of osu!lazer with more control over the interface, gameplay presentation, and client scripting. It connects to the official osu! servers and is independent of ppy.

> [!WARNING]
> osu!oss modifies the official client and bypasses its integrity checks so it can connect to the official osu! servers. This violates the osu! terms of service and may result in account restrictions, including a permanent ban. Use it at your own risk.

## Download

Desktop builds are published on [GitHub Releases](https://github.com/RuJect/osu-oss/releases). Choose the Windows installer, Linux AppImage, or macOS archive for your machine. Builds marked **Pre-release** are nightlies. Available platforms can vary by release.

On first launch, the client downloads the matching authentication files. Restart the client after the download finishes.

## Platform support

| Tier | Platforms | Support |
| --- | --- | --- |
| 1 | Linux (x64), Windows (x64) | Primary support |
| 2 | macOS (x64, arm64) | Secondary support |
| 3 | Android (arm64) | Experimental support |

All other platforms and architectures, including iOS, are planned or currently unsupported. Android builds are available as experimental debug APKs with limited functionality. See the [build guide](docs/dev/building.md) for details.

## Features

- Custom themes, glass effects, and adjustable toolbar, notification, and settings panel positions.
- Custom interface fonts loaded from BMFont files, assignable per interface role, with live previews.
- Menu skin cursors, configurable cursor trails, and gameplay presentation options.
- JavaScript scripting with an in-game editor and console (`Ctrl+F4`), a command palette (`Ctrl+Space`), and an [experimental plugin system](docs/plugins.md) with built-in C# plugins and external C#/JavaScript packages.

See the [documentation](docs/README.md) for setup, settings, themes, scripting, plugins, and building from source.

## Contributing

The [RuJect Forgejo repository](https://git.ruject.fun/RuJect/osu-oss) is the main repository. GitHub is a mirror and hosts release downloads. Please send [issues](https://git.ruject.fun/RuJect/osu-oss/issues) and [pull requests](https://git.ruject.fun/RuJect/osu-oss/pulls) to Forgejo when possible. See [CONTRIBUTING.md](CONTRIBUTING.md).

## Credits

- [ppy/osu](https://github.com/ppy/osu) — the original osu!lazer client, framework, and rulesets this fork is built on.
- [torii](https://github.com/ShikkesoraSIM/torii) — the theming system and glass surfaces behind the built-in themes, and the idea for skipping breaks.
- [g0v0](https://github.com/GooGuTeam/g0v0) — legacy skinning, including the stable-style song select interface, and inspiration for the [Screenshot Gallery](https://github.com/g0v0-team/g0v0/blob/820f179e0595f79ed540f4d28e02899fb4cfb451/osu.Game/Overlays/Screenshots/ScreenshotOverlay.cs).
- [mosu](https://github.com/morasooma/mosu) — the custom interface font system.

## Licence

Based on [ppy/osu](https://github.com/ppy/osu) and distributed under the [MIT license](LICENCE). osu! and ppy branding, game resources, and downloaded authentication files are subject to their respective terms.
