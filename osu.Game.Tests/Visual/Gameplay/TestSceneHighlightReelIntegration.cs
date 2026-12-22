// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.BuiltInPlugins.HighlightReel;
using osu.Game.API.Plugins;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.IO.Archives;
using osu.Game.Online.API;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Replays;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;
using osu.Game.Screens.Play;
using osu.Game.Screens;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.RankingV2;
using osu.Game.Skinning;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.Gameplay
{
    public partial class TestSceneHighlightReelIntegration : OsuGameTestScene
    {
        [Resolved]
        private GameHost host { get; set; } = null!;

        private PluginBootstrap? bootstrap;

        [Test]
        public void TestImportedReplayFromResults([Values] bool disableDuringPlayback, [Values] bool useResultsV2)
        {
            OsuScreen results = null!;
            ScoreInfo importedScore = null!;
            AddStep("import playable replay", () =>
            {
                var set = Game.BeatmapManager.Import(new ImportTask(TestResources.GetQuickTestBeatmapForImport())).GetResultSafely()!.Value;
                var ruleset = new OsuRuleset();
                var working = Game.BeatmapManager.GetWorkingBeatmap(set.Beatmaps.First());
                var playable = working.GetPlayableBeatmap(ruleset.RulesetInfo, Array.Empty<Mod>());
                var score = new Score
                {
                    ScoreInfo = new ScoreInfo(working.BeatmapInfo, ruleset.RulesetInfo)
                    {
                        User = new GuestUser(),
                        Date = DateTimeOffset.UtcNow,
                        Accuracy = 1,
                        TotalScore = 1_000_000,
                    },
                    Replay = new OsuAutoGenerator(playable, Array.Empty<Mod>()).Generate(),
                };
                using var stream = new MemoryStream();
                new LegacyScoreEncoder(score, playable).Encode(stream, leaveOpen: true);
                using var archive = new ByteArrayArchiveReader(stream.ToArray(), "replay.osr");
                importedScore = Game.ScoreManager.Import(score.ScoreInfo, archive)!.Value;
                Game.LocalConfig.SetValue(OsuSetting.UseResultsV2, useResultsV2);
                bootstrap = new PluginBootstrap(Game, host, false,
                    BuiltInPluginRegistry.Create().Where(r => r.Manifest.Id == HighlightReelConstants.PLUGIN_ID).ToArray());
                var config = bootstrap.Host!.GetLoaded(HighlightReelConstants.PLUGIN_ID)!.Context.CreateConfig<HighlightReelSetting>();
                config.SetValue(HighlightReelSetting.MaxClips, 1);
                config.SetValue(HighlightReelSetting.MinClipDuration, 5);
                config.SetValue(HighlightReelSetting.MaxClipDuration, 5);
            });
            AddStep("present imported score", () => Game.PresentScore(importedScore));
            AddUntilStep("results with enabled Highlights action", () => Game.ScreenStack.CurrentScreen is OsuScreen { IsLoaded: true } and IResultsActionSource
                && (useResultsV2
                    ? Game.ChildrenOfType<ResultsActionButton>().Count(button => button.Text.ToString() == "Highlights" && button.Enabled.Value) == 1
                    : Game.ChildrenOfType<ClassicResultsActionButton>().Count(button => button.Enabled.Value) == 1));
            AddAssert("native footer button width", () => useResultsV2
                ? Game.ChildrenOfType<ResultsActionButton>().Single(button => button.Enabled.Value).Width == 150
                : Game.ChildrenOfType<ClassicResultsActionButton>().Single(button => button.Enabled.Value).Width == 300);
            AddStep("select Highlights", () =>
            {
                results = (OsuScreen)Game.ScreenStack.CurrentScreen;
                if (useResultsV2)
                    Game.ChildrenOfType<ResultsActionButton>().Single(button => button.Text.ToString() == "Highlights" && button.Enabled.Value).Action?.Invoke();
                else
                    Game.ChildrenOfType<ClassicResultsActionButton>().Single(button => button.Enabled.Value).Action?.Invoke();
            });
            AddUntilStep("real replay analysed and highlights playing", () => Game.ScreenStack.CurrentScreen is HighlightReelPlayer { IsLoaded: true });
            if (disableDuringPlayback)
                AddStep("disable plugin", () => bootstrap!.SetEnabled(HighlightReelConstants.PLUGIN_ID, false));
            AddUntilStep("original results restored", () => ReferenceEquals(Game.ScreenStack.CurrentScreen, results));
            AddAssert("selected score preserved", () => ((IResultsActionSource)results).CurrentScore!.Date == importedScore.Date);
            if (disableDuringPlayback)
                AddUntilStep("Highlights removed", () => !Game.ChildrenOfType<ResultsActionButton>().Any(button => button.IsPresent && button.Enabled.Value)
                    && !Game.ChildrenOfType<ClassicResultsActionButton>().Any(button => button.IsPresent && button.Enabled.Value));
        }

        [Test]
        public void TestLocalPlayAutoShow([Values] bool autoShow, [Values] bool useResultsV2)
        {
            OsuScreen? results = null;
            PausableSkinnableSound? v2Applause = null;
            PoolableSkinnableSample? classicApplause = null;
            bool analysisRequested = false;
            AddStep("set up local play", () =>
            {
                var set = Game.BeatmapManager.Import(new ImportTask(TestResources.GetQuickTestBeatmapForImport())).GetResultSafely()!.Value;
                Game.Beatmap.Value = Game.BeatmapManager.GetWorkingBeatmap(set.Beatmaps.First());
                Game.Ruleset.Value = new OsuRuleset().RulesetInfo;
                Game.SelectedMods.Value = Array.Empty<Mod>();
                Game.LocalConfig.SetValue(OsuSetting.UseResultsV2, useResultsV2);
                bootstrap = new PluginBootstrap(Game, host, false,
                    BuiltInPluginRegistry.Create().Where(r => r.Manifest.Id == HighlightReelConstants.PLUGIN_ID).ToArray());
                var config = bootstrap.Host!.GetLoaded(HighlightReelConstants.PLUGIN_ID)!.Context.CreateConfig<HighlightReelSetting>();
                config.SetValue(HighlightReelSetting.AutoShow, autoShow);
                config.SetValue(HighlightReelSetting.MaxClips, 1);
                config.SetValue(HighlightReelSetting.MinClipDuration, 5);
                config.SetValue(HighlightReelSetting.MaxClipDuration, 5);
                Game.ScreenStack.ScreenPushed += (_, next) =>
                {
                    if (next is OsuScreen screen and IResultsActionSource)
                        results = screen;
                    if (next is HighlightReelAnalysisPlayer)
                        analysisRequested = true;
                };
                Game.ScreenStack.Push(new LocalTestLoader());
            });
            AddUntilStep("local score completed", () => results is { IsLoaded: true });
            if (autoShow)
            {
                AddUntilStep("highlights shown automatically", () => Game.ScreenStack.CurrentScreen is HighlightReelPlayer { IsLoaded: true });
                AddUntilStep("returned to results", () => ReferenceEquals(Game.ScreenStack.CurrentScreen, results));
            }
            else
            {
                AddWaitStep("allow automatic transition", 10);
                AddAssert("standard results flow", () => ReferenceEquals(Game.ScreenStack.CurrentScreen, results));
                if (useResultsV2)
                {
                    AddUntilStep("results sound loaded", () => (v2Applause = results!.ChildrenOfType<PausableSkinnableSound>().FirstOrDefault()) != null);
                    AddStep("play results sound", () => v2Applause!.Play());
                    AddAssert("sound requested", () => v2Applause!.RequestedPlaying);
                }
                else
                {
                    AddStep("play results applause", () => ((ResultsScreen)results!).PlayApplause(ScoreRank.S));
                    AddUntilStep("applause loaded", () => (classicApplause = results!.ChildrenOfType<PoolableSkinnableSample>().FirstOrDefault(sound => sound.Parent == results && sound.Played)) != null);
                    AddStep("loop applause like a long skin sample", () =>
                    {
                        classicApplause!.Looping = true;
                    });
                }
                AddUntilStep("local Highlights available", () => useResultsV2
                    ? Game.ChildrenOfType<ResultsActionButton>().Count(button => button.Enabled.Value) == 1
                    : Game.ChildrenOfType<ClassicResultsActionButton>().Count(button => button.Enabled.Value) == 1);
                AddStep("select local Highlights", () =>
                {
                    if (useResultsV2)
                        Game.ChildrenOfType<ResultsActionButton>().Single(button => button.Enabled.Value).Action?.Invoke();
                    else
                        Game.ChildrenOfType<ClassicResultsActionButton>().Single(button => button.Enabled.Value).Action?.Invoke();
                });
                AddUntilStep("local highlights playing", () => Game.ScreenStack.CurrentScreen is HighlightReelPlayer { IsLoaded: true });
                AddAssert("results sound stopped", () => useResultsV2 ? !v2Applause!.RequestedPlaying : !classicApplause!.Playing && classicApplause.Parent == null);
                AddUntilStep("returned to results", () => ReferenceEquals(Game.ScreenStack.CurrentScreen, results));
            }
            AddAssert("reused completed play history", () => !analysisRequested);
        }

        private partial class LocalTestLoader : PlayerLoader
        {
            public LocalTestLoader()
                : base(() => new LocalTestPlayer())
            {
                WindowShouldBeActiveForGameplayStart = false;
            }

            protected override bool ReadyForGameplay => true;
        }

        private partial class LocalTestPlayer : TestPlayer
        {
            protected override void StartGameplay()
            {
                base.StartGameplay();
                // The replay handler still processes every intervening frame during catch-up.
                Scheduler.AddDelayed(() => GameplayClockContainer.Seek(Score.Replay.Frames[^1].Time + 1000), 100);
            }

            protected override void PrepareReplay()
            {
                // Feed deterministic input through the real judgement processors without the autoplay mod.
                Score.Replay = new OsuAutoGenerator(GameplayState.Beatmap, Mods.Value).Generate();
                DrawableRuleset.SetReplayScore(Score.DeepClone());
            }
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
