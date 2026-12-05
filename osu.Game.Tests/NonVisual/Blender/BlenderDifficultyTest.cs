// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Difficulty;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Tests.NonVisual.Blender
{
    [TestFixture]
    public class BlenderDifficultyTest
    {
        [Test]
        public void TestCombinedAttributesAreAveraged()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();

            var beatmap = new Beatmap
            {
                BeatmapInfo =
                {
                    Ruleset = osu.RulesetInfo,
                },
                HitObjects =
                {
                    new HitCircle { StartTime = 1000 },
                    new HitCircle { StartTime = 2000 },
                    new HitCircle { StartTime = 3000 },
                    new HitCircle { StartTime = 4000 },
                },
            };

            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(osu.RulesetInfo, new Mod[] { new OsuModDoubleTime() }),
                new BlenderLayer(mania.RulesetInfo, new Mod[] { new ManiaModKey4(), new ManiaModDoubleTime() }),
            });

            var blender = new BlenderRuleset();
            var workingBeatmap = new TestWorkingBeatmap(beatmap);
            var mods = new Mod[] { new BlenderMixMod { Configuration = configuration } };

            var attributes = new BlenderDifficultyCalculator(blender, workingBeatmap).Calculate(mods);

            double osuStars = new OsuDifficultyCalculator(osu.RulesetInfo, workingBeatmap).Calculate(new Mod[] { new OsuModDoubleTime() }).StarRating;
            double maniaStars = new ManiaDifficultyCalculator(mania.RulesetInfo, workingBeatmap).Calculate(new Mod[] { new ManiaModKey4(), new ManiaModDoubleTime() }).StarRating;

            Assert.That(attributes.StarRating, Is.EqualTo((osuStars + maniaStars) / 2).Within(0.0001));
            Assert.That(attributes.MaxCombo, Is.GreaterThan(0));

            var playableBeatmap = workingBeatmap.GetPlayableBeatmap(blender.RulesetInfo, mods);
            var scoreProcessor = blender.CreateScoreProcessor();
            scoreProcessor.Mods.Value = mods;
            scoreProcessor.ApplyBeatmap(playableBeatmap);

            Assert.That(scoreProcessor.MaximumCombo, Is.GreaterThan(0));
            Assert.That(scoreProcessor.MaximumTotalScore, Is.GreaterThan(0));
        }

        [Test]
        public void TestCachedWorkingBeatmapConvertsEachRulesetIndependently()
        {
            var osu = new OsuRuleset();
            var blender = new BlenderRuleset();

            var beatmap = new Beatmap
            {
                BeatmapInfo = { Ruleset = osu.RulesetInfo },
                HitObjects = { new HitCircle { StartTime = 1000 } },
            };

            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(osu.RulesetInfo, Array.Empty<Mod>()),
            });

            var working = new BeatmapDifficultyCache.PlayableCachedWorkingBeatmap(new TestWorkingBeatmap(beatmap));
            var mixMods = new Mod[] { new BlenderMixMod { Configuration = configuration } };

            var blenderBeatmap = working.GetPlayableBeatmap(blender.RulesetInfo, mixMods);
            var osuBeatmap = working.GetPlayableBeatmap(osu.RulesetInfo, Array.Empty<Mod>());

            Assert.That(blenderBeatmap, Is.TypeOf<BlenderBeatmap>());
            Assert.That(osuBeatmap, Is.Not.TypeOf<BlenderBeatmap>());
        }
    }
}
