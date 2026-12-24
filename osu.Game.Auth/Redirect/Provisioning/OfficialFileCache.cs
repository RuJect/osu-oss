// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.IO.Network;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.IO;

namespace osu.Game.Auth.Redirect.Provisioning
{
    /// <summary>
    /// Manages pristine official copies of the assemblies measured by the native auth
    /// module. Instead of shipping the proprietary blobs, they are fetched at runtime
    /// from the matching release: on Linux from <c>osu.AppImage</c> (a squashfs image
    /// that its own bundled runtime can extract without FUSE or external tooling), on
    /// macOS from the architecture-matching <c>osu.app.*.zip</c> app bundle, and on
    /// Windows from the Squirrel full package.
    /// </summary>
    internal sealed class OfficialFileCache : IOfficialAuthCache
    {
        /// <summary>Environment variable consumed by the measurement redirect shim.</summary>
        public const string DIR_ENV = "AUTH_OFFICIAL_DIR";

        private const string marker_file_name = ".version";
        private const string marker_header = "authblobs-v1";

        /// <summary>
        /// Present when a redownload was requested but the cached files could not be removed
        /// (for example, because the proprietary module still has them open on Windows).
        /// </summary>
        private const string redownload_marker_file_name = ".redownload";

        private const string release_base_url = "https://github.com/ppy/osu/releases/download/";
        private const string appimage_asset_name = "osu.AppImage";

        /// <summary>Path (within the AppImage) of the directory holding the app assemblies.</summary>
        private const string appimage_source_dir = "usr/bin";

        /// <summary>Where the requested path lands after extraction, relative to the working directory.</summary>
        private const string appimage_output_dir = "squashfs-root/usr/bin";

        /// <summary>Release assets bundling the official macOS app, per architecture.</summary>
        private const string macos_asset_apple_silicon = "osu.app.Apple.Silicon.zip";
        private const string macos_asset_intel = "osu.app.Intel.zip";

        /// <summary>Path (within the macOS archive) of the directory holding the app assemblies.</summary>
        private const string macos_source_dir = "osu!.app/Contents/MacOS";

        /// <summary>Path (within the Windows Squirrel package) of the directory holding the app assemblies.</summary>
        private const string windows_source_dir = "lib/app";

        /// <summary>The managed auth module, by its original file name in official release archives.</summary>
        public const string AUTH_MODULE_FILE_NAME = "osu.Game.Auth.dll";

        /// <summary>
        /// The auth module's file name in the cache. Renamed to avoid clashing with this project's
        /// identically-named assembly when loaded into its isolated load context.
        /// </summary>
        public const string AUTH_MODULE_CACHE_NAME = "osu.Game.Auth.transplant.dll";

        /// <summary>The assemblies measured by the native module, by original file name.</summary>
        private static readonly string[] measured_file_names =
        {
            "osu!.dll",
            "osu.Framework.dll",
            "osu.Game.dll",
            "osu.Game.Rulesets.Catch.dll",
            "osu.Game.Rulesets.Mania.dll",
            "osu.Game.Rulesets.Osu.dll",
            "osu.Game.Rulesets.Taiko.dll",
        };

        /// <summary>Every file required before the cache is considered ready.</summary>
        private static readonly string[] cached_file_names = measured_file_names.Append(AUTH_MODULE_CACHE_NAME).ToArray();

        internal static IReadOnlyList<string> CachedFileNames => cached_file_names;

        private readonly Storage directory;
        private readonly SemaphoreSlim download_lock = new SemaphoreSlim(1, 1);
        private readonly Func<string, string, IProgress<double>?, CancellationToken, Task>? prepareOverride;
        private readonly IAuthProcessRunner processRunner;

        public OfficialFileCache(Storage specialStorageRoot, string gameVersion, bool isTachyon)
            : this(specialStorageRoot, gameVersion, isTachyon, null, null)
        {
        }

