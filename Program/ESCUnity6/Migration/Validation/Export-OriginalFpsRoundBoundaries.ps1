[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SteamGameDirectory,
    [Parameter(Mandatory)][string]$OutputPath
)

# Runs the verified release methods inside Windows PowerShell. The original player and saves stay closed.
$ErrorActionPreference = 'Stop'
$managed = Join-Path (Resolve-Path -LiteralPath $SteamGameDirectory).Path 'ESports Club_Data/Managed'
$original = Join-Path $managed 'Assembly-CSharp.dll'
$hash = (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash
if ($hash -ne '7B0F596D0691169921934B8D9C10A485515EC5888771B4CEE0A2276C397F502A') {
    throw 'The original FPS fixtures require the verified Steam Build 3483620 assembly.'
}
foreach ($dependency in @('UnityEngine', 'UnityEngine.UI', 'Assembly-CSharp-firstpass', 'BehaviorDesignerRuntime')) {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $managed "$dependency.dll"))
}
$release = [Reflection.Assembly]::LoadFrom($original)
$fields = [Reflection.BindingFlags]'Instance, Public, NonPublic'
if ($release.Location -ne $original) { throw 'Run the exporter in a fresh Windows PowerShell process.' }

function New-ReleaseObject([string]$TypeName) {
    [Runtime.Serialization.FormatterServices]::GetUninitializedObject($release.GetType($TypeName, $true))
}

function Set-ReleaseField($Owner, [string]$Name, $Value) {
    $field = $Owner.GetType().GetField($Name, $fields)
    if (!$field) { throw ('Missing release field ' + $Owner.GetType().FullName + '.' + $Name) }
    if ($field.FieldType.IsEnum) { $Value = [Enum]::ToObject($field.FieldType, [int]$Value) }
    $field.SetValue($Owner, $Value)
}

function Initialize-ReleaseField($Owner, [string]$Name) {
    Set-ReleaseField $Owner $Name ([Activator]::CreateInstance($Owner.GetType().GetField($Name, $fields).FieldType))
}

function New-Side([int[]]$Cash, [int]$Alive = 31, [int]$Wins = 0, [int]$LossStreak = 0,
    [int]$Tendency = 2, [int]$Preset = -1) {
    [ordered]@{ cash = $Cash; alive = $Alive; wins = $Wins; lossStreak = $LossStreak; tendency = $Tendency; preset = $Preset }
}

function New-Case([string]$Id, [string]$Boundary, [int]$Round, $First, $Second,
    [int]$Seed = 1729, [bool]$FirstOnDefense = $true, [int]$StageLength = 30) {
    [ordered]@{
        id = $Id; seed = $Seed; round = $Round; stageLength = $StageLength
        firstOnDefense = $FirstOnDefense; roundTime = $(if ($Boundary -eq 'timeout') { 1 } else { 50 })
        bombTime = $(if ($Boundary -eq 'explosion') { 1 } else { 30 })
        bombPlanted = $Boundary -in @('defuse', 'explosion'); bombDefused = $Boundary -eq 'defuse'
        first = $First; second = $Second
    }
}

