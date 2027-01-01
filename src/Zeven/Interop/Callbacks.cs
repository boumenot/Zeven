using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Zeven;

namespace Zeven.Interop;

[GeneratedComClass]
public partial class InStreamWrapper : IInStream
{
    private readonly Stream stream;

    public InStreamWrapper(Stream stream) => this.stream = stream;

    public int Read(nint data, uint size, out uint processedSize)
    {
        if (size == 0)
        {
            processedSize = 0;
            return 0;
        }
        Span<byte> span;
        // SAFETY: ISequentialInStream::Read passes a caller-owned buffer of at least
        // `size` writable bytes that stays valid until this call returns. The span does
        // not outlive the call. A `size` above int.MaxValue makes the length negative,
        // which the Span constructor rejects.
        unsafe
        {
            span = new Span<byte>((void*)data, (int)size);
        }
        processedSize = (uint)this.stream.Read(span);
        return 0;
    }

    public int Seek(long offset, uint seekOrigin, nint newPosition)
    {
        ulong pos = (ulong)this.stream.Seek(offset, (SeekOrigin)seekOrigin);
        if (newPosition != nint.Zero)
        {
            // SAFETY: IInStream::Seek's newPosition is either NULL, checked above, or
            // points to a caller-owned UInt64 that is writable for this call.
            unsafe
            {
                *(ulong*)newPosition = pos;
            }
        }
        return 0;
    }
}

/// <summary>
/// IArchiveOpenCallback with optional password support.
/// 7-Zip QIs for ICryptoGetTextPassword during Open.
/// </summary>
[GeneratedComClass]
public partial class ArchiveOpenCallback : IArchiveOpenCallback, ICryptoGetTextPassword
{
    private readonly string? password;
    public ArchiveOpenCallback(string? password = null) => this.password = password;

    public int SetTotal(nint files, nint bytes) => 0;
    public int SetCompleted(nint files, nint bytes) => 0;

    public int CryptoGetTextPassword(out nint password)
    {
        if (this.password == null)
        {
            password = nint.Zero;
            return HResult.Abort;
        }
        password = Marshal.StringToBSTR(this.password);
        return 0;
    }
}

/// <summary>
/// Seek and SetSize require a seekable stream; Write alone does not.
/// </summary>
[GeneratedComClass]
public partial class OutStreamWrapper : IOutStream
{
    private readonly Stream stream;
    public OutStreamWrapper(Stream stream) => this.stream = stream;

    public int Write(nint data, uint size, out uint processedSize)
    {
        if (size == 0)
        {
            processedSize = 0;
            return 0;
        }
        ReadOnlySpan<byte> span;
        // SAFETY: ISequentialOutStream::Write passes a caller-owned buffer of at least
        // `size` readable bytes that stays valid until this call returns. The span does
        // not outlive the call. A `size` above int.MaxValue makes the length negative,
        // which the ReadOnlySpan constructor rejects.
        unsafe
        {
            span = new ReadOnlySpan<byte>((void*)data, (int)size);
        }
        this.stream.Write(span);
        processedSize = size;
        return 0;
    }

    public int Seek(long offset, uint seekOrigin, nint newPosition)
    {
        ulong pos = (ulong)this.stream.Seek(offset, (SeekOrigin)seekOrigin);
        if (newPosition != nint.Zero)
        {
            // SAFETY: IOutStream::Seek's newPosition is either NULL, checked above, or
            // points to a caller-owned UInt64 that is writable for this call.
            unsafe
            {
                *(ulong*)newPosition = pos;
            }
        }
        return 0;
    }

    public int SetSize(ulong newSize)
    {
        this.stream.SetLength((long)newSize);
        return 0;
    }
}

/// <summary>
/// Buffers each extracted file in memory. Read the results from <see cref="ExtractedData"/>
/// after Extract returns; directories are skipped.
/// </summary>
[GeneratedComClass]
public partial class ExtractCallback : IArchiveExtractCallback, ICryptoGetTextPassword
{
    private readonly IInArchive archive;
    private readonly StrategyBasedComWrappers comWrappers;
    private readonly string? password;
    private readonly IProgress<ArchiveProgress>? progress;
    private readonly CancellationToken cancellationToken;
    private ulong totalBytes;
    private uint currentIndex;
    private string? currentPath;
    private MemoryStream? currentStream;
    private readonly List<object> liveObjects = new();