        internal OfficialFileCache(
            Storage specialStorageRoot,
            string gameVersion,
            bool isTachyon,
            Func<string, string, IProgress<double>?, CancellationToken, Task>? prepareOverride,
            IAuthProcessRunner? processRunner = null)
        {
            this.prepareOverride = prepareOverride;
            this.processRunner = processRunner ?? new DefaultAuthProcessRunner();
            directory = specialStorageRoot.GetStorageForDirectory(SpecialStorage.AUTH_BLOBS_FOLDER);
            Directory = specialStorageRoot.GetFullPath(SpecialStorage.AUTH_BLOBS_FOLDER, true);
            ReleaseTag = $"{normalizeVersion(gameVersion)}-{(isTachyon ? "tachyon" : "lazer")}";
        }

        /// <summary>Absolute path of the cache directory (valid as <see cref="DIR_ENV"/>).</summary>
        public string Directory { get; }

        /// <summary>The GitHub release tag the blobs are sourced from (e.g. <c>2026.1117.0-lazer</c>).</summary>
        public string ReleaseTag { get; }

        public string AppImageUrl => release_base_url + ReleaseTag + "/" + appimage_asset_name;

        /// <summary>The macOS release archive bundling the official app for the current architecture.</summary>
        public string MacosArchiveUrl => release_base_url + ReleaseTag + "/"
                                         + (RuntimeInformation.ProcessArchitecture == Architecture.Arm64
                                             ? macos_asset_apple_silicon
                                             : macos_asset_intel);

        /// <summary>The Windows Squirrel package bundling the official app.</summary>
        public string WindowsPackageUrl => release_base_url + ReleaseTag + "/osulazer-" + ReleaseTag + "-full.nupkg";

        /// <summary>Whether a complete, version-matching set of official files is cached.</summary>
        public bool IsReady
        {
            get
            {
                try
                {
                    if (directory.Exists(redownload_marker_file_name))
                        return false;

                    if (!directory.Exists(marker_file_name))
                        return false;

                    string markerText;

                    using (var reader = new StreamReader(directory.GetStream(marker_file_name, FileAccess.Read, FileMode.Open)))
                        markerText = reader.ReadToEnd();

                    if (!tryParseManifest(markerText, out parsed_manifest manifest))
                        return false;

                    if (manifest.ReleaseTag != ReleaseTag || manifest.Files.Count != cached_file_names.Length)
                        return false;

                    foreach (string name in cached_file_names)
                    {
                        if (!manifest.Files.TryGetValue(name, out manifest_entry expected))
                            return false;

                        if (!directory.Exists(name))
                            return false;

                        using Stream stream = directory.GetStream(name, FileAccess.Read, FileMode.Open);

                        if (stream.Length != expected.Size)
                            return false;

                        byte[] hash = SHA256.HashData(stream);

                        if (!CryptographicOperations.FixedTimeEquals(hash, expected.Hash))
                            return false;
                    }

                    return true;
                }
                catch (Exception e)
                {
                    Logger.Log($"Failed to validate official auth files: {AuthLog.FormatException(e)}", LoggingTarget.Network);
                    return false;
                }
            }
        }

        /// <summary>
        /// Removes every cached file. If some files are still in use and cannot be removed, a
        /// marker is left behind so the cache is cleared before the next download.
        /// </summary>
        public bool Clear()
        {
            download_lock.Wait();

            try
            {
                return clearCore();
            }
            finally
            {
                download_lock.Release();
            }
        }

        private bool clearCore()
        {
            try
            {
                deleteIfExists(marker_file_name);

                foreach (string name in cached_file_names)
                    deleteIfExists(name);

                deleteIfExists(redownload_marker_file_name);
                return true;
            }
            catch (Exception e)
            {
                Logger.Log($"Failed to remove cached official auth files ({AuthLog.FormatException(e)}); scheduling removal for next launch.", LoggingTarget.Network);

                try
                {
                    using var marker = new StreamWriter(directory.CreateFileSafely(redownload_marker_file_name));
                    marker.Write(ReleaseTag);
                }
                catch (Exception markerException)
                {
                    Logger.Log($"Failed to schedule official auth file removal: {AuthLog.FormatException(markerException)}", LoggingTarget.Network);
                }

                return false;
            }
        }

        private void deleteIfExists(string name)
        {
            if (directory.Exists(name))
                directory.Delete(name);
        }

