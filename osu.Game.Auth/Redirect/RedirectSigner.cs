// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Auth.Redirect.Provisioning;
using osu.Game.Auth.Signing;
using osu.Game.IO;

namespace osu.Game.Auth.Redirect
{
    /// <summary>
    /// Loads the proprietary managed auth module from the official file cache and installs its
    /// request signing. Requires the measurement redirect to be active and the official files
    /// to be present.
    /// </summary>
    internal sealed class RedirectSigner : AuthSigner
    {
        private readonly Action<string> log;

        private readonly IAuthProvisioningHandle? provisioner;
        private readonly IDisposable? transplant;

        public RedirectSigner(GameHost host, OsuGameBase game)
            : this(
                host,
                game,
                () => createCache(host, game),
                cache => new AuthBlobProvisioner(host, game, (OfficialFileCache)cache),
                NativeEnvironment.Default,
                () => new RedirectShim(),
                (h, g, directory) => new TransplantSigner(h, g, directory))
        {
        }

        internal RedirectSigner(
            GameHost host,
            OsuGameBase game,
            Func<IOfficialAuthCache> cacheFactory,
            Func<IOfficialAuthCache, IAuthProvisioningHandle> provisionerFactory,
            INativeEnvironmentWriter environmentWriter,
            Func<IRedirectShim> shimFactory,
            Func<GameHost, OsuGameBase, string, IDisposable?> transplantFactory,
            Action<string>? log = null)
        {
            this.log = log ?? (message => Logger.GetLogger("auth").Add(message));

            IOfficialAuthCache files;

            try
            {
                files = cacheFactory();
            }
            catch (Exception e)
            {
                this.log($"Could not resolve auth storage ({AuthLog.FormatException(e)}); signing disabled.");
                return;
            }

            provisioner = provisionerFactory(files);

            if (!files.IsReady)
            {
                this.log($"Official auth files for {files.ReleaseTag} are missing; signing is disabled until they are downloaded. Fetching in the background...");
                provisioner.StartAutomaticDownload();
                return;
            }

            try
            {
                environmentWriter.Set(OfficialFileCache.DIR_ENV, files.Directory);

                if (!shimFactory().EnsureActive())
                {
                    this.log("Auth measurement redirect shim is not active; signing disabled.");
                    return;
                }

                transplant = transplantFactory(host, game, files.Directory);
                this.log("Using transplanted (proprietary) auth signing.");
            }
            catch (Exception e)
            {
                this.log($"Managed auth transplant failed ({AuthLog.FormatException(e)}); signing disabled.");
            }
        }

        private static IOfficialAuthCache createCache(GameHost host, OsuGameBase game)
        {
            Storage storage = game.SpecialStorageRoot ?? host.GetStorage(SpecialStorage.GetDefaultRootPath());
            return new OfficialFileCache(storage, game.Version, game.Version.Contains("tachyon", StringComparison.Ordinal));
        }

        protected override void DisposeCore()
        {
            try
            {
                transplant?.Dispose();
            }
            finally
            {
                provisioner?.Dispose();
            }
        }
    }
}
