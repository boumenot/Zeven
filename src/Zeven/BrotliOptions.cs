using Zeven.Interop;

namespace Zeven;

public class BrotliOptions : ICodecOptions
{
    public const int DefaultChunkSize = 16 * 1024 * 1024;

    public ulong CodecId => Interop.CodecId.Brotli;

    /// <summary>Compression level 0-11. Default: 3.</summary>
    public int Level { get; init; } = 3;

    /// <summary>Maximum uncompressed bytes per chunk. Default: 16 MB.</summary>
    public int ChunkSize { get; init; } = DefaultChunkSize;

    public IReadOnlyDictionary<CoderPropId, PropertyValue> GetProperties()
    {
        var props = new Dictionary<CoderPropId, PropertyValue>
        {
            [CoderPropId.Level] = (uint)this.Level
        };

        return props;
    }
}