        /// <summary>
        /// Downloads the platform release archive, validates the required assemblies in a private
        /// staging directory, and publishes them atomically into the cache. Concurrent calls are
        /// serialized and a call arriving after a successful publication is a no-op.
        /// <paramref name="progress"/> is reported in the range [0, 1].
        /// </summary>
        public async Task DownloadAsync(IProgress<double>? progress, CancellationToken token)
        {
            await download_lock.WaitAsync(token).ConfigureAwait(false);

            try
            {
                token.ThrowIfCancellationRequested();

                if (IsReady)
                {
                    progress?.Report(1);
                    return;
                }

                if (directory.Exists(redownload_marker_file_name) && !clearCore())
                    throw new IOException("Cached official auth files are still in use and could not be cleared.");

                string workDirectory = Path.Combine(Path.GetTempPath(), "osu-auth-" + Guid.NewGuid().ToString("N"));

                try
                {
                    string payloadDirectory = Path.Combine(workDirectory, "payload");
                    System.IO.Directory.CreateDirectory(payloadDirectory);

                    token.ThrowIfCancellationRequested();

                    if (prepareOverride != null)
                        await prepareOverride(workDirectory, payloadDirectory, progress, token).ConfigureAwait(false);
                    else
                        await preparePlatformAsync(workDirectory, payloadDirectory, progress, token).ConfigureAwait(false);

                    token.ThrowIfCancellationRequested();

                    Dictionary<string, manifest_entry> manifest = validatePreparedFiles(payloadDirectory);
                    token.ThrowIfCancellationRequested();

                    publish(payloadDirectory, manifest, token);
                    progress?.Report(1);
                }
                finally
                {
                    cleanupDirectory(workDirectory);
                }
            }
            finally
            {
                download_lock.Release();
            }
        }

        private Task preparePlatformAsync(string workDirectory, string payloadDirectory, IProgress<double>? progress, CancellationToken token)
        {
            if (OperatingSystem.IsLinux())
                return downloadLinuxAsync(workDirectory, payloadDirectory, progress, token);

            if (OperatingSystem.IsMacOS())
                return downloadMacosAsync(workDirectory, payloadDirectory, progress, token);

            if (OperatingSystem.IsWindows())
                return downloadWindowsAsync(workDirectory, payloadDirectory, progress, token);

            throw new PlatformNotSupportedException("Official auth file retrieval is only implemented for Linux, macOS and Windows.");
        }

