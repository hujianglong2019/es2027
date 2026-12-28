# Original match trace probes

## Original FPS BO1 trace

Pass `-Fps` to the same PowerShell runner to export a fixed team fixture (Mirage by default) from Steam Build 3483620. The isolated FPS player uses the original `CSGame.GameInit`, `RoundInit`, `TickRound` and overtime path. The fixture starts with team 0 on CT and team 1 on T. It drives the simulation through the map result with seed 1729 by default.

    .\Program\ESCUnity6\Migration\OriginalBo1\Run-OriginalBo1.ps1 -Fps -SteamGameDirectory "<installed ESports Club>" -UnityEditorDirectory "<Unity 6000.3.30f1 Editor>" -OutputDirectory "<new directory>" -Seed 1729

`match-input.csv` contains the generated starters, their applied abilities and each team's purchase tendency. `tactics.csv` contains the applied starting tactic ratings. `trace.csv` records each starter every simulation tick, `rounds.csv` records the round results and tactics, and `opening-random.csv` records the first 80 simulation RNG calls. The launcher uses an isolated FPS product identity. The evidence archive retains the comparison data and hashes.

Run `ESportsClub.Editor.LegacyFpsOriginalTraceValidation.Run` in a Unity 6 batch editor with `ES2027_ORIGINAL_FPS_TRACE` set to the original output directory and `ES2027_UNITY6_FPS_TRACE` set to a separate existing output directory. The validator writes the native CSVs and `comparison.txt`.
V18 checks every player field at every step and all round results. Set `ES2027_UNITY6_FPS_RULES` to 14, 15, 16 or 17 to compare a historical version using its original thresholds.

For a six-match comparison, run the FPS probe once per row in the [comparison report](../../../doc/unity6-fps-v18.md). Name the output directories `Map1` through `Map5` for seed 1729 and `Map3-2027` for the additional seed. Choose the map via `-FpsMapId` and the random seed via `-Seed`. Leave the installations and their save directories untouched.

Set `ES2027_ORIGINAL_FPS_TRACE` to their parent, `ES2027_UNITY6_FPS_TRACE` to an empty directory and `ES2027_UNITY6_FPS_RULES` to 18. Invoke `ESportsClub.Editor.LegacyFpsOriginalTraceValidation.RunMatrix`. This validates the input map and seed for each directory. Each output folder has its own comparison, player and round data. The seed 1729 Mirage run also writes a separate V15 control. Keep working copies, local logs and all game binaries out of source control.

## MOBA BO1 trace

Run from the repository root with Windows PowerShell and a locally installed original Steam game. Pass the directory that contains Unity.exe for the Unity 6 editor.

    .\Program\ESCUnity6\Migration\OriginalBo1\Run-OriginalBo1.ps1 -SteamGameDirectory "<installed ESports Club>" -UnityEditorDirectory "<Unity 6000.3.30f1 Editor>" -OutputDirectory "<new directory>" -Seed 1729

The launcher copies the verified original Unity 5.6.6f2 Windows player. The copy uses a separate Unity company and product identity and omits Steam, WeGame, telemetry, and bundled save files. The initialization hook runs the original SimMOBA scene under the Club mode rules. It starts MobaCoreGame with a fixed seed and advances ticks through the original MobaEventController and UIMobaSimBattle quick-battle flow. The probe seeds the original automatic battle option selector and leaves Skip Battle disabled.

The fixture uses the first five player templates in original team templates 21300 and 21301. Original player generation runs with fixed randomness, and hero IDs 1–5 and 6–10 are selected in position order. Its selected player skills are all zero.

The default seed 1729 produced identical result, trace, player statistics, and RNG sample files across two isolated player copies. The red Nexus fell at tick 703. The original core returned a blue win at tick 704 (35:12). Final kills were 23–20, towers 4–3, and dragons 0–0. The blue and red Nexus health values were 5500 and 0. The original quick-match limit was 1200 ticks.

- result.txt contains the end reason, score, duration and tick limit.
- trace.csv records both teams every tick. Baseline/trace.sha256 stores the verified digest.
- players.csv records the ten original player templates, draft assignments, KDA, last hits and gold.
- random-40102.txt records eight independent draws from each seeded System.Random API.
- player.log includes the isolated save directory and the original Unity diagnostic output. The missing telemetry SDK reports startup messages because it is omitted from the copy.

The report measures a single original simulated match. Club schedule settlement and save mutation are outside the reference.


## February 3 league input

Append the following parameter to the PowerShell command to play the exported February 3, 2017 11:00 Unity 6 league lineup and completed draft in the same original engine:

    -MatchInputPath .\Program\ESCUnity6\Migration\OriginalBo1\Baseline\League-2017-02-03\match-input.json

