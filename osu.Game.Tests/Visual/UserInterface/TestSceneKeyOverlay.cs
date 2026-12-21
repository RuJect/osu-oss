// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.BuiltInPlugins.KeyOverlay;
using osu.Game.API.Plugins;
using osu.Game.API.UI.Plugins;
using osu.Game.API.UI.Plugins.Components;
using osu.Game.Events;
using osu.Game.Graphics.Sprites;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneKeyOverlay : OsuGameTestScene
    {
        private PluginBootstrap? bootstrap;
        private PluginManagerBootstrap? pluginManager;

        [Resolved]
        private GameHost gameHost { get; set; } = null!;

        [Test]
        public void TestHudAndSettingsLifecycle()
        {
            const string id = "key_overlay";

            AddStep("initialise plugins", () =>
            {
                ((Bindable<bool>)gameHost.IsActive).Value = true;
                bootstrap = new PluginBootstrap(Game, gameHost, new OsuEventBus(), false, BuiltInPluginRegistry.Create());
                pluginManager = new PluginManagerBootstrap(Game, bootstrap);
            });
            AddUntilStep("root input available", () => bootstrap!.Services!.InputManager.Value != null);
            AddUntilStep("key overlay mounted", () => Game.ChildrenOfType<KeyOverlayDrawable>().Count() == 1);
            AddStep("open plugin manager", () => Game.TogglePluginManager?.Invoke());
            AddUntilStep("plugin row available", () => Game.ChildrenOfType<PluginListItem>().Any(item => item.Info.Manifest.Id == id));
            AddStep("select key overlay", () => Game.ChildrenOfType<PluginListItem>().Single(item => item.Info.Manifest.Id == id).Action?.Invoke());
            AddUntilStep("settings view loaded", () => Game.ChildrenOfType<KeyOverlaySettingsView>().Any(view => view.IsLoaded));
            AddStep("close plugin manager", () => Game.TogglePluginManager?.Invoke());
            AddStep("disable plugin", () => bootstrap!.SetEnabled(id, false));
            AddUntilStep("HUD removed", () => !Game.ChildrenOfType<KeyOverlayDrawable>().Any());
            AddStep("enable plugin", () => bootstrap!.SetEnabled(id, true));
            AddUntilStep("new HUD mounted", () => Game.ChildrenOfType<KeyOverlayDrawable>().Count() == 1);
            AddAssert("fresh log", () => !Game.ChildrenOfType<KeyOverlayDrawable>().Single().ChildrenOfType<OsuSpriteText>().Any());
        }

        public override void TearDownSteps()
        {
            AddStep("dispose plugins", () =>
            {
                pluginManager?.Dispose();
                pluginManager = null;
                bootstrap?.Dispose();
                bootstrap = null;
            });

            base.TearDownSteps();
        }
    }
}
