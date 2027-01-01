namespace Zeven;

public class ZipCreateOptions : IArchiveCreateOptions
{
    /// <summary>Compression level 0-9.</summary>
    public int? Level { get; init; }

    /// <summary>Compression method: "Deflate", "Deflate64", "BZip2", "LZMA", "PPMd", "Copy".</summary>
    public string? Method { get; init; }

    public int? NumThreads { get; init; }

    public IEnumerable<(string Name, PropertyValue Value)> GetProperties()
    {
        if (this.Level.HasValue) { yield return (ArchivePropName.Level, (uint)this.Level.Value); }
        if (this.Method != null) { yield return (ArchivePropName.Method, this.Method); }
        if (this.NumThreads.HasValue) { yield return (ArchivePropName.NumThreads, (uint)this.NumThreads.Value); }
    }
}
