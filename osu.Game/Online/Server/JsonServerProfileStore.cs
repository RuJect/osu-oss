// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Logging;
using osu.Framework.Platform;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// JSON-backed <see cref="IServerProfileStore"/>, stored at <c>servers.json</c> in the
    /// supplied storage (normally <c>osu-oss/servers</c>).
    /// </summary>
    public sealed class JsonServerProfileStore : IServerProfileStore
    {
        public const string FILENAME = "servers.json";

        private static readonly Logger logger = Logger.GetLogger("servers");

        private readonly Storage storage;

        public JsonServerProfileStore(Storage storage)
        {
            this.storage = storage;
        }

        public IReadOnlyList<ServerProfile> Load()
        {
            if (!storage.Exists(FILENAME))
                return Array.Empty<ServerProfile>();

            try
            {
                using (var stream = storage.GetStream(FILENAME))
                using (var reader = new StreamReader(stream))
                {
                    string text = reader.ReadToEnd();

                    if (string.IsNullOrWhiteSpace(text))
                        return Array.Empty<ServerProfile>();

                    JToken root = JToken.Parse(text);
                    JToken? serversToken = root is JArray ? root : root["servers"];

                    if (serversToken is not JArray serversArray)
                    {
                        logger.Add($"{FILENAME} does not contain a \"servers\" array; ignoring.", LogLevel.Important);
                        return Array.Empty<ServerProfile>();
                    }

                    List<ServerProfile>? profiles = serversArray.ToObject<List<ServerProfile>>();

                    return profiles ?? new List<ServerProfile>();
                }
            }
            catch (Exception e)
            {
                logger.Add($"Could not read {FILENAME}: {e.Message}", LogLevel.Important);
                return Array.Empty<ServerProfile>();
            }
        }

        public void Save(IReadOnlyList<ServerProfile> profiles)
        {
            try
            {
                string path = storage.GetFullPath(FILENAME, true);

                using (var stream = storage.CreateFileSafely(path))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(JsonConvert.SerializeObject(new ServerProfileFile { Servers = profiles }, Formatting.Indented));
                }
            }
            catch (Exception e)
            {
                logger.Add($"Could not write {FILENAME}: {e.Message}", LogLevel.Important);
            }
        }

        private sealed class ServerProfileFile
        {
            [JsonProperty("servers")]
            public IReadOnlyList<ServerProfile> Servers { get; set; } = Array.Empty<ServerProfile>();
        }
    }
}
