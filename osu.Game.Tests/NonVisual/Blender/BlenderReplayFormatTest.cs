// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Blender;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Catch.Replays;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mania.Replays;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Replays;
using osu.Game.Rulesets.Replays;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Rulesets.Taiko.Replays;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;
using osuTK;

namespace osu.Game.Tests.NonVisual.Blender
{
    [TestFixture]
    public class BlenderReplayFormatTest
    {
        private readonly BlenderReplayFormat format = new BlenderReplayFormat();
        private readonly TestRulesets rulesets = new TestRulesets();
        private readonly BeatmapInfo beatmap = new BeatmapInfo { MD5Hash = "ab123456789012345678901234567890" };

        [Test]
        public void TestRoundTripPreservesAllStockLayerFrames()
        {
            var score = createScore();
            var replay = (BlenderReplay)score.Replay;

            using var stream = new MemoryStream();
            format.Write(score.DeepClone(), stream);
            stream.Position = 0;

            var restored = format.Read(stream, rulesets, hash => hash == beatmap.MD5Hash ? beatmap : null);
            var decoded = (BlenderReplay)restored.Replay;

            Assert.That(restored.ScoreInfo.Ruleset.ShortName, Is.EqualTo("blender"));
            Assert.That(restored.ScoreInfo.User.Username, Is.EqualTo("Local user"));
            Assert.That(restored.ScoreInfo.TotalScore, Is.EqualTo(34729));
            Assert.That(restored.ScoreInfo.Statistics[HitResult.Great], Is.EqualTo(23));
            Assert.That(restored.ScoreInfo.Passed, Is.False);
            Assert.That(restored.ScoreInfo.OnlineID, Is.EqualTo(-1));
            Assert.That(restored.ScoreInfo.Pauses, Is.EqualTo(new[] { 95 }));
            Assert.That(decoded.EndTime, Is.EqualTo(300.25));
            Assert.That(decoded.Frames.Select(frame => frame.Time), Is.Ordered);
            Assert.That(decoded.Configuration.Layers.Select(layer => layer.Ruleset.ShortName), Is.EqualTo(new[] { "osu", "taiko", "fruits", "mania" }));
            Assert.That(decoded.Configuration.Layers[0].PlayfieldOpacity, Is.EqualTo(0.35f));
            Assert.That(decoded.Configuration.Layers[3].Mods.OfType<ManiaModKey4>(), Has.Exactly(1).Items);
            Assert.That(decoded.Configuration.Layers[3].Mods.OfType<ManiaModRandom>().Single().Seed.Value, Is.EqualTo(2468));
            Assert.That(restored.ScoreInfo.Mods.Select(mod => mod.SerializationAcronym), Is.EqualTo(score.ScoreInfo.Mods.Select(mod => mod.SerializationAcronym)));

            for (int i = 0; i < replay.LayerFrames.Count; i++)
            {
                Assert.That(decoded.LayerFrames[i], Has.Count.EqualTo(replay.LayerFrames[i].Count));
                Assert.That(decoded.LayerFrames[i].Zip(replay.LayerFrames[i]).All(pair => pair.First.IsEquivalentTo(pair.Second)), Is.True);
            }
        }

        [Test]
        public void TestWireTimelineInterleavesTaggedLayersAndRejectsAnUnknownLayer()
        {
            using var stream = new MemoryStream();
            format.Write(createScore(), stream);
            stream.Position = 0;
            using var reader = new BinaryReader(stream, Encoding.UTF8, true);
            Assert.That(format.Matches(reader.ReadBytes(4)), Is.True);
            Assert.That(format.Matches(new byte[] { 0, 0, 0, 0 }), Is.False);
            Assert.That(reader.ReadInt32(), Is.EqualTo(1));
            int metadataLength = reader.ReadInt32();
            stream.Position += metadataLength;
            Assert.That(reader.ReadInt32(), Is.EqualTo(5));

            long firstLayerTag = stream.Position;
            var expected = new[] { (0, 100.125), (2, 100.125), (1, 145.5), (0, 200.9), (3, 203.5) };
            foreach (var (layer, time) in expected)
            {
                Assert.That(reader.ReadByte(), Is.EqualTo(layer));
                Assert.That(reader.ReadDouble(), Is.EqualTo(time));
                stream.Position += layer == 0 ? 8 : layer == 2 ? 5 : 0;
                int actions = reader.ReadByte();
                stream.Position += actions;
            }

            Assert.That(stream.Position, Is.EqualTo(stream.Length));
            stream.Position = firstLayerTag;
            stream.WriteByte(4);
            stream.Position = 0;
            Assert.That(() => format.Read(stream, rulesets, _ => beatmap), Throws.TypeOf<InvalidDataException>());
        }

