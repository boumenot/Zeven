using Zeven.Interop;

namespace Zeven;

public class Lz4Options : ICodecOptions
{
    public const int DefaultChunkSize = 16 * 1024 * 1024;

    private const int MinLevel = 1;
    private const int MaxLevel = 12;

    public ulong CodecId => Interop.CodecId.Lz4;

    /// <summary>Compression level 1-12. Default: 3.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 1-12.</exception>
    public int Level
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinLevel);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxLevel);
            field = value;
        }
    } = 3;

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
