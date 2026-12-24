# osu!oss documentation

## Playing

- [Getting started](getting-started.md) covers downloads, first launch, updates, and common problems.
- [Settings](settings.md) explains the options in Special, including cursor trails and background effects.
- [Servers](servers.md) covers choosing a server, per-server accounts, self-hosted profiles, and g0v0 custom builds.
- [Integrity Mode](integrity-mode.md) explains the mode that starts the client without plugins or JavaScript.
- [Themes](themes.md) shows how to install and edit a theme.
- [Command palette](commands.md) covers keyboard shortcuts, arguments, and examples.

## Extending the client

- [JavaScript scripting](scripting.md) starts with a script you can run in the console.
- [Plugins](plugins.md) covers the experimental plugin subsystem, package format, lifecycle, and API surface.
- [Built-in plugin development](builtin_plugins.md) explains when to move a feature into a plugin and how to register it.
- [Harmony patches](plugin_harmony.md) covers the patch lifecycle for C# plugins.
- [Authentication model](auth-model.md) describes auth modes, file cache guarantees, and trust boundaries.
- [Architecture](architecture.md) covers assembly boundaries, dependency rules, and plugin API versioning.

## Maintenance

- [Maintenance process](maintenance.md) covers issue/PR templates, the Definition of Done, ADR rules, and data-migration marking.
- [Test coverage](coverage.md) explains the CI coverage artifacts, subsystem summary, and known exclusions.
- [Static state inventory](static-state.md) records fork-owned static state, ownership, cleanup, and test-isolation rules.
- [Architecture decisions](adr/README.md) lists the ADR process and template.

See the [build guide](building.md) and [contribution guide](../CONTRIBUTING.md) if you want to work on the client itself.