    /// <summary>Extracted data keyed by archive item index.</summary>
    public Dictionary<uint, byte[]> ExtractedData { get; } = new();

    public List<ExtractionFailure> Failures { get; } = new();

    public ExtractCallback(IInArchive archive, StrategyBasedComWrappers cw,
            string? password = null,
            IProgress<ArchiveProgress>? progress = null,
            CancellationToken cancellationToken = default)
    {
        this.archive = archive;
        this.comWrappers = cw;
        this.password = password;
        this.progress = progress;
        this.cancellationToken = cancellationToken;
    }

    public int SetTotal(ulong total)
    {
        this.totalBytes = total;
        return 0;
    }

    public int SetCompleted(nint completeValue)
    {
        if (this.cancellationToken.IsCancellationRequested)
        {
            return HResult.Abort;
        }

        if (this.progress != null && completeValue != nint.Zero)
        {
            ulong completed;
            // SAFETY: IProgress::SetCompleted's completeValue is either NULL, checked above, or
            // points to a caller-owned UInt64 that is readable for this call.
            unsafe
            {
                completed = *(ulong*)completeValue;
            }
            this.progress.Report(new ArchiveProgress(this.totalBytes, completed, this.currentPath, this.currentIndex));
        }
        return 0;
    }

    public int GetStream(uint index, out nint outStream, int askExtractMode)
    {
        this.currentIndex = index;
        this.currentStream = null;
        outStream = nint.Zero;

        PropVariant pvPath = default;
        this.archive.GetProperty(index, PropId.kpidPath, ref pvPath);
        this.currentPath = pvPath.GetBstr();
        NativeMethods.PropVariantClear(ref pvPath);

        if (askExtractMode != AskMode.Extract)
        {
            return 0;
        }

        PropVariant pv = default;
        this.archive.GetProperty(index, PropId.kpidIsDir, ref pv);
        bool isDir = pv.GetBool();
        if (isDir)
        {
            return 0;
        }

        this.currentStream = new MemoryStream();
        var wrapper = new OutStreamWrapper(this.currentStream);
        this.liveObjects.Add(wrapper);

        nint ccw = this.comWrappers.GetOrCreateComInterfaceForObject(wrapper, CreateComInterfaceFlags.None);
        Guid iid = Iid.ISequentialOutStream;
        Marshal.QueryInterface(ccw, in iid, out outStream);
        Marshal.Release(ccw);
        return 0;
    }

    public int PrepareOperation(int askExtractMode) => 0;

    public int SetOperationResult(int opRes)
    {
        if (this.currentStream != null)
        {
            if (opRes == 0)
            {
                this.ExtractedData[this.currentIndex] = this.currentStream.ToArray();
            }
            this.currentStream.Dispose();
            this.currentStream = null;
        }

        if (opRes != 0)
        {
            this.Failures.Add(new ExtractionFailure(this.currentIndex, (ExtractionResult)opRes));
        }

        return 0;
    }

    public int CryptoGetTextPassword(out nint password)
    {
        if (this.password == null)
        {
            password = nint.Zero;
            return HResult.Abort;
        }
        password = Marshal.StringToBSTR(this.password);
        return 0;
    }
}

/// <summary>
/// Extraction callback that writes a single entry directly to a caller-provided stream.
/// No memory buffering — data flows from the archive decoder to the output stream.
/// </summary>
[GeneratedComClass]
public partial class StreamTargetExtractCallback : IArchiveExtractCallback, ICryptoGetTextPassword
{
    private readonly IInArchive archive;
    private readonly StrategyBasedComWrappers comWrappers;
    private readonly uint targetIndex;
    private readonly Stream output;
    private readonly string? password;
    private readonly IProgress<ArchiveProgress>? progress;
    private readonly CancellationToken cancellationToken;
    private ulong totalBytes;
    private string? currentPath;
    private readonly List<object> liveObjects = new();

    public List<ExtractionFailure> Failures { get; } = new();

    public StreamTargetExtractCallback(IInArchive archive, StrategyBasedComWrappers cw,
            uint targetIndex, Stream output, string? password = null,
            IProgress<ArchiveProgress>? progress = null,
            CancellationToken cancellationToken = default)
    {
        this.archive = archive;
        this.comWrappers = cw;
        this.targetIndex = targetIndex;
        this.output = output;
        this.password = password;
        this.progress = progress;
        this.cancellationToken = cancellationToken;
    }

