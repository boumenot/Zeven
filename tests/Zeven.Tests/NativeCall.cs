using Zeven.Interop;

namespace Zeven.Tests;

internal static class NativeCall
{
    public static int Read(ISequentialInStream stream, Span<byte> buffer, uint size,
            out uint processedSize)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, (uint)buffer.Length);
        // SAFETY: the pointer covers `buffer`, which holds at least `size` bytes (checked
        // above), and fixed keeps it pinned until Read returns.
        unsafe
        {
            fixed (byte* ptr = buffer)
            {
                return stream.Read((nint)ptr, size, out processedSize);
            }
        }
    }

    public static int Write(ISequentialOutStream stream, ReadOnlySpan<byte> data, uint size,
            out uint processedSize)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, (uint)data.Length);
        // SAFETY: the pointer covers `data`, which holds at least `size` bytes (checked
        // above), and fixed keeps it pinned until Write returns.
        unsafe
        {
            fixed (byte* ptr = data)
            {
                return stream.Write((nint)ptr, size, out processedSize);
            }
        }
    }

    public static int Seek(IInStream stream, long offset, SeekOrigin origin, out ulong newPosition)
    {
        ulong position = 0;
        int hr;
        // SAFETY: `position` is a local that outlives the call, and IInStream::Seek
        // writes at most one UInt64 through the pointer before returning.
        unsafe
        {
            hr = stream.Seek(offset, (uint)origin, (nint)(&position));
        }
        newPosition = position;
        return hr;
    }

    public static int Seek(IOutStream stream, long offset, SeekOrigin origin, out ulong newPosition)
    {
        ulong position = 0;
        int hr;
        // SAFETY: `position` is a local that outlives the call, and IOutStream::Seek
        // writes at most one UInt64 through the pointer before returning.
        unsafe
        {
            hr = stream.Seek(offset, (uint)origin, (nint)(&position));
        }
        newPosition = position;
        return hr;
    }
}
