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
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int previousLanguage = PlayerPrefs.GetInt(languageKey);
            try
            {
                PlayerPrefs.SetInt(languageKey, 999);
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
                var language = (Dropdown)ReadRegionalCup(settings.GetComponent<LegacyTitleSettingsView>(), "_languageConfig");
                Require(language.interactable && language.value == 0 && language.options.Count == 2,
                    "Unknown language preferences must fall back to Simplified Chinese.");
                language.value = 1;
                Click("Button_Cancel");
                Require(FindButton("Confirm Discard Settings") != null && !FindButton("Button_Cancel").IsInteractable() &&
                    PlayerPrefs.GetInt(languageKey) == 999, "Await explicit discard before leaving the preview.");
                Click("Confirm Discard Settings");
                yield return null;
                Require(ReadRegionalCup(host, "titleSettings") == null, "Confirmed discard left the settings open.");
                string Caption() => FindButton("Enter Career Game").transform.Find("Newgame1").GetComponent<Text>().text;
                Require(PlayerPrefs.GetInt(languageKey) == 999 && Caption() == "进入游戏",
                    "Closing global settings must discard the draft and return to the Chinese title.");
                PlayerPrefs.SetInt(languageKey, 1);
                var menu = ReadRegionalCup(host, "careerMenu");
                InvokeRegionalCup(menu, "RefreshLanguage");
                Require(Caption() == "Enter Game", "The existing title must refresh in English.");
                Click("Open Career Title Settings");
                settings = (GameObject)ReadRegionalCup(host, "titleSettings");
                Require(settings.GetComponentsInChildren<Text>(true).Any(label => label.text == "Language"),
                    "The reopened English settings panel must translate authored labels.");
                Click("Button_Cancel");
                yield return null;
                Click("Enter Career Game");
                Click("Open Career Manager Mode");
                Click("Open Career Slots");
                // The original info card stays hidden until a save is selected.
                var saveList = host.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Career Save Slots");
                var placeholder = saveList.GetComponentsInChildren<Text>(true).Single(label => label.name == "Career Save Preview");
                Require(saveList.GetComponentsInChildren<Text>().Any(label => label.text == "Load Game") &&
                    saveList.GetComponentsInChildren<Text>().Any(label => label.text == "Open save folder") &&
                    placeholder.text == "Select a save" && !saveList.Find("Animation/Info/info").gameObject.activeInHierarchy &&
                    !FindButton("Confirm Career Load").IsInteractable(),
                    "Manager saves must refresh the visible and hidden English labels without selecting a slot.");
                Click("Career Save Slot 0");
                Require(FindButton("Confirm Career Load").IsInteractable() &&
                    saveList.Find("Animation/Info/info").gameObject.activeInHierarchy,
                    "Selecting the local manager save must reveal the translated information card.");
                Click("Cancel Career Load");
                Click("Back To Game Modes");
                Click("Back To Career Title");
                PlayerPrefs.SetInt(languageKey, 0);
                InvokeRegionalCup(menu, "RefreshLanguage");
                Require(Caption() == "进入游戏", "Switching back must restore the authored caption.");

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
                var restoredHome = host.GetComponentInChildren<LegacyOpeningHomeView>();
                var openedOn = (DateTime)ReadRegionalCup(restoredHome, "CurrentDate");
                foreach (int value in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(languageKey, value);
                    InvokeRegionalCup(restoredHome, "RefreshGlobalPresentation");
                    Require(((Text)ReadRegionalCup(restoredHome, "weekday")).text == (value == 1
                            ? openedOn.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture)
                            : ((string[])ReadRegionalCup(restoredHome, "weekdayLabels"))[(int)openedOn.DayOfWeek]) &&
                        ((Text)ReadRegionalCup(restoredHome, "continueLabel")).text == (value == 1 ? "Continue" : "继续游戏") &&
                        pause.Find("Panel/Save Game").GetComponentInChildren<Text>(true).text == (value == 1 ? "Save game" : "保存游戏") &&
                        pause.Find("Panel/Return to Career Menu").GetComponentInChildren<Text>(true).text == (value == 1 ? "Main menu" : "退出到主界面") &&
                        (DateTime)ReadRegionalCup(restoredHome, "CurrentDate") == openedOn,
                        "The club date, continue button and existing pause menu must refresh without advancing a day.");
                }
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
                var financeCases = new[]
                {
                    (LegacyOpeningConfig.Finance.Poor, 100000L),
                    (LegacyOpeningConfig.Finance.Normal, 300000L),
                    (LegacyOpeningConfig.Finance.Rich, 600000L)
                };
                foreach (LegacyOpeningConfig.Game game in Enum.GetValues(typeof(LegacyOpeningConfig.Game)))
                foreach (var (finance, funds) in financeCases)
                {
                    Click("New Career");
                    var form = host.GetComponentInChildren<LegacyCreateClubForm>();
                    ((TMP_InputField)ReadRegionalCup(form, "_name")).text = "Classic Frontend";
                    ((Toggle[])ReadRegionalCup(form, "_gameType"))[(int)game].isOn = true;
                    ((Toggle[])ReadRegionalCup(form, "_finance"))[(int)finance].isOn = true;
                    ((Button)ReadRegionalCup(form, "_btnOK")).onClick.Invoke();
                    Require(Loading(), $"Confirming {game}/{finance} must use the original manager loading transition.");
                    deadline = Time.realtimeSinceStartup + 14f;
                    while (Loading() && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    var created = (LegacyOpeningLeague)ReadRegionalCup(host, "league");
                    Require(!Loading() && host.GetComponentInChildren<LegacyLeagueSelectionView>() != null &&
                        created.GameType == game && (LegacyOpeningConfig.Finance)ReadRegionalCup(created, "FinanceLevel") == finance &&
                        created.Balance == funds,
                        $"{game}/{finance} must open the league selector with {funds} in starting funds.");
                    InvokeRegionalCup(host, "ReturnToForm");
                    InvokeRegionalCup(host, "CloseForm");
                }

                var divisions = new[]
                {
                    (LegacyOpeningConfig.Game.FPS, "JPN", 31, "ASL2", "亚洲乙级联赛FPS"),
                    (LegacyOpeningConfig.Game.FPS, "NZL", 31, "ASL2", "亚洲乙级联赛FPS"),
                    (LegacyOpeningConfig.Game.FPS, "GER", 32, "EUL2", "欧洲乙级联赛FPS"),
                    (LegacyOpeningConfig.Game.FPS, "USA", 33, "NA&SAL2", "美洲乙级联赛FPS"),
                    (LegacyOpeningConfig.Game.FPS, "KSA", 34, "AF&MEL2", "非洲及中东区乙级联赛FPS"),
                    (LegacyOpeningConfig.Game.FPS, "GER", 22, "EUL1", "欧洲甲级联赛FPS"),
                    (LegacyOpeningConfig.Game.FPS, "USA", 13, "NA&SASL", "美洲区超级联赛FPS"),
                    (LegacyOpeningConfig.Game.MOBA, "KOR", 232, "LTCK", "韩国区乙级联赛MOBA"),
                    (LegacyOpeningConfig.Game.MOBA, "GER", 233, "EU LTCS", "欧洲区乙级联赛MOBA"),
                    (LegacyOpeningConfig.Game.MOBA, "USA", 234, "NA LTCS", "北美区乙级联赛MOBA"),
                    (LegacyOpeningConfig.Game.MOBA, "AUS", 235, "TWC", "外卡区乙级联赛MOBA"),
                    (LegacyOpeningConfig.Game.MOBA, "KOR", 222, "LSCK", "韩国区甲级联赛MOBA"),
                    (LegacyOpeningConfig.Game.MOBA, "GER", 213, "EU LCS", "欧洲区超级联赛MOBA")
                };
                foreach (var (game, nation, leagueId, abbreviation, leagueName) in divisions)
                {
                    Click("New Career");
                    var form = host.GetComponentInChildren<LegacyCreateClubForm>();
                    string region = ChooseFrontendCountry(form, nation);
                    ((TMP_InputField)ReadRegionalCup(form, "_name")).text = "Club " + nation;
                    ((Toggle[])ReadRegionalCup(form, "_gameType"))[(int)game].isOn = true;
                    ((Button)ReadRegionalCup(form, "_btnOK")).onClick.Invoke();
                    Require(Loading(), $"The original form must start loading the {game} club in {nation}.");
                    deadline = Time.realtimeSinceStartup + 14f;
                    while (Loading() && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    var selector = host.GetComponentInChildren<LegacyLeagueSelectionView>();
                    var created = (LegacyOpeningLeague)ReadRegionalCup(host, "league");
                    Require(!Loading() && selector != null && created.PlayerClub.Nation == nation && created.PlayerClub.Region == region,
                        $"The original form must load {game} league selection for {nation}.");
                    var cards = selector.GetComponentsInChildren<LegacyLeagueCard>();
                    var selected = cards.Single(card => card.name == abbreviation);
                    ((Button)ReadRegionalCup(selected, "button")).onClick.Invoke();
                    var next = (Button)ReadRegionalCup(selector, "next");
                    Require(selector.SelectedLeagueId == leagueId && (string)ReadRegionalCup(selector, "SelectedLeagueName") == leagueName &&
                        cards.Length == 3 && next.IsInteractable(),
                        $"{nation} must display the original name and league cards for its {game} division.");
                    var palette = (Color[])ReadRegionalCup(selector, "badgePalette");
                    foreach (int value in new[] { 1, 0 })
                    {
                        PlayerPrefs.SetInt(languageKey, value);
                        InvokeRegionalCup(selector, "Show", created, palette);
                        var option = created.LeagueOptions.Single(item => item.Id == leagueId);
                        string title = (string)ReadRegionalCup(selector, "SelectedLeagueName");
                        string rule = ((Text)ReadRegionalCup(selector, "description")).text;
                        Require(selector.SelectedLeagueId == leagueId && next.IsInteractable() &&
                            title == option.DisplayName && title == ((Text)ReadRegionalCup(selected, "title")).text &&
                            (value == 1 ? title.EndsWith(game.ToString()) && title.Contains("League") && rule.Contains("promotion") &&
                                cards.All(card => ((Text)ReadRegionalCup(card, "level")).text is "Easy" or "Normal" or "Difficult")
                                : title == leagueName && rule.Contains("春季赛")),
                            "Reopening league selection must refresh every card without changing the chosen division.");
                    }
                    next.onClick.Invoke();
                    var settingsPanel = host.GetComponentInChildren<LegacyOpeningSettingsView>();
                    var blocked = ReadRegionalCup(settingsPanel, "blocked");
                    var automatic = ReadRegionalCup(settingsPanel, "automatic");
                    InvokeRegionalCup(settingsPanel, "Select", automatic);
                    InvokeRegionalCup(settingsPanel, "Select", blocked);
                    var firstOption = ((Toggle[])ReadRegionalCup(blocked, "rows"))[0];
                    var firstAuto = ((Toggle[])ReadRegionalCup(automatic, "rows"))[0];
                    bool initial = firstOption.isOn, initialAuto = firstAuto.isOn;
                    firstOption.SetIsOnWithoutNotify(!initial);
                    InvokeRegionalCup(settingsPanel, "Select", automatic);
                    firstAuto.SetIsOnWithoutNotify(!initialAuto);
                    foreach (int value in new[] { 1, 0 })
                    {
                        PlayerPrefs.SetInt(languageKey, value);
                        InvokeRegionalCup(settingsPanel, "RefreshLanguage");
                        foreach (var page in new[] { blocked, automatic })
                        {
                            var rows = (Toggle[])ReadRegionalCup(page, "rows");
                            var entries = RegionalCupItems(ReadRegionalCup(page, "entries"));
                            Require(entries.Count(entry => (LegacyOpeningSettings.EmailType)ReadRegionalCup(entry, "type") ==
                                LegacyOpeningSettings.EmailType.CupSecretaryEnd) == (page == automatic ? 1 : 0),
                                "Claiming cup rewards belongs only on the automatic confirmation tab.");
                            Require(entries.Count(entry => (LegacyOpeningSettings.EmailType)ReadRegionalCup(entry, "type") ==
                                LegacyOpeningSettings.EmailType.ClubEndorsementResult) == (page == automatic ? 1 : 0),
                                "Collecting endorsement payments belongs only on the automatic confirmation tab.");
                            Require(rows.Length == entries.Length && rows.Length > 0 && rows.Select((row, i) =>
                            {
                                string text = row.GetComponentInChildren<Text>(true).text;
                                if ((LegacyOpeningSettings.EmailType)ReadRegionalCup(entries[i], "type") ==
                                    LegacyOpeningSettings.EmailType.CupSecretaryEnd)
                                    return text == (value == 1 ? "Claim cup rewards on open" : "打开邮件时领取杯赛奖励");
                                if ((LegacyOpeningSettings.EmailType)ReadRegionalCup(entries[i], "type") ==
                                    LegacyOpeningSettings.EmailType.ClubEndorsementResult)
                                    return text == (value == 1 ? "Claim plan payouts on open" : "打开邮件时领取投资代言款");
                                return value == 1 ? !string.IsNullOrWhiteSpace(text) && !text.Any(c => c >= '一' && c <= '鿿') :
                                    text == (string)ReadRegionalCup(entries[i], "label");
                            }).All(valid => valid), "Both mail settings pages must restore their own authored labels.");
                        }
                        InvokeRegionalCup(settingsPanel, "Select", blocked);
                        InvokeRegionalCup(settingsPanel, "Select", automatic);
                        Require(firstOption.isOn != initial && firstAuto.isOn != initialAuto,
                            "Changing language and reopening both tabs must preserve both unconfirmed mail choices.");
                    }
                    firstOption.SetIsOnWithoutNotify(initial);
                    firstAuto.SetIsOnWithoutNotify(initialAuto);
                    InvokeRegionalCup(settingsPanel, "Select", blocked);
                    ((Button)ReadRegionalCup(settingsPanel, "confirm")).onClick.Invoke();
                    var roster = host.GetComponentInChildren<LegacyTeamInitView>();
                    ((Button)ReadRegionalCup(roster, "start")).onClick.Invoke();
                    var home = host.GetComponentInChildren<LegacyOpeningHomeView>();
                    Require(home != null && created.Stage == LegacyOpeningLeague.OpeningStage.Confirmed && created.StartingLeagueId == leagueId &&
                        created.GetEnrolledLeagueId(created.OpeningDate) == leagueId,
                        $"The original roster confirmation must open the {nation} club home.");
                    if (game == LegacyOpeningConfig.Game.MOBA)
                    {
                        InvokeRegionalCup(home, "OpenRoster");
                        var profile = ReadRegionalCup(ReadRegionalCup(home, "roster"), "playerDetail");
                        Require(((TMP_Text)ReadRegionalCup(profile, "leagueName")).text == abbreviation,
                            $"{nation} club personnel must display its current league abbreviation.");
                        InvokeRegionalCup(home, "CloseRosterFromBack");
                        InvokeRegionalCup(home, "OpenEmail");
                        var (mailName, logo) = ((string, Sprite))InvokeRegionalCup(ReadRegionalCup(home, "mailbox"),
                            "LeagueResultCompetition", leagueId);
                        Require(mailName == leagueName && logo != null, $"{nation} league results mail must resolve the original name and logo.");
                    }
                    Click("Open Club Pause Menu");
                    Click("Return to Career Menu");
                    yield return null;
                    Click("Enter Career Game");
                    Click("Open Career Manager Mode");
                    Click("Continue Latest Career");
                    deadline = Time.realtimeSinceStartup + 60f;
                    while (Loading() && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    var loaded = (LegacyOpeningLeague)ReadRegionalCup(host, "league");
                    Require(!Loading() && host.GetComponentInChildren<LegacyOpeningHomeView>() != null &&
                        loaded.PlayerClub.Nation == nation && loaded.PlayerClub.Region == region && loaded.StartingLeagueId == leagueId &&
                        loaded.GetEnrolledLeagueId(loaded.OpeningDate) == leagueId,
                        $"Continue expected {nation}/{region}/{leagueId}, got {loaded?.PlayerClub.Nation}/" +
                        $"{loaded?.PlayerClub.Region}/{loaded?.StartingLeagueId}, loading {Loading()}, " +
                        $"home {host.GetComponentInChildren<LegacyOpeningHomeView>() != null}.");
                    Click("Open Club Pause Menu");
                    Click("Return to Career Menu");
                    yield return null;
                    Click("Enter Career Game");
                    Click("Open Career Manager Mode");
                }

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
                PlayerPrefs.SetInt(languageKey, 1);
                Click("Open Player Career Slots");
                Require(host.GetComponentsInChildren<Text>().Any(label => label.text == "Select a save") &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text == "Pilot") &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text == "Sat") &&
                    host.GetComponentsInChildren<Text>().Any(label => label.text == "Evening"),
                    "Story cards must retain the nickname and localize the saved weekday.");
                Click("Confirm Player Career Title Load");
                Require(!Loading(), "The original story save card must show confirmation before leaving the title.");
                Click("Load Selected Player Career");
                Require(Loading(), "Confirming an original story save card must show the authored loading screen.");
                deadline = Time.realtimeSinceStartup + 12f;
                while (Loading() && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(!Loading() && (DateTime)ReadRegionalCup(ReadRegionalCup(ReadRegionalCup(host, "playerCareer"), "career"), "Date") ==
                    new DateTime(2017, 4, 8) && host.GetComponentsInChildren<Text>().Any(label =>
                    label.name == "Player Career Line" &&
                        (label.text.Contains("明天准时") || label.text.Contains("training room"))) &&
                    File.ReadAllText(storySlot) == storyCheckpoint, "Story loading must restore the selected checkpoint without overwriting it.");
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(languageKey, previousLanguage);
                else
                    PlayerPrefs.DeleteKey(languageKey);
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }

        private static string ChooseFrontendCountry(LegacyCreateClubForm form, string code)
        {
            var config = ReadRegionalCup(form, "config");
            var allNations = RegionalCupItems(ReadRegionalCup(config, "Nations"));
            var target = allNations.Single(nation => (string)ReadRegionalCup(nation, "Code") == code);
            string continent = (string)ReadRegionalCup(target, "Continent");
            var continents = (string[])ReadRegionalCup(config, "Continents");
            var continentMenu = (Dropdown)ReadRegionalCup(form, "_Continent");
            var nationMenu = (Dropdown)ReadRegionalCup(form, "_Nation");
            var regionMenu = (Dropdown)ReadRegionalCup(form, "_Region");
            continentMenu.value = Array.IndexOf(continents, continent);
            var visibleNations = RegionalCupItems(ReadRegionalCup(form, "nations")).ToArray();
            nationMenu.value = Array.FindIndex(visibleNations, nation => (string)ReadRegionalCup(nation, "Code") == code);
            Require(nationMenu.options.Select(option => option.text).SequenceEqual(visibleNations.Select(entry =>
                (string)InvokeRegionalCup(config, "DisplayNation", ReadRegionalCup(entry, "Code"), ReadRegionalCup(entry, "Name")))),
                "Localized country labels must stay in the selected continent's original code order.");
            var keys = (string[])ReadRegionalCup(target, "Regions");
            Require(regionMenu.options.Select(option => option.text)
                .SequenceEqual(keys.Select(key => LegacyRegionLabels.Display(code, key))),
                $"Region labels for {code} must remain in the same order as the keys written to the save.");
            regionMenu.value = Math.Min(2, regionMenu.options.Count - 1);
            return keys[regionMenu.value];
        }
    }
}
