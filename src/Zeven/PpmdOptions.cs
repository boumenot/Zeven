using Zeven.Interop;

namespace Zeven;

/// <summary>
/// All properties except Level are optional — null means let 7-Zip decide.
/// </summary>
public class PpmdOptions : ICodecOptions
{
    public const int DefaultChunkSize = 16 * 1024 * 1024;

    public ulong CodecId => Interop.CodecId.Ppmd;

    /// <summary>Compression level 0-9. Default: 5.</summary>
    public int Level { get; init; } = 5;

    /// <summary>Model order (2-32).</summary>
    public int? Order { get; init; }

    /// <summary>Memory size in bytes for the PPMd model.</summary>
    public long? MemorySize { get; init; }

    /// <summary>Maximum uncompressed bytes per chunk. Default: 16 MB.</summary>
    public int ChunkSize { get; init; } = DefaultChunkSize;

    public Dictionary<uint, object> GetProperties()
    {
        var props = new Dictionary<uint, object>
        {
            [CoderPropId.Level] = (uint)this.Level
        };

        if (this.Order.HasValue)
        {
            props[CoderPropId.Order] = (uint)this.Order.Value;
        }
        if (this.MemorySize.HasValue)
        {
            props[CoderPropId.UsedMemorySize] = this.MemorySize.Value <= uint.MaxValue
                ? (object)(uint)this.MemorySize.Value
                : (object)(ulong)this.MemorySize.Value;
        }

        return props;
    }
}
