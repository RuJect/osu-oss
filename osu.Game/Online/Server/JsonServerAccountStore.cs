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
    /// JSON-backed <see cref="IServerAccountStore"/>, stored at <c>accounts.json</c> in the
    /// supplied storage (normally <c>osu-oss/servers</c>).
    /// </summary>
    /// <remarks>
    /// On Unix-like systems the file is restricted to the current user (mode <c>600</c>).
    /// Passwords are currently stored in plaintext; encryption is deferred to a future version.
    /// </remarks>
    public sealed class JsonServerAccountStore : IServerAccountStore
    {
        public const string FILENAME = "accounts.json";

        private static readonly Logger logger = Logger.GetLogger("servers");

        private readonly Storage storage;
        private readonly Dictionary<string, ServerAccount> accounts = new Dictionary<string, ServerAccount>(StringComparer.OrdinalIgnoreCase);
        private readonly object sync = new object();

        public JsonServerAccountStore(Storage storage)
        {
            this.storage = storage;
            load();
        }

        public ServerAccount? Get(string serverId)
        {
            if (string.IsNullOrEmpty(serverId))
                return null;

            lock (sync)
                return accounts.TryGetValue(serverId, out ServerAccount? account) ? account : null;
        }

        public void Save(ServerAccount account)
        {
            ArgumentNullException.ThrowIfNull(account);

            if (string.IsNullOrEmpty(account.ServerId))
                throw new ArgumentException("Account must have a server id.", nameof(account));

            lock (sync)
            {
                accounts[account.ServerId] = account;
                write();
            }
        }

        public void Remove(string serverId)
        {
            if (string.IsNullOrEmpty(serverId))
                return;

            lock (sync)
            {
                if (accounts.Remove(serverId))
                    write();
            }
        }

        private void load()
        {
            if (!storage.Exists(FILENAME))
                return;

            try
            {
                using (var stream = storage.GetStream(FILENAME))
                using (var reader = new StreamReader(stream))
                {
                    string text = reader.ReadToEnd();

                    if (string.IsNullOrWhiteSpace(text))
                        return;

                    JToken root = JToken.Parse(text);
                    JToken? accountsToken = root is JArray ? root : root["accounts"];

                    if (accountsToken is not JArray accountsArray)
                        return;

                    List<ServerAccount>? loaded = accountsArray.ToObject<List<ServerAccount>>();

                    if (loaded == null)
                        return;

                    foreach (ServerAccount account in loaded)
                    {
                        if (string.IsNullOrEmpty(account.ServerId))
                            continue;

                        accounts[account.ServerId] = account;
                    }
                }
            }
            catch (Exception e)
            {
                logger.Add($"Could not read {FILENAME}: {e.Message}", LogLevel.Important);
            }
        }

        private void write()
        {
            try
            {
                string path = storage.GetFullPath(FILENAME, true);

                using (var stream = storage.CreateFileSafely(path))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(JsonConvert.SerializeObject(new AccountFile
                    {
                        Version = 1,
                        Accounts = new List<ServerAccount>(accounts.Values),
                    }, Formatting.Indented));
                }

                restrictPermissions(path);
            }
            catch (Exception e)
            {
                logger.Add($"Could not write {FILENAME}: {e.Message}", LogLevel.Important);
            }
        }

        private static void restrictPermissions(string path)
        {
            if (OperatingSystem.IsWindows())
                return;

            try
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch (Exception e)
            {
                logger.Add($"Could not restrict permissions on {FILENAME}: {e.Message}", LogLevel.Verbose);
            }
        }

        private sealed class AccountFile
        {
            [JsonProperty("version")]
            public int Version { get; set; }

            [JsonProperty("accounts")]
            public List<ServerAccount> Accounts { get; set; } = new List<ServerAccount>();
        }
    }
}
