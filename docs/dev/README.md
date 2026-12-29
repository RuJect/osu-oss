# Developer documentation

These guides are for building, maintaining, and extending osu!oss. User guides live in the [user documentation](../user/README.md).

## Development

- [Building osu!oss](building.md) covers the development setup, local checks, and Android debug APKs.
- [Architecture](architecture.md) covers assembly boundaries, dependency rules, and plugin API versioning.
- [Plugin development](plugins.md) covers the package format, lifecycle, permissions, and C#/JavaScript API.
- [Built-in plugin development](builtin_plugins.md) explains when to move a feature into a plugin and how to register it.
- [Harmony patches](plugin_harmony.md) covers the patch lifecycle for C# plugins.
- [Authentication model](auth-model.md) describes auth modes, file cache guarantees, and trust boundaries.
- [Blender replay format](blender-replays.md) documents the fork-specific `OSBR` payload stored in `.osr` files.

## Maintenance

- [Maintenance process](maintenance.md) covers issue/PR templates, the Definition of Done, ADR rules, and data-migration marking.
- [Test coverage](coverage.md) explains the CI coverage artifacts, subsystem summary, and known exclusions.
- [Static state inventory](static-state.md) records fork-owned static state, ownership, cleanup, and test-isolation rules.
- [Architecture decisions](adr/README.md) lists the ADR process and template.

See [CONTRIBUTING.md](../../CONTRIBUTING.md) and [AGENTS.md](../../AGENTS.md) for contribution rules.