        [SupportedOSPlatform("linux")]
        private async Task downloadLinuxAsync(string workDirectory, string payloadDirectory, IProgress<double>? progress, CancellationToken token)
        {
            string downloadDirectory = Path.Combine(workDirectory, "download");
            System.IO.Directory.CreateDirectory(downloadDirectory);

            string appImage = Path.Combine(downloadDirectory, "osu.AppImage");
            await downloadArchiveAsync(appImage, AppImageUrl, progress, 0.9, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();

            File.SetUnixFileMode(appImage, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                                           | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                                           | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

            string extractRoot = Path.Combine(workDirectory, "extract");
            System.IO.Directory.CreateDirectory(extractRoot);

            for (int i = 0; i < cached_file_names.Length; i++)
            {
                token.ThrowIfCancellationRequested();

                string sourceName = sourceFileName(cached_file_names[i]);
                await ExtractAppImageAsync(appImage, extractRoot, sourceName, token).ConfigureAwait(false);

                string extractedPath = Path.Combine(extractRoot, appimage_output_dir, sourceName);

                if (!File.Exists(extractedPath))
                    throw new FileNotFoundException($"Official file is missing from the extracted AppImage: {sourceName}", extractedPath);

                File.Copy(extractedPath, Path.Combine(payloadDirectory, cached_file_names[i]), true);
                token.ThrowIfCancellationRequested();
                progress?.Report(0.9 + 0.1 * (i + 1) / cached_file_names.Length);
            }
        }

        [SupportedOSPlatform("macos")]
        private async Task downloadMacosAsync(string workDirectory, string payloadDirectory, IProgress<double>? progress, CancellationToken token)
        {
            string downloadDirectory = Path.Combine(workDirectory, "download");
            System.IO.Directory.CreateDirectory(downloadDirectory);

            string archive = Path.Combine(downloadDirectory, "osu.app.zip");
            await downloadArchiveAsync(archive, MacosArchiveUrl, progress, 0.9, token).ConfigureAwait(false);

            using ZipArchive zip = ZipFile.OpenRead(archive);

            for (int i = 0; i < cached_file_names.Length; i++)
            {
                token.ThrowIfCancellationRequested();

                // The archive also contains AppleDouble (__MACOSX) entries; the exact
                // bundle-relative path below selects the real assembly.
                string entryName = macos_source_dir + "/" + sourceFileName(cached_file_names[i]);

                ZipArchiveEntry entry = zip.GetEntry(entryName)
                                        ?? throw new FileNotFoundException($"Official file is missing from the release archive: {entryName}", entryName);

                entry.ExtractToFile(Path.Combine(payloadDirectory, cached_file_names[i]), true);
                token.ThrowIfCancellationRequested();
                progress?.Report(0.9 + 0.1 * (i + 1) / cached_file_names.Length);
            }
        }

        [SupportedOSPlatform("windows")]
        private async Task downloadWindowsAsync(string workDirectory, string payloadDirectory, IProgress<double>? progress, CancellationToken token)
        {
            string downloadDirectory = Path.Combine(workDirectory, "download");
            System.IO.Directory.CreateDirectory(downloadDirectory);

            string package = Path.Combine(downloadDirectory, "osulazer.nupkg");
            await downloadArchiveAsync(package, WindowsPackageUrl, progress, 0.9, token).ConfigureAwait(false);

            using ZipArchive zip = ZipFile.OpenRead(package);

            for (int i = 0; i < cached_file_names.Length; i++)
            {
                token.ThrowIfCancellationRequested();

                string entryName = windows_source_dir + "/" + sourceFileName(cached_file_names[i]);

                ZipArchiveEntry entry = zip.GetEntry(entryName)
                                        ?? throw new FileNotFoundException($"Official file is missing from the release package: {entryName}", entryName);

                entry.ExtractToFile(Path.Combine(payloadDirectory, cached_file_names[i]), true);
                token.ThrowIfCancellationRequested();
                progress?.Report(0.9 + 0.1 * (i + 1) / cached_file_names.Length);
            }
        }

        private async Task downloadArchiveAsync(string destination, string url, IProgress<double>? progress, double scale, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Logger.Log($"Downloading official auth files ({AuthLog.Sanitize(url)})...", LoggingTarget.Network);

            var request = new FileWebRequest(destination, url);

            request.DownloadProgress += (read, total) =>
            {
                if (total > 0)
                    progress?.Report(Math.Clamp((double)read / total, 0, 1) * scale);
            };

            await request.PerformAsync(token).ConfigureAwait(false);

            if (request.Aborted)
                throw new OperationCanceledException("Official auth file download aborted.");

            token.ThrowIfCancellationRequested();
        }

        internal async Task ExtractAppImageAsync(string appImage, string workingDirectory, string fileName, CancellationToken token)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = appImage,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            startInfo.ArgumentList.Add("--appimage-extract");
            startInfo.ArgumentList.Add($"{appimage_source_dir}/{fileName}");

            using IAuthProcessHandle process = processRunner.Start(startInfo) ?? throw new InvalidOperationException("Failed to start the AppImage extractor.");

            try
            {
                await process.WaitForExitAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill(true);
                }
                catch
                {
                    // best effort.
                }

                throw;
            }

            if (process.ExitCode != 0)
                throw new InvalidOperationException($"AppImage extraction of {fileName} failed (exit code {process.ExitCode}).");
        }

        private Dictionary<string, manifest_entry> validatePreparedFiles(string payloadDirectory)
        {
            var entries = new Dictionary<string, manifest_entry>(StringComparer.Ordinal);

            foreach (string name in cached_file_names)
            {
                string path = Path.Combine(payloadDirectory, name);

                if (!File.Exists(path))
                    throw new FileNotFoundException($"Extracted official file is missing: {name}", path);

                using Stream stream = File.OpenRead(path);
                long size = stream.Length;

                if (size <= 0)
                    throw new InvalidDataException($"Extracted official file is empty: {name}");

                entries[name] = new manifest_entry(size, SHA256.HashData(stream));
            }

            return entries;
        }

