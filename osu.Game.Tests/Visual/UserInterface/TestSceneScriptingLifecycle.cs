// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.UI.Scripting;
using osu.Game.Configuration;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneScriptingLifecycle : OsuGameTestScene
    {
        [Resolved]
        private GameHost gameHost { get; set; } = null!;

        private PluginBootstrap? bootstrap;
        private ScriptingBootstrap? scripting;

        [Test]
        public void TestStoppingScriptRemovesOverlayAndToolbarButton()
        {
            ScriptInstance? instance = null;
            const string widget_id = "lifecycle";

            AddStep("enable scripting", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddStep("initialise scripting", () =>
            {
                bootstrap = new PluginBootstrap(Game, gameHost, false, BuiltInPluginRegistry.Create());
                scripting = new ScriptingBootstrap(Game, bootstrap);
            });
            AddUntilStep("manager available", () => scripting!.Manager != null);

            AddStep("run script with overlay and toolbar button", () =>
            {
                instance = scripting!.Manager!.Runner.Run(new ScriptDefinition("ui-lifecycle", null,
                    "osu.ui.overlay('Lifecycle').show();"
                    + "osu.ui.toolbarButton('lifecycle', 'Lifecycle', () => osu.log('clicked'));"
                    + "osu.every(1000, () => {});"));
            });
            AddUntilStep("overlay registered", () => Game.ChildrenOfType<ScriptOverlay>().Any());
            AddUntilStep("toolbar button registered", () => toolbarWidgetRegistered(widget_id));

            AddStep("stop script", () => scripting!.Manager!.Runner.Stop(instance!));
            AddUntilStep("overlay removed", () => !Game.ChildrenOfType<ScriptOverlay>().Any());
            AddUntilStep("toolbar button removed", () => !toolbarWidgetRegistered(widget_id));
            AddAssert("runner empty", () => scripting!.Manager!.Runner.Running, () => Is.Empty);
        }

        [Test]
        public void TestStoppingBeforeDeferredUiRunsDoesNotRegisterOverlay()
        {
            AddStep("enable scripting", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddStep("initialise scripting", () =>
            {
                bootstrap = new PluginBootstrap(Game, gameHost, false, BuiltInPluginRegistry.Create());
                scripting = new ScriptingBootstrap(Game, bootstrap);
            });
            AddUntilStep("manager available", () => scripting!.Manager != null);

            AddStep("run and stop script before update", () =>
            {
                ScriptInstance instance = scripting!.Manager!.Runner.Run(new ScriptDefinition("deferred-ui", null,
                    "osu.ui.overlay('Deferred').show();"));
                scripting.Manager.Runner.Stop(instance);
            });
            AddWaitStep("wait for deferred callbacks", 5);
            AddAssert("overlay not registered", () => !Game.ChildrenOfType<ScriptOverlay>().Any());
        }

        [Test]
        public void TestDisablingScriptingRemovesScriptOverlay()
        {
            AddStep("enable scripting", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddStep("initialise scripting", () =>
            {
                bootstrap = new PluginBootstrap(Game, gameHost, false, BuiltInPluginRegistry.Create());
                scripting = new ScriptingBootstrap(Game, bootstrap);
            });
            AddUntilStep("manager available", () => scripting!.Manager != null);

            AddStep("run script with overlay", () => scripting!.Manager!.Runner.Run(new ScriptDefinition("ui-lifecycle", null,
                "osu.ui.overlay('Lifecycle').show(); osu.every(1000, () => {});")));
            AddUntilStep("overlay registered", () => Game.ChildrenOfType<ScriptOverlay>().Any());

            AddStep("disable scripting", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, false));
            AddUntilStep("overlay removed", () => !Game.ChildrenOfType<ScriptOverlay>().Any());
            AddAssert("runner empty", () => scripting!.Manager!.Runner.Running, () => Is.Empty);

            AddStep("enable scripting again", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddWaitStep("wait for update", 5);
            AddAssert("overlay not restarted", () => !Game.ChildrenOfType<ScriptOverlay>().Any());
        }

        private bool toolbarWidgetRegistered(string id)
            => Game.Toolbar.WidgetLayout.Definitions.Any(d => d.Id.StartsWith("plugin:", StringComparison.Ordinal)
                                                               && d.Id.EndsWith($":{id}", StringComparison.Ordinal));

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
