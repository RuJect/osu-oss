// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Game.Audio;
using osuTK;

namespace osu.Game.Skinning.Select
{
    public partial class LegacyFooterButton : ClickableContainer
    {
        private readonly string kind;

        private Sprite hoverSprite = null!;
        private SkinnableSound hoverSound = null!;
        private SkinnableSound clickSound = null!;

        /// <summary>Where the button's textures come from. null = the current skin.</summary>
        public ISkin? TextureSource { get; init; }

        public Action? RightClickAction { get; init; }

        public Action? ShiftClickAction { get; init; }

        /// <summary>
        /// When this button's base glyph is actually the skin's huge skinnable-top decoration
        /// (typical of selection-mode), don't draw it as the button's glyph: clamped to the slot it would be an
        /// odd miniature of the whole decoration. LegacyFooter draws the decoration separately.
        /// </summary>
        public bool SuppressBaseGlyph { get; init; }

        // texture never leaves the button unclickable; it grows to cover the hover glyph when the
        // also scales with the texture).
        private const float slot_width = 74;
        private const float slot_height = 90;

        // Beyond this the texture is footer decoration art, not a button glyph.
        private const float max_glyph_dimension = 250;

        public LegacyFooterButton(string kind)
        {
            this.kind = kind;

            Enabled.Value = true;
        }

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin, SkinManager skins)
        {
            // Buttons can end up different heights when the skin has oversized glyphs;
            // anchored to the bottom they line up by their base within the footer row.
            Anchor = Anchor.BottomLeft;
            Origin = Anchor.BottomLeft;

            ISkin source = TextureSource ?? skin;
            const Anchor sprite_anchor = Anchor.BottomLeft;

            Texture? texture(string name)
            {
                var tex = source.GetStableTexture(name) ?? skins.DefaultClassicSkin.GetStableTexture(name);

                // A decoration-sized texture is no use as a button glyph (some skins put
                // the whole footer art in these slots); fall back to the bundled classic glyph
                // instead of drawing it huge over everything.
                if (tex != null && Math.Max(tex.DisplayWidth, tex.DisplayHeight) > max_glyph_dimension)
                    tex = skins.DefaultClassicSkin.GetStableTexture(name);

                return tex;
            }

            // The two textures: the base glyph (always visible) and the "-over" (additive hover glow, as
            var baseTex = texture($"selection-{kind}");
            var overTex = texture($"selection-{kind}-over") ?? baseTex;

            // If this button actually carries the huge decoration (e.g. selection-mode used as
            // draws that separately in the same place (selection-mode-over); without one we don't fall back to the decoration.
            if (SuppressBaseGlyph)
            {
                overTex = overTex == baseTex ? null : overTex;
                baseTex = null;
            }

            var overSize = overTex != null ? new Vector2(overTex.DisplayWidth, overTex.DisplayHeight) : Vector2.Zero;
            Size = Vector2.ComponentMax(new Vector2(slot_width, slot_height), overSize);

            Children = new Drawable[]
            {
                new Sprite
                {
                    Anchor = sprite_anchor,
                    Origin = sprite_anchor,
                    Texture = baseTex,
                    BypassAutoSizeAxes = Axes.Both,
                    Size = sizeFor(baseTex),
                },
                // field / origin / position), only faded by alpha on hover. No nudges.
                hoverSprite = new Sprite
                {
                    Anchor = sprite_anchor,
                    Origin = sprite_anchor,
                    Texture = overTex,
                    BypassAutoSizeAxes = Axes.Both,
                    Size = sizeFor(overTex),
                    Alpha = 0,
                    AlwaysPresent = true,
                },
                hoverSound = new SkinnableSound(new SampleInfo("click-short")),
                clickSound = new SkinnableSound(new SampleInfo("click-short-confirm")),
            };

            Vector2 sizeFor(Texture? tex) => tex == null ? Vector2.Zero : new Vector2(tex.DisplayWidth, tex.DisplayHeight);
        }

        protected override bool OnHover(HoverEvent e)
        {
            hoverSprite.FadeIn(100);
            hoverSound.Play();
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hoverSprite.FadeOut(100);
            base.OnHoverLost(e);
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (e.Button == osuTK.Input.MouseButton.Right)
            {
                if (RightClickAction != null)
                {
                    clickSound.Play();
                    RightClickAction.Invoke();
                }

                return true;
            }

            return base.OnMouseDown(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (e.ShiftPressed && ShiftClickAction != null)
            {
                clickSound.Play();
                ShiftClickAction.Invoke();
                return true;
            }

            clickSound.Play();
            return base.OnClick(e);
        }
    }
}
