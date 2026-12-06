# JavaScript scripting

Open **Settings → Special → Scripting** and turn on **Enable JavaScript scripting**. Press `Ctrl+F4` on desktop or click **Open scripting console**. The console includes an editor, script list, output, and running scripts.

Create a script in the editor and run it. This line should appear in the console output.

```js
osu.log("Hello from osu!oss " + osu.version);
```

To edit scripts outside the desktop client, use **Open scripts folder**. Save files in `osu-oss/scripts` inside the osu! data directory. The client runs `on_launch.js` at startup and `on_exit.js` at shutdown when scripting is enabled. Use the running scripts panel to stop an active script. Disabling scripting stops running scripts.

## Android

JavaScript is off by default. Enable it in **Settings → Special → Scripting**, then tap **Open scripting console**. Use **Keyboard** to show or hide the soft keyboard. Use **Save As** to keep a new script between sessions, and **Run** to execute it.

If you already have scripts, place them in `/sdcard/Android/data/org.ruject.osu/files/osu-oss/scripts/` (for example via ADB when your device permits it), then tap **Reload** in the console. Scripting is unavailable in Integrity Mode. Third-party plugins are not loaded by the Android client. Android may kill the process without a normal shutdown, so do not rely on `on_exit.js` to save data.

## Examples

- [Logging and running scripts](js_examples/hello.js)
- [Subscribing to events](js_examples/events.js) and [setting timers](js_examples/timers.js)
- [Saving data](js_examples/storage.js) and [reading configuration](js_examples/config.js)
- [Posting notifications](js_examples/notifications.js) and [building UI](js_examples/ui.js)

**Allow scripts to use .NET (CLR)** makes .NET types available to scripts. Enable it only for scripts you trust. Leave it off if you only need the built-in JavaScript APIs. For scripts distributed as part of a plugin, see the [plugin package layout](plugins.md).

### Toolbar buttons

```js
const button = osu.ui.toolbarButton("status", "Status", () => console.log("clicked"), {
    group: "End",
    index: 0,
});
button.setLabel("Ready");
button.move("Start", 0);
button.setVisible(true);
```

The groups are `Start`, `Center`, and `End`. A registered button keeps its
script running so that it can receive clicks. Call `button.dispose()` to
remove it early. Stopping the script also removes its buttons.
