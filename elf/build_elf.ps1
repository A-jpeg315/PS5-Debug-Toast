param(
    [string]$SdkRoot = $env:PS5_PAYLOAD_SDK,
    [string]$LlvmBin = $env:LLVM_BIN
)

$ErrorActionPreference = 'Stop'
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path

# Portable SDK discovery (env var -> standard locations)
if ([string]::IsNullOrWhiteSpace($SdkRoot)) {
    $candidates = @(
        (Join-Path $HOME '.local\tools\ps5-payload-sdk\ps5-payload-sdk'),
        (Join-Path $HOME '.local\tools\ps5-payload-sdk'),
        'C:\opt\ps5-payload-sdk'
    )
    foreach ($c in $candidates) {
        if (Test-Path (Join-Path $c 'ldscripts\elf_x86_64.x')) {
            $SdkRoot = $c
            break
        }
    }
}
if ([string]::IsNullOrWhiteSpace($SdkRoot) -or -not (Test-Path (Join-Path $SdkRoot 'ldscripts\elf_x86_64.x'))) {
    throw "PS5_PAYLOAD_SDK not found. Set `$env:PS5_PAYLOAD_SDK or pass -SdkRoot <path to ps5-payload-sdk v0.50+ with crt1.o >= ca939c8d (FW 14.42)>."
}

# Portable LLVM 18+ discovery (env var -> PATH -> user-local portable llvm-mingw)
function Resolve-Tool([string]$name, [string]$binDir) {
    if (-not [string]::IsNullOrWhiteSpace($binDir)) {
        $p = Join-Path $binDir "$name.exe"
        if (Test-Path $p) { return $p }
    }
    $cmd = Get-Command $name -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $localLlvm = Get-ChildItem (Join-Path $HOME '.local\tools\llvm-mingw') -Filter "$name.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($localLlvm) { return $localLlvm.FullName }
    throw "Required tool '$name' not found. Set `$env:LLVM_BIN or add LLVM 18+ bin directory to PATH."
}

$clang = Resolve-Tool 'clang' $LlvmBin
$lld = Resolve-Tool 'ld.lld' $LlvmBin
$strip = Resolve-Tool 'llvm-strip' $LlvmBin
$readelf = Resolve-Tool 'llvm-readelf' $LlvmBin
$objdump = Resolve-Tool 'llvm-objdump' $LlvmBin

Write-Host "Using SDK:   $SdkRoot"
Write-Host "Using clang: $clang"

function Build-Ps5Elf([string]$baseName) {
    $src = Join-Path $scriptDir "$baseName.c"
    $obj = Join-Path $scriptDir "$baseName.o"
    $elf = Join-Path $scriptDir "$baseName.elf"

    Write-Host "Cross-compiling $baseName.c for x86_64-sie-ps5..."
    & $clang `
        -target x86_64-sie-ps5 `
        -fvisibility-nodllstorageclass=default `
        -isysroot $SdkRoot `
        -isystem "$SdkRoot\target\include" `
        -fno-stack-protector `
        -fno-plt `
        -femulated-tls `
        -O2 -Wall -Wextra -Werror `
        -c $src `
        -o $obj
    if ($LASTEXITCODE -ne 0) { throw "PS5 compile failed for $baseName ($LASTEXITCODE)" }

    Write-Host "Linking $baseName.elf..."
    & $lld `
        -m elf_x86_64 `
        -pie `
        --eh-frame-hdr `
        --as-needed `
        -z max-page-size=0x4000 `
        --hash-style=gnu `
        -mllvm -emulated-tls `
        -T "$SdkRoot\ldscripts\elf_x86_64.x" `
        -L "$SdkRoot\target\lib" `
        "$SdkRoot\target\lib\crt1.o" `
        $obj `
        -lc -lkernel_web -lSceLibcInternal `
        -o $elf
    if ($LASTEXITCODE -ne 0) { throw "PS5 link failed for $baseName ($LASTEXITCODE)" }

    & $strip --strip-unneeded $elf
    if ($LASTEXITCODE -ne 0) { throw "llvm-strip failed for $baseName ($LASTEXITCODE)" }
    Remove-Item $obj -Force -ErrorAction SilentlyContinue

    $info = Get-Item $elf
    $hash = (Get-FileHash $elf -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host ("Built {0} ({1:N0} bytes) SHA256={2}" -f $info.Name, $info.Length, $hash)

    Write-Host "=== Verify $baseName.elf ==="
    $hdr = & $readelf -h -l -d $elf | Out-String
    if ($hdr -notmatch 'ELF64' -or $hdr -notmatch 'DYN' -or $hdr -notmatch 'X86-64' -or $hdr -notmatch '0x4000') {
        throw "ELF verification failed for $baseName.elf"
    }
    if ($hdr -match 'libSceNotification\.sprx') {
        throw "ERROR: $baseName.elf must NOT hard-link libSceNotification.sprx (use dlopen!)"
    }
    if ($hdr -match 'libSceNet\.sprx') {
        throw "ERROR: $baseName.elf has unused DT_NEEDED libSceNet.sprx"
    }
    $dis = & $objdump -d $elf
    if ($LASTEXITCODE -ne 0) { throw "llvm-objdump failed for $baseName.elf ($LASTEXITCODE)" }
    foreach ($fw in @('0x14230000', '0x14400000', '0x14420000')) {
        if (-not ($dis -match [regex]::Escape($fw))) {
            throw "ERROR: $baseName.elf is missing FW check $fw — rebuild crt1.o from ps5-payload-dev/sdk >= ca939c8d (FW 14.42)."
        }
    }
    Write-Host "OK: $baseName.elf verified (ELF64, ET_DYN PIE, EM_X86_64, 0x4000 align, clean DT_NEEDED, FW 14.23/14.40/14.42)"
}

# 1. Host unit test for ps5_toastd JSON parser, surrogates, URI guards, templates
$testExe = Join-Path $scriptDir 'ps5_toastd_host_test.exe'
Write-Host 'Running ps5_toastd HOST_JSON_TEST...'
& $clang -DHOST_JSON_TEST -O2 -Wall -Wextra -Werror (Join-Path $scriptDir 'ps5_toastd.c') -o $testExe
if ($LASTEXITCODE -ne 0) { throw "Host test compile failed: $LASTEXITCODE" }
& $testExe
if ($LASTEXITCODE -ne 0) { throw "Host test failed: $LASTEXITCODE" }
Remove-Item $testExe -Force -ErrorAction SilentlyContinue

# 2. Build persistent daemon + dual-ABI one-shot ELF template
Build-Ps5Elf 'ps5_toastd'
Build-Ps5Elf 'ps5_toast_oneshot'

# 3. Verify one-shot magic block is present in ELF
$oneshotBytes = [System.IO.File]::ReadAllBytes((Join-Path $scriptDir 'ps5_toast_oneshot.elf'))
$magic = [System.Text.Encoding]::ASCII.GetBytes("PS5TOAST_1SHOT!`0")
$found = $false
for ($i = 0; $i -le $oneshotBytes.Length - $magic.Length; $i++) {
    $match = $true
    for ($j = 0; $j -lt $magic.Length; $j++) {
        if ($oneshotBytes[$i + $j] -ne $magic[$j]) { $match = $false; break }
    }
    if ($match) {
        Write-Host ("OK: PS5TOAST_1SHOT! patch block located at file offset 0x{0:X}" -f $i)
        $found = $true
        break
    }
}
if (-not $found) { throw "PS5TOAST_1SHOT! magic block not found in ps5_toast_oneshot.elf" }
