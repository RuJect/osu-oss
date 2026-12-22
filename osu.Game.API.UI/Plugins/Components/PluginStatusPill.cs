// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.API.Plugins;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osuTK;

namespace osu.Game.API.UI.Plugins.Components
{
    /// <summary>A compact coloured badge describing a plugin's runtime status.</summary>
    public partial class PluginStatusPill : CompositeDrawable
    {
        private readonly Box background;
        private readonly SpriteIcon icon;
        private readonly OsuSpriteText label;

        private PluginRuntimeStatus status;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public PluginStatusPill(PluginRuntimeStatus status)
        {
            this.status = status;

            AutoSizeAxes = Axes.Both;
            Masking = true;
            CornerRadius = 4;

            InternalChildren = new Drawable[]
            {
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4, 0),
                    Padding = new MarginPadding { Horizontal = 7, Vertical = 3 },
                    Children = new Drawable[]
                    {
                        icon = new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(9),
                        },
                        label = new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Font = OsuFont.GetFont(size: 10, weight: FontWeight.SemiBold),
                            Shadow = false,
                        },
                    },
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            applyStatus();
        }

        public void SetStatus(PluginRuntimeStatus status)
        {
            this.status = status;

            // Colours are resolved after construction, so the pill may be created with a status
            // before it is ready to be styled.
            if (colours != null)
                applyStatus();
        }

        private void applyStatus()
        {
            (Colour4 colour, string text, IconUsage icon) = status switch
            {
                PluginRuntimeStatus.Loaded => (colours.Green1, "Loaded", FontAwesome.Solid.CheckCircle),
                PluginRuntimeStatus.Disabled => (colours.Gray9, "Disabled", FontAwesome.Solid.PowerOff),
                PluginRuntimeStatus.Unloading => (colours.Orange1, "Waiting", FontAwesome.Solid.Clock),
                PluginRuntimeStatus.Pending => (colours.Blue1, "Loading", FontAwesome.Solid.Spinner),
                PluginRuntimeStatus.RestartRequired => (colours.Orange1, "Restart", FontAwesome.Solid.Sync),
                _ => (colours.Red1, "Error", FontAwesome.Solid.ExclamationTriangle),
            };

            background.Colour = colour.Opacity(0.18f);
            this.icon.Icon = icon;
            this.icon.Colour = colour;
            label.Text = text;
            label.Colour = colour;
        }
    }
}
