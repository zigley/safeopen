# SafeOpen

Personal Windows 10/11 tool that lets you open any file more safely:

1. **Detect** — compare magic bytes to the extension (warn on mismatches such as an EXE renamed to `.pdf`)
2. **Scan** — Windows Defender on that one file, then a VirusTotal hash lookup (hash only; never uploads the file)
3. **Warn** — flagged files need an explicit **Open anyway**
4. **Route** — STL/3MF open in Bambu Studio when configured; everything else uses the shell default
5. **Sort** — optional move into matching folders (never overwrite; undoable)

Personal tool for Zach’s own Windows machines. The VirusTotal API key and runtime data stay under `%AppData%\SafeOpen`, never in git.

## Download

Get the latest Windows build from GitHub Releases:

**https://github.com/zigley/safeopen/releases/latest**

Download `SafeOpen-v*-win-x64.zip`, unzip it to a permanent folder such as `%LOCALAPPDATA%\Programs\SafeOpen`, then run `SafeOpen.exe --install`. See [docs/release-notes/v1.0.0.md](docs/release-notes/v1.0.0.md) for setup, SmartScreen notes, and uninstall steps. Verify the zip against `SHA256SUMS.txt` on the release.

## Status

**v1.0.0** — milestones 1 through 6 are complete (detect/route, scan, right-click menu + sorting/undo, drag-drop + Downloads watcher, public release).

| Milestone | Focus |
|-----------|--------|
| 1 | Scaffold |
| 2 | Detect and route |
| 3 | Scan (Defender + VirusTotal + DPAPI key store) |
| 4 | Right-click menu, sorting, undo |
| 5 | Drag-drop window and Downloads watcher |
| 6 | Release (this tag) |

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
# Drag-and-drop window
SafeOpen.exe

# Detect + scan + sort + open (same pipeline as right-click / drop)
SafeOpen.exe C:\Users\You\Downloads\model.stl

# Print detection/routing/sort plan without opening or scanning
SafeOpen.exe --dry-run C:\Users\You\Downloads\invoice.pdf

# Dry-run that also scans and prints the verdict (still does not open or sort)
SafeOpen.exe --dry-run --scan C:\Users\You\Downloads\invoice.pdf

# Open in place (skip sorting for this run)
SafeOpen.exe --no-sort C:\Users\You\Downloads\invoice.pdf

# Store a VirusTotal API key (hidden console input; DPAPI CurrentUser)
SafeOpen.exe --set-vt-key

# Right-click menu (per-user HKCU; no admin)
SafeOpen.exe --install
SafeOpen.exe --uninstall

# Undo the most recent sort move / list recent moves
SafeOpen.exe --undo
SafeOpen.exe --undo --list

# Downloads watcher (tray icon; scan + notify only)
SafeOpen.exe --watch

# Optional start with Windows (writes/removes HKCU Run\SafeOpen)
SafeOpen.exe --autostart on
SafeOpen.exe --autostart off

