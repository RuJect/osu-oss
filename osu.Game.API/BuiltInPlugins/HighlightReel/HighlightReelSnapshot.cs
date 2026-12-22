// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Replays;
using osu.Game.Replays.Legacy;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Replays;
using osu.Game.Rulesets.Replays;
using osu.Game.Rulesets.Replays.Types;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Edit.GameplayTest;
using osu.Game.Screens.Play;
using Vector2 = osuTK.Vector2;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal readonly record struct HitEventSample(double Time, double TimeOffset, HitResult Result, double? GameplayRate, HitResult MaximumResult = HitResult.Great);

    internal readonly record struct HealthSample(double Time, double Health);

    internal readonly record struct OsuHighlightHit(double Time, double Rate, double Offset, HitResult Result, Vector2 Centre, double Radius, Vector2? Position, bool IsSliderHead = false);

    internal readonly record struct OsuHighlightCursor(double Time, Vector2 Position);

    internal sealed class HighlightReelSnapshot
    {
        public WorkingBeatmap WorkingBeatmap { get; init; } = null!;
        public Ruleset Ruleset { get; init; } = null!;
        public RulesetInfo RulesetInfo { get; init; } = null!;
        public IReadOnlyList<Mod> Mods { get; init; } = Array.Empty<Mod>();
        public Score Score { get; init; } = new Score();
        public IReadOnlyList<HitEventSample> HitEvents { get; init; } = Array.Empty<HitEventSample>();
        public IReadOnlyList<HealthSample> HealthGraph { get; init; } = Array.Empty<HealthSample>();
        public IReadOnlyList<double> PressTimes { get; init; } = Array.Empty<double>();
        public IReadOnlyList<OsuHighlightHit> OsuHits { get; init; } = Array.Empty<OsuHighlightHit>();
        public IReadOnlyList<OsuHighlightCursor> OsuCursor { get; init; } = Array.Empty<OsuHighlightCursor>();
        public double BeatmapLength { get; init; }
    }

    internal static class HighlightReelSnapshotFactory
    {
        public static bool IsEligiblePlayer(Player? player)
        {
            if (player == null)
                return false;

            if (!player.LoadedBeatmapSuccessfully)
                return false;

            if (player is ReplayPlayer || player is SpectatorPlayer || player is RoomSubmittingPlayer || player is EditorPlayer || player.GameplayState.Mods.OfType<ModAutoplay>().Any())
                return false;

            return player.Score != null && player.GameplayState != null && player.Beatmap.Value is not DummyWorkingBeatmap;
        }

        public static HighlightReelSnapshot? TryCapture(Player player)
        {
            if (!IsEligiblePlayer(player))
                return null;

            return capture(player, player.Score);
        }

        public static HighlightReelSnapshot? CaptureReplay(Player player, Score? originalScore = null)
            => player.LoadedBeatmapSuccessfully ? capture(player, originalScore ?? player.Score) : null;

        private static HighlightReelSnapshot? capture(Player player, Score originalScore)
        {
            try
            {
                ScoreInfo liveInfo = player.Score.ScoreInfo.DeepClone();
                player.GameplayState.ScoreProcessor.PopulateScore(liveInfo);
                player.GameplayState.HealthProcessor.PopulateScore(liveInfo);

                Score scoreCopy = originalScore.DeepClone();
                if (scoreCopy.Replay.Frames.Count == 0)
                    return null;

                scoreCopy.Replay.HasReceivedAllFrames = true;
                scoreCopy.ScoreInfo.HealthGraph = new List<HealthValue>(liveInfo.HealthGraph);

                var osuHits = new List<OsuHighlightHit>();
                var hitEvents = new List<HitEventSample>(liveInfo.HitEvents.Count);

                foreach (HitEvent hitEvent in liveInfo.HitEvents)
                {
                    double time = hitEvent.HitObject.GetEndTime() + hitEvent.TimeOffset;
                    hitEvents.Add(new HitEventSample(time, hitEvent.TimeOffset, hitEvent.Result, hitEvent.GameplayRate, hitEvent.HitObject.Judgement.MaxResult));
                    if (hitEvent.HitObject is HitCircle circle and not SliderEndCircle)
                    {
                        double rate = hitEvent.GameplayRate ?? 1;
                        osuHits.Add(new OsuHighlightHit(time, rate, hitEvent.TimeOffset / Math.Max(rate, 0.01), hitEvent.Result,
                            circle.StackedPosition, circle.Radius, hitEvent.Position, circle is SliderHeadCircle));
                    }
                }


                var healthGraph = new List<HealthSample>(liveInfo.HealthGraph.Count);

                foreach (HealthValue value in liveInfo.HealthGraph)
                    healthGraph.Add(new HealthSample(value.Time, value.Health));

                IBeatmap beatmap = player.GameplayState.Beatmap;
                IReadOnlyList<double> pressTimes = ExtractPressTimes(scoreCopy.Replay.Frames, beatmap, player.GameplayState.Ruleset.RulesetInfo.ShortName);

                double lastFrameTime = scoreCopy.Replay.Frames[^1].Time;
                if (!double.IsFinite(lastFrameTime) || lastFrameTime <= 0)
                    return null;

                return new HighlightReelSnapshot
                {
                    WorkingBeatmap = player.Beatmap.Value,
                    Ruleset = player.GameplayState.Ruleset,
                    RulesetInfo = liveInfo.Ruleset ?? player.Beatmap.Value.BeatmapInfo.Ruleset,
                    Mods = player.GameplayState.Mods.Select(m => m.DeepClone()).ToArray(),
                    Score = scoreCopy,
                    HitEvents = hitEvents.OrderBy(hit => hit.Time).ToArray(),
                    HealthGraph = healthGraph,
                    PressTimes = pressTimes,
                    OsuHits = osuHits.OrderBy(hit => hit.Time).ToArray(),
                    OsuCursor = player.GameplayState.Ruleset.RulesetInfo.ShortName == "osu"
                        ? ExtractOsuCursor(scoreCopy.Replay.Frames)
                        : Array.Empty<OsuHighlightCursor>(),
                    BeatmapLength = lastFrameTime,
                };
            }
            catch (Exception e)
            {
                Logger.Error(e, "Failed to capture highlight reel snapshot");
                return null;
            }
        }

        internal static IReadOnlyList<OsuHighlightCursor> ExtractOsuCursor(IEnumerable<ReplayFrame> frames)
        {
            var cursor = new List<OsuHighlightCursor>();
            foreach (ReplayFrame frame in frames)
            {
                Vector2? position = frame switch
                {
                    OsuReplayFrame osu => osu.Position,
                    LegacyReplayFrame legacy when legacy.MouseX.HasValue && legacy.MouseY.HasValue => legacy.Position,
                    _ => null,
                };
                if (position is Vector2 point && float.IsFinite(point.X) && float.IsFinite(point.Y) && double.IsFinite(frame.Time))
                    cursor.Add(new OsuHighlightCursor(frame.Time, point));
            }
            return cursor.OrderBy(frame => frame.Time).ToArray();
        }

        internal static IReadOnlyList<double> ExtractPressTimes(IEnumerable<ReplayFrame> frames, IBeatmap beatmap, string rulesetName)
        {
            if (rulesetName is not ("osu" or "taiko" or "mania"))
                return Array.Empty<double>();

            var presses = new List<double>();
            uint previous = 0;

            foreach (ReplayFrame frame in frames)
            {
                LegacyReplayFrame? legacy = frame as LegacyReplayFrame;
                if (legacy == null && frame is IConvertibleReplayFrame convertible)
                    legacy = convertible.ToLegacy(beatmap);

                if (legacy == null)
                    continue;

                // Mania stores its column keys in MouseX, while osu! and taiko use button flags.
                uint state = rulesetName == "mania"
                    ? unchecked((uint)(int)(legacy.MouseX ?? 0))
                    : (uint)(legacy.ButtonState & ~ReplayButtonState.Smoke);

                int count = BitOperations.PopCount(state & ~previous);
                for (int i = 0; i < count; i++)
                    presses.Add(legacy.Time);

                previous = state;
            }

            presses.Sort();
            return presses;
        }
    }
}
