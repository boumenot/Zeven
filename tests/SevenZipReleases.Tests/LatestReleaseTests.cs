using Zeven.SevenZipReleases;

namespace Zeven.SevenZipReleases.Tests;

public class LatestReleaseTests
{
    static readonly Release Pinned = new("7-Zip", "ip7z/7zip", "26.07", "Requires!=7-Zip-ZS",
    [
        new ReleaseAsset("^7z[0-9]+-x64\\.exe$", "7z2607-x64.exe", new string('1', 64),
            new Dictionary<string, string> { ["7z.dll"] = "7z.dll" }),
        new ReleaseAsset("^7z[0-9]+-extra\\.7z$", "7z2607-extra.7z", new string('2', 64),
            new Dictionary<string, string> { ["x64/7za.exe"] = "7za.exe" }),
    ]);

    static string LatestReleaseResponse(string assets) => $$"""
        { "tag_name": "26.08", "name": "7-Zip 26.08", "assets": [ {{assets}} ] }
        """;

    const string Assets = """
        { "name": "7z2608-arm64.exe", "digest": "sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" },
        { "name": "7z2608-x64.exe", "digest": "sha256:bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb" },
        { "name": "7z2608-x64.msi", "digest": "sha256:cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc" },
        { "name": "7z2608-extra.7z", "digest": "sha256:dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd" }
        """;

    [Fact]
    public void Resolve_PicksMatchingAssetsWithTheirDigests()
    {
        var latest = LatestRelease.Resolve(Pinned, LatestReleaseResponse(Assets));

        Assert.Equal("26.08", latest.Tag);
        Assert.Equal(["7z2608-x64.exe", "7z2608-extra.7z"], latest.Assets.Select(a => a.Name));
        Assert.Equal([new string('b', 64), new string('d', 64)], latest.Assets.Select(a => a.Sha256));
        Assert.Equal(Pinned.Assets.Select(a => a.Files), latest.Assets.Select(a => a.Files));
        Assert.Equal(Pinned.TestFilter, latest.TestFilter);
    }

    [Fact]
    public void Resolve_NoMatchingAsset_Throws()
    {
        var json = LatestReleaseResponse(Assets.Replace("7z2608-extra.7z", "7z2608-extras.zip"));

        var ex = Assert.Throws<InvalidDataException>(() => LatestRelease.Resolve(Pinned, json));
        Assert.Contains("found 0", ex.Message);
    }

    [Fact]
    public void Resolve_AmbiguousAsset_Throws()
    {
        var json = LatestReleaseResponse(Assets + """
            , { "name": "7z26080-x64.exe", "digest": "sha256:eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee" }
            """);

        var ex = Assert.Throws<InvalidDataException>(() => LatestRelease.Resolve(Pinned, json));
        Assert.Contains("found 2", ex.Message);
    }

    [Fact]
    public void Resolve_AssetWithoutDigest_Throws()
    {
        var json = LatestReleaseResponse(Assets.Replace(
            "\"digest\": \"sha256:bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb\"", "\"digest\": null"));

        var ex = Assert.Throws<InvalidDataException>(() => LatestRelease.Resolve(Pinned, json));
        Assert.Contains("no SHA-256 digest", ex.Message);
    }
}
