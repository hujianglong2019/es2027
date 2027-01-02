using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateFpsMatchMail()
        {
            const string language = "ESC2027.Language";
            const string currency = "currency";
            var settings = new[] { language, currency }.Select(key =>
                (key, exists: PlayerPrefs.HasKey(key), value: PlayerPrefs.GetInt(key))).ToArray();
            try
            {
                foreach (var setting in settings)
                    PlayerPrefs.SetInt(setting.key, 0);
                var scenario = ValidateFpsMatchMailInChinese();
                using (scenario as IDisposable)
                    while (scenario.MoveNext())
                        yield return scenario.Current;
            }
            finally
            {
                foreach (var setting in settings)
                    if (setting.exists)
                        PlayerPrefs.SetInt(setting.key, setting.value);
                    else
                        PlayerPrefs.DeleteKey(setting.key);
            }
        }

        private static IEnumerator ValidateFpsMatchMailInChinese()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS mail", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            league.WelcomeMail.MarkRead();
            league.Settings.SetEmailEnabled(Email.LeagueSponsorGet, false);
            league.Settings.SetEmailEnabled(Email.MatchResult, true);
            league.Settings.SetEmailAutoConfirmed(Email.MatchResult, false);
            league.Settings.SetEmailEnabled(Email.MatchPreAnalyze, true);
            league.Settings.SetEmailAutoConfirmed(Email.MatchPreAnalyze, false);

            var days = league.FriendlyFixtures.Select(fixture => fixture.Date.Date).Append(new DateTime(2017, 2, 3)).ToArray();
            InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "AdvanceThrough", days[0].AddDays(-1));
            var friendly = PlayFpsMailFixture(league, days[0], 20272);
            Require(friendly.Fixture.IsFriendly && friendly.MapId == 4 && FpsMailCount(league, days[0].AddDays(-1)) == 0 &&
                FpsMailCount(league, days[0]) == 1 && (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                "The original 801 must be sent once on the played friendly date and await a response.");
            long friendlyRevenue = friendly.WinnerTeamId == friendly.Fixture.Team1Id ? 100 : 50;
            long beforeFriendly = league.Balance;
            int beforeCredit = MatchMailCredit(league);
            Require(MatchMailAmounts(FpsLetter(league, days[0])) == (friendlyRevenue, 0L, 1),
                "The pending friendly must freeze the original receipt and one credit.");
            var (old, oldDay) = LoadPreMailFpsCheckpoint(league, days[0]);
            Require(oldDay == days[0] && FpsArchivedResult(old, oldDay).MapId == 4 && FpsMailCount(old, oldDay) == 0 &&
                !(bool)ReadRegionalCup(old, "MandatoryClubMailPending"),
                "Old FPS results must recover Train without generating mail for a historical fixture.");

            (league, _) = Reload(league, days[0]);
            var restoredFriendly = FpsArchivedResult(league, days[0]);
            Require(restoredFriendly.PlayerRounds == friendly.PlayerRounds && restoredFriendly.OpponentRounds == friendly.OpponentRounds &&
                restoredFriendly.Seed == friendly.Seed && (bool)ReadRegionalCup(FpsLetter(league, days[0]), "Pending"),
                "Both the match and pending letter must reopen from the current FPS checkpoint.");
            Require(league.Balance == beforeFriendly && MatchMailCredit(league) == beforeCredit &&
                MatchMailAmounts(FpsLetter(league, days[0])) == (friendlyRevenue, 0L, 1),
                "A pending result must restore its quote without crediting anything.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                Button ButtonNamed(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
                void Show(LegacyOpeningLeague state, DateTime day) => InvokeRegionalCup(home, "Show", state, day);

                Show(league, days[0]);
                Require(home.GetComponentsInChildren<Text>().Any(label => label.text == $"{friendly.PlayerRounds} - {friendly.OpponentRounds}"),
                    "801 must show the restored round score.");
                Require(ButtonNamed("Confirm Match Result Mail").IsInteractable(), "801 must offer settlement.");
                var receipt = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_GameEndResult");
                Require(receipt.Find("Credit/Content/Text").GetComponent<Text>().text == "× 1" &&
                    receipt.Find("Account/Mask1/Root/Match Revenue/Cost").GetComponent<Text>().text
                        .Contains(friendlyRevenue.ToString(CultureInfo.InvariantCulture)) &&
                    !receipt.Find("Exp").gameObject.activeSelf && !receipt.Find("SkillItem").gameObject.activeSelf,
                    "Show revenue and credit without inventing player growth for a score-only map.");
                Require(ButtonNamed("GameStat").IsInteractable() &&
                        !home.GetComponentsInChildren<Button>().Any(button => button.name == "GameVideo"),
                    "801 must offer archived statistics and hide recording when only the final score was saved.");
                ButtonNamed("GameStat").onClick.Invoke();
                var page = host.transform.Find("FPS Match Result");
                Require(page != null && page.Find("Score1").GetComponent<Text>().text == friendly.PlayerRounds.ToString() &&
                    page.Find("Common/FriendlyDetail/Team/Value").GetComponent<Text>().text == "2" &&
                    !page.Find("Common/FriendlyDetail/Pool").gameObject.activeSelf &&
                    page.Find("Score2").GetComponent<Text>().text == friendly.OpponentRounds.ToString(),
                    "Opening the FPS match from the restored 801 must show both archived scores.");
                page.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                yield return null;
                ((Button)ReadRegionalCup(home, "continueButton")).onClick.Invoke();
                Require((DateTime)ReadRegionalCup(home, "currentDate") == days[0],
                    "The unconfirmed FPS 801 must stop calendar advancement.");
                ButtonNamed("Confirm Match Result Mail").onClick.Invoke();
                ButtonNamed("Confirm Match Result Mail").onClick.Invoke();
                Require(league.Balance == beforeFriendly + friendlyRevenue && MatchMailCredit(league) == beforeCredit + 1,
                    "Repeated confirmation must credit cash and credit tokens exactly once.");
                (league, _) = Reload(league, days[0]);
                Require(!(bool)ReadRegionalCup(FpsLetter(league, days[0]), "Pending") &&
                    !(bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "Confirming the letter must persist and remove the calendar stop.");
                Require(league.Balance == beforeFriendly + friendlyRevenue && MatchMailCredit(league) == beforeCredit + 1,
                    "An acknowledged 801 must restore the same cash and credit.");

                league.Settings.SetEmailEnabled(Email.MatchResult, false);
                long beforeSuppressed = MatchClubFollowers(league, days[1]);
                PlayFpsMailFixture(league, days[1], 20273, archiveStatistics: true);
                Require(FpsMailCount(league, days[1]) == 1 && league.Balance == beforeFriendly + friendlyRevenue &&
                    MatchMailCredit(league) == beforeCredit + 1 && MatchClubFollowers(league, days[1]) == beforeSuppressed,
                    "Suppressing 801 must suppress both the cash and followers receipt.");

                league.Settings.SetEmailEnabled(Email.MatchResult, true);
                league.Settings.SetEmailAutoConfirmed(Email.MatchResult, true);
                var analysisDay = days[2].AddDays(-1);
                var upcoming = league.GetDuePlayerFixture(days[2], _ => false);
                Show(league, analysisDay.AddDays(-1));
                ((Button)ReadRegionalCup(home, "continueButton")).onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 8.0;
                while ((DateTime)ReadRegionalCup(home, "currentDate") < analysisDay && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require((DateTime)ReadRegionalCup(home, "currentDate") == analysisDay &&
                    (bool)ReadRegionalCup(FpsLetter(league, analysisDay), "Pending"),
                    "The real FPS calendar must stop on the day-prior analysis created by the Continue button.");
                (league, _) = Reload(league, analysisDay);
                Show(league, analysisDay);
                var preview = home.GetComponentsInChildren<RectTransform>().Single(rect => rect.name == "Content_PreGameAnelyze");
                string title = preview.Find("NextTeam/value").GetComponent<Text>().text;
                Require(title == $"下一场比赛 {league.Teams.Single(team => team.Id == upcoming.Team2Id).Name}" &&
                    Enumerable.Range(0, 5).All(slot => preview.Find("DetailMember/bg").GetChild(slot).Find("head").GetComponent<Image>().sprite != null) &&
                    preview.Find("KeyPlayer/bg/UICompetitionKDA/Kill/Value").GetComponent<Text>().text == "0.0" &&
                    ButtonNamed("Confirm Match Analysis Mail").IsInteractable(),
                    "The original 800 must open exactly one day before league play with the actual opponent, five portraits and no prior league kills.");
                ((Button)ReadRegionalCup(home, "continueButton")).onClick.Invoke();
                Require((DateTime)ReadRegionalCup(home, "currentDate") == analysisDay,
                    "The original FPS analysis must pause progression before the fixture until its confirmation.");
                ButtonNamed("Confirm Match Analysis Mail").onClick.Invoke();
                league.AdvanceAiMatchesThrough(days[2]);
                var official = PlayFpsMailFixture(league, days[2], 20274, archiveStatistics: true);
                long officialRevenue = official.WinnerTeamId == official.Fixture.Team1Id ? 500 : 200;
                long beforeOfficial = league.Balance;
                long beforeFans = MatchClubFollowers(league, days[2]);
                var fanRows = MatchFollowerRows(FpsLetter(league, days[2]));
                Require(fanRows.Length == 5 && fanRows.All(row => (int)ReadRegionalCup(row, "applied") == 0),
                    "The first native result must quote the five starters before paying followers.");
                Require(MatchMailAmounts(FpsLetter(league, days[2])) == (officialRevenue, 0L, 1),
                    "The first official level-two FPS result must use its original revenue.");
                Require(!official.Fixture.IsFriendly && FpsMailCount(league, days[2]) == 3,
                    "After re-enabling 801 the actual first league match must produce its own separate letter.");
                Show(league, days[2]);
                yield return null;
                yield return null;
                Require(!(bool)ReadRegionalCup(FpsLetter(league, days[2]), "Pending"),
                    "The original automatic response must confirm the FPS league result after opening it.");
                (league, _) = Reload(league, days[2]);
                Require(FpsMailCount(league, days[2]) == 3 && !(bool)ReadRegionalCup(FpsLetter(league, days[2]), "Pending") &&
                    !(bool)ReadRegionalCup(FpsLetter(league, analysisDay), "Pending"),
                    "Both replies and their separate analysis and result letters must survive the later checkpoint.");
                Require(league.Balance == beforeOfficial + officialRevenue && MatchMailCredit(league) == beforeCredit + 2 &&
                    MatchClubFollowers(league, days[2]) == beforeFans + fanRows.Sum(row => (int)ReadRegionalCup(row, "Quoted")),
                    "Automatic confirmation must settle cash, credit and followers once across reload.");
                var statistics = FpsArchivedResult(league, days[2]).Statistics;
                Require(statistics.FirstTeam.Name == club.Name && statistics.FirstTeam.BadgeFigure == club.BadgeFigure &&
                    statistics.Players.Select(FpsMailPlayerKey).SequenceEqual(official.Statistics.Players.Select(FpsMailPlayerKey)) &&
                    FpsArchivedResult(league, days[0]).Statistics == null,
                    "The checkpoint must restore all ten native statistic rows and preserve the earlier score-only fixture.");
                Show(league, days[2]);
                InvokeRegionalCup(home, "OpenEmail");
                ButtonNamed("GameStat").onClick.Invoke();
                page = host.transform.Find("FPS Match Result");
                var player = statistics.Players[0];
                var statisticsRow = page.Find("Common/Statistics/team1/player1");
                var division = league.LeagueOptions.Single(option => option.Id == official.Fixture.CompetitionId);
                var leaguePanel = page.Find("Common/LeagueDetail");
                Require(leaguePanel.Find("dk2/leagueIcon").GetComponent<Image>().sprite.name == division.Icon &&
                    leaguePanel.Find("Team/Value").GetComponent<Text>().text == division.ClubCount.ToString() &&
                    leaguePanel.Find("Pool").gameObject.activeSelf && !leaguePanel.Find("Region").gameObject.activeSelf,
                    "A restored league report uses the fixture division without a cup tier.");
                Require(statisticsRow.gameObject.activeInHierarchy && statisticsRow.Find("k").GetComponent<Text>().text == player.Kills.ToString() &&
                    statisticsRow.Find("Rating").GetComponent<Text>().text == player.Rating.ToString("0.00", CultureInfo.InvariantCulture),
                    "The 801 data button must reopen actual round statistics from the checkpoint without playing the match again.");
                statisticsRow.Find("name").GetComponent<Button>().onClick.Invoke();
                var profile = page.Find("FPS Report Profile");
                var fights = profile.Find("Map Player/Player Fights").GetComponent<Button>();
                Require(profile.Find("Map Player/Nickname").GetComponent<Text>().text == player.Nickname &&
                    !fights.IsInteractable() && !profile.Find("Map Player/Player Utility").GetComponent<Button>().IsInteractable() &&
                    !page.Find("Btn_Finish").GetComponent<Button>().IsInteractable() &&
                    profile.Find("Map Player/Starting Abilities").GetComponent<Text>().text == "",
                    "A stats-only map offers player details without inventing opening abilities or a recording.");
                profile.Find("Current Player/Btn_Close").GetComponent<Button>().onClick.Invoke();
                page.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                ValidateFpsAnalysisAi(league, days[2], 17729);
                var formerOpponent = statistics.Players.First(item => item.Side == 1);
                var sameOpponentKda = ((int, int, int))InvokeRegionalCup(league, "GetFpsMailSeasonKda",
                    FpsArchivedResult(league, days[2]).Fixture, formerOpponent.MemberId, days[2]);
                Require(sameOpponentKda == (formerOpponent.Kills / 2, formerOpponent.Deaths / 2, formerOpponent.Assists / 2),
                    "When the opposing starter played our club, the season forecast must use that actual archived result.");
                ValidateWinningMatchBonus(config, club);
                ValidateFollowerRules();
                Debug.Log("Original FPS 800/801 passed: linked native scorecard, series-day forecast and confirmation, original AI K/D/A, persisted replies, and old score-only Train save.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static LegacyOpeningFpsMatchResult PlayFpsMailFixture(LegacyOpeningLeague league, DateTime day, int seed,
            bool archiveStatistics = false, bool requireWin = false, bool managerInput = false)
        {
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            Require(fixture != null, $"An original FPS fixture must be due on {day:yyyy-MM-dd}.");
            var (player, opponent) = league.GetFpsLineups(fixture);
            var injuries = ReadRegionalCup(league, "Injuries");
            InvokeRegionalCup(injuries, "AdvanceTo", day.Date);
            (float Mental, float Physical) Fitness(int id)
            {
                var health = InvokeRegionalCup(injuries, "GetHealth", id);
                return ((float)ReadRegionalCup(health, "Mental"), (float)ReadRegionalCup(health, "Physical"));
            }
            var beforeMatch = player.ToDictionary(member => member.Id, member => Fitness(member.Id));
            LegacyFpsStarter[] Side(System.Collections.Generic.IEnumerable<LegacyOpeningLeague.LeagueMember> members) =>
                members.Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname, member.Draft.Abilities)).ToArray();
            var firstSide = Side(player);
            var secondSide = Side(opponent);
            LegacyFpsMatchInput input = null;
            LegacyFpsMatchSimulation simulation = null;
            LegacyFpsMatchFrame frame = null;
            for (int attempt = 0; attempt < (requireWin ? 32 : 1); attempt++)
            {
                if (attempt > 0)
                    seed++;
                input = managerInput ? MatrixFpsInput(league, fixture, seed) : new LegacyFpsMatchInput(seed, firstSide, secondSide);
                simulation = new LegacyFpsMatchSimulation(input);
                frame = simulation.Capture();
                for (int tick = 0; tick < 25000 && !frame.WinnerSide.HasValue; tick++)
                {
                    simulation.AdvanceTick();
                    if (simulation.Rounds.Count > (frame.LastRound?.Round ?? 0))
                        frame = simulation.Capture();
                }
                if (!requireWin || frame.WinnerSide == 0)
                    break;
            }
            Require(frame.WinnerSide.HasValue && (!requireWin || frame.WinnerSide == 0),
                "The reference match must finish with the requested outcome.");
            var first = league.Teams.Single(team => team.Id == fixture.Team1Id);
            var second = league.Teams.Single(team => team.Id == fixture.Team2Id);
            var statistics = archiveStatistics ? LegacyOpeningFpsScorecard.Capture(frame, first, second) : null;
            var replay = managerInput ? LegacyOpeningFpsReplay.Capture(input, first, second,
                simulation.TacticCommands, simulation.ElapsedTicks) : null;
            Require(frame.WinnerSide.HasValue && !league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, 6) &&
                league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, input.MapId, replay, statistics) &&
                !league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore),
                "The native final may settle the correct FPS fixture only once, on an original map.");
            // This career plays the original friendlies and ASL2. Check both axes independently of the model.
            Require(fixture.IsFriendly || fixture.CompetitionId == 31, "Expected the level-two FPS league.");
            foreach (var member in player)
            {
                var before = beforeMatch[member.Id];
                var now = Fitness(member.Id);
                float ageFactor = Mathf.Clamp01(1f - .2f * (day.Year - member.Draft.PlayerIdentity.BirthDate.Year - 23));
                float Remaining(float value, float endurance)
                {
                    float cost = fixture.IsFriendly ? 1.5f - endurance * ageFactor * .01f :
                        10f - 6f * endurance * ageFactor * .01f;
                    return Mathf.Max(0f, value - cost);
                }
                Require(Mathf.Abs(now.Mental - Remaining(before.Mental, member.Draft.MentalEndurance)) < .0001f &&
                    Mathf.Abs(now.Physical - Remaining(before.Physical, member.Draft.BodyEndurance)) < .0001f,
                    "A native FPS result must debit both conditions once, never on an invalid map or a repeated result.");
            }
            if (statistics != null)
                foreach (var pair in frame.Players.Zip(statistics.Players, (live, saved) => (live, saved)))
                    Require(pair.saved.HasAwpStats && pair.live.AwpShots == pair.saved.AwpShots && pair.live.AwpHits == pair.saved.AwpHits &&
                        (pair.live.Kills, pair.live.Deaths, pair.live.Assists, pair.live.Shots, pair.live.Hits,
                        pair.live.Headshots, pair.live.HeadshotKills, pair.live.TotalSpend, pair.live.Damage, pair.live.Rating) ==
                        (pair.saved.Kills, pair.saved.Deaths, pair.saved.Assists, pair.saved.Shots, pair.saved.Hits,
                        pair.saved.Headshots, pair.saved.HeadshotKills, pair.saved.TotalSpend, pair.saved.Damage, pair.saved.Rating),
                        "The scorecard must retain each 801 stat directly from the actual final frame.");
            return league.GetFpsMatchResult(fixture);
        }

        private static (int, int, string, string, string, int, int, int, int, int, int, int, int, float, float, bool, int, int)
            FpsMailPlayerKey(LegacyOpeningFpsScorecard.Player player) =>
            (player.MemberId, player.Slot, player.Nickname, player.Figure, player.CustomFigure, player.Kills, player.Deaths, player.Assists,
                player.Shots, player.Hits, player.Headshots, player.HeadshotKills, player.TotalSpend, player.Damage, player.Rating,
                player.HasAwpStats, player.AwpShots, player.AwpHits);

        private static void ValidateWinningMatchBonus(LegacyOpeningConfig config, LegacyOpeningLeague.ClubIdentity club)
        {
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            league.Settings.SetEmailEnabled(Email.MatchResult, true);
            var market = ReadRegionalCup(league, "Recruitment");
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var choiceType = market.GetType().GetNestedType("Choice", System.Reflection.BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, flags, null, new object[] { 3, 0, 2, 0, 3 }, null);
            Require(RegionalCupItems(InvokeRegionalCup(market, "Market", league.OpeningDate))
                .Any(candidate => (bool)InvokeRegionalCup(market, "TrySign", candidate, league.OpeningDate, choice)),
                "A real signing must accept a nonzero original contract bonus.");
            var reserve = RegionalCupItems(ReadRegionalCup(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single();
            int slot = Array.IndexOf(new[] { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" }, reserve.Draft.Positions[0]);
            Require(slot >= 0 && (bool)InvokeRegionalCup(league, "TryStartReserve", reserve, slot),
                "The player with the bonus clause must enter the actual lineup.");
            var day = league.FriendlyFixtures[0].Date.Date;
            var game = PlayFpsMailFixture(league, day, 20272, archiveStatistics: true, requireWin: true);
            long bonus = Convert.ToInt64(.8f * config.Contracts.CreatePlayer(reserve.Draft, league.OpeningDate).MonthlySalary);
            long balance = league.Balance;
            int credit = MatchMailCredit(league);
            long beforeFans = MatchClubFollowers(league, day);
            int reserveFans = CurrentMatchFollowers(league, reserve, day);
            var quotes = MatchFollowerRows(FpsLetter(league, day));
            int quotedGain = quotes.Sum(row => (int)ReadRegionalCup(row, "Quoted"));
            int reserveGain = (int)ReadRegionalCup(quotes.Single(row => (int)ReadRegionalCup(row, "memberId") == reserve.Id), "Quoted");
            Require(quotes.Length == 5 && reserveGain > 0, "The recruited winner must have a positive fans quote.");
            Require(game.Statistics.Players.Any(player => player.Side == 0 && player.MemberId == reserve.Id) &&
                bonus > 100 && reserve.Contract.MatchBonus == bonus && MatchMailAmounts(FpsLetter(league, day)) == (100L, bonus, 1),
                "The winning letter must freeze the starter bonus even when its net is negative.");
            (league, _) = Reload(league, day);
            var letter = FpsLetter(league, day);
            var loaded = league.GetFpsLineups(FpsArchivedResult(league, day).Fixture).Player.Single(member => member.Id == reserve.Id);
            Require(loaded.Contract.MatchBonus == bonus && MatchMailAmounts(letter) == (100L, bonus, 1) && league.Balance == balance &&
                MatchFollowerRows(letter).Sum(row => (int)ReadRegionalCup(row, "Quoted")) == quotedGain &&
                MatchClubFollowers(league, day) == beforeFans,
                "The signing clause and its pending cash and fans must restore without payment.");
            var mail = ReadRegionalCup(league, "MatchMail");
            Require((bool)InvokeRegionalCup(mail, "TryAcknowledge", letter) &&
                !(bool)InvokeRegionalCup(mail, "TryAcknowledge", letter), "A negative-net claim must confirm once.");
            (league, _) = Reload(league, day);
            loaded = league.GetFpsLineups(FpsArchivedResult(league, day).Fixture).Player.Single(member => member.Id == reserve.Id);
            Require(league.Balance == balance + 100 - bonus && MatchMailCredit(league) == credit + 1 &&
                MatchClubFollowers(league, day) == beforeFans + quotedGain &&
                CurrentMatchFollowers(league, loaded, day) == reserveFans + reserveGain &&
                MatchFollowerRows(FpsLetter(league, day)).Sum(row => (int)ReadRegionalCup(row, "applied")) == quotedGain,
                "The cash, credit, player followers and registered club total must replay once after confirmation.");
            long valuation = (long)InvokeRegionalCup(league, "PlayerValuation", loaded, day, loaded.Contract.PlayerValue);
            long expectedSalary = (long)InvokeRegionalCup(league, "MinimumExpectedPlayerSalary", loaded, day);
            int effectiveFans = CurrentMatchFollowers(league, loaded, day);
            Require(valuation == (long)InvokeRegionalCup(config.Contracts, "PlayerValueForFans", loaded.Draft, effectiveFans) &&
                valuation > loaded.Contract.PlayerValue && expectedSalary ==
                    (long)InvokeRegionalCup(config.Contracts, "MinimumExpectedSalary", loaded.Draft, effectiveFans),
                "Player valuation and salary expectations must read the same effective fans as endorsements.");

            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var historical = RegionalCupItems(ReadRegionalCup(saved, "matchMail"))
                .Single(notice => (Email)ReadRegionalCup(notice, "type") == Email.MatchResult);
            historical.GetType().GetField("followers").SetValue(historical, null);
            historical.GetType().GetField("followerSettlementTicks").SetValue(historical, 0L);
            var (legacy, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(saved, "Restore");
            Require(legacy.Balance == league.Balance && MatchMailCredit(legacy) == MatchMailCredit(league) &&
                MatchClubFollowers(legacy, day) == beforeFans &&
                !(bool)ReadRegionalCup(FpsLetter(legacy, day), "Pending"),
                "A checkpoint written before follower settlements must preserve a confirmed financial receipt without backfilling fans.");
            Debug.Log("FPS followers passed: five native winners, a signed starter, unchanged pending totals, valuation, confirmed reload and older financial saves.");
            Debug.Log("FPS match finance passed: original receipts, contract bonus, negative net, manual and automatic confirmation, suppression and checkpoint.");
        }

        private static object[] MatchFollowerRows(object notice) =>
            RegionalCupItems(ReadRegionalCup(notice, "followers"));

        private static long MatchClubFollowers(LegacyOpeningLeague league, DateTime day) =>
            (long)InvokeRegionalCup(league, "ClubFollowers", day);

        private static int CurrentMatchFollowers(LegacyOpeningLeague league, LegacyOpeningLeague.LeagueMember member, DateTime day) =>
            (int)InvokeRegionalCup(ReadRegionalCup(league, "Endorsements"), "Fans", member, day);

        private static void ValidateFollowerRules()
        {
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningMatchFollowers");
            var method = type.GetMethod("Calculate", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            (int Base, int Audience) Calculate(int clubRank, int playerRank, int current, bool won, float audience,
                (float, float) gym) => ((int, int))method.Invoke(null,
                    new object[] { 2, 12, clubRank, playerRank, current, won, audience, gym, new System.Random(1729) });

            float sample = (float)new System.Random(1729).NextDouble();
            float band = (1.2f - .9f) / 5f;
            int top = (int)(7241 * (.9f + 4 * band + band * sample));
            int bottom = (int)(5321 * (.9f + band * sample));
            int trained = (int)(top * 1.3f);
            Require(Calculate(0, 1, 12, true, 1f, default) == (top, 0) &&
                Calculate(11, 5, 12, true, 1f, default) == (bottom, 0) &&
                Calculate(0, 1, 110000, true, 1f, (1f, .3f)) == ((int)(top * .1f), 0) &&
                Calculate(0, 1, 12, true, 1.75f, (1f, .3f)) == (trained, (int)(trained * .75f)) &&
                Calculate(0, 1, 3, false, 2.125f, (1f, .3f)) == (-3, 0) &&
                Calculate(0, 1, 0, false, .8f, default) == (0, 0),
                "Follower payouts must honor rank bands, cap, gym, publicity, and never award fans for a loss.");
            Debug.Log("Original follower rules passed: league rank, starter rank, cap, gym, audience impression and low-follower defeat.");
        }

        private static int MatchMailCredit(LegacyOpeningLeague league) =>
            (int)ReadRegionalCup(ReadRegionalCup(league, "Communication"), "AvailableCredit");

        private static (long Revenue, long Bonus, int Credit) MatchMailAmounts(object notice)
        {
            var finance = ReadRegionalCup(notice, "finance");
            return ((long)ReadRegionalCup(finance, "revenue"), (long)ReadRegionalCup(finance, "bonus"),
                (int)ReadRegionalCup(finance, "credit"));
        }

        private static void ValidateFpsAnalysisAi(LegacyOpeningLeague league, DateTime settled, int gameSeed)
        {
            var next = league.GetNextPlayerFixture(settled, _ => false);
            var opposition = league.Teams.Single(team => team.Id == next.Team2Id);
            var aiFixture = league.GetAiFixturesOn(settled).Single(fixture => fixture.ScheduledClub1Id == opposition.OriginalSlotClubId ||
                fixture.ScheduledClub2Id == opposition.OriginalSlotClubId);
            var sourceRandom = new LegacyMobaRandom(unchecked((gameSeed * 397 ^ aiFixture.SeasonId ^ (aiFixture.MatchId + 1)) & int.MaxValue));
            sourceRandom.Next();
            sourceRandom.Next();
            if (aiFixture.ScheduledClub2Id == opposition.OriginalSlotClubId)
                for (int i = 0; i < 3; i++)
                    sourceRandom.Next();
            var expected = ((10 + sourceRandom.Next() % 30) / 2, sourceRandom.Next() % 30 / 2, sourceRandom.Next() % 20 / 2);
            var restored = ((int, int, int))InvokeRegionalCup(league, "GetFpsMailSeasonKda", next, opposition.Members[0].Id, settled);
            Require(expected == restored && restored.Item1 > 0,
                $"The next opponent's AI K/D/A must replay original FPS bounds, draw order and season divisor after reload. {expected} vs {restored}.");
        }

        private static LegacyOpeningFpsMatchResult FpsArchivedResult(LegacyOpeningLeague league, DateTime day) =>
            league.GetFpsMatchResult((LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(league, "GetScheduledPlayerFixture", day));

        private static int FpsMailCount(LegacyOpeningLeague league, DateTime day) => RegionalCupItems(
            InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "Visible", day)).Count();

        private static object FpsLetter(LegacyOpeningLeague league, DateTime day) => RegionalCupItems(
            InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "Visible", day))
            .Single(letter => (DateTime)ReadRegionalCup(letter, "Day") == day.Date);

        private static (LegacyOpeningLeague, DateTime) LoadPreMailFpsCheckpoint(LegacyOpeningLeague league, DateTime day)
        {
            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            checkpoint.GetType().GetField("matchMail").SetValue(checkpoint, null);
            string data = JsonUtility.ToJson(checkpoint).Replace(",\"matchMail\":[]", string.Empty)
                .Replace(",\"mapId\":4", string.Empty);
            return ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(JsonUtility.FromJson(data, checkpoint.GetType()), "Restore");
        }
    }
}
