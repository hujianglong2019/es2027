param(
    [Parameter(Mandatory = $true)]
    [string]$OriginalProject
)

$ErrorActionPreference = 'Stop'
$originalCore = Join-Path (Resolve-Path -LiteralPath $OriginalProject) 'Assets/Scripts/Sim/SimMoba/Core'
$simulation = Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../Assets/Scripts/Simulation')
$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
$testPath = Join-Path $tempRoot ('es2027-combat-parity-' + [Guid]::NewGuid().ToString('N'))
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$dotnetPath = if ($dotnet) { $dotnet.Source } else { Join-Path $env:ProgramFiles 'dotnet/dotnet.exe' }

New-Item -ItemType Directory -Path $testPath | Out-Null
try {
    foreach ($file in @('MobaCoreActor.cs', 'MobaCoreTower.cs', 'MobaCoreMonster.cs')) {
        Copy-Item -LiteralPath (Join-Path $originalCore $file) -Destination $testPath
    }
    foreach ($file in @('LegacyMobaBalance.cs', 'LegacyMobaCombatActor.cs', 'LegacyMobaStructureCombat.cs')) {
        Copy-Item -LiteralPath (Join-Path $simulation $file) -Destination $testPath
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LegacyMobaCombatParity.cs') -Destination $testPath

    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <LangVersion>9</LangVersion>
  </PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath (Join-Path $testPath 'LegacyMobaCombatParity.csproj') -Encoding UTF8

    & $dotnetPath run --project (Join-Path $testPath 'LegacyMobaCombatParity.csproj')
    if ($LASTEXITCODE -ne 0) {
        throw "Combat parity test exited with code $LASTEXITCODE."
    }
}
finally {
    $resolved = (Resolve-Path -LiteralPath $testPath).ProviderPath
    if ([System.IO.Path]::GetDirectoryName($resolved) -eq $tempRoot.TrimEnd([char[]]@('\', '/'))) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