    public int SetTotal(ulong total)
    {
        this.totalBytes = total;
        return 0;
    }

    public int SetCompleted(nint completeValue)
    {
        if (this.cancellationToken.IsCancellationRequested)
        {
            return HResult.Abort;
        }

        if (this.progress != null && completeValue != nint.Zero)
        {
            ulong completed;
            // SAFETY: IProgress::SetCompleted's completeValue is either NULL, checked above, or
            // points to a caller-owned UInt64 that is readable for this call.
            unsafe
            {
                completed = *(ulong*)completeValue;
            }
            this.progress.Report(new ArchiveProgress(this.totalBytes, completed, this.currentPath, this.targetIndex));
        }
        return 0;
    }

    public int GetStream(uint index, out nint outStream, int askExtractMode)
    {
        outStream = nint.Zero;

        if (askExtractMode != AskMode.Extract || index != this.targetIndex)
        {
            return 0;
        }

        PropVariant pvPath = default;
        this.archive.GetProperty(index, PropId.kpidPath, ref pvPath);
        this.currentPath = pvPath.GetBstr();
        NativeMethods.PropVariantClear(ref pvPath);

        var wrapper = new OutStreamWrapper(this.output);
        this.liveObjects.Add(wrapper);

        nint ccw = this.comWrappers.GetOrCreateComInterfaceForObject(wrapper, CreateComInterfaceFlags.None);
        Guid iid = Iid.ISequentialOutStream;
        Marshal.QueryInterface(ccw, in iid, out outStream);
        Marshal.Release(ccw);
        return 0;
    }

    public int PrepareOperation(int askExtractMode) => 0;

    public int SetOperationResult(int opRes)
    {
        if (opRes != 0)
        {
            this.Failures.Add(new ExtractionFailure(this.targetIndex, (ExtractionResult)opRes));
        }
        return 0;
    }

    public int CryptoGetTextPassword(out nint password)
    {
        if (this.password == null)
        {
            password = nint.Zero;
            return HResult.Abort;
        }
        password = Marshal.StringToBSTR(this.password);
        return 0;
    }
}

public abstract class UpdateCallbackBase : IArchiveUpdateCallback, ICryptoGetTextPassword2
{
    private readonly StrategyBasedComWrappers comWrappers;
    private readonly string? password;
    private readonly IProgress<ArchiveProgress>? progress;
    private readonly CancellationToken cancellationToken;
    private ulong totalBytes;
    private readonly List<object> liveObjects = new();

    protected UpdateCallbackBase(StrategyBasedComWrappers cw, string? password = null,
            IProgress<ArchiveProgress>? progress = null,
            CancellationToken cancellationToken = default)
    {
        this.comWrappers = cw;
        this.password = password;
        this.progress = progress;
        this.cancellationToken = cancellationToken;
    }

    public int SetTotal(ulong total)
    {
        this.totalBytes = total;
        return 0;
    }

    public int SetCompleted(nint completeValue)
    {
        if (this.cancellationToken.IsCancellationRequested)
        {
            return HResult.Abort;
        }

        if (this.progress != null && completeValue != nint.Zero)
        {
            ulong completed;
            // SAFETY: IProgress::SetCompleted's completeValue is either NULL, checked above, or
            // points to a caller-owned UInt64 that is readable for this call.
            unsafe
            {
                completed = *(ulong*)completeValue;
            }
            this.progress.Report(new ArchiveProgress(this.totalBytes, completed));
        }
        return 0;
    }

    public virtual int SetOperationResult(int operationResult) => 0;

    public int CryptoGetTextPassword2(out int passwordIsDefined, out nint password)
    {
        if (this.password != null)
        {
            passwordIsDefined = 1;
            password = Marshal.StringToBSTR(this.password);
        }
        else
        {
            passwordIsDefined = 0;
            password = nint.Zero;
        }
        return 0;
    }

    public abstract int GetUpdateItemInfo(uint index, out int newData, out int newProps,
            out uint indexInArchive);

    public abstract int GetProperty(uint index, uint propID, ref PropVariant value);

    public abstract int GetStream(uint index, out nint inStream);

