using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = System.Random;
using HeroSkill = ESportsClub.Club.LegacyStarterRoster.HeroSkill;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningCupValidation
    {
        private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly DateTime Qualifier = new(2017, 2, 14);
        private static readonly DateTime Semi = Qualifier.AddDays(1);
        private static readonly DateTime Final = Semi.AddDays(1);
        private static readonly DateTime Delivery = Final.AddDays(1);

        public static void RunCupPreparation()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            Require((bool)Invoke(Invoke(league, "GetOpeningCup", 501), "Register", new DateTime(2017, 2, 1)),
                "The club must register for the Youth Cup.");
            league.AdvanceAiMatchesThrough(Semi);
            Advance(league, Qualifier);
            var fixture = league.GetDuePlayerFixture(Qualifier, _ => false);
            var sponsors = Read(league, "CupSponsors");
            Invoke(sponsors, "ProcessDay", Qualifier);
            for (int slot = 0; slot < 2; slot++)
            {
                var offer = ((IEnumerable)Invoke(sponsors, "Offers", slot)).Cast<object>().First();
                Require((bool)Invoke(sponsors, "TrySign", slot, (int)Read(offer, "Id"), Qualifier),
                    "Sign both contracts before the qualifier.");
            }
            Require((bool)Invoke(sponsors, "TrySelect", fixture, 0), "Select the first sponsor.");
            ExportSeriesSample(league, Qualifier, "MobaSponsorStart");
            Require((bool)Invoke(sponsors, "TrySelect", fixture, 1), "Switch sponsors before kickoff.");
            var input = Draft(league, Qualifier);
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(false, true, 0, 0);
            Require(league.TryRecordMobaResult(input, clock, default, default), "Advance the controlled qualifier.");
            Advance(league, Semi);
            var next = league.GetDuePlayerFixture(Semi, _ => false);
            Require((int)Invoke(sponsors, "Selected", next) == 1 && !(bool)Invoke(sponsors, "CanSelect", next),
                "Keep the selected sponsor locked through the semifinal.");
            Play(league, Semi);
            var restored = Restore(league, Semi);
            Require(restored.GetMobaGames(restored.GetDuePlayerFixture(Semi, _ => false)).Count == 1,
                "Keep the played semifinal game after reloading.");
            ExportSeriesSample(league, Semi, "MobaSponsorNext");
            Debug.Log("Cup preparation passed with two signed sponsors and one completed semifinal game.");
        }

        public static void RunCompetitionClaims()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17731, 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            league.ConfirmTeam();

            var market = Read(league, "ContractMarket");
            var player = league.Teams.Single(team => team.ClubId == int.MaxValue).Members
                .First(member => member.TeamClaims.SequenceEqual(new[] { 100002 }));
            var earlier = Invoke(league, "GetOpeningCup", 1);
            Require(!(bool)Invoke(earlier, "Register", (DateTime)Read(earlier, "RegistrationOpen")),
                "A pre-opening registration cannot create history for a later renewal.");
            const int cityId = 5;
            var city = Invoke(league, "GetOpeningCup", cityId);
            var first = (DateTime)Read(city, "FirstDay");
            var last = (DateTime)Read(city, "LastDay");
            bool Meets(int claim, DateTime date) => (bool)Invoke(market, "SatisfiesTeammateClaim", player, claim, date);
            var offerDate = player.Contract.RenewalWindowStart;
            string Block() => (string)Invoke(market, "RenewalBlock", player, offerDate);
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int saved = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 0);
                Require(Block() == "最近 12 个月内需赢得城市杯冠军。", "Explain the actual Chinese cup requirement.");
                PlayerPrefs.SetInt(language, 1);
                Require(Block() == "Win a city cup in the last 12 months.", "Explain the actual English cup requirement.");
            }
            finally
            {
                if (existed)
                    PlayerPrefs.SetInt(language, saved);
                else
                    PlayerPrefs.DeleteKey(language);
            }
            Require(Block().Length > 0 && !Meets(100002, last) &&
                (bool)Invoke(city, "Register", (DateTime)Read(city, "RegistrationOpen")),
                "An unplayed city cup cannot satisfy the renewal condition.");
            for (DateTime day = first; day <= last; day = day.AddDays(1))
            {
                Advance(league, day);
                for (int game = 0; game < 15 && league.GetDuePlayerFixture(day, _ => false) != null; game++)
                {
                    var clock = new LegacyMobaMatchClock(false);
                    clock.BeginTick(false, true, 0, 0);
                    Require(league.TryRecordMobaResult(Draft(league, day), clock, default, default),
                        "The city cup must settle each scheduled game exactly once.");
                    Advance(league, day);
                }
            }
            int? rank = (int?)Invoke(city, "FinalRank");
            Require(rank == 1, $"The controlled city cup must have a champion. Got {rank} at {last:yyyy-MM-dd}.");
            Require(!Meets(100002, last.AddDays(-1)) && Meets(100002, last),
                "The result must be available on the final day, never before.");
            Require(Meets(100002, last.AddMonths(12)) && !Meets(100002, last.AddMonths(12).AddDays(1)),
                "The rolling twelve-month window includes its lower boundary.");
            Require(!Meets(110002, last), "A city championship cannot satisfy a regional claim.");
            Require(Meets(30002, last.AddMonths(13)), "An undated city title must remain valid after 12 months.");
            Require(Block().Length == 0, "The cup winner must satisfy the squad requirements. " + Block());
            Require((bool)Invoke(league, "HasCupPlacement", first, last, 2, cityId, 1, false) &&
                !(bool)Invoke(league, "HasCupPlacement", first, last, 1, 501, 1, false),
                "When a cup ID is specified it takes precedence over the tier.");

            Advance(league, last.AddDays(1));
            var rewards = Read(league, "CupRewards");
            var award = Invoke(rewards, "ForEdition", cityId, last.AddDays(1));
            Require((bool)Invoke(rewards, "TryClaim", award) && !(bool)Invoke(rewards, "TryClaim", award) &&
                Block().Length == 0, "Claiming the prize must not consume the cup result or allow double payment.");
            LegacyOpeningRegularSeasonValidation.SettleControlledRegularSeason(league, false);
            var choiceType = Read(league, "Recruitment").GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var offer = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 3, 2, 0, 2, true, 2 }, null);
            Require((bool)Invoke(market, "TryRenew", player, offerDate, offer, true),
                "The championship must enable a real extension.");
            long balance = league.Balance;
            ValidateSigningDayRatings(league, offerDate, player.Id);
            league = Restore(league, offerDate);
            market = Read(league, "ContractMarket");
            player = league.Teams.Single(team => team.ClubId == int.MaxValue).Members.Single(member => member.Id == player.Id);
            Require(Meets(100002, offerDate) && Invoke(market, "PendingContract", player, offerDate) != null &&
                league.Balance == balance, "Restoring the contract requires the actual cup result and one payment.");

            var runnerUp = LegacyOpeningRegularSeasonValidation.CompetitionClaimTable();
            var table = runnerUp.GetStandings(runnerUp.RegularSeasonEndDate);
            var member = runnerUp.Teams.Single(team => team.ClubId == int.MaxValue).Members[0];
            bool Ranked(int id) => (bool)Invoke(Read(runnerUp, "ContractMarket"), "SatisfiesTeammateClaim", member,
                id, runnerUp.RegularSeasonEndDate);
            Require(table.Rows.Single(row => row.IsPlayer).Rank == 2 && Ranked(102001) && !Ranked(111001),
                "A runner-up meets the matching league threshold but cannot qualify for a higher division.");
            Debug.Log("Competition claims validated: cup dates, tiers, rank, payment, renewal, reload and league table.");
        }

        internal static IEnumerator Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            league.ConfirmTeam();
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var prefab = (LegacyOpeningHomeView)typeof(LegacyOpeningPreview).GetField("homePrefab", Internal).GetValue(host);
            var home = Object.Instantiate(prefab, host.transform, false);
            try
            {
                var showing = typeof(LegacyOpeningHomeView).GetMethod("Show", Internal);
                showing.Invoke(home, new object[] { league, new DateTime(2017, 2, 1) });
                var calendar = (Button)typeof(LegacyOpeningHomeView).GetField("dateButton", Internal).GetValue(home);
                calendar.onClick.Invoke();
                FindButton(home, "Open Club Cup").onClick.Invoke();
                FindButton(home, "Next Cup").onClick.Invoke();
                FindButton(home, "Next Cup").onClick.Invoke();
                FindButton(home, "Register Cup").onClick.Invoke();
                Require(!FindButton(home, "Register Cup").gameObject.activeSelf &&
                    home.GetComponentsInChildren<Text>(true).Any(text => text.name == "Cup Status" && text.text == "已报名"),
                    "The February calendar must let the club register once for the original cup.");
                FindButton(home, "Close Club Cup").onClick.Invoke();
                league.AdvanceAiMatchesThrough(Final);
                var beforeCup = league.GetStandings(Final);

                Advance(league, Qualifier);
                var qualifier = league.GetDuePlayerFixture(Qualifier, _ => false);
                Require(qualifier is { CompetitionId: 501, IsCup: true, BestOf: 1, CupRound: 0 } &&
                    qualifier.Date.Hour == 11 && home.TryShowMatchDay(Qualifier, _ => false),
                    "The signed club must open the original February 14 BO1 qualifier through the normal pregame.");
                var qualifierCheckpoint = Restore(league, Qualifier);
                if (!Play(league, Qualifier))
                {
                    league = qualifierCheckpoint;
                    // A controlled qualifier win exercises the later rounds even if the opening club loses its native game.
                    var input = Draft(league, Qualifier);
                    var clock = new LegacyMobaMatchClock(false);
                    clock.BeginTick(false, true, 0, 0);
                    Require(league.TryRecordMobaResult(input, clock, default, default),
                        "The controlled qualifier must open the same production advancement path.");
                }
                yield return null;

                Advance(league, Semi);
                var semifinal = league.GetDuePlayerFixture(Semi, _ => false);
                Require(semifinal is { IsCup: true, BestOf: 3, CupRound: 1 }, "The qualifier winner must enter the original BO3 semifinal.");
                ExportSeriesSample(league, Semi, "MobaCup");
                Play(league, Semi);
                ExportSeriesSample(league, Semi, "MobaCupNext");
                int semifinalOpponent = semifinal.Team2Id;
                Require(league.GetMobaGames(semifinal).Count == 1 && league.GetMobaResult(semifinal) == null,
                    "A cup BO3 must wait for the second win.");
                league = Restore(league, Semi);
                semifinal = league.GetDuePlayerFixture(Semi, _ => false);
                Require(semifinal?.Team2Id == semifinalOpponent && league.GetMobaGames(semifinal).Count == 1,
                    "Reloading mid-series must keep the actual semifinal opponent and completed game.");
                while (league.GetMobaResult(semifinal) == null)
                    Play(league, Semi);
                Require(league.GetMobaResult(semifinal).GameNumber is 2 or 3, "The semifinal must finish as soon as a side earns two wins.");
                yield return null;

                Advance(league, Final);
                var final = league.GetDuePlayerFixture(Final, _ => false);
                int expectedPoints = 2;
                long prize = 6000;
                if (league.GetMobaResult(semifinal).WinnerSide == 0)
                {
                    Require(final is { BestOf: 3, CupRound: 2 }, "The original championship fixture must be BO3.");
                    while (league.GetMobaResult(final) == null)
                        Play(league, Final);
                    bool champion = league.GetMobaResult(final).WinnerSide == 0;
                    expectedPoints = champion ? 10 : 5;
                    prize = champion ? 30000 : 18000;
                }
                else
                    Require(final == null, "An eliminated club must leave the final to its actual qualifiers.");
                Require(league.GetStandings(Final).Rows.Select(row => row.Points)
                    .SequenceEqual(beforeCup.Rows.Select(row => row.Points)), "Cup games must never award regular league points.");
                Advance(league, Delivery);
                long initialCash = league.Balance;
                Require(league.CupPoints == 0 && league.GetDuePlayerFixture(Qualifier, _ => false) == null,
                    "Points must wait for confirmation, and a completed fixture cannot replay.");

                league = Restore(league, Delivery);
                showing.Invoke(home, new object[] { league, Delivery });
                Require(!home.TryShowMatchDay(Delivery, _ => false), "The real reward mail must gate the same-day league fixture.");
                var claim = FindButton(home, "Confirm Cup Reward");
                Require(claim.IsInteractable(), "The completed cup must deliver actual claimable points and cash the next day.");
                claim.onClick.Invoke();
                claim.onClick.Invoke();
                long expectedCash = initialCash + prize;
                Require(league.CupPoints == expectedPoints && league.Balance == expectedCash &&
                    home.TryShowMatchDay(Delivery, _ => false), "Confirm must credit the actual original prize once and release the league fixture.");
                var restored = Restore(league, Delivery);
                Advance(restored, Delivery);
                Require(restored.CupPoints == expectedPoints && restored.Balance == expectedCash,
                    "A claimed cup reward stays claimed after reopening and reprocessing the same day.");
                Debug.Log($"Original Youth Cup passed: registration, native qualifier and BO3, mid-series reload, next-day mail, {expectedPoints} cup points.");
                ValidateAdditionalCups(config, home);
                var shanghai = LegacyOpeningShanghaiCareerValidation.Run(home);
                while (shanghai.MoveNext())
                    yield return shanghai.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        internal static LegacyOpeningLeague.LeagueMember SignSeriesReserve(LegacyOpeningLeague league, DateTime day)
        {
            var market = Read(league, "Recruitment");
            var choice = Activator.CreateInstance(market.GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                Internal, null, new object[] { 3, 0, 2, 0, 3 }, null);
            var available = ((IEnumerable)Invoke(market, "Market", day)).Cast<object>().ToArray();
            Require(available.Any(candidate => (bool)Invoke(market, "TrySign", candidate, day, choice)),
                "Sign a real substitute with a victory bonus.");
            var reserve = ((IEnumerable)Read(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Last();
            Require(reserve.Contract.MatchBonus > 0, "The substitution must affect the series bill.");
            return reserve;
        }

        internal static IEnumerator ValidateSeriesRotation()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Rotation", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, true);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.MatchResult, false);
            league.ConfirmTeam();
            var reserve = SignSeriesReserve(league, league.OpeningDate);
            league.SetMobaBanPickMode(LegacyOpeningMobaTactics.BanPickMode.CustomAuto);
            LegacyOpeningLeague.LeagueTeam Team() => (LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam");
            var starter = Team().Members[0];
            var original = Team().MobaTactics.GetPickPreferences(0).ToArray();
            var priority = new[] { 9, 7, 8, 6, 5, 4, 3, 2, 1 };
            Require(Team().MobaTactics.GetPickPreferences(5).All(id => id == 0), "A signing starts with no preferred heroes.");
            foreach (int hero in priority)
                Team().MobaTactics.AddPick(5, hero);

            Require((bool)Invoke(Invoke(league, "GetOpeningCup", 501), "Register", new DateTime(2017, 2, 1)),
                "Register for the real Youth Cup bracket.");
            league.AdvanceAiMatchesThrough(Semi);
            Advance(league, Qualifier);
            void Settle(LegacyOpeningMobaMatchInput match, bool win)
            {
                var clock = new LegacyMobaMatchClock(false);
                clock.BeginTick(!win, win, 0, 0);
                Require(league.TryRecordMobaResult(match, clock, default, default), "The controlled result must settle.");
            }
            Settle(Draft(league, Qualifier), true);
            Advance(league, Semi);
            var fixture = league.GetDuePlayerFixture(Semi, _ => false);
            Require(fixture is { BestOf: 3, CompetitionId: 501 }, "Use the scheduled BO3 semifinal.");
            bool firstWin = Play(league, Semi);
            ExportSeriesSample(league, Semi, "MobaBenchNext");
            const string language = "ESC2027.Language";
            bool wasSet = PlayerPrefs.HasKey(language);
            int prior = PlayerPrefs.GetInt(language);
            var canvas = new GameObject("Rotation Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                void Substitute(bool english, int expectedId)
                {
                    PlayerPrefs.SetInt(language, english ? 1 : 0);
                    Invoke(home, "Show", league, Semi);
                    fixture = league.GetDuePlayerFixture(Semi, _ => false);
                    var report = OpenSeriesReport(home, league, fixture);
                    var next = report.Find("Close MOBA Result").GetComponent<Button>();
                    int number = league.GetMobaGames(fixture).Count + 1;
                    Require(next.IsInteractable() && next.GetComponentInChildren<Text>().text ==
                        (english ? "Next game" : "下一局") && report.Find("Upcoming MOBA Game").GetComponent<Text>()
                        .text.EndsWith(english ? $"Game {number}/3" : $"第{number}/3局"),
                        "The current report must point to the next unplayed game.");
                    report.Find("Leave MOBA Result").GetComponent<Button>().onClick.Invoke();
                    Require(!report.gameObject.activeInHierarchy &&
                        home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null &&
                        league.GetMobaGames(fixture).Count == number - 1, "Back does not start the next game.");
                    if (english)
                    {
                        ((Button)Read(home, "dateButton")).onClick.Invoke();
                        var entry = FindButton(home, "Resume MOBA Fixture");
                        Require(entry.isActiveAndEnabled && entry.IsInteractable() &&
                            entry.GetComponentInChildren<Text>().text.EndsWith("BO3 · Game 3/3 · Pregame"),
                            "The calendar shortcut must lead directly to the decider.");
                        entry.onClick.Invoke();
                    }
                    else
                        OpenSeriesReport(home, league, fixture).Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                    var overview = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                    Require(((Text)Read(overview, "gameCount")).text == (english ? "Game 3/3" : "第2/3局") &&
                        ((Text)Read(overview, "kickoff")).text == fixture.Date.ToString("tt h:mm", System.Globalization.CultureInfo.InvariantCulture),
                        "The actual game number and kickoff must survive switching languages.");
                    void Click(object owner, string field) => ((Button)Read(owner, field)).onClick.Invoke();
                    var advance = (Button)Read(overview, "startMatch");
                    void ExpectAction(string caption) => Require(advance.isActiveAndEnabled && advance.IsInteractable() &&
                        advance.GetComponentInChildren<Text>().text == caption, "Expected preparation action " + caption);
                    ExpectAction(english ? "Tactics" : "调整战术");
                    ValidateCupPage(home, league, overview, fixture, english);
                    advance.onClick.Invoke();
                    Click(overview, "overviewTab");
                    ValidatePregameReports(home, league, overview, fixture, english);
                    ExpectAction(english ? "BP settings" : "选禁设置");
                    advance.onClick.Invoke();
                    var bp = home.GetComponentInChildren<LegacyOpeningMobaBpPanel>();
                    var rows = ((IEnumerable)Read(bp, "rows")).Cast<LegacyOpeningMobaBpRow>().ToArray();
                    Require(rows.Length == 6 && ((Text)Read(rows[5], "lineupPosition")).text == (english ? "Bench" : "替补"),
                        "Custom Auto includes the reserve in the selected language.");
                    var priorityEditor = ValidateBpMemberProfile(bp, league, english);
                    if (english)
                        priorityEditor.Close();
                    else
                    {
                        var editor = priorityEditor;
                        ValidateFirstChoice(home, league, editor);
                        CapturePreparationChange(home, league, Semi,
                            () => Click(((Array)Read(editor, "slots")).GetValue(0), "remove"));
                        SelectPriorityHero(editor, 10);
                        CapturePreparationChange(home, league, Semi, () => Click(editor, "priorityAction"));
                        Require(Team().MobaTactics.GetPickPreferences(5).SequenceEqual(priority.Skip(1).Prepend(10)),
                            "A new first choice uses the free slot without dropping an existing pick.");
                        CapturePreparationChange(home, league, Semi,
                            () => Click(((Array)Read(editor, "slots")).GetValue(0), "remove"));
                        SelectPriorityHero(editor, 8);
                        var edit = CapturePreparationChange(home, league, Semi, () => Click(editor, "priorityAction"));
                        editor.Close();
                        priority = new[] { 8, 7, 6, 5, 4, 3, 2, 1, 0 };
                        Require(Team().MobaTactics.GetPickPreferences(5).SequenceEqual(priority) &&
                            Team().MobaTactics.GetPickPreferences(0).SequenceEqual(original), "Edit only the reserve's order.");
                        league = RestorePreparation(home, edit, Semi, number, 2);
                        fixture = league.GetDuePlayerFixture(Semi, _ => false);
                        Require(home.GetComponentInChildren<LegacyOpeningMobaBpPanel>() != null &&
                            canvas.GetComponentInChildren<LegacyOpeningMobaPickSelector>() == null &&
                            Team().MobaTactics.GetPickPreferences(5).SequenceEqual(priority),
                            "Resume the BP settings including the edit made before closing the selector.");
                        ExpectAction("已恢复 · 进入选禁");
                        var bans = Team().MobaTactics.BanPreferences.ToArray();
                        int slot = Array.FindIndex(bans, id => id != 0);
                        Require(slot >= 0, "Use a configured ban for the cancel and confirm checks.");
                        var banEdit = ((Button[])Read(bp, "banEdits"))[slot];
                        LegacyOpeningMobaBanSelector ClearBan()
                        {
                            banEdit.onClick.Invoke();
                            var selector = canvas.GetComponentInChildren<LegacyOpeningMobaBanSelector>();
                            var filter = (Toggle)Read(((Array)Read(selector, "filters")).GetValue(4), "toggle");
                            filter.isOn = true;
                            Require(selector.GetComponentsInChildren<LegacyOpeningMobaBanCard>().Any(card =>
                                ((GameObject)Read(card, "highlight")).activeSelf &&
                                (int)Read(card, "HeroId") == (int)Read(selector, "focusedHero")),
                                "The ban detail must follow a visible hero after filtering.");
                            Click(((Array)Read(selector, "slots")).GetValue(slot), "remove");
                            return selector;
                        }
                        var confirmed = CapturePreparationChange(home, league, Semi, () =>
                        {
                            ClearBan().Cancel();
                            Require(Team().MobaTactics.BanPreferences.SequenceEqual(bans),
                                "Cancel discards the temporary ban list without a checkpoint.");
                            Click(ClearBan(), "confirm");
                        });
                        var record = JsonUtility.FromJson(confirmed.Json, confirmed.Type);
                        var (changedLeague, _) = ((LegacyOpeningLeague, DateTime))Invoke(record, "Restore");
                        bans[slot] = 0;
                        var changedTeam = (LegacyOpeningLeague.LeagueTeam)Read(changedLeague, "PlayerTeam");
                        Require(changedTeam.MobaTactics.BanPreferences.SequenceEqual(bans),
                            "The confirmed team ban change survives independently of player preferences.");
                        // Continue the existing native replay case with the original ban priorities.
                        league = RestorePreparation(home, edit, Semi, number, 2);
                        fixture = league.GetDuePlayerFixture(Semi, _ => false);
                    }
                    Click(overview, "overviewTab");
                    Require(((Button)Read(overview, "adjust")).isActiveAndEnabled, "Adjust from the visible overview.");
                    var adjusted = CapturePreparationChange(home, league, Semi, () => Click(overview, "adjust"));
                    league = RestorePreparation(home, adjusted, Semi, number, 2);
                    fixture = league.GetDuePlayerFixture(Semi, _ => false);
                    ExpectAction(english ? "Resumed · Start draft" : "已恢复 · 进入选禁");
                    var panel = home.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
                    ValidateBenchProfile(panel, league, english);
                    Click(((LegacyOpeningMobaTacticsRow[])Read(panel, "rows"))[0], "change");
                    var menu = (RectTransform)Read(panel, "swapMenu");
                    var option = menu.GetChild(5).GetComponent<Button>();
                    Require(option.image.color != menu.GetChild(0).GetComponent<Button>().image.color &&
                        option.IsInteractable() && option.GetComponentsInChildren<Text>()[1].text
                        .StartsWith(english ? "Bench · " : "替补 · "), "Identify the eligible substitute and role.");
                    if (english)
                    {
                        // Switch from the full lineup menu to the inspected reserve's five actual lanes.
                        ((LegacyOpeningMobaTacticsRow[])Read(panel, "rows"))[5].GetComponent<Button>().onClick.Invoke();
                        Click(panel, "startReserve");
                        option = menu.GetChild(0).GetComponent<Button>();
                        Require(menu.gameObject.activeSelf && option.IsInteractable() &&
                            option.GetComponentsInChildren<Text>()[0].text == Team().Members[0].Draft.PlayerIdentity.Nickname &&
                            option.GetComponentsInChildren<Text>()[1].text.StartsWith("Replace · ") &&
                            !menu.GetChild(5).gameObject.activeSelf, "Choose the outgoing starter from the reserve profile.");
                    }
                    else
                    {
                        var firstRow = ((LegacyOpeningMobaTacticsRow[])Read(panel, "rows"))[0];
                        firstRow.GetComponent<Button>().onClick.Invoke();
                        Click(overview, "tacticsTab");
                        Require(panel.GetComponentInChildren<LegacyOpeningPlayerDetail>() != null,
                            "Selecting the current tab must not discard the open starter card.");
                        Click(panel, "startReserve");
                        option = menu.GetChild(5).GetComponent<Button>();
                        Require(menu.gameObject.activeInHierarchy && option.IsInteractable(),
                            "Replace the inspected starter directly from the profile.");
                    }
                    var previousStarter = Team().Members[0];
                    long balanceBefore = league.Balance;
                    var money = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings")
                        .GetMethod("FormatMoney", BindingFlags.NonPublic | BindingFlags.Static);
                    string Amount(long value) => (string)money.Invoke(null, new object[] { value, false });
                    var hover = option.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                    hover.OnPointerEnter(null);
                    var comparison = panel.transform.Find("MOBA Swap Comparison");
                    var estimate = comparison.Find("Estimated Bonuses").GetComponent<Text>();
                    var positions = comparison.Find("Assignments").GetComponent<Text>();
                    long paid = reserve.Contract.MatchBonus;
                    Require(comparison.gameObject.activeInHierarchy && !comparison.GetComponent<CanvasGroup>().blocksRaycasts &&
                        positions.text.Contains(previousStarter.Draft.PlayerIdentity.Nickname) &&
                        positions.text.Contains(english ? "→ Bench" : "→ 替补") &&
                        estimate.text.Contains(Amount(number == 2 ? 0L : paid) + " → " + Amount(paid)) &&
                        estimate.text.Contains(english ? "still counts" : "仍计入奖金"),
                        "Game two adds the reserve bonus. Benching that player for game three cannot remove it.");
                    league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, false);
                    hover.OnSelect(null);
                    Require(estimate.text.Contains(english ? "No win bonuses" : "不结算胜场奖金") &&
                        !estimate.text.Contains("→"), "Disabled settlement must suppress the estimate.");
                    league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, true);
                    hover.OnPointerEnter(null);
                    Require(Team().Members[0] == previousStarter && league.Balance == balanceBefore &&
                        league.GetMobaGames(fixture).Count == number - 1, "Preview does not substitute, settle or charge.");
                    var swap = CapturePreparationChange(home, league, Semi, () => option.onClick.Invoke());
                    Require(!menu.gameObject.activeSelf && !comparison.gameObject.activeSelf &&
                        Team().Members[0].Id == expectedId, "Swap the actual starter and dismiss the comparison.");
                    var profile = panel.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                    Require(profile != null && (int)Read(profile, "displayedMemberId") == expectedId &&
                        ((Text)Read(profile, "lineup")).text == (english ? "Starter" : "首发"),
                        "The swap opens the new starter, not the player who left the lineup.");
                    league = RestorePreparation(home, swap, Semi, number, 2);
                    fixture = league.GetDuePlayerFixture(Semi, _ => false);
                    Require(panel.isActiveAndEnabled && Team().Members[0].Id == expectedId &&
                        !menu.gameObject.activeSelf && panel.GetComponentInChildren<LegacyOpeningPlayerDetail>() == null,
                        "Resume on Tactics with the substitute already in place and the temporary profile closed.");
                    ValidateBenchProfile(panel, league, english);
                    league = ValidatePreparationSettings(home, league, Semi, number, 2, english);
                    fixture = league.GetDuePlayerFixture(Semi, _ => false);
                    Click(overview, "overviewTab");
                    ValidatePregameReports(home, league, overview, fixture, english);
                    ExpectAction(english ? "Resumed · Start draft" : "已恢复 · 进入选禁");
                    if (english)
                        advance.onClick.Invoke();
                    else
                    {
                        Click(overview, "close");
                        Require((long)Read(Invoke(overview, "CapturePreparation"), "fixtureTicks") == 0,
                            "Closing preparation must clear the resume destination.");
                    }
                }
                Substitute(false, reserve.Id);
                league = Restore(league, Semi);
                fixture = league.GetDuePlayerFixture(Semi, _ => false);
                Require(league.GetMobaGames(fixture).Single().Statistics.Player[0].MemberId == starter.Id &&
                    Team().MobaTactics.GetPickPreferences(0).SequenceEqual(priority) &&
                    Team().MobaTactics.GetPickPreferences(5).SequenceEqual(original), "Reload keeps game one and both orders.");
                LegacyOpeningMobaDraft draft;
                ValidateConcealedDraft(home, Restore(league, Semi), reserve.Id);
                (league, draft) = ValidatePartialDraft(home, league, Semi, 1729, 2);
                int available = priority.First(id => id != 0 && !draft.PlayerBans.Contains(id) && !draft.OpponentBans.Contains(id));
                var second = draft.CreateMatchInput(1731);
                Require(second.GameNumber == 2 && second.Player.Starters[0].MemberId == reserve.Id &&
                    second.Player.Starters[0].HeroId == available, "Game two uses the incoming player's first unbanned hero.");
                typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Internal).SetValue(draft, second.Seed);
                Invoke(home, "ParkDraft");
                var parked = CaptureParked(home, league, Semi);
                void ReopenSecondGame() => (league, draft) = RestoreParked(home, parked, Semi, second.Seed);
                ReopenSecondGame();
                var reopened = draft.CreateMatchInput(second.Seed);
                RequirePreparationOrders(reopened.Player, false);
                Require(reopened.GameNumber == 2 &&
                    reopened.Player.Starters.Select(row => (row.MemberId, row.HeroId, row.SkillIndex)).SequenceEqual(
                        second.Player.Starters.Select(row => (row.MemberId, row.HeroId, row.SkillIndex))),
                    "Reload the parked second game with the same five players, heroes and skills.");
                home.EnableNativeMobaMatchRunner();
                Invoke(home, "OpenRecruitment");
                // UITransfer opens the free-agent list. Player details contain the bench actions.
                home.GetComponentsInChildren<Button>().First(row => row.name == "Free Agent" && row.IsInteractable())
                    .onClick.Invoke();
                home.GetComponentsInChildren<Button>().Single(row => row.name == "Free Agent Squad Options")
                    .onClick.Invoke();
                Require((bool)Read(home, "DraftAtHome") &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Reserve Heading" &&
                        label.text.Contains("阵容已锁定")),
                    "Squad & contract must explain the lock for the parked draft.");
                foreach (var action in new[] { "Start Reserve", "Choose Reserve Slot" })
                    Require(!home.GetComponentsInChildren<Button>().Single(b => b.name == action).IsInteractable(),
                        action + " cannot change starters after completing the picks.");
                Require(!(bool)Invoke(league, "TryStartReserve", ((IEnumerable)Read(league, "Reserves")).Cast<object>().Single(), 0),
                    "Returning to the club cannot detach completed picks from the incoming starter.");
                Invoke(home, "CloseRecruitment");
                ValidateParkedReport(home, league, draft, false);
                var live = LegacyMobaSpectatorValidation.ValidateReserveReplay(home, league, reopened, firstWin);
                while (live.MoveNext())
                    yield return live.Current;

                // Keep the guaranteed 1-1 and receipt case independent of the native winner.
                PlayerPrefs.SetInt(language, 0);
                ReopenSecondGame();
                ValidateParkedSkills(home, draft);
                var changedPicks = draft.PlayerPicks.ToArray();
                parked = CaptureParked(home, league, Semi);
                ReopenSecondGame();
                Require(draft.PlayerPicks.SequenceEqual(changedPicks),
                    "A research edit must survive a full reload, including the actual effect, index and member.");
                PlayerPrefs.SetInt(language, 1);
                ValidateParkedReport(home, league, draft, true);
                ValidateDraftLanguage(home, true);
                second = draft.CreateMatchInput(second.Seed);
                var clock = new LegacyMobaMatchClock(false);
                clock.BeginTick(firstWin, !firstWin, 0, 0);
                var stats = NativeGame(second);
                Require((bool)Invoke(home, "CompleteMobaMatch", second, clock, stats.Player, stats.Opponent, stats.Statistics),
                    "Settle game two with native statistics and unlock the decider.");
                Substitute(true, starter.Id);
                var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                Require(board != null && ((Button)Read(board, "pass")).IsInteractable(), "Enter the actual decider draft.");
                board.GetType().GetField("random", Internal).SetValue(board, new Random(1729));
                ((Button)Read(board, "pass")).onClick.Invoke();
                var decider = (LegacyOpeningMobaDraft)Read(board, "draft");
                const int seed = 1732;
                typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Internal).SetValue(decider, seed);
                var picks = decider.PlayerPicks.ToArray();
                ((Button)Read(board, "returnToClub")).onClick.Invoke();
                (league, draft) = RestoreParked(home, CaptureParked(home, league, Semi), Semi, seed);
                Require(draft.PlayerPicks.SequenceEqual(picks), "Reload the same five picks after reviewing the earlier games.");
                ValidateParkedReport(home, league, draft, true);
                var third = draft.CreateMatchInput(seed);
                RequirePreparationOrders(third.Player, true);
                Require(third.GameNumber == 3 && third.Player.Starters[0].MemberId == starter.Id &&
                    Team().MobaTactics.GetPickPreferences(0).SequenceEqual(original) &&
                    Team().MobaTactics.GetPickPreferences(5).SequenceEqual(priority), "Return both orders for the decider.");
                ValidateRotationLoss(Restore(league, Semi));
                float before = Morale(league, reserve.Id);
                stats = NativeGame(third);
                var finish = new LegacyMobaMatchClock(false);
                finish.BeginTick(false, true, 0, 0);
                Require((bool)Invoke(home, "CompleteMobaMatch", third, finish, stats.Player, stats.Opponent, stats.Statistics),
                    "Complete a controlled victory with the original five back in the lineup.");
                Require(league.GetMobaGames(third.Fixture).Count == 3 && league.GetMobaResult(third.Fixture)?.WinnerSide == 0 &&
                    league.GetDuePlayerFixture(Semi, _ => false) == null, "Close the semifinal at 2-1.");
                var settled = league.GetMobaResult(third.Fixture);
                float gain = Morale(league, reserve.Id) - before;
                Require(gain is >= 1f and <= 2.5f && Math.Abs(gain - MoraleAmount(settled, reserve.Id)) < 0.0001f &&
                    !league.TryRecordMobaResult(third, finish, stats.Player, stats.Opponent, stats.Statistics),
                    "The game-two substitute gains morale even after returning to the bench.");
                var restored = Restore(league, Semi);
                Require(Math.Abs(Morale(restored, reserve.Id) - before - gain) < 0.0001f,
                    "A duplicate finish and checkpoint reload must not award morale twice.");
                ValidateMoodReceipt(restored, settled);
                ValidateRotationReceipt(home, restored, third.Fixture.Date, reserve);
                ValidateMatchMood(home, Restore(restored, Semi), reserve.Id);
            }
            finally
            {
                if (wasSet) PlayerPrefs.SetInt(language, prior);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas);
            }
        }

        internal static void ValidateCupPage(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningMobaOverview overview, LegacyOpeningLeague.PlayerFixture fixture, bool english)
        {
            var tab = (Button)Read(overview, "cupTab");
            var root = overview.GetComponentsInChildren<Transform>().Single(t => t.name == "MOBA Cup");
            var records = root.Find("RecordInfo");
            var games = league.GetMobaGames(fixture).ToArray();
            int wins = games.Count(game => game.WinnerSide == 0);
            long balance = league.Balance;
            Require(tab.GetComponentInChildren<Text>().text == (english ? "Cup" : "杯赛") &&
                ((RectTransform)Read(overview, "selectedTab")).anchoredPosition == ((RectTransform)tab.transform).anchoredPosition &&
                !((RectTransform)Read(overview, "body")).gameObject.activeSelf &&
                records.Find("Score").GetComponent<Text>().text == $"{wins} - {games.Length - wins}" &&
                root.Find("SponsorInfo/Cover").gameObject.activeSelf,
                "Open the cup tab with this series score and locked sponsors between games.");
            root.Find("CupInfo/BtnDetail").GetComponent<Button>().onClick.Invoke();
            var details = home.GetComponentsInChildren<Button>().Single(button => button.name == "Close Club Cup");
            Require(details.transform.parent.Find("OverView").gameObject.activeInHierarchy,
                "Cup details must open on the original overview.");
            details.onClick.Invoke();
            Require(root.gameObject.activeInHierarchy && league.Balance == balance,
                "Closing this edition must keep the original cup tab and balance.");
            foreach (var game in games)
            {
                var row = records.GetComponentsInChildren<Button>().Single(b => b.name == $"Cup Game {game.GameNumber}");
                Require(row.transform.Find("Text").GetComponent<Text>().text ==
                    (english ? "Kills" : "击杀") + $"\n{game.Player.Kills} : {game.Opponent.Kills}",
                    "Distinguish individual kills from the series score.");
                row.onClick.Invoke();
                var report = home.transform.Find("MOBA Result/Result Panel");
                int won = games.Take(game.GameNumber).Count(item => item.WinnerSide == 0);
                Require(report.gameObject.activeInHierarchy && !row.IsInteractable() &&
                    LegacyMobaNativeClubValidation.DisplayedScore(report) == $"{won} : {game.GameNumber - won}",
                    "Inspect the selected game without changing the series.");
                report.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                Require(row.isActiveAndEnabled && row.IsInteractable() && league.Balance == balance &&
                    league.GetMobaGames(fixture).SequenceEqual(games), "Return to the same cup without settling again.");
            }
        }

        internal static void ValidatePregameReports(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningMobaOverview overview, LegacyOpeningLeague.PlayerFixture fixture, bool english)
        {
            var games = league.GetMobaGames(fixture).ToArray();
            var list = (ScrollRect)Read(overview, "pastRecords");
            var buttons = list.content.GetComponentsInChildren<Button>();
            long balance = league.Balance;
            Require(games.Length > 0 && buttons.Length >= games.Length && list.content.rect.height > 0,
                "Each completed game of the current series must be reviewable before the next draft.");
            for (int i = 0; i < games.Length; i++)
            {
                var game = games[games.Length - 1 - i];
                int blue = games.Take(game.GameNumber).Count(item => item.WinnerSide == 0);
                string score = $"{blue} : {game.GameNumber - blue}";
                string Cell(string name) => buttons[i].transform.Find(name).GetComponent<Text>().text;
                Require(buttons[i].IsInteractable() && Cell("cp").StartsWith(english ?
                    $"This series · Game {game.GameNumber} " : $"本场第{game.GameNumber}局 ") &&
                    Cell("vs") == (english ? "Series " : "总比分 ") + score &&
                    Cell("View Report") == (english ? "View report" : "查看战报") &&
                    Cell("date").Length > 0 && Cell("t1").Length > 0 && Cell("t2").Length > 0,
                    "Review newest first with the score through each game.");
                buttons[i].onClick.Invoke();
                var report = home.transform.Find("MOBA Result/Result Panel");
                var back = report.Find("Close MOBA Result").GetComponent<Button>();
                Require(report.gameObject.activeInHierarchy && LegacyMobaNativeClubValidation.DisplayedScore(report) == score &&
                    back.IsInteractable() && back.GetComponentInChildren<Text>().text == (english ? "Back" : "返回") &&
                    !report.Find("Leave MOBA Result").gameObject.activeSelf && !buttons[i].IsInteractable(),
                    "The report cannot start the next game or accept clicks through to preparation.");
                if (game.Statistics != null)
                    for (int slot = 0; slot < 5; slot++)
                        Require(report.Find($"MOBA Scoreboard/Common/Statistics/team1/player{slot + 1}/name").GetComponent<Text>().text ==
                            game.Statistics.Player[slot].Nickname, "Show that game's five players, including substitutes.");
                back.onClick.Invoke();
                var events = UnityEngine.EventSystems.EventSystem.current;
                Require(!report.gameObject.activeInHierarchy && buttons[i].IsInteractable() &&
                    (events == null || events.currentSelectedGameObject == buttons[i].gameObject) &&
                    league.GetMobaGames(fixture).SequenceEqual(games) && league.GetMobaResult(fixture) == null &&
                    league.Balance == balance, "Return to the same preparation without posting a result or charging a bonus.");
            }
        }

        private static (Type Type, string Json) CapturePreparationChange(LegacyOpeningHomeView home,
            LegacyOpeningLeague league, DateTime day, Action change)
        {
            var changed = typeof(LegacyOpeningHomeView).GetEvent("CheckpointChanged", Internal);
            int writes = 0;
            (Type Type, string Json) snapshot = default;
            Action<DateTime> checkpoint = date =>
            {
                Require(date == day, "Preparation must save on the current match day.");
                writes++;
                snapshot = CaptureParked(home, league, day);
            };
            changed.GetAddMethod(true).Invoke(home, new object[] { checkpoint });
            try { change(); }
            finally { changed.GetRemoveMethod(true).Invoke(home, new object[] { checkpoint }); }
            Require(writes == 1, "Checkpoint each preparation action once, without leaving the page.");
            return snapshot;
        }

        private static LegacyOpeningLeague RestorePreparation(LegacyOpeningHomeView home,
            (Type Type, string Json) snapshot, DateTime day, int game, int step)
        {
            var saved = JsonUtility.FromJson(snapshot.Json, snapshot.Type);
            var (league, date) = ((LegacyOpeningLeague, DateTime))Invoke(saved, "Restore");
            var progress = Read(saved, "mobaPreparation");
            Require(date == day && (int)Read(progress, "gameNumber") == game && (int)Read(progress, "step") == step,
                "Tab changes must not advance the preparation action.");
            Invoke(home, "Show", league, date);
            var stale = Read(saved, "mobaPreparation");
            stale.GetType().GetField("gameNumber").SetValue(stale, game - 1);
            Require(!(bool)Invoke(home, "ResumeMobaPreparation", stale) &&
                !(bool)Invoke(home, "ResumeMobaPreparation", Activator.CreateInstance(progress.GetType())) &&
                home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null,
                "An old slot or a previous game cannot reopen a different preparation.");
            Require((bool)Invoke(home, "ResumeMobaPreparation", progress) &&
                league.GetMobaGames(league.GetDuePlayerFixture(day, _ => false)).Count == game - 1 &&
                !(bool)Read(league, "MobaLineupLocked"), "Reload without settling a game or locking the lineup.");
            return league;
        }

        private static void SelectPriorityHero(LegacyOpeningMobaPickSelector editor, int hero)
        {
            ((Toggle[])Read(editor, "roleFilters"))[0].isOn = true;
            var cards = editor.GetComponentsInChildren<LegacyOpeningMobaPickCard>();
            var card = cards.Single(item => (int)Read(item, "HeroId") == hero);
            ((Button)Read(card, "button")).onClick.Invoke();
            Require((int)Read(editor, "focusedHero") == hero &&
                cards.Single(item => item.transform.Find("select").gameObject.activeSelf) == card,
                "The original selection frame must follow the inspected hero, including dimmed picks.");
        }

        private static void ValidateFirstChoice(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningMobaPickSelector editor)
        {
            var tactics = ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).MobaTactics;
            var button = (Button)Read(editor, "priorityAction");
            var before = tactics.GetPickPreferences(5).ToArray();
            var snapshot = CapturePreparationChange(home, league, Semi, () =>
            {
                SelectPriorityHero(editor, 10);
                Require(!button.IsInteractable() && button.GetComponentInChildren<Text>().text == "已满，拖动头像替换",
                    "A full order must not discard an existing choice.");
                button.onClick.Invoke();
                Require(tactics.GetPickPreferences(5).SequenceEqual(before), "Do not replace a full list implicitly.");
                SelectPriorityHero(editor, 7);
                Require(button.IsInteractable() && button.GetComponentInChildren<Text>().text == "设为首选",
                    "An existing hero can move to the top even when all slots are occupied.");
                button.onClick.Invoke();
                button.onClick.Invoke();
                Require(!button.IsInteractable() && button.GetComponentInChildren<Text>().text == "已是首选",
                    "A second click on the first choice must not save again.");
            });
            var saved = JsonUtility.FromJson(snapshot.Json, snapshot.Type);
            var (restored, _) = ((LegacyOpeningLeague, DateTime))Invoke(saved, "Restore");
            var team = (LegacyOpeningLeague.LeagueTeam)Read(restored, "PlayerTeam");
            Require(team.MobaTactics.GetPickPreferences(5).SequenceEqual(new[] { 7, 9, 8, 6, 5, 4, 3, 2, 1 }),
                "Promote only the inspected hero and preserve the other eight through reload.");
            SelectPriorityHero(editor, 9);
            CapturePreparationChange(home, league, Semi, button.onClick.Invoke);
            Require(tactics.GetPickPreferences(5).SequenceEqual(before), "Restore the order before removing the top pick.");
        }

        private static LegacyOpeningMobaPickSelector ValidateBpMemberProfile(LegacyOpeningMobaBpPanel bp,
            LegacyOpeningLeague league, bool english)
        {
            var roster = ((IEnumerable)Read(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
            var rows = ((IEnumerable)Read(bp, "rows")).Cast<LegacyOpeningMobaBpRow>().ToArray();
            var tactics = ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).MobaTactics;
            var before = tactics.GetPickPreferences(5).ToArray();
            var scroll = (ScrollRect)Read(bp, "lineup");
            scroll.verticalNormalizedPosition = 0f;
            var offset = scroll.content.anchoredPosition;
            var starter = rows[0].GetComponent<Button>();
            Require(starter.IsInteractable(), "The original BP member button must be available in Custom Auto.");
            starter.onClick.Invoke();
            var frame = (RectTransform)Read(bp, "profile");
            var detail = (LegacyOpeningPlayerDetail)Read(bp, "detail");
            Require(frame.gameObject.activeInHierarchy && !starter.IsInteractable() &&
                (int)Read(detail, "displayedMemberId") == roster[0].Id, "The BP profile follows the current starter.");
            frame.Find("Btn_Close").GetComponent<Button>().onClick.Invoke();
            var reserve = rows[5].GetComponent<Button>();
            Require(reserve.IsInteractable() && scroll.content.anchoredPosition == offset, "Close without scrolling the lineup.");
            reserve.onClick.Invoke();
            var ability = (Button)Read(detail, "abilityTab");
            if (ability.IsInteractable())
                ability.onClick.Invoke();
            var more = (Button)Read(bp, "moreHeroes");
            Require((int)Read(detail, "displayedMemberId") == roster[5].Id && more.IsInteractable(),
                "Inspect the current bench member's ability and heroes from BP.");
            more.onClick.Invoke();
            var pool = (LegacyOpeningMobaPickSelector)Read(bp, "heroPool");
            Require(pool.isActiveAndEnabled && !frame.gameObject.activeSelf && Read(pool, "tactics") == null &&
                (int)Read(pool, "memberId") == roster[5].Id, "The full pool is read-only and belongs to the reserve.");
            var fighter = ((Toggle[])Read(pool, "roleFilters"))[1];
            fighter.isOn = true;
            var shortcut = (Button)Read(pool, "priorityAction");
            Require(!shortcut.gameObject.activeSelf, "A class is not a hero and cannot enter the priority editor.");
            var heroCard = pool.GetComponentsInChildren<LegacyOpeningMobaPickCard>().Last(item => (int)Read(item, "HeroId") != 0);
            ((Button)Read(heroCard, "button")).onClick.Invoke();
            int hero = (int)Read(heroCard, "HeroId");
            Require(shortcut.IsInteractable() && shortcut.GetComponentInChildren<Text>().text ==
                (english ? "Edit hero priority" : "编辑此英雄的优先级"), "Open priorities from the inspected hero.");
            shortcut.onClick.Invoke();
            var nested = (LegacyOpeningMobaPickSelector)Read(bp, "pickSelector");
            Require(!pool.isActiveAndEnabled && nested.isActiveAndEnabled && (int)Read(nested, "focusedHero") == hero &&
                (int)Read(nested, "memberId") == roster[5].Id, "Carry the hero and member into the priority editor.");
            ((Button)Read(nested, "close")).onClick.Invoke();
            Require(pool.isActiveAndEnabled && !frame.gameObject.activeSelf && fighter.isOn &&
                (int)Read(pool, "focusedHero") == hero && !reserve.IsInteractable() &&
                tactics.GetPickPreferences(5).SequenceEqual(before), "Return to the same filtered pool without changing picks.");
            ((Button)Read(pool, "close")).onClick.Invoke();
            var edit = (Button)Read(bp, "editPriority");
            Require(edit.IsInteractable() && !reserve.IsInteractable() && more.isActiveAndEnabled &&
                edit.GetComponentInChildren<Text>().text == (english ? "Edit pick priority" : "编辑选用优先级"),
                "Return to the ability tab with the localized priority action.");
            edit.onClick.Invoke();
            var editor = (LegacyOpeningMobaPickSelector)Read(bp, "pickSelector");
            Require(editor.isActiveAndEnabled && (int)Read(editor, "position") == 5 &&
                (int)Read(editor, "memberId") == roster[5].Id && !frame.gameObject.activeSelf &&
                editor.transform.Find("TipText").GetComponent<Text>().text.StartsWith(roster[5].Draft.PlayerIdentity.Nickname),
                "Edit the same player's priorities directly from the profile.");
            ((Toggle[])Read(editor, "roleFilters"))[4].isOn = true;
            Require(editor.GetComponentsInChildren<LegacyOpeningMobaPickCard>().Any(card =>
                (int)Read(card, "HeroId") == (int)Read(editor, "focusedHero")) &&
                tactics.GetPickPreferences(5).SequenceEqual(before), "Filtering must show a matching hero without changing priorities.");
            return editor;
        }

        private static void ValidateBenchProfile(LegacyOpeningMobaTacticsPanel panel, LegacyOpeningLeague league, bool english)
        {
            var roster = ((IEnumerable)Read(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
            var scroll = (ScrollRect)Read(panel, "lineup");
            var rows = scroll.content.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>();
            Require(rows.Length == roster.Length && rows.Length > 5 &&
                rows.Take(5).All(row => ((Button)Read(row, "change")).isActiveAndEnabled) &&
                rows.Skip(5).All(row => !((Button)Read(row, "change")).gameObject.activeSelf &&
                    !((GameObject)Read(row, "wrongPosition")).activeSelf &&
                    ((Text)Read(row, "lineupPosition")).text == (english ? "Bench" : "替补")),
                "Only starter rows have change buttons. Reserves have a bench label and no lane penalty.");
            var before = scroll.content.anchoredPosition;
            var card = rows[5].GetComponent<Button>();
            Require(card.IsInteractable(), "The original roster card must open the bench profile.");
            card.onClick.Invoke();
            var frame = panel.transform.Find("MOBA Lineup Profile");
            var detail = frame.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            Require(panel.transform.Find("Attitude").gameObject.activeSelf &&
                (int)Read(detail, "displayedMemberId") == roster[5].Id &&
                frame.Find("Title/Text").GetComponent<Text>().text == roster[5].Draft.PlayerIdentity.Nickname &&
                ((Text)Read(detail, "lineup")).text == (english ? "Reserve" : "替补") &&
                !((Button)Read(detail, "edit")).gameObject.activeSelf, "Inspect the current reserve without editing.");
            var ability = (Button)Read(detail, "abilityTab");
            if (ability.IsInteractable())
                ability.onClick.Invoke();
            var pool = detail.GetComponentInChildren<LegacyOpeningHeroPool>();
            var cards = ((Array)Read(pool, "cards")).Cast<object>()
                .Where(item => ((Image)Read(item, "portrait")).isActiveAndEnabled).ToArray();
            bool Localized(string value) => value.Length > 0 && value.Any(c => c >= 0x4e00 && c <= 0x9fff) != english;
            Require(cards.Length > 0 && cards.All(item => Localized(((Text)Read(item, "displayName")).text) &&
                Localized(((Text)Read(item, "level")).text)), "Compare hero names and proficiency in the selected language.");
            var more = (Button)Read(panel, "moreHeroes");
            var tactics = ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).MobaTactics;
            var priorities = tactics.GetPickPreferences(5).ToArray();
            var mode = league.MobaBanPickMode;
            Require(more.IsInteractable() && more.GetComponentInChildren<Text>().text == (english ? "More" : "更多"),
                "The reserve's full hero pool must be available outside the BP editor.");
            more.onClick.Invoke();
            var selector = (LegacyOpeningMobaPickSelector)Read(panel, "heroPool");
            Require(selector.transform.Find("Hero Priority") == null, "Tactics inspection cannot edit Custom Auto priorities.");
            var close = (Button)Read(selector, "close");
            Require(selector.isActiveAndEnabled && !card.IsInteractable() && close.IsInteractable() &&
                !selector.transform.Find("Select").gameObject.activeSelf && Read(selector, "tactics") == null &&
                !selector.transform.Find("Tittle").gameObject.activeSelf &&
                selector.transform.Find("Original Member Hero Pool/Member/head").GetComponent<Image>().sprite != null &&
                selector.transform.Find("Original Member Hero Pool/MemberText").GetComponent<Text>().text
                    .StartsWith(roster[5].Draft.PlayerIdentity.Nickname, StringComparison.Ordinal) &&
                close.GetComponentInChildren<Text>().text == (english ? "OK" : "确定"),
                "Inspect the selected player without enabling the underlying tactics or pick slots.");
            var grid = (ScrollRect)Read(selector, "grid");
            LegacyOpeningMobaPickCard[] VisibleCards() => grid.content.GetComponentsInChildren<LegacyOpeningMobaPickCard>();
            LegacyOpeningMobaPickCard[] VisibleHeroes() => VisibleCards().Where(c => Read(c, "category") == null).ToArray();
            var heroes = VisibleHeroes();
            Require(heroes.Length > cards.Length, "More must show heroes beyond the four-card preview.");
            ValidatePoolSkills(selector, roster[5], heroes, english);
            void CheckKnowledge(LegacyOpeningMobaPickCard item, int target)
            {
                var amount = (int)Invoke(Read(league, "Communication"), "HeroUnderstanding", roster[5].Id, target);
                var exp = (Text)Read(item, "knowledge");
                Require(exp.isActiveAndEnabled && !exp.raycastTarget && exp.text == amount.ToString() &&
                    item.transform.Find("Knowledge Book").GetComponent<Image>().sprite != null,
                    "Show the inspected reserve's knowledge independently of mastery.");
            }
            CheckKnowledge(heroes.Last(), (int)Read(heroes.Last(), "HeroId"));
            var roles = (Toggle[])Read(selector, "roleFilters");
            var levels = (Toggle[])Read(selector, "levelFilters");
            var classes = new[] { "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            var captions = english ? new[] { "Fighter", "Mage", "Assassin", "Tank", "ADC", "Support" }
                : new[] { "战士", "法师", "刺客", "坦克", "射手", "辅助" };
            var info = (RectTransform)Read(selector, "baseInfo");
            for (int i = 0; i < classes.Length; i++)
            {
                var all = VisibleCards();
                var category = all[i];
                CheckKnowledge(category, -1 - i);
                Require(all.Length == heroes.Length + classes.Length && (string)Read(category, "category") == classes[i] &&
                    ((Text)Read(category, "heroName")).text == captions[i] &&
                    !((Text)Read(category, "levelLabel")).isActiveAndEnabled,
                    "Keep all six localized class cards ahead of the hero grid.");
                var sprite = ((Image)Read(category, "portrait")).sprite;
                ((Button)Read(category, "button")).onClick.Invoke();
                Require(roles[0].isOn && VisibleCards().SequenceEqual(all) && VisibleHeroes().SequenceEqual(heroes),
                    "Inspecting a class must not apply a role filter or move the other cards.");
                CheckKnowledge(VisibleCards()[i], -1 - i);
                int shared = roster[5].Draft.Development.Skills.Count(s => s.HeroId == 0 && s.Character == classes[i]);
                var header = (Text)Read(selector, "categoryName");
                Require(header.isActiveAndEnabled && header.text.StartsWith(captions[i]) &&
                    sprite != null && ((Image)Read(selector, "categoryIcon")).sprite == sprite &&
                    !info.gameObject.activeSelf && (int)Read(selector, "visibleSkills") == shared &&
                    header.text.Contains(english ? "No shared skills" : "暂无该类别通用技巧") == (shared == 0),
                    "Inspect only the reserve's shared skills for the selected class.");
                if (shared > 0)
                {
                    var sharedCard = selector.GetComponentsInChildren<LegacyOpeningMobaPickSkill>().First();
                    ValidateSkillHint(selector, sharedCard, english);
                    Require(selector.transform.Find("Skill Detail/Content").GetComponent<Text>().text.Contains(
                        english ? "Select a hero" : "选择该类别的英雄"), "A class has no single hero mastery.");
                }
                roles[i + 1].isOn = true;
                Require(roles[i + 1].isOn && VisibleCards().Length == VisibleHeroes().Length + 1 &&
                    (string)Read(VisibleCards()[0], "category") == classes[i], "The role checkbox filters the grid.");
                var matching = VisibleHeroes();
                if (matching.Length > 0)
                {
                    ((Button)Read(matching[0], "button")).onClick.Invoke();
                    Require(info.gameObject.activeSelf && !header.isActiveAndEnabled &&
                        ((Text)Read(Read(selector, "detail"), "heroName")).text == ((Text)Read(matching[0], "heroName")).text,
                        "Inspect a matching hero without losing the class filter.");
                    ((Button)Read(VisibleCards()[0], "button")).onClick.Invoke();
                    Require(header.isActiveAndEnabled && !info.gameObject.activeSelf && roles[i + 1].isOn,
                        "Return to class skills even when the filter is already active.");
                }
                roles[0].isOn = true;
            }
            var last = heroes.Last();
            ((Button)Read(last, "button")).onClick.Invoke();
            Require(info.gameObject.activeSelf && !((RectTransform)Read(selector, "categoryHeader")).gameObject.activeSelf &&
                ((Text)Read(Read(selector, "detail"), "heroName")).text == ((Text)Read(last, "heroName")).text,
                "Inspect a different hero from this reserve's pool.");
            roles[1].isOn = true;
            Require(VisibleHeroes().Length > 0 && VisibleHeroes().Length < heroes.Length, "Filter by hero role.");
            ((Button)Read(VisibleCards()[0], "button")).onClick.Invoke();
            levels[1].isOn = true;
            Require((string)Read(VisibleCards().First(), "category") == classes[0] &&
                ((RectTransform)Read(selector, "categoryHeader")).gameObject.activeInHierarchy &&
                ((RectTransform)Read(selector, "categoryHeader")).Find("CharacterIcon/Icon").GetComponent<Image>().sprite != null &&
                !info.gameObject.activeSelf,
                "Mastery filters keep the class card without stale hero details.");
            roles[0].isOn = true;
            Require(((ScrollRect)Read(selector, "detailScroll")).gameObject.activeSelf == (VisibleHeroes().Length != 0),
                "All classes must hide hero details when no hero matches the mastery filter.");
            close.onClick.Invoke();
            Require(!selector.gameObject.activeSelf && more.IsInteractable() && !ability.IsInteractable() &&
                tactics.GetPickPreferences(5).SequenceEqual(priorities) && league.MobaBanPickMode == mode,
                "Return to the same ability tab without applying any preference or mode changes.");
            var start = (Button)Read(panel, "startReserve");
            Require(start.isActiveAndEnabled, "Return to the reserve's lineup action.");
            if (start.IsInteractable())
            {
                Require(start.GetComponentInChildren<Text>().text == (english ? "Choose starting position" : "选择首发位置"),
                    "Label the position chooser in the active language.");
                var menu = (RectTransform)Read(panel, "swapMenu");
                start.onClick.Invoke();
                Require(menu.gameObject.activeSelf && menu.Cast<Transform>().Count(child => child.gameObject.activeSelf) == 5 &&
                    Enumerable.Range(0, 5).All(i => menu.GetChild(i).GetComponentsInChildren<Text>()[0].text ==
                        roster[i].Draft.PlayerIdentity.Nickname), "Offer exactly the five current starters.");
                start.onClick.Invoke();
                Require(!menu.gameObject.activeSelf && Read(panel, "pendingReserve") == null,
                    "Cancel without changing the lineup.");
            }
            rows[0].GetComponent<Button>().onClick.Invoke();
            Require(start.IsInteractable() && (int)Read(detail, "displayedMemberId") == roster[0].Id && !ability.IsInteractable() &&
                start.GetComponentInChildren<Text>().text == (english ? "Swap players" : "换人或换位"),
                "Switch to a starter on the same ability tab and offer the whole roster.");
            start.onClick.Invoke();
            var fullMenu = (RectTransform)Read(panel, "swapMenu");
            Require(fullMenu.parent == frame.parent && fullMenu.GetSiblingIndex() > frame.GetSiblingIndex() &&
                fullMenu.Cast<Transform>().Count(child => child.gameObject.activeInHierarchy) == roster.Length &&
                (int)Read(panel, "swapSource") == 0 && Read(panel, "pendingReserve") == null,
                "The entire roster must render above the card, with the inspected starter as source.");
            start.onClick.Invoke();
            Require(!fullMenu.gameObject.activeSelf && frame.gameObject.activeSelf && !ability.IsInteractable(),
                "Cancel the swap without closing the player's ability tab.");
            ((Button)Read(detail, "overviewTab")).onClick.Invoke();
            frame.Find("Btn_Close").GetComponent<Button>().onClick.Invoke();
            Require(!frame.gameObject.activeSelf && panel.transform.Find("Attitude").gameObject.activeSelf &&
                scroll.content.anchoredPosition == before &&
                ((IEnumerable)Read(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().SequenceEqual(roster),
                "Return to the same roster position without changing any starter or reserve.");
        }

        private static void RequirePreparationOrders(object source, bool custom)
        {
            var lanes = Read(source, "CustomLanes");
            int defence = source is LegacyOpeningMobaTactics tactics
                ? tactics.GetInstruction(LegacyOpeningMobaTactics.Instruction.DefenceAttitude)
                : (int)Read(source, "DefenceAttitude");
            Require(defence == 1 && (bool)Read(lanes, "Enabled") == custom && (int)Read(lanes, "Mask") == 1 << 5,
                "Keep balanced defense and Top assigned to Mid, even when custom routing is inactive.");
        }

        private static LegacyOpeningLeague ValidatePreparationSettings(LegacyOpeningHomeView home,
            LegacyOpeningLeague league, DateTime day, int game, int step, bool english)
        {
            var panel = home.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
            var open = panel.transform.Find("Attitude/Button").GetComponent<Button>();
            var mid = ((Dropdown[])Read(panel, "instructions"))[1];
            int original = mid.value;
            int option = (original + 1) % 4;
            bool custom = game != 2;
            LegacyOpeningMobaTactics TeamOrders() => ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).MobaTactics;
            var before = Read(TeamOrders(), "CustomLanes");
            int defenceBefore = TeamOrders().GetInstruction(LegacyOpeningMobaTactics.Instruction.DefenceAttitude);
            Require(open.IsInteractable() && open.GetComponentInChildren<Text>().text == (english ? "Details" : "详情"),
                "Use the original pregame Details button after closing the player's profile.");
            (Type Type, string Json) Save(Action action) => CapturePreparationChange(home, league, day, action);
            object Progress((Type Type, string Json) data) =>
                Read(JsonUtility.FromJson(data.Json, data.Type), "mobaPreparation");
            var opened = Save(open.onClick.Invoke);
            Require((bool)Read(Progress(opened), "HasTacticsEdit"), "Opening the editor creates a resume point.");
            var overlay = panel.GetComponentInParent<Canvas>().rootCanvas.transform.Find("MOBA Preparation Tactics");
            var shell = overlay.Find("UICenter");
            var body = shell.Find("Tactics Panel");
            var defence = body.Find("Late/Defense/Dropdown").GetComponent<Dropdown>();
            var roam = body.Find("Early/Gank/Mid/Dropdown").GetComponent<Dropdown>();
            var attack = body.Find("Late/Attack");
            var enabled = attack.Find("Toggles/Custom").GetComponent<Toggle>();
            var route = attack.Find("CustomPanel/Mid/Positions/Position 0").GetComponent<Toggle>();
            var apply = shell.Find("Button_OK").GetComponent<Button>();
            Require(!open.IsInteractable() && apply.IsInteractable() && roam.value == original &&
                shell.Find("Title/Text").GetComponent<Text>().text == (english ? "Tactics Settings" : "战术设置") &&
                roam.options.Count == 4 && roam.options[0].text == (english ? "Gank Top" : "游走上路"),
                "The settings dialog locks the roster and preserves the mid-gank offset.");
            var status = shell.Find("Preparation Status").GetComponent<Text>();
            var discard = overlay.Find("Cancel Confirmation/Animation/btn/btnConfirm").GetComponent<Button>();
            var keep = overlay.Find("Cancel Confirmation/Animation/btn/btnCancel").GetComponent<Button>();
            var starter = ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).Members[0];
            string nickname = starter.Draft.PlayerIdentity.Nickname;
            Require(apply.GetComponentInChildren<Text>().text == (english ? "Apply tactics" : "应用战术") &&
                status.text == (english ? "Apply to confirm" : "应用后生效"), "Explain when the orders take effect.");
            Save(() => defence.value = (defenceBefore + 1) % 3);
            Save(() => roam.value = option);
            enabled.isOn = true;
            bool proposed = !route.isOn;
            Save(() => route.isOn = proposed);
            var question = Save(shell.Find("Btn_Close").GetComponent<Button>().onClick.Invoke);
            league = RestorePreparation(home, question, day, game, step);
            Require(discard.isActiveAndEnabled && discard.IsInteractable() && !apply.IsInteractable() &&
                !open.IsInteractable() && !roam.IsInteractable() && enabled.isOn && route.isOn == proposed &&
                route.GetComponentInChildren<Text>(true).text == (english ? "Top\n" : "上单\n") + nickname &&
                status.text == (english ? "Draft restored\nNot applied" : "已恢复草稿\n尚未应用") &&
                overlay.Find("Cancel Confirmation/Animation/content").GetComponent<Text>().text ==
                    (english ? "Discard these changes and keep the previous tactics?" : "放弃本次修改并保留原战术？"),
                "Restore the exact substitute's proposal and the blocking question without applying it.");
            apply.onClick.Invoke();
            Require(discard.isActiveAndEnabled && mid.value == original, "Ignore stale Apply events behind the question.");
            var editing = Save(keep.onClick.Invoke);
            Require(!(bool)Read(Progress(editing), "pendingDiscardPrompt") && apply.IsInteractable() &&
                roam.value == option && !discard.isActiveAndEnabled, "Keep editing without losing the unconfirmed choice.");
            var key = (Action<KeyCode>)Read(overlay.GetComponent<LegacyMobaLiveTacticsKeys>(), "handle");
            Save(() => key(KeyCode.Escape));
            var discarded = Save(discard.onClick.Invoke);
            Require(!(bool)Read(Progress(discarded), "HasTacticsEdit") && open.IsInteractable() &&
                !overlay.gameObject.activeSelf && mid.value == original && before.Equals(Read(TeamOrders(), "CustomLanes")) &&
                TeamOrders().GetInstruction(LegacyOpeningMobaTactics.Instruction.DefenceAttitude) == defenceBefore,
                "Discard clears the recovery edit without changing the team's orders.");

            if (game == 2)
            {
                void Reject(Action<object, object> damage)
                {
                    var progress = Progress(editing);
                    var edit = Read(progress, "pendingTactics");
                    damage(progress, edit);
                    progress.GetType().GetField("pendingTactics").SetValue(progress, edit);
                    Invoke(panel, "ResumeSettings", progress);
                    Require(open.IsInteractable() && !overlay.gameObject.activeSelf && mid.value == original &&
                        before.Equals(Read(TeamOrders(), "CustomLanes")) &&
                        !(bool)Read(Invoke(home.GetComponentInChildren<LegacyOpeningMobaOverview>(), "CapturePreparation"),
                            "HasTacticsEdit"), "Reject mismatched preparation data while retaining committed orders.");
                }
                Reject((progress, _) => Array.Reverse((int[])Read(progress, "editingStarters")));
                Reject((_, edit) => ((int[])Read(edit, "instructions"))[1] = 0);
                Reject((_, edit) => edit.GetType().GetField("laneMask").SetValue(edit, 1 | (1 << 5)));
                Reject((_, edit) => edit.GetType().GetField("tick").SetValue(edit, 1));
            }
            Save(open.onClick.Invoke);
            Require(defence.value == defenceBefore && roam.value == original, "Discarded edits must not leak on reopen.");
            defence.value = 1;
            enabled.isOn = true;
            route.isOn = true;
            if (!custom)
                attack.Find("Toggles/Common").GetComponent<Toggle>().isOn = true;
            var pending = Save(() => roam.value = option);
            league = RestorePreparation(home, pending, day, game, step);
            Require(apply.IsInteractable() && !discard.isActiveAndEnabled && mid.value == original && roam.value == option &&
                defence.value == 1 && enabled.isOn == custom && route.isOn && before.Equals(Read(TeamOrders(), "CustomLanes")),
                "Restore the inactive or active custom plan without committing the edit or advancing to BP.");
            var saved = Save(apply.onClick.Invoke);
            Require(!(bool)Read(Progress(saved), "HasTacticsEdit") && mid.value == option && open.IsInteractable(),
                "Apply all orders and clear the pending edit in one checkpoint.");
            league = RestorePreparation(home, saved, day, game, step);
            RequirePreparationOrders(TeamOrders(), custom);
            Require(mid.value == option && TeamOrders().GetInstruction(LegacyOpeningMobaTactics.Instruction.MidGank) == option + 1 &&
                panel.transform.Find("Attitude/Title").GetComponent<Text>().text.Contains(english ? "Defense: Normal" : "防守 普通"),
                "Restoring the preparation must update the summary and the five quick orders.");
            open.onClick.Invoke();
            Require(defence.value == 1 && enabled.isOn == custom && route.isOn && roam.value == option,
                "Reopen with the saved assignment, including an inactive custom plan.");
            var unchanged = Save(apply.onClick.Invoke);
            Require(!(bool)Read(Progress(unchanged), "HasTacticsEdit"), "Applying unchanged orders closes the editor.");
            return league;
        }

        internal static LegacyOpeningLeague ValidateDeciderPreparation(LegacyOpeningHomeView home,
            LegacyOpeningLeague league, DateTime day)
        {
            var overview = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            var advance = (Button)Read(overview, "startMatch");
            advance.onClick.Invoke();
            var panel = home.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
            var instruction = ((Dropdown[])Read(panel, "instructions"))[0];
            int option = (instruction.value + 1) % instruction.options.Count;
            var tactics = CapturePreparationChange(home, league, day, () => instruction.value = option);
            league = RestorePreparation(home, tactics, day, 5, 1);
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            ValidateBenchProfile(panel, league, english);
            Require(panel.isActiveAndEnabled && instruction.value == option && advance.IsInteractable() &&
                advance.GetComponentInChildren<Text>().text == (english ? "Resumed · BP settings" : "已恢复 · 选禁设置"),
                "Restore the Jungle order and continue to BP settings at 2-2.");
            league = ValidatePreparationSettings(home, league, day, 5, 1, english);
            foreach (string tab in new[] { "overviewTab", "cupTab", "bpTab", "tacticsTab" })
            {
                var navigation = CapturePreparationChange(home, league, day, () => ((Button)Read(overview, tab)).onClick.Invoke());
                league = RestorePreparation(home, navigation, day, 5, 1);
                if (tab == "cupTab")
                    ValidateCupPage(home, league, overview, league.GetDuePlayerFixture(day, _ => false), english);
                Require(((RectTransform)Read(overview, "selectedTab")).anchoredPosition ==
                    ((RectTransform)((Button)Read(overview, tab)).transform).anchoredPosition &&
                    advance.GetComponentInChildren<Text>().text == (english ? "Resumed · BP settings" : "已恢复 · 选禁设置") &&
                    instruction.value == option, "A tab-only save keeps the 2-2 decider, tactics and next action.");
            }
            advance.onClick.Invoke();
            var bp = home.GetComponentInChildren<LegacyOpeningMobaBpPanel>();
            var mode = league.MobaBanPickMode == LegacyOpeningMobaTactics.BanPickMode.FullAuto
                ? LegacyOpeningMobaTactics.BanPickMode.CustomAuto : LegacyOpeningMobaTactics.BanPickMode.FullAuto;
            var choice = ((Array)Read(bp, "modes")).Cast<object>()
                .Single(item => (LegacyOpeningMobaTactics.BanPickMode)Read(item, "mode") == mode);
            var settings = CapturePreparationChange(home, league, day, () => ((Toggle)Read(choice, "toggle")).isOn = true);
            league = RestorePreparation(home, settings, day, 5, 2);
            Require(bp.isActiveAndEnabled && league.MobaBanPickMode == mode &&
                advance.GetComponentInChildren<Text>().text == (english ? "Resumed · Start draft" : "已恢复 · 进入选禁"),
                "Reopen game five at the chosen BP mode.");
            if (mode == LegacyOpeningMobaTactics.BanPickMode.CustomAuto)
            {
                ValidateBpMemberProfile(bp, league, english).Close();
                Require(advance.IsInteractable(), "Closing the decider priority editor restores draft navigation.");
            }
            return league;
        }

        private static void ValidateDraftFilters(Transform frame, bool english, int hero)
        {
            var enemy = frame.Find("Red Details");
            var mastery = enemy.Find("Mastery Filter").GetComponent<Dropdown>();
            var role = enemy.Find("Role Filter").GetComponent<Dropdown>();
            var pool = enemy.Find("Hero Pool Viewport/Viewport/Hero Pool");
            var clear = enemy.Find("Clear Filters").GetComponent<Button>();
            var own = frame.Find("Blue Details/Role Filter").GetComponent<Dropdown>();
            var confirm = frame.Find("Confirm Selection").GetComponent<Button>();
            Require(mastery.options.Count == 7 && role.options.Count == 7 &&
                mastery.options[6].text == (english ? "Legendary" : "传奇级") &&
                role.options[6].text == (english ? "Support" : "辅助") &&
                mastery.template.GetComponentInChildren<Toggle>(true) != null && role.image.raycastTarget,
                "Offer direct mastery and role choices on the opposing pool.");
            var all = VisibleDraftCards(pool).Select(card => card.name).ToArray();
            own.value = 2;
            role.value = 6;
            var support = VisibleDraftCards(pool).Select(card => card.name).ToArray();
            Require(support.Length > 0 && support.Length < all.Length, "Show only support heroes.");
            mastery.value = 6;
            Require(VisibleDraftCards(pool).All(card => support.Contains(card.name) &&
                card.transform.Find("HeroIcon/TextLevel").GetComponent<Text>().text == (english ? "Legendary" : "传奇级")) &&
                clear.gameObject.activeSelf == (VisibleDraftCards(pool).Length == 0),
                "Intersect both filters and offer a reset only for an empty result.");
            if (clear.gameObject.activeSelf)
            {
                Require(clear.GetComponentInChildren<Text>().text == (english ? "No matching heroes · Clear filters" :
                    "没有符合条件的英雄 · 清除筛选"), "Explain how to recover from an empty pool.");
                clear.onClick.Invoke();
            }
            else
            {
                mastery.value = 0;
                role.value = 0;
            }
            Require(own.value == 2 && mastery.value == 0 && role.value == 0 && !confirm.IsInteractable() &&
                VisibleDraftCards(pool).Select(card => card.name).SequenceEqual(all),
                "Clearing enemy filters must preserve our filter and cannot commit a ban.");
            FilterBanByMastery(mastery, pool, "Hero " + hero);
        }

        private static Button[] VisibleDraftCards(Transform pool) => pool.GetComponentsInChildren<Button>()
            .Where(b => b.isActiveAndEnabled && b.name.StartsWith("Hero ", StringComparison.Ordinal)).ToArray();

        private static string DraftCardCaption(Transform card) =>
            card.Find("HeroIcon/Name").GetComponent<Text>().text + " · " +
            card.Find("HeroIcon/TextLevel").GetComponent<Text>().text;

        private static bool DraftLane(Transform side, LegacyOpeningMobaDraftBoard board, int lane)
        {
            bool own = side.name == "Blue Details";
            var row = ((LegacyOpeningMobaDraftRow[])Read(Read(board, own ? "player" : "opponent"), "Rows"))[lane];
            var current = side.Find(own ? "Member/Player/Member/Head" : "Member/AI/Member/Head");
            return current.Find("name").GetComponent<Text>().text == ((Text)Read(row, "nickname")).text &&
                current.Find("Position").GetComponent<Text>().text == ((Text)Read(row, "position")).text;
        }

        private static void ChangeDraftLane(Transform side, int lane)
        {
            var open = side.Find("Member List").GetComponent<Button>();
            Require(open.IsInteractable(), "Open the original draft starter list.");
            open.onClick.Invoke();
            var row = side.parent.parent.Find("Member List Layer/AllPanel/Starter " + (lane + 1)).GetComponent<Button>();
            Require(row.IsInteractable(), "The selected starter must be available.");
            row.onClick.Invoke();
        }

        private static Button FilterBanByMastery(Dropdown mastery, Transform pool, string heroName)
        {
            var label = pool.Find(heroName + "/HeroIcon/TextLevel").GetComponent<Text>().text;
            mastery.value = mastery.options.FindIndex(option => option.text == label);
            Require(mastery.value > 0, "Locate the hero by visible mastery.");
            // The pool reuses card objects after filtering.
            return VisibleDraftCards(pool).Single(card => card.name == heroName);
        }

        private static void ValidateBanAdvice(LegacyOpeningHomeView home, (Type Type, string Json) opening,
            MethodInfo restore, int seed)
        {
            // Keep the seeded automatic draft below independent of this manual branch.
            var initial = JsonUtility.FromJson(opening.Json, opening.Type);
            var (league, day) = ((LegacyOpeningLeague, DateTime))Invoke(initial, "Restore");
            var draft = (LegacyOpeningMobaDraft)restore.Invoke(null, new[] { league, (object)day, Read(initial, "draft") });
            Invoke(home, "Show", league, day);
            Invoke(home, "OpenDraft", draft);
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var slots = ((Array)Read(Read(board, "player"), "bans")).Cast<object>()
                .Select(slot => (Button)Read(slot, "Control")).ToArray();
            Require(slots.Length == 3 && slots.All(slot => !slot.interactable), "No ban browsing in automatic mode.");
            ((Button)Read(board, "manual")).onClick.Invoke();
            var cards = (LegacyOpeningMobaDraftHero[])Read(Read(board, "advice"), "heroCards");
            var changed = typeof(LegacyOpeningHomeView).GetEvent("CheckpointChanged", Internal);
            int writes = 0;
            Action<DateTime> checkpoint = _ => writes++;
            changed.GetAddMethod(true).Invoke(home, new object[] { checkpoint });
            int hero = 0;
            try
            {
                for (int step = 1; step <= 6; step++)
                {
                    var slot = slots[step % slots.Length];
                    Require(slot.interactable && slot.image.raycastTarget, "Empty blue ban slots must accept clicks.");
                    slot.onClick.Invoke();
                    int position = step % 5;
                    var suggestions = draft.GetHeroSuggestions(position);
                    Require((int)Read(board, "advicePosition") == position && writes == 0 && draft.PlayerBans.Count == 0 &&
                        cards.Where(card => card.gameObject.activeSelf).Select(card => (int)Read(card, "heroId"))
                            .SequenceEqual(suggestions.Select(entry => entry.HeroId)),
                        "Cycle all five opposing pools without confirming or saving a ban.");
                }
                bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
                Require(((Text)Read(board, "turnTip")).text.Contains(english ? "Enemy Jungler" : "对方打野"),
                    "Identify the opposing role in the ban hint.");
                hero = draft.GetHeroSuggestions(1).First(entry => entry.CanChoose).HeroId;
                var browse = AdviceBrowser(board, true, english);
                browse.onClick.Invoke();
                var frame = board.transform.Find("Draft Details/Details Frame");
                var enemy = frame.Find("Red Details");
                var empty = frame.Find("Blue Details/Inspect Ban 1");
                Require(empty.gameObject.activeInHierarchy && !empty.GetComponent<Button>().IsInteractable() &&
                    empty.Find("select").gameObject.activeInHierarchy && !empty.Find("productIcon").gameObject.activeSelf &&
                    !enemy.Find("Inspect Ban 1/select").gameObject.activeSelf, "Only the pending blue ban slot should glow.");
                Require(DraftLane(enemy, board, 1),
                    "The advice shortcut must follow the opposing Jungler.");
                ValidateDraftFilters(frame, english, hero);
                var pending = frame.Find("Pending Ban/select");
                var compare = frame.Find("Compare Target").GetComponent<Button>();
                Require(pending.gameObject.activeInHierarchy && !compare.gameObject.activeSelf,
                    "An empty ban target must not offer a comparison.");
                enemy.Find("Hero Pool Viewport/Viewport/Hero Pool/Hero " + hero).GetComponent<Button>().onClick.Invoke();
                Require(!pending.gameObject.activeInHierarchy && compare.isActiveAndEnabled && compare.IsInteractable() &&
                    compare.GetComponentInChildren<Text>().text == (english ? "Compare · Jungler" : "对比双方 · 打野") &&
                    frame.Find("Title").GetComponent<Text>().text.StartsWith(english ? "Ban preview · " : "待禁用 · "),
                    "Preview the suggested Jungler ban before comparing.");
                var own = frame.Find("Blue Details");
                SelectDraftStarter(board, true, 4, english);
                Require(compare.GetComponentInChildren<Text>().text == (english ? "Compare · Support" : "对比双方 · 辅助"),
                    "Changing the comparison lane must keep the pending hero.");
                compare.onClick.Invoke();
                var summary = frame.Find("Selection Status").GetComponent<Text>().text;
                string path = "Hero Pool Viewport/Viewport/Hero Pool/Hero " + hero;
                foreach (var pane in new[] { own, enemy })
                {
                    string shown = pane.Find("Hero Profile/Viewport/Content/BaseInfo/HeroIcon/productname").GetComponent<Text>().text;
                    Require(DraftLane(pane, board, 4) &&
                        shown == DraftCardCaption(pane.Find(path)) &&
                        summary.Contains(shown), "Show each Support's visible mastery for the same pending ban.");
                }
                var sourceColor = enemy.Find(path).GetComponent<Image>().color;
                Require(own.Find(path).GetComponent<Image>().color != sourceColor, "Mark only the selected pool.");
                own.Find(path).GetComponent<Button>().onClick.Invoke();
                Require(own.Find(path).GetComponent<Image>().color == sourceColor &&
                    enemy.Find(path).GetComponent<Image>().color != sourceColor &&
                    frame.Find("Confirm Selection").GetComponent<Button>().IsInteractable() && writes == 0,
                    "Changing the source must move the selection without saving.");
                frame.Find("Close Details").GetComponent<Button>().onClick.Invoke();
                Require(!frame.gameObject.activeInHierarchy && browse.IsInteractable() && writes == 0 &&
                    draft.PlayerBans.Count == 0 && (int)Read(board, "advicePosition") == 1,
                    "Closing the pool must return to the same suggestions without committing.");
                var ban = (Button)Read(cards.First(card => (int)Read(card, "heroId") == hero), "ban");
                Require(ban.interactable && ban.gameObject.activeSelf, "The suggested hero must expose Ban.");
                ban.onClick.Invoke();
                Require(!browse.interactable, "Disable the shortcut during the advice exit animation.");
                Require(writes == 1 && draft.PlayerBans.Single() == hero && slots.All(slot => !slot.interactable),
                    "Save only the confirmed ban and disable cycling during the opponent turn.");
            }
            finally
            {
                changed.GetRemoveMethod(true).Invoke(home, new object[] { checkpoint });
            }
            var snapshot = CaptureParked(home, league, day);
            var saved = JsonUtility.FromJson(snapshot.Json, snapshot.Type);
            (league, day) = ((LegacyOpeningLeague, DateTime))Invoke(saved, "Restore");
            var resumed = (LegacyOpeningMobaDraft)restore.Invoke(null, new[] { league, (object)day, Read(saved, "draft") });
            Require(resumed.PlayerBans.Single() == hero && resumed.CurrentTurn is { IsPlayer: false, StarterPosition: null },
                "Resume on the opponent ban after confirming a suggestion.");
            resumed.AdvanceAutomatic(new Random(seed));
            Invoke(home, "Show", league, day);
            Invoke(home, "OpenDraft", resumed);
            board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var bans = (Array)Read(Read(board, "player"), "bans");
            Require(!((Button)Read(bans.GetValue(0), "Control")).interactable &&
                ((Button)Read(bans.GetValue(1), "Control")).interactable &&
                resumed.GetHeroSuggestions(1).Any(entry => entry.HeroId == hero && !entry.CanChoose),
                "The next manual turn must only enable empty slots and keep the previous ban unavailable.");
            AdviceBrowser(board, true, PlayerPrefs.GetInt("ESC2027.Language", 0) == 1).onClick.Invoke();
            var panel = board.transform.Find("Draft Details/Details Frame");
            var confirm = panel.Find("Confirm Selection").GetComponent<Button>();
            var pool = panel.Find("Red Details/Hero Pool Viewport/Viewport/Hero Pool");
            pool.Find("Hero " + hero).GetComponent<Button>().onClick.Invoke();
            Require(!confirm.IsInteractable(), "The previous ban cannot be repeated after reload.");
            var suggested = resumed.GetHeroSuggestions(0).Select(entry => entry.HeroId).ToArray();
            var extra = VisibleDraftCards(pool).First(button =>
                button.name.StartsWith("Hero ", StringComparison.Ordinal) &&
                int.TryParse(button.name.Substring(5), out int id) && !suggested.Contains(id) &&
                !resumed.PlayerBans.Contains(id) && !resumed.OpponentBans.Contains(id));
            var mastery = panel.Find("Red Details/Mastery Filter").GetComponent<Dropdown>();
            Require(mastery.value == 0 && panel.Find("Blue Details/Role Filter").GetComponent<Dropdown>().value == 0,
                "Browsing filters must not persist into the next ban after reload.");
            string extraName = extra.name;
            FilterBanByMastery(mastery, pool, extraName).onClick.Invoke();
            Require(confirm.IsInteractable(), "Allow a legal ban beyond the six suggestions.");
            panel.Find("Compare Target").GetComponent<Button>().onClick.Invoke();
            Require(resumed.PlayerBans.Count == 1 && confirm.IsInteractable(), "Comparison cannot advance a resumed draft.");
            confirm.onClick.Invoke();
            Require(!panel.gameObject.activeInHierarchy && resumed.PlayerBans.Count == 2 &&
                extraName == "Hero " + resumed.PlayerBans[1], "Commit the pool ban and return to the board.");
        }

        private static Button AdviceBrowser(LegacyOpeningMobaDraftBoard board, bool ban, bool english)
        {
            var panel = (RectTransform)Read(Read(board, "advice"), "heroPanel");
            var button = panel.Find("Button").GetComponent<Button>();
            string expected = ban ? (english ? "Browse heroes to ban" : "查看英雄池并禁用")
                : (english ? "Browse heroes to pick" : "查看英雄池并选用");
            Require(button.isActiveAndEnabled && button.IsInteractable() && button.image.raycastTarget &&
                button.GetComponentInChildren<Text>().text == expected, "Restore the original advice details action.");
            return button;
        }

        internal static (LegacyOpeningLeague, LegacyOpeningMobaDraft) ValidatePartialDraft(
            LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day, int seed, int game,
            LegacyOpeningMobaOverview preparation = null)
        {
            var originalMode = league.MobaBanPickMode;
            if (originalMode == LegacyOpeningMobaTactics.BanPickMode.Hand)
                league.SetMobaBanPickMode(LegacyOpeningMobaTactics.BanPickMode.FullAuto);
            (Type Type, string Json) opening;
            if (preparation != null)
                opening = CapturePreparationChange(home, league, day,
                    () => ((Button)Read(preparation, "startMatch")).onClick.Invoke());
            else
            {
                Invoke(home, "Show", league, day);
                Invoke(home, "OpenDraft", league.CreateDueMobaDraft(day, _ => false));
                opening = CaptureParked(home, league, day);
            }
            var initial = JsonUtility.FromJson(opening.Json, opening.Type);
            (league, day) = ((LegacyOpeningLeague, DateTime))Invoke(initial, "Restore");
            var restore = typeof(LegacyOpeningMobaDraft).GetMethod("RestoreCompleted", BindingFlags.Static | BindingFlags.NonPublic);
            ValidateBanAdvice(home, opening, restore, seed);
            var draft = (LegacyOpeningMobaDraft)restore.Invoke(null, new[] { league, (object)day, Read(initial, "draft") });
            Require(draft.GameNumber == game && draft.CurrentTurn is { IsPlayer: true, StarterPosition: null } &&
                draft.PlayerBans.Count == 0 && draft.OpponentBans.Count == 0 &&
                (long)Read(Read(initial, "mobaPreparation"), "fixtureTicks") == 0,
                "Reload the first ban before any selection, without also reopening preparation.");
            Invoke(home, "Show", league, day);
            Invoke(home, "OpenDraft", draft);
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var random = new Random(seed);
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            string prefix = english ? $"Game {game} resumed · " : $"已恢复第{game}局 · ";
            Require(((Text)Read(board, "turnTip")).text.StartsWith(prefix) && (bool)Read(league, "MobaLineupLocked"),
                "The first ban must identify the resumed game and lock its starters.");
            var changed = typeof(LegacyOpeningHomeView).GetEvent("CheckpointChanged", Internal);
            int writes = 0;
            object firstBan = null;
            Action<DateTime> checkpoint = _ =>
            {
                if (++writes == 1)
                    firstBan = Invoke(home, "CaptureCompletedDraft");
            };
            changed.GetAddMethod(true).Invoke(home, new object[] { checkpoint });
            try
            {
                for (int i = 0; i < 9; i++)
                {
                    draft.AdvanceAutomatic(random);
                    Invoke(board, "BeginTurn");
                }
                ((Button)Read(board, "manual")).onClick.Invoke();
            }
            finally
            {
                changed.GetRemoveMethod(true).Invoke(home, new object[] { checkpoint });
            }
            Require(writes == 10 && firstBan != null, "Checkpoint each confirmed turn and the switch to manual.");
            Require(draft.RequiresPlayerChoice && draft.CurrentTurn?.StarterPosition == 1,
                "Switch from automatic selection to manual Jungle after the first three picks.");
            var snapshot = CaptureParked(home, league, day);
            var saved = JsonUtility.FromJson(snapshot.Json, snapshot.Type);
            var (restored, date) = ((LegacyOpeningLeague, DateTime))Invoke(saved, "Restore");
            var data = Read(saved, "draft");
            LegacyOpeningMobaDraft Resume(object record) =>
                (LegacyOpeningMobaDraft)restore.Invoke(null, new[] { restored, (object)date, record });
            var early = Resume(JsonUtility.FromJson(JsonUtility.ToJson(firstBan), firstBan.GetType()));
            Require(early.PlayerBans.Single() == draft.PlayerBans[0] && early.OpponentBans.Count == 0 &&
                early.CurrentTurn is { IsPlayer: false, StarterPosition: null } && early.PlayerPicks.All(pick => !pick.HasValue),
                "Reload the first ban without filling any future slots or skipping the opponent.");
            void Reject(Action<object> damage)
            {
                var copy = JsonUtility.FromJson(JsonUtility.ToJson(data), data.GetType());
                damage(copy);
                try { Resume(copy); }
                catch (TargetInvocationException error) when (error.InnerException is InvalidOperationException) { return; }
                throw new InvalidOperationException("A damaged draft must not silently restart or advance the game.");
            }
            Reject(copy => ((int[])Read(copy, "pendingStarters"))[0] = -1);
            Reject(copy => ((int[])Read(copy, "playerHeroes"))[0] = draft.PlayerBans[0]);
            Reject(copy => copy.GetType().GetField("pendingTurn").SetValue(copy, 8));
            Reject(copy => copy.GetType().GetField("awaitingFirstBan").SetValue(copy, true));
            Reject(copy => copy.GetType().GetField("gameNumber").SetValue(copy, game - 1));
            var resumed = Resume(data);
            Require(date == day && !(bool)Read(saved, "draftAtHome") && resumed.GameNumber == game &&
                restored.GetMobaGames(resumed.Fixture).Count == game - 1 && restored.GetMobaResult(resumed.Fixture) == null &&
                resumed.PlayerBans.SequenceEqual(draft.PlayerBans) && resumed.OpponentBans.SequenceEqual(draft.OpponentBans) &&
                resumed.PlayerPicks.SequenceEqual(draft.PlayerPicks) && resumed.OpponentPicks.SequenceEqual(draft.OpponentPicks) &&
                resumed.RequiresPlayerChoice && resumed.CurrentTurn?.StarterPosition == 1,
                "Resume the same manual turn with both teams' confirmed heroes, starters and score intact.");
            Invoke(home, "Show", restored, date);
            Invoke(home, "OpenDraft", resumed);
            board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var tip = (Text)Read(board, "turnTip");
            Require(tip.text.StartsWith(prefix) && tip.text.Length > prefix.Length && (bool)Read(restored, "MobaLineupLocked"),
                "Identify the resumed game and the current action without unlocking starters.");
            int hero = resumed.GetHeroSuggestions(0).First(item => item.CanChoose).HeroId;
            ValidateResumedPick(board, restored, resumed, hero, english);
            Require(resumed.PlayerPicks[1]?.HeroId == hero && resumed.CurrentTurn?.StarterPosition == 2 &&
                !tip.text.StartsWith(prefix), "Confirm Jungle once and continue to the consecutive Mid pick.");
            if (originalMode != LegacyOpeningMobaTactics.BanPickMode.Hand)
                ((Button)Read(board, originalMode == LegacyOpeningMobaTactics.BanPickMode.CustomAuto ? "customAuto" : "fullAuto")).onClick.Invoke();
            board.GetType().GetField("random", Internal).SetValue(board, random);
            ((Button)Read(board, "pass")).onClick.Invoke();
            Require(resumed.IsComplete && resumed.PlayerPicks[1]?.HeroId == hero && restored.MobaBanPickMode == originalMode,
                "Finish the draft without replacing the resumed manual pick.");
            ValidateHeroExchange(home, board, resumed, english, Resume);
            ValidateMatchupSkills(home, board, restored, resumed, english, Resume);
            var completed = Invoke(board, "CaptureCompletedDraft");
            var reopened = Resume(JsonUtility.FromJson(JsonUtility.ToJson(completed), completed.GetType()));
            var input = reopened.CreateMatchInput(seed);
            Require(reopened.GameNumber == game && reopened.PlayerPicks.SequenceEqual(resumed.PlayerPicks) &&
                reopened.OpponentPicks.SequenceEqual(resumed.OpponentPicks) &&
                Enumerable.Range(0, 5).All(i =>
                {
                    var pick = resumed.PlayerPicks[i].Value;
                    var starter = input.Player.Starters[i];
                    return starter.MemberId == pick.MemberId && starter.HeroId == pick.HeroId &&
                        starter.SkillIndex == pick.SkillIndex && starter.SelectedSkillEffectId == pick.SkillEffectId;
                }), "Restore each equipped skill on the same starter and hero before entering the next game.");
            return (restored, resumed);
        }

        private static void ValidateHeroExchange(LegacyOpeningHomeView home, LegacyOpeningMobaDraftBoard board,
            LegacyOpeningMobaDraft draft, bool english, Func<object, LegacyOpeningMobaDraft> resume)
        {
            var rows = (LegacyOpeningMobaDraftRow[])Read(Read(board, "player"), "Rows");
            Image Portrait(int lane) => (Image)Read(Read(rows[lane], "Hero"), "Portrait");
            var menu = (RectTransform)Read(board, "swapMenu");
            var before = draft.PlayerPicks.ToArray();
            var opponents = draft.OpponentPicks.ToArray();
            var changed = typeof(LegacyOpeningHomeView).GetEvent("CheckpointChanged", Internal);
            int writes = 0;
            Action<DateTime> count = _ => writes++;
            changed.GetAddMethod(true).Invoke(home, new object[] { count });
            try
            {
                var source = Portrait(4).GetComponent<Button>();
                Require(source.IsInteractable() && rows[4].transform.Find("Member/Change").GetComponent<Image>().sprite != null &&
                    ((Text)Read(board, "turnTip")).text.Contains(english ? "Click or drag" : "点击或拖动"),
                    "Completed BP must expose both portrait actions.");
                source.onClick.Invoke();
                Require(menu.gameObject.activeInHierarchy && menu.GetComponentsInChildren<Button>().Length == 4 &&
                    Portrait(4).transform.parent.Find("select").gameObject.activeInHierarchy,
                    "Select the support and offer exactly four teammates.");
                for (int i = 0; i < 4; i++)
                {
                    var icon = menu.GetChild(i).Find("HeroIcon");
                    Require(icon.Find("Icon").GetComponent<Image>().sprite == Portrait(i).sprite &&
                        !string.IsNullOrWhiteSpace(icon.Find("TextLevel").GetComponent<Text>().text),
                        "Each candidate needs its own portrait and mastery.");
                }
                source.onClick.Invoke();
                Require(!menu.gameObject.activeSelf && writes == 0 && draft.PlayerPicks.SequenceEqual(before),
                    "Cancelling the menu must leave the checkpoint untouched.");
                source.onClick.Invoke();
                var choice = menu.GetChild(3).GetComponent<Button>();
                string mastery = choice.transform.Find("HeroIcon/TextLevel").GetComponent<Text>().text;
                Require(choice.IsInteractable(), "The fourth teammate must be selectable.");
                choice.onClick.Invoke();
                Require(writes == 1 && !menu.gameObject.activeSelf && draft.OpponentPicks.SequenceEqual(opponents) &&
                    draft.PlayerPicks.Take(3).SequenceEqual(before.Take(3)) &&
                    Portrait(4).transform.parent.Find("TextLevel").GetComponent<Text>().text == mastery,
                    "Commit once and show the receiving player's previewed mastery.");
                foreach (int lane in new[] { 3, 4 })
                {
                    var pick = draft.PlayerPicks[lane].Value;
                    Require(pick.MemberId == before[lane].Value.MemberId && pick.HeroId == before[7 - lane].Value.HeroId &&
                        pick.SkillIndex == draft.GetPlayerSkillSuggestions(lane).FirstOrDefault().Index,
                        "Exchange heroes only and rank skills for each new pairing.");
                }
                var data = Invoke(home, "CaptureCompletedDraft");
                var restored = resume(JsonUtility.FromJson(JsonUtility.ToJson(data), data.GetType()));
                var input = restored.CreateMatchInput(1731);
                Require(restored.PlayerPicks.SequenceEqual(draft.PlayerPicks) && input.GameNumber == draft.GameNumber &&
                    input.Player.Starters[3].HeroId == before[4].Value.HeroId &&
                    input.Player.Starters[4].HeroId == before[3].Value.HeroId,
                    "Use the exchanged pair and skills when reopening this game.");
                // Preserve the existing semifinal and decider inputs for the native result checks.
                Portrait(3).GetComponent<Button>().onClick.Invoke();
                choice.onClick.Invoke();
                Require(writes == 2 && draft.PlayerPicks.SequenceEqual(before), "Reverse the swap from the other lane.");
            }
            finally
            {
                changed.GetRemoveMethod(true).Invoke(home, new object[] { count });
            }
        }

        private static void SelectDraftStarter(LegacyOpeningMobaDraftBoard board, bool own, int lane, bool english)
        {
            var overlay = board.transform.Find("Draft Details");
            var frame = overlay.Find("Details Frame");
            var open = frame.Find((own ? "Blue" : "Red") + " Details/Member List").GetComponent<Button>();
            var confirm = frame.Find("Confirm Selection").GetComponent<Button>();
            var rows = (LegacyOpeningMobaDraftRow[])Read(Read(board, own ? "player" : "opponent"), "Rows");
            string before = JsonUtility.ToJson(Invoke(board, "CaptureCompletedDraft"));
            Require(open.IsInteractable() && open.image.raycastTarget &&
                open.transform.Find("Image").GetComponent<Image>().sprite != null, "Open the side's starter list.");
            open.onClick.Invoke();
            var layer = overlay.Find("Member List Layer");
            var panel = layer.Find("AllPanel");
            Require(!confirm.IsInteractable() && panel.Find("Image").GetComponent<Image>().sprite != null &&
                panel.GetComponentsInChildren<Button>().Count(b => b.isActiveAndEnabled && b.IsInteractable()) == 5,
                "The five starters are the only actions in AllPanel.");
            for (int i = 0; i < 5; i++)
            {
                var member = panel.Find("Starter " + (i + 1) + "/Member");
                var hero = member.Find("HeroIcon/HeroIcon");
                var skill = member.Find(own ? "Skill/Skill" : "Skill/Item");
                Require(!member.GetComponent<CanvasGroup>().blocksRaycasts &&
                    member.Find("Head/name").GetComponent<Text>().text == ((Text)Read(rows[i], "nickname")).text &&
                    member.Find("Head/Position").GetComponent<Text>().text == ((Text)Read(rows[i], "position")).text &&
                    hero.gameObject.activeSelf == ((Component)Read(rows[i], "Hero")).gameObject.activeSelf &&
                    hero.Find("Icon").GetComponent<Image>().sprite == ((Image)Read(Read(rows[i], "Hero"), "Portrait")).sprite &&
                    skill.gameObject.activeSelf == ((Component)Read(rows[i], "Skill")).gameObject.activeSelf,
                    "Match the current lane, player, draft and disclosed skills without nested swap actions.");
            }
            layer.GetComponent<Button>().onClick.Invoke();
            Require(!layer.gameObject.activeSelf && open.IsInteractable() &&
                JsonUtility.ToJson(Invoke(board, "CaptureCompletedDraft")) == before, "Cancel without changing the draft.");
            open.onClick.Invoke();
            var row = overlay.Find("Member List Layer/AllPanel/Starter " + (lane + 1)).GetComponent<Button>();
            Require(row.IsInteractable(), "Reopen the same side and choose a starter.");
            row.onClick.Invoke();
            Require(!row.gameObject.activeInHierarchy && open.IsInteractable() &&
                JsonUtility.ToJson(Invoke(board, "CaptureCompletedDraft")) == before, "Browsing cannot commit a pick or skill.");
        }

        private static void ValidateMatchupSkills(LegacyOpeningHomeView home, LegacyOpeningMobaDraftBoard board,
            LegacyOpeningLeague league, LegacyOpeningMobaDraft draft, bool english, Func<object, LegacyOpeningMobaDraft> resume)
        {
            var own = (LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam");
            var rival = (LegacyOpeningLeague.LeagueTeam)Read(board, "opposingTeam");
            var opponents = draft.OpponentPicks.ToArray();
            var before = draft.PlayerPicks.ToArray();
            var rows = (LegacyOpeningMobaDraftRow[])Read(Read(board, "player"), "Rows");
            ((Button)Read(rows[4], "rowButton")).onClick.Invoke();
            var advice = Read(board, "advice");
            var browse = ((Transform)Read(advice, "skillPanel")).Find("Browse Skills").GetComponent<Button>();
            Require(browse.isActiveAndEnabled && browse.IsInteractable() && browse.image.raycastTarget &&
                browse.GetComponentInChildren<Text>().text == (english ? "View all skills" : "查看全部技巧"),
                "Open all skills from Support even when there are no recommendations.");
            browse.onClick.Invoke();
            var frame = board.transform.Find("Draft Details/Details Frame");
            var summary = frame.Find("Selection Status").GetComponent<Text>();
            var compare = frame.Find("Compare Target").GetComponent<Button>();
            var blue = frame.Find("Blue Details");
            var red = frame.Find("Red Details");
            var title = frame.Find("Title").GetComponent<Text>();
            Require(title.text.Contains(own.Members[4].Draft.PlayerIdentity.Nickname) &&
                summary.text.Contains(rival.Members[4].Draft.PlayerIdentity.Nickname) &&
                new[] { blue, red }.All(side => DraftLane(side, board, 4)), "Inspect Support on both teams, not Top.");
            Require(frame.Find("Target/Pick/Member/Head").GetComponent<LegacyRosterFaceView>().isActiveAndEnabled &&
                frame.Find("Target Hero").GetComponent<Image>().sprite != null &&
                blue.Find("Club Badge").GetComponent<LegacyClubBadgeView>().isActiveAndEnabled &&
                red.Find("Club Badge").GetComponent<LegacyClubBadgeView>().isActiveAndEnabled &&
                compare.GetComponentInChildren<Text>().text == (english ? "View matchup skills" : "查看双方本局技巧"),
                "Finished BP must expose the original starter, badges and matchup action.");
            ValidateCounterSkills(home, board, league, draft, blue, english, resume);
            int slot = Enumerable.Range(0, 5).OrderByDescending(i => draft.GetPlayerSkillSuggestions(i).Count).First();
            int otherLane = (slot + 1) % 5;
            int rivalLane = (slot + 2) % 5;
            ChangeDraftLane(blue, slot);
            ChangeDraftLane(red, rivalLane);
            var blueRole = blue.Find("Role Filter").GetComponent<Dropdown>();
            var redRole = red.Find("Role Filter").GetComponent<Dropdown>();
            const string profile = "Hero Profile/Viewport/Content/BaseInfo/HeroIcon/productname";
            redRole.value = 6;
            red.Find("Inspect Ban 1").GetComponent<Button>().onClick.Invoke();
            string rivalProfile = red.Find(profile).GetComponent<Text>().text;
            SelectDraftStarter(board, true, otherLane, english);
            Require(DraftLane(blue, board, otherLane) && DraftLane(red, board, rivalLane) &&
                redRole.value == 6 && red.Find(profile).GetComponent<Text>().text == rivalProfile,
                "Changing our starter must keep the rival's lane, role filter and inspected ban.");
            blueRole.value = 2;
            blue.Find("Inspect Ban 1").GetComponent<Button>().onClick.Invoke();
            string ownProfile = blue.Find(profile).GetComponent<Text>().text;
            SelectDraftStarter(board, false, slot, english);
            Require(DraftLane(blue, board, otherLane) && DraftLane(red, board, slot) &&
                blueRole.value == 2 && blue.Find(profile).GetComponent<Text>().text == ownProfile && redRole.value == 0,
                "Changing the rival must reset only the rival's pool and keep our inspected ban.");
            Require(title.text.Contains(own.Members[slot].Draft.PlayerIdentity.Nickname) &&
                summary.text.Contains(own.Members[slot].Draft.PlayerIdentity.Nickname) &&
                summary.text.Contains(rival.Members[slot].Draft.PlayerIdentity.Nickname) && compare.IsInteractable(),
                "Selecting a rival must preview the actual opposing pair.");
            compare.onClick.Invoke();
            Require(DraftLane(blue, board, slot) && DraftLane(red, board, slot) &&
                blueRole.value == 0 && redRole.value == 0,
                "Explicit comparison must focus both pools on the last selected starter's lane.");
            foreach (var side in new[] { blue, red })
            {
                int hero = (side == blue ? before : opponents)[slot].Value.HeroId;
                var card = side.Find("Hero Pool Viewport/Viewport/Hero Pool/Hero " + hero);
                Require(side.Find(profile).GetComponent<Text>().text == DraftCardCaption(card),
                    "Each side must inspect its own locked hero.");
            }
            Require(draft.PlayerPicks.SequenceEqual(before) && draft.OpponentPicks.SequenceEqual(opponents) &&
                red.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Hero Skill "))
                    .All(button => !button.IsInteractable()), "Comparison alone cannot edit either lineup.");
            var alternative = blue.GetComponentsInChildren<Button>().FirstOrDefault(button =>
                button.name.StartsWith("Hero Skill ") && button.IsInteractable() &&
                !button.GetComponentInChildren<Text>().text.StartsWith(english ? "Equipped · " : "已选 · "));
            if (alternative != null)
            {
                alternative.onClick.Invoke();
                var after = draft.PlayerPicks[slot].Value;
                Require(after.SkillIndex != before[slot].Value.SkillIndex && after.HeroId == before[slot].Value.HeroId &&
                    after.MemberId == before[slot].Value.MemberId && draft.OpponentPicks.SequenceEqual(opponents) &&
                    alternative.GetComponentInChildren<Text>().text.StartsWith(english ? "Equipped · " : "已选 · "),
                    "Equip only the matched starter before parking and restoring the series.");
            }
            // The last red-side target must win even without another comparison or equipment change.
            ChangeDraftLane(blue, (slot + 1) % 5);
            ChangeDraftLane(red, slot);
            frame.Find("Confirm Selection").GetComponent<Button>().onClick.Invoke();
            Require(!frame.gameObject.activeInHierarchy && draft.IsComplete && browse.IsInteractable() &&
                (int)Read(board, "advicePosition") == slot, "Done returns to the inspected player.");
            var cards = (LegacyOpeningMobaPickSkill[])Read(advice, "skillCards");
            var options = draft.GetPlayerSkillSuggestions(slot);
            for (int i = 0; i < options.Count; i++)
            {
                bool equipped = options[i].Index == draft.PlayerPicks[slot].Value.SkillIndex;
                if (equipped)
                    ValidateSkillHint(board, cards[i], english);
                var button = cards[i].GetComponentInChildren<Button>();
                string label = equipped ? (english ? "Equipped" : "已选") : (english ? "Equip" : "装备");
                Require(button.IsInteractable() != equipped && button.GetComponentInChildren<Text>().text == label,
                    "Only a different recommendation can replace the equipped skill.");
            }
            // Exercise the quick action without changing the series input chosen in details.
            var equippedPick = draft.PlayerPicks[slot].Value;
            int current = Array.FindIndex(options.ToArray(), option => option.Index == equippedPick.SkillIndex);
            if (current >= 0 && options.Count > 1)
            {
                int other = (current + 1) % options.Count;
                var replace = cards[other].GetComponentInChildren<Button>();
                var restore = cards[current].GetComponentInChildren<Button>();
                replace.onClick.Invoke();
                Require(draft.PlayerPicks[slot].Value.SkillIndex == options[other].Index &&
                    !replace.IsInteractable() && restore.IsInteractable(), "Move the equipped marker after a quick change.");
                restore.onClick.Invoke();
                Require(draft.PlayerPicks[slot].Value.Equals(equippedPick) && draft.OpponentPicks.SequenceEqual(opponents),
                    "Restore the same starter's original choice without editing the opponent.");
            }
            ((Button)Read(board, "detail")).onClick.Invoke();
            Require(title.text.Contains(own.Members[slot].Draft.PlayerIdentity.Nickname) &&
                summary.text.Contains(rival.Members[slot].Draft.PlayerIdentity.Nickname),
                "The board shortcut must retain the inspected player.");
            frame.Find("Close Details").GetComponent<Button>().onClick.Invoke();
        }

        private static void ValidatePoolSkills(LegacyOpeningMobaPickSelector pool, LegacyOpeningLeague.LeagueMember member,
            LegacyOpeningMobaPickCard[] heroes, bool english)
        {
            foreach (var hero in heroes)
            {
                ((Button)Read(hero, "button")).onClick.Invoke();
                var card = pool.GetComponentsInChildren<LegacyOpeningMobaPickSkill>().FirstOrDefault();
                if (card == null)
                    continue;
                var hint = card.GetComponent<LegacyOpeningMobaSkillHint>();
                var skill = (LegacyStarterRoster.HeroSkill)Read(hint, "skill");
                Require(member.Draft.Development.Skills.Contains(skill) && !(bool)Read(hint, "classOnly") &&
                    (skill.HeroId == 0 || skill.HeroId == (int)Read(hero, "HeroId")),
                    "The effect must belong to the inspected reserve and hero.");
                ValidateSkillHint(pool, card, english);
                var window = pool.transform.Find("Skill Detail");
                var copy = window.Find("Content").GetComponent<Text>().text;
                Require(copy.Contains(english ? " · Hidden" : " · 隐藏") == (skill.HiddenUses > 0) &&
                    !copy.Contains(english ? "Select a hero" : "选择该类别的英雄"),
                    "Only the owner's hidden skills should be marked. Show the hero's actual effect.");
                hint.OnPointerEnter(null);
                ((Button)Read(heroes.Last(), "button")).onClick.Invoke();
                Require(!window.gameObject.activeSelf, "Changing heroes must clear the previous effect.");
                return;
            }
            Require(member.Draft.Development.Skills.Count == 0, "Learned skills must be reachable from a matching hero.");
        }

        private static void ValidateSkillHint(Component board, Component source, bool english)
        {
            var hint = source.GetComponent<LegacyOpeningMobaSkillHint>();
            Require(hint != null && hint.isActiveAndEnabled, "A visible BP skill must expose its effect without equipping it.");
            hint.OnPointerEnter(null);
            var panel = board.transform.Find("Skill Detail");
            Require(panel != null && panel.gameObject.activeInHierarchy &&
                panel.Find("Item/Type").GetComponent<Image>().sprite != null &&
                panel.Find("Item/Hero").GetComponent<Image>().sprite != null &&
                panel.Find("Content").GetComponent<Text>().text.Contains(english ? " star" : " 星") &&
                panel.Find("Restraint/Kezhi/Text/Text (1)").GetComponent<Text>().text.Contains(english ? "Counters" : "克制") &&
                panel.Find("Restraint/Beike/Text/Text (1)").GetComponent<Text>().text.Contains(english ? "Countered by" : "被克制") &&
                panel.GetComponentsInChildren<Graphic>(true).All(item => !item.raycastTarget),
                "The original skill window needs both icons, effect and counter lists without intercepting the next click.");
            hint.OnPointerExit(null);
            Require(!panel.gameObject.activeSelf, "Leaving a skill must dismiss its window.");
        }

        private static void ValidateCounterSkills(LegacyOpeningHomeView home, LegacyOpeningMobaDraftBoard board,
            LegacyOpeningLeague league, LegacyOpeningMobaDraft draft, Transform blue, bool english,
            Func<object, LegacyOpeningMobaDraft> resume)
        {
            var rules = Read(league, "DevelopmentRules");
            bool Counters(string source, string target) => (bool)Invoke(rules, "Counters", source, target);
            Require(Counters("Dart", "RemotePoke") && Counters("MeleeAttack", "Dart") &&
                Counters("RemotePoke", "MeleeAttack") && Counters("Dart", "Common") &&
                !Counters("Dart", "Protect") && !Counters("Protect", "Common"),
                "BP must use actual nonempty restraint rows, including the Support exceptions.");
            var input = draft.CreateMatchInput(1731);
            var before = draft.PlayerPicks.ToArray();
            var opponents = draft.OpponentPicks.ToArray();
            var toggle = blue.Find("Hero Profile/Viewport/Content/Skill/Counter Skills").GetComponent<Button>();
            var heading = blue.Find("Hero Profile/Viewport/Content/BaseInfo/HeroIcon/productname").GetComponent<Text>();
            var side = Read(Read(board, "draftDetails"), "blue");
            Button[] Visible() => blue.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Hero Skill ")).ToArray();
            bool Equipped(Button b) => b.GetComponentInChildren<Text>().text.StartsWith(english ? "Equipped · " : "已选 · ");
            var changed = typeof(LegacyOpeningHomeView).GetEvent("CheckpointChanged", Internal);
            int writes = 0;
            Action<DateTime> checkpoint = _ => writes++;
            changed.GetAddMethod(true).Invoke(home, new object[] { checkpoint });
            bool inspected = false, replaced = false;
            try
            {
                for (int lane = 0; lane < 5; lane++)
                {
                    ChangeDraftLane(blue, lane);
                    string title = heading.text;
                    int originalPage = (int)Read(side, "skillPage");
                    var original = Visible().SingleOrDefault(Equipped);
                    if (original != null)
                    {
                        ValidateSkillHint(board, original, english);
                        inspected = true;
                    }
                    int prior = writes;
                    Require(toggle.isActiveAndEnabled && toggle.GetComponentInChildren<Text>().text ==
                        (english ? "Show counters" : "仅看克制技巧"), "Changing players clears the previous filter.");
                    if (!toggle.IsInteractable())
                    {
                        Require(Invoke(draft, "OpposingSkill", lane) == null, "Only an undisclosed rival may block comparison.");
                        continue;
                    }
                    toggle.onClick.Invoke();
                    var visible = Visible();
                    Require(heading.text == title && writes == prior && draft.PlayerPicks.SequenceEqual(before) &&
                        toggle.GetComponentInChildren<Text>().text == (english ? "Show all skills" : "显示全部技巧"),
                        "Filtering cannot change mastery, picks or the checkpoint.");
                    var own = input.Player.Starters[lane];
                    var enemy = input.Opponent.Starters[lane];
                    if (visible.Length == 0)
                        Require(blue.Find("Hero Profile/Viewport/Content/Skill/Skill Status").GetComponent<Text>().text.Contains(english ? "No counters" : "没有克制技巧"),
                            "Explain the empty filter and keep the way back.");
                    foreach (var candidate in visible)
                    {
                        var hint = candidate.GetComponent<LegacyOpeningMobaSkillHint>();
                        var skill = (LegacyStarterRoster.HeroSkill)Read(hint, "skill");
                        string target = own.HeroSkillLevel > enemy.HeroSkillLevel || enemy.ActiveSkillEffectId == 0
                            ? "NONE" : (string)Read(Invoke(rules, "LaneSkill", enemy.ActiveSkillEffectId), "Type");
                        Require(own.HeroSkillLevel >= enemy.HeroSkillLevel && own.ActiveSkillEffectId != 0 &&
                            Counters((string)Read(Invoke(rules, "LaneSkill", skill.EffectId), "Type"), target),
                            "The filtered skill must counter this opponent at match mastery.");
                    }
                    if (!replaced && original != null && visible.FirstOrDefault(b => !Equipped(b)) is { } alternative)
                    {
                        alternative.onClick.Invoke();
                        var record = Invoke(home, "CaptureCompletedDraft");
                        var restored = resume(JsonUtility.FromJson(JsonUtility.ToJson(record), record.GetType()));
                        var starter = restored.CreateMatchInput(1731).Player.Starters[lane];
                        Require(writes == prior + 1 && Equipped(alternative) && starter.MemberId == own.MemberId &&
                            starter.HeroId == own.HeroId && starter.SkillIndex != own.SkillIndex &&
                            starter.SkillIndex == draft.PlayerPicks[lane].Value.SkillIndex &&
                            starter.SelectedSkillEffectId == draft.PlayerPicks[lane].Value.SkillEffectId &&
                            restored.OpponentPicks.SequenceEqual(opponents), "Restore the actual skill index, never its filtered slot.");
                        replaced = true;
                    }
                    toggle.onClick.Invoke();
                    if (writes != prior)
                    {
                        // The seeded semifinal and decider continue with their original inputs.
                        int delta = originalPage - (int)Read(side, "skillPage");
                        var page = blue.Find(delta < 0 ? "Hero Profile/Viewport/Content/Skill/Previous Skills" : "Hero Profile/Viewport/Content/Skill/Next Skills").GetComponent<Button>();
                        for (int i = 0; i < Math.Abs(delta); i++)
                            page.onClick.Invoke();
                        Require(original.isActiveAndEnabled && original.IsInteractable(), "Recover the original unfiltered skill page.");
                        original.onClick.Invoke();
                    }
                    Require(heading.text == title && draft.PlayerPicks.SequenceEqual(before) &&
                        draft.OpponentPicks.SequenceEqual(opponents), "Leave all ten picks intact for the next lane.");
                }
                Require(inspected && writes == (replaced ? 2 : 0), "Only an explicit change can save the draft.");
            }
            finally
            {
                changed.GetRemoveMethod(true).Invoke(home, new object[] { checkpoint });
            }
        }

        private static void ValidateResumedPick(LegacyOpeningMobaDraftBoard board, LegacyOpeningLeague league,
            LegacyOpeningMobaDraft draft, int hero, bool english)
        {
            var detail = (Button)Read(board, "detail");
            detail.onClick.Invoke();
            var frame = board.transform.Find("Draft Details/Details Frame");
            var confirm = frame.Find("Confirm Selection").GetComponent<Button>();
            var compare = frame.Find("Compare Target").GetComponent<Button>();
            var target = frame.Find("Target Hero").GetComponent<Image>();
            var status = frame.Find("Selection Status").GetComponent<Text>();
            var team = (LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam");
            string picker = team.Members[1].Draft.PlayerIdentity.Nickname;
            void Click(string path)
            {
                var button = frame.Find(path).GetComponent<Button>();
                Require(button.isActiveAndEnabled && button.IsInteractable(), "Expected active BP control " + path);
                button.onClick.Invoke();
            }
            string Card(int id) => "Red Details/Hero Pool Viewport/Viewport/Hero Pool/Hero " + id;
            ChangeDraftLane(frame.Find("Blue Details"), 3);
            SelectDraftStarter(board, false, 2, english);
            Click(Card(hero));
            Require(confirm.IsInteractable() && target.isActiveAndEnabled && status.text.Contains(picker) &&
                confirm.GetComponentInChildren<Text>().text == (english ? "Confirm pick" : "确认选用"),
                "The real Jungle starter remains the target when browsing another player's pool.");
            var pending = target.sprite;
            void StillPending(string reason)
            {
                Require(confirm.IsInteractable() && target.isActiveAndEnabled && target.sprite == pending &&
                    compare.gameObject.activeInHierarchy && status.text.Contains(reason) &&
                    status.text.Contains(english ? "Pending pick" : "待选用") && draft.PlayerPicks[1] == null,
                    "Inspecting a used hero must show its status and keep the unconfirmed Jungle pick.");
            }
            Click("Red Details/Inspect Ban 1");
            StillPending(english ? "Banned by your opponent" : "对方已禁用");
            Click(Card(draft.PlayerPicks[0].Value.HeroId));
            StillPending(english ? "Picked by your team" : "己方已选用");
            Click("Compare Target");
            string actual = frame.Find("Blue Details/Hero Profile/Viewport/Content/BaseInfo/HeroIcon/productname").GetComponent<Text>().text;
            Require(status.text.EndsWith(actual, StringComparison.Ordinal),
                "The preview must use the actual picker's mastery, even for a selection from the opponent pool.");
            foreach (string side in new[] { "Blue Details", "Red Details" })
            {
                var pane = frame.Find(side);
                Require(DraftLane(pane, board, 1) &&
                    status.text.Contains(pane.Find("Hero Profile/Viewport/Content/BaseInfo/HeroIcon/productname").GetComponent<Text>().text.Split('·')[0].Trim()),
                    "Compare both Junglers on the same hero before committing.");
            }
            Click("Close Details");
            AdviceBrowser(board, false, english).onClick.Invoke();
            Require(!confirm.IsInteractable() && !target.isActiveAndEnabled && draft.PlayerPicks[1] == null,
                "Reopening details must not restore an unconfirmed comparison.");
            Click(Card(hero));
            Click("Red Details/Inspect Ban 1");
            StillPending(english ? "Banned by your opponent" : "对方已禁用");
            Click("Confirm Selection");
            Require(!frame.gameObject.activeInHierarchy, "Return to the board after the confirmed pick.");
            var saved = Invoke(board, "CaptureCompletedDraft");
            Require((int)Read(saved, "pendingTurn") == 10 && ((int[])Read(saved, "playerHeroes"))[1] == hero &&
                ((int[])Read(saved, "pendingStarters"))[1] == team.Members[1].Id,
                "Only the confirmed pick must be captured for this starter before the consecutive Mid turn.");
        }

        internal static (Type Type, string Json) CaptureParked(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            var checkpoint = Invoke(league, "CaptureCheckpoint", day);
            Invoke(home, "CaptureMobaProgress", checkpoint);
            return (checkpoint.GetType(), JsonUtility.ToJson(checkpoint));
        }

        internal static (LegacyOpeningLeague, LegacyOpeningMobaMatchInput) RestoreLiveOrders(
            LegacyOpeningHomeView home, LegacyOpeningLeague league, LegacyOpeningMobaMatchInput input, int count,
            bool editing = false, bool discardPrompt = false, (Type Type, string Json)? beforeOrder = null)
        {
            var day = input.Fixture.Date.Date;
            var snapshot = beforeOrder ?? CaptureParked(home, league, day);
            home.gameObject.SetActive(false);
            var saved = JsonUtility.FromJson(snapshot.Json, snapshot.Type);
            var (restored, date) = ((LegacyOpeningLeague, DateTime))Invoke(saved, "Restore");
            var data = Read(saved, "draft");
            Require(!(bool)Read(saved, "draftAtHome") && (int)Read(data, "liveOrderCount") == count,
                "Save exactly one refresh per tactics close, including cancellation.");
            var restore = typeof(LegacyOpeningMobaDraft).GetMethod("RestoreCompleted", BindingFlags.Static | BindingFlags.NonPublic);
            LegacyOpeningMobaDraft Resume(object record) =>
                (LegacyOpeningMobaDraft)restore.Invoke(null, new[] { restored, (object)date, record });
            void Reject(Action<object> damage)
            {
                var copy = JsonUtility.FromJson(JsonUtility.ToJson(data), data.GetType());
                damage(copy);
                try { Resume(copy); }
                catch (TargetInvocationException error) when (error.InnerException is InvalidOperationException) { return; }
                throw new InvalidOperationException("A mismatched live order must not be applied.");
            }
            Reject(copy => ((int[])Read(copy, "pendingStarters"))[0] = -1);
            Reject(copy => copy.GetType().GetField("hasSimulationSeed").SetValue(copy, false));
            Reject(copy => copy.GetType().GetField("liveSpeed").SetValue(copy, 5));
            Reject(copy => copy.GetType().GetField("livePlayer").SetValue(copy, 10));
            void ChangeChart(object copy, string field, int value)
            {
                var chart = Read(copy, "liveCharts");
                var setting = chart.GetType().GetField(field);
                setting.SetValue(chart, setting.FieldType.IsEnum ? Enum.ToObject(setting.FieldType, value) : value);
                copy.GetType().GetField("liveCharts").SetValue(copy, chart);
            }
            void ClearCharts(object copy)
            {
                var field = copy.GetType().GetField("liveCharts");
                field.SetValue(copy, Activator.CreateInstance(field.FieldType));
            }
            Reject(copy => ChangeChart(copy, "open", 3));
            Reject(copy => ChangeChart(copy, "goldFromRightPermille", -1));
            Reject(copy => ChangeChart(copy, "goldFromRightPermille", 1001));
            int tick = (int)Read(data, "liveTick");
            Require(tick >= LegacyMobaMatchClock.StartingTick, "Save the live position even before the first order.");
            int battles = (int)Read(data, "battleCount");
            bool choosing = (int)Read(Read(data, "pendingBattle"), "tick") != 0;
            Reject(copy => copy.GetType().GetField("battleCount").SetValue(copy, battles + 1));
            if (choosing)
            {
                Reject(copy => copy.GetType().GetField("manualBattles").SetValue(copy, false));
                Reject(copy => ChangeChart(copy, "open", 1));
                Reject(copy =>
                {
                    var battle = Read(copy, "pendingBattle");
                    battle.GetType().GetField("tick").SetValue(battle, tick);
                    copy.GetType().GetField("pendingBattle").SetValue(copy, battle);
                });
            }
            if (battles > 0)
            {
                void RejectDecision(string field, int value) => Reject(copy =>
                {
                    var history = (Array)Read(copy, "battles");
                    var battle = history.GetValue(0);
                    battle.GetType().GetField(field).SetValue(battle, value);
                    history.SetValue(battle, 0);
                });
                RejectDecision("index", -1);
                RejectDecision("slots", 31);
                RejectDecision("tick", tick + 1);
            }
            bool reviewing = (bool)Read(data, "reviewingBattle");
            Reject(copy => copy.GetType().GetField("pausedBattleHit").SetValue(copy, -1));
            Reject(copy => copy.GetType().GetField("pausedBattleHit").SetValue(copy, reviewing ? int.MaxValue : 1));
            Reject(copy => copy.GetType().GetField("pinnedBattlePlayer").SetValue(copy, -1));
            Reject(copy => copy.GetType().GetField("pinnedBattlePlayer").SetValue(copy, 11));
            void SetEffect(object copy, int value)
            {
                var field = copy.GetType().GetField("pinnedBattleEffect");
                field.SetValue(copy, Enum.ToObject(field.FieldType, value));
            }
            Reject(copy => SetEffect(copy, 99));
            if (!reviewing)
                Reject(copy => SetEffect(copy, 2));
            if ((int)Read(data, "pausedBattleHit") == 0)
                Reject(copy => SetEffect(copy, 1)); // No strike-specific modifier on the summary.
            Reject(copy =>
            {
                SetEffect(copy, 2);
                copy.GetType().GetField("pinnedBattlePlayer").SetValue(copy, 0);
            });
            int participants = choosing ? (int)Read(Read(data, "pendingBattle"), "slots") :
                reviewing ? (int)Read(((Array)Read(data, "battles")).GetValue(battles - 1), "slots") : 0;
            int absent = Enumerable.Range(1, 10).FirstOrDefault(slot => (participants & (1 << (slot - 1))) == 0);
            if (absent != 0)
                Reject(copy => copy.GetType().GetField("pinnedBattlePlayer").SetValue(copy, absent));
            bool hasBattleState = battles > 0 || choosing || (bool)Read(data, "manualBattles");
            if (reviewing)
            {
                Reject(copy => copy.GetType().GetField("manualBattles").SetValue(copy, false));
                Reject(copy => copy.GetType().GetField("liveTick").SetValue(copy, tick + 1));
                Reject(copy => ChangeChart(copy, "open", 2));
            }
            var pending = Read(data, "pendingTactics");
            Require((int)Read(pending, "tick") == (editing ? tick : 0) &&
                (bool)Read(data, "pendingDiscardPrompt") == discardPrompt,
                "An open edit belongs to this tick only and is cleared by either exit.");
            if (editing)
            {
                Reject(copy => ChangeChart(copy, "open", 1));
                void RejectEdit(string field, object value) => Reject(copy =>
                {
                    var edit = Read(copy, "pendingTactics");
                    edit.GetType().GetField(field).SetValue(edit, value);
                    copy.GetType().GetField("pendingTactics").SetValue(copy, edit);
                });
                RejectEdit("tick", tick + 1);
                RejectEdit("tick", 0);
                RejectEdit("laneMask", 1 << 15);
                RejectEdit("laneMask", 1 | (1 << 5));
                RejectEdit("instructions", new int[5]);
                Reject(copy => ((int[])Read(Read(copy, "pendingTactics"), "instructions"))[5] = 3);
                if (count > 0)
                    Reject(copy =>
                    {
                        var orders = (Array)Read(copy, "liveOrders");
                        var last = orders.GetValue(count - 1);
                        last.GetType().GetField("tick").SetValue(last, tick - 1);
                        orders.SetValue(last, count - 1);
                    });
            }
            else
            {
                Reject(copy => copy.GetType().GetField("pendingDiscardPrompt").SetValue(copy, true));
            }
            if (!editing && !hasBattleState)
            {
                var legacyView = JsonUtility.FromJson(JsonUtility.ToJson(data), data.GetType());
                ClearCharts(legacyView);
                legacyView.GetType().GetField("liveSpeed").SetValue(legacyView, 0);
                legacyView.GetType().GetField("livePlayer").SetValue(legacyView, 0);
                legacyView.GetType().GetField("liveHeroTab").SetValue(legacyView, false);
                Require(Resume(legacyView).GameNumber == input.GameNumber, "Accept checkpoints without spectator settings.");
            }
            Reject(copy => copy.GetType().GetField("liveTick").SetValue(copy, LegacyMobaMatchClock.StartingTick - 1));
            Reject(copy => copy.GetType().GetField("liveTick").SetValue(copy, int.MaxValue));
            if (count == 0 || editing || hasBattleState)
                Reject(copy => copy.GetType().GetField("liveTick").SetValue(copy, 0));
            else
            {
                Reject(copy =>
                {
                    var orders = (Array)Read(copy, "liveOrders");
                    var last = orders.GetValue(count - 1);
                    last.GetType().GetField("tick").SetValue(last, count == 1 ? -1 : (int)Read(orders.GetValue(0), "tick"));
                    orders.SetValue(last, count - 1);
                });
                Reject(copy =>
                {
                    var orders = (Array)Read(copy, "liveOrders");
                    var last = orders.GetValue(count - 1);
                    last.GetType().GetField("tick").SetValue(last, tick + 1);
                    orders.SetValue(last, count - 1);
                });
                var older = JsonUtility.FromJson(JsonUtility.ToJson(data), data.GetType());
                ClearCharts(older);
                older.GetType().GetField("liveTick").SetValue(older, 0);
                var previous = ((Array)Read(older, "liveOrders")).GetValue(count - 1);
                Require((int)Read(Resume(older), "LiveTick") == (int)Read(previous, "tick"),
                    "Legacy saves resume at the last dialog.");
            }
            var draft = Resume(data);
            Require(date == day && draft.GameNumber == input.GameNumber && (int)Invoke(draft, "GetSimulationSeed") == input.Seed &&
                restored.GetMobaGames(draft.Fixture).Count == input.GameNumber - 1 && restored.GetMobaResult(draft.Fixture) == null,
                "Restoring a live game must not advance or settle the series.");
            Invoke(home, "Show", restored, date);
            Invoke(home, "OpenDraft", draft);
            Require(home.IsMobaMatchRunning, "Re-enter live play without another editable draft.");
            return (restored, draft.CreateMatchInput(input.Seed));
        }

        internal static (LegacyOpeningLeague, LegacyOpeningMobaDraft) RestoreParked(LegacyOpeningHomeView home,
            (Type Type, string Json) parked, DateTime day, int seed)
        {
            var saved = JsonUtility.FromJson(parked.Json, parked.Type);
            var (league, date) = ((LegacyOpeningLeague, DateTime))Invoke(saved, "Restore");
            var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraft)
                .GetMethod("RestoreCompleted", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new[] { league, (object)date, Read(saved, "draft") });
            Require(date == day && (bool)Read(saved, "draftAtHome") && (int)Invoke(draft, "GetSimulationSeed") == seed,
                "Reload the parked draft on the same day with its existing match seed.");
            Invoke(home, "Show", league, date);
            Invoke(home, "OpenDraft", draft);
            Invoke(home, "ParkDraft");
            return (league, draft);
        }

        private static void ValidateConcealedDraft(LegacyOpeningHomeView home, LegacyOpeningLeague league, int incoming)
        {
            // Isolate the scouted mastery on a copy of the actual BO3, after the bench swap.
            var research = Read(league, "MobaResearch");
            LegacyOpeningLeague.LeagueTeam Team() => (LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam");
            void Skills(int lane, params HeroSkill[] skills) =>
                Invoke(research, "SetSkills", Team().Members[lane], skills);
            Require(Team().Members[0].Id == incoming, "Scout the incoming starter.");
            for (int lane = 0; lane < 5; lane++)
                Skills(lane);
            var ids = ((IEnumerable)Read(Read(league, "DevelopmentRules"), "Champions")).Cast<object>()
                .Select(entry => (int)Read(entry, "Id")).ToArray();
            league.SetMobaBanPickMode(LegacyOpeningMobaTactics.BanPickMode.Hand);
            LegacyOpeningMobaDraft Bans()
            {
                var turn = league.CreateDueMobaDraft(Semi, _ => false);
                var random = new Random(1);
                while (turn.OpponentBans.Count < 3)
                {
                    turn.ChooseHero(ids.First(id => (bool)Invoke(turn, "IsAvailable", id)));
                    turn.AdvanceAutomatic(random);
                }
                return turn;
            }
            var baseline = Bans();
            int hero = ids.First(id => (bool)Invoke(baseline, "IsAvailable", id));
            var original = research.GetType().GetField("Original", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var effects = (IDictionary)Read(Read(original, "Value"), "Effects");
            var type = ((IEnumerable)Invoke(research, "SkillTypes", hero)).Cast<string>().First();
            HeroSkill Skill(int target, int stars, int uses)
            {
                int effect = ((int[])effects[type])[stars - 1];
                return (HeroSkill)Activator.CreateInstance(typeof(HeroSkill), Internal, null,
                    new object[] { type, stars, effect, target, "", uses }, null);
            }
            var fixture = baseline.Fixture;
            var roll = (float)new Random(unchecked((int)Read(fixture, "MatchId") * 100000 + fixture.Team2Id * 10)).NextDouble();
            foreach (int uses in new[] { 0, 1, 2, 3, 4, 5 })
            {
                var skill = Skill(hero, 2, uses);
                Skills(0, skill);
                int chance = uses == 0 ? 0 : uses <= 2 ? 50 : uses <= 4 ? 80 : 100;
                bool hidden = uses > 0 && roll <= chance / 100f;
                Require((int)Read(skill, "HidePercent") == chance &&
                    Bans().OpponentBans[0] == (hidden ? baseline.OpponentBans[0] : hero),
                    "Only perceived mastery can influence the opponent's first ban.");
            }
            int other = ids.First(id => id != hero && ((IEnumerable)Invoke(research, "SkillTypes", id)).Cast<string>().Contains(type));
            Skills(0, Skill(hero, 2, 5), Skill(hero, 1, 5), Skill(other, 1, 5));
            var draft = Bans();
            Require(draft.GameNumber == 2 && draft.OpponentBans.SequenceEqual(baseline.OpponentBans),
                "All three bans must ignore fully hidden mastery without consuming the draft random stream.");
            draft.ChooseHero(hero);
            draft.PassRemainingTurns();
            var remaining = new Random(1729);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(remaining);
            const int seed = 1731;
            typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Internal).SetValue(draft, seed);
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            Invoke(home, "Show", league, Semi);
            Invoke(home, "OpenDraft", draft);
            Require(draft.PlayerPicks[0].Value.SkillIndex == 1, "The owner still equips the stronger skill.");
            Invoke(home, "ParkDraft");
            Invoke(home, "OpenTraining");
            Button ActionButton(string name) => home.GetComponentsInChildren<Button>().Single(item => item.name == name);
            ActionButton("Open MOBA Skill Research").onClick.Invoke();
            ActionButton("Review Research").onClick.Invoke();
            var equip = ActionButton("Equip Research Skill");
            var checkpoint = CapturePreparationChange(home, league, Semi, () =>
            {
                ActionButton("Mastered Skill 2").onClick.Invoke();
                Require(!equip.IsInteractable(), "An unrelated hero cannot equip this skill.");
                ActionButton("Mastered Skill 1").onClick.Invoke();
                string info = home.GetComponentsInChildren<Text>().Single(t => t.name == "MOBA Research Feedback").text;
                Require(equip.IsInteractable() && ActionButton("Mastered Skill 1").transform.Find("Hide").gameObject.activeSelf &&
                    info.Contains("100%") && info.Contains("同效果") && info.Contains("剩余 5 次"),
                    "The replacement must show concealment and shared charges before equipping.");
                equip.onClick.Invoke();
                equip.onClick.Invoke();
            });
            Require(!equip.IsInteractable() && draft.PlayerPicks[0].Value.SkillIndex == 2, "Apply the second skill once.");
            ActionButton("Close MOBA Research").onClick.Invoke();
            ActionButton("Close Club Training").onClick.Invoke();
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            (league, draft) = RestoreParked(home, checkpoint, Semi, seed);
            Invoke(home, "OpenTraining");
            ActionButton("Open MOBA Skill Research").onClick.Invoke();
            ActionButton("Review Research").onClick.Invoke();
            ActionButton("Mastered Skill 1").onClick.Invoke();
            Require(ActionButton("Equip Research Skill").GetComponentInChildren<Text>().text == "Equipped" &&
                home.GetComponentsInChildren<Text>().Single(t => t.name == "MOBA Research Feedback").text.Contains("5 uses left"),
                "English research must identify the restored skill and its remaining uses.");
            ActionButton("Close MOBA Research").onClick.Invoke();
            ActionButton("Close Club Training").onClick.Invoke();
            Require((bool)Invoke(home, "ResumeDraft"), "Resume after changing equipment in Training.");
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var row = ((LegacyOpeningMobaDraftRow[])Read(Read(board, "player"), "Rows"))[0];
            var card = (LegacyOpeningMobaPickSkill)Read(row, "Skill");
            Require(card.transform.Find("Hide/Image").gameObject.activeInHierarchy, "Restore the original concealment mark.");
            ValidateSkillHint(board, card, true);
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            var input = draft.CreateMatchInput(seed);
            var top = input.Player.Starters[0];
            Require(top.MemberId == incoming && top.HeroId == hero && top.SkillIndex == 2 &&
                top.SelectedSkillEffectId == ((int[])effects[type])[0] &&
                Team().Members[0].Draft.Development.Skills[1].HiddenUses == 5, "Inspecting and reloading cost no uses.");
            var result = NativeGame(input);
            bool Settle() => league.TryRecordMobaResult(input, result.Clock, result.Player, result.Opponent, result.Statistics);
            Require(Settle() && !Settle(), "Only the current game can consume a use.");
            league = Restore(league, Semi);
            Require(Team().Members[0].Draft.Development.Skills.Select(s => s.HiddenUses).SequenceEqual(new[] { 5, 4, 4 }),
                "Only skills sharing the deployed effect lose one use at settlement, including after reload.");
        }

        private static void ValidateParkedSkills(LegacyOpeningHomeView home, LegacyOpeningMobaDraft draft)
        {
            int slot = Enumerable.Range(0, 5).OrderByDescending(i => draft.PlayerPicks[i].Value.SkillIndex).First();
            var before = draft.PlayerPicks[slot].Value;
            Require(before.SkillIndex > 0, "The actual game must have an equipped skill to forget.");
            Invoke(home, "OpenTraining");
            void Click(string name)
            {
                var button = home.GetComponentsInChildren<Button>().Single(item => item.name == name);
                Require(button.IsInteractable(), $"The parked draft must allow {name}.");
                button.onClick.Invoke();
            }
            Click("Open MOBA Skill Research");
            Click("Review Research");
            for (int i = 0; i < slot; i++)
                Click("Next Research Member");
            if (before.SkillIndex > 1)
            {
                Click("Mastered Skill 0");
                Click("Forget MOBA Skill");
                Click("Forget MOBA Skill");
                var shifted = draft.PlayerPicks[slot].Value;
                Require(shifted.SkillIndex == before.SkillIndex - 1 && shifted.SkillEffectId == before.SkillEffectId,
                    "Removing an earlier entry must preserve the equipped effect at the new one-based index.");
            }
            int index = draft.PlayerPicks[slot].Value.SkillIndex - 1;
            for (int page = 0; page < index / 4; page++)
                Click("Next Mastered Skills");
            string currentSkill = $"Mastered Skill {index % 4}";
            Require(FindButton(home, currentSkill).GetComponentInChildren<Text>().text.StartsWith("本局已选"),
                "The research page must mark the actual equipped skill before selection.");
            Click(currentSkill);
            Click("Forget MOBA Skill");
            Require(home.GetComponentsInChildren<Text>().Any(label => label.name == "MOBA Research Feedback" &&
                label.text.Contains("本局已选")) && draft.PlayerPicks[slot].Value.SkillIndex == index + 1,
                "Warn about auto-selection before changing the current pick.");
            Click("Forget MOBA Skill");
            var after = draft.PlayerPicks[slot].Value;
            var fallback = draft.GetPlayerSkillSuggestions(slot).FirstOrDefault();
            Require(after.HeroId == before.HeroId && after.MemberId == before.MemberId && after.SkillIndex == fallback.Index &&
                after.SkillEffectId == fallback.Skill.EffectId, "Use the ranked fallback or no skill on the same hero.");
            Click("Close MOBA Research");
            Click("Close Club Training");
            Require((bool)Invoke(home, "ResumeDraft"), "Refresh the parked hero and advice cards after forgetting.");
            ValidateDraftLanguage(home, false);
            Invoke(home, "ParkDraft");
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            Require((bool)Invoke(home, "ResumeDraft"), "Resume the same cached board in English.");
            ValidateDraftLanguage(home, true);
            Invoke(home, "ParkDraft");
            PlayerPrefs.SetInt("ESC2027.Language", 0);
        }

        private static void ValidateDraftLanguage(LegacyOpeningHomeView home, bool english)
        {
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var rows = (LegacyOpeningMobaDraftRow[])Read(Read(board, "player"), "Rows");
            Require(((Text)Read(rows[0], "position")).text == (english ? "Top" : "上单") &&
                ((Button)Read(board, "returnToClub")).GetComponentInChildren<Text>().text ==
                    (english ? "Back to club" : "返回俱乐部"), "Refresh roles and actions without a new draft.");
            ((Button)Read(board, "detail")).onClick.Invoke();
            var details = board.transform.Find("Draft Details/Details Frame");
            var done = details.Find("Confirm Selection").GetComponent<Button>();
            Require(done.GetComponentInChildren<Text>().text == (english ? "Done" : "完成") &&
                details.Find("Blue Details/Member/Player/Member/Head/Position").GetComponent<Text>().text.StartsWith(english ? "Top" : "上单"),
                "Reused details must reflect the active language and immediate skill selection.");
            var draft = (LegacyOpeningMobaDraft)Read(board, "draft");
            var blue = details.Find("Blue Details");
            string marker = english ? "Equipped · " : "已选 · ";
            Button[] VisibleSkills() => blue.GetComponentsInChildren<Button>()
                .Where(item => item.name.StartsWith("Hero Skill ")).ToArray();
            bool Equipped(Button item) => item.GetComponentInChildren<Text>().text.StartsWith(marker);
            bool changed = false;
            foreach (int slot in Enumerable.Range(0, 5).OrderByDescending(i => draft.GetPlayerSkillSuggestions(i).Count))
            {
                ChangeDraftLane(blue, slot);
                var before = draft.PlayerPicks[slot].Value;
                Require(VisibleSkills().Count(Equipped) == (before.SkillIndex > 0 ? 1 : 0),
                    "Opening a member must locate the page containing the current skill.");
                if (english || changed || draft.GetPlayerSkillSuggestions(slot).Count < 2)
                    continue;
                var next = blue.Find("Hero Profile/Viewport/Content/Skill/Next Skills").GetComponent<Button>();
                var previous = blue.Find("Hero Profile/Viewport/Content/Skill/Previous Skills").GetComponent<Button>();
                if (next.isActiveAndEnabled && next.IsInteractable())
                    next.onClick.Invoke();
                else if (previous.isActiveAndEnabled && previous.IsInteractable())
                    previous.onClick.Invoke();
                var other = VisibleSkills().First(item => !Equipped(item));
                Require(other.IsInteractable(), "An alternative for the current pick must be selectable.");
                other.onClick.Invoke();
                var after = draft.PlayerPicks[slot].Value;
                Require(Equipped(other) && after.SkillIndex != before.SkillIndex && after.HeroId == before.HeroId &&
                    after.MemberId == before.MemberId, "Select the actual skill without changing the hero or starter.");
                done.onClick.Invoke();
                ((Button)Read(board, "detail")).onClick.Invoke();
                ChangeDraftLane(blue, slot);
                Require(other.gameObject.activeInHierarchy && Equipped(other) && draft.PlayerPicks[slot].Value.Equals(after),
                    "Reopening details must preserve the choice and focus its page.");
                changed = true;
            }
            done.onClick.Invoke();
            ((Button)Read(board, "restraint")).onClick.Invoke();
            var guide = board.GetComponentInChildren<LegacyOpeningMobaSkillGuide>();
            string support = guide.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Single(item => item.name == "SupportText").text;
            var normal = guide.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Single(item => item.name == "CommonText").text;
            Require(support.Contains(english ? "no type advantage or disadvantage" : "这三系互不克制") &&
                normal.Contains(english ? "Support and Normal do not counter each other" : "辅助系与普通系互不克制") &&
                new[] { "Dart", "RemotePoke", "MeleeAttack" }.All(icon => support.Contains(icon)),
                "Both languages must distinguish neutral Support from Normal and keep the original three icons.");
            ((Button)Read(guide, "close")).onClick.Invoke();
        }

        private static Transform OpenSeriesReport(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture)
        {
            ((Button)Read(home, "dateButton")).onClick.Invoke();
            var day = fixture.Date.Date;
            int index = day.Day - 1 + (int)day.AddDays(1 - day.Day).DayOfWeek;
            var cell = home.transform.Find($"Club Schedule/Schedule Panel/Days/Day {index}").GetComponent<Button>();
            if (!cell.gameObject.activeInHierarchy)
                FindButton(home, "Toggle Standings").onClick.Invoke();
            Require(cell.gameObject.activeInHierarchy && cell.IsInteractable(), "Open the current series in the calendar.");
            cell.onClick.Invoke();
            var fixtures = ((IEnumerable)Invoke(league, "GetScheduledPlayerFixtures", day))
                .Cast<LegacyOpeningLeague.PlayerFixture>().ToList();
            if (fixtures.Count > 1)
            {
                var daily = FindButton(home, "Match Day Row " + (fixtures.IndexOf(fixture) + 1));
                Require(daily.isActiveAndEnabled && daily.IsInteractable(), "Resolve the report by fixture, not kickoff time.");
                daily.onClick.Invoke();
            }
            return home.transform.Find("MOBA Result/Result Panel");
        }

        internal static void ValidateParkedReport(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningMobaDraft draft, bool english)
        {
            var board = (LegacyOpeningMobaDraftBoard)Read(home, "draftBoard");
            string before = JsonUtility.ToJson(Invoke(home, "CaptureCompletedDraft"));
            int played = draft.GameNumber - 1;
            var games = league.GetMobaGames(draft.Fixture);
            int wins = games.Count(game => game.WinnerSide == 0);
            var panel = OpenSeriesReport(home, league, draft.Fixture);
            var resume = panel.Find("Close MOBA Result").GetComponent<Button>();
            string target = panel.Find("Upcoming MOBA Game").GetComponent<Text>().text;
            Require(!panel.Find("Show Match Morale").gameObject.activeSelf &&
                games.All(game => ((Array)Read(game, "MatchMorale")).Length == 0),
                "No match morale receipt before the deciding win.");
            Require(panel.gameObject.activeInHierarchy && resume.IsInteractable() &&
                target.EndsWith(english ? $"Game {draft.GameNumber}/{draft.Fixture.BestOf}" :
                    $"第{draft.GameNumber}/{draft.Fixture.BestOf}局") &&
                panel.Find("Leave MOBA Result").GetComponentInChildren<Text>().text == (english ? "Back" : "返回") &&
                resume.GetComponentInChildren<Text>().text == (english ? "Back to draft" : "返回选禁") &&
                LegacyMobaNativeClubValidation.DisplayedScore(panel) == $"{wins} : {played - wins}",
                "A parked game must replace the ordinary next-game action.");
            if (played > 1)
            {
                panel.Find("Previous Game").GetComponent<Button>().onClick.Invoke();
                int prior = wins - (games[^1].WinnerSide == 0 ? 1 : 0);
                Require(LegacyMobaNativeClubValidation.DisplayedScore(panel) == $"{prior} : {played - 1 - prior}" &&
                    panel.Find("Upcoming MOBA Game").GetComponent<Text>().text == target,
                    "Earlier reports must not include the latest win.");
            }
            resume.onClick.Invoke();
            Require(home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>() == board &&
                Read(board, "draft") == draft && !(bool)Read(home, "DraftAtHome") &&
                ((Text)Read(board, "turnTip")).text.StartsWith(english ? $"Game {draft.GameNumber} · " : $"第{draft.GameNumber}局 · ") &&
                JsonUtility.ToJson(Invoke(home, "CaptureCompletedDraft")) == before && games.Count == played &&
                (bool)Read(league, "MobaLineupLocked"), "Resume the very same BP with no additional score or substitution.");
        }

        private static float Morale(LegacyOpeningLeague league, int id) =>
            (float)Invoke(Read(league, "TeamRelations"), "GetBaseMorale", id);

        internal static float MoraleAmount(LegacyOpeningMobaResult result, int id) =>
            (float)Read(((IEnumerable)Read(result, "MatchMorale")).Cast<object>()
                .Single(row => (int)Read(row, "memberId") == id), "amount");

        private static void ValidateRotationLoss(LegacyOpeningLeague league)
        {
            var input = Draft(league, Semi);
            var games = league.GetMobaGames(input.Fixture);
            float Rating(LegacyOpeningMobaResult.PlayerStatistics player) =>
                (player.Kills + player.Assists) / (player.Deaths + 1f);
            var first = games.SelectMany(game => game.Statistics.Player.Select(player =>
                (Id: player.MemberId, Rank: 1 + game.Statistics.Player.Count(other => Rating(other) > Rating(player)))))
                .GroupBy(row => row.Id).Select(group => group.First()).ToArray();
            var baseline = first.ToDictionary(row => row.Id, row => Morale(league, row.Id));
            var stats = NativeGame(input);
            var loss = new LegacyMobaMatchClock(false);
            loss.BeginTick(true, false, 0, 0);
            Require(first.Length == 6 && league.TryRecordMobaResult(input, loss, stats.Player, stats.Opponent, stats.Statistics),
                "Settle a separate 1-2 branch with a complete scorecard.");
            var result = league.GetMobaResult(input.Fixture);
            var restored = Restore(league, Semi);
            ValidateMoodReceipt(restored, result);
            foreach (var row in first)
            {
                float expected = row.Rank >= 3 ? -1f : 0f;
                Require(MoraleAmount(result, row.Id) == expected &&
                    Math.Abs(Morale(restored, row.Id) - baseline[row.Id] - expected) < 0.0001f,
                    "Loss morale follows the first appearance, including tied ranks and the benched participant.");
            }
        }

        private static void ValidateMoodReceipt(LegacyOpeningLeague league, LegacyOpeningMobaResult result)
        {
            var relations = Read(league, "TeamRelations");
            var entries = ((IEnumerable)Read(result, "MatchMorale")).Cast<object>().ToArray();
            Require(entries.Length == 6 && entries.All(row => (bool)Read(row, "hasMood") &&
                Read(row, "beforeMood").ToString() == "Calm" &&
                Read(row, "afterMood").Equals(Invoke(relations, "GetEmotion", (int)Read(row, "memberId")))),
                "Six first appearances must retain their post-match moods after reload.");
        }

        private static void ValidateMatchMood(LegacyOpeningHomeView home, LegacyOpeningLeague league, int id)
        {
            // Isolate the probability boundaries from the actual series seed and its historical receipt.
            var relations = Read(league, "TeamRelations");
            void Roll(bool won, float recovery, float effect) =>
                Invoke(relations, "ApplyMatchMood", id, Semi, won, recovery, effect);
            string Mood() => Invoke(relations, "GetEmotion", id).ToString();
            float Modifier() => (float)Invoke(league, "TeamMoraleAdjustment", id) - Morale(league, id);
            Invoke(relations, "AdvanceThrough", Semi);
            Roll(false, 0f, 0.05f);
            Require(Mood() == "Low" && Math.Abs(Modifier() + 1f) < 0.0001f, "Defeat can lower the next lineup's morale.");
            Roll(true, 0.81f, 0.06f);
            Require(Mood() == "Low", "Missing both rolls retains the previous match effect.");
            Roll(true, 0.8f, 0.06f);
            Require(Mood() == "Calm", "Recovery can clear a defeat without adding excitement.");
            Roll(true, 1f, 0.05f);
            league = Restore(league, Semi);
            relations = Read(league, "TeamRelations");
            Require(Mood() == "Excited" && Math.Abs(Modifier() - 1f) < 0.0001f &&
                ((string)Invoke(relations, "MatchMoodSummary", id)).Contains("3"),
                "The independent three-day match effect must survive serialization.");
            void CheckEffect(int language, DateTime day, string reason, string mood, string remaining)
            {
                PlayerPrefs.SetInt("ESC2027.Language", language);
                Invoke(home, "Show", league, day);
                Invoke(home, "OpenTeamRelationsForPlayer", id);
                var row = home.GetComponentsInChildren<Transform>().SingleOrDefault(t => t.name == "Match Emotion Item");
                var body = row?.Find("Content");
                Require(reason == null ? row == null : body != null && body.GetComponent<Text>().text == reason &&
                    body.Find("Status").GetComponent<Text>().text == mood && body.Find("Time").GetComponent<Text>().text == remaining &&
                    !body.GetComponentInChildren<Button>().IsInteractable(),
                    "The match row must show its own reason, mood and time without starting a dialogue, then expire.");
                FindButton(home, "Close Team Relations").onClick.Invoke();
            }
            CheckEffect(0, Semi, "赢得比赛，非常兴奋。", "兴奋", "3 天");
            CheckEffect(1, Semi, "Won the match. Very excited.", "Excited", "3 days");
            Invoke(relations, "AdvanceThrough", Semi.AddDays(2));
            Require(Mood() == "Excited" && ((string)Invoke(relations, "MatchMoodSummary", id)).Contains("1"),
                "The match effect includes the second day after the fixture.");
            CheckEffect(1, Semi.AddDays(2), "Won the match. Very excited.", "Excited", "1 day");
            Invoke(relations, "AdvanceThrough", Semi.AddDays(3));
            Require(Mood() == "Calm" && (string)Invoke(relations, "MatchMoodSummary", id) == "",
                "An expired match effect must leave the team screen and the ability calculation.");
            var day = Semi.AddDays(3);
            CheckEffect(1, day, null, null, null);
            var costType = relations.GetType().GetMethod("ApplyEndorsementCost", Internal).GetParameters()[1].ParameterType;
            Invoke(relations, "ApplyEndorsementCost", id, Enum.Parse(costType, "CostLowEmotion"), 4, day);
            Invoke(relations, "ApplyMatchMood", id, day, true, 0f, 1f);
            Require(Mood() == "Low", "Match recovery must not remove the endorsement cost.");
            Invoke(relations, "ApplyMatchMood", id, day, false, 1f, 0f);
            Require(Mood() == "Sad" && Math.Abs(Modifier() + 4f) < 0.0001f,
                "Two independent low moods combine without replacing either source.");
            Invoke(relations, "AdvanceThrough", day.AddDays(3));
            Require(Mood() == "Low", "The longer endorsement effect must remain when the match effect expires.");
        }

        private static void ValidateRotationReceipt(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime kickoff,
            LegacyOpeningLeague.LeagueMember reserve)
        {
            var mail = Read(league, "MatchMail");
            var letter = ((IEnumerable)Invoke(mail, "Visible", Semi)).Cast<object>()
                .Single(item => (long)Read(item, "fixtureTicks") == kickoff.Ticks &&
                    (LegacyOpeningSettings.EmailType)Read(item, "type") == LegacyOpeningSettings.EmailType.MatchResult);
            var bill = Read(letter, "finance");
            var rows = ((IEnumerable)Read(bill, "mobaBonuses")).Cast<object>().ToArray();
            long bonus = reserve.Contract.MatchBonus;
            long balance = league.Balance;
            Require(rows.Length == 6 && rows.Select(row => (int)Read(row, "memberId")).Distinct().Count() == 6 &&
                (long)Read(rows.Single(row => (int)Read(row, "memberId") == reserve.Id), "amount") == bonus &&
                (long)Read(bill, "bonus") == bonus && (int)Read(bill, "credit") == 3,
                "The six participants include the paid substitute exactly once.");
            foreach (int language in new[] { 1, 0 })
            {
                PlayerPrefs.SetInt("ESC2027.Language", language);
                Invoke(home, "Show", league, Semi);
                var fixture = ((IEnumerable)Invoke(league, "GetScheduledPlayerFixtures", Semi))
                    .Cast<LegacyOpeningLeague.PlayerFixture>().Single(match => match.Date == kickoff);
                var final = league.GetMobaResult(fixture);
                Require(home.ShowMobaResult(final), "Open the reloaded BO3 scorecard.");
                var panel = home.transform.Find("MOBA Result/Result Panel");
                var toggle = panel.Find("Show Match Morale").GetComponent<Button>();
                Require(toggle.IsInteractable() && toggle.GetComponentInChildren<Text>().text ==
                    (language == 1 ? "Match morale" : "赛后士气"), "Offer the match receipt in either language.");
                toggle.onClick.Invoke();
                var participants = panel.Find("Match Morale").GetComponentsInChildren<Button>();
                var incoming = participants.Single(item => item.transform.Find("First appearance").GetComponent<Text>().text
                    .StartsWith(language == 1 ? "Game 2" : "第2局"));
                var faces = incoming.transform.Find("morale");
                string beforeMood = faces.Find("EmotionOrg/Type").GetComponent<Text>().text;
                string afterMood = faces.Find("EmotionNow/Type").GetComponent<Text>().text;
                Require(faces.gameObject.activeInHierarchy && faces.GetComponent<Image>().sprite != null &&
                    faces.Find("Org").GetComponent<Image>().sprite != null &&
                    beforeMood == (language == 1 ? "Calm" : "平静") &&
                    afterMood.Length > 0 &&
                    panel.Find("Match Morale/title0/Text").GetComponent<Text>().text.Contains(language == 1 ? "post-match mood" : "赛后情绪"),
                    "Use the selected language for the historical mood, even if it did not change.");
                Require(participants.Length == 6 && incoming.transform.Find("Label").GetComponent<Text>().text ==
                    reserve.Draft.PlayerIdentity.Nickname && incoming.transform.Find("Change").GetComponent<Text>().text ==
                    MoraleAmount(final, reserve.Id).ToString("+0.00;-0.00;0", System.Globalization.CultureInfo.InvariantCulture),
                    "The receipt must identify the substitute and the actual gain after reloading.");
                incoming.onClick.Invoke();
                Require(panel.Find("MOBA Scoreboard/Common").gameObject.activeInHierarchy &&
                    LegacyMobaNativeClubValidation.DisplayedScore(panel) == "1 : 1" &&
                    panel.Find("Match Details").GetComponent<Text>().text.Contains(language == 1 ? "Game 2" : "第 2 局"),
                    "Selecting the substitute returns to game two without changing the series.");
                panel.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                Invoke(home, "OpenEmail");
                // AttachRow reparents the visible button to the date header, leaving its owner in mailRecords.
                var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item => item.name == "Match Result Mail Row");
                var resultRow = (Button)Read(group, "row");
                Require(resultRow.isActiveAndEnabled && resultRow.IsInteractable(), "The result must be selectable under its date.");
                resultRow.onClick.Invoke();
                var receipt = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_GameEndResult");
                var morale = receipt.Find("Morale/title0/Text").GetComponent<Text>();
                var row = receipt.Find("Morale/MoraleMask/Match Morale " + reserve.Id);
                Require(morale.text.Contains(language == 1 ? "Base morale changes (applied)" : "基础士气变化（已结算）") &&
                    morale.text.Contains(language == 1 ? "Post-match mood" : "赛后情绪") &&
                    row.Find("tip").GetComponent<Text>().text.StartsWith(language == 1 ? "Game 2" : "第2局") &&
                    row.Find("name (2)").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname &&
                    beforeMood == row.Find("morale/EmotionOrg/Type").GetComponent<Text>().text &&
                    afterMood == row.Find("morale/EmotionNow/Type").GetComponent<Text>().text,
                    "801 must distinguish applied morale from pending fees.");
                Require(receipt.Find("Credit/Content/Text").GetComponent<Text>().text == "× 3" &&
                    receipt.Find("Account/title1/Text").GetComponent<Text>().text.Contains(language == 1 ? "win bonus" : "胜场奖金") &&
                    receipt.Find($"Account/Mask1/Root/MOBA Bonus {reserve.Id}/Player").GetComponent<Text>().text ==
                        reserve.Draft.PlayerIdentity.Nickname && league.Balance == balance,
                    "Reading either language must show the substitute without settling the bill.");
            }
            FindButton(home, "Confirm Match Result Mail").onClick.Invoke();
            Require(!(bool)Invoke(mail, "TryAcknowledge", letter) && league.Balance == balance + 100 - bonus &&
                Restore(league, Semi).Balance == league.Balance, "Pay once even after reopening the 801 receipt.");

            var captured = Invoke(league, "CaptureCheckpoint", Semi);
            var copy = JsonUtility.FromJson(JsonUtility.ToJson(captured), captured.GetType());
            var savedLetter = ((IEnumerable)Read(copy, "matchMail")).Cast<object>()
                .Single(item => (long)Read(item, "fixtureTicks") == kickoff.Ticks &&
                    (LegacyOpeningSettings.EmailType)Read(item, "type") == LegacyOpeningSettings.EmailType.MatchResult);
            var savedBill = Read(savedLetter, "finance");
            var savedRows = (Array)Read(savedBill, "mobaBonuses");
            savedRows.SetValue(savedRows.GetValue(0), 1);
            try
            {
                Invoke(copy, "Restore");
                throw new InvalidOperationException("A duplicate participant was accepted in the 801 breakdown.");
            }
            catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException invalid &&
                invalid.Message.Contains("match letter")) { }
            savedBill.GetType().GetField("hasMobaBonuses").SetValue(savedBill, false);
            savedBill.GetType().GetField("mobaBonuses").SetValue(savedBill, null);
            var results = (Array)Read(copy, "matchResults");
            int index = Enumerable.Range(0, results.Length).Single(i =>
                (long)Read(results.GetValue(i), "fixtureTicks") == kickoff.Ticks &&
                (int)Read(results.GetValue(i), "gameNumber") == 3);
            var decider = results.GetValue(index);
            var changes = (Array)Read(decider, "matchMorale");
            var original = changes.GetValue(0);
            var incomplete = changes.GetValue(0);
            incomplete.GetType().GetField("hasMood").SetValue(incomplete, false);
            changes.SetValue(incomplete, 0);
            try
            {
                Invoke(copy, "Restore");
                throw new InvalidOperationException("A partial match mood receipt was accepted.");
            }
            catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException invalid &&
                invalid.Message.Contains("MOBA match mood")) { }
            changes.SetValue(original, 0);
            var savedChanges = (Array)changes.Clone();
            for (int i = 0; i < changes.Length; i++)
            {
                var entry = changes.GetValue(i);
                foreach (string field in new[] { "hasMood", "beforeMood", "afterMood" })
                {
                    var property = entry.GetType().GetField(field);
                    property.SetValue(entry, Activator.CreateInstance(property.FieldType));
                }
                changes.SetValue(entry, i);
            }
            var prior = ((LegacyOpeningLeague League, DateTime Day))Invoke(copy, "Restore");
            var priorFixture = ((IEnumerable)Invoke(prior.League, "GetScheduledPlayerFixtures", Semi))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Single(match => match.Date == kickoff);
            Require(((IEnumerable)Read(prior.League.GetMobaResult(priorFixture), "MatchMorale")).Cast<object>()
                .All(row => (string)Read(row, "MoodText") == ""), "Older morale receipts must not invent a mood.");
            Array.Copy(savedChanges, changes, changes.Length);
            changes.SetValue(changes.GetValue(0), 1);
            try
            {
                Invoke(copy, "Restore");
                throw new InvalidOperationException("A duplicate MOBA morale participant was accepted.");
            }
            catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException invalid &&
                invalid.Message.Contains("MOBA match morale")) { }
            decider.GetType().GetField("hasMatchMorale").SetValue(decider, false);
            decider.GetType().GetField("matchMorale").SetValue(decider, null);
            results.SetValue(decider, index);
            var legacy = ((LegacyOpeningLeague League, DateTime Day))Invoke(copy, "Restore");
            var oldFixture = ((IEnumerable)Invoke(legacy.League, "GetScheduledPlayerFixtures", Semi))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Single(match => match.Date == kickoff);
            Require(legacy.League.Balance == league.Balance &&
                Math.Abs(Morale(legacy.League, reserve.Id) - Morale(league, reserve.Id)) < 0.0001f &&
                ((Array)Read(legacy.League.GetMobaResult(oldFixture), "MatchMorale")).Length == 0,
                "A v1 result without receipts retains the recorded net and morale without fabricating changes.");
        }

        private static void ValidateAdditionalCups(LegacyOpeningConfig config, LegacyOpeningHomeView home)
        {
            var identity = new LegacyOpeningLeague.ClubIdentity("Cup Circuit Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, false);
            league.ConfirmTeam();
            var cups = ((IEnumerable)Read(league, "OpeningCups")).Cast<object>().ToArray();
            var expected = new (int Id, DateTime First, int Semi)[]
            {
                (1, new DateTime(2017, 1, 7), 1), (3, new DateTime(2017, 1, 12), 1), (2, new DateTime(2017, 1, 16), 1),
                (4, new DateTime(2017, 1, 21), 3),
                (5, new DateTime(2017, 2, 9), 1), (6, new DateTime(2017, 2, 13), 1), (501, Qualifier, 3),
                (7, new DateTime(2017, 2, 23), 3), (11, new DateTime(2017, 3, 7), 1), (10, new DateTime(2017, 3, 12), 3),
                (8, new DateTime(2017, 3, 21), 1), (9, new DateTime(2017, 3, 28), 1),
                (15, new DateTime(2017, 4, 4), 1),
                (14, new DateTime(2017, 4, 9), 3), (12, new DateTime(2017, 4, 18), 1), (13, new DateTime(2017, 4, 25), 1),
                (18, new DateTime(2017, 5, 11), 1), (16, new DateTime(2017, 5, 23), 1), (17, new DateTime(2017, 5, 25), 1),
                (19, new DateTime(2017, 7, 7), 1), (21, new DateTime(2017, 7, 12), 3),
                (20, new DateTime(2017, 7, 16), 1), (22, new DateTime(2017, 7, 21), 1),
                (23, new DateTime(2017, 8, 9), 1), (24, new DateTime(2017, 8, 13), 1),
                (25, new DateTime(2017, 8, 23), 1),
                (29, new DateTime(2017, 9, 4), 3), (28, new DateTime(2017, 9, 9), 1),
                (26, new DateTime(2017, 9, 18), 1), (27, new DateTime(2017, 9, 25), 1),
                (33, new DateTime(2017, 10, 2), 1), (32, new DateTime(2017, 10, 7), 1),
                (30, new DateTime(2017, 10, 16), 1), (31, new DateTime(2017, 10, 23), 1),
                (36, new DateTime(2017, 11, 8), 1), (34, new DateTime(2017, 11, 20), 1), (35, new DateTime(2017, 11, 22), 1)
            };
            Require(cups.Select(cup => ((int)Read(cup, "Id"), (DateTime)Read(cup, "FirstDay"),
                    (int)Invoke(cup, "SeriesFormat", Math.Min(1, (int)Read(cup, "RoundCount") - 1))))
                .SequenceEqual(expected), "All thirty-seven migrated regional cups must use their original calendars and game systems.");

            ValidateSingleGroupCupUi(league, home);
            foreach (var (id, first, semi) in expected.Where(cup => cup.Id is 501 or 14))
            {
                var registration = new DateTime(first.Year, first.Month, 1);
                Invoke(home, "Show", league, registration);
                ((Button)Read(home, "dateButton")).onClick.Invoke();
                FindButton(home, "Open Club Cup").onClick.Invoke();
                FindButton(home, "Next Cup").onClick.Invoke();
                if (id == 501)
                    FindButton(home, "Next Cup").onClick.Invoke();
                var title = home.GetComponentsInChildren<Text>().Single(label => label.name == "Cup Title").text;
                string eventName = (string)Read(cups.Single(cup => (int)Read(cup, "Id") == id), "Name");
                Require(title == eventName, "The cup browser must select the relevant registerable tournament.");
                FindButton(home, "Register Cup").onClick.Invoke();
                FindButton(home, "Close Club Cup").onClick.Invoke();

                for (int round = 0; round < 3; round++)
                {
                    var day = first.AddDays(round);
                    Advance(league, day);
                    var fixture = league.GetDuePlayerFixture(day, _ => false);
                    Require(fixture is { IsCup: true } && fixture.CompetitionId == id &&
                        fixture.BestOf == (round == 0 ? 1 : semi), "Additional cup fixtures must enter the production fixture lookup.");
                    // Controlled champions exercise the payout and transfer path independently of the native match result.
                    while (league.GetMobaResult(fixture) == null)
                    {
                        var input = Draft(league, day);
                        var clock = new LegacyMobaMatchClock(false);
                        clock.BeginTick(false, true, 0, 0);
                        Require(league.TryRecordMobaResult(input, clock, default, default), "The cup game must settle exactly once.");
                    }
                }
                var delivery = first.AddDays(3);
                Advance(league, delivery);
                Invoke(home, "Show", league, delivery);
                FindButton(home, "Confirm Cup Reward").onClick.Invoke();
                league = Restore(league, delivery, legacyCup: id == 501);
            }

            Require(league.CupPoints == 20 && league.Balance == league.InitialFunds + 58000,
                "Youth Cup and Sydney wins must each award ten points and their separate original cash prizes.");
            var summer = new DateTime(2017, 7, 1);
            object market = Read(league, "ContractMarket");
            var listing = ((IEnumerable)Invoke(market, "Listings", summer)).Cast<object>()
                .First(candidate => (string)Invoke(market, "TransferBlock", candidate, summer) == "");
            long funds = league.Balance;
            int cost = (int)Read(listing, "CupPoints");
            Require((bool)Invoke(market, "TryBuy", listing, summer) && league.CupPoints == 20 - cost &&
                league.Balance == funds - (long)Read(listing, "Cash"),
                "The July market must accept the points genuinely earned from the two registered cups after reload.");
            Debug.Log("Cup circuit passed: thirty-seven original calendars, legacy 501 registration, Sydney settlement, and actual market purchase from two 10-point awards.");
        }

        private static void ValidateSingleGroupCupUi(LegacyOpeningLeague club, LegacyOpeningHomeView home)
        {
            var day = new DateTime(2017, 2, 1);
            var league = Restore(club, day);
            Invoke(Read(league, "CupRegistration"), "ProcessDay", day);
            Invoke(home, "Show", league, day);
            FindVisibleRegistrationOption(home, 5).onClick.Invoke();
            FindVisibleRegistrationOption(home, 6).onClick.Invoke();
            FindButton(home, "Confirm Cup Registration").onClick.Invoke();
            FindButton(home, "Accept Cup Registration").onClick.Invoke();
            Invoke(home, "OpenSchedule");
            FindButton(home, "Open Club Cup").onClick.Invoke();
            var group = FindButton(home, "Cup Group A");
            Require(group.GetComponentInChildren<Text>().text == "积分榜" &&
                !FindButton(home, "Cup Group B").gameObject.activeSelf,
                "An entered one-group cup must show an actionable standings button for only that group.");
            group.onClick.Invoke();
            Require(home.GetComponentsInChildren<Transform>().Count(item => item.name.StartsWith("Cup Standing ")) == 4 &&
                home.GetComponentsInChildren<Transform>().Count(item => item.name.StartsWith("Cup Pool Match ")) == 6,
                "The cup browser must show standings for all four original teams.");
            FindButton(home, "Close Club Cup").onClick.Invoke();
        }


        internal static void ValidateSummerRegistration(LegacyOpeningLeague season, LegacyOpeningHomeView home,
            DateTime registration, int cupId, int firstDay)
        {
            var firstMatch = new DateTime(registration.Year, registration.Month, firstDay);
            var league = Restore(season, registration);
            Invoke(Read(league, "CupRegistration"), "ProcessDay", registration);
            Invoke(home, "Show", league, registration);
            FindVisibleRegistrationOption(home, cupId).onClick.Invoke();
            int additionalCup = cupId == 22 ? 20 : cupId == 29 ? 27 : 0;
            if (additionalCup != 0)
                FindVisibleRegistrationOption(home, additionalCup).onClick.Invoke();
            FindButton(home, "Confirm Cup Registration").onClick.Invoke();
            FindButton(home, "Accept Cup Registration").onClick.Invoke();
            var fixture = league.GetDuePlayerFixture(firstMatch, _ => false);
            var saved = Restore(league, registration);
            var restored = saved.GetDuePlayerFixture(firstMatch, _ => false);
            Require(fixture is { IsCup: true, BestOf: 1 } && restored != null && fixture.CompetitionId == cupId &&
                restored.CompetitionId == cupId && restored.Team2Id == fixture.Team2Id &&
                saved.GetEnrolledLeagueId(registration) == 221,
                "An accepted summer cup must preserve its actual qualifier and the player's promoted league when restored.");
            if (additionalCup != 0)
            {
                var cup = Invoke(saved, "GetOpeningCupEdition", additionalCup, registration.Year);
                var day = (DateTime)Read(cup, "FirstDay");
                var additional = ((IEnumerable)Invoke(saved, "GetOpeningCupFixtures", day)).Cast<LegacyOpeningLeague.PlayerFixture>()
                    .Single(match => match.CompetitionId == additionalCup);
                Require((bool)Read(cup, "Entered") && additional is { BestOf: 1, CupRound: 0 },
                    "The original monthly letter must accept both selections and restore both brackets.");
            }
            Debug.Log($"Summer cup {cupId} registration and reload passed after promotion to 221.");
        }

        private static void Advance(LegacyOpeningLeague league, DateTime day) =>
            typeof(LegacyOpeningLeague).GetMethod("AdvanceOpeningCupThrough", Internal).Invoke(league, new object[] { day });

        private static void ValidateSigningDayRatings(LegacyOpeningLeague league, DateTime day, int playerId)
        {
            var snapshot = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal).Invoke(league, new object[] { day });
            var records = (IEnumerable)snapshot.GetType().GetField("contractMarket").GetValue(snapshot);
            var entry = records.Cast<object>().Single(item => (int)item.GetType().GetField("memberId").GetValue(item) == playerId);
            var ratings = (float[])entry.GetType().GetField("renewalAbilities").GetValue(entry);
            Require(ratings is { Length: 5 }, "The renewal must preserve the five signing-day abilities.");
            ratings[0] = -1;
            try
            {
                snapshot.GetType().GetMethod("Restore", Internal).Invoke(snapshot, null);
            }
            catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException)
            {
                return;
            }
            throw new InvalidOperationException("A damaged signing-day rating must not produce a new quote.");
        }

        internal static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day, bool legacyCup = false)
        {
            var snapshot = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal).Invoke(league, new object[] { day });
            if (legacyCup)
            {
                var field = snapshot.GetType().GetField("openingCups");
                var entry = ((IEnumerable)field.GetValue(snapshot)).Cast<object>().Single();
                entry.GetType().GetField("cupId").SetValue(entry, 0);
                entry.GetType().GetField("entrants").SetValue(entry, null);
                snapshot.GetType().GetField("openingCup").SetValue(snapshot, entry);
                field.SetValue(snapshot, null);
            }
            var saved = JsonUtility.FromJson(JsonUtility.ToJson(snapshot), snapshot.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))saved.GetType().GetMethod("Restore", Internal).Invoke(saved, null);
            return restored;
        }

        private static object Read(object target, string name) =>
            target.GetType().GetProperty(name, Internal | BindingFlags.Public) is { } property
                ? property.GetValue(target) : target.GetType().GetField(name, Internal | BindingFlags.Public).GetValue(target);

        private static object Invoke(object target, string name, params object[] values) =>
            target.GetType().GetMethod(name, Internal, null, values.Select(value => value.GetType()).ToArray(), null).Invoke(target, values);

        private static LegacyOpeningMobaMatchInput Draft(LegacyOpeningLeague league, DateTime date)
        {
            var draft = league.CreateDueMobaDraft(date, _ => false);
            var random = new Random(1729);
            draft.PassRemainingTurns();
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);

            return draft.CreateMatchInput(1729 + draft.GameNumber);
        }

        internal static bool Play(LegacyOpeningLeague league, DateTime date)
        {
            var input = Draft(league, date);
            var result = NativeGame(input);
            Require(league.TryRecordMobaResult(input, result.Clock, result.Player, result.Opponent, result.Statistics),
                "The native game must settle exactly once.");
            return result.Clock.Result.Value.WinnerSide == 0;
        }

        internal static LegacyOpeningMobaMatchRunResult NativeGame(LegacyOpeningMobaMatchInput input)
        {
            LegacyOpeningMobaMatchRunResult? completed = null;
            var runner = LegacyMobaNativeRunner.Run(input, result => completed = result);
            while (runner.MoveNext()) { }
            return completed ?? throw new InvalidOperationException("Missing native scorecard.");
        }

        private static Button FindButton(Component home, string name) =>
            home.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

        private static Button FindVisibleRegistrationOption(Component home, int id) =>
            home.GetComponentsInChildren<Button>().Single(button => button.name == "Toggle Cup Registration " + id);

        internal static void ExportSeriesSample(LegacyOpeningLeague league, DateTime day, string name)
        {
            var folder = Environment.GetEnvironmentVariable("ES2027_MOBA_SERIES_SAMPLES");
            if (string.IsNullOrEmpty(folder)) return;
            if (name is not ("MobaCup" or "MobaCupNext" or "MobaSponsorStart" or "MobaSponsorNext" or "MobaBenchNext" or "MobaWorld" or "MobaWorldNext" or "MobaWorldDecider" or "MobaWorldTitle" or "FpsWorldTitle"))
                throw new ArgumentException("Unknown desktop series sample.", nameof(name));
            System.IO.Directory.CreateDirectory(folder);
            string path = System.IO.Path.Combine(folder, name + ".json");
            using var file = new System.IO.FileStream(path, System.IO.FileMode.CreateNew, System.IO.FileAccess.Write);
            using var writer = new System.IO.StreamWriter(file, new System.Text.UTF8Encoding(false));
            writer.Write(JsonUtility.ToJson(Invoke(league, "CaptureCheckpoint", day)));
            Debug.Log($"Manager desktop sample prepared: {name}.");
        }
        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
