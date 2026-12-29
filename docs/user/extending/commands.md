# Command palette

Press `Ctrl+Space` on desktop. Type part of a command name to find it, use `Tab` to accept a suggestion, and press `Enter` to run the command.

```text
search cYsmix
ruleset mania
mods hd, dt
resetmods
skin "My Skin"
profile "peppy" osu
randommap
```

Arguments are normally positional. Quotes keep a name with spaces together. For a named argument, put the argument name before `=`, as in `ruleset ruleset=mania`. Arrays accept commas or spaces, as in `mods hd, dt`. Run `skin` or `ruleset` without an argument to cycle to the next choice. Run `profile` without one to open your own profile.

See [built-in commands](../../../osu.Game.API/Commands/CommandBootstrap.cs) for available names and arguments and the [binder tests](../../../osu.Game.Tests/API/Commands/CommandBinderTest.cs) for syntax examples.
