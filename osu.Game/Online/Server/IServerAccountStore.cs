// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Online.Server
{
    /// <summary>
    /// Stores credentials per server, keyed by <see cref="IServer.Id"/>.
    /// </summary>
    public interface IServerAccountStore
    {
        /// <summary>
        /// Returns the account for the given server, or <c>null</c> if none is stored.
        /// </summary>
        ServerAccount? Get(string serverId);

        /// <summary>
        /// Creates or replaces the account for <see cref="ServerAccount.ServerId"/>.
        /// </summary>
        void Save(ServerAccount account);

        /// <summary>
        /// Removes the account for the given server.
        /// </summary>
        void Remove(string serverId);
    }
}
