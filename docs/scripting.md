# JavaScript scripting

Open **Settings → Special → Scripting** and turn on **Enable JavaScript scripting**. Press `Ctrl+F4` on desktop or click **Open scripting console**. The console includes an editor, script list, output, and running scripts.

Create a script in the editor and run it. This line should appear in the console output.

```js
osu.log("Hello from osu!oss " + osu.version);
```

To edit scripts outside the client, use **Open scripts folder**. Save files in `osu-oss/scripts` inside the osu! data directory. The client runs `on_launch.js` at startup and `on_exit.js` at shutdown when scripting is enabled. Use the running scripts panel to stop an active script. Disabling scripting stops running scripts.

## Examples

- [Logging and running scripts](js_examples/hello.js)
- [Subscribing to events](js_examples/events.js) and [setting timers](js_examples/timers.js)
- [Saving data](js_examples/storage.js) and [reading configuration](js_examples/config.js)
- [Posting notifications](js_examples/notifications.js) and [building UI](js_examples/ui.js)

**Allow scripts to use .NET (CLR)** makes .NET types available to scripts. Enable it only for scripts you trust. Leave it off if you only need the built-in JavaScript APIs. For scripts distributed as part of a plugin, see the [plugin package layout](plugins.md).