# Print version
SafeOpen.exe --version
```

`--dry-run` (alias `-n`) prints claimed type, detected type, mismatch/high-risk flags, chosen opener, and the planned sort path. It does **not** move files, does **not** launch an app, and does **not** scan unless `--scan` is also passed.

## Drag-and-drop window

Launching `SafeOpen.exe` with **no arguments** opens the main window.

- Drop one or more **files** onto the window. Each file runs the **same pipeline** as right-click: detect → scan → verdict dialog when needed → sort → open.
- Files are processed **one at a time** off the busy UI path so the window stays responsive; a simple list shows name, detected type, verdict, and where it went.
- **Folders** are ignored with a status message (no recursion in this milestone).
- **Undo last move** calls the same undo as `SafeOpen.exe --undo`.
- **Watch Downloads** starts (or pauses) the Downloads watcher from the window (tray balloon + scan-only; see below).

## Downloads watcher

`SafeOpen.exe --watch` (or the **Watch Downloads** checkbox) shows a tray icon (`NotifyIcon`) and watches your Downloads folder.

- Downloads path comes from the Known Folder API (`SHGetKnownFolderPath` / `FOLDERID_Downloads`), falling back to `%USERPROFILE%\Downloads`.
- On a new file, SafeOpen waits until it is fully written: ignores `.crdownload`, `.part`, `.tmp`, and `.partial`; debounces; retries an exclusive read until the size is stable.
- Then it **detects and scans only**.

### Never auto-opens promise

The watcher **never** auto-opens, auto-runs, or auto-moves anything. It only scans and shows a balloon/toast with the verdict (**Clean**, **Warn**, or **Block**) and the file name. **Clicking the notification** starts the normal SafeOpen flow for that file, where you choose whether to open.

Other watcher details:

- Capped in-memory dedupe so the same path is not scanned twice in one session.
- VirusTotal free limit of **4 lookups per minute** is queued (scans are not dropped); **Defender still runs right away**.
- Single instance via a named mutex — a second `--watch` exits cleanly.
- Tray menu: **Open SafeOpen**, **Pause watching**, **Exit**.

## Start with Windows (optional)

Off by default.

```bash
SafeOpen.exe --autostart on   # HKCU\...\Run\SafeOpen = "<exe>" --watch
SafeOpen.exe --autostart off  # removes only SafeOpen's Run value
```

`--uninstall` also removes the SafeOpen autostart value (as well as the context-menu keys).

## Right-click “Safe Open” menu

`SafeOpen.exe --install` registers a **per-user** shell verb (no admin) under:

```text
HKCU\Software\Classes\*\shell\SafeOpen
```

- **MUIVerb** = `Safe Open`
- **Icon** = full path to the current `SafeOpen.exe`
- **command** = `"<exe path>" "%1"`

`--uninstall` removes **only** those SafeOpen keys (nothing else under `*\shell`), and removes SafeOpen’s autostart Run value if present.

**Windows 11 note:** the classic `*\shell` verb appears under **Show more options** (or Shift+F10). A top-level Windows 11 context-menu entry needs a packaged `IExplorerCommand` handler, which is out of scope for this personal tool.

Re-run `--install` after moving or republishing the exe so the registered path stays correct.

## Sorting

After a **Clean** verdict (or **Open anyway** on Warn), SafeOpen moves the file into the rule’s `targetFolder` from `rules.json`, then opens it from the new location.

- Creates the destination folder if it is missing.
- Never overwrites: on a name clash uses `name (1).ext`, `name (2).ext`, …
- Never moves executables, scripts, Block verdicts, or files already inside their target folder.
- `rules.json` flag **`autoSort`** defaults to **true**. Set `"autoSort": false` to disable sorting globally.
- CLI **`--no-sort`** opens in place for that run only.
- If `File.Move` fails (locked file, permissions, cross-volume), SafeOpen falls back to **copy + delete** only when the copy verifies by **size and SHA-256**. Otherwise it opens in place and prints the error — it will not delete the original without a verified copy.

## Undo

Every successful move is appended to `%AppData%\SafeOpen\moves.log` as JSON lines:

```json
{"timestamp":"2026-12-12T19:00:00.0000000Z","from":"...","to":"...","sha256":"...","undone":false}
```

- `SafeOpen.exe --undo` reverses the most recent move that has not already been undone.
- `SafeOpen.exe --undo --list` shows the last 20 entries (newest first).
- Undo **refuses** if something now exists at the original path, or if the file’s SHA-256 changed — and explains why.
- Undone entries are **marked** (`"undone": true`); log lines are never deleted.
- The main window’s **Undo last move** button uses the same log.

## Scanning

On a normal open (and on `--dry-run --scan`), SafeOpen:

1. Computes a local **SHA-256** of the file.
2. Runs **Windows Defender** via `MpCmdRun.exe -Scan -ScanType 3 -File <path> -DisableRemediation` (120s timeout). It prefers the newest `%ProgramData%\Microsoft\Windows Defender\Platform\*\MpCmdRun.exe`, then `%ProgramFiles%\Windows Defender\MpCmdRun.exe`.
3. Optionally looks up the hash on **VirusTotal** (`GET /api/v3/files/{sha256}` with `x-apikey`). **Only the hash is sent** — the file is never uploaded.
4. Combines signals into a verdict:
   - **Clean** — sort (if enabled) then open via the existing route
   - **Warn** — suspicious VT hits, Defender could-not-scan, or a high-risk type mismatch; WinForms dialog with **Do not open** (default) and **Open anyway**
   - **Block** — Defender threat or VT `malicious >= 1`; dialog shows reasons + SHA-256 but **never** offers open or sort

Defender exit codes: `0` = clean, `2` = threat found, anything else (or a missing exe) = could not scan → **Warn**.

VirusTotal `404` means the hash is unknown — treated as **no data** (not clean, not bad). Missing API key skips VT. `401` / `429` / network errors are handled without crashing.

### Manual EICAR test (Windows only)

Do **not** commit an EICAR file. To exercise Defender by hand:

1. Create a new text file whose **entire contents** are the standard EICAR test string (the well-known `X5O!P%@AP...` line from [eicar.org](https://www.eicar.org/download-anti-malware-testfile/)).
2. Save it (for example as `eicar.com`) and run `SafeOpen.exe --dry-run --scan <path>`.
3. **Expected:** Windows Defender detects and typically **quarantines** the file. SafeOpen should report a Defender threat / **Block** verdict. Quarantine is normal for EICAR.

## Configuration (`rules.json`)

On first run, SafeOpen writes `%AppData%\SafeOpen\rules.json` with defaults:

| Extensions | Opener | Sort folder |
|------------|--------|-------------|
| `.stl`, `.3mf` | Bambu Studio (`C:\Program Files\Bambu Studio\bambu-studio.exe`, else shell default) | `Documents\3D Prints` |
| `.pdf` | shell default | `Documents\PDFs` |
| images (`.jpg`/`.jpeg`/`.png`/`.gif`/`.webp`/`.bmp`) | shell default | `Pictures\SafeOpen` |
| Office (`.doc`/`.docx`/`.xls`/`.xlsx`/`.ppt`/`.pptx`) | shell default | `Documents\Office` |
| archives (`.zip`/`.7z`/`.rar`/`.tar`/`.gz`) | shell default | `Downloads\Archives` |

Top-level flag:

```json
{
  "autoSort": true,
  "bambuStudioPath": "C:\\Program Files\\Bambu Studio\\bambu-studio.exe",
  "extensions": [ ... ]
}
```

Executables and scripts are never auto-opened or auto-sorted. If `rules.json` is missing or invalid JSON, SafeOpen reports the error and continues with built-in defaults (no crash). Older rules files that omit `autoSort` keep sorting enabled.

## VirusTotal API key

Store your key with Windows DPAPI (CurrentUser):

```bash
SafeOpen.exe --set-vt-key
```

The key is written to `%AppData%\SafeOpen\vt.key` (encrypted). The prompt uses **hidden console input** — never pass the key on the command line, and never commit or log a real key.

Optional **dev/test override** (takes precedence over the stored key): set `VIRUSTOTAL_API_KEY` in the environment. See [`.env.example`](.env.example).

Get a free key at: https://www.virustotal.com/gui/my-apikey

### VirusTotal free public API limits

- **4 lookups per minute**
- **500 lookups per day**

SafeOpen only sends the SHA-256 hash. Privacy: the file bytes never leave your machine for VirusTotal. The Downloads watcher queues VT lookups to respect the per-minute cap without dropping scans.

## Layout

```
SafeOpen.sln
Directory.Build.props
src/
  SafeOpen.Core/          # Detection, rules, routing, sorting, undo, watch policies, rate limit (testable on Linux)
  SafeOpen.App/           # WinForms + CLI + tray watcher + Defender + Registry + Process.Start launcher
tests/
  SafeOpen.Core.Tests/    # xUnit (temp dirs; fake clocks/registry; Windows-only facts skip on Linux)
.github/workflows/
  ci.yml                  # windows-latest: restore, build, test, publish artifact
  release.yml             # tag v*.*.*: test, publish zip + SHA256, GitHub Release
docs/release-notes/       # Release body markdown (e.g. v1.0.0.md)
```

## License / privacy

MIT License. Copyright (c) 2026 Zach Higley. See [LICENSE](LICENSE).

Personal-use tool. Keep API keys and `%AppData%\SafeOpen` data off git. This repository is **public** — never commit secrets or personal info. VirusTotal receives **only** the file hash when a key is configured.
