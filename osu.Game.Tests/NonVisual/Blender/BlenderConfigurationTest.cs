// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Tests.NonVisual.Blender
{
    [TestFixture]
    public class BlenderConfigurationTest
    {
        [Test]
        public void TestLayersMustUseDifferentRulesets()
        {
            var osu = new OsuRuleset();

            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(osu.RulesetInfo, Array.Empty<Mod>()),
                new BlenderLayer(osu.RulesetInfo, Array.Empty<Mod>()),
            });

            Assert.That(() => configuration.Validate(), Throws.InvalidOperationException);
        }

        [Test]
        public void TestBlenderCannotBeItsOwnLayer()
        {
            var blender = new BlenderRuleset();

            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(blender.RulesetInfo, Array.Empty<Mod>()),
            });

            Assert.That(() => configuration.Validate(), Throws.InvalidOperationException);
        }

        [Test]
        public void TestLayerRatesMustAgree()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();

            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(osu.RulesetInfo, new Mod[] { new OsuModDoubleTime() }),
                new BlenderLayer(mania.RulesetInfo, Array.Empty<Mod>()),
            });

            Assert.That(() => configuration.Validate(), Throws.InvalidOperationException.With.Message.Contains("same speed"));

            configuration = configuration with
            {
                Layers = new[]
                {
                    configuration.Layers[0],
                    new BlenderLayer(mania.RulesetInfo, new Mod[] { new OsuModDoubleTime() }),
                },
            };

            Assert.That(configuration.Validate(), Is.EqualTo(1.5).Within(0.00001));
        }

        [Test]
        public void TestIncompatibleModsCanBeAllowed()
        {
            var osu = new OsuRuleset();

            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(osu.RulesetInfo, new Mod[] { new OsuModDoubleTime(), new OsuModHalfTime() }),
            });

            Assert.That(() => configuration.Validate(), Throws.InvalidOperationException);

            Assert.That((configuration with { AllowIncompatibleMods = true }).Validate(), Is.GreaterThan(0));
        }

        [Test]
        public void TestPrepareConvertsEachLayerIndependently()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();

            var source = new Beatmap
            {
                BeatmapInfo = { Ruleset = osu.RulesetInfo },
                HitObjects = { new HitCircle { StartTime = 1000 } },
            };

            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(osu.RulesetInfo, Array.Empty<Mod>()),
                new BlenderLayer(mania.RulesetInfo, new Mod[] { new ManiaModKey4() }),
            });

            var prepared = configuration.Prepare(source, CancellationToken.None);

            Assert.That(prepared, Has.Count.EqualTo(2));
            Assert.That(prepared[0].Beatmap.HitObjects.Single(), Is.TypeOf<HitCircle>());
            Assert.That(prepared[1].Beatmap.HitObjects.Single(), Is.TypeOf<Note>());
            Assert.That(source.HitObjects.Single(), Is.TypeOf<HitCircle>());
        }

        [Test]
        public void TestReplaySnapshotIncludesGeneratedSeed()
        {
            var mania = new ManiaRuleset();
            var source = new Beatmap
            {
                BeatmapInfo = { Ruleset = new OsuRuleset().RulesetInfo },
                HitObjects = { new HitCircle { StartTime = 1000 } },
            };
            var random = new ManiaModRandom();
            var converter = new BlenderBeatmapConverter(source, new BlenderRuleset())
            {
                Configuration = new BlenderConfiguration(new[] { new BlenderLayer(mania.RulesetInfo, new Mod[] { random }) }),
            };

            var converted = (BlenderBeatmap)converter.Convert();
            int? usedSeed = ((ManiaModRandom)converted.PreparedLayers.Single().Mods.Single()).Seed.Value;

            Assert.That(random.Seed.Value, Is.Null);
            Assert.That(usedSeed, Is.Not.Null);
            Assert.That(((ManiaModRandom)converted.Configuration.Layers.Single().Mods.Single()).Seed.Value, Is.EqualTo(usedSeed));
        }

        [Test]
        public void TestFromModsFallsBackToSourceRuleset()
        {
            var osu = new OsuRuleset();
            var source = new Beatmap { BeatmapInfo = { Ruleset = osu.RulesetInfo } };

            var configuration = BlenderConfiguration.FromMods(Array.Empty<Mod>(), source);

            Assert.That(configuration.Layers, Has.Count.EqualTo(1));
            Assert.That(configuration.Layers[0].Ruleset, Is.EqualTo(osu.RulesetInfo));
            Assert.That(configuration.Layers[0].Mods, Is.Empty);
        }

        [Test]
        public void TestEmptyBeatmapCanBeConvertedWithoutLayers()
        {
            Assert.That(BlenderConfiguration.Empty.Prepare(new Beatmap(), CancellationToken.None), Is.Empty);
        }

        [Test]
        public void TestFromModsIgnoresUnavailableSourceRuleset()
        {
            Assert.That(BlenderConfiguration.FromMods(Array.Empty<Mod>(), new Beatmap()).Layers, Is.Empty);
        }

        [Test]
        public void TestRulesetCanConvertEmptyBeatmap()
        {
            var ruleset = new BlenderRuleset();
            var converter = ruleset.CreateBeatmapConverter(new Beatmap());

            Assert.That(() => converter.Convert(), Throws.Nothing);
        }

        [Test]
        public void TestFromModsUsesConfiguredLayers()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();
            var source = new Beatmap { BeatmapInfo = { Ruleset = osu.RulesetInfo } };

            var expected = new BlenderConfiguration(new[]
            {
                new BlenderLayer(osu.RulesetInfo, new Mod[] { new OsuModDoubleTime() }),
                new BlenderLayer(mania.RulesetInfo, new Mod[] { new ManiaModKey4() }),
            });

            var configuration = BlenderConfiguration.FromMods(BlenderModProvider.CreateMods(expected), source);

            Assert.That(configuration.Layers.Select(layer => layer.Ruleset.ShortName),
                Is.EqualTo(expected.Layers.Select(layer => layer.Ruleset.ShortName)));
            Assert.That(configuration.Layers.SelectMany(layer => layer.Mods), Is.EqualTo(expected.Layers.SelectMany(layer => layer.Mods)));
            Assert.That(configuration.Rate, Is.EqualTo(expected.Rate));
        }
    }
}
