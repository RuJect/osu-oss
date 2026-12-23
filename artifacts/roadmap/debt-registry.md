# Реестр долга и известных дефектов osu!oss

Дата инвентаризации: 2026-12-23
Baseline commit: `fb36a790e572197f3a1a53bbf663930eddd91128`
Связанные документы: [README roadmap](README.md), [baseline](maintenance-baseline.md)

## Решение по трекеру

По согласованному решению метки и issues в Forgejo/GitHub для этого реестра не создаются. Области и приоритеты фиксируются колонками ниже; при заведении issue вручную используется поле `Area`/`Priority` из шаблона.

## Области

`plugins`, `scripting`, `commands`, `config`, `theming`, `cursor`, `toolbar`, `auth`, `servers`, `upstream`, `qol`

## Приоритеты

- **P0** — риск безопасности, потери данных, поломки запуска/выгрузки или блокер сопровождения.
- **P1** — заметный технический долг, нестабильность, критичный пробел в тестах или архитектурная граница.
- **P2** — QoL, локализация, оптимизация, документация, исследования.

## Известные дефекты и долг

| ID | Область | Приоритет | Статус | Проблема / долг | Доказательство | Задача |
| --- | --- | --- | --- | --- | --- | --- |
| DEBT-001 | plugins | P0 | open | `PluginBootstrap` совмещает discovery, загрузку, lifecycle и UI-связи; сложно тестировать порядок запуска | `osu.Game.API/Plugins/PluginBootstrap.cs` | TASK-02-01 |
| DEBT-002 | plugins | P0 | open | State machine и threading-контракт плагинов неявные; ошибки активации/остановки плохо изолированы | `osu.Game.API/Plugins/PluginHost.cs`, `PluginLoader.cs` | TASK-02-02 |
| DEBT-003 | plugins | P0 | open | Permission-модель не покрыта матрицей отказов для `bus`/`data`/`js`/`harmony`/`trusted` | `osu.Game.API/Plugins/PluginManifest.cs`, `PluginContext.cs` | TASK-02-03 |
| DEBT-004 | plugins | P0 | open | Сбой плагина может оставить зарегистрированные сервисы/ресурсы; нужен аудит cleanup | `osu.Game.API/Plugins/PluginHost.cs` | TASK-02-04 |
| DEBT-005 | plugins | P1 | open | Загрузчик и валидация пакетов требуют ужесточения (пути, DLL-подмена, манифесты) | `osu.Game.API/Plugins/PluginLoader.cs` | TASK-02-05 |
| DEBT-006 | plugins | P1 | open | Статические изменяемые реестры: `PluginHarmony.handlers`, `PluginConfigManager.sections_by_lookup`, `PluginModRegistry.registrations` | `osu.Game.API/Plugins/PluginHarmony.cs:247`, `osu.Game.API/Plugins/PluginConfigManager.cs:31`, `osu.Game/Rulesets/Mods/PluginModRegistry.cs:15` | TASK-02-06, TASK-03-06 |
| DEBT-007 | plugins | P1 | open | Надёжность `PluginConfigManager`/`plugins.json` при повреждении и параллельной записи | `osu.Game.API/Plugins/PluginSettingsStore.cs`, `PluginConfigManager.cs` | TASK-02-07 |
| DEBT-008 | plugins | P1 | open | Plugin Manager не даёт достаточной диагностики и UX восстановления | `osu.Game.API/Plugins/PluginManager*`, UI Plugin Manager | TASK-02-08 |
| DEBT-009 | plugins | P1 | open | Контракт совместимости API плагинов и deprecation не формализованы | `osu.Game.API/Plugins/PluginApi.cs`, `docs/plugins.md` | TASK-02-09, TASK-03-07 |
| DEBT-010 | plugins | P2 | open | Документация и примеры плагинов отстают от фактического API | `docs/plugins.md`, `docs/builtin_plugins.md` | TASK-02-10 |
| ARCH-001 | plugins | P1 | open | `osu.Game.API` ссылается на `osu.Game.Rulesets.Osu`; контракт API зависит от конкретного ruleset | `osu.Game.API/osu.Game.API.csproj:10` | TASK-03-02 |
| ARCH-002 | plugins | P1 | open | UI-типы и оверлеи находятся в runtime-сборке API (`ScriptOverlay`, настройки/оверлеи built-in плагинов) | `osu.Game.API/Scripting/ScriptOverlay.cs`, `osu.Game.API/BuiltInPlugins/*SettingsView.cs`, `HighlightReelOverlay.cs` | TASK-03-03 |
| ARCH-003 | plugins | P1 | open | Встроенные плагины находятся в публичной `osu.Game.API` и влияют на её размер/версию | `osu.Game.API/BuiltInPlugins/` | TASK-03-04 |
| ARCH-004 | plugins | P0 | open | Desktop и Android собирают подсистемы запуска/остановки по-разному | `osu.Desktop/Program.cs`, `osu.Desktop/OsuGameDesktop.cs`, `osu.Android/OsuGameAndroid.cs` | TASK-03-05 |
| ARCH-005 | qol | P1 | open | Статическое изменяемое состояние форка не инвентаризировано единообразно: `ThemeManager`, `SpecialFontManager`, `SettingSourceAttribute`, `ModSkinTextureResolver` и др. | `osu.Game/Theming/ThemeManager.cs:53-54`, `osu.Game/Graphics/Fonts/SpecialFontManager.cs:44`, `osu.Game/Configuration/SettingSourceAttribute.cs:218`, `osu.Game/Rulesets/Mods/ModSkinTextureResolver.cs:21` | TASK-03-06 |
| ARCH-006 | plugins | P1 | open | Целевая карта зависимостей и ADR отсутствуют; правила для guards не утверждены | `artifacts/roadmap/EPIC-03-api-composition.md` | TASK-03-01 |
| ARCH-007 | plugins | P1 | open | Политика версионирования и deprecation API не документирована полностью | `PluginApi.VERSION = 1.6.0`, `<Version>1.3.0</Version>`, `docs/plugins.md` | TASK-03-07 |
| SCRIPT-001 | scripting | P0 | open | Нет negative-матрицы безопасности для `osu.*` API (файлы, сеть, CLR, storage) | `osu.Game.API/Scripting/`, `osu.Game.Tests/API/Scripting/` | TASK-04-01 |
| SCRIPT-002 | scripting | P0 | open | Нет лимитов выполнения/отмены/защиты от зависания скриптов | `osu.Game.API/Scripting/ScriptRuntime*` | TASK-04-02 |
| SCRIPT-003 | scripting | P1 | open | Жизненный цикл скриптов и очистка ресурсов не покрыты системно | `osu.Game.API/Scripting/` | TASK-04-03 |
| SCRIPT-004 | scripting | P1 | open | Контракты провайдеров `osu.*` требуют аудита на согласованность | `osu.Game.API/Scripting/*Provider.cs` | TASK-04-04 |
| SCRIPT-005 | scripting | P1 | open | `ScriptManager`/`ScriptEngineFactory`/`ScriptRunner` перегружены ответственностями | `osu.Game.API/Scripting/` | TASK-04-05 |
| SCRIPT-006 | scripting | P1 | open | Недостаточно unit-тестов редактора и документа скриптов; visual-тестов консоли/редактора | `osu.Game.Tests/API/Scripting/`, `osu.Game.Tests/Visual/` | TASK-04-06, TASK-04-07 |
| SCRIPT-007 | scripting | P2 | open | Строки и UX скриптинга не локализованы/не выверены | `osu.Game.API/`, `osu.Game.API.UI/`, `Localisation/` | TASK-04-08 |
| CMD-001 | commands | P1 | open | `CommandBootstrap` монолитный, команды не разбиты на модули | `osu.Game.API/Commands/CommandBootstrap.cs` | TASK-05-01 |
| CMD-002 | commands | P1 | open | Мало интеграционных и визуальных тестов выполнения команд и command palette | `osu.Game.Tests/API/Commands/`, `osu.Game.Tests/Visual/` | TASK-05-02, TASK-05-03 |
| CMD-003 | commands | P1 | open | Согласованность ошибок/парсинга/подсказок и надёжность событий `CommandRegistry` требуют проверки | `osu.Game.API/Commands/` | TASK-05-04, TASK-05-05 |
| CMD-004 | commands | P2 | open | Scoped-команды для плагинов/скриптов не спроектированы; локализация/документация отстают | `docs/commands.md` | TASK-05-06, TASK-05-07 |
| CFG-001 | config | P0 | open | Тесты и production зависят от глобальной env-переменной `OSU_OSS_DISABLE_FORK_DEFAULTS` | `osu.Game/Configuration/SpecialConfigManager.cs:26-31`, `osu.Game.Tests/Gameplay/CursorEffectsSettingsTest.cs:41-61` | TASK-06-04 |
| CFG-002 | config | P0 | open | `SpecialConfigManager` совмещает слишком много доменов настроек | `osu.Game/Configuration/SpecialConfigManager.cs` | TASK-06-01 |
| CFG-003 | config | P0 | open | Нет версионирования схемы и миграций конфигурации | `SpecialConfigManager.cs`, `SpecialStorage.cs` | TASK-06-02 |
| CFG-004 | config | P0 | open | Запись конфига не атомарна; нет backup/восстановления при повреждении | `SpecialConfigManager`/`IniConfigManager` storage | TASK-06-03 |
| CFG-005 | config | P0 | open | Нет матрицы feature gates и системных тестов отключённого пути | `SpecialConfigManager.cs`, `AGENTS.md` | TASK-06-05 |
| CFG-006 | config | P1 | open | Миграции `SpecialStorage` не покрывают конфликты, частичную копию и повторный запуск | `osu.Game/IO/SpecialStorage.cs`, `osu.Game.Tests/NonVisual/SpecialStorageTest.cs` | TASK-06-06 |
| CFG-007 | config | P2 | open | UX Special-настроек: поиск, валидация, сброс, экспорт не унифицированы | `osu.Game/Overlays/Settings/Sections/Special/` | TASK-06-07 |
| CFG-008 | config | P2 | open | Строки настроек Special не локализованы/не выверены | `osu.Game/Overlays/Settings/Sections/Special/`, `Localisation/` | TASK-06-08 |
| THEME-001 | theming | P1 | open | `ThemeManager` — статический сервис с изменяемыми списками | `osu.Game/Theming/ThemeManager.cs:53-54` | TASK-07-01 |
| THEME-002 | theming | P1 | open | Валидация тем и отчёт об ошибках недостаточны | `osu.Game/Theming/ThemeManager.cs` | TASK-07-02 |
| THEME-003 | theming | P1 | open | Потокобезопасная перезагрузка и семантика live preview не формализованы | `ThemeManager.cs`, `OsuGameBase.cs` | TASK-07-03 |
| THEME-004 | theming | P1 | open | Недостаточно visual-тестов тем и QoL настроек | `osu.Game.Tests/Visual/Theming/`, `Settings/Sections/Special/` | TASK-07-04 |
| FONT-001 | theming | P1 | open | Custom font подсистема требует аудита и расширенных тестов | `osu.Game/Graphics/Fonts/`, `osu.Game.Tests/NonVisual/SpecialFontTest.cs` | TASK-07-05 |
| FONT-002 | theming | P2 | open | QoL и локализация шрифтов/тем | `osu.Game/Graphics/Fonts/`, `docs/custom-fonts.md` | TASK-07-06 |
| CURSOR-001 | cursor | P1 | open | `CursorTrail` перегружен; lifecycle меню/gameplay и ghosting/motion blur требуют декомпозиции и тестов | `osu.Game/Graphics/Cursor/` | TASK-08-01, TASK-08-02, TASK-08-03 |
| CURSOR-002 | cursor | P1 | open | Единый lifecycle камеры/эффектов и настройки курсора/камеры не покрыты пресетами/тестами | `osu.Game/Graphics/Cursor/`, `osu.Game.Tests/Gameplay/` | TASK-08-04, TASK-08-05, TASK-08-06 |
| TOOLBAR-001 | toolbar | P1 | open | `Toolbar` монолитный; сериализация layout и владение script/plugin виджетами требуют укрепления | `osu.Game/Overlays/Toolbar/` | TASK-09-01, TASK-09-02, TASK-09-03 |
| TOOLBAR-002 | toolbar | P1 | open | Недостаточно покрытия раскладок/overflow/ориентаций; UX и локализация тулбара | `osu.Game/Overlays/Toolbar/`, `osu.Game.Tests/Visual/Menus/TestSceneToolbar.cs` | TASK-09-04, TASK-09-05 |
| AUTH-001 | auth | P0 | open | Нет модели угроз и аудита работы с секретами/токенами | `osu.Game.Auth/`, `docs/servers.md` | TASK-10-01 |
| AUTH-002 | auth | P0 | open | Недостаточно unit-тестов auth-изоляции и supervisor; тест мутирует process env `OSU_AUTH_VERSION_HASH` | `osu.Game.Auth.Tests/Android/AndroidSignerTest.cs:36-44`, `osu.Game.Auth/Redirect/` | TASK-10-02 |
| AUTH-003 | auth | P1 | open | Надёжность provisioning и файлового кэша auth-blobs не покрыта сценариями сбоев | `osu.Game.Auth/`, `osu.Game/IO/SpecialStorage.cs` | TASK-10-03 |
| AUTH-004 | auth | P1 | open | Границы provisioning/signing/platform isolation размыты | `osu.Game.Auth/Android/`, `osu.Game.Auth/Redirect/` | TASK-10-04 |
| SERVERS-001 | servers | P1 | open | Серверный реестр и менеджер требуют укрепления и тестов | `osu.Game.API/Server/ServerRegistry.cs`, `osu.Game.Tests/Online/Server/` | TASK-10-05 |
| INTEGRITY-001 | auth | P1 | open | Решение Integrity Mode размазано по платформам/подсистемам | `OsuGameBase.cs`, bootstrap-классы, `docs/integrity-mode.md` | TASK-10-06 |
| AUTH-005 | auth | P1 | open | Первый запуск и legacy-миграции auth-хранилищ требуют регрессионных тестов | `osu.Game/Overlays/OsuOssFirstSetup/`, `SpecialStorage.cs` | TASK-10-07 |
| AUTH-006 | auth | P2 | open | Локализация и документация auth/серверов/Integrity Mode | `docs/servers.md`, `docs/integrity-mode.md` | TASK-10-08 |
| BUILTIN-001 | qol | P2 | open | Highlight Reel: отмена, кэш и производительность не покрыты системно | `osu.Game.API/BuiltInPlugins/HighlightReel/` | TASK-11-01 |
| BUILTIN-002 | qol | P2 | open | Highlight Reel/Key Overlay: ошибки, UX и локализация | `BuiltInPlugins/HighlightReel/`, `BuiltInPlugins/KeyOverlay/` | TASK-11-02 |
| BUILTIN-003 | plugins | P2 | open | Gameplay Mods: граничные сценарии локальных модов | `BuiltInPlugins/GameplayMods/`, `osu.Game.Tests/API/Plugins/GameplayModsPluginTest.cs` | TASK-11-03 |
| BUILTIN-004 | qol | P2 | open | Blender и replay-ядро: регрессии и уменьшение core-диффа | `osu.Game.Rulesets.Blender/`, `osu.Game/Screens/Play/` | TASK-11-04 |
| BUILTIN-005 | qol | P2 | open | Replay seek/frame stability: нет общих helper'ов | `osu.Game.Tests/Visual/Gameplay/TestSceneHighlightReelPlayback.cs` | TASK-11-05 |
| UPSTREAM-001 | upstream | P1 | open | Нет воспроизводимого baseline/отчёта по upstream-диффу в инструментах (числа есть только в baseline-артефакте) | `artifacts/roadmap/maintenance-baseline.md`, `.forgejo/scripts/` | TASK-12-01 |
| UPSTREAM-002 | upstream | P1 | open | Патч-поверхность upstream-файлов большая (200 файлов, 10.7k+ строк на baseline) | `artifacts/roadmap/maintenance-baseline.md` | TASK-12-02 |
| UPSTREAM-003 | upstream | P1 | open | Автоматизация sync не показывает пересечения/конфликты и не прикладывает отчёт к PR | `.forgejo/scripts/sync-upstream.py`, `.forgejo/workflows/sync-upstream.yml` | TASK-12-03 |
| UPSTREAM-004 | upstream | P1 | open | Нет CI-гейтов для покрытия, архитектуры и документации | `.github/workflows/ci.yml` | TASK-12-04, TASK-01-03, TASK-01-05 |
| DIAG-001 | qol | P1 | open | Нет diagnostics bundle с редакцией секретов | `SpecialStorage.GetLogs`, `osu.Game/Overlays/Settings/` | TASK-12-05 |
| LOC-001 | qol | P2 | open | Hardcoded пользовательские строки в fork-коде не аудированы | `osu.Game.API/`, `osu.Game/Overlays/Settings/Sections/Special/`, `Localisation/` | TASK-12-06 |
| PERF-001 | qol | P2 | open | Нет baseline производительности highlight/replay/cursor/toolbar/theme/config | `osu.Game.Benchmarks/` | TASK-12-07 |
| DOC-001 | qol | P2 | open | Нет архитектурного обзора/ADR и сверки документации | `docs/` | TASK-12-08 |
| FOUND-001 | qol | P0 | closed | Падение `TextFlowContainer` при выборе широкого моноширинного шрифта (фиксированный пробел 5px переносился) | `osu.Game/Graphics/UserInterfaceV2/FormFieldCaption.cs`, commit `e75407c14a` | — |
| FOUND-002 | qol | P1 | closed | Селектор шрифтов перестал показывать шрифты их собственным начертанием | `osu.Game/Overlays/Settings/Sections/Special/SpecialFontDropdown.cs`, commit `fb36a790e5` | — |
| FOUND-003 | qol | P1 | closed | Версия `PluginApi.VERSION` (1.6.0) расходилась с `<Version>` проекта API (1.3.0) | `osu.Game.API/Plugins/PluginApi.cs`, `osu.Game.API/osu.Game.API.csproj`, commit `37e80a0c8a` | — |
| FOUND-004 | qol | P0 | closed | Нет line coverage в CI и сводки по подсистемам | `.github/coverage.runsettings`, `.github/scripts/summarize-coverage.py`, `.github/workflows/ci.yml`, commit `908a3e9d95` | — |
| FOUND-005 | qol | P0 | closed | Повторяющаяся настройка временных хранилищ/конфигов/плагинов в тестах; env-мутация в тестах | `osu.Game.Testing/`, `osu.Game.Tests/`, `osu.Game.Auth.Tests/`, commit `039340ab10` | — |
| FOUND-006 | qol | P1 | closed | Нет architecture guards и allowlist для нового долга | `osu.Game.Architecture.Tests/`, commit `e0db172fd2` | — |
| FOUND-007 | qol | P1 | closed | Нет maintenance-шаблонов issue/PR и закреплённого DoD | `.forgejo/ISSUE_TEMPLATE/`, `.forgejo/PULL_REQUEST_TEMPLATE.md`, `.github/ISSUE_TEMPLATE/`, `.github/PULL_REQUEST_TEMPLATE.md`, `docs/maintenance.md`, commit `dac8ded550` | — |

## Известные флаки

На baseline зафиксировано **38** атрибутов `[FlakyTest]` в тестовых проектах. Основные места:

- `osu.Game.Rulesets.Osu.Tests/TestSceneSliderSnaking.cs`
- `osu.Game.Rulesets.Osu.Tests/TestSceneSpinnerInput.cs`
- `osu.Game.Tests/Visual/Multiplayer/TestSceneMultiplayer.cs`
- `osu.Game.Tests/Visual/SongSelect/TestSceneBeatmapRecommendations.cs`
- `osu.Game.Tests/Visual/Gameplay/TestSceneLeadIn.cs`
- `osu.Game.Tests/Visual/Gameplay/TestSceneSkipOverlay.cs`
- `osu.Game.Tests/Database/BackgroundDataStoreProcessorTests.cs`
- `osu.Game.Tests/Visual/Navigation/TestSceneScreenNavigation.cs`

Полный список обновляется командой из `maintenance-baseline.md`.

## Примечание

Записи `FOUND-*` закрыты в рамках EPIC-01; после завершения задач EPIC-01 соответствующие строки можно перенести в архив или удалить при следующей ревизии реестра.
