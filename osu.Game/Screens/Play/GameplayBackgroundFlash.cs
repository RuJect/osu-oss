// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.Containers;

namespace osu.Game.Screens.Play
{
    /// <summary>
    /// A <see cref="BackgroundFlash"/> which follows the same dimming rules as the gameplay background.
    /// </summary>
    public partial class GameplayBackgroundFlash : UserDimContainer
    {
        public GameplayBackgroundFlash()
        {
            RelativeSizeAxes = Axes.Both;
            Add(new BackgroundFlash());
        }

        protected override bool ShowDimContent => DimLevel < 1;
    }
}
