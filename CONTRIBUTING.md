# Contributing to osu!oss

Use the [main repository on RuJect Forgejo](https://git.ruject.fun/RuJect/osu-oss) for [issues](https://git.ruject.fun/RuJect/osu-oss/issues) and [pull requests](https://git.ruject.fun/RuJect/osu-oss/pulls) when possible. GitHub mirrors the code and hosts release downloads.

## Issues

Search existing reports before opening an issue. For bugs, include your osu!oss version, operating system, steps to reproduce, and any relevant logs or screenshots. Remove private data from logs before posting them. For a feature request, describe what you want to do and where the current client gets in the way.

Report security issues privately at [rus07tam+contact@ruject.fun](mailto:rus07tam+contact@ruject.fun). For general questions, you can also reach the maintainer on [Telegram](https://t.me/rus07tam_vf).

## Platform support

Follow the [platform support tiers](README.md#platform-support). Keep features as platform-independent as possible and ensure shared behavior is consistent across platforms. Use platform-specific code only where necessary.

Features must support Tier 1. Exceptions for Tier 2 and below are acceptable when justified. Explain the affected platforms and the reason in the pull request.

## Plugin architecture

Prefer built-in plugins for self-contained, specialized subsystems. Keep small features and shared APIs in their existing core subsystems. See the [built-in plugin guidelines](docs/dev/builtin_plugins.md) for placement criteria and examples.

## Scope and API changes

Introducing new subsystems, expanding the plugin API, or changing an existing API surface requires prior agreement and separate review, as described in [AGENTS.md](AGENTS.md). When proposing such a change, state explicitly why it is needed and what consumes it. For plugin API extensions, also provide concrete examples of when the new capability would be useful, such as a built-in plugin or a realistic external plugin use case.

## Authentication subsystem

Follow the [authentication model](docs/dev/auth-model.md) and keep these restrictions in mind when changing the auth subsystem:

- Adding new authentication methods must be agreed with maintainers beforehand.
- Updating an existing authentication method's algorithm requires justification and is only allowed if the current algorithm is outdated.
- Do not use or bundle third-party or unofficial blobs, including proxies and archives that are not official sources. Work only with official sources.

## Maintenance work

Maintenance, debt, and architecture tasks use the issue and pull request templates in [`.forgejo/`](.forgejo/) (the main tracker) and [`.github/`](.github/) (GitHub mirror). The [maintenance guide](docs/dev/maintenance.md) explains the required Area, Priority, Risk, Tests, Upstream diff impact, and Data migration fields, the Definition of Done, the PR checklist for feature gates/tests/documentation, and when an ADR is needed.

## Pull requests

Maintainers must not push changes directly to `master`. Every change must go through a separate branch and a pull request. Use a topic branch and give each pull request a clearly defined scope. Submit substantial features separately. A batch of very small features may share a pull request if the combined diff is easy to review.

Make small, atomic commits that each represent one coherent change and are easy to review on their own. Link the related issue if there is one and say how you verified the change. The [build guide](docs/dev/building.md) covers the development setup, and [AGENTS.md](AGENTS.md) describes the project's expectations for configuration, feature defaults, code, and tests. Follow the [maintenance guide](docs/dev/maintenance.md) for feature-gate, test, documentation, ADR, and data-migration expectations.

AI-assisted contributions are welcome and must meet the same quality standards as any other contribution. Review and understand the changes you submit, verify their behavior, and provide appropriate test coverage. You are responsible for the correctness and maintainability of the submitted code.

Contributions that add cheats, gameplay automation, or unfair gameplay advantages are out of scope.

For contributions to the original osu! project, see [ppy's contributing guidelines](https://github.com/ppy/osu/blob/master/CONTRIBUTING.md).
