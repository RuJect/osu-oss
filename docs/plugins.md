# Plugins

Plugins extend the client with C# code and JavaScript. The plugin subsystem in [`osu.Game.API`](../osu.Game.API/) manages discovery, activation, enabled state, plugin-scoped services, configuration, and cleanup. The Plugin Manager displays the discovered plugins and controls their runtime lifecycle.

> [!IMPORTANT]
> The plugin system and its API are experimental. Breaking changes can occur between osu!oss releases, including changes to interfaces, lifecycle behavior, and scripting APIs. Build and test plugins against the client version you intend to support.

## Plugin types

- **External plugins** are installed from directories under `osu-oss/plugins`. A package may contain a C# DLL, a JavaScript entry point, or both.
- **Built-in plugins** are compiled into the client and registered in code. They use the same plugin API and lifecycle as external plugins and load before external discovery. See [built-in plugin development](builtin_plugins.md).
- **System (Scripting)** is the built-in host for the global JavaScript scripting environment. Global scripts run in its shared plugin context, with scripting controlled by the Scripting settings.

Desktop clients support both external and built-in plugins. Android currently loads built-in plugins and the system scripting host only. [Integrity Mode](integrity-mode.md) disables the plugin subsystem, including built-in plugins and scripting.

## Installation

Use **Settings → Special → Plugins → Open plugins folder** to find `osu-oss/plugins`. Extract each plugin into its own directory. The manifest belongs at the root of that directory. Restart the client after adding a plugin, then use **Open plugin manager** to check its status or enable and disable it. Install plugins from authors you trust. C# plugins run inside the client process.

## Package layout

A plugin can have a C# DLL, a JavaScript entry point, or both. The entry point filename must match the manifest ID.

```text
osu-oss/plugins/hello_world/
  manifest.json
  bin/hello_world.dll
  scripts/hello_world.js
  res/
  data/
  logs/plugin.log
  config.ini
```

The host provides plugin-scoped directories for read-only resources, persistent data, and logs. A plugin that creates a configuration uses `config.ini` in its plugin directory. Storage is scoped by the manifest ID, so use the ID as the directory name.

For the C# example below, the DLL is the only entry point you need. Save this manifest next to the `bin` directory.

```json
{
  "id": "hello_world",
  "name": "Hello World",
  "version": "1.0.0",
  "apiVersion": "1.6.0"
}
```

Set `"enabledByDefault": false` in the manifest to make a plugin opt-in. The default is `true`, and a saved user preference takes precedence over the manifest default.

Use lowercase letters, digits, and underscores in the ID, starting with a letter. IDs are unique across built-in and external plugins, including disabled ones. `system` is reserved for the scripting host.

Both versions use semantic versioning. The loader checks the API major version when `apiVersion` is supplied. This check is an initial compatibility filter. The experimental API requires testing against the intended client version even when the major versions match.

### API versioning

The plugin API contract version is defined by `PluginApi.VERSION` in [`PluginApi`](../osu.Game.API/Plugins/PluginApi.cs). The `osu.Game.API` assembly/package version is kept synchronized with it and is verified by a unit test, so there is a single version number for both the build and the contract.

- **Major** changes indicate an incompatible contract change: removed or changed public interfaces, changed lifecycle or threading guarantees, changed manifest or scripting semantics, or broken binary compatibility for existing plugins. A major change requires updating the compatibility documentation and providing migration notes.
- **Minor** changes add backwards-compatible capabilities, such as new optional manifest fields, services, or plugin extension points.
- **Patch** changes fix bugs or documentation without changing the contract or requiring plugin changes.

The loader compares only the major version of manifest `apiVersion` with the current API version. Treat every breaking change as a new major version rather than relying on the experimental status of the API.

### Manifest permissions

Declare the required capabilities in the manifest's `permissions` object. Permission names are case-insensitive in JSON.

