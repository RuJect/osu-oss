// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using osu.Framework.Bindables;
using osu.Game.Rulesets.Mods;
using osu.Game.Utils;

namespace osu.Game.Configuration
{
    internal static class UnrestrictedModSettings
    {
        private static readonly ConditionalWeakTable<IBindable, IOriginalRange> original_ranges = new ConditionalWeakTable<IBindable, IOriginalRange>();

        public static bool TrySet(IBindable setting, object value)
        {
            string? text = Convert.ToString(value, CultureInfo.InvariantCulture);

            return setting switch
            {
                BindableNumber<float> number => trySet(number, text),
                BindableNumber<double> number => trySet(number, text),
                BindableNumber<int> number => trySet(number, text),
                DifficultyBindable difficulty when float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && float.IsFinite(parsed)
                    => setDifficulty(difficulty, parsed),
                _ => false
            };
        }

        public static bool IsOutsideRange(IBindable setting) => original_ranges.TryGetValue(setting, out var range) && range.IsOutside(setting);

        public static bool IsOutsideRange(Mod mod) => ModUtils.FlattenMod(mod).Any(m => m.SettingsMap.Values.Any(IsOutsideRange));

        public static bool TryCopy(IBindable target, IBindable source) =>
            original_ranges.TryGetValue(source, out _) && BindableValueAccessor.GetValue(source) is object value && TrySet(target, value);

        public static void Restore(IBindable setting)
        {
            if (original_ranges.TryGetValue(setting, out var range))
            {
                original_ranges.Remove(setting);
                range.Restore(setting);
            }
        }

        public static void Restore(Mod mod)
        {
            foreach (var member in ModUtils.FlattenMod(mod))
            {
                foreach (var setting in member.SettingsMap.Values)
                    Restore(setting);
            }
        }

        public static BindableNumber<T> CreateSliderValue<T>(BindableNumber<T> setting)
            where T : struct, INumber<T>, IMinMaxValue<T>
        {
            var range = original_ranges.TryGetValue(setting, out var original) ? (NumberRange<T>)original : new NumberRange<T>(setting);
            return new BindableNumber<T>(setting.Value)
            {
                MinValue = range.Minimum,
                MaxValue = range.Maximum,
                Precision = range.Precision,
                Default = setting.Default,
            };
        }

        private static bool trySet<T>(BindableNumber<T> setting, string? text)
            where T : struct, INumber<T>, IMinMaxValue<T>
        {
            var style = typeof(T) == typeof(int) ? NumberStyles.Integer : NumberStyles.Float;
            if (!T.TryParse(text, style, CultureInfo.InvariantCulture, out T value) || !T.IsFinite(value))
                return false;

            original_ranges.GetValue(setting, _ => new NumberRange<T>(setting));
            setting.MinValue = T.Min(setting.MinValue, value);
            setting.MaxValue = T.Max(setting.MaxValue, value);
            setting.Precision = new BindableNumber<T>().Precision;
            setting.Value = value;
            return true;
        }

        private static bool setDifficulty(DifficultyBindable setting, float value)
        {
            original_ranges.GetValue(setting, _ => new DifficultyRange());
            setting.AllowUnrestrictedValue = true;
            setting.Value = value;
            return true;
        }

        private interface IOriginalRange
        {
            bool IsOutside(IBindable setting);
            void Restore(IBindable setting);
        }

        private sealed record NumberRange<T>(T Minimum, T Maximum, T Precision) : IOriginalRange
            where T : struct, INumber<T>, IMinMaxValue<T>
        {
            public NumberRange(BindableNumber<T> setting)
                : this(setting.MinValue, setting.MaxValue, setting.Precision)
            {
            }

            public bool IsOutside(IBindable setting)
            {
                T value = ((BindableNumber<T>)setting).Value;
                return value < Minimum || value > Maximum;
            }

            public void Restore(IBindable setting)
            {
                var number = (BindableNumber<T>)setting;
                number.MinValue = Minimum;
                number.MaxValue = Maximum;
                number.Precision = Precision;
                number.Value = T.Clamp(number.Value, Minimum, Maximum);
            }
        }

        private sealed class DifficultyRange : IOriginalRange
        {
            public bool IsOutside(IBindable setting)
            {
                var difficulty = (DifficultyBindable)setting;
                return difficulty.Value is float value && (value < difficulty.ActiveMinValue || value > difficulty.ActiveMaxValue);
            }

            public void Restore(IBindable setting)
            {
                var difficulty = (DifficultyBindable)setting;
                difficulty.AllowUnrestrictedValue = false;
                if (difficulty.Value is float value)
                    difficulty.Value = Math.Clamp(value, difficulty.ActiveMinValue, difficulty.ActiveMaxValue);
            }
        }
    }
}
