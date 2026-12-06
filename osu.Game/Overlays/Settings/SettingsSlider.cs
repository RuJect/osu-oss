// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Numerics;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Game.Configuration;
using osu.Framework.Graphics.UserInterface;
using osu.Game.Graphics.UserInterface;

namespace osu.Game.Overlays.Settings
{
    public partial class SettingsSlider<T> : SettingsSlider<T, RoundedSliderBar<T>>
        where T : struct, INumber<T>, IMinMaxValue<T>
    {
    }

    public partial class SettingsSlider<TValue, TSlider> : SettingsItem<TValue>, IUnrestrictedModSettingControl
        where TValue : struct, INumber<TValue>, IMinMaxValue<TValue>
        where TSlider : RoundedSliderBar<TValue>, new()
    {
        // Drawables automatically unbind their bindable fields on disposal. The mod owns this source.
        private WeakReference<Bindable<TValue>>? settingSource;
        private bool exactInput;
        private Bindable<TValue>? exactObserver;

        public override Bindable<TValue> Current
        {
            get => exactInput && settingSource != null && settingSource.TryGetTarget(out var source) ? source : base.Current;
            set
            {
                settingSource = new WeakReference<Bindable<TValue>>(value);
                base.Current = value;
            }
        }

        void IUnrestrictedModSettingControl.AddExactInput(IBindable<bool> enabled)
        {
            if (settingSource == null || !settingSource.TryGetTarget(out var current) || current is not BindableNumber<TValue> source)
                return;
            var sliderValue = UnrestrictedModSettings.CreateSliderValue(source);
            exactInput = true;
            base.Current = sliderValue;
            exactObserver = source.GetBoundCopy();
            bool displayingValue = false;
            exactObserver.BindValueChanged(e =>
            {
                displayingValue = true;
                sliderValue.Value = e.NewValue;
                displayingValue = false;
            }, true);
            exactObserver.BindDisabledChanged(e => sliderValue.Disabled = e, true);
            sliderValue.BindValueChanged(e =>
            {
                if (!displayingValue)
                    source.Value = e.NewValue;
            });
            AddExactInput(source, enabled);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
                exactObserver?.UnbindAll();

            base.Dispose(isDisposing);
        }

        protected override Drawable CreateControl() => new TSlider
        {
            RelativeSizeAxes = Axes.X
        };

        /// <summary>
        /// When set, value changes based on user input are only transferred to any bound control's Current on commit.
        /// This is useful if the UI interaction could be adversely affected by the value changing, such as the position of the <see cref="SliderBar{T}"/> on the screen.
        /// </summary>
        public bool TransferValueOnCommit
        {
            get => ((TSlider)Control).TransferValueOnCommit;
            set => ((TSlider)Control).TransferValueOnCommit = value;
        }

        /// <summary>
        /// A custom step value for each key press which actuates a change on this control.
        /// </summary>
        public float KeyboardStep
        {
            get => ((TSlider)Control).KeyboardStep;
            set => ((TSlider)Control).KeyboardStep = value;
        }

        /// <summary>
        /// Whether to format the tooltip as a percentage or the actual value.
        /// </summary>
        public bool DisplayAsPercentage
        {
            get => ((TSlider)Control).DisplayAsPercentage;
            set => ((TSlider)Control).DisplayAsPercentage = value;
        }
    }
}
