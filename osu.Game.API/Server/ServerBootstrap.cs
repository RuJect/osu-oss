// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.IO;
using osu.Game.Online.Server;

namespace osu.Game.API.Server
{
    /// <summary>
    /// Startup helpers used before the game component is created (e.g. to decide whether the
    /// proprietary auth module should be preloaded).
    /// </summary>
    public static class ServerBootstrap
    {
        private static readonly Logger logger = Logger.GetLogger("servers");

        /// <summary>
        /// Resolves the server the user selected, using the same configuration and profile store
        /// as the running game.
        /// </summary>
        public static IServer ResolveSelectedServer(Storage specialStorage)
        {
            ArgumentNullException.ThrowIfNull(specialStorage);

            using (var config = new SpecialConfigManager(specialStorage))
                return resolveSelectedServer(specialStorage, config);
        }

        /// <summary>
        /// Whether the current session should start in Integrity Mode, either because the selected
        /// server requires it or because the user enabled it manually.
        /// </summary>
        /// <remarks>
        /// Fails closed: if the configuration or server profile cannot be read, Integrity Mode is
        /// assumed to be required rather than silently allowing plugins and scripting.
        /// </remarks>
        public static bool RequiresIntegrityMode(Storage specialStorage)
        {
            ArgumentNullException.ThrowIfNull(specialStorage);

            try
            {
                using (var config = new SpecialConfigManager(specialStorage))
                {
                    if (config.Get<bool>(SpecialSetting.IntegrityMode))
                        return true;

                    return resolveSelectedServer(specialStorage, config).Capabilities.RequiresIntegrityMode;
                }
            }
            catch (Exception e)
            {
                logger.Add($"Could not determine whether Integrity Mode is required ({e.Message}); assuming required.", LogLevel.Important);
                return true;
            }
        }

        private static IServer resolveSelectedServer(Storage specialStorage, SpecialConfigManager config)
        {
            var profileStore = new JsonServerProfileStore(specialStorage.GetStorageForDirectory(SpecialStorage.SERVERS_FOLDER));
            var registry = ServerRegistry.CreateDefault(profileStore);
            string selectedId = config.Get<string>(SpecialSetting.SelectedServerId);

            return registry.GetServer(selectedId)
                   ?? registry.GetServer(registry.DefaultServerId)
                   ?? throw new InvalidOperationException("The default server is not registered.");
        }

        /// <summary>
        /// Whether the currently selected server requires the proprietary osu! auth module.
        /// Falls back to <c>true</c> if the selection cannot be resolved, preserving the previous
        /// behaviour for unknown configurations.
        /// </summary>
        public static bool RequiresOfficialAuth(Storage specialStorage)
        {
            try
            {
                return ResolveSelectedServer(specialStorage).Capabilities.RequiresOfficialAuth;
            }
            catch (Exception e)
            {
                logger.Add($"Could not resolve the selected server ({e.Message}); assuming official auth.", LogLevel.Important);
                return true;
            }
        }
    }
}
