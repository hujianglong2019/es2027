# Unity 6 replay of the original first league BO1

Run `Run-Unity6OriginalBo1.ps1` with the original Unity source project, the locally installed original Steam build, Unity 6000.3.30f1, and a new output directory.

```powershell
.\Program\ESCUnity6\Migration\Unity6OriginalBo1\Run-Unity6OriginalBo1.ps1 `
  -OriginalUnityProject "<original EMGame_A4 project>" `
  -SteamGameDirectory "<installed original ESports Club>" `
  -UnityEditorDirectory "<Unity 6000.3.30f1 Editor>" `
  -OutputDirectory "<new replay directory>"
```

The script runs the February 3 draft and seed 1729 in a disposable Unity 6 project. It uses the original game and Behavior Designer assemblies, the original Lua data, and the migrated map and compatibility code. The local replay replaces the presentation callbacks and the network send in the battle UI. The original AI, tactic selection, combat and match tick logic run inside Unity 6.

The script verifies the SHA-256 of the generated `trace.csv` against the Unity 5 fixture. The blue Nexus ends with 5500 HP, and the red Nexus falls before the terminal tick 578. Blue wins 1–0 at 28:54, with kills 14–8 and towers 6–0.

Use the generated `trace.csv` as `ES2027_ORIGINAL_LEAGUE_TRACE` when running `ESportsClub.Editor.LegacyLeaguePreviewValidation.Run` to verify the result survives the migration project's normal settlement and save round trip.
