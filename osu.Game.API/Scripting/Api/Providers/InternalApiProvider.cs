// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using Jint.Native;
using osu.Framework.Platform;
using osu.Game.API.Services;

namespace osu.Game.API.Scripting.Api.Providers
{
    /// <summary>
    /// Provides the <c>internal</c> global object, exposing the raw <c>game</c> and <c>host</c> instances
    /// for advanced scripts with the "services" permission.
    /// </summary>
    public class InternalApiProvider : ScriptApiProvider
    {
        [ScriptApi(Target = "internal", Global = true)]
        public JsValue Game => toJs(Context.Plugin.Services.Game);

        [ScriptApi(Target = "internal", Global = true)]
        public JsValue Host => toJs(Context.Plugin.Services.Host);

        private JsValue toJs(object? value)
            => Context.AllowClrAccess && value != null ? Context.ToJs(value) : JsValue.Undefined;
    }
}
