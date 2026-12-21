// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Platform;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.Events;
using osu.Game.API.Plugins;
using osu.Game.Events;
using osu.Game.IO;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneBuiltInPlugins : OsuGameTestScene
    {
        private PluginBootstrap? bootstrap;

        [Resolved]
        private GameHost gameHost { get; set; } = null!;

        [TestCase(true)]
        [TestCase(false)]
        public void TestBuiltInPluginLifecycle(bool discoverExternalPlugins)
        {
            RecordingPlugin? first = null;
            int disabledCreations = 0;
            var loadOrder = new List<string>();

            AddStep("register built-in and external plugins", () =>
            {
                var manifest = new PluginManifest
                {
                    Id = "builtin_test",
                    Version = "1.0.0",
                    CanUnloadAtRuntime = true,
                };

                var disabledManifest = new PluginManifest
                {
                    Id = "disabled_builtin",
                    Version = "1.0.0",
                    EnabledByDefault = false,
                    CanUnloadAtRuntime = true,
                };

                var disabled = new PluginRegistration(disabledManifest, PluginOrigin.BuiltIn, () =>
                {
                    disabledCreations++;
                    return new PluginLoadResult(disabledManifest, new RecordingPlugin(), null);
                });

                writeExternalPlugin("disabled_builtin");
                writeExternalPlugin("external_test");

                var events = new OsuEventBus();
                events.Subscribe<PluginLoadingEvent>(e => loadOrder.Add(e.Manifest.Id));

                bootstrap = new PluginBootstrap(Game, gameHost, events, discoverExternalPlugins, new[]
                {
                    BuiltInPluginRegistry.Register<RecordingPlugin>(manifest),
                    disabled,
                });

                first = (RecordingPlugin)bootstrap.Host!.GetLoaded(manifest.Id)!.Plugin!;
            });

            AddAssert("built-in loaded synchronously", () => first!.Loaded);
            AddAssert("disabled built-in factory not invoked", () => disabledCreations == 0);
            AddUntilStep("discovery completed", () => bootstrap!.IsDiscoveryComplete);
            AddAssert("external discovery follows platform policy", () => (bootstrap!.Host!.GetLoaded("external_test") != null) == discoverExternalPlugins);
            AddAssert("built-ins precede external plugins", () => !discoverExternalPlugins || loadOrder.IndexOf("builtin_test") < loadOrder.IndexOf("external_test"));
            AddAssert("disabled built-in ID remains reserved", () => bootstrap!.Plugins.Single(p => p.Manifest.Id == "disabled_builtin").IsBuiltIn);
            AddAssert("disabled registration not loaded", () => bootstrap!.Host!.GetLoaded("disabled_builtin") == null);
            AddAssert("built-in has its own storage directory", () => first!.Context!.Manifest.DirectoryPath == SpecialStorage.GetPluginRoot(Game.Storage, "builtin_test").GetFullPath(string.Empty));
            AddStep("enable disabled plugin", () => bootstrap!.SetEnabled("disabled_builtin", true));
            AddUntilStep("disabled plugin now loaded", () => bootstrap!.Host!.GetLoaded("disabled_builtin")?.State == PluginState.Running);
            AddAssert("factory invoked exactly once", () => disabledCreations == 1);
            AddAssert("external script not loaded through builtin registration", () => bootstrap!.Host!.GetLoaded("disabled_builtin")!.Scripts == null);
            AddStep("disable built-in plugin", () => bootstrap!.SetEnabled("builtin_test", false));
            AddAssert("unloaded and removed", () => first!.Unloaded && bootstrap!.Host!.GetLoaded("builtin_test") == null);
            AddStep("enable built-in again", () => bootstrap!.SetEnabled("builtin_test", true));
            AddUntilStep("built-in active again", () => bootstrap!.Host!.GetLoaded("builtin_test")?.State == PluginState.Running);
            AddAssert("fresh instance", () => !ReferenceEquals(first, bootstrap!.Host!.GetLoaded("builtin_test")!.Plugin));
            AddStep("reload built-in", () =>
            {
                first = (RecordingPlugin)bootstrap!.Host!.GetLoaded("builtin_test")!.Plugin!;
                bootstrap.Reload("builtin_test");
            });
            AddUntilStep("reload completed", () => bootstrap!.Host!.GetLoaded("builtin_test")?.State == PluginState.Running);
            AddAssert("reload used fresh instance", () => first!.Unloaded && !ReferenceEquals(first, bootstrap!.Host!.GetLoaded("builtin_test")!.Plugin));
        }

        public override void TearDownSteps()
        {
            AddStep("dispose plugins", () =>
            {
                bootstrap?.Dispose();
                bootstrap = null;
            });

            base.TearDownSteps();
        }

        private void writeExternalPlugin(string id)
        {
            Storage storage = SpecialStorage.GetPluginRoot(Game.Storage, id);
            File.WriteAllText(storage.GetFullPath("manifest.json"), $"{{\"id\":\"{id}\",\"version\":\"1.0.0\"}}");
            Storage scripts = storage.GetStorageForDirectory("scripts");
            File.WriteAllText(scripts.GetFullPath($"{id}.js"), "console.log('test');");
        }

        private class RecordingPlugin : PluginBase
        {
            public PluginContext? Context { get; private set; }
            public bool Loaded { get; private set; }
            public bool Unloaded { get; private set; }

            public RecordingPlugin()
            {
            }

            public override void Load(PluginContext context)
            {
                Context = context;
                Loaded = true;
            }

            public override void Unload() => Unloaded = true;
        }
    }
}
