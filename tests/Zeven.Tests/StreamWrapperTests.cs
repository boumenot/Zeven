using Zeven.Interop;

namespace Zeven.Tests;

public class InStreamWrapperTests
{
    [Fact]
    public void Read_ReturnsData()
    {
        byte[] sourceData = new byte[] { 1, 2, 3, 4, 5 };
        var stream = new MemoryStream(sourceData);
        var wrapper = new InStreamWrapper(stream);
        byte[] buffer = new byte[5];

        int hr = NativeCall.Read(wrapper, buffer, (uint)buffer.Length, out uint processed);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(5u, processed);
        Assert.Equal(sourceData, buffer);
    }

    [Fact]
    public void Read_ZeroSize_ReturnsZero()
    {
        var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var wrapper = new InStreamWrapper(stream);

        byte[] buffer = new byte[10];

        int hr = NativeCall.Read(wrapper, buffer, 0, out uint processed);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(0u, processed);
    }

    [Fact]
    public void Read_AtEnd_ReturnsZeroProcessed()
    {
        var stream = new MemoryStream();
        var wrapper = new InStreamWrapper(stream);
        byte[] buffer = new byte[10];

        int hr = NativeCall.Read(wrapper, buffer, (uint)buffer.Length, out uint processed);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(0u, processed);
    }

    [Fact]
    public void Seek_SetsPosition()
    {
        byte[] data = new byte[] { 0, 1, 2, 3, 4, 5 };
        var stream = new MemoryStream(data);
        var wrapper = new InStreamWrapper(stream);

        int hr = wrapper.Seek(3, (uint)SeekOrigin.Begin, nint.Zero);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(3, stream.Position);
    }

    [Fact]
    public void Seek_ReturnsNewPosition()
    {
        byte[] data = new byte[] { 0, 1, 2, 3, 4, 5 };
        var stream = new MemoryStream(data);
        var wrapper = new InStreamWrapper(stream);

        int hr = NativeCall.Seek(wrapper, 5, SeekOrigin.Begin, out ulong newPos);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(5UL, newPos);
    }
}

public class OutStreamWrapperTests
{
    [Fact]
    public void Write_WritesData()
    {
        var stream = new MemoryStream();
        var wrapper = new OutStreamWrapper(stream);
        byte[] dataToWrite = new byte[] { 10, 20, 30, 40, 50 };

        int hr = NativeCall.Write(wrapper, dataToWrite, (uint)dataToWrite.Length, out uint processed);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(5u, processed);
        Assert.Equal(dataToWrite, stream.ToArray());
    }

    [Fact]
    public void Write_ZeroSize_WritesNothing()
    {
        var stream = new MemoryStream();
        var wrapper = new OutStreamWrapper(stream);
        byte[] dataToWrite = new byte[] { 10, 20, 30 };

        int hr = NativeCall.Write(wrapper, dataToWrite, 0, out uint processed);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(0u, processed);
        Assert.Empty(stream.ToArray());
    }

    [Fact]
    public void Write_ProcessedSize_MatchesInput()
    {
        var stream = new MemoryStream();
        var wrapper = new OutStreamWrapper(stream);
        byte[] dataToWrite = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };

        int hr = NativeCall.Write(wrapper, dataToWrite, (uint)dataToWrite.Length, out uint processed);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal((uint)dataToWrite.Length, processed);
    }

    [Fact]
    public void Seek_SetsPosition()
    {
        var stream = new MemoryStream();
        var wrapper = new OutStreamWrapper(stream);
        byte[] dataToWrite = new byte[] { 1, 2, 3, 4, 5 };

        NativeCall.Write(wrapper, dataToWrite, (uint)dataToWrite.Length, out _);

        int hr = wrapper.Seek(2, (uint)SeekOrigin.Begin, nint.Zero);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(2, stream.Position);
    }

    [Fact]
    public void Seek_ReturnsNewPosition()
    {
        var stream = new MemoryStream();
        var wrapper = new OutStreamWrapper(stream);

        int hr = NativeCall.Seek(wrapper, 10, SeekOrigin.Begin, out ulong newPos);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(10UL, newPos);
    }

    [Fact]
    public void SetSize_SetsStreamLength()
    {
        var stream = new MemoryStream();
        var wrapper = new OutStreamWrapper(stream);

        int hr = wrapper.SetSize(100);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(100L, stream.Length);
    }

    [Fact]
    public void SetSize_Truncates()
    {
        var stream = new MemoryStream();
        var wrapper = new OutStreamWrapper(stream);
        byte[] dataToWrite = new byte[100];
        Array.Fill(dataToWrite, (byte)42);

        NativeCall.Write(wrapper, dataToWrite, (uint)dataToWrite.Length, out _);

        int hr = wrapper.SetSize(50);

        Assert.Equal(HResult.Ok, hr);
        Assert.Equal(50L, stream.Length);
    }
}