| Permission | Capability |
| --- | --- |
| `bus` | Subscribe to and publish events through the plugin event service and the JavaScript event API. |
| `data` | Access the plugin's persistent data directory through `context.Data`, `Services.Storage`, or `osu.storage`. |
| `js` | Run the plugin's JavaScript entry point, subject to global scripting settings. |
| `harmony` | Register Harmony patches. Requires a runtime with dynamic code support. |
| `mods` | Register local gameplay mods through `context.Mods`. |
| `toolbar` | Register and arrange toolbar widgets through `context.Toolbar` and `osu.ui.toolbarButton`. |
| `hud` | Register game-wide HUD drawables through `context.Hud` and script overlays through `osu.ui.overlay`. |
| `resultsActions` | Register results screen actions through `context.ResultsActions`. |
| `input` | Observe and synthesize root keyboard and mouse input through `context.Input` and the JavaScript input APIs. |
| `cursorTrails` | Register custom cursor trail effects through `context.CursorTrails`. |
| `music` | Read and control global music playback through `Services.Music` and `osu.music`. |
| `config` | Read and write global osu! settings through `Services.Config` and `osu.config`, and create the plugin's own configuration through `context.CreateConfig`. |
| `notifications` | Post notifications through `Services.Notifications` and `osu.notify`. |
| `servers` | Access the runtime server registry through `Services.Servers`. |
| `services` | Access the raw game and host references through `Services.Game` and `Services.Host`, including the advanced JavaScript `internal` object. |
| `trusted` | Grants every capability. Reserved for built-in infrastructure and ignored in external manifests. |

Permissions default to false, and each permission grants only its listed capability. `trusted` is assigned by the host from the registration origin: an external `manifest.json` cannot request it, and editing a manifest after activation does not change the capabilities of an existing context or services bundle. Built-in plugins declare only the permissions they use.

Denied capabilities never partially register resources. Depending on the entry point, denial is reported as follows:

- Unavailable services and registrations are exposed as `null` (`Services.Game`, `Services.Host`, `Services.Storage`, `Services.Music`, `Services.Config`, `Services.Notifications`, `Services.Servers`, `context.CursorTrails`, `context.Toolbar`, and `Services.InputManager`) or as `undefined` in JavaScript.
- Registration and subscription operations return detached handles and do nothing: events, HUD elements, results actions, toolbar widgets, cursor trails, input subscriptions, mods, and the corresponding JavaScript calls.
- `context.CreateConfig<TSetting>()` throws `InvalidOperationException` without the `config` permission. `PluginHarmony.Apply` throws `PluginHarmonyException` without the `harmony` permission.
- A plugin without `js` does not start its script or exit script, ignores scripting setting changes, and cannot enable CLR access. `osu.type` and CLR interop also require both the `js` permission and the scripting CLR preference.

Permissions control host-provided API surfaces; they are not a process sandbox. C# plugin code still runs with the privileges of the client process, and scripts with CLR access enabled can use .NET types available to the client.

## A minimal C# plugin

Create a .NET 10 class library with assembly name `hello_world`. Reference the matching [osu.Game.API project](../osu.Game.API/osu.Game.API.csproj) or the DLL from the client you are targeting. With a project reference, set `Private="false"` to prevent copying the host API DLL to the output.

```csharp
using osu.Game.API.Plugins;

public sealed class HelloWorldPlugin : PluginBase
{
    public override void Load(PluginContext context)
        => context.Logger.Info("Hello from the plugin.");
}
```

Build with `dotnet build -c Release`, then copy `hello_world.dll` into the plugin's `bin` directory. The loader looks for a public, concrete `PluginBase` subclass with a public parameterless constructor. Keep one entry class per DLL. The host supplies `osu.Game.dll`, `osu.Game.API.dll`, and `0Harmony.dll`. The loader rejects packages that include them in `bin`.

## JavaScript plugins

For a script-only package, set `permissions.js` to `true` and place the entry script in `scripts/<id>.js`. The packaged script uses the same `osu` JavaScript API described in [JavaScript scripting](scripting.md), with services and storage scoped to its plugin. The script can use capabilities the manifest grants, such as `data`, `hud`, `input`, `music`, `config`, and `notifications`; each ungranted capability is unavailable through its JavaScript API as described above. CLR access additionally requires the global scripting setting and is never enabled without the `js` permission. A package that contains both C# and JavaScript shares one plugin context. The C# entry point and any Harmony patches are activated before the script starts.

## Lifecycle and enabled state

- At startup, the host activates the system plugin and enabled built-in plugins, then discovers external packages. Harmony-enabled C# packages are loaded synchronously at startup, and other external packages are prepared in the background and activated on the update thread.
- `PluginBase.Load(PluginContext)` initialises the plugin. `GetHarmonyPatches()` supplies patch classes after `Load` succeeds. See [Harmony patches](plugin_harmony.md).
- `canLoadAtRuntime` defaults to `true` and `canUnloadAtRuntime` defaults to `false`. These flags determine whether enabling, disabling, and reloading can take effect in the running client or require a restart. Enabled state is saved in `osu-oss/plugins/plugins.json`.
- `Unload()` releases resources that the plugin owns, including resources created during a partially completed `Load()`. The host also releases context-owned registrations, scripts, scheduler callbacks, and Harmony patches. Fatal load or scheduler failures follow this cleanup path and leave the plugin in the Error state.
- Reloading creates a fresh plugin instance. Restart the client after replacing a C# plugin DLL, because its assembly stays loaded in the process.

