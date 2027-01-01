namespace Zeven.Interop;

internal static class HResult
{
    public const int Ok = 0;
    public const int Abort = unchecked((int)0x80004004);
}
