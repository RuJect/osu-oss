## Summary

<!-- What changed and why. Keep the PR scope to one coherent change or a small batch. -->

## Related task or issue

<!-- TASK-XX-YY, "Closes #...", or a short reference. -->

## Area and priority

<!-- Area: plugins, scripting, commands, config, theming, cursor, toolbar, auth, servers, upstream, qol. Priority: P0/P1/P2. -->

## Risk and platform support

- Risk: <!-- Low / Medium / High; include platform, upstream, saved-data, or API impact. -->
- [ ] Tier 1 platforms (Linux x64, Windows x64) are supported; Tier 2/3 impact or exceptions are explained if applicable.

## Feature gate, tests, and documentation

- [ ] New features have an off switch that restores stock osu! behaviour.
- [ ] The disabled path is covered by tests wherever the feature affects existing behaviour.
- [ ] Automated tests cover the main path and relevant edge cases.
- [ ] No new static mutable registries or hardcoded user-facing strings without a documented exception.
- [ ] Documentation is updated if behaviour, data format, or API changed.
- [ ] Plugin API versioning/migration notes are updated if the plugin contract changed.

## Upstream diff and migration

- [ ] Upstream file changes are minimal and justified, or there are no upstream file changes.
- [ ] `Data migration: Not required` or `Data migration: Required` is stated below with a recovery/rollback plan.
- [ ] An ADR is added or linked if this changes an architectural boundary, durable data format, or plugin API policy.
- [ ] For migrations: old-format fixture, idempotency, backup/recovery, and rollback are covered.

Data migration: <!-- Not required / Required: ... -->

## Verification

<!-- Commands run, test results, visual test re-runs if affected, coverage/architecture impact if relevant. -->
