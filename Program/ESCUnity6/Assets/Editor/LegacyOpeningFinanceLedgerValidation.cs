using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFinanceLedgerValidation
    {
        private static void ValidatePayrollOutlook()
        {
            var view = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFinanceView", true);
            var assess = view.GetMethod("AssessPayroll", BindingFlags.Static | BindingFlags.NonPublic);
            Check(-200, 100, 0, "Tight");
            Check(599, 100, 5, "Tight");
            Check(600, 100, 6, "Fair");
            Check(1199, 100, 11, "Fair");
            Check(1200, 100, 12, "Good");
            Check(1200, 0, 0, "NoPayroll");

            void Check(long funds, long salary, long months, string expected)
            {
                var args = new object[] { funds, salary, 0L };
                var result = assess.Invoke(null, args).ToString();
                if ((long)args[2] != months || result != expected)
                    throw new InvalidOperationException($"Wrong payroll outlook at {funds} / {salary}: {result} ({args[2]}).");
            }
        }

        [MenuItem("Tools/ESports Club/Validate Season Finances")]
        public static void Run()
        {
            ValidatePayrollOutlook();
            LegacyOpeningRegularSeasonValidation.ValidateFinanceLedger();
            LegacyOpeningRegularSeasonValidation.ValidateTransferReceipts();
            LegacyOpeningFinanceRiskValidation.Run();
            LegacyOpeningFacilityMaintenanceValidation.Run();
            LegacyOpeningHealthTreatmentValidation.Run();
            LegacyOpeningTrainingRoomValidation.Run();
            LegacyOpeningEndorsementValidation.Run();
            LegacyOpeningPublicityValidation.Run();
            Debug.Log("Season finances validated: authentic expenses and receipts, cash-for-experience, cross-season reconciliation, v1 cutover and clickable reports.");
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateFinanceLedger()
        {
            VerifySponsorLanguages();
            VerifyLeagueOfferMail();
            VerifyFpsLeagueSponsorWindow();
            VerifyFpsPlayoffBonus();
            VerifyLeaguePaymentMail();
            VerifySeasonPaymentSchedule();
            var league = CreateLeague();
            DateTime start = league.OpeningDate;
            object construction = ReadRegionalCup(league, "Construction");
            long constructionCost = OrderFinanceFacility(construction, "BedRoom", start);

            object sponsors = ReadRegionalCup(league, "LeagueSponsors");
            object offered = RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", start)).First();
            long signed = (long)InvokeRegionalCup(sponsors, "SigningAmount", offered);
            Require(signed > 0 && (bool)InvokeRegionalCup(sponsors, "TrySign", (int)ReadRegionalCup(offered, "Key"), start),
                "Accept an original league sponsor and post its actual signing funds.");

            long signingFee = SignFinanceFreeAgent(league, start);
            var januaryEnd = new DateTime(start.Year, 1, 31);
            object payroll = ReadRegionalCup(league, "Payroll");
            InvokeRegionalCup(payroll, "ProcessDay", januaryEnd);
            var statement = RegionalCupItems(InvokeRegionalCup(payroll, "VisibleStatements", januaryEnd)).Single();
            long wages = (long)ReadRegionalCup(statement, "Amount");
            Require((bool)InvokeRegionalCup(payroll, "TryPay", statement) && !(bool)InvokeRegionalCup(payroll, "TryPay", statement),
                "Settled original month-end wages must post once.");

            RegisterRegionalCups(league, new DateTime(start.Year, 2, 1), 501);
            PlayYouthCup(league, start.Year);
            ClaimYouthCup(league, start.Year);
            var (tradeDay, cashOut, cashIn) = AcceptFinanceTrade(league);
            var review = new DateTime(start.Year, 2, 28);
            Require(tradeDay <= review, "The opening diplomacy offer must be covered by the first report.");
            long expectedIncome = signed + 30000 + cashIn;
            long expectedExpense = constructionCost + signingFee + wages + cashOut;
            long closing = league.InitialFunds + expectedIncome - expectedExpense;
            var report = FinanceReport(league, start, review);
            Require(league.Balance == closing && Amount(report, "Opening") == league.InitialFunds &&
                Amount(report, "Income") == expectedIncome && Amount(report, "Expense") == expectedExpense &&
                Amount(report, "Closing") == closing,
                "The report must reconcile the actual balance and confirmed income and expenditure.");
            var rows = FinanceRows(report);
            Require(rows.Count(row => FinanceKind(row) == "Payroll") == 1 &&
                rows.Count(row => FinanceKind(row) == "Construction") == 1 &&
                rows.Count(row => FinanceKind(row) == "Transfer") == 1 &&
                rows.Count(row => FinanceKind(row) == "Sponsorship") == 1 &&
                rows.Count(row => FinanceKind(row) == "TournamentPrize") == 1 &&
                rows.Any(row => FinanceKind(row) == "DiplomacyExpense" &&
                    (DateTime)ReadRegionalCup(row, "Day") == tradeDay),
                "Each original operation must produce a categorized line with its real accounting date.");

            (var current, _) = Reload(league, review);
            var replay = FinanceReport(current, start, review);
            Require(current.Balance == closing && FinanceRows(replay).SequenceEqual(rows),
                "Reopening the complete career restores the original cash balance and exact dated journal order.");
            VerifyUndatedFinanceTrade(league, review, start, cashIn - cashOut, closing);

            SettleControlledSeason(league, league.RegularFixtures, 12);
            var next = league.NextSeasonStartDate;
            Require(InvokeRegionalCup(league, "LeagueTitleDay", next.AddDays(-1)) == null,
                "A completed season outside first place must not award a league title bonus.");
            InvokeRegionalCup(construction, "AdvanceThrough", next);
            long summerConstruction = OrderFinanceFacility(construction, "TrainingRoom", next);
            var first = FinanceReport(league, start, next);
            var second = FinanceReport(league, next, next);
            Require(Amount(first, "Closing") == closing && Amount(second, "Opening") == closing &&
                Amount(second, "Closing") == closing - summerConstruction && FinanceRows(second).Length == 1,
                "The original summer opening funds must carry the previous report through the season boundary.");
            (var nextReload, _) = Reload(league, next);
            Require(nextReload.Balance == closing - summerConstruction &&
                FinanceRows(FinanceReport(nextReload, next, next)).SequenceEqual(FinanceRows(second)),
                "Reading a cross-season career must retain the distinct opening and purchase date.");
            var leapSummer = new DateTime(2020, 6, 30);
            Require(((DateTime[])InvokeRegionalCup(ReadRegionalCup(nextReload, "FinanceLedger"), "SeasonStarts", leapSummer))
                    .Contains(leapSummer), "The original schedule starts the summer split on June 30 in a leap year.");
            VerifyFinanceView(nextReload, next, closing, summerConstruction);
        }

        private static long OrderFinanceFacility(object construction, string room, DateTime day)
        {
            var quote = InvokeRegionalCup(construction, "GetQuote", room);
            var price = (long)ReadRegionalCup(ReadRegionalCup(quote, "Terms"), "Price");
            Require(price > 0 && (bool)InvokeRegionalCup(construction, "TryOrder", room, day),
                "The bookkeeping fixture must use an actual available construction quote.");
            return price;
        }

        private static long SignFinanceFreeAgent(LegacyOpeningLeague league, DateTime day)
        {
            object market = ReadRegionalCup(league, "Recruitment");
            var choices = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            object choice = Activator.CreateInstance(choices, BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { 0, 0, 0, 1 }, null);
            var candidates = RegionalCupItems(InvokeRegionalCup(market, "Market", day));
            var candidate = candidates.First(entry =>
                (bool)ReadRegionalCup(InvokeRegionalCup(market, "Quote", entry, day, choice), "Accepted"));
            var quote = InvokeRegionalCup(market, "Quote", candidate, day, choice);
            long fee = (long)ReadRegionalCup(quote, "SigningFee");
            Require(fee > 0 && (bool)InvokeRegionalCup(market, "TrySign", candidate, day, choice),
                "Pay the fee quoted by the real free-agent market.");
            return fee;
        }

        private static (DateTime Day, long CashOut, long CashIn) AcceptFinanceTrade(LegacyOpeningLeague league)
        {
            object model = ReadRegionalCup(league, "Communication");
            var day = league.OpeningDate;
            long Cash(object offer, string side) => RegionalCupItems(ReadRegionalCup(offer, side))
                .Where(item => ReadRegionalCup(item, "Kind").ToString() == "Money")
                .Sum(item => (long)(float)ReadRegionalCup(item, "Amount"));
            for (int offset = 1; offset < 35; offset++)
            {
                day = day.AddDays(1);
                var incoming = RegionalCupItems(InvokeRegionalCup(model, "AdvanceThrough", day));
                foreach (var offer in incoming.Where(item => ReadRegionalCup(item, "Kind").ToString() == "Trade"))
                {
                    int id = (int)ReadRegionalCup(offer, "Id");
                    long debit = Cash(offer, "Requested"), credit = Cash(offer, "Offered");
                    if (debit > 0 && debit != credit && (string)InvokeRegionalCup(model, "TradeBlocker", id, day) == "")
                    {
                        Require((bool)InvokeRegionalCup(model, "TryAcceptTrade", id, day, null) &&
                            !(bool)InvokeRegionalCup(model, "TryAcceptTrade", id, day, null),
                            "An authentic scheduled cash trade must settle only once.");
                        return (day, debit, credit);
                    }
                }
            }
            throw new InvalidOperationException("The original opening trade pool did not supply a qualifying cash deal.");
        }

        private static void VerifyUndatedFinanceTrade(LegacyOpeningLeague league, DateTime day, DateTime seasonStart,
            long adjustment, long actualBalance)
        {
            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            var fields = checkpoint.GetType();
            fields.GetField("financeLedger").SetValue(checkpoint, null);
            var savedCommunication = fields.GetField("communication").GetValue(checkpoint);
            var offers = (Array)savedCommunication.GetType().GetField("offers").GetValue(savedCommunication);
            foreach (var offer in offers)
                offer.GetType().GetField("acceptedOn").SetValue(offer, 0L);
            var decoded = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), fields);
            var (legacy, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(decoded, "Restore");
            var report = FinanceReport(legacy, seasonStart, day);
            Require(legacy.Balance == actualBalance && Amount(report, "Closing") == actualBalance &&
                Amount(report, "LegacyAdjustment") == adjustment &&
                FinanceRows(report).All(row => !FinanceKind(row).StartsWith("Diplomacy", StringComparison.Ordinal)),
                "Known undated legacy money is recovered without assigning a guessed date or changing historical totals.");
            (var restored, _) = Reload(legacy, day.AddDays(1));
            object ledger = ReadRegionalCup(restored, "FinanceLedger");
            var saved = InvokeRegionalCup(ledger, "Capture");
            Require((long)ReadRegionalCup(saved, "legacyDayTicks") == day.Ticks && restored.Balance == actualBalance,
                "Further checkpoints must retain the original migration date and avoid paying the adjustment twice.");
        }

        private static void VerifyFpsLeagueSponsorWindow()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Poor);
            var identity = new LegacyOpeningLeague.ClubIdentity("FPS Sponsor QA", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var day = league.OpeningDate;
            var sponsors = ReadRegionalCup(league, "LeagueSponsors");
            var offers = RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", day));
            var offer = offers.Last();
            int months = (int)ReadRegionalCup(offer, "Months");
            var window = league.NextSeasonStartDate.AddYears(2);
            DateTime[] Dates(DateTime start, DateTime through) =>
                (DateTime[])InvokeRegionalCup(sponsors, "RenewalDates", offer, start, through);
            var exact = window.AddDays(30).AddMonths(-months);
            var eligible = window.AddDays(31).AddMonths(-months);
            Require(!Dates(exact, window.AddDays(-1)).Contains(window) &&
                Dates(eligible, window.AddDays(-1)).SequenceEqual(new[] { window }) &&
                !Dates(eligible, window).Any(), "Upcoming payments require strictly more than 30 days at the window.");

            long balance = league.Balance;
            long quote = (long)InvokeRegionalCup(sponsors, "SigningAmount", offer);
            int key = (int)ReadRegionalCup(offer, "Key");
            Require((long)InvokeRegionalCup(sponsors, "RenewalAmount", offer) ==
                Convert.ToInt64((int)ReadRegionalCup(offer, "Money") * 0.5f) &&
                (bool)InvokeRegionalCup(sponsors, "TrySign", key, day) &&
                !(bool)InvokeRegionalCup(sponsors, "TrySign", key, day), "FPS must apply the poor finance rate and sign once.");
            var (restored, _) = Reload(league, day);
            var current = ReadRegionalCup(restored, "LeagueSponsors");
            var payments = RegionalCupItems(InvokeRegionalCup(current, "PaymentsOn", day));
            Require(payments.Length == 1 && (int)ReadRegionalCup(payments[0], "contract") == key &&
                !(bool)InvokeRegionalCup(current, "TryClaim", payments[0], day) &&
                restored.Balance == balance + quote && FinanceRows(FinanceReport(restored, day, day))
                    .Count(row => FinanceKind(row) == "Sponsorship" && Amount(row, "amount") == quote) == 1,
                "The signed FPS offer must reopen as a paid receipt with one matching ledger entry.");
        }

        private static void VerifyFpsMatchDaySigning(LegacyOpeningLeague source, int key)
        {
            // Keep a real offer open without the mandatory 900 inbox gate.
            var (league, _) = Reload(source, source.OpeningDate);
            league.WelcomeMail?.MarkRead();
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, false);
            SettleFpsRunnerUp(league);
            var end = league.RegularSeasonEndDate;
            var fixture = league.GetNextPlayerFixture(end, _ => false);
            var day = fixture.Date.Date;
            int season = league.GetStandings(end).SeasonId;
            object Sponsors(LegacyOpeningLeague state) => ReadRegionalCup(state, "LeagueSponsors");
            object Bonus(LegacyOpeningLeague state) => InvokeRegionalCup(Sponsors(state), "SeasonBonus", season, day);
            var (late, _) = Reload(league, end);
            Require(late.TryRecordFpsMatch(late.GetDuePlayerFixture(day, _ => false), 14, 16, 13) &&
                (bool)InvokeRegionalCup(Sponsors(late), "TrySign", key, day), "Sign only after the playoff has finished.");
            (late, _) = Reload(late, day);
            InvokeRegionalCup(late, "AdvanceLeagueSponsors", day);
            Require(Bonus(late) == null, "Reopening a contract signed after the match cannot earn a retroactive bonus.");

            var quotes = RegionalCupItems(InvokeRegionalCup(Sponsors(league), "OffersOn", day));
            int index = Array.FindIndex(quotes, row => (int)ReadRegionalCup(row, "Key") == key);
            Require(index >= 0, "The original unsigned quote must survive the checkpoint.");
            long signing = (long)InvokeRegionalCup(Sponsors(league), "SigningAmount", quotes[index]);
            int bonus = (int)ReadRegionalCup(quotes[index], "PromotionBonus");
            long before = league.Balance;
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var canvas = new GameObject("FPS playoff sponsor", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                PlayerPrefs.SetInt(language, 0);
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRegionalCup(home, "Awake");
                InvokeRegionalCup(home, "Show", league, day);
                Require(home.TryShowMatchDay(day, _ => false), "Open the due promotion playoff from the manager home.");
                Button Find(string name) => canvas.GetComponentsInChildren<Button>().Single(b => b.name == name);
                var overview = home.transform.Find("FPS Match Preparation/content/FPS Overview/overview");
                Require(overview.Find("competitionPhase").GetComponent<Text>().text == "晋级附加赛" &&
                    overview.Find("team1Rank").GetComponent<Text>().text == "第2名" &&
                    overview.Find("team2Rank").GetComponent<Text>().text == "第11名", "Show ranks from both divisions.");
                var shortcut = Find("FPS Playoff Sponsors");
                shortcut.onClick.Invoke();
                if (index >= 3)
                    Find("More League Offers").onClick.Invoke();
                Find($"Sign League Sponsor {index}").onClick.Invoke();
                Find("Confirm League Sponsor").onClick.Invoke();
                Find("Close League Sponsors").onClick.Invoke();
                Require(league.Balance == before + signing && Bonus(league) == null &&
                    shortcut.GetComponentInChildren<Text>().text.Contains(PublicityTestMoney(bonus)) &&
                    overview.gameObject.activeInHierarchy, "Signing pays only the signing fee and restores the pregame offer value.");
                Require(league.TryRecordFpsMatch(fixture, 14, 16, 13) && Bonus(league) != null &&
                    (int)ReadRegionalCup(Bonus(league), "contract") == key, "A contract signed before today's win qualifies.");
                var (history, _) = Reload(league, day);
                InvokeRegionalCup(home, "ShowFpsMapResult", league.GetFpsMatchResult(fixture), true);
                var button = Find("FPS Playoff Bonus");
                Require(button.IsInteractable() && button.GetComponentInChildren<Text>().text ==
                    "领取赞助奖金\n" + PublicityTestMoney(bonus), "Show the unpaid bonus on the live report.");
                button.onClick.Invoke();
                button.onClick.Invoke();
                Require(!button.IsInteractable() && button.GetComponentInChildren<Text>().text.StartsWith("赞助奖金已到账") &&
                    league.Balance == before + signing + bonus && !(bool)ReadRegionalCup(league, "HasPendingSponsorPayment"),
                    "The live action must clear 904 once and leave a receipt.");
                (league, _) = Reload(league, day);
                Require((bool)ReadRegionalCup(Bonus(league), "paid") && league.Balance == before + signing + bonus &&
                    RegionalCupItems(InvokeRegionalCup(Sponsors(league), "ContractPayments", day, day)).Length == 2,
                    "A same-day signing and promotion must survive together under one contract.");
                PlayerPrefs.SetInt(language, 1);
                foreach (var state in new[] { history, league })
                {
                    var saved = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(state, "GetScheduledPlayerFixture", day);
                    var result = state.GetFpsMatchResult(saved);
                    long balance = state.Balance;
                    var viewer = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                    viewer.gameObject.SetActive(true);
                    if (!Application.isPlaying)
                        InvokeRegionalCup(viewer, "Awake");
                    state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorPromotion, false);
                    InvokeRegionalCup(viewer, "Show", state, day);
                    Require((bool)InvokeRegionalCup(viewer, "ShowSavedFpsResult", result), "Reopen the stored playoff.");
                    var report = (GameObject)ReadRegionalCup(viewer, "fpsResult");
                    var label = report.transform.Find("FPS Playoff Bonus").GetComponent<Button>();
                    label.onClick.Invoke();
                    Require(!label.IsInteractable() && state.Balance == balance &&
                        label.GetComponentInChildren<Text>().text.StartsWith(state == history ? "Bonus unclaimed" : "Sponsor bonus paid") &&
                        report.transform.Find("Common/LeagueDetail/dk2/leagueIcon/Text").GetComponent<Text>().text ==
                            state.LeagueOptions.Single(item => item.Id == state.GetEnrolledLeagueId(day)).DisplayName,
                        "History must use our division and cannot collect a bonus, even if the mail is hidden.");
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas);
            }
        }

        public static void ExportSponsorPayments()
        {
            string folder = Environment.GetEnvironmentVariable("ES2027_SPONSOR_SAMPLES");
            if (string.IsNullOrEmpty(folder))
                throw new InvalidOperationException("Supply a separate folder for the desktop sponsor samples.");
            System.IO.Directory.CreateDirectory(folder);
            ExportOpeningSigning(folder);
            VerifyFpsPlayoffBonus(folder);
            var (league, offer, _) = TwoSeasonSponsorClub(false);
            var march = new DateTime(league.OpeningDate.Year, 3, 1);
            var summer = league.NextSeasonStartDate;
            var winter = league.WinterSeasonStartDate;
            Require((bool)InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "TrySign",
                (int)ReadRegionalCup(offer, "Key"), march), "Start the two-season deal in March.");
            var notice = LegacyOpeningSettings.EmailType.LeagueSponsorNextSeason;
            league.Settings.SetEmailAutoConfirmed(notice, false);
            SettleControlledSeason(league, league.RegularFixtures, 1);
            InvokeRegionalCup(league, "AdvanceLeagueSponsors", summer);
            WriteSponsorSample(folder, league, "MobaRenewalMail", summer);
            league.Settings.SetEmailEnabled(notice, false);
            SettleControlledSeason(league, league.GetNextSeasonFixtures(summer), 12);
            InvokeRegionalCup(league, "AdvanceLeagueSponsors", winter);
            WriteSponsorSample(folder, league, "MobaRenewalPair", winter.AddDays(1));
            Debug.Log("Exported FPS league result and sponsor payment samples.");
        }

        private static void ExportOpeningSigning(string folder)
        {
            // Reproduce the first receipt with an actual offer, without editing the ledger or seeding a payment.
            const int key = 8003;
            var (club, offer, _) = FindSponsorClub(false, quote => (int)ReadRegionalCup(quote, "Key") == key);
            var day = new DateTime(club.OpeningDate.Year, 1, 23);
            var sponsors = ReadRegionalCup(club, "LeagueSponsors");
            long before = club.Balance;
            Require((int)ReadRegionalCup(offer, "SponsorId") == 20 && (int)ReadRegionalCup(offer, "Months") == 6 &&
                (long)InvokeRegionalCup(sponsors, "SigningAmount", offer) == 50000, "Check the six-month opening quote.");
            WriteSponsorSample(folder, club, "MobaOpeningOffer", day);
            Require((bool)InvokeRegionalCup(sponsors, "TrySign", key, day) &&
                !(bool)InvokeRegionalCup(sponsors, "TrySign", key, day) && club.Balance == before + 50000,
                "The first signing pays once and leaves no second transfer.");
            WriteSponsorSample(folder, club, "MobaOpeningSigning", day);
        }

        private static void WriteSponsorSample(string folder, LegacyOpeningLeague club, string name, DateTime day)
        {
            club.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.LeagueSeasonResultTeam, false);
            WriteFinanceSample(folder, club, name, day);
        }

        private static void WriteFinanceSample(string folder, LegacyOpeningLeague club, string name, DateTime day)
        {
            var (checkedClub, _) = Reload(club, day);
            using var file = System.IO.File.Open(System.IO.Path.Combine(folder, name + ".json"),
                System.IO.FileMode.CreateNew, System.IO.FileAccess.Write);
            using var writer = new System.IO.StreamWriter(file, new System.Text.UTF8Encoding(false));
            writer.Write(JsonUtility.ToJson(InvokeRegionalCup(checkedClub, "CaptureCheckpoint", day)));
        }

        private static void VerifyFpsPlayoffBonus(string samples = null)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Poor);
            var identity = new LegacyOpeningLeague.ClubIdentity("FPS Bonus QA", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            LegacyOpeningLeague league = null;
            object offer = null;
            for (int seed = 1729; seed < 1829 && offer == null; seed++)
            {
                league = new LegacyOpeningLeague(config, identity, seed, 1729);
                league.SelectLeague(config.LeagueId);
                league.ConfirmTeam();
                offer = RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "OffersOn", league.OpeningDate))
                    .FirstOrDefault(candidate => (int)ReadRegionalCup(candidate, "PromotionBonus") > 0);
            }
            Require(offer != null, "Find a real FPS contract with a promotion bonus.");
            if (samples == null)
                VerifyFpsMatchDaySigning(league, (int)ReadRegionalCup(offer, "Key"));
            Require((bool)InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "TrySign",
                ReadRegionalCup(offer, "Key"), league.OpeningDate), "Sign a real FPS promotion offer.");
            int bonus = (int)ReadRegionalCup(offer, "PromotionBonus");
            SettleFpsRunnerUp(league);
            var end = league.RegularSeasonEndDate;
            int season = league.GetStandings(end).SeasonId;
            var playoff = league.GetNextPlayerFixture(end, _ => false);
            Require(playoff is { IsPromotionPlayoff: true, IsRelegationPlayoff: false, BestOf: 1 },
                "A runner-up needs a playable promotion fixture.");
            var date = playoff.Date.Date;
            object Bonus(LegacyOpeningLeague state) =>
                InvokeRegionalCup(ReadRegionalCup(state, "LeagueSponsors"), "SeasonBonus", season, date);
            InvokeRegionalCup(league, "AdvanceLeagueSponsors", end);
            Require((int)ReadRegionalCup(playoff, "SeasonId") != season &&
                Bonus(league) == null, "Second place alone must not pay a bonus, and the playoff belongs to the upper division.");
            var (loss, _) = Reload(league, end);
            Require(loss.TryRecordFpsMatch(loss.GetNextPlayerFixture(end, _ => false), 14, 13, 16) &&
                Bonus(loss) == null, "Losing the promotion playoff must not qualify.");
            long before = league.Balance;
            Require(league.TryRecordFpsMatch(playoff, 14, 16, 13) && Bonus(league) != null &&
                !league.TryRecordFpsMatch(playoff, 14, 16, 13), "Only the first completed playoff win should issue 904.");
            (league, _) = Reload(league, date);
            InvokeRegionalCup(league, "AdvanceLeagueSponsors", date);
            var entry = Bonus(league);
            Require(entry != null && !(bool)ReadRegionalCup(entry, "paid") &&
                (long)ReadRegionalCup(entry, "dayTicks") == date.Ticks &&
                (bool)ReadRegionalCup(league, "HasPendingSponsorPayment") &&
                RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "Pending", date)).Length == 1 &&
                league.Balance == before, "Reopening and processing the same day must preserve one unpaid bonus.");

            var (regular, _) = Reload(league, date);
            Require((bool)InvokeRegionalCup(ReadRegionalCup(regular, "LeagueSponsors"), "TryClaim", entry, date) &&
                !(bool)ReadRegionalCup(regular, "HasPendingSponsorPayment"), "Collecting 904 clears its calendar gate.");
            (regular, _) = Reload(regular, date);
            InvokeRegionalCup(regular, "AdvanceLeagueSponsors", date);
            Require(regular.Balance == before + bonus && !(bool)ReadRegionalCup(regular, "HasPendingSponsorPayment"),
                "Reload on the match day cannot issue another bonus.");

            // Delayed 904s can coexist with 903 in older saves. The standard calendar waits for 904 first.
            DateTime delivery = date.AddDays(2);
            InvokeRegionalCup(league, "AdvancePromotionThrough", delivery);
            InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery);
            var data = ReadRegionalCup(ReadTeamSeasonMail(league, delivery).Single(), "Data");
            long prize = (long)ReadRegionalCup(data, "prize");
            Require((int)ReadRegionalCup(data, "season") == season && (bool)ReadRegionalCup(data, "promoted"),
                "The team report must refer to the same promoted season.");
            if (samples != null)
            {
                var later = delivery.AddDays(1);
                InvokeRegionalCup(regular, "AdvancePromotionThrough", delivery);
                InvokeRegionalCup(regular, "AdvanceLeagueResultMail", delivery);
                InvokeRegionalCup(regular, "AdvanceLeagueResultMail", later);
                WriteSponsorSample(samples, regular, "FpsPrizeFromBusiness", later);
                WriteSponsorSample(samples, league, "FpsBonusFromMail", delivery);
                return;
            }
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var canvas = new GameObject("FPS season receipts", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                VerifyTeamPrizeFromBusiness(regular, date, delivery, prize, language, league, bonus);
                var mail = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
                mail.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRegionalCup(mail, "Awake");
                Button Find(string name) => mail.GetComponentsInChildren<Button>().Single(b => b.name == name);
                var filter = (Dropdown)ReadRegionalCup(mail, "category");
                foreach (bool english in new[] { false, true })
                {
                    PlayerPrefs.SetInt(language, english ? 1 : 0);
                    mail.Show(league, delivery);
                    filter.value = 4;
                    Require(Find("Return To Team Season").GetComponentInChildren<Text>().text ==
                        (english ? "View unclaimed league prize" : "查看待领联赛奖金"),
                        "Both an unpaid 904 and its receipt should locate the same pending team prize.");
                    Find("Return To Team Season").onClick.Invoke();
                    Require(filter.value == 2 && league.Balance == before + (english ? bonus : 0),
                        "Opening the matching team result cannot collect either manual payment.");
                    var paper = mail.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_ThisSeasonResultTeam");
                    Require(paper.Find("Content/second").GetComponent<Image>().sprite.name == "1-cup2" &&
                        paper.Find("Content/second/clubicon2/logo").GetComponent<Image>().sprite != null &&
                        paper.Find("Items/Team Season Sponsor Bonus/value").GetComponent<Text>().text == PublicityTestMoney(bonus) &&
                        Find("Open Team Season Sponsor").GetComponentInChildren<Text>().text ==
                            (english ? "View sponsor receipt" : "查看待领赞助奖金"), "Use the original podium and the actual payment status.");
                    var stale = Find("Confirm Season Team Prize");
                    Find("Open Team Season Sponsor").onClick.Invoke();
                    stale.onClick.Invoke();
                    var receipt = mail.GetComponentsInChildren<Transform>().Single(t => t.name == "Sponsor Content_Finance");
                    Require(filter.value == 4 && league.Balance == before + (english ? bonus : 0) &&
                        receipt.Find("Items/item/title").GetComponent<Text>().text.Contains(
                            english ? "Season bonus · Promotion" : "赛季成绩奖金 · 晋级") &&
                        Find("Return To Team Season").GetComponentInChildren<Text>().text ==
                            (english ? "Back to team results" : "返回战队赛季结果"), "Navigation cannot collect the team prize.");
                    if (!english)
                    {
                        var claim = Find("Claim Sponsor Mail");
                        claim.onClick.Invoke();
                        claim.onClick.Invoke();
                    }
                    Find("Sponsor Mail Contract Details").onClick.Invoke();
                    Find("Return To Team Season").onClick.Invoke();
                    Require(filter.value == 2 && Find("Confirm Season Team Prize").IsInteractable() &&
                        league.Balance == before + bonus, "A paid sponsor receipt must return to the unpaid team prize.");
                    if (english)
                    {
                        var confirm = Find("Confirm Season Team Prize");
                        confirm.onClick.Invoke();
                        confirm.onClick.Invoke();
                    }
                    (league, _) = Reload(league, delivery);
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas);
            }
            var rows = FinanceRows(FinanceReport(league, league.OpeningDate, delivery));
            Require(league.Balance == before + bonus + prize && (bool)ReadRegionalCup(Bonus(league), "paid") &&
                !(bool)InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "TryClaim", entry, delivery) &&
                rows.Count(row => FinanceKind(row) == "Sponsorship" && (DateTime)ReadRegionalCup(row, "Day") == date &&
                    Amount(row, "amount") == bonus) == 1 &&
                rows.Count(row => FinanceKind(row) == "TournamentPrize" && (DateTime)ReadRegionalCup(row, "Day") == delivery &&
                    Amount(row, "amount") == prize) == 1, "904 uses its notice date and 903 the claim date, each exactly once.");
        }

        private static string TeamPrizeDate(DateTime day) => (string)typeof(LegacyOpeningLeague).Assembly
            .GetType("ESportsClub.Club.LegacyTitleGameSettings").GetMethod("FormatDate", BindingFlags.Static |
                BindingFlags.NonPublic).Invoke(null, new object[] { day, false });

        private static void VerifyTeamPrizeFromBusiness(LegacyOpeningLeague league, DateTime match,
            DateTime delivery, long prize, string language, LegacyOpeningLeague pending, long bonus)
        {
            PlayerPrefs.SetInt(language, 1);
            long balance = league.Balance;
            var canvas = new GameObject("Sponsor to league prize", typeof(Canvas), typeof(GraphicRaycaster));
            const string link = "Open League Payment Team Result";
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                {
                    InvokeRegionalCup(home, "Awake");
                    // The editor does not dispatch Awake on a mailbox instantiated by the home page.
                    var inbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), home.transform, false);
                    InvokeRegionalCup(inbox, "Awake");
                    typeof(LegacyOpeningHomeView).GetField("mailbox", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(home, inbox);
                }
                Button Find(string name) => home.GetComponentsInChildren<Button>().Single(b => b.name == name);
                void OpenBonus(DateTime day, bool automatic = false)
                {
                    InvokeRegionalCup(home, "Show", league, day);
                    // Change the preference after the mandatory inbox has opened, before entering Business.
                    league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.LeagueSeasonResultTeam, automatic);
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
                    ((Button)ReadRegionalCup(nav, "button")).onClick.Invoke();
                    var title = home.GetComponentsInChildren<Button>().Single(b => b.name == "TimePrize");
                    Require(title.isActiveAndEnabled && title.targetGraphic.raycastTarget &&
                        title.transform.Find("Requirement (1)").GetComponent<Text>().raycastTarget,
                        "The original bonus title and amount must both route to this payment.");
                    title.onClick.Invoke();
                }

                OpenBonus(match);
                Require(!home.GetComponentsInChildren<Button>().Any(b => b.name == link),
                    "A paid bonus must not expose an undelivered team result.");
                InvokeRegionalCup(league, "AdvancePromotionThrough", delivery);
                InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery);
                var collected = delivery.AddDays(1);
                InvokeRegionalCup(league, "AdvanceLeagueResultMail", collected);
                (league, _) = Reload(league, collected);
                league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.LeagueSeasonResultTeam, false);
                var (automaticPrize, _) = Reload(league, collected);
                OpenBonus(collected);
                Require(Find(link).GetComponentInChildren<Text>().text == "View unclaimed league prize" &&
                    league.Balance == balance, "A paid sponsor receipt must lead to the independent 903.");
                Find("Previous League Payment").onClick.Invoke();
                Require(!home.GetComponentsInChildren<Button>().Any(b => b.name == link), "Signing is not a season bonus.");
                Find("Next League Payment").onClick.Invoke();
                Find("Open League Payment Ledger").onClick.Invoke();
                var entry = Find("Finance Transaction 0 2");
                Require(entry.GetComponent<Text>().text == "> League performance bonus" &&
                    !home.GetComponentsInChildren<Button>().Any(b => b.name == link),
                    "Locate the posted 904 on the sponsorship ledger without collecting 903.");
                entry.onClick.Invoke();
                const string financeLink = "Open Finance Team Result";
                Find("Finance Contract Payment 0").onClick.Invoke();
                Require(!home.GetComponentsInChildren<Button>().Any(b => b.name == financeLink),
                    "Selecting the signing line must remove the team result action.");
                Find("Finance Contract Payment 1").onClick.Invoke();
                Require(Find(financeLink).GetComponentInChildren<Text>().text == "View unclaimed league prize" &&
                    home.transform.Find("Current Finance/Finance Center/Season Finance/League Finance Receipt/Receipt Paper/" +
                        "Signed Finance Contract/product/icon").GetComponent<Image>().sprite != null,
                    "Select the paid performance bonus and restore the matching team report.");
                Find(financeLink).onClick.Invoke();
                Require(Find("Confirm Season Team Prize").interactable && league.Balance == balance,
                    "The finance link must respect manual confirmation.");
                ((Button)ReadRegionalCup(home.GetComponentInChildren<LegacyOpeningMailbox>(), "close")).onClick.Invoke();
                Require(Find(financeLink).gameObject.activeInHierarchy && league.Balance == balance,
                    "Return to the same payment within the contract.");
                Find("Back To Season Report").onClick.Invoke();
                Find("Open Current Finance").onClick.Invoke();
                Require(home.transform.Find("Current Finance/Finance Center/Current Report").gameObject.activeInHierarchy &&
                    league.Balance == balance, "Current expenses must not consume a pending team prize.");
                Find("Close Finance").onClick.Invoke();
                Require(Find(link).isActiveAndEnabled, "Close the ledger back to the original business payment.");
                Find(link).onClick.Invoke();
                var mail = home.GetComponentInChildren<LegacyOpeningMailbox>();
                Require(((Dropdown)ReadRegionalCup(mail, "category")).value == 2 && league.Balance == balance,
                    "Open the exact team report without collecting it.");
                var button = Find("Confirm Season Team Prize");
                Transform PrizeRow() => home.GetComponentsInChildren<Transform>()
                    .Single(t => t.name == "Content_ThisSeasonResultTeam").Find("Items/item");
                Require(PrizeRow().Find("title").GetComponent<Button>() == null &&
                    PrizeRow().Find("value").GetComponent<Button>() == null,
                    "A pending prize cannot point to a transaction.");
                button.onClick.Invoke();
                button.onClick.Invoke();
                Require(!button.interactable && league.Balance == balance + prize &&
                    mail.GetComponentsInChildren<Text>().Single(t => t.name == "Team Season Claim Status").text ==
                        "League prize paid · " + TeamPrizeDate(collected), "A delayed prize posts on collection exactly once.");
                var prizeLink = PrizeRow().Find("title").GetComponent<Button>();
                Require(prizeLink.isActiveAndEnabled && prizeLink.targetGraphic.raycastTarget &&
                    prizeLink.GetComponent<Text>().text == "League prize · View transaction >" &&
                    PrizeRow().Find("value").GetComponent<Button>().targetGraphic.raycastTarget,
                    "Both original 903 fields must link to the paid prize.");
                prizeLink.onClick.Invoke();
                Require(Find("Finance Transaction 0 2").GetComponent<Text>().text == "> League prize" &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Finance Transaction 0 1").text == "Prize money" &&
                    league.Balance == balance + prize, "Locate the delayed prize without posting another credit.");
                Find("Finance Transaction 0 2").onClick.Invoke();
                Require(PrizeRow().Find("title").GetComponent<Button>() == null &&
                    !Find("Confirm Season Team Prize").interactable, "Finance cannot open another prize ledger.");
                ((Button)ReadRegionalCup(mail, "close")).onClick.Invoke();
                Find("Close Finance").onClick.Invoke();
                Require(PrizeRow().Find("title").GetComponent<Button>().isActiveAndEnabled &&
                    ((Dropdown)ReadRegionalCup(mail, "category")).value == 2 && league.Balance == balance + prize,
                    "Restore the original team report and filter after the nested receipt.");
                ((Button)ReadRegionalCup(mail, "close")).onClick.Invoke();
                Require(Find(link).GetComponentInChildren<Text>().text == "View league prize receipt" &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "League Sponsor Terms").text.Contains("Contract payments"),
                    "Closing the team receipt must resume the same filtered bonus.");
                (league, _) = Reload(league, collected);
                OpenBonus(collected);
                Find(link).onClick.Invoke();
                PrizeRow().Find("value").GetComponent<Button>().onClick.Invoke();
                Require(Find("Finance Transaction 0 2").GetComponent<Text>().text == "> League prize",
                    "The reloaded prize amount must still select the collection-day credit.");
                Find("Close Finance").onClick.Invoke();
                Require(!Find("Confirm Season Team Prize").interactable && league.Balance == balance + prize &&
                    FinanceRows(FinanceReport(league, league.OpeningDate, collected)).Count(row =>
                        FinanceKind(row) == "TournamentPrize" && (DateTime)ReadRegionalCup(row, "Day") == collected &&
                        Amount(row, "amount") == prize) == 1, "Reload restores the receipt, not a second payment.");

                league = automaticPrize;
                OpenBonus(collected, automatic: true);
                Require(Find(link).GetComponentInChildren<Text>().text == "Open & claim league prize" &&
                    league.Balance == balance, "Previewing the contract must not auto-claim the prize.");
                Find("Open League Payment Mail").onClick.Invoke();
                var toTeam = Find("Return To Team Season");
                Require(toTeam.GetComponentInChildren<Text>().text == "Open & claim league prize" && league.Balance == balance,
                    "Opening a paid 904 must disclose the action without claiming 903.");
                Find("Sponsor Mail Contract Details").onClick.Invoke();
                var payments = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Sponsor Content_Finance")
                    .Find("Items");
                payments.GetChild(1).Find("Sponsor Statement Action").GetComponent<Button>().onClick.Invoke();
                Require(Find("Finance Transaction 0 2").GetComponent<Text>().text == "> League performance bonus" &&
                    league.Balance == balance, "Reviewing a posted 904 must not open the automatic 903.");
                Find("Close Finance").onClick.Invoke();
                Require(Find("Sponsor Mail Contract Details").GetComponentInChildren<Text>().text == "Back to mail" &&
                    Find("Return To Team Season").GetComponentInChildren<Text>().text == "Open & claim league prize" &&
                    league.Balance == balance, "Restore the 904 statement and disclose the 903 action.");
                toTeam.onClick.Invoke();
                toTeam.onClick.Invoke();
                Require(!Find("Confirm Season Team Prize").interactable && league.Balance == balance + prize &&
                    PrizeRow().Find("title").GetComponent<Button>().isActiveAndEnabled,
                    "Only entering the matching team report can auto-claim the independent prize once.");
                VerifyPrizeLedgerRoutes(home, pending, delivery, match, bonus, prize, language);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        private static void VerifyPrizeLedgerRoutes(LegacyOpeningHomeView home, LegacyOpeningLeague source,
            DateTime delivery, DateTime match, long bonus, long prize, string language)
        {
            var (league, _) = Reload(source, delivery);
            long before = league.Balance;
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorPromotion, false);
            var result = ReadTeamSeasonMail(league, delivery).Single();
            Require(prize > 0 && (bool)InvokeRegionalCup(ReadRegionalCup(league, "LeagueResultMail"), "TryClaim", result, delivery),
                "Prepare a paid 903 and a hidden, unpaid 904.");
            (league, _) = Reload(league, delivery);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorPromotion, false);
            PlayerPrefs.SetInt(language, 0);
            Button Find(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
            Text Label(string name) => home.GetComponentsInChildren<Text>().Single(text => text.name == name);
            InvokeRegionalCup(home, "Show", league, delivery);
            ((Button)ReadRegionalCup(home, "financeButton")).onClick.Invoke();
            Find("Open Season Finance").onClick.Invoke();
            Find("Finance Income TournamentPrize").onClick.Invoke();
            var row = Find("Finance Transaction 0 2");
            Require(row.isActiveAndEnabled && row.GetComponent<Text>().text == "联赛奖金  >",
                "Only the posted team prize should open its report.");
            row.onClick.Invoke();
            var claim = Find("Team Season Sponsor Status");
            Require(!Find("Confirm Season Team Prize").interactable && claim.IsInteractable() &&
                claim.GetComponentInChildren<Text>().text == "领取赞助奖金" && league.Balance == before + prize,
                "Opening the paid prize must not settle a hidden bonus.");
            claim.onClick.Invoke();
            claim.onClick.Invoke();
            Require(!claim.IsInteractable() && claim.GetComponentInChildren<Text>().text == "赞助奖金已到账" &&
                league.Balance == before + prize + bonus, "Settle the hidden 904 once, independent of 903.");
            ((Button)ReadRegionalCup(home.GetComponentInChildren<LegacyOpeningMailbox>(), "close")).onClick.Invoke();
            Require(Label("Finance Transaction 0 2").text == "> 联赛奖金" &&
                Label("Finance Transaction 0 1").text == "赛事奖金", "Restore the prize filter after settlement.");
            Find("Close Finance").onClick.Invoke();
            (league, _) = Reload(league, delivery);
            var entries = FinanceRows(FinanceReport(league, league.OpeningDate, delivery));
            Require(entries.Count(item => FinanceKind(item) == "TournamentPrize" && Amount(item, "amount") == prize &&
                    (DateTime)ReadRegionalCup(item, "Day") == delivery) == 1 &&
                entries.Count(item => FinanceKind(item) == "Sponsorship" && Amount(item, "amount") == bonus &&
                    (DateTime)ReadRegionalCup(item, "Day") == match) == 1 && league.Balance == before + prize + bonus,
                "Reopening preserves both dates and exactly one entry per prize.");

            // An inbox opened by finance cannot replace that ledger. A direct business visit can.
            InvokeRegionalCup(home, "Show", league, delivery);
            var business = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
            ((Button)ReadRegionalCup(business, "button")).onClick.Invoke();
            Find("TimePrize").onClick.Invoke();
            Find("Open League Payment Team Result").onClick.Invoke();
            var prizeTitle = home.GetComponentsInChildren<Transform>()
                .Single(t => t.name == "Content_ThisSeasonResultTeam").Find("Items/item/title");
            Require(prizeTitle.GetComponent<Text>().text == "联赛奖金 · 查看流水 >",
                "Distinguish the league prize from the hidden sponsor bonus.");
            prizeTitle.GetComponent<Button>().onClick.Invoke();
            Require(Label("Finance Transaction 0 2").text == "> 联赛奖金" && league.Balance == before + prize + bonus,
                "The original 903 title must locate the tournament prize, not the sponsor bonus.");
            Find("Close Finance").onClick.Invoke();
            const string ledger = "Open Team Season Sponsor Ledger";
            Require(Find(ledger).GetComponentInChildren<Text>().text == "已到账 · 查看流水",
                "A paid, hidden 904 must point to its transaction without recreating a notice.");
            Find(ledger).onClick.Invoke();
            Require(Label("Finance Transaction 0 2").text == "> 联赛赞助成绩奖金",
                "The team sponsor row must select 904 rather than the independent tournament prize.");
            Find("Finance Transaction 0 2").onClick.Invoke();
            Find("Open Finance Team Result").onClick.Invoke();
            Require(!home.GetComponentsInChildren<Button>().Any(b => b.name == ledger) &&
                !Find("Team Season Sponsor Status").interactable, "Suppress nested ledger navigation.");
            ((Button)ReadRegionalCup(home.GetComponentInChildren<LegacyOpeningMailbox>(), "close")).onClick.Invoke();
            Find("Close Finance").onClick.Invoke();
            Require(Find(ledger).isActiveAndEnabled && !Find("Confirm Season Team Prize").interactable &&
                league.Balance == before + prize + bonus, "Return through the ledger to the original 903 with both payments settled.");
            ((Button)ReadRegionalCup(home.GetComponentInChildren<LegacyOpeningMailbox>(), "close")).onClick.Invoke();
            Require(Find("Open League Payment Team Result").isActiveAndEnabled, "Closing 903 must resume the business receipt.");
            InvokeRegionalCup(home, "Show", league, delivery);

            // Inspect only the visibility cutoff, without simulating a second season.
            PlayerPrefs.SetInt(language, 1);
            var later = delivery.AddDays(31);
            InvokeRegionalCup(ReadRegionalCup(home, "finance"), "Show", league, Color.white, later);
            Find("Open Season Finance").onClick.Invoke();
            if (delivery.DayOfYear < 182 && later.DayOfYear >= 182)
                Find("Previous Finance Season").onClick.Invoke();
            Find("Finance Income TournamentPrize").onClick.Invoke();
            Find("Finance Transaction 0 2").onClick.Invoke();
            Require(Label("League Receipt Heading").text.StartsWith("League prize receipt") &&
                Label("League Receipt Total").text.Contains(TeamPrizeDate(delivery)) && ReadTeamSeasonMail(league, later).Length == 0,
                "An archived financial receipt must not resurrect the expired team mail.");
            var podium = home.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Archived Season Podium");
            Require(podium.childCount == 3 && podium.Find("first").GetComponent<Image>().sprite != null &&
                podium.Find("third/prize3").GetComponent<Text>().text.Length > 0,
                "Restore the three original 903 trophies and prizes in the archive.");
            Find("Review Archived Season Sponsor").onClick.Invoke();
            Require(!podium.gameObject.activeInHierarchy && Label("League Receipt Payments").text.Contains(TeamPrizeDate(match)) &&
                league.Balance == before + prize + bonus, "Archived 903 must still locate the matching 904.");
            Find("Close Finance").onClick.Invoke();
        }

        private static void VerifySponsorReceiptCollection(Transform parent, LegacyOpeningLeague source,
            DateTime july, DateTime collection, DateTime close, long bonus, long renewal, bool english)
        {
            var (league, _) = Reload(source, july);
            long balance = league.Balance;
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFinanceView", true);
            var view = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") }, null);
            InvokeRegionalCup(view, "Show", league, Color.white, collection);
            Button Find(string name) => parent.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);
            void Click(string name)
            {
                var button = Find(name);
                Require(button != null && button.IsInteractable(), $"Missing receipt control {name}.");
                button.onClick.Invoke();
            }
            const string next = "Next Finance Sponsor Payment";
            const string claim = "Claim Finance Sponsor Payment";
            Click("Open Season Finance");
            Click("Previous Finance Season");
            Click("Finance Income Sponsorship");
            Click("Finance Transaction 0 2");
            Require(Find(claim) == null && Find(next).GetComponentInChildren<Text>().text ==
                (english ? "Next unclaimed" : "下一笔待领"), "The signing receipt must not collect on open.");
            var promotionRow = Find("Finance Contract Payment 1");
            Require(promotionRow.transform.Find("value").GetComponent<Text>().text == PublicityTestMoney(bonus) &&
                promotionRow.transform.Find("title").GetComponent<Text>().text.Contains(english ? "Unclaimed" : "待领取"),
                "Bind the original finance amount to the actual unpaid performance bonus.");
            promotionRow.onClick.Invoke();
            Require(Find(claim).GetComponentInChildren<Text>().text.Contains(PublicityTestMoney(bonus)) &&
                league.Balance == balance, "Selecting the bonus amount is not a claim.");
            Click("Finance Contract Payment 0");
            Click(next);
            Click(next);
            var button = Find(claim);
            Require(button.GetComponentInChildren<Text>().text.Contains(english ? "Claim payment" : "领取此款") &&
                league.Balance == balance, "Browsing pending payments must not settle either one.");
            Click(claim);
            button.onClick.Invoke();
            Require(league.Balance == balance + renewal && Find(claim) == null,
                "A double click on the renewal must leave the earlier bonus untouched.");
            string dates = parent.GetComponentsInChildren<Text>().Single(t => t.name == "League Receipt Payments").text;
            Require(dates.Contains(TeamPrizeDate(july)) && dates.Contains(TeamPrizeDate(collection)),
                "The renewal shows both notification and actual posting dates.");
            Click(next);
            Click(claim);
            Require(Find(next) == null && Find(claim) == null && league.Balance == balance + renewal + bonus,
                "No claim actions should remain after collecting both payments.");
            Click("Back To Season Report");
            Require(parent.GetComponentsInChildren<Text>().Single(t => t.name == "Finance Season Period").text
                .Contains(english ? "Spring" : "春季"), "Keep the original split after a delayed collection.");
            Click("Close Finance");
            (league, _) = Reload(league, collection);
            InvokeRegionalCup(league, "AdvanceLeagueSponsors", collection);
            bool PostedOnce(DateTime start, DateTime posted, long value) =>
                FinanceRows(FinanceReport(league, start, collection)).Count(row => FinanceKind(row) == "Sponsorship" &&
                    (DateTime)ReadRegionalCup(row, "Day") == posted && Amount(row, "amount") == value) == 1;
            Require(PostedOnce(league.OpeningDate, close, bonus) && PostedOnce(july, collection, renewal) &&
                league.Balance == balance + renewal + bonus &&
                !(bool)ReadRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "HasPendingPayment"),
                "Reload must preserve the 904 result date, 905 collection date and cleared mail gate.");
        }

        private static void VerifySponsorStatementActions(Transform parent, LegacyOpeningLeague source, DateTime july,
            DateTime collection, DateTime close, long bonus, long renewal, bool english)
        {
            var (league, _) = Reload(source, july);
            long balance = league.Balance;
            var bonusType = LegacyOpeningSettings.EmailType.LeagueSponsorPromotion;
            var renewalType = LegacyOpeningSettings.EmailType.LeagueSponsorNextSeason;
            // Cover a legacy blocked 904 as well as the normal, visible manual notices.
            league.Settings.SetEmailEnabled(bonusType, !english);
            league.Settings.SetEmailAutoConfirmed(bonusType, english);
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), parent, false);
            try
            {
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                {
                    InvokeRegionalCup(home, "Awake");
                    var inbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), home.transform, false);
                    InvokeRegionalCup(inbox, "Awake");
                    typeof(LegacyOpeningHomeView).GetField("mailbox", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(home, inbox);
                }
                InvokeRegionalCup(home, "Show", league, collection);
                InvokeRegionalCup(home, "OpenEmail");
                var mail = home.GetComponentInChildren<LegacyOpeningMailbox>();
                var filter = (Dropdown)ReadRegionalCup(mail, "category");
                filter.value = 4;
                string subject = english ? "League sponsorship receipt" : "联赛续季赞助款";
                InvokeRegionalCup(mail.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(group =>
                    group.name == "League Sponsor Mail Row" && (string)ReadRegionalCup(group, "Subject") == subject), "Open");
                Button Find(string name) => home.GetComponentsInChildren<Button>().Single(b => b.name == name);
                Transform Paper() => mail.GetComponentsInChildren<Transform>().Single(t => t.name == "Sponsor Content_Finance");
                Transform Row(int index) => Paper().Find("Items").GetChild(index);
                Button ActionAt(int index) => Row(index).Find("Sponsor Statement Action").GetComponent<Button>();
                string Info() => Paper().Find("information").GetComponent<Text>().text;
                string Caption(Button b) => b.GetComponentInChildren<Text>().text;
                const string details = "Sponsor Mail Contract Details", confirm = "Claim Statement Payment";
                Find(details).onClick.Invoke();
                Require(Caption(ActionAt(1)) == (english ? "Review payment" : "核对待领款") &&
                    (!english || Row(1).Find("title").GetComponent<Button>()?.enabled != true),
                    "A blocked 904 has no notice link but still allows an explicit contract claim.");
                ActionAt(1).onClick.Invoke();
                var submit = Find(confirm);
                Require(Info().Contains(TeamPrizeDate(close)) && Caption(submit).Contains(PublicityTestMoney(bonus)) &&
                    Caption(ActionAt(1)) == (english ? "Cancel" : "取消") && league.Balance == balance,
                    "Review must disclose the exact 904 amount and original result date.");
                ActionAt(1).onClick.Invoke();
                submit.onClick.Invoke();
                Require(!submit.gameObject.activeSelf && league.Balance == balance, "A canceled selection cannot collect.");
                ActionAt(2).onClick.Invoke();
                league.Settings.SetEmailAutoConfirmed(renewalType, true);
                submit.onClick.Invoke();
                Require(!ActionAt(2).gameObject.activeSelf && !submit.gameObject.activeSelf && league.Balance == balance,
                    "An automatic notice cannot retain a manual claim after a settings change.");
                league.Settings.SetEmailAutoConfirmed(renewalType, false);
                Find(details).onClick.Invoke();
                Find(details).onClick.Invoke();
                ActionAt(1).onClick.Invoke();
                ActionAt(2).onClick.Invoke();
                Require(Caption(submit).Contains(PublicityTestMoney(renewal)) && Info().Contains(TeamPrizeDate(collection)) &&
                    Caption(ActionAt(1)) != (english ? "Cancel" : "取消"), "Switching rows must replace the pending claim.");
                submit.onClick.Invoke();
                submit.onClick.Invoke();
                Require(league.Balance == balance + renewal && !submit.gameObject.activeSelf &&
                    Caption(ActionAt(2)) == (english ? "View transaction" : "查看流水") &&
                    (bool)ReadRegionalCup(league, "HasPendingSponsorPayment") == !english,
                    "Collect only 905 and leave the gate dependent on the remaining 904 visibility.");

                void CheckLedger(int index, string title, long expected)
                {
                    ActionAt(index).onClick.Invoke();
                    Require(!mail.gameObject.activeSelf && home.GetComponentsInChildren<Text>().Count(text =>
                        text.name.StartsWith("Finance Transaction ") && text.text == "> " + title) == 1,
                        "Highlight the selected contract payment in its posting season.");
                    Find("Close Finance").onClick.Invoke();
                    Require(filter.value == 4 && Row(english ? 0 : 2).Find("title").GetComponent<Text>().text.StartsWith("> ") &&
                        league.Balance == expected, "Restore the statement and its source row without another claim.");
                }

                ActionAt(1).onClick.Invoke();
                CheckLedger(2, english ? "New season payment" : "联赛赞助续季款", balance + renewal);
                submit.onClick.Invoke();
                Require(!submit.gameObject.activeSelf && league.Balance == balance + renewal,
                    "Returning from the ledger must discard a draft confirmation.");
                ActionAt(1).onClick.Invoke();
                submit.onClick.Invoke();
                submit.onClick.Invoke();
                CheckLedger(1, english ? "League performance bonus" : "联赛赞助成绩奖金", balance + renewal + bonus);
                Find(details).onClick.Invoke();
                Require(!home.GetComponentsInChildren<Button>().Any(b => b.name == "Claim Sponsor Mail") &&
                    !(bool)ReadRegionalCup(league, "HasPendingSponsorPayment"), "Restore a settled receipt with no stale claim.");
                (league, _) = Reload(league, collection);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", collection);
                // 904 is posted to the spring result date, 905 to the actual summer collection date.
                var rows = FinanceRows(FinanceReport(league, league.OpeningDate, collection))
                    .Concat(FinanceRows(FinanceReport(league, july, collection)))
                    .Where(row => FinanceKind(row) == "Sponsorship").ToArray();
                bool Once(DateTime day, long amount) => rows.Count(row => (DateTime)ReadRegionalCup(row, "Day") == day &&
                    Amount(row, "amount") == amount) == 1;
                Require(Once(close, bonus) && Once(collection, renewal) && league.Balance == balance + bonus + renewal &&
                    !RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueSponsors"), "Pending", collection)).Any(),
                    "Reload must preserve both posting dates, one deposit each, and no outstanding payment.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static object SponsorOverview(Transform parent, Font font, Action changed)
        {
            Action idle = () => { };
            Action<bool> open = _ => { };
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningBusinessView", true);
            var panel = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, font, changed, idle, open }, null);
            InvokeRegionalCup(panel, "BindBusinessTabs", font, idle, idle);
            return panel;
        }

        private static void VerifySeasonPaymentSchedule()
        {
            // A March signing keeps a real two-season offer eligible in July and the following January.
            var (league, offer, _) = TwoSeasonSponsorClub(false);
            var start = new DateTime(league.OpeningDate.Year, 3, 1);
            var summer = league.NextSeasonStartDate;
            var winter = league.WinterSeasonStartDate;
            var collection = winter.AddDays(1);
            object Sponsors() => ReadRegionalCup(league, "LeagueSponsors");
            long amount = (long)InvokeRegionalCup(Sponsors(), "RenewalAmount", offer);
            Require((bool)InvokeRegionalCup(Sponsors(), "TrySign", (int)ReadRegionalCup(offer, "Key"), start),
                "Sign the existing offer with two remaining transfer windows.");
            // Legacy settings can leave multiple unpaid notices of equal value on one contract.
            var type = LegacyOpeningSettings.EmailType.LeagueSponsorNextSeason;
            league.Settings.SetEmailEnabled(type, false);
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var canvas = new GameObject("Season payments QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                {
                    InvokeRegionalCup(home, "Awake");
                    var inbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), home.transform, false);
                    InvokeRegionalCup(inbox, "Awake");
                    typeof(LegacyOpeningHomeView).GetField("mailbox", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(home, inbox);
                }
                Button Find(string name) => home.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);
                Button Row(int index) => Find("League Season Payment " + index);
                string Title(int index) => ((Text)Row(index).targetGraphic).text;
                const string claim = "Claim League Sponsor Payment", ledger = "Open League Payment Ledger";
                void Open(DateTime date, string label)
                {
                    InvokeRegionalCup(home, "Show", league, date);
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
                    ((Button)ReadRegionalCup(nav, "button")).onClick.Invoke();
                    var shortcut = Find("Review League Season Payments");
                    Require(shortcut != null && shortcut.GetComponentInChildren<Text>().text == label,
                        "Only this contract's unpaid renewals belong on the overview shortcut.");
                    shortcut.onClick.Invoke();
                    Require(home.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Sign League Sponsor ")) == 1 &&
                        Find("Confirm League Sponsor") == null, "Keep only the signed card on the payment schedule.");
                }

                PlayerPrefs.SetInt(language, 0);
                long balance = league.Balance;
                Open(start, "续季款明细");
                Row(0).onClick.Invoke();
                Require(Title(0) == "预计发放 " + TeamPrizeDate(summer) && Title(1) == "预计发放 " + TeamPrizeDate(winter) &&
                    !Row(0).isActiveAndEnabled && !Row(1).targetGraphic.raycastTarget && Find(claim) == null &&
                    Find(ledger) == null && Find("Open League Payment Mail") == null && league.Balance == balance &&
                    RegionalCupItems(InvokeRegionalCup(Sponsors(), "PaymentsOn", start)).Length == 1,
                    "Projected dates must never create payments, receipts or claim actions.");
                Find("Review League Payment Contract").onClick.Invoke();
                Require(Find(ledger) != null && Find("League Contract Season Payments") != null,
                    "A forecast-only contract must return to its signing receipt.");
                Find("Close League Sponsors").onClick.Invoke();
                SettleControlledSeason(league, league.RegularFixtures, 1);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", summer);
                (league, _) = Reload(league, summer);
                Open(summer, "续季款 · 待领 1 笔");
                Require(Title(0).Contains("待领取") && Row(0).transform.Find("Current").gameObject.activeInHierarchy &&
                    Title(1).Contains("预计发放") && !Find("Open League Payment Mail").IsInteractable() &&
                    Find(claim).IsInteractable(), "A hidden notice remains collectible alongside a read-only forecast.");
                Find("Close League Sponsors").onClick.Invoke();
                SettleControlledSeason(league, league.GetNextSeasonFixtures(summer), 12);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", winter);
                (league, _) = Reload(league, collection);
                PlayerPrefs.SetInt(language, 1);
                balance = league.Balance;
                Open(collection, "Season payments · 2 unclaimed");
                Row(1).onClick.Invoke();
                Require(Title(1).StartsWith("> Issued " + TeamPrizeDate(winter)) &&
                    Title(1).Contains(TeamPrizeDate(collection)) && Row(1).transform.Find("value").GetComponent<Text>().text ==
                        PublicityTestMoney(amount) && league.Balance == balance, "Select the later installment without depositing it.");
                var collect = Find(claim);
                collect.onClick.Invoke();
                collect.onClick.Invoke();
                Require(Title(1).Contains("Posted " + TeamPrizeDate(collection)) && Title(0).Contains("Unclaimed") &&
                    league.Balance == balance + amount && Find(claim) == null, "Collect only the selected 905 once.");
                Find("Open Cup Sponsors").onClick.Invoke();
                Find("Review League Season Payments").onClick.Invoke();
                Require(Title(0).StartsWith("> Issued ") && Find(claim) != null && league.Balance == balance + amount,
                    "Reopening the overview shortcut must jump to the remaining unpaid installment.");
                Row(1).onClick.Invoke();
                Find("Next Unclaimed League Payment").onClick.Invoke();
                Find(claim).onClick.Invoke();
                Find("Close League Sponsors").onClick.Invoke();
                (league, _) = Reload(league, collection);
                InvokeRegionalCup(league, "AdvanceLeagueSponsors", collection);
                Require(league.Balance == balance + 2 * amount &&
                    FinanceRows(FinanceReport(league, winter, collection)).Count(row => FinanceKind(row) == "Sponsorship" &&
                        (DateTime)ReadRegionalCup(row, "Day") == collection && Amount(row, "amount") == amount) == 2,
                    "Reload exactly two equal same-day deposits.");
                Open(collection, "Season payments");
                foreach (int index in new[] { 0, 1 })
                {
                    Row(index).onClick.Invoke();
                    Find(ledger).onClick.Invoke();
                    home.GetComponentsInChildren<Button>().Single(b => b.name.StartsWith("Finance Transaction ") &&
                        b.GetComponent<Text>()?.text == "> New season payment").onClick.Invoke();
                    string details = home.GetComponentsInChildren<Text>().Single(t => t.name == "League Receipt Payments").text;
                    Require(details.Contains(TeamPrizeDate(index == 0 ? summer : winter)) && details.Contains(TeamPrizeDate(collection)),
                        "Resolve equal ledger lines to distinct issue dates.");
                    Find("Back To Season Report").onClick.Invoke();
                    Find("Close Finance").onClick.Invoke();
                    Require(Title(index).StartsWith("> Issued ") && Find(claim) == null && league.Balance == balance + 2 * amount,
                        "Return from the ledger to the same paid installment.");
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas);
            }
        }

        private static void VerifyLeagueOfferMail()
        {
            const string language = "ESC2027.Language", compare = "Compare League Offers In Mail";
            const string locate = "Locate League Mail Offer", details = "Sponsor Mail Contract Details";
            const LegacyOpeningSettings.EmailType mailType = LegacyOpeningSettings.EmailType.LeagueSponsorGet;
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var canvas = new GameObject("Offer mail QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                {
                    InvokeRegionalCup(home, "Awake");
                    var inbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), home.transform, false);
                    InvokeRegionalCup(inbox, "Awake");
                    typeof(LegacyOpeningHomeView).GetField("mailbox", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(home, inbox);
                }
                Button Find(string name) => home.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);
                void CloseMail() => ((Button)ReadRegionalCup(home.GetComponentInChildren<LegacyOpeningMailbox>(), "close")).onClick.Invoke();
                foreach (bool english in new[] { false, true })
                {
                    PlayerPrefs.SetInt(language, english ? 1 : 0);
                    var league = CreateLeague();
                    var day = league.OpeningDate.AddDays(1);
                    ((int[])ReadRegionalCup(ReadRegionalCup(league, "Publicity"), "opening"))[0] = 100;
                    long before = league.Balance;
                    InvokeRegionalCup(home, "Show", league, day);
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
                    void OpenOffers()
                    {
                        ((Button)ReadRegionalCup(nav, "button")).onClick.Invoke();
                        Find("Open League Sponsors").onClick.Invoke();
                    }
                    OpenOffers();
                    Require(Find(compare) == null, "Blocked offer mail must not appear as a comparison route.");
                    Find("Close League Sponsors").onClick.Invoke();
                    league.Settings.SetEmailEnabled(mailType, true);
                    league.Settings.SetEmailAutoConfirmed(mailType, true);
                    OpenOffers();
                    Require(Find(compare) == null && league.Balance == before, "Never auto-sign through a comparison.");
                    Find("Close League Sponsors").onClick.Invoke();
                    league.Settings.SetEmailAutoConfirmed(mailType, false);
                    OpenOffers();
                    var sponsors = ReadRegionalCup(league, "LeagueSponsors");
                    var offers = RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", day));
                    Require(offers.Length == 6 && Find(compare).GetComponentInChildren<Text>().text ==
                        (english ? "Compare in mail" : "在原信比较"), "Offer a localized route to the original two rows.");
                    Find("More League Offers").onClick.Invoke();
                    Find("Sign League Sponsor 5").onClick.Invoke();
                    var draft = Find("Confirm League Sponsor");
                    Find(compare).onClick.Invoke();
                    draft.onClick.Invoke();
                    Require(Find("Sign Sponsor Mail Offer 5").transform.Find("select").gameObject.activeInHierarchy &&
                        Find("Sign Sponsor Mail Offer 0") != null && league.Balance == before,
                        "Open both rows on the selected brand without accepting a hidden confirmation.");
                    var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                    var filter = (Dropdown)ReadRegionalCup(mailbox, "category");
                    var scroll = (ScrollRect)ReadRegionalCup(mailbox, "sponsorScroll");
                    bool OnRow(int index) => Find("Sign Sponsor Mail Offer " + index)
                        .transform.Find("select").gameObject.activeInHierarchy &&
                        (scroll.content.rect.height <= scroll.viewport.rect.height ||
                            Mathf.Abs(scroll.verticalNormalizedPosition - (index < 3 ? 1f : 0f)) < .01f);
                    Require(Find(locate).GetComponentInChildren<Text>().text ==
                        (english ? "Find selection" : "定位所选报价"), "Localize the manual offer locator.");
                    scroll.verticalNormalizedPosition = 1;
                    Find(locate).onClick.Invoke();
                    Require(OnRow(5) && league.Balance == before, "Reveal the second row without signing.");
                    filter.value = 1;
                    Require(Find(locate) == null, "Other mail must hide the offer locator.");
                    filter.value = 4;
                    Require(OnRow(5) && !Find("Sign Sponsor Mail Offer 0").transform.Find("select").gameObject.activeSelf,
                        "Reopening the offer through the Sponsor filter must not silently select the first brand.");
                    Find("Sign Sponsor Mail Offer 1").onClick.Invoke();
                    Find(locate).onClick.Invoke();
                    Require(OnRow(1), "Follow the revised choice back to the first row.");
                    filter.value = 1;
                    CloseMail();
                    Require(Find("Sign League Sponsor 1").transform.Find("select").gameObject.activeInHierarchy &&
                        draft.IsInteractable() && league.Balance == before &&
                        RegionalCupItems(InvokeRegionalCup(sponsors, "PaymentsOn", day)).Length == 0,
                        "Closing without a signature must restore the revised draft even before the first payment.");
                    Find(compare).onClick.Invoke();
                    Require(Find("Sign Sponsor Mail Offer 1").transform.Find("select").gameObject.activeInHierarchy,
                        "Reopening the read notice must preserve the selected offer.");
                    Find("Sign Sponsor Mail Offer 5").onClick.Invoke();
                    filter.value = 1;
                    filter.value = 4;
                    Require(OnRow(5) && league.Balance == before, "Keep the final manual choice before confirmation.");
                    long amount = (long)InvokeRegionalCup(sponsors, "SigningAmount", offers[5]);
                    var confirm = Find("Confirm League Sponsor Mail");
                    confirm.onClick.Invoke();
                    confirm.onClick.Invoke();
                    Require(Find(locate).GetComponentInChildren<Text>().text ==
                        (english ? "Find signed offer" : "定位已签报价") && !confirm.IsInteractable(),
                        "The receipt must offer navigation only, never another signature.");
                    Find(details).onClick.Invoke();
                    Require(Find(locate) == null, "Contract payments must hide the card locator.");
                    Find(details).onClick.Invoke();
                    scroll.verticalNormalizedPosition = 1;
                    Find(locate).onClick.Invoke();
                    Require(OnRow(5) && Find("Sign Sponsor Mail Offer 5").transform.Find("select")
                        .GetChild(0).gameObject.activeInHierarchy && league.Balance == before + amount,
                        "Return from the statement to the signed row without a second deposit.");
                    CloseMail();
                    draft.onClick.Invoke();
                    Require(Find(compare) == null && Find("Confirm League Sponsor") == null &&
                        Find("Sign League Sponsor 5").transform.Find("select").GetChild(0).gameObject.activeInHierarchy &&
                        Find("Open League Payment Ledger") != null && league.Balance == before + amount,
                        "Return to the stamped second row and its signing receipt once.");
                    Find("Close League Sponsors").onClick.Invoke();
                    var (restored, _) = Reload(league, day);
                    var receipt = RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(restored, "LeagueSponsors"), "PaymentsOn", day)).Single();
                    Require((int)ReadRegionalCup(receipt, "contract") == (int)ReadRegionalCup(offers[5], "Key") &&
                        restored.Balance == before + amount && FinanceRows(FinanceReport(restored, restored.OpeningDate, day))
                            .Count(row => FinanceKind(row) == "Sponsorship" && Amount(row, "amount") == amount) == 1,
                        "Reload exactly the confirmed offer and a single signing deposit.");
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas);
            }
        }

        private static void VerifyLeaguePaymentMail()
        {
            var (league, offer, _) = TwoSeasonSponsorClub(false);
            object Sponsors() => ReadRegionalCup(league, "LeagueSponsors");
            bool Required() => (bool)ReadRegionalCup(Sponsors(), "HasPendingPayment");
            var start = league.OpeningDate;
            long signing = (long)InvokeRegionalCup(Sponsors(), "SigningAmount", offer);
            long bonus = (int)ReadRegionalCup(offer, "PromotionBonus");
            long renewal = (long)InvokeRegionalCup(Sponsors(), "RenewalAmount", offer);
            Require((bool)InvokeRegionalCup(Sponsors(), "TrySign", (int)ReadRegionalCup(offer, "Key"), start.AddDays(1)),
                "Keep the original offer date distinct from the signing date.");
            SettleControlledSeason(league, league.RegularFixtures, 1);
            var close = league.RegularSeasonEndDate;
            var july = league.NextSeasonStartDate;
            InvokeRegionalCup(league, "AdvanceLeagueSponsors", close);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorPromotion, false);
            Require(!Required(), "A hidden payment must remain available in Business without blocking the calendar.");
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorPromotion, true);
            Require(Required() && (bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                "A visible 904 must stop the calendar.");
            // Reopen a career with both entries outstanding, as was possible before the mail gate.
            (league, _) = Reload(league, july);
            InvokeRegionalCup(league, "AdvanceLeagueSponsors", july);
            (league, _) = Reload(league, july);
            long balance = league.Balance;
            var collection = july.AddDays(1);
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var canvas = new GameObject("Sponsor receipt QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var overview = SponsorOverview(canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    () => throw new InvalidOperationException("Viewing pending payments must not settle them."));
                void CheckShortcut(string expected)
                {
                    long before = league.Balance;
                    InvokeRegionalCup(overview, "Show", league, collection, null);
                    var shortcut = (Button)ReadRegionalCup(overview, "pendingPayment");
                    Require(shortcut.gameObject.activeInHierarchy == (expected != null) &&
                        (expected == null || shortcut.GetComponentInChildren<Text>().text == expected) &&
                        league.Balance == before, "The overview must reflect all unclaimed payments, including hidden mail.");
                    InvokeRegionalCup(overview, "Close");
                }
                foreach (bool english in new[] { false, true })
                {
                    PlayerPrefs.SetInt(language, english ? 1 : 0);
                    CheckShortcut(english ? "View unclaimed payments (2)" : "查看待领款 · 共 2 笔");
                    VerifySponsorReceiptCollection(canvas.transform, league, july, collection, close, bonus, renewal, english);
                    VerifySponsorStatementActions(canvas.transform, league, july, collection, close, bonus, renewal, english);
                }
                PlayerPrefs.SetInt(language, 0);
                var mail = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
                mail.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRegionalCup(mail, "Awake");
                void OpenRenewal(string title)
                {
                    mail.Show(league, collection);
                    ((Dropdown)ReadRegionalCup(mail, "category")).value = 4;
                    InvokeRegionalCup(mail.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(group =>
                        group.name == "League Sponsor Mail Row" && (string)ReadRegionalCup(group, "Subject") == title), "Open");
                }
                Button ActionNamed(string name) => mail.GetComponentsInChildren<Button>().Single(button => button.name == name);
                Transform Paper() => mail.GetComponentsInChildren<Transform>().Single(t => t.name == "Sponsor Content_Finance");
                string Label(string path) => Paper().Find(path).GetComponent<Text>().text;
                OpenRenewal("联赛赞助签约回执");
                var signedDetails = ActionNamed("Sponsor Mail Contract Details");
                signedDetails.onClick.Invoke();
                Require(Label("Items/item/title").StartsWith("> ") &&
                    Label("Items/item/value") == PublicityTestMoney(signing) &&
                    Label("information").Contains(PublicityTestMoney(bonus + renewal)) &&
                    league.Balance == balance && Required(), "Use the signing day even when the offer arrived earlier.");
                var renewalRow = Paper().Find("Items").GetChild(2).Find("title").GetComponent<Button>();
                Require(renewalRow.enabled, "The signed offer must lead to its outstanding renewal.");
                renewalRow.onClick.Invoke();
                Require(ActionNamed("Claim Sponsor Mail").IsInteractable() &&
                    Label("Items/item/value") == PublicityTestMoney(renewal), "Only the renewal should be collectible.");
                signedDetails.onClick.Invoke();
                Require(Label("Items/item/title").StartsWith("> ") && league.Balance == balance &&
                    signedDetails.GetComponentInChildren<Text>().text == "返回签约信", "Back must restore the signing row.");
                signedDetails.onClick.Invoke();
                Require(!ActionNamed("Confirm League Sponsor Mail").IsInteractable(),
                    "The signed offer must stay locked after leaving its statement.");
                OpenRenewal("联赛续季赞助款");
                Require(Required() && Label("information").Contains("待领取") &&
                    Label("Items/item/value") == PublicityTestMoney(renewal) && league.Balance == balance,
                    "Reading the 905 should show the renewal without collecting it.");
                var manualClaim = ActionNamed("Claim Sponsor Mail");
                var details = ActionNamed("Sponsor Mail Contract Details");
                var nextPayment = ActionNamed("Next Unclaimed Sponsor Mail");
                Require(details.GetComponentInChildren<Text>().text == "本合同明细" &&
                    details.transform.position != manualClaim.transform.position &&
                    details.transform.position != nextPayment.transform.position,
                    "Manual review, collection and navigation need separate controls.");
                details.onClick.Invoke();
                manualClaim.onClick.Invoke();
                Require(Label("title/Text") == "本合同明细" && !manualClaim.gameObject.activeInHierarchy &&
                    Label("information").Contains(PublicityTestMoney(bonus + renewal)) &&
                    league.Balance == balance && Required(), "Reviewing both pending payments must not collect either.");
                nextPayment.onClick.Invoke();
                Require(Label("Items/item/value") == PublicityTestMoney(bonus) &&
                    details.GetComponentInChildren<Text>().text == "返回明细" && manualClaim.gameObject.activeInHierarchy,
                    "The next bonus must offer both collection and a way back.");
                details.onClick.Invoke();
                Require(Paper().Find("Items").GetChild(2).Find("title").GetComponent<Text>().text.StartsWith("> ") &&
                    league.Balance == balance && Required(), "Back must keep the renewal selected and both payments outstanding.");
                details.onClick.Invoke();
                Require(Label("information").Contains("待领取") && manualClaim.gameObject.activeInHierarchy,
                    "Leaving the statement restores manual collection.");
                (league, _) = Reload(league, collection);
                PlayerPrefs.SetInt(language, 1);
                OpenRenewal("New season sponsorship payment");
                Require(Required() && Label("title/Text") == "Finance report" &&
                    Label("Items/item/title").Contains("New season payment"), "Read but unpaid must persist in English.");
                ActionNamed("Next Unclaimed Sponsor Mail").onClick.Invoke();
                Require(Label("Items/item/title").Contains("Season bonus") &&
                    Label("Items/item/value") == PublicityTestMoney(bonus) && league.Balance == balance,
                    "Next unclaimed must select the older bonus without a deposit.");
                var claim = ActionNamed("Claim Sponsor Mail");
                claim.onClick.Invoke();
                claim.onClick.Invoke();
                Require(Required() && league.Balance == balance + bonus, "Only the selected bonus may settle.");
                ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                Button RenewalLink() => Paper().Find("Items").GetChild(2).Find("title").GetComponent<Button>();
                void RefreshStatement()
                {
                    ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                    ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                }
                Button SigningLink() => Paper().Find("Items/item/title").GetComponent<Button>();
                var signingType = LegacyOpeningSettings.EmailType.LeagueSponsorGet;
                var signingLink = SigningLink();
                Require(signingLink.enabled && signingLink.GetComponent<Text>().text.Contains("View receipt"),
                    "The signing payment must find the offer issued before signing.");
                league.Settings.SetEmailEnabled(signingType, false);
                signingLink.onClick.Invoke();
                Require(Paper().gameObject.activeInHierarchy && Required(), "A stale receipt link must recheck mail settings.");
                RefreshStatement();
                Require(!SigningLink().enabled && !SigningLink().targetGraphic.raycastTarget,
                    "A hidden signing receipt must leave a plain paid row.");
                league.Settings.SetEmailEnabled(signingType, true);
                RefreshStatement();
                SigningLink().onClick.Invoke();
                var signedCard = mail.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_LeagueSponsorGet");
                Require(signedCard.Find("description").GetComponent<Text>().text.Contains(PublicityTestMoney(signing)) &&
                    !mail.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm League Sponsor Mail") &&
                    league.Balance == balance + bonus && Required(), "Read the original signed offer without signing or collecting.");
                ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                Require(Paper().Find("Items").GetChild(1).Find("title").GetComponent<Text>().text.StartsWith("> ") &&
                    RenewalLink().enabled, "Return to the original bonus and preserve the unpaid renewal.");
                var type = LegacyOpeningSettings.EmailType.LeagueSponsorNextSeason;
                league.Settings.SetEmailEnabled(type, false);
                CheckShortcut("View 1 unclaimed payment");
                RefreshStatement();
                Require(!RenewalLink().enabled && league.Balance == balance + bonus,
                    "A disabled notice must not leave a clickable row behind.");
                league.Settings.SetEmailEnabled(type, true);
                league.Settings.SetEmailAutoConfirmed(type, true);
                RefreshStatement();
                Require(RenewalLink().GetComponent<Text>().text.Contains("Open & claim") &&
                    ActionNamed("Next Unclaimed Sponsor Mail").GetComponentInChildren<Text>().text == "Open & claim next" &&
                    league.Balance == balance + bonus,
                    "Previewing a contract must disclose automatic collection without opening the notice.");
                league.Settings.SetEmailAutoConfirmed(type, false);
                RefreshStatement();
                var link = RenewalLink();
                Require(link != null && link.enabled && link.targetGraphic.raycastTarget &&
                    link.GetComponent<Text>().text.Contains("Open notice"), "The outstanding renewal must link to its notice.");
                link.onClick.Invoke();
                Require(Label("Items/item/title").Contains("New season payment") && league.Balance == balance + bonus,
                    "Opening the exact unpaid row must not post a manual claim.");
                var collect = ActionNamed("Claim Sponsor Mail");
                Require(details.GetComponentInChildren<Text>().text == "Back to details" &&
                    details.transform.position != collect.transform.position, "A pending link must allow returning without payment.");
                collect.onClick.Invoke();
                collect.onClick.Invoke();
                Require(details.GetComponentInChildren<Text>().text == "Back to details" &&
                    Label("information").Contains("Posted ") && !Required(), "Keep the return path on the delayed receipt.");
                details.onClick.Invoke();
                collect.onClick.Invoke();
                Require(Label("title/Text") == "Contract details" &&
                    Paper().Find("Items").GetChild(1).Find("title").GetComponent<Text>().text.StartsWith("> ") &&
                    Label("information").Contains(PublicityTestMoney(signing + bonus + renewal)) &&
                    league.Balance == balance + bonus + renewal, "Return to the original bonus with refreshed totals exactly once.");
                (league, _) = Reload(league, collection);
                CheckShortcut(null);
                var deposits = FinanceRows(FinanceReport(league, july, collection))
                    .Where(row => FinanceKind(row) == "Sponsorship").ToArray();
                Require(deposits.Length == 1 && (DateTime)ReadRegionalCup(deposits[0], "Day") == collection &&
                    Amount(deposits[0], "amount") == renewal &&
                    InvokeRegionalCup(Sponsors(), "RecordedPayment", deposits[0]) != null &&
                    FinanceRows(FinanceReport(league, start, collection)).Any(row => FinanceKind(row) == "Sponsorship" &&
                        (DateTime)ReadRegionalCup(row, "Day") == close && Amount(row, "amount") == bonus),
                    "905 posts once on collection while 904 stays on the season result date.");
                OpenRenewal("League sponsorship receipt");
                ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                Require(Label("Items/item/title").StartsWith("> ") &&
                    Label("information").Contains(PublicityTestMoney(signing + bonus + renewal)) &&
                    ActionNamed("Sponsor Mail Contract Details").GetComponentInChildren<Text>().text == "Back to offer" &&
                    !Required() && league.Balance == balance + bonus + renewal,
                    "The reloaded English signing statement must include both collected payments exactly once.");
                OpenRenewal("New season sponsorship payment");
                Require(Label("information").Contains("Posted "), "A delayed receipt must distinguish posting from notice.");
                ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                var rows = Paper().Find("Items").Cast<Transform>().Where(row => row.gameObject.activeSelf).ToArray();
                Require(!Required() && rows.Length == 3 && RenewalLink()?.enabled != true && rows[2].Find("title").GetComponent<Text>().text.StartsWith("> ") &&
                    Label("information").Contains(PublicityTestMoney(signing + bonus + renewal)) &&
                    league.Balance == balance + bonus + renewal, "Reload must retain the exact contract and deposits.");
                var paidBonus = rows[1].Find("title").GetComponent<Button>();
                if (close >= collection.AddDays(-30))
                {
                    Require(paidBonus != null && paidBonus.enabled, "Recent paid bonuses should open their own receipt.");
                    paidBonus.onClick.Invoke();
                    Require(Label("Items/item/title").Contains("Season bonus") &&
                        Label("Items/item/value") == PublicityTestMoney(bonus) && !SigningLink().enabled &&
                        league.Balance == balance + bonus + renewal, "A paid receipt must not retain the first row's signing link.");
                    ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                    Require(Label("Items/item/title").Contains("View receipt") && RenewalLink()?.enabled != true &&
                        rows[2].Find("title").GetComponent<Text>().text.StartsWith("> "), "Restore the renewal selection.");
                }
                else
                    Require(paidBonus?.enabled != true, "Expired notices must not be recreated.");
                ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                Require(Label("information").Contains("Current balance") &&
                    Paper().Find("Items").Cast<Transform>().Count(row => row.gameObject.activeSelf) == 1 &&
                    !mail.GetComponentsInChildren<Button>().Any(button => button.name == "Claim Sponsor Mail" ||
                        button.name == "Next Unclaimed Sponsor Mail"), "Back must restore one non-payable receipt.");
                PlayerPrefs.SetInt(language, 0);
                OpenRenewal("联赛续季赞助款");
                ActionNamed("Sponsor Mail Contract Details").onClick.Invoke();
                Require(Label("Items/item/title").Contains("查看回执"), "Chinese paid row must identify the receipt action.");
                SigningLink().onClick.Invoke();
                var backToDetails = ActionNamed("Sponsor Mail Contract Details");
                Require(backToDetails.GetComponentInChildren<Text>().text == "返回明细", "Returning must not look like signing.");
                backToDetails.onClick.Invoke();
                Require(Label("title/Text") == "本合同明细" && league.Balance == balance + bonus + renewal && !Required(),
                    "Returning from the Chinese receipt must preserve settled payments.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
            }
        }

        private static void VerifySponsorLanguages()
        {
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var host = new GameObject("Sponsor language QA", typeof(RectTransform), typeof(Canvas));
            try
            {
                var league = CreateLeague();
                // The season fixture hides signing mail. This test follows and then hides its receipt.
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, true);
                var day = league.OpeningDate.AddDays(1);
                InvokeRegionalCup(ReadRegionalCup(league, "CupSponsors"), "ProcessCalendarDay", day);
                var sponsors = ReadRegionalCup(league, "LeagueSponsors");
                var first = RegionalCupItems(InvokeRegionalCup(sponsors, "OffersOn", day)).First();
                long amount = (long)InvokeRegionalCup(sponsors, "SigningAmount", first);
                long balance = league.Balance;
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                int changes = 0;
                Action changed = () => changes++;
                Action idle = () => { };
                object Panel(string name)
                {
                    var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club." + name, true);
                    var panel = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                        new object[] { host.transform, font, changed, idle, idle }, null);
                    InvokeRegionalCup(panel, "BindBusinessTabs", font, idle, idle);
                    return panel;
                }
                var contracts = Panel("LegacyOpeningLeagueSponsorView");
                var cups = SponsorOverview(host.transform, font, changed);
                object BusinessPanel(string name, params object[] args) => Activator.CreateInstance(
                    typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club." + name, true),
                    BindingFlags.Instance | BindingFlags.NonPublic, null, args, null);
                var publicity = BusinessPanel("LegacyOpeningPublicityView", host.transform, font, changed, idle, idle, idle);
                var campaignLeague = CreateLeague();
                var campaignModel = ReadRegionalCup(campaignLeague, "Publicity");
                Action<LegacyOpeningLeague.LeagueMember> viewPlayer = _ => { };
                var endorsements = BusinessPanel("LegacyOpeningEndorsementView", host.transform, font, changed, idle, idle, idle, viewPlayer);
                var products = EndorsementProducts(ReadRegionalCup(league, "Endorsements"));
                Require(products.Length == 51, "The business language check needs the full product catalog.");
                Text Caption(string name) => host.GetComponentsInChildren<Text>(true).Single(label => label.name == name);
                var sign = ((Button[])ReadRegionalCup(contracts, "contracts"))[0];
                var confirmLeague = (Button)ReadRegionalCup(contracts, "confirm");
                foreach (int value in new[] { 1, 0, 1 })
                {
                    PlayerPrefs.SetInt(language, value);
                    bool english = value == 1;
                    InvokeRegionalCup(contracts, "Show", league, day);
                    InvokeRegionalCup(cups, "Show", league, day, null);
                    var leagueTabs = (Transform)ReadRegionalCup(contracts, "tabs");
                    Require(leagueTabs.Find("Open Cup Sponsors/Text").GetComponent<Text>().text ==
                            (english ? "All sponsors" : "赞助总览") &&
                        !leagueTabs.Find("Btn_Select").GetComponent<Image>().raycastTarget &&
                        !leagueTabs.Find("1 (3)").gameObject.activeSelf &&
                        !leagueTabs.Find("1 (4)").gameObject.activeSelf,
                        "League details must link back to both sponsor types on the original three tabs.");
                    Require(Caption("League Sponsor Heading").text == (english ? "League sponsors" : "商业经营 · 联赛赞助") &&
                        Caption("Business Sponsor Heading").text == (english ? "Business" : "商务") &&
                        host.transform.Find("Business Sponsors/UIBusiness/UICenter/TabsBg/1 (0)/Text").GetComponent<Text>().text ==
                            (english ? "Sponsors" : "赞助商") &&
                        host.transform.Find("Business Sponsors/UIBusiness/UITeamSponser/Cup/Image/text").GetComponent<Text>().text ==
                            (english ? "Cup sponsors" : "杯赛赞助") &&
                        Caption("Business Sponsor Score").text.StartsWith(english ? "Sponsor points" : "赞助积分") &&
                        sign.transform.Find("product/name").GetComponent<Text>().text == (string)ReadRegionalCup(first, "DisplayName") &&
                        sign.transform.Find("product/icon").GetComponent<Image>().sprite.name == (string)ReadRegionalCup(first, "Icon") &&
                        !sign.transform.Find("select").gameObject.activeSelf &&
                        !confirmLeague.interactable && league.Balance == balance && changes == 0,
                        "Opening either sponsor panel must retain the offered contract without posting money.");
                    int seasons = (int)ReadRegionalCup(first, "Months") / 6;
                    string quote = Caption("League Quote Amount 0").text;
                    Require(sign.transform.Find("Image3/time/seasonCount").GetComponent<Text>().text ==
                            (english ? (seasons == 1 ? "1 season" : $"{seasons} seasons") : $"{seasons} 个赛季") &&
                        quote.Contains((english ? "On signing " : "签约款 ") + PublicityTestMoney(amount)) &&
                        quote.Contains(english ? "Future season payments" : "剩余续季款") &&
                        sign.transform.Find("Image1/money").GetComponent<Text>().text == (english ? "Season base" : "每赛季基础款") &&
                        sign.transform.Find("Image2/bonus").GetComponent<Text>().text == (english ? "Season bonus" : "赛季成绩奖金") &&
                        Caption("League Sponsor Terms").text.Contains(english ? "over 30 days" : "超过 30 天"),
                        "Compare duration, signing money, future windows and conditional bonus in either language.");
                    sign.onClick.Invoke();
                    Require(sign.transform.Find("select").gameObject.activeInHierarchy &&
                        !sign.transform.Find("select").GetChild(0).gameObject.activeSelf &&
                        confirmLeague.interactable && confirmLeague.GetComponentInChildren<Text>(true).text ==
                        (english ? "Sign contract" : "确认签约") &&
                        Caption("League Sponsor Status").text.Contains(PublicityTestMoney(amount)) &&
                        Caption("League Sponsor Terms").text.Contains(english ? "season payments" : "续季款") &&
                        league.Balance == balance && changes == 0, "A draft selection is free and must reset when closed.");
                    var cupSource = ReadRegionalCup(league, "CupSponsors");
                    var quotes = RegionalCupItems(InvokeRegionalCup(cupSource, "Offers", 0));
                    Button CupButton(string name) => host.GetComponentsInChildren<Button>().Single(b => b.name == name);
                    var slot = CupButton("Sign Cup Sponsor 0 0").transform.parent;
                    Require(slot.name == "CupSponserItem" && slot.Find("Num/Text").GetComponent<Text>().text == quotes.Length.ToString() &&
                        !slot.Find("item").gameObject.activeSelf && CupButton("Sign Cup Sponsor 0 0").GetComponentInChildren<Text>().text ==
                        (english ? "Sponsor offers" : "赞助请求"), "The empty slot must show the delivered count and original request action.");
                    Text Appeal(string area) => host.GetComponentsInChildren<RectTransform>(true)
                        .Single(item => item.name == area + " Sponsor Appeal Hint").Find("content/content").GetComponent<Text>();
                    CupButton("Explain Cup Appeal").onClick.Invoke();
                    Require(Appeal("Cup").gameObject.activeInHierarchy &&
                        Appeal("Cup").text.Contains(english ? "monthly" : "每月") &&
                        Appeal("Cup").text.Contains(english ? "January" : "1 月") &&
                        !Caption("Business Sponsor Score").gameObject.activeSelf, "The original tip must explain monthly refresh.");
                    CupButton("Explain Cup Appeal").GetComponents<UnityEngine.EventSystems.IPointerExitHandler>()
                        .Single(handler => handler is not Button).OnPointerExit(null);
                    Require(!Appeal("Cup").gameObject.activeInHierarchy, "Dismiss the cup hint on exit.");
                    CupButton("Explain League Appeal").onClick.Invoke();
                    Require(Appeal("League").text.Contains(english ? "rank" : "排名") &&
                        !Caption("Business Sponsor Score").gameObject.activeSelf &&
                        slot.parent.Find("CupStars").GetComponent<Text>().text == (english ? "Cup sponsor appeal" : "对杯赛赞助商的吸引力") &&
                        slot.parent.parent.Find("League/LeagueStars").GetComponent<Text>().text ==
                            (english ? "League sponsor appeal" : "对联赛赞助商的吸引力"),
                        "The appeal headers must match the active language without a floating score.");
                    CupButton("Sign Cup Sponsor 0 0").onClick.Invoke();
                    Require(Caption("Cup Sponsor Comparison Hint").text.Contains(english
                        ? "Opening the results mail claims any bonus automatically." : "打开杯赛奖励信时自动领取奖金。"),
                        "The default setting pays automatically when the player opens the results mail.");
                    CupButton("Compare Cup Sponsor 2").onClick.Invoke();
                    string[] tiers = english ? new[] { "City cup", "Regional cup", "Continental cup", "World cup" }
                        : new[] { "城市杯", "地区杯", "洲际杯", "全球杯" };
                    for (int j = 0; j < quotes.Length; j++)
                    {
                        var card = CupButton($"Compare Cup Sponsor {j}").transform;
                        Require(card.GetComponents<Button>().Length == 1 && card.Find("select").gameObject.activeSelf == (j == 2) &&
                            card.Find("product/icon").GetComponent<Image>().sprite.name == (string)ReadRegionalCup(quotes[j], "Icon") &&
                            card.Find("product/name").GetComponent<Text>().text == (string)ReadRegionalCup(quotes[j], "DisplayName") &&
                            card.Find("contractTime/time/seasonCount").GetComponent<Text>().text == ReadRegionalCup(quotes[j], "Uses").ToString() &&
                            card.Find("overall/starMask").childCount == 5 &&
                            card.Find("overall/starMask").GetComponentsInChildren<Image>().Count(image => image.enabled && image.fillAmount == 1f)
                                == (int)ReadRegionalCup(quotes[j], "Level"), "Logo, brand, stars, uses and selection must follow the quote.");
                        var ranks = (int[])ReadRegionalCup(quotes[j], "Ranks");
                        var prizes = (int[])ReadRegionalCup(quotes[j], "Prizes");
                        for (int t = 0; t < tiers.Length; t++)
                        {
                            string target = ranks[t] == 1 ? (english ? "Champion" : "冠军") :
                                (english ? $"Top {ranks[t]}" : $"前 {ranks[t]} 名");
                            var line = card.Find(new[] { "mini", "area", "ic", "world" }[t]);
                            string expected = prizes[t] > 0 ? PublicityTestMoney(prizes[t]) : (english ? "No bonus" : "无赞助奖金");
                            Require(line.Find("area").GetComponent<Text>().text == tiers[t] &&
                                line.Find("requirement").GetComponent<Text>().text == (prizes[t] > 0 ? target : "—") &&
                                line.Find("moneyValue").GetComponent<Text>().text == expected,
                                "Each cup tier must show the configured rank and currency for the correct offer.");
                        }
                    }
                    Require(CupButton("Confirm Cup Sponsor Contract").GetComponentInChildren<Text>().text ==
                        (english ? "Sign · " : "确认签约 · ") + (string)ReadRegionalCup(quotes[2], "DisplayName"),
                        "The confirmation must identify the newly selected brand in the current language.");
                    CupButton("Back To Cup Sponsors").onClick.Invoke();
                    Require(changes == 0 && league.Balance == balance &&
                        RegionalCupItems(InvokeRegionalCup(cupSource, "Offers", 0)).SequenceEqual(quotes),
                        "Comparing offers and returning must leave the original quotes and funds intact.");
                    ValidateSponsorBrands(english);
                    InvokeRegionalCup(cups, "Close");
                    InvokeRegionalCup(publicity, "Show", league, day);
                    InvokeRegionalCup(publicity, "OpenPlan");
                    var cards = (Transform[])ReadRegionalCup(publicity, "cards");
                    var labels = publicity.GetType().GetProperty("Copy", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                    string[] Lines(string field) => (string[])ReadRegionalCup(labels, field);
                    bool CorrectLanguage(string text) => !string.IsNullOrWhiteSpace(text) &&
                        text.Any(c => c >= '一' && c <= '鿿') != english;
                    Require(cards.Length == 10 && Lines("descriptions").Length == 10 && Lines("levels").Length == 7 &&
                        Lines("attitudes").Length == 28 && Lines("attitudes").Concat(Lines("levels"))
                            .Concat(Lines("descriptions")).All(CorrectLanguage) &&
                        cards.Select(card => card.Find("productname").GetComponent<Text>().text).SequenceEqual(Lines("names")) &&
                        Lines("names")[9] == (english ? "Kingdom of Esports" : "电竞王国") &&
                        ((Button[])ReadRegionalCup(publicity, "weeks"))[0].GetComponentInChildren<Text>(true).text ==
                            (english ? "1 week" : "1周"), "All publicity cards, durations and impression hints must switch in place.");
                    var plan = (Transform)ReadRegionalCup(publicity, "plan");
                    var detail = (Transform)ReadRegionalCup(publicity, "detail");
                    var platforms = RegionalCupItems(ReadRegionalCup(league, "Publicity").GetType()
                        .GetProperty("Platforms", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null));
                    for (int i = 0; i < cards.Length; i++)
                    {
                        InvokeRegionalCup(publicity, "ShowDetails", cards[i], platforms[i]);
                        Require(detail.Find("bg/competition/mediaIcon/name").GetComponent<Text>().text == Lines("names")[i] &&
                            detail.Find("bg/fighthistory/Text").GetComponent<Text>().text == Lines("descriptions")[i],
                            "Each platform detail must use its own name and description after switching language.");
                    }
                    detail.gameObject.SetActive(false);
                    var review = (Button)ReadRegionalCup(publicity, "submit");
                    var expense = (Transform)ReadRegionalCup(publicity, "expense");
                    Require(cards[0].GetComponent<Button>().interactable && !review.interactable,
                        "The opening campaign requires an explicit choice even after browsing platform details.");
                    cards[0].GetComponent<Button>().onClick.Invoke();
                    Require(review.interactable && review.GetComponentInChildren<Text>().text ==
                        (english ? "Review cost" : "核对费用") &&
                        Caption("Publicity Preview").text.Contains(english ? "Repeat multiplier 100%" : "连投效果系数 100%") &&
                        Caption("Publicity Preview").text.Contains(english ? "No reputation gain" : "均不会增加") &&
                        Caption("Publicity Preview").text.Contains(PublicityTestMoney(balance - 300)) &&
                        Lines("attitudes")[21].Contains(english ? "Wins attract far fewer" : "获胜时新增"),
                        "The opening campaign preview must show the real debit and describe gains on wins.");
                    review.onClick.Invoke();
                    var cost = expense.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
                    Require(expense.parent.gameObject.activeSelf &&
                        expense.Find("title").GetComponent<Text>().text == (english ? "Confirm expense" : "确认支出") &&
                        cost.Find("name").GetComponent<Text>().text == (english ? "Campaign cost" : "本次宣传花费") &&
                        cost.Find("cost").GetComponent<Text>().text == PublicityTestMoney(-300) &&
                        expense.Find("total/cost").GetComponent<Text>().text == plan.Find("Fee/FeeNum").GetComponent<Text>().text,
                        "The translated expense review must agree with the selected campaign quote.");
                    expense.Find("Cancel Publicity Expense").GetComponent<Button>().onClick.Invoke();
                    Require(!expense.parent.gameObject.activeSelf && plan.gameObject.activeSelf && review.interactable &&
                        league.Balance == balance && changes == 0, "Cancel must keep the campaign draft without posting a charge.");
                    if (ReadRegionalCup(campaignModel, "Active") == null)
                        Require((bool)InvokeRegionalCup(campaignModel, "TryStart", platforms[0], 1, .1f, day),
                            "The language check requires a real one-week debit.");
                    InvokeRegionalCup(publicity, "Show", campaignLeague, day);
                    ((Button)ReadRegionalCup(publicity, "records")).onClick.Invoke();
                    var reach = (Transform)ReadRegionalCup(publicity, "recordDetail");
                    Require(reach.gameObject.activeInHierarchy &&
                        reach.Find("bg/competition/mediaIcon/name").GetComponent<Text>().text == Lines("names")[0] &&
                        reach.Find("bg/fighthistory/Text").GetComponent<Text>().text == Lines("descriptions")[0] &&
                        Caption("Campaign Terms").text.Contains(english ? "1 week " : "1周 ") &&
                        Caption("Campaign Terms").text.Contains(PublicityTestMoney(-300)) &&
                        Caption("Campaign Changes").text.Contains(english ? "Possible gain 0" : "预计增加 0") &&
                        Caption("Campaign Sponsor Impact").text.Contains(english ? "Projected offer limit" : "预计每批报价上限") &&
                        ((Button)ReadRegionalCup(publicity, "ledger")).GetComponentInChildren<Text>().text ==
                            (english ? "View transaction" : "查看流水") && changes == 0,
                        "Campaign history must switch language in place without starting another plan or generating an offer.");
                    InvokeRegionalCup(publicity, "Close");
                    InvokeRegionalCup(endorsements, "Show", league, day);
                    InvokeRegionalCup(endorsements, "OpenUnlock");
                    var unlock = (Transform)ReadRegionalCup(endorsements, "unlock");
                    var rows = unlock.GetComponentsInChildren<Transform>(true)
                        .Where(t => t.name.StartsWith("Unlock Product ", StringComparison.Ordinal)).ToDictionary(t => t.name);
                    foreach (object product in products)
                    {
                        string name = (string)ReadRegionalCup(product, "DisplayName");
                        int id = (int)ReadRegionalCup(product, "Id");
                        if (ReadRegionalCup(product, "CostType").ToString() == "CostEndurance")
                        {
                            int staminaCost = (int)ReadRegionalCup(product, "Cost");
                            var bar = rows["Unlock Product " + id].Find("Active/cost/CostEndurance/UISizeBar/UIbarFront");
                            Require(bar.gameObject.activeInHierarchy && bar.Cast<Transform>()
                                    .Count(segment => segment.gameObject.activeSelf) == staminaCost,
                                "Each stamina point must be represented on the original bar.");
                            Require(rows["Unlock Product " + id].Find("Active/cost/CostEndurance/value")
                                .GetComponent<Text>().text == (english ? $"{staminaCost} stamina" : $"{staminaCost} 点耐力"),
                                "Every stamina plan must state its actual cost when changing language.");
                        }
                        Require((english ? !string.IsNullOrWhiteSpace(name) && !name.Any(c => c >= '一' && c <= '鿿') :
                            name == (string)ReadRegionalCup(product, "Name")) &&
                            rows["Unlock Product " + id].Find("Active/product").GetComponent<Text>().text == name &&
                            (id != 11001 || name == (english ? "Invest in Zere" : "投资ZERE")),
                            $"Product {id} did not refresh its localized label.");
                    }
                    InvokeRegionalCup(endorsements, "Close");
                    Require(league.Balance == balance && changes == 0, "Browsing business plans must not incur expenses.");
                    InvokeRegionalCup(contracts, "Close");
                }
                InvokeRegionalCup(contracts, "Show", league, day);
                sign.onClick.Invoke();
                confirmLeague.onClick.Invoke();
                confirmLeague.onClick.Invoke();
                foreach (int value in new[] { 0, 1 })
                {
                    PlayerPrefs.SetInt(language, value);
                    InvokeRegionalCup(contracts, "Show", league, day);
                    InvokeRegionalCup(cups, "Show", league, day, null);
                    var summary = host.transform.Find("Business Sponsors/UIBusiness/UITeamSponser/League/LeagueSponserItem/Item");
                    int term = (int)ReadRegionalCup(first, "Months") / 6;
                    string duration = value == 0 ? $"{term} 个赛季 · 到期日" :
                        term == 1 ? "1 season · Expires" : $"{term} seasons · Expires";
                    Require(summary.gameObject.activeInHierarchy &&
                        summary.Find("Time").GetComponent<Text>().text == duration &&
                        !string.IsNullOrEmpty(summary.Find("Time/Requirement (1)").GetComponent<Text>().text) &&
                        summary.Find("Icon").GetComponent<Image>().sprite.name == (string)ReadRegionalCup(first, "Icon") &&
                        summary.Find("name").GetComponent<Text>().text == (string)ReadRegionalCup(first, "DisplayName") &&
                        summary.Find("Requirement/Requirement (1)").GetComponent<Text>().text == PublicityTestMoney(amount),
                        "The sponsor overview must use the signed receipt without regenerating offers.");
                    Require(changes == 1 && league.Balance == balance + amount &&
                        RegionalCupItems(InvokeRegionalCup(sponsors, "PaymentsOn", day)).Length == 1,
                        "Switching languages after signing must never issue a second payment.");
                    Require(Caption("League Sponsor Status").text.StartsWith((string)ReadRegionalCup(first, "DisplayName")) &&
                        Caption("League Sponsor Settlement").text.StartsWith(value == 1 ? "Paid · Signing payment" : "已到账 · 签约款") &&
                        Caption("League Payment Amount").text == PublicityTestMoney(amount) &&
                        Caption("League Payment Amount").transform.parent.name == "League Payment Row",
                        "The finance row must identify the signing payment, amount and signed sponsor.");
                    var receiptLink = (Button)ReadRegionalCup(contracts, "openMail");
                    string mailLabel = receiptLink.GetComponentInChildren<Text>().text;
                    Require(receiptLink.IsInteractable() && mailLabel == (value == 1 ? "View receipt" : "查看回执"),
                        $"Signed mail must link to the receipt. Language {value}, caption {mailLabel}, " +
                        $"mail enabled {league.Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet)}, " +
                        $"available {receiptLink.IsInteractable()}.");
                    Require(Caption("League Sponsor Terms").text.Contains(PublicityTestMoney(amount)) &&
                        sign.transform.Find("select").GetChild(0).gameObject.activeInHierarchy && !sign.IsInteractable() &&
                        Caption("League Quote Amount 0").text == (value == 1 ? "Signed" : "已签约") &&
                        !confirmLeague.gameObject.activeSelf,
                        "Signed cards must show the original amount and check mark without allowing re-signing.");
                    var receiptButton = (Button)ReadRegionalCup(contracts, "openMail");
                    league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
                    receiptButton.onClick.Invoke();
                    Require(!receiptButton.IsInteractable() && receiptButton.GetComponentInChildren<Text>().text ==
                        (value == 1 ? "Mail unavailable" : "原信不可用") && changes == 1,
                        "A stale payment link must recheck mail visibility and retain the financial record.");
                    league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, true);
                    var review = (Button)ReadRegionalCup(contracts, "review");
                    review.onClick.Invoke();
                    Require(review.GetComponentInChildren<Text>().text == (value == 1 ? "Back to sponsorship" : "返回当前赞助") &&
                        Caption("League Sponsor Status").text.Contains(value == 1 ? "Contract for this payment" : "所查款项对应的合同") &&
                        ((Image)ReadRegionalCup(contracts, "payer")).sprite.name == (string)ReadRegionalCup(first, "Icon") &&
                        !((Button)ReadRegionalCup(contracts, "nextUnpaid")).gameObject.activeSelf,
                        "The paid receipt must identify the sponsor and provide a localized return without a claim action.");
                    review.onClick.Invoke();
                    Require(changes == 1 && league.Balance == balance + amount, "Review must never repost a signing.");
                }

                // At 100 the original six-offer tier adds a signing-only relations bonus.
                var six = CreateLeague();
                var opening = (int[])ReadRegionalCup(ReadRegionalCup(six, "Publicity"), "opening");
                opening[0] = 100;
                var sixSponsors = ReadRegionalCup(six, "LeagueSponsors");
                var batch = RegionalCupItems(InvokeRegionalCup(sixSponsors, "OffersOn", six.OpeningDate));
                Require(batch.Length == 6, "The high-impression fixture must issue both rows of sponsor offers.");
                long before = six.Balance;
                var turnPage = (Button)ReadRegionalCup(contracts, "page");
                var last = ((Button[])ReadRegionalCup(contracts, "contracts"))[5];
                long sixthAmount = (long)InvokeRegionalCup(sixSponsors, "SigningAmount", batch[5]);
                long firstAmount = (long)InvokeRegionalCup(sixSponsors, "SigningAmount", batch[0]);
                long FutureTotal(object offer) => (long)InvokeRegionalCup(sixSponsors, "RenewalAmount", offer) *
                    ((DateTime[])InvokeRegionalCup(sixSponsors, "RenewalDates", offer, six.OpeningDate, six.OpeningDate)).Length;
                string Difference(long delta) => (delta > 0 ? "+" : "") + PublicityTestMoney(delta);
                foreach (int value in new[] { 0, 1 })
                {
                    PlayerPrefs.SetInt(language, value);
                    InvokeRegionalCup(contracts, "Show", six, six.OpeningDate);
                    sign.onClick.Invoke();
                    turnPage.onClick.Invoke();
                    confirmLeague.onClick.Invoke();
                    var comparison = Caption("League Offer Difference 2");
                    Require(!sign.gameObject.activeSelf && !confirmLeague.interactable && last.gameObject.activeInHierarchy &&
                        last.transform.Find("product/name").GetComponent<Text>().text == (string)ReadRegionalCup(batch[5], "DisplayName") &&
                        comparison.gameObject.activeInHierarchy &&
                        comparison.text.Contains((value == 1 ? "On signing " : "签约款 ") + Difference(sixthAmount - firstAmount)) &&
                        comparison.text.Contains((value == 1 ? "Season payments total " : "续季款合计 ") +
                            Difference(FutureTotal(batch[5]) - FutureTotal(batch[0]))) &&
                        six.Balance == before && changes == 1, "Compare against the draft without signing a hidden offer.");
                    turnPage.onClick.Invoke();
                    Require(!comparison.gameObject.activeSelf && sign.transform.Find("select").gameObject.activeInHierarchy &&
                        confirmLeague.interactable, "Returning to the original row must restore the draft.");
                    turnPage.onClick.Invoke();
                    last.onClick.Invoke();
                    turnPage.onClick.Invoke();
                    Require(!confirmLeague.interactable && Caption("League Offer Difference 0").text.Contains(
                        (value == 1 ? "On signing " : "签约款 ") + Difference(firstAmount - sixthAmount)),
                        "A replacement pick must reverse the comparison.");
                    turnPage.onClick.Invoke();
                    Require(last.transform.Find("select").gameObject.activeInHierarchy && confirmLeague.interactable &&
                        changes == 1 && six.Balance == before, "Comparing either way must leave the ledger unchanged.");
                    sign.onClick.Invoke(); // Hidden cards cannot replace the draft.
                    Require(last.transform.Find("select").gameObject.activeInHierarchy, "Ignore a stale card click.");
                    InvokeRegionalCup(contracts, "Show", six, six.OpeningDate);
                    turnPage.onClick.Invoke();
                }
                long basis = (long)InvokeRegionalCup(sixSponsors, "RenewalAmount", batch[5]);
                var hover = last.transform.Find("Image1").GetComponent<LegacySponsorSigningHint>();
                var tooltip = last.transform.Find("Sponsor Signing Hint");
                var breakdown = tooltip.Find("content/content").GetComponent<Text>();
                hover.OnPointerEnter(null);
                string expectedPrice = $"{PublicityTestMoney(basis)} (+{PublicityTestMoney(sixthAmount - basis)})";
                Require(sixthAmount > basis && tooltip.gameObject.activeInHierarchy &&
                    last.transform.Find("Image1/money/moneyValue").GetComponent<Text>().text == expectedPrice &&
                    tooltip.Find("content/kuang").GetComponent<Image>().sprite.name == "kuang_white" &&
                    tooltip.GetComponentsInChildren<Graphic>(true).All(item => !item.raycastTarget) &&
                    breakdown.text.Contains("One-time relations bonus +" + PublicityTestMoney(sixthAmount - basis)) &&
                    breakdown.text.Contains("Signing offer " + PublicityTestMoney(sixthAmount)) &&
                    !confirmLeague.interactable && six.Balance == before,
                    "Hover must show the one-time difference without selecting, blocking clicks or changing cash.");
                hover.OnPointerExit(null);
                Require(!tooltip.gameObject.activeSelf, "Leaving the base amount must dismiss the breakdown.");
                last.onClick.Invoke();
                confirmLeague.onClick.Invoke();
                confirmLeague.onClick.Invoke();
                // Change the in-memory tier to make an accidental recalculation detectable.
                opening[0] = 60;
                PlayerPrefs.SetInt(language, 0);
                InvokeRegionalCup(contracts, "Show", six, six.OpeningDate);
                hover.OnPointerEnter(null);
                Require(tooltip.gameObject.activeInHierarchy &&
                    last.transform.Find("Image1/money/moneyValue").GetComponent<Text>().text == expectedPrice &&
                    breakdown.text.Contains("好感加成（仅签约时） +" + PublicityTestMoney(sixthAmount - basis)) &&
                    breakdown.text.Contains("签约报价 " + PublicityTestMoney(sixthAmount)) &&
                    last.transform.Find("select").GetChild(0).gameObject.activeInHierarchy &&
                    !last.IsInteractable() && six.Balance == before + sixthAmount && changes == 2,
                    "Reopening a six-offer deal must jump to the signed card on page two and pay it once.");
                turnPage.onClick.Invoke();
                Require(!tooltip.gameObject.activeInHierarchy && sign.gameObject.activeInHierarchy &&
                    !sign.IsInteractable() && !confirmLeague.gameObject.activeSelf,
                    "The other signed-batch page must stay read-only.");
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(host);
            }
        }

        private static void VerifyFinanceView(LegacyOpeningLeague league, DateTime day, long summerOpening, long expense)
        {
            var canvas = new GameObject("Finance Test", typeof(RectTransform), typeof(Canvas));
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language), hadCurrency = PlayerPrefs.HasKey("currency");
            int savedLanguage = PlayerPrefs.GetInt(language), savedCurrency = PlayerPrefs.GetInt("currency");
            try
            {
                PlayerPrefs.SetInt(language, 0);
                PlayerPrefs.SetInt("currency", 0);
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFinanceView", true);
                var view = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") }, null);
                InvokeRegionalCup(view, "Show", league, Color.white, day);
                Text Label(string name) => canvas.GetComponentsInChildren<Text>().Single(text => text.name == name);
                void Click(string name)
                {
                    var button = canvas.GetComponentsInChildren<Button>().Single(item => item.name == name);
                    Require(button.IsInteractable(), $"Finance button {name} must be available.");
                    button.onClick.Invoke();
                }

                Click("Open Season Finance");
                var picker = canvas.GetComponentsInChildren<Dropdown>().Single();
                var overview = picker.transform.parent;
                Text Overview(string path) => overview.Find(path).GetComponent<Text>();
                Require(picker.options.Count == 2 && picker.value == 1 && picker.captionText.text.Contains("夏季") &&
                    Overview("Original Salary/Original Salary Value").text == FormattableString.Invariant($"${summerOpening:N0}") &&
                    Overview("Current Fund/Current Fund Value").text == FormattableString.Invariant($"${league.Balance:N0}") &&
                    Overview("LossCal/Cost").text.Contains(FormattableString.Invariant($"{expense:N0}")) &&
                    !canvas.GetComponentsInChildren<Button>().Single(b => b.name == "Next Finance Season").IsInteractable(),
                    "The original season picker must open at the last restored split and reconcile its construction debit.");
                picker.value = 0;
                Require(picker.captionText.text.Contains("春季") &&
                    Overview("Current Fund/Current Fund Value").text == FormattableString.Invariant($"${summerOpening:N0}"),
                    "A direct season selection must update the earlier closing balance.");
                Click("Next Finance Season");
                Click("Finance Expense Construction");
                Require(Label("Finance Season Period").text.Contains("夏季") &&
                    Label("Finance Opening").text == FormattableString.Invariant($"${summerOpening:N0}") &&
                    Label("Finance Expense").text.Contains(FormattableString.Invariant($"{expense:N0}")) &&
                    Label("Finance Transaction 0 1").text == "设施建设与维护",
                    "The real finance controls must present the summer opening capital and itemized purchase.");
                Click("Previous Finance Season");
                Require(Label("Finance Season Period").text.Contains("春季") &&
                    Label("Finance Closing").text == FormattableString.Invariant($"${summerOpening:N0}"),
                    "The previous-period control must show the earlier archived closing balance.");
                Click("Finance Category 0");
                Require(Label("Finance Transaction 0 1").text == "赞助收入",
                    "Clicking a category filters the actual displayed transactions.");
                long beforeReceipt = league.Balance;
                Click("Finance Transaction 0 2");
                Require(Label("League Receipt Heading").text.Contains("联赛赞助明细") &&
                    Label("League Receipt Payments").text.Contains("签约款") &&
                    Label("League Receipt Total").text.Contains("待领取"),
                    "A league payment must open its contract totals in Chinese.");
                Click("Back To Season Report");
                Require(Label("Finance Season Period").text.Contains("春季") &&
                    Label("Finance Transaction 0 1").text == "赞助收入" && league.Balance == beforeReceipt,
                    "Inspecting a receipt must keep the selected period, filter and balance.");
                Click("Back To Finance Overview");
                Require(picker.value == 0 && picker.captionText.text.Contains("春季") && league.Balance == beforeReceipt,
                    "Returning from the receipt and journal must preserve the spring split without posting cash.");
                Click("Finance Income TournamentPrize");
                string cupName = Label("Finance Transaction 0 2").text;
                Require(cupName.EndsWith("  >"), "An unsigned Youth Cup prize must remain linked after summer reload.");
                Click("Finance Transaction 0 2");
                var receipt = canvas.GetComponentsInChildren<Transform>().Single(t => t.name == "Cup Statement Event");
                string eventName = cupName.Substring(0, cupName.Length - 3);
                Require(receipt.Find("Name").GetComponent<Text>().text == eventName &&
                    receipt.Find("Time").GetComponent<Text>().text.Contains("赛事总奖池") &&
                    Label("Cup Statement Target").text.Contains("未选用赞助合同") &&
                    Label("Cup Statement Status").text.Contains("原信已归档") &&
                    !receipt.parent.Find("item").gameObject.activeSelf &&
                    !receipt.parent.Find("Cup Statement Amount 1").gameObject.activeSelf,
                    "The original cup banner replaces the contract and bonus row for an unsigned prize.");
                Click("Back From Cup Statements");
                Require(Label("Finance Season Period").text.Contains("春季") &&
                    Label("Finance Transaction 0 2").text == "> " + eventName && league.Balance == beforeReceipt,
                    "The same archived prize stays selected without a second payout.");
                Click("Back To Finance Overview");
                Click("Open Current Finance");
                Click("Close Finance");
                Require(!(bool)ReadRegionalCup(view, "IsOpen"), "Current finances and the close action remain available.");

                PlayerPrefs.SetInt(language, 1);
                InvokeRegionalCup(view, "Show", league, Color.white, day);
                var labels = canvas.GetComponentsInChildren<Text>().Select(item => item.text).ToArray();
                Require(labels.Any(value => value.StartsWith("Monthly salaries ") && value.Contains("Monthly upkeep")) &&
                    labels.Any(value => value.StartsWith("Coach · ")) && labels.Any(value => value.StartsWith("Analyst · ")) &&
                    labels.Contains("Base · Exempt") && labels.Any(value => value.StartsWith("Training room · Lv.")),
                    "Reopening must refresh staff payroll and facility captions.");
                Click("Open Season Finance");
                Require(picker.value == 1 && picker.captionText.text.Contains("Summer") &&
                    Overview("LossCal/Title").text == "Total expenses", "Reopening refreshes both language and season.");
                Click("Open Finance Transactions");
                Require(Label("Finance Season Period").text.Contains("Summer") &&
                    Label("Finance Opening").text == FormattableString.Invariant($"${summerOpening:N0}") &&
                    Label("Finance Transaction 0 1").text == "Facilities" &&
                    Label("Finance Transaction 0 2").text.StartsWith("Training room Lv. "),
                    "The same saved construction must render in English without changing its value.");
                Click("Back To Finance Overview");
                Click("Previous Finance Season");
                Click("Finance Income Sponsorship");
                Require(Label("Finance Transaction 0 1").text == "Sponsorship" &&
                    Label("Finance Transaction 0 2").text.StartsWith("League sponsor"),
                    "The sponsorship filter must translate historical entries.");
                Click("Finance Transaction 0 2");
                Require(Label("League Receipt Heading").text.Contains("League sponsorship details") &&
                    Label("League Receipt Payments").text.StartsWith("> ") &&
                    Label("League Receipt Payments").text.Contains("Signing payment") &&
                    Label("League Receipt Total").text.Contains("Unclaimed") && league.Balance == beforeReceipt,
                    "The selected signing payment must be marked on the English receipt without another deposit.");
                Click("Back To Season Report");
                Click("Close Finance");

                var sample = CreateLeague();
                object ledger = ReadRegionalCup(sample, "FinanceLedger");
                var kinds = ledger.GetType().GetNestedType("Kind", BindingFlags.NonPublic);
                var values = Enum.GetValues(kinds);
                foreach (object kind in values)
                {
                    bool credit = kind.ToString() is "Sponsorship" or "TournamentPrize" or "DiplomacyIncome" or
                        "ProductRevenue" or "TransferIncome" or "MatchRevenue" or "OtherIncome";
                    InvokeRegionalCup(ledger, "Record", sample.OpeningDate, kind, credit ? 1L : -1L,
                        kind.ToString() switch
                        {
                            "Transfer" => "续约 · Test · 选手",
                            "MediaExpense" => "花费资金",
                            "ProductRevenue" => "代言产品",
                            "Sponsorship" => "独木桥杯赞助",
                            "TournamentPrize" => "独木桥杯",
                            _ => "Test"
                        });
                }
                InvokeRegionalCup(ledger, "Record", sample.OpeningDate, Enum.Parse(kinds, "MatchRevenue"), -1L, "比赛收入");
                InvokeRegionalCup(view, "Show", sample, Color.white, sample.OpeningDate);
                Click("Open Season Finance");
                Click("Finance Expense MatchRevenue");
                var categories = canvas.GetComponentsInChildren<ScrollRect>().Single(s => s.name == "Finance Journal Categories");
                var list = categories.content;
                int matchIndex = Array.IndexOf(values, Enum.Parse(kinds, "MatchRevenue"));
                string matchIncome = "Finance Category " + matchIndex;
                const string matchExpense = "Finance Category MatchExpense";
                Require(categories.verticalScrollbar != null && categories.vertical && !categories.horizontal &&
                    list.childCount == values.Length + 1 && list.rect.height > categories.viewport.rect.height &&
                    list.anchoredPosition.y + categories.viewport.rect.height >= list.rect.height - 1 &&
                    list.Find(matchExpense + "/Cost").GetComponent<Text>().text == "-$1" &&
                    list.Find(matchIncome + "/Cost").GetComponent<Text>().text == "+$1",
                    "Reveal the final expense without netting out the separate positive match subtotal.");
                for (int i = 0; i < list.childCount; i++)
                {
                    var item = (RectTransform)list.GetChild(i);
                    Require(Mathf.Approximately(item.rect.height, 30) && Mathf.Approximately(item.anchoredPosition.y, -32 * i),
                        "Use the original item height and gap throughout the scrollable category list.");
                }
                Require(Label("Finance Transaction 0 1").text == "Net match costs" &&
                    Label("Finance Transaction 0 2").text == "Net match result" &&
                    !canvas.GetComponentsInChildren<Text>().Any(t => t.name == "Finance Transaction 1 1"),
                    "The match debit must stay visible separately even when it cancels the credit.");
                Click("Back To Finance Overview");
                Click("Finance Income MatchRevenue");
                Require(Label("Finance Transaction 0 1").text == "Net match income" &&
                    !canvas.GetComponentsInChildren<Text>().Any(t => t.name == "Finance Transaction 1 1"),
                    "The positive match row must only open credits.");
                Click("All Finance Categories");
                Require(list.anchoredPosition.y == 0, "All transactions must return to the first category.");
                Click(matchExpense);
                Require(Label("Finance Transaction 0 1").text == "Net match costs" &&
                    !canvas.GetComponentsInChildren<Text>().Any(t => t.name == "Finance Transaction 1 1"),
                    "From all transactions, select only the debit even when equal match proceeds exist.");
                Click(matchIncome);
                Require(Label("Finance Transaction 0 1").text == "Net match income" &&
                    !canvas.GetComponentsInChildren<Text>().Any(t => t.name == "Finance Transaction 1 1"),
                    "Switch directly from the debit to the positive match proceeds.");
                for (int i = 0; i < values.Length; i++)
                {
                    string name = $"Finance Category {i}";
                    var bounds = (RectTransform)list.Find(name);
                    Click(name);
                    float top = bounds.anchoredPosition.y + list.anchoredPosition.y;
                    Require(top <= 1 && top - bounds.rect.height >= -categories.viewport.rect.height - 1,
                        "Keep the selected category inside the viewport.");
                    if (values.GetValue(i).ToString() is "OtherIncome" or "OtherExpense" or "ContractPenalty")
                    {
                        var kind = values.GetValue(i).ToString();
                        string expected = kind == "OtherIncome" ? "Other income" :
                            kind == "OtherExpense" ? "Other expenses" : "Contracts & releases";
                        Require(bounds.GetComponentInChildren<Text>().text.StartsWith(expected, StringComparison.Ordinal) &&
                            Label("Finance Transaction 0 1").text == expected,
                            "Imported cash categories must agree between the summary and the transaction.");
                    }
                    if (values.GetValue(i).ToString() is "TournamentPrize" or "Sponsorship")
                        Require(Label("Finance Transaction 0 2").text ==
                            (values.GetValue(i).ToString() == "Sponsorship" ? "Plank Cup sponsorship" : "Plank Cup"),
                            "Cup prize and sponsor rows must use the same English competition name.");
                    if (values.GetValue(i).ToString() is "MediaExpense" or "ProductRevenue")
                        Require(Label("Finance Transaction 0 2").text ==
                            (values.GetValue(i).ToString() == "MediaExpense" ? "Investment cost" : "Investment and endorsement income"),
                            "Investment and endorsement entries must keep their category while translating the title.");
                    if (values.GetValue(i).ToString() == "Transfer")
                        Require(Label("Finance Transaction 0 2").text == "Renew contract · Test · 选手",
                            "A translated transfer must preserve the entire nickname.");
                }
                Click("Close Finance");
                PlayerPrefs.SetInt(language, 0);
                InvokeRegionalCup(view, "Show", sample, Color.white, sample.OpeningDate);
                Click("Open Season Finance");
                Click("Open Finance Transactions");
                Click("Finance Category " + Array.IndexOf(values, Enum.Parse(kinds, "Transfer")));
                var seasonTab = canvas.GetComponentsInChildren<Button>().Single(b => b.name == "Open Season Finance");
                Require(!seasonTab.IsInteractable() && seasonTab.transform.Find("Text").GetComponent<Text>().text == "赛季财务" &&
                    Label("Finance Transaction 0 2").text == "续约 · Test · 选手", "Switching back must preserve ledger titles.");
                foreach (var (name, caption) in new[] { ("OtherIncome", "其他收入"), ("OtherExpense", "其他支出"), ("ContractPenalty", "合同与解约") })
                {
                    Click("Finance Category " + Array.IndexOf(values, Enum.Parse(kinds, name)));
                    Require(Label("Finance Transaction 0 1").text == caption, "Switching back must also restore cash categories.");
                }
                VerifyCurrentFinanceBills(canvas.transform, language);
                VerifyPayrollPages(canvas.transform, language);
                VerifyLeagueTitlePayroll(canvas.transform, language, LegacyOpeningConfig.Game.MOBA);
                VerifyLeagueTitlePayroll(canvas.transform, language, LegacyOpeningConfig.Game.FPS);
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(language, savedLanguage);
                else PlayerPrefs.DeleteKey(language);
                if (hadCurrency) PlayerPrefs.SetInt("currency", savedCurrency);
                else PlayerPrefs.DeleteKey("currency");
                Object.DestroyImmediate(canvas);
            }
        }

        private static void VerifyCurrentFinanceBills(Transform parent, string language)
        {
            var league = CreateLeague();
            var due = new DateTime(league.OpeningDate.Year, 1, 31);
            var issued = due.AddDays(15);
            var today = issued.AddDays(1);
            var payroll = ReadRegionalCup(league, "Payroll");
            var maintenance = ReadRegionalCup(league, "FacilityMaintenance");
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.FinanceMonthReport, false);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.FinanceMaintenanceFee, false);
            InvokeRegionalCup(payroll, "ProcessDay", due);
            InvokeRegionalCup(maintenance, "ProcessDay", issued);
            long wages = (long)InvokeRegionalCup(league, "MonthlyPayrollOn", due);
            long balance = league.Balance;
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), parent, false);
            try
            {
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                {
                    InvokeRegionalCup(home, "Awake");
                    TestStaffMailbox(home);
                }
                Button Find(string name) => home.GetComponentsInChildren<Button>().Single(item => item.name == name);
                void Click(string name)
                {
                    var button = Find(name);
                    Require(button.isActiveAndEnabled && button.IsInteractable(), $"Missing finance control {name}.");
                    button.onClick.Invoke();
                }
                void Open(DateTime date)
                {
                    InvokeRegionalCup(home, "Show", league, date);
                    ((Button)ReadRegionalCup(home, "financeButton")).onClick.Invoke();
                }
                string Caption(string name) => Find(name).GetComponentInChildren<Text>().text;
                LegacyOpeningMailbox Mail() => home.GetComponentInChildren<LegacyOpeningMailbox>();
                void CloseMail() => ((Button)ReadRegionalCup(Mail(), "close")).onClick.Invoke();
                const string salary = "Open Payroll Bill", upkeep = "Open Upkeep Bill";
                PlayerPrefs.SetInt(language, 0);
                Open(today);
                var panel = home.transform.Find("Current Finance/Finance Center/Current Report");
                var costs = panel.Find("Scroll ViewPay").GetComponent<ScrollRect>();
                var first = costs.content.Find("Monthly Cost 0/Image").GetComponent<RectTransform>();
                float bar = first.anchorMax.x - first.anchorMin.x;
                Require(bar > 0 && Caption(salary).Contains(TeamPrizeDate(due)) &&
                    Caption(upkeep).Contains(TeamPrizeDate(issued)) && Caption(upkeep).Contains("-$512") &&
                    Caption(salary).Contains("待付") && league.Balance == balance, "Opening current finances only previews bills.");
                costs.content.anchoredPosition = new Vector2(0, 32);
                Click(salary);
                Require(((Dropdown)ReadRegionalCup(Mail(), "category")).value == 8 &&
                    ReadRegionalCup(Mail(), "showingPayroll") == RegionalCupItems(
                        InvokeRegionalCup(payroll, "VisibleStatements", today)).Single() && league.Balance == balance,
                    "Select the older payroll, not the more recent maintenance letter.");
                CloseMail();
                Require(panel.gameObject.activeInHierarchy && Caption(salary).Contains("待付") &&
                    Mathf.Approximately(costs.content.anchoredPosition.y, 32) &&
                    Mathf.Approximately(first.anchorMax.x - first.anchorMin.x, bar), "Back preserves the list and unpaid estimate.");
                Click(salary);
                var pay = Find("Confirm Payroll");
                pay.onClick.Invoke();
                pay.onClick.Invoke();
                CloseMail();
                Require(Caption(salary).Contains("已付") && league.Balance == balance - wages &&
                    panel.Find("Money/Money Text").GetComponent<Text>().text == PublicityTestMoney(league.Balance),
                    "Return after one payroll debit with the new balance.");
                Click("Close Finance");
                PlayerPrefs.SetInt(language, 1);
                league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.FinanceMaintenanceFee, true);
                ((Button)ReadRegionalCup(home, "financeButton")).onClick.Invoke();
                Require(Caption(upkeep).Contains("Open & pay") && Caption(salary).Contains("View receipt"),
                    "Disclose automatic payment before opening the invoice.");
                var automatic = Find(upkeep);
                automatic.onClick.Invoke();
                automatic.onClick.Invoke();
                Require(!Find("Confirm Facility Maintenance").interactable && league.Balance == balance - wages - 512,
                    "An automatic invoice opens once.");
                CloseMail();
                Require(Caption(upkeep).Contains("View receipt"), "The paid maintenance bill remains reviewable.");
                Click("Close Finance");
                (league, _) = Reload(league, today);
                Open(today);
                Click(salary);
                Require(!Find("Paid Payroll").interactable,
                    "A reloaded paid payroll is read-only.");
                CloseMail();
                Click(upkeep);
                CloseMail();
                Click("Close Finance");
                var later = due.AddDays(32);
                Open(later);
                Require(!Find(salary).interactable, "An expired paid letter cannot be recreated by current finances.");
                Click("Open Season Finance");
                Click("Finance Expense Payroll");
                Click("Finance Transaction 0 2");
                string Receipt(string name) => home.GetComponentsInChildren<Text>().Single(item => item.name == name).text;
                Require(Receipt("League Receipt Heading").Contains(TeamPrizeDate(due)) &&
                    Receipt("League Receipt Total").Contains(PublicityTestMoney(-wages)) &&
                    !home.GetComponentsInChildren<Button>().Any(item => item.name == "Claim Finance Sponsor Payment"),
                    "The posted payroll remains auditable after the mailbox retention period.");
                Click("Back To Season Report");
                Click("Close Finance");
                var rows = FinanceRows(FinanceReport(league, league.OpeningDate, later));
                Require(league.Balance == balance - wages - 512 && rows.Count(row => FinanceKind(row) == "Payroll" &&
                    (DateTime)ReadRegionalCup(row, "Day") == due && Amount(row, "amount") == -wages) == 1 &&
                    rows.Count(row => FinanceKind(row) == "Construction" && (DateTime)ReadRegionalCup(row, "Day") == today &&
                    Amount(row, "amount") == -512) == 1, "Preserve payroll month-end and maintenance payment dates exactly once.");
            }
            finally
            {
                PlayerPrefs.SetInt(language, 0);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        public static void ExportTitlePayroll()
        {
            string folder = Environment.GetEnvironmentVariable("ES2027_PAYROLL_SAMPLES");
            if (string.IsNullOrEmpty(folder))
                throw new InvalidOperationException("Supply a separate folder for the desktop payroll samples.");
            System.IO.Directory.CreateDirectory(folder);
            VerifyLeagueTitlePayroll(null, null, LegacyOpeningConfig.Game.MOBA, folder);
            VerifyLeagueTitlePayroll(null, null, LegacyOpeningConfig.Game.FPS, folder);
            Debug.Log("Exported title payroll samples for both games.");
        }

        private static void VerifyLeagueTitlePayroll(Transform parent, string language, LegacyOpeningConfig.Game game,
            string samples = null)
        {
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("Title bonus", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSeasonResultTeam, false);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.FinanceMonthReport, false);
            var market = ReadRegionalCup(league, "Recruitment");
            var type = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(type, Internal, null, new object[] { 3, 1, 0, 1, 3, true, 3 }, null);
            var opening = league.OpeningDate;
            var player = RegionalCupItems(InvokeRegionalCup(market, "Market", opening)).First(candidate =>
                (bool)ReadRegionalCup(InvokeRegionalCup(market, "Quote", candidate, opening, choice), "Accepted"));
            var quote = InvokeRegionalCup(market, "Quote", player, opening, choice);
            long initial = league.Balance;
            long bonus = (long)ReadRegionalCup(quote, "BaseSalary") * 12;
            Require((bool)InvokeRegionalCup(market, "TrySign", player, opening, choice) &&
                initial - league.Balance == (long)ReadRegionalCup(quote, "SigningFee"),
                "A championship clause is not a signing expense.");
            var reserve = (LegacyOpeningLeague.LeagueMember)RegionalCupItems(ReadRegionalCup(league, "Reserves")).Single();
            Require(reserve.Contract.SeasonBonus == bonus, "A title bonus must follow the signed reserve.");
            if (game == LegacyOpeningConfig.Game.MOBA)
                SettleControlledSeason(league, league.RegularFixtures, 1);
            else
                foreach (var round in league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct())
                {
                    league.AdvanceAiMatchesThrough(round);
                    Require(league.TryRecordFpsMatch(league.GetDuePlayerFixture(round, _ => false), 11, 16, 10),
                        "The FPS title must come from settled fixtures.");
                }

            var close = game == LegacyOpeningConfig.Game.MOBA ? new DateTime(2017, 5, 31) :
                (DateTime)ReadRegionalCup(league, "FpsPostseasonClose");
            InvokeRegionalCup(league, "AdvancePromotionThrough", close);
            var earned = close.AddDays(1);
            var due = new DateTime(earned.Year, earned.Month, DateTime.DaysInMonth(earned.Year, earned.Month));
            Require(InvokeRegionalCup(league, "LeagueTitleDay", close) == null &&
                (DateTime?)InvokeRegionalCup(league, "LeagueTitleDay", earned) == earned,
                "The league title is recorded one day after postseason close, independently of mail 903.");
            (league, _) = Reload(league, earned);
            long before = league.Balance;
            long wages = (long)InvokeRegionalCup(league, "MonthlyPayrollOn", due);
            InvokeRegionalCup(ReadRegionalCup(league, "Payroll"), "ProcessDay", due);
            (league, _) = Reload(league, due);
            var payroll = ReadRegionalCup(league, "Payroll");
            var bill = RegionalCupItems(InvokeRegionalCup(payroll, "VisibleStatements", due)).Single();
            var line = RegionalCupItems(ReadRegionalCup(bill, "Salaries")).Single(row => (long)ReadRegionalCup(row, "seasonBonus") > 0);
            Require((int)ReadRegionalCup(line, "bonusMemberId") == reserve.Id && (long)ReadRegionalCup(line, "seasonBonus") == bonus &&
                (long)ReadRegionalCup(bill, "Amount") == wages + bonus && league.Balance == before,
                "The unpaid statement must preserve a single title bonus for the reserve after reload.");
            if (samples != null)
            {
                string file = game == LegacyOpeningConfig.Game.MOBA ? "MobaTitlePay" : "FpsTitlePay";
                WriteFinanceSample(samples, league, file, due);
                return;
            }
            var journal = (Array)InvokeRegionalCup(payroll, "Capture");
            var detached = (Array)ReadRegionalCup(journal.GetValue(0), "salaries");
            int index = Array.FindIndex(RegionalCupItems(detached), item => (long)ReadRegionalCup(item, "seasonBonus") > 0);
            var invalid = detached.GetValue(index);
            invalid.GetType().GetField("seasonBonus").SetValue(invalid, bonus + 1);
            detached.SetValue(invalid, index);
            var empty = Activator.CreateInstance(payroll.GetType(), Internal, null, new object[] { league }, null);
            try
            {
                InvokeRegionalCup(empty, "Restore", journal, due);
                throw new InvalidOperationException("Payroll must reject an amount not present in the signed contract.");
            }
            catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { }

            var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), parent, false);
            mailbox.gameObject.SetActive(true);
            if (!Application.isPlaying)
                InvokeRegionalCup(mailbox, "Awake");
            foreach (int locale in new[] { 0, 1 })
            {
                PlayerPrefs.SetInt(language, locale);
                mailbox.Show(league, due);
                InvokeRegionalCup(mailbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .Single(group => group.name == "Monthly Payroll Mail"), "Open");
                var items = mailbox.GetComponentsInChildren<RectTransform>()
                    .Single(item => item.name == "Original Content_Finance 100").Find("Items");
                var label = reserve.Draft.PlayerIdentity.Nickname + (locale == 0 ? " · 冠军奖" : " · Title bonus");
                var row = items.Cast<Transform>().Single(item => item.gameObject.activeSelf &&
                    item.Find("title").GetComponent<Text>().text == label);
                Require(row.Find("value").GetComponent<Text>().text == "-$" + bonus.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) &&
                    league.Balance == before, "The seventh line shows the reserve's title bonus in both languages.");
            }
            var pay = mailbox.GetComponentsInChildren<Button>().Single(control => control.name == "Confirm Payroll");
            pay.onClick.Invoke();
            pay.onClick.Invoke();
            Object.DestroyImmediate(mailbox.gameObject);
            (league, _) = Reload(league, due);
            InvokeRegionalCup(ReadRegionalCup(league, "Payroll"), "ProcessDay", due);
            var posted = FinanceRows(FinanceReport(league, opening, due)).Single(entry => FinanceKind(entry) == "Payroll");
            Require(Amount(posted, "amount") == -wages - bonus && league.Balance == before - wages - bonus &&
                !(bool)ReadRegionalCup(ReadRegionalCup(league, "Payroll"), "HasPending"),
                "Payment, repeated clicks and reloading the same day must post the title bonus exactly once.");
            var typeOfView = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFinanceView", true);
            var view = Activator.CreateInstance(typeOfView, Internal, null,
                new object[] { parent, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") }, null);
            var finance = (GameObject)ReadRegionalCup(view, "root");
            Button Find(string name) => finance.GetComponentsInChildren<Button>().Single(control => control.name == name);
            foreach (int locale in new[] { 0, 1 })
            {
                PlayerPrefs.SetInt(language, locale);
                InvokeRegionalCup(view, "Show", league, Color.white, due);
                Require(finance.GetComponentsInChildren<Text>().Any(text => text.name == "Player Name Text" &&
                    text.text.StartsWith(locale == 0 ? "替补 · " : "Reserve · ") && text.text.Contains(reserve.Draft.PlayerIdentity.Nickname)),
                    "The reserve has an individual current cost row.");
                Find("Open Season Finance").onClick.Invoke();
                Find("Finance Expense Payroll").onClick.Invoke();
                Find("Finance Transaction 0 2").onClick.Invoke();
                var receipt = finance.GetComponentsInChildren<Transform>().Single(item => item.name == "Payroll Receipt Items");
                var last = receipt.Find("Payroll Receipt Line 6");
                Require(last.Find("title").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname +
                    (locale == 0 ? " · 冠军奖" : " · Title bonus") &&
                    last.Find("value").GetComponent<Text>().text == PublicityTestMoney(-bonus),
                    "Ledger and mailbox must show the same archived bonus recipient and debit.");
                int count = RegionalCupItems(ReadRegionalCup(bill, "Salaries")).Count() + 1;
                var list = receipt.GetComponentInParent<ScrollRect>();
                Require(list != null && list.content == receipt &&
                    receipt.Cast<Transform>().Count(row => row.gameObject.activeSelf) == count &&
                    Mathf.Abs(list.content.rect.height - count * list.viewport.rect.height / 7f) < .05f &&
                    last.gameObject.activeSelf &&
                    finance.GetComponentsInChildren<Text>().Single(text => text.name == "League Receipt Total")
                        .text.Contains(PublicityTestMoney(-wages - bonus)),
                    "Salaries and the archived title bonus must share one scroll with a fixed paid total.");
                Find("Back To Season Report").onClick.Invoke();
                Find("Close Finance").onClick.Invoke();
                Require(league.Balance == before - wages - bonus, "Read-only receipts cannot disburse twice.");
            }
            Object.DestroyImmediate(finance);
        }

        private static void VerifyPayrollPages(Transform parent, string language)
        {
            // Restore a detached month-end statement with distinct values across the page boundary.
            var league = CreateLeague();
            var due = new DateTime(league.OpeningDate.Year, 1, 31);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.FinanceMonthReport, false);
            object source = ReadRegionalCup(CreateLeague(), "Payroll");
            InvokeRegionalCup(source, "ProcessDay", due);
            var journal = (Array)InvokeRegionalCup(source, "Capture");
            object entry = journal.GetValue(0);
            var field = entry.GetType().GetField("salaries");
            var lineType = field.FieldType.GetElementType();
            var lines = Array.CreateInstance(lineType, 9);
            for (int i = 0; i < lines.Length; i++)
            {
                object line = Activator.CreateInstance(lineType);
                lineType.GetField("name").SetValue(line, $"Staff {i}");
                lineType.GetField("salary").SetValue(line, 100L + i);
                lines.SetValue(line, i);
            }
            field.SetValue(entry, lines);
            journal.SetValue(entry, 0);
            InvokeRegionalCup(ReadRegionalCup(league, "Payroll"), "Restore", journal, due);
            var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), parent, false);
            mailbox.gameObject.SetActive(true);
            if (!Application.isPlaying)
                InvokeRegionalCup(mailbox, "Awake");
            void Open()
            {
                mailbox.Show(league, due);
                InvokeRegionalCup(mailbox.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .Single(group => group.name == "Monthly Payroll Mail"), "Open");
                Canvas.ForceUpdateCanvases();
            }
            string Label(string name) => mailbox.GetComponentsInChildren<Text>().Single(item => item.name == name).text;
            Button Control(string name) => mailbox.GetComponentsInChildren<Button>().Single(item => item.name == name);
            Transform Paper() => mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Content_Finance 100");
            string Lines(string field) => string.Join("\n", Paper().Find("Items").Cast<Transform>()
                .Where(row => row.gameObject.activeSelf && row.name != "Payroll Total")
                .Select(row => row.Find(field).GetComponent<Text>().text));
            string Total() => Paper().Find("Items/Payroll Total/value").GetComponent<Text>().text;
            ScrollRect Scroll() => Paper().GetComponentInParent<ScrollRect>();

            long before = league.Balance;
            Open();
            string names = string.Join("\n", Enumerable.Range(0, 9).Select(i => $"Staff {i}"));
            Require(Scroll().verticalNormalizedPosition > .99f && !Control("Previous Payroll Page").interactable &&
                Control("Next Payroll Page").GetComponentInChildren<Text>().text == "末尾" && Lines("title") == names &&
                Label("Payroll Status") == "待确认" && Total() == "-$936" && Label("Payroll Amount").Contains(Total()),
                "Open a continuous statement with the full payment visible above the fold.");
            Control("Next Payroll Page").onClick.Invoke();
            Require(Scroll().verticalNormalizedPosition < .01f && Lines("title") == names &&
                Lines("value") == string.Join("\n", Enumerable.Range(100, 9).Select(value => "-$" + value)) &&
                !Control("Next Payroll Page").interactable && Total() == "-$936",
                "Jumping to the bottom must preserve every salary and the entire month's total.");
            PlayerPrefs.SetInt(language, 1);
            Open();
            Require(Scroll().verticalNormalizedPosition > .99f && Paper().Find("title/Text").GetComponent<Text>().text == $"January {due.Year} payroll" &&
                Control("Next Payroll Page").GetComponentInChildren<Text>().text == "Bottom" &&
                Control("Confirm Payroll").transform.GetChild(0).GetComponent<Text>().text == "Pay now" && Label("Payroll Status") == "Pending" &&
                league.Balance == before, "Reopening in English starts at the top without charging.");
            Control("Next Payroll Page").onClick.Invoke();
            var pay = Control("Confirm Payroll");
            pay.onClick.Invoke();
            pay.onClick.Invoke();
            Require(Scroll().verticalNormalizedPosition < .01f && Label("Payroll Status") == "Paid" &&
                pay.gameObject.activeSelf && !pay.interactable && !pay.transform.GetChild(1).gameObject.activeSelf &&
                pay.transform.GetChild(0).GetComponent<Text>().text == "Paid" && league.Balance == before - 936, "Charge the full payroll only once.");
            PlayerPrefs.SetInt(language, 0);
            Open();
            Require(Label("Payroll Status") == "已支付" && league.Balance == before - 936,
                "The paid statement must survive a language change.");
        }

        private static object FinanceReport(LegacyOpeningLeague league, DateTime start, DateTime day) =>
            InvokeRegionalCup(ReadRegionalCup(league, "FinanceLedger"), "Report", start, day);

        private static long Amount(object report, string property) => (long)ReadRegionalCup(report, property);
        private static object[] FinanceRows(object report) => RegionalCupItems(ReadRegionalCup(report, "Entries")).ToArray();
        private static string FinanceKind(object row) => ReadRegionalCup(row, "kind").ToString();
    }
}
