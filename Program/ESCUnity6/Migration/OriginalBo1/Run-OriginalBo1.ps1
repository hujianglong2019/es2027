[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SteamGameDirectory,
    [Parameter(Mandatory)][string]$UnityEditorDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [int]$Seed = 1729,
    [string]$MatchInputPath,
    [switch]$Fps,
    [ValidateRange(1, 5)][int]$FpsMapId = 3
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $SteamGameDirectory).Path.TrimEnd('\')
$editor = (Resolve-Path -LiteralPath $UnityEditorDirectory).Path
$output = [IO.Path]::GetFullPath($OutputDirectory).TrimEnd('\')
if (Test-Path -LiteralPath $output) { throw 'Choose a new output directory for the isolated game copy.' }
if ($output.StartsWith($source + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Choose an output directory outside the Steam installation.' }

if ($Fps -and $MatchInputPath) { throw 'The FPS probe uses the original fixed team templates.' }
$inputFile = if ($MatchInputPath) { (Resolve-Path -LiteralPath $MatchInputPath).Path }
$originalAssembly = Join-Path $source 'ESports Club_Data/Managed/Assembly-CSharp.dll'
$binaryHash = (Get-FileHash -LiteralPath $originalAssembly -Algorithm SHA256).Hash
if ($binaryHash -ne '7B0F596D0691169921934B8D9C10A485515EC5888771B4CEE0A2276C397F502A') {
    throw "This probe is pinned to the verified original Assembly-CSharp.dll. Found SHA-256 $binaryHash."
}

$monoHome = Join-Path $editor 'Data/MonoBleedingEdge'
$mono = Join-Path $monoHome 'bin/mono.exe'
$cecil = Join-Path $monoHome 'lib/mono/gac/Mono.Cecil/0.11.1.0__0738eb9f132ed756/Mono.Cecil.dll'
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
foreach ($path in @($mono, $cecil, $csc)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required local tool missing: $path" }
}

New-Item -ItemType Directory -Path $output | Out-Null
$copy = Join-Path $output 'OriginalCopy'
$excluded = @('Steam', 'WeGame', 'CSteamworks.dll', 'steam_api.dll', 'steam_api64.dll', 'steam_appid.txt',
    'MixpanelSDK.dll', 'rail_api.dll', 'rail_sdk_wegame_platform.dll', 'output_log.txt')
& robocopy $source $copy /E /XJ /XF @excluded /XD GameSave /NP /NFL /NDL /NJH /NJS
if ($LASTEXITCODE -gt 7) { throw "Copy failed with robocopy exit $LASTEXITCODE." }

$unexpected = Get-ChildItem -LiteralPath $copy -Recurse -File | Where-Object { $_.Name -in $excluded }
if ($unexpected) { throw 'The offline copy contains a platform or telemetry runtime.' }

$managed = Join-Path $copy 'ESports Club_Data/Managed'
$probeName = if ($Fps) { 'OriginalFpsProbe' } else { 'OriginalBo1Probe' }
$probe = Join-Path $managed ($probeName + '.dll')
$references = @("/r:$managed/mscorlib.dll", "/r:$managed/System.dll", "/r:$managed/UnityEngine.dll",
    "/r:$managed/Assembly-CSharp.dll", "/r:$managed/Assembly-CSharp-firstpass.dll", "/r:$managed/BehaviorDesignerRuntime.dll")
$probeSources = @(Join-Path $PSScriptRoot ($probeName + '.cs'))
if (!$Fps) { $probeSources += Join-Path $PSScriptRoot 'LeagueMatchInput.cs' }
& $csc /nologo /noconfig /nostdlib+ /target:library "/out:$probe" @references @probeSources
if ($LASTEXITCODE -ne 0) { throw 'Probe compilation failed.' }

Copy-Item -LiteralPath $cecil -Destination (Join-Path $output 'Mono.Cecil.dll')
$prepare = Join-Path $output 'PrepareOriginalPlayer.exe'
& $csc /nologo "/out:$prepare" "/r:$output/Mono.Cecil.dll" (Join-Path $PSScriptRoot 'PrepareOriginalPlayer.cs')
if ($LASTEXITCODE -ne 0) { throw 'Player preparation tool compilation failed.' }

$prepArgs = @($copy)
if ($Fps) { $prepArgs += 'fps' }
& $mono $prepare @prepArgs
if ($LASTEXITCODE -ne 0) { throw 'Could not isolate and prepare the copied player.' }

$log = Join-Path $output 'player.log'
$boot = [Diagnostics.ProcessStartInfo]::new()
$boot.FileName = Join-Path $copy 'ESports Club.exe'
$boot.Arguments = ('-batchmode -nographics -logFile "{0}"' -f $log)
$boot.WorkingDirectory = $copy
$boot.UseShellExecute = $false
$boot.CreateNoWindow = $true
$boot.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
$prefix = if ($Fps) { 'ES2027_ORIGINAL_FPS' } else { 'ES2027_ORIGINAL_BO1' }
$boot.EnvironmentVariables[$prefix + '_SEED'] = $Seed.ToString([Globalization.CultureInfo]::InvariantCulture)
$boot.EnvironmentVariables[$prefix + '_OUTPUT'] = $output
if ($Fps) {
    $boot.EnvironmentVariables['ES2027_ORIGINAL_FPS_MAP_ID'] = $FpsMapId.ToString([Globalization.CultureInfo]::InvariantCulture)
}
if ($inputFile) { $boot.EnvironmentVariables['ES2027_ORIGINAL_BO1_INPUT'] = $inputFile }
$player = [Diagnostics.Process]::Start($boot)
try {
    if (-not $player.WaitForExit(60000)) {
        $player.Kill()
        throw "The copied player timed out. See $log"
    }
    if ($player.ExitCode -ne 0) { throw "The copied player exited with code $($player.ExitCode). See $log" }
}
finally {
    $player.Dispose()
}

$marker = if ($Fps) { 'FPS_PROBE_COMPLETE' } else { 'BO1_PROBE_COMPLETE' }
if (-not (Select-String -LiteralPath $log -Quiet -SimpleMatch $marker)) {
    throw "The copied player did not complete the match. See $log"
}

Get-Content -LiteralPath (Join-Path $output 'result.txt')
Get-FileHash -LiteralPath (Join-Path $output 'trace.csv')
