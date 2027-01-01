using Zeven.SevenZipReleases;

namespace Zeven.SevenZipReleases.Tests;

public sealed class InstallDirectoryTests : IDisposable
{
    static readonly Release Pinned = new("7-Zip", "ip7z/7zip", "26.07", null,
    [
        new ReleaseAsset("^x$", "x", new string('1', 64),
            new Dictionary<string, string> { ["7z.dll"] = "7z.dll", ["7za.exe"] = "7za.exe" }),
    ]);

    readonly string directory = Path.Combine(Path.GetTempPath(), "zeven-7zip-test-" + Guid.NewGuid().ToString("N"));

    public InstallDirectoryTests()
    {
        Directory.CreateDirectory(this.directory);
    }

    public void Dispose()
    {
        Directory.Delete(this.directory, recursive: true);
    }

    void Write(params string[] names)
    {
        foreach (var name in names)
        {
            File.WriteAllText(Path.Combine(this.directory, name), ContentOf(name));
        }
    }

    static string ContentOf(string name) => name;

    static string HashOf(string content) =>
        ReleaseInstaller.Sha256Of(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content)));

    void WriteMarker(Release release, bool complete = true)
    {
        var hashes = release.OutputFiles.ToDictionary(f => f, f => HashOf(ContentOf(f)));
        var marker = complete
            ? InstallMarker.Completed(release.Fingerprint, null, hashes)
            : InstallMarker.Pending(release.Fingerprint, null, hashes);
        marker.Write(this.directory);
    }

    [Fact]
    public void Inspect_EmptyDirectory_IsMissing()
    {
        Assert.Equal(InstallState.Missing, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Fact]
    public void Inspect_NonexistentDirectory_IsMissing()
    {
        Assert.Equal(InstallState.Missing, InstallDirectory.Inspect(Path.Combine(this.directory, "absent"), Pinned));
    }

    [Fact]
    public void Inspect_FilesWithoutMarker_IsUnmanaged()
    {
        this.Write("7za.exe");

        Assert.Equal(InstallState.Unmanaged, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Fact]
    public void Inspect_FilesWithMatchingMarker_IsCurrent()
    {
        this.Write("7z.dll", "7za.exe");
        this.WriteMarker(Pinned);

        Assert.Equal(InstallState.Current, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Fact]
    public void Inspect_MarkerFromOtherPin_IsStale()
    {
        this.Write("7z.dll", "7za.exe");
        this.WriteMarker(Pinned with { Tag = "26.06" });

        Assert.Equal(InstallState.Stale, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Fact]
    public void Inspect_MarkerWithMissingFile_IsStale()
    {
        this.Write("7z.dll");
        this.WriteMarker(Pinned);

        Assert.Equal(InstallState.Stale, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Fact]
    public void Inspect_MarkerWithoutFiles_IsStale()
    {
        this.WriteMarker(Pinned);

        Assert.Equal(InstallState.Stale, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Fact]
    public void Inspect_FileChangedSinceInstall_IsUnmanaged()
    {
        this.Write("7z.dll", "7za.exe");
        this.WriteMarker(Pinned);
        File.WriteAllText(Path.Combine(this.directory, "7z.dll"), "user build");

        Assert.Equal(InstallState.Unmanaged, InstallDirectory.Inspect(this.directory, Pinned));
        Assert.Equal(InstallState.Unmanaged, InstallDirectory.Inspect(this.directory, Pinned with { Tag = "26.08" }));
    }

    [Fact]
    public void Inspect_InterruptedInstall_IsStale()
    {
        this.Write("7z.dll", "7za.exe");
        this.WriteMarker(Pinned, complete: false);

        Assert.Equal(InstallState.Stale, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Theory]
    [InlineData("ip7z/7zip@26.07")]
    [InlineData("{\"Fingerprint\":\"ip7z/7zip@26.07\",\"Complete\":true}")]
    [InlineData("null")]
    public void Inspect_UnreadableMarker_IsUnmanaged(string markerText)
    {
        this.Write("7z.dll");
        File.WriteAllText(Path.Combine(this.directory, InstallMarker.FileName), markerText);

        Assert.Equal(InstallState.Unmanaged, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Fact]
    public void Inspect_RefreshInterruptedAfterOneFile_IsStale()
    {
        var previous = InstallMarker.Completed("old", null,
            Pinned.OutputFiles.ToDictionary(f => f, f => HashOf("old " + f)));
        var newHashes = Pinned.OutputFiles.ToDictionary(f => f, f => HashOf(ContentOf(f)));
        InstallMarker.Pending(Pinned.Fingerprint, previous, newHashes).Write(this.directory);
        File.WriteAllText(Path.Combine(this.directory, "7z.dll"), ContentOf("7z.dll"));
        File.WriteAllText(Path.Combine(this.directory, "7za.exe"), "old 7za.exe");

        Assert.Equal(InstallState.Stale, InstallDirectory.Inspect(this.directory, Pinned));
    }

    [Fact]
    public void Inspect_FileDroppedByIntermediatePin_StaysOwned()
    {
        var files = new Dictionary<string, string>(Pinned.Assets[0].Files) { ["7z.exe"] = "7z.exe" };
        var withExe = Pinned with { Assets = [Pinned.Assets[0] with { Files = files }] };
        this.Write("7z.dll", "7za.exe", "7z.exe");
        var first = InstallMarker.Completed(withExe.Fingerprint, null,
            withExe.OutputFiles.ToDictionary(f => f, f => HashOf(ContentOf(f))));
        var newHashes = Pinned.OutputFiles.ToDictionary(f => f, f => HashOf(ContentOf(f)));
        InstallMarker.Completed("ip7z/7zip@26.08", first, newHashes).Write(this.directory);

        Assert.Equal(InstallState.Stale, InstallDirectory.Inspect(this.directory, withExe with { Tag = "26.09" }));
    }

    [Fact]
    public void MarkerWrite_ExistingTemporaryFile_IsUntouched()
    {
        var userFile = Path.Combine(this.directory, InstallMarker.FileName + ".tmp");
        File.WriteAllText(userFile, "user data");

        this.WriteMarker(Pinned);

        Assert.Equal("user data", File.ReadAllText(userFile));
        Assert.Equal(Pinned.Fingerprint, InstallMarker.Read(this.directory)?.Fingerprint);
    }
}
