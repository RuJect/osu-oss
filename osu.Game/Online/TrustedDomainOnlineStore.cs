// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.IO.Stores;
using osu.Framework.Logging;

namespace osu.Game.Online
{
    public sealed class TrustedDomainOnlineStore : OnlineStore
    {
        private readonly Func<IEnumerable<string>>? additionalHosts;

        /// <param name="additionalHosts">
        /// Supplies extra host names which may serve online assets (for example the active
        /// custom server). Evaluated on every lookup so server switches are reflected.
        /// </param>
        public TrustedDomainOnlineStore(Func<IEnumerable<string>>? additionalHosts = null)
        {
            this.additionalHosts = additionalHosts;
        }

        protected override string GetLookupUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || !isTrustedHost(uri.Host))
            {
                Logger.Log($@"Blocking resource lookup from external website: {url}", LoggingTarget.Network, LogLevel.Important);
                return string.Empty;
            }

            return url;
        }

        private bool isTrustedHost(string host)
        {
            if (host.EndsWith(@".ppy.sh", StringComparison.OrdinalIgnoreCase) || host.Equals(@"ppy.sh", StringComparison.OrdinalIgnoreCase))
                return true;

            if (additionalHosts == null)
                return false;

            try
            {
                return additionalHosts().Any(trusted =>
                    !string.IsNullOrEmpty(trusted) &&
                    (host.Equals(trusted, StringComparison.OrdinalIgnoreCase) || host.EndsWith($".{trusted}", StringComparison.OrdinalIgnoreCase)));
            }
            catch
            {
                return false;
            }
        }
    }
}
