// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Jint;
using Jint.Native;

namespace osu.Game.API.Scripting.Api.Providers
{
    /// <summary>
    /// Provides frame/interval scheduling: <c>osu.onUpdate</c>, <c>osu.every</c>, <c>osu.after</c>, <c>osu.cancel</c>
    /// plus the JS-style <c>setInterval</c>/<c>setTimeout</c>/<c>clearInterval</c>/<c>clearTimeout</c> aliases.
    /// </summary>
    public class SchedulerApiProvider : ScriptApiProvider
    {
        [ScriptApi]
        public void OnUpdate(JsValue handler)
        {
            requireCallable(handler);
            Context.Instance.Scheduler.AddUpdateHandler(() => Context.Engine.Invoke(handler));
        }

        [ScriptApi]
        public double Every(JsValue first, JsValue second) => registerTimer(first, second, true);

        [ScriptApi]
        public double After(JsValue first, JsValue second) => registerTimer(first, second, false);

        [ScriptApi]
        public void Cancel(double id) => cancel(id);

        [ScriptApi]
        public double SetInterval(JsValue handler, JsValue interval) => registerTimer(handler, interval, true);

        [ScriptApi]
        public double SetTimeout(JsValue handler, JsValue interval) => registerTimer(handler, interval, false);

        [ScriptApi]
        public void ClearInterval(double id) => cancel(id);

        [ScriptApi]
        public void ClearTimeout(double id) => cancel(id);

        [ScriptApi]
        public double Interval(JsValue first, JsValue second) => registerTimer(first, second, true);

        private void cancel(double id)
        {
            if (id < 0 || id > int.MaxValue)
                return;

            Context.Instance.Scheduler.CancelTimer((int)id);
        }

        private double registerTimer(JsValue first, JsValue second, bool repeat)
        {
            JsValue handler;
            double interval;

            if (first.IsCallable())
            {
                handler = first;
                interval = requireInterval(second);
            }
            else if (second.IsCallable())
            {
                interval = requireInterval(first);
                handler = second;
            }
            else
            {
                throw new ArgumentException("handler must be a function");
            }

            return Context.Instance.Scheduler.AddTimer(() => Context.Engine.Invoke(handler), interval, repeat);
        }

        private static void requireCallable(JsValue value)
        {
            if (!value.IsCallable())
                throw new ArgumentException("handler must be a function");
        }

        private static double requireInterval(JsValue value)
        {
            if (!value.IsNumber() || !double.IsFinite(value.AsNumber()))
                throw new ArgumentException("interval must be a finite number");

            return value.AsNumber();
        }
    }
}
