// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Jint;
using Jint.Native;
using osu.Game.API.Services;

namespace osu.Game.API.Scripting.Api.Providers
{
    /// <summary>
    /// Provides notifications via <c>osu.notify</c>: <c>osu.notify.post</c> posts a simple notification and
    /// <c>osu.notify.progress</c> posts an ongoing progress notification with a handle to update it.
    /// </summary>
    public class NotificationApiProvider : ScriptApiProvider
    {
        [ScriptApi(Target = "notify")]
        public void Post(string? message, string? level = null)
        {
            NotificationService? notifications = Context.Plugin.Services.Notifications;

            if (notifications == null)
                return;

            if (message == null)
                throw new ArgumentException("message must be a string");

            notifications.Post(message, level);
        }

        /// <summary>
        /// Posts an ongoing operation and returns a handle with <c>setProgress</c>, <c>complete</c> and <c>cancel</c>.
        /// </summary>
        [ScriptApi(Target = "notify")]
        public JsValue Progress(string? message)
        {
            NotificationService? notifications = Context.Plugin.Services.Notifications;

            if (notifications == null)
                return JsValue.Undefined;

            if (message == null)
                throw new ArgumentException("message must be a string");

            ProgressNotificationHandle notification = notifications.Progress(message);
            bool finished = false;

            void finish(Action action)
            {
                if (finished)
                    return;

                finished = true;
                action();
            }

            Context.Instance.OnTearDown(() =>
            {
                if (!finished)
                {
                    finished = true;
                    notification.Cancel();
                }
            });

            JsObject handle = Context.CreateObject();

            Context.AddFunction(handle, "setProgress", (_, args) =>
            {
                if (finished)
                    return JsValue.Undefined;

                if (args.Length < 1 || !args[0].IsNumber() || !double.IsFinite(args[0].AsNumber()))
                    throw new ArgumentException("progress must be a finite number");

                notification.SetProgress((float)args[0].AsNumber());
                return JsValue.Undefined;
            });

            Context.AddFunction(handle, "complete", (_, _) =>
            {
                finish(notification.Complete);
                return JsValue.Undefined;
            });

            Context.AddFunction(handle, "cancel", (_, _) =>
            {
                finish(notification.Cancel);
                return JsValue.Undefined;
            });

            return handle;
        }
    }
}
