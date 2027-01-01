[CmdletBinding()]
param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe',
    [ValidateSet('Domain','Play','Replay','Inputs','Training','Live','Route','ReleaseRoute','ArchivedRosters','Build','IsolatedBuild','Finance','Registration','All')]
    [string]$Suite = 'Domain',
    [string]$Inputs,
    [ValidateSet('CrazyPink','KingBilil','ACGame','IBOX','LG')][string]$Team,
    [ValidateRange(1,10000)][int]$First = 1,
    [ValidateRange(1,10000)][int]$Trials = 16,
    [ValidateCount(1,6)][int[]]$Bans,
    [ValidateRange(101,109)][int]$PracticeTeam,
    [ValidateRange(-1,4)][int]$Position = -1,
    [switch]$Research28,
    [switch]$Rest,
    [ValidateRange(0,13)][int]$DaysOff = 0,
    [ValidateRange(0,5000)][int]$LadderTarget = 0,
    [switch]$Focus,
    [switch]$Invest
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$Unity = (Resolve-Path -LiteralPath $Unity).Path
$output = Join-Path $project ('Builds/Check-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $output | Out-Null
Write-Output "Output $output"
$commit = git -C $project rev-parse HEAD
Set-Content -LiteralPath (Join-Path $output 'commit.txt') -Value $commit
if ($Suite -in 'Live','Training','ArchivedRosters') {
    if (!$Inputs) { throw 'Pass -Inputs with the required checkpoint or evidence directory.' }
    $Inputs = (Resolve-Path -LiteralPath $Inputs).Path
}
function Invoke-Es2027UnityCheck([string]$Method, [string]$Passed, [switch]$PlayMode) {
    $log = Join-Path $output "$Method.log"
    $arguments = "-batchmode -noaudio -projectPath `"$project`" -executeMethod ESportsClub.Editor.$Method -logFile `"$log`""
    if (!$PlayMode) { $arguments += ' -quit' }
    $process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $log) -or
            !(Select-String -LiteralPath $log -SimpleMatch $Passed -Quiet)) {
        throw "Missing success marker or Unity exit $($process.ExitCode) in $log"
    }
    if (Select-String -LiteralPath $log -Pattern '^\w+(\.\w+)*Exception:' -Quiet) {
        Write-Warning "Exception logged during $Method. Review $log before promotion."
    }
    Write-Output "PASS $Method"
}

