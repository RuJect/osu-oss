// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.API.Plugins;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.API.BuiltInPlugins.KeyOverlay
{
    internal partial class KeyOverlayDrawable : CompositeDrawable
    {
        private readonly FillFlowContainer<EntryDrawable> flow;
        private readonly Dictionary<long, EntryDrawable> rows = new Dictionary<long, EntryDrawable>();

        private readonly OverlayColourProvider theme = new OverlayColourProvider(OverlayColourScheme.Plum);

        public KeyOverlayDrawable()
        {
            RelativeSizeAxes = Axes.Both;
            Masking = true;
            InternalChild = flow = new FillFlowContainer<EntryDrawable>
            {
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Margin = new MarginPadding(16),
            };
        }

        public void Refresh(KeyOverlayModel model, PluginConfigManager<KeyOverlaySetting> config, double now)
        {
            var position = config.Get<KeyOverlayPosition>(KeyOverlaySetting.Position);
            flow.Anchor = flow.Origin = GetAnchor(position);

            bool bottom = position is KeyOverlayPosition.LeftBottom or KeyOverlayPosition.RightBottom;
            float textSize = config.Get<float>(KeyOverlaySetting.TextSize);
            float border = config.Get<float>(KeyOverlaySetting.BorderThickness);
            float opacity = config.Get<float>(KeyOverlaySetting.Opacity);
            int visible = config.Get<int>(KeyOverlaySetting.VisibleDuration);
            int fade = config.Get<int>(KeyOverlaySetting.FadeDuration);
            int limit = config.Get<int>(KeyOverlaySetting.MaxEntries);
            flow.Width = System.Math.Max(1, System.Math.Min(textSize * 7.5f + 36, DrawWidth > 32 ? DrawWidth - 32 : textSize * 7.5f + 36));
            int capacity = DrawHeight > 32 ? System.Math.Clamp((int)((DrawHeight - 32) / (textSize + 16 + border * 2)), 1, limit) : limit;
            model.Prune(now, visible, fade, capacity);

            foreach (long expired in rows.Keys.Where(sequence => !model.Entries.Any(entry => entry.Sequence == sequence)).ToArray())
            {
                flow.Remove(rows[expired], true);
                rows.Remove(expired);
            }

            if (model.Entries.Count == 0)
                return;

            bool custom = config.Get<bool>(KeyOverlaySetting.UseCustomColours);
            Colour4 background = custom ? KeyOverlaySettings.GetColour(config, KeyOverlaySetting.KeyColour) : theme.Background4;
            Colour4 text = custom ? KeyOverlaySettings.GetColour(config, KeyOverlaySetting.TextColour) : theme.Content1;
            Colour4 outline = custom ? KeyOverlaySettings.GetColour(config, KeyOverlaySetting.BorderColour) : theme.Highlight2;

            for (int i = 0; i < model.Entries.Count; i++)
            {
                KeyOverlayEntry entry = model.Entries[i];
                if (!rows.TryGetValue(entry.Sequence, out EntryDrawable? row))
                {
                    row = new EntryDrawable();
                    rows.Add(entry.Sequence, row);
                    flow.Add(row);
                }

                flow.SetLayoutPosition(row, bottom ? -i : i);
                row.Apply(entry, background, text, outline, custom ? text : entry.Pressed ? theme.Highlight1 : theme.Foreground1, textSize, border, opacity * KeyOverlayModel.Alpha(entry, now, visible, fade));
            }
        }

        internal static Anchor GetAnchor(KeyOverlayPosition position) => position switch
        {
            KeyOverlayPosition.LeftTop => Anchor.TopLeft,
            KeyOverlayPosition.LeftBottom => Anchor.BottomLeft,
            KeyOverlayPosition.RightBottom => Anchor.BottomRight,
            _ => Anchor.TopRight,
        };

        private partial class EntryDrawable : CompositeDrawable
        {
            private readonly Box background;
            private readonly SpriteIcon indicator;
            private readonly TruncatingSpriteText label;

            public EntryDrawable()
            {
                RelativeSizeAxes = Axes.X;
                CornerRadius = 6;
                Masking = true;
                InternalChildren = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both },
                    indicator = new SpriteIcon
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        X = 10,
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 36, Right = 9 },
                        Child = label = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            ShowTooltip = false,
                            Shadow = false,
                        },
                    },
                };
            }

            public void Apply(KeyOverlayEntry entry, Colour4 fill, Colour4 text, Colour4 border, Colour4 accent, float fontSize, float thickness, float alpha)
            {
                Height = fontSize + 14;
                background.Colour = fill;
                indicator.Icon = entry.IsTap ? FontAwesome.Solid.ExchangeAlt : entry.Pressed ? FontAwesome.Solid.ArrowDown : FontAwesome.Solid.ArrowUp;
                indicator.Colour = accent;
                indicator.Size = new Vector2(fontSize * 0.65f);
                label.Text = entry.Label;
                label.Colour = text;
                label.Font = label.Font.With(size: fontSize);
                BorderColour = border;
                BorderThickness = thickness;
                Alpha = alpha;
            }
        }
    }
}
