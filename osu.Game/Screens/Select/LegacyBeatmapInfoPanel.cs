// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Legacy;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Skinning;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// Beatmap info block (top left of legacy song select).
    /// </summary>
    public partial class LegacyBeatmapInfoPanel : CompositeDrawable
    {
        [Resolved]
        private IBindable<WorkingBeatmap> beatmap { get; set; } = null!;

        [Resolved]
        private Bindable<IReadOnlyList<Mod>> mods { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private BeatmapDifficultyCache difficultyCache { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private Sprite statusIcon = null!;
        private SpriteIcon statusGlyph = null!;
        private OsuSpriteText titleText = null!;
        private OsuSpriteText mapperText = null!;
        private FillFlowContainer lengthLine = null!;
        private OsuSpriteText countsText = null!;
        private DetailsLine statsLine = null!;

        public Drawable StatsLine => statsLine;

        private ISkinSource skin = null!;

        private CancellationTokenSource? countsCancellation;

        private IBindable<StarDifficulty>? starDifficulty;
        private CancellationTokenSource? starCancellation;

        // The live-calculated star rating without mods, the baseline for the tint. Comparing against
        // info.StarRating (the stored value) tints at random: the current calculator often differs
        // from the stored value by a few hundredths even with no mods selected.
        private double? baselineStars;
        private CancellationTokenSource? baselineCancellation;

        private Ruleset? rulesetInstance;
        private RulesetInfo? rulesetInstanceSource;
        private ModSettingChangeTracker? modSettingChangeTracker;

        // The legacy stat tint colours (SongSelection.UpdateDetails): warm pink when harder, LightBlue when easier.
        private static readonly Color4 harder_colour = new Color4(246, 154, 161, 255);
        private static readonly Color4 easier_colour = Color4.LightBlue;

        private static string formatCounts(WorkingBeatmap working)
        {
            try
            {
                int circles = 0, sliders = 0, spinners = 0;

                foreach (var hitObject in working.Beatmap.HitObjects)
                {
                    switch (hitObject)
                    {
                        case IHasPath:
                        case ConvertHold:
                        case IHasDuration and IHasColumn:
                            sliders++;
                            break;

                        case IHasDuration:
                            spinners++;
                            break;

                        default:
                            circles++;
                            break;
                    }
                }

                return $"Circles: {circles}   Sliders: {sliders}   Spinners: {spinners}";
            }
            catch
            {
                return @"Circles: 0   Sliders: 0   Spinners: 0";
            }
        }

        [BackgroundDependencyLoader]
        private void load(ISkinSource skinSource)
        {
            skin = skinSource;
            RelativeSizeAxes = Axes.Both;

            InternalChildren = new Drawable[]
            {
                statusIcon = new Sprite
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.Centre,
                    Position = new Vector2(19, 19),
                },
                // Fallback glyph when neither the skin nor the bundled classic skin has the status icon
                // (selection-ranked / selection-loved / etc).
                statusGlyph = new SpriteIcon
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.Centre,
                    Position = new Vector2(19, 19),
                    Size = new Vector2(22),
                    Shadow = true,
                    Alpha = 0,
                },
                // It has a higher depth so it always stays behind the detail lines when a long / tall title
                // overlaps them.
                titleText = line(new Vector2(34, -3), 28, FontWeight.Light, depth: 1),
                mapperText = line(new Vector2(37, 19), 18, FontWeight.Light),
                lengthLine = flowLine(new Vector2(2, 38)),
                countsText = line(new Vector2(2, 58), 18, FontWeight.Bold),
                statsLine = new DetailsLine
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Position = new Vector2(2, 78),
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                },
            };

            static OsuSpriteText line(Vector2 position, float size, FontWeight weight, float depth = 0) => new OsuSpriteText
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = position,
                Font = LegacyFonts.Get(size, weight),
                Shadow = true,
                Depth = depth,
            };

            static FillFlowContainer flowLine(Vector2 position) => new FillFlowContainer
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = position,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
            };
        }

        private static void setSegments(FillFlowContainer flow, float size, FontWeight weight, IEnumerable<(string text, Color4 colour)> segments)
        {
            flow.Clear();

            foreach (var (text, colour) in segments)
            {
                flow.Add(new OsuSpriteText
                {
                    Text = text,
                    Font = LegacyFonts.Get(size, weight),
                    Shadow = true,
                    Colour = colour,
                });
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            beatmap.BindValueChanged(_ => updateDisplay(), true);
            // Mods and ruleset affect the length / BPM line and the stats line; the star rating
            // bindable below already tracks mod / ruleset changes itself.
            mods.BindValueChanged(m =>
            {
                modSettingChangeTracker?.Dispose();
                modSettingChangeTracker = null;

                if (m.NewValue.Count > 0)
                {
                    modSettingChangeTracker = new ModSettingChangeTracker(m.NewValue);
                    modSettingChangeTracker.SettingChanged += _ => Scheduler.AddOnce(refreshModSensitiveLines);
                }

                Scheduler.AddOnce(refreshModSensitiveLines);
            }, true);
            ruleset.BindValueChanged(_ =>
            {
                // The no-mod baseline depends on the ruleset (converts change star rating).
                refreshBaselineStars();
                Scheduler.AddOnce(refreshModSensitiveLines);
            });
        }

        private void refreshBaselineStars()
        {
            baselineCancellation?.Cancel();
            baselineCancellation?.Dispose();
            baselineStars = null;

            var info = beatmap.Value.BeatmapInfo;
            var cts = baselineCancellation = new CancellationTokenSource();
            var token = cts.Token;

            difficultyCache.GetDifficultyAsync(info, ruleset.Value, null, token).ContinueWith(task =>
            {
                if (task.Exception != null || !task.IsCompletedSuccessfully || token.IsCancellationRequested)
                    return;

                if (task.GetResultSafely() is StarDifficulty diff)
                {
                    Schedule(() =>
                    {
                        if (token.IsCancellationRequested)
                            return;

                        baselineStars = diff.Stars;
                        Scheduler.AddOnce(refreshStatsLine);
                    });
                }
            });
        }

        private void updateDisplay()
        {
            var working = beatmap.Value;
            var info = working.BeatmapInfo;
            var metadata = info.Metadata;

            var artist = new RomanisableString(metadata.ArtistUnicode, metadata.Artist);
            var title = new RomanisableString(metadata.TitleUnicode, metadata.Title);
            string difficultySuffix = string.IsNullOrEmpty(info.DifficultyName) ? string.Empty : $" [{info.DifficultyName}]";

            titleText.Text = LocalisableString.Interpolate($"{artist} - {title}{difficultySuffix}");
            mapperText.Text = $"Mapped by {metadata.Author.Username}";

            // Star rating with the current mods applied; the bindable also updates itself
            // on mod / ruleset changes.
            starCancellation?.Cancel();
            starCancellation?.Dispose();
            starDifficulty?.UnbindAll();
            starDifficulty = difficultyCache.GetBindableDifficulty(info, (starCancellation = new CancellationTokenSource()).Token);
            starDifficulty.BindValueChanged(_ => Scheduler.AddOnce(refreshStatsLine));

            refreshBaselineStars();

            refreshLengthLine();
            refreshStatsLine();

            // Circle / slider / spinner counts are not in the local database (only totals),
            // decoded in memory use it directly; otherwise decode in a background task
            // (large maps take a few tens of ms) and fill in the line when it finishes.
            countsCancellation?.Cancel();
            countsCancellation?.Dispose();
            countsCancellation = null;

            countsText.Text = string.Empty;
            var cts = countsCancellation = new CancellationTokenSource();
            var token = cts.Token;

            Task.Run(() =>
            {
                if (token.IsCancellationRequested)
                    return;

                string text = formatCounts(working);
                double length = working.Beatmap.CalculatePlayableLength();

                Schedule(() =>
                {
                    if (!token.IsCancellationRequested)
                    {
                        countsText.Text = text;
                        working.BeatmapInfo.Length = length;
                        refreshLengthLine();
                    }
                });
            }, token);

            var status = info.BeatmapSet?.Status ?? info.Status;

            var tex = skin.GetStableTexture(statusTextureName(status)) ?? skins.DefaultClassicSkin.GetStableTexture(statusTextureName(status));
            statusIcon.Texture = tex;

            if (tex != null)
            {
                statusIcon.Size = new Vector2(tex.DisplayWidth, tex.DisplayHeight);
                statusIcon.Alpha = 1;
                statusGlyph.Alpha = 0;
            }
            else
            {
                statusIcon.Alpha = 0;
                statusGlyph.Alpha = 1;
                statusGlyph.Icon = statusFallbackIcon(status);
            }
        }

        private void refreshModSensitiveLines()
        {
            refreshLengthLine();
            refreshStatsLine();
        }

        private void refreshLengthLine()
        {
            var info = beatmap.Value.BeatmapInfo;
            int total = info.TotalObjectCount >= 0 ? info.TotalObjectCount : 0;

            double rate = ModUtils.CalculateRateWithMods(mods.Value);
            double rawSeconds = rate > 0 ? info.Length / rate / 1000 : 0;
            long lengthSeconds = double.IsNaN(rawSeconds) || rawSeconds <= 0
                ? 0
                : (long)Math.Round(Math.Min(rawSeconds, TimeSpan.MaxValue.TotalSeconds));
            int bpm = FormatUtils.RoundBPM(info.BPM, rate);

            var rateColour = rate > 1.0005 ? harder_colour : rate < 0.9995 ? easier_colour : Color4.White;

            setSegments(lengthLine, 18, FontWeight.Bold, new[]
            {
                ($"Length: {lengthSeconds / 60:00}:{lengthSeconds % 60:00}   BPM: {bpm}", rateColour),
                ($"   Objects: {total}", Color4.White),
            });
        }

        private void refreshStatsLine()
        {
            var info = beatmap.Value.BeatmapInfo;
            var segments = new List<(string, Color4)>();

            if (rulesetInstance == null || !ruleset.Value.Equals(rulesetInstanceSource))
            {
                rulesetInstance = ruleset.Value.CreateInstance();
                rulesetInstanceSource = ruleset.Value;
            }

            // Stat order first (CS AR OD HP), then the ruleset's extras.
            string[] preferredOrder = { @"CS", @"AR", @"OD", @"HP" };

            var attributes = rulesetInstance.GetBeatmapAttributesForDisplay(info, mods.Value)
                                            .OrderBy(a =>
                                            {
                                                int i = Array.IndexOf(preferredOrder, a.Acronym);
                                                return i < 0 ? int.MaxValue : i;
                                            })
                                            .ToArray();

            double rate = ModUtils.CalculateRateWithMods(mods.Value);
            IReadOnlyList<Mod> nonRateMods = mods.Value.Any(m => m is IApplicableToRate)
                ? mods.Value.Where(m => m is not IApplicableToRate).ToArray()
                : mods.Value;

            Dictionary<string, float>? nonRateLookup = ReferenceEquals(nonRateMods, mods.Value)
                ? null
                : rulesetInstance.GetBeatmapAttributesForDisplay(info, nonRateMods)
                                 .GroupBy(a => a.Acronym)
                                 .ToDictionary(g => g.Key, g => g.First().AdjustedValue);

            bool first = true;

            foreach (var attribute in attributes)
            {
                var colour = attribute.AdjustedValue > attribute.OriginalValue + 0.005f ? harder_colour
                    : attribute.AdjustedValue < attribute.OriginalValue - 0.005f ? easier_colour
                    : Color4.White;

                string arrow = string.Empty;

                if (nonRateLookup != null && (attribute.Acronym == @"AR" || attribute.Acronym == @"OD" || attribute.Acronym == @"HP"))
                {
                    if (nonRateLookup.TryGetValue(attribute.Acronym, out float nonRateValue))
                    {
                        if (attribute.AdjustedValue > nonRateValue + 0.005f)
                            arrow = @"▴";
                        else if (attribute.AdjustedValue < nonRateValue - 0.005f)
                            arrow = @"▾";
                        else if (attribute.Acronym == @"HP" && attribute.AdjustedValue > 0)
                            arrow = rate > 1.0005 ? @"▴" : rate < 0.9995 ? @"▾" : string.Empty;
                    }
                }

                segments.Add(($"{(first ? string.Empty : @" ")}{attribute.Acronym}:{attribute.AdjustedValue:0.##}{arrow}", colour));
                first = false;
            }

            // Tint only against the live no-mod baseline (same calculator version); until it
            // arrives, white. The displayed value may fall back to the stored one while calculating.
            double stars = starDifficulty?.Value.Stars ?? info.StarRating;
            var starColour = Color4.White;

            if (baselineStars is double baseline)
            {
                starColour = stars > baseline + 0.005 ? harder_colour
                    : stars < baseline - 0.005 ? easier_colour
                    : Color4.White;
            }

            segments.Add(($"   Star Rating: {Math.Floor(stars * 100) / 100:0.##}", starColour));

            setSegments(statsLine, 13, FontWeight.Bold, segments);
            statsLine.TooltipText = createDetailsTooltip(attributes);
        }

        /// <summary>
        /// Shown when hovering the difficulty line: approach time and hit windows, then object radius
        /// </summary>
        private static LocalisableString createDetailsTooltip(IEnumerable<RulesetBeatmapAttribute> attributes)
        {
            string[] detailOrder = { @"AR", @"OD", @"CS" };

            var lines = attributes.Select(a => (attribute: a, order: Array.IndexOf(detailOrder, a.Acronym)))
                                  .Where(a => a.order >= 0)
                                  .OrderBy(a => a.order)
                                  .SelectMany(a => a.attribute.AdditionalMetrics)
                                  .Select(m => LocalisableString.Interpolate($@"{m.Name}: {m.Value}"))
                                  .ToArray();

            if (lines.Length == 0)
                return default;

            LocalisableString text = lines[0];

            for (int i = 1; i < lines.Length; i++)
                text = LocalisableString.Interpolate($"{text}\n{lines[i]}");

            return text;
        }

        protected override void Dispose(bool isDisposing)
        {
            countsCancellation?.Cancel();
            countsCancellation?.Dispose();
            countsCancellation = null;

            starCancellation?.Cancel();
            starCancellation?.Dispose();
            starCancellation = null;

            baselineCancellation?.Cancel();
            baselineCancellation?.Dispose();
            baselineCancellation = null;

            modSettingChangeTracker?.Dispose();
            modSettingChangeTracker = null;

            base.Dispose(isDisposing);
        }

        // iconos propios (nuevos) de lazer, de osu-resources.
        private static IconUsage statusFallbackIcon(BeatmapOnlineStatus status)
        {
            switch (status)
            {
                case BeatmapOnlineStatus.Ranked:
                case BeatmapOnlineStatus.Qualified:
                    return OsuIcon.CheckCircle;

                case BeatmapOnlineStatus.Loved:
                    return OsuIcon.Heart;

                case BeatmapOnlineStatus.Approved:
                    return OsuIcon.Crown;

                default:
                    return OsuIcon.EditCircle;
            }
        }

        private static string statusTextureName(BeatmapOnlineStatus status)
        {
            switch (status)
            {
                case BeatmapOnlineStatus.Ranked:
                case BeatmapOnlineStatus.Qualified:
                    return @"selection-ranked";

                case BeatmapOnlineStatus.Loved:
                    return @"selection-loved";

                case BeatmapOnlineStatus.Approved:
                case BeatmapOnlineStatus.Pending:
                case BeatmapOnlineStatus.WIP:
                    return @"selection-approved";

                default:
                    return @"selection-question";
            }
        }

        private partial class DetailsLine : FillFlowContainer, IHasTooltip
        {
            public LocalisableString TooltipText { get; set; }
        }
    }
}
