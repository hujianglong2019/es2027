[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Inputs,
    [string]$ChampionEvidence,
    [string]$UtilityReplay,
    [ValidateRange(1, [int]::MaxValue)][int]$ScreenWidth = 1280,
    [ValidateRange(1, [int]::MaxValue)][int]$ScreenHeight = 720
)

$ErrorActionPreference = 'Stop'
$Build = (Resolve-Path -LiteralPath $Build).Path
$Inputs = (Resolve-Path -LiteralPath $Inputs).Path
$player = Join-Path $Build 'Win64-Test'
$exe = (Resolve-Path -LiteralPath (Join-Path $player 'ESportsClub.exe')).Path
$info = @(Get-Content -LiteralPath (Join-Path $player 'ESportsClub_Data/app.info') -Encoding UTF8)
if ($info.Count -ne 2 -or $info[0] -cne 'DefaultCompany' -or $info[1] -cnotmatch '^ESCUnity6-Test-[a-f0-9]{32}$') {
    throw 'Only an isolated validation player can run this check.'
}
$parent = Join-Path (Split-Path $env:LOCALAPPDATA -Parent) 'LocalLow/DefaultCompany'
$profile = Join-Path $parent $info[1]
if (Test-Path -LiteralPath $profile) { throw 'Use a fresh isolated build. The selected profile already exists.' }
$story = @(Get-ChildItem -LiteralPath (Join-Path $Inputs 'inputs/June11') -Filter 'legacy-player-career.*.json' -File)
$fps = Get-Item -LiteralPath (Join-Path $Inputs 'manager/fps-january-2026.json')
if ($story.Count -ne 1) { throw 'Expected exactly one June 11 story fixture.' }
if (-not ('ES2027.Validation.TestPlayerAudio' -as [type])) {
    Add-Type -Path (Join-Path $PSScriptRoot 'TestPlayerAudio.cs')
}
$modes = @('MOBA','FPS','Story')
if ($ChampionEvidence) {
    $final = @(Get-ChildItem -LiteralPath (Join-Path $ChampionEvidence 'results/LG') -Filter '*.json.prepared' -File)
    if ($final.Count -ne 1) { throw 'Expected the single LG pre-match checkpoint from ReleaseRoute.' }
    $modes += 'Preview'
}
$samples = New-Item -Path (Join-Path $player 'Samples') -ItemType Directory
Copy-Item -LiteralPath $story[0].FullName -Destination (Join-Path $samples.FullName 'Story.json')
Copy-Item -LiteralPath $fps.FullName -Destination (Join-Path $samples.FullName 'FPS.json')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../../Assets/Editor/mirage-v1.json') -Destination $samples.FullName
if ($ChampionEvidence) { Copy-Item -LiteralPath $final[0].FullName -Destination (Join-Path $samples.FullName 'LG.json') }
if ($UtilityReplay) {
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $UtilityReplay).Path -Destination (Join-Path $samples.FullName 'train-v3-utility.json')
}
$evidence = New-Item -Path (Join-Path $Build 'Standalone') -ItemType Directory
foreach ($mode in $modes) {
    $expected = $null
    $operations = if ($mode -eq 'Preview') {
        'pay','stream','loss','retry','win','rollback','new','resume','exit'
    } else { 'save','reload' }
    foreach ($operation in $operations) {
        $phase = "$mode-$operation"
        $log = Join-Path $evidence.FullName "$phase.log"
        # Exercise the shipping graphics settings. Forcing D3D11 masked a D3D12 failure on window close.
        $arguments = "-screen-fullscreen 0 -screen-width $ScreenWidth -screen-height $ScreenHeight -es2027Check $phase -logFile `"$log`""
        $process = Start-Process -FilePath $exe -WorkingDirectory $player -ArgumentList $arguments -WindowStyle Hidden -PassThru
        $timer = [System.Diagnostics.Stopwatch]::StartNew()
        $volumeVerified = $false
        try {
            # Wait for the player's own render session. A device change can create another one.
            while (!$process.HasExited) {
                if ($timer.ElapsedMilliseconds -ge 120000) { throw "Timed out waiting for $phase. See $log" }
                $found = [ES2027.Validation.TestPlayerAudio]::Silence($process)
                if ($found) { $volumeVerified = $true }
                $interval = if ($found) { 250 } else { 20 }
                if ($process.WaitForExit($interval)) { break }
            }
        } catch {
            if (!$process.HasExited -and $process.Path -eq $exe) { $process.Kill() }
            throw
        }
        if ($volumeVerified) { Write-Output "AUDIO $phase test session volume=0" }
        else { Write-Warning "No private audio session detected for $phase. Volume unverified." }
        if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch "Standalone phase passed: $phase" -Quiet) -or
            (Select-String -LiteralPath $log -Pattern '^\w+(\.\w+)*Exception:|^Non-Legacy animations cannot be sampled|^Career slot could not be resumed:' -Quiet)) {
            throw "Standalone exit $($process.ExitCode) or invalid log. See $log"
        }
        if (!(Select-String -LiteralPath $log -Pattern '^\s*Version:\s+Direct3D 11\.' -Quiet)) {
            throw "Unexpected Windows graphics backend in $phase. See $log"
        }
        if ($UtilityReplay -and $phase -eq 'FPS-reload' -and
                (!(Select-String -LiteralPath $log -SimpleMatch 'Train V3 replay passed:' -Quiet) -or
                 !(Select-String -LiteralPath $log -SimpleMatch 'Train V3 presentation passed:' -Quiet) -or
                 !(Test-Path -LiteralPath (Join-Path $Build 'train-v3-frames.txt')))) {
            throw "Missing V3 replay or presentation verification. See $log"
        }
        $result = @(Select-String -LiteralPath $log -Pattern '^Standalone (manager|story) ')
        if ($mode -eq 'Preview') {
            $start = Select-String -LiteralPath $log -Pattern '^Preview start '
            if ($expected -and (!$start -or $start.Line -cne $expected)) { throw "Checkpoint mismatch in $log" }
            $end = Select-String -LiteralPath $log -Pattern '^Preview end '
            $expected = if ($end) { $end.Line -replace '^Preview end ', 'Preview start ' }
        } elseif ($result.Count -ne 1 -or ($null -ne $expected -and $result[0].Line -cne $expected)) {
            throw "State differs after restart. See $log"
        } else {
            $expected = $result[0].Line
        }
        $snapshot = New-Item -Path (Join-Path $evidence.FullName $phase) -ItemType Directory
        Get-ChildItem -LiteralPath $profile -Filter '*.json' -File | Copy-Item -Destination $snapshot.FullName
        Write-Output "PASS $phase pid=$($process.Id) $expected"
    }
}
