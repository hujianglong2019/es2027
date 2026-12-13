#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // Compiled only in the isolated test player. One operation per process.
    internal sealed partial class LegacyPlayerCareerView
    {
        internal LegacyPlayerCareer StandaloneCareer => career;
    }

    public sealed partial class LegacyOpeningPreview
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RunStandaloneCheck()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-es2027Check");
            if (index < 0) return;
            var host = FindFirstObjectByType<LegacyOpeningPreview>();
            if (host == null || index + 1 >= args.Length ||
                !Application.productName.StartsWith("ESCUnity6-Test-", StringComparison.Ordinal) ||
                Path.GetFileName(Application.persistentDataPath) != Application.productName)
            {
                Debug.LogError("Standalone check requires an isolated profile and a valid entry scene.");
                if (host != null) host.QuitPlayer(1);
                else Application.Quit(1);
                return;
            }
            host.StartCoroutine(host.CheckStandalone(args[index + 1]));
        }

        private IEnumerator CheckStandalone(string phase)
        {
            string root = Application.persistentDataPath;
            float deadline = Time.realtimeSinceStartup + 100f;
            Button ButtonFor(string id) => GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == id);
            void Press(string id)
            {
                var b = ButtonFor(id);
                if (b == null || !b.IsInteractable())
                    throw new InvalidOperationException("Required button unavailable: " + id);
                ClickStandalone(b);
            }
            void Require(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException(message);
            }
            IEnumerator Run()
            {
                string[] parts = phase.Split('-');
                Require(parts.Length == 2 && parts[0] is "MOBA" or "FPS" or "Story" &&
                    parts[1] is "save" or "reload", "Invalid phase.");
                bool writing = parts[1] == "save";
                bool story = parts[0] == "Story";
                string label = "Standalone " + parts[0];
                if (phase == "MOBA-save")
                {
                    Require(!Directory.EnumerateFiles(root, "*.json").Any(), "Expected a fresh test profile.");
                    var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
                    var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
                    var source = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
                    source.SelectLeague(config.LeagueId);
                    source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                    source.ConfirmTeam();
                    File.WriteAllText(Path.Combine(root, "legacy-opening.json"), JsonUtility.ToJson(source.CaptureCheckpoint(source.OpeningDate)));
                }
                if (phase is "FPS-save" or "Story-save")
                {
                    string prefix = story ? "legacy-player-career." : "legacy-opening.";
                    string sample = Path.Combine(Application.dataPath, "..", "Samples", parts[0] + ".json");
                    string path = Path.Combine(root, prefix + Guid.NewGuid().ToString("N") + ".json");
                    File.Copy(sample, path);
                    File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                }
                while (ButtonFor("Enter Career Game") == null) yield return null;
                // Newly activated panels participate in the UI raycast after the next canvas pass.
                yield return null;
                Press("Enter Career Game");
                yield return null;
                Press(story ? "Open Career Story Mode" : "Open Career Manager Mode");
                yield return null;
                if (story)
                {
                    string path = Directory.GetFiles(root, "legacy-player-career.*.json").Single();
                    string initial = File.ReadAllText(path);
                    Press("Open Player Career Slots");
                    yield return null;
                    var card = ButtonFor("Player Career Title Save Slot 0").transform.Find("Panel");
                    Require(card.Find("Text").GetComponent<Text>().text == (writing ? "06/11" : "06/12") &&
                        card.Find("Text (4)").GetComponent<Text>().text == "LV 17",
                        "The title card must display the archived June story's saved date and settled level.");
                    Press("Confirm Player Career Title Load");
                    yield return null;
                    Press("Load Selected Player Career");
                    while (loadingProfile) yield return null;
                    yield return null;
                    var career = playerCareer.StandaloneCareer;
                    Require(career != null, "The story profile failed to load.");
                    var disk = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(initial);
                    Require(career.Date == new DateTime(2017, 6, writing ? 11 : 12) &&
                        career.Node.id == disk.node && disk.rosterVersion == 0 && File.ReadAllText(path) == initial,
                        "Title did not restore the original story checkpoint.");
                    if (writing)
                    {
                        Press("Advance Player Career Story");
                        var calendar = GetComponentsInChildren<RectTransform>().Single(t => t.name == "Original Player Career Next Day");
                        var days = (RectTransform)calendar.Find("Day/Days");
                        var curtain = (RectTransform)calendar.Find("Time/Black");
                        float minDayX = 0, maxCurtainX = 0;
                        while (career.Node.action == "CareerCalendarTransition")
                        {
                            if (days.gameObject.activeInHierarchy) minDayX = Mathf.Min(minDayX, days.anchoredPosition.x);
                            if (curtain.gameObject.activeInHierarchy) maxCurtainX = Mathf.Max(maxCurtainX, curtain.anchoredPosition.x);
                            yield return null;
                        }
                        Debug.Log($"Standalone calendar minDayX={minDayX} maxCurtainX={maxCurtainX}.");
                        Require(minDayX < -190f && maxCurtainX > 2200f, "The calendar transition did not animate in the player.");
                        disk = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(path));
                        Require(career.Date == new DateTime(2017, 6, 12) && disk.node == career.Node.id &&
                            disk.rosterVersion == 0 && File.ReadAllText(path) != initial, "Day change did not persist.");
                    }
                    Debug.Log($"Standalone story {career.Date:yyyy-MM-dd} node={career.Node.id} balance={career.Money}.");
                }
                else
                {
                    Press("Continue Latest Career");
                    while (loadingProfile) yield return null;
                    Require(home != null && save != null && league != null, "The manager profile failed to load.");
                    yield return null;
                    if (phase == "FPS-reload")
                    {
                        CheckDisplayedMatchMail();
                        string folder = Path.Combine(Application.dataPath, "..");
                        LegacyMirageValidation.CheckArchived(File.ReadAllText(Path.Combine(folder, "Samples", "mirage-v1.json")),
                            Path.Combine(folder, "..", "mirage-frames.txt"));
                        string utilityArchive = Path.Combine(folder, "Samples", "train-v3-utility.json");
                        if (File.Exists(utilityArchive))
                        {
                            string json = File.ReadAllText(utilityArchive);
                            LegacyMirageValidation.CheckUtilityArchive(json, Path.Combine(folder, "..", "train-v3-frames.txt"));
                            LegacyMirageValidation.CheckUtilityPresentation(json);
                        }
                    }
                    if (parts[0] == "FPS")
                        Require(LegacyStarterRoster.FpsSlots.Select(LegacyOpeningCoachView.TrainingPositionName)
                            .SequenceEqual(new[] { "突破手", "辅助", "自由人", "指挥", "狙击手" }), "Wrong FPS training labels.");
                    string club = parts[0] == "MOBA" ? "Season Test" : "FPS 2025 Test";
                    var current = save.Load();
                    // Original MOBA checkpoints predate the optional game field.
                    bool MatchesGame(string game) => (string.IsNullOrEmpty(game) ? "MOBA" : game) == parts[0];
                    Require(league.PlayerClub.Name == club && current.clubName == club && MatchesGame(current.game) &&
                        LegacyOpeningConfig.StartDate.AddDays(current.days) == home.CurrentDate, "Manager profile mismatch.");
                    if (writing)
                    {
                        if (ButtonFor("Close Mailbox") != null) Press("Close Mailbox");
                        yield return null;
                        string old = save.FileName;
                        Press("Open Club Pause Menu");
                        yield return null;
                        Press("Save Game  As");
                        yield return null;
                        GetComponentsInChildren<InputField>().Single(f => f.name == "Manager Save Name").text = label;
                        yield return null;
                        Press("Save Manager Career As");
                        yield return null;
                        Require(save.FileName != old, "Save As did not activate a separate slot.");
                    }
                    var saved = save.Load();
                    Require(saved.saveName == label && saved.days == current.days && MatchesGame(saved.game) &&
                        saved.clubName == club && saved.gameSeed == current.gameSeed, "Saved manager checkpoint mismatch.");
                    Require(JsonUtility.ToJson(saved.financeLedger) == JsonUtility.ToJson(current.financeLedger),
                        "Save As changed the finance ledger.");
                    if (parts[0] == "FPS")
                        Require(saved.fpsResults.Length == 398 && saved.fpsResults.Select(row => JsonUtility.ToJson(row))
                            .SequenceEqual(current.fpsResults.Select(row => JsonUtility.ToJson(row))),
                            "Saving changed the historical FPS results.");
                    Debug.Log($"Standalone manager {club} {home.CurrentDate:yyyy-MM-dd} days={saved.days} seed={saved.gameSeed} slot={save.FileName}.");
                }
            }

            var run = phase.StartsWith("Preview-", StringComparison.Ordinal)
                ? CheckPreview(phase, Press, Require) : Run();
            while (true)
            {
                try
                {
                    Application.runInBackground = true;
                    Require(Time.realtimeSinceStartup < deadline, "Timed out waiting for title or profile load.");
                    if (!run.MoveNext()) break;
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    QuitPlayer(1);
                    yield break;
                }
                yield return run.Current;
            }
            Debug.Log("Standalone phase passed: " + phase);
            QuitPlayer(0);
        }
    }
}
#endif
