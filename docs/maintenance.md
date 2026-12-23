# Maintenance process

osu!oss uses the same contribution rules for maintenance work as for any other
change. Maintenance tasks focus on reducing debt, improving reliability and
tests, and keeping the fork diff against upstream small and understandable.
The rules here align with [CONTRIBUTING.md](../CONTRIBUTING.md),
[AGENTS.md](../AGENTS.md), and the roadmap's
[Definition of Done](../artifacts/roadmap/README.md#definition-of-done-для-maintenance-задачи).

## Tracker and templates

Forgejo is the main tracker; GitHub is a mirror. Issue and pull request
templates are kept in both repositories' template directories:

- Forgejo: [`.forgejo/ISSUE_TEMPLATE/`](../.forgejo/ISSUE_TEMPLATE/) and
  [`.forgejo/PULL_REQUEST_TEMPLATE.md`](../.forgejo/PULL_REQUEST_TEMPLATE.md)
- GitHub: [`.github/ISSUE_TEMPLATE/`](../.github/ISSUE_TEMPLATE/) and
  [`.github/PULL_REQUEST_TEMPLATE.md`](../.github/PULL_REQUEST_TEMPLATE.md)

The fork does not rely on automatic issue labels for its maintenance registry.
Record the following explicitly in the issue or pull request body:

- **Area:** one of `plugins`, `scripting`, `commands`, `config`, `theming`,
  `cursor`, `toolbar`, `auth`, `servers`, `upstream`, `qol`.
- **Priority:** `P0` (security, data loss, startup/unload failure or maintenance
  blocker), `P1` (noticeable debt, instability, critical test gap or
  architecture boundary), or `P2` (QoL, localisation, performance,
  documentation, research).
- **Risk:** `Low`, `Medium`, or `High`, including affected platforms, upstream
  files, saved data, user settings, and plugin/API impact.
- **Tests:** automated coverage for the main path, plus the disabled path for
  feature gates.
- **Upstream diff impact:** `None`, `Small`, or `Unavoidable`, with a short
  explanation for every changed upstream file.
- **Data migration:** `Not required` or `Required: <plan>` as described below.

When a roadmap task exists, use its stable `TASK-XX-YY` identifier in the
issue and commits. The roadmap lives in the tracked `artifacts/roadmap/`
documents. Templates are identical in both forge directories; update both
when changing them.

Report security issues privately to
[rus07tam+contact@ruject.fun](mailto:rus07tam+contact@ruject.fun), not in a
public issue.

## Definition of Done

A maintenance change is done when all applicable items are satisfied:

- The fix or refactor has the smallest reasonable diff and contains no
  unrelated features.
- The main path is covered by an added or updated automated test. When a
  feature gate is involved, the disabled path is tested as well.
- Every new feature has an off switch that restores the corresponding stock
  osu! behaviour. Turning it off is validated wherever the feature changes
  existing behaviour.
- There are no new static mutable registries and no hardcoded user-facing
  strings without a documented exception. Use instance-scoped services and
  localisation where applicable.
- Documentation is updated when behaviour, data format, configuration, or API
  changes.
- For migrations, idempotency, backup/recovery, rollback expectations, and a
  test using the old data format are covered.
- Changes to upstream files explain why the code cannot live in a fork-owned
  file, and reduce the diff where possible.
- Platform support follows the [support tiers](../README.md#platform-support).
  Tier 1 (Linux x64, Windows x64) is required; Tier 2/3 exceptions are
  justified in the pull request.
- New configuration uses `SpecialConfigManager` for core settings or
  plugin-scoped configuration for plugin settings. `OsuConfigManager` and
  stock configuration stay reserved for upstream settings.
- Placement follows the [built-in plugin guidelines](builtin_plugins.md) and
  the plugin/configuration rules in [AGENTS.md](../AGENTS.md).
- The build and affected tests pass. Visual tests affected by the change are
  stable when re-run.

## Pull request checklist

The PR template contains a short checklist for the three recurring gates:

1. **Feature gate:** the off switch exists and the disabled path restores stock
   behaviour and is covered by tests.
2. **Tests:** the main path and relevant edge cases are covered, and affected
   test shards/builds are run.
3. **Documentation:** behaviour, data format, configuration, and API changes
   are reflected in docs, including plugin API/versioning notes when needed.

Also state the ADR, data-migration, and upstream-diff impact for the change.
Coverage and architecture findings are informational unless the change
introduces a new violation; see [coverage](coverage.md).

## When an ADR is required

Add an Architecture Decision Record under [`docs/adr/`](adr/) when a change
makes a durable decision that future maintenance must follow, for example:

- changing project boundaries or dependency direction, including runtime API
  vs UI vs built-in plugin separation and the shared desktop/Android
  composition root;
- moving ownership of shared state from static/global state to instance
  services or changing lifecycle/threading guarantees;
- changing the plugin API contract, versioning, deprecation, or permissions
  model;
- changing configuration or storage schema, migration policy, backup/recovery
  guarantees, or the on-disk data format;
- changing security/integrity boundaries or platform isolation behavior.

Small refactors that restore the documented design, bug fixes, test additions,
and wording-only documentation changes do not need an ADR. Accepted ADRs are
linked from the issue/PR and remain in the repository as history.

Use [`docs/adr/template.md`](adr/template.md) as the starting point and give
each ADR a sequential number (`0001-short-title.md`) with a status of
`Proposed`, `Accepted`, `Superseded`, or `Rejected`.

## Marking data migrations

Mark any issue or pull request that changes an existing on-disk format or
requires transforming saved user data with the explicit line:

```text
Data migration: Required
```

Otherwise write `Data migration: Not required`. A required migration must
describe:

- the old format and where it lives (configuration, storage, auth cache,
  theme, plugin data, or other persisted state);
- the transformation, version/schema marker, and how repeated runs stay
  idempotent;
- backup/recovery and a failure-safe write path;
- rollback or downgrade expectations;
- an automated test using a fixture in the old format and a test for repeated
  migration runs.

If the migration changes a durable storage decision or format boundary, add an
ADR alongside the migration. Mark the migration requirement in the PR body and
link the related issue/task so reviewers can check it before merging.
