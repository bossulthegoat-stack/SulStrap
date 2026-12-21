using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using SulStrap;
using SulStrap.Platform.Linux;

namespace SulStrap.Extensions;

public static class GithubUpdater
{
    private const long MaxUpdateBytes = 536870912L;

    private static readonly HttpClient http = CreateClient();

    private static HttpClient CreateClient()
    {
        HttpClient client = SulStrap.Utility.VpnHttpClient.Create(TimeSpan.FromMinutes(10));
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "SulStrap-Updater");
        return client;
    }

    public static async Task<string?> GetLatestVersionTagAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (SulStrap.Utility.Platform.UsesLinuxHost)
                return await GetLatestLinuxVersionTagAsync(cancellationToken).ConfigureAwait(false);
            if (OperatingSystem.IsMacOS())
                return await GetLatestMacVersionTagAsync(cancellationToken).ConfigureAwait(false);
            var releases = await SulStrap.Utility.GitHubCache.GetJsonWithFallbackAsync<List<SulStrap.Models.APIs.GitHub.GithubRelease>>(
                App.ProjectReleaseListApi,
                App.ProjectFallbackReleaseListApi,
                TimeSpan.Zero,
                cancellationToken
            );
            cancellationToken.ThrowIfCancellationRequested();
            if (releases != null)
            {
                Version? newestVersion = null;
                string? newestTag = null;
                foreach (var release in releases)
                {
                    if (
                        release == null
                        || release.Draft
                        || (release.Prerelease && !App.AllowPreReleaseUpdates)
                        || string.IsNullOrEmpty(release.TagName)
                        || !Version.TryParse(release.TagName.TrimStart('v', 'V'), out Version? version)
                        || (newestVersion != null && version <= newestVersion)
                        || FindWindowsAsset(release) == null
                    )
                        continue;
                    newestVersion = version;
                    newestTag = release.TagName;
                }
                if (newestTag != null)
                    return newestTag;
                App.Logger.WriteLine("GitHubUpdater", "No release has a Windows build yet");
                return "v" + (typeof(GithubUpdater).Assembly.GetName().Version?.ToString() ?? "0.0.0.0");
            }

            string? response = await SulStrap.Utility.GitHubCache.GetStringWithFallbackAsync(
                App.ProjectReleaseApi,
                App.ProjectFallbackReleaseApi,
                TimeSpan.Zero,
                cancellationToken
            );
            cancellationToken.ThrowIfCancellationRequested();
            if (response == null)
                return null;
            using var doc = JsonDocument.Parse(response);
            return doc.RootElement.GetProperty("tag_name").GetString();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("GitHubUpdater", $"Failed to get latest release tag: {ex}");
            return null;
        }
    }

    public static async Task<bool> DownloadAndInstallUpdate(string tag, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var releases = await SulStrap.Utility.GitHubCache.GetJsonWithFallbackAsync<List<SulStrap.Models.APIs.GitHub.GithubRelease>>(
                App.ProjectReleaseListApi,
                App.ProjectFallbackReleaseListApi,
                TimeSpan.Zero,
                cancellationToken
            );
            cancellationToken.ThrowIfCancellationRequested();
            var release = releases?.FirstOrDefault(candidate =>
                candidate != null && !candidate.Draft && string.Equals(candidate.TagName, tag, StringComparison.OrdinalIgnoreCase)
            );
            if (release == null)
            {
                string? response = await SulStrap.Utility.GitHubCache.GetStringWithFallbackAsync(
                    App.ProjectReleaseApi,
                    App.ProjectFallbackReleaseApi,
                    TimeSpan.Zero,
                    cancellationToken
                );
                cancellationToken.ThrowIfCancellationRequested();
                if (response == null)
                    return false;
                using var doc = JsonDocument.Parse(response);
                string latestTag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
                if (!string.Equals(latestTag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    App.Logger.WriteLine("GitHubUpdater", "No release matches the tag " + tag);
                    return false;
                }
                release = new SulStrap.Models.APIs.GitHub.GithubRelease
                {
                    TagName = latestTag,
                    Assets = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.List<GithubReleaseAsset>>(
                        doc.RootElement.GetProperty("assets").GetRawText()
                    ),
                };
            }

            if (release.Prerelease && !App.AllowPreReleaseUpdates)
            {
                App.Logger.WriteLine("GitHubUpdater", "Refusing to install prerelease " + tag + " because prerelease updates are off");
                return false;
            }

            if (SulStrap.Utility.Platform.UsesLinuxHost)
                return await InstallLinuxReleaseAsync(release, tag, cancellationToken).ConfigureAwait(false);
            if (OperatingSystem.IsMacOS())
                return await InstallMacReleaseAsync(release, tag, cancellationToken).ConfigureAwait(false);

            GithubReleaseAsset? windowsAsset = FindWindowsAsset(release);
            if (windowsAsset != null)
                return await UpdateExe(
                    windowsAsset.BrowserDownloadUrl,
                    windowsAsset.Name,
                    windowsAsset.Digest ?? "",
                    tag,
                    cancellationToken
                );

            App.Logger.WriteLine("GitHubUpdater", "No valid SulStrap executable asset found.");
            return false;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("GitHubUpdater", $"Update failed: {ex}");
            return false;
        }
    }

    private static bool IsInstallableAsset(GithubReleaseAsset asset)
    {
        string digest = asset.Digest ?? "";
        return string.Equals(asset.State, "uploaded", StringComparison.OrdinalIgnoreCase)
            && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
            && digest.Length == 71
            && Uri.TryCreate(asset.BrowserDownloadUrl, UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetLinuxAssetName(string tag, LinuxInstallationKind kind)
    {
        try
        {
            return kind switch
            {
                LinuxInstallationKind.AppImage => LinuxBundleInstaller.GetAppImageAssetName(tag),
                LinuxInstallationKind.PortableBundle => LinuxBundleInstaller.GetAssetName(
                    tag,
                    LinuxBundleInstaller.GetCurrentRuntimeIdentifier()
                ),
                LinuxInstallationKind.Flatpak => LinuxBundleInstaller.GetFlatpakAssetName(tag),
                LinuxInstallationKind.Debian => LinuxBundleInstaller.GetDebianAssetName(tag),
                LinuxInstallationKind.Rpm => LinuxBundleInstaller.GetRpmAssetName(tag),
                LinuxInstallationKind.Arch => LinuxBundleInstaller.GetArchAssetName(tag),
                _ => null,
            };
        }
        catch (Exception ex) when (ex is ArgumentException or PlatformNotSupportedException)
        {
            return null;
        }
    }

    private static GithubReleaseAsset? FindLinuxAsset(SulStrap.Models.APIs.GitHub.GithubRelease release, LinuxInstallationKind kind)
    {
        string? expected = GetLinuxAssetName(release.TagName ?? "", kind);
        if (expected is null)
            return null;
        GithubReleaseAsset? asset = FindNamedLinuxAsset(release, expected);
        if (asset == null && kind == LinuxInstallationKind.Arch)
            asset = FindNamedLinuxAsset(release, LinuxInstallationUpdates.ArchRecipeAssetName);
        return asset;
    }

    private static GithubReleaseAsset? FindNamedLinuxAsset(SulStrap.Models.APIs.GitHub.GithubRelease release, string name)
    {
        return release.Assets?.FirstOrDefault(asset =>
            asset != null && string.Equals(asset.Name, name, StringComparison.Ordinal) && IsInstallableAsset(asset)
        );
    }

    private static string MacAssetName =>
        "SulStrap-"
        + (
            System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64
                ? "osx-arm64"
                : "osx-x64"
        )
        + ".zip";

    private static string? CurrentMacBundle()
    {
        string executable = Environment.ProcessPath ?? "";
        int index = executable.IndexOf(".app/Contents/MacOS/", StringComparison.Ordinal);
        return index < 0 ? null : executable[..(index + 4)];
    }

    private static GithubReleaseAsset? FindWindowsAsset(SulStrap.Models.APIs.GitHub.GithubRelease release)
    {
        return release.Assets?.FirstOrDefault(asset =>
            asset != null && string.Equals(asset.Name, App.WindowsReleaseAssetName, StringComparison.OrdinalIgnoreCase) && IsInstallableAsset(asset)
        );
    }

    private static GithubReleaseAsset? FindMacAsset(SulStrap.Models.APIs.GitHub.GithubRelease release)
    {
        return release.Assets?.FirstOrDefault(asset =>
            asset != null && string.Equals(asset.Name, MacAssetName, StringComparison.Ordinal) && IsInstallableAsset(asset)
        );
    }

    private static async Task<string?> GetLatestMacVersionTagAsync(CancellationToken cancellationToken)
    {
        var releases = await SulStrap
            .Utility.GitHubCache.GetJsonWithFallbackAsync<List<SulStrap.Models.APIs.GitHub.GithubRelease>>(
                App.ProjectReleaseListApi,
                App.ProjectFallbackReleaseListApi,
                TimeSpan.Zero,
                cancellationToken
            )
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (releases == null)
            return null;
        Version? newest = null;
        string? newestTag = null;
        foreach (var release in releases)
        {
            if (
                release == null
                || release.Draft
                || (release.Prerelease && !App.AllowPreReleaseUpdates)
                || string.IsNullOrEmpty(release.TagName)
            )
                continue;
            if (!Version.TryParse(release.TagName.TrimStart('v', 'V'), out Version? version) || (newest != null && version <= newest))
                continue;
            if (FindMacAsset(release) == null)
                continue;
            newest = version;
            newestTag = release.TagName;
        }
        if (newestTag != null)
            return newestTag;
        App.Logger.WriteLine("GitHubUpdater", "No release has a macOS build for this Mac yet");
        return "v" + (typeof(GithubUpdater).Assembly.GetName().Version?.ToString() ?? "0.0.0.0");
    }

    private static async Task<bool> InstallMacReleaseAsync(
        SulStrap.Models.APIs.GitHub.GithubRelease release,
        string tag,
        CancellationToken cancellationToken
    )
    {
        GithubReleaseAsset? asset = FindMacAsset(release);
        string? bundle = CurrentMacBundle();
        if (asset == null || bundle == null)
        {
            App.Logger.WriteLine(
                "GitHubUpdater",
                asset == null
                    ? "The release " + tag + " has no macOS build for this Mac"
                    : "SulStrap is not running from an app bundle, so the update was skipped"
            );
            return false;
        }
        string parent = Path.GetDirectoryName(bundle)!;
        string probe = Path.Combine(parent, ".sulstrap-update-" + Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            App.Logger.WriteLine("GitHubUpdater", "The folder holding SulStrap is not writable, so the update was skipped: " + parent);
            return false;
        }

        using SulStrap.Utility.InterProcessLock updateLock = new("AutoUpdater", TimeSpan.FromSeconds(5));
        if (!updateLock.IsAcquired)
            throw new IOException("Another update is already in progress");
        string tempDirectory = Path.Combine(Path.GetTempPath(), "SulStrap_Update_" + Guid.NewGuid().ToString("N"));
        string staging = Path.Combine(parent, "." + Path.GetFileName(bundle) + ".update-" + Guid.NewGuid().ToString("N"));
        string backup = Path.Combine(parent, "." + Path.GetFileName(bundle) + ".old-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        try
        {
            string archive = Path.Combine(tempDirectory, asset.Name);
            await DownloadToFileAsync(asset.BrowserDownloadUrl, archive, asset.Digest ?? "", cancellationToken).ConfigureAwait(false);
            string extracted = Path.Combine(tempDirectory, "extracted");
            await RunMacToolAsync("/usr/bin/ditto", ["-x", "-k", archive, extracted], cancellationToken).ConfigureAwait(false);
            string? fresh = Directory.GetDirectories(extracted, "*.app").FirstOrDefault();
            if (fresh == null || !File.Exists(Path.Combine(fresh, "Contents", "MacOS", Path.GetFileName(Paths.Process))))
            {
                App.Logger.WriteLine("GitHubUpdater", "The downloaded macOS build did not contain SulStrap");
                return false;
            }
            await RunMacToolAsync("/usr/bin/ditto", [fresh, staging], cancellationToken).ConfigureAwait(false);
            LoadBundledAssemblies();
            Directory.Move(bundle, backup);
            try
            {
                Directory.Move(staging, bundle);
            }
            catch
            {
                Directory.Move(backup, bundle);
                throw;
            }
            TryDeleteDirectory(backup);
            App.Logger.WriteLine("GitHubUpdater", "Installed " + tag + " into " + bundle);
            SulStrap.Utility.AppNotifications.RecordInfo(
                "upgrade:" + tag.TrimStart('v', 'V'),
                "SulStrap updated",
                "SulStrap was updated to version " + tag.TrimStart('v', 'V') + "."
            );
            return true;
        }
        finally
        {
            TryDeleteDirectory(staging);
            TryDeleteDirectory(tempDirectory);
        }
    }

    private static async Task RunMacToolAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        System.Diagnostics.ProcessStartInfo info = new(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments)
            info.ArgumentList.Add(argument);
        using System.Diagnostics.Process process =
            System.Diagnostics.Process.Start(info) ?? throw new IOException(Path.GetFileName(fileName) + " could not start");
        Task<string> error = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new IOException(Path.GetFileName(fileName) + " failed: " + (await error.ConfigureAwait(false)).Trim());
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("GitHubUpdater", "Temporary update cleanup failed: " + ex.Message);
        }
    }

    private static Task<LinuxInstallationInfo> DetectLinuxInstallationAsync(CancellationToken cancellationToken)
    {
        return LinuxInstallationUpdates.DetectAsync(new SulStrap.Core.SystemProcessService(), Paths.Process, cancellationToken);
    }

    private static async Task<string?> GetLatestLinuxVersionTagAsync(CancellationToken cancellationToken)
    {
        LinuxInstallationInfo installation = await DetectLinuxInstallationAsync(cancellationToken).ConfigureAwait(false);
        var releases = await SulStrap
            .Utility.GitHubCache.GetJsonWithFallbackAsync<List<SulStrap.Models.APIs.GitHub.GithubRelease>>(
                App.ProjectReleaseListApi,
                App.ProjectFallbackReleaseListApi,
                TimeSpan.Zero,
                cancellationToken
            )
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (releases == null)
            return null;

        Version? newest = null;
        string? newestTag = null;
        foreach (var release in releases)
        {
            if (
                release == null
                || release.Draft
                || (release.Prerelease && !App.AllowPreReleaseUpdates)
                || string.IsNullOrEmpty(release.TagName)
            )
                continue;
            if (!Version.TryParse(release.TagName.TrimStart('v', 'V'), out Version? version) || (newest != null && version <= newest))
                continue;
            if (FindLinuxAsset(release, installation.Kind) == null)
                continue;
            newest = version;
            newestTag = release.TagName;
        }

        if (newestTag != null)
            return newestTag;
        App.Logger.WriteLine("GitHubUpdater", "No release has a " + installation.Kind + " build for this computer yet");
        return "v" + (typeof(GithubUpdater).Assembly.GetName().Version?.ToString() ?? "0.0.0.0");
    }

    private static async Task<bool> InstallLinuxReleaseAsync(
        SulStrap.Models.APIs.GitHub.GithubRelease release,
        string tag,
        CancellationToken cancellationToken
    )
    {
        LinuxInstallationInfo installation = await DetectLinuxInstallationAsync(cancellationToken).ConfigureAwait(false);
        GithubReleaseAsset? asset = FindLinuxAsset(release, installation.Kind);
        if (asset == null)
        {
            App.Logger.WriteLine("GitHubUpdater", "The release " + tag + " has no " + installation.Kind + " build for this computer");
            return false;
        }
        if (
            installation.Kind is LinuxInstallationKind.AppImage or LinuxInstallationKind.PortableBundle
            && !LinuxBundleInstaller.CanUpdateInPlace(installation.ExecutablePath)
        )
        {
            App.Logger.WriteLine(
                "GitHubUpdater",
                "The folder holding SulStrap is not writable, so the update was skipped: " + installation.ExecutablePath
            );
            return false;
        }

        string digest = asset.Digest ?? "";
        return installation.Kind switch
        {
            LinuxInstallationKind.AppImage => await UpdateLinuxAppImage(
                    asset.BrowserDownloadUrl,
                    asset.Name,
                    digest,
                    installation.ExecutablePath,
                    cancellationToken
                )
                .ConfigureAwait(false),
            LinuxInstallationKind.PortableBundle => await UpdateLinuxBundle(
                    asset.BrowserDownloadUrl,
                    asset.Name,
                    digest,
                    installation.ExecutablePath,
                    cancellationToken
                )
                .ConfigureAwait(false),
            LinuxInstallationKind.Arch when string.Equals(asset.Name, LinuxInstallationUpdates.ArchRecipeAssetName, StringComparison.Ordinal) => await UpdateLinuxArch(
                    asset.BrowserDownloadUrl,
                    asset.Name,
                    digest,
                    installation,
                    tag,
                    cancellationToken
                )
                .ConfigureAwait(false),
            _ => await UpdateLinuxPackage(asset.BrowserDownloadUrl, asset.Name, digest, installation, tag, cancellationToken)
                .ConfigureAwait(false),
        };
    }

    private static async Task<bool> FinishLinuxPackageUpdateAsync(
        SulStrap.Platform.OperationResult result,
        LinuxInstallationInfo installation,
        string tag,
        CancellationToken cancellationToken
    )
    {
        if (!result.Succeeded && result.Failure?.Code == LinuxInstallationUpdates.RestartRequiredCode)
        {
            App.State.Prop.StagedLinuxUpdateTag = tag;
            App.State.Save();
            App.Logger.WriteLine(
                "GitHubUpdater",
                "The " + installation.Kind + " update to " + tag + " is staged, restart the computer to finish installing it"
            );
            return false;
        }
        if (!result.Succeeded)
        {
            if (result.Failure?.Code == LinuxInstallationUpdates.AuthorizationCancelledCode)
            {
                App.State.Prop.DeclinedLinuxUpdateTag = tag;
                App.State.Save();
            }
            App.Logger.WriteLine(
                "GitHubUpdater",
                "The " + installation.Kind + " update could not be installed: " + (result.Failure?.Message ?? "Unknown package error")
            );
            return false;
        }
        if (
            !await LinuxInstallationUpdates
                .HasExpectedVersionAsync(new SulStrap.Core.SystemProcessService(), installation, tag, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            App.Logger.WriteLine(
                "GitHubUpdater",
                "The package manager finished but " + installation.PackageName + " is still older than " + tag
            );
            return false;
        }
        App.Logger.WriteLine("GitHubUpdater", "The " + installation.Kind + " package update to " + tag + " completed");
        return true;
    }

    private static async Task<bool> UpdateLinuxArch(
        string url,
        string name,
        string digest,
        LinuxInstallationInfo installation,
        string tag,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using SulStrap.Utility.InterProcessLock updateLock = new("AutoUpdater", TimeSpan.FromSeconds(5));
        if (!updateLock.IsAcquired)
            throw new IOException("Another update is already in progress");

        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "SulStrap_Update_" + Guid.NewGuid().ToString("N"));
        string recipeDirectory = Path.Combine(temporaryDirectory, "recipe");
        Directory.CreateDirectory(recipeDirectory);
        try
        {
            string archivePath = Path.Combine(temporaryDirectory, name);
            await DownloadToFileAsync(url, archivePath, digest, cancellationToken).ConfigureAwait(false);
            await ExtractArchRecipeAsync(archivePath, recipeDirectory, cancellationToken).ConfigureAwait(false);
            SulStrap.Platform.OperationResult result = await LinuxInstallationUpdates
                .InstallArchRecipeAsync(new SulStrap.Core.SystemProcessService(), recipeDirectory, cancellationToken)
                .ConfigureAwait(false);
            return await FinishLinuxPackageUpdateAsync(result, installation, tag, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            try
            {
                if (Directory.Exists(temporaryDirectory))
                    Directory.Delete(temporaryDirectory, true);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("GitHubUpdater", "Temporary update cleanup failed: " + ex.Message);
            }
        }
    }

    private static async Task ExtractArchRecipeAsync(string archivePath, string recipeDirectory, CancellationToken cancellationToken)
    {
        bool hasRecipe = false;
        await using FileStream archive = new(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        await using System.IO.Compression.GZipStream gzip = new(archive, System.IO.Compression.CompressionMode.Decompress);
        using System.Formats.Tar.TarReader reader = new(gzip);
        while (await reader.GetNextEntryAsync(false, cancellationToken).ConfigureAwait(false) is System.Formats.Tar.TarEntry entry)
        {
            string entryName = entry.Name.StartsWith("./", StringComparison.Ordinal) ? entry.Name[2..] : entry.Name;
            if (
                entryName is not ("PKGBUILD" or ".SRCINFO")
                || entry.EntryType is not (System.Formats.Tar.TarEntryType.RegularFile or System.Formats.Tar.TarEntryType.V7RegularFile)
                || entry.Length > 1048576
            )
                continue;
            await entry.ExtractToFileAsync(Path.Combine(recipeDirectory, entryName), true, cancellationToken).ConfigureAwait(false);
            hasRecipe |= entryName == "PKGBUILD";
        }
        if (!hasRecipe)
            throw new InvalidDataException("The Arch package recipe is missing from the release");
    }

    private static async Task<bool> UpdateLinuxPackage(
        string url,
        string name,
        string digest,
        LinuxInstallationInfo installation,
        string tag,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using SulStrap.Utility.InterProcessLock updateLock = new("AutoUpdater", TimeSpan.FromSeconds(5));
        if (!updateLock.IsAcquired)
            throw new IOException("Another update is already in progress");

        string temporaryParent = installation.Kind == LinuxInstallationKind.Flatpak ? ResolveFlatpakUpdateDirectory() : Path.GetTempPath();
        string temporaryDirectory = Path.Combine(temporaryParent, "SulStrap_Update_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            string packagePath = Path.Combine(temporaryDirectory, name);
            await DownloadToFileAsync(url, packagePath, digest, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            SulStrap.Platform.OperationResult result = await LinuxInstallationUpdates
                .InstallPackageAsync(new SulStrap.Core.SystemProcessService(), installation, packagePath, cancellationToken)
                .ConfigureAwait(false);
            return await FinishLinuxPackageUpdateAsync(result, installation, tag, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            try
            {
                if (Directory.Exists(temporaryDirectory))
                    Directory.Delete(temporaryDirectory, true);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("GitHubUpdater", "Temporary update cleanup failed: " + ex.Message);
            }
        }
    }

    private static string ResolveFlatpakUpdateDirectory()
    {
        string directory = Paths.Cache;
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory))
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            directory = Path.Combine(profile, ".var", "app", LinuxInstallationUpdates.ApplicationId, "cache", "SulStrap", "Updates");
        }
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static async Task<bool> UpdateLinuxBundle(
        string url,
        string name,
        string digest,
        string currentExecutable,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using SulStrap.Utility.InterProcessLock updateLock = new("AutoUpdater", TimeSpan.FromSeconds(5));
        if (!updateLock.IsAcquired)
            throw new IOException("Another update is already in progress");
        cancellationToken.ThrowIfCancellationRequested();

        string tempDirectory = Path.Combine(Path.GetTempPath(), "SulStrap_Update_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        try
        {
            string archivePath = Path.Combine(tempDirectory, name);
            await DownloadToFileAsync(url, archivePath, digest, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await LinuxBundleInstaller.InstallAsync(archivePath, currentExecutable, cancellationToken);
            return true;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDirectory))
                    Directory.Delete(tempDirectory, true);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("GitHubUpdater", "Temporary update cleanup failed: " + ex.Message);
            }
        }
    }

    private static async Task<bool> UpdateLinuxAppImage(
        string url,
        string name,
        string digest,
        string currentAppImagePath,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using SulStrap.Utility.InterProcessLock updateLock = new("AutoUpdater", TimeSpan.FromSeconds(5));
        if (!updateLock.IsAcquired)
            throw new IOException("Another update is already in progress");

        string tempDirectory = Path.Combine(Path.GetTempPath(), "SulStrap_Update_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        try
        {
            string imagePath = Path.Combine(tempDirectory, name);
            await DownloadToFileAsync(url, imagePath, digest, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await LinuxBundleInstaller.InstallAppImageAsync(imagePath, currentAppImagePath, cancellationToken);
            return true;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDirectory))
                    Directory.Delete(tempDirectory, true);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("GitHubUpdater", "Temporary update cleanup failed: " + ex.Message);
            }
        }
    }

    private static async Task<bool> UpdateExe(string url, string name, string digest, string tag, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using SulStrap.Utility.InterProcessLock updateLock = new("AutoUpdater", TimeSpan.FromSeconds(5));
        if (!updateLock.IsAcquired)
            throw new IOException("Another update is already in progress");
        cancellationToken.ThrowIfCancellationRequested();
        string tempDir = Path.Combine(Path.GetTempPath(), "SulStrap_Update");
        Directory.CreateDirectory(tempDir);

        string exePath = Path.Combine(tempDir, name);
        await DownloadToFileAsync(url, exePath, digest, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        string currentExe = Paths.Process!;
        string backupExe = currentExe + ".old";
        string replacementExe = currentExe + ".update";
        if (File.Exists(backupExe))
        {
            try
            {
                File.Delete(backupExe);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                backupExe = currentExe + "." + Guid.NewGuid().ToString("N") + ".old";
                App.Logger.WriteLine(
                    "GitHubUpdater",
                    "The previous backup is still in use, keeping this one as " + Path.GetFileName(backupExe)
                );
            }
        }
        File.Copy(exePath, replacementExe, true);
        LoadBundledAssemblies();
        File.Replace(replacementExe, currentExe, backupExe, true);
        UpdateInstalledMetadata(tag);

        return true;
    }

    private static void LoadBundledAssemblies()
    {
        System.Reflection.Assembly? entry = System.Reflection.Assembly.GetEntryAssembly();
        if (entry == null)
            return;
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        Queue<System.Reflection.Assembly> pending = new();
        pending.Enqueue(entry);
        int loaded = 0;
        while (pending.Count > 0)
        {
            System.Reflection.Assembly assembly = pending.Dequeue();
            foreach (System.Reflection.AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name == null || !seen.Add(reference.Name))
                    continue;
                try
                {
                    pending.Enqueue(System.Reflection.Assembly.Load(reference));
                    loaded++;
                }
                catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or BadImageFormatException) { }
            }
        }
        App.Logger.WriteLine(
            "GitHubUpdater",
            "Loaded " + loaded + " libraries before replacing the running file, so shutting down after the update cannot fail"
        );
    }

    private static void UpdateInstalledMetadata(string tag)
    {
        if (!SulStrap.Utility.Platform.SupportsRegistry)
            return;
        try
        {
            string? installedRoot = SulStrap.Utility.InstallRecord.Read();
            if (
                string.IsNullOrWhiteSpace(installedRoot)
                || !string.Equals(Path.GetFullPath(installedRoot), Path.GetFullPath(Paths.Base), StringComparison.OrdinalIgnoreCase)
            )
                return;
            string version = tag.Trim().TrimStart('v', 'V');
            if (version.Length == 0 || version.Length > 64 || version.Any(char.IsControl))
                return;
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\SulStrap",
                true
            );
            key?.SetValueSafe("DisplayVersion", version);
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("GitHubUpdater", "Installed version metadata update failed: " + ex.Message);
        }
    }

    private static async Task DownloadToFileAsync(string url, string path, string digest, CancellationToken token)
    {
        if (!digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) || digest.Length != 71)
            throw new CryptographicException("The update has no valid SHA256 digest");
        await SulStrap
            .Utility.ResilientDownload.DownloadAsync(http, [url], path, MaxUpdateBytes, digest, token: token)
            .ConfigureAwait(false);
    }
}
