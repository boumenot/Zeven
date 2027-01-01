using System.Diagnostics;
using System.Security.Cryptography;

namespace Zeven.SevenZipReleases;

public sealed class ReleaseInstaller
{
    readonly HttpClient http;
    readonly string sevenZipPath;
    readonly TextWriter log;

    public ReleaseInstaller(HttpClient http, string sevenZipPath, TextWriter log)
    {
        this.http = http;
        this.sevenZipPath = sevenZipPath;
        this.log = log;
    }

    public static string DefaultSevenZipPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "7-Zip", "7z.exe");

    public async Task<InstallState> InstallAsync(Release release, string destination)
    {
        var state = InstallDirectory.Inspect(destination, release);
        if (state == InstallState.Current)
        {
            this.log.WriteLine($"{release.Name} {release.Tag} is already in '{destination}'.");
            return state;
        }
        if (state == InstallState.Unmanaged)
        {
            this.LogUnmanaged(destination);
            return state;
        }
        if (!File.Exists(this.sevenZipPath))
        {
            throw new InvalidOperationException(
                $"7-Zip not found at '{this.sevenZipPath}'. Install 7-Zip or pass --7z <path to 7z.exe>.");
        }

        var work = Path.Combine(Path.GetTempPath(), "zeven-7zip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            var staged = Path.Combine(work, "staged");
            Directory.CreateDirectory(staged);
            foreach (var asset in release.Assets)
            {
                var download = Path.Combine(work, asset.Name);
                await this.DownloadAsync(release, asset, download);
                this.Extract(asset, download, Path.Combine(work, asset.Name + ".out"), staged);
            }

            Directory.CreateDirectory(destination);
            var newHashes = release.OutputFiles.ToDictionary(f => f, f =>
            {
                using var stream = File.OpenRead(Path.Combine(staged, f));
                return Sha256Of(stream);
            });
            if (InstallDirectory.Inspect(destination, release) == InstallState.Unmanaged)
            {
                this.LogUnmanaged(destination);
                return InstallState.Unmanaged;
            }
            var previous = InstallMarker.Read(destination);
            InstallMarker.Pending(release.Fingerprint, previous, newHashes).Write(destination);
            foreach (var file in release.OutputFiles)
            {
                var target = Path.Combine(destination, file);
                var temporary = InstallMarker.UniqueSibling(target);
                try
                {
                    File.Copy(Path.Combine(staged, file), temporary, overwrite: false);
                    File.Move(temporary, target, overwrite: true);
                }
                finally
                {
                    File.Delete(temporary);
                }
            }
            InstallMarker.Completed(release.Fingerprint, previous, newHashes).Write(destination);
            this.log.WriteLine(
                $"Extracted {release.Name} {release.Tag} ({string.Join(", ", release.OutputFiles)}) to '{destination}'.");
            return InstallState.Current;
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    void LogUnmanaged(string destination) =>
        this.log.WriteLine($"'{destination}' holds 7-Zip files this tool didn't write; leaving them unchanged.");

    public static string Sha256Of(Stream stream) => Convert.ToHexStringLower(SHA256.HashData(stream));

    async Task DownloadAsync(Release release, ReleaseAsset asset, string path)
    {
        var url = $"https://github.com/{release.Repository}/releases/download/{release.Tag}/{asset.Name}";
        using var response = await this.http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        this.log.WriteLine($"GET {url} -> {(int)response.StatusCode} {GitHubApi.TrackingIds(response)}");
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException(
                $"Downloading {url} failed with {(int)response.StatusCode}: {GitHubApi.Excerpt(body)}");
        }

        await using (var file = File.Create(path))
        {
            await response.Content.CopyToAsync(file);
        }
        using var written = File.OpenRead(path);
        var actual = Sha256Of(written);
        if (actual != asset.Sha256)
        {
            throw new InvalidDataException($"SHA-256 mismatch for {url}: expected {asset.Sha256}, got {actual}.");
        }
    }

    void Extract(ReleaseAsset asset, string archive, string output, string staged)
    {
        var sources = asset.Files.Keys.Select(k => k.Replace('/', Path.DirectorySeparatorChar)).ToList();
        var start = new ProcessStartInfo(this.sevenZipPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[] { "x", archive, "-o" + output, "-y" }.Concat(sources))
        {
            start.ArgumentList.Add(argument);
        }
        using var process = Process.Start(start)
            ?? throw new InvalidOperationException($"Could not start '{this.sevenZipPath}'.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"'{this.sevenZipPath}' failed to extract {asset.Name} (exit code {process.ExitCode}):\n{stdout.Result}{stderr}");
        }

        foreach (var (source, target) in asset.Files)
        {
            var extracted = Path.Combine(output, source.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(extracted))
            {
                throw new InvalidDataException($"{asset.Name} doesn't contain '{source}'.");
            }
            File.Copy(extracted, Path.Combine(staged, target));
        }
    }
}
