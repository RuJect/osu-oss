# Command palette

Press `Ctrl+Space` on desktop to open the command palette. Type part of a command name to find it, use `Tab` to accept a suggestion, and press `Enter` to run the command. Arguments are normally positional; quotes keep a name with spaces together. For a named argument, put the argument name before `=`, as in `ruleset ruleset=mania`. Arrays accept commas or spaces, as in `mods hd, dt`.

![Command palette](../images/interface/command-palette.png)

<!-- Screenshot: Command palette open with a short query and suggestions. -->

## Built-in commands

| Command | Aliases | Arguments | Action |
| --- | --- | --- | --- |
| `exit` | `quit` | none | Exit the game. |
| `search` | none | `query` | Search beatmaps. Uses song select's search when song select is open; otherwise opens beatmap listing search. |
| `mods` | none | `mods` (array of mod acronyms) | Set the active mods. Use `resetmods` to clear them. |
| `skin` | `skins` | optional `name`; use `random` for a random skin | Select the next skin when no name is given, or select a skin by name. |
| `randomskin` | `random-skin` | none | Select a random skin. |
| `resetmods` | `nomods`, `clearmods` | none | Clear all active mods. |
| `ruleset` | `mode` | optional `ruleset` short name | Select the next ruleset when no name is given, or switch to a ruleset by short name such as `osu`, `taiko`, `fruits`, or `mania`. |
| `randommap` | `randombeatmap`, `random-map` | none | Select a random beatmap, opening song select if needed. |
| `profile` | none | optional `user` and optional `ruleset` | Open a user profile. Omit `user` to show your own profile; omit `ruleset` to use the user's default playmode. |

## Examples

```text
search cYsmix
ruleset mania
mods hd, dt
resetmods
skin "My Skin"
profile "peppy" osu
randommap
```

Run `skin` or `ruleset` without an argument to cycle to the next choice. Run `profile` without arguments to open your own profile.

See the [built-in command definitions](../../../osu.Game.API/Commands/CommandBootstrap.cs) for the source of the command list and the [binder tests](../../../osu.Game.Tests/API/Commands/CommandBinderTest.cs) for additional syntax examples. The command palette stays available in [Integrity Mode](../online/integrity-mode.md); plugins cannot currently add commands to it.
