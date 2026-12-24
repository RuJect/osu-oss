# JavaScript scripting

Open **Settings → Extras → Scripting** and turn on **Enable JavaScript scripting**. Press `Ctrl+F4` on desktop or click **Open scripting console**. The console includes an editor, script list, output, and running scripts.

Create a script in the editor and run it. This line should appear in the console output.

```js
osu.log("Hello from osu!oss " + osu.version);
```

To edit scripts outside the desktop client, use **Open scripts folder**. Save files in `osu-oss/scripts` inside the osu! data directory. The client runs `on_launch.js` at startup and `on_exit.js` at shutdown when scripting is enabled. Use the running scripts panel to stop an active script. Disabling scripting stops running scripts.

## Android

JavaScript is off by default. Enable it in **Settings → Extras → Scripting**, then tap **Open scripting console**. Use **Keyboard** to show or hide the soft keyboard. Use **Save As** to keep a new script between sessions, and **Run** to execute it.

If you already have scripts, place them in `/sdcard/Android/data/org.ruject.osu/files/osu-oss/scripts/` (for example via ADB when your device permits it), then tap **Reload** in the console. Scripting is unavailable in Integrity Mode. Third-party plugins are not loaded by the Android client. Android may kill the process without a normal shutdown, so do not rely on `on_exit.js` to save data.

## Examples

- [Logging and running scripts](js_examples/hello.js)
- [Subscribing to events](js_examples/events.js) and [setting timers](js_examples/timers.js)
- [Saving data](js_examples/storage.js) and [reading configuration](js_examples/config.js)
- [Posting notifications](js_examples/notifications.js) and [building UI](js_examples/ui.js)

**Allow scripts to use .NET (CLR)** makes .NET types available to scripts through the CLR interop bridge and `osu.type`. Enable it only for scripts you trust. Leave it off if you only need the built-in JavaScript APIs. Disabling CLR access stops every running script so that no existing script keeps CLR access; later scripts start without CLR access. New script engines have CLR access disabled unless the running script host applies this preference. Scripting is off by default on Android and enabled by default on desktop; disabling scripting stops running scripts and prevents new ones from starting. When scripting or CLR access is disabled, the console and script-folder controls are disabled. In Integrity Mode the subsystem is not created at all. For scripts distributed as part of a plugin, see the [plugin package layout](dev/plugins.md#package-layout).

### Plugin scripts and permissions

Global scripts run in the trusted built-in `system` plugin context. A plugin's own JavaScript entry point is gated by its manifest permissions. Without `js`, the plugin script is not started, applying scripting settings does not start it, and CLR access remains disabled even when the global CLR preference is on.

Within a plugin script, each `osu` API is gated by the matching plugin permission. Without the permission, unavailable services return `undefined` or empty values and mutating calls do nothing, without partially registering UI or listeners:

| Permission | JavaScript surface |
| --- | --- |
| `bus` | `osu.on`, `osu.once`, `osu.off`, `osu.emit`, and game event subscriptions. |
| `data` | `osu.storage` and `osu.kv`. |
| `hud` | `osu.ui.overlay` and script HUD overlays. |
| `toolbar` | `osu.ui.toolbarButton`. |
| `input` | `osu.keyboard` and `osu.cursor` (cursor position is `undefined`; input actions are no-ops). |
| `music` | `osu.music`. |
| `config` | `osu.config` and `osu.pluginConfig`. |
| `notifications` | `osu.notify`. |
| `services` | The advanced `internal.game` and `internal.host` references. |
| `js` | Running the plugin's script and enabling CLR access. |

The plugin's packaged resources through `osu.res` remain read-only and available to the plugin's own script. Script host APIs, `osu.log`, scheduling, and timers are not gated beyond the plugin activation itself. Permission checks use a snapshot taken when the plugin context is created, so editing the manifest later does not grant access to an active plugin.

Permission gating is not a process sandbox. Scripts run in the client process, and enabling CLR access exposes the same .NET runtime privileges as the client. Enable CLR access only for scripts you trust.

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
