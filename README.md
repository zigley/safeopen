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
  -p:EnableCompressionInSingleFile=true \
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

# Print Store subscription / trial / offline-grace state
SafeOpen.exe --license-status

# Convert (scans first; refuses if flagged). Output next to source unless --out is set.
SafeOpen.exe --convert C:\Users\You\Downloads\photo.png --to jpg
SafeOpen.exe --convert a.png --convert b.png --to pdf --out C:\Users\You\Desktop
SafeOpen.exe --convert report.docx --to pdf
# Omit --to to pick a format in a dialog (Explorer "Convert with SafeOpen…")
SafeOpen.exe --convert C:\Users\You\Downloads\model.stl
```

`--dry-run` (alias `-n`) prints claimed type, detected type, mismatch/high-risk flags, chosen opener, and the planned sort path. It does **not** move files, does **not** launch an app, and does **not** scan unless `--scan` is also passed.

## Convert

Paid feature in packaged Store builds (same subscription/trial gate as scan/open/sort). Unpackaged zip builds stay ungated.

| From | To |
|------|----|
| Images (jpg/png/webp/heic/heif/bmp/gif/tiff/ico) | Other writable image formats, or PDF |
| PDF | PNG or JPG (one image per page in a folder named after the PDF) |
| Images (one or more) | Single PDF |
| STL / OBJ / 3MF | STL / OBJ / 3MF (geometry only; colors/materials dropped with a note) |
| Word (.docx/.doc/.rtf) | PDF via Microsoft Word COM if installed, else LibreOffice `soffice` headless |

Notes:

- HEIC/HEIF are **read-only** (write is not supported).
- JPG/WebP quality defaults to **90**. EXIF/GPS/XMP is **stripped by default**; pass `--keep-metadata` to keep it.
- Sources are scanned first; conversion is refused when the scan flags the file. A TOCTOU-safe temp snapshot is used after hashing.
- Default limits: 120s timeout, 500 MB input, Magick.NET pixel/dimension caps. Word is opened read-only with macros disabled.
- Word→PDF needs Microsoft Word or free LibreOffice on the machine (not bundled). Works from the MSIX full-trust process when Word/LibreOffice is available.
- Third-party licenses: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) (Magick.NET Apache-2.0 + ImageMagick + LGPL libheif; PDFtoImage MIT). PDFsharp was not used (AGPL dual-license).

## Drag-and-drop window

Launching `SafeOpen.exe` with **no arguments** opens the main window.

- Drop one or more **files** onto the window. Each file runs the **same pipeline** as right-click: detect → scan → verdict dialog when needed → sort → open.
- Files are processed **one at a time** off the busy UI path so the window stays responsive; a simple list shows name, detected type, verdict, and where it went.
- **Folders** are ignored with a status message (no recursion in this milestone).
- **Undo last move** calls the same undo as `SafeOpen.exe --undo`.
- **Convert…** picks files and a target format (same scan-then-convert pipeline as CLI / Explorer).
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
SafeOpen.exe --autostart on   # unpackaged: HKCU\...\Run\SafeOpen = "<exe>" --watch
SafeOpen.exe --autostart off  # unpackaged: removes only SafeOpen's Run value
```

When running as an **MSIX** package, `--autostart` enables or disables the manifest `windows.startupTask` (`SafeOpenWatcher`) instead of writing the Run key. Windows then launches `SafeOpen.exe` at sign-in; the app detects startup-task activation and starts the Downloads watcher.

`--uninstall` also disables autostart (Run value or startup task). Unpackaged uninstall also removes the HKCU context-menu keys.

## Right-click “Safe Open” menu

### Unpackaged (zip / `SafeOpen.exe --install`)

Registers a **per-user** shell verb (no admin) under:

```text
HKCU\Software\Classes\*\shell\SafeOpen
```

- **MUIVerb** = `Safe Open`
- **Icon** = full path to the current `SafeOpen.exe`
- **command** = `"<exe path>" "%1"`

`--uninstall` removes **only** those SafeOpen keys (nothing else under `*\shell`), and removes SafeOpen’s autostart Run value if present.

On Windows 11 the classic `*\shell` verb appears under **Show more options** (or Shift+F10).

Re-run `--install` after moving or republishing the unpackaged exe so the registered path stays correct.

### Packaged (MSIX / Store)

The package declares a File Explorer context menu via `desktop4:FileExplorerContextMenus` + `desktop5:ItemType Type="*"` and a COM `IExplorerCommand` handler (`SafeOpen.ShellExtension.dll`). That registration appears in the modern Windows 11 menu and on Windows 10 (1803+). `--install` / `--uninstall` do not write HKCU shell verbs when packaged; remove the package to remove the menu.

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