## C# API surface

[`PluginBase`](../osu.Game.API/Plugins/PluginBase.cs) is the entry point contract. [`PluginContext`](../osu.Game.API/Plugins/PluginContext.cs) exposes services scoped to the current activation. Use the existing services when possible and perform drawable, registration, and lifecycle operations on the update thread.

| Entry point | Purpose |
| --- | --- |
| `context.Manifest`, `context.Logger` | Plugin metadata and per-plugin diagnostic logging. |
| `context.Events` | Typed event subscriptions and publication, with the `bus` permission. |
| `context.Scheduler` | Frame callbacks and timers. Timer intervals and elapsed time are measured in milliseconds. |
| `context.CreateConfig<TSetting>()` | Persistent configuration with one typed enum contract per plugin, requiring the `config` permission. |
| `context.Data`, `context.Resources` | Persistent data with the `data` permission, and read-only packaged resources. |
| `context.Input` | Root keyboard and mouse button transitions, including input reset events, with the `input` permission. |
| `context.Hud` | Passive, game-wide drawables that pass input through to the underlying interface, with the `hud` permission. |
| `context.Toolbar` | Toolbar widget registration, positioning, and visibility, with the `toolbar` permission. |
| `context.CursorTrails` | Registration of custom cursor trail effects, with the `cursorTrails` permission. |
| `context.ResultsActions` | Scoped actions on score results screens, with the `resultsActions` permission. |
| `context.Mods` | Registration of local gameplay mods during C# plugin loading, with the `mods` permission. |
| `context.Settings` | A factory for the plugin's settings view in the Plugin Manager. |
| `context.Services` | Permission-gated game and host references, music control, notifications, upstream settings, input state, server registry, and output logging. |

The [`Services`](../osu.Game.API/Services/) and [`Plugins`](../osu.Game.API/Plugins/) namespaces contain the current implementation and method signatures. JavaScript has its own [scripting API](scripting.md). Access to game internals and Harmony patches is particularly sensitive to upstream changes.

### Gameplay mods

C# plugins can register ruleset-specific gameplay modifiers during `PluginBase.Load()` through `context.Mods`. Built-in and external plugins use the same registration API. Derive a mod from [`PluginMod`](../osu.Game/Rulesets/Mods/PluginMod.cs), give it a public parameterless constructor, and implement the existing applicable mod interfaces. Use `SettingSource` properties backed by bindables for configurable settings.

```csharp
using osu.Game.API.Plugins;

public sealed class ExamplePlugin : PluginBase
{
    public override void Load(PluginContext context)
    {
        context.Mods.Register<ExampleMod>(
            modId: "example",
            ruleset: "osu",
            replayVersion: 1);
    }
}
```

The `ruleset` argument is the ruleset's `ShortName`. The mod ID uses the same lowercase letter, digit and underscore format as plugin IDs. Registered definitions appear alongside stock mods in the modern selector after a successful load. Each plugin panel retains the standard height and has a coloured outline with the originating plugin display name in the top border. The manifest ID is used when the display name is absent. The legacy selector's **More mods** button opens the modern selector.

The serialized identifier combines the plugin ID, mod ID and replay version, for example `plugin:example:example:1`. Display acronyms can overlap with stock mods or other plugins. Keep the serialized identity stable across compatible releases and increment `replayVersion` when a gameplay logic or setting change makes older replays incompatible. Presets, local scores and exported `.osr` replays retain the identifier and settings even when a required plugin is unavailable. Playback requires the matching registration and version.

All registered mods are local and unranked. They are excluded from multiplayer, playlists, official score submission and spectator streaming. Register mods for each supported ruleset explicitly. A registration for a stock ruleset is excluded from Blender's automatically grouped mod catalog. Composite rulesets require their own explicit registration and conversion support.

`IApplicableAfterBeatmapConversionWithContext` provides a `BeatmapConversionContext` with the active mods and cancellation token. Its hook runs after initial conversion and before combo processing, stacking and nested object generation. Use the same deterministic logic for gameplay, difficulty calculation and replay playback, and check cancellation when processing hitobjects. Mods which mutate already-converted hitobjects can implement `IApplicableToBeatmapConverter` and opt into `BeatmapConverter<T>.ConvertExistingHitObjects` when the target converter supports reconstructing typed objects. This prevents changes from leaking into the source beatmap. A mod with strict setting ranges can override `AllowsUnrestrictedSettings` to return `false`.

