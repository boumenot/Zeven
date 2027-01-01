using Zeven.Interop;

namespace Zeven;

public class Lz4Options : ICodecOptions
{
    public const int DefaultChunkSize = 16 * 1024 * 1024;

    public ulong CodecId => Interop.CodecId.Lz4;

    /// <summary>Compression level 1-12. Default: 3.</summary>
    public int Level { get; init; } = 3;

    /// <summary>Maximum uncompressed bytes per chunk. Default: 16 MB.</summary>
    public int ChunkSize { get; init; } = DefaultChunkSize;

    public Dictionary<uint, object> GetProperties()
    {
        var props = new Dictionary<uint, object>
        {
            [CoderPropId.Level] = (uint)this.Level
        };

        return props;
    }
}
