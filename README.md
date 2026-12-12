# SafeOpen

Personal Windows 10/11 tool that lets you open any file more safely:

1. **Detect** — compare magic bytes to the extension (warn on mismatches such as an EXE renamed to `.pdf`)
2. **Scan** — Windows Defender on that one file, then a VirusTotal hash lookup (hash only; never uploads the file)
3. **Warn** — flagged files need an explicit **Open anyway**
4. **Route** — STL/3MF open in Bambu Studio when configured; everything else uses the shell default
5. **Sort** — optional move out of Downloads into matching folders (never overwrite; undoable)

Personal tool for Zach’s own Windows machines. The VirusTotal API key and runtime data stay under `%AppData%\SafeOpen`, never in git.

## Status

**Milestone 2 — Detect and route**: file signature detection, `rules.json`, routing decisions, and a minimal CLI (`--dry-run` supported). Scanning and Downloads moves arrive later.

| Milestone | Focus |
|-----------|--------|
| 1 | Scaffold |
| 2 | Detect and route (current) |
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

## Publish (Windows exe)

Verified local publish command (self-contained single-file `win-x64`):

```bash
dotnet publish src/SafeOpen.App/SafeOpen.App.csproj -c Release -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:DebugType=None \
  -p:DebugSymbols=false \
  -o artifacts/win-x64
```

The executable lands at:

```text
artifacts/win-x64/SafeOpen.exe
```

### Run / CLI (Windows)

```bash
# GUI shell window (drag-drop comes in milestone 5)
SafeOpen.exe

# Detect + route + open (no scanning yet — milestone 3)
SafeOpen.exe C:\Users\You\Downloads\model.stl

# Print detection and routing without opening anything
SafeOpen.exe --dry-run C:\Users\You\Downloads\invoice.pdf
```

`--dry-run` (alias `-n`) prints claimed type, detected type, mismatch/high-risk flags, chosen opener, and the planned sort folder. It does **not** move files (sorting is milestone 4) and does **not** launch an app.

## Configuration (`rules.json`)

On first run, SafeOpen writes `%AppData%\SafeOpen\rules.json` with defaults:

| Extensions | Opener | Sort folder |
|------------|--------|-------------|
| `.stl`, `.3mf` | Bambu Studio (`C:\Program Files\Bambu Studio\bambu-studio.exe`, else shell default) | `Documents\3D Prints` |
| `.pdf` | shell default | `Documents\PDFs` |
| images (`.jpg`/`.jpeg`/`.png`/`.gif`/`.webp`/`.bmp`) | shell default | `Pictures\SafeOpen` |
| Office (`.doc`/`.docx`/`.xls`/`.xlsx`/`.ppt`/`.pptx`) | shell default | `Documents\Office` |
| archives (`.zip`/`.7z`/`.rar`/`.tar`/`.gz`) | shell default | `Downloads\Archives` |

Executables and scripts are never auto-opened or auto-sorted. If `rules.json` is missing or invalid JSON, SafeOpen reports the error and continues with built-in defaults (no crash).

## VirusTotal API key

The app will store your VirusTotal API key with **Windows DPAPI (CurrentUser)** under `%AppData%\SafeOpen` — never in the repo.

For local **dev/test overrides only**, see [`.env.example`](.env.example) (`VIRUSTOTAL_API_KEY`). Do not commit a real key.

## Right-click “Safe Open” menu

> **Coming in milestone 4.** Per-user install under `HKCU\Software\Classes\*\shell` (no admin), plus install/uninstall commands.

## Layout

```
SafeOpen.sln
Directory.Build.props
src/
  SafeOpen.Core/          # Detection, rules, routing (testable on Linux)
  SafeOpen.App/           # WinForms + CLI + Process.Start launcher
tests/
  SafeOpen.Core.Tests/    # xUnit (synthetic sample files only)
.github/workflows/
  ci.yml                  # windows-latest: restore, build, test, publish artifact
```

## License / privacy

Personal-use tool. Keep API keys and `%AppData%\SafeOpen` data off git. This repository is **public** — never commit secrets or personal info.
