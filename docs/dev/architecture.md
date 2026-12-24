# Architecture

osu!oss adds plugins, scripting, commands, authentication, theming, and UI features on top of the upstream osu! codebase. This document describes the assembly boundaries those features preserve and how changes affect the plugin API contract. The durable decision is recorded in [ADR-0001](adr/0001-assembly-boundaries.md).

## Assembly map

### Current

```text
osu.Desktop
  -> osu.Game
  -> osu.Game.API
  -> osu.Game.API.UI
  -> osu.Game.Auth
  -> osu.Game.Auth.Supervisor   (packaged executable; ReferenceOutputAssembly=false)
  -> osu.Game.Rulesets.{Osu,Catch,Mania,Taiko,Blender}
  -> osu.Game.Tournament

osu.Android
  -> osu.Game
  -> osu.Game.API.UI             (brings osu.Game.API transitively)
  -> osu.Game.Rulesets.{Osu,Catch,Mania,Taiko}

osu.Game.API.UI -> osu.Game.API, osu.Game
osu.Game.API    -> osu.Game, osu.Game.Rulesets.Osu (temporary)
osu.Game.Auth   -> osu.Game
osu.Game.Auth.Supervisor -> standalone; only shares linked isolation source files
```

`osu.Game.API` currently contains both the public extension contract and its runtime, the built-in plugins, and some concrete UI implementations. `osu.Game.API.UI` already holds the command palette, plugin manager, and scripting console. The built-in plugins are the reason `osu.Game.API` references `osu.Game.Rulesets.Osu`.

### Target

```text
osu.Desktop / osu.Android (composition roots)
  -> osu.Game.API.BuiltInPlugins   (built-in plugins and their UI)
  -> osu.Game.API.UI               (UI shell: command palette, plugin manager, scripting console)
  -> osu.Game.API                  (plugin/script contracts and runtime host)
  -> osu.Game                      (core game and fork services)
  -> osu.Game.Rulesets.*           (as required by the platform)
  -> osu.Game.Tournament           (desktop only)
  -> osu.Game.Auth                 (desktop only)
       packages osu.Game.Auth.Supervisor (standalone executable)

osu.Game.API.UI -> osu.Game.API, osu.Game
osu.Game.API.BuiltInPlugins -> osu.Game.API, osu.Game, rulesets used by built-ins
osu.Game.API -> osu.Game
osu.Game.Auth -> osu.Game
osu.Game.Auth.Supervisor -> no game, framework, API, or auth assembly references
```

The target keeps four kinds of code separate without multiplying contracts across new boundary assemblies:

- **Contracts and runtime host stay together in `osu.Game.API`.** External plugins reference one stable contract assembly, and its assembly version stays synchronized with `PluginApi.VERSION`. Splitting contracts and runtime into separate assemblies would force plugin packages and the loader to manage another host assembly without a current platform requirement. Inside the assembly, contracts, hosting, scripting, commands, and services remain separated by namespace and dependency direction.
- **UI stays in `osu.Game.API.UI` and built-in plugin UI moves with the built-ins.** Runtime code must not implement concrete screens, overlays, settings views, or panel layouts.
- **Built-in plugins move to `osu.Game.API.BuiltInPlugins`.** Built-ins may depend on the rulesets they target; the public runtime API must not. Moving built-ins out isolates their frequent UI and gameplay changes from the contract assembly.
- **Authentication remains in `osu.Game.Auth`.** The seccomp supervisor remains a standalone executable with no dependency on the game or auth assemblies; it compiles the shared isolation primitives directly.

## Rules by assembly

### `osu.Game`

- Owns the upstream game, shared fork game services, and UI-facing game types.
- Must not reference `osu.Game.API`, `osu.Game.API.UI`, `osu.Game.API.BuiltInPlugins`, `osu.Game.Auth`, `osu.Game.Auth.Supervisor`, or a platform composition root.
- Exposes fork services through instance-scoped game dependencies. Shared mutable state must not be introduced as a static registry.
- Public types used by the plugin contract (`PluginMod`, gameplay hooks, score and beatmap types used in plugin signatures) are part of the effective contract described below.

### `osu.Game.API`

- Owns the public plugin and scripting contracts, plugin host, discovery and validation, permissions, scripting runtime, command execution contracts, and permission-gated services.
- May reference `osu.Game`.
- Must not reference any `osu.Game.Rulesets.*` assembly, `osu.Game.API.UI`, `osu.Game.API.BuiltInPlugins`, `osu.Game.Auth`, `osu.Game.Auth.Supervisor`, or a composition root.
- Must not own concrete UI implementations, built-in plugin implementations, or their settings views and overlays. Contract signatures may reference framework presentation primitives where plugins need to supply drawables, icons, or UI factories, but runtime API code must not import specific game UI layers such as `osu.Game.Overlays`, `osu.Game.Screens`, `osu.Game.Rulesets.UI`, or `osu.Framework.Screens` for its own implementation.
- New static mutable registries and events are forbidden. Remaining process-wide state is inventoried in [Static state inventory](static-state.md).

### `osu.Game.API.UI`

- Owns command palette, plugin manager, scripting console, and other UI that operates on runtime API services.
- May reference `osu.Game.API` and `osu.Game`.
- Must not reference ruleset assemblies, authentication assemblies, built-in plugin implementations, or platform composition roots.
- Must not be referenced by `osu.Game`, `osu.Game.API`, rulesets, or authentication assemblies. Runtime code reaches UI through contracts and services rather than by depending on this assembly.

### `osu.Game.API.BuiltInPlugins` (target)

