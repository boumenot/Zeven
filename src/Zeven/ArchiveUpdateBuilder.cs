using Zeven.Interop;

namespace Zeven;

public class ArchiveUpdateBuilder
{
    internal HashSet<string> Deletions { get; } = new(StringComparer.Ordinal);

    internal Dictionary<string, ItemContent> Replacements { get; } = new(StringComparer.Ordinal);

    internal List<ItemContent> Additions { get; } = new();

    public ArchiveUpdateBuilder Add(string path, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        this.Additions.Add(new ItemContent(path, new ItemSource.Bytes(data)));
        return this;
    }

    public ArchiveUpdateBuilder Add(string path, string filePath)
    {
        this.Additions.Add(new ItemContent(path, ExistingFileSource(filePath)));
        return this;
    }

    public ArchiveUpdateBuilder Add(string path, Stream data, long size)
    {
        this.Additions.Add(new ItemContent(path, new ItemSource.Stream(data, size)));
        return this;
    }

    public ArchiveUpdateBuilder Replace(string path, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        this.Replacements[path] = new ItemContent(path, new ItemSource.Bytes(data));
        return this;
    }

    public ArchiveUpdateBuilder Replace(string path, string filePath)
    {
        this.Replacements[path] = new ItemContent(path, ExistingFileSource(filePath));
        return this;
    }

    public ArchiveUpdateBuilder Replace(string path, Stream data, long size)
    {
        this.Replacements[path] = new ItemContent(path, new ItemSource.Stream(data, size));
        return this;
    }

    public ArchiveUpdateBuilder Delete(string path)
    {
        this.Deletions.Add(path);
        return this;
    }

    private static ItemSource.File ExistingFileSource(string filePath)
    {
        _ = new FileInfo(filePath).Length;
        return new ItemSource.File(filePath);
    }
}
