# SafeOpen

Personal Windows 10/11 tool that lets you open any file more safely:

1. **Detect** — compare magic bytes to the extension (warn on mismatches such as an EXE renamed to `.pdf`)
2. **Scan** — Windows Defender on that one file, then a VirusTotal hash lookup (hash only; never uploads the file)
3. **Warn** — flagged files need an explicit **Open anyway**
4. **Route** — STL/3MF open in Bambu Studio when configured; everything else uses the shell default
5. **Sort** — optional move out of Downloads into matching folders (never overwrite; undoable)

Personal tool for Zach’s own Windows machines. The VirusTotal API key and runtime data stay under `%AppData%\SafeOpen`, never in git.

## Status

**Milestone 1 — Scaffold** (this branch): solution layout, stub interfaces, one real unit test, and CI that publishes a Windows exe artifact.

| Milestone | Focus |
|-----------|--------|
| 1 | Scaffold (current) |
| 2 | Detect and route |
| 3 | Scan (Defender + VirusTotal + DPAPI key store) |
| 4 | Right-click menu and Downloads sorting |
| 5 | Drag-drop window and Downloads watcher |
| 6 | Release polish |

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Windows 10/11 to **run** the app (Core + tests also build on Linux)

## Build and test

```bash
dotnet restore SafeOpen.sln
dotnet build SafeOpen.sln -c Release
dotnet test tests/SafeOpen.Core.Tests/SafeOpen.Core.Tests.csproj -c Release --no-build
```

On non-Windows machines, `Directory.Build.props` sets `EnableWindowsTargeting=true` so the `net8.0-windows` WinForms project can restore and compile. You still need Windows to execute `SafeOpen.exe`.

### Run (Windows)

```bash
dotnet run --project src/SafeOpen.App/SafeOpen.App.csproj -c Release
```

Or publish a self-contained single-file binary:

```bash
dotnet publish src/SafeOpen.App/SafeOpen.App.csproj -c Release -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o artifacts/win-x64
```

## VirusTotal API key

The app will store your VirusTotal API key with **Windows DPAPI (CurrentUser)** under `%AppData%\SafeOpen` — never in the repo.

For local **dev/test overrides only**, see [`.env.example`](.env.example) (`VIRUSTOTAL_API_KEY`). Do not commit a real key.

## Right-click “Safe Open” menu

> **Coming in milestone 4.** Per-user install under `HKCU\Software\Classes\*\shell` (no admin), plus install/uninstall commands. Not available in the scaffold.

## Layout

```
SafeOpen.sln
Directory.Build.props
src/
  SafeOpen.Core/          # Platform-neutral logic & interfaces (testable on Linux)
  SafeOpen.App/           # WinForms exe (net8.0-windows) + Windows integration
tests/
  SafeOpen.Core.Tests/    # xUnit
.github/workflows/
  ci.yml                  # windows-latest: restore, build, test, publish artifact
```

## License / privacy

Personal-use tool. Keep API keys and `%AppData%\SafeOpen` data off git.