For each starter, the probe imports the original player template, ability values, primary position, endurance, full skill list and selected skill. It also uses both teams' original templates and the five exported tactics values. Before ticking the match, the probe verifies the original engine's effective hero, skill, mastery, recall threshold and five attributes for all ten starters. The snapshot represents the completed draft. Coach records and bans are retained in the input file as context. The original fresh-player values initialize spirit and stress.

Both isolated copies produced the same output with seed 1729. The red Nexus fell at tick 577. The original core returned a blue win at tick 578 (28:54), with 14–8 kills, 6–0 towers, and 0–0 dragons. The original blue and red Nexus health values were 5500 and 0. The expected output and trace digest for this fixture are under Baseline/League-2017-02-03. The fixed-template run still reproduces its original trace digest.

Set the PowerShell environment variable `ES2027_ORIGINAL_LEAGUE_TRACE` to the generated `trace.csv` before running Unity's `ESportsClub.Editor.LegacyLeaguePreviewValidation.Run` in batch mode. The test checks the trace digest and compares the actual in-editor draft with the exported fixture. It then advances the terminal clock from the trace states, records the result against the league fixture, and checks the scoreboard totals after a save round trip.

## Native Unity 6 comparison

Run the original league probe again to generate the complete hero trace. It writes these diagnostic files alongside the existing score trace and terminal player statistics:

- `opening-plan.csv` captures the pending events before the first tick, including scheduled time, side, lane, and participants.
- `opening-heroes.csv` captures the tile and movement target of each starter from ticks 20 through 80. Position indexes follow the draft order, starting at 0 for top.
- `active-events.csv` samples the active event after the engine and its scheduler advance, including the completion of any original quick-battle coroutine for that tick.
- `heroes-full.csv` records the current tile, queued next tile, movement target and HP for all ten starters from the initial state through the terminal tick. The first three columns are tick, side and role, with roles following draft order.
- `players.csv` provides terminal KDA, last hits and gold. The original file also includes player templates and selected skills.

Set both environment variables to run the Unity 6 comparison:

```powershell
$env:ES2027_ORIGINAL_LEAGUE_TRACE = 'C:\path\to\original-output\trace.csv'
$env:ES2027_NATIVE_LEAGUE_DIAGNOSTICS = 'C:\path\to\separate-native-output'
```

For a clean replay without loading the club UI, start the Unity 6 editor with:

```text
-batchmode -quit -projectPath "<ESCUnity6>" -executeMethod ESportsClub.Editor.LegacyMobaTraceComparison.ReplayLeagueFixture
```

To include the comparison in the normal UI and save regression, use `-batchmode -projectPath "<ESCUnity6>" -executeMethod ESportsClub.Editor.LegacyLeaguePreviewValidation.Run` with the same variables. This command exits after the Play Mode validation.

Both entry points verify the original scoreboard digest and reconstruct the actual seed-1729 drafted lineup. The native simulation exports its own match and writes its results to `original-native-diff.txt`. The scoreboard comparison still requires identical bytes. Both sides have a provisional score of 1 before a winner is decided, matching the original scoreboard's storage convention.

Hero movement and HP are compared by tick, side and role. The report gives the number of differing shared rows and the first difference for each field, and lists missing rows, blank hero values and rows present in only one trace. Terminal KDA, last hits and gold are compared by side and role at each engine's own terminal tick. HP and gold use exact single-precision values. The HP summary also reports the maximum absolute difference and the number of rows with an absolute difference greater than 0.001 HP, independent of the strict mismatch count. Hero differences are reported without failing the scoreboard regression. Older original recordings without `heroes-full.csv` retain the scoreboard and opening checks, with full hero coverage marked unavailable.

### Measured on Unity 6 commit 698a956

| Observation | Original Unity 5 | Native Unity 6 |
| --- | --- | --- |
| First pending event, before tick 21 | Red bot-lane Kill scheduled at 159 seconds. ADC and support on both sides. | Red Gank scheduled at 137 seconds with the mid player. The preassigned lane field is top. |
| Starting tiles and movement targets | All 210 observations from tick 20 through 40 match. | All 210 observations from tick 20 through 40 match. |
| First observed active event | Tick 53. Red bot-lane Kill. | Tick 77. Red mid-lane Gank scheduled at 230 seconds. Jungle and mid attack the blue mid player. |
| First combat totals | Tick 73. Kills 1–2. | Tick 84. Kills 0–1. |
| Terminal state | Tick 578. Kills 14–8, towers 6–0, dragons 0–0. Blue wins. | Tick 717. Kills 15–12, towers 4–4, dragons 0–0. Blue wins. |

