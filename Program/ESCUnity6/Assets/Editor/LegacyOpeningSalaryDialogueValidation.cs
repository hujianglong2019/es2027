using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyOpeningSalaryDialogueValidation
    {
        private const string Running = "ESportsClub.ValidateSalaryDialogue";
        private static IEnumerator test;
        private static bool failed;

        static LegacyOpeningSalaryDialogueValidation() => EditorApplication.playModeStateChanged += OnMode;

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }

        private static void OnMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                test = LegacyOpeningRegularSeasonValidation.ValidateSalaryDialogue();
                failed = false;
                EditorApplication.update += Step;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(Running);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (test.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                failed = true;
                Debug.LogException(error);
            }
            EditorApplication.update -= Step;
            EditorApplication.ExitPlaymode();
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateSalaryDialogue()
        {
            var league = CreateLeague();
            var market = ReadRegionalCup(league, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            object Choice(int wage, int length, int compensation, int fee) => Activator.CreateInstance(choiceType,
                BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { wage, length, compensation, fee }, null);
            var config = DialogueField(league, "config");
            var contracts = ReadRegionalCup(config, "Contracts");
            var candidates = RegionalCupItems(InvokeRegionalCup(market, "Market", league.OpeningDate));
            object signed = null;
            foreach (var candidate in candidates)
            {
                var draft = (LegacyStarterRoster.Starter)DialogueField(candidate, "Player");
                float developed = Math.Min(95, draft.Potential / (float)draft.Abilities.Count);
                if (developed <= draft.Abilities.Average())
                    continue;
                var potential = InvokeRegionalCup(draft, "WithTraining", Enumerable.Repeat(developed, draft.Abilities.Count).ToArray(), draft.Endurance);
                long futureDemand = (long)InvokeRegionalCup(contracts, "MinimumExpectedSalary", potential, draft.Fans);
                for (int length = 0; length < 4 && signed == null; length++)
                    for (int penalty = 0; penalty < 3 && signed == null; penalty++)
                    {
                        var choice = Choice(0, length, penalty, 0);
                        var quote = InvokeRegionalCup(market, "Quote", candidate, league.OpeningDate, choice);
                        var terms = (LegacyOpeningContracts.Terms)DialogueField(quote, "Terms");
                        if (futureDemand * 0.6f >= terms.MonthlySalary && (bool)DialogueField(quote, "Accepted") &&
                            (bool)InvokeRegionalCup(market, "TrySign", candidate, league.OpeningDate, choice))
                            signed = candidate;
                    }
                if (signed != null)
                    break;
            }
            Require(signed != null, "A genuine special-market prospect must accept the original cheapest wage bracket.");
            var member = RegionalCupItems(ReadRegionalCup(league, "Reserves")).Cast<Member>().Single();
            long original = member.Contract.MonthlySalary;
            var date = new DateTime(2017, 3, 1);
            DateTime due = date.AddDays(new System.Random(member.Id + date.Month + 29).Next() %
                DateTime.DaysInMonth(date.Year, date.Month));
            var model = ReadRegionalCup(league, "TeamRelations");
            InvokeRegionalCup(model, "AdvanceThrough", due.AddDays(-2));
            Require(!SalaryNotices(model).Any(), "A cheap but undeveloped reserve should not complain merely because they signed a low quote.");

            // Start from a legitimate progressed skill snapshot so the test can isolate the monthly concern and salary ledger.
            float trained = Math.Min(95, member.Draft.Potential / (float)member.Draft.Abilities.Count);
            float[] grown = Enumerable.Repeat(trained, member.Draft.Abilities.Count).ToArray();
            InvokeRegionalCup(league, "ReplaceTrainingMember", member, member.Experience, grown, member.Draft.Endurance);
            InvokeRegionalCup(model, "AdvanceThrough", due.AddDays(-1));
            Require(!SalaryNotices(model).Any(), "One day before the original monthly random check no salary notice is due.");
            InvokeRegionalCup(model, "AdvanceThrough", due);
            var notice = SalaryNotices(model).Single();
            long demand = (long)DialogueField(notice, "Salary");
            Require(((Member)DialogueField(notice, "Member")).Id == member.Id && original <= demand * 0.6f &&
                !(bool)InvokeRegionalCup(model, "HasWaitingEmotion", member.Id), "The exact original seed day and underpayment ratio must trigger the only player concern.");
            (league, _) = Reload(league, due);
            model = ReadRegionalCup(league, "TeamRelations");
            Require(SalaryNotices(model).Length == 1, "The unanswered wage dialogue must survive a regular v1 reload.");

            var (later, _) = Reload(league, due);
            var laterModel = ReadRegionalCup(later, "TeamRelations");
            Require((bool)InvokeRegionalCup(laterModel, "TryAnswerSalary", SalaryNotices(laterModel).Single(), 2) &&
                !(bool)InvokeRegionalCup(laterModel, "HasWaitingEmotion", member.Id) &&
                InvokeRegionalCup(laterModel, "SalaryDialogueFor", member.Id) != null,
                "The original postpone answer keeps the complaint and permits renewed discussion without opening a mediation.");

            var (waiting, _) = Reload(league, due);
            var waitingModel = ReadRegionalCup(waiting, "TeamRelations");
            Require((bool)InvokeRegionalCup(waitingModel, "TryAnswerSalary", SalaryNotices(waitingModel).Single(), 1),
                "The second branch must enter the 60-day observation.");
            DateTime expiresOn = due.AddDays(60);
            var (ignored, _) = Reload(league, due);
            var ignoredModel = ReadRegionalCup(ignored, "TeamRelations");
            var expiredOffer = SalaryNotices(ignoredModel).Single();
            InvokeRegionalCup(ignoredModel, "AdvanceThrough", expiresOn);
            Require(!SalaryNotices(ignoredModel).Any(item => ((Member)DialogueField(item, "Member")).Id == member.Id) &&
                InvokeRegionalCup(ignoredModel, "SalaryDialogueFor", member.Id) == null &&
                !(bool)InvokeRegionalCup(ignoredModel, "TryAnswerSalary", expiredOffer, 0),
                "A missed salary notice must not allow a stale raise after anger sets in.");
            foreach (var branch in new[] { (League: later, Model: laterModel, Expected: "Ignored"),
                (League: waiting, Model: waitingModel, Expected: "BrokenPromise") })
            {
                InvokeRegionalCup(branch.Model, "AdvanceThrough", expiresOn.AddDays(-1));
                Require(MoodNotices(branch.Model, member.Id).Length == 0, "The escalation dialogue must wait until expiry.");
                InvokeRegionalCup(branch.Model, "AdvanceThrough", expiresOn);
                InvokeRegionalCup(branch.Model, "AdvanceThrough", expiresOn);
                var (restoredMood, _) = Reload(branch.League, expiresOn);
                var restoredModel = ReadRegionalCup(restoredMood, "TeamRelations");
                var mood = MoodNotices(restoredModel, member.Id).Single();
                Require(DialogueField(mood, "change").ToString() == branch.Expected &&
                    (long)DialogueField(mood, "dayTicks") == expiresOn.Ticks,
                    "Expired discontent and broken promises must preserve their respective transition exactly once.");
            }

            var canvas = new GameObject("Salary Dialogue Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var input = new GameObject("Salary Dialogue Events", typeof(EventSystem)).GetComponent<EventSystem>();
            try
            {
                int saves = 0;
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningAppearanceDialogueView", true);
                object view = null;
                object relations = null;
                view = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { input, font, (Action)(() =>
                    {
                        saves++;
                        InvokeRegionalCup(view, "Refresh", league);
                        if (relations != null)
                            InvokeRegionalCup(relations, "RefreshConcerns");
                    }) }, null);
                foreach (Transform child in input.transform.Cast<Transform>().ToArray())
                    child.SetParent(canvas.transform, false);
                InvokeRegionalCup(view, "Refresh", league);
                yield return null;
                Button Find(string name) => canvas.GetComponentsInChildren<Button>().Single(button => button.name == name);
                void Click(string name) => ClickButton(Find(name), input, true);
                IEnumerable WaitFor(string name)
                {
                    float expires = Time.realtimeSinceStartup + 12;
                    while (!canvas.GetComponentsInChildren<Button>().Any(button => button.name == name))
                    {
                        Require(Time.realtimeSinceStartup < expires, "The original salary control did not open: " + name);
                        yield return null;
                    }
                    yield return null;
                }

                var trigger = Find("Original Player Dialogue Notifications");
                var hover = HitControl(trigger.targetGraphic.rectTransform, trigger.gameObject, input, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(trigger.gameObject, hover, ExecuteEvents.pointerEnterHandler);
                yield return null;
                Click("Open Player Dialogue 0");
                foreach (var frame in WaitFor("Player Dialogue Reply 2"))
                    yield return frame;
                Require(Find("Player Dialogue Reply 0").GetComponentInChildren<TMP_Text>().text == "同意加薪" &&
                    Find("Player Dialogue Reply 1").GetComponentInChildren<TMP_Text>().text == "让我们再观望一段时间" &&
                    Find("Player Dialogue Reply 2").GetComponentInChildren<TMP_Text>().text.Contains("下次再谈") &&
                    canvas.GetComponentsInChildren<TMP_Text>().Any(label => label.text.Contains(demand.ToString()) &&
                        label.text.Contains(original.ToString())),
                    "Real current salary and source demand must appear alongside all three original options.");
                Click("Player Dialogue Reply 1");
                foreach (var frame in WaitFor("Confirm Player Dialogue"))
                    yield return frame;
                Click("Confirm Player Dialogue");
                Require(saves == 1 && (bool)InvokeRegionalCup(model, "HasWaitingEmotion", member.Id) && !SalaryNotices(model).Any(),
                    "The actual wait-and-see click must persist the real 60-day observation without changing payroll.");

                (league, _) = Reload(league, due);
                model = ReadRegionalCup(league, "TeamRelations");
                var eligible = RetirementLineup(league).First(player =>
                    (string)InvokeRegionalCup(model, "ParticipantBlock", 101, member.Id, false, player.Id) == "");
                int seed = (int)DialogueField(model, "seed");
                DateTime start = Enumerable.Range(0, 8).Select(offset => due.AddDays(offset)).First(day =>
                {
                    var draw = new System.Random(unchecked(((seed * 397 ^ 1) * 397 ^ 101) * 397 ^ (int)day.Ticks));
                    return draw.NextDouble() < 0.7 && draw.NextDouble() > 0.2;
                });
                InvokeRegionalCup(model, "AdvanceThrough", start);
                Require((bool)InvokeRegionalCup(model, "TryStart", 101, new[] { eligible.Id, member.Id }, start),
                    "A genuinely observed salary dispute must be selectable in the original team activity.");
                DateTime finish = start.AddDays(1);
                InvokeRegionalCup(model, "AdvanceThrough", finish);
                var result = TeamReport(model, finish, 101);
                int reduction = (int)DialogueField(ReadRegionalCup(result, "Mediation"), "SalaryReduced");
                Require(reduction > 0 && (long)DialogueField(InvokeRegionalCup(model, "SalaryDialogueFor", member.Id), "Salary") ==
                    demand - reduction, "A successful original mediation must reduce the amount the same player originally requested.");
                (league, _) = Reload(league, finish);
                model = ReadRegionalCup(league, "TeamRelations");
                var relationsType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningTeamRelationsView", true);
                relations = Activator.CreateInstance(relationsType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { canvas.transform, font, (Action)(() => { }), (Action)(() => { }),
                        (Action<int>)(id => InvokeRegionalCup(view, "OpenSalary", league, id)),
                        (Action<int>)(id => InvokeRegionalCup(view, "OpenLineup", league, id)) }, null);
                InvokeRegionalCup(relations, "Show", league, finish);
                yield return null;
                Click("Team Relation Member 5");
                yield return null;
                Click("Discuss Player Salary Again");
                foreach (var frame in WaitFor("Player Dialogue Reply 0"))
                    yield return frame;
                Require(canvas.GetComponentsInChildren<TMP_Text>().Any(label => label.text.Contains((demand - reduction).ToString()) &&
                    label.text.Contains(original.ToString())), "The original emotion line must reopen negotiation at the mediated demand.");
                Click("Player Dialogue Reply 0");
                foreach (var frame in WaitFor("Confirm Player Dialogue"))
                    yield return frame;
                Click("Confirm Player Dialogue");
                Require(saves == 2 && !(bool)InvokeRegionalCup(model, "HasDiscontent", member.Id) &&
                    InvokeRegionalCup(model, "GetEmotion", member.Id).ToString() == "Excited",
                    "Agreeing from the original dialogue must remove the salary complaint and grant actual excitement.");
                (league, _) = Reload(league, finish);
                var reloaded = RegionalCupItems(ReadRegionalCup(league, "Reserves")).Cast<Member>().Single();
                Require((long)InvokeRegionalCup(league, "SalaryOn", reloaded, finish.AddDays(-1)) == original &&
                    (long)InvokeRegionalCup(league, "SalaryOn", reloaded, finish) == demand - reduction,
                    "V1 reload must preserve exactly one agreed change on the correct effective contract date.");
                DateTime monthEnd = new DateTime(finish.Year, finish.Month, DateTime.DaysInMonth(finish.Year, finish.Month));
                var payroll = ReadRegionalCup(league, "Payroll");
                InvokeRegionalCup(payroll, "ProcessDay", monthEnd);
                var statement = RegionalCupItems(InvokeRegionalCup(payroll, "VisibleStatements", monthEnd)).Single();
                var salary = RegionalCupItems(ReadRegionalCup(statement, "Salaries"))
                    .Single(line => (string)DialogueField(line, "name") == reloaded.Draft.PlayerIdentity.Nickname);
                Require((long)DialogueField(salary, "salary") == demand - reduction, "The normal monthly payroll must use the new wage.");
                model = ReadRegionalCup(league, "TeamRelations");
                Require(DialogueField(MoodNotices(model, member.Id).Single(), "change").ToString() == "Relieved",
                    "An agreed salary must leave a separate resolution notice after reloading.");
                InvokeRegionalCup(relations, "Close");
                InvokeRegionalCup(view, "Refresh", league);
                yield return null;
                Click("Original Player Dialogue Notifications");
                yield return null;
                Click("Open Player Dialogue 0");
                foreach (var frame in WaitFor("Confirm Player Dialogue"))
                    yield return frame;
                Require(canvas.GetComponentsInChildren<TMP_Text>().Any(label => label.text.Contains("不满消除")),
                    "The independent read-only resolution dialogue must show the cause and result.");
                Click("Confirm Player Dialogue");
                (league, _) = Reload(league, monthEnd);
                model = ReadRegionalCup(league, "TeamRelations");
                Require(saves == 3 && MoodNotices(model, member.Id).Length == 0,
                    "Confirming the notice must persist it exactly once without replaying the wage.");
                Debug.Log($"Original salary dialogue Play Mode passed: {due:yyyy-MM-dd}, original {original}, demand {demand}, mediated {demand - reduction}, all replies and persistent payroll.");
            }
            finally
            {
                Object.Destroy(canvas);
                Object.Destroy(input.gameObject);
            }
        }

        private static object[] MoodNotices(object model, int memberId) => RegionalCupItems(ReadRegionalCup(model, "PlayerDialogues"))
            .Select(notice => DialogueField(notice, "Transition")).Where(item => item != null &&
                (int)DialogueField(item, "memberId") == memberId).ToArray();

        private static object[] SalaryNotices(object model) => RegionalCupItems(ReadRegionalCup(model, "PlayerDialogues"))
            .Where(notice => DialogueField(notice, "Kind").ToString() == "Salary").ToArray();
    }
}
