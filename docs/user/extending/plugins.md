# Plugins

Plugins extend osu!oss with C# code, JavaScript, or both. Built-in plugins are compiled into the client; external plugins are installed locally in the `plugins` folder inside the osu!oss storage folder.

> [!IMPORTANT]
> The plugin system and its API are experimental. Breaking changes can occur between osu!oss releases, including changes to interfaces, lifecycle behavior, and scripting APIs. Build and test plugins against the client version you intend to support.

> [!WARNING]
> Install plugins only from authors you trust. C# plugins run inside the client process with the same file, network, and operating system access as the game itself. Plugin permissions limit only the host-provided API surfaces; they are not a sandbox. Plugins with the `services` permission and CLR access enabled can use .NET directly.

## Plugin Manager

Open the plugin manager from **Settings -> Extras -> Plugins -> Open plugin manager**. It lists built-in and externally installed plugins with their status, enable switch, permissions, actions, and any settings the plugin provides.

![Plugin Manager](../images/extending/plugin-manager.png)

<!-- Screenshot: Plugin Manager listing the built-in plugins with enable switches and status pills visible. -->

- Use the switch on a plugin to enable or disable it. Some plugins apply the change immediately; others show **Restart** and need a client restart.
- Select a plugin to see its details, permissions, **Open folder** and **Open log** actions, and a **Reload** button when runtime reloading is supported.
- The built-in scripting host appears as **System**. Its enable state is controlled by the [Scripting](scripting.md) settings, and its switch is disabled in the manager.

Desktop clients load both built-in and external plugins. Android loads built-in plugins and the system scripting host only; external plugins are not loaded there. [Integrity Mode](../online/integrity-mode.md) disables the plugin subsystem, including built-in plugins and scripting, for the whole session.

## Built-in plugins

Built-in plugins use the same plugin API and lifecycle as external plugins. They load before external plugin discovery.

### Key Overlay

Key Overlay shows local keyboard and mouse button presses and releases in a vertical log on screen. Open the Plugin Manager and select Key Overlay to change its position, overlay scale, colors, text size, border thickness, opacity, visible and fade durations, maximum entries, and input filters.

![Key Overlay](../images/extending/key-overlay.png)

<!-- Screenshot: Key Overlay visible during gameplay with a short press history. -->

The default position is the top-right corner, and the overlay scales relative to the global UI scale. **Use custom colours** is off by default, so the default palette follows the active theme. **Combine rapid press/release pairs** is on by default with an 80 ms deduplication window. **Log press**, **Log release**, **Show mouse buttons**, and **Show special and modifier keys** are available as separate switches. While a password field is focused, the overlay clears its history and ignores input. Disable the plugin using its switch in the manager.

### Highlight Reel

Highlight Reel selects memorable moments from a replay and plays them as a short sequence of clips. Use **Highlights** next to the replay controls on a results screen. Saved and online replays are supported when their replay data and beatmap are available. The plugin reconstructs judgement and health history using the replay player when needed. It detects PP gains, input cadence, accurate streaks, perfect chains, and health recoveries. Input cadence is available for osu!, osu!taiko, and osu!mania; other detectors depend on the ruleset and available score data.

The plugin is enabled by default. **Automatically show after local play** is off by default. Open the Plugin Manager and select Highlight Reel to change:

- **Automatically show after local play**
- **Maximum clips** (default 4)
- **Minimum clip duration (s)** and **Maximum clip duration (s)** (default 6 to 16 seconds)
- **Clip padding (ms)**, **Transition duration (ms)**, and **Fade duration (ms)**
- **Beatmap track volume** and **Ambient volume**

You can skip clips or return to the original results screen at any time. Disabling the plugin removes the Highlights action from results screens.

### Gameplay Mods

Gameplay Mods adds local gameplay modifiers. The built-in BPM Limiter mod for osu!standard appears alongside the stock mods in the mod selector. Its **Maximum stream BPM** setting limits tapping speed for 1/4 streams. Plugin mods are local-only and unranked; see [Mods](../mods.md).

### Screenshot Gallery

Open **Screenshot Gallery** from the toolbar to browse PNG, JPG, and JPEG files saved in the client's `screenshots` folder. Select a thumbnail to view a larger image; use **Back** to return to the grid. Use **Previous** and **Next** to page through large folders, and **Refresh** to reload immediately. The gallery updates while it is open and when reopened.

![Screenshot Gallery](../images/extending/screenshot-gallery.png)

<!-- Screenshot: Screenshot Gallery grid with several local screenshots and a selected image view. -->

The gallery is local: it does not fetch, upload, modify, or delete screenshots. It is enabled by default and can be disabled or re-enabled from the plugin manager without restarting the client. Screenshots remain available on disk even when the plugin is disabled.

### Scripting host

The built-in System plugin hosts the global JavaScript scripting environment. Global scripts run in its shared plugin context, and scripting is controlled by the [Scripting](scripting.md) settings.

## Installing external plugins

External plugins are loaded from the `plugins` folder inside the fixed `osu-oss` storage folder:

- Windows: `%LOCALAPPDATA%\osu-oss\plugins`
- Linux and macOS: `~/.local/share/osu-oss/plugins`

Use **Settings -> Extras -> Plugins -> Open plugins folder** to open it. Extract each plugin into its own directory. A plugin directory contains its `manifest.json` at the root, with its C# assembly, JavaScript entry point, scripts, resources, and data in the layout described in [Plugin development](../../dev/plugins.md#package-layout).

Restart the client after adding a plugin, then use **Open plugin manager** to check its status or enable and disable it. Enable state is saved in `plugins/plugins.json`. Some plugins cannot be loaded or unloaded at runtime; restart the client after changing them. If a plugin fails to load, check the Plugin Manager status and its log, or the client's runtime logs.

Harmony patches and compiled C# assemblies cannot be unloaded from the running process. Restart the client after replacing or removing a C# plugin DLL or a Harmony-enabled plugin.

## Developing plugins

See [Plugin development](../../dev/plugins.md) for the package layout, manifest fields, permissions, lifecycle, C# and JavaScript entry points, and mod integration. For patching existing game code, see [Harmony patches](../../dev/plugin_harmony.md). For features that ship as built-in plugins, see [Built-in plugin development](../../dev/builtin_plugins.md).