        [Test]
        public void TestScoreMetadataRetainsLayerSettingsWithoutLoadingTheReplay()
        {
            var score = createScore();
            var replay = (BlenderReplay)score.Replay;
            score.ScoreInfo.Mods = BlenderModProvider.CreateMods(replay.Configuration);

            var storedInfo = score.ScoreInfo.DeepClone();
            var configuration = BlenderModProvider.Describe(storedInfo.Mods);

            Assert.That(configuration.Layers.Select(layer => layer.Ruleset.ShortName),
                Is.EqualTo(new[] { "osu", "taiko", "fruits", "mania" }));
            Assert.That(configuration.Layers[0].PlayfieldOpacity, Is.EqualTo(0.35f));
            Assert.That(configuration.Layers[3].Mods.OfType<ManiaModRandom>().Single().Seed.Value, Is.EqualTo(2468));
        }

        [Test]
        public void TestRejectsUnknownVersion()
        {
            using var stream = new MemoryStream();
            format.Write(createScore(), stream);
            stream.Position = 4;
            stream.WriteByte(255);
            stream.Position = 0;
            Assert.That(() => format.Read(stream, rulesets, _ => beatmap), Throws.TypeOf<InvalidDataException>());
        }

        [Test]
        public void TestMissingBeatmapUsesExistingImportFlow()
        {
            using var stream = new MemoryStream();
            format.Write(createScore(), stream);
            stream.Position = 0;
            Assert.That(() => format.Read(stream, rulesets, _ => null), Throws.TypeOf<LegacyScoreDecoder.BeatmapNotFoundException>());
        }

        [Test]
        public void TestRejectsUnorderedFrames()
        {
            var score = createScore();
            var original = (BlenderReplay)score.Replay;
            var layers = original.LayerFrames.ToArray();
            layers[0] = layers[0].Reverse().ToArray();
            score.Replay = new BlenderReplay(original.Configuration, layers, original.EndTime);

            using var stream = new MemoryStream();
            Assert.That(() => format.Write(score, stream), Throws.TypeOf<InvalidDataException>());
        }

        private Score createScore()
        {
            var layers = new BlenderLayer[]
            {
                new BlenderLayer(new OsuRuleset().RulesetInfo, Array.Empty<Mod>(), 0.35f),
                new BlenderLayer(new TaikoRuleset().RulesetInfo, Array.Empty<Mod>()),
                new BlenderLayer(new CatchRuleset().RulesetInfo, Array.Empty<Mod>()),
                new BlenderLayer(new ManiaRuleset().RulesetInfo, new Mod[] { new ManiaModKey4(), new ManiaModRandom { Seed = { Value = 2468 } } }),
            };

            var score = new Score
            {
                ScoreInfo = new ScoreInfo(beatmap, new BlenderRuleset().RulesetInfo)
                {
                    User = new APIUser { Username = "Local user", Id = 123 },
                    TotalScore = 34729,
                    OnlineID = 5,
                    Accuracy = 0.9,
                    Date = new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero),
                    Statistics = new Dictionary<HitResult, int> { [HitResult.Great] = 23 },
                    Passed = false,
                },
                Replay = new BlenderReplay(new BlenderConfiguration(layers), new ReplayFrame[][]
                {
                    new ReplayFrame[] { new OsuReplayFrame(100.125, new Vector2(220, 110), OsuAction.RightButton), new OsuReplayFrame(200.9, Vector2.Zero) },
                    new ReplayFrame[] { new TaikoReplayFrame(145.5, TaikoAction.LeftCentre, TaikoAction.RightRim) },
                    new ReplayFrame[]
                    {
                        new CatchReplayFrame { Time = 100.125, Position = 220.5f, Dashing = true, Actions = new List<CatchAction> { CatchAction.MoveLeft, CatchAction.Dash } },
                    },
                    new ReplayFrame[] { new ManiaReplayFrame(203.5, ManiaAction.Key4) },
                }, 300.25),
            };

            score.ScoreInfo.Mods = BlenderModProvider.CreateMods(((BlenderReplay)score.Replay).Configuration);
            score.ScoreInfo.Pauses.Add(95);
            return score;
        }

        private sealed class TestRulesets : IRulesetStore
        {
            public IEnumerable<IRulesetInfo> AvailableRulesets { get; } = new[]
            {
                new OsuRuleset().RulesetInfo, new TaikoRuleset().RulesetInfo, new CatchRuleset().RulesetInfo,
                new ManiaRuleset().RulesetInfo, new BlenderRuleset().RulesetInfo,
            };

            public IRulesetInfo? GetRuleset(string shortName) => AvailableRulesets.SingleOrDefault(ruleset => ruleset.ShortName == shortName);
            public IRulesetInfo? GetRuleset(int id) => AvailableRulesets.SingleOrDefault(ruleset => ruleset.OnlineID == id);
        }
    }
}
