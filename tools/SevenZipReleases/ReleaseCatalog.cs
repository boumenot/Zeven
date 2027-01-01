using System.Text.Json;
using System.Text.RegularExpressions;

namespace Zeven.SevenZipReleases;

public sealed class ReleaseCatalog
{
    static readonly string[] RequiredFiles = ["7z.dll", "7za.exe"];
    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    ReleaseCatalog(IReadOnlyList<Release> releases)
    {
        this.Releases = releases;
    }

    public IReadOnlyList<Release> Releases { get; }

    public static ReleaseCatalog Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static ReleaseCatalog Load(Stream stream)
    {
        var document = JsonSerializer.Deserialize<CatalogDocument>(stream, JsonOptions)
            ?? throw new InvalidDataException("Release catalog is empty.");
        var releases = document.Releases ?? throw new InvalidDataException("Release catalog has no 'releases'.");
        foreach (var release in releases)
        {
            Validate(release);
        }
        var duplicate = releases.GroupBy(r => r.Name).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidDataException($"Release '{duplicate.Key}' appears more than once.");
        }
        return new ReleaseCatalog(releases);
    }

    public Release Find(string name) =>
        this.Releases.FirstOrDefault(r => r.Name == name)
            ?? throw new ArgumentException(
                $"Unknown release '{name}'. Known: {string.Join(", ", this.Releases.Select(r => r.Name))}.");

    static void Validate(Release release)
    {
        if (string.IsNullOrWhiteSpace(release.Name) || string.IsNullOrWhiteSpace(release.Tag)
                || !Regex.IsMatch(release.Repository ?? "", "^[^/\\s]+/[^/\\s]+$"))
        {
            throw new InvalidDataException(
                $"Release '{release.Name}' needs a name, a tag and an 'owner/repo' repository.");
        }
        if (release.Assets is null || release.Assets.Count == 0)
        {
            throw new InvalidDataException($"Release '{release.Name}' has no assets.");
        }
        foreach (var asset in release.Assets)
        {
            if (!Regex.IsMatch(asset.Sha256 ?? "", "^[0-9a-f]{64}$"))
            {
                throw new InvalidDataException(
                    $"Asset '{asset.Name}' of '{release.Name}' needs a lowercase hex SHA-256.");
            }
            if (asset.Name is null || asset.Pattern is null || !Regex.IsMatch(asset.Name, asset.Pattern))
            {
                throw new InvalidDataException(
                    $"Asset '{asset.Name}' of '{release.Name}' doesn't match its pattern '{asset.Pattern}'.");
            }
            if (asset.Files is null || asset.Files.Count == 0)
            {
                throw new InvalidDataException($"Asset '{asset.Name}' of '{release.Name}' extracts no files.");
            }
        }
        var outputs = release.OutputFiles.ToList();
        var missing = RequiredFiles.Except(outputs).ToList();
        if (missing.Count > 0 || outputs.Distinct(StringComparer.OrdinalIgnoreCase).Count() != outputs.Count)
        {
            throw new InvalidDataException(
                $"Release '{release.Name}' must extract each file once, including {string.Join(" and ", RequiredFiles)}.");
        }
    }

    sealed record CatalogDocument(List<Release>? Releases);
}
