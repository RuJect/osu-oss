// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;

namespace osu.Game.Overlays.Settings.Sections
{
    /// <summary>
    /// A group of osu!oss-specific settings, displayed as its own section in the settings sidebar.
    /// </summary>
    public partial class SpecialSection : SettingsSection
    {
        private readonly LocalisableString header;
        private readonly IconUsage icon;

        public override LocalisableString Header => header;

        public SpecialSection(LocalisableString header, IconUsage icon, params Drawable[] children)
        {
            this.header = header;
            this.icon = icon;

            Children = children;
        }

        public override Drawable CreateIcon() => new SpriteIcon
        {
            Icon = icon
        };
    }
}
