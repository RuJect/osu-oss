// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;

namespace osu.Game.Tests.NonVisual.Blender
{
    [TestFixture]
    public class BlenderModCatalogTest
    {
        [Test]
        public void TestSharedModPreservesLayerOrder()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();

            var doubleTime = BlenderModCatalog.Create(new Ruleset[] { osu, mania })
                                              .Single(group => group.Acronym == "DT");

            Assert.That(doubleTime.Members.Select(member => member.Ruleset), Is.EqualTo(new[] { osu.RulesetInfo, mania.RulesetInfo }));
            Assert.That(doubleTime.Members[0].Mod, Is.Not.SameAs(doubleTime.Members[1].Mod));
        }

        [Test]
        public void TestUniqueModAndReplayAvailability()
        {
            var catalog = BlenderModCatalog.Create(new[] { new OsuRuleset() });

            Assert.That(catalog.Single(group => group.Acronym == "RX").Name, Is.EqualTo("Relax (osu!)"));
            Assert.That(catalog.Single(group => group.Acronym == "AT").UnavailableReason, Is.Null);
            Assert.That(catalog.Single(group => group.Acronym == "CN").UnavailableReason, Is.Not.Null);
        }

        [Test]
        public void TestAutomationModsAreNotCombined()
        {
            var osu = new OsuRuleset();
            var catchRuleset = new CatchRuleset();

            var relaxGroups = BlenderModCatalog.Create(new Ruleset[] { osu, catchRuleset })
                                               .Where(group => group.Acronym == "RX")
                                               .ToArray();

            Assert.That(relaxGroups, Has.Length.EqualTo(2));
            Assert.That(relaxGroups.Select(group => group.Members.Single().Ruleset.ShortName), Is.EquivalentTo(new[] { "osu", "fruits" }));
            Assert.That(relaxGroups.Select(group => group.Name), Is.EquivalentTo(new[] { "Relax (osu!)", "Relax (osu!catch)" }));
        }
    }
}
