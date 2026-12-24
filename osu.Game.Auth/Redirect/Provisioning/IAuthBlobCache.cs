// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace osu.Game.Auth.Redirect.Provisioning
{
    internal interface IAuthBlobCache
    {
        bool IsReady { get; }

        bool Clear();

        Task DownloadAsync(IProgress<double>? progress, CancellationToken token);
    }

    /// <summary>Cache metadata needed by the redirect signer before enabling signing.</summary>
    internal interface IOfficialAuthCache : IAuthBlobCache
    {
        string Directory { get; }

        string ReleaseTag { get; }
    }
}
