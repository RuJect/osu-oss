// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.BuiltInPlugins.GameplayMods;
using osu.Game.API.Plugins;
using osu.Game.API.Services;
using osu.Game.Beatmaps;
using osu.Game.Events;
using osu.Game.Online.Solo;
using osu.Game.Online.API;
using osu.Game.Online.Rooms;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Beatmaps;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;
using osu.Game.Tests.Beatmaps;
using osu.Game.Tests.Beatmaps.Formats;
using osu.Game.Tests.Resources;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    [NonParallelizable]
    public class GameplayModsPluginTest
    {
        private const string identifier = "plugin:gameplay_mods:bpm_limiter:1";
        private readonly OsuRuleset ruleset = new OsuRuleset();
        private PluginHost host = null!;
        private LoadedPlugin entry = null!;
        private PluginRegistration registration = null!;

        [SetUp]
        public void SetUp()
        {
            registration = BuiltInPluginRegistry.Create().Single(r => r.Manifest.Id == "gameplay_mods");
            host = new PluginHost(new OsuEventBus(), manifest => new ApiServices(manifest.Permissions, new OsuGame(), null!, new OutputLog()));
            entry = host.Load(registration.CreateLoadResult()!)!;
        }

        [TearDown]
        public void TearDown() => host?.Shutdown();

        [Test]
        public void TestManifestAndDefaultSetting()
        {
            Assert.That(registration.Manifest.EnabledByDefault, Is.True);
            Assert.That(registration.Manifest.CanUnloadAtRuntime, Is.True);
            Assert.That(entry.State, Is.EqualTo(PluginState.Running));
            var mod = createMod();
            Assert.That(mod.Type, Is.EqualTo(ModType.Conversion));
            Assert.That(mod.Acronym, Is.EqualTo("BPM"));
            Assert.That(mod.PluginName, Is.EqualTo("Gameplay Mods"));
            Assert.That(mod.MaximumStreamBpm.Value, Is.EqualTo(180));
            Assert.That(mod.MaximumStreamBpm.MinValue, Is.EqualTo(60));
            Assert.That(mod.MaximumStreamBpm.MaxValue, Is.EqualTo(360));
            Assert.That(mod.MaximumStreamBpm.Precision, Is.EqualTo(5));
            Assert.That(mod.Ranked, Is.False);
            Assert.That(new TaikoRuleset().CreateModFromAcronym(identifier), Is.Null);
            Assert.That(BlenderModCatalog.Create(new[] { ruleset }).SelectMany(group => group.Members).All(member => member.Mod is not PluginMod), Is.True);
        }

        [TestCase(40, 3)]
        [TestCase(50, 5)]
        [TestCase(100, 9)]
        [TestCase(60000.0 / 180 / 4, 9)]
        public void TestStreamDensity(double interval, int retainedCount)
        {
            var beatmap = stream(interval);
            Assert.That(convert(beatmap, createMod()).HitObjects, Has.Count.EqualTo(retainedCount));
            Assert.That(beatmap.HitObjects, Has.Count.EqualTo(9));
            Assert.That(convert(beatmap).HitObjects, Has.Count.EqualTo(9));
        }

        [TestCase("DT", 3)]
        [TestCase("NC", 3)]
        [TestCase("HT", 5)]
        [TestCase("DC", 5)]
        public void TestConstantPlaybackRates(string acronym, int retainedCount)
        {
            // At 1.5x, 50ms beatmap intervals are 33.3ms in real time. At 0.75x they are 66.7ms.
            Assert.That(convert(stream(50), createMod(), ruleset.CreateModFromAcronym(acronym)!).HitObjects, Has.Count.EqualTo(retainedCount));
        }

        [Test]
        public void TestRemovedSliderAndComboBoundaries()
        {
            var beatmap = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                HitObjects =
                {
                    new HitCircle { StartTime = 1000 },
                    new Slider { StartTime = 1020, NewCombo = true, ComboOffset = 1, Path = sliderPath() },
                    new HitCircle { StartTime = 1040, NewCombo = true, ComboOffset = 2 },
                    new HitCircle { StartTime = 1090 },
                    new Spinner { StartTime = 1100, EndTime = 1105 },
                    new HitCircle { StartTime = 1110 },
                    new Slider { StartTime = 1200, Path = sliderPath() },
                },
            };

            var sourceSlider = (Slider)beatmap.HitObjects[6];
            Assert.That(sourceSlider.NodeSamples, Is.Empty);
            var retained = convert(beatmap, createMod()).HitObjects.Cast<OsuHitObject>().ToArray();
            Assert.That(retained.Select(h => h.StartTime), Is.EqualTo(new double[] { 1000, 1090, 1100, 1110, 1200 }));
            Assert.That(retained[1].NewCombo, Is.True);
            Assert.That(retained[1].ComboOffset, Is.EqualTo(4));
            Assert.That(retained[2], Is.TypeOf<Spinner>());
            Assert.That(retained[3].NewCombo, Is.True);
            Assert.That(retained[4], Is.TypeOf<Slider>());
            Assert.That(retained[4].NestedHitObjects, Is.Not.Empty);
            Assert.That(beatmap.HitObjects[3].NewCombo, Is.False);
            Assert.That(sourceSlider.NodeSamples, Is.Empty);
            Assert.That(sourceSlider.NestedHitObjects, Is.Empty);
        }

        [Test]
        public void TestIncompatibleMods()
        {
            var mod = createMod();
            foreach (Mod incompatible in new Mod[] { new ModWindUp(), new ModWindDown(), new ModAdaptiveSpeed(), new OsuModTargetPractice() })
            {
                Assert.That(ModUtils.CheckCompatibleSet(new[] { mod, incompatible }), Is.False);
                Assert.Throws<InvalidOperationException>(() => convert(stream(50), mod, incompatible));
            }
        }

        [Test]
        public void TestDifficultyUsesSameConversion()
        {
            var beatmap = new TestWorkingBeatmap(stream(50));
            var mods = new[] { createMod() };
            var converted = beatmap.GetPlayableBeatmap(ruleset.RulesetInfo, mods);
            var difficulty = ruleset.CreateDifficultyCalculator(beatmap).Calculate(mods);
            Assert.That(difficulty.MaxCombo, Is.EqualTo(converted.HitObjects.Count));
            Assert.That(difficulty.MaxCombo, Is.EqualTo(5));
        }

        [Test]
        public void TestPresetAndReplaySurvivePluginDisable()
        {
            var mod = createMod();
            mod.MaximumStreamBpm.Value = 210;
            var preset = new ModPreset { Ruleset = ruleset.RulesetInfo, Mods = new[] { mod } };
            var score = new Score { ScoreInfo = TestResources.CreateTestScoreInfo(ruleset.RulesetInfo) };
            score.ScoreInfo.Mods = new[] { mod };
            using var stream = new MemoryStream();
            new LegacyScoreEncoder(score, null).Encode(stream, leaveOpen: true);

            host.Unload(entry);
            Assert.That(ruleset.CreateModFromAcronym(identifier), Is.Null);
            Assert.That(preset.Mods.Single(), Is.TypeOf<UnknownMod>());
            // Editing a preset while the plugin is missing must preserve the configured mod.
            preset.Mods = preset.Mods;
            stream.Position = 0;
            var decoded = new LegacyScoreDecoderTest.TestLegacyScoreDecoder().Parse(stream);
            Assert.That(decoded.ScoreInfo.Mods.Single(), Is.TypeOf<UnknownMod>());
            Assert.That(decoded.ScoreInfo.APIMods.Single().Acronym, Is.EqualTo(identifier));
            Assert.That(Convert.ToInt32(decoded.ScoreInfo.APIMods.Single().Settings["maximum_stream_bpm"]), Is.EqualTo(210));
            Assert.Throws<InvalidOperationException>(() => new SubmitSoloScoreRequest(decoded.ScoreInfo, 1, 1));
            Assert.Throws<InvalidOperationException>(() => convert(this.stream(50), decoded.ScoreInfo.Mods));

            host.Load(registration.CreateLoadResult()!);
            Assert.That(((BpmLimiterMod)preset.Mods.Single()).MaximumStreamBpm.Value, Is.EqualTo(210));
            Assert.That(((BpmLimiterMod)decoded.ScoreInfo.Mods.Single()).MaximumStreamBpm.Value, Is.EqualTo(210));
            Assert.That(convert(this.stream(50), decoded.ScoreInfo.Mods).HitObjects.Select(h => h.StartTime),
                Is.EqualTo(convert(this.stream(50), preset.Mods.ToArray()).HitObjects.Select(h => h.StartTime)));
        }

        [Test]
        public void TestExistingConversionCanContinueAfterDisable()
        {
            var mod = createMod();
            using var usage = PluginModRegistry.AcquireUsage(new[] { mod }, ruleset.ShortName);
            var sessionMod = mod.DeepClone();
            usage.AuthorizeMods(new[] { sessionMod });

            host.Unload(entry);
            Assert.That(entry.State, Is.EqualTo(PluginState.Unloading));
            Assert.That(convert(stream(50), sessionMod).HitObjects, Has.Count.EqualTo(5));
            Assert.Throws<InvalidOperationException>(() => convert(stream(50), mod));
        }

        [TestCase(59)]
        [TestCase(361)]
        [TestCase(182)]
        public void TestReplayWithInvalidBpmSettingCannotBeSilentlyChanged(int bpm)
        {
            var configured = new APIMod { Acronym = identifier, Settings = { ["maximum_stream_bpm"] = bpm } };
            var restored = configured.ToMod(ruleset, allowOutOfRange: true);
            Assert.That(restored, Is.TypeOf<UnknownMod>());
            Assert.That(new APIMod(restored), Is.EqualTo(configured));
        }

        [Test]
        public void TestPlaylistCreationRejectsPluginMod()
        {
            var beatmap = stream(50);
            var item = new PlaylistItem(beatmap.BeatmapInfo) { RequiredMods = new[] { new APIMod(createMod()) } };
            var room = new Room { Playlist = new[] { item } };
            Assert.Throws<InvalidOperationException>(() => new CreateRoomRequest(room));
        }

        private BpmLimiterMod createMod() => (BpmLimiterMod)ruleset.CreateModFromAcronym(identifier)!;

        private OsuBeatmap stream(double interval) => new OsuBeatmap
        {
            BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
            HitObjects = Enumerable.Range(0, 9).Select(i => (OsuHitObject)new HitCircle { StartTime = 1000 + interval * i }).ToList(),
        };

        private IBeatmap convert(IBeatmap beatmap, params Mod[] mods) => BeatmapConversion.Convert(beatmap, ruleset, mods, CancellationToken.None);

        private static SliderPath sliderPath() => new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(100, 0) });
    }
}
