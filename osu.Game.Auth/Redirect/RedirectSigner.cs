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
        private readonly Logger logger = Logger.GetLogger("auth");

        private readonly AuthBlobProvisioner? provisioner;
        private readonly TransplantSigner? transplant;

        public RedirectSigner(GameHost host, OsuGameBase game)
        {
            OfficialFileCache files;

            try
            {
                Storage storage = game.SpecialStorageRoot ?? host.GetStorage(SpecialStorage.GetDefaultRootPath());
                files = new OfficialFileCache(storage, game.Version, game.Version.Contains("tachyon", StringComparison.Ordinal));
            }
            catch (Exception e)
            {
                logger.Add($"Could not resolve auth storage ({AuthLog.FormatException(e)}); signing disabled.");
                return;
            }

            provisioner = new AuthBlobProvisioner(host, game, files);

            if (!files.IsReady)
            {
                logger.Add($"Official auth files for {files.ReleaseTag} are missing; signing is disabled until they are downloaded. Fetching in the background...");
                provisioner.StartAutomaticDownload();
                return;
            }

            try
            {
                NativeEnvironment.Set(OfficialFileCache.DIR_ENV, files.Directory);

                if (!new RedirectShim().EnsureActive())
                {
                    logger.Add("Auth measurement redirect shim is not active; signing disabled.");
                    return;
                }

                transplant = new TransplantSigner(host, game, files.Directory);
                logger.Add("Using transplanted (proprietary) auth signing.");
            }
            catch (Exception e)
            {
                logger.Add($"Managed auth transplant failed ({AuthLog.FormatException(e)}); signing disabled.");
            }
        }

        protected override void DisposeCore()
        {
            transplant?.Dispose();
            provisioner?.Dispose();
        }
    }
}
