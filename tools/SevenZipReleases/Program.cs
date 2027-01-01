using Zeven.SevenZipReleases;

const string Usage = """
    Usage:
      zeven-7zip fetch <release> <destination> [--7z <path>] [--catalog <path>]
          Download a pinned release, check its SHA-256 and extract 7z.dll, 7za.exe and 7z.exe.
      zeven-7zip test-filter <release> [--catalog <path>]
          Print the dotnet test filter for a release, or nothing if it runs every test.
      zeven-7zip latest [--cache <dir>] [--7z <path>] [--catalog <path>]
          Test the built Release CLI demo and test suite against each repository's latest release.
    """;

var positional = new List<string>();
var options = new Dictionary<string, string>
{
    ["--catalog"] = Path.Combine("tools", "7zip-releases.json"),
    ["--7z"] = ReleaseInstaller.DefaultSevenZipPath,
    ["--cache"] = Path.Combine(".7z", "latest"),
};
for (int i = 0; i < args.Length; i++)
{
    if (options.ContainsKey(args[i]) && i + 1 < args.Length)
    {
        options[args[i]] = args[++i];
    }
    else if (args[i].StartsWith("--", StringComparison.Ordinal))
    {
        Console.Error.WriteLine($"Unknown or incomplete option '{args[i]}'.\n{Usage}");
        return 2;
    }
    else
    {
        positional.Add(args[i]);
    }
}

try
{
    var catalog = ReleaseCatalog.Load(options["--catalog"]);
    switch (positional)
    {
        case ["fetch", var name, var destination]:
            {
                using var http = GitHubApi.CreateClient();
                var installer = new ReleaseInstaller(http, options["--7z"], Console.Out);
                await installer.InstallAsync(catalog.Find(name), destination);
                return 0;
            }
        case ["test-filter", var name]:
            Console.WriteLine(catalog.Find(name).TestFilter ?? "");
            return 0;
        case ["latest"]:
            {
                var cache = options["--cache"];
                Directory.CreateDirectory(cache);
                using var runLog = new StreamWriter(Path.Combine(cache, "latest.log"), append: true);
                using var log = new TeeWriter(Console.Out, runLog);
                using var http = GitHubApi.CreateClient();
                var verifier = new LatestVerifier(catalog, new GitHubApi(http, log),
                    new ReleaseInstaller(http, options["--7z"], log), cache, log);
                return await verifier.RunAsync() ? 0 : 1;
            }
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
catch (Exception e) when (e is ArgumentException or HttpRequestException or InvalidDataException
        or InvalidOperationException or IOException or UnauthorizedAccessException or TaskCanceledException
        or System.Text.Json.JsonException)
{
    Console.Error.WriteLine($"error: {e.Message}");
    return 1;
}
