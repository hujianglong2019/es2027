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

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetInt(Running, 1);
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
            var canvas = new GameObject("Tutorial Validation Canvas", typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var input = new GameObject("Tutorial Validation Input", typeof(EventSystem)).GetComponent<EventSystem>();
            var prefab = Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main");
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
            var roster = home.GetComponentsInChildren<LegacyTeamInitView>().Single();
            Require(roster.gameObject.activeInHierarchy && tutorial.GetComponent<CanvasGroup>().alpha == 0,
                "The tutorial club badge must open the real roster and yield input to it.");
            var rosterGuide = roster.transform.Find("Manager Roster Tutorial");
            Require(rosterGuide.GetComponentsInChildren<Text>().Any(text => text.text.Contains("战队和选手的基本信息")),
                "The original team tutorial must begin only after entering the actual roster.");
            Click(input, ButtonNamed(rosterGuide, "Manager Tutorial Advance"));
            yield return null;
            Click(input, ButtonNamed(rosterGuide, "Manager Tutorial Highlight"));
            yield return null;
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
            Click(input, back);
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
            var scoutNextDay = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Flags).GetValue(scoutHome);
            var scouting = VerifyScouting(input, scoutHome, scoutLeague, scoutNextDay);
            while (scouting.MoveNext())
                yield return scouting.Current;
            Debug.Log("Manager tutorial Play Mode passed: original welcome, roster and staff, live calendar, opening sponsor, real scouting assignment and report, save and skip compatibility.");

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

        private static IEnumerator VerifyScouting(EventSystem input, LegacyOpeningHomeView home, LegacyOpeningLeague league, Button nextDay)
        {
            Button Nav(string name) => home.GetComponentsInChildren<LegacyOpeningHomeNav>()
                .Single(nav => nav.name == name).GetComponentInChildren<Button>();

            Click(input, Nav("staff"));
            yield return null;
            var roster = home.GetComponentInChildren<LegacyTeamInitView>();
            var staffGuide = roster.transform.Find("Manager Staff Tutorial");
            Require(staffGuide != null, "The official staff navigation must open the original staff briefing.");
            for (int page = 0; page < 3; page++)
            {
                Click(input, ButtonNamed(staffGuide, "Manager Tutorial Advance"));
                yield return null;
            }
            var back = (Button)typeof(LegacyTeamInitView).GetField("back", Flags).GetValue(roster);
            Click(input, back);
            yield return null;
            Click(input, Nav("staff"));
            yield return null;
            var staffCenter = home.transform.Find("Staff Center Layer");
            Require(staffCenter != null && staffCenter.gameObject.activeInHierarchy &&
                roster.transform.Find("Manager Staff Tutorial") == null,
                "After the briefing, the staff navigation must open the regular staff center.");
            Click(input, ButtonNamed(staffCenter, "Close Staff Center"));
            yield return null;

            Click(input, Nav("scouting"));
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
            Require(json.Contains("\"staff\":true,\"scouting\":true"),
                "The manager checkpoint must store separate staff and scouting completion flags.");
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
            Click(input, Nav("scouting"));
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

        private static LegacyOpeningLeague CreateLeague()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Guide Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 1729, 40102);
            league.SelectLeague(231);
            league.ConfirmTeam();
            return league;
        }

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static object Invoke(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Flags).Invoke(target, args);

        private static Button ButtonNamed(Transform root, string name) =>
            root.GetComponentsInChildren<Button>().First(button => button.name == name);

        private static void Click(EventSystem input, Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var point = (Vector2)rect.TransformPoint(rect.rect.center);
            var pointer = new PointerEventData(input) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            input.RaycastAll(pointer, hits);
            Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                $"Real pointer could not reach {button.name}. Top hit {hits.FirstOrDefault().gameObject?.name}.");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void Require(bool condition, string text)
        {
            if (!condition)
                throw new InvalidOperationException(text);
        }
    }
}
