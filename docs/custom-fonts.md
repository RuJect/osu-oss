# Custom interface fonts

Open **Interface → Fonts** to choose a common font or select separate fonts for the main, alternate, numeric and Inter roles. Choose **Default** to restore the built-in font. Digits drawn from skin textures (such as legacy hit-circle numbers and the segmented Argon counters) still use their skin assets.

- **BMFont:** import a `.fnt` descriptor together with its PNG pages. Each atlas uses its own BMFont line height as the scale, so it does not have to be exported at 100 px.
- **TrueType/OpenType:** import `.ttf` or `.otf`. osu!oss generates cached bitmap pages using the font's own baseline and glyph metrics. The imported face appears in the same selector as a BMFont face.
- You can drop files or their directory onto the desktop game window. You can also place them directly in `osu-oss/fonts` inside the game's storage and restart. Keep the generated files if you want to remove the source vector file. Delete the generated descriptor and its pages as well as the source if you want to remove the import.

Vector import is intended for ordinary interface text, including Latin and Cyrillic. Characters not provided by the imported face can still fall back to the built-in fonts. It does not add shaping, ligatures, bidirectional layout, or a variable-font axis editor.