    protected int CreateInStream(Stream stream, out nint inStream)
    {
        var wrapper = new InStreamWrapper(stream);
        this.liveObjects.Add(stream);
        this.liveObjects.Add(wrapper);

        nint ccw = this.comWrappers.GetOrCreateComInterfaceForObject(wrapper,
                CreateComInterfaceFlags.None);
        Guid iid = Iid.ISequentialInStream;
        Marshal.QueryInterface(ccw, in iid, out inStream);
        Marshal.Release(ccw);
        return 0;
    }
}

/// <summary>
/// Extraction callback that writes each item directly to files on disk.
/// </summary>
[GeneratedComClass]
public partial class DirectoryExtractCallback : IArchiveExtractCallback, ICryptoGetTextPassword
{
    private readonly IInArchive archive;
    private readonly StrategyBasedComWrappers comWrappers;
    private readonly string baseDirectory;
    private readonly string? password;
    private readonly IProgress<ArchiveProgress>? progress;
    private readonly CancellationToken cancellationToken;
    private ulong totalBytes;
    private uint currentIndex;
    private string? currentPath;
    private FileStream? currentFileStream;
    private readonly List<object> liveObjects = new();

    public List<ExtractionFailure> Failures { get; } = new();

    public DirectoryExtractCallback(IInArchive archive, StrategyBasedComWrappers cw,
            string baseDirectory, string? password = null,
            IProgress<ArchiveProgress>? progress = null,
            CancellationToken cancellationToken = default)
    {
        this.archive = archive;
        this.comWrappers = cw;
        this.baseDirectory = NormalizeRoot(baseDirectory);
        this.password = password;
        this.progress = progress;
        this.cancellationToken = cancellationToken;
    }

    public int SetTotal(ulong total)
    {
        this.totalBytes = total;
        return 0;
    }

    public int SetCompleted(nint completeValue)
    {
        if (this.cancellationToken.IsCancellationRequested)
        {
            return HResult.Abort;
        }

        if (this.progress != null && completeValue != nint.Zero)
        {
            ulong completed;
            // SAFETY: IProgress::SetCompleted's completeValue is either NULL, checked above, or
            // points to a caller-owned UInt64 that is readable for this call.
            unsafe
            {
                completed = *(ulong*)completeValue;
            }
            this.progress.Report(new ArchiveProgress(this.totalBytes, completed, this.currentPath, this.currentIndex));
        }
        return 0;
    }

    public int GetStream(uint index, out nint outStream, int askExtractMode)
    {
        this.currentIndex = index;
        this.currentFileStream = null;
        outStream = nint.Zero;

        if (askExtractMode != AskMode.Extract)
        {
            return 0;
        }

        PropVariant pvPath = default;
        this.archive.GetProperty(index, PropId.kpidPath, ref pvPath);
        string? itemPath = pvPath.GetBstr();
        this.currentPath = itemPath;
        NativeMethods.PropVariantClear(ref pvPath);

        if (string.IsNullOrEmpty(itemPath))
        {
            return 0;
        }

        PropVariant pvDir = default;
        this.archive.GetProperty(index, PropId.kpidIsDir, ref pvDir);
        bool isDir = pvDir.GetBool();

        if (isDir)
        {
            string dirPath = this.ValidatePath(itemPath);
            Directory.CreateDirectory(dirPath);
            return 0;
        }

        string fullPath = this.ValidatePath(itemPath);
        string? parentDir = Path.GetDirectoryName(fullPath);
        if (parentDir != null)
        {
            Directory.CreateDirectory(parentDir);
        }

        this.currentFileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
        var wrapper = new OutStreamWrapper(this.currentFileStream);
        this.liveObjects.Add(wrapper);

        nint ccw = this.comWrappers.GetOrCreateComInterfaceForObject(wrapper, CreateComInterfaceFlags.None);
        Guid iid = Iid.ISequentialOutStream;
        Marshal.QueryInterface(ccw, in iid, out outStream);
        Marshal.Release(ccw);
        return 0;
    }

    public int PrepareOperation(int askExtractMode) => 0;

    public int SetOperationResult(int opRes)
    {
        if (this.currentFileStream != null)
        {
            this.currentFileStream.Dispose();
            this.currentFileStream = null;
        }

        if (opRes != 0)
        {
            this.Failures.Add(new ExtractionFailure(this.currentIndex, (ExtractionResult)opRes));
        }

        return 0;
    }

