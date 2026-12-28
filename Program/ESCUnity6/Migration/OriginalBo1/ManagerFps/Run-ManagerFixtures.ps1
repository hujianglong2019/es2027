[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SteamGameDirectory,
    [Parameter(Mandatory)][string]$UnityEditorDirectory,
    [Parameter(Mandatory)][string]$RosterDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateRange(1, 5)][int[]]$Maps = @(1, 2, 3, 4, 5)
)
$ErrorActionPreference = 'Stop'
$base = [IO.Path]::GetFullPath($OutputDirectory)
$source = (Resolve-Path -LiteralPath $SteamGameDirectory).Path.TrimEnd('\')
if ((Test-Path -LiteralPath $base) -or $base.StartsWith($source + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use a new output folder outside the installed game.'
}

# Keep the baseline runner and its pinned, isolated player preparation unchanged.
$runner = Join-Path $base 'Tools'
New-Item -ItemType Directory -Path $runner | Out-Null
$parent = Split-Path -Parent $PSScriptRoot
foreach ($file in 'Run-OriginalBo1.ps1', 'PrepareOriginalPlayer.cs') {
    Copy-Item -LiteralPath (Join-Path $parent $file) -Destination $runner
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'OriginalFpsProbe.cs') -Destination $runner
$saved = $env:ES2027_FPS_ROSTER
try {
    foreach ($map in $Maps) {
        $folder = (Resolve-Path -LiteralPath (Join-Path $RosterDirectory "Map$map")).Path
        $env:ES2027_FPS_ROSTER = Join-Path $folder 'roster.csv'
        $settings = (Get-Content -LiteralPath $env:ES2027_FPS_ROSTER -TotalCount 1).Split(',')
        if ($settings.Length -ne 5 -or [int]$settings[1] -ne $map) { throw "Invalid map $map roster." }
        $target = Join-Path $base "Map$map"
        & (Join-Path $runner 'Run-OriginalBo1.ps1') -SteamGameDirectory $source -UnityEditorDirectory $UnityEditorDirectory -OutputDirectory $target -Fps -Seed ([int]$settings[0]) -FpsMapId $map
        foreach ($file in 'applied.csv', 'knife.csv', 'rounds.csv', 'trace.csv') {
            $a = [IO.File]::ReadAllLines((Join-Path $folder $file))
            $b = [IO.File]::ReadAllLines((Join-Path $target $file))
            for ($i = 0; $i -lt [Math]::Min($a.Length, $b.Length); $i++) {
                if ($a[$i] -cne $b[$i]) { throw "Map $map $file differs at line $($i + 1)." }
            }
            if ($a.Length -ne $b.Length -or $a.Length -eq 0) { throw "Map $map $file length mismatch." }
            Write-Output "Map $map $file verified $($a.Length) rows."
        }
    }
}
finally {
    $env:ES2027_FPS_ROSTER = $saved
}
