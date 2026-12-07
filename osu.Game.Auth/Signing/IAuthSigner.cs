// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Auth.Signing
{
    /// <summary>
    /// A signing implementation installed by the auth module. Disposing it must restore the
    /// no-op signing delegates so a stale signer cannot survive unloading.
    /// </summary>
    internal interface IAuthSigner : IDisposable
    {
    }
}
