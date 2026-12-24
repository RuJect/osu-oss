# ADR-0001: Assembly boundaries and plugin API composition

- Status: Accepted
- Date: 2026-12-24

## Context

osu!oss extends the upstream client with plugins, scripting, commands, authentication, theming, and UI features. The fork code is spread across `osu.Game`, `osu.Game.API`, `osu.Game.API.UI`, `osu.Game.Auth`, `osu.Game.Auth.Supervisor`, and the desktop and Android composition roots.

The current dependency graph has three pressure points:

1. `osu.Game.API` references `osu.Game.Rulesets.Osu` because ruleset-specific built-in plugins live in the public API assembly.
2. `osu.Game.API` still contains concrete UI implementations and built-in plugin overlays/settings views even though `osu.Game.API.UI` exists, so runtime API and UI changes are coupled.
3. Built-in plugins share the contract assembly with external plugin contracts, so built-in changes and their ruleset dependencies affect the API assembly and its version.

`osu.Game.API.UI` references `osu.Game.API` and `osu.Game`, `osu.Game.Auth` references `osu.Game`, and `osu.Game.Auth.Supervisor` is a standalone executable that must not depend on the game.

## Decision

Keep explicit assemblies for the runtime plugin API, its UI, authentication, and the standalone auth supervisor. Do not add a separate contracts assembly; separate contracts, runtime host, scripting, commands, and services by namespace inside `osu.Game.API`, keep that assembly as the single external plugin contract, and keep its assembly version synchronized with `PluginApi.VERSION`.

Extract built-in plugins, including their ruleset-specific code and UI, into a separate built-in plugin assembly loaded by the composition roots. Runtime API must reference only the core game assembly and must not reference rulesets, built-in plugins, UI, authentication, or composition roots. Composition roots own platform assembly wiring and subsystem lifecycle.

### Current dependency graph

```text
osu.Desktop -> osu.Game, osu.Game.API, osu.Game.API.UI, osu.Game.Auth,
               osu.Game.Rulesets.*, osu.Game.Tournament,
               osu.Game.Auth.Supervisor (packaged without assembly reference)

osu.Android -> osu.Game, osu.Game.API.UI (transitive osu.Game.API),
               osu.Game.Rulesets.{Osu,Catch,Mania,Taiko}

osu.Game.API.UI -> osu.Game.API, osu.Game
osu.Game.API    -> osu.Game, osu.Game.Rulesets.Osu (temporary)
osu.Game.Auth   -> osu.Game
osu.Game.Auth.Supervisor -> standalone; linked isolation sources only
```

### Target dependency graph

```text
osu.Desktop / osu.Android (composition roots)
  -> osu.Game.API.BuiltInPlugins
  -> osu.Game.API.UI
  -> osu.Game.API
  -> osu.Game
  -> required rulesets and platform assemblies
  -> osu.Game.Auth on desktop only
       packages osu.Game.Auth.Supervisor as a standalone process

osu.Game.API.UI -> osu.Game.API, osu.Game
osu.Game.API.BuiltInPlugins -> osu.Game.API, osu.Game, targeted rulesets
osu.Game.API -> osu.Game
osu.Game.Auth -> osu.Game
osu.Game.Auth.Supervisor -> no game, framework, API, or auth assemblies
```

Within `osu.Game.API`, contract signatures may reference framework presentation primitives needed by plugins (for example drawable factories or icons), but concrete screens, overlays, settings views, and panel layouts belong to `osu.Game.API.UI` or the built-in plugin assembly. The runtime API must not import specific game UI layers.

### Consequences for versioning and plugin loading

- `osu.Game.API` remains the single contract assembly referenced by external plugins and the owner of `PluginApi.VERSION`. Its assembly version stays synchronized with `PluginApi.VERSION`. Contract changes bump major, minor, or patch according to `docs/dev/plugins.md`.
- Changes to plugin-visible public types or behavior in `osu.Game`, rulesets, or composition roots are evaluated as contract changes and bump `PluginApi.VERSION` in `osu.Game.API` when they alter the effective contract. Internal changes in those assemblies do not affect the contract version.
- UI changes in `osu.Game.API.UI` do not bump the contract unless they change plugin/script-visible behavior or require new runtime API surface.
- Built-in plugins are versioned by their own manifest versions. Extracting them must preserve IDs, storage paths, settings, and registration order so user data survives, and must not force a contract bump solely for the move.
- `osu.Game.Auth` and the standalone supervisor are not part of the plugin contract and do not affect `PluginApi.VERSION`.
- Plugin loading keeps requiring the host-supplied `osu.Game.dll`, `osu.Game.API.dll`, and `0Harmony.dll`; adding or moving host assemblies must preserve package validation and loader messages.

## Alternatives considered

- **Merge all fork code into `osu.Game` and separate by namespaces only.** Rejected: external plugins need a stable contract assembly and host assembly version, runtime API would pull UI and auth dependencies into plugin references, and the standalone auth supervisor must remain independent of the game.
- **Introduce a separate contracts assembly in addition to the runtime API.** Rejected for now: it would split the plugin reference surface across more host DLLs, complicate package validation and versioning, and is not required by a current platform target. Namespace boundaries inside `osu.Game.API` provide the separation without another shipped assembly. A future platform requirement that needs a headless contract can supersede this decision.
- **Leave built-in plugins in `osu.Game.API` and keep the ruleset reference.** Rejected: built-in gameplay/UI changes would remain coupled to the contract assembly and keep a ruleset dependency in the public runtime API.

## Consequences

The changes are split into follow-up steps that each remove one concrete coupling:

1. Move ruleset-specific built-in logic out of `osu.Game.API` and remove the `osu.Game.API -> osu.Game.Rulesets.Osu` reference.
2. Move concrete UI implementations and built-in settings views/overlays out of `osu.Game.API` into `osu.Game.API.UI` or built-in plugin code, keeping only minimal contracts and services in the runtime API.
3. Extract built-in plugins and their UI into `osu.Game.API.BuiltInPlugins`, preserving manifest IDs, storage locations, settings, and registration order, and load them from the composition roots.
4. Unify desktop and Android subsystem composition and shutdown ordering while preserving platform differences such as Android's built-in-only plugin discovery.
5. Replace process-wide mutable theme and plugin registries with instance-scoped services and keep static state limited to immutable constants and metadata caches.

Each temporary exception in the architecture baselines is associated with one of these steps and is removed by it. The architecture guards in `osu.Game.Architecture.Tests` reject new project references, UI implementation imports in the runtime API, and static mutable registries without an explicit baseline entry. Detailed assembly rules and versioning consequences are maintained in [Architecture](../architecture.md).
