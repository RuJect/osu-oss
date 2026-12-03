// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Game.Rulesets;
using osu.Game.Skinning;
using osu.Game.Skinning.Select;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// "mode button" skinning trick. Skins ship a large selection-mode
    /// Group / Sort / Rankings. This draws the same mode-button graphic as a layer in front of the carousel
    /// but behind the legacy chrome, so the labels / boxes read on top of it (the footer's own mode button
    /// is clamped to normal size so it does not cover them again). Positioned to match the footer's.
    /// </summary>
    public partial class LegacyTopDecoration : CompositeDrawable
    {
        // the mode button's x from the footer (LegacyFooter.ButtonsX), and the mode icon's offset from it.
        private const float icon_offset_x = 57.6f / 2 * 1.6f;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        private Sprite background = null!;
        private Sprite icon = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            RelativeSizeAxes = Axes.Both;

            InternalChildren = new Drawable[]
            {
                // selection-mode background: at the mode button's bottom left (like LegacyFooterButton).
                background = new Sprite
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                },
                // mode-*-small icon: offset from the button's bottom left (like LegacyRulesetFooterButton).
                icon = new Sprite
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.Centre,
                    Y = -35 * 1.6f,
                    Blending = BlendingParameters.Additive,
                },
            };
        }

        protected override void Update()
        {
            base.Update();

            background.X = LegacyFooter.ButtonsX(DrawWidth);
            icon.X = background.X + icon_offset_x;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            skin.SourceChanged += updateTextures;
            ruleset.BindValueChanged(_ => updateTextures(), true);
        }

        private void updateTextures()
        {
            background.Texture = skin.GetStableTexture(@"selection-mode");
            icon.Texture = skin.GetStableTexture($@"mode-{ruleset.Value.ShortName}-small");
        }

        protected override void Dispose(bool isDisposing)
        {
            if (skin.IsNotNull())
                skin.SourceChanged -= updateTextures;

            base.Dispose(isDisposing);
        }
    }
}
