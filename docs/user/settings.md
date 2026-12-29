# Settings

osu!oss adds its options to several sections of the settings sidebar. Use the search box at the top of the settings panel to jump to a setting by name.

The **Special** section only contains a note. The fork options live in the sections listed below.

## Interface

**Layout** controls the toolbar position and inversion, the settings panel side, and the icon-only settings sidebar. It also contains the toolbar layout list, where you can reorder, move, hide, and restore widgets. See [Interface](interface.md).

**Notifications** controls the notification panel side, the corner used for temporary notifications, whether pop-ups are muted, and whether disappearing notifications fade to transparent. See [Interface](interface.md).

**Theme** selects the UI theme and controls glass effects and aggressive tinting. See [Themes](appearance/themes.md).

**Visual Effects** controls parallax during gameplay and beat-synced background flashes. Flash intensity, duration, sharpness, and trigger can be adjusted independently. See [Gameplay](gameplay.md).

## Skinning

**Skins** contains **Use skin cursor**, **Use skin mod icons**, **Hide note numbers**, **Show beatmap skin download button**, and a skin selector for each ruleset. See [Skins](appearance/skins.md).

**Fonts** selects a common font or separate fonts for the main, alternate, numeric, and Inter roles. See [Custom interface fonts](appearance/fonts.md).

## Gameplay

**Gameplay** contains **Allow skipping break times** and **Automatically skip**. See [Gameplay](gameplay.md).

**Mods** contains **Allow incompatible mods**, **Allow out-of-range mod settings**, **Show system mods**, **Enable osu!blender**, and a default mod preset selector for each ruleset. See [Mods](mods.md) and [osu!blender](blender.md).

**Gameplay camera** controls fisheye distortion, perspective tilt, cursor following, and the camera spring. See [Gameplay](gameplay.md).

**Audio** contains **Audio offset calibration**, which measures audio and input latency by tapping along to a metronome. See [Gameplay](gameplay.md).

## Cursor

**Cursor Trail** controls the custom cursor trail, its effect, colors, gradient, size, blending, rotation, origin, and movement handling. See [Cursor](cursor.md).

**Cursor effects** controls velocity deformation, movement rotation, elastic click scaling, and click ripples. See [Cursor](cursor.md).

**Ghosting** blends weighted copies of the cursor behind it, approximating Danser's motion blur. It has options for oversampling, blended frames, reference FPS, blend function, Gaussian falloff, and opacity. See [Cursor](cursor.md).

**Trail Motion Blur** blends recent frames of the cursor trail. It has options for blended frames, blend function, Gaussian falloff, opacity, and additive or normal blending. See [Cursor](cursor.md).

## Songs

**Song Select** controls the virtual favourites collection, difficulty sorting by adjusted star rating, favourite beatmap highlighting, the **Download all favourites** button on profiles, and the storyboard/video background. See [Song select](song-select.md).

**Song Select Appearance** contains **Legacy song select**, **Skin aspect ratio**, **Legacy mod select**, **Use Inter font in legacy song select**, and **Legacy song select footer**. See [Song select](song-select.md).

## Online

**Server** selects the active server. See [Servers](online/servers.md).

**Integrity Mode** starts the client without plugins or JavaScript. See [Integrity Mode](online/integrity-mode.md).

**Score Submission** controls local score submission blocking. See [Score submission](online/score-submission.md).

## Extras

**Local Options** contains **Show developer build banner** and **Unlock local supporter features**.

> [!WARNING]
> **Unlock local supporter features** only enables client-side cosmetic features that normally require an osu!supporter tag. It does not grant supporter status on any server, unlock server-side supporter features, or make a modified client acceptable to the official osu! servers. Turn it off to restore the normal appearance.

**Scripting** controls JavaScript scripting and CLR access. See [JavaScript scripting](extending/scripting.md).

**Plugins** contains **Open plugin manager** and **Open plugins folder**. See [Plugins](extending/plugins.md).

**Bancho Authorization** controls the authentication mode and lets you clear and re-download the cached authentication files. See [Authentication](online/authentication.md).

**Maintenance** contains **Reset osu!oss data**.

> [!WARNING]
> **Reset osu!oss data** permanently deletes the entire `osu-oss` storage folder, including settings, downloaded authentication files, themes, fonts, scripts, plugins, and server profiles. This cannot be undone. Beatmaps, skins, scores, and screenshots in the normal osu! data folder are not deleted. Restart the client after resetting. See [Updating and troubleshooting](getting-started/updating-and-troubleshooting.md).
