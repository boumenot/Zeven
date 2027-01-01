namespace Zeven.SevenZipReleases;

public static class InstallDirectory
{
    public static InstallState Inspect(string directory, Release release)
    {
        var marker = InstallMarker.Read(directory);
        var present = release.OutputFiles.Where(f => File.Exists(Path.Combine(directory, f))).ToList();
        if (marker is null)
        {
            return present.Count == 0 ? InstallState.Missing : InstallState.Unmanaged;
        }
        if (!present.All(f => marker.Owns(directory, f)))
        {
            return InstallState.Unmanaged;
        }
        bool current = marker.Complete && marker.Fingerprint == release.Fingerprint
            && present.Count == release.OutputFiles.Count();
        return current ? InstallState.Current : InstallState.Stale;
    }
}
