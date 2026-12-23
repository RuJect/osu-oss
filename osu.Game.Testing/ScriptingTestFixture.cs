// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Services;

namespace osu.Game.Testing
{
    /// <summary>
    /// Creates isolated storage roots for scripting tests.
    /// </summary>
    public sealed class ScriptingTestFixture : IDisposable
    {
        public TemporarySpecialStorage ScriptsRoot { get; } = new TemporarySpecialStorage("scripting-scripts");

        public TemporarySpecialStorage DataRoot { get; } = new TemporarySpecialStorage("scripting-data");

        public TemporarySpecialStorage LogsStorage { get; } = new TemporarySpecialStorage("scripting-logs");

        public OutputLog Output { get; } = new OutputLog();

        public PluginLogger CreateLogger(string pluginId) => new PluginLogger(pluginId, LogsStorage);

        public ScriptStorage CreateScriptStorage() => new ScriptStorage(ScriptsRoot);

        public void Dispose()
        {
            LogsStorage.Dispose();
            DataRoot.Dispose();
            ScriptsRoot.Dispose();
        }
    }
}
