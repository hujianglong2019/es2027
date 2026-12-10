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
        internal static IEnumerator ValidateOriginalFrontend()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-frontend-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                Button FindButton(string name) => host.GetComponentsInChildren<Button>().SingleOrDefault(button => button.name == name);
                void Click(string name)
                {
                    var button = FindButton(name);
                    Require(button != null && button.IsInteractable(), $"Original frontend action {name} must be visible and enabled.");
                    button.onClick.Invoke();
                }
                bool Loading() => (bool)ReadRegionalCup(host, "loadingProfile");
                var existing = CreateLeague();
                var checkpoint = InvokeRegionalCup(existing, "CaptureCheckpoint", existing.OpeningDate);
                File.WriteAllText(Path.Combine(directory, "legacy-opening.json"), JsonUtility.ToJson(checkpoint));
                string storySlot = Path.Combine(directory, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
                const string storyCheckpoint = "{\"version\":1,\"chapter\":1,\"position\":4,\"node\":\"invite:40\"," +
                    "\"name\":\"Lin\",\"nickname\":\"Pilot\"}";
                File.WriteAllText(storySlot, storyCheckpoint);
                InvokeRegionalCup(host, "BeginOriginalEntry", directory);
                Require(host.transform.Find("Original Startup") != null && FindButton("Enter Career Game") == null,
                    "The authored startup animation must run before the title accepts input.");
                float deadline = Time.realtimeSinceStartup + 18f;
                while (FindButton("Enter Career Game") == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(FindButton("Enter Career Game") != null, "Startup must hand off to the original title.");

                Click("Open Career Title Settings");
                var settings = ReadRegionalCup(host, "titleSettings") as GameObject;
                Require(settings != null && settings.activeInHierarchy, "The authored title's settings button must open the global panel.");
                Click("Button_Cancel");
                yield return null;
                Require(FindButton("Enter Career Game") != null, "Closing global settings must return to the title.");

                Click("Enter Career Game");
                Click("Open Career Manager Mode");
                Click("Continue Latest Career");
                Require(Loading() && host.transform.Find("Manager Profile Loading Layer/UILoginLoading") != null,
                    "Continuing a local manager slot must open the original manager loading prefab.");
                deadline = Time.realtimeSinceStartup + 14f;
                while (Loading() && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(!Loading() && host.GetComponentInChildren<LegacyOpeningHomeView>() != null,
                    "The manager loading panel must release the restored club.");
                Click("Open Club Pause Menu");
                var pause = host.GetComponentsInChildren<RectTransform>().SingleOrDefault(item => item.name == "Original Club Pause");
                Require(pause != null, "The original club HUD must use the original pause panel.");
                pause.Find("Panel/Setting").GetComponent<Button>().onClick.Invoke();
                Require(ReadRegionalCup(host, "titleSettings") is GameObject,
                    "The club pause must reopen the same global options as the title.");
                Click("Button_Cancel");
                yield return null;
                Click("Return to Career Menu");
                yield return null;
                Require(FindButton("Enter Career Game") != null,
                    "Leaving the club from the pause menu must return to the title.");
                Click("Enter Career Game");
                Click("Open Career Manager Mode");
                Click("New Career");
                var form = host.GetComponentInChildren<LegacyCreateClubForm>();
                ((TMP_InputField)ReadRegionalCup(form, "_name")).text = "Classic Frontend";
                ((Toggle[])ReadRegionalCup(form, "_finance"))[(int)LegacyOpeningConfig.Finance.Normal].isOn = true;
                ((Button)ReadRegionalCup(form, "_btnOK")).onClick.Invoke();
                Require(Loading(), "Confirming a new club must use the same original manager loading transition.");
                deadline = Time.realtimeSinceStartup + 14f;
                while (Loading() && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(!Loading() && host.GetComponentInChildren<LegacyLeagueSelectionView>() != null,
                    "A completed new-game load must enter the league selector.");
                InvokeRegionalCup(host, "ReturnToForm");
                InvokeRegionalCup(host, "CloseForm");
                Click("Back To Game Modes");
                Click("Open Career Story Mode");
                Click("Open Player Career");
                Click("Select Player Career Chapter 1");
                Require(Loading() && host.transform.Find("Player Career Profile Loading") != null,
                    "The original story mode must open its own authored loading panel.");
                deadline = Time.realtimeSinceStartup + 12f;
                while (Loading() && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(!Loading() && FindButton("Advance Player Career Story") != null,
                    "The story profile loading must hand off to the actual chapter.");

                InvokeRegionalCup(ReadRegionalCup(host, "playerCareer"), "Hide");
                InvokeRegionalCup(host, "ShowCareerMenu", "");
                Click("Open Player Career Slots");
                Click("Confirm Player Career Title Load");
                Require(!Loading(), "The original story save card must show confirmation before leaving the title.");
                Click("Load Selected Player Career");
                Require(Loading(), "Confirming an original story save card must show the authored loading screen.");
                deadline = Time.realtimeSinceStartup + 12f;
                while (Loading() && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(!Loading() && host.GetComponentsInChildren<Text>().Any(label =>
                    label.name == "Player Career Date" && label.text.StartsWith("2017/04/08", StringComparison.Ordinal)) &&
                    File.ReadAllText(storySlot) == storyCheckpoint, "Story loading must restore the selected checkpoint without overwriting it.");
            }
            finally
            {
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
