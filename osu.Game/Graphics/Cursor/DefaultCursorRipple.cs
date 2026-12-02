// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Configuration;
using osuTK;

namespace osu.Game.Graphics.Cursor
{
    public partial class DefaultCursorRipple : CircularContainer
    {
        public DefaultCursorRipple()
        {
            Size = new Vector2(128);
            Masking = true;
            BorderColour = Colour4.White;
            BorderThickness = 3;
            Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true };
        }

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager? config)
        {
            config?.GetBindable<float>(SpecialSetting.CursorRippleThickness).BindValueChanged(v => BorderThickness = v.NewValue, true);
        }
    }
}
