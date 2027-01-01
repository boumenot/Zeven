using System.Text.Json;

namespace Zeven.SevenZipReleases;

public sealed record InstallMarker(string Fingerprint, bool Complete,
        IReadOnlyDictionary<string, string[]> Sha256ByFile)
{
    public const string FileName = ".7zip-release";

    static readonly InstallMarker Unreadable = new("", false, new Dictionary<string, string[]>());

    public static InstallMarker? Read(string directory)
    {
        var path = Path.Combine(directory, FileName);
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            var marker = JsonSerializer.Deserialize<InstallMarker>(File.ReadAllText(path));
            return marker?.Sha256ByFile is null || marker.Fingerprint is null ? Unreadable : marker;
        }
        catch (JsonException)
        {
            return Unreadable;
        }
    }

    public static InstallMarker Pending(string fingerprint, InstallMarker? previous,
            IReadOnlyDictionary<string, string> newSha256ByFile)
    {
        var accepted = newSha256ByFile.ToDictionary(p => p.Key, p =>
            (previous?.Sha256ByFile.GetValueOrDefault(p.Key) ?? []).Append(p.Value).Distinct().ToArray());
        return new InstallMarker(fingerprint, false, CarryForward(previous, accepted));
    }

    public static InstallMarker Completed(string fingerprint, InstallMarker? previous,
            IReadOnlyDictionary<string, string> sha256ByFile) =>
        new(fingerprint, true, CarryForward(previous, sha256ByFile.ToDictionary(p => p.Key, p => new[] { p.Value })));

    // A file the new release no longer ships stays on disk, so the marker keeps owning it.
    static Dictionary<string, string[]> CarryForward(InstallMarker? previous, Dictionary<string, string[]> accepted)
    {
        foreach (var (file, hashes) in previous?.Sha256ByFile ?? new Dictionary<string, string[]>())
        {
            accepted.TryAdd(file, hashes);
        }
        return accepted;
    }

    public void Write(string directory)
    {
        var path = Path.Combine(directory, FileName);
        var temporary = UniqueSibling(path);
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew))
            {
                JsonSerializer.Serialize(stream, this);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public static string UniqueSibling(string path) => $"{path}.{Guid.NewGuid():N}.tmp";

    public bool Owns(string directory, string file)
    {
        var path = Path.Combine(directory, file);
        if (!File.Exists(path))
        {
            return true;
        }
        if (!this.Sha256ByFile.TryGetValue(file, out var hashes))
        {
            return false;
        }
        using var stream = File.OpenRead(path);
        return hashes.Contains(ReleaseInstaller.Sha256Of(stream));
    }
}
