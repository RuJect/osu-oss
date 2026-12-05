// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using osu.Game.Beatmaps;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Replays;
using osu.Game.Rulesets.Blender.Mods;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Catch.Replays;
using osu.Game.Rulesets.Mania;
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

namespace osu.Game.Rulesets.Blender
{
    internal sealed class BlenderReplayFormat : RulesetReplayFormat
    {
        private const uint magic = 0x5242534f; // OSBR
        private const int version = 1;
        private const int max_header_bytes = 128 * 1024;
        private const int max_frames_per_layer = 1_000_000;
        internal static JsonSerializerSettings JsonSettings { get; } = new JsonSerializerSettings
        {
            TypeNameHandling = TypeNameHandling.None,
            MaxDepth = 16,
        };

        public override bool Matches(ReadOnlySpan<byte> prefix) =>
            prefix.Length >= sizeof(uint) && BinaryPrimitives.ReadUInt32LittleEndian(prefix) == magic;

        public static bool SupportsLayer(Ruleset ruleset) =>
            ruleset.GetType() == typeof(OsuRuleset) || ruleset.GetType() == typeof(TaikoRuleset)
            || ruleset.GetType() == typeof(CatchRuleset) || ruleset.GetType() == typeof(ManiaRuleset);

        public override void Write(Score score, Stream stream)
        {
            if (score.Replay is not BlenderReplay replay)
                throw new InvalidDataException("This score does not contain a Blender replay.");

            var info = score.ScoreInfo;
            var header = new ReplayHeader(
                info.BeatmapInfo?.MD5Hash ?? string.Empty, info.User.Username, info.Date, info.ClientVersion,
                info.TotalScore, info.TotalScoreWithoutMods, info.MaxCombo, info.Accuracy, info.Rank, info.Passed,
                info.Statistics, info.MaximumStatistics, info.Pauses.ToArray(), replay.EndTime, replay.Configuration.AllowIncompatibleMods,
                GetLayerSettings(replay.Configuration));

            validateHeader(header);

            byte[] metadata = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(header, JsonSettings));
            if (metadata.Length > max_header_bytes)
                throw new InvalidDataException("Blender replay metadata is too large.");

            using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
            writer.Write(magic);
            writer.Write(version);
            writer.Write(metadata.Length);
            writer.Write(metadata);

            writeTimeline(writer, replay);
        }

        public override Score Read(Stream stream, IRulesetStore rulesets, Func<string, BeatmapInfo?> findBeatmap)
        {
            using var reader = new BinaryReader(stream, Encoding.UTF8, true);

            if (reader.ReadUInt32() != magic || reader.ReadInt32() != version)
                throw new InvalidDataException("Unsupported Blender replay format.");

            int length = reader.ReadInt32();
            if (length <= 0 || length > max_header_bytes)
                throw new InvalidDataException("Invalid Blender replay metadata length.");

            byte[] metadata = reader.ReadBytes(length);
            if (metadata.Length != length)
                throw new EndOfStreamException();

            var header = JsonConvert.DeserializeObject<ReplayHeader>(Encoding.UTF8.GetString(metadata), JsonSettings)
                         ?? throw new InvalidDataException("Blender replay has no metadata.");
            validateHeader(header);

            var beatmap = findBeatmap(header.BeatmapHash) ?? throw new LegacyScoreDecoder.BeatmapNotFoundException(header.BeatmapHash);
            var blender = getRuleset(rulesets, BlenderRuleset.SHORT_NAME);
            var configuration = ReadConfiguration(header.Layers, header.AllowIncompatibleMods, name => getRuleset(rulesets, name));
            var frames = readTimeline(reader, configuration, header.EndTime);

            if (stream.ReadByte() != -1)
                throw new InvalidDataException("Unexpected data at the end of the Blender replay.");

            var info = new ScoreInfo(beatmap, blender)
            {
                User = new APIUser { Username = header.Username },
                Date = header.Date,
                ClientVersion = header.ClientVersion,
                TotalScore = header.TotalScore,
                TotalScoreWithoutMods = header.TotalScoreWithoutMods,
                MaxCombo = header.MaxCombo,
                Accuracy = header.Accuracy,
                Rank = header.Rank,
                Passed = header.Passed,
                Statistics = header.Statistics,
                MaximumStatistics = header.MaximumStatistics,
                Mods = new Mod[] { new BlenderMixMod { Configuration = configuration } },
            };

            foreach (int pause in header.Pauses)
                info.Pauses.Add(pause);

            return new Score { ScoreInfo = info, Replay = new BlenderReplay(configuration, frames, header.EndTime) };
        }

