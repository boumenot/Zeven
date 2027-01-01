namespace Zeven.Tests;

internal static class ZevenWireLayout
{
    public const int MagicSize = 4;
    public const int CodecIdSize = sizeof(ulong);
    public const int PropertyLengthSize = sizeof(ushort);
    public const int ReservedSize = 2;
    public const int CrcSize = sizeof(uint);
    public const int HeaderSizeWithoutProperties =
            MagicSize + CodecIdSize + PropertyLengthSize + ReservedSize + CrcSize;

    public const int ChunkHeaderSize = sizeof(long) + sizeof(long);
    public const int EndMarkerSize = ChunkHeaderSize;

    public const int PpmdPropertySize = sizeof(byte) + sizeof(uint);
}
