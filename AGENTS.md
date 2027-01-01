# Zeven

Follow the [shared engineering rules](https://github.com/boumenot/echobase/blob/master/docs/engineering.md)
and [C# conventions](https://github.com/boumenot/echobase/blob/master/docs/csharp.md).
Run `just` to see the commands. The `justfile` follows the
[shared convention](https://github.com/boumenot/echobase/blob/master/docs/just.md).

## Repository facts

- **Default branch and merge method:** `master`; squash only.
- **Worklogs and decision records:** GitHub issues in `boumenot/Zeven`.
- **Test commands:** `just test` for the full suite; use `just test --filter <expression>`
  for a focused run. `just setup` fetches the pinned Windows x64 binaries named in
  `tools\7zip-releases.json` (see [Building](README.md#building)). Against stock 7-Zip, run
  `just test --filter 'Requires!=7-Zip-ZS'`; mark tests that need Zstd, Brotli or LZ4
  with `[Trait(Requires.Name, Requires.SevenZipZs)]`.
- **Gates:** `just check` runs the warning-as-error Release rebuild and the
  formatter check. Windows CI runs `just setup`, `just check`, and
  `just test --configuration Release --no-build` once per pinned release
  (7-Zip ZS, and stock 7-Zip with the filter above). For worklog #3, get user
  verification of the Windows recipes before merge or closure.
- **Heavy commands:** Full-solution builds (including `just check`), the full
  `just test`, `just verify --latest` and `just bench` use the [personal Tuna prefix](https://github.com/boumenot/echobase/blob/master/docs/engineering.md#heavy-work-through-tuna)
  on shared machines. Dedicated CI runs recipes directly.
- **Live operations:** Check GitHub for issue, PR, and release state. Run local
  checks against local fixtures, not a publish workflow.
- **Risk areas:** Windows x64 native DLL loading, COM lifetime and marshalling,
  and archive I/O. Tests and the CLI demo expect `7za.exe` beside `7z.dll`.
  `tools\SevenZipReleases` downloads executables: keep the SHA-256 checks, and
  never let it overwrite 7-Zip files it didn't write.
- **Architecture, build and docs:** [Building](README.md#building) and
  [CLI reference](docs/cli-reference.md).