The first recorded difference is already in the pending events, before either engine moves a hero. This bounds where to compare the random draws consumed before the scheduler creates its opening plan. At tick 53, the original activates its first event while the native scheduler has no active event.


### After the opening RNG, safe recall, and event-completion corrections

This run used commit 455b26e with the event-completion changes pending in its worktree. The recorded code versions were EventScheduler `4e17bda`, MatchSimulation `ba7afa8`, and NativeRuntime `37e145f` (Git blob IDs).

| Observation | Original Unity 5 | Native Unity 6 after the corrections |
| --- | --- | --- |
| Opening plan and movement | All 9 plan rows and all 610 hero tile and target rows through tick 80 match. | All 9 plan rows and all 610 hero tile and target rows through tick 80 match. |
| First event and kills | Red bot-lane Kill becomes active at tick 53. Kills become 1–2 at tick 73. The event clears at tick 74. | Identical event, participants, kill totals, and clear tick. |
| First active-event difference | At tick 300, red jungle/mid/ADC/support attack all five blue starters in mid lane. | Red top/mid/ADC/support attack blue top/mid/ADC/support. Both sides omit the junglers. |
| First combat-total difference | At tick 316, blue rises from 3 to 7 kills. Red remains at 4. | At tick 316, kills remain 3–4. |
| First difference in active event identity | At tick 317, the mid-lane Combat event has cleared. | The red mid-lane Combat event is still active. |
| Terminal state | Tick 578. Kills 14–8, towers 6–0, dragons 0–0. Blue wins. | Tick 536. Kills 22–11, towers 6–0, dragons 0–0. Blue wins. |

The first difference in an active event is the roster of the mid-lane Combat at tick 300. The kill totals first differ at tick 316.

Original `player.log`:

```text
BO1_PROBE_COMPLETE seed=1729 tick=578
```

Native Unity 6 editor calendar validation log:

```text
Native BO1 club flow passed for 2017-01-22 (seed 3947, tick 768, 1-0, NexusDestroyed). Kills 25-21, towers 6-4, dragons 0-0. First nonzero samples: kills tick 68, towers tick 452.
Native BO1 club flow passed for 2017-02-03 (seed 1729, tick 536, 1-0, NexusDestroyed). Kills 22-11, towers 6-0, dragons 0-0. First nonzero samples: kills tick 80, towers tick 380.
```

The calendar probe displays totals at frame boundaries. Its first nonzero screen update may occur after the exact tick reported by `trace.csv`.

### Native BO1 after camp selection and event cleanup

At commit `54382da`, all 9 opening events, 610 opening player tile and target observations, 558 active-event rows, and 1,116 scoreboard rows match the Unity 5 reference for seed 1729. Blue wins at tick 578 (28:54) with 14–8 kills, 6–0 towers, and 0–0 dragons. The diagnostic comparison requires the native scoreboard CSV to match the original file byte for byte. The Play Mode test also checks the terminal result from the production runner.

A separate per-hero comparison found a red support path choice at tick 305 and a blue support HP difference at tick 397. The scoreboard and active-event comparisons cover the match timeline.

### Full-match hero regression

The clean replay of `f9d5582` compared all 5,590 hero rows from ticks 20 through 578 with no missing rows. The scoreboard was byte-identical. Targets matched on every row. Six next-step rows and six current-tile rows differed, first at ticks 304 and 305 for red support. The first HP difference was at tick 397 for blue support, with 1085.80969 HP in Unity 5 and 1097.6228 HP in Unity 6. HP differed on 218 rows. All ten final KDA, last-hit and gold records matched.

### Native BO1 after river and tactic corrections

The original river map refresh and per-encounter tactic lifetimes are restored by commit `a5b66fe`. For the February 3 seed-1729 fixture, the same 5,590 hero rows now agree on the current tile, next tile and target. Blue support has 1085.80969 HP at tick 397 in both engines.

Strict single-precision comparison reports 204 HP rows with different final digits. The maximum absolute difference is 0.000244140625 HP, and no row exceeds 0.001 HP. The ten final KDA, last-hit and gold rows match, and the 1,116-row scoreboard CSV remains byte-identical to the reference.

## Manager FPS fixtures

For the V19 five-map manager comparison, see the [fixture protocol and results](../../../doc/unity6-fps-manager.md). Generate an empty-directory export with `ESportsClub.Editor.LegacyFpsManagerFixtureValidation.Run` and feed that folder to `ManagerFps/Run-ManagerFixtures.ps1`. Use a fresh output directory outside the installed game. The isolated copy runs the shipped knife coroutine, computes abilities from raw stats and executes the match. Only the unmodified baseline runner and its player preparation helper are shared with the fixed-template comparison.
