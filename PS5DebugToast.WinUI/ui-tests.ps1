# Automated WinUI 3 UI test suite (following microsoft/win-dev-skills winui-ui-testing)
param(
    [string]$ExePath = (Join-Path $PSScriptRoot 'bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\PS5DebugToast.WinUI.exe'),
    [string]$ArtifactDirectory = (Join-Path $PSScriptRoot 'ui-test-artifacts'),
    [string]$WorkflowId = [guid]::NewGuid().ToString('N'),
    [string]$WinAppDir = $env:WINAPP_DIR
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$env:WINAPP_UI_WORKFLOW_ID = $WorkflowId
if (-not [string]::IsNullOrWhiteSpace($WinAppDir) -and (Test-Path $WinAppDir)) {
    $env:Path = "$WinAppDir;" + $env:Path
} elseif (-not (Get-Command winapp -ErrorAction SilentlyContinue)) {
    $localWinApp = Join-Path $HOME '.local\tools\winapp'
    if (Test-Path $localWinApp) {
        $env:Path = "$localWinApp;" + $env:Path
    }
}

New-Item -ItemType Directory -Path $ArtifactDirectory -Force | Out-Null

function Invoke-WinAppChecked {
    param([string[]]$Arguments)
    $global:LASTEXITCODE = $null
    $output = @(& winapp @Arguments 2>&1)
    $code = $global:LASTEXITCODE
    if ($null -eq $code -or $code -ne 0) {
        throw "winapp $($Arguments -join ' ') failed (exit $code). $($output -join "`n")"
    }
    $output
}

$results = [Collections.Generic.List[object]]::new()
function Test-UI {
    param([string]$Name, [scriptblock]$Body)
    try {
        & $Body
        $results.Add([pscustomobject]@{ Test = $Name; Status = 'PASS'; Detail = '' })
        Write-Host "[PASS] $Name" -ForegroundColor Green
    } catch {
        $results.Add([pscustomobject]@{ Test = $Name; Status = 'FAIL'; Detail = $_.Exception.Message })
        Write-Host "[FAIL] $Name :: $($_.Exception.Message)" -ForegroundColor Red
    }
}

# Check Windows Sandbox availability (read-only)
$sandboxInfo = & winapp target snapshot sandbox --json 2>&1 | Out-String
Write-Host "Sandbox check: $($sandboxInfo.Trim() -replace '\s+', ' ')"
Write-Host "Using target: local (unpackaged WinUI 3)"

if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "Executable not found: $ExePath"
}

$proc = Start-Process -FilePath $ExePath -PassThru
$AppPid = $proc.Id
Write-Host "Launched PS5DebugToast.WinUI.exe (PID=$AppPid)"

try {
    # Wait for main window & UIA tree
    Start-Sleep -Seconds 3
    if ($proc.HasExited) {
        throw "App exited prematurely with exit code $($proc.ExitCode)"
    }

    Test-UI 'Main window & NavigationView present' {
        $tree = (Invoke-WinAppChecked @('ui', 'inspect', '-a', "$AppPid", '--depth', '4')) -join "`n"
        if ($tree -notmatch 'PS5 Debug Toast' -and $tree -notmatch 'PresetDeckHeading') {
            throw "Expected main window content not found in UIA tree."
        }
    }

    Test-UI 'Preset Deck initial screenshot' {
        $shot = Join-Path $ArtifactDirectory '01_preset_deck.png'
        Remove-Item $shot -Force -ErrorAction SilentlyContinue
        Invoke-WinAppChecked @('ui', 'screenshot', '-a', "$AppPid", '--output', $shot) | Out-Null
        if (-not (Test-Path $shot) -or (Get-Item $shot).Length -eq 0) { throw "Screenshot missing: $shot" }
    }

    Test-UI 'Preset Deck search filters to Platinum' {
        $searchJson = Invoke-WinAppChecked @('ui', 'search', '-a', "$AppPid", 'Filter presets...', '--json')
        Invoke-WinAppChecked @('ui', 'click', '-a', "$AppPid", 'PresetSearchBox') | Out-Null
        Start-Sleep -Milliseconds 150
        Invoke-WinAppChecked @('ui', 'send-keys', '--verbatim', 'Platinum', '--via', 'send-input', '-a', "$AppPid") | Out-Null
        Start-Sleep -Milliseconds 400
        $shot = Join-Path $ArtifactDirectory '01b_preset_deck_filtered.png'
        Remove-Item $shot -Force -ErrorAction SilentlyContinue
        Invoke-WinAppChecked @('ui', 'screenshot', '-a', "$AppPid", '--output', $shot) | Out-Null
        Invoke-WinAppChecked @('ui', 'send-keys', 'ctrl+a', '--via', 'send-input', '-a', "$AppPid") | Out-Null
        Invoke-WinAppChecked @('ui', 'send-keys', 'backspace', '--via', 'send-input', '-a', "$AppPid") | Out-Null
        Start-Sleep -Milliseconds 250
    }

    Test-UI 'Toast Studio interactive preview & screenshot' {
        Invoke-WinAppChecked @('ui', 'invoke', '-a', "$AppPid", 'NavToastStudio') | Out-Null
        Start-Sleep -Milliseconds 500
        Invoke-WinAppChecked @('ui', 'set-value', '-a', "$AppPid", 'StudioTitleBox', 'ps5_toastd v1.0 Live') | Out-Null
        Invoke-WinAppChecked @('ui', 'set-value', '-a', "$AppPid", 'StudioSubtitleBox', 'Interactive deep-link test ready') | Out-Null
        Invoke-WinAppChecked @('ui', 'invoke', '-a', "$AppPid", 'InteractiveModeToggle') | Out-Null
        Start-Sleep -Milliseconds 450
        $shot = Join-Path $ArtifactDirectory '02_toast_studio.png'
        Remove-Item $shot -Force -ErrorAction SilentlyContinue
        Invoke-WinAppChecked @('ui', 'screenshot', '-a', "$AppPid", '--output', $shot) | Out-Null
        if (-not (Test-Path $shot) -or (Get-Item $shot).Length -eq 0) { throw "Screenshot missing: $shot" }
    }

    Test-UI 'Sequence Director timeline & screenshot' {
        Invoke-WinAppChecked @('ui', 'invoke', '-a', "$AppPid", 'NavSequences') | Out-Null
        Start-Sleep -Milliseconds 500
        $shot = Join-Path $ArtifactDirectory '03_sequence_director.png'
        Remove-Item $shot -Force -ErrorAction SilentlyContinue
        Invoke-WinAppChecked @('ui', 'screenshot', '-a', "$AppPid", '--output', $shot) | Out-Null
        if (-not (Test-Path $shot) -or (Get-Item $shot).Length -eq 0) { throw "Screenshot missing: $shot" }
    }

    Test-UI 'Console & Daemon Hub cards & screenshot' {
        Invoke-WinAppChecked @('ui', 'invoke', '-a', "$AppPid", 'NavConsoleHub') | Out-Null
        Start-Sleep -Milliseconds 650
        $tree = (Invoke-WinAppChecked @('ui', 'inspect', '-a', "$AppPid", '--depth', '12')) -join "`n"
        if ($tree -notmatch 'DeployDaemonBtn' -and $tree -notmatch 'Deploy to PS5') {
            throw "DeployDaemonBtn not found on Console & Daemon Hub."
        }
        $shot = Join-Path $ArtifactDirectory '04_console_hub.png'
        Remove-Item $shot -Force -ErrorAction SilentlyContinue
        Invoke-WinAppChecked @('ui', 'screenshot', '-a', "$AppPid", '--output', $shot) | Out-Null
        if (-not (Test-Path $shot) -or (Get-Item $shot).Length -eq 0) { throw "Screenshot missing: $shot" }
    }

    # Measure RAM footprint after visiting all 4 pages
    $p = Get-Process -Id $AppPid -ErrorAction Stop
    $wsMb = [Math]::Round($p.WorkingSet64 / 1MB, 1)
    $privMb = [Math]::Round($p.PrivateMemorySize64 / 1MB, 1)
    Write-Host ("MEMORY: WorkingSet={0} MB, Private={1} MB" -f $wsMb, $privMb) -ForegroundColor Cyan

    # Dump full summary
    $results | Format-Table -AutoSize
    $failed = @($results | Where-Object { $_.Status -eq 'FAIL' })
    if ($failed.Count -gt 0) {
        throw "$($failed.Count) UI test(s) failed."
    }
}
finally {
    if ($proc -and -not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
}
