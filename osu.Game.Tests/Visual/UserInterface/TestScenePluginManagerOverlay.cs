// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.API.Plugins;
using osu.Game.API.UI.Plugins;
using osu.Game.API.UI.Plugins.Components;
using osu.Game.Configuration;
using osu.Game.Graphics.Sprites;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestScenePluginManagerOverlay : OsuTestScene
    {
        [Cached]
        private readonly SpecialConfigManager specialConfig = new SpecialConfigManager(new TemporaryNativeStorage("osu-oss-plugin-manager-overlay-test"));

        private FakePluginManager manager = null!;
        private PluginManagerOverlay overlay = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create overlay", () =>
            {
                manager = new FakePluginManager();
                Child = overlay = new PluginManagerOverlay(manager);
                overlay.Show();
            });
        }

        [Test]
        public void TestPluginStatuses()
        {
            AddStep("populate plugins", () => manager.SetPlugins(createPlugins()));

            AddAssert("overlay visible", () => overlay.State.Value == Visibility.Visible);
            AddAssert("all statuses present", () => manager.Plugins.Select(p => p.Status).Distinct().Count() >= 5);
        }

        [Test]
        public void TestScanningState()
        {
            AddStep("start scanning", () => manager.SetDiscoveryComplete(false));
            AddStep("populate partial list", () => manager.SetPlugins(createPlugins().Take(2).ToArray()));
            AddStep("finish scanning", () => manager.SetDiscoveryComplete(true));
        }

        [Test]
        public void TestOnlySystemPlugin()
        {
            AddStep("populate system only", () => manager.SetPlugins(new[] { createPlugins()[0] }));

            AddAssert("system plugin not auto-opened", () => !overlay.ChildrenOfType<PluginDetailsPanel>().Single().ChildrenOfType<PluginStatusPill>().Any());
        }

        [Test]
        public void TestLayoutDoesNotOverlap()
        {
            AddStep("populate plugins", () => manager.SetPlugins(createPlugins()));

            AddAssert("header is shown", () => overlay.Header.IsPresent);
            AddAssert("details panel is to the right of the list", () =>
            {
                PluginListPanel list = overlay.ChildrenOfType<PluginListPanel>().Single();
                PluginDetailsPanel details = overlay.ChildrenOfType<PluginDetailsPanel>().Single();

                return details.ScreenSpaceDrawQuad.TopLeft.X >= list.ScreenSpaceDrawQuad.TopRight.X;
            });
        }

        [Test]
        public void TestTogglePlugin()
        {
            AddStep("populate plugins", () => manager.SetPlugins(createPlugins()));
            AddStep("enable disabled plugin", () => manager.SetEnabled("disabled", true));

            AddAssert("plugin enabled", () => manager.Plugins.Single(p => p.Manifest.Id == "disabled").IsEnabled);
        }

        [Test]
        public void TestScriptingDisabledHidesSystemPluginAndScriptingDetails()
        {
            AddStep("disable scripting", () => specialConfig.SetValue(SpecialSetting.ScriptingEnabled, false));
            AddStep("populate plugins", () => manager.SetPlugins(createPlugins()));

            AddUntilStep("system plugin hidden", () => !overlay.ChildrenOfType<PluginListItem>().Any(item => item.Info.IsSystem));
            AddAssert("external plugins listed", () => overlay.ChildrenOfType<PluginListItem>().Count() == 5);

            AddStep("select javascript plugin", () => overlay.ChildrenOfType<PluginListItem>().Single(item => item.Info.Manifest.Id == "error").Action?.Invoke());
            AddUntilStep("details shown", () => overlay.ChildrenOfType<PluginDetailsPanel>().Single().ChildrenOfType<OsuSpriteText>().Any(t => t.Text == "Broken Plugin"));
            AddAssert("javascript chip hidden", () => !overlay.ChildrenOfType<PluginDetailsPanel>().Single().ChildrenOfType<OsuSpriteText>().Any(t => t.Text == "JavaScript"));

            AddStep("enable scripting", () => specialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddUntilStep("system plugin visible", () => overlay.ChildrenOfType<PluginListItem>().Any(item => item.Info.IsSystem));
            AddStep("select system plugin", () => overlay.ChildrenOfType<PluginListItem>().Single(item => item.Info.IsSystem).Action?.Invoke());
            AddUntilStep("scripting note shown", () => overlay.ChildrenOfType<PluginDetailsPanel>().Single().ChildrenOfType<OsuSpriteText>()
                                                            .Any(t => t.Text == "Built-in plugin managed by the scripting settings."));
        }

        [Test]
        public void TestScriptingDisabledWithOnlySystemPluginShowsEmptyState()
        {
            AddStep("disable scripting", () => specialConfig.SetValue(SpecialSetting.ScriptingEnabled, false));
            AddStep("populate system only", () => manager.SetPlugins(new[] { createPlugins()[0] }));

            AddUntilStep("empty state shown", () => overlay.ChildrenOfType<OsuSpriteText>().Any(t => t.Text == "No external plugins installed."));
            AddAssert("system plugin hidden", () => !overlay.ChildrenOfType<PluginListItem>().Any());
        }

        private static PluginInfo[] createPlugins()
        {
            return new[]
            {
                createInfo("system", "System (Scripting)", PluginRuntimeStatus.Loaded, true, true, true),
                createInfo("loaded", "Loaded Plugin", PluginRuntimeStatus.Loaded, true, true),
                createInfo("disabled", "Disabled Plugin", PluginRuntimeStatus.Disabled, false, false),
                createInfo("pending", "Pending Plugin", PluginRuntimeStatus.Pending, true, false),
                createInfo("restart", "Restart Plugin", PluginRuntimeStatus.RestartRequired, true, true),
                createInfo("error", "Broken Plugin", PluginRuntimeStatus.Error, true, false),
            };
        }

        private static PluginInfo createInfo(string id, string name, PluginRuntimeStatus status, bool enabled, bool loaded, bool system = false)
        {
            var manifest = new PluginManifest
            {
                Id = id,
                Name = name,
                Version = "1.0.0",
                Description = $"A test plugin named {name}.",
                Author = "osu!oss",
                Homepage = "https://example.com",
                Permissions = new PluginManifest.PluginPermissions
                {
                    Bus = true,
                    Data = id == "loaded",
                    Js = id == "error",
                },
            };

            return new PluginInfo(manifest, enabled, loaded, system ? PluginOrigin.BuiltIn : PluginOrigin.External, status, null);
        }

        private class FakePluginManager : IPluginManager
        {
            public Drawable? CreateSettings(string id) => null;
            private readonly List<PluginInfo> plugins = new List<PluginInfo>();

            public IReadOnlyList<PluginInfo> Plugins => plugins;

            public bool IsDiscoveryComplete { get; private set; } = true;

            public event Action? PluginsChanged;

            public void SetPlugins(IReadOnlyList<PluginInfo> value)
            {
                plugins.Clear();
                plugins.AddRange(value);
                PluginsChanged?.Invoke();
            }

            public void SetDiscoveryComplete(bool value)
            {
                IsDiscoveryComplete = value;
                PluginsChanged?.Invoke();
            }

            public PluginToggleResult SetEnabled(string id, bool enabled)
            {
                int index = plugins.FindIndex(p => p.Manifest.Id == id);

                if (index < 0)
                    return PluginToggleResult.NotFound;

                PluginInfo current = plugins[index];

                plugins[index] = current with
                {
                    IsEnabled = enabled,
                    Status = enabled ? PluginRuntimeStatus.Loaded : PluginRuntimeStatus.Disabled,
                    LastToggleResult = PluginToggleResult.Applied,
                };

                PluginsChanged?.Invoke();
                return PluginToggleResult.Applied;
            }

            public PluginToggleResult Reload(string id)
            {
                int index = plugins.FindIndex(p => p.Manifest.Id == id);

                if (index < 0)
                    return PluginToggleResult.NotFound;

                plugins[index] = plugins[index] with
                {
                    Status = PluginRuntimeStatus.Pending,
                    LastToggleResult = PluginToggleResult.Pending,
                };

                PluginsChanged?.Invoke();
                return PluginToggleResult.Pending;
            }
        }
    }
}
