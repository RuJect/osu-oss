// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Numerics;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.API.Plugins;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Settings;
using Vector2 = osuTK.Vector2;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal partial class HighlightReelSettingsView : FillFlowContainer
    {
        private readonly List<IBindable> bindings = new List<IBindable>();

        public HighlightReelSettingsView(PluginConfigManager<HighlightReelSetting> config)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Vertical;
            Spacing = new Vector2(0, 8);

            Add(check("Automatically show after local play", config, HighlightReelSetting.AutoShow));
            Add(slider<int>("Maximum clips", config, HighlightReelSetting.MaxClips));
            Add(slider<int>("Minimum clip duration (s)", config, HighlightReelSetting.MinClipDuration));
            Add(slider<int>("Maximum clip duration (s)", config, HighlightReelSetting.MaxClipDuration));
            Add(slider<int>("Clip padding (ms)", config, HighlightReelSetting.ClipPadding));
            Add(check("Show highlight frame", config, HighlightReelSetting.ShowFrame));
            Add(check("Show ambient effects", config, HighlightReelSetting.ShowAmbientEffects));
            Add(check("Show moment labels", config, HighlightReelSetting.ShowMomentLabels));
            Add(slider<float>("Beatmap track volume", config, HighlightReelSetting.MapVolume));
            Add(slider<float>("Ambient volume", config, HighlightReelSetting.AmbientVolume));
            Add(slider<int>("Ambient fade duration (ms)", config, HighlightReelSetting.AmbientFadeDuration));
        }

        private SettingsItemV2 check(string caption, PluginConfigManager<HighlightReelSetting> config, HighlightReelSetting setting)
        {
            Bindable<bool> bindable = config.GetBindable<bool>(setting).GetBoundCopy();
            bindings.Add(bindable);

            return new SettingsItemV2(new FormCheckBox
            {
                Caption = caption,
                Current = bindable,
            });
        }

        private SettingsItemV2 slider<T>(string caption, PluginConfigManager<HighlightReelSetting> config, HighlightReelSetting setting)
            where T : struct, INumber<T>, IMinMaxValue<T>
        {
            Bindable<T> bindable = config.GetBindable<T>(setting).GetBoundCopy();
            bindings.Add(bindable);

            return new SettingsItemV2(new FormSliderBar<T>
            {
                Caption = caption,
                Current = bindable,
            });
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                foreach (IBindable binding in bindings)
                    binding.UnbindAll();

                bindings.Clear();
            }

            base.Dispose(isDisposing);
        }
    }
}
