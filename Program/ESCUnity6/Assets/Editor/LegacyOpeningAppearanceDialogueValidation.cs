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
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyOpeningAppearanceDialogueValidation
    {
        private const string Running = "ESportsClub.ValidateAppearanceDialogue";
        private static IEnumerator test;
        private static bool failed;

        static LegacyOpeningAppearanceDialogueValidation() => EditorApplication.playModeStateChanged += OnPlayMode;

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                test = LegacyOpeningRegularSeasonValidation.ValidateAppearanceDialogue();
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
        private static void ValidateFpsAppearanceRecords()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Monthly lineup", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var days = league.FriendlyFixtures.Select(fixture => fixture.Date.Date).OrderBy(day => day).ToArray();
            var month = new DateTime(days[0].Year, days[0].Month, 1).AddMonths(1);
            int[][] Lineups() => (int[][])InvokeRegionalCup(league, "GetLastMonthLineups", month);
            string[] Hint(DateTime date) => ((string)InvokeRegionalCup(ReadRegionalCup(league, "TeamRelations"),
                "AppearanceHint", RetirementLineup(league)[0], date)).Split('\n');
            bool Empty(string line) => line.Contains("无比赛") || line.Contains("No matches");
            Require(Lineups().Length == 0 && Hint(days[0]) is { Length: 3 } empty && empty.Skip(1).All(Empty),
                "An unplayed fixture is not a missed start. The December rollover must not show a fictitious 100%.");
            var original = RetirementLineup(league).Select(member => member.Id).ToArray();
            var game = PlayFpsMailFixture(league, days[0], 20273, managerInput: true);
            Require(game.Statistics == null && game.Replay != null && Lineups().Single().SequenceEqual(original),
                "A replay-only match provides the actual five from the original FPS input.");
            (league, _) = Reload(league, days[0]);
            Require(Lineups().Single().SequenceEqual(original) && Hint(days[0])[1].Contains("100% (1/1)") &&
                Hint(month)[2].Contains("100% (1/1)") && Empty(Hint(days[0].AddDays(-1))[1]),
                "Keep replay-only starters through a save, exclude future matches and roll the month forward.");
            PlayFpsMailFixture(league, days[1], 20274);
            string missing = Hint(month)[2];
            Require(Lineups() == null && (missing.Contains("记录不全") || missing.Contains("Incomplete records")) &&
                !missing.Contains("%") && Hint(days[0])[1].Contains("100% (1/1)"),
                "An incomplete month must not invent starters or hide earlier complete information.");
            Debug.Log("FPS appearance records passed: no match, replay-only reload and incomplete final lineup.");
        }

        internal static IEnumerator ValidateAppearanceDialogue()
        {
            ValidateFpsAppearanceRecords();
            var state = CreateLeague();
            var starter = RetirementLineup(state)[0];
            var market = ReadRegionalCup(state, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var generous = Activator.CreateInstance(choiceType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { 3, 3, 0, 0 }, null);
            var available = RegionalCupItems(InvokeRegionalCup(market, "Market", state.OpeningDate));
            var recruit = available.First(candidate =>
                (bool)DialogueField(InvokeRegionalCup(market, "Quote", candidate, state.OpeningDate, generous), "Accepted"));
            Require((bool)InvokeRegionalCup(market, "TrySign", recruit, state.OpeningDate, generous),
                "The test club must sign an actual free agent to rotate a starter out.");
            var substitute = RegionalCupItems(ReadRegionalCup(state, "Reserves")).Cast<Member>().Single();
            Require(starter.Contract.IsStarting && !substitute.Contract.IsStarting &&
                (bool)InvokeRegionalCup(state, "TryStartReserve", substitute, 0),
                "Moving a contracted starter to the bench must preserve the signed appearance guarantee.");
            var model = ReadRegionalCup(state, "TeamRelations");
            DateTime due = new(2017, 3, 1);
            foreach (var date in state.FriendlyFixtures.Select(item => item.Date.Date)
                .Concat(state.RegularFixtures.Select(item => item.Date.Date)).Distinct().Where(date => date < due).OrderBy(date => date))
            {
                if (date != state.OpeningDate && date.Day >= 25 && date.Month == 2)
                    Require(!DialogueNotices(model).Any(), "The prior month cannot emit the appearance complaint early.");
                state.AdvanceAiMatchesThrough(date);
                PlayRegionalGame(state, date, native: true, win: true);
                InvokeRegionalCup(model, "AdvanceThrough", date);
                yield return null;
            }
            InvokeRegionalCup(model, "AdvanceThrough", due.AddDays(-1));
            Require(!DialogueNotices(model).Any(), "The club must reach the original monthly trigger naturally.");
            InvokeRegionalCup(model, "AdvanceThrough", due);
            Require(DialogueNotices(model).Length == 1 &&
                ((Member)DialogueField(DialogueNotices(model)[0], "Member")).Id == starter.Id &&
                !(bool)InvokeRegionalCup(model, "HasWaitingEmotion", starter.Id),
                "Only the benched original starter should object after February's actual match results.");
            (state, _) = Reload(state, due);
            model = ReadRegionalCup(state, "TeamRelations");
            Require(DialogueNotices(model).Length == 1, "Pending original player dialogue must survive an ordinary v1 reload.");
            var (refusalBranch, _) = Reload(state, due);
            var refusal = ReadRegionalCup(refusalBranch, "TeamRelations");
            Require((bool)InvokeRegionalCup(refusal, "TryAnswerAppearance", DialogueNotices(refusal).Single(), false) &&
                (bool)InvokeRegionalCup(refusal, "HasDiscontent", starter.Id) &&
                !(bool)InvokeRegionalCup(refusal, "HasWaitingEmotion", starter.Id),
                "The original other reply must leave a discontent player ineligible for mediation.");
            var (refusalReloaded, _) = Reload(refusalBranch, due);
            Require(!DialogueNotices(ReadRegionalCup(refusalReloaded, "TeamRelations")).Any(),
                "A declined chat must stay removed after reloading.");
            var deferred = ReadRegionalCup(refusalReloaded, "TeamRelations");
            InvokeRegionalCup(deferred, "AdvanceThrough", due.AddDays(1));
            var followUp = InvokeRegionalCup(deferred, "LineupDialogueFor", starter.Id);
            var detailRow = ((string Caption, bool Angry, bool Waiting, int Days))InvokeRegionalCup(deferred,
                "LineupConcernOn", starter.Id);
            Require(followUp != null && (bool)DialogueField(followUp, "Reopened") && detailRow.Days == 59 &&
                detailRow.Caption.Contains("0/") && detailRow.Caption.Contains("40%") &&
                (bool)InvokeRegionalCup(deferred, "TryAnswerAppearance", followUp, true) &&
                !(bool)InvokeRegionalCup(deferred, "TryAnswerAppearance", followUp, true) &&
                InvokeRegionalCup(deferred, "LineupDialogueFor", starter.Id) == null,
                "After a real month on the bench, a deferred conversation can become one promise with the original target.");
            var (promised, _) = Reload(refusalReloaded, due.AddDays(1));
            Require((bool)InvokeRegionalCup(ReadRegionalCup(promised, "TeamRelations"), "PromisedPlayingTime", starter.Id),
                "Reopening must preserve the new promise without bringing back the HUD notification.");

            var canvas = new GameObject("Appearance Dialogue Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var sys = new GameObject("Appearance Dialogue Event System", typeof(EventSystem)).GetComponent<EventSystem>();
            try
            {
                int saved = 0;
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningAppearanceDialogueView", true);
                object view = null;
                view = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { sys, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                        (Action)(() =>
                        {
                            saved++;
                            InvokeRegionalCup(view, "Refresh", state);
                        }) }, null);
                // The production view instantiates under its coroutine owner. Use the real canvas here.
                foreach (RectTransform child in sys.transform.Cast<Transform>().ToArray())
                    child.SetParent(canvas.transform, false);
                InvokeRegionalCup(view, "Refresh", state);
                yield return null;

                Button FindButton(string name) => canvas.GetComponentsInChildren<Button>().Single(button => button.name == name);
                void Click(string name) => ClickButton(FindButton(name), sys, true);

                var trigger = FindButton("Original Player Dialogue Notifications");
                var point = HitControl(trigger.targetGraphic.rectTransform, trigger.gameObject, sys, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(trigger.gameObject, point, ExecuteEvents.pointerEnterHandler);
                yield return null;
                Click("Open Player Dialogue 0");
                float limit = Time.realtimeSinceStartup + 8;
                while (!canvas.GetComponentsInChildren<Button>().Any(button => button.name == "Player Dialogue Reply 0"))
                {
                    Require(Time.realtimeSinceStartup < limit, "The original member chat must reach the two original replies.");
                    yield return null;
                }
                yield return null;
                Require(FindButton("Player Dialogue Reply 0").GetComponentInChildren<TMP_Text>().text.Contains("尽力安排你出场") &&
                    FindButton("Player Dialogue Reply 1").GetComponentInChildren<TMP_Text>().text.Contains("我们下次再谈"),
                    "Both mouse choices must use the original player dialogue copy.");
                Click("Player Dialogue Reply 0");
                limit = Time.realtimeSinceStartup + 8;
                while (!canvas.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Player Dialogue"))
                {
                    Require(Time.realtimeSinceStartup < limit, "The original response must reach the authored result and confirm.");
                    yield return null;
                }
                yield return null;
                Require(saved == 1 && DialogueNotices(model).Length == 0 &&
                    (bool)InvokeRegionalCup(model, "HasWaitingEmotion", starter.Id),
                    "The actual answer must enter observation and checkpoint once when the original conversation ends.");
                Click("Confirm Player Dialogue");
                (state, _) = Reload(state, due);
                model = ReadRegionalCup(state, "TeamRelations");
                var organizer = RetirementLineup(state).First(member =>
                    (string)InvokeRegionalCup(model, "ParticipantBlock", 101, starter.Id, false, member.Id) == "");
                Require((bool)InvokeRegionalCup(model, "TryStart", 101, new[] { organizer.Id, starter.Id }, due),
                    "The naturally observed member from the loaded chat must now be eligible for mediation under original activity 101.");
                (state, _) = Reload(state, due);
                model = ReadRegionalCup(state, "TeamRelations");
                InvokeRegionalCup(model, "AdvanceThrough", due.AddDays(1));
                var report = TeamReport(model, due.AddDays(1), 101);
                var detail = ReadRegionalCup(report, "Mediation");
                Require((bool)DialogueField(detail, "GreatSuccess") || (bool)DialogueField(detail, "MadeAngry") ||
                    (int)DialogueField(detail, "DaysRemaining") >= 60,
                    "Mediation must settle the original concern using its existing rule and exact activity duration.");
                Debug.Log("Original appearance dialogue Play Mode validated: February native matches, active contract role, March trigger, two original replies, real mouse and typed dialogue, observation, mediation and v1 checkpoints.");
            }
            finally
            {
                Object.Destroy(sys.gameObject);
                Object.Destroy(canvas);
            }
        }

        private static object[] DialogueNotices(object model) =>
            RegionalCupItems(ReadRegionalCup(model, "AppearanceDialogues")).ToArray();

        private static object DialogueField(object item, string name) =>
            item.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(item);
    }
}
