# JavaScript scripting

Open **Settings -> Extras -> Scripting** and turn on **Enable JavaScript scripting**. Press `Ctrl+F4` on desktop or click **Open scripting console**. The console includes an editor, script list, output, and running scripts.

> [!WARNING]
> Scripts run inside the client process. Scripting and CLR access are enabled by default on desktop, so only run scripts you trust. Use **Allow scripts to use .NET (CLR)** only when a script needs direct .NET access; CLR access is not a sandbox.

Create a script in the editor and run it. This line should appear in the console output.

```js
osu.log("Hello from osu!oss " + osu.version);
```

![Scripting console](../images/extending/scripting-console.png)

<!-- Screenshot: Scripting console with the script list, editor, output, and running scripts visible. -->

To edit scripts outside the desktop client, use **Open scripts folder**. That opens the `scripts` folder inside the fixed `osu-oss` storage folder (`%LOCALAPPDATA%\osu-oss\scripts` on Windows or `~/.local/share/osu-oss/scripts` on Linux and macOS). The client runs `on_launch.js` at startup and `on_exit.js` at shutdown when scripting is enabled. Use the running scripts panel to stop an active script. Disabling scripting stops running scripts.

## Android

JavaScript is off by default, and CLR access is off by default as well. Enable it in **Settings -> Extras -> Scripting**, then tap **Open scripting console**. Use **Keyboard** to show or hide the soft keyboard. Use **Save As** to keep a new script between sessions, and **Run** to execute it.

If you already have scripts, place them in `/sdcard/Android/data/org.ruject.osu/files/osu-oss/scripts/` (for example via ADB when your device permits it), then tap **Reload** in the console. Scripting is unavailable in Integrity Mode. Third-party plugins are not loaded by the Android client. Android may kill the process without a normal shutdown, so do not rely on `on_exit.js` to save data.

## Examples

- [Logging and running scripts](js_examples/hello.js)
- [Subscribing to events](js_examples/events.js) and [setting timers](js_examples/timers.js)
- [Saving data](js_examples/storage.js) and [reading configuration](js_examples/config.js)
- [Posting notifications](js_examples/notifications.js) and [building UI](js_examples/ui.js) or [a menu overlay](js_examples/ui-menu.js)
- [Building an osu!-styled overlay with CLR controls](js_examples/ui-osu.js) (requires CLR access)
- [Controlling music](js_examples/music.js)

**Allow scripts to use .NET (CLR)** makes .NET types available to scripts through the CLR interop bridge and `osu.type`. Enable it only for scripts you trust. Leave it off if you only need the built-in JavaScript APIs.

Scripting is enabled by default on desktop, and desktop CLR access is also enabled by default. Both scripting and CLR access are off by default on Android. The desktop and Android settings use distinct storage keys, so turning scripting or CLR access on in one client never grants consent in the other. Disabling scripting stops running scripts and prevents new ones from starting; re-enabling it does not automatically restart scripts that were stopped, so start them explicitly again. Scripts that were disabled at startup (`on_launch.js`) start on the first enable instead. Disabling CLR access stops every running script so that no existing script keeps CLR access. Re-enabling CLR access does not restart them automatically, and engines created afterwards get CLR access only if the `js` permission/gate allows it. Turning CLR access on does not change engines that are already running.

