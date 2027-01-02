using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaNativeClubValidation
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private const double TimeoutSeconds = 30;

        internal static IEnumerator Run()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var activeHome = host.GetComponentInChildren<LegacyOpeningHomeView>();
            Require(activeHome != null && Field<LegacyOpeningMobaMatchRunner>(activeHome, "matchRunner") != null,
                "The live club must register the production match runner.");

            var prefab = Bound<LegacyOpeningHomeView>(host, "homePrefab");
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Test Club", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            foreach (bool friendly in new[] { true, false })
            {
                var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
                league.SelectLeague(config.LeagueId);
                if (friendly)
                {
                    var edits = league.CapturePlayerEdits();
                    edits[0] = new LegacyOpeningLeague.PlayerEdit("  ", "  ", "  ", edits[0].Nation, edits[0].CustomFigure);
                    Require(league.ApplyPlayerEdits(edits) == LegacyOpeningLeague.PlayerEditRejection.None,
                        "The opening permits whitespace-only edited names.");
                }
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                league.ConfirmTeam();
                var home = Object.Instantiate(prefab, host.transform, false);
                try
                {
                    home.Show(league);
                    var day = friendly ? new DateTime(2017, 1, 22) : new DateTime(2017, 2, 3);
                    var fixture = league.GetDuePlayerFixture(day, _ => false);
                    Require(fixture is { BestOf: 1 } && fixture.IsFriendly == friendly,
                        "The configured opening must resolve the expected friendly or league BO1.");
                    if (friendly)
                    {
                        var opening = ContinueToPregame(home, league, day, requiredOpeningSponsors: true);
                        while (opening.MoveNext())
                            yield return opening.Current;
                    }
                    else
                    {
                        var player = league.Teams.Single(team => team.Id == fixture.Team1Id);
                        player.MobaTactics.SetInstructionOption(LegacyOpeningMobaTactics.Instruction.MidGank, 0);
                        Require(home.TryShowMatchDay(day, _ => false), "The first league fixture must open on February 3.");
                    }

                    LegacyOpeningMobaMatchInput started = null;
                    LegacyOpeningMobaMatchRunResult? reported = null;
                    var progress = new List<(int Tick, Totals Player, Totals Opponent)>();
                    home.SetMobaMatchRunner((input, done) =>
                    {
                        started = input;
                        return LegacyMobaNativeRunner.Run(input, result =>
                        {
                            reported = result;
                            done(result);
                        }, (clock, player, opponent) =>
                        {
                            progress.Add((clock.TickCount, player, opponent));
                            home.UpdateMobaMatchStatus(clock, player, opponent);
                        });
                    });

                    var prepare = Bound<Button>(home.GetComponentInChildren<LegacyOpeningMobaOverview>(), "startMatch");
                    Click(prepare);
                    Click(prepare);
                    Click(prepare);
                    var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                    Require(board != null, "The original start path must enter the actual draft.");
                    int seed = friendly ? 3947 : 1729;
                    typeof(LegacyOpeningMobaDraftBoard).GetField("random", Fields).SetValue(board, new System.Random(seed));
                    var start = Bound<Button>(board, "pass");
                    Click(start);
                    var draft = Field<LegacyOpeningMobaDraft>(board, "draft");
                    typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Fields).SetValue(draft, seed);
                    Require(draft.IsComplete && start.IsInteractable() && !home.IsMobaMatchRunning,
                        "Finishing BP must enable, but not activate, the native match.");
                    Click(start);
                    Require(home.IsMobaMatchRunning && !start.IsInteractable(),
                        "The final Start Match click must enter the production runner and lock the controls.");

                    bool scoreWasVisible = false;
                    double runUntil = Time.realtimeSinceStartupAsDouble + TimeoutSeconds;
                    while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < runUntil)
                    {
                        if (progress.Count > 0 && board != null && board.gameObject.activeInHierarchy)
                        {
                            var status = Bound<Text>(board, "turnTip");
                            string kills = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1 ? "Kills" : "击杀";
                            scoreWasVisible |= status != null && status.text.Contains(kills) && RendersFullLabel(status);
                        }
                        yield return null;
                    }
                    Require(!home.IsMobaMatchRunning && progress.Count > 1 && scoreWasVisible &&
                        started?.Fixture == fixture && started.Seed == seed,
                        "The production match must advance real ticks and show the live score before settlement.");
                    Require(started.Player.Starters.Select(starter => starter.HeroId).SequenceEqual(
                            draft.PlayerPicks.Select(pick => pick.Value.HeroId)) &&
                        started.Opponent.Starters.Select(starter => starter.HeroId).SequenceEqual(
                            draft.OpponentPicks.Select(pick => pick.Value.HeroId)),
                        "The actual game must use both drafted lineups.");
                    if (!friendly)
                        Require(started.Player.Starters.Select(starter => starter.HeroId).SequenceEqual(new[] { 13, 3, 15, 25, 23 }) &&
                            started.Opponent.Starters.Select(starter => starter.HeroId).SequenceEqual(new[] { 21, 18, 19, 10, 9 }) &&
                            started.Player.Starters.Select(starter => starter.ActiveSkillEffectId).SequenceEqual(new[] { 302, 104, 205, 201, 401 }) &&
                            started.Opponent.Starters.Select(starter => starter.ActiveSkillEffectId).SequenceEqual(new[] { 301, 204, 104, 303, 301 }),
                            "The seed-1729 league test must start the same champions and skills as the recorded starting fixture.");

                    var played = league.GetMobaResult(fixture);
                    Require(played != null && reported is { } finish && finish.Clock.Result.HasValue &&
                        played.WinnerSide == finish.Clock.Result.Value.WinnerSide && played.FinishedTick == finish.Clock.TickCount &&
                        played.Reason == finish.Clock.Result.Value.Reason && played.FinishedTick > LegacyMobaMatchClock.StartingTick &&
                        played.Player.Equals(finish.Player) && played.Opponent.Equals(finish.Opponent) && played.Seed == seed,
                        "The saved BO1 result must equal the native engine's final clock and team totals.");

                    Require(played.Reason == LegacyMobaMatchClock.EndReason.NexusDestroyed &&
                        played.Player.Kills + played.Opponent.Kills > 0 && played.Player.Towers + played.Opponent.Towers > 0,
                        "Both fixed opening fixtures must finish through actual hero and tower combat.");
                    Require(played.Statistics != null && played.Statistics == reported.Value.Statistics &&
                        played.Statistics.Player.Select(player => (player.MemberId, player.HeroId, player.Nickname))
                            .SequenceEqual(started.Player.Starters.Select(starter => (starter.MemberId, starter.HeroId, starter.Nickname))) &&
                        played.Statistics.Opponent.Select(player => (player.MemberId, player.HeroId, player.Nickname))
                            .SequenceEqual(started.Opponent.Starters.Select(starter => (starter.MemberId, starter.HeroId, starter.Nickname))),
                        "The settled statistics must come from the runner's ten actual starters.");
                    var scorecard = home.transform.Find("MOBA Result/Result Panel");
                    Require(scorecard != null && scorecard.gameObject.activeInHierarchy &&
                        !Bound<Button>(home, "continueButton").IsInteractable(),
                        "Finishing the game must open the result before the calendar can advance.");
                    ValidateScorecard(scorecard, played);
                    if (friendly)
                        Require(played.Statistics.Player[0].Nickname.Length == 0 &&
                            scorecard.Find("MOBA Scoreboard/Common/Statistics/team1/player1/name").GetComponent<Text>().text == "上单",
                            "An unnamed starter must still settle and appear under their actual lane.");
                    Click(scorecard.Find("Close MOBA Result").GetComponent<Button>());

                    var firstKill = progress.First(sample => sample.Player.Kills + sample.Opponent.Kills > 0);
                    if (!friendly)
                    {
                        const int originalFirstFightTick = 73;
                        var firstFightSample = progress.First(sample => sample.Tick >= originalFirstFightTick);
                        Require(firstKill.Tick == firstFightSample.Tick && firstKill.Player.Kills == 1 && firstKill.Opponent.Kills == 2,
                            "The first progress batch after the original tick-73 league fight must show blue 1, red 2.");
                        Require(played.FinishedTick == 578 && played.WinnerSide == 0 &&
                            played.Player.Equals(new Totals(14, 6, 0)) && played.Opponent.Equals(new Totals(8, 0, 0)),
                            "The original seed-1729 league fixture must end with the same winner, clock and totals.");
                        var blueTop = played.Statistics.Player[0];
                        Require(blueTop.Kills == 0 && blueTop.Deaths == 2 && blueTop.Assists == 5 &&
                            blueTop.LastHits == 255 && (int)blueTop.Gold == 5894,
                            "The seed-1729 blue top scorecard must show the original KDA, last hits and displayed gold.");

                        LegacyOpeningMobaMatchRunResult? repeated = null;
                        var repeatedProgress = new List<(int Tick, Totals Player, Totals Opponent)>();
                        var repeat = LegacyMobaNativeRunner.Run(started, result => repeated = result,
                            (clock, player, opponent) => repeatedProgress.Add((clock.TickCount, player, opponent)));
                        while (repeat.MoveNext())
                            yield return repeat.Current;
                        Require(repeated is { } second && second.Clock.Result.HasValue &&
                            second.Clock.Result.Value.WinnerSide == played.WinnerSide &&
                            second.Clock.Result.Value.Reason == played.Reason && second.Clock.TickCount == played.FinishedTick &&
                            progress.SequenceEqual(repeatedProgress),
                            "The same BP and seed must reproduce the match's progress and result.");
                    }

                    Click(Bound<Button>(home, "dateButton"));
                    var schedule = home.transform.Find("Club Schedule/Schedule Panel");
                    var scheduleDay = schedule.Find("Days").GetChild(GridIndex(day));
                    var scoreCell = scheduleDay.Find("Text_Score").GetComponent<Text>();
                    var kickoff = scheduleDay.Find("Kickoff").GetComponent<Text>();
                    string score = played.WinnerSide == 0 ? "1-0" : "0-1";
                    Require(scoreCell.isActiveAndEnabled && scoreCell.text == score && RendersFullLabel(scoreCell) &&
                        kickoff.text.Contains(":") && !kickoff.text.Contains(score) && RendersFullLabel(kickoff),
                        "Show the actual BO1 result beside the crest and leave the kickoff time on its own line.");
                    var standings = LegacyOpeningStandingsValidation.Check(league, day, played);
                    LegacyOpeningStandingsValidation.CheckView(schedule, league, standings, played);
                    Click(scheduleDay.GetComponent<Button>());
                    Require(!schedule.gameObject.activeInHierarchy && scorecard.gameObject.activeInHierarchy,
                        "Choosing a played fixture on the calendar must reopen the scorecard.");
                    ValidateScorecard(scorecard, played);
                    Click(scorecard.Find("Close MOBA Result").GetComponent<Button>());

                    var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Fields)
                        .Invoke(league, new object[] { day });
                    var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
                    var (restored, restoredDay) = ((LegacyOpeningLeague, DateTime))saved.GetType()
                        .GetMethod("Restore", Fields).Invoke(saved, null);
                    var restoredFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                        .GetMethod("GetScheduledPlayerFixture", Fields).Invoke(restored, new object[] { day });
                    var restoredResult = restored.GetMobaResult(restoredFixture);
                    Require(restoredDay == day && restoredResult?.WinnerSide == played.WinnerSide &&
                        restoredResult.FinishedTick == played.FinishedTick && restoredResult.Player.Equals(played.Player) &&
                        restoredResult.Opponent.Equals(played.Opponent) && restoredResult.Statistics != null &&
                        restoredResult.Statistics.Player.SequenceEqual(played.Statistics.Player) &&
                        restoredResult.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                        restored.GetDuePlayerFixture(day, _ => false) == null &&
                        !home.TryShowMatchDay(day, _ => false),
                        "The saved settled fixture must never reappear as the next available match.");
                    var restoredStandings = restored.GetStandings(day);
                    Require(restoredStandings.SettledMatches == standings.SettledMatches &&
                        restoredStandings.Rows.SequenceEqual(standings.Rows),
                        "The actual result must reconstruct identical season standings after a save round trip.");
                    LegacyOpeningStandingsValidation.CheckRestoredAiMatches(league, restored, day);
                    if (!friendly)
                    {
                        var checkpointType = saved.GetType();
                        checkpointType.GetField("aiMatchResults").SetValue(saved, null);
                        var (oldSave, oldDay) = ((LegacyOpeningLeague, DateTime))checkpointType.GetMethod("Restore", Fields)
                            .Invoke(saved, null);
                        Require(oldDay == day && oldSave.GetStandings(day).SettledAiMatches == 5 &&
                            oldSave.AdvanceAiMatchesThrough(day) == 0,
                            "A checkpoint from before AI simulation must fill its missing fixtures once.");
                        LegacyOpeningStandingsValidation.CheckRestoredAiMatches(league, oldSave, day);
                    }
                    var next = league.GetNextPlayerFixture(day, _ => false);
                    Require(next != null && next.Date.Date > day, "The calendar must provide the next scheduled fixture.");
                    var following = ContinueToPregame(home, league, next.Date.Date, requiredMatchResult: true);
                    while (following.MoveNext())
                        yield return following.Current;
                    if (!friendly)
                    {
                        var afterContinue = league.GetStandings(next.Date);
                        Require(afterContinue.SettledAiMatches == 10 && afterContinue.SettledMatches == 11 &&
                            league.GetStandings(day).Rows.SequenceEqual(standings.Rows),
                            "Continue must settle the next day's five AI fixtures without rewriting the first round.");
                    }
                    var firstTower = progress.First(sample => sample.Player.Towers + sample.Opponent.Towers > 0);
                    Debug.Log(FormattableString.Invariant(
                        $"Native BO1 club flow passed for {day:yyyy-MM-dd} (seed {seed}, tick {played.FinishedTick}, {score}, {played.Reason}). Kills {played.Player.Kills}-{played.Opponent.Kills}, towers {played.Player.Towers}-{played.Opponent.Towers}, dragons {played.Player.Dragons}-{played.Opponent.Dragons}. First nonzero samples: kills tick {firstKill.Tick}, towers tick {firstTower.Tick}."));
                }
                finally
                {
                    home.gameObject.SetActive(false);
                    Object.Destroy(home.gameObject);
                }
            }
        }

        internal static string DisplayedScore(Transform panel)
        {
            var board = panel.Find("MOBA Scoreboard");
            string Side(int side) => board.Find($"Score{side}").GetComponent<Text>().text;
            return Side(1) + " : " + Side(2);
        }
        private static void ValidateScorecard(Transform panel, LegacyOpeningMobaResult result)
        {
            Canvas.ForceUpdateCanvases();
            var outcome = panel.Find("Outcome").GetComponent<Text>();
            var duration = panel.Find("Match Details").GetComponent<Text>();
            int seconds = result.FinishedTick * LegacyMobaMatchClock.SecondsPerTick;
            string expectedTime = FormattableString.Invariant($"{seconds / 60:00}:{seconds % 60:00}");
            Require(outcome.text == (result.WinnerSide == 0 ? "胜利" : "失败") && RendersFullLabel(outcome) &&
                duration.text.Contains(expectedTime) && RendersFullLabel(duration),
                "The scorecard must visibly show the terminal outcome and actual match clock.");
            ValidateScorecardSide(panel.Find("MOBA Scoreboard/Common/Statistics/team1"), result.Statistics.Player);
            ValidateScorecardSide(panel.Find("MOBA Scoreboard/Common/Statistics/team2"), result.Statistics.Opponent);
        }

        private static void ValidateScorecardSide(Transform table, IReadOnlyList<LegacyOpeningMobaResult.PlayerStatistics> players)
        {
            for (int i = 0; i < players.Count; i++)
            {
                var row = table.Find($"player{i + 1}");
                var player = players[i];
                Text Column(string key) => row.Find(key).GetComponent<Text>();
                var name = Column("name");
                var lastHits = Column("LastHit");
                var gold = Column("Eco");
                Require(row.Find("HeroIcon").GetComponent<Image>().sprite != null &&
                    (string.IsNullOrWhiteSpace(player.Nickname) || name.text == player.Nickname) &&
                    Column("k").text == player.Kills.ToString(CultureInfo.InvariantCulture) &&
                    Column("d").text == player.Deaths.ToString(CultureInfo.InvariantCulture) &&
                    Column("a").text == player.Assists.ToString(CultureInfo.InvariantCulture) &&
                    lastHits.text == player.LastHits.ToString(CultureInfo.InvariantCulture) &&
                    gold.text == ((int)player.Gold).ToString("N0", CultureInfo.InvariantCulture) &&
                    RendersFullLabel(name) && RendersFullLabel(lastHits) && RendersFullLabel(gold),
                    "Each drafted starter must have a visible portrait and their own final statistics.");
            }
        }

        private static IEnumerator ContinueToPregame(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            DateTime day, bool requiredOpeningSponsors = false, bool requiredMatchResult = false)
        {
            var advance = Bound<Button>(home, "continueButton");
            var dateProperty = typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Fields);
            var openingSponsorDay = league.OpeningDate.AddDays(1);
            bool signedOpeningSponsor = false, acknowledgedOpeningCupSponsor = false, acknowledgedResult = false;
            double deadline = Time.realtimeSinceStartupAsDouble + TimeoutSeconds;
            while (!ShowsDueMatch(home, day) && Time.realtimeSinceStartupAsDouble < deadline)
            {
                Button MailAction(string name) => home.GetComponentInChildren<LegacyOpeningMailbox>()?
                    .GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == name && button.IsInteractable());

                var currentDay = (DateTime)dateProperty.GetValue(home);
                if (MailAction("Confirm League Sponsor Mail") is { } sign)
                {
                    long before = league.Balance;
                    Click(MailAction("Sign Sponsor Mail Offer 0"));
                    Click(sign);
                    Require(league.Balance > before && !sign.IsInteractable(),
                        "Choosing and confirming an original league sponsor must actually sign the contract.");
                    signedOpeningSponsor |= currentDay == openingSponsorDay;
                }
                else if (MailAction("Confirm Cup Sponsor Mail") is { } cup)
                {
                    Click(cup);
                    acknowledgedOpeningCupSponsor |= currentDay == openingSponsorDay;
                }
                else if (MailAction("Confirm Match Result Mail") is { } result)
                {
                    Click(result);
                    acknowledgedResult = true;
                }
                else if ((MailAction("Confirm Match Analysis Mail") ?? MailAction("Acknowledge Player Health Mail") ??
                    MailAction("Acknowledge Social Mail")) is { } mail)
                    Click(mail);
                else if (advance.IsInteractable())
                    Click(advance);
                yield return null;
            }

            if (!ShowsDueMatch(home, day))
            {
                DateTime currentDay = (DateTime)dateProperty.GetValue(home);
                string actions = string.Join(", ", home.GetComponentsInChildren<Button>()
                    .Where(button => button.IsInteractable()).Select(button => button.name));
                throw new InvalidOperationException(
                    $"Expected the {day:yyyy-MM-dd} pregame after required mail. Stopped {currentDay:yyyy-MM-dd}: {actions}.");
            }
            Require(!requiredOpeningSponsors || signedOpeningSponsor && acknowledgedOpeningCupSponsor,
                "The first friendly must follow both real sponsorship responses on the day after opening.");
            Require(!requiredMatchResult || acknowledgedResult,
                "Advancing to the next fixture must acknowledge the finished match's real result letter.");
        }

        private static bool ShowsDueMatch(LegacyOpeningHomeView home, DateTime date)
        {
            var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            return pregame != null && Bound<Button>(pregame, "startMatch").gameObject.activeInHierarchy &&
                Bound<Text>(home, "date").text == date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        private static int GridIndex(DateTime day)
        {
            var month = new DateTime(day.Year, day.Month, 1);
            return day.Day - 1 + (int)month.DayOfWeek;
        }

        private static void Click(Button button)
        {
            Require(button != null && button.isActiveAndEnabled && button.IsInteractable(),
                $"The expected original button is unavailable: {button?.name}.");
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current)
                { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        }

        private static bool RendersFullLabel(Text label)
        {
            using var generator = new TextGenerator();
            return label.isActiveAndEnabled && generator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size)) &&
                generator.characterCountVisible >= label.text.Length;
        }

        private static T Bound<T>(Object owner, string property) where T : Object =>
            (T)new SerializedObject(owner).FindProperty(property).objectReferenceValue;

        private static T Field<T>(object owner, string field) =>
            (T)owner.GetType().GetField(field, Fields).GetValue(owner);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
