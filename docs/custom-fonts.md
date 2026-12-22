# Custom interface fonts

Open **Interface → Fonts** to choose a common font or select separate fonts for the main, alternate, numeric and Inter roles. Choose **Default** to restore the built-in font. Digits drawn from skin textures (such as legacy hit-circle numbers and the segmented Argon counters) still use their skin assets.

- **BMFont:** import a `.fnt` descriptor together with its PNG pages. Each atlas uses its own BMFont line height as the scale, so it does not have to be exported at 100 px.
- **TrueType/OpenType:** import `.ttf` or `.otf`. osu!oss generates cached bitmap pages using the font's own baseline and glyph metrics. The imported face appears in the same selector as a BMFont face.
- You can drop files or their directory onto the desktop game window. You can also place them directly in `osu-oss/fonts` inside the game's storage and restart. Keep the generated files if you want to remove the source vector file. Delete the generated descriptor and its pages as well as the source if you want to remove the import.

Vector import is intended for ordinary interface text, including Latin and Cyrillic. Characters not provided by the imported face can still fall back to the built-in fonts. It does not add shaping, ligatures, bidirectional layout, or a variable-font axis editor.

## Built-in fonts

The selector includes Monocraft, Pixel Operator, Braille Grid HC, Press Start 2P, Tiny5, Handjet, Rubik Glitch, Unbounded, Comfortaa and Cormorant Garamond. No download is needed. The game generates an atlas when a built-in font is first selected and reuses the cached atlas on subsequent launches. Remove the `builtin-cache` subdirectory of the font folder to regenerate these atlases; built-in font selections remain valid.

The original font files and their licenses are bundled with the client. See the [font manifest](../osu.Game/Resources/Fonts/BuiltIn/manifest.json) for sources, versions and license information. Pixel Operator and Braille Grid HC lack Cyrillic; missing characters fall back to the stock fonts. Braille Grid HC is a visual effect, not an accessible Braille translation.

Custom fonts with a representative capital H are fitted to the optical proportions of Torus without changing the source font or the game's nominal text sizes. Font selector names always use the stock typeface so decorative fonts do not make the selector unreadable.
