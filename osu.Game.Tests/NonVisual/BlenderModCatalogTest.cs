// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class BlenderModCatalogTest
    {
        [Test]
        public void TestSharedModPreservesLayerOrder()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();

            var dt = BlenderModCatalog.Create(new Ruleset[] { osu, mania }).Single(group => group.Acronym == "DT");

            Assert.That(dt.Members.Select(member => member.Ruleset), Is.EqualTo(new[] { osu.RulesetInfo, mania.RulesetInfo }));
            Assert.That(dt.Members[0].Mod, Is.Not.SameAs(dt.Members[1].Mod));
        }

        [Test]
        public void TestLayerRatesMustAgree()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();
            var dt = BlenderModCatalog.Create(new Ruleset[] { osu, mania }).Single(group => group.Acronym == "DT");

            var layers = new[]
            {
                new BlenderLayer(osu.RulesetInfo, new[] { dt.Members[0].Mod }),
                new BlenderLayer(mania.RulesetInfo, Array.Empty<Mod>()),
            };

            Assert.That(() => BlenderLayer.Validate(layers), Throws.InvalidOperationException
                .With.Message.Contains(osu.RulesetInfo.Name).And.Message.Contains(mania.RulesetInfo.Name));

            layers[1] = new BlenderLayer(mania.RulesetInfo, new[] { dt.Members[1].Mod });
            Assert.That(BlenderLayer.Validate(layers), Is.EqualTo(1.5).Within(0.00001));
        }

        [Test]
        public void TestPrepareIndependentLayersFromStandardMap()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();
            var source = new Beatmap
            {
                BeatmapInfo = { Ruleset = osu.RulesetInfo },
                HitObjects = { new HitCircle { StartTime = 1000 } },
            };
            var working = new TestWorkingBeatmap(source);

            var osuMap = new BlenderLayer(osu.RulesetInfo, Array.Empty<Mod>()).Prepare(working, CancellationToken.None);
            var maniaMap = new BlenderLayer(mania.RulesetInfo, Array.Empty<Mod>()).Prepare(working, CancellationToken.None);

            Assert.That(osuMap.HitObjects.Single(), Is.TypeOf<HitCircle>());
            Assert.That(maniaMap.HitObjects.Single(), Is.TypeOf<Note>());
            Assert.That(source.HitObjects.Single(), Is.TypeOf<HitCircle>());
        }

        [Test]
        public void TestUniqueModAndReplayAvailability()
        {
            var catalog = BlenderModCatalog.Create(new[] { new OsuRuleset() });
            Assert.That(catalog.Single(group => group.Acronym == "RX").Name, Is.EqualTo("Relax (osu)"));
            Assert.That(catalog.Single(group => group.Acronym == "AT").UnavailableReason, Is.Null);
            Assert.That(catalog.Single(group => group.Acronym == "CN").UnavailableReason, Is.Not.Null);
        }
    }
}
