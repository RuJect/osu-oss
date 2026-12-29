# Integrity Mode

Integrity Mode starts the desktop client without the C# plugin host, JavaScript runtime, scripting console, or shared plugin event bus. Built-in rulesets, including osu!blender on desktop, remain available; custom rulesets are not loaded. It is meant for cases where plugins or scripts should not run at all for the whole session.

> [!NOTE]
> Integrity Mode only removes the plugin and scripting surface from the client. It is not an anti-cheat, does not make a modified client trustworthy, and does not change the risks described in [Authentication](authentication.md).

![Integrity Mode setting](../images/online/integrity-mode.png)

<!-- Screenshot: Settings -> Online -> Integrity Mode with the toggle and restart note visible. -->

## When it is active

At startup, the client enables Integrity Mode if the selected server requires it or the manual toggle is on. The built-in official **g0v0** profile always requires it. If startup cannot determine whether the mode is required, it enables Integrity Mode.

Toggle changes take effect after restarting the client. Selecting a server that requires Integrity Mode saves the selection for the next launch and keeps the current connection until the restart. Other server switches take effect immediately. See [Servers](servers.md) for server profiles and `requiresIntegrityMode`.

## Configuration

Open **Settings -> Online -> Integrity Mode** to enable it manually. The setting is stored as `IntegrityMode` in `config.ini` inside the `osu-oss` storage folder. If the active server requires Integrity Mode, the toggle is shown as enabled and disabled, with a note that the server requires it.

While Integrity Mode is active:

- Built-in and external plugins are not loaded.
- Built-in rulesets, including osu!blender on desktop, remain available; custom rulesets are not loaded.
- JavaScript scripting is unavailable, including `on_launch.js` and `on_exit.js`.
- The scripting console, plugin manager, and their shortcuts are not registered.
- **Settings -> Extras -> Scripting** is hidden.
- **Settings -> Extras -> Plugins** shows an informational note instead of the management buttons.
- The command palette (`Ctrl+Space`) and its built-in commands remain available.

Reset or change the mode by restarting the client with the toggle off and a server that does not require Integrity Mode.
