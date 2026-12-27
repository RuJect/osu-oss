// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using Jint;
using Jint.Native;
using Jint.Runtime;
using Jint.Runtime.Interop;
using osu.Game.API.Plugins;
using osu.Game.API.Services;

namespace osu.Game.API.Scripting.Api
{
    /// <summary>
    /// Context handed to <see cref="IScriptApiProvider"/>s so they can extend the global <c>osu</c> object
    /// for a single script instance.
    /// </summary>
    public class ScriptApiContext
    {
        private readonly Dictionary<string, JsObject> objects = new Dictionary<string, JsObject>();

        public Engine Engine { get; }
        public ScriptInstance Instance { get; }

        /// <summary>The plugin context whose services are exposed to the script.</summary>
        public PluginContext Plugin { get; }

        /// <summary>The scripting manager owning this context.</summary>
        public ScriptManager Manager { get; }

        /// <summary>Compatibility view of the plugin's services plus scripting collaborators.</summary>
        public ScriptServices Services => Manager.Services;

        public ScriptRepository Repository => Manager.Repository;

        public ScriptEventBus Events => Manager.Events;

        /// <summary>The runner owning <see cref="Instance"/>, used to trigger cross-script behaviour.</summary>
        public ScriptRunner Runner => Manager.Runner;

        /// <summary>The root <c>osu</c> object exposed to the script.</summary>
        public JsObject Api { get; }

        internal bool AllowClrAccess => Instance?.AllowClrAccess == true;

        public ScriptApiContext(Engine engine, ScriptInstance instance, PluginContext plugin, ScriptManager manager, JsObject api)
        {
            Engine = engine;
            Instance = instance;
            Plugin = plugin;
            Manager = manager;
            Api = api;
        }

        public JsObject CreateObject() => new JsObject(Engine);

        /// <summary>
        /// Returns (creating and caching if needed) the object for the given target. A <see langword="null"/> or
        /// empty <paramref name="name"/> returns the root <c>osu</c> object. A <paramref name="global"/> target is a
        /// top-level global (e.g. <c>console</c>); otherwise it is nested under <c>osu</c> (e.g. <c>osu.storage</c>).
        /// </summary>
        public JsObject GetObject(string? name, bool global = false)
        {
            if (string.IsNullOrEmpty(name))
                return Api;

            string key = (global ? "global:" : "osu:") + name;

            if (!objects.TryGetValue(key, out JsObject? obj))
            {
                obj = new JsObject(Engine);
                objects[key] = obj;

                if (global)
                    Engine.SetValue(name!, obj);
                else
                    Api.Set(name!, obj);
            }

            return obj;
        }

        public void AddFunction(JsObject target, string name, Func<JsValue, JsValue[], JsValue> function)
            => target.Set(name, new ClrFunction(Engine, name, (thisObj, args) =>
            {
                // Stopping a script cancels its token synchronously. Jint only checks amortized constraints
                // every N statements, so enforce cancellation at every API boundary to stop before any
                // further script code or side effects run.
                Instance?.StopToken.ThrowIfCancellationRequested();

                try
                {
                    JsValue result = function(thisObj, args);
                    Instance?.StopToken.ThrowIfCancellationRequested();
                    return result;
                }
                catch (Exception e) when (!ScriptErrorFormatter.IsControlException(e))
                {
                    // Providers validate their arguments and may surface host failures. Convert those
                    // into ordinary catchable JavaScript errors so a script can handle them without
                    // taking down the engine or leaking a CLR stack trace.
                    throw toJavaScriptException(name, e);
                }
            }));

        public void AddProperty(JsObject target, string name, object? value)
            => target.Set(name, ToJs(value, nullAsUndefined: false));

        internal JsValue ToJs(object? value, bool nullAsUndefined = true)
            => ScriptValueConverter.ToJs(Engine, value, AllowClrAccess, nullAsUndefined);

        internal object? ToClrValue(JsValue value)
            => ScriptValueConverter.ToSafeClrValue(value, AllowClrAccess);

        private JavaScriptException toJavaScriptException(string name, Exception exception)
        {
            if (exception is JavaScriptException javaScriptException)
                return javaScriptException;

            string detail = string.IsNullOrWhiteSpace(exception.Message) ? exception.GetType().Name : exception.Message;
            bool typeError = exception is ArgumentException or FormatException or OverflowException or InvalidCastException;
            var constructor = typeError ? Engine.Intrinsics.TypeError : Engine.Intrinsics.Error;

            return new JavaScriptException(constructor, $"{name}: {detail}");
        }
    }
}
