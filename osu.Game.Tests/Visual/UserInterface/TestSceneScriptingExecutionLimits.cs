// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Services;
using osu.Game.API.UI.Scripting;
using osu.Game.Configuration;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneScriptingExecutionLimits : OsuGameTestScene
    {
        [Resolved]
        private GameHost gameHost { get; set; } = null!;

        private PluginBootstrap? bootstrap;
        private ScriptingBootstrap? scripting;

        [Test]
        public void TestInfiniteLoopDoesNotHangUpdateThread()
        {
            ScriptInstance? instance = null;
            TimeSpan elapsed = default;
            double startedAt = 0;

            AddStep("enable scripting", () => Game.SpecialConfig.SetValue(SpecialSetting.ScriptingEnabled, true));
            AddStep("initialise scripting", () =>
            {
                bootstrap = new PluginBootstrap(Game, gameHost, false, BuiltInPluginRegistry.Create());
                scripting = new ScriptingBootstrap(Game, bootstrap);
            });

            AddUntilStep("manager available", () => scripting!.Manager != null);
            AddStep("record frame time", () => startedAt = Clock.CurrentTime);
            AddStep("run infinite loop on update thread", () =>
            {
                var stopwatch = Stopwatch.StartNew();
                instance = scripting!.Manager!.Runner.Run(new ScriptDefinition("update-loop", null, "while (true) {}"));
                stopwatch.Stop();
                elapsed = stopwatch.Elapsed;
            });

            AddAssert("update thread resumed promptly", () => elapsed, () => Is.LessThan(TimeSpan.FromSeconds(5)));
            AddAssert("script stopped with error", () => instance!.State, () => Is.EqualTo(ScriptExecutionState.Error));
            AddAssert("error context reported", () => scripting!.Manager!.Output.History.Any(o => o.Level == OutputLevel.Error
                                                                                     && o.Source == "update-loop"
                                                                                     && (o.Text.Contains("execution timeout") || o.Text.Contains("execution limit"))));
            AddUntilStep("update loop still advances", () => Clock.CurrentTime > startedAt);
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
