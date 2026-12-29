# osu!blender

osu!blender is a local composite ruleset that plays several rulesets together on one beatmap. Each layer has its own ruleset, mods, playfield opacity, and skin. Input is sent to every layer, while score, accuracy, health, key counters, and results are combined across the mix.

Desktop builds include osu!blender. It is enabled by default.

![osu!blender mod selection](images/blender/blender-layers.png)

<!-- Screenshot: osu!blender mod selection with two enabled layer slots, ruleset dropdowns, opacity sliders, and shared mods visible. -->

## Enable osu!blender

Open **Settings -> Gameplay -> Mods** and keep **Enable osu!blender** turned on. Turning it off hides osu!blender from the ruleset selector. If it was the selected ruleset, the client switches to the first available ruleset.

## Create a mix

1. Select **osu!blender** in the ruleset selector.
2. Open the mod selection overlay.
3. Enable a layer slot (`R1` to `R4`). Each selected slot shows a ruleset dropdown and a **Playfield opacity** slider.
4. Pick the ruleset for each slot and optionally lower its opacity. Use slots `R1` to `R4` for the layer order. Turn a slot off to remove that layer, or use **Deselect All** to clear the mix.
5. Select mods. Shared mods apply to the active layers together; automation mods are selected per layer.
6. Save the mix as a mod preset if you want to reuse it. A preset restores the layer order, opacities, mods, and mod settings.
7. Close the overlay and start the beatmap.

At most four distinct rulesets can be used in one mix, and osu!blender cannot be added as its own layer. Selecting a ruleset that is already assigned to another slot swaps the two assignments. Custom rulesets installed in the client can be mixed too, although osu!blender replay recording is limited to the four built-in rulesets. If no layers are selected, osu!blender falls back to the beatmap's original ruleset as a single layer when that ruleset is available and is not osu!blender; otherwise the beatmap cannot start until you select a layer.

## Layers and mods

Only stock mods from the active layers are available in an osu!blender mix. Plugin mods and system mods are not shown.

- **Shared mods** with the same acronym are shown once and apply to every active layer. For example, enabling **Double Time** enables it on all layers. Its settings panel groups settings by ruleset.
- **Automation mods** such as **Relax** and **Autoplay** are listed separately for each layer, so one layer can automate while another is played manually.
- **Unavailable mods** include replay-generating mods such as **Cinema** (except **Autoplay**, which is recorded for its layer) and mods that change speed during gameplay: **Adaptive Speed**, **Wind Up**, and **Wind Down**.
- **Compatibility** follows normal mod rules by default. Incompatible mods are marked and rejected. Enabling **Allow incompatible mods** in **Settings -> Gameplay -> Mods** lets you select them for local play.
- **Playback rate** must be the same on every layer. Rate-changing mods are grouped together, and a mix with mismatched layer speeds cannot start.

## Gameplay

All active layers are rendered together on the beatmap. Input is not consumed by the mix: every layer receives the same keyboard and mouse input and applies its own ruleset bindings, so you control all layers at once. A layer set to 0% playfield opacity is still present, updates, accepts input, and contributes to the score.

Score, accuracy, health, judgements, and the results screen combine all layers. The displayed star rating is the average of the active layers' star ratings, and the maximum combo is the sum of their maximum combos. Key counters and the built-in Key Overlay show the keys of every active layer.

Each layer uses the skin selected for its ruleset under **Settings -> Skinning -> Skins** (or the current global skin when the per-ruleset choice is **None**). Beatmap skins, colors, and hitsounds follow the usual beatmap settings. The HUD uses the global skin. Gameplay camera effects apply to the combined layer stack, cursor, and HUD.

osu!blender is local-only: scores are not submitted to osu! servers. Because it is a built-in ruleset, it remains available in [Integrity Mode](online/integrity-mode.md); custom rulesets are not loaded there.

## Replays and export

Local osu!blender scores store a Blender replay. Use **Watch replay** for a local Blender score, press `F2` on the results screen to export it, or import the `.osr` file through the usual replay import flow. The matching beatmap version must be installed to play it. Ordinary osu!, osu!taiko, osu!catch, and osu!mania replays are unchanged.

A Blender replay stores the ordered layers, each layer's mods and settings, playfield opacity, and frame streams for both manual input and automation such as Autoplay. Playback uses the recorded layer configuration and mods, not the current mod selection or key bindings. Current skin choices are used for rendering.

Version 1 replays support mixes of the four built-in rulesets. A mix containing a third-party ruleset can be played, but it does not produce a version 1 replay. Older Blender scores without recorded input cannot be turned into replays. The format is local to osu!oss, so ordinary osu!lazer and legacy replay readers cannot play a Blender mix. See the [Blender replay format](../dev/blender-replays.md) for technical details.
