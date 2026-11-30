// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Skinning;

namespace osu.Game.Rulesets.Osu.Skinning.Legacy
{
    /// <summary>
    /// Compatibility wrapper for the shared <see cref="osu.Game.Graphics.Cursor.LegacyCursorTrail"/>.
    /// </summary>
    public partial class LegacyCursorTrail : osu.Game.Graphics.Cursor.LegacyCursorTrail
    {
        public LegacyCursorTrail()
        {
        }

        public LegacyCursorTrail(ISkin skin)
            : base(skin)
        {
        }
    }
}
