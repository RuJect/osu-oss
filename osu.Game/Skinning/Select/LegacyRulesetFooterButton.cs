// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Game.Rulesets;
using osuTK;

namespace osu.Game.Skinning.Select
{
    public partial class LegacyRulesetFooterButton : LegacyFooterButton
    {
        private Sprite modeIcon = null!;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        public LegacyRulesetFooterButton()
            : base("mode")
        {
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            AddInternal(modeIcon = new Sprite
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.Centre,
                BypassAutoSizeAxes = Axes.Both,
                X = 57.6f / 2 * 1.6f,
                Y = -35 * 1.6f,
                // on a black background rely on the black becoming invisible.
                Blending = BlendingParameters.Additive,
            });
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            ISkin source = TextureSource ?? skin;

            ruleset.BindValueChanged(r =>
            {
                // If the skin ships the mode icons as a huge skinnable-top decoration (like
                // selection-mode), don't draw them as the button's icon: clamped to the slot they become an
                // odd mini decoration beside the footer. LegacyFooter draws the decoration separately.
                if (SuppressBaseGlyph)
                {
                    modeIcon.Texture = null;
                    return;
                }

                string name = $@"mode-{r.NewValue.ShortName}-small";
                var tex = source.GetStableTexture(name) ?? skins.DefaultClassicSkin.GetStableTexture(name);

                // Some skins ship a huge mode-*-small as a "skinnable top" decoration (drawn
                // separately, behind the chrome, by LegacyTopDecoration); for those, fall back to the bundled
                // classic icon instead of redrawing the decoration over the footer. Normal icons
                if (tex != null && Math.Max(tex.DisplayWidth, tex.DisplayHeight) > 250)
                    tex = skins.DefaultClassicSkin.GetStableTexture(name);

                modeIcon.Texture = tex;

                if (tex != null)
                    modeIcon.Size = new Vector2(tex.DisplayWidth, tex.DisplayHeight);

                modeIcon.ScaleTo(0).ScaleTo(1, 1000, Easing.OutElastic);
            }, true);
        }
    }
}
