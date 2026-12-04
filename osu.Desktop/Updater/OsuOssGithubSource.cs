// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Velopack.Sources;

namespace osu.Desktop.Updater
{
    internal sealed class OsuOssGithubSource : GithubSource
    {
        private const int page_size = 100;
        private const int feed_release_count = 10;

        public OsuOssGithubSource(bool includePrereleases, IFileDownloader? downloader = null)
            : base("https://github.com/RuJect/osu-oss", null, includePrereleases, downloader)
        {
        }

        protected override async Task<GithubRelease[]> GetReleases(bool includePrereleases)
        {
            if (includePrereleases)
                return await base.GetReleases(true).ConfigureAwait(false);

            // GitHub paginates before filtering prereleases. Nightly builds can fill
            // several pages even when a stable release is still available.
            for (int page = 1; ; page++)
            {
                var releasesUri = new Uri(GetApiBaseUrl(RepoUri), $"repos{RepoUri.AbsolutePath}/releases?per_page={page_size}&page={page}");
                string json = await Downloader.DownloadString(releasesUri.ToString(), GetRequestHeaders("application/vnd.github+json")).ConfigureAwait(false);
                var releases = JsonSerializer.Deserialize<GithubRelease[]>(json) ?? Array.Empty<GithubRelease>();
                var stable = releases.Where(release => !release.Prerelease)
                                     .OrderByDescending(release => release.PublishedAt)
                                     .Take(feed_release_count)
                                     .ToArray();

                if (stable.Length > 0 || releases.Length < page_size)
                    return stable;
            }
        }
    }
}
