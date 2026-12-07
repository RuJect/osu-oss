// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Online.Auth
{
    /// <summary>
    /// Deletes the cached official authentication files and downloads them again.
    /// Implemented by the auth module and cached as a dependency while the Redirect mode is active.
    /// </summary>
    public interface IAuthBlobProvisioner
    {
        void Redownload();
    }
}
