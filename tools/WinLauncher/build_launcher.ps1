param(
    [string]$OutExe = '',
    [string]$LlvmBin = $env:LLVM_BIN
)

$ErrorActionPreference = 'Stop'
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $scriptDir '..\..'))

if ([string]::IsNullOrWhiteSpace($OutExe)) {
    $OutExe = Join-Path $repoRoot 'PS5DebugToast.exe'
} else {
    $OutExe = [System.IO.Path]::GetFullPath($OutExe)
}

function Find-LlvmTool([string[]]$Names, [string]$PreferredBin) {
    $searchDirs = [System.Collections.Generic.List[string]]::new()
    if (-not [string]::IsNullOrWhiteSpace($PreferredBin) -and (Test-Path $PreferredBin)) {
        $searchDirs.Add($PreferredBin)
    }

    $localLlvmRoot = Join-Path $HOME '.local\tools\llvm-mingw'
    if (Test-Path $localLlvmRoot) {
        Get-ChildItem $localLlvmRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
            $bin = Join-Path $_.FullName 'bin'
            if (Test-Path $bin) { $searchDirs.Add($bin) }
        }
    }

    foreach ($dir in $searchDirs) {
        foreach ($name in $Names) {
            $candidate = Join-Path $dir $name
            if (Test-Path $candidate) { return $candidate }
        }
    }

    foreach ($name in $Names) {
        $cmd = Get-Command $name -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
    }
    return $null
}

$clang = Find-LlvmTool @('x86_64-w64-mingw32-clang.exe', 'clang.exe') $LlvmBin
$windres = Find-LlvmTool @('x86_64-w64-mingw32-windres.exe', 'llvm-windres.exe', 'windres.exe') $LlvmBin

if (-not $clang) {
    throw "Could not locate x86_64-w64-mingw32-clang.exe (or clang.exe). Set -LlvmBin or `$env:LLVM_BIN."
}
if (-not $windres) {
    throw "Could not locate x86_64-w64-mingw32-windres.exe (or llvm-windres.exe). Set -LlvmBin or `$env:LLVM_BIN."
}

$outDir = Split-Path -Parent $OutExe
if (-not [string]::IsNullOrWhiteSpace($outDir) -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

$resPath = Join-Path $scriptDir 'launcher.res.obj'
$target = (& $clang -dumpmachine 2>&1 | Out-String).Trim()
Write-Host "Using clang: $clang (target=$target)"
Push-Location $scriptDir
try {
    & $windres -O coff -i 'launcher.rc' -o $resPath
    if ($LASTEXITCODE -ne 0) { throw "windres failed with exit code $LASTEXITCODE" }

    if ($target -match 'msvc') {
        & $clang -O2 -Wall -Wextra -Werror 'launcher.c' $resPath -o $OutExe -luser32 -lkernel32 '-Wl,/SUBSYSTEM:WINDOWS'
    } else {
        & $clang -O2 -Wall -Wextra -Werror -municode -mwindows -s 'launcher.c' $resPath -o $OutExe -luser32
    }
    if ($LASTEXITCODE -ne 0) { throw "clang failed with exit code $LASTEXITCODE" }
}
finally {
    Pop-Location
    if (Test-Path $resPath) { Remove-Item $resPath -Force }
}

Write-Host ("Built {0} ({1:N0} bytes)" -f $OutExe, (Get-Item $OutExe).Length) -ForegroundColor Green
