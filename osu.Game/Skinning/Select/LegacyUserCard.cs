// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Globalization;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Sprites;
using osu.Game.Audio;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Screens.Select;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Skinning.Select
{
    public abstract partial class LegacyUserCard : CompositeDrawable
    {
        protected Sprite Background { get; private set; } = null!;
        protected OsuSpriteText UsernameText { get; private set; } = null!;
        protected OsuTextFlowContainer InfoText { get; private set; } = null!;
        protected OsuSpriteText RankText { get; private set; } = null!;
        protected Sprite RulesetIcon { get; private set; } = null!;
        protected Sprite LevelBar { get; private set; } = null!;
        protected Sprite LevelBarBackground { get; private set; } = null!;
        protected UpdateableAvatar Avatar { get; private set; } = null!;
        protected SkinnableSound HoverSound { get; private set; } = null!;

        [Resolved]
        protected SkinManager Skins { get; private set; } = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            AutoSizeAxes = Axes.Both;

            // the offsets differ slightly from to make up for our fonts' metrics against its Aller: skins (e.g. ones with label strips over
            // "Performance:" and "Accuracy:") are drawn to where text actually lands, not to its nominal positions.
            InternalChildren = new Drawable[]
            {
                UsernameText = new OsuSpriteText
                {
                    Position = new Vector2(50.5f, -2f) * 1.6f,
                    Font = LegacyFonts.Get(14 * 1.6f, FontWeight.Medium),
                },
                InfoText = new OsuTextFlowContainer(t => t.Font = LegacyFonts.Get(10 * 1.6f, FontWeight.Medium))
                {
                    // sized to its text, which the statistics changes are placed by (spriteInfo.MeasureText).
                    AutoSizeAxes = Axes.Both,
                    Position = new Vector2(50f, 12.5f) * 1.6f,
                },
                RulesetIcon = new Sprite
                {
                    Position = new Vector2(176, 0) * 1.6f,
                    Alpha = 70 / 255f,
                },
                RankText = new OsuSpriteText
                {
                    Position = new Vector2(200, 9) * 1.6f,
                    Font = LegacyFonts.Get(36 * 1.6f * 0.9f, FontWeight.Medium),
                    Origin = Anchor.TopRight,
                },
                LevelBar = new Sprite
                {
                    Texture = Skins.DefaultClassicSkin.GetStableTexture("levelbar"),
                    // fixing the texture rectangle allows us to crop the texture by the drawable width.
                    TextureRelativeSizeAxes = Axes.Y,
                    TextureRectangle = new RectangleF(0, 0, 200, 1),
                    OriginPosition = new Vector2(-120, -62),
                    Colour = new Color4(252, 184, 6, 255),
                    Alpha = 0.7f,
                    Blending = BlendingParameters.Additive,
                },
                LevelBarBackground = new Sprite
                {
                    Texture = Skins.DefaultClassicSkin.GetStableTexture("levelbar-bg"),
                    OriginPosition = new Vector2(-120, -62),
                    Alpha = 0.4f,
                    Blending = BlendingParameters.Additive,
                },
                Background = new Sprite
                {
                    Texture = Skins.DefaultClassicSkin.GetStableTexture("user-bg"),
                    Colour = Color4.Black,
                    Blending = BlendingParameters.Additive,
                    Position = new Vector2(-4) * 1.6f,
                },
                Avatar = new UpdateableAvatar(isInteractive: false, showUserPanelOnHover: false)
                {
                    Size = new Vector2(74),
                    Position = new Vector2(23.5f) * 1.6f,
                    Origin = Anchor.Centre,
                },
                HoverSound = new SkinnableSound(new SampleInfo("click-short")),
            };
        }

        protected void ShowStatisticsChange(UserStatistics before, UserStatistics after)
        {
            const float unit = 1.6f;

            var infoStart = InfoText.Position + new Vector2(InfoText.DrawWidth / 2, 0);
            var infoEnd = InfoText.Position + new Vector2(InfoText.DrawWidth + 2 * unit, 0);

            if (after.RankedScore != before.RankedScore)
            {
                long change = after.RankedScore - before.RankedScore;
                addStatisticChange($"{(change > 0 ? "+" : string.Empty)}{change.ToString("0,0", CultureInfo.InvariantCulture)}", Color4.YellowGreen, infoStart, infoEnd);
            }

            double accuracyBefore = Math.Round(before.Accuracy, 2);
            double accuracyAfter = Math.Round(after.Accuracy, 2);

            if (accuracyAfter != accuracyBefore)
            {
                bool improved = accuracyAfter > accuracyBefore;
                var secondLine = new Vector2(0, 10 * unit);
                addStatisticChange($"{(improved ? "+" : string.Empty)}{Math.Round(accuracyAfter - accuracyBefore, 2).ToString("n", CultureInfo.InvariantCulture)}%",
                    improved ? Color4.YellowGreen : Color4.OrangeRed, infoStart + secondLine, infoEnd + secondLine);
            }

            if (after.GlobalRank is int rankAfter && before.GlobalRank is int rankBefore && rankAfter != rankBefore)
            {
                var rankChange = new OsuSpriteText
                {
                    Text = $"{(rankBefore > rankAfter ? "+" : string.Empty)}{rankBefore - rankAfter}",
                    Font = LegacyFonts.Get(30 * unit * 0.9f, FontWeight.Medium),
                    Origin = Anchor.TopRight,
                    Position = RankText.Position,
                    Shadow = false,
                };

                AddInternal(rankChange);
                rankChange.MoveToOffset(new Vector2(0, -19 * unit), 1000, Easing.Out);
                rankChange.FadeOut(4000).Expire();
            }
        }

        private void addStatisticChange(string text, Color4 colour, Vector2 from, Vector2 to)
        {
            var change = new OsuTextFlowContainer(t =>
            {
                t.Font = LegacyFonts.Get(10 * 1.6f, FontWeight.Medium);
                t.Colour = colour;
            })
            {
                AutoSizeAxes = Axes.Both,
                Position = from,
                Text = text,
            };

            AddInternal(change);
            change.MoveTo(to, 1000, Easing.Out);
            change.FadeOut(6000).Expire();
        }

        /// <summary>
        /// <c>UpdateTextFields</c>: performance and accuracy, then the level, after the play count on an extended card.
        /// </summary>
        protected void SetStatistics(UserStatistics statistics, bool extended)
        {
            // They *can* be localized but I didn't for cosmetic reason (with skins).
            InfoText.Clear();
            InfoText.AddText($"Performance:{statistics.PP:N0}pp");
            InfoText.NewLine();
            InfoText.AddText($"Accuracy:{statistics.DisplayAccuracy}");
            InfoText.NewLine();
            InfoText.AddText(extended ? $"Play Count: {statistics.PlayCount:N0} (Lv{statistics.Level.Current})" : $"Lv{statistics.Level.Current}");
        }

        /// <summary>
        /// <c>UpdateColour</c>: the rank fades the lower it is; first place is blue and the rest of the top ten gold.
        /// </summary>
        protected void SetRank(int? rank)
        {
            if (rank is not > 0)
            {
                RankText.Hide();
                return;
            }

            RankText.Text = $"#{rank}";
            RankText.Show();

            if (rank > 100000)
                RankText.Colour = new Color4(255, 255, 255, 40);
            else if (rank > 50000)
                RankText.Colour = new Color4(255, 255, 255, 60);
            else if (rank > 1000)
                RankText.Colour = new Color4(255, 255, 255, 80);
            else if (rank > 10)
                RankText.Colour = new Color4(255, 255, 255, 100);
            else if (rank > 1)
                RankText.Colour = new Color4(244, 218, 73, 120);
            else
                RankText.Colour = new Color4(88, 171, 248, 120);
        }

        protected void SetRuleset(string? shortName)
        {
            if (shortName == null)
            {
                RulesetIcon.Hide();
                return;
            }

            RulesetIcon.Texture = Skins.DefaultClassicSkin.GetStableTexture($"mode-{shortName}-small");
            RulesetIcon.Show();
            RulesetIcon.Alpha = 70 / 255f;
        }
    }
}
