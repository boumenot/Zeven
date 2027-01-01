namespace Zeven.SevenZipReleases;

public enum InstallState
{
    Missing,

    /// <summary>The files were extracted from exactly this pin.</summary>
    Current,

    /// <summary>The files were extracted by this tool from another pin, an install was interrupted, or some are gone.</summary>
    Stale,

    /// <summary>Some of the release's files are present but weren't put there by this tool, or were changed since.</summary>
    Unmanaged,
}
