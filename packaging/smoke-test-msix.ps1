#Requires -Version 5.1
<#
.SYNOPSIS
  Installs a sideloaded SafeOpen MSIX and smoke-tests alias, startup task, and context-menu registration.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$MsixPath,
    [string]$ExpectedVersion = "1.0.0"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

if (-not (Test-Path $MsixPath)) {
    throw "MSIX not found: $MsixPath"
}

Write-Host "Removing any previous SafeOpen placeholder package..."
Get-AppxPackage -Name "SafeOpen.Placeholder" -ErrorAction SilentlyContinue | Remove-AppxPackage -ErrorAction SilentlyContinue

Write-Host "Installing $MsixPath ..."
Add-AppxPackage -Path $MsixPath

$pkg = Get-AppxPackage -Name "SafeOpen.Placeholder" | Select-Object -First 1
if (-not $pkg) {
    throw "Package SafeOpen.Placeholder was not installed."
}

Write-Host "Installed: $($pkg.PackageFullName)"
Write-Host "Location:  $($pkg.InstallLocation)"

Write-Host "Checking AppExecutionAlias (--version)..."
$aliasCandidates = @(
    (Join-Path $env:LOCALAPPDATA "Microsoft\WindowsApps\SafeOpen.exe"),
    "SafeOpen.exe"
)

$versionOutput = $null
$workingAlias = $null
foreach ($alias in $aliasCandidates) {
    try {
        $versionOutput = & $alias --version 2>&1 | Out-String
        $workingAlias = $alias
        break
    }
    catch {
        Write-Host "Alias launch via '$alias' failed: $($_.Exception.Message)"
    }
}

if (-not $workingAlias) {
    throw "Could not launch SafeOpen via app execution alias."
}

$versionOutput = $versionOutput.Trim()
Write-Host "Version output: $versionOutput"
if ($versionOutput -notmatch [regex]::Escape($ExpectedVersion)) {
    throw "Expected version '$ExpectedVersion' in output, got '$versionOutput'."
}

Write-Host "Checking package manifest extensions..."
$manifestPath = Join-Path $pkg.InstallLocation "AppxManifest.xml"
if (-not (Test-Path $manifestPath)) {
    throw "Installed AppxManifest.xml missing."
}

[xml]$manifest = Get-Content -Raw $manifestPath
$ns = New-Object System.Xml.XmlNamespaceManager($manifest.NameTable)
$ns.AddNamespace("def", "http://schemas.microsoft.com/appx/manifest/foundation/windows10")
$ns.AddNamespace("desktop", "http://schemas.microsoft.com/appx/manifest/desktop/windows10")
$ns.AddNamespace("desktop4", "http://schemas.microsoft.com/appx/manifest/desktop/windows10/4")
$ns.AddNamespace("desktop5", "http://schemas.microsoft.com/appx/manifest/desktop/windows10/5")
$ns.AddNamespace("uap3", "http://schemas.microsoft.com/appx/manifest/uap/windows10/3")
$ns.AddNamespace("com", "http://schemas.microsoft.com/appx/manifest/com/windows10")

$startup = $manifest.SelectSingleNode("//desktop:StartupTask[@TaskId='SafeOpenWatcher']", $ns)
if (-not $startup) {
    throw "windows.startupTask SafeOpenWatcher not present in installed manifest."
}
Write-Host "Startup task registration present (TaskId=SafeOpenWatcher)."

$verb = $manifest.SelectSingleNode("//desktop5:Verb[@Id='SafeOpen']", $ns)
if (-not $verb) {
    throw "desktop5:Verb SafeOpen (FileExplorerContextMenus) not present in installed manifest."
}
Write-Host "Context menu registration present (desktop5:Verb Id=SafeOpen, Clsid=$($verb.GetAttribute('Clsid')))."

$convertVerb = $manifest.SelectSingleNode("//desktop5:Verb[@Id='SafeOpenConvert']", $ns)
if (-not $convertVerb) {
    throw "desktop5:Verb SafeOpenConvert (FileExplorerContextMenus) not present in installed manifest."
}
Write-Host "Convert context menu registration present (desktop5:Verb Id=SafeOpenConvert, Clsid=$($convertVerb.GetAttribute('Clsid')))."