    public int CryptoGetTextPassword(out nint password)
    {
        if (this.password == null)
        {
            password = nint.Zero;
            return HResult.Abort;
        }
        password = Marshal.StringToBSTR(this.password);
        return 0;
    }

    private string ValidatePath(string itemPath)
    {
        return ValidatePathInternal(this.baseDirectory, itemPath);
    }

    public static string ValidatePathInternal(string baseDirectory, string itemPath)
    {
        string root = NormalizeRoot(baseDirectory);
        if (Path.IsPathRooted(itemPath) || ClimbsAboveRoot(itemPath))
        {
            throw OutsideTarget(itemPath);
        }

        // The entry never climbs above the root, so the prefix compare can ignore case, which
        // GetFullPath may rewrite when it expands short names. GetFullPath leaves relative
        // segments in \\?\ paths, so any that remain fail closed.
        string fullPath = Path.GetFullPath(Path.Combine(root, itemPath));
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                || HasRelativeSegment(fullPath.AsSpan(root.Length)))
        {
            throw OutsideTarget(itemPath);
        }
        return fullPath;
    }

    private static string NormalizeRoot(string baseDirectory)
    {
        return Path.GetFullPath(baseDirectory).TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
    }

    // Windows trims trailing dots and spaces from names, so a segment of only dots and spaces
    // with two or more dots counts as a parent reference.
    private static bool ClimbsAboveRoot(ReadOnlySpan<char> itemPath)
    {
        int depth = 0;
        foreach (Range range in itemPath.SplitAny(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            ReadOnlySpan<char> segment = itemPath[range];
            if (segment.ContainsAnyExcept('.', ' '))
            {
                depth++;
            }
            else if (segment.Count('.') >= 2 && --depth < 0)
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasRelativeSegment(ReadOnlySpan<char> relativePath)
    {
        foreach (Range range in relativePath.SplitAny(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            ReadOnlySpan<char> segment = relativePath[range];
            if (segment is "." or "..")
            {
                return true;
            }
        }
        return false;
    }

    private static InvalidOperationException OutsideTarget(string itemPath)
    {
        return new InvalidOperationException(
                $"Entry path '{itemPath}' resolves outside the target directory.");
    }
}

internal readonly record struct ArchiveItemProperties(
    string Name, ulong Size, uint Attributes,
    long CreationTime, long AccessTime, long ModifiedTime)
{
    public static void FillProperty(uint propID, ref PropVariant value,
            ArchiveItemProperties item)
    {
        switch (propID)
        {
            case PropId.kpidPath:
                value.VarType = PropVariant.VT_BSTR;
                value.PointerValue = Marshal.StringToBSTR(item.Name);
                break;
            case PropId.kpidIsDir:
                value.VarType = PropVariant.VT_BOOL;
                value.BoolValue = 0;
                break;
            case PropId.kpidSize:
                value.VarType = PropVariant.VT_UI8;
                value.ULongValue = item.Size;
                break;
            case PropId.kpidAttrib:
                value.VarType = PropVariant.VT_UI4;
                value.UIntValue = item.Attributes;
                break;
            case PropId.kpidCTime:
                value.VarType = PropVariant.VT_FILETIME;
                value.LongValue = item.CreationTime;
                break;
            case PropId.kpidATime:
                value.VarType = PropVariant.VT_FILETIME;
                value.LongValue = item.AccessTime;
                break;
            case PropId.kpidMTime:
                value.VarType = PropVariant.VT_FILETIME;
                value.LongValue = item.ModifiedTime;
                break;
            case PropId.kpidIsAnti:
                value.VarType = PropVariant.VT_BOOL;
                value.BoolValue = 0;
                break;
        }
    }
}

internal abstract record ItemSource
{
    private ItemSource()
    {
    }

    internal sealed record Bytes(byte[] Data) : ItemSource;

    internal sealed record File(string Path) : ItemSource;

    internal sealed record Stream(System.IO.Stream Data, long Size) : ItemSource;
}

internal sealed record ItemContent(string Path, ItemSource Source);

internal abstract record MergeItem
{
    private MergeItem()
    {
    }

    internal sealed record Copy(IInArchive SourceArchive, uint SourceIndex) : MergeItem;

    internal sealed record Replace(uint SourceIndex, ItemContent Content) : MergeItem;

    internal sealed record Add(ItemContent Content) : MergeItem;
}

[GeneratedComClass]
internal partial class MergeUpdateCallback : UpdateCallbackBase
{
    // IArchiveUpdateCallback::GetUpdateItemInfo reports (UInt32)-1 for an item not in the archive.
    private const uint NotInArchive = uint.MaxValue;

    private readonly List<MergeItem> outputItems;
    private FileStream? currentFileStream;

    public MergeUpdateCallback(StrategyBasedComWrappers cw,
            List<MergeItem> outputItems,
            string? password = null,
            IProgress<ArchiveProgress>? progress = null,
            CancellationToken cancellationToken = default)
        : base(cw, password, progress, cancellationToken)
    {
        this.outputItems = outputItems;
    }

    public override int GetUpdateItemInfo(uint index, out int newData, out int newProps,
            out uint indexInArchive)
    {
        (newData, newProps, indexInArchive) = this.outputItems[(int)index] switch
        {
            MergeItem.Copy copy => (0, 0, copy.SourceIndex),
            MergeItem.Replace replace => (1, 1, replace.SourceIndex),
            MergeItem.Add => (1, 1, NotInArchive),
            _ => throw new UnreachableException(),
        };
        return 0;
    }

    public override int GetProperty(uint index, uint propID, ref PropVariant value)
    {
        value = default;
        switch (this.outputItems[(int)index])
        {
            case MergeItem.Copy copy:
                copy.SourceArchive.GetProperty(copy.SourceIndex, propID, ref value);
                break;
            case MergeItem.Replace replace:
                FillContentProperty(replace.Content, propID, ref value);
                break;
            case MergeItem.Add add:
                FillContentProperty(add.Content, propID, ref value);
                break;
            default:
                throw new UnreachableException();
        }
        return 0;
    }

    private static void FillContentProperty(ItemContent content, uint propID, ref PropVariant value)
    {
        long ctime, atime, mtime;
        uint attrs;
        ulong size;

        if (content.Source is ItemSource.File file)
        {
            var fileInfo = new FileInfo(file.Path);
            size = (ulong)fileInfo.Length;
            attrs = (uint)fileInfo.Attributes;
            ctime = fileInfo.CreationTimeUtc.ToFileTimeUtc();
            atime = fileInfo.LastAccessTimeUtc.ToFileTimeUtc();
            mtime = fileInfo.LastWriteTimeUtc.ToFileTimeUtc();
        }
        else
        {
            size = content.Source switch
            {
                ItemSource.Bytes bytes => (ulong)bytes.Data.Length,
                ItemSource.Stream stream => (ulong)stream.Size,
                _ => throw new UnreachableException(),
            };
            attrs = (uint)FileAttributes.Archive;
            long now = DateTime.UtcNow.ToFileTimeUtc();
            ctime = now;
            atime = now;
            mtime = now;
        }

        var info = new ArchiveItemProperties(content.Path, size, attrs,
                ctime, atime, mtime);
        ArchiveItemProperties.FillProperty(propID, ref value, info);
    }

    public override int GetStream(uint index, out nint inStream)
    {
        inStream = nint.Zero;
        ItemContent content;
        switch (this.outputItems[(int)index])
        {
            case MergeItem.Copy:
                return 0;
            case MergeItem.Replace replace:
                content = replace.Content;
                break;
            case MergeItem.Add add:
                content = add.Content;
                break;
            default:
                throw new UnreachableException();
        }

        switch (content.Source)
        {
            case ItemSource.Bytes bytes:
                return this.CreateInStream(new MemoryStream(bytes.Data, writable: false),
                        out inStream);
            case ItemSource.File file:
                {
                    var fs = new FileStream(file.Path, FileMode.Open, FileAccess.Read);
                    this.currentFileStream = fs;
                    return this.CreateInStream(fs, out inStream);
                }
            case ItemSource.Stream stream:
                return this.CreateInStream(stream.Data, out inStream);
            default:
                throw new UnreachableException();
        }
    }

    public override int SetOperationResult(int operationResult)
    {
        if (this.currentFileStream != null)
        {
            this.currentFileStream.Dispose();
            this.currentFileStream = null;
        }
        return 0;
    }
}
