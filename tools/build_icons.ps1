$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $scriptDir
$svgDir = Join-Path $rootDir 'assets\lucide'
$pngDir = Join-Path $rootDir 'assets\png'
$icoPath = Join-Path $rootDir 'assets\app.ico'
$licPath = Join-Path $rootDir 'assets\LUCIDE_LICENSES.txt'
$rasterCs = Join-Path $scriptDir 'SvgRasterizer.cs'

New-Item -ItemType Directory -Force -Path $svgDir | Out-Null
New-Item -ItemType Directory -Force -Path $pngDir | Out-Null

$icons = @(
    'trophy',
    'gamepad-2',
    'terminal',
    'cpu',
    'shield-x',
    'video',
    'users',
    'bell',
    'sparkles',
    'list-ordered',
    'ban',
    'download',
    'mic',
    'cloud',
    'wifi',
    'star',
    'send',
    'play',
    'square',
    'refresh-cw',
    'zap',
    'clock'
)

$baseRaw = 'https://raw.githubusercontent.com/lucide-icons/lucide/main'
Write-Host 'Fetching Lucide ISC LICENSE...'
$licenseText = (Invoke-WebRequest -Uri "$baseRaw/LICENSE" -UseBasicParsing -TimeoutSec 15).Content

Add-Type -Path $rasterCs -ReferencedAssemblies @('System.Drawing.dll', 'System.Xml.dll')

$hashRows = New-Object System.Collections.Generic.List[string]
foreach ($name in $icons) {
    $url = "$baseRaw/icons/$name.svg"
    $svgPath = Join-Path $svgDir "$name.svg"
    $pngPath = Join-Path $pngDir "$name.png"

    Write-Host "Fetching & verifying $name.svg..."
    $resp = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 15
    [System.IO.File]::WriteAllText($svgPath, $resp.Content, (New-Object System.Text.UTF8Encoding($false)))

    [SvgRasterizer]::ValidateSvgFile($svgPath)
    $sha = (Get-FileHash -Path $svgPath -Algorithm SHA256).Hash
    [SvgRasterizer]::RenderSvgToPng($svgPath, $pngPath, 64, [System.Drawing.Color]::White)
    $hashRows.Add(("{0,-16} {1}  {2}" -f "$name.svg", $sha, $url))
}

Write-Host 'Generating multi-size assets\app.ico from gamepad-2.svg...'
[SvgRasterizer]::BuildAppIco((Join-Path $svgDir 'gamepad-2.svg'), $icoPath)

$licBody = @"
PS5DebugToast - Third-Party Open-Source Asset Attribution
=========================================================

Icon Set: Lucide Icons (https://github.com/lucide-icons/lucide)
All bundled icons were fetched directly from the official Lucide GitHub repository,
strictly XML-validated (no scripts, DTDs, event handlers, or external references),
and rasterized locally to 64x64 transparent PNGs and app.ico.

--- Lucide License (ISC) ---
$licenseText

--- Verified SVG Sources & SHA-256 Checksums ---
$($hashRows -join "`r`n")
"@
[System.IO.File]::WriteAllText($licPath, $licBody, (New-Object System.Text.UTF8Encoding($false)))

Write-Host ("Done: {0} icons verified & rasterized, app.ico ({1:N0} bytes), THIRD_PARTY_LICENSES.txt written." -f $icons.Count, (Get-Item $icoPath).Length)
