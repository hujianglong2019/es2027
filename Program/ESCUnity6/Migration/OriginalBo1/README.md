# Original MOBA BO1 reference

Run from the repository root with Windows PowerShell and a locally installed original Steam game. Pass the directory that contains Unity.exe for the Unity 6 editor.

    .\Program\ESCUnity6\Migration\OriginalBo1\Run-OriginalBo1.ps1 -SteamGameDirectory "<installed ESports Club>" -UnityEditorDirectory "<Unity 6000.3.30f1 Editor>" -OutputDirectory "<new directory>" -Seed 1729

The launcher copies the verified original Unity 5.6.6f2 Windows player. The copy uses a separate Unity company and product identity and omits Steam, WeGame, telemetry, and bundled save files. The initialization hook runs the original SimMOBA scene under the Club mode rules. It starts MobaCoreGame with a fixed seed and advances ticks through the original MobaEventController and UIMobaSimBattle quick-battle flow. The probe seeds the original automatic battle option selector and leaves Skip Battle disabled.

The fixture uses the first five player templates in original team templates 21300 and 21301. Original player generation runs with fixed randomness, and hero IDs 1–5 and 6–10 are selected in position order. The probe selects the first available player skill for the chosen hero, or zero when the player has no applicable skill. This fixture has no applicable skills. The Unity 6 February 3 league lineup and its completed draft are separate inputs.

The default seed 1729 produced identical result, trace, player statistics, and RNG sample files across two isolated player copies. The red Nexus fell at tick 703. The original core returned a blue win at tick 704 (35:12). Final kills were 23–20, towers 4–3, and dragons 0–0. The blue and red Nexus health values were 5500 and 0. The original quick-match limit was 1200 ticks.

- result.txt contains the end reason, score, duration and tick limit.
- trace.csv records both teams every tick. Baseline/trace.sha256 stores the verified digest.
- players.csv records the ten original player templates, draft assignments, KDA, last hits and gold.
- random-40102.txt records eight independent draws from each seeded System.Random API.
- player.log includes the isolated save directory and the original Unity diagnostic output. The missing telemetry SDK reports startup messages because it is omitted from the copy.

The report measures a single original simulated match. Club schedule settlement and save mutation are outside the reference.
