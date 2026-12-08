using System;
using System.Collections;
using System.IO;
using System.Linq;
using ESportsClub.Club;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateCareerMenu()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-menu-validation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                Button Button(string name) => host.GetComponentsInChildren<Button>().Single(button => button.name == name);
                void Click(string name)
                {
                    var button = Button(name);
                    Require(button.IsInteractable(), $"Career menu button {name} must be available.");
                    button.onClick.Invoke();
                }
                LegacyOpeningLeague CurrentLeague() => (LegacyOpeningLeague)ReadRegionalCup(host, "league");
                var original = CreateLeague();
                var checkpoint = InvokeRegionalCup(original, "CaptureCheckpoint", original.OpeningDate);
                string originalPath = Path.Combine(directory, "legacy-opening.json");
                string originalFile = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(originalPath, originalFile);
                File.SetLastWriteTimeUtc(originalPath, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));

                string damaged = Path.Combine(directory, "legacy-opening.0123456789abcdef0123456789abcdef.json");
                File.WriteAllText(damaged, "invalid");
                string thirdPartyFile = Path.Combine(directory, "legacy-opening.notes.json");
                File.WriteAllText(thirdPartyFile, originalFile);
                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                Click("Open Career Slots");
                Require(!Button("Career Save Slot 0").IsInteractable() && Button("Career Save Slot 1").IsInteractable(),
                    "Only supported filenames enter the save list, and a damaged slot cannot be loaded.");
                Click("New Career");
                var form = host.GetComponentInChildren<LegacyCreateClubForm>();
                var name = (TMP_InputField)ReadRegionalCup(form, "_name");
                Require(name.text.Length == 0, "Starting a new club must open a clean identity form.");
                name.text = "Second Career";
                var finance = (Toggle[])ReadRegionalCup(form, "_finance");
                finance[(int)LegacyOpeningConfig.Finance.Normal].isOn = true;
                ((Button)ReadRegionalCup(form, "_btnOK")).onClick.Invoke();
                Require(CurrentLeague()?.PlayerClub.Name == "Second Career", "The real creation form must open league selection.");
                InvokeRegionalCup(host, "OpenTeamInit", 231);
                var settings = host.GetComponentInChildren<LegacyOpeningSettingsView>();
                ((Button)ReadRegionalCup(settings, "confirm")).onClick.Invoke();
                var roster = host.GetComponentInChildren<LegacyTeamInitView>();
                ((Button)ReadRegionalCup(roster, "start")).onClick.Invoke();
                Require(File.ReadAllText(originalPath) == originalFile &&
                    Directory.EnumerateFiles(directory, "legacy-opening.*.json").Count() == 3 &&
                    CurrentLeague().Stage == LegacyOpeningLeague.OpeningStage.Confirmed,
                    "Confirming a new career must write its own slot without editing the legacy file.");

                Click("Return to Career Menu");
                yield return null;
                Click("Continue Latest Career");
                Require(CurrentLeague().PlayerClub.Name == "Second Career", "Continue must restore the latest valid career.");
                Click("Return to Career Menu");
                yield return null;
                Click("Open Career Slots");
                var old = host.GetComponentsInChildren<Button>().Single(button =>
                    button.name.StartsWith("Career Save Slot ", StringComparison.Ordinal) &&
                    button.GetComponentInChildren<Text>().text.StartsWith(original.PlayerClub.Name, StringComparison.Ordinal));
                old.onClick.Invoke();
                Require(CurrentLeague() == null, "Selecting a save must let the player confirm before loading.");
                Click("Confirm Career Load");
                Require(CurrentLeague().PlayerClub.Name == original.PlayerClub.Name &&
                    File.ReadAllText(damaged) == "invalid" && File.ReadAllText(thirdPartyFile) == originalFile,
                    "Loading the legacy slot must restore its own club without modifying neighboring files.");
                Click("Return to Career Menu");
                yield return null;
            }
            finally
            {
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
