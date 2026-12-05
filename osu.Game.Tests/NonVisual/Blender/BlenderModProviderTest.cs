// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Game.Online.API;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Scoring;
using osu.Game.Utils;

namespace osu.Game.Tests.NonVisual.Blender
{
    [TestFixture]
    public class BlenderModProviderTest
    {
        [Test]
        public void TestGroupedModsUseStandardConfiguredSettings()
        {
            var configuration = new BlenderConfiguration(new[]
            {
                new BlenderLayer(new ManiaRuleset().RulesetInfo, new Mod[] { new ManiaModDoubleTime { SpeedChange = { Value = 1.25 } } }, 0.5f),
                new BlenderLayer(new OsuRuleset().RulesetInfo, new Mod[] { new OsuModDoubleTime { SpeedChange = { Value = 1.25 } } }),
            });

            var selected = BlenderModProvider.CreateMods(configuration);
            string serialized = JsonConvert.SerializeObject(selected.Select(mod => new APIMod(mod)));
            var configured = JsonConvert.DeserializeObject<APIMod[]>(serialized)!;

            Assert.That(configured.Select(mod => mod.Acronym), Is.EqualTo(new[] { "R1", "R2", "DT" }));
            Assert.That(configured[0].Settings.Keys, Is.EquivalentTo(new[] { "ruleset_name", "opacity" }));
            Assert.That(configured[2].Settings.Keys, Is.EquivalentTo(new[] { "mania_speed_change", "osu_speed_change" }));

            var restored = configured.Select(mod => mod.ToMod(new BlenderRuleset())).ToArray();
            Assert.That(restored.All(mod => mod is not UnknownMod), Is.True);
            Assert.That(restored.Select(mod => mod.Acronym), Is.EqualTo(selected.Select(mod => mod.Acronym)));

            var restoredConfiguration = BlenderModProvider.Describe(restored);
            Assert.That(restoredConfiguration.Validate(), Is.EqualTo(1.25));
            Assert.That(restoredConfiguration.Layers[0].PlayfieldOpacity, Is.EqualTo(0.5f));
        }

        [Test]
        public void TestNativeIncompatibilitiesAreScopedToTheLayer()
        {
            var ruleset = new BlenderRuleset();
            var doubleTime = ruleset.CreateModFromAcronym("DT")!;
            var halfTime = ruleset.CreateModFromAcronym("HT")!;
            var osuAuto = ruleset.CreateModFromAcronym("osu:AT")!;
            var maniaAuto = ruleset.CreateModFromAcronym("mania:AT")!;
            var osuRelax = ruleset.CreateModFromAcronym("osu:RX")!;

            Assert.That(ModUtils.CheckCompatibleSet(new[] { doubleTime, halfTime }), Is.False);
            Assert.That(ModUtils.CheckCompatibleSet(new[] { osuAuto, osuRelax }), Is.False);
            Assert.That(ModUtils.CheckCompatibleSet(new[] { maniaAuto, osuRelax }), Is.True);
            Assert.That(osuAuto.Acronym, Is.EqualTo("AT"));
            Assert.That(maniaAuto.Acronym, Is.EqualTo("AT"));
        }
    }
}
