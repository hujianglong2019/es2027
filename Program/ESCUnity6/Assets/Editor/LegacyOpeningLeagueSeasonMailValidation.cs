using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateLeagueSeasonMail()
        {
            var league = CreateLeague();
            league.Settings.SetEmailEnabled(Email.FinanceMonthReport, false);
            league.Settings.SetEmailEnabled(Email.CupRegister, false);
            league.Settings.SetEmailEnabled(Email.LeagueRoundResult, false);
            var rounds = league.RegularFixtures.Select(item => item.Date.Date).Distinct().ToArray();
            foreach (DateTime kickoff in rounds)
            {
                league.AdvanceAiMatchesThrough(kickoff);
                PlayRegionalGame(league, kickoff, native: true, win: true);
                yield return null;
            }
            var end = new DateTime(2017, 5, 31);
            var delivery = end.AddDays(1);
            InvokeRegionalCup(league, "AdvancePromotionThrough", end);
            if (league.GetDuePlayerFixture(end, _ => false) != null)
                PlayRegionalGame(league, end, native: true, win: true);
            InvokeRegionalCup(league, "AdvanceLeagueResultMail", end);
            Require(!ReadSeasonMail(league, end).Any(), "The original season summary follows the settled promotion playoff by a day.");
            long funds = league.Balance;
            InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery);
            var summary = ReadSeasonMail(league, delivery).Single();
            var standings = league.GetStandings(end);
            var entry = ReadRegionalCup(summary, "Data");
            Require((int)SeasonField(entry, "played") == 22 &&
                (int)SeasonField(entry, "wins") == standings.Rows.Single(item => item.IsPlayer).Wins &&
                ((Array)SeasonField(entry, "promoted")).Length == league.GetPromotionExchanges(delivery).Count &&
                ((Array)SeasonField(entry, "relegated")).Length == 0 &&
                ((Array)SeasonField(entry, "bestFive")).Length == 5 &&
                league.Balance == funds && !(bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                "The optional summary must use resolved promotion and actual match statistics without affecting funds.");

            (league, _) = Reload(league, delivery);
            string samples = Environment.GetEnvironmentVariable("ES2027_SEASON_MAIL_SAMPLES");
            if (!string.IsNullOrEmpty(samples))
            {
                System.IO.Directory.CreateDirectory(samples);
                WriteFinanceSample(samples, league, "SeasonSummary", delivery);
            }
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int previousLanguage = PlayerPrefs.GetInt(languageKey);
            var canvas = new GameObject("Season Mail Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            try
            {
                PlayerPrefs.SetInt(languageKey, 0);
                var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
                mailbox.Show(league, delivery);
                yield return null;
                var body = mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Content_ThisSeasonResult");
                var report = body.Find("DetailMember/seasonReport").GetComponent<Text>();
                Require(((Text)ReadRegionalCup(mailbox, "sharedSubject")).text == "\u8d5b\u5b63\u603b\u7ed3" &&
                    report.text.Contains("MVP") && body.Find("Promoted/bg/Team1").gameObject.activeInHierarchy &&
                    body.Find("Relegated/bg/empty").gameObject.activeInHierarchy &&
                    body.Find("SeasonStars/bg/P1/Head/head").GetComponent<Image>().sprite != null &&
                    body.Find("bestof5/bg").Cast<Transform>().Count(item => item.gameObject.activeInHierarchy) == 5,
                    "The original paper must show real winners, movement, report copy and five original face slots.");
                foreach (var step in InspectSeasonDetails(mailbox, league, standings, english: false)) yield return step;
                body.Find("DetailMember/Open Season Mail Standings").GetComponent<Button>().onClick.Invoke();
                var table = body.Find("Season Mail Standings");
                Require(table.gameObject.activeInHierarchy && table.Cast<Transform>().Count(item =>
                    item.name == "RankItem" && item.gameObject.activeInHierarchy) == 12,
                    "The original competition detail control must open the saved final standings.");
                PlayerPrefs.SetInt(languageKey, 1);
                mailbox.Show(league, delivery);
                InvokeRegionalCup(mailbox, "OpenLeagueSeasonMail", ReadSeasonMail(league, delivery).Single());
                yield return null;
                body = mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Content_ThisSeasonResult");
                string englishReport = body.Find("DetailMember/seasonReport").GetComponent<Text>().text;
                Require(englishReport.StartsWith("We won ") && englishReport.Contains("season MVP") &&
                    body.Find("Promoted/title").GetComponent<Text>().text == "Promoted teams" && league.Balance == funds,
                    "The English season report must use the recorded honors without paying a team prize.");
                CheckSeasonIdentity(mailbox, ReadSeasonMail(league, delivery).Single());
                body.Find("DetailMember/Open Season League Details").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Require(mailbox.transform.Find("Season League Details").gameObject.activeInHierarchy,
                    "The same season can be reopened after switching languages.");
                PlayerPrefs.SetInt(languageKey, 0);
                (league, _) = Reload(league, delivery);
                InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery);
                Require((bool)SeasonField(ReadRegionalCup(ReadSeasonMail(league, delivery).Single(), "Data"), "read") &&
                    league.Balance == funds, "Reload must preserve one read summary and the same budget.");

                DateTime teamDelivery = end.AddDays(2);
                Require(ReadTeamSeasonMail(league, delivery).Length == 0,
                    "The team prize must follow the optional report by a day.");
                var (blocked, _) = Reload(league, delivery);
                blocked.Settings.SetEmailEnabled(Email.LeagueSeasonResultTeam, false);
                InvokeRegionalCup(blocked, "AdvanceLeagueResultMail", teamDelivery);
                Require(ReadTeamSeasonMail(blocked, teamDelivery).Length == 0 && blocked.Balance == funds,
                    "A blocked 903 must provide neither a notice nor prize income.");

                InvokeRegionalCup(league, "AdvanceLeagueResultMail", teamDelivery);
                var teamReport = ReadTeamSeasonMail(league, teamDelivery).Single();
                var teamData = ReadRegionalCup(teamReport, "Data");
                long prize = (long)SeasonField(teamData, "prize");
                int rank = standings.Rows.Single(item => item.IsPlayer).Rank;
                var prizeTable = new[] { 50000L, 20000L, 10000L, 8000L, 6000L, 6000L };
                long expectedPrize = rank <= prizeTable.Length ? prizeTable[rank - 1] : 0;
                Require((int)SeasonField(teamData, "rank") == rank && prize == expectedPrize &&
                    (bool)ReadRegionalCup(league, "MandatoryClubMailPending") && league.Balance == funds,
                    $"The separate team report must use the final placing {rank} and wait for prize {expectedPrize}, actual {prize}.");
                var (automatic, _) = Reload(league, teamDelivery);
                automatic.Settings.SetEmailAutoConfirmed(Email.LeagueSeasonResultTeam, true);
                PlayerPrefs.SetInt(languageKey, 1);
                mailbox.Show(automatic, teamDelivery);
                yield return null;
                Require(!mailbox.transform.Find("Season League Details").gameObject.activeSelf,
                    "Opening a different letter must dismiss the previous season's detail window.");
                Require(automatic.Balance == funds + prize && !(bool)ReadRegionalCup(automatic, "MandatoryClubMailPending"),
                    "Opening the 903 with automatic confirmation must book the prize once.");

                string TeamLabel(string name) => mailbox.GetComponentsInChildren<Text>().Single(text => text.name == name).text;
                Require(TeamLabel("Team Season Rank").Contains($"Rank {rank}") &&
                    TeamLabel("Team Season Matches").Contains("Win rate") && TeamLabel("Team Season Claim Status") ==
                        (prize > 0 ? "League prize paid · " + TeamPrizeDate(teamDelivery) : "Confirmed"),
                    "The English automatic receipt must show the actual rank and payment state.");
                PlayerPrefs.SetInt(languageKey, 0);
                DateTime claimedOn = teamDelivery.AddDays(1);
                InvokeRegionalCup(league, "AdvanceLeagueResultMail", claimedOn);
                (league, _) = Reload(league, claimedOn);
                if (!string.IsNullOrEmpty(samples))
                    WriteFinanceSample(samples, league, "TeamPrizeDue", claimedOn);
                mailbox.Show(league, claimedOn);
                yield return null;
                var teamPaper = mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Content_ThisSeasonResultTeam");
                var confirm = mailbox.GetComponentsInChildren<Button>().Single(b => b.name == "Confirm Season Team Prize");
                Require(!confirm.transform.IsChildOf(teamPaper) && teamPaper.Find("Items/item/value") != null,
                    "League prize confirmation stays outside the scrolling prize rows.");
                Require(TeamLabel("Team Season Rank").Contains($"第 {rank} 名") &&
                    TeamLabel("Team Season Claim Status") == (prize > 0 ? "待领取" : "待确认"),
                    "Reopening the manual report in Chinese must keep the same rank without acknowledging it.");
                Require(confirm.interactable && league.Balance == funds, "Opening a manually confirmed team report must leave the balance unchanged.");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Require(!confirm.interactable && league.Balance == funds + prize &&
                    TeamLabel("Team Season Claim Status") == (prize > 0 ? "联赛奖金已到账 · " + TeamPrizeDate(claimedOn) : "已确认") &&
                    !(bool)ReadRegionalCup(league, "MandatoryClubMailPending"), "The 903 must release the calendar and pay once.");
                (league, _) = Reload(league, claimedOn);
                teamData = ReadRegionalCup(ReadTeamSeasonMail(league, claimedOn).Single(), "Data");
                Require((long)SeasonField(teamData, "claimedTicks") == claimedOn.Ticks && league.Balance == funds + prize,
                    "Reload must retain the confirmation date and exactly one tournament prize.");
                DateTime afterExpiry = teamDelivery.AddDays(31);
                InvokeRegionalCup(league, "AdvanceLeagueResultMail", afterExpiry);
                (league, _) = Reload(league, afterExpiry);
                Require(ReadTeamSeasonMail(league, afterExpiry).Length == 0 && league.Balance == funds + prize,
                    "An expired visible row must preserve the prize in the save journal.");
                if (!string.IsNullOrEmpty(samples))
                    WriteFinanceSample(samples, league, "TeamPrizeArchive", afterExpiry);

                var legacy = CreateLeague();
                SettleControlledRegularSeason(legacy, runnerUp: false);
                InvokeRegionalCup(legacy, "AdvancePromotionThrough", end);
                InvokeRegionalCup(legacy, "AdvanceLeagueResultMail", delivery);
                PlayerPrefs.SetInt(languageKey, 1);
                mailbox.Show(legacy, delivery);
                yield return null;
                body = mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Content_ThisSeasonResult");
                Require(body.Find("DetailMember/seasonReport").GetComponent<Text>().text.Contains("Individual statistics are unavailable") &&
                    !body.Find("bestof5/bg/0").gameObject.activeInHierarchy &&
                    !body.Find("DetailMember/seasonReport").GetComponent<Text>().text.Contains("MVP") &&
                    body.Find("Promoted/bg/Team1").gameObject.activeInHierarchy,
                    "Archives without player KDA must still show valid promotion without inventing individual winners.");
                if (!string.IsNullOrEmpty(samples))
                {
                    // A seeded regular season can finish outside the prize places. Also provide
                    // a positive receipt after the letter expires and the club changes division.
                    var (winner, _) = Reload(legacy, delivery);
                    winner.Settings.SetEmailAutoConfirmed(Email.LeagueSeasonResultTeam, false);
                    InvokeRegionalCup(winner, "AdvanceLeagueResultMail", teamDelivery);
                    WriteFinanceSample(samples, winner, "WinnerDue", teamDelivery);
                    long startingFunds = winner.Balance;
                    winner.Settings.SetEmailAutoConfirmed(Email.LeagueSeasonResultTeam, true);
                    mailbox.Show(winner, teamDelivery);
                    yield return null;
                    InvokeRegionalCup(winner, "AdvanceLeagueResultMail", afterExpiry);
                    Require(winner.Balance == startingFunds + prizeTable[0] && ReadTeamSeasonMail(winner, afterExpiry).Length == 0,
                        "Keep the champion prize after the original 903 expires.");
                    WriteFinanceSample(samples, winner, "WinnerArchive", afterExpiry);
                }
                var july = legacy.NextSeasonStartDate;
                InvokeRegionalCup(legacy, "AdvanceLeagueResultMail", july);
                (legacy, _) = Reload(legacy, july);
                var oldSeason = ReadSeasonMail(legacy, july).Single();
                var previous = legacy.GetStandings(end);
                Require(legacy.GetEnrolledLeagueId(july) != previous.SeasonId % 1000 && july == delivery.AddDays(30),
                    "The original spring letter must remain available on the first day in the higher division.");
                mailbox.Show(legacy, july);
                InvokeRegionalCup(mailbox, "OpenLeagueSeasonMail", oldSeason);
                yield return null;
                foreach (var step in InspectSeasonDetails(mailbox, legacy, previous, english: true)) yield return step;
                Require(!ReadSeasonMail(legacy, july.AddDays(1)).Any(), "The spring summary must expire after thirty days.");
                // Close the summer split in the higher division, then actually cross New Year after relegation.
                SettleControlledSeason(legacy, legacy.GetNextSeasonFixtures(july), 12);
                var january = legacy.WinterSeasonStartDate;
                var playoff = ((DateTime)InvokeRegionalCup(legacy, "GetWinterPlayoffDate", january.AddDays(-1))).Date;
                InvokeRegionalCup(legacy, "AdvanceWinterPromotionThrough", playoff);
                var summerDelivery = playoff.AddDays(1);
                InvokeRegionalCup(legacy, "AdvanceLeagueResultMail", summerDelivery);
                mailbox.Show(legacy, summerDelivery);
                InvokeRegionalCup(mailbox, "OpenLeagueSeasonMail", ReadSeasonMail(legacy, summerDelivery).Single());
                yield return null;
                var letter = ((ScrollRect)ReadRegionalCup(mailbox, "leagueResultScroll")).content;
                letter.Find("DetailMember/Open Season League Details").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var overlay = mailbox.transform.Find("Season League Details");
                Require(overlay.Find("Season Competition/League Standings/Home/Name/cpDate").GetComponent<Text>().text.StartsWith("2017, S2") &&
                    legacy.GetEnrolledLeagueId(summerDelivery) != legacy.GetWinterMembership(playoff)?.LeagueId,
                    "The summer report must use the division in which the club was relegated.");
                InvokeRegionalCup(legacy, "AdvanceLeagueResultMail", january);
                (legacy, _) = Reload(legacy, january);
                mailbox.Show(legacy, january);
                yield return null;
                Require(!overlay.gameObject.activeSelf && !ReadSeasonMail(legacy, january).Any() &&
                    legacy.GetEnrolledLeagueId(january) == previous.SeasonId % 1000,
                    "The January reload must neither retain the expired summer window nor substitute the newly joined league.");
                PlayerPrefs.SetInt(languageKey, 0);
                ValidateFpsTeamSeasonMail();
                Debug.Log("Original league season mail Play Mode passed: 902 template and statistics, MOBA and FPS 903 delivery, manual, automatic and blocked prizes, duplicate prevention, and expiry replay.");
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(languageKey, previousLanguage);
                else PlayerPrefs.DeleteKey(languageKey);
                Object.Destroy(canvas);
            }
        }

        private static object[] ReadSeasonMail(LegacyOpeningLeague league, DateTime day) =>
            RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueResultMail"), "VisibleSeasons", day));

        private static void CheckSeasonIdentity(LegacyOpeningMailbox mailbox, object summary)
        {
            Require(InvokeRegionalCup(mailbox, "SeasonMailTable", summary) is LegacyOpeningStandings,
                "The original delivered summary must resolve to its final table.");
            // Probe boxed copies. The original letter, save and season records stay untouched.
            object Probe(string field, object value)
            {
                object data = ReadRegionalCup(summary, "Data");
                data.GetType().GetField(field).SetValue(data, value);
                var copy = summary.GetType().GetConstructors(System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Single().Invoke(new[] { data });
                return InvokeRegionalCup(mailbox, "SeasonMailTable", copy);
            }
            var record = ReadRegionalCup(summary, "Data");
            int id = (int)SeasonField(record, "season");
            var ranks = (Array)SeasonField(record, "standings");
            Require(Probe("season", id + 1) == null && Probe("season", id + 1000000) == null &&
                Probe("standings", Array.CreateInstance(ranks.GetType().GetElementType(), 0)) == null,
                "A different region at the same level, another year, and an empty table must not open the current league.");
        }

        private static IEnumerable InspectSeasonDetails(LegacyOpeningMailbox mailbox, LegacyOpeningLeague league,
            LegacyOpeningStandings expected, bool english)
        {
            var scroll = (ScrollRect)ReadRegionalCup(mailbox, "leagueResultScroll");
            var content = scroll.content;
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            float before = scroll.verticalNormalizedPosition;
            long funds = league.Balance;
            var summary = ReadRegionalCup(mailbox, "shownSeasonResult");
            var link = content.Find("DetailMember/Open Season League Details").GetComponent<Button>();
            Require(link.IsInteractable() && link.GetComponent<TMPro.TMP_Text>().text.Contains(english ? "League details" : "联赛详情"),
                "The original league link must be available on the summary.");
            link.onClick.Invoke();
            yield return null;
            var overlay = mailbox.transform.Find("Season League Details");
            var page = overlay.Find("Season Competition/League Standings");
            void Click(string name) => overlay.GetComponentsInChildren<Button>().Single(item => item.name == name).onClick.Invoke();
            Text Field(string path) => page.Find(path).GetComponent<Text>();
            var option = league.LeagueOptions.Single(item => item.Id == expected.SeasonId % 1000);
            var ranks = page.Find("Home/TeamRank/Rank/Viewport/Content");
            Require(page.gameObject.activeInHierarchy && Field("Home/Name/leagueIcon/name").text == option.DisplayName &&
                Field("Home/Name/cpDate").text.StartsWith("2017, S1") && ranks.childCount == expected.Rows.Count &&
                expected.Rows.All(row => ranks.Find($"Standing {row.Rank}/clubicon/Team").GetComponent<Text>().text == row.TeamName &&
                    ranks.Find($"Standing {row.Rank}/Points").GetComponent<Text>().text == row.Points.ToString()) &&
                !page.Find("Round Pregame").gameObject.activeInHierarchy,
                "The summary must open its own split, all twelve final places and no playable fixture.");
            Click("Previous League Round");
            Click("Competition Schedule");
            yield return null;
            var rounds = page.Find("Schedule/Dropdown_round").GetComponent<Dropdown>();
            var phases = page.Find("Schedule/Dropdown_phase").GetComponent<Dropdown>();
            Require(rounds.options.Count == 22 && rounds.value == 20 && phases.options.Count == 2,
                "The original schedule must follow the selected spring round and expose its promotion playoff.");
            phases.value = 1;
            yield return null;
            Require(rounds.options.Count == 1 && !rounds.interactable, "The playoff must have exactly one round.");
            Click("Competition Stat");
            yield return null;
            var metric = page.Find("Stat/personalStat/League Metric 1").GetComponent<Toggle>();
            metric.isOn = true;
            Require(metric.isOn && page.Find("Stat").gameObject.activeInHierarchy, "Select the recorded kills leaderboard.");
            Click("Competition About");
            yield return null;
            Require(Field("About/rules/bg/Text").text.Contains(english ? "Promotion" : "晋级") &&
                !Field("About/rules/bg/Text").text.Contains(english ? "Relegation" : "保级"),
                "Only the competition named in the letter can supply the movement rules.");
            Click("Competition Home");
            Click("Close Season League Details");
            yield return null;
            Require(!overlay.gameObject.activeSelf && scroll.content == content && content.gameObject.activeInHierarchy &&
                summary == ReadRegionalCup(mailbox, "shownSeasonResult") && Mathf.Abs(before - scroll.verticalNormalizedPosition) < .01f &&
                league.Balance == funds && league.GetStandings(expected.ThroughDate).SettledMatches == expected.SettledMatches,
                "Return to the same letter and position without altering settlement or funds.");
        }

        private static void ValidateFpsTeamSeasonMail()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("FPS prize", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            foreach (DateTime round in league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct())
            {
                league.AdvanceAiMatchesThrough(round);
                Require(league.TryRecordFpsMatch(league.GetDuePlayerFixture(round, _ => false), 11, 16, 10),
                    "Every controlled FPS win must settle normally.");
            }

            DateTime delivery = league.RegularFixtures[^1].Date.Date.AddDays(5);
            InvokeRegionalCup(league, "AdvancePromotionThrough", delivery);
            InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery.AddDays(-1));
            Require(ReadTeamSeasonMail(league, delivery.AddDays(-1)).Length == 0, "FPS 903 must not arrive early.");
            InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery);
            var report = ReadTeamSeasonMail(league, delivery).Single();
            var data = ReadRegionalCup(report, "Data");
            long before = league.Balance;
            long prize = (long)SeasonField(data, "prize");
            Require((int)SeasonField(data, "rank") == 1 && (bool)SeasonField(data, "promoted") && prize > 0 &&
                (bool)InvokeRegionalCup(ReadRegionalCup(league, "LeagueResultMail"), "TryClaim", report, delivery),
                "FPS standings and promotion must provide the correct 903 prize.");
            (league, _) = Reload(league, delivery);
            Require(ReadTeamSeasonMail(league, delivery).Length == 1 && league.Balance == before + prize,
                "The FPS save branch must restore the team mail and tournament prize.");
        }

        private static object[] ReadTeamSeasonMail(LegacyOpeningLeague league, DateTime day) =>
            RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueResultMail"), "VisibleTeamSeasons", day));

        private static object SeasonField(object target, string name) => target.GetType().GetField(name).GetValue(target);
    }
}
