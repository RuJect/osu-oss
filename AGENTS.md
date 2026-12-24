# osu!oss development guidelines

## Platform support

- Follow the [platform support tiers](README.md#platform-support). Tier 1 support is required for new features.
- Prefer platform-independent implementations and keep shared behavior consistent across platforms. Isolate OS- and architecture-specific code at platform boundaries.
- Exceptions for Tier 2 and below are allowed with a clear justification. Document the affected platforms and the reason in the pull request.

## Plugin architecture

- Follow the [built-in plugin guidelines](docs/dev/builtin_plugins.md). Prefer built-in plugins for cohesive, specialized subsystems with an independent lifecycle.
- Keep small features and shared APIs in the core. Introduce general-purpose plugin extension points where they have a clear use beyond a single feature.
- Use plugin-scoped configuration for plugin-owned settings, and keep the feature implementation inside its plugin.
- The plugin API is experimental. Evaluate compatibility against the client version being developed.

## Scope and API changes

- Do not implicitly introduce new subsystems, expand the plugin API surface, or change an existing API surface as part of an unrelated feature. These changes require prior agreement and separate review. If a feature depends on them, split the change into its own proposal or pull request and discuss it first.
- This is not a reason to add workarounds or hacks to feature code. Implement the feature cleanly against existing abstractions; when they do not fit, raise the required subsystem or API change explicitly instead of bending the design around it.

## Configuration and feature defaults

- Add new core settings to `SpecialConfigManager`. Use plugin-scoped configuration for plugin-owned settings. Use other configuration stores only when a specific technical requirement makes it necessary, and explain the choice in the pull request. Reserve `OsuConfigManager` and the stock configuration for upstream settings.
- Every new feature must have an off switch. Turning it off must restore the corresponding stock osu! behavior. Cover the disabled path wherever the feature affects existing behavior.
- Enable features by default when they improve the everyday experience for most users. Keep potentially disruptive or preference-sensitive features opt-in. For example, leave gameplay camera cursor following off by default because it changes how the playfield moves during gameplay.

## Code and tests

- Follow the repository's `.editorconfig`, the applicable upstream style guides, and the conventions of the surrounding code.
- Reuse existing code and configuration where they fit. Use abstractions and interfaces when they provide a useful boundary or support an actual extension point. Keep implementation details local and use named constants or configuration for values with domain meaning.
- Keep logic, state, and feature gates limited to what the behavior requires. Use comments to explain intent, constraints, or tradeoffs that the code cannot express on its own.
- Cover every new feature with automated tests. Exercise its main behavior and verify that disabling it restores stock behavior.

## Commits and pull requests

- Do not work directly on `master`. Create a separate branch for every feature, fix, or other change.
- Make small, atomic commits. Each commit should represent one coherent change and be easy to review on its own.
- Give each pull request a clearly defined scope. Separate substantial features into their own pull requests. A batch of very small features may share a pull request if the combined diff is easy to review.

See [CONTRIBUTING.md](CONTRIBUTING.md) for the contribution process.
