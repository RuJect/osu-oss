# Themes

Open **Settings -> Interface -> Theme** to choose a **UI theme**. The preview updates in the settings panel, and a restart note appears when the selection differs from the theme the client started with. Restart the client to apply the theme throughout the interface.

The built-in themes are Abyss, Ember, Grayscale (fsyori), Midnight (Cerulean), Midnight (Crimson), Midnight (Mauve), Midnight (Violet), Nord, Sakura, standart, Torii (Glass) and Torii Legacy.

![Theme settings](../images/appearance/themes.png)

<!-- Screenshot: Settings -> Interface -> Theme with the UI theme dropdown, theme preview, Aggressive theme tinting, and Enable glass effects visible. -->

## Theme options

**Aggressive theme tinting** forces every colour in the selected theme to the theme's main hue. The preview updates immediately. **Enable glass effects** allows themes to blur and tint the game content behind panels. Both options show a restart note when changed and take full effect after a restart.

## Install or edit a theme

1. Click **Open themes folder**. This opens the `themes` folder inside the osu!oss storage folder (`%LOCALAPPDATA%\osu-oss\themes` on Windows or `~/.local/share/osu-oss/themes` on Linux and macOS).
2. Save the theme there as a `.json` file. The filename without the extension is the theme ID.
3. Click **Reload themes**, choose the theme in the dropdown, and restart the client.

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

Use a distinct filename for each theme. The [built-in definitions](../../../osu.Game/Theming/BuiltIn/) show additional colour keys, previews, overlay settings, and glass options. If the selected theme file is removed or becomes invalid, the client falls back to a built-in theme.

Changing the theme, aggressive tinting, or glass effects requires a restart. The preview panel lets you compare themes without restarting.
