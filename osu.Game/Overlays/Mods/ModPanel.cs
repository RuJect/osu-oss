// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Effects;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.UI;
using osuTK;

namespace osu.Game.Overlays.Mods
{
    public partial class ModPanel : ModSelectPanel, IFilterable
    {
        public Mod Mod => modState.Mod;
        public override BindableBool Active => modState.Active;

        protected override float IdleSwitchWidth => 54;
        protected override float ExpandedSwitchWidth => 70;

        private readonly ModState modState;
        private readonly OsuSpriteText? pluginLabel;
        private readonly Box? pluginLabelBackground;
        private Colour4 pluginFrameColour;

        protected override ColourInfo GetBorderColour(Colour4 background, Colour4 foreground) => pluginLabel != null
            ? ColourInfo.SingleColour(pluginFrameColour)
            : base.GetBorderColour(background, foreground);

        public ModPanel(ModState modState)
        {
            this.modState = modState;

            Title = Mod.Name;
            Description = Mod.Description;

            SwitchContainer.Child = new ModSwitchSmall(Mod)
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Active = { BindTarget = Active },
                Shear = -OsuGame.SHEAR,
                Scale = new Vector2(HEIGHT / ModSwitchSmall.DEFAULT_SIZE)
            };

            if (Mod is PluginMod pluginMod)
            {
                // Place the legend across the top border, outside the panel's masked content.
                // Its background matches the column behind the tile to leave a gap in the outline.
                AddInternal(new Container
                {
                    AutoSizeAxes = Axes.Both,
                    Origin = Anchor.CentreLeft,
                    Position = new Vector2(10, -1),
                    Depth = -1,
                    Children = new Drawable[]
                    {
                        pluginLabelBackground = new Box { RelativeSizeAxes = Axes.Both },
                        pluginLabel = new TruncatingSpriteText
                        {
                            Text = $"osu!oss: {pluginMod.PluginName}",
                            Font = OsuFont.Default.With(size: 11, weight: FontWeight.SemiBold),
                            Margin = new MarginPadding { Horizontal = 4 },
                            MaxWidth = 240,
                            Shear = -OsuGame.SHEAR,
                            Shadow = false,
                        },
                    },
                });
            }
        }

        public ModPanel(Mod mod)
            : this(new ModState(mod))
        {
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            AccentColour = colours.ForModType(Mod.Type);
            if (pluginLabel != null)
            {
                pluginFrameColour = colours.Blue1;
                pluginLabel.Colour = pluginFrameColour;
                pluginLabelBackground!.Colour = ColourProvider.Background4;
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            modState.ValidForSelection.BindValueChanged(_ => updateFilterState());
            modState.MatchingTextFilter.BindValueChanged(_ => updateFilterState(), true);
            modState.Preselected.BindValueChanged(b =>
            {
                if (b.NewValue)
                {
                    Content.EdgeEffect = new EdgeEffectParameters
                    {
                        Type = EdgeEffectType.Glow,
                        Colour = AccentColour,
                        Hollow = true,
                        Radius = 2,
                    };
                }
                else
                    Content.EdgeEffect = default;
            }, true);
        }

        protected override void Select()
        {
            modState.PendingConfiguration = Mod.RequiresConfiguration;
            Active.Value = true;
        }

        protected override void Deselect()
        {
            modState.PendingConfiguration = false;
            Active.Value = false;
        }

        #region Filtering support

        /// <seealso cref="ModState.Visible"/>
        public bool Visible => modState.Visible;

        public override IEnumerable<LocalisableString> FilterTerms => new LocalisableString[]
        {
            Mod.Name,
            Mod.Name.Replace(" ", string.Empty),
            Mod.Acronym,
        }.Concat(Mod is PluginMod pluginMod
            ? new LocalisableString[] { pluginMod.PluginName, pluginMod.PluginId, pluginMod.SerializationAcronym }
            : System.Array.Empty<LocalisableString>());

        public override bool MatchingFilter
        {
            get => modState.MatchingTextFilter.Value;
            set => modState.MatchingTextFilter.Value = value;
        }

        private void updateFilterState()
        {
            this.FadeTo(Visible ? 1 : 0);
        }

        #endregion
    }
}
