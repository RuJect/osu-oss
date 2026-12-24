# osu!oss documentation

## Playing

- [Getting started](getting-started.md) covers downloads, first launch, updates, and common problems.
- [Settings](settings.md) explains the osu!oss settings categories, including cursor trails, mods, and background effects.
- [osu!blender](blender.md) explains mixed-ruleset play, per-layer mods and opacity, and Blender replays.
- [Servers](servers.md) covers choosing a server, per-server accounts, self-hosted profiles, and g0v0 custom builds.
- [Integrity Mode](integrity-mode.md) explains the mode that starts the client without plugins or JavaScript.
- [Themes](themes.md) shows how to install and edit a theme.
- [Custom interface fonts](custom-fonts.md) covers the built-in fonts and importing BMFont or vector fonts.
- [Command palette](commands.md) covers keyboard shortcuts, arguments, and examples.

## Extending the client

- [JavaScript scripting](scripting.md) starts with a script you can run in the console.
- [Plugins](plugins.md) explains installing external plugins, built-in plugins, and the Plugin Manager.

## For developers

- [Developer documentation](dev/README.md) indexes the internal guides.
- [Building osu!oss](dev/building.md) covers the development setup, local checks, and Android debug APKs.
- [Architecture](dev/architecture.md) covers assembly boundaries, dependency rules, and plugin API versioning.
- [Plugin development](dev/plugins.md) covers the package format, lifecycle, permissions, and plugin API.
- [Built-in plugin development](dev/builtin_plugins.md) explains when to move a feature into a plugin and how to register it.
- [Harmony patches](dev/plugin_harmony.md) covers the patch lifecycle for C# plugins.
- [Authentication model](dev/auth-model.md) describes auth modes, file cache guarantees, and trust boundaries.
- [Blender replay format](dev/blender-replays.md) documents the fork-specific `OSBR` payload stored in `.osr` files.
- [Maintenance process](dev/maintenance.md) covers issue/PR templates, the Definition of Done, ADR rules, and data-migration marking.
- [Test coverage](dev/coverage.md) explains the CI coverage artifacts, subsystem summary, and known exclusions.
- [Static state inventory](dev/static-state.md) records fork-owned static state, ownership, cleanup, and test-isolation rules.
- [Architecture decisions](dev/adr/README.md) lists the ADR process and template.

See the [contribution guide](../CONTRIBUTING.md) if you want to work on the client itself.
