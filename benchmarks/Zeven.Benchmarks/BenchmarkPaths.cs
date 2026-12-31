internal static class BenchmarkPaths
{
    internal static readonly string DllPath =
        Environment.GetEnvironmentVariable("ZEVEN_7Z_DLL_PATH")
        ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "bin", "7z.dll"));
}
