# Custom interface fonts

Open **Settings -> Skinning -> Fonts** to choose a font for the interface. **Common font** replaces all interface text with one font. Turn on **Use separate fonts for each interface role** to assign different fonts to **Main font** (regular interface text), **Alternate font** (headings and accent text), **Numeric font** (numbers and timing displays), and **Inter font** (body and secondary text). Choose **Default** to restore the built-in font for a role.

![Font settings](../images/appearance/fonts.png)

<!-- Screenshot: Settings -> Skinning -> Fonts with the separate role toggle, font selectors, and a built-in font selected. -->

Digits drawn from skin textures, such as legacy hit-circle numbers and the segmented Argon counters, still use their skin assets. Hit-circle combo numbers can also be hidden with **Hide note numbers** under **Settings -> Skinning -> Skins**.

## Built-in fonts

The selector includes ten bundled fonts without a download:

- Monocraft
- Pixel Operator
- Braille Grid HC
- Press Start 2P
- Tiny5
- Handjet
- Rubik Glitch
- Unbounded
- Comfortaa
- Cormorant Garamond

The game generates an atlas the first time a built-in font is selected and reuses the cached atlas on later launches. Remove the `builtin-cache` subdirectory of the `fonts` folder to regenerate these atlases; built-in font selections remain valid. Custom fonts with a representative capital H are fitted to the optical proportions of Torus without changing the source font or the game's nominal text sizes. The selector previews each font using its own typeface.

The original font files and their licences are bundled with the client. See the [font manifest](../../../osu.Game/Resources/Fonts/BuiltIn/manifest.json) for sources, versions, and licence information. Pixel Operator and Braille Grid HC lack Cyrillic; missing characters fall back to the stock fonts. Braille Grid HC is a visual effect, not an accessible Braille translation.

## Import a font

- **BMFont:** save a `.fnt` descriptor together with its PNG pages. Each atlas uses its own BMFont line height as the scale, so it does not have to be exported at 100 px.
- **TrueType/OpenType:** import a `.ttf` or `.otf` file. osu!oss generates cached bitmap pages using the font's own baseline and glyph metrics. The imported face appears in the same selector as a BMFont face.
- To import, drop the files or their directory onto the desktop game window, or place them in the `fonts` folder inside the fixed `osu-oss` storage folder (`%LOCALAPPDATA%\osu-oss\fonts` on Windows, `~/.local/share/osu-oss/fonts` on Linux and macOS) and restart the client.
- Keep the generated files if you want to remove the source vector file. To remove the import completely, delete the generated descriptor and its pages as well as the source.

Vector import is intended for ordinary interface text, including Latin and Cyrillic. Characters not provided by the imported face can still fall back to the built-in fonts. It does not add shaping, ligatures, bidirectional layout, or a variable-font axis editor.
