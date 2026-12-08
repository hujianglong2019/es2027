# Original MOBA BO1 reference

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
