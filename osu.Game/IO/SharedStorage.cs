// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Configuration;

namespace osu.Game.IO
{
    /// <summary>
    /// Resolves the official osu!lazer data directory used by the <c>--shared</c> startup mode.
    /// </summary>
    public static class SharedStorage
    {
        /// <summary>Folder name used by official osu!lazer inside the platform user storage path.</summary>
        public const string OFFICIAL_DATA_FOLDER = "osu";

        /// <summary>
        /// Resolves the effective data path for the current launch, giving an explicit path priority over shared mode.
        /// </summary>
        /// <returns>
        /// <paramref name="explicitDataPath"/> when provided; the official osu!lazer data path when
        /// <paramref name="sharedData"/> is <see langword="true"/>; otherwise <see langword="null"/>.
        /// </returns>
        public static string? ResolveDataPath(string? explicitDataPath, bool sharedData, IEnumerable<string> userStoragePaths, Func<string, Storage> getStorage)
        {
            if (!string.IsNullOrEmpty(explicitDataPath))
                return explicitDataPath;

            return sharedData ? ResolveOfficialDataPath(userStoragePaths, getStorage) : null;
        }

        /// <summary>
        /// Resolves the effective data path for the current launch using the framework host's user storage paths.
        /// </summary>
        public static string? ResolveDataPath(string? explicitDataPath, bool sharedData, GameHost host)
            => ResolveDataPath(explicitDataPath, sharedData, host.UserStoragePaths, host.GetStorage);

        /// <summary>
        /// Resolves the data directory used by official osu!lazer on this platform, respecting its <c>storage.ini</c>.
        /// Uses <see cref="GameHost.UserStoragePaths"/> so platform-specific roots (such as <c>%APPDATA%</c> on Windows) match osu!lazer.
        /// </summary>
        public static string ResolveOfficialDataPath(IEnumerable<string> userStoragePaths, Func<string, Storage> getStorage)
        {
            string[] paths = userStoragePaths.Where(path => !string.IsNullOrWhiteSpace(path)).ToArray();

            if (paths.Length == 0)
                throw new InvalidOperationException("No user storage paths are available.");

            string defaultDataPath = Path.Combine(paths[0], OFFICIAL_DATA_FOLDER);

            // Match GameHost.GetDefaultGameStorage(): prefer an existing official installation.
            foreach (string userStoragePath in paths)
            {
                if (getStorage(userStoragePath).ExistsDirectory(OFFICIAL_DATA_FOLDER))
                {
                    defaultDataPath = Path.Combine(userStoragePath, OFFICIAL_DATA_FOLDER);
                    break;
                }
            }

            string? configuredPath = readConfiguredPath(getStorage(defaultDataPath));

            return string.IsNullOrWhiteSpace(configuredPath) ? defaultDataPath : configuredPath;
        }

        private static string? readConfiguredPath(Storage officialDefaultStorage)
        {
            try
            {
                using var config = new StorageConfigManager(officialDefaultStorage);
                return config.Get<string>(StorageConfig.FullPath);
            }
            catch (Exception e)
            {
                Logger.Log($@"Could not read official osu! storage configuration ({e.Message}); using the default data path.", LoggingTarget.Runtime, LogLevel.Important);
                return null;
            }
        }
    }
}
