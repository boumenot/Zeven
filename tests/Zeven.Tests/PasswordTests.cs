using Zeven;

namespace Zeven.Tests;

public class PasswordTests
{
    static string DllPath => TestPaths.DllPath;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Entries_ReportEncryption(bool encrypted)
    {
        const string fileName = "sample.txt";
        var files = new Dictionary<string, byte[]>
        {
            [fileName] = "Sample content"u8.ToArray(),
        };
        var password = encrypted ? "fixture-password" : null;

        using var lib = ZevenLibrary.Load(DllPath);
        using var archive = new MemoryStream();
        lib.CreateArchive("7z", archive, files, password: password);

        archive.Position = 0;
        using var handle = lib.OpenArchive("7z", archive, password: password);

        var entry = Assert.Single(handle.Entries);
        Assert.Equal(fileName, entry.Path);
        Assert.Equal(encrypted, entry.IsEncrypted);
    }

    [Fact]
    public void CreateEncrypted_RoundTrip_WithCorrectPassword()
    {
        var files = new Dictionary<string, byte[]>
        {
            ["secret.txt"] = "Top secret content!"u8.ToArray(),
        };
        const string password = "MyP@ssw0rd!";

        using var lib = ZevenLibrary.Load(DllPath);
        var format = lib.Formats.First(f => f.Name == "7z");

        byte[] archiveBytes;
        using (var outStream = new MemoryStream())
        {
            lib.CreateArchive(format.ClassId, outStream, files, password: password);
            archiveBytes = outStream.ToArray();
        }

        using var inStream = new MemoryStream(archiveBytes);
        using var handle = lib.OpenArchive(format.ClassId, inStream, password: password);

        var extracted = handle.ExtractAll();
        Assert.Equal(files["secret.txt"], extracted.Values.First());
    }

    [Fact]
    public void ExtractAll_WrongPassword_ThrowsWithEveryEntryFailed()
    {
        var files = new Dictionary<string, byte[]>
        {
            ["secret.txt"] = "Top secret!"u8.ToArray(),
        };

        using var lib = ZevenLibrary.Load(DllPath);
        var format = lib.Formats.First(f => f.Name == "7z");

        byte[] archiveBytes;
        using (var outStream = new MemoryStream())
        {
            lib.CreateArchive(format.ClassId, outStream, files, password: "correct");
            archiveBytes = outStream.ToArray();
        }

        using var inStream = new MemoryStream(archiveBytes);
        using var handle = lib.OpenArchive(format.ClassId, inStream, password: "wrong");

        var ex = Assert.Throws<ArchiveExtractionException>(() => handle.ExtractAll());
        Assert.All(ex.Failures, f => Assert.NotEqual(ExtractionResult.OK, f.Result));
    }
}
