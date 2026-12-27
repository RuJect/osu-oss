# JavaScript scripting

Open **Settings → Extras → Scripting** and turn on **Enable JavaScript scripting**. Press `Ctrl+F4` on desktop or click **Open scripting console**. The console includes an editor, script list, output, and running scripts.

Create a script in the editor and run it. This line should appear in the console output.

```js
osu.log("Hello from osu!oss " + osu.version);
```

To edit scripts outside the desktop client, use **Open scripts folder**. Save files in `osu-oss/scripts` inside the osu! data directory. The client runs `on_launch.js` at startup and `on_exit.js` at shutdown when scripting is enabled. Use the running scripts panel to stop an active script. Disabling scripting stops running scripts.

## Android

JavaScript is off by default, and CLR access is off by default as well. Enable it in **Settings → Extras → Scripting**, then tap **Open scripting console**. Use **Keyboard** to show or hide the soft keyboard. Use **Save As** to keep a new script between sessions, and **Run** to execute it.

If you already have scripts, place them in `/sdcard/Android/data/org.ruject.osu/files/osu-oss/scripts/` (for example via ADB when your device permits it), then tap **Reload** in the console. Scripting is unavailable in Integrity Mode. Third-party plugins are not loaded by the Android client. Android may kill the process without a normal shutdown, so do not rely on `on_exit.js` to save data.

## Examples

- [Logging and running scripts](js_examples/hello.js)
- [Subscribing to events](js_examples/events.js) and [setting timers](js_examples/timers.js)
- [Saving data](js_examples/storage.js) and [reading configuration](js_examples/config.js)
- [Posting notifications](js_examples/notifications.js) and [building UI](js_examples/ui.js)

**Allow scripts to use .NET (CLR)** makes .NET types available to scripts through the CLR interop bridge and `osu.type`. Enable it only for scripts you trust. Leave it off if you only need the built-in JavaScript APIs.

Scripting is enabled by default on desktop, and desktop CLR access is also enabled by default. Both scripting and CLR access are off by default on Android. The desktop and Android settings use distinct storage keys, so turning scripting or CLR access on in one client never grants consent in the other. Disabling scripting stops running scripts and prevents new ones from starting; re-enabling it does not automatically restart scripts that were stopped, so start them explicitly again. Scripts that were disabled at startup (`on_launch.js`) start on the first enable instead. Disabling CLR access stops every running script so that no existing script keeps CLR access. Re-enabling CLR access does not restart them automatically, and engines created afterwards get CLR access only if the `js` permission/gate allows it. Turning CLR access on does not change engines that are already running.

When scripting is disabled, only the enable toggle remains visible in **Settings → Extras → Scripting**; the CLR toggle, console button, and script-folder button are hidden, the scripting console overlay and shortcut are not registered, and the scripting key-binding row is hidden. In Integrity Mode the plugin and scripting subsystem are not created at all: **Settings → Extras → Scripting** is omitted, the scripting console and plugin manager overlays/shortcuts are not registered, and only an informational note is shown under **Plugins**. For scripts distributed as part of a plugin, see the [plugin package layout](dev/plugins.md#package-layout).

### Execution limits

Scripts run on the game's update thread; there is no separate script worker thread. To keep a misbehaving script from blocking the client indefinitely, each script engine entry (initial module evaluation, task processing, and timer, event, or UI button callbacks) is limited to **100 ms of wall-clock time** and **1,000,000 executed statements**, whichever is reached first. A script that exceeds either limit is stopped and reported with an execution-limit error. The limits are currently fixed and are not exposed as user settings.

The time budget applies separately to each entry. A long-running async script that yields with `await` or schedules timers can keep running across entries, and each continuation gets a fresh budget. There is no separate memory limit; keep allocations bounded because the time and statement limits bound each entry, not total memory use over a script's lifetime.

The limits are enforced inside the JavaScript engine and cannot interrupt a blocking native or CLR call. Synchronous .NET methods, long-running built-in API calls, and script code waiting on them still block the update thread until they return; prefer awaitable APIs and keep synchronous work short. Stopping a script, disabling scripting, or shutting down the plugin host cancels the script at the next statement check and clears its pending timers, event subscriptions, and other owned resources. Runtime errors include the script name in the output source, the error category, and the JavaScript line/stack location; host .NET stack traces are not shown.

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

Without CLR access, values crossing from the client into JavaScript are restricted to primitives, enums, arrays, collections, and dictionaries (with depth and size limits). Arbitrary .NET objects and `Type` values are suppressed as `undefined` instead of being wrapped for script access, including values delivered by event subscriptions, configuration, and provider results. Without the `services` permission, `internal.game` and `internal.host` are not exposed, and without CLR access they remain unavailable even with that permission. The same applies to `osu.type` and raw provider objects. Scripts without CLR access also cannot smuggle CLR objects back through `osu.emit` payloads; only plain values are copied.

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
