// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Platform;
using osu.Game.Auth.Android;
using osu.Game.Auth.Redirect;
using osu.Game.Auth.Signing;
using osu.Game.Configuration;

namespace osu.Game.Auth
{
    /// <summary>
    /// Entry point of the auth module. Selects the signing implementation and installs it for
    /// the lifetime of the game.
    /// </summary>
    public sealed class AuthLoader : IDisposable
    {
        private readonly IAuthSigner? signer;

        public AuthLoader(AuthMode mode, GameHost host, OsuGameBase game)
        {
            signer = mode switch
            {
                AuthMode.Off => null,
                AuthMode.Android => new AndroidSigner(game.Version),
                AuthMode.Redirect => new RedirectSigner(host, game),
                _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
            };
        }

        public void Dispose() => signer?.Dispose();
    }
}
