// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Jint;
using Jint.Native;
using osu.Game.API.Services;
using osu.Game.Configuration;

namespace osu.Game.API.Scripting.Api.Providers
{
    /// <summary>
    /// Provides read/write access to osu! settings via <c>osu.config</c>. Keys are <see cref="OsuSetting"/>
    /// member names (case-insensitive).
    /// </summary>
    public class ConfigApiProvider : ScriptApiProvider
    {
        [ScriptApi(Target = "config")]
        public JsValue Get(string? key)
        {
            ConfigService? config = Context.Plugin.Services.Config;
            OsuSetting? setting = parse(key);

            if (config == null || setting == null)
                return JsValue.Undefined;

            return Context.ToJs(config.GetValue(setting.Value));
        }

        [ScriptApi(Target = "config")]
        public void Set(string? key, JsValue value)
        {
            ConfigService? config = Context.Plugin.Services.Config;
            OsuSetting? setting = parse(key);

            if (config == null || setting == null)
                return;

            if (value.IsNull() || value.IsUndefined())
                throw new ArgumentException("config value must not be null");

            config.SetValue(setting.Value, Context.ToClrValue(value));
        }

        [ScriptApi(Target = "config")]
        public string[] Keys() => Context.Plugin.Services.Config?.Keys() ?? Array.Empty<string>();

        private static OsuSetting? parse(string? key)
            => key != null && Enum.TryParse<OsuSetting>(key, true, out OsuSetting setting) && Enum.IsDefined(setting) ? setting : null;
    }
}
