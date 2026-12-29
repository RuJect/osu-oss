# Song select

osu!oss adds song select options under **Settings -> Songs**. **Song Select** controls favourites, difficulty sorting, backgrounds, and profile download buttons. **Song Select Appearance** controls the stable-style legacy song select interface. Some appearance options require reopening song select to take effect.

## Favourites

**Show favourites collection** adds a virtual **Favourites** entry to the collection filter. Use it to browse every beatmap you have favourited in one place. The entry updates immediately.

**Highlight favourite beatmapsets** draws a pink border and particles around beatmapsets you have favourited. This option is on by default.

**Show "Download all favourites" button** shows a download button in the favourite beatmaps section of user profiles. The button downloads the profile's favourited beatmapsets that are not installed yet. The option is off by default.

![Favourites in song select](images/song-select/favourites.png)

<!-- Screenshot: Song select with the virtual Favourites collection selected and a favourited beatmapset highlighted. -->

## Difficulty sorting

**Re-sort difficulties by adjusted star rating** orders difficulties within an expanded beatmap set using the star rating for the current ruleset and mods instead of the stored star rating. This is useful for converted beatmaps and difficulty-changing mods. The option is on by default.

## Backgrounds

**Storyboard and video background** shows the selected beatmap's storyboard and video behind song select. The option is on by default. Turn it off to use the normal static background.

<video src="images/song-select/storyboard-background.mp4" controls width="1280"></video>

<!-- Video: Short silent clip of song select with a beatmap storyboard or video visible behind the interface. -->

[Open the storyboard background clip](images/song-select/storyboard-background.mp4).

## Legacy song select

**Legacy song select** uses a stable-style song select interface with a skinnable footer and rank panel, without the modern filter bar or information wedges. The legacy footer is included. Reopen song select to apply the change.

![Legacy song select](images/song-select/legacy-song-select.png)

<!-- Screenshot: Legacy song select with the skinnable footer and rank panel visible. -->

The other **Song Select Appearance** options are:

- **Skin aspect ratio** uses the same aspect ratio for legacy song select, loading, gameplay, and legacy results to match the skin. Choose **Follow window**, **16:9**, or **16:10**.
- **Legacy mod select** uses the classic three-category mod selection dialog with a score multiplier display and hotkeys. It is always enabled while **Legacy song select** is on. See [Mods](mods.md).
- **Use Inter font in legacy song select** uses the Inter font instead of the legacy font in legacy song select components.
- **Legacy song select footer** shows the stable-style footer and rank panel over the standard song select interface without enabling the full legacy song select. It is always enabled while **Legacy song select** is on.

![Legacy song select footer](images/song-select/legacy-footer.png)

<!-- Screenshot: Standard song select with only the legacy footer and rank panel enabled. -->

Changing the legacy song select options requires reopening song select for the layout and footer changes, and restarting the client for the **Skin aspect ratio** change to apply everywhere.
