$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $csc)) {
    throw "Compiler not found: $csc"
}

$asmInfo = Join-Path $scriptDir 'AssemblyInfo.cs'
$progSrc = Join-Path $scriptDir 'Program.cs'
$srcDir = Join-Path $scriptDir 'src'
$ico = Join-Path $scriptDir 'assets\app.ico'
$pngDir = Join-Path $scriptDir 'assets\png'
$out = Join-Path $scriptDir 'PS5DebugToast.exe'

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

$argsList = New-Object System.Collections.Generic.List[string]
$argsList.Add('/nologo')
$argsList.Add('/target:winexe')
$argsList.Add('/optimize+')
$argsList.Add('/warn:4')
$argsList.Add('/r:System.dll')
$argsList.Add('/r:System.Core.dll')
$argsList.Add('/r:System.Drawing.dll')
$argsList.Add('/r:System.Windows.Forms.dll')
$argsList.Add('/r:System.Web.Extensions.dll')
$argsList.Add("/win32icon:$ico")

foreach ($name in $icons) {
    $pngPath = Join-Path $pngDir "$name.png"
    if (-not (Test-Path $pngPath)) {
        throw "Missing icon PNG: $pngPath (run tools\build_icons.ps1 first)"
    }
    $argsList.Add("/resource:$pngPath,$name.png")
}

$argsList.Add("/out:$out")
$argsList.Add($asmInfo)
$argsList.Add($progSrc)

if (Test-Path $srcDir) {
    $csFiles = Get-ChildItem -Path $srcDir -Filter '*.cs' | Sort-Object Name
    foreach ($f in $csFiles) {
        $argsList.Add($f.FullName)
    }
}

& $csc @argsList

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$info = Get-Item $out
Write-Host ("Built {0} ({1:N0} bytes)" -f $info.FullName, $info.Length)
