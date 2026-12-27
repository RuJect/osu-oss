// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.Plugins;
using osu.Game.API.UI.Scripting;
using osu.Game.Configuration;
using osu.Game.Overlays.Settings.Sections.Special;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneScriptingBootstrap : OsuGameTestScene
    {
        [Resolved]
        private GameHost gameHost { get; set; } = null!;

        private PluginBootstrap? bootstrap;
        private ScriptingBootstrap? scripting;

        [Test]
        public void TestOverlayAndShortcutFollowScriptingSetting()
        {
            AddStep("disable scripting", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, false));
            AddStep("initialise scripting bootstrap", () =>
            {
                bootstrap = new PluginBootstrap(Game, gameHost, false, BuiltInPluginRegistry.Create());
                scripting = new ScriptingBootstrap(Game, bootstrap);
            });

            AddUntilStep("manager available", () => scripting!.Manager != null);
            AddAssert("console overlay not created while disabled", () => !Game.ChildrenOfType<ScriptingConsoleOverlay>().Any());
            AddAssert("shortcut not registered while disabled", () => Game.ToggleScriptingConsole == null);

            AddStep("enable scripting", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddUntilStep("console overlay registered", () => Game.ChildrenOfType<ScriptingConsoleOverlay>().Any());
            AddAssert("shortcut registered", () => Game.ToggleScriptingConsole != null);

            AddStep("invoke shortcut", () => Game.ToggleScriptingConsole?.Invoke());
            AddUntilStep("console shown", () => Game.ChildrenOfType<ScriptingConsoleOverlay>().Single().State.Value == Visibility.Visible);

            AddStep("disable scripting", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, false));
            AddUntilStep("console overlay removed", () => !Game.ChildrenOfType<ScriptingConsoleOverlay>().Any());
            AddAssert("shortcut removed", () => Game.ToggleScriptingConsole == null);

            AddStep("enable scripting again", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddUntilStep("console overlay recreated", () => Game.ChildrenOfType<ScriptingConsoleOverlay>().Any());
            AddAssert("shortcut re-registered", () => Game.ToggleScriptingConsole != null);
        }

        public override void TearDownSteps()
        {
            AddStep("dispose scripting bootstrap", () =>
            {
                scripting?.Dispose();
                scripting = null;
                bootstrap?.Dispose();
                bootstrap = null;
            });

            base.TearDownSteps();
        }
    }
}
