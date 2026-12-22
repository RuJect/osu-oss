// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using osu.Framework.Bindables;
using osu.Framework.Logging;
using osu.Game.Configuration;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Scoring
{
    /// <summary>
    /// Contains all information about the configuration of a mod in an <see cref="IScoreInfo"/>.
    /// </summary>
    /// <remarks>
    /// Note the difference between this interface and <see cref="IMod"/>.
    /// <see cref="IMod"/> represents a fully-working instance of a mod with mutable settings and full metadata for a given mod.
    /// <see cref="IConfiguredMod"/> only contains the information necessary to reconstruct a full <see cref="IMod"/> instance
    /// configured in a way that matches a recorded score.
    /// </remarks>
    public interface IConfiguredMod
    {
        /// <summary>
        /// The acronym of the mod.
        /// </summary>
        string Acronym { get; }

        /// <summary>
        /// The settings used with the mod.
        /// </summary>
        IReadOnlyDictionary<string, object> Settings { get; }
    }

    public static class ConfiguredModExtensions
    {
        public static Mod ToMod(this IConfiguredMod configuredMod, Ruleset ruleset, bool allowOutOfRange = false)
        {
            if (configuredMod is Mod modAlready && !PluginModRegistry.IsPluginIdentifier(configuredMod.Acronym))
                return modAlready;

            if (PluginModRegistry.IsPluginIdentifier(configuredMod.Acronym))
            {
                return configuredMod.TryCreateMod(ruleset, out var pluginMod, allowOutOfRange)
                    ? pluginMod
                    : new UnknownMod(configuredMod.Acronym, configuredMod.Settings);
            }

            Mod? resultMod = ruleset.CreateModFromAcronym(configuredMod.Acronym);

            if (resultMod == null)
            {
                Logger.Log($@"There is no mod in the ruleset ({ruleset.ShortName}) matching the acronym {configuredMod.Acronym}.");
                return new UnknownMod(configuredMod.Acronym, configuredMod.Settings);
            }

            if (configuredMod.Settings.Count > 0)
            {
                foreach (var (name, bindable) in resultMod.SettingsMap)
                {
                    if (!configuredMod.Settings.TryGetValue(name, out object? settingValue))
                        continue;

                    try
                    {
                        if (!allowOutOfRange || !UnrestrictedModSettings.TrySet(bindable, settingValue))
                            resultMod.CopyAdjustedSetting(bindable, settingValue);
                    }
                    catch (Exception ex)
                    {
                        Logger.Log($@"Failed to copy mod setting value '{settingValue}' to ""{name}"": {ex.Message}");
                    }
                }
            }

            return resultMod;
        }

        public static bool TryCreateMod(this IConfiguredMod configuredMod, Ruleset ruleset, [NotNullWhen(true)] out Mod? mod, bool allowOutOfRange = false)
        {
            if (configuredMod is Mod modAlready && !PluginModRegistry.IsPluginIdentifier(configuredMod.Acronym))
            {
                mod = modAlready;
                return true;
            }

            Mod? resultMod = ruleset.CreateModFromAcronym(configuredMod.Acronym);

            if (resultMod == null)
            {
                mod = null;
                return false;
            }

            if (resultMod is PluginMod { AllowsUnrestrictedSettings: false })
                allowOutOfRange = false;

            if (configuredMod.Settings.Count > 0)
            {
                var unhandledSettings = new Dictionary<string, object>(configuredMod.Settings);

                foreach (var (name, bindable) in resultMod.SettingsMap)
                {
                    if (!unhandledSettings.Remove(name, out object? settingValue))
                        continue;

                    try
                    {
                        if (!allowOutOfRange || !UnrestrictedModSettings.TrySet(bindable, settingValue))
                            resultMod.CopyAdjustedSetting(bindable, settingValue);
                    }
                    catch (Exception)
                    {
                        mod = null;
                        return false;
                    }

                    object value = bindable.GetUnderlyingSettingValue();

                    if (resultMod is PluginMod { AllowsUnrestrictedSettings: false } && bindable is BindableNumber<int> or BindableNumber<float> or BindableNumber<double>
                        && !string.Equals(Convert.ToString(value, CultureInfo.InvariantCulture), Convert.ToString(settingValue, CultureInfo.InvariantCulture), StringComparison.Ordinal))
                    {
                        // A replay must use the recorded settings, rather than silently clamping or rounding them.
                        mod = null;
                        return false;
                    }

                    if (value.GetType().IsEnum && !Enum.IsDefined(value.GetType(), value))
                    {
                        mod = null;
                        return false;
                    }
                }

                if (unhandledSettings.Count > 0)
                {
                    mod = null;
                    return false;
                }
            }

            mod = resultMod;
            return true;
        }
    }
}