        internal static LayerSettings[] GetLayerSettings(BlenderConfiguration configuration) =>
            configuration.Layers.Select(layer => new LayerSettings(layer.Ruleset.ShortName,
                layer.Mods.Select(mod => new APIMod(mod)).ToArray(), layer.PlayfieldOpacity)).ToArray();

        internal static RulesetInfo? GetStockLayer(string name) => name switch
        {
            "osu" => new OsuRuleset().RulesetInfo,
            "taiko" => new TaikoRuleset().RulesetInfo,
            "fruits" => new CatchRuleset().RulesetInfo,
            "mania" => new ManiaRuleset().RulesetInfo,
            _ => null,
        };

        internal static BlenderConfiguration ReadConfiguration(LayerSettings[] settings, bool allowIncompatibleMods, Func<string, RulesetInfo> getLayer)
        {
            if (settings.Length is < 1 or > BlenderConfiguration.MAX_LAYERS)
                throw new InvalidDataException("Invalid Blender layer count.");

            var layers = new List<BlenderLayer>(settings.Length);

            foreach (var layer in settings)
            {
                if (layer == null || string.IsNullOrEmpty(layer.Ruleset) || layer.Mods == null
                    || !float.IsFinite(layer.Opacity) || layer.Opacity < 0 || layer.Opacity > 1)
                    throw new InvalidDataException("Invalid Blender replay layer.");

                var rulesetInfo = getLayer(layer.Ruleset);
                var ruleset = rulesetInfo.CreateInstance();

                if (!SupportsLayer(ruleset))
                    throw new InvalidDataException($"Unsupported Blender replay layer '{layer.Ruleset}'.");

                var mods = new List<Mod>(layer.Mods.Length);
                foreach (var configured in layer.Mods)
                {
                    if (configured == null || configured.Settings == null || !configured.TryCreateMod(ruleset, out var mod)
                        || !mod.HasImplementation || BlenderModCatalog.GetUnavailableReason(rulesetInfo, mod) != null)
                        throw new InvalidDataException($"Invalid mod in Blender replay layer '{layer.Ruleset}'.");

                    mods.Add(mod);
                }

                layers.Add(new BlenderLayer(rulesetInfo, mods, layer.Opacity));
            }

            var configuration = new BlenderConfiguration(layers, allowIncompatibleMods);
            configuration.Validate();
            return configuration;
        }

        private static RulesetInfo getRuleset(IRulesetStore store, string name) =>
            store.GetRuleset(name) as RulesetInfo ?? throw new InvalidDataException($"Ruleset '{name}' is not installed.");

        private static void validateHeader(ReplayHeader header)
        {
            if (header.BeatmapHash == null || header.BeatmapHash.Length != 32 || !header.BeatmapHash.All(Uri.IsHexDigit)
                || header.Layers == null || header.Layers.Length is < 1 or > BlenderConfiguration.MAX_LAYERS
                || !validTime(header.EndTime) || !double.IsFinite(header.Accuracy) || header.Accuracy is < 0 or > 1
                || header.Username == null || header.ClientVersion == null || header.Statistics == null
                || header.MaximumStatistics == null || header.Pauses == null || !Enum.IsDefined(header.Rank))
                throw new InvalidDataException("Invalid Blender replay metadata.");
        }

        private static void writeTimeline(BinaryWriter writer, BlenderReplay replay)
        {
            if (replay.LayerFrames.Count != replay.Configuration.Layers.Count || replay.LayerFrames.Any(layer => layer.Count > max_frames_per_layer))
                throw new InvalidDataException("Invalid Blender replay layer count or frame count.");

            writer.Write(replay.LayerFrames.Sum(layer => layer.Count));

            // A stable merge of the layer streams gives us an ordered timeline without assuming
            // that the rulesets produce equal numbers of frames or agree on their timestamps.
            int[] positions = new int[replay.LayerFrames.Count];
            double previous = double.NegativeInfinity;

            while (true)
            {
                int next = -1;
                double time = double.PositiveInfinity;

                for (int i = 0; i < positions.Length; i++)
                {
                    if (positions[i] >= replay.LayerFrames[i].Count)
                        continue;

                    double candidate = replay.LayerFrames[i][positions[i]].Time;
                    if (!validTime(candidate) || candidate > replay.EndTime || candidate < previous)
                        throw new InvalidDataException("Invalid Blender replay frame time.");

                    if (candidate < time)
                    {
                        time = candidate;
                        next = i;
                    }
                }

                if (next < 0)
                    return;

                writer.Write((byte)next);
                writeFrame(writer, replay.LayerFrames[next][positions[next]++]);
                previous = time;
            }
        }

