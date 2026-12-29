# Skins

osu!oss adds skin options under **Settings -> Skinning -> Skins**. The rest of the game's skin selector and skin folder work as in osu!lazer.

![Skin settings](../images/appearance/skins.png)

<!-- Screenshot: Settings -> Skinning -> Skins with the checkboxes and per-ruleset Skin dropdowns visible. -->

## Skin options

**Use skin cursor** replaces the menu cursor with the cursor from the active skin. This option is on by default. Cursor ghosting in menus also requires this option to be on.

**Use skin mod icons** uses mod icons from the current skin when the skin provides them. This option is on by default.

**Hide note numbers** hides the combo numbers shown on hit circles. It is off by default.

**Show beatmap skin download button** shows a download button for beatmaps that include a custom skin. The button appears on the beatmap title wedge in song select and lets you install the beatmap's skin as a regular skin. This option is on by default.

## Per-ruleset skins

The **Skin - &lt;ruleset&gt;** dropdowns choose a skin for each installed ruleset. The selection is applied on startup and whenever you switch to that ruleset. Choose **None** to keep the current skin when switching to the ruleset.

Each osu!blender layer uses the skin selected for its layer ruleset. If the layer's ruleset has no skin selected, it uses the global skin. See [osu!blender](../blender.md) for how layers combine skins.
