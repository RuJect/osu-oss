// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Framework.Screens;
using osu.Game.API.BuiltInPlugins.HighlightReel;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Scoring;

namespace osu.Game.Tests.Visual.Gameplay
{
    public partial class TestSceneHighlightReelPlayback : RateAdjustedBeatmapTestScene
    {
        [Test]
        public void TestAnalysisReconstructsActualJudgements()
        {
            HighlightReelSnapshot? result = null;
            HighlightReelAnalysisPlayer player = null!;
            Score score = null!;

            AddStep("create replay", () => score = createReplay());
            AddStep("analyse replay", () => LoadScreen(player = new HighlightReelAnalysisPlayer(score, snapshot => result = snapshot)));
            AddUntilStep("analysis completed", () => result != null);
            AddAssert("judgements reconstructed", () => result!.HitEvents.Count > 0);
            AddAssert("source score untouched", () => score.ScoreInfo.HitEvents.Count == 0);
            AddUntilStep("analysis screen exited", () => !player.IsCurrentScreen());
        }

        [Test]
        public void TestPlaybackCanSkipAndExit()
        {
            HighlightReelPlayer player = null!;
            int finished = 0;

            AddStep("create reel", () =>
            {
                var score = createReplay();
                var snapshot = new HighlightReelSnapshot { Score = score, BeatmapLength = 10000 };
                var clips = new[]
                {
                    new HighlightClip(HighlightMomentType.PerfectChain, 0, 1000, 500, 1, "First"),
                    new HighlightClip(HighlightMomentType.Flow, 2000, 3000, 2500, 1, "Second"),
                };
                LoadScreen(player = new HighlightReelPlayer(snapshot, clips, 1, 0, 100, false, false, true) { Finished = () => finished++ });
            });
            AddUntilStep("first clip visible", () => player.IsCurrentScreen() && player.Overlay != null);
            AddStep("skip clip", () => player.SkipClip());
            AddUntilStep("second clip", () => player.CurrentClipIndex == 1);
            AddUntilStep("reel completed", () => finished == 1);
            AddUntilStep("reel exited", () => !player.IsCurrentScreen());
        }

        private Score createReplay()
        {
            var ruleset = new OsuRuleset();
            Beatmap.Value = CreateWorkingBeatmap(ruleset.RulesetInfo);
            Ruleset.Value = ruleset.RulesetInfo;
            SelectedMods.Value = Array.Empty<Mod>();
            return ruleset.GetAutoplayMod()!.CreateScoreFromReplayData(Beatmap.Value.GetPlayableBeatmap(ruleset.RulesetInfo, Array.Empty<Mod>()), Array.Empty<Mod>());
        }
    }
}
