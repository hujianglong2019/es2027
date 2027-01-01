using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyManagerTutorialValidation
    {
        private const string Running = "ESportsClub.ValidateManagerTutorial";
        private static IEnumerator check;

        static LegacyManagerTutorialValidation() => EditorApplication.playModeStateChanged += Changed;

        public static void Run() => StartValidation(1);
        public static void RunTeamEdits() => StartValidation(3);

        private static void StartValidation(int scope)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetInt(Running, scope);
            EditorApplication.isPlaying = true;
        }

        private static void Changed(PlayModeStateChange state)
        {
            if (SessionState.GetInt(Running, 0) == 0)
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                check = Verify();
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                int result = SessionState.GetInt(Running, 1);
                SessionState.EraseInt(Running);
                if (Application.isBatchMode)
                    EditorApplication.Exit(result == 2 ? 0 : 1);
            }
        }

        private static void Step()
        {
            try
            {
                if (check.MoveNext())
                    return;
                SessionState.SetInt(Running, 2);
            }
            catch (Exception failure)
            {
                Debug.LogException(failure);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Verify()
        {
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            try
            {
                PlayerPrefs.SetInt(key, 0);
                var sequence = SessionState.GetInt(Running, 0) == 3 ? VerifyTeamEdits(key) : VerifyGuides(key);
                while (sequence.MoveNext())
                    yield return sequence.Current;
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
            }
        }

        private static void VerifyRegionLabels(LegacyOpeningLeague league, bool english)
        {
            var config = league.GetType().GetProperty("IdentityEditConfig", Flags).GetValue(league);
            var nations = ((IEnumerable)config.GetType().GetField("Nations", Flags).GetValue(config)).Cast<object>().ToArray();
            int total = 0;
            foreach (var nation in nations)
            {
                string code = (string)nation.GetType().GetField("Code", Flags).GetValue(nation);
                var regions = (string[])nation.GetType().GetField("Regions", Flags).GetValue(nation);
                Require(regions.Distinct().Count() == regions.Length, "Region dropdowns must not repeat raw values.");
                foreach (string region in regions)
                {
                    string label = LegacyRegionLabels.Display(code, region);
                    Require(!string.IsNullOrWhiteSpace(label) && Regex.IsMatch(label, @"[\u4e00-\u9fff]") != english,
                        $"Missing regional display name for {code}/{region}.");
                    total++;
                }
            }
            Require(nations.Length == 58 && total == 1479 &&
                LegacyRegionLabels.Display("CHN", " Chongqing ") == (english ? "Chongqing" : "重庆") &&
                LegacyRegionLabels.Display("ESP", "Bacelona") == (english ? "Barcelona" : "巴塞罗那") &&
                LegacyRegionLabels.Display("ARG", "Río Negro") == (english ? "Río Negro" : "里奥内格罗") &&
                LegacyRegionLabels.Display("URU", "Río Negro") == (english ? "Río Negro" : "内格罗河") &&
                LegacyRegionLabels.Display("CHN", "Legacy region") == "Legacy region",
                "Region names must follow language and nation without rewriting unknown save keys.");
        }

        private static IEnumerator VerifyTeamEdits(string languageKey)
        {
            var canvas = new GameObject("Team edit validation", typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var input = new GameObject("Edit input", typeof(EventSystem)).GetComponent<EventSystem>();
            foreach (var game in new[] { LegacyOpeningConfig.Game.MOBA, LegacyOpeningConfig.Game.FPS })
            {
                PlayerPrefs.SetInt(languageKey, game == LegacyOpeningConfig.Game.MOBA ? 0 : 1);
                var league = CreateLeague(game);
                VerifyRegionLabels(league, game == LegacyOpeningConfig.Game.FPS);
                var prefab = Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main");
                var home = Object.Instantiate(prefab, canvas.transform, false);
                home.Show(league);
                var original = league.PlayerClub;
                var rivals = league.Teams.Where(team => team.ClubId != int.MaxValue).ToArray();
                var team = league.Teams.Single(team => team.ClubId == int.MaxValue);
                var rival = rivals.First();
                var before = rival.Name;
                var clubName = game == LegacyOpeningConfig.Game.MOBA ? "云帆电竞" : "Blue Sky";
                const string rivalName = "Aurora";
                var funds = league.Balance;
                var members = team.Members.Select(member => member.Id).ToArray();
                Button Find(string name) => ButtonNamed(home.transform, name);
                void Press(string name) => Click(input, Find(name));
                InputField Field() => home.GetComponentsInChildren<InputField>().Single(item => item.name == "Team Name Input");
                yield return null;
                DismissWelcome(input, home);
                yield return null;
                Click(input, home.transform.Find("Team/Button").GetComponent<Button>());
                yield return null;
                Press("Edit Club Teams");
                yield return null;
                Require(Field().text == original.Name, "The editor opens at the current team.");
                Field().text = "Discard";
                Press("Choose Team Badge 1");
                yield return null;
                Press("Cancel Team Edits");
                yield return null;
                Require(original == league.PlayerClub && team.BadgeFigure == original.BadgeFigure,
                    "Cancel must leave the in-memory club and badge unchanged.");
                Press("Edit Club Teams");
                yield return null;
                Field().text = clubName;
                Press("Choose Team Badge 13");
                yield return null;
                int rivalIndex = Array.FindIndex(league.Teams.ToArray(), item => item.Id == rival.Id);
                Press("Edit Team Slot " + rivalIndex);
                yield return null;
                Require(Field().text == before, "The selected opponent needs a separate staged name.");
                Field().text = "tnnd";
                Press("Apply Team Edits");
                yield return null;
                Require(Field().isActiveAndEnabled && league.PlayerClub == original && rival.Name == before,
                    "An invalid rival name must leave the batch uncommitted.");
                Field().text = rivalName;
                Press("Choose Team Badge 2");
                yield return null;
                Press("Apply Team Edits");
                yield return null;
                Require(league.PlayerClub.Name == clubName && team.Name == clubName &&
                    league.PlayerClub.BadgeFigure == "13.png" && team.BadgeFigure == "13.png" &&
                    rival.Name == rivalName && rival.BadgeFigure == "2.png" &&
                    home.GetComponentsInChildren<Text>().Any(t => t.text == clubName),
                    "The editor must refresh both cards and the selected profile.");
                Press("Close Team Home");
                yield return null;
                var saved = Invoke(league, "CaptureCheckpoint", league.OpeningDate);
                string document = JsonUtility.ToJson(saved);
                var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(JsonUtility.FromJson(document, saved.GetType()), "Restore");
                var player = restored.League.Teams.Single(item => item.Id == team.Id);
                var opponent = restored.League.Teams.Single(item => item.Id == rival.Id);
                Require(player.Name == clubName && restored.League.PlayerClub.Name == clubName && player.BadgeFigure == "13.png" &&
                    opponent.ClubId == rival.ClubId && opponent.Name == rivalName && opponent.BadgeFigure == "2.png" &&
                    player.Members.Select(member => member.Id).SequenceEqual(members) && restored.League.Balance == funds,
                    "A checkpoint must retain the two club identities without moving players or money.");
                home.Show(restored.League);
                yield return null;
                DismissWelcome(input, home);
                yield return null;
                Click(input, home.transform.Find("Team/Button").GetComponent<Button>());
                yield return null;
                Press("Edit Club Teams");
                yield return null;
                Require(Field().text == clubName && Find("Choose Team Badge 13").transform.Find("select").gameObject.activeInHierarchy,
                    "Reopening must select the restored badge and name.");
                Press("Cancel Team Edits");
                Object.Destroy(home.gameObject);
                yield return null;
            }
            Debug.Log("Original team editor passed: MOBA and FPS, staged badge and name, cancel, validation, apply and reload.");
        }

        private static IEnumerator VerifyGuides(string languageKey)
        {
            var canvas = new GameObject("Tutorial Validation Canvas", typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var input = new GameObject("Tutorial Validation Input", typeof(EventSystem)).GetComponent<EventSystem>();
            var prefab = Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main");
            PlayerPrefs.SetInt(languageKey, 1);
            var englishLeague = CreateLeague();
            Invoke(englishLeague.GetType().GetProperty("ManagerTutorial", Flags).GetValue(englishLeague), "SetEnabled", true);
            var englishHome = Object.Instantiate(prefab, canvas.transform, false);
            englishHome.Show(englishLeague);
            yield return null;
            var englishGuide = englishHome.transform.Find("Manager Home Tutorial");
            bool HasText(Transform guide, string text) => guide.GetComponentsInChildren<Text>().Any(label => label.text.Contains(text));
            Require(HasText(englishGuide, "first day") && HasText(englishGuide, "Press any key to continue"),
                "The secretary introduction and navigation hint must both open in English.");
            for (int page = 0; page < 2; page++)
            {
                Click(input, ButtonNamed(englishGuide, "Manager Tutorial Advance"));
                yield return null;
            }
            Require(HasText(englishGuide, "club badge") && HasText(englishGuide, "Click the highlighted area"),
                "The first interactive step must explain the club badge in English.");
            Click(input, ButtonNamed(englishGuide, "Manager Tutorial Highlight"));
            yield return null;
            var englishRoster = englishHome.transform.Find("Club Team Home");
            Require(HasText(englishRoster.Find("Manager Roster Tutorial"), "manage your players"),
                "The roster must continue in the language of the home tutorial.");
            Object.Destroy(englishHome.gameObject);
            yield return null;
            PlayerPrefs.SetInt(languageKey, 0);
            var league = CreateLeague();
            var guide = league.GetType().GetProperty("ManagerTutorial", Flags).GetValue(league);
            Invoke(guide, "SetEnabled", true);
            var home = Object.Instantiate(prefab, canvas.transform, false);
            home.Show(league);
            yield return null;
            var tutorial = home.transform.Find("Manager Home Tutorial");
            var intro = tutorial.GetComponentsInChildren<Text>().Single(label => label.name == "Text_content");
            Require(intro.text.Contains("第一天") && tutorial.GetComponentsInChildren<Image>().Any(
                graphic => graphic.sprite != null && graphic.sprite.name == "secretary_1_halflength"),
                "The opening must show the original secretary art and first dialogue.");
            Click(input, ButtonNamed(tutorial, "Manager Tutorial Advance"));
            yield return null;
            Require(tutorial.GetComponentsInChildren<Text>().Any(text => text.text.Contains("战队的基本情况")),
                "The second original dialogue did not follow the first.");
            Click(input, ButtonNamed(tutorial, "Manager Tutorial Advance"));
            yield return null;
            Require(tutorial.GetComponentsInChildren<Text>().Any(text => text.text.Contains("点击俱乐部图标")),
                "The original team button spotlight was not reached.");
            Click(input, ButtonNamed(tutorial, "Manager Tutorial Highlight"));
            yield return null;
            var teamPage = home.transform.Find("Club Team Home");
            Require(teamPage.gameObject.activeInHierarchy && teamPage.Find("UITeam/Home") != null &&
                home.GetComponentInChildren<LegacyTeamInitView>() == null && tutorial.GetComponent<CanvasGroup>().alpha == 0,
                "The tutorial club badge must open the real roster and yield input to it.");
            var rosterGuide = teamPage.Find("Manager Roster Tutorial");
            Require(rosterGuide.GetComponentsInChildren<Text>().Any(text => text.text.Contains("战队和选手的基本信息")),
                "The original team tutorial must begin only after entering the actual roster.");
            Click(input, ButtonNamed(rosterGuide, "Manager Tutorial Advance"));
            yield return null;
            Click(input, ButtonNamed(rosterGuide, "Manager Tutorial Highlight"));
            yield return null;
            var roster = home.GetComponentsInChildren<LegacyTeamInitView>().Single();
            var sidebar = roster.transform.Find("Team Member Profile");
            Require(sidebar != null && sidebar.gameObject.activeInHierarchy &&
                sidebar.Find("Detail/Member/Scroll View").gameObject.activeInHierarchy &&
                teamPage.gameObject.activeInHierarchy && !roster.transform.Find("Buttons").gameObject.activeInHierarchy &&
                !roster.transform.Find("Bg (1)").gameObject.activeInHierarchy,
                "The original member sheet must keep the team visible without any setup buttons.");
            var profileGuide = roster.transform.Find("Manager Player Tutorial");
            Require(profileGuide.GetComponentsInChildren<Text>().Any(text => text.text.Contains("合同状态")),
                "The highlighted player must open the real profile and start its distinct tutorial.");
            var profile = roster.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            var ability = (Button)typeof(LegacyOpeningPlayerDetail).GetField("abilityTab", Flags).GetValue(profile);
            Require(ability.interactable, "The profile tutorial must start on the real overview tab.");
            Click(input, ButtonNamed(profileGuide, "Manager Tutorial Advance"));
            yield return null;
            Click(input, ButtonNamed(profileGuide, "Manager Tutorial Highlight"));
            yield return null;
            Require(!ability.interactable && profileGuide.GetComponentsInChildren<Text>().Any(text => text.text.Contains("5条基本属性")),
                "The highlighted button must open the genuine player ability tab.");
            for (int page = 0; page < 2; page++)
            {
                Click(input, ButtonNamed(profileGuide, "Manager Tutorial Advance"));
                yield return null;
            }
            Require(profileGuide == null && tutorial.GetComponent<CanvasGroup>().alpha == 0,
                "Completing the nested tutorial leaves the roster open and the home tutorial suspended.");
            var back = (Button)typeof(LegacyTeamInitView).GetField("back", Flags).GetValue(roster);
            var more = profile.GetComponentInChildren<LegacyOpeningHeroPool>().transform.Find("DetailBtn").GetComponent<Button>();
            var details = profile.GetComponentInParent<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            details.verticalNormalizedPosition = 0;
            yield return null;
            Click(input, more);
            yield return null;
            var pool = roster.GetComponentInChildren<LegacyOpeningMobaPickSelector>();
            Require(pool != null && !pool.transform.Find("Select").gameObject.activeSelf && !back.IsInteractable() &&
                (int)pool.GetType().GetField("memberId", Flags).GetValue(pool) ==
                    league.Teams.Single(team => team.ClubId == int.MaxValue).Members[0].Id,
                "The team profile must inspect only the selected player's heroes without adjusting tactics.");
            Click(input, (Button)pool.GetType().GetField("close", Flags).GetValue(pool));
            yield return null;
            Require(!pool.gameObject.activeSelf && back.IsInteractable() && !ability.interactable,
                "Leaving the full hero pool restores the same abilities tab.");
            Click(input, back);
            yield return null;
            Require(teamPage.gameObject.activeInHierarchy && tutorial.GetComponent<CanvasGroup>().alpha == 0 &&
                teamPage.Find("Manager Roster Tutorial") == null, "Back returns to the team page without replaying the guide.");
            Click(input, ButtonNamed(teamPage, "Close Team Home"));
            yield return null;
            yield return null;
            Require(tutorial.GetComponentsInChildren<Text>().Any(label => label.text.Contains("成为电竞王者")),
                "Closing the real roster must return to the home tutorial.");
            for (int page = 0; page < 4; page++)
            {
                Click(input, ButtonNamed(tutorial, "Manager Tutorial Advance"));
                yield return null;
            }
            Require(tutorial == null || !tutorial.gameObject.activeSelf, "The last home page must restore normal play.");

            var date = (Button)typeof(LegacyOpeningHomeView).GetField("dateButton", Flags).GetValue(home);
            Click(input, date);
            yield return null;
            var schedule = home.transform.Find("Club Schedule");
            var calendar = schedule.Find("Manager Calendar Tutorial");
            Require(calendar.GetComponentsInChildren<Text>().Any(label => label.text.Contains("转会期")),
                "First opening of the real date panel must show the calendar tutorial.");
            for (int page = 0; page < 2; page++)
            {
                Click(input, ButtonNamed(calendar, "Manager Tutorial Advance"));
                yield return null;
            }
            Click(input, ButtonNamed(calendar, "Manager Tutorial Highlight"));
            Require(!schedule.gameObject.activeSelf, "The final highlighted control must close the real schedule.");
            yield return null;
            Click(input, date);
            Require(schedule.gameObject.activeSelf && schedule.Find("Manager Calendar Tutorial") == null,
                "Completed calendar tutorial must not appear on a second visit.");

            var saved = Invoke(league, "CaptureCheckpoint", league.OpeningDate);
            string json = JsonUtility.ToJson(saved);
            Require(json.Contains("\"managerTutorial\":{\"enabled\":true,\"home\":true,\"calendar\":true,\"roster\":true,\"player\":true,\"sponsor\":false"),
                "The actual manager checkpoint must carry approval and all four completion flags.");
            VerifyReopen(json, saved.GetType(), false);
            VerifyReopen(json.Replace(",\"roster\":true,\"player\":true", string.Empty), saved.GetType(), false);
            VerifyReopen(Regex.Replace(json, ",\"managerTutorial\":\\{[^}]+\\}", ""), saved.GetType(), false);
            VerifyReopen(json.Replace("\"home\":true", "\"home\":false"), saved.GetType(), true);
            VerifyReopen(json.Replace("\"home\":true", "\"home\":false").Replace("\"enabled\":true", "\"enabled\":false"), saved.GetType(), false);

            yield return null;
            Click(input, ButtonNamed(schedule, "Close Schedule"));
            yield return null;
            var nextDay = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Flags).GetValue(home);
            Click(input, nextDay);
            Transform sponsorGuide = null;
            float deadline = Time.realtimeSinceStartup + 5;
            while (sponsorGuide == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                sponsorGuide = home.transform.Find("Manager Sponsor Tutorial");
            }
            DateTime sponsorDay = (DateTime)typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Flags).GetValue(home);
            Require(sponsorDay == league.OpeningDate.AddDays(1) && sponsorGuide != null &&
                sponsorGuide.GetComponentsInChildren<Text>().Any(label => label.text.Contains("新的赞助合同")),
                "Only the opening day's actual progression to the next day's pending league offer must start its tutorial.");
            long funds = league.Balance;
            for (int page = 0; page < 6; page++)
            {
                Click(input, ButtonNamed(sponsorGuide, "Manager Tutorial Advance"));
                yield return null;
            }
            Require(league.Balance == funds, "Reading guidance must not sign any offer or award money.");
            Click(input, ButtonNamed(sponsorGuide, "Manager Tutorial Highlight"));
            yield return null;
            calendar = schedule.Find("Manager Calendar Tutorial");
            Require(schedule.gameObject.activeSelf && calendar != null && sponsorGuide.GetComponent<CanvasGroup>().alpha == 0,
                "The actual calendar opens and reruns its own guide from the initial offer context.");
            for (int page = 0; page < 2; page++)
            {
                Click(input, ButtonNamed(calendar, "Manager Tutorial Advance"));
                yield return null;
            }
            Click(input, ButtonNamed(calendar, "Manager Tutorial Highlight"));
            yield return null;
            yield return null;
            Click(input, ButtonNamed(sponsorGuide, "Manager Tutorial Advance"));
            yield return null;
            Require(JsonUtility.ToJson(Invoke(league, "CaptureCheckpoint", sponsorDay)).Contains("\"sponsor\":true"),
                "The initial offer's guide must persist after closing the real calendar and finishing.");
            var inbox = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(nav => nav.name == "email");
            Click(input, inbox.GetComponentInChildren<Button>());
            yield return null;
            var mail = home.GetComponentInChildren<LegacyOpeningMailbox>();
            Require(home.transform.Find("Manager Sponsor Tutorial") == null && mail != null && league.Balance == funds,
                "Opening the same still-pending offer must remain available without repeating the guide.");
            var sponsorRow = mail.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(group => group.name == "League Sponsor Mail Row");
            var rowButton = (Button)typeof(LegacyOpeningMailGroup).GetField("row", Flags).GetValue(sponsorRow);
            Click(input, rowButton);
            yield return null;
            var offer = mail.GetComponentsInChildren<Button>()
                .Last(button => button.name.StartsWith("Sign Sponsor Mail Offer ", StringComparison.Ordinal));
            Click(input, offer);
            yield return null;
            Click(input, ButtonNamed(mail.transform, "Confirm League Sponsor Mail"));
            yield return null;
            Require(league.Balance > funds, "Actual contract selection and confirmation must still settle the opening sponsor.");
            home.gameObject.SetActive(false);
            var scoutLeague = CreateLeague();
            var scoutGuide = scoutLeague.GetType().GetProperty("ManagerTutorial", Flags).GetValue(scoutLeague);
            Invoke(scoutGuide, "SetEnabled", true);
            var sequence = scoutGuide.GetType().GetNestedType("Sequence", BindingFlags.NonPublic);
            foreach (string completed in new[] { "Home", "Roster", "Player", "Sponsor" })
                Invoke(scoutGuide, "Finish", Enum.Parse(sequence, completed));
            var scoutHome = Object.Instantiate(prefab, canvas.transform, false);
            scoutHome.Show(scoutLeague);
            var welcome = scoutHome.GetComponentInChildren<LegacyOpeningMailbox>();
            ((Button)typeof(LegacyOpeningMailbox).GetField("close", Flags).GetValue(welcome)).onClick.Invoke();
            yield return null;
            var staff = VerifyStaffGuidance(input, scoutHome, scoutLeague);
            while (staff.MoveNext())
                yield return staff.Current;
            var staffRestore = VerifyStaffCheckpoints(input, prefab, canvas.transform, scoutLeague);
            while (staffRestore.MoveNext())
                yield return staffRestore.Current;
            var scoutNextDay = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Flags).GetValue(scoutHome);
            var scouting = VerifyScouting(input, scoutHome, scoutLeague, scoutNextDay);
            while (scouting.MoveNext())
                yield return scouting.Current;
            Object.DestroyImmediate(scoutHome.gameObject);
            var operations = VerifyOperations(input, prefab, canvas.transform);
            while (operations.MoveNext())
                yield return operations.Current;
            var fpsLeague = CreateLeague(LegacyOpeningConfig.Game.FPS);
            var fpsGuide = fpsLeague.GetType().GetProperty("ManagerTutorial", Flags).GetValue(fpsLeague);
            Invoke(fpsGuide, "SetEnabled", true);
            Invoke(fpsGuide, "Finish", Enum.Parse(sequence, "Home"));
            Invoke(fpsGuide, "Finish", Enum.Parse(sequence, "Roster"));
            Invoke(fpsGuide, "Finish", Enum.Parse(sequence, "Sponsor"));
            var fpsHome = Object.Instantiate(prefab, canvas.transform, false);
            fpsHome.Show(fpsLeague);
            yield return null;
            var fpsWelcome = fpsHome.GetComponentInChildren<LegacyOpeningMailbox>();
            Click(input, (Button)typeof(LegacyOpeningMailbox).GetField("close", Flags).GetValue(fpsWelcome));
            yield return null;
            staff = VerifyStaffGuidance(input, fpsHome, fpsLeague);
            while (staff.MoveNext())
                yield return staff.Current;
            var facility = VerifyFacilityGuide(input, fpsHome, fpsLeague);
            while (facility.MoveNext())
                yield return facility.Current;
            var fpsTraining = VerifyFpsTraining(input, fpsHome, fpsLeague, prefab);
            while (fpsTraining.MoveNext())
                yield return fpsTraining.Current;
            Debug.Log("Manager tutorial Play Mode passed: original welcome, roster, recruitment, facility, business, training and research, scouting, save and skip compatibility.");

            void VerifyReopen(string document, Type type, bool expectGuide)
            {
                var checkpoint = JsonUtility.FromJson(document, type);
                var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(checkpoint, "Restore");
                var reopened = Object.Instantiate(prefab, canvas.transform, false);
                reopened.Show(restored.League);
                Require((reopened.transform.Find("Manager Home Tutorial") != null) == expectGuide,
                    "Restored tutor completion or per-career approval was ignored.");
                if (expectGuide)
                {
                    Invoke(reopened, "ExitManagerTutorial");
                    Require(!reopened.transform.Find("Manager Home Tutorial").gameObject.activeSelf &&
                        JsonUtility.ToJson(Invoke(restored.League, "CaptureCheckpoint", restored.Day)).Contains("\"enabled\":false"),
                        "Exit tutorial must disable the active overlay and persist the choice in this career.");
                }
                Object.DestroyImmediate(reopened.gameObject);
            }
        }

        private static IEnumerator VerifyFpsTraining(EventSystem input, LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningHomeView prefab)
        {
            object Training(LegacyOpeningLeague state) => state.GetType().GetProperty("Training", Flags).GetValue(state);
            var opening = league.OpeningDate.AddDays(1);
            Invoke(league, "AdvanceManagementDay", opening);
            var showAt = home.GetType().GetMethod("Show", Flags, null, new[] { typeof(LegacyOpeningLeague), typeof(DateTime) }, null);
            showAt.Invoke(home, new object[] { league, opening });
            yield return null;
            DismissWelcome(input, home);
            yield return null;
            var training = Training(league);
            var plans = ((IEnumerable<LegacyOpeningCoachOptions.TrainingPlan>)training.GetType().GetProperty("Plans", Flags)
                .GetValue(training)).ToArray();
            var openingCoach = league.Coach.Value.Staff;
            Require(plans.Take(5).Select(plan => plan.Id).SequenceEqual(new[] { 20101, 20201, 20301, 20401, 20501 }) &&
                plans.All(plan => plan.Id >= 20000) &&
                plans.Select(plan => plan.Id).Distinct().Count() == plans.Length &&
                openingCoach.Skills.All(skill => plans.Any(plan => plan.Id == skill)),
                "FPS training must expose the five original base plans and the assigned coach's distinct additional plans.");

            Invoke(home, "OpenRoster");
            yield return null;
            var roster = home.GetComponentInChildren<LegacyTeamInitView>();
            var coachLabels = roster.GetComponentInChildren<LegacyOpeningStaffDetail>().GetComponentsInChildren<Text>();
            Require(new[] { "突击手训练能力", "辅助训练能力", "自由人训练能力", "指挥训练能力", "狙击手训练能力" }
                .All(name => coachLabels.Any(label => label.text == name)),
                "The FPS coach profile must show the five original positions in the training ability table.");
            Click(input, (Button)typeof(LegacyTeamInitView).GetField("back", Flags).GetValue(roster));
            yield return null;

            Click(input, Navigation(home, "business"));
            yield return null;
            Require(home.transform.Find("Business Sponsors/UIBusiness/UITeamSponser/Cup").gameObject.activeInHierarchy,
                "FPS must open the original combined sponsor page before league signing.");
            Click(input, ButtonNamed(home.transform, "Open League Sponsors"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Sign League Sponsor 0"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Confirm League Sponsor"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Close League Sponsors"));
            yield return null;

            var first = Player(league, 0);
            var selected = plans.Skip(5).Concat(plans.Take(5)).First(plan => plan.Days >= 3 &&
                plan.EnduranceCost <= first.Draft.Endurance && plan.ExperienceCost <= first.Experience);
            Click(input, Navigation(home, "training"));
            yield return null;
            foreach (string page in new[] { "实力是俱乐部", "各自的训练计划", "比赛经验和体力", "按选手查看近期训练结果" })
            {
                AdvancePage(input, home.transform.Find("Manager Training Tutorial"), page);
                yield return null;
            }
            Require(home.transform.Find("Manager Training Tutorial") == null &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Open MOBA Skill Research") &&
                Invoke(training, "GetActive", first.Id) == null,
                "FPS must stop after the report page without opening research or enrolling the player.");
            Click(input, ButtonNamed(home.transform, "Compare Training Plans"));
            yield return null;
            int planIndex = Array.IndexOf(plans, selected);
            for (int page = 0; page < planIndex / 7; page++)
            {
                Click(input, ButtonNamed(home.transform, "Next Training Plans"));
                yield return null;
            }
            Click(input, ButtonNamed(home.transform, $"Training Plan {planIndex % 7}"));
            Click(input, ButtonNamed(home.transform, "Compare Training Coaches"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Training Coach 0"));
            Click(input, ButtonNamed(home.transform, "Apply Training Coach"));
            yield return null;
            Require(Invoke(training, "GetActive", first.Id) == null &&
                Player(league, 0).Experience == first.Experience && Player(league, 0).Draft.Endurance == first.Draft.Endurance,
                "FPS coach comparison must not charge or start training.");
            Click(input, ButtonNamed(home.transform, "Start Player Training"));
            yield return null;
            var enrolled = Player(league, 0);
            Require(enrolled.Experience == first.Experience - selected.ExperienceCost &&
                enrolled.Draft.Endurance == first.Draft.Endurance - selected.EnduranceCost &&
                enrolled.Draft.Abilities.SequenceEqual(first.Draft.Abilities),
                "FPS courses must charge the configured resources once and preserve the opening abilities on signup.");
            Click(input, ButtonNamed(home.transform, "Close Club Training"));
            yield return null;

            var restored = Reload(league, opening);
            var restoredTraining = Training(restored);
            var course = Invoke(restoredTraining, "GetActive", first.Id);
            Require(course != null && (int)course.GetType().GetProperty("PlanId", Flags).GetValue(course) == selected.Id &&
                (int)course.GetType().GetProperty("CoachId", Flags).GetValue(course) == openingCoach.Id &&
                Player(restored, 0).Experience == enrolled.Experience,
                "FPS must restore the selected plan, instructor and paid resources before advancing the calendar.");
            var independent = CreateLeague(LegacyOpeningConfig.Game.FPS);
            Invoke(independent, "AdvanceManagementDay", opening);
            Require((bool)Invoke(Training(independent), "TryStart", first.Id, selected.Id, false, opening),
                "The original FPS plan must also be available for independent training.");
            var firstTrainingDay = opening.AddDays(1);
            Invoke(restored, "AdvanceManagementDay", firstTrainingDay);
            Invoke(independent, "AdvanceManagementDay", firstTrainingDay);
            Require(Player(restored, 0).Draft.Abilities[0] > Player(independent, 0).Draft.Abilities[0] &&
                Player(independent, 0).Draft.Abilities[0] > first.Draft.Abilities[0],
                "The original FPS primary position must confer a positive coach bonus during actual daily growth.");
            var fixture = restored.GetDuePlayerFixture(restored.FriendlyFixtures[0].Date, _ => false);
            Require(restored.GetFpsLineups(fixture).Player.Single(member => member.Id == first.Id).Draft.Abilities
                .SequenceEqual(Player(restored, 0).Draft.Abilities),
                "The next FPS fixture must use the updated abilities in its player lineup.");
            var completion = opening.AddDays(selected.Days);
            for (var day = firstTrainingDay.AddDays(1); day <= completion; day = day.AddDays(1))
                Invoke(restored, "AdvanceManagementDay", day);
            Require(Invoke(restoredTraining, "GetActive", first.Id) == null &&
                (bool)restoredTraining.GetType().GetProperty("HasPending", Flags).GetValue(restoredTraining),
                "A completed FPS course must release the coach and deliver the action-required report.");

            var final = Reload(restored, completion);
            showAt.Invoke(home, new object[] { final, completion });
            yield return null;
            string report = home.GetComponentsInChildren<Text>().Single(label => label.name == "Training Report Growth").text;
            Require(new[] { "枪法", "身法", "意识", "反应", "战术能力" }.All(label => report.Contains(label)),
                "The FPS completion mail must label each of the five real FPS abilities after reload.");
            Click(input, ButtonNamed(home.transform, "Acknowledge Training Report"));
            yield return null;
            var acknowledged = Reload(final, completion);
            var savedTraining = Training(acknowledged);
            Require(!(bool)savedTraining.GetType().GetProperty("HasPending", Flags).GetValue(savedTraining) &&
                Player(acknowledged, 0).Draft.Abilities.SequenceEqual(Player(restored, 0).Draft.Abilities),
                "FPS training acknowledgement and final growth must persist without another charge or settlement.");
            var parent = home.transform.parent;
            Object.DestroyImmediate(home.gameObject);
            home = Object.Instantiate(prefab, parent, false);
            showAt.Invoke(home, new object[] { acknowledged, completion });
            yield return null;
            DismissWelcome(input, home);
            yield return null;
            Click(input, Navigation(home, "training"));
            yield return null;
            Require(home.transform.Find("Manager Training Tutorial") == null &&
                home.transform.Find("Club Training").gameObject.activeInHierarchy,
                "The saved FPS training guide must stay completed after returning to training.");
            Click(input, ButtonNamed(home.transform, "Recent Training Results"));
            yield return null;
            var history = home.GetComponentsInChildren<RectTransform>()
                .Where(row => row.name.StartsWith("Completed Training Ability "))
                .Select(row => row.Find("name").GetComponent<Text>().text).ToArray();
            Require(history.Length == 5 && new[] { "枪法", "身法", "意识", "反应", "战术能力" }.All(label => history.Contains(label)),
                "The FPS player history must retain all five ability labels after mail confirmation and reload.");
            Click(input, ButtonNamed(home.transform, "Select Previous Training Plan"));
            yield return null;
            Require(Invoke(savedTraining, "GetActive", first.Id) == null &&
                Player(acknowledged, 0).Experience == Player(final, 0).Experience &&
                Player(acknowledged, 0).Draft.Endurance == Player(final, 0).Draft.Endurance,
                "Selecting a completed FPS plan only returns to the quote.");
            Click(input, ButtonNamed(home.transform, "Close Club Training"));
            yield return null;
            var players = (IEnumerable<LegacyOpeningLeague.LeagueMember>)acknowledged.GetType()
                .GetProperty("AllPlayerMembers", Flags).GetValue(acknowledged);
            foreach (var player in players.ToArray())
                Invoke(acknowledged, "RemoveRegisteredPlayer", player, completion);
            Click(input, Navigation(home, "training"));
            yield return null;
            Require(home.GetComponentsInChildren<Text>().Any(label => label.text == "当前没有可安排训练的选手") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Start Player Training"),
                "Training must handle an empty roster after players leave the club.");
            Object.DestroyImmediate(home.gameObject);
            Debug.Log("FPS training Play Mode passed: original plans, coach bonus, pointer actions, resource costs, report and reload.");

            LegacyOpeningLeague.LeagueMember Player(LegacyOpeningLeague state, int index) =>
                state.Teams.Single(team => team.ClubId == int.MaxValue).Members[index];

            LegacyOpeningLeague Reload(LegacyOpeningLeague state, DateTime date)
            {
                var save = Invoke(state, "CaptureCheckpoint", date);
                var (restoredLeague, _) = ((LegacyOpeningLeague, DateTime))Invoke(
                    JsonUtility.FromJson(JsonUtility.ToJson(save), save.GetType()), "Restore");
                return restoredLeague;
            }
        }

        private static IEnumerator VerifyOperations(EventSystem input, LegacyOpeningHomeView prefab, Transform parent)
        {
            var league = CreateLeague();
            var state = league.GetType().GetProperty("ManagerTutorial", Flags).GetValue(league);
            Invoke(state, "SetEnabled", true);
            Invoke(state, "Finish", Enum.Parse(state.GetType().GetNestedType("Sequence", BindingFlags.NonPublic), "Home"));
            // Sponsorship requests arrive on the first calendar step, not when Business opens.
            var delivery = league.OpeningDate.AddDays(1);
            Invoke(state, "Finish", Enum.Parse(state.GetType().GetNestedType("Sequence", BindingFlags.NonPublic), "Sponsor"));
            Invoke(league, "AdvanceManagementDay", delivery);
            var home = Object.Instantiate(prefab, parent, false);
            var showAt = home.GetType().GetMethod("Show", Flags, null, new[] { typeof(LegacyOpeningLeague), typeof(DateTime) }, null);
            showAt.Invoke(home, new object[] { league, delivery });
            yield return null;
            DismissWelcome(input, home);
            yield return null;

            var facility = VerifyFacilityGuide(input, home, league);
            while (facility.MoveNext())
                yield return facility.Current;
            Click(input, Navigation(home, "business"));
            yield return null;
            Require(home.transform.Find("Manager Business Tutorial") == null,
                "The business introduction must wait for a league sponsorship contract.");
            Click(input, ButtonNamed(home.transform, "Open League Sponsors"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Sign League Sponsor 0"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Confirm League Sponsor"));
            yield return null;
            long funds = league.Balance;
            Click(input, ButtonNamed(home.transform, "Open Cup Sponsors"));
            yield return null;
            var businessPages = new[] { "主要收入渠道", "联赛赞助和杯赛赞助", "比较新报价", "可用次数有限",
                "代言和投资", "解锁方案", "处理好和各方的关系", "态度会给", "宣传计划" };
            for (int i = 0; i < businessPages.Length; i++)
            {
                var tutorial = home.transform.Find("Manager Business Tutorial");
                if (i == 4)
                    Require(home.transform.Find("Original Business Endorsements").gameObject.activeInHierarchy,
                        "The original business switch must open the live endorsement panel.");
                if (i == 6)
                    Require(home.transform.Find("Original Business Publicity").gameObject.activeInHierarchy,
                        "The original business switch must open the live publicity panel.");
                AdvancePage(input, tutorial, businessPages[i]);
                yield return null;
            }
            Require(home.transform.Find("Manager Business Tutorial") == null && league.Balance == funds,
                "Reviewing business controls must not sign a cup sponsor, start a project, or spend money.");
            Click(input, ButtonNamed(home.transform, "Set Publicity Plan"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Cancel Publicity Plan"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Close Business Publicity"));
            yield return null;

            Click(input, Navigation(home, "training"));
            yield return null;
            var trainingPages = new[] { "实力是俱乐部", "各自的训练计划", "比赛经验和体力", "按选手查看近期训练结果",
                "英雄的熟练度", "最高技巧等级", "越高的等级", "研发新的英雄技巧" };
            for (int i = 0; i < trainingPages.Length; i++)
            {
                var tutorial = home.transform.Find("Manager Training Tutorial");
                if (i == 4)
                    Require(home.transform.Find("Club MOBA Skill Research").gameObject.activeInHierarchy,
                        "The training introduction must switch to the actual MOBA research form.");
                AdvancePage(input, tutorial, trainingPages[i]);
                yield return null;
            }
            Require(home.transform.Find("Manager Training Tutorial") == null && league.Balance == funds,
                "The training introduction must leave research available without spending money.");
            Click(input, ButtonNamed(home.transform, "Close MOBA Research"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Open Training Reports"));
            yield return null;
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            Require(mailbox != null && ((Dropdown)typeof(LegacyOpeningMailbox).GetField("category", Flags).GetValue(mailbox)).value == 2,
                "Training reports must use the real team mailbox category.");

            var save = Invoke(league, "CaptureCheckpoint", delivery);
            var json = JsonUtility.ToJson(save);
            Require(json.Contains("\"facility\":true,\"business\":true,\"training\":true"),
                "Facility, business and training must preserve separate completion flags.");
            var (resumed, savedDay) = ((LegacyOpeningLeague, DateTime))Invoke(JsonUtility.FromJson(json, save.GetType()), "Restore");
            Object.DestroyImmediate(home.gameObject);
            home = Object.Instantiate(prefab, parent, false);
            Require(savedDay == delivery, "Persist the original first sponsorship day.");
            showAt.Invoke(home, new object[] { resumed, savedDay });
            yield return null;
            DismissWelcome(input, home);
            yield return null;
            foreach (var (nav, overlay, close) in new[]
            {
                ("construction", "Manager Facility Tutorial", "Close Facility"),
                ("business", "Manager Business Tutorial", "Close Business"),
                ("training", "Manager Training Tutorial", "Close Club Training")
            })
            {
                Click(input, Navigation(home, nav));
                yield return null;
                Require(home.transform.Find(overlay) == null, $"Loading a completed career must not restart {overlay}.");
                Click(input, ButtonNamed(home.transform, close));
                yield return null;
            }
            Object.DestroyImmediate(home.gameObject);
            Debug.Log("Manager operations tutorials validated: facility in MOBA, business sponsor gate and panel changes, training research and reports, and completed checkpoint reload.");
        }

        private static IEnumerator VerifyFacilityGuide(EventSystem input, LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            long funds = league.Balance;
            Click(input, Navigation(home, "construction"));
            yield return null;
            foreach (string text in new[] { "设施水平", "俱乐部建设功能", "升级或新建", "不同的设施", "日常维护" })
            {
                AdvancePage(input, home.transform.Find("Manager Facility Tutorial"), text);
                yield return null;
            }
            Require(home.transform.Find("Manager Facility Tutorial") == null && league.Balance == funds,
                "Reviewing the construction introduction must not place an order.");
            var facility = home.transform.Find("Facility Management");
            Click(input, ButtonNamed(facility, "Room BedRoom"));
            yield return null;
            Click(input, ButtonNamed(facility, "BtnBuild"));
            yield return null;
            Require(ButtonNamed(facility, "Confirm Construction").IsInteractable() && league.Balance == funds,
                "The live construction row must show its quote and wait for confirmation.");
            Click(input, ButtonNamed(facility, "Cancel Construction Quote"));
            yield return null;
            Click(input, ButtonNamed(facility, "Close Facility"));
            yield return null;
        }

        private static void DismissWelcome(EventSystem input, LegacyOpeningHomeView home)
        {
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            if (mailbox == null)
                return;
            Click(input, (Button)typeof(LegacyOpeningMailbox).GetField("close", Flags).GetValue(mailbox));
            Require(!mailbox.gameObject.activeSelf, "The original close button must dismiss the visible mailbox.");
        }

        private static void AdvancePage(EventSystem input, Transform tutorial, string text)
        {
            Require(tutorial != null && tutorial.GetComponentsInChildren<Text>().Any(label => label.text.Contains(text)),
                $"The original tutorial must show the page containing '{text}'.");
            Click(input, ButtonNamed(tutorial, "Manager Tutorial Advance"));
        }

        private static IEnumerator VerifyStaffGuidance(EventSystem input, LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            long funds = league.Balance;
            Click(input, Navigation(home, "staff"));
            yield return null;
            var center = home.transform.Find("Staff Center Layer");
            var guide = center.Find("Manager Staff Tutorial");
            var panel = center.Find("Original Staff Center/List");
            Require(guide != null && panel.gameObject.activeInHierarchy && home.GetComponentInChildren<LegacyTeamInitView>() == null,
                "The first staff navigation must brief the manager on the real staff center.");
            var pages = new (string Text, RectTransform Target)[]
            {
                ("专业的职员队伍", null),
                ("如何招聘教练和分析师", null),
                ("特训计划和团建活动", (RectTransform)panel.Find("Coach")),
                ("发布招聘信息", (RectTransform)panel.Find("Coach/Open Coach Recruitment")),
                ("潜在的选手", (RectTransform)panel.Find("Observer")),
                ("发布招聘信息", (RectTransform)panel.Find("Observer/Open City Observer Recruitment"))
            };
            foreach (var (text, target) in pages)
            {
                Require(guide.GetComponentsInChildren<Text>().Any(label => label.text.Contains(text)),
                    $"The staff briefing must show its original page containing '{text}'.");
                var advance = ButtonNamed(guide, "Manager Tutorial Advance");
                if (target != null)
                {
                    var highlight = (RectTransform)advance.transform;
                    Require(Vector3.Distance(highlight.TransformPoint(highlight.rect.center),
                        target.TransformPoint(target.rect.center)) < 1f, "The tutorial must highlight the live staff center control.");
                }
                Click(input, advance);
                yield return null;
            }
            Require(center.Find("Manager Staff Tutorial") == null && center.Find("Original Staff Recruitment") == null &&
                league.Balance == funds,
                "Completing the briefing must leave the staff center open without opening or paying for recruitment.");

            foreach (var (nav, method, submit, caption) in new[]
            {
                ("Open Coach Recruitment", "Select City Coach Recruitment", "Post Coach Recruitment", "招聘教练"),
                ("Open City Observer Recruitment", "Select City Observer Recruitment", "Post City Observer Recruitment", "招聘分析师")
            })
            {
                Click(input, ButtonNamed(center, nav));
                yield return null;
                Click(input, ButtonNamed(center, method));
                yield return null;
                Click(input, ButtonNamed(center, submit));
                yield return null;
                var expense = center.Find("Staff Recruitment Expense");
                Require(expense.gameObject.activeInHierarchy && expense.GetComponentsInChildren<Text>().Any(label => label.text == caption) &&
                    league.Balance == funds, "The actual recruitment form must ask for confirmation with the selected role's expense.");
                Click(input, ButtonNamed(expense, "Cancel Staff Recruitment Expense"));
                yield return null;
                Click(input, ButtonNamed(center, "Cancel Staff Recruitment"));
                yield return null;
            }
            Click(input, ButtonNamed(center, "Close Staff Center"));
            yield return null;
        }

        private static IEnumerator VerifyStaffCheckpoints(EventSystem input, LegacyOpeningHomeView prefab, Transform parent,
            LegacyOpeningLeague league)
        {
            var saved = Invoke(league, "CaptureCheckpoint", league.OpeningDate);
            string complete = JsonUtility.ToJson(saved);
            Require(complete.Contains("\"staff\":true") && complete.Contains("\"staffRecruitment\":true"),
                "The staff briefing and recruitment must both be marked complete in the checkpoint.");
            string earlier = complete.Replace(",\"staffRecruitment\":true", "");
            foreach (var (document, missingTips, skip) in new[]
            {
                (complete, false, false), (earlier, true, false), (earlier, true, true)
            })
            {
                var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(JsonUtility.FromJson(document, saved.GetType()), "Restore");
                var home = Object.Instantiate(prefab, parent, false);
                try
                {
                    home.Show(restored.League);
                    yield return null;
                    var welcome = home.GetComponentInChildren<LegacyOpeningMailbox>();
                    if (welcome != null)
                    {
                        Click(input, (Button)typeof(LegacyOpeningMailbox).GetField("close", Flags).GetValue(welcome));
                        yield return null;
                    }
                    Click(input, Navigation(home, "staff"));
                    yield return null;
                    var center = home.transform.Find("Staff Center Layer");
                    var guide = center.Find("Manager Staff Tutorial");
                    Require((guide != null) == missingTips, "Only a save missing the recruitment flag may reopen the staff tutorial.");
                    if (skip)
                    {
                        Invoke(home, "ExitManagerTutorial");
                        yield return null;
                        Require(center.gameObject.activeInHierarchy && center.Find("Manager Staff Tutorial") == null &&
                            JsonUtility.ToJson(Invoke(restored.League, "CaptureCheckpoint", restored.Day)).Contains("\"enabled\":false"),
                            "Exiting guidance must close the active tutorial, keep recruitment available, and save the disabled state.");
                    }
                    else if (missingTips)
                    {
                        foreach (string text in new[] { "如何招聘教练和分析师", "发布招聘信息", "发布招聘信息" })
                        {
                            Require(guide.GetComponentsInChildren<Text>().Any(label => label.text.Contains(text)),
                                "An older career must see the missed recruitment tips without repeating completed staff introductions.");
                            Click(input, ButtonNamed(guide, "Manager Tutorial Advance"));
                            yield return null;
                        }
                        Require(center.Find("Manager Staff Tutorial") == null &&
                            JsonUtility.ToJson(Invoke(restored.League, "CaptureCheckpoint", restored.Day)).Contains("\"staffRecruitment\":true"),
                            "Finishing the missed tips must close the overlay and update the old career.");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(home.gameObject);
                }
            }
        }

        private static IEnumerator VerifyScouting(EventSystem input, LegacyOpeningHomeView home, LegacyOpeningLeague league, Button nextDay)
        {
            Click(input, Navigation(home, "scouting"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Browse Rival Clubs"));
            yield return null;
            var panel = home.transform.Find("Club Scouting");
            var guide = panel.Find("Manager Scouting Tutorial");
            Require(guide != null && guide.GetComponentsInChildren<Text>().Any(label => label.text.Contains("获得更多信息")),
                "The actual scouting navigation must show its investigation guidance.");
            for (int page = 0; page < 3; page++)
            {
                Click(input, ButtonNamed(guide, "Manager Tutorial Advance"));
                yield return null;
            }

            var model = typeof(LegacyOpeningLeague).GetProperty("Scouting", Flags).GetValue(league);
            DateTime started = (DateTime)typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Flags).GetValue(home);
            Require(started == league.OpeningDate && (int)Invoke(model, "ActiveCount", started) == 0,
                "Reviewing help must neither advance the opening date nor assign a player automatically.");
            var candidates = panel.GetComponentsInChildren<Button>().Where(button => button.name == "Rival Player").ToArray();
            Click(input, candidates[1]);
            yield return null;
            Click(input, ButtonNamed(panel, "Start Investigation"));
            yield return null;
            Require((int)Invoke(model, "ActiveCount", started) == 1 &&
                panel.GetComponentsInChildren<Button>().Any(button => button.name == "Active Investigation"),
                "Using the actual investigation button must schedule the selected player and show the live assignment.");
            var assignment = ((Array)Invoke(model, "Capture")).GetValue(0);
            int target = (int)assignment.GetType().GetField("memberId", Flags).GetValue(assignment);
            var before = Invoke(model, "GetReport", target, started);

            var saved = Invoke(league, "CaptureCheckpoint", started);
            string json = JsonUtility.ToJson(saved);
            Require(json.Contains("\"staff\":true,\"scouting\":true,\"staffRecruitment\":true"),
                "The checkpoint must keep separate staff, recruitment and scouting completion flags.");
            var resumed = ((LegacyOpeningLeague League, DateTime Day))Invoke(JsonUtility.FromJson(json, saved.GetType()), "Restore");
            var resumedModel = typeof(LegacyOpeningLeague).GetProperty("Scouting", Flags).GetValue(resumed.League);
            Require((int)Invoke(resumedModel, "ActiveCount", resumed.Day) == 1,
                "The actual active scouting assignment must restore with the checkpoint.");

            int duration = (int)model.GetType().GetProperty("Duration", Flags).GetValue(model);
            Click(input, ButtonNamed(panel, "Close Scouting"));
            yield return null;
            Click(input, nextDay);
            float deadline = Time.realtimeSinceStartup + 30;
            var advance = typeof(LegacyOpeningHomeView).GetField("advancing", Flags);
            var date = typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Flags);
            DateTime due = started.AddDays(duration);
            while ((advance.GetValue(home) != null || (DateTime)date.GetValue(home) < due) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (advance.GetValue(home) == null && (DateTime)date.GetValue(home) < due)
                {
                    var pending = home.GetComponentsInChildren<Button>().FirstOrDefault(button => button.IsInteractable() &&
                        button.name is "Acknowledge Winter Transfer" or "Skip Cup Registration" or "Confirm Cup Sponsor Mail" or
                            "Confirm League Sponsor Mail" or "Acknowledge Player Health Mail" or "Acknowledge Social Mail" or
                            "Confirm Match Analysis Mail" or "Confirm Match Result Mail");
                    if (pending != null)
                        pending.onClick.Invoke();
                    else
                    {
                        DateTime currentDay = (DateTime)date.GetValue(home);
                        if (league.GetDuePlayerFixture(currentDay, _ => false) is { } fixture &&
                            league.GetMobaResult(fixture) == null)
                            SettleDueFriendly(league, currentDay);
                        nextDay.onClick.Invoke();
                    }
                }
            }
            DateTime day = (DateTime)date.GetValue(home);
            Require(day >= due && (int)Invoke(model, "ActiveCount", day) == 0,
                $"Real calendar advancement must settle the investigation due {due:yyyy-MM-dd}. Current day {day:yyyy-MM-dd}. " +
                    $"Available mail actions: {string.Join(", ", home.GetComponentsInChildren<Button>().Where(button => button.IsInteractable() && button.name.Contains("Mail")).Select(button => button.name))}.");
            var after = Invoke(model, "GetReport", target, day);
            var current = before.GetType().GetField("Current", Flags);
            var potential = before.GetType().GetField("Potential", Flags);
            Require((float)current.GetValue(after) > (float)current.GetValue(before) ||
                (float)potential.GetValue(after) > (float)potential.GetValue(before),
                "The completed report must increase actual knowledge of the selected player.");
            Click(input, Navigation(home, "scouting"));
            yield return null;
            Click(input, ButtonNamed(home.transform, "Browse Rival Clubs"));
            yield return null;
            Require(panel.Find("Manager Scouting Tutorial") == null &&
                panel.GetComponentsInChildren<Button>().Any(button => button.name == "Completed Investigation") &&
                panel.GetComponentsInChildren<Text>().Any(label => label.text == "已完成 1 次考察"),
                "Reopening the original task surface must show the completed report without restarting guidance.");
        }

        private static void SettleDueFriendly(LegacyOpeningLeague league, DateTime day)
        {
            const int seed = 3947;
            var draft = league.CreateDueMobaDraft(day, _ => false);
            Require(draft.Fixture.IsFriendly, "The investigation should span the actual opening friendly.");
            draft.PassRemainingTurns();
            var random = new System.Random(seed);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            var input = draft.CreateMatchInput(seed);
            LegacyOpeningMobaMatchRunResult? completed = null;
            var match = LegacyMobaNativeRunner.Run(input, result => completed = result);
            while (match.MoveNext()) { }
            Require(completed is { } finish && finish.Clock.Result.HasValue &&
                league.TryRecordMobaResult(input, finish.Clock, finish.Player, finish.Opponent, finish.Statistics),
                "The authentic opening friendly must finish before the calendar may pass it.");
        }

        private static LegacyOpeningLeague CreateLeague(LegacyOpeningConfig.Game game = LegacyOpeningConfig.Game.MOBA)
        {
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Guide Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 1729, 40102);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            return league;
        }

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static object Invoke(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Flags).Invoke(target, args);

        private static Button ButtonNamed(Transform root, string name) =>
            root.GetComponentsInChildren<Button>().First(button => button.name == name);

        private static Button Navigation(LegacyOpeningHomeView home, string name) =>
            home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(nav => nav.name == name).GetComponentInChildren<Button>();

        private static void Click(EventSystem input, Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var point = (Vector2)rect.TransformPoint(rect.rect.center);
            var pointer = new PointerEventData(input) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            input.RaycastAll(pointer, hits);
            if (hits.Count == 0 || hits[0].gameObject.GetComponentInParent<Button>() != button)
            {
                string hit = hits.Count == 0 ? "none" : string.Join("/", hits[0].gameObject
                    .GetComponentsInParent<Transform>().Reverse().Select(node => node.name));
                var chain = string.Join("/", button.GetComponentsInParent<Transform>(true).Reverse().Select(t => t.name));
                var groups = string.Join(", ", button.GetComponentsInParent<CanvasGroup>(true)
                    .Select(group => $"{group.name} alpha {group.alpha} blocks {group.blocksRaycasts}"));
                throw new InvalidOperationException($"Real pointer could not reach {chain} at {point} on {Screen.width}x{Screen.height}. " +
                    $"Top hit {hit}. Visible {button.gameObject.activeInHierarchy}, target {button.targetGraphic.raycastTarget}, " +
                    $"depth {button.targetGraphic.depth}, groups [{groups}].");
            }
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void Require(bool condition, string text)
        {
            if (!condition)
                throw new InvalidOperationException(text);
        }
    }
}