function Invoke-ReleaseBoundary($Fixture) {
    $game = New-ReleaseObject CSGame
    $random = [Random]::new($Fixture.seed)
    Set-ReleaseField $game _random $random
    Set-ReleaseField $game _roundInit $true
    $stat = New-ReleaseObject CSGameStat
    Set-ReleaseField $game _stat $stat
    Set-ReleaseField $stat _currentRound $Fixture.round
    Set-ReleaseField $stat _totalRoundCount $Fixture.stageLength
    Set-ReleaseField $stat _currentRountTime $Fixture.roundTime
    Set-ReleaseField $stat _c4ExplodeLeftTime $Fixture.bombTime
    Set-ReleaseField $stat _c4Installed $Fixture.bombPlanted
    Set-ReleaseField $stat _c4Defused $Fixture.bombDefused
    Initialize-ReleaseField $stat _winHistory
    if ($Fixture.bombPlanted) {
        # These settlement snapshots put the bomb outside every starter's visibility.
        Set-ReleaseField $stat _c4InstallSite (New-ReleaseObject CSMapTile)
        $map = New-ReleaseObject CSMap
        $tiles = [Array]::CreateInstance($release.GetType('CSMapTile', $true), 1, 1)
        Set-ReleaseField $map _mapTiles $tiles
        Set-ReleaseField $game _map $map
    }

    $teams = [Array]::CreateInstance($release.GetType('CSTeam', $true), 2)
    Set-ReleaseField $game _teams $teams
    $sides = @($Fixture.first, $Fixture.second)
    for ($index = 0; $index -lt $teams.Length; $index++) {
        $sideInput = $sides[$index]
        $team = [Activator]::CreateInstance($release.GetType('CSTeam', $true))
        $teams.SetValue($team, $index)
        $defense = ($index -eq 0) -eq $Fixture.firstOnDefense
        Set-ReleaseField $team _game $game
        Set-ReleaseField $team _index $index
        Set-ReleaseField $team _side ([int](!$defense))
        $setting = if ($sideInput.preset -lt 0) { 5 } else { $sideInput.preset }
        Set-ReleaseField $team _playerEcoTypeSetting $setting
        Set-ReleaseField $team _roundEcoType $setting
        Initialize-ReleaseField $team _gameStatistics
        Initialize-ReleaseField $team _roundStatistics
        Initialize-ReleaseField $team _tacticSelected
        $team._gameStatistics._winRound = $sideInput.wins
        $team._gameStatistics._loseRoundTimes = $sideInput.lossStreak
        $opponent = $sides[1 - $index]
        $team._roundStatistics._kills = @(0..4 | Where-Object { ($opponent.alive -band (1 -shl $_)) -eq 0 }).Count
        $club = New-ReleaseObject EMTeam
        $data = New-ReleaseObject TeamData
        $lineup = New-ReleaseObject FpsLineupData
        Set-ReleaseField $team _teamData $club
        Set-ReleaseField $club _data $data
        Set-ReleaseField $data fpsLineupData $lineup
        Set-ReleaseField $lineup teamInstruction ([int[]]@(0, $sideInput.tendency))
        $players = [Array]::CreateInstance($release.GetType('CSPlayer', $true), 5)
        Set-ReleaseField $team _players $players
        for ($slot = 0; $slot -lt $players.Length; $slot++) {
            $player = New-ReleaseObject CSPlayer
            $players.SetValue($player, $slot)
            Set-ReleaseField $player _team $team
            Set-ReleaseField $player _game $game
            Initialize-ReleaseField $player _gearAndGrenade
            Initialize-ReleaseField $player _playerGameStat
            Initialize-ReleaseField $player _playerRoundStat
            Initialize-ReleaseField $player _playerStatistics
            $player._playerGameStat.money = $sideInput.cash[$slot]
            $player._playerRoundStat.CurrentHp = if ($sideInput.alive -band (1 -shl $slot)) { 100 } else { 0 }
        }
    }

    $result = $game.TickRound().ToString()
    $reason = switch ($result) {
        'win_ct_time' { 'TimeExpired' }
        'win_ct_defuse' { 'BombDefused' }
        'win_t_bomb' { 'BombExploded' }
        { $_ -in @('win_ct_kill', 'win_t_kill') } { 'Elimination' }
        default { throw ('Unsettled release boundary ' + $Fixture.id + ': ' + $result) }
    }
    $firstWins = $result.StartsWith('win_ct_') -eq $Fixture.firstOnDefense
    [ordered]@{
        reason = $reason; winner = $(if ($firstWins) { 0 } else { 1 }); matchEnded = $game.IsEnd()
        scores = @($teams | ForEach-Object { $_._gameStatistics._winRound })
        lossStreaks = @($teams | ForEach-Object { $_._gameStatistics._loseRoundTimes })
        nextPresets = @($teams | ForEach-Object { [int]$_._roundEcoType })
        cash = @($teams | ForEach-Object { $_._players | ForEach-Object { $_._playerGameStat.money } })
        nextRandom = $random.Next()
    }
}

$cash = [int[]]@(800, 800, 800, 800, 800)
$nearCap = [int[]]@(16000, 15999, 12500, 100, 0)
$fixtures = @(
    (New-Case 'opening-timeout' timeout 1 (New-Side $cash) (New-Side $cash -Alive 21)),
    (New-Case 'opening-t-win' elimination 1 (New-Side $cash -Alive 0) (New-Side $cash) -Seed 45),
    (New-Case 'defuse-loss-bonus' defuse 4 (New-Side $nearCap -Wins 1 -LossStreak 1) (New-Side $cash -Alive 9 -Wins 2 -LossStreak 1)),
    (New-Case 'explosion-outside-visibility' explosion 12 (New-Side $nearCap -Wins 7 -LossStreak 2) (New-Side $cash -Wins 4) -FirstOnDefense $false),
    (New-Case 'ct-elimination-loss-cap' elimination 13 (New-Side $cash -Wins 12) (New-Side $nearCap -Alive 0 -LossStreak 12)),
    (New-Case 'halftime-pistol-override' timeout 15 (New-Side $nearCap -Wins 8) (New-Side $cash -Alive 1 -Wins 6)),
    (New-Case 'second-half-pistol-winner' elimination 16 (New-Side $cash -Wins 8) (New-Side $cash -Alive 0 -Wins 7) -FirstOnDefense $false),
    (New-Case 'settlement-side-order' timeout 24 (New-Side $cash -Wins 9 -Alive 3 -Tendency 0) (New-Side $cash -Wins 14) -FirstOnDefense $false),
    (New-Case 'manual-preset-stays' timeout 9 (New-Side $nearCap -Wins 4 -Preset 2) (New-Side $cash -Wins 4 -Alive 0 -Preset 3)),
    (New-Case 'regulation-win' timeout 27 (New-Side $cash -Wins 15) (New-Side $cash -Wins 11 -Alive 1 -Tendency 0)),
    (New-Case 'overtime-side-change' timeout 3 (New-Side $cash -Wins 1) (New-Side $cash -Wins 1 -Alive 0) -StageLength 6),
    (New-Case 'overtime-win' defuse 6 (New-Side $cash -Wins 2) (New-Side $cash -Wins 3) -FirstOnDefense $false -StageLength 6)
)
foreach ($fixture in $fixtures) { $fixture.expected = Invoke-ReleaseBoundary $fixture }
[ordered]@{ releaseSha256 = $hash; cases = $fixtures } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $OutputPath -Encoding UTF8
Write-Output ('Original FPS round boundaries captured: ' + $fixtures.Length)
