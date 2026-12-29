# Settings

osu!oss adds its options to several sections of the settings sidebar. Search by setting name to jump to a specific control.

The **Special** section itself only contains a note. The osu!oss options live in these sections:

- **Interface** contains **Layout**, **Notifications**, **Theme**, and **Visual Effects**.
- **Skinning** contains **Skins** and **Fonts**.
- **Gameplay** contains **Gameplay**, **Mods**, **Gameplay camera**, and **Audio**.
- **Cursor** contains **Cursor Trail**, **Ghosting**, **Cursor effects**, and **Trail Motion Blur**.
- **Songs** contains **Song Select** and **Song Select Appearance**.
- **Online** contains **Server**, **Integrity Mode**, and **Score Submission**.
- **Extras** contains **Local Options**, **Scripting**, **Plugins**, **Bancho Authorization**, and **Maintenance**.

Notable options:

- **Mods** under **Settings → Gameplay → Mods** controls `Allow incompatible mods`, `Allow out-of-range mod settings`, `Show system mods`, `Enable osu!blender`, and the default mod preset for each ruleset. See [osu!blender](blender.md).
- **Skins** under **Settings → Skinning → Skins** includes **Use skin cursor**, **Use skin mod icons**, and a skin selector for each ruleset.
- **Fonts** under **Settings → Skinning → Fonts** selects common or per-role fonts. See [Custom interface fonts](appearance/fonts.md).
- **Theme** under **Settings → Interface → Theme** selects the UI theme. See [Themes](appearance/themes.md).
- **Visual Effects** under **Settings → Interface → Visual Effects** controls parallax during gameplay and beat-synced background flashes. Flash intensity, duration, sharpness, and trigger can be adjusted independently.
- **Integrity Mode** under **Settings → Online → Integrity Mode** starts the client without plugins or JavaScript. See [Integrity Mode](online/integrity-mode.md).
- **Scripting** under **Settings → Extras → Scripting** and **Plugins** under **Settings → Extras → Plugins** have their own guides. See [Scripting](extending/scripting.md) and [Plugins](extending/plugins.md).

## Cursor Trail

Open **Settings → Cursor → Cursor Trail** and turn on **Use custom settings** to apply the effect and appearance options below. Enable **Cursor trail** in the osu! ruleset settings. For the menu trail, also enable **Use skin cursor** under **Settings → Skinning → Skins**.

| Effect | Appearance |
| --- | --- |
| Skin | Selects a trail based on the current skin |
| Classic | Uses the classic skin-style trail |
| Argon | A narrow, dense trail that fades sharply |
| Pulse | Expanding rings emitted while the cursor moves |
| Cursor | Stamps the current cursor visual |
| Rainbow | A ribbon of steady width, with a spectrum when **Colour mode** is **Skin** |
| Comet | A wide head and a tapering tail |
| Glow | A broad, soft glow |

**Length** changes how long the trail lasts. **Density** controls the spacing or emission frequency of trail parts. Changing either clears the existing trail. Use **Part size** or **Opacity** when you want a wider or brighter trail.

In **Colour mode**, choose **Skin** for the effect's colors, **Solid** for one color, or **Gradient** for two. **PerPart** applies the gradient inside each stamp. On Rainbow and Comet, Horizontal runs along the ribbon, Vertical crosses its width, and Diagonal combines the two. **AlongTrail** places the primary color near the newest visible part and transitions to the secondary color toward the tail.
