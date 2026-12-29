# Mods

osu!oss adds mod selection options under **Settings -> Gameplay -> Mods**. The options control incompatible mods, exact mod settings, system mods, osu!blender, and default mod presets.

![Mod settings](images/mods/mod-settings.png)

<!-- Screenshot: Settings -> Gameplay -> Mods with the checkboxes and a default mod preset dropdown visible. -->

## Mod selection options

**Allow incompatible mods** lets you select mutually incompatible mods in the mod selector for local play. Without it, incompatible mods are marked and rejected. Scores played with incompatible mods are not submitted by default; see [Score submission](online/score-submission.md). The option is off by default.

**Allow out-of-range mod settings** adds exact numerical input to local mod sliders. Only enter values the game can use. Out-of-range settings can cause unexpected behavior, and score submission for them is blocked by default. The option is off by default.

**Show system mods** adds a selectable system mods column to the mod selector. System mods are normally hidden from normal play. The option is off by default.

**Enable osu!blender** shows osu!blender in the ruleset selector. See [osu!blender](blender.md). The option is on by default.

> [!WARNING]
> **Allow incompatible mods** and **Allow out-of-range mod settings** are intended for local experimentation. They can produce unexpected gameplay behavior, unsupported scores, and failed or rejected score submissions. Keep the score submission blocks under [Score submission](online/score-submission.md) enabled if you use them.

## Default mod presets

**Default mod preset - &lt;ruleset&gt;** chooses a saved mod preset for each installed ruleset. The preset is applied when the client starts and when you switch to that ruleset. Choose **None** to keep the usual mod selection behavior. The default for each ruleset is **None**.

Default presets match presets saved in the mod selector. If a preset is deleted or no longer compatible, the selector falls back to **None**.

## Legacy mod select

Open **Settings -> Songs -> Song Select Appearance** and turn on **Legacy mod select** to use the classic three-category mod selection dialog. It shows mods in difficulty reduction, difficulty increase, and special categories, displays the score multiplier, and supports hotkeys. The option is also forced on while **Legacy song select** is enabled.

![Legacy mod select](images/mods/legacy-mod-select.png)

<!-- Screenshot: Legacy mod select dialog with categories and score multiplier visible. -->

## Plugin mods

Plugins can add local gameplay mods alongside stock mods. The built-in **Gameplay Mods** plugin adds **BPM Limiter** for osu!standard. BPM Limiter limits the maximum stream BPM with a **Maximum stream BPM** setting and is incompatible with **Adaptive Speed**, **Wind Up**, **Wind Down**, and **Target Practice**.

![Plugin mod in the mod selector](images/mods/plugin-mod.png)

<!-- Screenshot: Mod selector with the BPM Limiter plugin mod shown next to stock mods. -->

Plugin mods are local-only: scores played with them are not submitted. Plugin mods are hidden in osu!blender mixes and unavailable in [Integrity Mode](online/integrity-mode.md). See [Plugins](extending/plugins.md) for the plugin list.
