# Baseline сопровождения osu!oss

Дата снятия: 2026-12-23
HEAD: `fb36a790e572197f3a1a53bbf663930eddd91128` (`fix(fonts): restore per-font previews in font selector`)
Последняя точка синхронизации с upstream: `b94c7415bf8983aa3f4d8f2674b9bc8812355c17` (`Sync ppy/osu to 57991d1633e3`, 2026-12-14)

## Upstream-дифф

Команды:

```bash
git log --oneline --grep='Sync ppy/osu' -1
git diff --shortstat b94c7415bf..HEAD
git diff --name-status b94c7415bf..HEAD | awk '{print $1}' | sort | uniq -c
git diff --numstat b94c7415bf..HEAD | awk '$1!="-" {print $1+$2, $1, $2, $3}' | sort -nr | head -25
```

Результат на baseline:

- Коммитов после sync-точки: **55**
- Всего изменённых файлов: **200**
  - добавлено (`A`): **72**
  - изменено (`M`): **127**
  - удалено (`D`): **1**
- Строк: **+10 679 / −480**
- Из них в fork-проектах (`osu.Game.API`, `osu.Game.API.UI`, `osu.Game.Auth`, `osu.Game`): **140 файлов, +7 260 / −434**

Топ-10 файлов по объёму изменений:

| Файл | + | − |
| --- | ---: | ---: |
| `osu.Game.API/BuiltInPlugins/HighlightReel/HighlightReelPlayer.cs` | 533 | 0 |
| `osu.Game.Tests/API/Plugins/HighlightReelDetectorsTest.cs` | 431 | 0 |
| `osu.Game.API/BuiltInPlugins/HighlightReel/HighlightReelDetectors.cs` | 416 | 0 |
| `osu.Game.API/BuiltInPlugins/HighlightReel/HighlightReelSession.cs` | 325 | 0 |
| `osu.Game/Rulesets/Mods/PluginModRegistry.cs` | 320 | 0 |
| `osu.Game.Tests/API/Plugins/PluginHostTest.cs` | 318 | 1 |
| `osu.Game.API/BuiltInPlugins/HighlightReel/HighlightReelOverlay.cs` | 268 | 0 |
| `osu.Game.Tests/Visual/Gameplay/TestSceneHighlightReelPlayback.cs` | 245 | 0 |
| `osu.Game.Tests/API/Plugins/GameplayModsPluginTest.cs` | 231 | 0 |
| `osu.Game.Tests/API/Plugins/HighlightReelVisualDetectorsTest.cs` | 213 | 0 |

## Тесты

Команды:

```bash
python3 .github/scripts/run-test-shard.py game-heavy-visual --list-tests
python3 .github/scripts/run-test-shard.py game-remaining --list-tests
python3 .github/scripts/run-test-shard.py other-projects --list-tests
```

Суммарно: **9 539** тестовых случаев (строки `    <FullyQualifiedName>` в выводе `--list-tests`).

| Шард | Тестов |
| --- | ---: |
| `game-heavy-visual` | 1 575 |
| `game-remaining` | 4 913 |
| `other-projects` | 3 051 |
| **Итого** | **9 539** |

Дополнительно:

- `[TestFixture]`: **420** файлов/фикстур.
- `[FlakyTest]`: **38** атрибутов.

Команда для пересчёта флаков:

```bash
rg -c "\[FlakyTest\]" osu.Game.Tests osu.Game.Rulesets.*.Tests --glob '*.cs' | awk -F: '{s+=$2} END {print "flaky="s}'
rg -n "\[FlakyTest\]" osu.Game.Tests osu.Game.Rulesets.*.Tests --glob '*.cs'
```

`other-projects` включает проекты:

- `osu.Game.Auth.Tests`
- `osu.Game.Rulesets.Catch.Tests`
- `osu.Game.Rulesets.EmptyFreeform.Tests`
- `osu.Game.Rulesets.EmptyScrolling.Tests`
- `osu.Game.Rulesets.Mania.Tests`
- `osu.Game.Rulesets.Osu.Tests`
- `osu.Game.Rulesets.Pippidon.Tests`
- `osu.Game.Rulesets.Taiko.Tests`
- `osu.Game.Tournament.Tests`

## CI и сборка на baseline

- Workflow: `.github/workflows/ci.yml`
  - `inspect-code`: strict сборка (`dotnet build -c Debug -warnaserror osu.Desktop.slnf -p:EnforceCodeStyleInBuild=true`), `dotnet codefilesanity`, InspectCode.
  - `test`: матрица Windows/Linux × SingleThread/MultiThreaded × 3 шарда; на baseline собирались только TRX-отчёты, после `TASK-01-03` дополнительно собирается линейное покрытие Coverlet.
  - `test-results`: скачивает `osu-test-results-*`, публикует отчёт `dorny/test-reporter`, агрегирует `osu-coverage-*` в `osu-coverage-summary`.
