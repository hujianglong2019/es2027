param(
    [Parameter(Mandatory = $true)]
    [string]$OriginalProject
)

$ErrorActionPreference = 'Stop'
$originalCore = Join-Path (Resolve-Path -LiteralPath $OriginalProject) 'Assets/Scripts/Sim/SimMoba/Core'
$simulation = Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../Assets/Scripts/Simulation')
$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
$testPath = Join-Path $tempRoot ('es2027-creep-parity-' + [Guid]::NewGuid().ToString('N'))

function Read-BeforeMarker([string]$File, [string]$Marker) {
    $source = Get-Content -Raw -LiteralPath (Join-Path $originalCore $File)
    $markerIndex = $source.IndexOf($Marker, [System.StringComparison]::Ordinal)
    if ($markerIndex -lt 0) {
        throw "Missing source marker in $File - $Marker"
    }
    return $source.Substring(0, $markerIndex)
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$dotnetPath = if ($dotnet) { $dotnet.Source } else { Join-Path $env:ProgramFiles 'dotnet/dotnet.exe' }
New-Item -ItemType Directory -Path $testPath | Out-Null
try {
    $creepManagerFile = 'MobaCoreCreepManager.cs'
    $waveInit = Read-BeforeMarker $creepManagerFile '    public void TickMove()'
    $waveInit = $waveInit.Substring(0, $waveInit.LastIndexOf('    /// <summary>'))
    $manager = Read-BeforeMarker $creepManagerFile '    #region Utlity'
    $manager = $manager.Substring($manager.IndexOf('public class MobaCoreCreepManager'))
    # Only movement and combat need stand-ins. The constructors, wave init and manager spawn tick are original code.
    $waveInit + @'

    public void TickMove() { }
    public MobaCoreCreepWave TickCombat() => null;
}

'@ + $manager + '}' | Set-Content -LiteralPath (Join-Path $testPath 'OriginalCreepManager.cs') -Encoding UTF8

    Read-BeforeMarker 'MobaCoreTower.cs' 'public class MobaCoreTower : MobaCoreActor' |
        Set-Content -LiteralPath (Join-Path $testPath 'OriginalTowerConfig.cs') -Encoding UTF8

    foreach ($file in @('MobaCoreActor.cs', 'MobaCoreCreep.cs')) {
        Copy-Item -LiteralPath (Join-Path $originalCore $file) -Destination $testPath
    }
    foreach ($file in @('LegacyMobaBalance.cs', 'LegacyMobaCreepRules.cs')) {
        Copy-Item -LiteralPath (Join-Path $simulation $file) -Destination $testPath
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LegacyMobaCreepParity.cs') -Destination $testPath

    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <LangVersion>9</LangVersion>
  </PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath (Join-Path $testPath 'LegacyMobaCreepParity.csproj') -Encoding UTF8

    & $dotnetPath run --project (Join-Path $testPath 'LegacyMobaCreepParity.csproj')
    if ($LASTEXITCODE -ne 0) {
        throw "Creep parity test exited with code $LASTEXITCODE."
    }
}
finally {
    $resolved = (Resolve-Path -LiteralPath $testPath).ProviderPath
    if ([System.IO.Path]::GetDirectoryName($resolved) -eq $tempRoot.TrimEnd([char[]]@('\', '/'))) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
