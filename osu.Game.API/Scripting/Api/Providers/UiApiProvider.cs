// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Jint;
using Jint.Native;
using osu.Framework.Graphics;
using osu.Framework.Bindables;
using osu.Game.Overlays.Toolbar;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Platform;
using osu.Game.Graphics.Sprites;
using osuTK;
using osu.Game.API.Services;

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
            OutputLog output = Context.Plugin.Services.Output;

            if (host == null || game == null)
                return JsValue.Undefined;

            var overlay = new ScriptOverlay(title ?? "Script");
            IDisposable? registration = null;

            void schedule(Action action) => host.UpdateThread.Scheduler.Add(action);

            schedule(() =>
            {
                if (game.IsLoaded)
                    registration = game.RegisterExternalOverlay(overlay);
            });

            instance.OnTearDown(() => schedule(() => registration?.Dispose()));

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

                var button = new BasicButton
                {
                    Text = toText(args, 0),
                    Size = new Vector2(180, 36),
                };

                if (callback.IsCallable())
                {
                    button.Action = () =>
                    {
                        try
                        {
                            engine.Invoke(callback);
                            engine.Advanced.ProcessTasks();
                        }
                        catch (Exception e)
                        {
                            output.Log(OutputLevel.Error, instance.Name, e.Message);
                        }
                    };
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
            if (toolbar == null || string.IsNullOrWhiteSpace(id) || !callback.IsCallable())
                return JsValue.Undefined;

            var instance = Context.Instance;
            var engine = Context.Engine;
            var output = Context.Plugin.Services.Output;
            var text = new Bindable<string>(label);
            var group = readGroup(options?.IsObject() == true ? options.AsObject().Get("group").ToString() : "End");
            int? defaultIndex = options?.IsObject() == true && options.AsObject().Get("index") is { } index && index.IsNumber()
                ? Math.Max(0, (int)index.AsNumber())
                : null;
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

                        try
                        {
                            engine.Invoke(callback);
                            engine.Advanced.ProcessTasks();
                        }
                        catch (Exception e)
                        {
                            output.Log(OutputLevel.Error, instance.Name, e.Message);
                        }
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
                registration.Dispose();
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
                if (active && args.Length >= 2 && args[1].IsNumber())
                    toolbar.Move(widgetId, readGroup(toText(args, 0)), (int)args[1].AsNumber());
                return JsValue.Undefined;
            });
            Context.AddFunction(handle, "setVisible", (_, args) =>
            {
                if (active && args.Length > 0 && args[0].IsBoolean())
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

        private static ToolbarGroup readGroup(string value)
            => Enum.TryParse(value, true, out ToolbarGroup group) && Enum.IsDefined(group) ? group : ToolbarGroup.End;

        private static Vector2 buttonSize(ToolbarLayoutContext context)
            => context.Orientation == ToolbarOrientation.Vertical ? new Vector2(40, 40) : new Vector2(100, 40);

        private static string toText(JsValue[] args, int index)
            => index < args.Length && !args[index].IsUndefined() && !args[index].IsNull() ? args[index].ToString() : string.Empty;
    }
}