        private void publish(string payloadDirectory, Dictionary<string, manifest_entry> manifest, CancellationToken token)
        {
            // Invalidate the cache before replacing any files; the marker is restored last.
            deleteIfExists(marker_file_name);

            foreach (string name in cached_file_names)
            {
                token.ThrowIfCancellationRequested();

                string source = Path.Combine(payloadDirectory, name);
                using var sourceStream = File.OpenRead(source);
                using var destinationStream = directory.CreateFileSafely(name);
                sourceStream.CopyTo(destinationStream);
                destinationStream.Flush();
            }

            token.ThrowIfCancellationRequested();

            using (var marker = new StreamWriter(directory.CreateFileSafely(marker_file_name)))
            {
                marker.Write(buildManifest(manifest));
                marker.Flush();
            }

            deleteIfExists(redownload_marker_file_name);
        }

        private string buildManifest(Dictionary<string, manifest_entry> entries)
        {
            var builder = new StringBuilder();
            builder.Append(marker_header).Append('\n');
            builder.Append(ReleaseTag).Append('\n');

            foreach (string name in cached_file_names)
            {
                manifest_entry entry = entries[name];
                builder.Append(name).Append('\t')
                       .Append(entry.Size.ToString(CultureInfo.InvariantCulture)).Append('\t')
                       .Append(Convert.ToHexString(entry.Hash)).Append('\n');
            }

            return builder.ToString();
        }

        private static bool tryParseManifest(string text, out parsed_manifest manifest)
        {
            manifest = default;

            if (string.IsNullOrEmpty(text))
                return false;

            string[] rawLines = text.Split('\n');
            var lines = new List<string>(rawLines.Length);

            foreach (string rawLine in rawLines)
            {
                string line = rawLine.TrimEnd('\r');

                if (line.Length > 0)
                    lines.Add(line);
            }

            if (lines.Count < 2 || lines[0] != marker_header)
                return false;

            string releaseTag = lines[1];

            if (releaseTag.Length == 0)
                return false;

            var files = new Dictionary<string, manifest_entry>(StringComparer.Ordinal);

            for (int i = 2; i < lines.Count; i++)
            {
                string[] parts = lines[i].Split('\t');

                if (parts.Length != 3)
                    return false;

                string name = parts[0];

                if (name.Length == 0 || name.Contains('/') || name.Contains('\\'))
                    return false;

                if (!long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long size) || size < 0)
                    return false;

                byte[] hash;

                try
                {
                    hash = Convert.FromHexString(parts[2]);
                }
                catch (FormatException)
                {
                    return false;
                }

                if (hash.Length != 32)
                    return false;

                if (!files.TryAdd(name, new manifest_entry(size, hash)))
                    return false;
            }

            manifest = new parsed_manifest(releaseTag, files);
            return true;
        }

        private static void cleanupDirectory(string path)
        {
            try
            {
                if (System.IO.Directory.Exists(path))
                    System.IO.Directory.Delete(path, true);
            }
            catch
            {
                // best effort; the next download uses a fresh staging directory.
            }
        }

        private static string sourceFileName(string cachedFileName)
            => cachedFileName == AUTH_MODULE_CACHE_NAME ? AUTH_MODULE_FILE_NAME : cachedFileName;

        private static string normalizeVersion(string gameVersion)
        {
            // "2026.1117.0.0+sha" / "2026.1117.0-lazer+sha" / "2026.1117.0" -> "2026.1117.0"
            string withoutMetadata = gameVersion.Split('+').First();
            string[] numeric = withoutMetadata.Split('-').First().Split('.');
            return string.Join('.', numeric.Take(3));
        }

        private readonly struct manifest_entry
        {
            public long Size { get; }
            public byte[] Hash { get; }

            public manifest_entry(long size, byte[] hash)
            {
                Size = size;
                Hash = hash;
            }
        }

        private readonly struct parsed_manifest
        {
            public string ReleaseTag { get; }
            public Dictionary<string, manifest_entry> Files { get; }

            public parsed_manifest(string releaseTag, Dictionary<string, manifest_entry> files)
            {
                ReleaseTag = releaseTag;
                Files = files;
            }
        }
    }
}
