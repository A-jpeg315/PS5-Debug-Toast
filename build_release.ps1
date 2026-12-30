param(
    [string]$Version = '1.0.1',
    [string]$DaemonVersion = '1.0.1',
    [string]$DotNetExe = $env:DOTNET_EXE,
    [string]$SdkRoot = $env:PS5_PAYLOAD_SDK,
    [string]$LlvmBin = $env:LLVM_BIN,
    [switch]$SkipElfBuild,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root 'dist'
$stage = Join-Path $dist '_stage'

if ([string]::IsNullOrWhiteSpace($DotNetExe)) {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) {
        $DotNetExe = $cmd.Source
    } else {
        $localDotnet = Join-Path $HOME '.local\tools\dotnet\dotnet.exe'
        if (Test-Path $localDotnet) { $DotNetExe = $localDotnet }
    }
}
if ([string]::IsNullOrWhiteSpace($DotNetExe) -or -not (Test-Path $DotNetExe)) {
    throw "dotnet SDK not found. Install .NET 10 SDK or set `$env:DOTNET_EXE."
}

$env:DOTNET_ROOT = Split-Path -Parent $DotNetExe
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

# Clean dist/
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Path $dist -Force | Out-Null
New-Item -ItemType Directory -Path $stage -Force | Out-Null

# 1. Build PS5 ELF payloads
if (-not $SkipElfBuild) {
    Write-Host "=== [1/6] Building PS5 ELF payloads ===" -ForegroundColor Cyan
    $elfArgs = @()
    if (-not [string]::IsNullOrWhiteSpace($SdkRoot)) { $elfArgs += @('-SdkRoot', $SdkRoot) }
    if (-not [string]::IsNullOrWhiteSpace($LlvmBin)) { $elfArgs += @('-LlvmBin', $LlvmBin) }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'elf\build_elf.ps1') @elfArgs
    if ($LASTEXITCODE -ne 0) { throw "ELF build failed" }
}

# Copy standalone ELFs directly to dist/
Copy-Item (Join-Path $root 'elf\ps5_toastd.elf') (Join-Path $dist "ps5_toastd-v$DaemonVersion-ps5.elf") -Force
Copy-Item (Join-Path $root 'elf\ps5_toast_oneshot.elf') (Join-Path $dist "ps5_toast_oneshot-v$DaemonVersion-ps5.elf") -Force

# 2. Run automated xUnit test suite
if (-not $SkipTests) {
    Write-Host "=== [2/6] Running PS5DebugToast.Tests ===" -ForegroundColor Cyan
    & $DotNetExe test (Join-Path $root 'PS5DebugToast.Tests\PS5DebugToast.Tests.csproj') -c Release -m:2 /nodeReuse:false
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed" }
}

# Helper to copy GPLv3 sidecar payloads cleanly
function Copy-SidecarPayloads([string]$destDir) {
    $pDir = Join-Path $destDir 'payloads'
    New-Item -ItemType Directory -Path $pDir -Force | Out-Null
    Copy-Item (Join-Path $root 'elf\ps5_toastd.elf') (Join-Path $pDir 'ps5_toastd.elf') -Force
    Copy-Item (Join-Path $root 'elf\ps5_toast_oneshot.elf') (Join-Path $pDir 'ps5_toast_oneshot.elf') -Force
    Copy-Item (Join-Path $root 'elf\ps5_toastd.c') (Join-Path $pDir 'ps5_toastd.c') -Force
    Copy-Item (Join-Path $root 'elf\ps5_toast_oneshot.c') (Join-Path $pDir 'ps5_toast_oneshot.c') -Force
    Copy-Item (Join-Path $root 'elf\LICENSE') (Join-Path $pDir 'LICENSE-GPLv3.txt') -Force
}

# 3. Publish Windows x64 (root launcher + app\ WinUI 3 + cli\ trimmed single-file CLI)
Write-Host "=== [3/6] Publishing Windows x64 bundle ===" -ForegroundColor Cyan
$winStage = Join-Path $stage 'win-x64'
$winAppDir = Join-Path $winStage 'app'
$winCliDir = Join-Path $winStage 'cli'
New-Item -ItemType Directory -Path $winAppDir, $winCliDir -Force | Out-Null

