# Results and replays

osu!oss adds a **Highlights** action to results screens and supports Blender replays in the usual replay files. Most replay controls and the results screen itself work as in osu!lazer.

## Replay actions

On a results screen, the replay button shows what is available for the selected score:

- **Watch replay** plays a locally available replay.
- **Download replay** downloads an online replay when the score has one.
- **Replay unavailable** appears when neither is available.
- **Save score** saves a failed or incomplete local score so it can be replayed later.

On desktop, the default replay key bindings are `F1` for save replay and `F2` for export replay. Exporting writes a `.osr` file. If the replay is not local yet, the client tries to download it first. Replays can be imported by dropping the `.osr` file onto the game, using the normal import flow, or through the beatmap leaderboard score menu.

Replays play using the mods and settings recorded in the score. osu!blender replays include their own layer configuration; see [osu!blender](blender.md#replays-and-export).

## Highlight Reel

Highlight Reel is a built-in plugin that selects memorable moments from a replay and plays them as a short sequence of clips. Press **Highlights** next to the replay controls on a results screen. Saved and online replays are supported when their replay data and beatmap are available.

![Highlights action on the results screen](images/results/highlight-reel-button.png)

<!-- Screenshot: Results screen with the Highlights action beside the replay controls. -->

The plugin reconstructs judgement and health history using the replay player when needed. It detects PP gains, input cadence, accurate streaks, perfect chains, and health recoveries. Input cadence detection is available for osu!, osu!taiko, and osu!mania; other detectors depend on the ruleset and the score data available.

![Highlight Reel playback](images/results/highlight-reel.png)

<!-- Screenshot: Highlight Reel playing a clip with the clip counter and controls visible. -->

The Highlight Reel plugin is enabled by default. Automatic playback after a local solo play is off by default. Open the Plugin Manager and select Highlight Reel to change:

- **Automatically show after local play**
- **Maximum clips** (default 4)
- **Minimum clip duration (s)** and **Maximum clip duration (s)** (default 6 to 16 seconds)
- **Clip padding (ms)**, **Transition duration (ms)**, and **Fade duration (ms)**
- **Beatmap track volume** and **Ambient volume**

You can skip clips or return to the original results screen at any time. Disabling the plugin removes the Highlights action. See [Plugins](extending/plugins.md) for the Plugin Manager and built-in plugin list.
