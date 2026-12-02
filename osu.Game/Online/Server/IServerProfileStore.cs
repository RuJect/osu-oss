// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;

namespace osu.Game.Online.Server
{
    /// <summary>
    /// Loads and saves user-supplied <see cref="ServerProfile"/> definitions.
    /// </summary>
    public interface IServerProfileStore
    {
        /// <summary>
        /// Loads all configured server profiles. Returns an empty list when the file does not exist.
        /// </summary>
        IReadOnlyList<ServerProfile> Load();

        /// <summary>
        /// Persists the supplied profiles.
        /// </summary>
        void Save(IReadOnlyList<ServerProfile> profiles);
    }
}
