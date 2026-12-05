// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Tests.NonVisual.Blender
{
    [TestFixture]
    public class BlenderSelectionTest
    {
        [Test]
        public void TestSelectedModSettingsSurviveSlotChanges()
        {
            var selection = new BlenderSelection();
            selection.Slots[0].Value = new OsuRuleset().RulesetInfo;
            selection.Slots[1].Value = new ManiaRuleset().RulesetInfo;

            var doubleTime = selection.RefreshCatalog().Single(group => group.Acronym == "DT");
            selection.SetSelected(doubleTime, true);

            foreach (var member in doubleTime.Members)
                ((ModDoubleTime)member.Mod).SpeedChange.Value = 1.25;

            Assert.That(selection.Snapshot().Layers.Select(layer => ((ModDoubleTime)layer.Mods.Single()).SpeedChange.Value),
                Is.EqualTo(new[] { 1.25, 1.25 }));

            selection.Slots[1].Value = null;
            selection.RefreshCatalog();

            Assert.That(((ModDoubleTime)selection.Snapshot().Layers.Single().Mods.Single()).SpeedChange.Value, Is.EqualTo(1.25));
        }

        [Test]
        public void TestChoosingAnAssignedRulesetSwapsSlots()
        {
            var osu = new OsuRuleset().RulesetInfo;
            var mania = new ManiaRuleset().RulesetInfo;
            var fruits = new CatchRuleset().RulesetInfo;

            var selection = new BlenderSelection();
            selection.SetRuleset(0, osu);
            selection.SetRuleset(1, mania);

            selection.SetRuleset(0, mania);
            Assert.That(selection.Snapshot().Layers.Select(layer => layer.Ruleset), Is.EqualTo(new[] { mania, osu }));

            selection.SetRuleset(1, fruits);
            Assert.That(selection.Snapshot().Layers.Select(layer => layer.Ruleset), Is.EqualTo(new[] { mania, fruits }));
        }

        [Test]
        public void TestApplyRestoresConfiguration()
        {
            var osu = new OsuRuleset();
            var mania = new ManiaRuleset();

            var doubleTime = new OsuModDoubleTime();
            doubleTime.SpeedChange.Value = 1.25;

            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(osu.RulesetInfo, new Mod[] { doubleTime }, 0.25f),
                new BlenderLayer(mania.RulesetInfo, Array.Empty<Mod>()),
            });

            var selection = new BlenderSelection();
            selection.Apply(configuration);

            Assert.That(selection.Slots[0].Value, Is.EqualTo(osu.RulesetInfo));
            Assert.That(selection.Slots[1].Value, Is.EqualTo(mania.RulesetInfo));
            Assert.That(selection.Slots[2].Value, Is.Null);

            var snapshot = selection.Snapshot();

            Assert.That(snapshot.Layers, Has.Count.EqualTo(2));
            Assert.That(snapshot.Layers[0].Mods.Single(), Is.InstanceOf<ModDoubleTime>());
            Assert.That(((ModDoubleTime)snapshot.Layers[0].Mods.Single()).SpeedChange.Value, Is.EqualTo(1.25));
            Assert.That(snapshot.Layers[1].Mods, Is.Empty);
            Assert.That(snapshot.Layers.Select(layer => layer.PlayfieldOpacity), Is.EqualTo(new[] { 0.25f, 1f }));
        }

        [Test]
        public void TestIncompatibleModsCanBeSelectedWhenAllowed()
        {
            var selection = new BlenderSelection();
            selection.Slots[0].Value = new OsuRuleset().RulesetInfo;

            var catalog = selection.RefreshCatalog();
            selection.SetSelected(catalog.Single(group => group.Acronym == "DT"), true);
            selection.SetSelected(catalog.Single(group => group.Acronym == "HT"), true);

            Assert.That(() => selection.Snapshot().Validate(), Throws.InvalidOperationException);

            selection.AllowIncompatibleMods = true;

            Assert.That(() => selection.Snapshot().Validate(), Throws.Nothing);
        }

        [Test]
        public void TestAutomationModsAreSelectedPerLayer()
        {
            var selection = new BlenderSelection();
            selection.Slots[0].Value = new OsuRuleset().RulesetInfo;
            selection.Slots[1].Value = new CatchRuleset().RulesetInfo;

            var relaxGroups = selection.RefreshCatalog().Where(group => group.Acronym == "RX").ToArray();

            Assert.That(relaxGroups, Has.Length.EqualTo(2));

            var osuRelax = relaxGroups.Single(group => group.Members.Single().Ruleset.ShortName == "osu");
            selection.SetSelected(osuRelax, true);

            assertRelaxSelectedOnOsuOnly(selection);

            // refreshing the catalog must not combine the per-layer selection.
            selection.RefreshCatalog();
            assertRelaxSelectedOnOsuOnly(selection);
        }

        private static void assertRelaxSelectedOnOsuOnly(BlenderSelection selection)
        {
            var snapshot = selection.Snapshot();

            Assert.That(snapshot.Layers.Single(layer => layer.Ruleset.ShortName == "osu").Mods.Select(mod => mod.Acronym), Does.Contain("RX"));
            Assert.That(snapshot.Layers.Single(layer => layer.Ruleset.ShortName == "fruits").Mods, Is.Empty);
        }

        [Test]
        public void TestClearRemovesLayersAndMods()
        {
            var selection = new BlenderSelection();
            selection.Slots[0].Value = new OsuRuleset().RulesetInfo;
            selection.RefreshCatalog();
            selection.PlayfieldOpacities[0].Value = 0.5f;

            selection.Clear();

            Assert.That(selection.Slots.All(slot => slot.Value == null), Is.True);
            Assert.That(selection.Snapshot().Layers, Is.Empty);
            Assert.That(selection.PlayfieldOpacities.All(opacity => opacity.IsDefault), Is.True);
        }
    }
}
