#Requires -Version 5.1
<#
.SYNOPSIS
  Publishes SafeOpen, builds the shell extension, packs an MSIX, and self-signs it for sideload/CI.

.NOTES
  Does not commit certificates. Generates a throwaway PFX in the work directory and deletes it
  after signing unless -KeepCert is passed.
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path,
    [string]$OutDir = $(Join-Path (Resolve-Path (Join-Path $PSScriptRoot "..")).Path "artifacts\msix"),
    [switch]$KeepCert
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Find-SdkTool {
    param([Parameter(Mandatory)][string]$Name)

    $kitsRoot = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
    if (-not (Test-Path $kitsRoot)) {
        throw "Windows 10 SDK not found under '$kitsRoot'."
    }

    $candidates = Get-ChildItem -Path $kitsRoot -Recurse -Filter $Name -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } |
        Sort-Object FullName -Descending

    if (-not $candidates) {
        throw "Could not find $Name in the Windows SDK."
    }

    return $candidates[0].FullName
}

function New-PackagePng {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][int]$Width,
        [Parameter(Mandatory)][int]$Height,
        [byte]$R = 32,
        [byte]$G = 96,
        [byte]$B = 160
    )

    Add-Type -AssemblyName System.Drawing
    $bitmap = New-Object System.Drawing.Bitmap $Width, $Height
    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.Clear([System.Drawing.Color]::FromArgb(255, $R, $G, $B))
            $font = New-Object System.Drawing.Font "Segoe UI", ([Math]::Max(8, [int]($Height / 6))), ([System.Drawing.FontStyle]::Bold)
            try {
                $brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
                try {
                    $graphics.DrawString("SO", $font, $brush, 4, 4)
                }
                finally {
                    $brush.Dispose()
                }
            }
            finally {
                $font.Dispose()
            }
        }
        finally {
            $graphics.Dispose()
        }

        $dir = Split-Path -Parent $Path
        if (-not (Test-Path $dir)) {
            New-Item -ItemType Directory -Path $dir | Out-Null
        }
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $bitmap.Dispose()
    }
}

Write-Host "RepoRoot: $RepoRoot"
Write-Host "OutDir:   $OutDir"

$payload = Join-Path $OutDir "payload"
$assets = Join-Path $payload "Assets"
$msixPath = Join-Path $OutDir "SafeOpen.msix"
$certPath = Join-Path $OutDir "SafeOpen-test.pfx"
$cerPath = Join-Path $OutDir "SafeOpen-test.cer"
$manifestSource = Join-Path $RepoRoot "packaging\Package.appxmanifest"
$manifestDest = Join-Path $payload "AppxManifest.xml"
$shellProj = Join-Path $RepoRoot "src\SafeOpen.ShellExtension\SafeOpen.ShellExtension.vcxproj"

if (Test-Path $OutDir) {
    Remove-Item -Recurse -Force $OutDir
}
New-Item -ItemType Directory -Path $payload | Out-Null
New-Item -ItemType Directory -Path $assets | Out-Null

Write-Host "Publishing SafeOpen (self-contained win-x64, not single-file)..."
dotnet publish (Join-Path $RepoRoot "src\SafeOpen.App\SafeOpen.App.csproj") `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $payload
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Write-Host "Building shell extension..."
$msbuild = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" `
    -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" |
    Select-Object -First 1
if (-not $msbuild) {
    throw "MSBuild not found. Install Visual Studio C++ build tools on the agent."
}

& $msbuild $shellProj /p:Configuration=$Configuration /p:Platform=x64 /m /v:minimal
if ($LASTEXITCODE -ne 0) { throw "Shell extension build failed." }

$shellDll = Join-Path $RepoRoot "src\SafeOpen.ShellExtension\bin\$Configuration\SafeOpen.ShellExtension.dll"
if (-not (Test-Path $shellDll)) {
    throw "Shell extension DLL missing at $shellDll"
}
Copy-Item $shellDll (Join-Path $payload "SafeOpen.ShellExtension.dll") -Force

Write-Host "Generating package logos..."
New-PackagePng -Path (Join-Path $assets "StoreLogo.png") -Width 50 -Height 50
New-PackagePng -Path (Join-Path $assets "Square44x44Logo.png") -Width 44 -Height 44
New-PackagePng -Path (Join-Path $assets "Square150x150Logo.png") -Width 150 -Height 150
New-PackagePng -Path (Join-Path $assets "Wide310x150Logo.png") -Width 310 -Height 150 -R 24 -G 72 -B 128

Copy-Item $manifestSource $manifestDest -Force

$makeAppx = Find-SdkTool -Name "MakeAppx.exe"
$signTool = Find-SdkTool -Name "signtool.exe"

Write-Host "Creating MSIX with MakeAppx..."
& $makeAppx pack /d $payload /p $msixPath /o
if ($LASTEXITCODE -ne 0) { throw "MakeAppx failed." }

Write-Host "Creating throwaway self-signed test certificate..."
$plainPassword = "SafeOpen-CI-" + [guid]::NewGuid().ToString("N")
$securePassword = ConvertTo-SecureString -String $plainPassword -Force -AsPlainText
$cert = New-SelfSignedCertificate `
    -Type Custom `
    -Subject "CN=SafeOpen Test" `
    -KeyUsage DigitalSignature `
    -FriendlyName "SafeOpen CI Test" `
    -CertStoreLocation "Cert:\CurrentUser\My" `
    -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")

Export-PfxCertificate -Cert $cert -FilePath $certPath -Password $securePassword | Out-Null
Export-Certificate -Cert $cert -FilePath $cerPath | Out-Null

Write-Host "Signing MSIX..."
& $signTool sign /fd SHA256 /a /f $certPath /p $plainPassword $msixPath
if ($LASTEXITCODE -ne 0) { throw "signtool failed." }
$plainPassword = $null
$securePassword = $null

# Trust the test cert for Add-AppxPackage on this machine (CI only).
Import-Certificate -FilePath $cerPath -CertStoreLocation "Cert:\LocalMachine\TrustedPeople" | Out-Null
Import-Certificate -FilePath $cerPath -CertStoreLocation "Cert:\LocalMachine\Root" | Out-Null

# Remove private key material from the user store.
Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -Force -ErrorAction SilentlyContinue

if (-not $KeepCert) {
    Remove-Item $certPath -Force -ErrorAction SilentlyContinue
}

Write-Host "MSIX ready: $msixPath"
Write-Output $msixPath
