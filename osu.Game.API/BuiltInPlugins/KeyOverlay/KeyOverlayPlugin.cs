// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Game.API.Plugins;
using osu.Game.API.Services;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.API.BuiltInPlugins.KeyOverlay
{
    internal sealed class KeyOverlayPlugin : PluginBase
    {
        private readonly KeyOverlayModel model = new KeyOverlayModel();

        public KeyOverlayPlugin() { }

        public override void Load(PluginContext context)
        {
            var config = context.CreateConfig<KeyOverlaySetting>(KeyOverlaySettings.SetDefaults);
            var overlay = new KeyOverlayDrawable();

            context.Hud.Register(overlay);
            context.Settings.Register(() => new KeyOverlaySettingsView(config));
            context.Input.Subscribe(change =>
            {
                if (shouldSuppress(context))
                {
                    model.Clear();
                    return;
                }

                model.Observe(change, context.Scheduler.Elapsed,
                    config.Get<bool>(KeyOverlaySetting.LogPress), config.Get<bool>(KeyOverlaySetting.LogRelease),
                    config.Get<bool>(KeyOverlaySetting.ShowMouse), config.Get<bool>(KeyOverlaySetting.ShowSpecial),
                    config.Get<bool>(KeyOverlaySetting.DeduplicateFastPairs) ? config.Get<int>(KeyOverlaySetting.DeduplicationWindow) : 0);
            });

            context.Scheduler.AddUpdateHandler(() =>
            {
                if (shouldSuppress(context))
                    model.Clear();

                overlay.Refresh(model, config, context.Scheduler.Elapsed);
            });
        }

        public override void Unload() => model.Clear();

        private static bool shouldSuppress(PluginContext context)
        {
            if (!context.Services.Host.IsActive.Value)
                return true;

            return IsPasswordField(context.Services.InputManager?.FocusedDrawable);
        }

        internal static bool IsPasswordField(Drawable? focused)
        {
            if (focused is TextBox textBox && textBox.InputProperties.Type is TextInputType.Password or TextInputType.NumericalPassword)
                return true;

            while (focused != null)
            {
                if (focused is OsuPasswordTextBox or FormPasswordTextBox)
                    return true;

                focused = focused.Parent;
            }

            return false;
        }
    }
}
