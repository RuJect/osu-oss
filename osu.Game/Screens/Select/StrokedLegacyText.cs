// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    public partial class StrokedLegacyText : CompositeDrawable
    {
        private static readonly Vector2[] directions =
        {
            new Vector2(-1, -1), new Vector2(0, -1), new Vector2(1, -1),
            new Vector2(-1, 0), new Vector2(1, 0),
            new Vector2(-1, 1), new Vector2(0, 1), new Vector2(1, 1),
        };

        private readonly OsuSpriteText main;
        private readonly OsuSpriteText[] strokes = new OsuSpriteText[directions.Length];

        /// <summary>Absolute stroke thickness in local px. Thin: a tight outline, not a halo.</summary>
        public float StrokeWidth { get; init; } = 0.35f;

        public LocalisableString Text
        {
            set
            {
                main.Text = value;
                foreach (var s in strokes)
                    s.Text = value;
            }
        }

        public FontUsage Font
        {
            set
            {
                main.Font = value;
                foreach (var s in strokes)
                    s.Font = value;
            }
        }

        /// <summary>Colour of the front text. White by default.</summary>
        public new Color4 Colour
        {
            set => main.Colour = value;
        }

        public Color4 StrokeColour
        {
            set
            {
                foreach (var s in strokes)
                    s.Colour = value;
            }
        }

        public StrokedLegacyText()
        {
            AutoSizeAxes = Axes.Both;

            var children = new OsuSpriteText[directions.Length + 1];

            for (int i = 0; i < directions.Length; i++)
            {
                children[i] = strokes[i] = new OsuSpriteText
                {
                    Shadow = false,
                    // Thin, soft outline: the edge shows without going black / heavy.
                    Colour = new Color4(0f, 0f, 0f, 0.5f),
                    Position = directions[i],
                };
            }

            children[directions.Length] = main = new OsuSpriteText
            {
                // Just a hint of drop shadow, softer than before so it does not weigh the text down.
                Shadow = true,
                ShadowColour = new Color4(0f, 0f, 0f, 0.3f),
                ShadowOffset = new Vector2(0f, 0.08f),
                Colour = Color4.White,
            };

            InternalChildren = children;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // Apply the final stroke width now that the StrokeWidth init property has been set.
            for (int i = 0; i < directions.Length; i++)
                strokes[i].Position = directions[i] * StrokeWidth;
        }
    }
}
