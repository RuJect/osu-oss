# Test coverage

CI collects line coverage from every desktop test shard using the Coverlet
`XPlat Code Coverage` collector. The existing TRX logs and test reporter stay
unchanged.

## CI output

- Each shard uploads `osu-coverage-<os>-<threading>-<shard>` containing the
  Cobertura reports from its test projects. Reports are produced even when
  some tests fail, as long as the test host finishes and writes its results.
- The `test-results` job merges all downloaded reports and publishes
  `osu-coverage-summary` (`coverage-summary.md` and `coverage-summary.json`).
  The Markdown table is also added to the workflow run summary.
- No hard coverage threshold is enforced. Keep the summary JSON from a CI run
  as a baseline and pass it with `--baseline` to compare future runs:

```sh
python3 .github/scripts/summarize-coverage.py \
  --input coverage \
  --baseline previous-coverage-summary.json \
  --output coverage-summary.md \
  --json coverage-summary.json
```

The table reports covered/valid lines, the line coverage percentage, and an
informational percentage-point delta against the baseline.

## Subsystems

Subsystem paths are configured in
[`.github/scripts/coverage-subsystems.json`](../../.github/scripts/coverage-subsystems.json):

- `osu.Game.API` — runtime API and scripting assembly.
- `osu.Game.API.UI` — API/scripting UI assembly.
- `osu.Game.Auth` — auth module and isolation supervisor.
- `osu.Game (fork)` — fork-owned `osu.Game` folders and files: special
  configuration/storage, theming, cursor, custom fonts, toolbar, Special
  settings, first setup, server management, and plugin mod integration.

`osu.Game` source files outside those paths are upstream code and are not
included in the subsystem totals.

## Known exclusions and gaps

- Only line coverage is summarized. Branch metrics are present in Cobertura
  XML but are not reported or gated.
- Test projects, `osu.Game.Testing`, `Templates/`, `osu.Game.Benchmarks`, and
  ruleset/tournament test assemblies are excluded from instrumentation or not
  part of the four key subsystems.
- Compiler-generated code, generated code attributes, and members marked
  `[ExcludeFromCodeCoverage]` are excluded by `.github/coverage.runsettings`.
- Visual tests (`TestScene*`) run in the normal shards, but visual test and
  framework host code is test code and is excluded. Headless visual runs only
  cover production paths they actually execute, so animation/render-only paths
  may remain uncovered.
- Flaky/retried tests and threading-dependent timing can make individual shard
  numbers vary between runs; that is why the report is informational for now.
- Android/iOS-only code and platform-specific supervisor paths are not
  exercised by desktop test shards and remain visible as coverage gaps rather
  than being silently excluded.

## Local check

Collect and summarize coverage for a single test project:

```sh
dotnet test osu.Game.Auth.Tests/osu.Game.Auth.Tests.csproj -c Debug \
  --collect "XPlat Code Coverage" \
  --settings .github/coverage.runsettings

python3 .github/scripts/summarize-coverage.py \
  --input osu.Game.Auth.Tests/TestResults \
  --output coverage-summary.md
```

Run the summary script smoke tests with:

```sh
python3 -B -m unittest discover -s .github/scripts -p 'test_*.py'
```
