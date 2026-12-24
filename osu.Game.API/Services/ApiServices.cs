// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Input;
using osu.Framework.Platform;
using osu.Game.API.Plugins;
using osu.Game.Graphics.Cursor;
using osu.Game.Online.Server;

namespace osu.Game.API.Services
{
    /// <summary>
    /// Bundle of cross-cutting game services scoped to a single plugin. Holds no scripting (Jint) types so it
    /// can be consumed by either runtime; the scripting subsystem reuses the same instance through
    /// <c>ScriptServices</c>. Every capability is gated by the plugin's manifest permissions; unavailable
    /// services are exposed as <c>null</c> or as operations that have no effect.
    /// </summary>
    public class ApiServices
    {
        private readonly PluginManifest.PluginPermissions permissions;
        private readonly OsuGame? rawGame;
        private readonly GameHost? rawHost;
        private readonly InputManagerProvider inputProvider;
        private readonly CursorTrailService? rawCursorTrails;

        internal PluginManifest.PluginPermissions Permissions => permissions;

        internal InputManagerProvider InputProvider => inputProvider;

        internal OsuGame? RawGame => rawGame;

        internal GameHost? RawHost => rawHost;

        internal CursorTrailService? RawCursorTrails => rawCursorTrails;

        /// <summary>The game, or <c>null</c> without the "services" permission.</summary>
        public OsuGame? Game => permissions.CanUseServices ? rawGame : null;

        /// <summary>The game host, or <c>null</c> without the "services" permission.</summary>
        public GameHost? Host => permissions.CanUseServices ? rawHost : null;

        public string Version => rawGame?.Version ?? string.Empty;

        public OutputLog Output { get; }

        /// <summary>Storage scoped to this plugin's data directory, or <c>null</c> without the "data" permission.</summary>
        public StorageService? Storage { get; }

        /// <summary>Alias for <see cref="Storage"/>.</summary>
        public StorageService? Data => Storage;

        /// <summary>Read-only access to this plugin's resources directory.</summary>
        public ResourceStore? Resources { get; }

        /// <summary>The global music controller, or <c>null</c> without the "music" permission.</summary>
        public MusicService? Music { get; }

        /// <summary>The global osu! settings config, or <c>null</c> without the "config" permission.</summary>
        public ConfigService? Config { get; }

        /// <summary>The notification overlay, or <c>null</c> without the "notifications" permission.</summary>
        public NotificationService? Notifications { get; }

        /// <summary>The game's root input manager if resolved, or <c>null</c> without the "input" permission.</summary>
        public InputManager? InputManager => permissions.CanUseInput ? inputProvider.Value : null;

        /// <summary>The registry of all servers available at runtime, or <c>null</c> without the "servers" permission.
        /// Plugins and scripts can register custom servers here; they are never persisted to the user's configuration
        /// file. Built-in server ids and endpoints cannot be registered or removed.</summary>
        public IServerRegistry? Servers { get; }

        /// <summary>Plugin-scoped cursor trail effect registration, or <c>null</c> without the "cursorTrails" permission.</summary>
        internal CursorTrailService? CursorTrails => permissions.CanUseCursorTrails ? rawCursorTrails : null;

        public ApiServices(PluginManifest.PluginPermissions permissions, OsuGame? game, GameHost? host, OutputLog output,
                           StorageService? storage = null,
                           MusicService? music = null, ConfigService? config = null,
                           NotificationService? notifications = null, InputManagerProvider? inputManager = null,
                           IServerRegistry? servers = null,
                           ResourceStore? resources = null, CursorTrailService? cursorTrails = null)
        {
            this.permissions = permissions?.Clone() ?? new PluginManifest.PluginPermissions();
            rawGame = game;
            rawHost = host;
            Output = output;
            Storage = this.permissions.CanUseData ? storage : null;
            Music = this.permissions.CanUseMusic ? music : null;
            Config = this.permissions.CanUseConfig ? config : null;
            Notifications = this.permissions.CanUseNotifications ? notifications : null;
            inputProvider = inputManager ?? new InputManagerProvider();
            Servers = this.permissions.CanUseServers ? servers : null;
            Resources = resources;
            rawCursorTrails = cursorTrails;
        }

        /// <summary>
        /// Copies every value from <paramref name="other"/> without creating fresh service wrappers. Used by
        /// script-specific bundles that extend this one.
        /// </summary>
        protected ApiServices(ApiServices other)
        {
            permissions = other.permissions.Clone();
            rawGame = other.rawGame;
            rawHost = other.rawHost;
            Output = other.Output;
            Storage = other.Storage;
            Music = other.Music;
            Config = other.Config;
            Notifications = other.Notifications;
            inputProvider = other.inputProvider;
            Servers = other.Servers;
            Resources = other.Resources;
            rawCursorTrails = other.rawCursorTrails;
        }
    }
}
