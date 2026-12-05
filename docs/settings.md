# Special settings

Open **Settings → Special** for osu!oss options. Search by setting name to jump to a specific control.

- **Interface** contains layout options for the toolbar and settings panel.
- **Notifications** controls where the panel and pop-ups appear, whether pop-ups are muted, and transparency.
- **Background Effects** controls beat-synced flashes. Adjust intensity, duration, sharpness, and the trigger independently.
- **Skinning → Use skin cursor** applies your skin's cursor to the menu.
- **Integrity Mode** starts the client without plugins or JavaScript. See [Integrity Mode](integrity-mode.md).
- **Theme**, **Scripting**, and **Plugins** have their own guides. See [Themes](themes.md), [Scripting](scripting.md), and [Plugins](plugins.md).

## Cursor Trail

Choose an **Effect** under **Special → Cursor Trail**. Enable **Cursor trail** in the osu! ruleset settings. The menu also requires **Use skin cursor**.

| Effect | Appearance |
| --- | --- |
| Skin | Selects a trail based on the current skin |
| Classic | Uses the classic skin-style trail |
| Argon | A narrow, dense trail that fades sharply |
| Cursor | Stamps the current cursor visual |
| Pulse | Expanding rings emitted while the cursor moves |
| Rainbow | A ribbon of steady width, with a spectrum in Skin colour mode |
| Comet | A wide head and a tapering tail |
| Glow | A broad, soft glow |

**Length** changes how long the trail lasts. **Density** controls the spacing or emission frequency of trail parts. Changing either clears the existing trail. Use **Part size** or **Opacity** when you want a wider or brighter trail.

In **Colour mode**, choose **Skin** for the effect's colours, **Solid** for one colour, or **Gradient** for two. **PerPart** applies the gradient inside each stamp. On Rainbow and Comet, Horizontal runs along the ribbon, Vertical crosses its width, and Diagonal combines the two. **AlongTrail** places the primary colour near the newest visible part and transitions to the secondary colour towards the tail.