## Pricing and subscription

SafeOpen’s **Microsoft Store** build is **paid via a Store subscription add-on** (not Stripe). Billing, trials, and renewals go through the customer’s Microsoft account.

| Item | Choice |
|------|--------|
| App listing | Free to install (features gated by add-on) |
| Add-on type | **Subscription** (Durable subscription add-on) |
| Billing period | **Monthly** |
| Target price | **$2.50 / month** — Store price tiers use $0.10 steps from $0.99 (e.g. $2.39, **$2.49**, $2.59). **$2.50 is not a tier**; use the nearest tier **$2.49 USD** (confirm in Partner Center → view conversion table). See [Set and schedule pricing](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/add-on/schedule-pricing-changes) and [CLI price tier table](https://learn.microsoft.com/en-us/windows/apps/publish/msstore-dev-cli/commands). |
| Free trial | Owner intent: **14 days**. Partner Center only offers **1 week** or **1 month** for subscription add-ons ([Enter add-on properties](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/add-on/enter-app-properties), [Enable subscription add-ons](https://learn.microsoft.com/en-us/windows/uwp/monetize/enable-subscription-add-ons-for-your-app)). **Recommend 1 month** so the trial covers at least 14 days. Trial length cannot be changed after the add-on is published. |

### Partner Center steps (create the add-on)

Do this in Partner Center after the app product exists (owner account — not automated in this repo):

1. Open the **SafeOpen** app → **Add-ons** → **Create a new add-on**.
2. **Product type:** **Subscription** ([enable subscription add-ons](https://learn.microsoft.com/en-us/windows/uwp/monetize/enable-subscription-add-ons-for-your-app)).
3. Choose a **product ID** / Store ID you will paste into code (see below). Keep it stable.
4. **Properties:** Subscription period **Monthly**; Free trial **1 month** (nearest available option to a 14-day trial); Content type typically **Electronic software download**.
5. **Pricing and availability:** set base price to the **$2.49 USD** tier (or the Partner Center tier that maps to ~$2.49). Do **not** leave the default **Free** — subscription prices **cannot be raised** after publish ([price and availability](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/add-on/price-and-availability)).
6. Complete store listing fields for the add-on and **submit / publish** the add-on.
7. Copy the add-on’s **Store ID** and paste it into:
   - `src/SafeOpen.App/Licensing/StoreSubscriptionIds.cs` → `MonthlySubscriptionStoreId`
   - Document it in [`packaging/StoreIdentity.placeholders.md`](packaging/StoreIdentity.placeholders.md)

Until that Store ID replaces `PLACEHOLDER_SAFEOPEN_SUB_MONTHLY`, packaged builds treat the subscription as missing (Subscribe UI) unless you set a fake license for testing.

### Runtime gating

- **Packaged (MSIX / Store):** scanning, opening, and sorting require an **Active** subscription or **Trial**. Right-click, drag-drop, and watcher entry points share the same gate. The Downloads watcher **never auto-opens** and skips scans when the license has lapsed (balloon: subscribe).
- **Unpackaged zip:** ungated (local/dev build).
- **Offline grace:** last known Active/Trial status is cached in `%AppData%\SafeOpen\license-cache.json` for **72 hours** if the Store cannot be queried. Documented in code as `LicensePolicy.OfflineGracePeriod`.
- **APIs used:** `Windows.Services.Store.StoreContext` — `GetAppLicenseAsync` / `AddOnLicenses`, `GetAssociatedStoreProductsAsync` (`Durable`), `RequestPurchaseAsync`, with `WinRT.Interop.InitializeWithWindow` for desktop HWND ownership ([subscription sample](https://learn.microsoft.com/en-us/windows/uwp/monetize/enable-subscription-add-ons-for-your-app), [StoreContext desktop](https://learn.microsoft.com/en-us/windows/uwp/monetize/in-app-purchases-and-trials#using-the-storecontext-class-with-the-desktop-bridge), [InitializeWithWindow](https://learn.microsoft.com/en-us/windows/apps/develop/ui/display-ui-objects)).
- **CLI:** `SafeOpen.exe --license-status` prints the evaluated state.
- **Testing without Partner Center:** set `SAFEOPEN_FAKE_LICENSE` to `active`, `trial`, `expired`, or `offline` (see [`.env.example`](.env.example)). CI MSIX smoke uses `active` for `--license-status`.

### Certification / Store risks

- Subscription add-ons must be purchased **in-app** (not as a standalone Store listing product).
- Customers need a valid payment instrument even to start a free trial; they can cancel during the trial.
- Each customer can acquire a given subscription’s free trial **only once**.
- Justify `runFullTrust` on the app submission; keep privacy policy URL current if personal data is collected.
- Placeholder Store IDs / test-signed MSIX packages must not be submitted as production Store packages.

## Microsoft Store / MSIX packaging

SafeOpen can ship as a full-trust packaged desktop app (MSIX) without dropping core features. The unpackaged zip release path is unchanged.

| Piece | Location |
|-------|----------|
| Package manifest | [`packaging/Package.appxmanifest`](packaging/Package.appxmanifest) |
| Store identity placeholders | [`packaging/StoreIdentity.placeholders.md`](packaging/StoreIdentity.placeholders.md) |
| Build + self-sign script | [`packaging/build-msix.ps1`](packaging/build-msix.ps1) |
| Sideload smoke test | [`packaging/smoke-test-msix.ps1`](packaging/smoke-test-msix.ps1) |
| Explorer command DLL | [`src/SafeOpen.ShellExtension/`](src/SafeOpen.ShellExtension/) |

Local MSIX build (Windows + VS C++ build tools + Windows SDK):

```powershell
./packaging/build-msix.ps1 -Configuration Release
./packaging/smoke-test-msix.ps1 -MsixPath artifacts/msix/SafeOpen.msix
```

CI builds the `.msix`, signs it with a **throwaway** self-signed cert generated in the job (never committed), installs it with `Add-AppxPackage`, smoke-tests `--version` via the app execution alias, checks startup-task + context-menu manifest registrations, runs `--license-status` with `SAFEOPEN_FAKE_LICENSE=active`, and uploads artifact **`SafeOpen-msix`**.

### Partner Center (owner steps; not automated here)

1. Register a free **Individual** developer account at [storedeveloper.microsoft.com](https://storedeveloper.microsoft.com) (ID verification required). See [Open a developer account](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/open-a-developer-account).
2. **New product** → **MSIX or PWA app** → reserve the name **SafeOpen** ([Reserve your app name](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/reserve-your-apps-name)).
3. Open **Product management → Product identity** and copy values into the manifest ([View product identity details](https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details)):
   - `Package/Identity/Name` → `Identity/@Name`
   - `Package/Identity/Publisher` → `Identity/@Publisher` (`CN={GUID}`)
   - `Package/Properties/PublisherDisplayName` → `PublisherDisplayName`
4. On submission, justify the restricted capability **`runFullTrust`** (Desktop Bridge / full-trust WinForms desktop app that launches Defender and default apps). Create the monthly subscription add-on as described under **Pricing and subscription** above (payments are Store-managed add-on billing, not a third-party processor).

### Runtime notes when packaged

- HKCU shell / Run writes are **not** used; context menu and autostart come from the manifest.
- `%AppData%\SafeOpen` (`vt.key`, `moves.log`, `rules.json`, `license-cache.json`) is subject to MSIX AppData virtualization (private per-user/per-app copy for new files). Fine for app-private data; cleaned on uninstall.
- Full-trust (`mediumIL`) can still `Process.Start` `MpCmdRun.exe` and other apps (Bambu Studio / shell default).

## Layout

```
SafeOpen.sln
Directory.Build.props
src/
  SafeOpen.Core/             # Detection, rules, routing, sorting, undo, packaging switches (testable on Linux)
  SafeOpen.App/              # WinForms + CLI + tray watcher + Defender + Registry + StartupTask
  SafeOpen.ShellExtension/   # Native IExplorerCommand DLL for packaged context menus
packaging/                   # Package.appxmanifest, MSIX build + smoke scripts
tests/
  SafeOpen.Core.Tests/       # xUnit (temp dirs; fake clocks/registry; Windows-only facts skip on Linux)
.github/workflows/
  ci.yml                     # windows-latest: build/test/publish exe + MSIX artifact
  release.yml                # tag v*.*.*: test, publish zip + SHA256, GitHub Release
docs/release-notes/          # Release body markdown (e.g. v1.0.0.md)
```

## License / privacy

MIT License. Copyright (c) 2026 Zach Higley. See [LICENSE](LICENSE).

Personal-use tool. Keep API keys and `%AppData%\SafeOpen` data off git. This repository is **public** — never commit secrets or personal info. VirusTotal receives **only** the file hash when a key is configured.
