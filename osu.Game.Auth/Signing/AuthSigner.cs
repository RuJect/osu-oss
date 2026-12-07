// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Online;
using osu.Game.Online.API;

namespace osu.Game.Auth.Signing
{
    /// <summary>
    /// Base class for signers. Restores the process-wide signing delegates on disposal.
    /// </summary>
    internal abstract class AuthSigner : IAuthSigner
    {
        private bool disposed;

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            DisposeCore();
            resetSigningDelegates();
        }

        protected virtual void DisposeCore()
        {
        }

        private void resetSigningDelegates()
        {
            APIRequest.Sign = delegate
            {
            };

            HubClientConnector.Sign = delegate
            {
            };
        }
    }
}
