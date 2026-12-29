# Harmony patches

C# plugins can alter existing game behavior by registering [Harmony](https://github.com/pardeike/Harmony) patch classes. The host owns the Harmony instance for each plugin and applies or removes patches with the plugin lifecycle.

Harmony support is provided by [HarmonyX](https://github.com/BepInEx/HarmonyX). It requires a runtime with dynamic code support (desktop and Android; not iOS/AOT).

See [Plugins](../user/extending/plugins.md) for installation and [Plugin development](plugins.md) for the base package layout.

## Manifest

Harmony patches need the `harmony` permission. `trusted` implies it.

```json
{
  "id": "colored_names",
  "version": "1.0.0",
  "apiVersion": "2.0.0",
  "permissions": {
    "harmony": true
  }
}
```

## Registering patches

Override `PluginBase.GetHarmonyPatches()` and return the patch classes. Patch methods are static, as required by Harmony; the provider itself is an instance method so it can read plugin state.

```csharp
public partial class ColoredNamesPlugin : PluginBase
{
    public override IEnumerable<Type> GetHarmonyPatches()
        => new[] { typeof(AddUserLinkPatch) };
}
```

The host calls this once after `Load` succeeds and before the plugin is reported as running.

## Writing a patch

```csharp
[HarmonyPatch(typeof(LinkFlowContainer), nameof(LinkFlowContainer.AddUserLink))]
[HarmonyWrapSafe]
public static class AddUserLinkPatch
{
    private static void Prefix(IUser user, ref Action<SpriteText>? creationParameters)
    {
        Action<SpriteText>? previous = creationParameters;

        creationParameters = text =>
        {
            previous?.Invoke(text);
            text.Colour = ColourFor(user);
        };
    }

    private static Color4 ColourFor(IUser user) => Color4.HotPink;
}
```

Every prefix, postfix, finalizer, and IL manipulator must be wrapped with `[HarmonyWrapSafe]`, either on the method or on the class. The host rejects patch classes which are not wrapped, because an exception thrown from a patch would otherwise escape into the patched game method.

`[HarmonyWrapSafe]` makes HarmonyX catch exceptions thrown by the patch itself. The host then routes the error to the owning plugin's `plugin.log` and the plugin output. Errors are rate limited (the first failure, then every 100th) so a patch failing on a hot path cannot flood the log.

Transpilers run only while the patch is applied, so apply-time failures are caught by the host directly; they do not need `[HarmonyWrapSafe]`.

## Lifecycle

1. `PluginBase.Load(context)`.
2. `GetHarmonyPatches()` is read and the classes are applied.
3. `PluginLoadedEvent`, state `Running`, scripts start.
4. On unload: patches are removed, then scripts shut down, then `PluginBase.Unload()`.
5. Any transition to `PluginState.Error` (including a failing scheduler callback) also removes the patches.

If applying any patch class fails (missing target, invalid signature, transpiler error), all classes from that plugin are rolled back, the plugin becomes `Error`, and `PluginLoadFailedEvent` is published.

Enabled built-in plugins load first when the game finishes loading. External Harmony-requiring C# plugins load synchronously before the remaining external packages are prepared in the background. This gives their patches a chance to affect startup code that has yet to run. The [plugin API is experimental](plugins.md), and patch targets may change between client versions.

## Packaging

Do not ship shared host assemblies inside the plugin's `bin` directory:

- `0Harmony.dll`
- `osu.Game.dll`
- `osu.Game.API.dll`

Reference the host copies instead. The loader rejects plugins which bundle them, because a second `HarmonyLib` would make the host unable to apply or remove the plugin's patches.

## Limitations

- Methods which were already inlined by the JIT may not be patchable. Avoid patching trivial getters/setters.
- Generic methods are only partially supported by Harmony.
- Async and iterator methods are patched through their generated `MoveNext` method.
- Patch targets are coupled to upstream implementation details. A renamed or removed method makes the plugin fail to load, which is visible as `Error` in the plugin manager and in `plugin.log`.
- Patches run on the game thread in the middle of the patched method. Keep them cheap and do not patch per-frame methods unless necessary.
- Static plugin state survives assembly reload because the assembly stays loaded. Initialize reusable state in the patch's `Prepare` method rather than in a static constructor.
- A patch can only modify behavior at the points it targets. New username displays added upstream will not be covered automatically.

For customizing usernames across the whole game, prefer a first-class username style hook in the game rather than patching dozens of call sites. Harmony is the escape hatch for unusual cases.
