# osu!blender replays

Blender saves replays as `.osr` files identified by a Blender signature. Use **Watch replay** for a local Blender score, **Export replay** (F2) on the results screen, or the normal file import flow to open an exported replay. The same version of the beatmap must be installed to play it. Ordinary osu!, taiko, catch, and mania replay files are unchanged.

Version 1 supports mixes of the four built-in rulesets. It stores the ordered layers, their mod settings and playfield opacity, and a single chronological stream of frames tagged with their layer IDs. Manual input and layer Autoplay both have recorded frame data. Playback uses the recorded configuration, not the current mod selection or key bindings. The currently selected skins are used for rendering.

Older Blender scores have no recorded input and cannot be retroactively turned into replays. A mix including a third-party ruleset can still be played, but it does not produce a version 1 replay.

The format is local to osu!oss. Ordinary osu!lazer and third-party legacy replay readers cannot play a Blender mix. This format does not submit scores to osu! servers.

## Version 1 layout

All numeric fields are little-endian. The file begins with the four bytes `OSBR`, a 32-bit version, a 32-bit byte length, and that many bytes of UTF-8 metadata JSON. The metadata includes the beatmap MD5, local result, and the same configured mod list used to store scores. The R1–R4 mods establish the ordered layers. A grouped mod stores each native setting as an ordinary value under its layer-prefixed name. A 32-bit frame count follows, then that many frames:

- One byte: zero-based layer index.
- One 64-bit floating-point number: time in milliseconds on the beatmap timeline.
- Layer payload: osu! has two 32-bit position values; catch has one 32-bit position and a dash byte; taiko and mania have no position fields. Each payload ends with a byte action count followed by that many action bytes. Action IDs use the corresponding built-in ruleset's gameplay actions.

Frames are ordered by time; frames at the same time are grouped by layer index while preserving order within each layer. Each layer may have a different number of frames. The reader deinterleaves them for the ruleset-specific replay handlers.