& $DotNetExe publish (Join-Path $root 'PS5DebugToast.WinUI\PS5DebugToast.WinUI.csproj') `
    -c Release -r win-x64 -p:Platform=x64 `
    --self-contained false `
    -p:WindowsAppSDKSelfContained=false `
    -p:DebugType=none -p:DebugSymbols=false `
    -m:2 /nodeReuse:false `
    -o $winAppDir
if ($LASTEXITCODE -ne 0) { throw "WinUI publish failed" }

# Verify compiled WinUI 3 XAML (.xbf) and PRI (.pri) assets made it into the published app\ folder
$requiredWinUiAssets = @(
    'App.xbf',
    'MainWindow.xbf',
    'PS5DebugToast.WinUI.pri',
    'Controls\ToasterMascotControl.xbf',
    'Styles\BrandResources.xbf',
    'Views\ConsoleHubPage.xbf',
    'Views\PresetDeckPage.xbf',
    'Views\SequenceDirectorPage.xbf',
    'Views\SettingsPage.xbf',
    'Views\ToastStudioPage.xbf'
)
foreach ($rel in $requiredWinUiAssets) {
    $assetPath = Join-Path $winAppDir $rel
    if (-not (Test-Path $assetPath)) {
        throw "WinUI publish missing required asset: $rel ($assetPath)"
    }
}
Write-Host "OK: Verified all $($requiredWinUiAssets.Count) compiled WinUI XBF/PRI assets in app\" -ForegroundColor Green

# Keep a single canonical payloads\ directory at the root of the bundle
$dupPayloads = Join-Path $winAppDir 'payloads'
if (Test-Path $dupPayloads) { Remove-Item $dupPayloads -Recurse -Force }

