// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.API.Plugins;
using osu.Game.API.UI.Plugins;
using osu.Game.API.UI.Scripting;
using osu.Game.Input.Bindings;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections.Input;
using osu.Game.Overlays.Settings.Sections.Special;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneIntegrityModeScripting : OsuGameTestScene
    {
        [Resolved]
        private GameHost gameHost { get; set; } = null!;

        private PluginBootstrap? bootstrap;
        private ScriptingBootstrap? scripting;
        private PluginManagerBootstrap? pluginManager;

        protected override TestOsuGame CreateTestGame() => new TestOsuGame(LocalStorage, API) { IntegrityModeActive = true };

        [Test]
        public void TestIntegrityModeDoesNotCreatePluginOrScriptingSubsystems()
        {
            AddStep("initialise bootstraps", () =>
            {
                bootstrap = new PluginBootstrap(Game, gameHost);
                scripting = new ScriptingBootstrap(Game, bootstrap);
                pluginManager = new PluginManagerBootstrap(Game, bootstrap);
            });

            AddUntilStep("bootstrap initialised", () => bootstrap!.IsInitialised);
            AddAssert("no services", () => bootstrap!.Services == null);
            AddAssert("no host", () => bootstrap!.Host == null);
            AddAssert("no system plugin", () => bootstrap!.SystemPlugin == null);
            AddAssert("no plugins reported", () => bootstrap!.Plugins.Count == 0);
            AddAssert("scripting manager not created", () => scripting!.Manager == null);
            AddAssert("no scripting shortcut", () => Game.ToggleScriptingConsole == null);
            AddAssert("no plugin manager shortcut", () => Game.TogglePluginManager == null);
            AddAssert("no scripting or plugin overlays", () => !Game.ChildrenOfType<ScriptingConsoleOverlay>().Any() && !Game.ChildrenOfType<PluginManagerOverlay>().Any());

            AddStep("open settings", () => Game.Settings.Show());
            AddUntilStep("settings loaded", () => Game.Settings.ChildrenOfType<ScriptingSettings>().SingleOrDefault() == null && Game.Settings.ChildrenOfType<PluginSettings>().Any());
            AddAssert("scripting section not constructed", () => !Game.Settings.ChildrenOfType<ScriptingSettings>().Any());
            AddAssert("plugin settings only show unavailable note", () => Game.Settings.ChildrenOfType<PluginSettings>().Single().ChildrenOfType<SettingsNote>()
                                                                              .Any(note => note.Current.Value?.Text.ToString() == "Plugins are unavailable in Integrity Mode.")
                                                                            && !Game.Settings.ChildrenOfType<PluginSettings>().Single().ChildrenOfType<SettingsButtonV2>().Any());

            AddStep("show key bindings panel", () => Game.Settings.ChildrenOfType<KeyBindingPanel>().Single().Show());
            AddUntilStep("key bindings loaded", () => Game.Settings.ChildrenOfType<GlobalKeyBindingsSubsection>().Any(section => section.IsLoaded));
            AddAssert("scripting binding hidden", () => !Game.Settings.ChildrenOfType<KeyBindingRow>().Any(row => row.Action is GlobalAction action && action == GlobalAction.ToggleScriptingConsole));
            AddAssert("mute binding remains", () => Game.Settings.ChildrenOfType<KeyBindingRow>().Any(row => row.Action is GlobalAction action && action == GlobalAction.ToggleMute));
        }

        public override void TearDownSteps()
        {
            AddStep("dispose bootstraps", () =>
            {
                pluginManager?.Dispose();
                pluginManager = null;
                scripting?.Dispose();
                scripting = null;
                bootstrap?.Dispose();
                bootstrap = null;
            });

            base.TearDownSteps();
        }
    }
}
