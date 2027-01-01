using System.Text;

namespace Zeven.SevenZipReleases;

public sealed class TeeWriter : TextWriter
{
    readonly TextWriter first;
    readonly TextWriter second;

    public TeeWriter(TextWriter first, TextWriter second)
    {
        this.first = first;
        this.second = second;
    }

    public override Encoding Encoding => this.first.Encoding;

    public override void Write(char value)
    {
        this.first.Write(value);
        this.second.Write(value);
    }

    public override void Write(string? value)
    {
        this.first.Write(value);
        this.second.Write(value);
    }

    public override void Flush()
    {
        this.first.Flush();
        this.second.Flush();
    }
}
