using System.Text.Json;
using System.Text.RegularExpressions;

namespace Zeven.SevenZipReleases;

public static class LatestRelease
{
    public static Release Resolve(Release pinned, string githubReleaseJson)
    {
        using var document = JsonDocument.Parse(githubReleaseJson);
        var root = document.RootElement;
        var tag = root.GetProperty("tag_name").GetString()
            ?? throw new InvalidDataException($"{pinned.Repository}: latest release has no tag.");
        var published = root.GetProperty("assets").EnumerateArray()
            .Select(a => (
                Name: a.GetProperty("name").GetString() ?? "",
                Digest: a.TryGetProperty("digest", out var d) ? d.GetString() : null))
            .ToList();

        var assets = pinned.Assets.Select(asset =>
        {
            var matches = published.Where(p => Regex.IsMatch(p.Name, asset.Pattern)).ToList();
            if (matches.Count != 1)
            {
                throw new InvalidDataException(
                    $"{pinned.Repository} {tag}: expected one asset matching '{asset.Pattern}', found " +
                    $"{matches.Count} ({string.Join(", ", matches.Select(m => m.Name))}).");
            }
            var (name, digest) = matches[0];
            if (digest is null || !Regex.IsMatch(digest, "^sha256:[0-9a-f]{64}$"))
            {
                throw new InvalidDataException(
                    $"{pinned.Repository} {tag}: asset '{name}' has no SHA-256 digest ('{digest}').");
            }
            return asset with { Name = name, Sha256 = digest["sha256:".Length..] };
        }).ToList();

        return pinned with { Tag = tag, Assets = assets };
    }
}
