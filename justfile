set windows-shell := ["powershell.exe", "-NoLogo", "-NoProfile", "-NonInteractive", "-Command"]

# PowerShell's parsed $args splits switches such as -m:1. Keep the original arguments.
set script-interpreter := ["pwsh.exe", "-NoLogo", "-NoProfile", "-NonInteractive", "-CommandWithArgs", '''
$ErrorActionPreference = 'Stop'
$commandLine = [Environment]::GetCommandLineArgs()
$scriptIndex = [Array]::IndexOf($commandLine, '-CommandWithArgs') + 2
$toolArgs = @($commandLine | Select-Object -Skip ($scriptIndex + 1))
& $commandLine[$scriptIndex] @toolArgs
exit $LASTEXITCODE
''']

# BenchmarkDotNet workers run from a different output directory.
default_dll := join(justfile_directory(), "bin", "7z.dll")
export ZEVEN_7Z_DLL_PATH := clean(absolute_path(env("ZEVEN_7Z_DLL_PATH", default_dll)))
# A release named in tools/7zip-releases.json; just setup fetches it beside ZEVEN_7Z_DLL_PATH.
export ZEVEN_7Z_RELEASE := env("ZEVEN_7Z_RELEASE", "7-Zip-ZS")

# List the commands.
default:
    @just --list

# Fetch the pinned 7-Zip release if needed, check for the native DLL and restore packages; arguments go to dotnet restore.
[extension(".ps1")]
[positional-arguments]
[script]
setup *args:
    if ((Split-Path -Leaf $env:ZEVEN_7Z_DLL_PATH) -eq '7z.dll') {
        dotnet run --project tools/SevenZipReleases -- fetch $env:ZEVEN_7Z_RELEASE (Split-Path -Parent $env:ZEVEN_7Z_DLL_PATH)
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    if (-not (Test-Path -LiteralPath $env:ZEVEN_7Z_DLL_PATH -PathType Leaf)) {
        [Console]::Error.WriteLine("7z.dll not found at '$env:ZEVEN_7Z_DLL_PATH'. Place it at 'bin\7z.dll' in the repository, or set ZEVEN_7Z_DLL_PATH to the full path to 7z.dll and rerun just setup.")
        exit 1
    }
    Write-Output "Found 7z.dll at '$env:ZEVEN_7Z_DLL_PATH'."
    dotnet restore Zeven.slnx @args

# Build the solution; arguments go to dotnet build.
[extension(".ps1")]
[positional-arguments]
[script]
build *args:
    dotnet build Zeven.slnx @args

# Run the tests; arguments go to dotnet test, such as --filter.
[extension(".ps1")]
[positional-arguments]
[script]
test *args:
    dotnet test Zeven.slnx @args

# Apply the formatter; arguments go to dotnet format.
[extension(".ps1")]
[positional-arguments]
[script]
fmt *args:
    dotnet format Zeven.slnx @args

# Run the C# merge gates. Takes no arguments: it runs exactly those gates.
check:
    dotnet build Zeven.slnx --configuration Release --no-restore --no-incremental -warnaserror; exit $LASTEXITCODE
    dotnet format Zeven.slnx --verify-no-changes --no-restore; exit $LASTEXITCODE

# Run the built Release CLI demo; optionally pass an existing .7z archive, or --latest to test the latest 7-Zip releases.
[extension(".ps1")]
[positional-arguments]
[script]
verify *args:
    if ($args.Count -gt 0 -and $args[0] -eq '--latest') {
        dotnet run --project tools/SevenZipReleases -- latest @($args | Select-Object -Skip 1)
        exit $LASTEXITCODE
    }
    dotnet run --project src/Zeven.Cli --configuration Release --no-build -- @args

# Run the Release benchmark runner; arguments go to Zeven.Benchmarks, such as --help or --ratios.
[extension(".ps1")]
[positional-arguments]
[script]
bench *args:
    dotnet run --project benchmarks/Zeven.Benchmarks --configuration Release -- @args
