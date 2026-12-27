// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using Jint;
using Jint.Native;
using osu.Framework.Graphics;
using osu.Framework.Bindables;
using osu.Framework.Threading;
using osu.Game.Overlays.Toolbar;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Platform;
using osu.Game.Graphics.Sprites;
using osuTK;

namespace osu.Game.API.Scripting.Api.Providers
{
    /// <summary>
    /// Provides script-owned UI via <c>osu.ui</c>. <c>osu.ui.overlay</c> creates an overlay and returns a handle
    /// used to show/hide it and to add interactive labels and buttons.
    /// </summary>
    public class UiApiProvider : ScriptApiProvider
    {
        /// <summary>
        /// Creates an overlay titled <paramref name="title"/> and returns a handle with <c>show</c>, <c>hide</c>,
        /// <c>toggle</c>, <c>addLabel</c> and <c>addButton</c>. The overlay is removed when the script stops.
        /// </summary>
        [ScriptApi(Target = "ui")]
        public JsValue Overlay(string? title)
        {
            if (!Context.Plugin.Permissions.CanUseHud)
                return JsValue.Undefined;

            GameHost? host = Context.Plugin.Services.RawHost;
            OsuGame? game = Context.Plugin.Services.RawGame;
            Engine engine = Context.Engine;
            ScriptInstance instance = Context.Instance;
            ScriptRunner runner = Context.Runner;

            if (host == null || game == null)
                return JsValue.Undefined;

            var overlay = new ScriptOverlay(title ?? "Script");
            object sync = new object();
            var pending = new List<ScheduledDelegate>();
            IDisposable? registration = null;
            bool active = true;

            void reportError(Exception exception)
            {
                if (instance.State == ScriptExecutionState.Running)
                    runner.ReportError(instance, exception);
                else
                    instance.ReportCleanupError("overlay", exception);
            }

            void execute(Action action)
            {
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    reportError(e);
                }
            }

            void schedule(Action action)
            {
                lock (sync)
                {
                    if (!active)
                        return;
                }

                bool ran = false;
                ScheduledDelegate? scheduled = null;

                scheduled = host.UpdateThread.Scheduler.Add(() =>
                {
                    lock (sync)
                    {
                        pending.Remove(scheduled!);

                        if (!active)
                            return;

                        ran = true;
                    }

                    execute(action);
                });

                lock (sync)
                {
                    if (scheduled == null)
                        return;

                    if (!active)
                        scheduled.Cancel();
                    else if (!ran)
                        pending.Add(scheduled);
                }
            }

            void disposeRegistration(IDisposable value)
            {
                try
                {
                    value.Dispose();
                }
                catch (Exception e)
                {
                    instance.ReportCleanupError("overlay", e);
                }
            }

            void cleanup()
            {
                ScheduledDelegate[] snapshot;
                IDisposable? registrationToDispose;

                lock (sync)
                {
                    if (!active)
                        return;

                    active = false;
                    snapshot = pending.ToArray();
                    pending.Clear();
                    registrationToDispose = registration;
                    registration = null;
                }

                foreach (ScheduledDelegate scheduled in snapshot)
                    scheduled.Cancel();

                if (registrationToDispose != null)
                    disposeRegistration(registrationToDispose);
            }

            schedule(() =>
            {
                if (!game.IsLoaded)
                    return;

                IDisposable created = game.RegisterExternalOverlay(overlay);
                bool disposeNow = false;

                lock (sync)
                {
                    if (active)
                        registration = created;
                    else
                        disposeNow = true;
                }

                if (disposeNow)
                    disposeRegistration(created);
            });

            instance.OnTearDown(cleanup);

            JsObject handle = Context.CreateObject();

            Context.AddFunction(handle, "show", (_, _) =>
            {
                schedule(overlay.Show);
                return JsValue.Undefined;
            });

            Context.AddFunction(handle, "hide", (_, _) =>
            {
                schedule(overlay.Hide);
                return JsValue.Undefined;
            });

            Context.AddFunction(handle, "toggle", (_, _) =>
            {
                schedule(overlay.ToggleVisibility);
                return JsValue.Undefined;
            });

            Context.AddFunction(handle, "addLabel", (_, args) =>
            {
                var label = new OsuSpriteText
                {
                    Text = toText(args, 0),
                    Colour = Colour4.White,
                };

                schedule(() => overlay.AddContent(label));

                JsObject labelHandle = Context.CreateObject();

                Context.AddFunction(labelHandle, "setText", (_, labelArgs) =>
                {
                    string text = toText(labelArgs, 0);
                    schedule(() => label.Text = text);
                    return JsValue.Undefined;
                });

                return labelHandle;
            });

            Context.AddFunction(handle, "addButton", (_, args) =>
            {
                JsValue callback = args.Length >= 2 ? args[1] : JsValue.Undefined;

                if (!callback.IsUndefined() && !callback.IsNull() && !callback.IsCallable())
                    throw new ArgumentException("button callback must be a function");

                var button = new BasicButton
                {
                    Text = toText(args, 0),
                    Size = new Vector2(180, 36),
                };

                if (callback.IsCallable())
                {
                    button.Action = () => invokeCallback(instance, runner, engine, callback);
                }

                schedule(() => overlay.AddContent(button));

                return JsValue.Undefined;
            });