- Покрытие (line coverage): на baseline **не собиралось**; после `TASK-01-03` собирается для каждого test-шарда и публикуется сводка по подсистемам (`osu.Game.API`, `osu.Game.API.UI`, `osu.Game.Auth`, fork-части `osu.Game`). Жёсткий порог не вводится; baseline сохраняется в артефакте `osu-coverage-summary`, сравнение с трендом — через `--baseline`. Подробности и исключения: [docs/coverage.md](../../docs/coverage.md).

Состояние сборки на baseline:

- `dotnet build -c Debug --no-restore -m:1 --disable-build-servers -warnaserror -p:EnforceCodeStyleInBuild=true osu.Game/osu.Game.csproj` — 0 warnings, 0 errors.

## Тестовая инфраструктура и статическое состояние на baseline

- `new TemporaryNativeStorage(...)` встречается в **44** тестовых файлах `osu.Game.Tests` и `osu.Game.Auth.Tests`.
- Чтение/запись переменных окружения в коде и тестах: **34** совпадения, включая:
  - `OSU_OSS_DISABLE_FORK_DEFAULTS` — `osu.Game/Configuration/SpecialConfigManager.cs:26-31`, `osu.Game.Tests/Gameplay/CursorEffectsSettingsTest.cs:41-61`;
  - `OSU_AUTH_VERSION_HASH` — `osu.Game.Auth/Android/AndroidSigner.cs:53`, `osu.Game.Auth.Tests/Android/AndroidSignerTest.cs:36-44`;
  - `OSU_AUTH_NO_REEXEC`, `OSU_AUTH_TRANSPLANT`, `AUTHISOLATE*`, `OSU_EXTERNAL_UPDATE_STREAM` — production/auth bootstrap.
- Статические изменяемые коллекции, найденные в fork-разделах на baseline:

```bash
rg -n "static (readonly )?(Dictionary|List|HashSet|ConcurrentDictionary|ConcurrentBag|ConcurrentQueue|Dictionary<|List<|HashSet<|Concurrent)" \
  osu.Game.API osu.Game.API.UI osu.Game.Auth \
  osu.Game/Theming osu.Game/Graphics/Cursor osu.Game/Graphics/Fonts \
  osu.Game/Overlays/Toolbar osu.Game/Configuration osu.Game/Online/Server \
  osu.Game/Overlays/Settings/Sections/Special --glob '*.cs'
```

Примеры: `ThemeManager.available_themes`/`load_errors`, `SpecialFontManager.framework_font_cache`, `SettingSourceAttribute.property_info_cache`, `PluginModRegistry.registrations`, `ModSkinTextureResolver.skin_texture_name_map`, `PluginHarmony.handlers`, `PluginConfigManager.sections_by_lookup`, `ScriptEventBus.mappings`, `CommandValueConverter.object_members`, `PluginLoader.shared_assemblies`.

- `TODO`/`FIXME`/`HACK` в `osu.Game.API`, `osu.Game.API.UI`, `osu.Game.Auth`: **0** совпадений на baseline (долг зафиксирован в roadmap и реестре, а не в комментариях).

## Воспроизведение baseline

```bash
git rev-parse HEAD
git log --oneline --grep='Sync ppy/osu' -1

# upstream-дифф
base=$(git log --format=%H --grep='Sync ppy/osu' -1)
git diff --shortstat "$base"..HEAD
git diff --name-status "$base"..HEAD | awk '{print $1}' | sort | uniq -c
git diff --numstat "$base"..HEAD | awk '$1!="-" {print $1+$2, $1, $2, $3}' | sort -nr | head -25

# количество тестов по шардам
python3 .github/scripts/run-test-shard.py game-heavy-visual --list-tests | grep -c '^    '
python3 .github/scripts/run-test-shard.py game-remaining --list-tests | grep -c '^    '
python3 .github/scripts/run-test-shard.py other-projects --list-tests | grep -c '^    '

# флаки
rg -n "\[FlakyTest\]" osu.Game.Tests osu.Game.Rulesets.*.Tests --glob '*.cs'

# strict build
dotnet build -c Debug --no-restore -m:1 --disable-build-servers \
  -warnaserror -p:EnforceCodeStyleInBuild=true osu.Desktop.slnf
```
