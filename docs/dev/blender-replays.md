# Blender replay format

osu!blender stores and exports replays in the standard `.osr` container filename, but the payload is a fork-specific binary format identified by the `OSBR` signature. The format is local to osu!oss: ordinary osu!lazer and legacy replay readers cannot play an osu!blender mix, and scores are not submitted to osu! servers.

The implementation lives in `osu.Game.Rulesets.Blender/BlenderReplayFormat.cs` and is used for saved scores, results-screen export (F2), and replay import.

## Supported layers

Version 1 records exact instances of the four built-in rulesets: osu!, osu!taiko, osu!catch, and osu!mania. A mix containing another or custom ruleset can still be played, but no Blender replay data is recorded for that score. Older Blender scores without recorded input cannot be turned into replays.

Each recorded layer stores its ruleset, mods and settings, and playfield opacity. Manual input and layer Autoplay both produce recorded frames. Playback uses the stored layer order, ruleset configuration, and mods rather than the current mod selection or key bindings.

## Version 1 layout

All numeric fields are little-endian.

1. Four ASCII bytes: `OSBR` (`0x5242534f` as a little-endian 32-bit value).
2. A 32-bit format version. The current version is `1`; other versions are rejected.
3. A 32-bit byte length for the following metadata JSON, which must be between 1 byte and 128 KiB.
4. UTF-8 metadata JSON. The header records the beatmap MD5 hash, user and client metadata, total score, total score without mods, maximum combo, accuracy, rank, pass flag, hit statistics, maximum statistics, pauses, replay end time, the allow-incompatible-mods flag, and the serialized mod list. JSON type-name handling is disabled and nesting is limited to 16 levels. The header is rejected unless the beatmap hash is 32 hexadecimal characters, the mod list is non-empty, the end time is in range, accuracy is finite and between 0 and 1, the rank is defined, and the required collections are present.
5. A 32-bit frame count, followed by that many frames.

The mod list uses ordinary ruleset mod serialization. `R1` through `R4` slot mods establish the ordered layers and store playfield opacity. Grouped mods store each layer's native setting under a layer-prefixed setting key. On read, the metadata is validated, the beatmap is located by MD5 hash, and mods are resolved for the Blender ruleset before the layer configuration is validated. A missing beatmap follows the normal replay import missing-beatmap flow.

Each frame consists of:

- One byte: zero-based layer index.
- A 64-bit IEEE 754 floating-point number: time in milliseconds on the beatmap timeline.
- A layer-specific payload:
  - osu!: two 32-bit floating-point position values (X and Y).
  - osu!catch: one 32-bit floating-point position and one boolean dash byte.
  - osu!taiko and osu!mania: no position fields.
  - Every payload ends with a one-byte action count followed by that many action bytes. Action IDs use the corresponding built-in ruleset's gameplay actions.

Frames form one chronological stream. The writer performs a stable merge of the per-layer streams: frames are ordered by time, frames at the same time are grouped by layer index, and order within each layer is preserved. Each layer may have a different number of frames; the reader deinterleaves them for the ruleset-specific replay handlers. Per-layer frame counts are capped at 1,000,000, and the total frame count cannot exceed 1,000,000 times the layer count. Frame times must be finite, nondecreasing, within -3,600,000 to 86,400,000 ms, and no later than the replay end time. Cursor positions must be finite and within ±1,000,000, action IDs must be defined values of the layer ruleset's action enum, and trailing bytes after the timeline are rejected.
