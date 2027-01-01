using System.Text;
using Zeven.SevenZipReleases;

namespace Zeven.SevenZipReleases.Tests;

public class ReleaseCatalogTests
{
    const string ValidAsset = """
        { "pattern": "^7z[0-9]+-x64\\.exe$", "name": "7z2607-x64.exe",
          "sha256": "8e060d5a418d7f546bfe731676c8eccf7955f529f17b15a33bf4059200c37e49",
          "files": { "7z.dll": "7z.dll", "x64/7za.exe": "7za.exe" } }
        """;

    static ReleaseCatalog Load(string json) => ReleaseCatalog.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    static string Catalog(string asset, string tag = "26.07") => $$"""
        { "releases": [ { "name": "7-Zip", "repository": "ip7z/7zip", "tag": "{{tag}}", "assets": [ {{asset}} ] } ] }
        """;

    [Fact]
    public void Load_RepositoryCatalog_Succeeds()
    {
        var catalog = ReleaseCatalog.Load(Path.Combine(AppContext.BaseDirectory, "7zip-releases.json"));

        Assert.Contains(catalog.Releases, r => r.Name == "7-Zip-ZS" && r.TestFilter is null);
        Assert.Contains(catalog.Releases, r => r.Name == "7-Zip" && r.TestFilter == "Requires!=7-Zip-ZS");
    }

    [Fact]
    public void Load_ValidAsset_ParsesFileMapping()
    {
        var release = Load(Catalog(ValidAsset)).Find("7-Zip");

        Assert.Equal(["7z.dll", "7za.exe"], release.OutputFiles);
        Assert.Equal("ip7z/7zip@26.07\n7z2607-x64.exe 8e060d5a418d7f546bfe731676c8eccf7955f529f17b15a33bf4059200c37e49",
            release.Fingerprint);
    }

    [Theory]
    [InlineData("8E060D5A418D7F546BFE731676C8ECCF7955F529F17B15A33BF4059200C37E49")]
    [InlineData("8e060d5a")]
    public void Load_MalformedSha256_Throws(string sha256)
    {
        var asset = ValidAsset.Replace("8e060d5a418d7f546bfe731676c8eccf7955f529f17b15a33bf4059200c37e49", sha256);

        var ex = Assert.Throws<InvalidDataException>(() => Load(Catalog(asset)));
        Assert.Contains("SHA-256", ex.Message);
    }

    [Fact]
    public void Load_AssetNameNotMatchingPattern_Throws()
    {
        var asset = ValidAsset.Replace("\"7z2607-x64.exe\"", "\"7z2607-arm64.exe\"");

        var ex = Assert.Throws<InvalidDataException>(() => Load(Catalog(asset)));
        Assert.Contains("pattern", ex.Message);
    }

    [Fact]
    public void Load_ReleaseWithout7zaExe_Throws()
    {
        var asset = ValidAsset.Replace(", \"x64/7za.exe\": \"7za.exe\"", "");

        var ex = Assert.Throws<InvalidDataException>(() => Load(Catalog(asset)));
        Assert.Contains("7za.exe", ex.Message);
    }

    [Fact]
    public void Find_UnknownRelease_NamesKnownReleases()
    {
        var ex = Assert.Throws<ArgumentException>(() => Load(Catalog(ValidAsset)).Find("7-Zip-NOPE"));
        Assert.Contains("7-Zip", ex.Message);
    }
}