$winCliTmp = Join-Path $stage 'win-cli-tmp'
& $DotNetExe publish (Join-Path $root 'PS5DebugToast.Cli\PS5DebugToast.Cli.csproj') `
    -c Release -r win-x64 `
    --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=true `
    -p:DebugType=none -p:DebugSymbols=false `
    -m:2 /nodeReuse:false `
    -o $winCliTmp
if ($LASTEXITCODE -ne 0) { throw "Windows CLI publish failed" }
Copy-Item (Join-Path $winCliTmp 'ps5debugtoast.exe') (Join-Path $winCliDir 'ps5debugtoast.exe') -Force

# Build root native Win32 launcher (only .exe in root folder)
$winLauncherExe = Join-Path $winStage 'PS5DebugToast.exe'
$launcherArgs = @('-OutExe', $winLauncherExe)
if (-not [string]::IsNullOrWhiteSpace($LlvmBin)) { $launcherArgs += @('-LlvmBin', $LlvmBin) }
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'tools\WinLauncher\build_launcher.ps1') @launcherArgs
if ($LASTEXITCODE -ne 0) { throw "Root Windows launcher build failed" }
Copy-Item $winLauncherExe (Join-Path $root 'PS5DebugToast.exe') -Force

# Strip any stray .pdb files
Get-ChildItem $winStage -Filter '*.pdb' -Recurse | Remove-Item -Force
Copy-SidecarPayloads $winStage
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $winStage 'LICENSE') -Force
Copy-Item (Join-Path $root 'THIRD_PARTY_LICENSES.txt') (Join-Path $winStage 'THIRD_PARTY_LICENSES.txt') -Force
Copy-Item (Join-Path $root 'README.md') (Join-Path $winStage 'README.md') -Force

# Live launch smoke test on staged Windows bundle (root launcher -> app\PS5DebugToast.WinUI.exe)
Write-Host "Running staged Windows bundle --check and --smoke-ui..." -ForegroundColor Cyan
$chkProc = Start-Process -FilePath $winLauncherExe -ArgumentList '--check' -Wait -PassThru -NoNewWindow
if ($chkProc.ExitCode -ne 0) { throw "Staged Windows bundle --check failed ($($chkProc.ExitCode))" }
$smokeProc = Start-Process -FilePath $winLauncherExe -ArgumentList '--smoke-ui' -Wait -PassThru -NoNewWindow
if ($smokeProc.ExitCode -ne 0) { throw "Staged Windows bundle --smoke-ui failed ($($smokeProc.ExitCode))" }
$winAppExe = [System.IO.Path]::GetFullPath((Join-Path $winAppDir 'PS5DebugToast.WinUI.exe'))
for ($i = 0; $i -lt 30; $i++) {
    $stillRunning = Get-Process -Name 'PS5DebugToast.WinUI' -ErrorAction SilentlyContinue | Where-Object {
        try { $_.Path -and ([System.IO.Path]::GetFullPath($_.Path) -ieq $winAppExe) } catch { $false }
    }
    if (-not $stillRunning) { break }
    Start-Sleep -Milliseconds 100
}
Start-Sleep -Milliseconds 200
Write-Host "OK: Staged Windows bundle launched and passed 5-tab smoke test" -ForegroundColor Green

$winZip = Join-Path $dist "PS5DebugToast-V$Version-win-x64.zip"
Compress-Archive -Path (Join-Path $winStage '*') -DestinationPath $winZip -CompressionLevel Optimal -Force
Write-Host ("Built {0} ({1:N0} bytes)" -f $winZip, (Get-Item $winZip).Length)

# 4. Publish Linux x64 & ARM64 (self-contained single-file CLI + Avalonia Desktop)
Write-Host "=== [4/6] Publishing & packing Linux x64 and ARM64 tarballs ===" -ForegroundColor Cyan
$packerProj = Join-Path $root 'tools\LinuxPacker\LinuxPacker.csproj'
& $DotNetExe build $packerProj -c Release -m:2 /nodeReuse:false
if ($LASTEXITCODE -ne 0) { throw "LinuxPacker build failed" }
$packerDll = Join-Path $root 'tools\LinuxPacker\bin\Release\net10.0\LinuxPacker.dll'

foreach ($rid in @('linux-x64', 'linux-arm64')) {
    $linStage = Join-Path $stage $rid
    $binDir = Join-Path $linStage 'bin'
    $appDir = Join-Path $linStage 'share\applications'
    $icoDir = Join-Path $linStage 'share\icons\hicolor\scalable\apps'
    New-Item -ItemType Directory -Path $binDir, $appDir, $icoDir -Force | Out-Null

    $cliOut = Join-Path $stage "$rid-cli"
    & $DotNetExe publish (Join-Path $root 'PS5DebugToast.Cli\PS5DebugToast.Cli.csproj') `
        -c Release -r $rid `
        --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=true `
        -p:PublishReadyToRun=false -p:DebugType=none -p:DebugSymbols=false `
        -m:2 /nodeReuse:false `
        -o $cliOut
    if ($LASTEXITCODE -ne 0) { throw "CLI publish failed for $rid" }
    Copy-Item (Join-Path $cliOut 'ps5debugtoast') (Join-Path $binDir 'ps5debugtoast') -Force

    $deskOut = Join-Path $stage "$rid-desktop"
    & $DotNetExe publish (Join-Path $root 'PS5DebugToast.Desktop\PS5DebugToast.Desktop.csproj') `
        -c Release -r $rid `
        --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:PublishTrimmed=false -p:PublishReadyToRun=false -p:DebugType=none -p:DebugSymbols=false `
        -m:2 /nodeReuse:false `
        -o $deskOut
    if ($LASTEXITCODE -ne 0) { throw "Desktop publish failed for $rid" }
    Copy-Item (Join-Path $deskOut 'ps5debugtoast-desktop') (Join-Path $binDir 'ps5debugtoast-desktop') -Force

    Copy-SidecarPayloads $linStage
    Copy-Item (Join-Path $root 'packaging\linux\ps5debugtoast.desktop') (Join-Path $appDir 'ps5debugtoast.desktop') -Force
    Copy-Item (Join-Path $root 'packaging\linux\ps5debugtoast.svg') (Join-Path $icoDir 'ps5debugtoast.svg') -Force
    Copy-Item (Join-Path $root 'packaging\linux\install-linux.sh') (Join-Path $linStage 'install-linux.sh') -Force
    Copy-Item (Join-Path $root 'packaging\linux\uninstall-linux.sh') (Join-Path $linStage 'uninstall-linux.sh') -Force
    Copy-Item (Join-Path $root 'packaging\linux\README-LINUX.md') (Join-Path $linStage 'README-LINUX.md') -Force
    Copy-Item (Join-Path $root 'LICENSE') (Join-Path $linStage 'LICENSE') -Force
    Copy-Item (Join-Path $root 'THIRD_PARTY_LICENSES.txt') (Join-Path $linStage 'THIRD_PARTY_LICENSES.txt') -Force

    $rootName = "ps5debugtoast-V$Version-$rid"
    $tarPath = Join-Path $dist "$rootName.tar.gz"
    & $DotNetExe $packerDll $linStage $tarPath $rootName
    if ($LASTEXITCODE -ne 0) { throw "LinuxPacker failed for $rid" }
}