$comClass = $manifest.SelectSingleNode("//com:Class[@Id='7F3E9A2C-4B81-4D6E-9C15-8A0F2E6D1B47']", $ns)
if (-not $comClass) {
    throw "com:Class for IExplorerCommand CLSID missing from installed manifest."
}

$convertClass = $manifest.SelectSingleNode("//com:Class[@Id='A1B2C3D4-E5F6-7890-ABCD-EF1234567890']", $ns)
if (-not $convertClass) {
    throw "com:Class for Convert IExplorerCommand CLSID missing from installed manifest."
}

$shellDll = Join-Path $pkg.InstallLocation "SafeOpen.ShellExtension.dll"
if (-not (Test-Path $shellDll)) {
    throw "SafeOpen.ShellExtension.dll missing from package payload."
}

$aliasNode = $manifest.SelectSingleNode("//desktop:ExecutionAlias[@Alias='SafeOpen.exe']", $ns)
if (-not $aliasNode) {
    throw "App execution alias SafeOpen.exe missing from installed manifest."
}

Write-Host "Enabling startup task via SafeOpen --autostart on..."
& $workingAlias --autostart on
if ($LASTEXITCODE -ne 0) {
    throw "--autostart on failed with exit code $LASTEXITCODE"
}

# Confirm startup task state under the package's SystemAppData when present.
$startupStateRoot = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\SystemAppData"
if (Test-Path $startupStateRoot) {
    Write-Host "Startup SystemAppData present: $startupStateRoot"
}

Write-Host "Checking --license-status with SAFEOPEN_FAKE_LICENSE=active..."
$previousFake = $env:SAFEOPEN_FAKE_LICENSE
try {
    $env:SAFEOPEN_FAKE_LICENSE = "active"
    $licenseOutput = & $workingAlias --license-status 2>&1 | Out-String
    Write-Host $licenseOutput
    if ($LASTEXITCODE -ne 0) {
        throw "--license-status with fake active failed with exit code $LASTEXITCODE"
    }
    if ($licenseOutput -notmatch "Active|Trial|OfflineGrace|NotRequired") {
        throw "Unexpected --license-status output (expected an allowing state)."
    }
}
finally {
    if ($null -eq $previousFake) {
        Remove-Item Env:SAFEOPEN_FAKE_LICENSE -ErrorAction SilentlyContinue
    }
    else {
        $env:SAFEOPEN_FAKE_LICENSE = $previousFake
    }
}

Write-Host "Smoke-testing --convert PNG to JPG..."
$sampleDir = Join-Path $env:TEMP ("SafeOpenConvertSmoke-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $sampleDir | Out-Null
try {
    Add-Type -AssemblyName System.Drawing
    $bmpPath = Join-Path $sampleDir "sample.png"
    $bmp = New-Object System.Drawing.Bitmap 16, 16
    try {
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try {
            $g.Clear([System.Drawing.Color]::SteelBlue)
        }
        finally {
            $g.Dispose()
        }
        $bmp.Save($bmpPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $bmp.Dispose()
    }

    $previousFake = $env:SAFEOPEN_FAKE_LICENSE
    try {
        $env:SAFEOPEN_FAKE_LICENSE = "active"
        $convertOut = & $workingAlias --convert $bmpPath --to jpg --out $sampleDir 2>&1 | Out-String
        Write-Host $convertOut
        if ($LASTEXITCODE -ne 0) {
            throw "--convert PNG to JPG failed with exit code $LASTEXITCODE"
        }
        $jpg = Get-ChildItem -Path $sampleDir -Filter "*.jpg" | Select-Object -First 1
        if (-not $jpg) {
            throw "Expected a .jpg output next to the sample PNG."
        }
        Write-Host "Convert smoke wrote $($jpg.FullName)"
    }
    finally {
        if ($null -eq $previousFake) {
            Remove-Item Env:SAFEOPEN_FAKE_LICENSE -ErrorAction SilentlyContinue
        }
        else {
            $env:SAFEOPEN_FAKE_LICENSE = $previousFake
        }
    }
}
finally {
    Remove-Item -Recurse -Force $sampleDir -ErrorAction SilentlyContinue
}

Write-Host "Smoke test passed."
