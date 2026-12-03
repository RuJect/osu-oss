// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class TrailMotionBlurSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Trail Motion Blur";

        [BackgroundDependencyLoader]
        private void load(TrailMotionBlurSettings settings)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Enable trail motion blur",
                    HintText = "Blends the cursor trail across recent display frames, approximating Danser's motion blur.",
                    Current = settings.Enabled,
                }),
                new SettingsItemV2(new FormSliderBar<int>
                {
                    Caption = "Blend frames",
                    HintText = "How many recent display frames of the trail are blended together.",
                    Current = settings.Frames,
                    KeyboardStep = 1,
                }),
                new SettingsItemV2(new FormEnumDropdown<MotionBlurBlendFunction>
                {
                    Caption = "Blend function",
                    HintText = "The weight curve applied to the blended trail frames.",
                    Current = settings.BlendFunction,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Gauss multiplier",
                    HintText = "Controls the falloff of the Gaussian blend functions.",
                    Current = settings.GaussMultiplier,
                    KeyboardStep = 0.1f,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = "Opacity",
                    HintText = "Overall opacity of the blurred trail.",
                    Current = settings.Opacity,
                    KeyboardStep = 0.01f,
                    DisplayAsPercentage = true,
                }),
                new SettingsItemV2(new FormEnumDropdown<TrailMotionBlurBlendMode>
                {
                    Caption = "Blend mode",
                    HintText = "How the blended trail frames are combined. Additive produces brighter smears.",
                    Current = settings.BlendMode,
                }),
            });
        }
    }
}