        private static IReadOnlyList<IReadOnlyList<ReplayFrame>> readTimeline(BinaryReader reader, BlenderConfiguration configuration, double endTime)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > max_frames_per_layer * configuration.Layers.Count)
                throw new InvalidDataException("Invalid Blender replay frame count.");

            List<ReplayFrame>[] frames = configuration.Layers.Select(_ => new List<ReplayFrame>()).ToArray();
            double previous = double.NegativeInfinity;

            for (int i = 0; i < count; i++)
            {
                int layer = reader.ReadByte();
                if (layer >= frames.Length || frames[layer].Count >= max_frames_per_layer)
                    throw new InvalidDataException("Invalid Blender replay frame layer.");

                double time = reader.ReadDouble();
                if (!validTime(time) || time < previous || time > endTime)
                    throw new InvalidDataException("Invalid Blender replay frame time.");

                previous = time;
                string ruleset = configuration.Layers[layer].Ruleset.ShortName;
                frames[layer].Add(ruleset switch
                {
                    "osu" => new OsuReplayFrame(time, new Vector2(readPosition(reader), readPosition(reader)), readActions<OsuAction>(reader)),
                    "taiko" => new TaikoReplayFrame(time, readActions<TaikoAction>(reader)),
                    "fruits" => readCatchFrame(reader, time),
                    "mania" => new ManiaReplayFrame(time, readActions<ManiaAction>(reader)),
                    _ => throw new InvalidDataException($"Unsupported Blender replay layer '{ruleset}'."),
                });
            }

            return frames;
        }

        private static bool validTime(double time) => double.IsFinite(time) && time is >= -3_600_000 and <= 86_400_000;

        private static float readPosition(BinaryReader reader)
        {
            float position = reader.ReadSingle();
            if (!float.IsFinite(position) || Math.Abs(position) > 1_000_000)
                throw new InvalidDataException("Invalid Blender replay cursor position.");

            return position;
        }

        private static CatchReplayFrame readCatchFrame(BinaryReader reader, double time)
        {
            return new CatchReplayFrame
            {
                Time = time,
                Position = readPosition(reader),
                Dashing = reader.ReadBoolean(),
                Actions = readActions<CatchAction>(reader).ToList(),
            };
        }

        private static T[] readActions<T>(BinaryReader reader)
            where T : struct, Enum
        {
            var actions = new T[reader.ReadByte()];

            for (int i = 0; i < actions.Length; i++)
            {
                actions[i] = (T)Enum.ToObject(typeof(T), reader.ReadByte());
                if (!Enum.IsDefined(actions[i]))
                    throw new InvalidDataException("Unknown action in a Blender replay frame.");
            }

            return actions;
        }

        private static void writeFrame(BinaryWriter writer, ReplayFrame frame)
        {
            writer.Write(frame.Time);

            switch (frame)
            {
                case OsuReplayFrame osu:
                    writer.Write(osu.Position.X);
                    writer.Write(osu.Position.Y);
                    writeActions(writer, osu.Actions);
                    break;

                case TaikoReplayFrame taiko:
                    writeActions(writer, taiko.Actions);
                    break;

                case CatchReplayFrame fruits:
                    writer.Write(fruits.Position);
                    writer.Write(fruits.Dashing);
                    writeActions(writer, fruits.Actions);
                    break;

                case ManiaReplayFrame mania:
                    writeActions(writer, mania.Actions);
                    break;

                default:
                    throw new InvalidDataException("Unknown Blender replay frame type.");
            }
        }

        private static void writeActions<T>(BinaryWriter writer, IReadOnlyList<T> actions)
            where T : struct, Enum
        {
            writer.Write(checked((byte)actions.Count));
            foreach (var action in actions)
                writer.Write(Convert.ToByte(action));
        }

        private sealed record ReplayHeader(string BeatmapHash, string Username, DateTimeOffset Date, string ClientVersion,
                                           long TotalScore, long TotalScoreWithoutMods, int MaxCombo, double Accuracy, ScoreRank Rank,
                                           bool Passed, Dictionary<HitResult, int> Statistics, Dictionary<HitResult, int> MaximumStatistics,
                                           int[] Pauses, double EndTime, bool AllowIncompatibleMods, LayerSettings[] Layers);

        internal sealed record LayerSettings(string Ruleset, APIMod[] Mods, float Opacity);
    }
}
