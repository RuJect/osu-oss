// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class GhostingSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Ghosting";

        [BackgroundDependencyLoader]
        private void load(CursorGhostingSettings settings)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Enable cursor ghosting",
                    HintText = "Blends weighted copies of the cursor behind it, approximating Danser's motion blur. "
                               + "In menus this also requires the skin cursor.",
                    Current = settings.Enabled,
                }),
                new SettingsItemV2(new FormSliderBar<int>
                {
                    Caption = "Oversample",
                    HintText = "Multiplier applied to the reference FPS when spacing ghost samples. "
                               + "60 FPS with an oversample of 16 produces 960 samples per second.",
                    Current = settings.Oversample,
                    KeyboardStep = 1,
                }),
                new SettingsItemV2(new FormSliderBar<int>
                {
                    Caption = "Blend frames",
                    HintText = "How many ghost copies are blended together.",
                    Current = settings.BlendFrames,
                    KeyboardStep = 1,
                }),
                new SettingsItemV2(new FormSliderBar<double>
                {
                    Caption = "Reference FPS",
                    HintText = "The frame rate used to calculate the motion blur window.",
                    Current = settings.ReferenceFps,
                    KeyboardStep = 1,
                }),
                new SettingsItemV2(new FormEnumDropdown<MotionBlurBlendFunction>
                {
                    Caption = "Blend function",
                    HintText = "The weight curve applied to the ghost copies.",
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
                    HintText = "Overall opacity of the ghost layer.",
                    Current = settings.Opacity,
                    KeyboardStep = 0.01f,
                    DisplayAsPercentage = true,
                }),
            });
        }
    }
}
