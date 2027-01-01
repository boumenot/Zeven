using System.Buffers;
using System.IO.Compression;
using Zeven.Interop;

namespace Zeven;

/// <summary>
/// Incremental compression or decompression using the Zeven chunked wire format.
/// Compress mode compresses each ChunkSize block, or a partial block on Flush, as an
/// independent chunk. Decompress mode reads and validates the stream header in the
/// constructor.
/// </summary>
public class ZevenStream<TOptions> : Stream where TOptions : ICodecOptions, new()
{
    private readonly Stream innerStream;
    private readonly bool leaveOpen;
    private readonly ModeState state;
    private bool disposed;

    public ZevenStream(Stream stream, CompressionMode mode, bool leaveOpen = false)
        : this(stream, mode, default, leaveOpen) { }

    public ZevenStream(Stream stream, CompressionMode mode, TOptions? options,
            bool leaveOpen = false)
    {
        this.innerStream = stream;
        this.leaveOpen = leaveOpen;
        this.state = mode == CompressionMode.Compress
            ? new CompressState(stream, options ?? new TOptions())
            : new DecompressState(stream);
    }

    public override bool CanRead => this.state is DecompressState && !this.disposed;
    public override bool CanWrite => this.state is CompressState && !this.disposed;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (this.state is not DecompressState decompress)
        {
            throw new InvalidOperationException("Cannot read in compress mode");
        }
        ObjectDisposedException.ThrowIf(this.disposed, this);

        return decompress.Read(buffer, offset, count);
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        if (this.state is not CompressState compress)
        {
            throw new InvalidOperationException("Cannot write in decompress mode");
        }
        ObjectDisposedException.ThrowIf(this.disposed, this);

        compress.Write(buffer, offset, count);
    }

    public override void Flush()
    {
        if (this.state is CompressState compress && !this.disposed)
        {
            compress.FlushChunk();
        }
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (this.disposed)
        {
            base.Dispose(disposing);
            return;
        }
        this.disposed = true;

        if (disposing)
        {
            try
            {
                if (this.state is CompressState compress)
                {
                    compress.Finish();
                }
            }
            finally
            {
                this.state.ReleaseBuffers();

                if (!this.leaveOpen)
                {
                    this.innerStream.Dispose();
                }
            }
        }

        base.Dispose(disposing);
    }

    private abstract class ModeState
    {
        public abstract void ReleaseBuffers();
    }

    private sealed class CompressState : ModeState
    {
        private readonly Stream output;
        private readonly TOptions options;
        private readonly byte[] propertyHeader;
        private readonly int chunkSize;
        private byte[]? chunkBuffer;
        private int chunkBufferUsed;
        private bool headerWritten;

        public CompressState(Stream output, TOptions options)
        {
            this.output = output;
            this.options = options;
            this.propertyHeader = Codec.CapturePropertyHeader(options);
            this.chunkSize = options.ChunkSize;
            if (this.chunkSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options), "ChunkSize must be positive.");
            }
            this.chunkBuffer = ArrayPool<byte>.Shared.Rent(this.chunkSize);
        }

        private byte[] ChunkBuffer =>
            this.chunkBuffer ?? throw new ObjectDisposedException(nameof(ZevenStream<TOptions>));

        public void Write(byte[] buffer, int offset, int count)
        {
            while (count > 0)
            {
                int space = this.chunkSize - this.chunkBufferUsed;
                int toCopy = Math.Min(space, count);
                Buffer.BlockCopy(buffer, offset, this.ChunkBuffer, this.chunkBufferUsed, toCopy);
                this.chunkBufferUsed += toCopy;
                offset += toCopy;
                count -= toCopy;

                if (this.chunkBufferUsed == this.chunkSize)
                {
                    this.FlushChunk();
                }
            }
        }

        public void FlushChunk()
        {
            if (this.chunkBufferUsed == 0)
            {
                return;
            }

            this.WriteHeaderOnce();

            using var inputStream = new MemoryStream(
                this.ChunkBuffer, 0, this.chunkBufferUsed, writable: false);
            using var compressed = new MemoryStream();
            Codec.CompressBlock(this.options, inputStream, compressed);

            ZevenFormat.WriteChunk(this.output, this.chunkBufferUsed,
                    compressed.GetBuffer().AsSpan(0, (int)compressed.Length));

            this.chunkBufferUsed = 0;
        }

        public void Finish()
        {
            this.FlushChunk();
            this.WriteHeaderOnce();
            ZevenFormat.WriteEndMarker(this.output);
        }

        public override void ReleaseBuffers()
        {
            if (this.chunkBuffer != null)
            {
                ArrayPool<byte>.Shared.Return(this.chunkBuffer);
                this.chunkBuffer = null;
            }
        }

        private void WriteHeaderOnce()
        {
            if (!this.headerWritten)
            {
                ZevenFormat.WriteHeader(this.output, this.options.CodecId, this.propertyHeader);
                this.headerWritten = true;
            }
        }
    }

    private sealed class DecompressState : ModeState
    {
        private readonly Stream input;
        private readonly ulong codecId;
        private readonly byte[] propertyHeader;
        private MemoryStream? decompressedBuffer;
        private bool eof;

        public DecompressState(Stream input)
        {
            this.input = input;
            this.codecId = new TOptions().CodecId;
            this.propertyHeader = ZevenFormat.ReadHeaderAndValidateCodec(input, this.codecId);
        }

        public int Read(byte[] buffer, int offset, int count)
        {
            int totalRead = 0;
            while (totalRead < count)
            {
                if (this.decompressedBuffer != null
                    && this.decompressedBuffer.Position < this.decompressedBuffer.Length)
                {
                    int available = (int)(this.decompressedBuffer.Length
                        - this.decompressedBuffer.Position);
                    int toRead = Math.Min(available, count - totalRead);
                    this.decompressedBuffer.Read(buffer, offset + totalRead, toRead);
                    totalRead += toRead;
                    continue;
                }

                if (this.eof)
                {
                    break;
                }

                this.LoadNextChunk();
            }

            return totalRead;
        }

        public override void ReleaseBuffers()
        {
            this.decompressedBuffer?.Dispose();
            this.decompressedBuffer = null;
        }

        private void LoadNextChunk()
        {
            var chunk = ZevenFormat.ReadChunk(this.input);
            if (chunk == null)
            {
                this.eof = true;
                return;
            }

            this.decompressedBuffer?.Dispose();

            using var compressedStream = new MemoryStream(chunk.Value.CompressedData);
            var decompressed = new MemoryStream();
            Codec.DecompressBlock(this.propertyHeader, this.codecId,
                    compressedStream, decompressed, chunk.Value.UncompressedSize);

            decompressed.Position = 0;
            this.decompressedBuffer = decompressed;
        }
    }
}
