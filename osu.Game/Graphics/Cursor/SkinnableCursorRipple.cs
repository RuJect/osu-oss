// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Game.Skinning;

namespace osu.Game.Graphics.Cursor
{
    public partial class SkinnableCursorRipple : SkinnableDrawable
    {
        public SkinnableCursorRipple(ISkinComponentLookup lookup)
            : base(lookup, ConfineMode.NoScaling)
        {
        }

        protected override Drawable CreateDefault(ISkinComponentLookup lookup)
        {
            // Menus use the raw skin source, without the osu!standard legacy transformer.
            var provider = CurrentSkin.FindProvider(s => s.GetTexture("cursor-ripple") != null);
            return provider?.GetAnimation("cursor-ripple", false, false) ?? new DefaultCursorRipple();
        }
    }
}
