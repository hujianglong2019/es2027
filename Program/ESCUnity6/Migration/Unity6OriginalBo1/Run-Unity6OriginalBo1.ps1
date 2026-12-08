[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OriginalUnityProject,
    [Parameter(Mandatory)][string]$SteamGameDirectory,
    [Parameter(Mandatory)][string]$UnityEditorDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$original = (Resolve-Path -LiteralPath $OriginalUnityProject).Path
$steam = (Resolve-Path -LiteralPath $SteamGameDirectory).Path
$editor = (Resolve-Path -LiteralPath $UnityEditorDirectory).Path
$output = [IO.Path]::GetFullPath($OutputDirectory).TrimEnd('\', '/')
if (Test-Path -LiteralPath $output) { throw 'Choose a new directory for the isolated Unity 6 replay.' }
foreach ($source in @($project, $original, $steam)) {
    if ($output.StartsWith($source.TrimEnd('\', '/') + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Choose an output directory outside $source."
    }
}

$managed = Join-Path $steam 'ESports Club_Data/Managed'
$game = Join-Path $managed 'Assembly-CSharp.dll'
$hash = (Get-FileHash -LiteralPath $game -Algorithm SHA256).Hash
if ($hash -ne '7B0F596D0691169921934B8D9C10A485515EC5888771B4CEE0A2276C397F502A') {
    throw "Unexpected original Assembly-CSharp.dll SHA-256 $hash."
}
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$cecil = Join-Path $editor 'Data/MonoBleedingEdge/lib/mono/gac/Mono.Cecil/0.11.1.0__0738eb9f132ed756/Mono.Cecil.dll'
$unity = Join-Path $editor 'Unity.exe'
$dotnet = (Get-Command dotnet -ErrorAction Stop).Source
foreach ($path in @($csc, $cecil, $unity)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required local tool missing: $path" }
}

function Copy-ReplayFolder([string]$From, [string]$To, [string[]]$Extra = @()) {
    if (-not (Test-Path -LiteralPath $From -PathType Container)) { throw "Missing source directory $From." }
    & robocopy $From $To /E /XJ /NP /NFL /NDL /NJH /NJS @Extra
    if ($LASTEXITCODE -gt 7) { throw "Directory copy failed with robocopy exit $LASTEXITCODE for $From." }
}

function Invoke-ReplayEditor([string]$Arguments, [string]$Log) {
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $unity
    $info.Arguments = ('-batchmode -projectPath "{0}" -logFile "{1}" {2}' -f $copy, $Log, $Arguments)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    $info.EnvironmentVariables['ES2027_UNITY6_BO1_INPUT'] = $inputFile
    $info.EnvironmentVariables['ES2027_UNITY6_BO1_OUTPUT'] = $output
    $process = [Diagnostics.Process]::Start($info)
    try {
        if (-not $process.WaitForExit(240000)) {
            $process.Kill()
            throw "The isolated editor timed out. See $Log."
        }
        if ($process.ExitCode -ne 0) { throw "Unity exited with code $($process.ExitCode). See $Log." }
    }
    finally { $process.Dispose() }
}

$reference = Join-Path $project 'Migration/OriginalBo1/Baseline/League-2017-02-03'
$inputFile = Join-Path $reference 'match-input.json'
$copy = Join-Path $output 'Project'
$bridge = Join-Path $copy 'LegacyManagedProbe'
$probeAssets = Join-Path $copy 'Assets/LegacyBehaviorProbe'
New-Item -ItemType Directory -Path $copy | Out-Null
foreach ($folder in @('Assets', 'Packages', 'ProjectSettings')) {
    Copy-ReplayFolder (Join-Path $project $folder) (Join-Path $copy $folder)
}

# Keep the legacy Lua files local to the replay. Their GUIDs are independent of the migrated assets.
Copy-ReplayFolder "$original/Assets/Resources/Lua" "$copy/Assets/Resources/Lua" @('/XF', '*.meta')
Copy-ReplayFolder "$original/Assets/3rd/ToLua/Lua" "$copy/Assets/3rd/ToLua/Lua" @('/XF', '*.meta')
Copy-ReplayFolder "$original/Assets/StreamingAssets/Localization" "$copy/Assets/StreamingAssets/Localization" @('/XF', '*.meta')
New-Item -ItemType Directory -Path $bridge, $probeAssets, "$copy/Assets/StreamingAssets/Lua" -Force | Out-Null
Copy-Item -LiteralPath "$original/Assets/Plugins/x86_64/tolua.dll", "$original/Assets/Plugins/x86_64/tolua.dll.meta" -Destination "$copy/Assets/Plugins/x86_64"

$designer = Join-Path $original 'Assets/3rd/Behavior Designer1.5.7/Runtime'
foreach ($wrapper in @('BehaviorTree.cs', 'ExternalBehaviorTree.cs', 'EntryTask.cs', 'Composites/Selector.cs', 'Composites/Sequence.cs', 'BehaviorDesignerRuntime.dll')) {
    Copy-Item -LiteralPath (Join-Path $designer $wrapper) -Destination $probeAssets
}
Copy-Item -LiteralPath "$designer/ExternalBehaviorTree.cs.meta" -Destination $probeAssets
Copy-Item -LiteralPath "$original/Assets/Resources/BehaviorTree/Behavior_PlayerAI.asset", "$original/Assets/Resources/BehaviorTree/Behavior_PlayerAI.asset.meta" -Destination $probeAssets

foreach ($name in @('Photon3Unity3D.dll', 'Ionic.Zlib.CF.dll', 'DOTween.dll', 'Debugger.dll',
    'Sirenix.Utilities.dll', 'Sirenix.Serialization.dll', 'Sirenix.Serialization.Config.dll', 'Sirenix.OdinInspector.Attributes.dll')) {
    Copy-Item -LiteralPath (Join-Path $managed $name) -Destination $bridge
}
Copy-Item -LiteralPath $cecil -Destination $bridge
Copy-Item -LiteralPath "$PSScriptRoot/RelinkMatch.cs", "$PSScriptRoot/Unity6LegacyMatchDriver.cs",
    "$project/Migration/OriginalBo1/LeagueMatchInput.cs" -Destination $bridge

@'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="Mono.Cecil"><HintPath>Mono.Cecil.dll</HintPath></Reference>
    <Compile Include="RelinkMatch.cs" />
  </ItemGroup>
</Project>
'@ | Set-Content -LiteralPath "$bridge/RelinkMatch.csproj" -Encoding utf8

Invoke-ReplayEditor '-quit' (Join-Path $output 'compile.log')
Push-Location -LiteralPath $bridge
try {
    & $dotnet run --project RelinkMatch.csproj -- $managed . "$copy/Library/ScriptAssemblies/Assembly-CSharp.dll"
    if ($LASTEXITCODE -ne 0) { throw 'Could not prepare the local legacy assemblies.' }
    $references = @("/r:$managed/mscorlib.dll", "/r:$managed/System.dll", "/r:$managed/UnityEngine.dll",
        "/r:$managed/UnityEngine.UI.dll", '/r:ESportsClub.Legacy.Game.dll', '/r:ESportsClub.Legacy.FirstPass.dll',
        '/r:../Assets/LegacyBehaviorProbe/BehaviorDesignerRuntime.dll')
    & $csc /nologo /noconfig /nostdlib+ /target:library /out:Unity6LegacyMatchDriver.dll @references Unity6LegacyMatchDriver.cs LeagueMatchInput.cs
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile the original match driver.' }
}
finally { Pop-Location }

Copy-Item -LiteralPath "$PSScriptRoot/Unity6OriginalMatchProbe.cs" -Destination "$copy/Assets/Editor"
Invoke-ReplayEditor '-executeMethod Unity6OriginalMatchProbe.Run' (Join-Path $output 'replay.log')

$trace = Join-Path $output 'trace.csv'
$expected = (Get-Content -LiteralPath "$reference/trace.sha256" -Raw).Trim()
$actual = (Get-FileHash -LiteralPath $trace -Algorithm SHA256).Hash
if ($actual -ne $expected) { throw "The Unity 6 trace differs from Unity 5. Expected $expected, got $actual." }
Write-Output "Unity 6 original BO1 trace verified. SHA-256 $actual"
Get-Content -LiteralPath $trace | Select-Object -Last 2
