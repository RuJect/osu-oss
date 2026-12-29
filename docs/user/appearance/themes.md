# Themes

Open **Settings → Interface → Theme** and choose a **UI theme**. The preview updates in settings. Restart the client to apply the selection throughout the interface.

## Install or edit a theme

1. Click **Open themes folder**. This opens `osu-oss/themes` inside the osu! data directory.
2. Save the theme there as a `.json` file. The filename without the extension is the theme ID.
3. Click **Reload themes**, choose the theme in the dropdown, and restart.

For a first theme, save this as `my-violet.json`. It inherits the Midnight (Violet) palette and replaces one accent.

```json
{
  "name": "My Violet",
  "inherits": "midnight-violet",
  "colors": {
    "Purple": "#B778FF"
  }
}
```

Use a distinct filename for each theme. The [built-in definitions](../../../osu.Game/Theming/BuiltIn/) show additional color keys, previews, and overlay settings. If a color is being remapped to the main hue, check **Aggressive theme tinting**. **Enable glass effects** controls blur and tint behind panels. Both options require a restart for the full interface.