$settings = @{
    ES2027_WIN64_OUTPUT = Join-Path $output 'Win64/ESportsClub.exe'
    ES2027_MIRAGE_TRACE = Join-Path $output 'mirage-frames.txt'
    ES2027_CAREER_INPUTS = $Inputs
    ES2027_LIVE_TEAM = $Team
    ES2027_LIVE_FIRST = [string]$First
    ES2027_LIVE_TRIALS = [string]$Trials
    ES2027_LIVE_FOCUS = [string][int]$Focus.IsPresent
    ES2027_LIVE_BANS = $Bans -join ','
    ES2027_LIVE_POSITION = [string]$Position
    ES2027_TRAIN_INVEST = [string][int]$Invest.IsPresent
    ES2027_TRAIN_TEAM = [string]$PracticeTeam
    ES2027_TRAIN_RESEARCH = [string][int]$Research28.IsPresent
    ES2027_TRAIN_REST = [string][int]$Rest.IsPresent
    ES2027_TRAIN_DAYS_OFF = [string]$DaysOff
    ES2027_TRAIN_LADDER = [string]$LadderTarget
}
$previous = @{}
try {
    foreach ($entry in $settings.GetEnumerator()) {
        $previous[$entry.Key] = [Environment]::GetEnvironmentVariable($entry.Key)
        [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value)
    }
    if ($Suite -in 'All','Domain') {
        Invoke-Es2027UnityCheck LegacyCareerEveningPracticeSimulationValidation.Run 'Evening team 103 verified:'
        Invoke-Es2027UnityCheck LegacyPlayerCareerEveningPracticeValidation.RunMixed 'Ladder stress 42/80/81 and mixed match reload passed.'
        Invoke-Es2027UnityCheck LegacyPlayerCareerAprilValidation.Run 'CrazyPink live victory:'
        Invoke-Es2027UnityCheck LegacyPlayerCareerMayValidation.Run 'perfect and zero exams, and reloading.'
        Invoke-Es2027UnityCheck LegacyPlayerCareerJuneValidation.Run 'Six ladder training plans and mixed legacy/release XP passed.'
        Invoke-Es2027UnityCheck LegacyCareerChessTalentValidation.Run 'LG chess talents passed'
        Invoke-Es2027UnityCheck LegacyCareerPracticeMatchValidation.RunStarterTalents 'Released starter talents reached live practice chess'
    }
    if ($Suite -in 'All','Domain','Replay') {
        Invoke-Es2027UnityCheck LegacyOpeningFpsReplayValidation.Run 'FPS replay validated:'
    }
    if ($Suite -in 'All','Finance') {
        Invoke-Es2027UnityCheck LegacyOpeningFinanceLedgerValidation.Run 'Season finances validated:'
    }
    if ($Suite -in 'All','Play','Registration') {
        Invoke-Es2027UnityCheck LegacyPlayerCareerValidation.Run 'Standalone career Play Mode passed:' -PlayMode
    }
    if ($Suite -in 'All','Play') {
        Invoke-Es2027UnityCheck LegacyLeaguePreviewValidation.RunOriginalFrontend 'profile loading Play Mode validation passed' -PlayMode
        Invoke-Es2027UnityCheck LegacyLeaguePreviewValidation.RunCareerMenu 'local save slots Play Mode validation passed' -PlayMode
        Invoke-Es2027UnityCheck LegacyPlayerCareerInterviewValidation.Run 'LG lineup passed pointer and reload validation' -PlayMode
        Invoke-Es2027UnityCheck LegacyLeaguePreviewValidation.RunFpsPresentation 'mailbox and replay Play Mode validation passed' -PlayMode
        Invoke-Es2027UnityCheck LegacyPlayerCareerCalendarValidation.Run 'Original coach relationship passed' -PlayMode
    }
    if ($Suite -eq 'Inputs') {
        Invoke-Es2027UnityCheck LegacyPlayerCareerLiveValidation.CaptureInputs 'June 12-24 verified'
        (Select-String -LiteralPath (Join-Path $output 'LegacyPlayerCareerLiveValidation.CaptureInputs.log') -Pattern '^Career validation inputs:').Line
    }
    if ($Suite -in 'All','Route') {
        Invoke-Es2027UnityCheck LegacyPlayerCareerLiveValidation.RunCityRoute 'City route passed through IBOX.'
        (Select-String -LiteralPath (Join-Path $output 'LegacyPlayerCareerLiveValidation.RunCityRoute.log') -Pattern '^City route passed|^PAYOUT ').Line
    }
    if ($Suite -in 'All','ReleaseRoute') {
        Invoke-Es2027UnityCheck LegacyPlayerCareerLiveValidation.RunReleaseRoute 'Release champion route and rollback passed.'
        (Select-String -LiteralPath (Join-Path $output 'LegacyPlayerCareerLiveValidation.RunReleaseRoute.log') -Pattern '^Release (champion|LG)|^PAYOUT |^RETRY ').Line
    }
    if ($Suite -eq 'ArchivedRosters') {
        Invoke-Es2027UnityCheck LegacyPlayerCareerLiveValidation.RunArchivedRosters 'Archived LG, three pending payouts and interleaved roster versions passed.'
    }
    if ($Suite -eq 'Training') {
        Invoke-Es2027UnityCheck LegacyPlayerCareerLiveValidation.RunTraining 'Friendly training path passed:'
        (Select-String -LiteralPath (Join-Path $output 'LegacyPlayerCareerLiveValidation.RunTraining.log') -Pattern '^Training inputs:').Line
    }
    if ($Suite -eq 'Live') {
        Invoke-Es2027UnityCheck LegacyPlayerCareerLiveValidation.Run 'reload passed'
        (Select-String -LiteralPath (Join-Path $output 'LegacyPlayerCareerLiveValidation.Run.log') -Pattern '^Live match results:|^PAYOUT ').Line
    }
    if ($Suite -in 'All','Build') {
        Invoke-Es2027UnityCheck LegacyOpeningWindowsBuild.Run 'Windows x64 club build succeeded'
        Get-FileHash -LiteralPath $settings.ES2027_WIN64_OUTPUT
    }
    if ($Suite -eq 'IsolatedBuild') {
        $env:ES2027_WIN64_OUTPUT = Join-Path $output 'Win64-Test/ESportsClub.exe'
        Invoke-Es2027UnityCheck LegacyOpeningWindowsBuild.RunIsolated 'Isolated Win64 product verified:'
        Get-Content -LiteralPath (Join-Path $output 'Win64-Test/ESportsClub_Data/app.info')
        Get-FileHash -LiteralPath $env:ES2027_WIN64_OUTPUT
    }
}
finally {
    foreach ($entry in $previous.GetEnumerator()) {
        [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value)
    }
}
