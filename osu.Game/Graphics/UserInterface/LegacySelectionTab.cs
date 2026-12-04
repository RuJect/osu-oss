// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Screens.Select;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Graphics.UserInterface
{
    public partial class LegacySelectionTab : OsuClickableContainer
    {
        private const float u = 1.6f;

        /// <summary>
        /// What the tab stands for.
        /// </summary>
        public object? Tag { get; init; }

        /// <summary>
        /// The tab's place in its collection.
        /// </summary>
        public int Index { get; set; }

        public bool Skinnable { get; init; } = true;

        private readonly Color4 colour;
        private readonly Sprite background;
        private readonly OsuSpriteText text;

        private bool selected;

        public LegacySelectionTab(LocalisableString name, Color4 colour)
        {
            this.colour = colour;

            Origin = Anchor.Centre;
            Size = new Vector2(143, 24);

            Children = new Drawable[]
            {
                background = new Sprite
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colour,
                },
                text = new TruncatingSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Font = LegacyFonts.Get(12 * u, FontWeight.Bold),
                    Shadow = true,
                    MaxWidth = 108,
                    EllipsisString = @"..",
                    ShowTooltip = false,
                },
            };

            Text = name;
        }

        /// <summary>
        /// The tab's name, truncated to fit within the tab width.
        /// </summary>
        public LocalisableString Text
        {
            get => text.Text;
            set => text.Text = value;
        }

        protected float MaxTextWidth
        {
            get => text.MaxWidth;
            set => text.MaxWidth = value;
        }

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin, SkinManager skins)
        {
            background.Texture = (Skinnable ? skin.GetStableTexture(@"selection-tab") : null) ?? skins.DefaultClassicSkin.GetStableTexture(@"selection-tab");
        }

        public virtual bool Selected
        {
            get => selected;
            set
            {
                selected = value;
                UpdateColour();
            }
        }

        /// <summary>
        /// The colour while neither picked nor hovered: the collection's colour, unless a tab lights itself up.
        /// </summary>
        protected virtual Color4 RestingColour => colour;

        private Color4 hoverColour
        {
            get
            {
                var resting = RestingColour;
                return new Color4(Math.Min(1, resting.R + 20 / 255f), Math.Min(1, resting.G + 50 / 255f), Math.Min(1, resting.B + 50 / 255f), 1);
            }
        }

        protected void UpdateColour()
        {
            if (selected)
            {
                background.FadeColour(Color4.White, 100);
                text.FadeColour(Color4.Black, 20);
                text.Shadow = false;
            }
            else
            {
                background.FadeColour(IsHovered ? hoverColour : RestingColour, IsHovered ? 80 : 20);
                text.FadeColour(Color4.White, 20);
                text.Shadow = true;
            }
        }

        protected override bool OnHover(HoverEvent e)
        {
            UpdateColour();
            base.OnHover(e);
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            UpdateColour();
            base.OnHoverLost(e);
        }
    }
}
