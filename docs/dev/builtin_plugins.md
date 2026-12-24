# Built-in plugin development

Built-in plugins are optional client components compiled into `osu.Game.API`. The [plugin host](plugins.md) manages their lifetime, settings, enabled state, and access to shared services. Built-in plugins belong to the same experimental plugin system as external plugins.

In this guide, the core includes shared client and host infrastructure across `osu.Game`, `osu.Game.API`, and `osu.Game.API.UI`.

## Choosing where a feature belongs

Prefer built-in plugins for specialized, cohesive subsystems with an independent lifecycle. Larger self-contained features are particularly good candidates when they can be enabled and disabled using the general plugin API.

Keep small features in the relevant core subsystem when extracting them would add unnecessary lifecycle, configuration, or integration code. Shared APIs consumed by other parts of the client or by plugins also belong in the core, where they can be versioned alongside osu!oss.

Use the existing plugin surface wherever it fits. Extend it for genuinely reusable capabilities. If a feature needs extensive feature-specific hooks or state in the core solely to support its extraction, keep that feature in the core until a suitable general-purpose extension point exists.

| Example | Placement and rationale |
| --- | --- |
| Gameplay Mods | Built-in plugin. Registers local gameplay modifiers through the shared mod API. BPM Limiter provides a configurable stream-density limit for osu!standard. |
| Key Overlay | Built-in plugin. A self-contained display of local input using the shared input, HUD, and settings APIs. It has an independent lifecycle and leaves gameplay behavior intact. |
| Gameplay camera and cursor effects | Good candidates for eventual extraction, given their size and distinct purpose. The current effects depend closely on gameplay and cursor implementation details. Keep them in their current subsystems while extraction would require extensive effect-specific API additions. Custom cursor trail registration is already available through the general plugin API. |
| Allow incompatible mods, skin per ruleset | Core features. These are small, closely related to existing mod selection or skin management, and gain little from a separate plugin lifecycle. |
| Command palette and command API | Keep the shared command subsystem in the core for now. It exposes a registration and execution API whose version should track the client. A separate built-in plugin would complicate compatibility between its own version and the osu!oss API version. The palette UI could become an independent consumer of the core API in the future. |

## Registration

Place the implementation under [`osu.Game.API/BuiltInPlugins/`](../../osu.Game.API/BuiltInPlugins/) and use a registration like this in [`BuiltInPluginRegistry.Create()`](../../osu.Game.API/BuiltInPlugins/BuiltInPluginRegistry.cs).

```csharp
Register<ExamplePlugin>(new PluginManifest
{
    Id = "example",
    Name = "Example",
    Version = "1.0.0",
    ApiVersion = PluginApi.VERSION,
    EnabledByDefault = true,
    CanUnloadAtRuntime = true,
})
```

`ExamplePlugin` is an ordinary `PluginBase` subclass. The registry produces a fresh instance for each activation. The host assigns its directory under `osu-oss/plugins/<id>/`, reserves the ID, and creates the same scoped context as for external plugins. The manifest lives in code and the host resolves its entry point from the registration.

## Implementation guidelines

- Keep feature logic, state, drawables, and settings views inside the plugin. The core provides general-purpose extension points and services.
- Use `PluginContext.CreateConfig<TSetting>()` for plugin-owned settings, scoped registration APIs for UI and input, and `PluginBase.Unload()` for plugin-owned resource cleanup.
- Choose an appropriate `EnabledByDefault` value and declare runtime loading and unloading capabilities accurately. A disabled plugin must leave the corresponding stock behavior available.
- Follow the [platform support tiers](../../README.md#platform-support) and [contribution guidelines](../../CONTRIBUTING.md). Test the feature, the disabled path, and cleanup when loading fails or the plugin is reloaded.

The [Key Overlay implementation](../../osu.Game.API/BuiltInPlugins/KeyOverlay/) is a working example.
