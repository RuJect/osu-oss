# Plugins

Use **Settings → Special → Plugins → Open plugins folder** to find `osu-oss/plugins`. Extract each plugin into its own directory. The manifest belongs at the root of that directory. Restart the client after adding a plugin, then use **Open plugin manager** to check its status or enable and disable it. Install plugins from authors you trust. C# plugins run inside the client process.

## Package layout

A plugin can have a C# DLL, a JavaScript entry point, or both. The entry point filename must match the manifest ID.

```text
osu-oss/plugins/hello_world/
  manifest.json
  bin/hello_world.dll
  scripts/hello_world.js
```

For the C# example below, the DLL is the only entry point you need. Save this manifest next to the `bin` directory.

```json
{
  "id": "hello_world",
  "name": "Hello World",
  "version": "1.0.0",
  "apiVersion": "1.4.0"
}
```

Set `"enabledByDefault": false` in the manifest to make a plugin opt-in. The default is `true`, and a saved user preference takes precedence over the manifest default.

Use lowercase letters, digits, and underscores in the ID, starting with a letter. Both versions use semantic versioning. The loader checks the API major version when `apiVersion` is supplied. Test against the version of osu!oss you intend to support. Features added in a later minor version may be unavailable in an older client.

## A minimal C# plugin

Create a .NET 10 class library with assembly name `hello_world`. Reference the matching [osu.Game.API project](../osu.Game.API/osu.Game.API.csproj) or the DLL from the client you are targeting. With a project reference, set `Private="false"` to prevent copying the host API DLL to the output.

```csharp
using osu.Game.API.Plugins;

public sealed class HelloWorldPlugin : PluginBase
{
    public override void Load(PluginContext context)
        => context.Logger.Info("Hello from the plugin.");
}
```

Build with `dotnet build -c Release`, then copy `hello_world.dll` into the plugin's `bin` directory. The loader looks for a public, concrete `PluginBase` subclass with a public parameterless constructor. Keep one entry class per DLL. The host supplies `osu.Game.dll`, `osu.Game.API.dll`, and `0Harmony.dll`. The loader rejects packages that include them in `bin`.

Use `Unload` to release resources owned by your plugin. For patch permissions, lifecycle, and examples, see [Harmony patches](plugin_harmony.md).

## Diagnosing a load failure

Check the plugin manager and `osu-oss/plugins/<id>/logs/plugin.log` when available. If the plugin never appears, check the folder layout and manifest, then look in the client's runtime logs for discovery errors. If a DLL fails to load, check the filename, host assembly versions, and third-party dependencies.

## Toolbar widgets

Register a widget through `PluginContext.Toolbar` on the game update thread.
The factory creates its drawable. Provide an update callback to adapt it when the
toolbar changes orientation.

```csharp
var registration = context.Toolbar?.RegisterWidget(new ToolbarWidgetDefinition(
    "status", "My status", ToolbarGroup.End,
    _ => new Box { Size = new Vector2(24, 24) },
    (drawable, layout) => drawable.Size = layout.Orientation == ToolbarOrientation.Vertical
        ? new Vector2(24, 32)
        : new Vector2(32, 24)));
context.Toolbar?.Move("status", ToolbarGroup.Start, 0);
```

Dispose the registration to remove the widget early. The host also releases it
when the plugin unloads. Plugins that require a restart to unload retain their
widgets until that happens. A plugin only controls its own widget IDs.

## Built-in plugins

Client features can be implemented as ordinary C# plugins in `osu.Game.API/BuiltInPlugins/`.
Add the plugin class there and register it in `BuiltInPluginRegistry.Create()`:

```csharp
Register<ExamplePlugin>(new PluginManifest
{
    Id = "example",
    Name = "Example",
    Version = "1.0.0",
    EnabledByDefault = true,
    CanUnloadAtRuntime = true,
})
```

The registry returns one registration per built-in plugin. The host creates
a fresh instance when the plugin is enabled or reloaded, activates enabled
built-ins before discovering external packages, and reserves their IDs even
when disabled. Built-in plugins use the same permissions, configuration,
storage paths, and lifecycle as external plugins. Their manifests are
defined in code and their C# entry points are compiled into the client.


### Key Overlay

Key Overlay is a built-in plugin that shows local keyboard and mouse button
presses and releases in a vertical log across the client. Open the plugin
manager and select Key Overlay to change its corner, colours, size, overlay scale (relative to global UI scaling), opacity,
display and fade durations, entry limit, and input filters. The default palette follows the active theme; custom colours are opt-in. Rapid press/release pairs merge into one entry by default, with an adjustable 80 ms window. Disable the
plugin using its switch in the manager. Password entry is excluded from
the log.