Disabling a plugin immediately removes its mod registrations from the catalog. A plugin with runtime unloading enabled remains loaded while a gameplay or replay session or background mod calculation is using its registrations. The Plugin Manager shows a waiting status until this usage finishes. New sessions require a published registration. Fatal plugin failures invalidate affected sessions and trigger plugin cleanup. Keep mod constructors free of plugin activation side effects, and treat mod instances as independently configured objects created by the catalog. Custom rulesets invoking mod hooks outside the common conversion pipeline can use `PluginModRegistry.TryInvoke` or `InvokeOrDefault` to participate in the host’s fault handling.

### Plugin configuration and UI

Create a configuration during `Load()` and register a settings view factory through `context.Settings.Register(() => new MySettingsView(config))`. The view can bind to the plugin's configuration and use the standard osu! UI controls. Use the plugin's configuration for its own settings, and reserve the stock client configuration for upstream settings.

For example, this creates a default value and retrieves its bindable.

```csharp
var config = context.CreateConfig<MySetting>(c => c.SetDefault(MySetting.Enabled, true));
var enabled = config.GetBindable<bool>(MySetting.Enabled);
```

`MySetting` is a plugin-defined enum. The host owns the configuration's lifetime. Registered HUD elements, toolbar widgets, settings views, input subscriptions, and cursor trail effects are also scoped to the current plugin activation. Dispose registration handles when you want to remove a registration early.

## Diagnosing a load failure

Check the plugin manager and `osu-oss/plugins/<id>/logs/plugin.log` when available. If the plugin never appears, check the folder layout and manifest, then look in the client's runtime logs for discovery errors. If a DLL fails to load, check the filename, host assembly versions, and third-party dependencies.

A package must keep its files inside its own directory; symbolic links are rejected. Do not bundle `0Harmony.dll`, `osu.Game.dll`, or `osu.Game.API.dll` in `bin`; reference the host copies instead. Malformed JSON, invalid IDs or versions, incompatible API major versions, duplicate IDs (including disabled plugins), and missing entry points are reported and skipped without blocking other packages.

## Toolbar widgets

Register a widget through `PluginContext.Toolbar` on the game update thread.
The factory creates its drawable. Provide an update callback to adapt it when the
toolbar changes orientation.

```csharp
var registration = context.Toolbar?.RegisterWidget(new ToolbarWidgetDefinition(
    "status", "My status", ToolbarGroup.End,
    _ => new Box { Size = new Vector2(24, 24) },
    (drawable, layout) => drawable.Size = layout.Orientation == ToolbarOrientation.Vertical
        ? new Vector2(24, 32)
        : new Vector2(32, 24)));
context.Toolbar?.Move("status", ToolbarGroup.Start, 0);
```

Dispose the registration to remove the widget early. The host also releases it
when the plugin unloads. Plugins that require a restart to unload retain their
widgets until that happens. A plugin only controls its own widget IDs.

## Results actions

Use `context.ResultsActions.Register` with a `ResultsActionDefinition` from `osu.Game.Screens.Ranking` to register an action for the currently selected score. The definition supplies its ID, caption, icon, availability predicate, action callback and optional colour scheme. The callback receives the source screen and score. Registrations are removed when the plugin unloads.

## Built-in plugins

Built-in plugin registration and the criteria for deciding where a client feature belongs are described in [built-in plugin development](builtin_plugins.md).

### Key Overlay

Key Overlay is a built-in plugin that shows local keyboard and mouse button
presses and releases in a vertical log across the client. Open the plugin
manager and select Key Overlay to change its corner, colours, size, overlay scale (relative to global UI scaling), opacity, display and fade durations, entry limit, and input filters. The default palette follows the active theme. Custom colours are opt-in, and rapid press/release pairs merge into one entry by default with an adjustable 80 ms window. Disable the plugin using its switch in the manager. Password entry is excluded from the log.

### Highlight Reel

Highlight Reel selects memorable moments from a replay and plays them as a short sequence of clips. Use **Highlights** next to the replay controls on a results screen. Saved and online replays are supported when their replay data and beatmap are available. The plugin reconstructs judgement and health history using the replay player when needed. It detects PP gains, input cadence, accurate streaks, perfect chains and health recoveries. Input cadence is available for osu!, osu!taiko and osu!mania; other detectors depend on the ruleset and available score data.

The plugin is enabled by default. Automatic playback after a local solo play is opt-in. The plugin manager contains selection settings (four clips of 6–16 seconds by default), optional cinematic visuals and audio controls. Ambient visuals are part of the presentation. Ambient audio and the decorative frame are off by default. You can skip clips or return to the original results screen at any time.