When scripting is disabled, only the enable toggle remains visible in **Settings -> Extras -> Scripting**; the CLR toggle, console button, and script-folder button are hidden, the scripting console overlay and shortcut are not registered, and the scripting key-binding row is hidden. In Integrity Mode the plugin and scripting subsystem are not created at all: **Settings -> Extras -> Scripting** is omitted, the scripting console and plugin manager overlays/shortcuts are not registered, and only an informational note is shown under **Plugins**. For scripts distributed as part of a plugin, see the [plugin package layout](../../dev/plugins.md#package-layout).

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

> [!WARNING]
> Permission gating is not a process sandbox. Scripts run in the client process, and enabling CLR access exposes the same .NET runtime privileges as the client. Enable CLR access only for scripts you trust.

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

![Script overlay](../images/extending/script-overlay.png)

<!-- Screenshot: A script-created overlay or toolbar button visible on the main menu. -->

## Scripting API reference

Scripts see a global `osu` object plus a few top-level globals (`console`, `internal`). Every member runs on the game's update thread, so calls are serialized with the rest of the client update loop, and blocking native or CLR calls keep that thread busy until they return (see [execution limits](#execution-limits)).

### Common behavior

- **Absent service or permission**: when the underlying service is unavailable or the plugin permission is not granted, read members return `undefined`, `false` or an empty array, and mutating members do nothing - they never register partial UI, listeners or timers. This is the fallback for every gated member below.
- **Invalid arguments**: when the service is available, a wrong argument type or value (non-callable handler, empty name or key, non-finite number, out-of-range value, non-JSON-serializable value, byte outside 0-255) throws a catchable JavaScript `TypeError` whose message starts with the member name, for example `osu.each: collection must be iterable`.
- **Host failures** surface as catchable JavaScript `Error`s. Execution-limit and cancellation failures are not catchable; they stop the script.
- **Lifecycle**: stopping the script (manually, by disabling scripting or CLR access, or at shutdown) releases everything it registered - timers, event subscriptions, notifications, overlays, toolbar buttons, held keys and pending cursor movements. Handles captured before the stop become inert no-ops afterwards.

### Core

| Member | Arguments | Returns |
| --- | --- | --- |
| `osu.version` | - | Client version string. |
| `osu.run(name)` | non-empty `name` | Handle `{ name, state, stop() }`, or `null` when no script has that name. |
| `osu.stop(name)` | non-empty `name` | Stops every running script with that name; unknown names are ignored. |
| `osu.stopAll()` | - | Stops every running script. |
| `osu.scripts()` | - | Array of available script names. |

### Console

`console.log`, `console.info`, `console.warn`, `console.error`, `console.debug`, `console.table(value)` and `osu.log(...)` write to the scripting console output. Values are joined with spaces; `null` and `undefined` print literally. `console.table` pretty-prints the value as JSON.

### Scheduling

| Member | Arguments | Returns |
| --- | --- | --- |
| `osu.onUpdate(handler)` | callable handler | Registers a per-frame callback. |
| `osu.every(value, value)` / `osu.after(value, value)` | handler and interval in ms (either order) | Timer id. |
| `osu.interval(value, value)` | handler and interval in ms | Alias of `osu.every`. |
| `osu.setInterval(handler, ms)` / `osu.setTimeout(handler, ms)` | callable handler, finite number | Timer id (JS-style aliases). |
| `osu.cancel(id)` / `osu.clearInterval(id)` / `osu.clearTimeout(id)` | numeric id | Cancels a timer. |

The handler must be callable and the interval a finite number. Timers tick on the update thread and are cleared when the script stops.

### Events

`osu.on(name, handler)`, `osu.once(name, handler)` (auto-unsubscribes after the first delivery) and `osu.off(name, handler)` subscribe to script and game events; `osu.emit(name, ...payload)` broadcasts to subscriptions. Names must be non-empty strings and handlers callable. The game delivers a small set of built-in events, for example `screen` and beatmap events such as `beatmapSelected`. Requires the `bus` permission; subscriptions are removed on stop. Without CLR access, payload values are limited to plain values (see [plugin scripts and permissions](#plugin-scripts-and-permissions)).

### Storage (`osu.storage`)

| Member | Arguments | Returns |
| --- | --- | --- |
| `read(path)` | path | File text, or `undefined` when missing. |
| `write(path, content)` | path, string `content` | Writes (overwrites) text. |
| `append(path, content)` | path, string `content` | Appends text. |
| `exists(path)` | path | `true` when the file exists. |
| `list(prefix?)` | optional prefix | Array of file paths under the prefix. |
| `delete(path)` / `mkdir(path)` | path | Deletes a file or directory, or creates a directory. |
| `readBytes(path)` | path | Array of bytes, or `undefined` when missing. |
| `writeBytes(path, value)` | path, array of numbers | Writes bytes; values must be finite numbers (clamped to 0-255). |
| `readJson(path)` / `writeJson(path, value)` | path, optional value | Parses or serializes JSON; missing entries return `undefined`, non-serializable values throw `TypeError`. |

Requires the `data` permission. Paths are relative to the script data directory and cannot escape it. `osu.storage.directory`, which exposed the absolute data path, was removed in API 2.0.0.

### Resources (`osu.res`)

`read(path)`, `readBytes(path)`, `exists(path)` and `list(prefix?)` expose the plugin's read-only packaged resources. Missing entries return `undefined`, `false` or an empty array.

### Key-value (`osu.kv`)

`get(key)`, `set(key, value)`, `delete(key)` and `keys()` form a small persistent store in the script data directory. `set` stores JSON-serializable values and throws `TypeError` for anything else. Requires the `data` permission; missing keys return `undefined`.

### Configuration

`osu.config` reads and writes osu! settings: `get(key)`, `set(key, value)`, `keys()`. Keys are `OsuSetting` member names (case-insensitive); unknown keys are treated as missing (`undefined`, no-op). `set` rejects `null` and `undefined` with `TypeError`.

`osu.pluginConfig` exposes the plugin's own settings: `get(key)`, `set(key, value)`, `reset(key)`, `keys(section?)`, `sections()`. `set(key, undefined)` resets the key to its default. Both require the `config` permission.

### Notifications (`osu.notify`)

`post(message, level?)` posts a simple notification; `progress(message)` posts an ongoing notification and returns a handle with `setProgress(0..1)`, `complete()` and `cancel()`. Requires the `notifications` permission. An unfinished progress notification posted by a script is cancelled when the script stops.

### Music (`osu.music`)

`play()`, `pause()`, `togglePause()`, `stop()`, `next()`, `previous()`, `seek(positionMs)` (position must be non-negative), `isPlaying()` -> boolean, `currentTrack()` -> `{ title, artist, beatmapId, setId }`, or `undefined`. Requires the `music` permission.

### Types and internals

`osu.type(name)` resolves a .NET type by name across loaded assemblies and returns a CLR type reference, or `undefined` when the type is unknown or CLR access is disabled. Requires the `js` permission with CLR access enabled.

`internal.game` and `internal.host` expose the raw game and host instances. They require the `services` permission and CLR access; otherwise they are `undefined`. When exposed, they are opaque CLR objects, never converted collections.

### Cursor (`osu.cursor`)

`position()` -> `{ x, y }` in window pixels, or `undefined` when input is unavailable. `moveTo(x, y, duration?)` and `moveAtSpeed(x, y, speed)` move the cursor; both are awaitable. `duration` must be a finite number. Requires the `input` permission.

### Keyboard (`osu.keyboard`)

`down(keys)`, `up(keys)`, `isDown(keys)` and `press(keys, duration?)` (awaitable, 50 ms by default) accept a key string like `"ctrl+s"` or an array of key names. `onPress(handler)` and `onRelease(handler)` register listeners that receive the key name. Requires the `input` permission; keys held by the script are released when it stops.

### UI (`osu.ui`)

`overlay(title)` creates a script overlay and returns a handle with `show()`, `hide()`, `toggle()`, `addLabel(text)` (returns a label handle with `setText`) and `addButton(text, callback)`. Requires the `hud` permission; the overlay is removed when the script stops. The built-in overlay uses simple text labels and buttons; see [ui-osu.js](js_examples/ui-osu.js) for an osu!-styled card built with CLR controls.

`toolbarButton(id, label, callback, options?)` registers a toolbar button; `options` may set `group` (`Start`, `Center` or `End`) and `index`. The handle supports `setLabel(text)`, `move(group, index)`, `setVisible(visible)` and `dispose()`. Requires the `toolbar` permission. The button is removed when the script stops, and a registered button keeps the script running.

## Versioning

The JavaScript `osu.*` surface is versioned together with the plugin API. `PluginApi.VERSION`, reported to plugins as the manifest `apiVersion`, follows the [plugin API versioning policy](../../dev/plugins.md#api-versioning): major versions cover incompatible contract changes to script-visible behavior (removed members, changed results, stricter error semantics), minor versions add backwards-compatible capabilities, and patches fix bugs or documentation. Scripts should be re-tested against the client version they run on.

**API 2.0.0** tightened the audited scripting surface:

- `osu.storage.directory` was removed; it leaked the absolute on-disk data directory.
- Argument validation is strict: invalid arguments throw catchable `TypeError` instead of coercing silently or failing unpredictably - wrong types, empty names or keys, non-callable handlers, non-finite or out-of-range numbers, negative `osu.music.seek` positions, non-JSON-serializable values, and bytes outside 0-255.
- Values that cannot be represented in the store's format (`osu.storage.writeJson`, `osu.kv.set`) are rejected with `TypeError` instead of silently truncating.
- `internal.game` and `internal.host` convert as opaque CLR objects when exposed; game objects never cross into JavaScript as enumerated collections.
- The unused `ScriptConfigHelper` helper was removed from the public API.
