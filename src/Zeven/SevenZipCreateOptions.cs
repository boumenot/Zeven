namespace Zeven;

public class SevenZipCreateOptions : IArchiveCreateOptions
{
    /// <summary>Compression level 0-9.</summary>
    public int? Level { get; init; }

    /// <summary>Compression method: "LZMA2", "PPMd", "Zstd", "BZip2", "Deflate", "Copy".</summary>
    public string? Method { get; init; }

    public bool? Solid { get; init; }

    public int? NumThreads { get; init; }

    /// <summary>Encrypt file names in addition to content.</summary>
    public bool? EncryptHeaders { get; init; }

    public IEnumerable<(string Name, PropertyValue Value)> GetProperties()
    {
        if (this.Level.HasValue) { yield return (ArchivePropName.Level, (uint)this.Level.Value); }
        if (this.Method != null) { yield return (ArchivePropName.Method, this.Method); }
        if (this.Solid.HasValue) { yield return (ArchivePropName.Solid, this.Solid.Value); }
        if (this.NumThreads.HasValue) { yield return (ArchivePropName.NumThreads, (uint)this.NumThreads.Value); }
        if (this.EncryptHeaders.HasValue) { yield return (ArchivePropName.EncryptHeaders, this.EncryptHeaders.Value); }
    }
}
