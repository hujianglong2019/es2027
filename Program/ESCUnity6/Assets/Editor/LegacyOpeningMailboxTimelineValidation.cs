using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyOpeningMailboxTimelineValidation
    {
        private const string Session = "ESportsClub.ValidateMailboxTimeline";
        private const string Failed = Session + ".Failed";
        private const string ValidationScope = Session + ".Scope";
        private enum Scope { Timeline, TrainingEvents, RapEvent, LeagueRound, LeagueSeason }
        private static IEnumerator validation;

        static LegacyOpeningMailboxTimelineValidation() => EditorApplication.playModeStateChanged += PlayModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original Mail Timeline")]
        public static void Run() => Begin(Scope.Timeline);

        [MenuItem("Tools/ESports Club/Validate Original Member Event Mail")]
        public static void RunMemberEvent() => Begin(Scope.TrainingEvents);

        [MenuItem("Tools/ESports Club/Validate Original Rap Event Mail")]
        public static void RunRapMemberEvent() => Begin(Scope.RapEvent);

        [MenuItem("Tools/ESports Club/Validate Original League Round Mail")]
        public static void RunLeagueRound() => Begin(Scope.LeagueRound);

        [MenuItem("Tools/ESports Club/Validate Original League Season Mail")]
        public static void RunLeagueSeason() => Begin(Scope.LeagueSeason);

        private static void Begin(Scope scope)
        {
            SessionState.SetBool(Session, true);
            SessionState.SetBool(Failed, false);
            SessionState.SetInt(ValidationScope, (int)scope);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            EditorApplication.isPlaying = true;
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Session, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                validation = (Scope)SessionState.GetInt(ValidationScope, 0) switch
                {
                    Scope.TrainingEvents => LegacyOpeningRegularSeasonValidation.ValidateTrainingMemberEventMail(),
                    Scope.RapEvent => LegacyOpeningRegularSeasonValidation.ValidateRapMemberEventMail(),
                    Scope.LeagueRound => LegacyOpeningRegularSeasonValidation.ValidateLeagueRoundMail(),
                    Scope.LeagueSeason => LegacyOpeningRegularSeasonValidation.ValidateLeagueSeasonMail(),
                    _ => LegacyOpeningRegularSeasonValidation.ValidateMailboxTimeline()
                };
                EditorApplication.update += Step;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Failed, false);
                SessionState.EraseBool(Session);
                SessionState.EraseBool(Failed);
                SessionState.EraseInt(ValidationScope);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (validation.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(Failed, true);
            }
            finally
            {
                if (!EditorApplication.isPlaying)
                    EditorApplication.update -= Step;
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateMailboxTimeline()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Mailbox Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var canvas = new GameObject("Mailbox Test Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvas.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            var prefab = Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox");
            var mailbox = Object.Instantiate(prefab, canvas.transform, false);
            try
            {
                var start = league.OpeningDate;
                mailbox.Show(league, start);
                yield return null;
                Require(league.WelcomeMail.IsRead &&
                    ((Text)ReadRegionalCup(mailbox, "sharedSubject")).text == "属于您的电竞时代开始了",
                    "The original welcome must open, mark read and use the shared title.");

                var sunday = start.AddDays((7 - (int)start.DayOfWeek) % 7);
                mailbox.Show(league, sunday);
                yield return null;
                Require((int)ReadRegionalCup(mailbox, "welcomeGroup") == 0,
                    "Opening-week mail must still be in This Week on Sunday.");
                mailbox.Show(league, sunday.AddDays(1));
                yield return null;
                Require((int)ReadRegionalCup(mailbox, "welcomeGroup") == 1,
                    "On Monday the same message must move to Last Week.");
                var construction = ReadRegionalCup(league, "Construction");
                Require((bool)InvokeRegionalCup(construction, "TryOrder", "BedRoom", start.AddDays(1)),
                    "The real construction journal supplies the facility letter.");
                InvokeRegionalCup(construction, "AdvanceThrough", start.AddDays(4));
                var training = ReadRegionalCup(league, "Training");
                var player = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(league, "PlayerTeam")).Members[0];
                Require((bool)InvokeRegionalCup(training, "TryStart", player.Id, 10101, false, start),
                    "A real seven-day training plan supplies the team letter.");
                InvokeRegionalCup(training, "AdvanceThrough", start.AddDays(7));
                InvokeRegionalCup(league, "IssueLeagueSponsorOffer", start.AddDays(5));
                var payroll = ReadRegionalCup(league, "Payroll");
                var monthEnd = new DateTime(start.Year, 1, 31);
                InvokeRegionalCup(payroll, "ProcessDay", monthEnd);
                long pay = (long)ReadRegionalCup(RegionalCupItems(InvokeRegionalCup(payroll, "VisibleStatements", monthEnd)).Single(), "Amount");
                object registration = ReadRegionalCup(league, "CupRegistration");
                InvokeRegionalCup(registration, "ProcessDay", monthEnd.AddDays(1));
                var opened = monthEnd.AddDays(2);
                mailbox.Show(league, opened);
                yield return null;
                Canvas.ForceUpdateCanvases();

                var groups = (LegacyOpeningMailGroup[])ReadRegionalCup(mailbox, "groups");
                Button[] Rows(int index) => Enumerable.Range(0, groups[index].transform.childCount)
                    .Select(child => groups[index].transform.GetChild(child))
                    .Where(child => child.name == "emailItem" && child.gameObject.activeInHierarchy)
                    .Select(child => child.GetComponent<Button>()).ToArray();
                string Subject(Button row) => row.transform.Find("title").GetComponent<Text>().text;
                Button Find(string name) => mailbox.GetComponentsInChildren<Button>().Single(button => button.name == name);
                void Click(Button button)
                {
                    Require(button.IsInteractable(), $"Mailbox control {button.name} must be available.");
                    button.onClick.Invoke();
                }

                Require(groups.Length == 3 && ((Text)ReadRegionalCup(groups[2], "groupTitle")).text == "更早" &&
                    Rows(0).Select(Subject).SequenceEqual(new[] { "本月杯赛报名", "月度工资账单" }) &&
                    Rows(1).Select(Subject).SequenceEqual(new[] { "选手训练报告", "收到了新的联赛赞助", "设施建造完成" }) &&
                    Rows(2).Select(Subject).SequenceEqual(new[] { "属于您的电竞时代开始了" }),
                    "Original weeks must mix all mail categories by actual date, newest first.");
                var categoryBar = Rows(0)[1].transform.Find("imgType").GetComponent<Image>();
                Require(categoryBar.sprite != null && categoryBar.color == new Color(0.1119161f, 0.33088237f, 0.20049866f, 1f) &&
                    Rows(0)[1].transform.Find("type").GetComponent<Text>().text.Length > 0 &&
                    !Rows(2)[0].transform.Find("type").gameObject.activeSelf,
                    "Mail row color stripes, type field and original untyped welcome handling must be intact.");
                string OpenedSubject() => ((Text)ReadRegionalCup(mailbox, "sharedSubject")).text;
                Require(OpenedSubject() == "本月杯赛报名" &&
                    ((RectTransform)ReadRegionalCup(mailbox, "sharedMailFrame")).gameObject.activeSelf,
                    "The original inbox opens the latest unread reply before an older payroll request.");
                for (int index = 0; index < groups.Length; index++)
                    foreach (var row in Rows(index))
                        Click(row);
                mailbox.Show(league, opened);
                Require(OpenedSubject() == "本月杯赛报名",
                    "With all mail read, the original inbox reopens the most recent required reply.");
                Click(Rows(0)[1]);
                Require(OpenedSubject() == "月度工资账单", "A payroll reply remains available after reading other mail.");
                long balance = league.Balance;
                Click(Find("Confirm Payroll"));
                Require(league.Balance == balance - pay, "Payroll still posts the confirmed cash expense exactly once.");

                Click(Rows(1).First());
                Require(((Text)ReadRegionalCup(mailbox, "sharedSubject")).text == "选手训练报告" &&
                    Find("Acknowledge Training Report") != null,
                    "Selecting a mixed row must update the shared sender and open the real training action.");
                Click(Find("Acknowledge Training Report"));
                var heading = (Button)ReadRegionalCup(groups[1], "header");
                Click(heading);
                for (int index = 0; index < 5; index++)
                    yield return null;
                Require(Mathf.Approximately(((RectTransform)groups[1].transform).rect.height, ((RectTransform)heading.transform).rect.height),
                    "A date header must collapse its original mask and every mixed row.");
                Click(heading);
                var category = (Dropdown)ReadRegionalCup(mailbox, "category");
                category.value = 9;
                Require(Rows(0).Length == 0 && Rows(1).Select(Subject).SequenceEqual(new[] { "设施建造完成" }) &&
                    Rows(2).Length == 0 && ((Text)ReadRegionalCup(mailbox, "sharedSubject")).text == "设施建造完成",
                    "Filtering retains the three date bands and opens the matching real receipt.");
                Debug.Log("Original mailbox Play Mode passed: date-mixed groups, original row palette, shared sender, payroll and training actions, collapse and filter.");
            }
            finally
            {
                Object.Destroy(canvas);
            }
        }
    }
}
