// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using osu.Game.API.Plugins;

namespace osu.Game.Testing
{
    /// <summary>
    /// Creates isolated plugin storage and log directories for a test.
    /// </summary>
    public sealed class PluginTestFixture : IDisposable
    {
        public TemporarySpecialStorage Storage { get; } = new TemporarySpecialStorage("plugin-storage");

        public TemporarySpecialStorage LogsStorage { get; } = new TemporarySpecialStorage("plugin-logs");

        public string RootPath => Storage.RootPath;

        public PluginLogger CreateLogger(string pluginId) => new PluginLogger(pluginId, LogsStorage);

        public string CreatePluginDirectory(string pluginId)
        {
            string path = Path.Combine(RootPath, pluginId);
            Directory.CreateDirectory(path);
            return path;
        }

        public void Dispose()
        {
            LogsStorage.Dispose();
            Storage.Dispose();
        }
    }
}