- Owns built-in plugin implementations, their manifests, settings, overlays, and UI.
- May reference `osu.Game.API`, `osu.Game`, `osu.Game.API.UI` if needed for shared UI building blocks, and the rulesets targeted by built-ins.
- Must not be referenced by `osu.Game`, `osu.Game.API`, `osu.Game.API.UI`, rulesets, or authentication assemblies. Composition roots register the built-ins with the plugin bootstrap.
- Built-in manifests keep their existing IDs, storage locations, settings, and registration order.

### Rulesets

- Ruleset assemblies reference `osu.Game` as upstream requires. `osu.Game.Rulesets.Osu` (and any other ruleset) must not be referenced by `osu.Game.API`.
- Ruleset-specific plugin mods and built-in plugin features live with built-ins or in shared contracts, not in the runtime API assembly.

### `osu.Game.Auth` and `osu.Game.Auth.Supervisor`

- `osu.Game.Auth` may reference `osu.Game`. It must not reference plugin/scripting UI or built-in plugin assemblies, rulesets, or composition roots.
- `osu.Game.Auth.Supervisor` is a standalone process executable. It must not add project references to game, framework, API, auth, ruleset, or composition-root assemblies; shared isolation primitives are linked as source files.
- Desktop packages the supervisor output without referencing its assembly. Android does not ship the desktop redirect supervisor.

### Composition roots (`osu.Desktop`, `osu.Android`)

- Composition roots are the only place platform-specific wiring, startup order, shutdown order, and platform feature gates are assembled.
- Desktop may reference core, rulesets, tournament, auth, runtime API, API UI, and built-ins. Android may reference core, rulesets, runtime API, API UI, and built-ins, but excludes desktop auth and external plugin discovery.
- Library assemblies must never reference a composition root. Platform roots must use the same subsystem lifecycle contracts and differ only through explicit platform options.

### Test and benchmark assemblies

- Test and benchmark projects may reference the assemblies under test. Those references are not part of the production dependency graph and never create a dependency edge for shipped assemblies.

## Plugin API versioning

`PluginApi.VERSION` in `osu.Game.API/Plugins/PluginApi.cs` is the plugin contract version. `osu.Game.API.csproj` `<Version>` must stay equal to it, and the test suite verifies the match. Version increments follow the semantics in [Plugins](plugins.md#api-versioning): major for incompatible contract changes, minor for backwards-compatible capabilities, and patch for contract-preserving fixes.

| Changed assembly | Effect on `PluginApi.VERSION` |
| --- | --- |
| `osu.Game.API` | Authoritative owner. Bump major, minor, or patch according to the public contract, lifecycle, permission, manifest, and scripting changes in [Plugins](plugins.md#api-versioning), and update the project version at the same time. Internal refactors with no contract or shipped behavior change do not require a bump. |
| `osu.Game` | No automatic bump. If a change to public game types, plugin mod hooks, gameplay services, or host behavior observable by plugins/scripts changes the effective contract, bump the contract in `osu.Game.API` with the matching severity. Internal game-only changes do not affect the version. |
| `osu.Game.API.UI` | No automatic bump. UI-only changes do not affect the contract. Changes to plugin/script-visible UI service behavior or new requirements on the runtime API bump `PluginApi.VERSION` through the affected API change. |
| `osu.Game.API.BuiltInPlugins` (target) | No automatic bump. Built-ins are versioned by their own manifest `version`; UI or gameplay changes inside a built-in do not change the host contract. If a built-in needs a new host capability, add that capability to `osu.Game.API` and bump the contract there. Extracting built-ins or moving their code must preserve their IDs and stored data without requiring a contract bump. |
| Ruleset assemblies | No automatic bump. Changes to public ruleset types or behavior used by plugin mods or plugin-visible contracts are contract-impacting and require the corresponding `PluginApi.VERSION` bump in `osu.Game.API`. |
| `osu.Game.Auth` | No impact. Authentication changes do not alter the plugin API unless an auth capability becomes part of the plugin services contract, in which case the contract change is versioned in `osu.Game.API`. |
| `osu.Game.Auth.Supervisor` | No impact. Its control protocol and packaging compatibility are internal to the auth subsystem and do not change `PluginApi.VERSION`. |
| `osu.Desktop` / `osu.Android` | No automatic bump. Changes to plugin/script bootstrap ordering, lifetime, platform availability, or shutdown behavior that plugins or scripts can observe require the matching contract change and bump in `osu.Game.API`. |
| Test and benchmark projects | No impact. |

## Temporary exceptions and enforcement

Architecture guards in [`osu.Game.Architecture.Tests`](../../osu.Game.Architecture.Tests/) enforce these rules against explicit baselines:

- `Baselines/project-references.txt` records the existing project graph. New edges fail until reviewed against the rules above.
- `Baselines/temporary-exceptions.txt` records the `osu.Game.API -> osu.Game.Rulesets.Osu` edge. It is temporarily allowed only because ruleset-specific built-in plugin code still lives in `osu.Game.API`; moving that code to the built-in assembly and shared contracts removes the edge.
- `Baselines/runtime-api-ui-allowlist.txt` records concrete UI and built-in plugin files currently inside `osu.Game.API`. Entries are removed as UI implementations move to `osu.Game.API.UI` or as built-ins move to their own assembly. New UI implementation files or imports in the runtime API are rejected.
- `Baselines/static-registries-allowlist.txt` records the remaining static collections and events in fork-owned code. New entries require a documented immutable/cache exception or a migration to an instance-scoped service; see [Static state inventory](static-state.md).

The permanent baseline edges are the runtime API's dependency on `osu.Game`, the API UI's dependencies on `osu.Game.API` and `osu.Game`, the auth assembly's dependency on `osu.Game`, and the platform composition roots' assembly wiring. The supervisor has no game assembly references and must remain standalone.
