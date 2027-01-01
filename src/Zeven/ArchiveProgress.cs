namespace Zeven;

public readonly record struct ArchiveProgress(
    ulong TotalBytes,
    ulong CompletedBytes,
    string? CurrentPath = null,
    uint? CurrentIndex = null);
