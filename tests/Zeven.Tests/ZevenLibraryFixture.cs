namespace Zeven.Tests;

public sealed class ZevenLibraryFixture : IDisposable
{
    public ZevenLibrary Library { get; } = ZevenLibrary.Load(TestPaths.DllPath);

    public void Dispose() => this.Library.Dispose();
}