            return handle;
        }

        /// <summary>Registers a toolbar button owned by the current script.</summary>
        [ScriptApi(Target = "ui")]
        public JsValue ToolbarButton(string id, string label, JsValue callback, JsValue? options = null)
        {
            var toolbar = Context.Plugin.Toolbar;
            if (toolbar == null)
                return JsValue.Undefined;

            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("toolbar button id must be a non-empty string");

            if (string.IsNullOrWhiteSpace(label))
                throw new ArgumentException("toolbar button label must be a non-empty string");

            if (!callback.IsCallable())
                throw new ArgumentException("toolbar button callback must be a function");

            if (options != null && !options.IsUndefined() && !options.IsNull() && !options.IsObject())
                throw new ArgumentException("toolbar button options must be an object");

            var instance = Context.Instance;
            var engine = Context.Engine;
            var text = new Bindable<string>(label);
            JsValue groupValue = options?.IsObject() == true ? options.AsObject().Get("group") : JsValue.Undefined;
            string groupName;

            if (groupValue.IsUndefined() || groupValue.IsNull())
                groupName = "End";
            else if (groupValue.IsString())
                groupName = groupValue.AsString();
            else
                throw new ArgumentException("toolbar button group must be a string");

            var group = readGroup(groupName);
            JsValue indexValue = options?.IsObject() == true ? options.AsObject().Get("index") : JsValue.Undefined;
            int? defaultIndex;

            if (indexValue.IsUndefined() || indexValue.IsNull())
                defaultIndex = null;
            else if (indexValue.IsNumber() && double.IsFinite(indexValue.AsNumber()))
                defaultIndex = Math.Max(0, (int)indexValue.AsNumber());
            else
                throw new ArgumentException("toolbar button index must be a finite number");
            string widgetId = $"script:{instance.Definition.FileName ?? $"session:{instance.StartedAt.Ticks}"}:{id}";
            bool active = true;
            var registration = toolbar.RegisterWidget(new ToolbarWidgetDefinition(widgetId, label, group, layout =>
            {
                var button = new BasicButton
                {
                    Size = buttonSize(layout),
                    Text = text.Value,
                    Action = () =>
                    {
                        if (!active)
                            return;

                        invokeCallback(instance, Context.Runner, engine, callback);
                    },
                };
                text.BindValueChanged(change => button.Text = change.NewValue);
                return button;
            }, (drawable, layout) => drawable.Size = buttonSize(layout))
            {
                DefaultIndex = defaultIndex,
            });

            instance.ToolbarButtonCount++;

            void dispose()
            {
                if (!active)
                    return;

                active = false;
                instance.ToolbarButtonCount--;

                try
                {
                    registration.Dispose();
                }
                catch (Exception e)
                {
                    instance.ReportCleanupError("toolbar button", e);
                }
            }

            instance.OnTearDown(dispose);

            JsObject handle = Context.CreateObject();
            Context.AddFunction(handle, "setLabel", (_, args) =>
            {
                if (active)
                    text.Value = toText(args, 0);
                return JsValue.Undefined;
            });
            Context.AddFunction(handle, "move", (_, args) =>
            {
                if (!active)
                    return JsValue.Undefined;

                if (args.Length < 2 || !args[1].IsNumber() || !double.IsFinite(args[1].AsNumber()))
                    throw new ArgumentException("index must be a finite number");

                toolbar.Move(widgetId, readGroup(toText(args, 0)), (int)args[1].AsNumber());
                return JsValue.Undefined;
            });
            Context.AddFunction(handle, "setVisible", (_, args) =>
            {
                if (!active)
                    return JsValue.Undefined;

                if (args.Length < 1 || !args[0].IsBoolean())
                    throw new ArgumentException("visible must be a boolean");

                toolbar.SetVisible(widgetId, args[0].AsBoolean());
                return JsValue.Undefined;
            });
            Context.AddFunction(handle, "dispose", (_, _) =>
            {
                dispose();
                return JsValue.Undefined;
            });
            return handle;
        }

        private static void invokeCallback(ScriptInstance instance, ScriptRunner runner, Engine engine, JsValue callback)
        {
            if (instance.State != ScriptExecutionState.Running || instance.StopToken.IsCancellationRequested)
                return;

            instance.EnterExecution();

            try
            {
                engine.Invoke(callback);
                engine.Advanced.ProcessTasks();
            }
            catch (Exception e)
            {
                runner.ReportError(instance, e);
            }
            finally
            {
                instance.ExitExecution();
            }
        }

        private static ToolbarGroup readGroup(string value)
            => Enum.TryParse(value, true, out ToolbarGroup group) && Enum.IsDefined(group) ? group : ToolbarGroup.End;

        private static Vector2 buttonSize(ToolbarLayoutContext context)
            => context.Orientation == ToolbarOrientation.Vertical ? new Vector2(40, 40) : new Vector2(100, 40);

        private static string toText(JsValue[] args, int index)
            => index < args.Length && !args[index].IsUndefined() && !args[index].IsNull() ? args[index].ToString() : string.Empty;
    }
}
