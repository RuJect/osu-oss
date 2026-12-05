// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class BlenderSelectionTest
    {
        [Test]
        public void TestDeactivateClearsLayers()
        {
            var selection = new BlenderSelection();
            selection.Active.Value = true;
            selection.Slots[0].Value = new OsuRuleset().RulesetInfo;

            selection.Active.Value = false;

            Assert.That(selection.Slots[0].Value, Is.Null);
        }

        [Test]
        public void TestSelectedModSettingsSurviveSlotChanges()
        {
            var selection = new BlenderSelection();
            selection.Active.Value = true;
            selection.Slots[0].Value = new OsuRuleset().RulesetInfo;
            selection.Slots[1].Value = new ManiaRuleset().RulesetInfo;

            var dt = selection.RefreshCatalog().Single(group => group.Acronym == "DT");
            selection.SetSelected(dt, true);

            foreach (var member in dt.Members)
                ((ModDoubleTime)member.Mod).SpeedChange.Value = 1.25;

            Assert.That(selection.Snapshot().Select(layer => ((ModDoubleTime)layer.Mods.Single()).SpeedChange.Value),
                Is.EqualTo(new[] { 1.25, 1.25 }));

            selection.Slots[1].Value = null;
            selection.RefreshCatalog();
            Assert.That(((ModDoubleTime)selection.Snapshot().Single().Mods.Single()).SpeedChange.Value, Is.EqualTo(1.25));
        }
    }
}