# 5. Automated leak scan (source + staged release binaries; never embeds private literals in repo)
Write-Host "=== [5/6] Running personal path / IP leak scan ===" -ForegroundColor Cyan
$needles = [System.Collections.Generic.List[string]]::new()
$needles.Add('C:\Users\')
$needles.Add('/home/')
$needles.Add('.gemini\antigravity')
$needles.Add('192.168.1.')
if (-not [string]::IsNullOrWhiteSpace($env:RELEASE_LEAK_PATTERNS)) {
    foreach ($p in ($env:RELEASE_LEAK_PATTERNS -split ',')) {
        if (-not [string]::IsNullOrWhiteSpace($p)) { $needles.Add($p.Trim()) }
    }
}
$leakHits = 0
$selfPath = [System.IO.Path]::GetFullPath($MyInvocation.MyCommand.Path)

$localStateNames = @('settings.json', 'custom_presets.json', 'custom_sequences.json', 'send_history.json')
$sourceFiles = Get-ChildItem $root -Recurse -File | Where-Object {
    $_.FullName -notmatch '\\(bin|obj|dist|\.agent|\.git|ui-test-artifacts)\\' -and
    $_.FullName -ne $selfPath -and
    ($localStateNames -notcontains $_.Name) -and
    $_.Extension -in @('.cs','.c','.h','.xaml','.axaml','.csproj','.props','.ps1','.sh','.md','.txt','.json','.yml','.yaml','.desktop','.svg')
}
foreach ($f in $sourceFiles) {
    $content = [System.IO.File]::ReadAllText($f.FullName)
    foreach ($n in $needles) {
        if ($content.IndexOf($n, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
            # Allow generic docs mentioning ~/.config or placeholder C:\Users\... isn't expected in code
            Write-Host "LEAK [SRC]: $($f.FullName) contains '$n'" -ForegroundColor Red
            $leakHits++
        }
    }
}

$ourBins = @(
    (Join-Path $stage 'win-x64\PS5DebugToast.exe'),
    (Join-Path $stage 'win-x64\app\PS5DebugToast.WinUI.dll'),
    (Join-Path $stage 'win-x64\app\PS5DebugToast.WinUI.exe'),
    (Join-Path $stage 'win-x64\app\PS5DebugToast.Core.dll'),
    (Join-Path $stage 'win-x64\cli\ps5debugtoast.exe'),
    (Join-Path $dist "ps5_toastd-v$DaemonVersion-ps5.elf"),
    (Join-Path $dist "ps5_toast_oneshot-v$DaemonVersion-ps5.elf")
)
foreach ($b in $ourBins) {
    if (-not (Test-Path $b)) { continue }
    $bytes = [System.IO.File]::ReadAllBytes($b)
    $ascii = [System.Text.Encoding]::ASCII.GetString($bytes)
    $utf16 = [System.Text.Encoding]::Unicode.GetString($bytes)
    foreach ($n in $needles) {
        if ($ascii.IndexOf($n, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 -or
            $utf16.IndexOf($n, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
            Write-Host "LEAK [BIN]: $b contains '$n'" -ForegroundColor Red
            $leakHits++
        }
    }
}

if ($leakHits -gt 0) {
    throw "Leak scan FAILED with $leakHits hit(s)!"
}
Write-Host "OK: 0 personal path / private IP leaks found across source and release binaries" -ForegroundColor Green

# Cleanup staging folder and generate SHA256SUMS.txt
Remove-Item $stage -Recurse -Force

Write-Host "=== [6/6] Generating SHA256SUMS.txt (LF endings for GNU sha256sum -c) ===" -ForegroundColor Cyan
$sumLines = Get-ChildItem $dist -File | Where-Object { $_.Name -ne 'SHA256SUMS.txt' } | Sort-Object Name | ForEach-Object {
    "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
}
$sumText = ($sumLines -join "`n") + "`n"
[System.IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'), $sumText, (New-Object System.Text.UTF8Encoding($false)))
$sumLines | ForEach-Object { Write-Host "  $_" }

Write-Host "Release bundle complete: $dist" -ForegroundColor Green
