// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.Plugins;
using osu.Game.Database;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.UI;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Replays;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Tests.Resources;
using osu.Game.Online.API;

namespace osu.Game.Tests.Visual.Gameplay
{
    public partial class TestSceneGameplayModsPlugin : OsuGameTestScene
    {
        [Resolved]
        private GameHost host { get; set; } = null!;

        private const string plugin_id = "gameplay_mods";
        private const string mod_id = "plugin:gameplay_mods:bpm_limiter:1";
        private PluginBootstrap? bootstrap;

        [Test]
        public void TestDisableWhilePlayerIsActive([Values] bool replay)
        {
            Score? replayScore = null;
            AddStep("set up plugin mod gameplay", () =>
            {
                var set = Game.BeatmapManager.Import(new ImportTask(TestResources.GetQuickTestBeatmapForImport())).GetResultSafely()!.Value;
                var working = Game.BeatmapManager.GetWorkingBeatmap(set.Beatmaps.First());
                var ruleset = new OsuRuleset();
                Game.Beatmap.Value = working;
                Game.Ruleset.Value = ruleset.RulesetInfo;
                bootstrap = new PluginBootstrap(Game, host, false, BuiltInPluginRegistry.Create().Where(r => r.Manifest.Id == plugin_id).ToArray());
                Mod[] mods = { ruleset.CreateModFromAcronym(mod_id)! };
                Game.SelectedMods.Value = mods;
                if (replay)
                {
                    var playable = working.GetPlayableBeatmap(ruleset.RulesetInfo, mods);
                    replayScore = new Score
                    {
                        ScoreInfo = new ScoreInfo(working.BeatmapInfo, ruleset.RulesetInfo) { User = new GuestUser(), Mods = mods },
                        Replay = new OsuAutoGenerator(playable, mods).Generate(),
                    };
                }

                Game.ScreenStack.Push(new PluginModPlayerLoader(() => replay
                    ? new ReplayPlayer(replayScore!, new PlayerConfiguration { ShowResults = false })
                    : new TestPlayer(showResults: false)));
            });
            AddUntilStep("player loaded with plugin mod", () => Game.ScreenStack.CurrentScreen is Player { LoadedBeatmapSuccessfully: true } player
                && player.GameplayState.Mods.Any(mod => mod is PluginMod));
            AddStep("disable plugin", () => bootstrap!.SetEnabled(plugin_id, false));
            AddAssert("unloading is deferred", () => bootstrap!.Plugins.Single(p => p.Manifest.Id == plugin_id).Status == PluginRuntimeStatus.Unloading);
            AddAssert("catalog no longer exposes mod", () => new OsuRuleset().CreateModFromAcronym(mod_id) == null);
            AddAssert("current session still loaded", () => Game.ScreenStack.CurrentScreen is Player { LoadedBeatmapSuccessfully: true });
            if (replay)
                AddAssert("new replay is blocked", () => !Game.TryPrepareReplayScore(replayScore!));
            else
                AddAssert("no score submission token requested", () => Game.ScreenStack.CurrentScreen is TestPlayer { TokenCreationRequested: false });
            AddStep("exit active player", () => Game.ScreenStack.CurrentScreen.Exit());
            AddUntilStep("plugin unloaded", () => bootstrap!.Host!.GetLoaded(plugin_id) == null);
        }

        [TestCase("player")]
        [TestCase("drawable")]
        [TestCase("update")]
        public void TestGameplayModFailureTerminatesPlayer(string modId)
        {
            AddStep("load plugin with a failing gameplay mod", () =>
            {
                var set = Game.BeatmapManager.Import(new ImportTask(TestResources.GetQuickTestBeatmapForImport())).GetResultSafely()!.Value;
                Game.Beatmap.Value = Game.BeatmapManager.GetWorkingBeatmap(set.Beatmaps.First());
                var ruleset = new OsuRuleset();
                Game.Ruleset.Value = ruleset.RulesetInfo;
                bootstrap = new PluginBootstrap(Game, host, false, new[]
                {
                    BuiltInPluginRegistry.Register<FailingPlugin>(new PluginManifest
                    {
                        Id = "failing_mod",
                        Name = "Failing mod",
                        Version = "1.0.0",
                        CanUnloadAtRuntime = true,
                    }),
                });
                Game.SelectedMods.Value = new[] { ruleset.CreateModFromAcronym($"plugin:failing_mod:{modId}:1")! };
                Game.ScreenStack.Push(new PluginModPlayerLoader(() => new TestPlayer(showResults: false)));
            });
            AddUntilStep("plugin entered error state", () => bootstrap!.Host!.GetLoaded("failing_mod")?.State == PluginState.Error);
            AddUntilStep("player exited", () => Game.ScreenStack.CurrentScreen is not Player and not PlayerLoader);
            AddAssert("failed mod removed", () => new OsuRuleset().CreateModFromAcronym($"plugin:failing_mod:{modId}:1") == null);
        }

        private class FailingPlugin : PluginBase
        {
            public override void Load(PluginContext context)
            {
                context.Mods.Register<FailingPlayerMod>("player", "osu", 1);
                context.Mods.Register<FailingDrawableMod>("drawable", "osu", 1);
                context.Mods.Register<FailingUpdateMod>("update", "osu", 1);
            }
        }

        private abstract class FailingMod : PluginMod
        {
            public override string Name => "Failing mod";
            public override string Acronym => "FM";
            public override LocalisableString Description => "Throws during gameplay.";
        }

        private class FailingPlayerMod : FailingMod, IApplicableToPlayer
        {
            public void ApplyToPlayer(Player player) => throw new InvalidOperationException("Plugin mod failure");
        }

        private class FailingDrawableMod : FailingMod, IApplicableToDrawableHitObject
        {
            public void ApplyToDrawableHitObject(DrawableHitObject drawable) => throw new InvalidOperationException("Plugin mod failure");
        }

        private class FailingUpdateMod : FailingMod, IUpdatableByPlayfield
        {
            public void Update(Playfield playfield) => throw new InvalidOperationException("Plugin mod failure");
        }

        private partial class PluginModPlayerLoader : PlayerLoader
        {
            public PluginModPlayerLoader(Func<Player> createPlayer)
                : base(createPlayer)
            {
                WindowShouldBeActiveForGameplayStart = false;
            }

            protected override bool ReadyForGameplay => true;
        }

        public override void TearDownSteps()
        {
            AddStep("dispose plugin bootstrap", () =>
            {
                bootstrap?.Dispose();
                bootstrap = null;
            });
            base.TearDownSteps();
        }
    }
}
