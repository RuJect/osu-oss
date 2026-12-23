// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.IO;

namespace osu.Game.Testing
{
    /// <summary>
    /// A uniquely named temporary storage for fork test fixtures.
    /// </summary>
    public sealed class TemporarySpecialStorage : TemporaryNativeStorage
    {
        public TemporarySpecialStorage(string? namePrefix = null)
            : base($"{namePrefix ?? "osu-oss-test"}-{Guid.NewGuid():N}")
        {
        }

        // NativeStorage.GetStorageForDirectory uses this constructor to create scoped storage instances.
        public TemporarySpecialStorage(string name, GameHost? host)
            : base(name, host)
        {
        }

        public string RootPath => GetFullPath(string.Empty);

        public SpecialConfigManager CreateConfigManager(bool forkDefaultsEnabled = true) => new SpecialConfigManager(this, forkDefaultsEnabled);

        public Storage GetSpecialRoot() => SpecialStorage.GetRoot(this);

        public Storage GetPluginsStorage() => SpecialStorage.GetPlugins(this);

        public Storage GetScriptsStorage() => SpecialStorage.GetScripts(this);

        public Storage GetThemesStorage() => SpecialStorage.GetRoot(this).GetStorageForDirectory(SpecialStorage.THEMES_FOLDER);

        public Storage GetFontsStorage() => SpecialStorage.GetFonts(this);

        public Storage GetLogsStorage() => SpecialStorage.GetLogs(this);
    }
}
