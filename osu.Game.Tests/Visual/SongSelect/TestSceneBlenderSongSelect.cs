// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Overlays.Mods;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneBlenderSongSelect : SongSelectTestScene
    {
        static TestSceneBlenderSongSelect()
        {
            // Ensure the Blender assembly is loaded before the ruleset store discovers rulesets from the app domain.
            _ = typeof(BlenderRuleset);
        }

        [Test]
        public void TestModSelectOverlayFollowsRuleset()
        {
            LoadSongSelect();

            AddAssert("Blender available", () => Rulesets.AvailableRulesets.OfType<RulesetInfo>().Any(ruleset => ruleset.ShortName == BlenderRuleset.SHORT_NAME));
            AddStep("select Blender ruleset", () => Ruleset.Value = Rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.ShortName == BlenderRuleset.SHORT_NAME));
            AddUntilStep("Blender mod overlay loaded", () => this.ChildrenOfType<BlenderModOverlay>().Any());

            AddStep("select osu! ruleset", () => Ruleset.Value = Rulesets.AvailableRulesets.OfType<RulesetInfo>().Single(ruleset => ruleset.ShortName == "osu"));
            AddUntilStep("stock mod overlay loaded", () => this.ChildrenOfType<UserModSelectOverlay>().Any());
            AddUntilStep("Blender mod overlay removed", () => !this.ChildrenOfType<BlenderModOverlay>().Any());
        }
    }
}
