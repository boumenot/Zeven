namespace Zeven;

public class Lz4ArchiveCreateOptions : IArchiveCreateOptions
{
    public int? Level { get; init; }

    public int? NumThreads { get; init; }

    public IEnumerable<(string Name, PropertyValue Value)> GetProperties()
    {
        if (this.Level.HasValue) { yield return (ArchivePropName.Level, (uint)this.Level.Value); }
        if (this.NumThreads.HasValue) { yield return (ArchivePropName.NumThreads, (uint)this.NumThreads.Value); }
    }
}
