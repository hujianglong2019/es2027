using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using PlayerFixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningMobaSeriesValidation
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static IEnumerator Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Series Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = CreateLeague(config, club);
            var fixture = InstallSeriesFixture(league, 3);
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var prefab = Field<LegacyOpeningHomeView>(host, "homePrefab");
            var home = Object.Instantiate(prefab, host.transform, false);
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int originalLanguage = PlayerPrefs.GetInt(languageKey);
            try
            {
                PlayerPrefs.SetInt(languageKey, 0);
                home.Show(league);
                var wins = new[] { 0, 1, 0 };
                LegacyOpeningMobaMatchInput previous = null;
                home.SetMobaMatchRunner((input, complete) =>
                {
                    Require(input.GameNumber == league.GetMobaGames(fixture).Count + 1 && input.Fixture == fixture,
                        "The runner must receive the next game number of the same fixture.");
                    previous = input;
                    var clock = Finish(wins[input.GameNumber - 1]);
                    complete(new LegacyOpeningMobaMatchRunResult(clock, default, default));
                    return null;
                });
                Require(home.TryShowMatchDay(fixture.Date.Date, _ => false), "A BO3 fixture must use the standard pregame.");

                foreach (int game in Enumerable.Range(1, wins.Length))
                {
                    var overview = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                    var next = Field<Button>(overview, "startMatch");
                    next.onClick.Invoke();
                    next.onClick.Invoke();
                    next.onClick.Invoke();
                    var draftBoard = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                    var start = Field<Button>(draftBoard, "pass");
                    start.onClick.Invoke();
                    Require(start.IsInteractable(), "A completed series draft must enable the match runner.");
                    start.onClick.Invoke();
                    int frames = 0;
                    while (home.IsMobaMatchRunning && frames++ < 400)
                        yield return null;

                    var games = league.GetMobaGames(fixture);
                    bool decided = game == wins.Length;
                    Require(games.Count == game && games[^1].GameNumber == game &&
                        (league.GetMobaResult(fixture) != null) == decided &&
                        !league.TryRecordMobaResult(previous, Finish(wins[game - 1]), default, default),
                        "Only one result can settle per game, and league standings wait for the series winner.");
                    var panel = home.transform.Find("MOBA Result/Result Panel");
                    var close = panel.Find("Close MOBA Result").GetComponent<Button>();
                    string Score() => LegacyMobaNativeClubValidation.DisplayedScore(panel);
                    Require(panel.gameObject.activeInHierarchy &&
                        Score() == (game == 1 ? "1 : 0" : game == 2 ? "1 : 1" : "2 : 1") &&
                        close.GetComponentInChildren<Text>().text == (decided ? "返回" : "下一局"),
                        "Each game report must show the current series score and the appropriate action.");
                    if (game == 2)
                    {
                        panel.Find("Previous Game").GetComponent<Button>().onClick.Invoke();
                        Require(panel.Find("Match Details").GetComponent<Text>().text.Contains("第 1 局") && Score() == "1 : 0",
                            "The report must switch back to the first game's details.");
                        PlayerPrefs.SetInt(languageKey, 1);
                        panel.Find("Next Game").GetComponent<Button>().onClick.Invoke();
                        Require(panel.Find("Match Details").GetComponent<Text>().text.Contains("Game 2") &&
                            panel.Find("Outcome").GetComponent<Text>().text == "Game · Defeat" && Score() == "1 : 1",
                            "Reading the second game in English must preserve the tied series score.");
                        PlayerPrefs.SetInt(languageKey, 0);
                        CheckRestoredGames(config, club, league, fixture, 2);
                    }
                    close.onClick.Invoke();
                }
                CheckRestoredGames(config, club, league, fixture, 3);
                Require(!home.TryShowMatchDay(fixture.Date.Date, _ => false),
                    "After the winner is known no extra game may open.");

                var sweepLeague = CreateLeague(config, club);
                var sweep = InstallSeriesFixture(sweepLeague, 5);
                for (int game = 1; game <= 3; game++)
                {
                    var draft = sweepLeague.CreateDueMobaDraft(sweep.Date, _ => false);
                    var input = CompleteDraft(draft);
                    Require(input.GameNumber == game && sweepLeague.TryRecordMobaResult(input, Finish(1), default, default),
                        "A BO5 may advance up to the third win.");
                }
                Require(sweepLeague.GetMobaGames(sweep).Count == 3 && sweepLeague.GetMobaResult(sweep)?.WinnerSide == 1 &&
                    sweepLeague.GetDuePlayerFixture(sweep.Date, _ => false) == null,
                    "A BO5 sweep must finish at 0:3.");
                ValidateRoundEntry(sweepLeague, sweep);
                Debug.Log("MOBA series flow passed: BO3 2:1 with per-game reports and reload, BO5 0:3 with an early finish.");
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(languageKey, originalLanguage);
                else
                    PlayerPrefs.DeleteKey(languageKey);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        internal static void ValidateMatchSettlement()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Series Settlement", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = CreateLeague(config, club);
            var fixture = InstallSeriesFixture(league, 3);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, true);
            var mail = typeof(LegacyOpeningLeague).GetProperty("MatchMail", PrivateInstance).GetValue(league);
            var record = mail.GetType().GetMethod("RecordResult", PrivateInstance);
            var visible = mail.GetType().GetMethod("Visible", PrivateInstance);
            var earned = mail.GetType().GetProperty("EarnedCredit", PrivateInstance);
            long balance = league.Balance;
            for (int game = 1; game <= 3; game++)
            {
                var draft = league.CreateDueMobaDraft(fixture.Date, _ => false);
                var input = CompleteDraft(draft);
                Require(league.TryRecordMobaResult(input, Finish(game == 2 ? 1 : 0), default, default),
                    "The BO3 cash test must store all three real series positions.");
                record.Invoke(mail, new object[] { fixture });
                var letters = ((IEnumerable)visible.Invoke(mail, new object[] { fixture.Date })).Cast<object>().ToArray();
                Require(letters.Length == (game == 3 ? 1 : 0) && league.Balance == balance,
                    "Only a decided BO3 may prepare its 801 and funds stay pending until it is confirmed.");
                if (game == 3)
                {
                    var acknowledge = mail.GetType().GetMethod("TryAcknowledge", PrivateInstance);
                    Require((bool)acknowledge.Invoke(mail, new[] { letters[0] }) &&
                        !(bool)acknowledge.Invoke(mail, new[] { letters[0] }) &&
                        (int)earned.GetValue(mail) == 3 && league.Balance == balance + 500,
                        "A completed 2-1 BO3 must pay one level-two win and three credits.");
                }
            }
            Debug.Log("MOBA match finance passed: a 2-1 BO3 produces one 801, one receipt and three credits.");
        }

        internal static void ValidateHealthForLineupChange()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Series Health", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = CreateLeague(config, club);
            var signing = LegacyOpeningRegularSeasonValidation.SignAgingReserve(league);
            var fixture = InstallSeriesFixture(league, 3);
            var injuries = typeof(LegacyOpeningLeague).GetProperty("Injuries", PrivateInstance).GetValue(league);
            var getHealth = injuries.GetType().GetMethod("GetHealth", PrivateInstance);
            float Physical(int id)
            {
                object health = getHealth.Invoke(injuries, new object[] { id });
                return (float)health.GetType().GetProperty("Physical", PrivateInstance).GetValue(health);
            }
            void Play(LegacyOpeningMobaMatchInput match)
            {
                LegacyOpeningMobaMatchRunResult? result = null;
                var runner = LegacyMobaNativeRunner.Run(match, completed => result = completed);
                while (runner.MoveNext()) { }
                Require(result.HasValue && league.TryRecordMobaResult(match, Finish(0),
                    result.Value.Player, result.Value.Opponent, result.Value.Statistics),
                    "Record the native scorecard for each game of the test series.");
            }

            // Template 2999999 has no initial skills. Bench a skilled player for game one
            // so a disabled, then reactivated, skill cannot pass as an empty loadout.
            var baseline = CompleteDraft(league.CreateDueMobaDraft(fixture.Date, _ => false));
            int lane = (int)baseline.Player.Starters.First(p => p.SelectedSkillEffectId > 0 && p.HeroSkillLevel > 0).Lane;
            var starters = league.Teams.Single(team => team.Id == fixture.Team1Id).Members;
            var reserve = starters[lane];
            var retained = starters[(lane + 1) % starters.Count];
            var substitute = typeof(LegacyOpeningLeague).GetMethod("TryStartReserve", PrivateInstance);
            var reserves = typeof(LegacyOpeningLeague).GetProperty("Reserves", PrivateInstance);
            void Start(LegacyOpeningLeague.LeagueMember player)
            {
                // Game-one development can replace the LeagueMember. Use the same current
                // reserve that the lineup picker would pass, never the pre-match instance.
                var bench = (IEnumerable<LegacyOpeningLeague.LeagueMember>)reserves.GetValue(league);
                var current = bench.SingleOrDefault(member => member.Id == player.Id);
                Require(current != null && (bool)substitute.Invoke(league, new object[] { current, lane }),
                    $"Cannot bring member {player.Id} off the bench in lane {lane} after {league.GetMobaGames(fixture).Count} games.");
            }
            Start(signing);
            var first = CompleteDraft(league.CreateDueMobaDraft(fixture.Date, _ => false));
            int outgoing = first.Player.Starters[lane].MemberId;
            Play(first);
            Require(outgoing == signing.Id && Physical(outgoing) == 100f && Physical(retained.Id) == 100f,
                "An unfinished series must leave both starters' health untouched.");
            Start(reserve);
            var relations = typeof(LegacyOpeningLeague).GetProperty("TeamRelations", PrivateInstance).GetValue(league);
            var morale = relations.GetType().GetMethod("GetMorale", PrivateInstance);
            void SetMorale(float value)
            {
                float current = (float)morale.Invoke(relations, new object[] { reserve.Id });
                relations.GetType().GetMethod("GrantCupMorale", PrivateInstance).Invoke(relations,
                    new object[] { reserve.Id, value - current });
            }
            SetMorale(-4f);
            var preview = league.CreateDueMobaDraft(fixture.Date, _ => false);
            var healthy = CompleteDraft(preview).Player.Starters[lane];
            // Change only the injury, holding morale, lane and training history fixed.
            injuries.GetType().GetMethod("AdvanceTo", PrivateInstance).Invoke(injuries, new object[] { fixture.Date.Date });
            var conditions = Field<IDictionary>(injuries, "players");
            var rowType = injuries.GetType().GetNestedType("PlayerState", BindingFlags.NonPublic);
            var row = Activator.CreateInstance(rowType, PrivateInstance, null, new object[] { reserve.Id }, null);
            var channel = rowType.GetField("channel");
            channel.SetValue(row, Enum.Parse(channel.FieldType, "Mental"));
            rowType.GetField("injuryId").SetValue(row, 1);
            rowType.GetField("mental").SetValue(row, 0f);
            conditions[reserve.Id] = row;
            // The fixture predates a normal clinic build. Supply the room only, then use the real payment path.
            var construction = typeof(LegacyOpeningLeague).GetProperty("Construction", PrivateInstance).GetValue(league);
            Field<IDictionary<string, int>>(construction, "levels")["HealthCenter"] = 1;
            var quote = injuries.GetType().GetMethod("QuoteTreatment", PrivateInstance);
            object Quote() => quote.Invoke(injuries, new object[] { reserve.Id, fixture.Date.Date });
            var treatment = Quote();
            var treat = injuries.GetType().GetMethod("TryTreat", PrivateInstance);
            bool Treat() => (bool)treat.Invoke(injuries, new[] { treatment });
            bool InTreatment()
            {
                object health = getHealth.Invoke(injuries, new object[] { reserve.Id });
                return (bool)health.GetType().GetProperty("Treated", PrivateInstance).GetValue(health) && Quote() == null;
            }
            long balance = league.Balance;
            Require(treatment != null && Treat() && InTreatment() && !Treat() &&
                league.Balance == balance - Field<long>(treatment, "cost"),
                "An injured starter can receive one paid course without instantly recovering.");
            var injured = preview.CreateMatchInput(1729).Player.Starters[lane];
            var bonuses = injured.GetType().GetProperty("MoraleBonuses", PrivateInstance);
            var originalBonuses = (System.Collections.Generic.IEnumerable<float>)bonuses.GetValue(healthy);
            Require(injured.MemberId == reserve.Id && injured.SelectedSkillEffectId > 0 &&
                injured.HeroSkillLevel > 0 && injured.ActiveSkillEffectId == 0 &&
                originalBonuses.SequenceEqual((System.Collections.Generic.IEnumerable<float>)bonuses.GetValue(injured)) &&
                injured.Abilities.SequenceEqual(healthy.Abilities),
                "Bad morale disables the skill. Treatment must not apply another match penalty.");
            Start(signing);
            var withdrawn = CompleteDraft(league.CreateDueMobaDraft(fixture.Date, _ => false)).Player.Starters[lane];
            Require(InTreatment() && withdrawn.MemberId == outgoing && withdrawn.Abilities.SequenceEqual(first.Player.Starters[lane].Abilities) &&
                league.GetMobaGames(fixture).Count == 1, "Restoring the starter cannot inherit the reserve's penalties or play game two.");
            Start(reserve);
            SetMorale(-5f);
            var second = CompleteDraft(league.CreateDueMobaDraft(fixture.Date, _ => false));
            var returned = second.Player.Starters[lane];
            Require(InTreatment() && returned.MemberId == reserve.Id && returned.HeroId == injured.HeroId &&
                returned.HeroSkillLevel == Math.Max(0, injured.HeroSkillLevel - 1) &&
                returned.ActiveSkillEffectId == injured.SelectedSkillEffectId &&
                returned.Abilities.SequenceEqual(preview.CreateMatchInput(1729).Player.Starters[lane].Abilities),
                "Starting the injured reserve again at Poor morale must lower mastery and restore the selected effect.");
            var finalFive = league.Teams.Single(team => team.Id == fixture.Team1Id).Members.Take(5).ToArray();
            var before = finalFive.ToDictionary(member => member.Id, member => Physical(member.Id));
            float Expected(LegacyOpeningLeague.LeagueMember member)
            {
                int age = fixture.Date.Year - member.Draft.PlayerIdentity.BirthDate.Year;
                float endurance = member.Draft.BodyEndurance * Math.Max(0f, 1f - .2f * Math.Max(0, age - 23));
                return Math.Max(0f, before[member.Id] - (4f + 6f * (100f - endurance) / 100f));
            }
            Play(second);
            // EMTeam.EndMatch iterates members[0..4] once after the series is decided.
            Require(InTreatment() && second.Player.Starters[lane].MemberId == reserve.Id && league.GetMobaResult(fixture) != null &&
                finalFive.Length == 5 && before.ContainsKey(reserve.Id) && before.ContainsKey(retained.Id) &&
                !before.ContainsKey(outgoing) && Physical(outgoing) == 100f &&
                finalFive.All(member => Math.Abs(Physical(member.Id) - Expected(member)) < .0001f),
                "The five final starters pay once. The withdrawn first-game starter retains his fitness.");
        }

        private static LegacyOpeningMobaMatchInput CompleteDraft(LegacyOpeningMobaDraft draft, int seed = 1729)
        {
            var random = new System.Random(seed);
            draft.PassRemainingTurns();
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            return draft.CreateMatchInput(seed);
        }

        private static LegacyMobaMatchClock Finish(int winner)
        {
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(winner == 1, winner == 0, 0, 0);
            return clock;
        }

        // Use real drafts with controlled end states. Only the results are restored because this
        // editor-only schedule is deliberately different from the opening league's BO1 calendar.
        internal static void ValidateDeciders()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Series Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            foreach (int length in new[] { 3, 5 })
            {
                var league = CreateLeague(config, club);
                var fixture = InstallSeriesFixture(league, length);
                var winners = new List<int>();
                var replay = typeof(LegacyOpeningMobaResult).GetProperty("Replay", PrivateInstance);
                var canReplay = typeof(LegacyOpeningMobaResult).GetProperty("CanReplay", PrivateInstance);
                var capture = replay.PropertyType.GetConstructor(PrivateInstance, null, new[] { typeof(LegacyOpeningMobaMatchInput) }, null);
                const int firstSeed = 1729;
                for (int number = 1; number <= length; number++)
                {
                    bool decider = number == length;
                    if (decider)
                    {
                        (league, fixture) = CheckRestoredGames(config, club, league, fixture, winners.Count);
                        ValidateRoundEntry(league, fixture);
                    }
                    // Distinct game seeds expose reordered or repeated records on reload.
                    int seed = firstSeed + number - 1;
                    var input = CompleteDraft(league.CreateDueMobaDraft(fixture.Date, _ => false), seed);
                    Require(input.GameNumber == number && input.Fixture == fixture,
                        $"BO{length} must resume at game {number}.");
                    if (decider)
                    {
                        // Discard the preview, then verify the revised lineup and instructions reach a new draft.
                        var side = input.Player;
                        var ids = side.Starters.Select(member => member.MemberId).ToArray();
                        league.ExchangeMobaStarters(0, 2);
                        var team = league.Teams.Single(item => item.Id == fixture.Team1Id);
                        const LegacyOpeningMobaTactics.Instruction top = LegacyOpeningMobaTactics.Instruction.TopAttitude;
                        var tactics = team.MobaTactics;
                        tactics.SetInstructionOption(top, (tactics.GetInstructionOption(top) + 1) % 3);
                        input = CompleteDraft(league.CreateDueMobaDraft(fixture.Date, _ => false), seed);
                        Require(input.GameNumber == number && input.Player.Starters[0].MemberId == ids[2] &&
                            input.Player.Starters[2].MemberId == ids[0] && side.Starters[0].MemberId == ids[0] &&
                            input.Player.TeamInstructions[(int)top] == tactics.GetInstruction(top) &&
                            input.Player.TeamInstructions[(int)top] != side.TeamInstructions[(int)top] &&
                            input.Player.Starters[0].RecallHealthFraction != side.Starters[0].RecallHealthFraction,
                            "A revised decider must apply the swap and top lane instruction without mutating the first input.");
                    }
                    int winner = decider && length == 5 ? 1 : (number - 1) % 2;
                    winners.Add(winner);
                    Require(league.TryRecordMobaResult(input, Finish(winner), default, default) &&
                        !league.TryRecordMobaResult(input, Finish(1 - winner), default, default) &&
                        league.GetMobaGames(fixture).Select(item => item.WinnerSide).SequenceEqual(winners) &&
                        league.GetMobaGames(fixture).Select(item => item.Seed).SequenceEqual(Enumerable.Range(firstSeed, number)) &&
                        (league.GetMobaResult(fixture) != null) == decider,
                        $"BO{length} must record game {number} once and settle only on the deciding win.");
                    var games = league.GetMobaGames(fixture);
                    var current = games[^1];
                    if (number > 1)
                    {
                        replay.SetValue(current, replay.GetValue(games[0]));
                        Require(replay.GetValue(current) != null && !(bool)canReplay.GetValue(current),
                            "A later game cannot reuse game one's recording even without a scorecard.");
                    }
                    replay.SetValue(current, capture.Invoke(new object[] { input }));
                    Require((bool)canReplay.GetValue(current), "Each game must accept its own draft and seed.");
                }
                var (restored, final) = CheckRestoredGames(config, club, league, fixture, length);
                ValidateRoundEntry(restored, final);
                Require(restored.GetMobaGames(final).All(game => (bool)canReplay.GetValue(game)),
                    "Game identity must survive both the mid-series and completed checkpoint reloads.");
                Require(restored.GetMobaResult(final)?.WinnerSide == winners[^1] &&
                    restored.GetDuePlayerFixture(final.Date, _ => false) == null,
                    "A restored decider must not offer another game.");
            }
        }

        private static void ValidateRoundEntry(LegacyOpeningLeague league, PlayerFixture fixture)
        {
            var host = new GameObject("Series standings QA", typeof(RectTransform));
            try
            {
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningScheduleView", true);
                LegacyOpeningMobaResult opened = null;
                PlayerFixture entered = null;
                var schedule = Activator.CreateInstance(type, PrivateInstance, null, new object[]
                {
                    host.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    (Func<LegacyOpeningMobaResult, bool>)(result => { opened = result; return true; }), null, null, null
                }, null);
                void Call(string method, params object[] args) => type.GetMethod(method, PrivateInstance).Invoke(schedule, args);
                var due = league.GetDuePlayerFixture(fixture.Date, _ => false);
                Call("SetFixtureEntry", due, "Pregame", (Action<PlayerFixture>)(match => entered = match));
                Call("Show", league, fixture.Date.Date);
                Call("ToggleStandings");
                var table = host.transform.Find("Club Schedule/Schedule Panel/League Standings");
                var games = league.GetMobaGames(fixture);
                int wins = games.Count(game => game.WinnerSide == 0);
                var own = table.GetComponentsInChildren<Text>().Single(label => label.name == "First Club" &&
                    label.text == league.Teams.Single(team => team.Id == fixture.Team1Id).Name).transform.parent;
                var entry = table.Find("Round Pregame").GetComponent<Button>();
                var report = table.Find("Round Report").GetComponent<Button>();
                Require(own.Find("Round Score").GetComponent<Text>().text.Contains($"{wins}-{games.Count - wins}") &&
                    report.gameObject.activeInHierarchy && entry.gameObject.activeSelf == (due == fixture),
                    "The round must show the player's series score, last report and only a pending pregame.");
                if (due == fixture)
                {
                    entry.onClick.Invoke();
                    Require(entered == fixture, "A tied series must resume the same scheduled fixture.");
                }
                report.onClick.Invoke();
                Require(opened == games[^1] && !table.gameObject.activeInHierarchy &&
                    league.GetStandings(fixture.Date).Rows.Single(row => row.IsPlayer).Played == (due == fixture ? 0 : 1),
                    "A report must close the calendar and only a finished series counts in the table.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static (LegacyOpeningLeague, PlayerFixture) CheckRestoredGames(LegacyOpeningConfig config, LegacyOpeningLeague.ClubIdentity club,
            LegacyOpeningLeague source, PlayerFixture fixture, int played)
        {
            var restored = CreateLeague(config, club);
            var restoredFixture = InstallSeriesFixture(restored, fixture.BestOf);
            var saved = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", PrivateInstance)
                .Invoke(source, new object[] { fixture.Date });
            var reloaded = JsonUtility.FromJson(JsonUtility.ToJson(saved), saved.GetType());
            var records = Field<Array>(reloaded, "matchResults");
            foreach (var record in records)
                record.GetType().GetMethod("Restore", PrivateInstance).Invoke(record, new object[] { restored, fixture.Date.Date });
            var expected = source.GetMobaGames(fixture);
            var actual = restored.GetMobaGames(restoredFixture);
            var history = ((IEnumerable)typeof(LegacyOpeningLeague).GetMethod("GetMatchArchive", PrivateInstance)
                .Invoke(restored, new object[] { fixture.Date })).Cast<object>()
                .Where(row => ReferenceEquals(Field<LegacyOpeningMobaResult>(row, "Moba").Fixture, restoredFixture)).ToArray();
            Require(history.Length == played, "Partial and completed series must have one history row per game.");
            int blue = 0;
            for (int i = 0; i < history.Length; i++)
            {
                if (expected[i].WinnerSide == 0)
                    blue++;
                var row = history[i];
                var score = row.GetType().GetMethod("ScoreAfterGame", PrivateInstance).Invoke(row, new object[] { restored });
                Require(ReferenceEquals(Field<LegacyOpeningMobaResult>(row, "Moba"), actual[i]) &&
                    Equals(score, (blue, i + 1 - blue)), "Earlier games must not display the final series score.");
            }
            bool decided = expected.GroupBy(game => game.WinnerSide).Any(group => group.Count() > fixture.BestOf / 2);
            Require(actual.Count == played && actual.Select(game => (game.GameNumber, game.Seed, game.WinnerSide))
                .SequenceEqual(expected.Select(game => (game.GameNumber, game.Seed, game.WinnerSide))) &&
                (restored.GetMobaResult(restoredFixture) != null) == decided,
                "The checkpoint must serialize every played game and reload partial or decided results.");
            return (restored, restoredFixture);
        }

        private static LegacyOpeningLeague CreateLeague(LegacyOpeningConfig config, LegacyOpeningLeague.ClubIdentity club)
        {
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            league.SetMobaBanPickMode(LegacyOpeningMobaTactics.BanPickMode.FullAuto);
            return league;
        }

        // The opening leagues remain BO1. Install a series fixture only in this editor validation.
        private static PlayerFixture InstallSeriesFixture(LegacyOpeningLeague league, int bestOf)
        {
            var day = new DateTime(2017, 2, 3);
            var active = league.GetDuePlayerFixture(day, _ => false);
            var regular = active.RegularFixture.Value;
            var definition = (LegacyRegularSchedule.Fixture)typeof(LegacyRegularSchedule.Fixture)
                .GetConstructors(PrivateInstance).Single().Invoke(new object[] { regular.SeasonId, regular.MatchId, regular.RoundIndex,
                    regular.Team1Index, regular.Team2Index, regular.ScheduledClub1Id, regular.ScheduledClub2Id, bestOf, regular.Date });
            var fixture = (PlayerFixture)typeof(PlayerFixture).GetConstructor(PrivateInstance, null,
                new[] { typeof(LegacyRegularSchedule.Fixture), typeof(int), typeof(int) }, null)
                .Invoke(new object[] { definition, active.Team1Id, active.Team2Id });
            Field<IDictionary<DateTime, PlayerFixture>>(league, "firstPlayerFixtureByDay")[day] = fixture;
            return fixture;
        }

        private static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, PrivateInstance | BindingFlags.Public).GetValue(target);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
