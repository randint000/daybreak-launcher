using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Daybreak.Golf;

internal static class SuperVideoGolf
{
    internal const string ReleasePage = "https://github.com/fallahn/crogine/releases/tag/golf-v1.9.1";
    private const string Package = "svg-1.9.1-win64";
    private const string DownloadUrl = "https://github.com/fallahn/crogine/releases/download/golf-v1.9.1/" + Package + ".zip";
    private const long PackageSize = 131_423_210;
    private const string PackageHash = "9B70F35762836CD71B4ED3B5ADE439F8B3BE09BD918D364AAE903061812A8C99";
    private static readonly HttpClient Downloads = new() { Timeout = TimeSpan.FromMinutes(6) };
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Daybreak", "Games", "SuperVideoGolf");

    internal static string? Prepare(Window owner)
    {
        if (GetInstalledPath() is { } path)
            return path;
        var setup = new GolfSetupWindow { Owner = owner };
        return setup.ShowDialog() == true ? setup.Executable : null;
    }

    internal static async Task<string> InstallAsync(IProgress<double> progress, CancellationToken cancellation)
    {
        if (GetInstalledPath() is { } existing)
            return existing;
        Directory.CreateDirectory(Folder);
        string stage = Path.Combine(Folder, ".download-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            string archive = Path.Combine(stage, "release.zip");
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(TimeSpan.FromMinutes(6));
            await DownloadAsync(archive, progress, deadline.Token);
            await using (FileStream downloaded = File.OpenRead(archive))
            {
                if (Convert.ToHexString(await SHA256.HashDataAsync(downloaded, cancellation)) != PackageHash)
                    throw new InvalidDataException("The game download did not match the original release.");
            }

            string extracted = Path.Combine(stage, "content");
            await Task.Run(() => ZipFile.ExtractToDirectory(archive, extracted), cancellation);
            cancellation.ThrowIfCancellationRequested();
            string release = Path.Combine(extracted, Package);
            if (!IsComplete(release))
                throw new InvalidDataException("The download is missing its game files or license.");
            try
            {
                Directory.Move(release, Path.Combine(Folder, Package));
            }
            catch (IOException)
            {
                // Another launcher instance may have completed the same installation.
                if (GetInstalledPath() is null)
                    throw;
            }
            return GetInstalledPath()!;
        }
        finally
        {
            try { Directory.Delete(stage, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static string? GetInstalledPath()
    {
        string installation = Path.Combine(Folder, Package);
        return IsComplete(installation) ? Path.Combine(installation, "golf.exe") : null;
    }

    private static bool IsComplete(string directory) =>
        File.Exists(Path.Combine(directory, "golf.exe")) &&
        File.Exists(Path.Combine(directory, "assets", "license.md"));

    private static async Task DownloadAsync(string destination, IProgress<double> progress, CancellationToken cancellation)
    {
        using HttpResponseMessage response = await Downloads.GetAsync(
            DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellation);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long declared && declared != PackageSize)
            throw new InvalidDataException("The download size did not match the original release.");

        await using Stream source = await response.Content.ReadAsStreamAsync(cancellation);
        await using FileStream output = File.Create(destination);
        var buffer = new byte[64 * 1024];
        long reported = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellation)) > 0)
        {
            if (output.Length + read > PackageSize)
                throw new InvalidDataException("The game download is larger than expected.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellation);
            if (output.Length - reported >= 1024 * 1024)
            {
                reported = output.Length;
                progress.Report(reported / (double)PackageSize);
            }
        }
        if (output.Length != PackageSize)
            throw new InvalidDataException("The game download was incomplete.");
        progress.Report(1);
    }
}
