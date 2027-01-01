using System.Diagnostics;

namespace Zeven.SevenZipReleases;

public sealed class LatestVerifier
{
    readonly ReleaseCatalog catalog;
    readonly GitHubApi gitHub;
    readonly ReleaseInstaller installer;
    readonly string cacheRoot;
    readonly TextWriter log;

    public LatestVerifier(ReleaseCatalog catalog, GitHubApi gitHub, ReleaseInstaller installer,
            string cacheRoot, TextWriter log)
    {
        this.catalog = catalog;
        this.gitHub = gitHub;
        this.installer = installer;
        this.cacheRoot = cacheRoot;
        this.log = log;
    }

    public async Task<bool> RunAsync()
    {
        var results = new List<string>();
        bool passed = true;
        foreach (var pinned in this.catalog.Releases)
        {
            try
            {
                var latest = LatestRelease.Resolve(pinned, await this.gitHub.LatestReleaseJsonAsync(pinned.Repository));
                var directory = Path.Combine(this.cacheRoot, latest.Name, SafeDirectoryName(latest.Tag));
                if (await this.installer.InstallAsync(latest, directory) == InstallState.Unmanaged)
                {
                    throw new InvalidOperationException($"'{directory}' holds files this tool didn't write.");
                }

                var dll = Path.Combine(directory, "7z.dll");
                this.log.WriteLine($"=== {latest.Name} {latest.Tag}: CLI demo");
                bool demo = Run(dll, "run", "--project", "src/Zeven.Cli", "--configuration", "Release", "--no-build");
                this.log.WriteLine($"=== {latest.Name} {latest.Tag}: tests{(latest.TestFilter is null ? "" : $" ({latest.TestFilter})")}");
                string[] filter = latest.TestFilter is null ? [] : ["--filter", latest.TestFilter];
                bool tests = Run(dll, ["test", "Zeven.slnx", "--configuration", "Release", "--no-build", .. filter]);

                passed &= demo && tests;
                var pin = latest.Tag == pinned.Tag ? "same as pin" : $"pin is {pinned.Tag}";
                var digests = string.Join(", ", latest.Assets.Select(a => $"{a.Name} sha256:{a.Sha256}"));
                results.Add($"{latest.Name} {latest.Tag} ({pin}): demo {Verdict(demo)}, tests {Verdict(tests)}; {digests}");
            }
            catch (Exception e) when (e is HttpRequestException or InvalidDataException or InvalidOperationException
                    or IOException or UnauthorizedAccessException or TaskCanceledException)
            {
                passed = false;
                results.Add($"{pinned.Name}: error: {e.Message}");
            }
        }

        this.log.WriteLine();
        this.log.WriteLine("Latest 7-Zip releases:");
        foreach (var result in results)
        {
            this.log.WriteLine("  " + result);
        }
        return passed;
    }

    static string Verdict(bool passed) => passed ? "passed" : "FAILED";

    static string SafeDirectoryName(string tag) =>
        string.Concat(tag.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    static bool Run(string dllPath, params string[] dotnetArguments)
    {
        var start = new ProcessStartInfo("dotnet");
        foreach (var argument in dotnetArguments)
        {
            start.ArgumentList.Add(argument);
        }
        start.Environment["ZEVEN_7Z_DLL_PATH"] = Path.GetFullPath(dllPath);
        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Could not start 'dotnet'.");
        process.WaitForExit();
        return process.ExitCode == 0;
    }
}
