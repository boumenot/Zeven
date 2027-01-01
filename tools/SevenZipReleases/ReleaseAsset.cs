namespace Zeven.SevenZipReleases;

/// <summary>One downloadable release asset and the files extracted from it.</summary>
/// <param name="Pattern">Regex that matches this asset's name in any release, used to find it in the latest one.</param>
/// <param name="Files">Path inside the asset mapped to the file name written to the destination.</param>
public sealed record ReleaseAsset(string Pattern, string Name, string Sha256,
        IReadOnlyDictionary<string, string> Files);
