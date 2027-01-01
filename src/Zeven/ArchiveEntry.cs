namespace Zeven;

public record ArchiveEntry
{
    /// <summary>Zero-based index within the archive.</summary>
    public required uint Index { get; init; }

    public required string Path { get; init; }

    public bool IsDirectory { get; init; }

    /// <summary>Uncompressed size in bytes.</summary>
    public ulong Size { get; init; }

    /// <summary>Compressed size in bytes.</summary>
    public ulong PackedSize { get; init; }

    public DateTime? CreatedTime { get; init; }

    public DateTime? ModifiedTime { get; init; }

    public DateTime? AccessedTime { get; init; }

    public bool IsEncrypted { get; init; }

    /// <summary>CRC-32 checksum of the uncompressed data.</summary>
    public uint? Crc { get; init; }

    public string? Method { get; init; }
}
