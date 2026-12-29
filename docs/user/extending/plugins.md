# Plugins

Plugins extend osu!oss with C# code, JavaScript, or both. Built-in plugins are compiled into the client; external plugins are installed locally and loaded from `osu-oss/plugins`.

> [!IMPORTANT]
> The plugin system and its API are experimental. Breaking changes can occur between osu!oss releases, including changes to interfaces, lifecycle behavior, and scripting APIs. Build and test plugins against the client version you intend to support.

## Built-in plugins

Built-in plugins use the same plugin API and lifecycle as external plugins and load before external discovery. Desktop clients load both built-in and external plugins. Android loads built-in plugins and the system scripting host only. [Integrity Mode](../online/integrity-mode.md) disables the plugin subsystem, including built-in plugins and scripting.

### Key Overlay

Key Overlay shows local keyboard and mouse button presses and releases in a vertical log across the client. Open the plugin manager and select Key Overlay to change its corner, colors, size, overlay scale (relative to global UI scaling), opacity, display and fade durations, entry limit, and input filters. The default palette follows the active theme. Custom colors are opt-in, and rapid press/release pairs merge into one entry by default with an adjustable 80 ms window. Disable the plugin using its switch in the manager. Password entry is excluded from the log.

### Highlight Reel

Highlight Reel selects memorable moments from a replay and plays them as a short sequence of clips. Use **Highlights** next to the replay controls on a results screen. Saved and online replays are supported when their replay data and beatmap are available. The plugin reconstructs judgement and health history using the replay player when needed. It detects PP gains, input cadence, accurate streaks, perfect chains and health recoveries. Input cadence is available for osu!, osu!taiko and osu!mania; other detectors depend on the ruleset and available score data.

The plugin is enabled by default. Automatic playback after a local solo play is opt-in. The plugin manager contains selection settings (four clips of 6–16 seconds by default), optional cinematic visuals and audio controls. Ambient visuals are part of the presentation. Ambient audio and the decorative frame are off by default. You can skip clips or return to the original results screen at any time.

### Gameplay Mods

Gameplay Mods adds local gameplay modifiers, including BPM Limiter for osu!standard. Its mods appear alongside the stock mods in the mod selector.

### Screenshot Gallery

Open **Screenshots** from the toolbar to browse the PNG and JPEG files saved in the client's `screenshots` folder. Select a thumbnail to view a larger image; use **Back** to return to the grid. The gallery updates while it is open and when reopened. Use **Refresh** to reload immediately.

The gallery is local: it does not fetch, upload, modify, or delete screenshots. It is enabled by default and can be disabled or re-enabled from the plugin manager without restarting the client. Screenshots remain available on disk even when the plugin is disabled.

### Scripting host

The built-in System plugin hosts the global JavaScript scripting environment. Global scripts run in its shared plugin context, and scripting is controlled by the [Scripting](scripting.md) settings.

## Installation

Use **Settings → Extras → Plugins → Open plugins folder** to find `osu-oss/plugins`. Extract each plugin into its own directory. The manifest belongs at the root of that directory. Restart the client after adding a plugin, then use **Open plugin manager** to check its status or enable and disable it. Enabled state is saved in `osu-oss/plugins/plugins.json`; some plugins need a restart to load or unload at runtime.

Install plugins only from authors you trust. C# plugins run inside the client process. Plugin permissions limit the API surfaces a plugin can use; they are not a process sandbox.

## Developing plugins

See [Plugin development](../../dev/plugins.md) for the package layout, manifest fields, permissions, lifecycle, C# and JavaScript entry points, and mod integration. For patching existing game code, see [Harmony patches](../../dev/plugin_harmony.md). For features that ship as built-in plugins, see [Built-in plugin development](../../dev/builtin_plugins.md).
