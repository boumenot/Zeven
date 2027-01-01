namespace Zeven.SevenZipReleases;

public sealed record Release(string Name, string Repository, string Tag, string? TestFilter,
        IReadOnlyList<ReleaseAsset> Assets)
{
    public IEnumerable<string> OutputFiles => this.Assets.SelectMany(a => a.Files.Values);

    public string Fingerprint =>
        string.Join('\n', this.Assets.Select(a => $"{a.Name} {a.Sha256}").Prepend($"{this.Repository}@{this.Tag}"));
}
