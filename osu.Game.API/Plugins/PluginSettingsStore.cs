// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Text.Json;
using osu.Framework.Platform;
using osu.Game.API.Services;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Persists whether each plugin is enabled. Missing entries default to enabled so updating
    /// to this system does not silently disable existing plugins.
    /// </summary>
    internal sealed class PluginSettingsStore
    {
        private const string settings_file = "plugins.json";

        private static readonly JsonSerializerOptions options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            WriteIndented = true,
        };

        private readonly FileStore storage;
        private readonly PluginLogger logger;
        private readonly object stateLock = new object();
        private readonly Dictionary<string, bool> enabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public PluginSettingsStore(Storage storage, PluginLogger logger)
        {
            this.storage = new FileStore(storage);
            this.logger = logger;

            load();
        }

        public bool IsEnabled(string id)
        {
            lock (stateLock)
                return !enabled.TryGetValue(id, out bool value) || value;
        }

        public void SetEnabled(string id, bool value)
        {
            lock (stateLock)
            {
                if (enabled.TryGetValue(id, out bool current) && current == value)
                    return;

                enabled[id] = value;
                save();
            }
        }

        private void load()
        {
            if (!storage.Exists(settings_file))
                return;

            try
            {
                string? json = storage.Read(settings_file);

                if (string.IsNullOrWhiteSpace(json))
                    return;

                var document = JsonSerializer.Deserialize<SettingsDocument>(json, options);

                if (document?.Enabled == null)
                    return;

                foreach (var pair in document.Enabled)
                    enabled[pair.Key] = pair.Value;
            }
            catch (Exception e)
            {
                logger.Error($"failed to load plugin settings: {e.Message}");
            }
        }

        private void save()
        {
            try
            {
                var document = new SettingsDocument
                {
                    Enabled = new Dictionary<string, bool>(enabled, StringComparer.OrdinalIgnoreCase),
                };

                storage.Write(settings_file, JsonSerializer.Serialize(document, options));
            }
            catch (Exception e)
            {
                logger.Error($"failed to save plugin settings: {e.Message}");
            }
        }

        private sealed class SettingsDocument
        {
            public int Version { get; set; } = 1;

            public Dictionary<string, bool>? Enabled { get; set; } = new Dictionary<string, bool>();
        }
    }
}
