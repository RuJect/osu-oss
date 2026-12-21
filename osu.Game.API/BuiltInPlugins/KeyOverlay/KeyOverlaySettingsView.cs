// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.API.Plugins;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Settings;
using osuTK;

namespace osu.Game.API.BuiltInPlugins.KeyOverlay
{
    internal partial class KeyOverlaySettingsView : FillFlowContainer
    {
        private readonly PluginConfigManager<KeyOverlaySetting> config;
        private readonly List<IBindable> colourBindings = new List<IBindable>();

        public KeyOverlaySettingsView(PluginConfigManager<KeyOverlaySetting> config)
        {
            this.config = config;
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Vertical;
            Spacing = new Vector2(0, 8);

            Add(new SettingsItemV2(new FormEnumDropdown<KeyOverlayPosition>
            {
                Caption = "Position",
                Current = config.GetBindable<KeyOverlayPosition>(KeyOverlaySetting.Position),
            }));
            Add(new SettingsItemV2(new FormSliderBar<float>
            {
                Caption = "Overlay scale",
                HintText = "Size of the key overlay relative to the global UI scale.",
                Current = config.GetBindable<float>(KeyOverlaySetting.Scale),
                DisplayAsPercentage = true,
                KeyboardStep = 0.05f,
            }));
            Add(check("Use custom colours", KeyOverlaySetting.UseCustomColours));
            Add(colour("Key colour", KeyOverlaySetting.KeyColour));
            Add(colour("Text colour", KeyOverlaySetting.TextColour));
            Add(colour("Border colour", KeyOverlaySetting.BorderColour));
            Add(slider<float>("Text size", KeyOverlaySetting.TextSize));
            Add(slider<float>("Border thickness", KeyOverlaySetting.BorderThickness));
            Add(slider<float>("Opacity", KeyOverlaySetting.Opacity));
            Add(slider<int>("Visible duration (ms)", KeyOverlaySetting.VisibleDuration));
            Add(slider<int>("Fade duration (ms)", KeyOverlaySetting.FadeDuration));
            Add(slider<int>("Maximum entries", KeyOverlaySetting.MaxEntries));
            Add(check("Combine rapid press/release pairs", KeyOverlaySetting.DeduplicateFastPairs));
            Add(slider<int>("Deduplication window (ms)", KeyOverlaySetting.DeduplicationWindow));
            Add(check("Log press", KeyOverlaySetting.LogPress));
            Add(check("Log release", KeyOverlaySetting.LogRelease));
            Add(check("Show mouse buttons", KeyOverlaySetting.ShowMouse));
            Add(check("Show special and modifier keys", KeyOverlaySetting.ShowSpecial));
        }

        private SettingsItemV2 check(string caption, KeyOverlaySetting setting) => new SettingsItemV2(new FormCheckBox
        {
            Caption = caption,
            Current = config.GetBindable<bool>(setting),
        });

        private SettingsItemV2 slider<T>(string caption, KeyOverlaySetting setting) where T : struct, System.Numerics.INumber<T>, System.Numerics.IMinMaxValue<T>
            => new SettingsItemV2(new FormSliderBar<T>
            {
                Caption = caption,
                Current = config.GetBindable<T>(setting),
            });

        private SettingsItemV2 colour(string caption, KeyOverlaySetting setting)
        {
            var hex = config.GetBindable<string>(setting);
            var value = new Bindable<Colour4>(KeyOverlaySettings.GetColour(config, setting))
            {
                Default = Colour4.FromHex(hex.Default),
            };
            var customColours = config.GetBindable<bool>(KeyOverlaySetting.UseCustomColours);
            colourBindings.Add(customColours);
            colourBindings.Add(hex);
            colourBindings.Add(value);
            hex.BindValueChanged(_ => value.Value = KeyOverlaySettings.GetColour(config, setting));
            value.BindValueChanged(e => hex.Value = e.NewValue.ToHex(false));
            customColours.BindValueChanged(e => value.Disabled = !e.NewValue, true);

            return new SettingsItemV2(new FormColour
            {
                Caption = caption,
                Current = value,
            });
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                foreach (IBindable binding in colourBindings)
                    binding.UnbindAll();
            }

            base.Dispose(isDisposing);
        }
    }
}
