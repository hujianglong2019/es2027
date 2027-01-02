using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Terms = ESportsClub.Club.LegacyOpeningContracts.Terms;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningContractMarketValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static IEnumerator ValidateListedTransferFilters(bool screensOnly = false, bool renewalsOnly = false)
        {
            var canvas = new GameObject("Listed transfer validation", typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            const string key = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(key);
            int language = PlayerPrefs.GetInt(key);
            try
            {
                var settings = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true);
                var format = settings.GetMethod("FormatContractSeasons", BindingFlags.Static | BindingFlags.NonPublic);
                string Term(int count) => (string)format.Invoke(null, new object[] { count });
                foreach (int locale in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt(key, locale);
                    Check(Term(1) == (locale == 1 ? "1 season" : "1 赛季") &&
                        Term(2) == (locale == 1 ? "2 seasons" : "2 赛季"),
                        "Signing and renewal terms must keep the season count when switching languages.");
                }
                foreach (LegacyOpeningConfig.Game game in Enum.GetValues(typeof(LegacyOpeningConfig.Game)))
                {
                    var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                    var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
                    var club = new LegacyOpeningLeague.ClubIdentity("Market Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
                    if (renewalsOnly)
                    {
                        ValidateSquadListings(home, CreateClub(config, club, 1729), true);
                        ValidateSquadListings(home, CreateClub(config, club, 1729), false);
                        var renew = ValidateRenewalLineup(home, config, club);
                        while (renew.MoveNext())
                            yield return renew.Current;
                        Object.DestroyImmediate(home.gameObject);
                        yield return null;
                        continue;
                    }
                    ValidateArrivalLetters(canvas, CreateClub(config, club, 1729));
                    ValidateMarketDispatch(home, CreateClub(config, club, 1729), config);
                    if (screensOnly)
                    {
                        ValidateFreeAgentFilters(home, CreateClub(config, club, 1729));
                        ValidatePlannedSigning(home, CreateClub(config, club, 1729));
                        ValidateMarketLineup(home, CreateClub(config, club, 1729));
                        ValidatePlannedTransfer(home, CreateClub(config, club, 1729));
                        ValidateScoutMailSigning(home, CreateClub(config, club, 1729));
                        Object.DestroyImmediate(home.gameObject);
                        yield return null;
                        continue;
                    }
                    Debug.Log($"Market {game}: listed offers.");
                    var validation = ValidateFilters(home, CreateClub(config, club, 1729));
                    while (validation.MoveNext())
                        yield return validation.Current;
                    Debug.Log($"Market {game}: lineups and scouting.");
                    ValidateMarketLineup(home, CreateClub(config, club, 1729));
                    ValidateScoutedTransfer(home, CreateClub(config, club, 1729));
                    ValidateDirectTransfer(home, CreateClub(config, club, 1729));
                    Debug.Log($"Market {game}: cross-division approaches.");
                    ValidateCrossDivisionApproach(home, config, club);
                    ValidatePromotedScouting(home, CreateClub(config, club, 1729));
                    if (game == LegacyOpeningConfig.Game.MOBA)
                    {
                        ValidateVisitingListing(home, CreateClub(config, club, 1729));
                        ValidateVisitingBuyerReport(home, CreateClub(config, club, 1729));
                    }
                    Debug.Log($"Market {game}: free agents and planned signings.");
                    ValidateFreeAgentFilters(home, CreateClub(config, club, 1729));
                    ValidatePlannedSigning(home, CreateClub(config, club, 1729));
                    ValidatePlannedTransfer(home, CreateClub(config, club, 1729));
                    ValidateSquadListings(home, CreateClub(config, club, 1729), true);
                    ValidateSquadListings(home, CreateClub(config, club, 1729), false);
                    Debug.Log($"Market {game}: publicity and vacancies.");
                    ValidatePublicityTransfer(home, config, club);
                    ValidateVacantMarketSlot(home, CreateClub(config, club, 1729));
                    ValidateScoutMailSigning(home, CreateClub(config, club, 1729));
                    Debug.Log($"Market {game}: renewals.");
                    var renewals = ValidateRenewalLineup(home, config, club);
                    while (renewals.MoveNext())
                        yield return renewals.Current;
                    Object.DestroyImmediate(home.gameObject);
                }
                if (!screensOnly)
                    Run(canvas);
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(key, language);
                else
                    PlayerPrefs.DeleteKey(key);
                Object.DestroyImmediate(canvas.gameObject);
            }
        }

        internal static void Run(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Market Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
            try
            {
                ValidateTransfer(home, CreateClub(config, club, 1729));
                var league = Enumerable.Range(1729, 16).Select(seed => CreateClub(config, club, seed))
                    .First(state => (int)Read(Read(state, "Recruitment"), "PlayerImpression") >= -5);
                ValidateRenewal(home, league);
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            Debug.Log("Original listed transfers and in-season MOBA contract renewal validated.");
        }

        public static void RunMarketRoster()
        {
            foreach (var game in new[] { LegacyOpeningConfig.Game.MOBA, LegacyOpeningConfig.Game.FPS })
            {
                var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
                var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
                var league = CreateClub(config, club, 1729);
                var day = league.OpeningDate;
                var market = Read(league, "ContractMarket");
                var table = league.GetStandings(day);
                bool Ranked(int limit) => (bool)Invoke(market, "LeagueRankMet", day, 2, limit, 0);
                Check(table.Rows.Single(row => row.IsPlayer).Wins == 0 && !Ranked(6) &&
                    !Ranked(table.Rows.Count - 1) && Ranked(table.Rows.Count),
                    "An opening placeholder cannot fulfill a rank claim. Whole-division membership remains valid.");
                object[] Pool(string method) => ((IEnumerable)Invoke(market, method, day)).Cast<object>().ToArray();
                int Id(object offer) => ((Member)Read(offer, "Player")).Id;
                var local = Pool("Listings");
                var direct = Pool("DirectOffers");
                var auctions = (System.Collections.Generic.HashSet<int>)Invoke(market, "ListedAiReserves", day);
                var listed = Pool("AllListings");
                Check(auctions.SetEquals(listed.Select(Id)) && auctions.Count == listed.Length &&
                    local.Length < listed.Length && local.All(row => listed.Contains(row)),
                    "All players must include other tiers without changing local quotes.");
                var ownIds = ((IEnumerable)Read(league, "AllPlayerMembers")).Cast<Member>().Select(p => p.Id).ToArray();
                var freeIds = ((IEnumerable)Invoke(Read(league, "Recruitment"), "Market", day)).Cast<object>()
                    .Select(agent => (int)Invoke(league, "RecruitedMemberId", Read(agent, "Sequence"))).ToArray();
                int own = ownIds.Length, free = freeIds.Length;
                int expected = game == LegacyOpeningConfig.Game.MOBA ? 2400 : 1920;
                Debug.Log($"Market roster {game}: tier={local.Length} auctions={auctions.Count} direct={direct.Length} squad={own} free={free}");
                Check(local.All(offer => auctions.Contains(Id(offer))) && direct.All(offer => !auctions.Contains(Id(offer))) &&
                    direct.Length + auctions.Count + own + free == expected &&
                    direct.Select(Id).Concat(auctions).Concat(ownIds).Concat(freeIds).Distinct().Count() == expected,
                    "Opening market membership differs from the original pool.");

                var lower = listed.First(row => (int)Read(row, "SellerLevel") == 1 && (long)Read(row, "Cash") < league.Balance);
                var upper = listed.First(row => (int)Read(row, "SellerLevel") == 4);
                int Cost(object row) => (int)Invoke(market, "CupPointsFor", row, day);
                Invoke(league, "EarnCupPoints", Math.Max(Cost(lower), Cost(upper)));
                long before = league.Balance, fee = (long)Read(Invoke(market, "FeeFor", lower, day), "Cash");
                int points = league.CupPoints, cost = Cost(lower), id = Id(lower);
                Check(!(bool)Invoke(market, "MeetsTransferRequirement", upper, day) &&
                    !(bool)Invoke(market, "TryBuy", upper, day) && before == league.Balance && points == league.CupPoints,
                    "All players must not bypass the seller's league requirement.");
                var scouting = Read(league, "Scouting");
                int visitor = Id(upper);
                Check(!local.Contains(upper) && !(bool)Invoke(scouting, "IsRival", visitor) &&
                    (bool)Invoke(scouting, "InvestigateRival", visitor, day, 0) &&
                    !(bool)Invoke(scouting, "InvestigateRival", visitor, day, 0) &&
                    !(bool)Invoke(scouting, "InvestigateRival", ownIds[0], day, 0) &&
                    !(bool)Invoke(scouting, "InvestigateRival", freeIds[0], day, 0) &&
                    (int)Invoke(scouting, "ActiveCount", day) == 1 && before == league.Balance && points == league.CupPoints,
                    "An off-tier auction can be scouted once even when the club cannot buy the player.");
                Check(Invoke(market, "FindOffer", ((Member)Read(lower, "Player")).TeamId, id, day) == lower &&
                    !local.Contains(lower) && !(bool)Read(lower, "Direct") && (bool)Invoke(market, "TryBuy", lower, day) &&
                    !(bool)Invoke(market, "TryBuy", lower, day), "A lower-tier auction must be quoted and settled exactly once.");
                var restored = Restore(league, day);
                Check(Invoke(Read(restored, "Scouting"), "ActiveInvestigator", visitor, day, false) != null,
                    "The investigation of the other auction must survive the purchase and reload.");
                foreach (var state in new[] { league, restored })
                    Check(state.Balance == before - fee && state.CupPoints == points - cost &&
                        ((IEnumerable)Read(state, "AllPlayerMembers")).Cast<Member>().Count(player => player.Id == id) == 1 &&
                        !((IEnumerable)Invoke(Read(state, "ContractMarket"), "AllListings", day)).Cast<object>().Any(row => Id(row) == id),
                        "An off-tier auction must retain its fee, points and signed player after restore.");
            }
            Debug.Log("Opening market membership passed.");
        }

        private static LegacyOpeningLeague CreateClub(LegacyOpeningConfig config, LegacyOpeningLeague.ClubIdentity club, int seed)
        {
            var league = new LegacyOpeningLeague(config, club, gameSeed: seed, unitySeed: 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.ConfirmTeam();
            return league;
        }

        private static object[] ArrivalLetters(LegacyOpeningLeague league, DateTime day) =>
            ((IEnumerable)Invoke(league, "ArrivalLettersOn", day)).Cast<object>().ToArray();

        private static void ValidateArrivalLetters(Canvas canvas, LegacyOpeningLeague league)
        {
            var day = league.OpeningDate;
            var market = Read(league, "Recruitment");
            var choice = Activator.CreateInstance(market.GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                Members, null, new object[] { 3, 3, 0, 0 }, null);
            var players = ((IEnumerable)Invoke(market, "Market", day)).Cast<object>().Take(3).ToArray();
            bool Sign(int index) => (bool)Invoke(market, "TrySign", players[index], day, choice);
            league.Settings.SetEmailEnabled(Email.PlayerEmail, false);
            Check(Sign(0) && ArrivalLetters(league, day).Length == 0, "A blocked signing must not generate mail.");
            league.Settings.SetEmailEnabled(Email.PlayerEmail, true);
            league.Settings.SetEmailAutoConfirmed(Email.PlayerEmail, true);
            Check(Sign(1) && !Sign(1) && Sign(2), "Two signings and a repeated confirmation.");
            int[] expected = Reserves(league).Skip(1).Reverse().Select(player => player.Id).ToArray();
            var checkpoint = Invoke(league, "CaptureCheckpoint", day);
            var json = JsonUtility.ToJson(checkpoint);
            var old = System.Text.RegularExpressions.Regex.Replace(json, @"""arrivalLetters"":\[[^\]]*\],", "");
            Check(!old.Contains("arrivalLetters"), "The previous save has no arrival journal.");
            var legacy = ((LegacyOpeningLeague League, DateTime Day))Invoke(JsonUtility.FromJson(old, checkpoint.GetType()), "Restore");
            Check(Reserves(legacy.League).Length == 3 && ArrivalLetters(legacy.League, day).Length == 0,
                "Do not create letters by replaying old signings.");
            var duplicate = (Array)Read(checkpoint, "arrivalLetters");
            duplicate.SetValue(duplicate.GetValue(0), 1);
            try
            {
                Invoke(legacy.League, "RestoreArrivalLetters", duplicate, day);
                Check(false, "Reject duplicate 405 letters for the same signing.");
            }
            catch (TargetInvocationException exception) when (exception.InnerException is System.IO.InvalidDataException)
            {
                Check(ArrivalLetters(legacy.League, day).Length == 0, "Reject the entire invalid arrival journal.");
            }

            var current = Restore(league, day);
            var letters = ArrivalLetters(current, day);
            Check(letters.Select(item => ((Member)Read(item, "Player")).Id).SequenceEqual(expected) &&
                letters.All(item => !(bool)Read(item, "Read")) && !(bool)Read(current, "MandatoryClubMailPending") &&
                ArrivalLetters(current, day.AddDays(30)).Length == 2 && ArrivalLetters(current, day.AddDays(31)).Length == 0,
                "405 is informational, newest first, and retained for thirty days.");
            int unread = (int)Read(current, "UnreadMailCount");
            foreach (int locale in new[] { 0, 1 })
            {
                PlayerPrefs.SetInt("ESC2027.Language", locale);
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                try
                {
                    home.Show(current);
                    var email = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
                    var open = (Button)Read(email, "button");
                    Check(open.IsInteractable() && home.GetComponentInChildren<LegacyOpeningMailbox>() == null,
                        "A new signing must leave the manager free to open mail from the club bar.");
                    open.onClick.Invoke();
                    var inbox = home.GetComponentsInChildren<LegacyOpeningMailbox>().Single();
                    var filter = (Dropdown)Read(inbox, "category");
                    filter.value = 5;
                    Button MailButton(string name) => inbox.GetComponentsInChildren<Button>().Single(b => b.name == name);
                    foreach (var letter in ArrivalLetters(current, day))
                    {
                        var player = (Member)Read(letter, "Player");
                        var group = (LegacyOpeningMailGroup)((IDictionary)Read(inbox, "arrivalGroups"))[letter];
                        var row = (RectTransform)Read(group, "Row");
                        Check(row.gameObject.activeInHierarchy, "The original transfer filter includes the player letter.");
                        row.GetComponent<Button>().onClick.Invoke();
                        var identity = player.Draft.PlayerIdentity;
                        string title = string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname;
                        Check((string)Read(group, "Subject") == (locale == 0 ? "新选手加入" : "New Player Joined") &&
                            (string)Read(group, "From") == identity.Name && (bool)Read(letter, "Read") &&
                            ((Text)Read(inbox, "retirementText")).text.Contains(locale == 0 ? "我是" + identity.Name : "I'm " + identity.Name) &&
                            MailButton("Close Arrival Sidebar").transform.parent.Find("Title/Arrival Member Name").GetComponent<Text>().text == title,
                            "The letter, sender and side panel must reference the same new signing.");
                        var card = MailButton("Close Arrival Sidebar").transform.parent;
                    var controls = card.GetComponentsInChildren<Button>();
                    Check(controls.Any(button => button.name == "editBtn" && button.IsInteractable()) &&
                          new[] { "btnSell", "btnRenewal", "btnTerminate" }.All(name =>
                              controls.Any(button => button.name == name && button.transform.parent.name == "contractSelf")),
                        "A player who still belongs to the club can be edited and managed from the arrival letter.");
                    MailButton("Close Arrival Sidebar").onClick.Invoke();
                        MailButton("Open Departure Player").onClick.Invoke();
                        Check(MailButton("Close Arrival Sidebar").transform.parent.Find("Title/Arrival Member Name").GetComponent<Text>().text ==
                            title, "Reopen the same signing without changing the letter.");
                    }
                    var close = (Button)Read(inbox, "close");
                    close.onClick.Invoke();
                    Check(!inbox.gameObject.activeSelf && ((Text)Read(email, "unread")).text == (unread - 2).ToString(),
                        "Closing the mailbox must leave the updated count on the club bar.");
                    open.onClick.Invoke();
                    Check(inbox.gameObject.activeInHierarchy && ((IDictionary)Read(inbox, "arrivalGroups")).Count == 2,
                        "Reopening the inbox must retain both letters without duplicating them.");
                    close.onClick.Invoke();
                }
                finally { Object.DestroyImmediate(home.gameObject); }
                current = Restore(current, day);
                Check(ArrivalLetters(current, day).Length == 2 && ArrivalLetters(current, day).All(item => (bool)Read(item, "Read")) &&
                    (int)Read(current, "UnreadMailCount") == unread - 2 && current.Balance == league.Balance,
                    "Reloading the read letters cannot reissue mail or charge another signing fee.");
            }
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            Debug.Log($"Market {league.GameType}: player arrival mail validated in Chinese and English.");
        }

        private static void ValidateTransfer(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var model = Read(league, "ContractMarket");
            var day = league.OpeningDate;
            Check(day == new DateTime(2017, 1, 19) &&
                (bool)Invoke(model, "WindowOpen", new DateTime(2017, 1, 30)) &&
                !(bool)Invoke(model, "WindowOpen", new DateTime(2017, 1, 31)) &&
                !(bool)Invoke(model, "WindowOpen", new DateTime(2017, 6, 30)) &&
                (bool)Invoke(model, "WindowOpen", new DateTime(2017, 7, 1)),
                "Authentic listing windows include the real opening date and reopen on July 1.");
            var listings = ((IEnumerable)Invoke(model, "Listings", day)).Cast<object>().ToArray();
            Check(listings.Length > 0, "Original clubs can list reserves in January.");
            var quote = listings[0];
            var seller = (LegacyOpeningLeague.LeagueTeam)Read(quote, "Seller");
            var player = (Member)Read(quote, "Player");
            var points = (int)Read(quote, "CupPoints");
            var cash = (long)Read(quote, "Cash");
            Check(points > 0 && cash > 0 && seller.Members.Skip(5).Contains(player), "The posted price, points, and reserve origin are real.");

            ShowMarket(home, league, day, "Open Listed Transfers");
            Click(home, "Contract Candidate");
            Check(Control<Text>(home, "Listed Name").text == player.Draft.PlayerIdentity.Nickname &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Contract Transaction"),
                "Open the listed player's profile before showing payment controls.");
            Click(home, "Back To Listing");
            var confirmation = ButtonByName(home, "Confirm Contract Transaction");
            Check(!confirmation.IsInteractable() && !(bool)Invoke(model, "TryBuy", quote, day),
                "A zero-point opening cannot buy a listed player.");
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            Check(Control<Text>(home, "Contract Costs").text.Contains(english ? $"required: {points} · Available: 0" : $"需 {points} · 现有 0") &&
                Control<Text>(home, "Contract Status").text.Contains(english ? "Not enough cup points" : "杯赛积分不足") &&
                Control<Text>(home, "Contract Status").text.Contains(english ? $"need {points} more cup point" : $"还差 {points} 杯赛积分"),
                "The transfer screen must explain the points shortfall before purchase.");
            Click(home, "Review Transfer Terms");
            var review = Control<RectTransform>(home, "UIContractTransfer");
            Check(!ButtonByName(home, "Accept Listed Transfer").IsInteractable() &&
                review.Find("CostRequire/ItemCup/item/NotEnough").GetComponent<Text>().text ==
                    (english ? $"Short by {points}" : $"还差 {points}") &&
                review.Find("Team/attitude/Image").GetComponent<Image>().sprite.name == "face_3",
                "The original transfer dialog remains readable with a disabled offer and the actual shortfall.");
            ButtonByName(home, "Accept Listed Transfer").onClick.Invoke();
            Click(home, "Close Transfer Terms");
            Check(league.Balance == league.InitialFunds && Reserves(league).Length == 0 &&
                !confirmation.IsInteractable(), "A blocked review cannot charge through an invoked button.");
            Invoke(league, "EarnCupPoints", points);
            Check(!(bool)Invoke(model, "TryBuy", quote, new DateTime(2017, 1, 31)), "Points never bypass the window.");
            ShowMarket(home, league, day, "Open Listed Transfers");
            Click(home, "Open Listed Transfer Filters");
            Control<Dropdown>(home, "Listed Filter Kind").value = 1;
            Control<InputField>(home, "Listed Filter First").text = (day.Year - player.Draft.PlayerIdentity.BirthDate.Year).ToString();
            Click(home, "Apply Listed Transfer Filters");
            Click(home, "Contract Candidate");
            Click(home, "Back To Listing");
            Click(home, "Confirm Contract Transaction");
            confirmation.onClick.Invoke();

            var moved = Reserves(league).Single();
            var sellerAfter = league.Teams.Single(team => team.Id == seller.Id);
            Check(moved.Id == player.Id && moved.Contract.StartDate == player.Contract.StartDate &&
                moved.Contract.EndDate == player.Contract.EndDate && moved.Contract.MonthlySalary == player.Contract.MonthlySalary,
                "Transfer carries the existing contract and signed player.");
            Check(league.Balance == league.InitialFunds - cash && league.CupPoints == 0 &&
                !(bool)Invoke(model, "TryBuy", quote, day), "Cash and points are paid exactly once.");
            Check(sellerAfter.Members.Count == seller.Members.Count &&
                sellerAfter.Members.Take(5).SequenceEqual(seller.Members.Take(5)) &&
                sellerAfter.Members.All(member => member.Id != player.Id) &&
                sellerAfter.Members[^1].Draft.TemplateId == player.Draft.TemplateId,
                "The other club replenishes its reserve from the actual player template.");
            var summer = new DateTime(2017, 7, 1);
            var summerListings = ((IEnumerable)Invoke(model, "Listings", summer)).Cast<object>().ToArray();
            Check(summerListings.Length > 0 && summerListings.All(item => ((Terms)Read(item, "Contract")).EndDate >= summer),
                "Summer purchase offers carry an active selling contract, including AI automatic renewals.");
            var restored = Restore(league, day);
            Check(restored.Balance == league.Balance && restored.CupPoints == 0 &&
                Reserves(restored).Single().Id == player.Id &&
                restored.Teams.Single(team => team.Id == seller.Id).Members.Select(member => member.Id)
                    .SequenceEqual(sellerAfter.Members.Select(member => member.Id)),
                "Transfer, replacement and both expenses replay once when reopening v1.");
        }

        private static IEnumerator ValidateFilters(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var day = league.OpeningDate;
            var market = Read(league, "ContractMarket");
            var listings = ((IEnumerable)Invoke(market, "Listings", day)).Cast<object>().ToArray();
            Member Player(object quote) => (Member)Read(quote, "Player");
            var players = listings.Select(Player).ToArray();
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            string[] positions = fps ? new[] { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" } :
                new[] { "Top", "Jungle", "Mid", "Adc", "Support" };
            var sample = players.FirstOrDefault(player => player.Draft.Positions.Count > 1) ?? players.First();
            string role = sample.Draft.Positions.Last();
            int age = day.Year - sample.Draft.PlayerIdentity.BirthDate.Year;

            void CheckRows(Func<object, bool> match, string message)
            {
                var expected = listings.Where(match).Select(Player).ToArray();
                var shown = home.GetComponentsInChildren<Button>().Where(button => button.name == "Contract Candidate")
                    .ToArray();
                Check(shown.Length == Math.Min(10, expected.Length) &&
                    shown.Zip(expected, (button, player) =>
                        button.transform.Find("nickName").GetComponent<Text>().text == player.Draft.PlayerIdentity.Nickname &&
                        button.transform.Find("Age").GetComponent<Text>().text == (day.Year - player.Draft.PlayerIdentity.BirthDate.Year).ToString() &&
                        !string.IsNullOrWhiteSpace(button.transform.Find("Position/Position1/Text").GetComponent<Text>().text))
                        .All(value => value) &&
                    Control<Text>(home, "Listed Transfer Filter Result").text == $"符合条件 {expected.Length} 人",
                    $"{league.GameType}: {message}");
            }

            ShowMarket(home, league, day, "Open Listed Transfers");
            Click(home, "Open Listed Transfer Filters");
            yield return null;
            var position = Control<Dropdown>(home, "Listed Filter Option");
            Check(position.options[0].text == (fps ? "突破手" : "上单"), "Use the correct game's position choices.");
            position.Show();
            Check(position.transform.Find("Dropdown List") != null, "The position dropdown must open its actual choices.");
            position.Hide();
            position.value = Array.IndexOf(positions, role);
            Click(home, "Save Listed Transfer Condition");
            Control<Dropdown>(home, "Listed Filter Kind").value = 1;
            Control<Dropdown>(home, "Listed Filter Comparison").value = 4;
            Control<InputField>(home, "Listed Filter First").text = age.ToString();
            Control<InputField>(home, "Listed Filter Last").text = (age - 1).ToString();
            Click(home, "Apply Listed Transfer Filters");
            Check(Control<Text>(home, "Listed Filter Error").text.Length > 0, "Reject an inverted age range before changing the list.");
            Control<InputField>(home, "Listed Filter Last").text = age.ToString();
            Click(home, "Apply Listed Transfer Filters");
            CheckRows(row => Player(row).Draft.Positions.Contains(role) && day.Year - Player(row).Draft.PlayerIdentity.BirthDate.Year == age,
                "An inclusive age range and position include both primary and secondary roles.");
            var firstMatch = players.First(player => player.Draft.Positions.Contains(role) &&
                day.Year - player.Draft.PlayerIdentity.BirthDate.Year == age);
            Click(home, "Follow Listed Player");
            Click(home, "Toggle Followed Listings");
            CheckRows(row => Player(row).Id == firstMatch.Id, "Followed only intersects the applied filters.");
            Click(home, "Contract Candidate");
            Click(home, "Close Listed Profile");
            Click(home, "Follow Listed Player");
            CheckRows(_ => false, "Unfollowing the last result clears the page.");
            Check(Control<Text>(home, "Contract Details").text.Contains("清除关注筛选") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Contract Transaction"),
                "Explain the empty list and prevent buying a hidden selection.");
            Click(home, "Toggle Followed Listings");

            var nation = sample.Draft.PlayerIdentity.Nation;
            var nationConfig = Read(league, "IdentityEditConfig");
            var nations = ((IEnumerable)Read(nationConfig, "Nations")).Cast<object>().ToArray();
            string NationName(object entry) => (string)Invoke(nationConfig, "DisplayNation", Read(entry, "Code"), Read(entry, "Name"));
            var selectedNation = nations.Single(entry => (string)Read(entry, "Code") == nation);
            int minimumSkill = (int)Math.Ceiling(sample.Draft.Abilities[0]);
            var division = (LegacyOpeningConfig)Read(listings[0], "Division");

            void Add(int kind, int comparison, int option = 0, string number = null, bool or = false)
            {
                Control<Dropdown>(home, "Listed Filter Kind").value = kind;
                Control<Dropdown>(home, "Listed Filter Comparison").value = comparison;
                if (kind != 1 && kind != 3)
                    Control<Dropdown>(home, "Listed Filter Option").value = option;
                if (number != null)
                    Control<InputField>(home, "Listed Filter First").text = number;
                Control<Dropdown>(home, "Listed Filter Join").value = or ? 1 : 0;
                Click(home, "Save Listed Transfer Condition");
            }

            Click(home, "Open Listed Transfer Filters");
            string[] NationOptions() => Control<Dropdown>(home, "Listed Filter Option").options
                .Take(nations.Length).Select(item => item.text).ToArray();
            Control<Dropdown>(home, "Listed Filter Kind").value = 2;
            var chineseNations = NationOptions();
            int nationIndex = Array.IndexOf(chineseNations, NationName(selectedNation));
            Check(chineseNations.SequenceEqual(nations.Select(NationName).OrderBy(name => name, StringComparer.Ordinal)) &&
                chineseNations.Contains("中国") && nationIndex >= 0, "Sort the Chinese menu by its visible nation names.");
            Add(2, 0, nationIndex, or: true);
            Add(4, 0, number: minimumSkill.ToString(CultureInfo.InvariantCulture));
            var leagueIds = ((IEnumerable)Read(league, "MarketLeagueIds")).Cast<int>().ToArray();
            Check(leagueIds.Length == (fps ? 16 : 20) && leagueIds.Distinct().Count() == leagueIds.Length,
                "All domestic and overseas leagues must remain selectable.");
            Add(5, 0, Array.IndexOf(leagueIds, division.LeagueId));
            Add(6, 0, 2);
            Check(Control<Text>(home, "Filter Pages").text == "2 / 2", "Conditions extend beyond one page.");
            Click(home, "Apply Listed Transfer Filters");
            CheckRows(row => { var player = Player(row); return ((player.Draft.Positions.Contains(role) &&
                day.Year - player.Draft.PlayerIdentity.BirthDate.Year == age) || player.Draft.PlayerIdentity.Nation == nation) &&
                player.Draft.Abilities[0] >= minimumSkill && ((LegacyOpeningConfig)Read(row, "Division")).LeagueId == division.LeagueId; },
                "Ordered conditions combine nationality, ability, league and contract with the first two rules.");

            Click(home, "Open Listed Transfer Filters");
            Control<Toggle>(home, "Toggle Listed Filter 1").isOn = false;
            Click(home, "Move Listed Filter Down 2");
            Click(home, "Remove Listed Filter 4");
            Click(home, "New Listed Transfer Condition");
            Add(3, 1, number: "0");
            Click(home, "Apply Listed Transfer Filters");
            bool MatchesSavedFilters(object row) { var player = Player(row); return (player.Draft.Positions.Contains(role) &&
                player.Draft.Abilities[0] >= minimumSkill || player.Draft.PlayerIdentity.Nation == nation) &&
                (long)Invoke(market, "ListedPlayerValue", row, day) == 0; }
            CheckRows(MatchesSavedFilters,
                "Reordered, disabled and removed rules update the selection. Unknown value compares as zero.");

            var restored = Restore(league, day);
            var restoredMarket = Read(restored, "ContractMarket");
            string[] SavedRules() => ((IEnumerable)Invoke(restoredMarket, "CaptureFilters")).Cast<object>()
                .Select(item => JsonUtility.ToJson(item)).ToArray();
            var originalRules = SavedRules();
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            ShowMarket(home, restored, day, "Open Listed Transfers");
            Check(Control<Text>(home, "Listed Transfer Filter Result").text == $"Players found: {listings.Count(MatchesSavedFilters)}",
                "Switching language must preserve the restored market results.");
            Click(home, "Open Listed Transfer Filters");
            Check(Control<Dropdown>(home, "Listed Filter Kind").options[0].text == "Position" &&
                Control<Dropdown>(home, "Listed Filter Option").options[0].text == (fps ? "Entry Fragger" : "Top") &&
                ButtonByName(home, "Edit Listed Filter 0").GetComponentInChildren<Text>().text.StartsWith("Roles include ", StringComparison.Ordinal),
                "Stored position keys and the live option list must both follow English.");
            Click(home, "Edit Listed Filter 3");
            var englishNations = NationOptions();
            int englishIndex = Array.IndexOf(englishNations, NationName(selectedNation));
            Check(englishNations.SequenceEqual(nations.Select(NationName).OrderBy(name => name, StringComparer.Ordinal)) &&
                englishIndex >= 0 && Control<Dropdown>(home, "Listed Filter Option").value == englishIndex &&
                ButtonByName(home, "Edit Listed Filter 3").GetComponentInChildren<Text>().text.Contains(englishNations[englishIndex]),
                "A restored nation filter must retain the same code and use English in both the editor and summary.");
            Click(home, "Cancel Listed Transfer Filters");
            Check(originalRules.SequenceEqual(SavedRules()), "Displaying translated filters cannot rewrite a saved search.");
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            ShowMarket(home, restored, day, "Open Listed Transfers");
            CheckRows(MatchesSavedFilters, "The applied ordered search and disabled conditions survive reopening the career.");
            Click(home, "Open Listed Transfer Filters");
            Click(home, "Edit Listed Filter 3");
            Check(NationOptions().SequenceEqual(chineseNations) && Control<Dropdown>(home, "Listed Filter Option").value == nationIndex,
                "Switching back must preserve the selected nation in both games.");
            Control<Toggle>(home, "Toggle Listed Filter 1").isOn = true;
            Click(home, "Cancel Listed Transfer Filters");
            CheckRows(MatchesSavedFilters, "Cancelling an edit preserves the applied search.");

            Click(home, "Open Listed Transfer Filters");
            Add(1, 0, number: "999");
            Click(home, "Apply Listed Transfer Filters");
            CheckRows(_ => false, "A filter with no matches leaves a valid empty page.");
            Check(!ButtonByName(home, "Next Contract Page").IsInteractable(), "An empty filtered page cannot advance.");
            Click(home, "Open Listed Transfer Filters");
            Click(home, "Clear Listed Transfer Filters");
            CheckRows(_ => true, "Clearing restores the original listing order.");

            string region = sample.Draft.PlayerIdentity.Region.Trim();
            bool InRegion(object row) => Player(row).Draft.PlayerIdentity.Region?.Trim() == region;
            Click(home, "Open Listed Transfer Filters");
            Control<Dropdown>(home, "Listed Filter Kind").value = 2;
            var countries = Control<Dropdown>(home, "Listed Filter Option");
            countries.value = nationIndex;
            var regions = Control<Dropdown>(home, "Listed Filter Region");
            string regionLabel = LegacyRegionLabels.Display(nation, region);
            int area = regions.options.FindIndex(item => item.text == regionLabel);
            Check(area > 0 && regions.options[0].text == "全部地区", "Nation search starts with the entire country.");
            Check(regions.transform.Find("Arrow").GetComponent<Image>().sprite.name == "btn_arrow3" &&
                regions.template.Find("Viewport/Content/Item/Item Checkmark").GetComponent<Image>().sprite.name == "select",
                "Regional choices use the original transfer filter arrow and checkmark.");
            regions.value = area;
            countries.value = (nationIndex + 1) % nations.Length;
            Check(regions.value == 0, "A country change clears the previous region.");
            countries.value = nationIndex;
            regions.value = area;
            Control<Dropdown>(home, "Listed Filter Comparison").value = 1;
            Check(Control<Text>(home, "Listed Filter Unit").text.Contains("同名地区"), "Explain the legacy exclusion.");
            Click(home, "Apply Listed Transfer Filters");
            CheckRows(row => Player(row).Draft.PlayerIdentity.Nation == nation || !InRegion(row),
                "The original exclusion retains home players and removes only foreign regions with the same name.");
            Click(home, "Open Listed Transfer Filters");
            Click(home, "Edit Listed Filter 0");
            Control<Dropdown>(home, "Listed Filter Comparison").value = 0;
            Click(home, "Apply Listed Transfer Filters");
            CheckRows(row => Player(row).Draft.PlayerIdentity.Nation == nation && InRegion(row),
                "Both country and region must match.");
            Click(home, "Contract Candidate");
            var listedSide = Control<RectTransform>(home, "Transfer Player Side");
            Check(listedSide.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Origin")
                    .text.EndsWith(regionLabel, StringComparison.Ordinal),
                "The profile shows the player's region.");
            Click(home, "Back To Listing");
            Check(Control<Text>(home, "Contract Details").text.Contains(regionLabel), "The quote retains the region.");
            var nextDay = day.AddDays(1);
            Invoke(restored, "AdvanceManagementDay", nextDay);
            var reopened = Restore(restored, nextDay);
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            ShowMarket(home, reopened, nextDay, "Open Listed Transfers");
            Click(home, "Open Listed Transfer Filters");
            Click(home, "Edit Listed Filter 0");
            var savedArea = Control<Dropdown>(home, "Listed Filter Region");
            string englishRegion = LegacyRegionLabels.Display(nation, region);
            Check(englishRegion != regionLabel && savedArea.options[0].text == "All regions" &&
                savedArea.options[savedArea.value].text == englishRegion &&
                ButtonByName(home, "Edit Listed Filter 0").GetComponentInChildren<Text>().text.EndsWith(englishRegion, StringComparison.Ordinal),
                "The regional rule survives a day change, checkpoint and language switch.");
            savedArea.value = 0;
            Click(home, "Cancel Listed Transfer Filters");
            Click(home, "Open Listed Transfer Filters");
            Click(home, "Edit Listed Filter 0");
            Check(Control<Dropdown>(home, "Listed Filter Region").value > 0, "Cancel preserves the region.");
            Click(home, "Clear Listed Transfer Filters");
            PlayerPrefs.SetInt("ESC2027.Language", 0);
        }

        private static void ValidateScoutedTransfer(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            const string language = "ESC2027.Language";
            var day = league.OpeningDate;
            var market = Read(league, "ContractMarket");
            var scouting = Read(league, "Scouting");
            var rows = ((IEnumerable)Invoke(market, "Listings", day)).Cast<object>().ToArray();
            Member Candidate(object row) => (Member)Read(row, "Player");
            Invoke(league, "EarnCupPoints", rows.Max(row => (int)Invoke(market, "CupPointsFor", row, day)));
            int index = Array.FindIndex(rows, row => league.Teams.Any(team => team.Id == Candidate(row).TeamId) &&
                (bool)Invoke(scouting, "CanAssign", Candidate(row).Id, day) &&
                ((string)Invoke(market, "TransferBlock", row, day)).Length == 0);
            Check(index >= 0, $"{league.GameType}: an affordable league rival must be available for scouting.");
            var target = Candidate(rows[index]);
            string name = target.Draft.PlayerIdentity.Nickname;
            long cash = (long)Read(rows[index], "Cash");
            int fee = (int)Invoke(market, "CupPointsFor", rows[index], day.AddDays(1));
            ShowMarket(home, league, day, "Open Listed Transfers");
            int pageSize = home.GetComponentsInChildren<Button>().Count(button => button.name == "Contract Candidate");
            Check(pageSize > 0, "The initial market must have a visible page.");
            for (int page = 0; page < index / pageSize; page++)
                Click(home, "Next Contract Page");
            home.GetComponentsInChildren<Button>().Where(button => button.name == "Contract Candidate")
                .ElementAt(index % pageSize).onClick.Invoke();
            Check(Control<Text>(home, "Listed Name").text == name, "Paged rows open the selected player's profile.");
            Click(home, "Back To Listing");
            var selectedRow = home.GetComponentsInChildren<Button>().Where(button => button.name == "Contract Candidate")
                .ElementAt(index % pageSize);
            Check(selectedRow.image.color == new Color(.08235294f, .83137256f, 1f, .2509804f) &&
                selectedRow.transform.Find("nickName").GetComponent<Text>().text == name &&
                Control<RectTransform>(home, "Transfer Quote Side").Find("Member/Head/name").GetComponent<Text>().text == name,
                "Viewing the quote keeps the original selected tint and the same row on the same page.");
            var beforeFollow = league.Balance;
            int beforePoints = league.CupPoints;
            home.GetComponentsInChildren<Button>().Where(button => button.name == "Follow Listed Player")
                .ElementAt(index % pageSize).onClick.Invoke();
            Click(home, "Toggle Followed Listings");
            var eye = ButtonByName(home, "Follow Listed Player");
            Check(eye.transform.Find("Image").gameObject.activeInHierarchy &&
                eye.transform.Find("Image").GetComponent<Image>().sprite != null &&
                home.GetComponentsInChildren<Button>().Count(button => button.name == "Contract Candidate") == 1 &&
                (bool)Invoke(market, "IsFollowed", target.Id) && league.Balance == beforeFollow && league.CupPoints == beforePoints,
                "Follow by member ID without charging for an investigation or transfer.");
            Check(Control<Text>(home, "Listed Scouting Report").text.Contains("完全了解后可见"),
                "Partial knowledge must not disclose the transfer valuation.");
            Click(home, "Scout Listed Player");
            Check(Control<Text>(home, "Scouting Candidate").text.StartsWith(name + " ·", StringComparison.Ordinal),
                "The market must focus the selected reserve in the seller's roster.");
            Click(home, "Start Investigation");
            Click(home, "Cancel Investigation");
            var prompt = Control<RectTransform>(home, "Stop Search Confirmation").Find("Animation");
            Check(prompt.Find("title").GetComponent<Text>().text.Contains(league.Observer.Value.Staff.Name) &&
                prompt.Find("content").GetComponent<Text>().text.Contains(name) &&
                !ButtonByName(home, "Check Scouted Listing").IsInteractable() &&
                ButtonByName(home, "Keep Scout Search").GetComponentInChildren<Text>().text == "继续考察",
                "The original dialog names the analyst and player and blocks the offer underneath.");
            Click(home, "Keep Scout Search");
            Check((int)Invoke(scouting, "ActiveCount", day) == 1 &&
                Control<Text>(home, "Investigation Status").text.Contains("剩余 7 天"), "Keep the assignment intact.");
            Click(home, "Active Investigation");
            var profileEye = ButtonByName(home, "Follow Scouting Profile");
            Check(Control<Text>(home, "Investigation Name").text == name &&
                Control<Text>(home, "Scouting Profile Price").text.StartsWith("挂牌 · 转会费 ", StringComparison.Ordinal) &&
                !ButtonByName(home, "Cancel Scouting Task 0").IsInteractable(),
                "The running task opens its own player above the cancellation control.");
            Click(home, "Follow Scouting Profile");
            Check(!(bool)Invoke(market, "IsFollowed", target.Id) && profileEye.GetComponentInChildren<Text>().text == "关注" &&
                !profileEye.GetComponentsInChildren<Image>().Any(image => image.sprite != null && image.sprite.name == "eye2"),
                "Unfollow without closing the profile or leaving a selected eye.");
            Click(home, "Follow Scouting Profile");
            Check((bool)Invoke(market, "IsFollowed", target.Id) &&
                profileEye.GetComponentsInChildren<Image>(true).Count(image => image.sprite != null && image.sprite.name == "eye2") == 1 &&
                profileEye.GetComponentInChildren<Text>().text == "取消关注" &&
                (int)Invoke(scouting, "ActiveCount", day) == 1 && league.Balance == beforeFollow && league.CupPoints == beforePoints,
                "Following again reuses the icon and leaves the investigation and funds intact.");
            Click(home, "Close Scouting Profile");
            Click(home, "Cancel Scouting Task 0");
            Click(home, "Stop Scout Search");
            Check((int)Invoke(scouting, "ActiveCount", day) == 0 && league.Balance == beforeFollow &&
                league.CupPoints == beforePoints && Control<Text>(home, "Scouting Search Status").text.Contains("空出 1 个名额") &&
                ButtonByName(home, "Start Investigation").IsInteractable(), "Cancel the row for free and allow immediate reassignment.");
            Click(home, "Open Scouting Profile");
            Check(Control<Text>(home, "Investigation Name").text == name &&
                !ButtonByName(home, "Check Scouted Listing").IsInteractable(),
                "The selected rival opens a profile above the scouting desk, even without an active assignment.");
            Click(home, "Assign From Scouting Profile");
            Click(home, "Confirm Scout Search");
            Check(Control<Text>(home, "Scouting Profile Progress").text.Contains("剩余 7 天") &&
                ButtonByName(home, "Assign From Scouting Profile").GetComponentInChildren<Text>().text == "管理考察" &&
                league.Balance == beforeFollow && league.CupPoints == beforePoints, "Assignment refreshes the profile without a fee.");
            Click(home, "Close Scouting Profile");
            Click(home, "Check Scouted Listing");
            Check(Control<Text>(home, "Listed Scouting Report").text.Contains("剩余 7 天") &&
                ((Member)Read(Read(home, "contractMarketView"), "member")).Id == target.Id,
                "Return from an active assignment to the same listing by ID.");

            Click(home, "Compare Listed Player");
            var profile = Control<RectTransform>(home, "Listed Player Profile");
            profile.Find("TabsBg/1 (2)").GetComponent<Button>().onClick.Invoke();
            string starter = Control<Text>(home, "Listed Starter").text;
            var knowledge = Invoke(scouting, "GetSpectatorReport", target.Id, day);
            bool CanView(float current, float potential) => (bool)Read(Activator.CreateInstance(knowledge.GetType(),
                Members, null, new object[] { current, potential, 0, 0 }, null), "CanViewRelations");
            Check(!CanView(.75f, .249f) && CanView(.75f, .25f) && CanView(.01f, 1f),
                "The relationship gate uses the exact mean of both ratings, not a rounded percent or one stat.");
            ValidateCandidateRelations(profile, league, knowledge, false);
            Click(home, "Investigate Listed Player");
            var profileControls = profile.GetComponent<CanvasGroup>();
            Check(profileControls != null && !profileControls.interactable,
                "The assigned analyst picker must own input until dismissed.");
            profile.Find("Investigate Listed Player").GetComponent<Button>().onClick.Invoke();
            Check(home.GetComponentsInChildren<Transform>().Count(t => t.name == "Scout Search") == 1,
                "A repeated investigation click cannot stack a second picker.");
            var investigatePage = Control<RectTransform>(home, "UIObserverTaskPanel").Find("Investigate");
            Check(investigatePage.gameObject.activeInHierarchy && !investigatePage.parent.Find("Seek").gameObject.activeSelf &&
                investigatePage.Find("TargetPlayer/Name").GetComponent<Text>().text == name &&
                investigatePage.Find("Search Analyst 0/SelectBtn").gameObject.activeSelf &&
                !investigatePage.Find("TargetPlayer/Overall").gameObject.activeSelf,
                "The original investigation page shows the target and assigned analyst without disclosing hidden stars.");
            Click(home, "View Investigation Target");
            var targetSide = Control<RectTransform>(home, "Scout Target Profile");
            ValidateCandidateRelations(targetSide, league, knowledge, false);
            Check(investigatePage.gameObject.activeInHierarchy &&
                targetSide.Find("Investigation Player Side/Title/Listed Name").GetComponent<Text>().text == name,
                "Show the full rival profile beside the same analyst.");
            var info = targetSide.GetComponentInChildren<ScrollRect>().content;
            info.Find("buttonType/Contract Profile Ability").GetComponent<Button>().onClick.Invoke();
            Check(info.Find("abilitiesandstates").gameObject.activeInHierarchy &&
                !info.Find("contract").gameObject.activeInHierarchy, "The scouted ability tab must replace the overview.");
            Click(home, "Return To Analyst Selection");
            Check(!ButtonByName(home, "Use Listed Slot").IsInteractable() &&
                Control<Text>(home, "Search Details").text.Contains(name) &&
                !Control<Text>(home, "Search Details").text.Contains("签约截止"),
                "A rival investigation blocks placement and has no free agent deadline.");
            Click(home, "Confirm Scout Search");
            Click(home, "Keep Scout Search");
            Check((int)Invoke(scouting, "ActiveCount", day) == 1, "Keeping the task preserves the analyst slot.");
            Click(home, "Confirm Scout Search");
            Click(home, "Stop Scout Search");
            Check(profileControls.interactable && (int)Invoke(scouting, "ActiveCount", day) == 0 &&
                Control<Text>(home, "Listed Knowledge").text.Contains("考察耗时"),
                "Confirmed cancellation frees the analyst and refreshes the profile.");
            Click(home, "Investigate Listed Player");
            Click(home, "Confirm Scout Search");
            Check(Control<Text>(home, "Listed Starter").text == starter &&
                Control<Text>(home, "Listed Knowledge").text.Contains("剩余 7 天") &&
                league.Balance == beforeFollow && league.CupPoints == beforePoints,
                "Reassign from the profile without losing the comparison or paying for a transfer.");
            Click(home, "Back To Listing");
            Check(Control<Text>(home, "Listed Scouting Report").text.Contains("剩余 7 天"),
                "The original quote reflects the new task.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Market Analyst Tasks");
            Check(Control<Text>(home, "Market Investigations 0").text == name &&
                Control<Text>(home, "Market Investigation Deadline 0 0").text.Contains("剩余 7 天") &&
                (int)Invoke(scouting, "ActiveCount", day) == 1, "The analyst tab shows the current target without restarting the investigation.");
            Click(home, "Market Investigations 0");
            Check(Control<Text>(home, "Investigation Name").text == name &&
                !ButtonByName(home, "Cancel Market Investigation 0 0").IsInteractable(),
                "The investigation opens the target profile and blocks cancellation behind it.");
            Click(home, "Review Investigation Offer");
            Check(((Member)Read(Read(home, "contractMarketView"), "member")).Id == target.Id &&
                league.Balance == beforeFollow && league.CupPoints == beforePoints,
                "Review the exact listing without buying or charging points.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Market Investigations 0");
            Click(home, "Close Investigation Profile");
            Check((int)Invoke(scouting, "ActiveCount", day) == 1, "Return to the same active investigation.");
            Click(home, "Free Market Tab");
            Click(home, "Open Listed Transfers");
            Click(home, "Open Listed Transfer Filters");
            Control<Dropdown>(home, "Listed Filter Kind").value = 1;
            Control<InputField>(home, "Listed Filter First").text = "999";
            Click(home, "Apply Listed Transfer Filters");
            Check(!home.GetComponentsInChildren<Button>().Any(button => button.name == "Contract Candidate"),
                "The saved age filter must exclude the target.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
            var later = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", later);
            var resumed = Restore(league, later);
            PlayerPrefs.SetInt(language, 1);
            Invoke(home, "Show", resumed, later);
            Click(home, "scouting");
            Click(home, "Browse Rival Clubs");
            Click(home, "Active Investigation");
            var money = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true)
                .GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic);
            string price = (string)money.Invoke(null, new object[] { cash, false });
            string unit = fee == 1 ? "cup point" : "cup points";
            Check(Control<Text>(home, "Scouting Profile Price").text == $"Listed · Transfer fee {price} + {fee} {unit}" &&
                ButtonByName(home, "Follow Scouting Profile").GetComponentInChildren<Text>().text == "Unfollow" &&
                Control<Text>(home, "Scouting Profile Progress").text.Contains("6 days left") &&
                ButtonByName(home, "Review Scouting Profile Offer").GetComponentInChildren<Text>().text == "Review transfer offer",
                "The reopened task must identify the remaining time and preserve access to the same quote.");
            ValidateCandidateRelations(Control<RectTransform>(home, "Scouting Player Profile"), resumed,
                Invoke(Read(resumed, "Scouting"), "GetSpectatorReport", target.Id, later), true);
            Click(home, "Review Scouting Profile Offer");
            Check(ButtonByName(home, "Follow Listed Player").transform.Find("Image").gameObject.activeInHierarchy &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Toggle Followed Listings") &&
                Control<Text>(home, "Listed Scouting Report").text.Contains("6 days left") &&
                Control<Text>(home, "Listed Transfer Filter Result").text.Contains("Filters not applied") &&
                ((Member)Read(Read(home, "contractMarketView"), "member")).Id == target.Id,
                "The assignment must survive JSON reload and direct lookup outside the saved filter.");

            Click(home, "Listed Players Tab");
            Check(Control<Text>(home, "Contract Status").text.Contains("filters exclude") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Contract Transaction"),
                "Returning to saved filters must explain why the scouted quote disappeared and prevent payment.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Next Followed Rival");
            Click(home, "Check Scouted Listing");
            Check(((Member)Read(Read(home, "contractMarketView"), "member")).Id == target.Id,
                "The followed rival is still reachable by ID outside the market filters.");
            Click(home, "Compare Listed Player");
            Click(home, "Investigate Listed Player");
            Check(Control<Text>(home, "Search Details").text.Contains("No investigation fee") &&
                ButtonByName(home, "Confirm Scout Search").GetComponentInChildren<Text>().text == "Cancel investigation",
                "Reload selects the assigned analyst in English.");
            Click(home, "Back From Scout Search");
            Click(home, "Back To Listing");
            long before = resumed.Balance;
            int points = resumed.CupPoints;
            int outgoing = PlayerTeam(resumed).Members[1].Id;
            var confirm = ButtonByName(home, "Confirm Contract Transaction");
            Click(home, "Confirm Contract Transaction");
            confirm.onClick.Invoke();
            Check(resumed.Balance == before - cash && resumed.CupPoints == points - fee &&
                Control<Text>(home, "Contract Costs").text.Contains($"Cup points spent: {fee} · Remaining: {points - fee}") &&
                Control<Text>(home, "Listed Transfer Filter Result").text == "Players found: 0",
                "Charge once, show the receipt and restore the saved search.");
            Click(home, "Choose Purchased Slot");
            Check(Control<Text>(home, "Reserve Slot Heading").text.Contains(name), "Pick a slot for this signing.");
            Click(home, "Replace Starter 1");
            Click(home, "Close Free Market");
            Check(PlayerTeam(resumed).Members[1].Id == target.Id && Reserves(resumed).Single().Id == outgoing &&
                resumed.Balance == before - cash && (int)Invoke(Read(resumed, "Scouting"), "ActiveCount", later) == 0 &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Active Investigation"),
                "The incoming player starts without another fee and no longer occupies an investigation slot.");
            var seller = resumed.Teams.Single(team => team.Id == target.TeamId);
            Check(home.GetComponentsInChildren<Button>().Where(button => button.name == "Rival Player")
                .Select(button => button.GetComponentInChildren<Text>().text)
                .SequenceEqual(seller.Members.Select(player => player.Draft.PlayerIdentity.Nickname)),
                "Returning to scouting must refresh the seller's replacement and remove the old row.");
            Click(home, "Check Scouted Listing");
            var fallback = Read(Read(home, "contractMarketView"), "listing");
            Check((bool)Read(fallback, "Direct") && Candidate(fallback).Id == seller.Members[0].Id &&
                Candidate(fallback).Id != target.Id && resumed.Balance == before - cash && resumed.CupPoints == points - fee,
                "The fallback starter opens a direct quote, never the purchased reserve's listing.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
            var tomorrow = later.AddDays(1);
            Invoke(resumed, "AdvanceManagementDay", tomorrow);
            var reopened = Restore(resumed, tomorrow);
            Check(PlayerTeam(reopened).Members[1].Id == target.Id && Reserves(reopened).Single().Id == outgoing &&
                reopened.Balance == resumed.Balance && reopened.CupPoints == resumed.CupPoints &&
                ((Array)Invoke(Read(reopened, "Scouting"), "Capture")).Length == 0 &&
                ((IEnumerable)Invoke(Read(reopened, "ContractMarket"), "CaptureFilters")).Cast<object>().Count() == 1,
                "The next management day must preserve the lineup, filter and settlement without reviving the task.");
            PlayerPrefs.SetInt(language, 0);
        }

        private static void ValidatePromotedScouting(LegacyOpeningHomeView home, LegacyOpeningLeague spring)
        {
            const string language = "ESC2027.Language";
            PlayerPrefs.SetInt(language, 0);
            if (spring.GameType == LegacyOpeningConfig.Game.MOBA)
                LegacyOpeningRegularSeasonValidation.SettleControlledRegularSeason(spring, false);
            else
            {
                spring.AdvanceAiMatchesThrough(spring.RegularSeasonEndDate);
                foreach (var round in spring.RegularFixtures.Select(match => match.Date.Date).Distinct())
                    Check(spring.TryRecordFpsMatch(spring.GetDuePlayerFixture(round, _ => false), 529, 16, 10),
                        "Each spring FPS win must settle before promotion.");
            }
            var day = spring.NextSeasonStartDate;
            Invoke(spring, "AdvancePromotionThrough", day.AddDays(-1));
            var oldTeams = spring.Teams.Select(team => team.Id).ToHashSet();
            var registered = spring.GetStandings(day).Rows.Where(row => !row.IsPlayer).Select(row => row.TeamId).ToHashSet();
            int division = spring.GetEnrolledLeagueId(day);
            Check(division != spring.StartingLeagueId && registered.Any(id => !oldTeams.Contains(id)),
                "The summer desk must have new rivals after promotion.");
            var oldTarget = spring.Teams.First(team => team.Id != PlayerTeam(spring).Id && !registered.Contains(team.Id)).Members[0];
            Invoke(Read(spring, "ContractMarket"), "ToggleFollow", oldTarget.Id);
            Check((bool)Invoke(Read(spring, "Scouting"), "TryAssign", oldTarget.Id, day.AddDays(-1)),
                "An assignment can cross the change of division.");
            var summer = Restore(spring, day);
            Invoke(home, "Show", summer, day);
            Click(home, "scouting");
            Click(home, "Browse Rival Clubs");
            var panel = Control<RectTransform>(home, "Scouting Panel");
            var teams = (LegacyOpeningLeague.LeagueTeam[])Read(Read(home, "scouting"), "opponents");
            Button[] Rows(string key) => panel.GetComponentsInChildren<Button>().Where(button => button.name == key).ToArray();
            Check(teams.Length == registered.Count && registered.SetEquals(teams.Select(team => team.Id)) &&
                Rows("Rival Club").Select(button => button.GetComponentInChildren<Text>().text).SequenceEqual(teams.Select(team => team.Name)) &&
                Control<Text>(home, "Scouting League").text == summer.LeagueOptions.Single(item => item.Id == division).DisplayName &&
                panel.Find("Title/Text").GetComponent<Text>().text == "球探考察" && !panel.Find("TabsBg").gameObject.activeSelf &&
                panel.Find("Close Scouting/Image").GetComponent<Image>().sprite != null,
                "The UICenter desk must show precisely the current standings, excluding our club.");
            Check(!ButtonByName(home, "Next Followed Rival").IsInteractable() &&
                (bool)Invoke(Read(summer, "ContractMarket"), "IsFollowed", oldTarget.Id),
                "A former rival remains followed but must not select another player at the same roster index.");
            Click(home, "Active Investigation");
            Check(Control<Text>(home, "Investigation Name").text == oldTarget.Draft.PlayerIdentity.Nickname,
                "An old rival outside the division must still open the existing analyst report.");
            Click(home, "Close Investigation Profile");
            Click(home, "Dismiss Free Market");

            var market = Read(summer, "ContractMarket");
            var offer = ((IEnumerable)Invoke(market, "DirectOffers", day)).Cast<object>().First(row =>
            {
                var player = (Member)Read(row, "Player");
                return !oldTeams.Contains(player.TeamId) && teams.Any(team => team.Id == player.TeamId && team.Members.Take(5).Contains(player)) &&
                    (long)Read(row, "Cash") < summer.Balance && (bool)Invoke(market, "MeetsTransferRequirement", row, day);
            });
            var target = (Member)Read(offer, "Player");
            int SelectTarget()
            {
                var current = (LegacyOpeningLeague.LeagueTeam[])Read(Read(home, "scouting"), "opponents");
                int club = Array.FindIndex(current, team => team.Id == target.TeamId);
                int seat = Array.FindIndex(current[club].Members.ToArray(), player => player.Id == target.Id);
                Rows("Rival Club")[club].onClick.Invoke();
                Rows("Rival Player")[seat].onClick.Invoke();
                Check(Rows("Rival Player")[seat].image.color == new Color(.08235294f, .83137256f, 1f, .2509804f) &&
                    Control<Text>(home, "Scouting Candidate").text == target.Draft.PlayerIdentity.Nickname + " · " + current[club].Name,
                    "Selecting the promoted rival highlights the correct player.");
                return seat;
            }
            int targetIndex = SelectTarget();
            Rows("Follow Rival Player")[targetIndex].onClick.Invoke();
            Check(Rows("Follow Rival Player")[targetIndex].GetComponentInChildren<Text>().text == "取消关注" &&
                Rows("Follow Rival Player")[targetIndex].GetComponentsInChildren<Image>().Any(image => image.sprite != null && image.sprite.name == "eye2") &&
                ButtonByName(home, "Next Followed Rival").GetComponentInChildren<Text>().text == "定位关注选手",
                "Following a new rival updates the original eye and the current division count.");
            int otherTeam = Array.FindIndex(teams, team => team.Id != target.TeamId);
            Rows("Rival Club")[otherTeam].onClick.Invoke();
            Rows("Follow Rival Player")[0].onClick.Invoke();
            Click(home, "Next Followed Rival");
            Check(Control<Text>(home, "Scouting Candidate").text.StartsWith(target.Draft.PlayerIdentity.Nickname + " ·") &&
                ButtonByName(home, "Next Followed Rival").GetComponentInChildren<Text>().text == "下一位关注选手（2）",
                "Cycle across clubs by player ID, ignoring players outside the new division.");
            Click(home, "Next Followed Rival");
            Rows("Follow Rival Player")[0].onClick.Invoke();
            Click(home, "Next Followed Rival");
            Click(home, "Check Scouted Listing");
            Check(((Member)Read(Read(home, "contractMarketView"), "member")).Id == target.Id &&
                ButtonByName(home, "Scout Listed Player").GetComponentInChildren<Text>().text == "前往球探考察",
                "A newly registered seller must return to the desk instead of the visiting-player profile.");
            Click(home, "Scout Listed Player");
            long cash = summer.Balance;
            int points = summer.CupPoints;
            Click(home, "Open Scouting Profile");
            Click(home, "Assign From Scouting Profile");
            Click(home, "Confirm Scout Search");
            Check((int)Invoke(Read(summer, "Scouting"), "ActiveCount", day) == 2 &&
                summer.Balance == cash && summer.CupPoints == points, "Both assignments stay free.");
            Click(home, "Close Scouting Profile");
            Click(home, "Close Scouting");
            var due = day.AddDays((int)Read(Read(summer, "Scouting"), "Duration"));
            var ready = Restore(summer, due);
            PlayerPrefs.SetInt(language, 1);
            Invoke(home, "Show", ready, due);
            Click(home, "scouting");
            Click(home, "Browse Rival Clubs");
            Click(home, "Next Followed Rival");
            Check(Control<Text>(home, "Scouting Candidate").text.StartsWith(target.Draft.PlayerIdentity.Nickname + " ·") &&
                Rows("Follow Rival Player")[(int)Read(Read(home, "scouting"), "memberIndex")].GetComponentInChildren<Text>().text == "Unfollow",
                "Follow and unfollow survive reloading in English alongside the assignment.");
            Click(home, "Completed Investigation");
            Check(Control<Text>(home, "Investigation Name").text == target.Draft.PlayerIdentity.Nickname &&
                Control<Text>(home, "Scouting Profile Club").text == ready.LeagueOptions.Single(item => item.Id == division).DisplayName +
                    " · " + ready.ResolveFixtureClub(teams.Single(team => team.Id == target.TeamId).OriginalSlotClubId).Name &&
                Control<Text>(home, "Scouting Profile Progress").text == "Reports completed: 1",
                "The newest completed report opens the new rival's profile by ID.");
            Invoke(ready, "EarnCupPoints", (int)Read(offer, "CupPoints"));
            Click(home, "Review Scouting Profile Offer");
            var quote = Read(Read(home, "contractMarketView"), "listing");
            Check(((Member)Read(quote, "Player")).Id == target.Id && (bool)Read(quote, "Direct"),
                "Review the same player's current direct offer after reloading.");
            long fee = (long)Read(Invoke(Read(ready, "ContractMarket"), "FeeFor", quote, due), "Cash");
            cash = ready.Balance;
            points = ready.CupPoints;
            Click(home, "Review Transfer Terms");
            Click(home, "Accept Listed Transfer");
            Click(home, "Choose Purchased Slot");
            Click(home, "Replace Starter 1");
            Click(home, "Close Free Market");
            var seller = ((LegacyOpeningLeague.LeagueTeam[])Read(Read(home, "scouting"), "opponents"))
                .Single(team => team.Id == target.TeamId);
            Check(ready.Balance == cash - fee && ready.CupPoints == points - (int)Read(quote, "CupPoints") &&
                seller.Members.All(player => player.Id != target.Id) && !ButtonByName(home, "Next Followed Rival").IsInteractable() &&
                Rows("Rival Player").Select(row => row.GetComponentInChildren<Text>().text)
                    .SequenceEqual(seller.Members.Select(player => player.Draft.PlayerIdentity.Nickname)),
                "The purchase charges once and refreshes the promoted seller.");
            Click(home, "Close Scouting");
            var next = due.AddDays(1);
            Invoke(ready, "AdvanceManagementDay", next);
            var signed = Restore(ready, next);
            Check(PlayerTeam(signed).Members[1].Id == target.Id && signed.Balance == ready.Balance && signed.CupPoints == ready.CupPoints &&
                ((Array)Invoke(Read(signed, "Scouting"), "Capture")).Length == 1,
                "The starter and cost survive the next day. Only the old rival's report remains.");

            // Branch before the purchase. Registration alone must suffice once all offers expire.
            var closed = ((DateTime)Invoke(market, "WindowCloses", day)).AddDays(1);
            var outside = Restore(spring, closed);
            Invoke(home, "Show", outside, closed);
            Click(home, "scouting");
            Click(home, "Browse Rival Clubs");
            int outsideIndex = SelectTarget();
            Check(!ButtonByName(home, "Check Scouted Listing").IsInteractable() &&
                Control<Text>(home, "Scouted Listing Status").text.Contains("Window closed"),
                "Scouting a new division is independent of the transfer window.");
            Click(home, "Open Scouting Profile");
            Check(!ButtonByName(home, "Review Scouting Profile Offer").IsInteractable() &&
                Control<Text>(home, "Scouting Profile Price").text == "The transfer window is closed.",
                "The profile explains the closed window and still allows following the player.");
            Click(home, "Follow Scouting Profile");
            Click(home, "Close Scouting Profile");
            Check(Rows("Follow Rival Player")[outsideIndex].GetComponentInChildren<Text>().text == "Unfollow",
                "The selected rival row reflects the profile change.");
            Click(home, "Start Investigation");
            Click(home, "Close Scouting");
            var tomorrow = closed.AddDays(1);
            var reloaded = Restore(outside, tomorrow);
            Check((bool)Invoke(Read(reloaded, "ContractMarket"), "IsFollowed", target.Id) &&
                (int)Read(Invoke(Read(reloaded, "Scouting"), "GetReport", target.Id, tomorrow), "Remaining") == (due - day).Days - 1,
                "The saved investigation revalidates the actual registration without a live quote.");
            PlayerPrefs.SetInt(language, 0);
        }

        private static void ValidateFollowedOffers(LegacyOpeningHomeView home, LegacyOpeningLeague league, object direct)
        {
            long cash = league.Balance;
            int points = league.CupPoints;
            var view = Read(home, "contractMarketView");
            var mark = ButtonByName(home, "Toggle Followed Listings").transform.Find("Checkmark");
            var highlight = ButtonByName(home, "Listed Players Tab").transform.parent.Find("Btn_Select");
            Button[] Rows() => home.GetComponentsInChildren<Button>().Where(button => button.name == "Contract Candidate").ToArray();
            Check(mark.gameObject.activeInHierarchy && highlight.gameObject.activeInHierarchy && Rows().Length == 1 &&
                !ButtonByName(home, "Only Listed Players").transform.Find("Checkmark").gameObject.activeSelf &&
                !ButtonByName(home, "All Transfer Players").transform.Find("Checkmark").gameObject.activeSelf,
                "The original transfer tab must keep only its Favourites filter checked.");
            Click(home, "Open Listed Transfer Filters");
            Check(Control<Text>(home, "Filter Heading").text == "筛选已关注的选手",
                "The filters apply to both kinds of followed offer.");
            Click(home, "Clear Listed Transfer Filters");
            Click(home, "Listed Players Tab");
            Check(!mark.gameObject.activeSelf && highlight.gameObject.activeSelf, "Either source tab exits favourites.");
            Click(home, "Follow Listed Player");
            Click(home, "Toggle Followed Listings");
            var rows = Rows();
            Check(rows.Length == 2 && rows[0].transform.Find("state").GetComponent<Text>().text == "挂牌" &&
                rows[1].transform.Find("state").GetComponent<Text>().text == "未挂牌",
                "The listed tab finds both followed players, each under the current contract status.");
            rows[1].onClick.Invoke();
            Click(home, "Back To Listing");
            Click(home, "Plan Transfer Lineup");
            Click(home, "Plan Transfer Slot 2");
            Click(home, "Toggle Followed Listings");
            Check(Read(view, "listing") == direct && (bool)Read(view, "directOffers") && (int)Read(view, "purchaseSlot") == 2 &&
                Rows().Single(button => button.image.color == new Color(.08235294f, .83137256f, 1f, .2509804f))
                    .transform.Find("nickName").GetComponent<Text>().text == ((Member)Read(direct, "Player")).Draft.PlayerIdentity.Nickname,
                "Clearing favourites locates the selected unlisted player on the correct page with the unpaid plan.");
            Click(home, "Toggle Followed Listings");
            Click(home, "Follow Listed Player");
            Check(Rows().Length == 1 && Read(view, "listing") == direct && (int)Read(view, "purchaseSlot") == 2 &&
                !ButtonByName(home, "Confirm Contract Transaction").IsInteractable() &&
                league.Balance == cash && league.CupPoints == points,
                "Removing the other favourite preserves the quote but cannot bypass the points requirement.");
        }

        private static void ValidateMarketDispatch(LegacyOpeningHomeView home, LegacyOpeningLeague league, LegacyOpeningConfig config)
        {
            const string language = "ESC2027.Language";
            PlayerPrefs.SetInt(language, 0);
            var day = league.OpeningDate;
            var market = Read(league, "ContractMarket");
            var scouting = Read(league, "Scouting");
            long balance = league.Balance;
            int points = league.CupPoints;
            ShowMarket(home, league, day, "Open Unlisted Transfers");
            Click(home, "Market Conditions");
            Click(home, "Choose Market Age");
            Click(home, "Search Market Rules");
            Click(home, "Sort Listings Age");
            Click(home, "Next Contract Page");
            var view = Read(home, "contractMarketView");
            var panel = Control<CanvasGroup>(home, "Contract Market Panel");
            var list = ButtonByName(home, "Contract Candidate").GetComponentInParent<ScrollRect>();
            var offset = list.content.anchoredPosition;
            var page = Control<Text>(home, "Transfer List Page").text;
            var target = ((IEnumerable)Invoke(market, "DirectOffers", day)).Cast<object>()
                .Select(offer => (Member)Read(offer, "Player"))
                .Where(player => day.Year - player.Draft.PlayerIdentity.BirthDate.Year >= 20)
                .OrderBy(player => day.Year - player.Draft.PlayerIdentity.BirthDate.Year).ElementAt(11);
            string name = target.Draft.PlayerIdentity.Nickname;
            Button Row() => home.GetComponentsInChildren<Button>().Where(b => b.name == "Contract Candidate").ElementAt(1);
            Button Scout() => Row().transform.Find("value/Investigate Transfer Player").GetComponent<Button>();
            InputField AgeRule() => Control<RectTransform>(home, "Market Rule 0").Find("Content_Text/Content_InputField1")
                .GetComponent<InputField>();
            AgeRule().text = "24"; // Edit the draft without applying it to the current results.
            bool SameList() => panel.interactable && panel.blocksRaycasts && panel.alpha == 1 &&
                (bool)Read(view, "directOffers") && Read(view, "listing") == null &&
                list.content.anchoredPosition == offset && Control<Text>(home, "Transfer List Page").text == page &&
                Row().transform.Find("nickName").GetComponent<Text>().text == name &&
                AgeRule().text == "24" && (long)Read(((Array)Invoke(market, "CaptureFilters")).GetValue(0), "First") == 20;
            Check(page.StartsWith("2 / ") && SameList() && Scout().IsInteractable() &&
                Scout().GetComponentInChildren<Text>().text == "考察", "Start on the second page of filtered unlisted players.");
            Scout().onClick.Invoke();
            Scout().onClick.Invoke();
            var picker = Control<RectTransform>(home, "UIObserverTaskPanel");
            Check(panel.alpha == 0 && !panel.blocksRaycasts && !Row().IsInteractable() &&
                picker.Find("Investigate/TargetPlayer/Name").GetComponent<Text>().text == name &&
                picker.Find("Investigate/Search Analyst 0/SelectBtn").gameObject.activeSelf,
                "Open one original investigation picker for the clicked player and cover the list.");
            Click(home, "Select Search Analyst 0");
            var analyst = Control<RectTransform>(home, "Scout Analyst Profile");
            var staff = analyst.GetComponentInChildren<LegacyOpeningStaffDetail>();
            Check(staff.transform.Find("Observer").GetComponent<ScrollRect>().content
                    .Find("Original Staff Profile Header/name/name").GetComponent<Text>().text ==
                    picker.Find("Investigate/Search Analyst 0/Icon/Name").GetComponent<Text>().text &&
                ButtonByName(home, "Confirm Scout Search").IsInteractable() && (int)Invoke(scouting, "ActiveCount", day) == 0,
                "Clicking an analyst must open their profile without dispatching.");
            Click(home, "Open Staff Renewal Offer");
            Click(home, "Close Staff Offer Window");
            Click(home, "Close Staff Contract Profile");
            Check(!analyst.gameObject.activeSelf && picker.Find("Investigate/TargetPlayer/Name").GetComponent<Text>().text == name &&
                picker.Find("Investigate/Search Analyst 0/SelectBtn").gameObject.activeSelf && league.Balance == balance,
                "Return from an unsubmitted renewal to the same selected analyst and investigation target.");
            Click(home, "Select Search Analyst 0");
            Click(home, "View Investigation Target");
            var targetTitle = Control<RectTransform>(home, "Scout Target Profile").Find("Investigation Player Side/Title");
            Check((targetTitle.Find("Listed Name") ?? targetTitle.Find("Text")).GetComponent<Text>().text == name &&
                picker.gameObject.activeInHierarchy && !home.GetComponentsInChildren<Transform>().Any(t => t.name == "Scout Analyst Profile"),
                "Check the target beside the picker with no overlapping analyst profile.");
            Click(home, "Return To Analyst Selection");
            Click(home, "Back From Scout Search");
            Check(SameList() && (int)Invoke(scouting, "ActiveCount", day) == 0, "Back leaves the slot free.");
            Scout().onClick.Invoke();
            Click(home, "Select Search Analyst 0");
            Click(home, "Confirm Scout Search");
            Check(SameList() && !Scout().IsInteractable() && Scout().GetComponentInChildren<Text>().text == "考察中" &&
                Invoke(Read(Restore(league, day), "Scouting"), "ActiveInvestigator", target.Id, day, false) != null,
                "Restore the same player, page and filter with one saved assignment.");
            Scout().onClick.Invoke();
            Check(!home.GetComponentsInChildren<Transform>().Any(t => t.name == "Scout Search") &&
                (int)Invoke(scouting, "ActiveCount", day) == 1, "The disabled list action cannot reopen or duplicate a task.");
            Row().onClick.Invoke();
            // The disabled scouting desk beneath the market also has a player profile.
            var progress = panel.GetComponentsInChildren<Button>().Single(b => b.name == "Scout Listed Profile");
            Check(progress.IsInteractable() && progress.GetComponentInChildren<Text>().text == "查看进度",
                "The player's transfer profile must show the active investigation.");
            progress.onClick.Invoke();
            Click(home, "Confirm Scout Search");
            Click(home, "Keep Scout Search");
            Click(home, "Confirm Scout Search");
            Click(home, "Stop Scout Search");
            Check(SameList() && Scout().IsInteractable() && (int)Invoke(scouting, "ActiveCount", day) == 0 &&
                league.Balance == balance && league.CupPoints == points,
                "Stopping from the side restores the same unlisted row without charging the club.");
            Click(home, "Reset Market Rules");
            Click(home, "Dismiss Contract Market");
            Click(home, "Dismiss Free Market");
            Click(home, "Close Scouting");

            PlayerPrefs.SetInt(language, 1);
            var closing = (DateTime)Invoke(market, "WindowCloses", day);
            while (day <= closing)
            {
                day = day.AddDays(1);
                Invoke(league, "AdvanceManagementDay", day);
            }
            var sellers = (System.Collections.Generic.IEnumerable<(LegacyOpeningLeague.LeagueTeam Team, LegacyOpeningConfig Division)>)
                Invoke(league, "DirectTransferSellers", day);
            var visitor = sellers.Where(s => s.Division.Division != config.Division)
                .SelectMany(s => s.Team.Members).First(p => !(bool)Invoke(scouting, "IsRival", p.Id));
            balance = league.Balance;
            points = league.CupPoints;
            Invoke(market, "ToggleFollow", visitor.Id);
            ShowMarket(home, league, day, "Open Listed Transfers");
            Click(home, "Toggle Followed Listings");
            Check(!ButtonByName(home, "Closed Transfer").IsInteractable() &&
                Control<Button>(home, "Investigate Registered Rival").GetComponentInChildren<Text>().text == "Scout",
                "Scouting remains available when purchases are closed.");
            Click(home, "Investigate Registered Rival");
            Click(home, "Confirm Scout Search");
            var copy = Restore(league, day);
            Check(!Control<Button>(home, "Investigate Registered Rival").IsInteractable() &&
                Control<Button>(home, "Investigate Registered Rival").GetComponentInChildren<Text>().text == "Scouting" &&
                Invoke(Read(copy, "Scouting"), "ActiveInvestigator", visitor.Id, day, false) != null &&
                Invoke(Read(copy, "ContractMarket"), "FindOffer", visitor.TeamId, visitor.Id, day) == null &&
                copy.Balance == balance && copy.CupPoints == points,
                "Restore the cross-region investigation outside a transfer window without creating an offer.");
            var saved = Read(copy, "Scouting");
            var due = day.AddDays((int)Read(saved, "Duration"));
            Check((int)Read(Invoke(saved, "GetReport", visitor.Id, due.AddDays(-1)), "Remaining") == 1 &&
                (int)Read(Invoke(saved, "GetReport", visitor.Id, due), "Completed") == 1,
                "The restored assignment earns one report on its due date.");
            Click(home, "Listed To Tasks");
            Click(home, "Market Investigations 0");
            Check(Control<Text>(home, "Investigation Name").text == visitor.Draft.PlayerIdentity.Nickname &&
                Control<Text>(home, "Investigation Offer Status").text.Contains("Transfer window closed"),
                "The analyst task resolves the same visiting player and closed window.");
            Click(home, "Close Investigation Profile");
            Click(home, "Free Market Tab");
            Click(home, "Market Scout Search");
            Click(home, "Select Search Analyst 0");
            Click(home, "Open Staff Dismissal Expense");
            Click(home, "Confirm Staff Dismissal");
            Check(!ButtonByName(home, "Confirm Scout Search").IsInteractable() &&
                !home.GetComponentsInChildren<Button>().Any(b => b.name == "Select Search Analyst 0") &&
                (int)Invoke(scouting, "ActiveCount", day) == 0,
                "Dismissing the only analyst must remove the card and stop the active investigation.");
            Click(home, "Back From Scout Search");
            Check(!((IEnumerable)Invoke(Restore(league, day), "ObserversOn", day)).Cast<object>().Any(),
                "Returning from a profile must preserve the dismissal without issuing a new search.");
            Click(home, "Dismiss Free Market");
            Click(home, "Close Scouting");
            PlayerPrefs.SetInt(language, 0);
        }

        private static void ValidateDirectTransfer(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            const string language = "ESC2027.Language";
            var day = league.OpeningDate;
            var market = Read(league, "ContractMarket");
            Member Player(object offer) => (Member)Read(offer, "Player");
            var direct = ((IEnumerable)Invoke(market, "DirectOffers", day)).Cast<object>().ToArray();
            var listed = ((IEnumerable)Invoke(market, "Listings", day)).Cast<object>().Select(row => Player(row).Id).ToHashSet();
            Check(direct.Length > 0 && direct.All(row => (bool)Read(row, "Direct") &&
                Player(row).TeamId != PlayerTeam(league).Id && !listed.Contains(Player(row).Id)),
                "Unlisted rivals exclude our squad and every active listing.");
            int index = Array.FindIndex(direct, row =>
                ((LegacyOpeningConfig)Read(row, "Division")).LeagueId == league.StartingLeagueId &&
                ((LegacyOpeningLeague.LeagueTeam)Read(row, "Seller")).Members.Take(5).Contains(Player(row)) &&
                (long)Read(row, "Cash") < league.Balance &&
                (bool)Invoke(market, "MeetsTransferRequirement", row, day) &&
                (bool)Invoke(Read(league, "Scouting"), "CanAssign", Player(row).Id, day));
            Check(index >= 0, "An affordable starting rival is available for a direct approach.");
            var target = Player(direct[index]);
            int id = target.Id;
            long balance = league.Balance;
            int cost = (int)Read(direct[index], "CupPoints");
            var closed = ((DateTime)Invoke(market, "WindowCloses", day)).AddDays(1);
            Check(!(bool)Invoke(market, "CurrentOffer", direct[index], closed) &&
                !((IEnumerable)Invoke(market, "DirectOffers", closed)).Cast<object>().Any(),
                "Closing the window also expires unlisted offers.");
            var contracts = Read(Invoke(league, "GetTransferSellerConfig", target.TeamId), "Contracts");
            var quotePlayer = (Member)Invoke(market, "PlayerAfterAgingOn", target, day);
            float rating = (float)Invoke(quotePlayer.Draft, "GetOverallRating", Read(contracts, "RatingMagnification"));
            var rules = Read(Read(league, "config"), "ContractMarketRules");
            float actualBaseFee = (float)Read(direct[index], "BaseCost");
            float expectedBaseFee = (long)Invoke(contracts, "PlayerValue", quotePlayer.Draft) * .2f;
            int expectedDirectPoints = (int)Invoke(rules, "ComputeCupCost", rating, 1f);
            Check(actualBaseFee.Equals(expectedBaseFee) && cost == expectedDirectPoints && cost >= 2,
                $"Direct offers must use the unlisted price. Cash {actualBaseFee:R}/{expectedBaseFee:R}, points {cost}/{expectedDirectPoints}.");
            ShowMarket(home, league, day, "Open Unlisted Transfers");
            var tab = ButtonByName(home, "Unlisted Players Tab");
            var highlight = (RectTransform)tab.transform.parent.Find("Btn_Select");
            Check(tab.GetComponentInChildren<Text>().text == "未挂牌转会" &&
                highlight.anchoredPosition == ((RectTransform)tab.transform).anchoredPosition &&
                !highlight.GetComponent<Image>().raycastTarget, "The fifth UICenter tab highlights direct offers.");
            Click(home, "Open Listed Transfer Filters");
            Control<Dropdown>(home, "Listed Filter Kind").value = 6;
            Check(Control<Dropdown>(home, "Listed Filter Option").options[0].text == "在约未挂牌",
                "The unlisted contract status is distinct from active listings.");
            Click(home, "Apply Listed Transfer Filters");
            Click(home, "Listed Players Tab");
            Check(!home.GetComponentsInChildren<Button>().Any(button => button.name == "Contract Candidate"),
                "The same unlisted-only rule excludes all listings.");
            Click(home, "Unlisted Players Tab");
            for (int page = 0; page < index / 10; page++)
                Click(home, "Next Contract Page");
            home.GetComponentsInChildren<Button>().Where(button => button.name == "Follow Listed Player")
                .ElementAt(index % 10).onClick.Invoke();
            Click(home, "Toggle Followed Listings");
            Click(home, "Contract Candidate");
            Click(home, "Compare Market Player");
            Check(Control<Text>(home, "Listed Attributes").text.StartsWith("未挂牌") &&
                Control<Text>(home, "Listed Name").text == target.Draft.PlayerIdentity.Nickname,
                "The followed unlisted rival opens in the comparison profile.");
            Click(home, "Investigate Listed Player");
            Click(home, "Confirm Scout Search");
            Click(home, "Back To Listing");
            Click(home, "Review Transfer Terms");
            Check(!ButtonByName(home, "Accept Listed Transfer").IsInteractable() &&
                Control<Text>(home, "Transfer Review Status").text.Contains($"还差 {cost} 杯赛积分") &&
                !(bool)Invoke(market, "TryBuy", direct[index], day) && league.Balance == balance && league.CupPoints == 0,
                "Scouting is free and a direct offer cannot be accepted without cup points.");
            Click(home, "Cancel Transfer Review");
            ValidateFollowedOffers(home, league, direct[index]);
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");

            Invoke(league, "EarnCupPoints", cost);
            var later = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", later);
            var resumed = Restore(league, later);
            PlayerPrefs.SetInt(language, 1);
            ShowMarket(home, resumed, later, "Market Analyst Tasks");
            Click(home, "Market Investigations 0");
            Check(Control<Text>(home, "Investigation Offer Status").text.Contains("Unlisted · Approach by"),
                "An unlisted scouting report includes the deadline after reopening in English.");
            Click(home, "Review Investigation Offer");
            var quote = Read(Read(home, "contractMarketView"), "listing");
            var live = Read(resumed, "ContractMarket");
            var seller = (LegacyOpeningLeague.LeagueTeam)Read(quote, "Seller");
            int seat = Array.FindIndex(seller.Members.ToArray(), player => player.Id == id);
            Check(Player(quote).Id == id && seat >= 0 && seat < 5 && (bool)Read(quote, "Direct") &&
                (bool)Invoke(live, "IsFollowed", id) && !(bool)Invoke(live, "TryBuy", direct[index], later),
                "Reopen the same direct rival by ID and reject stale quotes.");
            Click(home, "Unlisted Players Tab");
            Click(home, "Toggle Followed Listings");
            Check(Read(Read(home, "contractMarketView"), "listing") == quote &&
                ButtonByName(home, "Toggle Followed Listings").transform.Find("Checkmark").gameObject.activeInHierarchy &&
                  ButtonByName(home, "Toggle Followed Listings").transform.parent.Find("Label").GetComponent<Text>().text == "Favourites" &&
                Control<Text>(home, "Listed Transfer Filter Result").text == "Players found: 1",
                "From a report, resume the live offer through the English favourites list after a day change.");
            long fee = (long)Read(Invoke(live, "FeeFor", quote, later), "Cash");
            balance = resumed.Balance;
            int points = resumed.CupPoints;
            int outgoing = PlayerTeam(resumed).Members[2].Id;
            Click(home, "Compare Listed Player");
            Control<RectTransform>(home, "Listed Player Profile").Find("TabsBg/1 (2)").GetComponent<Button>().onClick.Invoke();
            Click(home, "Use Listed Slot");
            Click(home, "Review Transfer Terms");
            var form = Control<RectTransform>(home, "UIContractTransfer");
            Check(form.Find("Contract/Bg/Title").GetComponent<Text>().text.Contains("Unlisted") &&
                form.Find("Contract/SignFee").GetComponent<Text>().text.Contains("0") &&
                resumed.Balance == balance && resumed.CupPoints == points, "Reviewing a direct transfer is free.");
            Click(home, "Accept Listed Transfer");
            // Favourites includes squad members. Keep the follow, retire the offer and keep the receipt.
            var own = Control<Button>(home, "Own Player Transfer");
            Check(Control<Text>(home, "Listed Transfer Filter Result").text == "Players found: 1" &&
                (bool)Invoke(live, "IsFollowed", id) && !own.IsInteractable() &&
                own.GetComponentInChildren<Text>().text == "My player" &&
                Control<RectTransform>(home, "Transfer Quote Side").Find("Title/Text").GetComponent<Text>().text == "Transfer receipt" &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name is "Confirm Contract Transaction" or "Negotiate Transfer"),
                "Only the signed player remains in Favourites, marked as ours with no second payable quote.");
            var updated = resumed.Teams.Single(team => team.Id == seller.Id);
            int replacement = updated.Members[seat].Id;
            Check(replacement != id && updated.Members.Count == seller.Members.Count &&
                updated.Members.Where((_, i) => i != seat).SequenceEqual(seller.Members.Where((_, i) => i != seat)) &&
                !(bool)Invoke(live, "TryBuy", quote, later) && resumed.Balance == balance - fee &&
                resumed.CupPoints == points - cost && PlayerTeam(resumed).Members[2].Id == id &&
                Reserves(resumed).Single().Id == outgoing && (int)Invoke(Read(resumed, "Scouting"), "ActiveCount", later) == 0,
                "Charge once, replace the seller's starter in place, start the signing and release the analyst.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Dismiss Free Market");
            Click(home, "Close Scouting");
            var tomorrow = later.AddDays(1);
            Invoke(resumed, "AdvanceManagementDay", tomorrow);
            var reopened = Restore(resumed, tomorrow);
            var signed = PlayerTeam(reopened).Members[2];
            var history = ((IEnumerable)Read(Read(reopened, "ContractMarket"), "CompletedTransfers")).Cast<object>().Single();
            Check(((Member)Read(ArrivalLetters(reopened, tomorrow).Single(), "Player")).Id == id,
                "The direct approach must issue one arrival letter from the signed player.");
            Check(((Member)Read(history, "Member")).Id == id && (long)Read(history, "Cash") == fee &&
                (DateTime)Read(history, "Date") == later && ((LegacyOpeningLeague.LeagueTeam)Read(history, "OtherClub")).Id == seller.Id,
                "History contains exactly one direct transfer at the accepted fee and date.");
            Check(signed.Id == id && signed.Contract.Equals((Terms)Read(quote, "Contract")) &&
                Reserves(reopened).Single().Id == outgoing && reopened.Balance == resumed.Balance &&
                reopened.CupPoints == resumed.CupPoints && reopened.Teams.Single(team => team.Id == seller.Id).Members[seat].Id == replacement &&
                Invoke(Read(reopened, "ContractMarket"), "FindOffer", seller.Id, id, tomorrow) == null,
                "The original contract, both squads and settlement survive the next management day and JSON reload.");
            PlayerPrefs.SetInt(language, 0);
        }

        private static void ValidateCrossDivisionApproach(LegacyOpeningHomeView home, LegacyOpeningConfig config,
            LegacyOpeningLeague.ClubIdentity club)
        {
            const string language = "ESC2027.Language";
            PlayerPrefs.SetInt(language, 0);
            var league = new LegacyOpeningLeague(config, club, 1729, 1729);
            league.SelectLeague(league.LeagueOptions.Single(option => option.Level == 3).Id);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.ConfirmTeam();
            var day = league.OpeningDate;
            var market = Read(league, "ContractMarket");
            var scouting = Read(league, "Scouting");
            var offers = ((IEnumerable)Invoke(market, "DirectOffers", day)).Cast<object>().ToArray();
            Member Player(object row) => (Member)Read(row, "Player");
            LegacyOpeningConfig Division(object row) => (LegacyOpeningConfig)Read(row, "Division");
            var auction = (System.Collections.Generic.HashSet<int>)Invoke(market, "ListedAiReserves", day);
            Check(offers.All(row => !auction.Contains(Player(row).Id) && Player(row).TeamId != PlayerTeam(league).Id) &&
                offers.Select(row => Player(row).Id).Distinct().Count() == offers.Length,
                "All tiers exclude the manager's players and active auctions, even those outside the listed tab.");
            var upper = offers.First(row => Division(row).Level == 4);
            var lower = offers.First(row => Division(row).Level == 2 &&
                (league.GameType == LegacyOpeningConfig.Game.FPS || Division(row).Division != config.Division) &&
                ((LegacyOpeningLeague.LeagueTeam)Read(row, "Seller")).Members.Take(5).Contains(Player(row)) &&
                !(bool)Read(Invoke(scouting, "GetSpectatorReport", Player(row).Id, day), "FullKnowledge") &&
                (long)Read(row, "Cash") < league.Balance);
            int id = Player(lower).Id, sellerId = Player(lower).TeamId;
            Invoke(league, "EarnCupPoints", Math.Max((int)Read(lower, "CupPoints"), (int)Read(upper, "CupPoints")));
            long balance = league.Balance;
            int points = league.CupPoints;
            ShowMarket(home, league, day, "Open Unlisted Transfers");
            Click(home, "Open Listed Transfer Filters");
            Control<RectTransform>(home, "Market Filter Conditions").Find("attribute").GetComponent<Button>().onClick.Invoke();
            Click(home, "Market Ability 2");
            Check(Control<Dropdown>(home, "Listed Filter Kind").value == 4 &&
                Control<Dropdown>(home, "Listed Filter Option").value == 2 &&
                Control<InputField>(home, "Listed Filter First").isActiveAndEnabled,
                "The original ability menu selects the matching numeric rule for this game.");
            Click(home, "Cancel Listed Transfer Filters");
            Check(((Array)Invoke(market, "CaptureFilters")).Length == 0, "Cancel drops the unsaved ability rule.");
            void FilterTo(object target)
            {
                Click(home, "Open Listed Transfer Filters");
                var strip = Control<RectTransform>(home, "Market Filter Conditions");
                Check(strip.Find("condition/Arrow").GetComponent<Image>().sprite.name == "btn_arrow3" &&
                    strip.Find("Apply Listed Transfer Filters/Text").GetComponent<Text>().text == "搜索选手",
                    "The original market condition bar supplies the arrow and search action.");
                strip.Find("condition").GetComponent<Button>().onClick.Invoke();
                Click(home, "Market Condition League");
                var options = Control<Dropdown>(home, "Listed Filter Option");
                int selected = options.options.FindIndex(option => option.text == (string)Read(Division(target), "LeagueNameChinese"));
                Check(selected >= 0, "Each current selling league must be selectable by name.");
                options.value = selected;
                Click(home, "Apply Listed Transfer Filters");
                var rows = ((IEnumerable)Invoke(Read(home, "contractMarketView"), "FilteredListings")).Cast<object>().ToArray();
                Check(rows.Length > 0 && rows.All(row => Division(row).LeagueId == Division(target).LeagueId),
                    "The selected league filters current registrations only.");
                int index = Array.IndexOf(rows, target);
                Check(index >= 0, "Keep the live quote when filtering.");
                for (int i = 0; i < index / 10; i++) Click(home, "Next Contract Page");
                home.GetComponentsInChildren<Button>().Where(button => button.name == "Contract Candidate")
                    .ElementAt(index % 10).onClick.Invoke();
                Click(home, "Compare Market Player");
            }
            FilterTo(upper);
            Check(Control<Text>(home, "Listed Plan Hint").text.Contains("超级联赛") &&
                !ButtonByName(home, "Use Listed Slot").IsInteractable(), "Show the required tier before planning.");
            Click(home, "Back To Listing");
            Click(home, "Review Transfer Terms");
            Check(!ButtonByName(home, "Accept Listed Transfer").IsInteractable() &&
                Control<Text>(home, "Transfer Review Status").text.Contains("超级联赛") &&
                !(bool)Invoke(market, "TryBuy", upper, day) && league.Balance == balance && league.CupPoints == points,
                "Points cannot override a league requirement. A declined approach must cost nothing.");
            Click(home, "Cancel Transfer Review");
            Click(home, "Open Listed Transfer Filters");
            Click(home, "Clear Listed Transfer Filters");
            FilterTo(lower);
            Click(home, "Investigate Listed Player");
            Click(home, "Confirm Scout Search");
            Click(home, "Back To Listing");
            Check(league.Balance == balance && league.CupPoints == points && (int)Invoke(scouting, "ActiveCount", day) == 1,
                "A visiting starter can be investigated without paying the fee.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");

            var later = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", later);
            var resumed = Restore(league, later);
            PlayerPrefs.SetInt(language, 1);
            ShowMarket(home, resumed, later, "Market Analyst Tasks");
            Click(home, "Market Investigations 0");
            Check(Control<Text>(home, "Investigation Offer Status").text.Contains("Challenger League"),
                "The report names the current selling league after changing languages.");
            Click(home, "Review Investigation Offer");
            Click(home, "Unlisted Players Tab");
            Click(home, "Open Listed Transfer Filters");
            Check(ButtonByName(home, "Edit Listed Filter 0").GetComponentInChildren<Text>().text ==
                "League is " + Read(Division(lower), "LeagueAbbreviation"), "The saved league ID relocalizes to its abbreviation.");
            Click(home, "Edit Listed Filter 0");
            Check(Control<Dropdown>(home, "Listed Filter Option").captionText.text ==
                (string)Read(Division(lower), "LeagueDisplayName"), "The reopened league menu shows the localized full name.");
            Click(home, "Dismiss Listed Transfer Filters");
            var live = Read(resumed, "ContractMarket");
            var quote = Read(Read(home, "contractMarketView"), "listing");
            Check(quote == Invoke(live, "FindOffer", sellerId, id, later) && (bool)Read(quote, "Direct"),
                "Leaving the report and dismissing filters keeps the current seller and player.");
            var fee = (long)Read(Invoke(live, "FeeFor", quote, later), "Cash");
            var cost = (int)Invoke(live, "CupPointsFor", quote, later);
            balance = resumed.Balance;
            points = resumed.CupPoints;
            int outgoing = PlayerTeam(resumed).Members[1].Id;
            Click(home, "Plan Transfer Lineup");
            Click(home, "Plan Transfer Slot 1");
            Click(home, "Review Transfer Terms");
            Click(home, "Accept Listed Transfer");
            Check(resumed.Balance == balance - fee && resumed.CupPoints == points - cost &&
                !(bool)Invoke(live, "TryBuy", quote, later), "One payment at the current price, even on retry.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Dismiss Free Market");
            Click(home, "Close Scouting");
            var next = later.AddDays(1);
            Invoke(resumed, "AdvanceManagementDay", next);
            var saved = Restore(resumed, next);
            var seller = (LegacyOpeningLeague.LeagueTeam)Invoke(saved, "GetMatchTeam", sellerId);
            var signed = PlayerTeam(saved).Members[1];
            Check(signed.Id == id && signed.Contract.Equals((Terms)Read(quote, "Contract")) &&
                Reserves(saved).Single().Id == outgoing && seller.Members.All(player => player.Id != id) &&
                seller.Members.Take(5).Count() == 5 && saved.Balance == resumed.Balance && saved.CupPoints == resumed.CupPoints &&
                ((Array)Invoke(Read(saved, "Scouting"), "Capture")).Length == 0,
                "Across tiers both rosters, terms, settlement and the released investigation survive the next day and reload.");
            PlayerPrefs.SetInt(language, 0);
        }

        private static void ValidateVisitingBuyerReport(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var market = Read(league, "ContractMarket");
            var scouting = Read(league, "Scouting");
            var last = (DateTime)Invoke(market, "WindowCloses", league.OpeningDate);
            var domestic = league.Teams.Select(team => team.Id).ToHashSet();
            // Use a genuine bid. The player is still listed at the first checkpoint.
            for (var day = league.OpeningDate; day < last; day = day.AddDays(1))
            {
                Invoke(league, "AdvanceAiReserveDeals", day);
                foreach (var deal in (IEnumerable)Invoke(league, "CaptureAiReserveDeals"))
                {
                    int buyer = (int)Read(deal, "buyerId");
                    if ((DateTime)Read(deal, "BidDay") != day || domestic.Contains(buyer))
                        continue;
                    int seller = (int)Read(deal, "sellerId"), id = (int)Read(deal, "memberId");
                    var listed = Invoke(market, "FindOffer", seller, id, day);
                    if (listed == null || (bool)Read(listed, "Direct") ||
                        !(bool)Invoke(scouting, "InvestigateRival", id, day, Invoke(league, "DefaultObserverId", day)))
                        continue;
                    Invoke(market, "ToggleFollow", id);
                    var pending = Restore(league, day);
                    var delivery = day.AddDays(1);
                    Invoke(pending, "AdvanceAiReserveDeals", delivery);
                    var delivered = Restore(pending, delivery);
                    var live = Read(delivered, "ContractMarket");
                    var current = (Member)Invoke(Read(delivered, "Scouting"), "TaskRival", id, delivery);
                    var offer = Invoke(live, "FindOffer", buyer, id, delivery);
                    Check(current != null && current.TeamId == buyer && current.Contract.StartDate == delivery &&
                        Invoke(live, "FindOffer", seller, id, delivery) == null && (bool)Invoke(live, "IsFollowed", id) &&
                        offer != null && (bool)Read(offer, "Direct") && current.Contract.Equals((Terms)Read(offer, "Contract")),
                        "After AI delivery the old report follows the player to the buyer's new contract without a second listing.");
                    ShowMarket(home, delivered, delivery, "Market Analyst Tasks");
                    Click(home, "Market Investigations 0");
                    Click(home, "Review Investigation Offer");
                    Click(home, "Unlisted Players Tab");
                    Click(home, "Toggle Followed Listings");
                    Check(Read(Read(home, "contractMarketView"), "listing") == offer &&
                        home.GetComponentsInChildren<Button>().Count(button => button.name == "Contract Candidate") == 1,
                        "The old report and favourites resolve the same visiting buyer and unlisted quote.");
                    Click(home, "Dismiss Contract Market");
                    Click(home, "Dismiss Free Market");
                    Click(home, "Close Scouting");
                    return;
                }
            }
            Check(false, "Expected a shared MOBA auction won by a visiting buyer before the final day.");
        }

        private static void ValidateVisitingListing(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            const string language = "ESC2027.Language";
            var day = league.OpeningDate;
            var market = Read(league, "ContractMarket");
            var model = Read(league, "Scouting");
            var rows = ((IEnumerable)Invoke(market, "Listings", day)).Cast<object>().ToArray();
            Invoke(league, "EarnCupPoints", rows.Max(row => (int)Invoke(market, "CupPointsFor", row, day)));
            Member Player(object row) => (Member)Read(row, "Player");
            int index = Array.FindIndex(rows, row => !league.Teams.Any(team => team.Id == Player(row).TeamId) &&
                !(bool)Read(Invoke(model, "GetSpectatorReport", Player(row).Id, day), "FullKnowledge") &&
                ((string)Invoke(market, "TransferBlock", row, day)).Length == 0);
            Check(index >= 0, "The shared MOBA pool offers a scoutable reserve from another division.");
            var target = Player(rows[index]);
            int id = target.Id;
            string name = target.Draft.PlayerIdentity.Nickname;
            long balance = league.Balance;
            int points = league.CupPoints;
            int days = (int)Read(model, "Duration");
            ShowMarket(home, league, day, "Open Listed Transfers");
            for (int p = 0; p < index / 10; p++)
                Click(home, "Next Contract Page");
            home.GetComponentsInChildren<Button>().Where(b => b.name == "Contract Candidate")
                .ElementAt(index % 10).onClick.Invoke();
            Click(home, "Back To Listing");
            Click(home, "Scout Listed Player");
            Check(Control<Text>(home, "Listed Name").text == name && !(bool)Invoke(model, "IsRival", id),
                "Browsing a visiting player opens the profile without registering an assignment.");
            Click(home, "Investigate Listed Player");
            Click(home, "Confirm Scout Search");
            Check((int)Invoke(model, "ActiveCount", day) == 1 && !(bool)Invoke(model, "InvestigateRival", id, day, 0) &&
                !(bool)Invoke(model, "InvestigateRival", PlayerTeam(league).Members[0].Id, day, 0) &&
                league.Balance == balance && league.CupPoints == points,
                "Only one investigation may run for the listed rival. No charge or own-team assignment.");
            Click(home, "Investigate Listed Player");
            Click(home, "Confirm Scout Search");
            Click(home, "Stop Scout Search");
            Check(!(bool)Invoke(model, "IsRival", id) && (int)Invoke(model, "ActiveCount", day) == 0,
                "Cancelling the only external assignment releases the slot and does not grant permanent access.");
            Click(home, "Investigate Listed Player");
            Click(home, "Confirm Scout Search");
            Click(home, "Back To Listing");
            Click(home, "Dismiss Contract Market");
            Click(home, "Market Analyst Tasks");
            Click(home, "Market Investigations 0");
            Check(Control<Text>(home, "Investigation Name").text == name &&
                Control<Text>(home, "Investigation Offer Status").text.Contains("已挂牌"),
                "The analyst tab resolves the visiting club and its live listing.");
            Click(home, "Close Investigation Profile");
            Click(home, "Dismiss Free Market");
            Click(home, "Close Scouting");

            var later = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", later);
            var resumed = Restore(league, later);
            PlayerPrefs.SetInt(language, 1);
            Invoke(home, "Show", resumed, later);
            Click(home, "scouting");
            Click(home, "Browse Rival Clubs");
            Click(home, "Active Investigation");
            Check(Control<Text>(home, "Investigation Name").text == name &&
                Control<Text>(home, "Investigation Transfer Price").text.StartsWith("Listed · Transfer fee ", StringComparison.Ordinal) &&
                Control<Text>(home, "Investigation Offer Status").text.Contains("Window closes"),
                "An external investigation opens its profile from the scouting desk after reload.");
            Click(home, "Review Investigation Offer");
            var quote = Read(Read(home, "contractMarketView"), "listing");
            Check(Player(quote).Id == id, "Return to the same player, independent of the local rival list.");
            var activeMarket = Read(resumed, "ContractMarket");
            long cash = (long)Read(Invoke(activeMarket, "FeeFor", quote, later), "Cash");
            int fee = (int)Invoke(activeMarket, "CupPointsFor", quote, later);
            balance = resumed.Balance;
            points = resumed.CupPoints;
            Click(home, "Compare Listed Player");
            Control<RectTransform>(home, "Listed Player Profile").Find("TabsBg/1 (1)").GetComponent<Button>().onClick.Invoke();
            Click(home, "Use Listed Slot");
            Click(home, "Review Transfer Terms");
            Click(home, "Accept Listed Transfer");
            Check(PlayerTeam(resumed).Members[1].Id == id && resumed.Balance == balance - cash &&
                resumed.CupPoints == points - fee && ((Array)Invoke(Read(resumed, "Scouting"), "Capture")).Length == 0,
                "Buying from another division ends scouting, debits the current quote and starts the player.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Dismiss Free Market");
            Click(home, "Close Scouting");
            var tomorrow = later.AddDays(1);
            Invoke(resumed, "AdvanceManagementDay", tomorrow);
            var bought = Restore(resumed, tomorrow);
            Check(PlayerTeam(bought).Members[1].Id == id && bought.Balance == resumed.Balance &&
                bought.CupPoints == resumed.CupPoints && ((Array)Invoke(Read(bought, "Scouting"), "Capture")).Length == 0,
                "Reopening preserves the visiting signing without restoring the analyst assignment.");

            // Continue the unpaid branch. Another club may have bought the same player meanwhile.
            for (int i = 2; i <= days; i++)
                Invoke(league, "AdvanceManagementDay", day.AddDays(i));
            var due = day.AddDays(days);
            var completed = Restore(league, due);
            var scouting = Read(completed, "Scouting");
            var report = Invoke(scouting, "GetReport", id, due);
            Check((int)Read(report, "Completed") == 1 && (int)Read(report, "Remaining") == 0 &&
                (int)Invoke(scouting, "ActiveCount", due) == 0, "The report matures once and frees the analyst.");
            ShowMarket(home, completed, due, "Market Analyst Tasks");
            Click(home, "Toggle Market Task History");
            Click(home, "Market Investigations 0");
            var owner = (Member)Invoke(scouting, "TaskRival", id, due);
            string club = ((LegacyOpeningLeague.LeagueTeam)Invoke(completed, "GetMatchTeam", owner.TeamId)).Name;
            string status = Control<Text>(home, "Investigation Offer Status").text;
            var move = Invoke(scouting, "MoveSinceAssignment", owner, due);
            if (move == null)
                Check(status.StartsWith(club + " ·", StringComparison.Ordinal), "An unchanged listing must name its club.");
            else
            {
                int seller = (int)Read(move, "sellerId");
                string previousClub = ((LegacyOpeningLeague.LeagueTeam)Invoke(completed, "GetMatchTeam", seller)).Name;
                Check((int)Read(move, "buyerId") == owner.TeamId && seller != owner.TeamId &&
                    status.IndexOf($" · Moved from {previousClub} to {club}\n", StringComparison.Ordinal) > 0,
                    "A completed transfer must identify both the seller and the current club after the delivery date.");
            }
            Check(Control<Text>(home, "Investigation Name").text == name,
                "The completed report must still identify the assigned player after reload.");
            Click(home, "Close Investigation Profile");
            Click(home, "Dismiss Free Market");
            Click(home, "Close Scouting");
            PlayerPrefs.SetInt(language, 0);
        }

        private static void ValidateFreeAgentComparison(LegacyOpeningHomeView home, LegacyOpeningLeague league, object view)
        {
            const string open = "Compare Free Agents";
            const string confirm = "Confirm Free Agent Signing";
            var candidates = ((IEnumerable)Invoke(view, "Available")).Cast<object>().ToArray();
            var selected = Read(view, "selected");
            var other = candidates.First(candidate => candidate != selected);
            var choice = Invoke(view, "Choice");
            var market = Read(league, "Recruitment");
            long balance = league.Balance;
            string summary = Control<Text>(home, "Signing Summary").text;
            string Name(object candidate) => "Compare Candidate " + Read(candidate, "Sequence");
            Transform Results() => (Transform)Read(view, "results");
            Transform[] Rows() => Results().Find("Scroll View/Viewport/Content").Cast<Transform>()
                .Where(row => row.gameObject.activeInHierarchy).ToArray();
            Transform Row(object candidate) => Rows().Single(row => row.name == Name(candidate));
            void Press(Transform node)
            {
                var button = node.GetComponent<Button>();
                Check(node.gameObject.activeInHierarchy && button.IsInteractable(), node.name + " comparison action.");
                button.onClick.Invoke();
            }
            void Tab(int index) => Press(Results().parent.Find($"TabsBg/1 ({index})"));
            var quotes = candidates.ToDictionary(Name, c => Invoke(market, "Quote", c, league.OpeningDate, choice));
            long Fee(string key) => (long)Read(quotes[key], "SigningFee");
            Click(home, open);
            Check(!ButtonByName(home, confirm).IsInteractable() && Rows().Length == candidates.Length &&
                Results().Find("title/fee").GetComponent<Text>().text == "Signing fee",
                "Comparison blocks the underlying confirmation and lists only current candidates.");
            int Styles(object candidate) =>
                ((IEnumerable)Read(Read(Read(candidate, "Player"), "Development"), "Styles")).Cast<string>().Count();
            var styleHeader = Results().Find("title/style");
            Press(styleHeader);
            Check(styleHeader.GetComponent<Text>().text == "Styles" && styleHeader.Find("Image").gameObject.activeSelf &&
                Rows().Select(row => row.name).SequenceEqual(candidates.OrderBy(Styles).Select(Name)) &&
                candidates.All(c => Row(c).Find("style").GetComponent<Text>().text == Styles(c).ToString()),
                "Order by the actual number of styles, including players without styles.");
            Press(styleHeader);
            var ranked = candidates.OrderByDescending(Styles).ToArray();
            Check(Rows().Select(row => row.name).SequenceEqual(ranked.Select(Name)) &&
                ButtonByName(home, "Apply Free Agent Order").GetComponentInChildren<Text>().text == "Use this order",
                "Reverse style count without changing the order of ties.");
            Click(home, "Apply Free Agent Order");
            Check(((IEnumerable)Invoke(view, "Available")).Cast<object>().SequenceEqual(ranked) &&
                Read(view, "selected") == selected && ButtonByName(home, confirm).IsInteractable() &&
                Control<Text>(home, "Signing Summary").text == summary && league.Balance == balance &&
                ButtonByName(home, "Sort Free Agent Follows").GetComponentInChildren<Text>().text == "Reset order",
                "Use the ranking without losing the offer, charging a fee or switching players.");
            Click(home, "Sort Free Agent Follows");
            Check(((IEnumerable)Invoke(view, "Available")).Cast<object>().SequenceEqual(candidates),
                "Reset restores the original market order.");
            Click(home, open);
            long Value(object candidate) => (long)Read(Read(quotes[Name(candidate)], "Terms"), "PlayerValue");
            string FormattedValue(object candidate) => (string)view.GetType().GetMethod("Dollars",
                BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { Value(candidate) });
            var valueHeader = Results().Find("title/value");
            Press(valueHeader);
            Check(valueHeader.GetComponent<Text>().text == "Value" && valueHeader.Find("Image").gameObject.activeSelf &&
                Rows().Select(row => row.name).SequenceEqual(candidates.OrderBy(Value).Select(Name)) &&
                candidates.All(c => Row(c).Find("value").GetComponent<Text>().text == FormattedValue(c)),
                "Fully known values use the contract valuation and current currency, independently of the fee.");
            Press(valueHeader);
            Check(Rows().Select(row => row.name).SequenceEqual(candidates.OrderByDescending(Value).Select(Name)) &&
                Read(view, "selected") == selected && league.Balance == balance, "Reverse value order without changing the offer.");
            foreach (var key in new[] { "age", "id", "nation", "position", "rating", "salary", "follow", "fee" })
                Press(Results().Find("title/" + key));
            Check(Rows().Select(row => Fee(row.name)).SequenceEqual(quotes.Keys.Select(Fee).OrderBy(fee => fee)) &&
                Results().Find("title/fee/Image").gameObject.activeSelf, "Sort by numeric fee and mark the active heading.");
            Press(Results().Find("title/fee"));
            Check(Rows().Select(row => Fee(row.name)).SequenceEqual(quotes.Keys.Select(Fee).OrderByDescending(fee => fee)),
                "Reverse the fee order.");
            Tab(2);
            Check(!((Button)Read(view, "applyOrder")).gameObject.activeInHierarchy,
                "A filtered comparison cannot replace the signing list.");
            Check(Rows().Length == quotes.Values.Count(q => (bool)Invoke(market, "CanAfford", q)) &&
                Rows().All(row => (bool)Invoke(market, "CanAfford", quotes[row.name])), "Filter by the actual signing fee.");
            Tab(0);
            Press(Row(other).Find("follow"));
            Tab(1);
            Check(Rows().Single().name == Name(other) && Row(other).Find("follow/Image").gameObject.activeSelf,
                "Following a comparison row filters by player ID.");
            var filtered = Row(other);
            var starters = PlayerTeam(league).Members.ToArray();
            Press(filtered);
            Transform Profile() => ((Transform)Read(view, "comparison")).Find("Free Agent Profile");
            Check(!Results().gameObject.activeInHierarchy &&
                Profile().GetComponentsInChildren<Text>().Any(label => label.name == "Rating" &&
                    label.text.Contains("Value " + FormattedValue(other))) &&
                Control<Text>(home, "Candidate Name").text == filtered.Find("nickName").GetComponent<Text>().text &&
                Control<Text>(home, "Candidate Costs").text.Contains(filtered.Find("salary").GetComponent<Text>().text) &&
                Control<Text>(home, "Candidate Costs").text.Contains(filtered.Find("fee").GetComponent<Text>().text.Split('\n')[0]),
                "Inspect the row and its quote without switching negotiations.");
            for (int i = 0; i < starters.Length; i++)
            {
                Press(Profile().Find($"TabsBg/1 ({i})"));
                Check(Control<Text>(home, "Starter Name").text == "Starter · " + starters[i].Draft.PlayerIdentity.Nickname &&
                    Control<Text>(home, "Starter Difference").text.Contains("Offer difference"),
                    "Compare each current starter.");
            }
            Check(!ButtonByName(home, "Investigate Free Agent").IsInteractable() &&
                ButtonByName(home, "Investigate Free Agent").GetComponentInChildren<Text>().text == "Fully scouted",
                "Special offers are already known and cannot consume an analyst slot.");
            Click(home, "Close Free Agent Profile");
            Check(Rows().Single() == filtered && Read(view, "selected") == selected && (bool)Read(view, "negotiated") &&
                (int)Read(view, "plannedSlot") == 2 && PlayerTeam(league).Members.SequenceEqual(starters) && league.Balance == balance,
                "Return to the same filtered row without changing the offer, lineup, placement or cash.");
            Press(Row(other).Find("follow"));
            Check(Rows().Length == 0 && Results().Find("Text").gameObject.activeSelf, "Empty followed list offers a way back.");
            Click(home, "Close Free Agent Comparison");
            Check(Read(view, "selected") == selected && Control<Text>(home, "Signing Summary").text == summary &&
                ButtonByName(home, confirm).IsInteractable(), "Closing comparison preserves the accepted offer and placement.");

            Click(home, open);
            string pay = Row(other).Find("salary").GetComponent<Text>().text;
            string feeText = Row(other).Find("fee").GetComponent<Text>().text.Split('\n')[0];
            Press(Row(other).Find("signbtn"));
            Check(Read(view, "selected") == other && choice.Equals(Invoke(view, "Choice")) &&
                (int)Read(view, "plannedSlot") == -1 && !(bool)Read(view, "negotiated") && !ButtonByName(home, confirm).IsInteractable() &&
                Control<Text>(home, "Contract Value 0").text == pay && Control<Text>(home, "Contract Value 3").text == feeText,
                "Switching players carries the settings but recalculates amounts and clears consent and placement.");
            Click(home, open);
            Press(Row(selected));
            Press(Profile().Find("TabsBg/1 (2)"));
            Click(home, "Use Profile Slot");
            Check(Read(view, "selected") == selected && league.Balance == balance && !ButtonByName(home, confirm).IsInteractable() &&
                (int)Read(view, "plannedSlot") == 2 && Read(view, "plannedStarter") == starters[2] &&
                PlayerTeam(league).Members.SequenceEqual(starters) && Control<Text>(home, "Signing Summary").text == summary,
                "Planning from a different profile neither charges nor revives an old agreement.");
            Click(home, "Submit Free Agent Offer");
            Check(Control<Text>(home, "Signing Summary").text == summary && ButtonByName(home, confirm).IsInteractable(),
                "The selected player can negotiate again and continue to signing.");
        }

        private static string[] ValidateCandidateRelations(Transform profile, LegacyOpeningLeague league, object report, bool english)
        {
            var side = profile.Find("Investigation Player Side");
            var open = side == null ? profile.Find("View Candidate Relationships").GetComponent<Button>() :
                side.GetComponentsInChildren<Button>().Single(b => b.name is "Open Listed Player Relationships" or "Open Free Player Relationships");
            float known = ((float)Read(report, "Current") + (float)Read(report, "Potential")) / 2;
            string caption = open.GetComponentInChildren<Text>().text;
            string percent = (int)(known * 100) + "%";
            Check(open.IsInteractable() == (known >= .5f) && (side == null
                ? caption.Contains(percent) && caption.Contains(english ? "Relationships" : "查看关系")
                : open.transform.parent.Find("ProgressText").GetComponent<Text>().text == percent),
                "The profile must explain its actual knowledge gate.");
            long balance = league.Balance;
            int points = league.CupPoints;
            var model = Read(league, "TeamRelations");
            string Before() => JsonUtility.ToJson(Invoke(model, "Capture"));
            string before = Before();
            open.onClick.Invoke();
            var layer = profile.Find("Relationship Preview");
            var sheet = layer?.Find("Candidate Relationships");
            var graph = sheet?.Find("Relation/Relation/Scroll View/Viewport/Content/Relationship Graph");
            if (known < .5f)
            {
                Check(graph == null && caption.Contains("50%"), "A disabled button must never disclose relationships.");
                return null;
            }
            var team = PlayerTeam(league).Members.Concat(Reserves(league)).ToArray();
            Transform Node(int index) => graph.Find("Relationship Player " + index);
            Check(!open.IsInteractable() && graph.gameObject.activeInHierarchy &&
                Node(0).Find("Head/Image (1)").gameObject.activeSelf &&
                Node(0).Find("Relation/Text").GetComponent<Text>().text == (english ? "Candidate" : "候选人") &&
                graph.Find("Connections").childCount == team.Length &&
                graph.Find("Connections/Link 1/Arrow (1)").GetComponent<Image>().sprite.name == "btn_arrow6" &&
                Node(1).Find("Relation").GetComponent<Image>().sprite.name == "kuang_bg" &&
                Node(0).Find("Head/overall").gameObject.activeSelf == (bool)Read(report, "FullKnowledge") &&
                Node(1).Find("Head/overall/starMask").childCount == 5, "Focus the candidate and include the full roster.");
            var labels = team.Select((member, i) =>
            {
                var row = Node(i + 1);
                Check(row.Find("nickname").GetComponent<Text>().text == member.Draft.PlayerIdentity.Nickname,
                    "The relationship belongs to the displayed teammate.");
                return row.Find("Relation/Text").GetComponent<Text>().text;
            }).ToArray();
            var list = sheet.Find("Relation/Member/ScrollView/Viewport/Content");
            Check(list.Cast<Transform>().Count(row => row.gameObject.activeSelf) == team.Length + 1 &&
                sheet.Find("Relation/Activity/Items").GetComponentsInChildren<Button>().All(action => !action.IsInteractable()),
                "Include the candidate separately and lock team activities in a preview.");
            Node(1).GetComponent<Button>().onClick.Invoke();
            Check(layer.Find("Relationship Club Profile").gameObject.activeSelf &&
                Node(0).Find("Head/Image (1)").gameObject.activeSelf, "Map inspection must preserve the centre.");
            list.Find("Relationship Roster 1").GetComponent<Button>().onClick.Invoke();
            Check(Node(1).Find("Head/Image (1)").gameObject.activeSelf && !Node(0).Find("Head/Image (1)").gameObject.activeSelf &&
                Node(0).GetComponent<Button>().IsInteractable(), "Choose a teammate from the original roster strip.");
            list.Find("Relationship Roster 0").GetComponent<Button>().onClick.Invoke();
            Check(layer.Find("Relationship Candidate Profile").gameObject.activeSelf &&
                Node(0).Find("Head/Image (1)").gameObject.activeSelf, "Restore the candidate without a second preview.");
            sheet.Find("UICenter/Close Candidate Relationships").GetComponent<Button>().onClick.Invoke();
            Check(open.IsInteractable() && !graph.gameObject.activeInHierarchy && league.Balance == balance &&
                league.CupPoints == points && Before() == before, "Preview cannot mutate team relationships or charge for a transfer.");
            return labels;
        }

        private static void ValidateFreeAgentFilters(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var day = league.OpeningDate;
            long balance = league.Balance;
            int points = league.CupPoints;
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            ShowMarket(home, league, day, null);
            var view = Read(home, "recruitment");
            var market = Read(league, "ContractMarket");
            object[] Rows() => ((IEnumerable)Invoke(view, "Available")).Cast<object>().ToArray();
            var all = Rows();
            var target = all.First();
            LegacyStarterRoster.Starter Draft(object candidate) => (LegacyStarterRoster.Starter)Read(candidate, "Player");
            int Age(object candidate) => day.Year - Draft(candidate).PlayerIdentity.BirthDate.Year;
            const string open = "Open Free Agent Filters", apply = "Apply Listed Transfer Filters";
            Dropdown Kind() => Control<Dropdown>(home, "Listed Filter Kind");
            Dropdown Option() => Control<Dropdown>(home, "Listed Filter Option");
            Dropdown Comparison() => Control<Dropdown>(home, "Listed Filter Comparison");
            Click(home, "Follow Free Agent");
            Click(home, "Open Unlisted Transfers");
            Click(home, "Toggle Followed Listings");
            Click(home, "Open Listed Transfer Filters");
            Control<RectTransform>(home, "Market Filter Conditions").Find("condition").GetComponent<Button>().onClick.Invoke();
            Click(home, "Market Condition Contract");
            Option().value = 1;
            Check(Option().captionText.text == "自由选手", "Contract search offers free agents.");
            Click(home, apply);
            Check(Rows().SequenceEqual(new[] { target }) && Read(view, "selected") == target &&
                ButtonByName(home, open).GetComponentInChildren<Text>().text == "已关注 1" &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Close Contract Market"),
                "An exclusive free-agent search carries the follow filter to the live free market.");

            Click(home, "Free Agent");
            Click(home, "Free Agent Squad Options");
            Click(home, "Plan Free Agent Placement");
            Click(home, "Plan Free Agent Slot 2");
            Click(home, open);
            var followed = ButtonByName(home, "Followed Free Agents Only");
            Check(followed.transform.Find("Background/Checkmark").gameObject.activeSelf &&
                !ButtonByName(home, "Submit Free Agent Offer").IsInteractable(), "Filter dialog blocks the offer beneath it.");
            Click(home, "Followed Free Agents Only");
            Click(home, "Dismiss Listed Transfer Filters");
            Check(Rows().Single() == target && (int)Read(view, "plannedSlot") == 2, "Cancel keeps the filter and lineup.");
            Click(home, "Follow Free Agent");
            Check(Rows().Length == 0 && Read(view, "selected") == null && (int)Read(view, "plannedSlot") == -1 &&
                Control<Text>(home, "Market Status").text.Contains("未扣费") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Free Agent Signing"),
                "Removing the last follow clears the selection and any planned start.");
            Click(home, "Toggle Free Agent Filters");
            Check(Rows().SequenceEqual(all) && (bool)Read(market, "FreeAgentsOnly"), "Pausing a search keeps saved rules.");

            Click(home, open);
            Kind().value = 1;
            Control<InputField>(home, "Listed Filter First").text = Age(target).ToString(CultureInfo.InvariantCulture);
            Click(home, apply);
            var peers = all.Where(candidate => Age(candidate) == Age(target)).ToArray();
            Check(Rows().SequenceEqual(peers), "Age narrows the live free-agent list.");
            Click(home, "Compare Free Agents");
            Check(((IEnumerable)Read(view, "displayedCandidates")).Cast<object>().SequenceEqual(peers),
                "The original comparison table and the offer list use the same search.");
            Click(home, "Close Free Agent Comparison");
            Click(home, open);
            Kind().value = 5;
            Click(home, apply);
            Check(!Rows().Any(), "A free agent has no current league.");
            Click(home, open);
            Click(home, "Edit Listed Filter 2");
            Comparison().value = 1;
            Click(home, apply);
            Check(!Rows().Any(), "Not in league also requires a team.");
            Invoke(view, "ShowProspect", target);
            Check(Read(view, "selected") == target && (bool)Read(market, "FreeAgentsOnly"),
                "A direct scouting link can reveal a live prospect without erasing the saved search.");
            Click(home, "Close Free Agent Profile");
            Click(home, "Close Free Agent Comparison");
            Click(home, open);
            Click(home, "Clear Listed Transfer Filters");
            Click(home, "Open Listed Transfers");
            Click(home, "Open Listed Transfer Filters");
            Kind().value = 6;
            Comparison().value = 1;
            Option().value = 0;
            Click(home, "Save Listed Transfer Condition");
            Kind().value = 6;
            Comparison().value = 1;
            Option().value = 2;
            Click(home, apply);
            Check((bool)Read(market, "FreeAgentsOnly") && Rows().SequenceEqual(all) &&
                ButtonByName(home, "Toggle Free Agent Filters").GetComponentInChildren<Text>().text == "退出筛选",
                "Excluding both listed and unlisted players selects only free agents.");
            Click(home, "Open Listed Transfers");
            Click(home, "Open Listed Transfer Filters");
            Click(home, "Edit Listed Filter 1");
            Control<Dropdown>(home, "Listed Filter Join").value = 1;
            Click(home, apply);
            Check(!(bool)Read(market, "FreeAgentsOnly") && ButtonByName(home, "Contract Candidate").IsInteractable(),
                "OR reopens contracted results and stays on the selected tab.");
            Click(home, "Open Listed Transfer Filters");
            Click(home, "Clear Listed Transfer Filters");
            Click(home, "Open Listed Transfer Filters");
            Kind().value = 3;
            Comparison().value = 1;
            Control<InputField>(home, "Listed Filter First").text = "0";
            Click(home, "Search Free Agents With Filters");
            Check(Rows().SequenceEqual(all.Where(candidate => !(bool)Read(Invoke(Read(league, "Scouting"),
                "ProspectReport", candidate, day), "FullKnowledge"))) && league.Balance == balance && league.CupPoints == points,
                "A zero value cap uses undisclosed values as zero. Navigating and planning cost nothing.");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
        }

        private static void ValidatePlannedSigning(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            const string plan = "Plan Free Agent Placement";
            const string confirm = "Confirm Free Agent Signing";
            const string language = "ESC2027.Language";
            PlayerPrefs.SetInt(language, 1);
            var day = league.OpeningDate;
            var original = PlayerTeam(league).Members.ToArray();
            long balance = league.Balance;
            int points = league.CupPoints;
            ShowMarket(home, league, day, null);
            Click(home, "Free Agent");
            Click(home, "Free Agent Squad Options");
            var view = Read(home, "recruitment");
            var candidate = Read(view, "selected");
            int id = (int)Invoke(league, "RecruitedMemberId", Read(candidate, "Sequence"));
            for (int i = 0; i < 3; i++)
                Click(home, "Next Clause 0");
            Click(home, "Next Clause 3");
            Click(home, "Next Clause 4");
            var quote = Invoke(Read(league, "Recruitment"), "Quote", candidate, day, Invoke(view, "Choice"));
            long fee = (long)Read(quote, "SigningFee");
            Click(home, "Submit Free Agent Offer");
            Click(home, plan);
            Click(home, "Plan Free Agent Slot 2");
            string summary = Control<Text>(home, "Signing Summary").text;
            var role = Control<Dropdown>(home, "Free Agent Contract Role");
            Check(role.captionText.text == "Bench" && role.template != null && role.itemText != null &&
                role.options.Select(option => option.text).SequenceEqual(new[] { "Starter", "Bench" }),
                "The contract dropdown uses the original starter / bench order.");
            role.value = 0;
            Click(home, plan);
            Check(Control<Text>(home, "Reserve Slot Hint").text.Contains("keeps the starter promise"),
                "The starting promise survives a bench assignment.");
            Click(home, "Cancel Reserve Slot");
            ButtonByName(home, confirm).onClick.Invoke();
            Check(!ButtonByName(home, confirm).IsInteractable() && league.Balance == balance && Reserves(league).Length == 0 &&
                Control<Text>(home, "Signing Summary").text.Contains("Starter contract") &&
                Control<Text>(home, "Market Status").text.Contains("Submit a new offer") &&
                (int)Read(view, "plannedSlot") == 2, "Changing the promise invalidates consent without losing placement.");
            role.value = 1;
            Check(!ButtonByName(home, confirm).IsInteractable(), "Restoring a clause cannot revive a previous acceptance.");
            Click(home, "Submit Free Agent Offer");
            ValidateMarketSearchCancellation(home, league);
            Check(Read(view, "selected") == candidate && Control<Text>(home, "Signing Summary").text == summary &&
                ButtonByName(home, confirm).IsInteractable() && league.Balance == balance && league.CupPoints == points,
                "Starting and cancelling scouting preserves the accepted offer, fee and planned slot.");
            ValidateFreeAgentComparison(home, league, view);
            Click(home, "Follow Free Agent");
            Click(home, "Sort Free Agent Follows");
            Check(ButtonByName(home, "Follow Free Agent").GetComponentInChildren<Text>().text == "Unfollow",
                "A followed free agent appears first.");
            Click(home, "Sort Free Agent Follows");
            Check(home.GetComponentsInChildren<Button>().Last(button => button.name == "Follow Free Agent")
                    .GetComponentInChildren<Text>().text == "Unfollow" &&
                Read(view, "selected") == candidate && Control<Text>(home, "Signing Summary").text == summary &&
                ButtonByName(home, confirm).IsInteractable() && league.Balance == balance && league.CupPoints == points,
                "Sorting followed players last preserves the offer and planned position.");
            Click(home, "Sort Free Agent Follows");
            Check(fee > 0 && summary.Contains("Bench contract") && summary.Contains(original[2].Draft.PlayerIdentity.Nickname + " to bench") &&
                summary.Contains("Due now " + Control<Text>(home, "Contract Value 3").text) &&
                ButtonByName(home, confirm).GetComponentInChildren<Text>().text == "Sign and start",
                "Show the promised role, both destinations and the actual fee before signing.");
            Click(home, plan);
            Click(home, "Cancel Reserve Slot");
            Check(Control<Text>(home, "Signing Summary").text == summary, "Cancel keeps the planned position.");
            Click(home, plan);
            Click(home, "Plan Free Agent Bench");
            Check(Control<Text>(home, "Signing Summary").text.Contains("Joins the bench") &&
                ButtonByName(home, confirm).IsInteractable() && PlayerTeam(league).Members.SequenceEqual(original) &&
                league.Balance == balance, "Switching back to the bench preserves the offer without payment.");
            Click(home, plan);
            Click(home, "Plan Free Agent Slot 2");
            league.ExchangeMobaStarters(2, 3);
            Click(home, confirm);
            ButtonByName(home, confirm).onClick.Invoke();
            Check(Control<Text>(home, "Market Status").text.Contains("No fee charged") && league.Balance == balance &&
                Reserves(league).Length == 0 && PlayerTeam(league).Members[2] == original[3] && !ButtonByName(home, confirm).IsInteractable(),
                "A changed starter invalidates the confirmation, including repeated clicks.");
            league.ExchangeMobaStarters(2, 3);
            Click(home, "Compare Free Agents");
            Click(home, "Compare Candidate " + Read(candidate, "Sequence"));
            var profile = ((Transform)Read(view, "comparison")).Find("Free Agent Profile");
            profile.Find("TabsBg/1 (2)").GetComponent<Button>().onClick.Invoke();
            var preview = ValidateCandidateRelations(profile, league, Invoke(Read(league, "Scouting"), "ProspectReport",
                candidate, day), true);
            Check(preview != null && preview.Length == original.Length, "The special offer is known before signing.");
            Click(home, "Use Profile Slot");
            Click(home, "Submit Free Agent Offer");
            Click(home, "Open Listed Transfers");
            Click(home, "Open Listed Transfer Filters");
            Control<Dropdown>(home, "Listed Filter Kind").value = 6;
            Control<Dropdown>(home, "Listed Filter Option").value = 1;
            Click(home, "Apply Listed Transfer Filters");
            Check(Read(view, "selected") == candidate && (int)Read(view, "plannedSlot") == 2 &&
                ButtonByName(home, confirm).IsInteractable() && league.Balance == balance && league.CupPoints == points,
                "Returning through a matching search preserves the accepted offer and starter without payment.");
            PlayerPrefs.SetInt(language, 0);
            Click(home, "Compare Free Agents");
            var table = (Transform)Read(view, "results");
            Check(table.Find("title/style").GetComponent<Text>().text == "风格数" &&
                ButtonByName(home, "Apply Free Agent Order").GetComponentInChildren<Text>().text == "按此顺序返回",
                "Chinese comparison labels identify the count and the return action.");
            table.Find("title/fee").GetComponent<Button>().onClick.Invoke();
            var remaining = table.Find("Scroll View/Viewport/Content").Cast<Transform>()
                .Where(row => row.gameObject.activeInHierarchy && row.name != "Compare Candidate " + Read(candidate, "Sequence"))
                .Select(row => row.name).ToArray();
            PlayerPrefs.SetInt(language, 1);
            Click(home, "Apply Free Agent Order");
            Click(home, confirm);
            Click(home, "Confirm Free Signing Payment");
            ButtonByName(home, confirm).onClick.Invoke();
            Check(((IEnumerable)Invoke(view, "Available")).Cast<object>()
                .Select(c => "Compare Candidate " + Read(c, "Sequence")).SequenceEqual(remaining) &&
                "Compare Candidate " + Read(Read(view, "selected"), "Sequence") == remaining.First(),
                "The signed player drops out and the next contract follows the copied fee order.");
            Check(PlayerTeam(league).Members[2].Id == id && Reserves(league).Single() == original[2] &&
                league.Balance == balance - fee && league.CupPoints == points &&
                Control<Text>(home, "Market Status").text.Contains(original[2].Draft.PlayerIdentity.Nickname + " moved to the bench"),
                "Start the recruit, bench the chosen player and charge exactly one signing fee.");
            Click(home, "Review Signed Player");
            Check(((Member)Read(Read(home, "contractMarketView"), "member")).Id == id &&
                Control<Text>(home, "Contract Details").text.Contains("Current lineup · Starter") &&
                Control<Text>(home, "Renewal Agreement").text.Contains("Promised role · Bench"),
                "Starting the player does not rewrite the signed promise.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
            var next = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", next);
            var restored = Restore(league, next);
            Check((bool)Invoke(Read(restored, "ContractMarket"), "IsFollowed", id) &&
                PlayerTeam(restored).Members[2].Id == id && Reserves(restored).Single().Id == original[2].Id &&
                !PlayerTeam(restored).Members[2].Contract.IsStarting &&
                PlayerTeam(restored).Members[2].Contract.MatchBonus == ((Terms)Read(quote, "Terms")).MatchBonus &&
                restored.Balance == league.Balance && restored.CupPoints == league.CupPoints,
                "The next day's checkpoint preserves placement, fee and bonus.");
            var relations = Read(restored, "TeamRelations");
            string[] names = { "Hostile", "Cold", "Neutral", "Friendly", "Close" };
            Check(original.Select(player => names[2 + Convert.ToInt32(Invoke(relations, "GetRelation", player.Id, id))])
                    .SequenceEqual(preview),
                "Every pre-signing relationship, including the displaced starter, must match the reopened squad.");
            PlayerPrefs.SetInt(language, 0);
            ShowMarket(home, restored, next, null);
            var reopened = Read(home, "recruitment");
            Check((bool)Read(reopened, "useMarketFilters") &&
                ((IEnumerable)Invoke(reopened, "Available")).Cast<object>().All(item =>
                    (int)Invoke(restored, "RecruitedMemberId", Read(item, "Sequence")) != id),
                "Reopen the saved free-agent search on the next day's live pool, excluding the signed player.");
            Click(home, "Open Free Agent Filters");
            Check(ButtonByName(home, "Edit Listed Filter 0").GetComponentInChildren<Text>().text.Contains("自由选手"),
                "The English contract rule reopens in Chinese.");
            Click(home, "Cancel Listed Transfer Filters");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
        }

        private static void ValidatePlannedTransfer(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var day = league.OpeningDate;
            var market = Read(league, "ContractMarket");
            var rows = ((IEnumerable)Invoke(market, "Listings", day)).Cast<object>().ToArray();
            Invoke(league, "EarnCupPoints", rows.Max(row => (int)Invoke(market, "CupPointsFor", row, day)));
            var quote = rows.First(row => ((string)Invoke(market, "TransferBlock", row, day)).Length == 0);
            var target = (Member)Read(quote, "Player");
            var original = PlayerTeam(league).Members.ToArray();
            long balance = league.Balance;
            int points = league.CupPoints;
            const string confirm = "Confirm Contract Transaction";
            const string plan = "Plan Transfer Lineup";
            void OpenQuote(bool fromScout)
            {
                ShowMarket(home, league, day, "Open Listed Transfers");
                var view = Read(home, "contractMarketView");
                if (fromScout)
                {
                    Check(ButtonByName(home, "Sort Listings Age").GetComponentInChildren<Text>().text == "年龄",
                        "The Chinese listing header identifies age.");
                    Invoke(view, "FocusScoutedListing", quote);
                    Check(!ButtonByName(home, "Sort Listings Name").IsInteractable() &&
                        !home.GetComponentsInChildren<Button>().Any(b => b.name == "Open Listed Transfer Filters"),
                        "A direct scout lookup must not allow sorting or filtering away the single target.");
                    return;
                }
                Button[] Candidates() => home.GetComponentsInChildren<Button>().Where(b => b.name == "Contract Candidate").ToArray();
                string Nick(object row) => ((Member)Read(row, "Player")).Draft.PlayerIdentity.Nickname;
                void CheckPage(object[] sorted, int offset)
                {
                    var shown = Candidates();
                    var expected = sorted.Skip(offset).Take(10).ToArray();
                    Check(shown.Length == expected.Length && shown.Select((button, i) =>
                        button.transform.Find("nickName").GetComponent<Text>().text == Nick(expected[i])).All(ok => ok),
                        "Sort all matching listings before paging.");
                }
                Click(home, "Sort Listings Age");
                var age = ButtonByName(home, "Sort Listings Age");
                var arrow = age.transform.Find("Direction").GetComponent<Image>();
                Check(age.GetComponentInChildren<Text>().text == "Age" && arrow.isActiveAndEnabled &&
                    arrow.sprite.name == "btn_arrow" && Mathf.Approximately(arrow.transform.localEulerAngles.z, 90),
                    "English age sort uses the original ascending arrow.");
                CheckPage(rows.OrderBy(row => day.Year - ((Member)Read(row, "Player")).Draft.PlayerIdentity.BirthDate.Year).ToArray(), 0);
                Click(home, "Sort Listings Age");
                Check(Mathf.Approximately(arrow.transform.localEulerAngles.z, 270), "Repeat to reverse the sort.");
                CheckPage(rows.OrderByDescending(row => day.Year - ((Member)Read(row, "Player")).Draft.PlayerIdentity.BirthDate.Year).ToArray(), 0);
                Click(home, "Sort Listings Value");
                CheckPage(rows.OrderBy(row => (long)Invoke(market, "ListedPlayerValue", row, day)).ToArray(), 0);
                Member Player(object row) => (Member)Read(row, "Player");
                Click(home, "Sort Listings Position");
                string MainRole(object row) => Player(row).Draft.Positions[0];
                string[] roles = { "Top", "Jungle", "Mid", "Adc", "Support" };
                CheckPage(league.GameType == LegacyOpeningConfig.Game.FPS ? rows.OrderBy(MainRole).ToArray() :
                    rows.OrderBy(row => Array.IndexOf(roles, MainRole(row))).ToArray(), 0);
                Click(home, "Sort Listings Nation");
                CheckPage(rows.OrderBy(row => Player(row).Draft.PlayerIdentity.Nation).ToArray(), 0);
                Click(home, "Sort Listings Styles");
                CheckPage(rows.OrderBy(row => Player(row).Draft.Development.Styles.Count).ToArray(), 0);
                Click(home, "Sort Listings Club");
                CheckPage(rows.OrderBy(row => ((LegacyOpeningLeague.LeagueTeam)Read(row, "Seller")).Name).ToArray(), 0);
                Click(home, "Sort Listings Ability");
                Check(Candidates().All(button => button.transform.Find("state").GetComponent<Text>().text.Contains("Ability known: ")),
                    "Show scouting knowledge separately from the ability order.");
                Click(home, "Sort Listings Default");
                CheckPage(rows, 0);
                Click(home, "Sort Listings Name");
                var byName = rows.OrderBy(Nick).ToArray();
                int index = Array.IndexOf(byName, quote);
                for (int i = 0; i < index / 10; i++)
                    Click(home, "Next Contract Page");
                CheckPage(byName, index / 10 * 10);
                Candidates()[index % 10].onClick.Invoke();
                Check(Control<Text>(home, "Listed Name").text == Nick(quote) &&
                    ButtonByName(home, "Back To Listing").GetComponentInChildren<Text>().text == "View quote",
                    "Sorted English rows open the correct profile and offer a quote.");
                Click(home, "Back To Listing");
                Check(Read(view, "listing") == quote, "Selecting a sorted result must open that exact quote.");
            }
            void CompareSlot(int index)
            {
                Click(home, "Compare Listed Player");
                var profile = Control<RectTransform>(home, "Listed Player Profile");
                profile.Find($"TabsBg/1 ({index})").GetComponent<Button>().onClick.Invoke();
                Check(Control<Text>(home, "Listed Name").text == target.Draft.PlayerIdentity.Nickname &&
                    Control<Text>(home, "Listed Starter").text.Contains(original[index].Draft.PlayerIdentity.Nickname) &&
                    Control<Text>(home, "Listed Attributes").text.Contains(" · ") &&
                    Control<Text>(home, "Starter Attributes").text.Contains(" · ") &&
                    !home.GetComponentsInChildren<Button>().Any(button => button.name == confirm),
                    "The listing and starter stay side by side without exposing a payment button.");
            }
            OpenQuote(true);
            var panel = Control<RectTransform>(home, "Contract Market Panel");
            var listedTab = ButtonByName(home, "Listed Players Tab");
            var highlight = (RectTransform)panel.Find("TabsBg/Btn_Select");
            Check(listedTab.GetComponentInChildren<Text>().text == "转会市场" &&
                Control<Text>(home, "Contract Market Heading").text.Contains("球探报告") &&
                ButtonByName(home, "Inspect Transfer Target").IsInteractable() &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Toggle Followed Listings") &&
                highlight.anchoredPosition == ((RectTransform)listedTab.transform).anchoredPosition &&
                !highlight.GetComponent<Image>().raycastTarget && panel.Find("Bg").gameObject.activeInHierarchy,
                "Listed transfers use the third UICenter tab without intercepting pointer input.");
            Click(home, "Open Listed Transfer History");
            Click(home, "Close Transfer History");
            Check(Read(Read(home, "contractMarketView"), "listing") == quote, "History returns to the scouted quote.");
            Click(home, "Listed Players Tab");
            Check(Read(Read(home, "contractMarketView"), "scoutedListing") == null &&
                ButtonByName(home, "Open Listed Transfer Filters").IsInteractable(), "The listing tab resumes saved filters.");
            Click(home, "Listed To Tasks");
            Check(Control<RectTransform>(home, "Market Tasks").gameObject.activeInHierarchy,
                "Reach analyst tasks directly from the third tab.");
            Click(home, "Open Listed Transfers");
            Click(home, "Listed To Free Market");
            Check(Control<RectTransform>(home, "Original Transfer Free Market").gameObject.activeInHierarchy &&
                ButtonByName(home, "Free Agent").IsInteractable(),
                "Return to free agents even after entering from tasks.");
            Click(home, "Open Listed Transfers");
            Invoke(Read(home, "contractMarketView"), "FocusScoutedListing", quote);
            CompareSlot(3);
            Click(home, "Close Listed Profile");
            Check(Control<Text>(home, "Contract Costs").text.Contains("加入替补") &&
                league.Balance == balance && league.CupPoints == points, "Closing the profile does not plan or pay.");
            Click(home, plan);
            Check(!ButtonByName(home, confirm).IsInteractable() &&
                ButtonByName(home, "Plan Transfer Slot 2").GetComponentInChildren<Text>().text.Contains(original[2].Draft.PlayerIdentity.Nickname),
                "Preview names the displaced starter and prevents payment until the picker closes.");
            Click(home, "Plan Transfer Slot 2");
            Click(home, "Contract Candidate");
            Check(Control<Text>(home, "Listed Starter").text.Contains(original[2].Draft.PlayerIdentity.Nickname) &&
                league.Balance == balance && league.CupPoints == points, "Reopening the row preserves placement without payment.");
            Click(home, "Close Listed Profile");
            CompareSlot(3);
            Click(home, "Back To Listing");
            Check(Control<Text>(home, "Contract Costs").text.Contains(original[2].Draft.PlayerIdentity.Nickname),
                "Comparing another starter preserves the previous placement.");
            CompareSlot(3);
            league.ExchangeMobaStarters(3, 4);
            Click(home, "Use Listed Slot");
            Check(Control<Text>(home, "Contract Status").text.Contains("未扣费") &&
                league.Balance == balance && league.CupPoints == points, "Reject a stale comparison without charging.");
            league.ExchangeMobaStarters(3, 4);
            Click(home, plan);
            Click(home, "Cancel Transfer Plan");
            Check(ButtonByName(home, confirm).GetComponentInChildren<Text>().text == "确认转会并首发" &&
                Control<Text>(home, "Contract Costs").text.Contains(original[2].Draft.PlayerIdentity.Nickname + " 转替补"),
                "Back retains the planned starter.");
            Click(home, "Review Transfer Terms");
            var chineseForm = Control<RectTransform>(home, "UIContractTransfer");
            Check(chineseForm.Find("Contract/Bg/SeasonBonusLabel").GetComponent<Text>().text == "联赛冠军奖" &&
                chineseForm.Find("Transfer Placement").GetComponent<Text>().text.Contains(original[2].Draft.PlayerIdentity.Nickname) &&
                chineseForm.Find("Team/attitude/Image").GetComponent<Image>().sprite.name == "face_2" &&
                chineseForm.Find("TeamRequire/content/Item/icon").GetComponent<Image>().sprite.name == "face_1",
                "The Chinese contract, league eligibility and planned starter use the selected player.");
            Click(home, "Cancel Transfer Review");
            Check(league.Balance == balance && league.CupPoints == points &&
                (int)Read(Read(home, "contractMarketView"), "purchaseSlot") == 2, "Cancel preserves the unpaid plan.");
            Click(home, "Review Transfer Terms");
            league.ExchangeMobaStarters(2, 3);
            Click(home, "Accept Listed Transfer");
            Check(Control<Text>(home, "Contract Status").text.Contains("未扣费") &&
                league.Balance == balance && league.CupPoints == points && Reserves(league).Length == 0,
                "The original contract dialog must recheck the displaced starter on confirmation.");
            league.ExchangeMobaStarters(2, 3);
            Click(home, plan);
            Click(home, "Plan Transfer Slot 2");
            league.ExchangeMobaStarters(2, 3);
            Click(home, confirm);
            ButtonByName(home, confirm).onClick.Invoke();
            Check(!ButtonByName(home, confirm).IsInteractable() && Control<Text>(home, "Contract Status").text.Contains("未扣费") &&
                league.Balance == balance && league.CupPoints == points && Reserves(league).Length == 0,
                "An outdated choice cannot displace a different starter or charge on a repeated click.");
            Click(home, plan);
            Click(home, "Plan Transfer Bench");
            Check(Control<Text>(home, "Contract Costs").text.Contains("加入替补") && ButtonByName(home, confirm).IsInteractable(),
                "Explicitly selecting the bench clears the outdated plan.");
            league.ExchangeMobaStarters(2, 3);
            Click(home, plan);
            Click(home, "Plan Transfer Slot 4");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            OpenQuote(false);
            Check(Control<Text>(home, "Contract Costs").text.Contains("Joins the bench") &&
                PlayerTeam(league).Members.SequenceEqual(original), "Leaving without confirmation discards the plan.");
            CompareSlot(1);
            Check(Control<Text>(home, "Listed Price").text.Contains("Monthly pay"), "Show the inherited monthly pay.");
            Click(home, "Use Listed Slot");
            Check(PlayerTeam(league).Members.SequenceEqual(original) && league.Balance == balance &&
                league.CupPoints == points, "Planning does not transfer money, points or players.");
            Click(home, "Sort Listings Follow");
            var sortedView = Read(home, "contractMarketView");
            int selected = Array.IndexOf(rows, quote);
            Check((int)Read(sortedView, "page") == selected / 10, "Tied follow states retain the initial market order.");
            home.GetComponentsInChildren<Button>().Where(b => b.name == "Follow Listed Player").ElementAt(selected % 10).onClick.Invoke();
            Click(home, "Sort Listings Follow");
            Check((bool)Invoke(market, "IsFollowed", target.Id) && Read(sortedView, "listing") == quote &&
                (int)Read(sortedView, "purchaseSlot") == 1 && (int)Read(sortedView, "page") == 0 &&
                ButtonByName(home, "Contract Candidate").transform.Find("nickName").GetComponent<Text>().text == target.Draft.PlayerIdentity.Nickname,
                "Follow sorting tracks the selected player across pages without losing the planned starter.");
            var submit = ButtonByName(home, confirm);
            Check(submit.GetComponentInChildren<Text>().text == "Sign and start", "The button must disclose the lineup change.");
            Click(home, "Review Transfer Terms");
            var form = Control<RectTransform>(home, "UIContractTransfer");
            var terms = (Terms)Read(quote, "Contract");
            var formatMoney = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true)
                .GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic);
            string Money(long value) => (string)formatMoney.Invoke(null, new object[] { value, false });
            string Value(string path) => form.Find(path).GetComponent<Text>().text;
            Check(Value("Member/Head/name") == target.Draft.PlayerIdentity.Nickname &&
                Value("Team/communicate/msg") == "We're very interested in this deal." &&
                Value("Team/clubicon/name") == ((LegacyOpeningLeague.LeagueTeam)Read(quote, "Seller")).Name &&
                Value("Contract/Bg/MatchBonusLabel") == "Win bonus" && Value("Contract/Bg/SeasonBonusLabel") == "League title bonus" &&
                Value("Contract/SignFee") == Money(0) && Value("Contract/Salary") == Money(terms.MonthlySalary) &&
                Value("Contract/MatchBonus") == Money(terms.MatchBonus) && Value("Contract/SeasonBonus") == Money(terms.SeasonBonus) &&
                Value("Contract/Penalty") == Money(terms.Penalty) && Value("Contract/TransferFee") == Money((long)Read(quote, "Cash")) &&
                Value("CostRequire/ItemMoney/item/value/Label") == Value("Contract/TransferFee") &&
                Value("Transfer Placement").Contains(original[1].Draft.PlayerIdentity.Nickname),
                "Verify the carried terms separately from the immediate debit, seller and displaced starter.");
            submit.onClick.Invoke();
            var accept = ButtonByName(home, "Accept Listed Transfer");
            Check(league.Balance == balance && accept.GetComponentInChildren<Text>().text == "Sign and start",
                "Only the foreground review can commit the selected placement.");
            Click(home, "Accept Listed Transfer");
            accept.onClick.Invoke();
            submit.onClick.Invoke();
            Check(PlayerTeam(league).Members[1].Id == target.Id && Reserves(league).Single() == original[1] &&
                league.Balance == balance - (long)Read(quote, "Cash") &&
                league.CupPoints == points - (int)Invoke(market, "CupPointsFor", quote, day) &&
                Control<Text>(home, "Contract Status").text.Contains(original[1].Draft.PlayerIdentity.Nickname + " moved to the bench"),
                "Confirm once to buy, start and record both sides of the swap.");
            Check(!((IEnumerable)Invoke(market, "Listings", day)).Cast<object>().Any(row => ((Member)Read(row, "Player")).Id == target.Id),
                "A followed signing must leave the live listing pool.");
            Click(home, "Choose Purchased Slot");
            Check(((Member)Read(Read(home, "contractMarketView"), "member")).Id == target.Id,
                "The receipt opens the registered starter's contract.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
            var tomorrow = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", tomorrow);
            var reopened = Restore(league, tomorrow);
            Check(((Member)Read(ArrivalLetters(reopened, tomorrow).Single(), "Player")).Id == target.Id,
                "Repeating a listed purchase cannot generate another arrival letter.");
            Check(PlayerTeam(reopened).Members[1].Id == target.Id && Reserves(reopened).Single().Id == original[1].Id &&
                PlayerTeam(reopened).Members[1].Contract.Equals(terms) &&
                reopened.Balance == league.Balance && reopened.CupPoints == league.CupPoints,
                "Restore the transfer and final lineup without charging again.");
            PlayerPrefs.SetInt("ESC2027.Language", 0);
        }

        private static void ValidatePublicityTransfer(LegacyOpeningHomeView home, LegacyOpeningConfig config,
            LegacyOpeningLeague.ClubIdentity club)
        {
            // Pick a real opening one point below a club impression threshold. The first unlocked
            // platform at 200% gains one point on a roll of 3 or 4. No checkpoint fields are edited.
            var start = LegacyOpeningConfig.StartDate;
            int seed = Enumerable.Range(1729, 2048).First(candidate =>
            {
                var opening = new System.Random(candidate ^ 0x213997);
                opening.Next();
                int impression = -15 + opening.Next() % 30;
                var gains = new System.Random(candidate ^ (int)(start.Ticks / TimeSpan.TicksPerDay) ^ 0x29a017);
                gains.Next();
                gains.Next();
                return (impression == -1 || impression == 9) && gains.Next() % 4 >= 2;
            });
            var league = CreateClub(config, club, seed);
            var market = Read(league, "ContractMarket");
            var publicity = Read(league, "Publicity");
            var platforms = (IEnumerable)publicity.GetType().GetProperty("Platforms", BindingFlags.Static |
                BindingFlags.NonPublic).GetValue(null);
            var initial = ((IEnumerable)Invoke(market, "Listings", start)).Cast<object>().ToArray();
            Check((bool)Invoke(publicity, "TryStart", platforms.Cast<object>().First(), 1, 2f, start),
                "The opening platform must allow a one-week campaign.");
            var day = start.AddDays(6);
            for (var cursor = start.AddDays(1); cursor <= day; cursor = cursor.AddDays(1))
                Invoke(league, "AdvanceManagementDay", cursor);
            var before = (float)Invoke(publicity, "TransferCost", day.AddDays(-1));
            var after = (float)Invoke(publicity, "TransferCost", day);
            Check(after < before, "Settlement must improve club reputation within the original listing window.");
            var rows = ((IEnumerable)Invoke(market, "Listings", day)).Cast<object>().ToArray();
            Invoke(league, "EarnCupPoints", rows.Max(row => (int)Invoke(market, "CupPointsFor", row, day)));
            var quote = rows.First(row => initial.Contains(row) && (string)Invoke(market, "TransferBlock", row, day) == "");
            int id = ((Member)Read(quote, "Player")).Id;
            long openingPrice = (long)Read(quote, "Cash");
            float baseCost = (float)Read(quote, "BaseCost");
            long expected = (long)(baseCost + baseCost * (after - 1f));
            long funds = league.Balance;
            int points = league.CupPoints - (int)Invoke(market, "CupPointsFor", quote, day);
            Check(expected < openingPrice && (long)Read(Invoke(market, "FeeFor", quote, day.AddDays(-1)), "Cash") == openingPrice,
                "Keep the base price and apply the new club rate only from the settlement date.");
            var legacy = Restore(league, day);
            ShowMarket(home, league, day, "Open Listed Transfers");
            var view = Read(home, "contractMarketView");
            Invoke(view, "FocusScoutedListing", quote);
            Click(home, "Review Transfer Terms");
            var form = Control<RectTransform>(home, "UIContractTransfer");
            string fee = (string)view.GetType().GetMethod("Money", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { expected });
            Check(form.Find("Contract/TransferFee").GetComponent<Text>().text == fee &&
                form.Find("Club Adjusted Fee").GetComponent<Text>().text.Contains(fee),
                "The contract and the club adjustment must quote the same payable amount.");
            Click(home, "Accept Listed Transfer");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");

            void VerifyPurchase(LegacyOpeningLeague state, long price)
            {
                var history = ((IEnumerable)Read(Read(state, "ContractMarket"), "CompletedTransfers")).Cast<object>().Single();
                Check(state.Balance == funds - price && state.CupPoints == points && Reserves(state).Single().Id == id &&
                    (long)Read(history, "Cash") == price, "Match the debit, points, squad and history across checkpoint replay.");
            }
            VerifyPurchase(league, expected);
            var tomorrow = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", tomorrow);
            VerifyPurchase(Restore(league, tomorrow), expected);

            // Exercise the old journal path with the same campaign and the original listing price.
            var oldMarket = Read(legacy, "ContractMarket");
            var oldQuote = ((IEnumerable)Invoke(oldMarket, "Listings", day)).Cast<object>()
                .Single(row => ((Member)Read(row, "Player")).Id == id);
            Check((bool)Invoke(oldMarket, "ApplyPurchase", oldQuote, day, false), "The original opening quote was affordable.");
            VerifyPurchase(Restore(legacy, day), openingPrice);
        }

        private static void ValidateMarketSearchCancellation(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var model = Read(league, "Scouting");
            object Active() => Invoke(model, "CurrentSeek", 0);
            Click(home, "Market Scout Search");
            Check(Control<Text>(home, "Search Feedback").text.StartsWith("5 days · No search fee", StringComparison.Ordinal) &&
                !ButtonByName(home, "Confirm Free Agent Signing").IsInteractable(),
                "Analyst selection shows the original search duration and blocks signing underneath.");
            Click(home, "Back From Scout Search");
            Check(Active() == null, "Back leaves the analyst free.");
            Click(home, "Market Scout Search");
            Click(home, "Select Search Analyst 0");
            Click(home, "Confirm Scout Search");
            var task = Active();
            Check(task != null && ButtonByName(home, "Market Scout Search").GetComponentInChildren<Text>().text.Contains("(1)"),
                "Market opens one task and displays the next report.");
            var day = league.OpeningDate;
            var rivals = ((IEnumerable)Read(model, "targets")).Cast<int>().Take(2).ToArray();
            Check((bool)Invoke(model, "TryAssign", rivals[0], day) && (bool)Invoke(model, "TryAssign", rivals[1], day),
                "Two investigations can run alongside one search.");
            Click(home, "Market Analyst Tasks");
            Check(Control<Text>(home, "Market Search Status 0").text == "Searching…" &&
                Control<Text>(home, "Market Search Deadline 0").text.Contains("5 days left") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Free Agent Signing"),
                "The task tab lists the active analyst and hides the unsigned offer.");
            Check(Control<Text>(home, "Market Investigation Deadline 0 1").text.Contains("7 days left"),
                "The second assignment shows remaining days.");
            Click(home, "Market Investigations 0 1");
            Check(ButtonByName(home, "Review Investigation Offer").GetComponentInChildren<Text>().text == "Review transfer offer",
                "Rival reports link to a transfer offer whether the player is listed or unlisted.");
            Click(home, "Manage Report Investigation");
            Check(Control<Text>(home, "Search Details").text.Contains("No investigation fee") &&
                !ButtonByName(home, "Review Investigation Offer").IsInteractable() &&
                ButtonByName(home, "Confirm Scout Search").GetComponentInChildren<Text>().text == "Cancel investigation",
                "An active rival assignment opens its analyst without offering a duplicate.");
            Click(home, "Back From Scout Search");
            Check((int)Invoke(model, "ActiveCount", day) == 2 && Active() == task,
                "Back preserves both investigations and the independent search.");
            Click(home, "Close Investigation Profile");
            Click(home, "Cancel Market Investigation 0 1");
            Check(!ButtonByName(home, "Free Market Tab").IsInteractable() &&
                ButtonByName(home, "Keep Scout Search").GetComponentInChildren<Text>().text == "Keep investigating",
                "The confirmation blocks the market and distinguishes an investigation from a search.");
            Click(home, "Keep Scout Search");
            Check((int)Invoke(model, "ActiveCount", day) == 2, "Keep both investigations.");
            Click(home, "Cancel Market Investigation 0 1");
            Click(home, "Stop Scout Search");
            Check(Active() == task && (int)Invoke(model, "ActiveCount", day) == 1 &&
                Control<Text>(home, "Market Task Feedback").text.Contains("One slot freed.") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Cancel Market Investigation 0 1"),
                "Cancel only the second assignment and keep the search.");
            var copy = Restore(league, day);
            var tomorrow = day.AddDays(1);
            Invoke(copy, "AdvanceManagementDay", tomorrow);
            var restored = Read(Restore(copy, tomorrow), "Scouting");
            Check(Invoke(restored, "ActiveInvestigator", rivals[0], tomorrow, false) != null &&
                Invoke(restored, "ActiveInvestigator", rivals[1], tomorrow, false) == null &&
                Invoke(restored, "CurrentSeek", 0) != null, "Reload keeps the other player and the parallel search.");
            Click(home, "Cancel Market Investigation 0 0");
            Click(home, "Stop Scout Search");
            Click(home, "Manage Market Search 0");
            Click(home, "Confirm Scout Search");
            Click(home, "Keep Scout Search");
            Check(Active() == task && ButtonByName(home, "Confirm Scout Search").GetComponentInChildren<Text>().text == "Stop search",
                "Dismissing the stop prompt preserves the exact task.");
            Click(home, "Confirm Scout Search");
            Click(home, "Stop Scout Search");
            Check(!home.GetComponentsInChildren<Button>().Any(b => b.name == "Manage Market Search 0"),
                "Idle analysts leave the active search column.");
            Click(home, "Toggle Market Task History");
            Check(Control<Text>(home, "Market Search Status 0").text == "Set up search",
                "Stopping the search refreshes the analyst row.");
            Click(home, "Return to Market Offer");
            Check(Active() == null && Read(task, "status").ToString() == "Cancelled" &&
                Invoke(Read(Restore(league, league.OpeningDate), "Scouting"), "CurrentSeek", 0) == null,
                "Confirmed cancellation survives a checkpoint.");
        }

        private static void ValidateProspectInvestigation(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            DateTime day, object candidate)
        {
            var scouting = Read(league, "Scouting");
            long before = league.Balance;
            int id = (int)Invoke(league, "RecruitedMemberId", Read(candidate, "Sequence"));
            int days = (int)Read(scouting, "Duration");
            var initial = Invoke(scouting, "ProspectReport", candidate, day);
            Click(home, "Investigate Free Agent");
            Check(Control<Text>(home, "Search Details").text.Contains("签约截止") &&
                ButtonByName(home, "Confirm Scout Search").GetComponentInChildren<Text>().text == "安排考察",
                "Investigating an individual has a separate deadline and action.");
            Click(home, "Confirm Scout Search");
            Check((int)Invoke(scouting, "ActiveCount", day) == 1 && league.Balance == before &&
                !(bool)Invoke(scouting, "Investigate", candidate, day, 0) &&
                Control<Text>(home, "Prospect Investigation").text.Contains("预计完成"),
                "No fee, duplicate assignment or separate slot for the opening analyst alias.");
            var copy = Restore(league, day);
            var rivals = ((IEnumerable)Read(scouting, "targets")).Cast<int>().Take(3).ToArray();
            Check((bool)Invoke(scouting, "TryAssign", rivals[0], day) &&
                (bool)Invoke(scouting, "TryAssign", rivals[1], day) &&
                !(bool)Invoke(scouting, "TryAssign", rivals[2], day) &&
                (bool)Invoke(scouting, "Cancel", rivals[0], day) && (bool)Invoke(scouting, "Cancel", rivals[1], day),
                "Rival and free-agent investigations share three slots per analyst.");
            Click(home, "Investigate Free Agent");
            Click(home, "Confirm Scout Search");
            Click(home, "Keep Scout Search");
            Check((int)Invoke(scouting, "ActiveCount", day) == 1, "Dismissing the dialog keeps progress.");
            Click(home, "Confirm Scout Search");
            Click(home, "Stop Scout Search");
            Check((int)Invoke(scouting, "ActiveCount", day) == 0 && league.Balance == before &&
                Invoke(scouting, "Prospect", id) == null, "Cancellation frees the slot without altering the offer.");

            Click(home, "Close Free Agent Profile");
            Click(home, "Close Free Agent Comparison");
            for (int i = 1; i <= days; i++)
            {
                var today = day.AddDays(i);
                Invoke(copy, "AdvanceManagementDay", today);
                if (i != 1 && i != days)
                    continue;
                copy = Restore(copy, today);
                var model = Read(copy, "Scouting");
                var restored = Invoke(model, "Prospect", id);
                Check(restored != null, "Reload finds the same player in the original search.");
                var progress = Invoke(model, "ProspectReport", restored, today);
                Check((int)Read(progress, "Remaining") == days - i &&
                    (int)Read(progress, "Completed") == (i == days ? 1 : 0), "Restore the original due date exactly once.");
                if (i == 1 && days > 1)
                    ValidateDeskCancellation(home, Restore(copy, today), today, id, days, rivals[0]);
                if (i == days)
                    Check((float)Read(progress, "Current") > (float)Read(initial, "Current") &&
                        (float)Read(progress, "Potential") > (float)Read(initial, "Potential") &&
                        (int)Invoke(model, "ActiveCount", today) == 0, "The report increases both knowledge values and frees capacity.");
            }
            var completed = Read(copy, "Scouting");
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            Invoke(home, "Show", copy, day.AddDays(days));
            Click(home, "scouting");
            Click(home, "Browse Rival Clubs");
            Check(!home.GetComponentsInChildren<Button>().Any(button => button.name == "Cancel Scouting Task 0"),
                "A completed report has no cancellation action.");
            Click(home, "Open Free Market");
            Click(home, "Market Analyst Tasks");
            Click(home, "Toggle Market Task History");
            Click(home, "Market Investigations 0");
            Check(Control<Text>(home, "Investigation Knowledge").text.Contains("Potential known") &&
                ButtonByName(home, "Review Investigation Offer").GetComponentInChildren<Text>().text == "Review contract offer",
                "Completed reports remain linked to the contract after daily reloads.");
            var reportDay = day.AddDays(days);
            var previous = Invoke(completed, "ProspectReport", Invoke(completed, "Prospect", id), reportDay);
            ValidateCandidateRelations(Control<RectTransform>(home, "Investigation Player"), copy, previous, true);
            if ((bool)Read(previous, "FullKnowledge"))
                Check(!ButtonByName(home, "Manage Report Investigation").IsInteractable(),
                    "A fully scouted player cannot consume another analyst slot.");
            else
            {
                long balance = copy.Balance;
                Click(home, "Manage Report Investigation");
                Check(Control<Text>(home, "Search Details").text.Contains("Sign by ") &&
                    ButtonByName(home, "Confirm Scout Search").GetComponentInChildren<Text>().text == "Investigate",
                    "A fresh assignment shows the signing deadline.");
                Click(home, "Confirm Scout Search");
                Check(copy.Balance == balance && Control<Text>(home, "Market Task Feedback").text.Contains("again. Due "),
                    "Repeat scouting is free and returns to the task list.");
                var next = Restore(copy, reportDay);
                var tomorrow = reportDay.AddDays(1);
                Invoke(next, "AdvanceManagementDay", tomorrow);
                var reloaded = Read(Restore(next, tomorrow), "Scouting");
                var ongoing = Invoke(reloaded, "ProspectReport", Invoke(reloaded, "Prospect", id), tomorrow);
                Check((int)Read(ongoing, "Completed") == 1 && (int)Read(ongoing, "Remaining") == days - 1,
                    "Day advance and reload preserve the first report and the new due date.");
                Click(home, "Market Investigations 0");
                Click(home, "Manage Report Investigation");
                Click(home, "Confirm Scout Search");
                Click(home, "Stop Scout Search");
                var cancelled = Read(Restore(copy, reportDay), "Scouting");
                var retained = Invoke(cancelled, "ProspectReport", Invoke(cancelled, "Prospect", id), reportDay);
                Check((int)Read(retained, "Completed") == 1 && (int)Read(retained, "Remaining") == 0 &&
                    (float)Read(retained, "Current") == (float)Read(previous, "Current") &&
                    (float)Read(retained, "Potential") == (float)Read(previous, "Potential") && copy.Balance == balance,
                    "Cancelling only the repeat assignment preserves earned knowledge after reload.");
                Click(home, "Market Investigations 0");
            }
            Click(home, "Close Investigation Profile");
            Click(home, "Return to Market Offer");
            Click(home, "Close Free Market");
            Click(home, "Free Agent Investigation");
            var reopened = Read(home, "recruitment");
            var prospect = Invoke(completed, "Prospect", id);
            var knowledge = Invoke(completed, "ProspectReport", prospect, day.AddDays(days));
            var profile = ((Transform)Read(reopened, "comparison")).Find("Free Agent Profile");
            var valuation = profile.GetComponentsInChildren<Text>().Single(t => t.name == "Rating" && t.text.Contains(" · Value "));
            Check(valuation.text.EndsWith("Value unknown", StringComparison.Ordinal) == !(bool)Read(knowledge, "FullKnowledge"),
                "Reloaded valuation follows actual scouting progress, not the number of reports.");
            Check(Control<Text>(home, "Prospect Investigation").text.Contains("Reports completed: 1") &&
                Read(Read(home, "recruitment"), "selected") == Invoke(completed, "Prospect", id),
                "The completed task reopens the same profile after reload.");
            Click(home, "Use Profile Slot");
            Check((int)Read(Read(home, "recruitment"), "plannedSlot") >= 0 &&
                !ButtonByName(home, "Confirm Free Agent Signing").IsInteractable(),
                "The report can plan a slot but cannot grant offer acceptance.");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            Invoke(completed, "AdvanceSeek", Read(candidate, "Expires"));
            Check(Invoke(completed, "Prospect", id) == null, "Expired candidates leave the investigation list.");
        }

        private static void ValidateDeskCancellation(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            DateTime day, int prospect, int days, int rival)
        {
            var model = Read(league, "Scouting");
            Check((bool)Invoke(model, "TryAssign", rival, day), "The second assignment shares the analyst.");
            long balance = league.Balance;
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            Invoke(home, "Show", league, day);
            Click(home, "scouting");
            Click(home, "Browse Rival Clubs");
            var row = ButtonByName(home, "Free Agent Investigation");
            var progress = (RectTransform)row.transform.Find("ProgressBg/Progress");
            Check(Mathf.Approximately(progress.anchorMax.x, 1f / days) && Mathf.Approximately(progress.localScale.x, 1f) &&
                row.transform.Find("Left").GetComponent<Text>().text.Contains((days - 1) + " days left") &&
                row.transform.Find("Name").GetComponent<Text>().text.Contains("Free agent"),
                "The free agent row shows elapsed progress and remaining days after reload.");
            // TasksFor sorts active tasks by descending due date. The older free agent is second.
            Click(home, "Cancel Scouting Task 1");
            Check(ButtonByName(home, "Keep Scout Search").GetComponentInChildren<Text>().text == "Keep investigating" &&
                !row.IsInteractable(), "Dismissal must preserve the original assignment.");
            Click(home, "Keep Scout Search");
            Check((int)Invoke(model, "ActiveCount", day) == 2, "Keeping the task costs no progress.");
            Click(home, "Cancel Scouting Task 1");
            Click(home, "Stop Scout Search");
            Check(league.Balance == balance && Invoke(model, "Prospect", prospect) == null &&
                Control<Text>(home, "Scouting Search Status").text.Contains("One slot freed.") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Free Agent Investigation"),
                "Only the free agent assignment is cancelled.");
            Click(home, "Close Scouting");
            var next = Restore(league, day);
            var tomorrow = day.AddDays(1);
            Invoke(next, "AdvanceManagementDay", tomorrow);
            var resumed = Read(Restore(next, tomorrow), "Scouting");
            Check(Invoke(resumed, "Prospect", prospect) == null &&
                Invoke(resumed, "ActiveInvestigator", rival, tomorrow, false) != null,
                "The next checkpoint preserves the rival and does not recreate the cancelled investigation.");
        }

        private static void ValidateScoutOfferRefusal(LegacyOpeningHomeView home, LegacyOpeningLeague source,
            DateTime due, int index, object acceptedChoice, Action<LegacyOpeningLeague, DateTime> openReport)
        {
            var state = Restore(source, due);
            openReport(state, due);
            void SelectRow() => home.GetComponentsInChildren<Button>().Where(button => button.name == "Free Agent")
                .ElementAt(index).onClick.Invoke();
            SelectRow();
            object Selected() => Read(Read(home, "recruitment"), "selected");
            object Market() => Read(state, "Recruitment");
            int Left(DateTime day) => (int)Invoke(Market(), "OffersLeft", Selected(), day);
            Image[] Reactions() => home.GetComponentsInChildren<Image>()
                .Where(image => image.name.StartsWith("Clause Reaction ", StringComparison.Ordinal)).ToArray();
            int initial = ((LegacyStarterRoster.Starter)Read(Selected(), "Player")).Growth.Patience;
            int sequence = (int)Read(Selected(), "Sequence");
            long before = state.Balance;
            Check(initial > 0 && Left(due) == initial && Reactions().Length == 0,
                "An untried offer must not expose clause preferences.");
            Control<Dropdown>(home, "Free Agent Title Bonus").value = 1;
            Click(home, "Submit Free Agent Offer");
            var submit = ButtonByName(home, "Submit Free Agent Offer");
            submit.onClick.Invoke();
            Check(!submit.IsInteractable() && Control<Text>(home, "RefuseText").text.Contains($"剩余协商机会 {initial - 1}"),
                "The original refusal dialog blocks a second submission until acknowledged.");
            Click(home, "Acknowledge Player Refusal");
            Check(Left(due) == initial - 1 && state.Balance == before && Reserves(state).Length == 0 &&
                Control<Text>(home, "Market Status").text.Contains("未扣费") &&
                Control<Text>(home, "Free Agent Offers Left").text == $"协商机会 {initial - 1}/{initial}" &&
                Reactions().Length == 7 && Control<Image>(home, "Clause Reaction 1").sprite.name == "face_3" &&
                Control<Image>(home, "chance1").color == (Color)new Color32(216, 0, 0, 255),
                "A rejected bench offer reveals only the seven tried settings and spends one chance, never cash.");
            if (initial > 1)
            {
                Click(home, "Next Clause 0");
                Check(Reactions().Length == 6 && Reactions().All(icon => icon.name != "Clause Reaction 1"),
                    "No salary hint until this specific salary has been tried.");
                Click(home, "Previous Clause 0");
                var retry = Restore(state, due);
                var retryMarket = Read(retry, "Recruitment");
                var player = ((IEnumerable)Invoke(retryMarket, "Market", due)).Cast<object>()
                    .Single(candidate => (int)Read(candidate, "Sequence") == sequence);
                long fee = (long)Read(Invoke(retryMarket, "Quote", player, due, acceptedChoice), "SigningFee");
                Check((bool)Invoke(retryMarket, "TrySubmitOffer", player, due, acceptedChoice) &&
                    (int)Invoke(retryMarket, "OffersLeft", player, due) == initial - 1 && retry.Balance == before &&
                    (bool)Invoke(retryMarket, "TrySign", player, due, acceptedChoice),
                    "An improved offer can still be signed. Only confirmation debits the fee.");
                var signed = Restore(retry, due);
                Check(signed.Balance == before - fee && Reserves(signed).Length == 1 &&
                    ((IEnumerable)Read(Read(signed, "Recruitment"), "CompletedSignings")).Cast<object>().Count() == 1,
                    "A refusal followed by a signing replays as one transfer.");
            }
            for (int attempt = 1; attempt < initial; attempt++)
            {
                Click(home, "Submit Free Agent Offer");
                Click(home, "Acknowledge Player Refusal");
            }
            Click(home, "Close Free Market");
            Check(state.Balance == before && Control<Text>(home, "Club Social Mail Body").text.Contains("机会用完 1"),
                "Returning to the report separates exhausted negotiations from expired or signed players.");
            DateTime tomorrow = due.AddDays(1);
            Invoke(state, "AdvanceManagementDay", tomorrow);
            long nextBalance = state.Balance;
            state = Restore(state, tomorrow);
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            openReport(state, tomorrow);
            SelectRow();
            Check((int)Read(Selected(), "Sequence") == sequence && Left(tomorrow) == 0 &&
                Control<Text>(home, "Free Agent Offers Left").text == $"Offers left: 0/{initial}" &&
                Control<Dropdown>(home, "Free Agent Title Bonus").value == 1 && Reactions().Length == 7 &&
                !ButtonByName(home, "Submit Free Agent Offer").IsInteractable() &&
                !ButtonByName(home, "Next Clause 0").IsInteractable() &&
                !ButtonByName(home, "Plan Free Agent Placement").IsInteractable() &&
                !(bool)Invoke(Market(), "TrySubmitOffer", Selected(), tomorrow, acceptedChoice) &&
                !(bool)Invoke(Market(), "TrySign", Selected(), tomorrow, acceptedChoice) &&
                !((IEnumerable)Read(Market(), "CompletedSignings")).Cast<object>().Any(),
                "Neither a restart nor a better offer bypasses exhausted patience.");
            Click(home, "Compare Free Agents");
            Click(home, "Compare Candidate " + sequence);
            Check(!ButtonByName(home, "Use Profile Slot").IsInteractable() &&
                Control<Text>(home, "Candidate Costs").text.Contains("No offers left"),
                "Comparison remains readable and cannot place the unavailable player.");
            Click(home, "Review Profile Offer");
            Click(home, "Free Agent Budget");
            Check(Control<Text>(home, "Player Budget Breakdown").text.Contains("Review only"),
                "The budget cannot reduce terms of a locked negotiation.");
            Click(home, "Close Player Budget");
            // Only verify the reset calculation here. It must not put an expired report back on the market.
            Check(Left(new DateTime(2017, 7, 1)) == initial && state.Balance == nextBalance && Reserves(state).Length == 0,
                "The next transfer window clears old refusals without creating a signing.");
            PlayerPrefs.SetInt("ESC2027.Language", 0);
        }

        private static void ValidateScoutMailSigning(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            const string language = "ESC2027.Language";
            PlayerPrefs.SetInt(language, 0);
            league.Settings.SetEmailEnabled(Email.PlayerMarket, true);
            league.Settings.SetEmailAutoConfirmed(Email.PlayerMarket, false);
            DateTime start = league.OpeningDate;
            long funds = league.Balance;
            ShowMarket(home, league, start, null);
            Click(home, "Market Scout Search");
            Click(home, "Select Search Analyst 0");
            string forecast = Control<Text>(home, "Search Feedback").text;
            Check(forecast.StartsWith("搜寻用时 5 天 · 无搜寻费", StringComparison.Ordinal), "Show duration and cost in Chinese.");
            Click(home, "Confirm Scout Search");
            Check(league.Balance == funds && ButtonByName(home, "Market Scout Search").GetComponentInChildren<Text>().text
                .EndsWith(forecast.Split(' ').Last(), StringComparison.Ordinal), "No search fee and consistent due date.");
            Click(home, "Market Analyst Tasks");
            Check(Control<Text>(home, "Market Search Deadline 0").text.Contains(forecast.Split(' ').Last()),
                "The task tab agrees with the Chinese search deadline.");
            Click(home, "Free Market Tab");
            Click(home, "Close Free Market");
            Click(home, "Find Free Agent Candidates");
            Check(ButtonByName(home, "Confirm Scout Search").GetComponentInChildren<Text>().text == "停止搜寻",
                "The scouting desk sees the existing market search.");
            Click(home, "Close Scout Search");
            Click(home, "Close Scouting");
            var due = start.AddDays(5);
            Invoke(league, "AdvanceManagementDay", start.AddDays(1));
            league = Restore(league, start.AddDays(1));
            var active = Invoke(Read(league, "Scouting"), "CurrentSeek", 0);
            Check(active != null && (DateTime)Read(active, "Start") == start, "Restore the original start date across midnight.");
            for (var day = start.AddDays(2); day <= due; day = day.AddDays(1))
                Invoke(league, "AdvanceManagementDay", day);
            league = Restore(league, due);
            var scouting = Read(league, "Scouting");
            var report = ((IEnumerable)Invoke(scouting, "VisibleSeeks", due)).Cast<object>().Single();
            var candidates = ((IEnumerable)Invoke(scouting, "SeekResults", report)).Cast<object>().ToArray();
            int id = (int)Read(report, "id");
            void OpenReport(LegacyOpeningLeague state, DateTime day)
            {
                Invoke(home, "Show", state, day);
                Invoke(home, "OpenEmail");
                var groups = (IDictionary)Read(Read(home, "mailbox"), "socialGroups");
                Invoke(groups[(Email.PlayerMarket, id)], "Open");
                Click(home, "View Scout Report From Mail");
                Check(ButtonByName(home, "Scout Report Options").IsInteractable(),
                    "The original free market must expose the report's contract and lineup tools.");
                Click(home, "Scout Report Options");
            }
            Button[] Rows() => home.GetComponentsInChildren<Button>().Where(button => button.name == "Free Agent").ToArray();
            void PrepareOffer(int index, int[] terms)
            {
                Rows()[index].onClick.Invoke();
                var role = Control<Dropdown>(home, "Free Agent Contract Role");
                Check(role.captionText.text == "替补" && Control<Text>(home, "Contract Role Label").text == "合同定位",
                    "A fresh report selection starts with the legacy bench offer.");
                role.value = 0;
                Check(role.captionText.text == "首发" && Control<Text>(home, "Signing Summary").text.Contains("首发合同"),
                    "Scouted recruits can negotiate a starting contract.");
                for (int clause = 0; clause < terms.Length; clause++)
                    for (int step = 0; step < terms[clause]; step++)
                        Click(home, "Next Clause " + clause);
            }
            int prospectId = (int)Invoke(league, "RecruitedMemberId", Read(candidates.First(), "Sequence"));
            long beforeCancel = league.Balance;
            Check((bool)Invoke(scouting, "Investigate", candidates.First(), due, 0), "Start scouting a report candidate.");
            ShowMarket(home, league, due, "Market Analyst Tasks");
            Click(home, "Market Investigations 0");
            Click(home, "Follow Investigation Player");
            Check((bool)Invoke(Read(Restore(league, due), "ContractMarket"), "IsFollowed", prospectId) &&
                Control<Text>(home, "Market Task Feedback").text.Contains("已关注") && league.Balance == beforeCancel,
                "The report candidate's follow survives reload without a fee.");
            Check(ButtonByName(home, "Review Investigation Offer").IsInteractable() &&
                !ButtonByName(home, "Market Investigations 0").IsInteractable(),
                "Following a candidate keeps the same report open with its offer action available.");
            Click(home, "Review Investigation Offer");
            Check(Read(Read(home, "recruitment"), "selected") == candidates.First() &&
                league.Balance == beforeCancel && (int)Invoke(scouting, "ActiveCount", due) == 1,
                "Open the exact candidate's contract without signing or cancelling the investigation.");
            Click(home, "Market Analyst Tasks");
            Click(home, "Cancel Market Investigation 0 0");
            Check(ButtonByName(home, "Stop Scout Search").GetComponentInChildren<Text>().text == "取消考察",
                "The market targets the individual assignment.");
            Click(home, "Stop Scout Search");
            Check(league.Balance == beforeCancel && Control<Text>(home, "Market Task Feedback").text.Contains("空出 1 个名额") &&
                Invoke(Read(Restore(league, due), "Scouting"), "Prospect", prospectId) == null,
                "Cancel for free, then reopen the original report and investigate again.");
            Click(home, "Return to Market Offer");
            Click(home, "Close Free Market");
            Click(home, "Close Scouting");
            OpenReport(league, due);
            Click(home, "Compare Free Agents");
            var comparison = (Transform)Read(Read(home, "recruitment"), "results");
            Check(comparison.Find("title/salary").GetComponent<Text>().text == "月薪" &&
                comparison.Find("Scroll View/Viewport/Content").Cast<Transform>().Select(row => row.name)
                    .SequenceEqual(candidates.Select(candidate => "Compare Candidate " + Read(candidate, "Sequence"))),
                "Mail comparison keeps the exact scout report and localized monthly pay.");
            var valueHeader = comparison.Find("title/value").GetComponent<Button>();
            Check(valueHeader.GetComponent<Text>().text == "身价", "Localized value heading.");
            for (int direction = 0; direction < 2; direction++)
            {
                valueHeader.onClick.Invoke();
                var hidden = comparison.Find("Scroll View/Viewport/Content").Cast<Transform>()
                    .Where(row => row.gameObject.activeInHierarchy).ToArray();
                Check(hidden.All(row => row.Find("value").GetComponent<Text>().text == "身价未知") &&
                    hidden.Select(row => row.name).SequenceEqual(candidates.Select(c => "Compare Candidate " + Read(c, "Sequence"))),
                    "Both directions preserve report order when values are undisclosed.");
            }
            Click(home, "Compare Candidate " + Read(candidates.First(), "Sequence"));
            Check(comparison.parent.parent.Find("Free Agent Profile").GetComponentsInChildren<Text>()
                .Any(label => label.name == "Rating" && label.text.Contains("身价未知")), "Profile respects partial knowledge.");
            Check(Control<Text>(home, "Candidate Costs").text.Contains("签约截止") &&
                Control<Text>(home, "Candidate Costs").text.Contains("球探了解加成") && (bool)Read(report, "Pending"),
                "Check the deadline and knowledge bonus without confirming the mail.");
            ValidateProspectInvestigation(home, league, due, candidates.First());
            Check((bool)Read(report, "Pending"), "Investigating a candidate does not acknowledge the search mail.");
            OpenReport(league, due);
            Check(candidates.Length > 0 && Rows().Length == candidates.Length &&
                Rows().All(button => button.GetComponentInChildren<Text>().text.Contains("签约截止")) &&
                (bool)Read(report, "Pending"), "The report opens just this search without confirming the notice.");

            var market = Read(league, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            long before = league.Balance;
            int signedId = 0;
            foreach (var terms in new[] { new[] { 3, 0, 0, 1, 1 }, new[] { 3, 1, 1, 1, 0 } })
            {
                var choice = Activator.CreateInstance(choiceType, Members, null, terms.Cast<object>().Append(true).ToArray(), null);
                for (int index = candidates.Length - 1; index >= 0; index--)
                {
                    var candidate = candidates[index];
                    var quote = Invoke(market, "Quote", candidate, due, choice);
                    long fee = (long)Read(quote, "SigningFee");
                    if (fee <= 0 || !(bool)Read(quote, "Accepted") || !(bool)Invoke(market, "CanAfford", quote))
                        continue;
                    ValidateScoutOfferRefusal(home, league, due, index, choice, OpenReport);
                    var depleted = Restore(league, due);
                    Check((bool)Invoke(depleted, "TryPostDiplomacyCash", due, "Validation", depleted.Balance, 0L),
                        "Prepare a separate zero-balance checkpoint through the expense ledger.");
                    OpenReport(depleted, due);
                    PrepareOffer(index, terms);
                    var submit = ButtonByName(home, "Submit Free Agent Offer");
                    Check(!submit.IsInteractable() && submit.GetComponentInChildren<Text>().text == "签字费不足",
                        "An unaffordable signing fee blocks negotiation before the player responds.");
                    submit.onClick.Invoke();
                    var blockedCandidate = Read(Read(home, "recruitment"), "selected");
                    Check(!(bool)Read(Read(home, "recruitment"), "negotiated") &&
                        !(bool)Invoke(Read(depleted, "Recruitment"), "TrySubmitOffer", blockedCandidate, due, choice) &&
                        (int)Invoke(Read(depleted, "Recruitment"), "OffersLeft", blockedCandidate, due) ==
                            ((LegacyStarterRoster.Starter)Read(blockedCandidate, "Player")).Growth.Patience,
                        "An unaffordable offer cannot be accepted or spend a negotiation chance.");
                    Click(home, "Plan Free Agent Placement");
                    Click(home, "Plan Free Agent Slot 2");
                    var blocked = ButtonByName(home, "Confirm Free Agent Signing");
                    Check(!blocked.IsInteractable() && Control<Text>(home, "Market Status").text.Contains("签字费还差 " +
                        Control<Text>(home, "Contract Value 3").text), "A blocked offer keeps the exact shortfall after planning a substitution.");
                    blocked.onClick.Invoke();
                    Click(home, "Free Agent Budget");
                    Click(home, "Reduce Player Offer");
                    if (!submit.IsInteractable())
                    {
                        Check(Control<Text>(home, "Market Status").text.Contains("已是最低档"),
                            "A minimum signing fee cannot be reduced by lowering monthly pay.");
                        Click(home, "Free Agent Budget");
                        Check(!ButtonByName(home, "Reduce Player Offer").IsInteractable(),
                            "Do not suggest lowering salary for an immediate cash shortfall.");
                        Click(home, "Close Player Budget");
                    }
                    Check(Reserves(depleted).Length == 0 && depleted.Balance == 0, "An unaffordable offer cannot sign a player.");
                    var exact = Restore(league, due);
                    if (exact.Balance > fee)
                        Check((bool)Invoke(exact, "TryPostDiplomacyCash", due, "Validation", exact.Balance - fee, 0L),
                            "Reserve just enough cash for the fee.");
                    OpenReport(exact, due);
                    PrepareOffer(index, terms);
                    Check(ButtonByName(home, "Free Agent Budget").GetComponentInChildren<Text>().text == "赛季预算不足",
                        "The season estimate exceeds cash even when the fee is affordable.");
                    Click(home, "Submit Free Agent Offer");
                    Check(ButtonByName(home, "Confirm Free Agent Signing").IsInteractable() && exact.Balance == fee,
                        "A season warning alone must not block a payable contract or charge early.");
                    OpenReport(league, due);
                    PrepareOffer(index, terms);
                    Click(home, "Submit Free Agent Offer");
                    Check(Read(Read(home, "recruitment"), "selected") == candidate, "Selection uses the saved candidate identity.");
                    Click(home, "Plan Free Agent Placement");
                    Click(home, "Plan Free Agent Slot 2");
                    Check(league.Balance == before && Control<Text>(home, "Signing Summary").text.Contains("转替补") &&
                        ButtonByName(home, "Confirm Free Agent Signing").GetComponentInChildren<Text>().text == "签约并首发",
                        "A scout report also offers a lineup preview without charging the fee.");
                    Click(home, "Plan Free Agent Placement");
                    Click(home, "Plan Free Agent Bench");
                    Check(Control<Text>(home, "Signing Summary").text.Contains("首发合同") &&
                        Control<Text>(home, "Signing Summary").text.Contains("加入替补"),
                        "Choosing the bench does not renegotiate the promised role.");
                    Click(home, "Compare Free Agents");
                    Click(home, "Compare Candidate " + Read(candidate, "Sequence"));
                    Click(home, "Investigate Free Agent");
                    Click(home, "Confirm Scout Search");
                    Click(home, "Review Profile Offer");
                    Check((int)Invoke(scouting, "ActiveCount", due) == 1 && league.Balance == before,
                        "Investigation preserves the accepted offer and bench plan.");
                    Check(ButtonByName(home, "Market Scout Search").GetComponentInChildren<Text>().text == "再次搜寻自由选手",
                        "A delivered report can start another search without leaving the accepted offer.");
                    Click(home, "Market Scout Search");
                    Click(home, "Confirm Scout Search");
                    Check(Invoke(scouting, "CurrentSeek", Read(report, "observerId")) != null &&
                        ButtonByName(home, "Market Scout Search").GetComponentInChildren<Text>().text.Contains("管理搜寻 · 预计") &&
                        Read(Read(home, "recruitment"), "selected") == candidate && league.Balance == before &&
                        ButtonByName(home, "Confirm Free Agent Signing").IsInteractable(),
                        "Repeat search is free and keeps the selected candidate and accepted offer.");
                    Click(home, "Confirm Free Agent Signing");
                    Click(home, "Confirm Free Signing Payment");
                    Check((int)Invoke(scouting, "ActiveCount", due) == 0, "Signing releases the investigation slot.");
                    signedId = (int)Invoke(league, "RecruitedMemberId", Read(candidate, "Sequence"));
                    Check(league.Balance == before - fee && Reserves(league).Single().Id == signedId &&
                        Reserves(league).Single().Contract.IsStarting && Rows().Length == candidates.Length - 1, "Charge only the chosen fee and remove only the signed candidate.");
                    break;
                }
                if (signedId != 0)
                    break;
            }
            Check(signedId != 0, "A real paid offer is required for this search.");
            var benched = Restore(league, due);
            Check(Reserves(benched).Single().Id == signedId && Reserves(benched).Single().Contract.IsStarting &&
                benched.Balance == league.Balance, "Reload keeps the starting promise even before the first substitution.");
            Click(home, "Choose Reserve Slot");
            Click(home, "Replace Starter 2");
            Click(home, "Close Free Market");
            Check(Control<Text>(home, "Club Social Mail Body").text.Contains("已签约 1") &&
                (bool)Read(report, "Pending"), "Back must refresh the original notice without silently acknowledging it.");
            Click(home, "Acknowledge Social Mail");
            var next = due.AddDays(1);
            Invoke(league, "AdvanceManagementDay", next);
            var restored = Restore(league, next);
            PlayerPrefs.SetInt(language, 1);
            OpenReport(restored, next);
            Check(PlayerTeam(restored).Members[2].Id == signedId && PlayerTeam(restored).Members[2].Contract.IsStarting &&
                restored.Balance == league.Balance &&
                !(bool)Read(Read(restored, "Scouting"), "HasPendingSeek") &&
                ButtonByName(home, "Close Free Market").GetComponentInChildren<Text>().text == "Back to mail",
                "Reload must preserve the lineup, balance, confirmation and report origin.");
            var review = home.GetComponentsInChildren<Button>().Single(button => button.name == "Past Scout Candidate" && button.IsInteractable());
            review.onClick.Invoke();
            Check(((Member)Read(Read(home, "contractMarketView"), "member")).Id == signedId &&
                Control<Text>(home, "Renewal Agreement").text.Contains("Promised role · Starter"),
                "A signed row reopens the exact active contract and promise after reload.");
            Click(home, "Dismiss Contract Market");
            Check(Control<Text>(home, "Scout Report Source").text.Length > 0, "Contract review returns to this search.");
            var repeat = Invoke(Read(restored, "Scouting"), "CurrentSeek", Read(report, "observerId"));
            Check(repeat != null && (DateTime)Read(repeat, "Start") == due &&
                ButtonByName(home, "Market Scout Search").GetComponentInChildren<Text>().text.Contains("Manage search · Due "),
                "The next search persists independently of the original report and signing.");
            Click(home, "Market Scout Search");
            Click(home, "Confirm Scout Search");
            Click(home, "Keep Scout Search");
            Click(home, "Confirm Scout Search");
            Click(home, "Stop Scout Search");
            Check(Invoke(Read(Restore(restored, next), "Scouting"), "CurrentSeek", Read(report, "observerId")) == null &&
                restored.Balance == league.Balance &&
                ButtonByName(home, "Market Scout Search").GetComponentInChildren<Text>().text == "Scout free agents again",
                "Stopping from the report persists without changing the signing fee.");
            Click(home, "Close Free Market");
            Check(Control<Text>(home, "Club Social Mail Body").text.Contains("Signed: 1"), "The English report retains the receipt.");
            ShowMarket(home, restored, next, null);
            int remaining = candidates.Count(candidate => (DateTime)Read(candidate, "Expires") > next &&
                (int)Invoke(restored, "RecruitedMemberId", Read(candidate, "Sequence")) != signedId);
            if (remaining > 0)
            {
                int all = Rows().Length;
                Click(home, "Toggle Scout Candidates");
                Check(Rows().Length == remaining && Rows().All(row => row.transform.Find("state").GetComponent<Text>().text.Contains("Sign by ")),
                    "The regular market can isolate remaining scouted candidates.");
                Click(home, "Toggle Scout Candidates");
                Check(Rows().Length == all, "Show all returns to the public pool and remaining scout results.");
            }
            // Isolate the view boundary from calendar progression and mail retention.
            var expiry = candidates.Where(candidate => (int)Invoke(restored, "RecruitedMemberId", Read(candidate, "Sequence")) != signedId)
                .Max(candidate => (DateTime)Read(candidate, "Expires"));
            var restoredReport = ((IEnumerable)Invoke(Read(restored, "Scouting"), "VisibleSeeks", next)).Cast<object>().Single();
            var settings = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true);
            string deadline = (string)settings.GetMethod("FormatDate", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { expiry.AddDays(-1), false });
            Invoke(Read(home, "recruitment"), "ShowMarket", restored, expiry.AddDays(-1), restoredReport);
            Check(Rows().Length > 0 && Rows().All(button => button.transform.Find("state").GetComponent<Text>().text.EndsWith("Sign by " + deadline)),
                "The final available day must match the displayed deadline in the configured date order.");
            Invoke(Read(home, "recruitment"), "ShowMarket", restored, expiry, restoredReport);
            var past = home.GetComponentsInChildren<Button>().Where(button => button.name == "Past Scout Candidate").ToArray();
            Check(Rows().Length == 0 && past.Length == candidates.Length && past.Count(button => button.IsInteractable()) == 1 &&
                past.Where(button => !button.IsInteractable()).All(button =>
                    button.transform.Find("state").GetComponent<Text>().text.Contains("Expired · Last day to sign ") &&
                    !button.transform.Find("Review Past Signing").GetComponent<Button>().IsInteractable()) &&
                past.Any(button => button.transform.Find("state").GetComponent<Text>().text.EndsWith("Last day to sign " + deadline)) &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Negotiate Free Agent") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Submit Free Agent Offer"),
                "On the exclusive expiry date only the signed contract remains actionable. Never fall back to a public candidate.");
            Click(home, "Market Scout Search");
            Click(home, "Back From Scout Search");
            Check(Rows().Length == 0 && restored.Balance == league.Balance,
                "An expired list can open search and return without adding public candidates or charging a fee.");
            PlayerPrefs.SetInt(language, 0);
        }

        private static void AcknowledgeTerminationWarning(LegacyOpeningHomeView home, bool english)
        {
            var warning = (GameObject)Read(Read(home, "contractMarketView"), "listingWarning");
            if (warning != null && warning.activeInHierarchy)
            {
                Check(warning.transform.Find("Panel/title").GetComponent<Text>().text.Contains(english ? "termination" : "解约"),
                    "The teammate warning must describe termination, not a sale.");
                warning.transform.Find("Panel/btn/BtnOK").GetComponent<Button>().onClick.Invoke();
            }
        }

        private static LegacyOpeningLeague ValidatePlayerTermination(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var day = league.OpeningDate;
            var original = PlayerTeam(league).Members.ToArray();
            var player = original[1];
            long before = league.Balance, fee = player.Contract.Penalty;
            // CfgTeamBuilding[6] accepts all relationship states, with two to four members.
            Check((bool)Invoke(Read(league, "TeamRelations"), "TryStart", 6, new[] { original[0].Id, player.Id }, day),
                "Start an ordinary two-person team activity before releasing its guest.");
            Invoke(home, "Show", league, day);
            Invoke(home, "OpenRoster");
            var roster = (LegacyTeamInitView)Read(home, "roster");
            var card = ((LegacyRosterCard[])Read(roster, "members"))[1];
            ((Button)Read(card, "selectPlayer")).onClick.Invoke();
            var button = (Button)Read(Read(roster, "playerDetail"), "contractTerminationButton");
            Check(button.name == "btnTerminate" && button.isActiveAndEnabled && button.IsInteractable() &&
                !button.transform.parent.parent.Find("Cover").gameObject.activeSelf, "Enable the original contract action.");
            button.onClick.Invoke();
            AcknowledgeTerminationWarning(home, false);
            var expense = Control<RectTransform>(home, "Player Termination Expense");
            var formatter = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true)
                .GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic);
            Check(expense.Find("Panel/total/cost").GetComponent<Text>().text ==
                (string)formatter.Invoke(null, new object[] { -fee, false }) &&
                Control<Text>(home, "Termination Effects").text.Contains("补签") &&
                Control<Text>(home, "Termination Effects").text.Contains("退出团建"), "Show fee, vacancy and departure from the activity.");
            Click(home, "Cancel Player Termination");
            Check(!expense.gameObject.activeSelf && league.Balance == before && PlayerTeam(league).Members.SequenceEqual(original) &&
                !(bool)Invoke(league, "TryTerminatePlayer", player, day, fee + 1), "Cancel and stale quotes leave the club unchanged.");
            button.onClick.Invoke();
            AcknowledgeTerminationWarning(home, false);
            var confirm = ButtonByName(home, "Confirm Player Termination");
            Click(home, "Confirm Player Termination");
            confirm.onClick.Invoke();
            Check(league.Balance == before - fee && PlayerTeam(league).Members.SequenceEqual(original.Where(p => p != player)) &&
                !(bool)Invoke(league, "TryTerminatePlayer", player, day, fee), "One fee, immediate shift, no duplicate release.");
            Click(home, "Cancel Player Termination");
            Check((int)Read(Read(roster, "playerDetail"), "displayedMemberId") == original[2].Id,
                "Return to the player who moved into the vacant slot.");
            ((Button)Read(roster, "back")).onClick.Invoke();
            var saved = Restore(league, day);
            var relations = Read(saved, "TeamRelations");
            Check((bool)Invoke(relations, "IsBusy", original[0].Id) && !(bool)Invoke(relations, "IsBusy", player.Id),
                "Preserve the organizer and remove the departing guest even below the initial participant minimum.");
            var season = ((IEnumerable)Invoke(saved, "GetTransferHistorySeasons", day)).Cast<object>().First();
            var history = Invoke(saved, "GetTransferHistory", season);
            var departure = ((IEnumerable)Read(history, "Outgoing")).Cast<object>().Single();
            Check(((Member)Read(departure, "Member")).Id == player.Id && (long)Read(history, "Income") == 0 &&
                saved.Balance == before - fee && !(bool)Read(saved, "HasPendingContractDeparture") &&
                (bool)Invoke(saved, "RecentlyTerminated", player.Id, day.AddDays(29)) &&
                !(bool)Invoke(saved, "RecentlyTerminated", player.Id, day.AddDays(30)),
                "A manual release creates no transfer income or expiry mail. The refusal lasts 30 days.");

            var checkpoint = Invoke(saved, "CaptureCheckpoint", day);
            var records = (Array)Read(checkpoint, "contractDepartures");
            var record = records.GetValue(0);
            record.GetType().GetField("terminationFee", Members).SetValue(record, fee + 1);
            records.SetValue(record, 0);
            try
            {
                Invoke(checkpoint, "Restore");
                Check(false, "A modified termination fee must fail replay.");
            }
            catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException invalid &&
                invalid.Message.Contains("termination")) { }
            return saved;
        }

        private static void ValidateVacantMarketSlot(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            league = ValidatePlayerTermination(home, league);
            var day = league.OpeningDate;
            var shifted = PlayerTeam(league).Members[1];
            var market = Read(league, "ContractMarket");
            var rows = ((IEnumerable)Invoke(market, "Listings", day)).Cast<object>().ToArray();
            Invoke(league, "EarnCupPoints", rows.Max(row => (int)Invoke(market, "CupPointsFor", row, day)));
            var quote = rows.First(row => ((string)Invoke(market, "TransferBlock", row, day)).Length == 0);
            var incoming = (Member)Read(quote, "Player");
            string role = league.GameType == LegacyOpeningConfig.Game.FPS ? "狙击手" : "辅助";
            Invoke(home, "Show", league, day);
            Invoke(home, "Continue");
            Check(Control<Text>(home, "Signing Summary").text.Contains("补入首发 · " + role) &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Plan Free Agent Placement"),
                "A departure shifts the remaining starters. The recruit fills the final slot.");
            Click(home, "Compare Free Agents");
            Click(home, "Compare Candidate " + Read(Read(Read(home, "recruitment"), "selected"), "Sequence"));
            Check(!ButtonByName(home, "Use Profile Slot").IsInteractable() &&
                Control<Text>(home, "Profile Placement Hint").text.Contains("自动补入首发 · " + role),
                "A vacant roster permits comparisons but cannot bench another player.");
            Click(home, "Review Profile Offer");
            Click(home, "Open Listed Transfers");
            var view = Read(home, "contractMarketView");
            Invoke(view, "FocusScoutedListing", quote);
            Check(Control<Text>(home, "Contract Costs").text.Contains("补入首发 · " + role) &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Plan Transfer Lineup"),
                "A listed purchase must preview the same starting slot.");
            Click(home, "Compare Listed Player");
            Check(!ButtonByName(home, "Use Listed Slot").IsInteractable() &&
                Control<Text>(home, "Listed Plan Hint").text.Contains("自动补入首发 · " + role),
                "The listing profile cannot displace a starter while filling a vacancy.");
            Click(home, "Back To Listing");
            long balance = league.Balance - (long)Read(quote, "Cash");
            int remaining = league.CupPoints - (int)Invoke(market, "CupPointsFor", quote, day);
            Click(home, "Confirm Contract Transaction");
            Check(PlayerTeam(league).Members[4].Id == incoming.Id &&
                Control<Text>(home, "Contract Status").text.Contains("补入首发 · " + role),
                "The paid receipt identifies the filled position.");
            Click(home, "Choose Purchased Slot");
            Check((Member)Read(view, "member") == PlayerTeam(league).Members[4],
                "The purchase shortcut must use the registered player, not the seller's record.");
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Renewal Exchange 1");
            Click(home, "Dismiss Contract Market");
            Check(PlayerTeam(league).Members[1].Id == incoming.Id && PlayerTeam(league).Members[4] == shifted &&
                Reserves(league).Length == 0 && league.Balance == balance && league.CupPoints == remaining,
                "Correcting the purchased starter's position must not spend cash or points a second time.");
            var tomorrow = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", tomorrow);
            var restored = Restore(league, tomorrow);
            Check(PlayerTeam(restored).Members.Select(p => p.Id).SequenceEqual(PlayerTeam(league).Members.Select(p => p.Id)) &&
                PlayerTeam(restored).Members[1].Id == incoming.Id && Reserves(restored).Length == 0 &&
                restored.Balance == league.Balance && restored.CupPoints == league.CupPoints,
                "Reopen after release, paid replacement, lineup correction and a management day.");
        }

        private static void ValidateStarterExchange(LegacyOpeningHomeView home, LegacyOpeningLeague league, bool fps)
        {
            var market = Read(home, "recruitment");
            object candidate = Read(market, "selected");
            var original = PlayerTeam(league).Members.ToArray();
            var picks = PlayerTeam(league).MobaTactics?.GetPickPreferences(0).ToArray();
            long salary = (long)Read(league, "MonthlyPayroll");
            int points = league.CupPoints;
            Check(Reserves(league).Length == 0 && original.Length == 5, "Start with five players and no bench.");
            Click(home, "Review Market Starter 0");
            string agreement = Control<Text>(home, "Renewal Agreement").text;
            Click(home, "Adjust Renewed Lineup");
            var exchange = ButtonByName(home, "Renewal Exchange 2").GetComponentInChildren<Text>().text;
            string role = fps ? "自由人" : "中单";
            if (!fps)
                Check(exchange.Contains("非主位置") == (original[0].Draft.Positions[0] != "Mid" || original[2].Draft.Positions[0] != "Top"),
                    "MOBA flags a non-primary position without promising a specific penalty.");
            Check(exchange.Contains(original[0].Draft.PlayerIdentity.Nickname + " → " + role) &&
                exchange.Contains(original[2].Draft.PlayerIdentity.Nickname + " → " + (fps ? "突破手" : "上单")) &&
                exchange.Contains("−10%") == (fps && (!original[0].Draft.Positions.Contains("Lurker") ||
                    !original[2].Draft.Positions.Contains("EntryFragger"))),
                "Preview both destinations and only apply the FPS off-role warning to a mismatched role.");
            Click(home, "Compare Renewal Exchange 2");
            var left = Control<RectTransform>(home, "First Lineup Profile").GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
            var right = Control<RectTransform>(home, "Second Lineup Profile").GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
            Check((int)Read(left, "displayedMemberId") == original[0].Id && (int)Read(right, "displayedMemberId") == original[2].Id &&
                Control<Text>(home, "Proposed Lineup").text == exchange && !ButtonByName(home, "Renewal Exchange 2").IsInteractable(),
                "Both cards and the proposed roles must match the row, with direct swaps blocked underneath.");
            if (!fps)
            {
                ((Button)Read(right, "abilityTab")).onClick.Invoke();
                right.GetComponentInChildren<LegacyOpeningHeroPool>().transform.Find("DetailBtn").GetComponent<Button>().onClick.Invoke();
                var pool = Control<LegacyOpeningMobaPickSelector>(home, "Lineup Hero Pool");
                Check((int)Read(pool, "memberId") == original[2].Id && !pool.transform.Find("Select").gameObject.activeSelf &&
                    !ButtonByName(home, "Apply Compared Lineup").IsInteractable(), "Inspecting the other starter cannot change BP or the lineup.");
                ((Button)Read(pool, "close")).onClick.Invoke();
            }
            Click(home, "Back To Substitutions");
            Check(ButtonByName(home, "Renewal Exchange 2").IsInteractable(), "Back restores the same substitution list.");
            Click(home, "Adjust Renewed Lineup");
            Check(PlayerTeam(league).Members.SequenceEqual(original), "Cancel leaves every starter in place.");
            foreach (int moved in new[] { 0, 2 })
            {
                Click(home, "Adjust Renewed Lineup");
                Click(home, "Compare Renewal Exchange 2");
                league.ExchangeMobaStarters(moved, 3);
                Click(home, "Apply Compared Lineup");
                Check(Control<Text>(home, "Contract Status").text.Contains("换人未完成") &&
                    PlayerTeam(league).Members[3] == original[moved], "Either changed participant invalidates the swap.");
                league.ExchangeMobaStarters(moved, 3);
            }
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Compare Renewal Exchange 2");
            Click(home, "Apply Compared Lineup");
            Check(Control<Text>(home, "Contract Details").text.Contains("当前阵容 · 首发 · " + role) &&
                Control<Text>(home, "Renewal Agreement").text == agreement && Reserves(league).Length == 0 &&
                league.CupPoints == points && (long)Read(league, "MonthlyPayroll") == salary &&
                (fps || PlayerTeam(league).MobaTactics.GetPickPreferences(2).SequenceEqual(picks)),
                "A position exchange follows the player without changing commitments, payroll or cup points.");
            Click(home, "Dismiss Contract Market");
            Check(Read(market, "selected") == candidate && ButtonByName(home, "Confirm Free Agent Signing").IsInteractable() &&
                ButtonByName(home, "Review Market Starter 2").GetComponentInChildren<Text>().text.Contains(original[0].Draft.PlayerIdentity.Nickname),
                "The same accepted offer and the new positions must both be visible on return.");
        }

        private static void ValidateMarketLineup(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            const string language = "ESC2027.Language";
            var day = league.OpeningDate;
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            string[] roles = fps ? new[] { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" } :
                new[] { "Top", "Jungle", "Mid", "Adc", "Support" };
            int[] Starters(LegacyOpeningLeague state) => PlayerTeam(state).Members.Select(player => player.Id).ToArray();
            int[] Bench(LegacyOpeningLeague state) => Reserves(state).Select(player => player.Id).ToArray();
            var initial = Starters(league);
            const string formatKey = "timeformat";
            bool hadOrder = PlayerPrefs.HasKey(formatKey);
            int priorOrder = PlayerPrefs.GetInt(formatKey);
            string[] patterns = { "dd/MM/yyyy", "MM/dd/yyyy", "yyyy/MM/dd" };
            try
            {
                for (int order = 0; order < patterns.Length; order++)
                {
                    PlayerPrefs.SetInt(formatKey, order);
                    PlayerPrefs.SetInt(language, order % 2);
                    ShowMarket(home, league, day, null);
            Click(home, "Free Agent");
            Click(home, "Free Agent Squad Options");
                    var view = Read(home, "recruitment");
                    var quote = Invoke(Read(league, "Recruitment"), "Quote", Read(view, "selected"), day, Invoke(view, "Choice"));
                    var terms = (Terms)Read(quote, "Terms");
                    Click(home, "Free Agent Budget");
                    var budget = Read(view, "budget");
                    int factor = 7 - day.Month % 6;
                    long roster = PlayerTeam(league).Members.Concat(Reserves(league)).Sum(player =>
                        (player.Contract.MonthlySalary * 6 + 22 * player.Contract.MatchBonus) / 6 * factor);
                    Check((long)Read(budget, "roster") == roster &&
                        (long)Read(budget, "proposed") == (terms.MonthlySalary * 6 + terms.MatchBonus) / 6 * factor &&
                        (long)Read(budget, "Remaining") == league.Balance - roster - (long)Read(budget, "proposed") - (long)Read(quote, "SigningFee") &&
                        Control<Text>(home, "Player Budget Breakdown").text.Contains(order == 1 ? "Current squad (22 wins)" : "全队现合同") &&
                        !ButtonByName(home, "Reduce Player Offer").IsInteractable(), "Check both season estimates and minimum offer.");
                    Click(home, "Close Player Budget");
                    var title = Control<Dropdown>(home, "Free Agent Title Bonus");
                    Check(Control<Text>(home, "Clause 5").text == (order == 1 ? "League title bonus" : "联赛冠军奖") &&
                        title.options.Count == 4 && title.value == 0 && terms.SeasonBonus == 0,
                        "Opening an offer must use the original zero bonus in either language.");
                    title.value = 3;
                    long maximum = (long)Read(quote, "BaseSalary") * 12;
                    Click(home, "Free Agent Budget");
                    Check((long)Read(budget, "proposed") == (terms.MonthlySalary * 6 + terms.MatchBonus + maximum) / 6 * factor &&
                        ButtonByName(home, "Reduce Player Offer").GetComponentInChildren<Text>().text ==
                            (order == 1 ? "Lower title bonus" : "冠军奖降一档"), "A title clause counts once before the monthly adjustment.");
                    Click(home, "Reduce Player Offer");
                    Check(title.value == 2 && title.captionText.text == title.options[2].text,
                        "Budget changes must update the original dropdown.");
                    string expiry = terms.EndDate.ToString(patterns[order], CultureInfo.InvariantCulture);
                    Check(terms.Seasons == 1 && Control<Text>(home, "Contract Value 1").text ==
                        (order == 1 ? $"1 season · Ends {expiry}" : $"1 赛季 · {expiry} 到期"),
                        "The actual free agent offer must use the configured date order and singular season.");
                }
            }
            finally
            {
                if (hadOrder)
                    PlayerPrefs.SetInt(formatKey, priorOrder);
                else
                    PlayerPrefs.DeleteKey(formatKey);
                PlayerPrefs.SetInt(language, 0);
            }
            ShowMarket(home, league, day, null);
            Click(home, "Free Agent");
            Click(home, "Free Agent Squad Options");
            for (int i = 0; i < 2; i++)
            {
                for (int step = 0; step < 3; step++)
                    Click(home, "Next Clause 0");
                Click(home, "Next Clause 3");
                Click(home, "Next Clause 4");
                string summary = Control<Text>(home, "Signing Summary").text;
                Check(summary.Contains("加入替补") && !summary.Contains("无比赛奖金") &&
                    summary.Contains(Control<Text>(home, "Contract Value 3").text),
                    "The signing summary must distinguish placement, the immediate fee and the separate win bonus.");
                long before = league.Balance;
                string signingFee = Control<Text>(home, "Contract Value 3").text;
                string term = Control<Text>(home, "Contract Value 1").text;
                Click(home, "Submit Free Agent Offer");
                var title = Control<Dropdown>(home, "Free Agent Title Bonus");
                title.value = i + 1;
                Check(!ButtonByName(home, "Confirm Free Agent Signing").IsInteractable() && league.Balance == before,
                    "Changing the title bonus voids the previous offer without charging.");
                string bonusCaption = title.captionText.text;
                var marketView = Read(home, "recruitment");
                var revised = Invoke(Read(league, "Recruitment"), "Quote", Read(marketView, "selected"), day, Invoke(marketView, "Choice"));
                Click(home, "Submit Free Agent Offer");
                if (i == 0)
                {
                    Click(home, "Free Agent Budget");
                    Click(home, "Reduce Player Offer");
                    Check(Control<Text>(home, "Contract Value 3").text != signingFee && league.Balance == before &&
                        !ButtonByName(home, "Confirm Free Agent Signing").IsInteractable(),
                        "Lowering the fee invalidates consent without charging the club.");
                    Click(home, "Next Clause 3");
                    Click(home, "Submit Free Agent Offer");
                    ValidateStarterExchange(home, league, fps);
                    (initial[0], initial[2]) = (initial[2], initial[0]);
                    Check(Starters(league).SequenceEqual(initial) && Control<Text>(home, "Signing Summary").text == summary &&
                        Control<Text>(home, "Contract Value 3").text == signingFee && league.Balance == before,
                        "Inspecting the roster preserves the agreed fee and leaves payment for confirmation.");
                }
                else
                {
                    var prospect = Read(Read(home, "recruitment"), "selected");
                    Click(home, "Review Market Reserve 0");
                    Check((Member)Read(Read(home, "contractMarketView"), "member") == Reserves(league)[0] &&
                        Control<Text>(home, "Contract Details").text.Contains("当前阵容 · 替补"),
                        "The bench shortcut opens the selected reserve's actual contract.");
                    Click(home, "Dismiss Contract Market");
                    Check(Read(Read(home, "recruitment"), "selected") == prospect &&
                        ButtonByName(home, "Confirm Free Agent Signing").IsInteractable() &&
                        Control<Text>(home, "Contract Value 3").text == signingFee && league.Balance == before,
                        "Reviewing a reserve keeps the next accepted offer unpaid and ready to sign.");
                }
                Click(home, "Confirm Free Agent Signing");
                Click(home, "Confirm Free Signing Payment");
                int displayOrder = priorOrder is >= 0 and <= 2 ? priorOrder : 0;
                string signedEnd = Reserves(league)[i].Contract.EndDate.ToString(patterns[displayOrder], CultureInfo.InvariantCulture);
                Check(term.Contains(signedEnd),
                    $"The displayed expiry must match the signed contract. Offer {i + 1} showed '{term}', expected {signedEnd}.");
                Check(league.Balance == before - (long)Read(revised, "SigningFee") && league.Balance < before &&
                    Reserves(league).Length == i + 1 && Reserves(league)[i].Contract.MatchBonus > 0 &&
                    Reserves(league)[i].Contract.SeasonBonus == (long)Read(revised, "BaseSalary") * (i == 0 ? 5 : 8),
                    "Signing charges only the fee and keeps the win and league title bonuses separate.");
                Check(Control<Text>(home, "Market Status").text.Contains("已付签字费 " + signingFee),
                    "The receipt must keep the paid fee when the market selects another candidate.");
                Click(home, "Review Signed Player");
                Check((Member)Read(Read(home, "contractMarketView"), "member") == Reserves(league)[i] &&
                    Control<Text>(home, "Renewal Agreement").text.Contains("联赛冠军奖 " + bonusCaption) &&
                    Control<Text>(home, "Renewal Agreement").text.Contains("阵容承诺 · 替补") &&
                    !ButtonByName(home, "Submit Renewal Offer").IsInteractable(),
                    "The signing shortcut must follow the latest recruit ID and show the active agreement.");
                Click(home, "Dismiss Contract Market");
            }

            var recruits = Reserves(league);
            int slot = Array.FindIndex(roles, role => recruits.All(player => player.Draft.Positions[0] != role));
            var originalPicks = PlayerTeam(league).MobaTactics?.GetPickPreferences(slot).ToArray();
            if (!fps)
            {
                PlayerTeam(league).MobaTactics.AddPick(5, 6);
                PlayerTeam(league).MobaTactics.AddPick(6, 12);
            }
            long paid = league.Balance;
            long payroll = (long)Read(league, "MonthlyPayroll");
            Click(home, "Choose Reserve Slot");
            Check(ButtonByName(home, "Replace Starter 0").GetComponentInChildren<Text>().text.StartsWith(fps ? "突破手" : "上路") &&
                Control<Text>(home, "Reserve Slot Heading").text.Contains(recruits[0].Draft.PlayerIdentity.Nickname),
                "The picker identifies the selected player and actual project slots.");
            Click(home, "Compare Reserve Slot " + slot);
            var moneyMethod = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true)
                .GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic);
            string Amount(long value, bool signed = false) => (string)moneyMethod.Invoke(null, new object[] { value, signed });
            long originalBonus = PlayerTeam(league).Members[slot].Contract.MatchBonus;
            long newBonus = recruits[0].Contract.MatchBonus;
            Check(Control<Text>(home, "Proposed Lineup").text.Contains(
                $"胜场奖金（原首发 → 新首发） {Amount(originalBonus)} → {Amount(newBonus)} ({Amount(newBonus - originalBonus, true)})") &&
                !ButtonByName(home, "Replace Starter 0").IsInteractable() && league.Balance == paid,
                "Preview uses both contract bonuses in display currency and blocks underlying swaps.");
            Click(home, "Back To Substitutions");
            Check(ButtonByName(home, "Replace Starter 0").IsInteractable(), "Return to the same slot picker.");
            Click(home, "Cancel Reserve Slot");
            Check(Starters(league).SequenceEqual(initial) && Bench(league).SequenceEqual(recruits.Select(player => player.Id)),
                "Cancelling must leave both lists intact.");

            PlayerPrefs.SetInt(language, 1);
            ShowMarket(home, league, day, null);
            Click(home, "Free Agent");
            Click(home, "Free Agent Squad Options");
            var review = ButtonByName(home, "Review Market Reserve 0");
            Check(review.image.sprite != null && review.GetComponentInChildren<Text>().text == "Contract",
                "The English bench action uses the market button artwork.");
            Click(home, "Review Market Reserve 0");
            Check((Member)Read(Read(home, "contractMarketView"), "member") == recruits[0] &&
                Control<Text>(home, "Renewal Agreement").text.Contains("Promised role · Bench"),
                "An earlier recruit remains accessible independently of the latest signing.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Switch Market Roster");
            Click(home, "Review Market Starter 2");
            Click(home, "Adjust Renewed Lineup");
            Check(ButtonByName(home, "Renewal Exchange 0").GetComponentInChildren<Text>().text.Contains(fps ? "→ Entry Fragger" : "→ Top") &&
                ButtonByName(home, "Renewal Swap 1").GetComponentInChildren<Text>().text.Contains("→ Bench"),
                "English must distinguish a role exchange from a substitution.");
            Click(home, "Compare Renewal Swap 1");
            Check(Control<Text>(home, "Proposed Lineup").text.Contains("→ Bench") &&
                ButtonByName(home, "Apply Compared Lineup").GetComponentInChildren<Text>().text == "Confirm change",
                "English comparison must show the outgoing player and the confirmation action.");
            Control<RectTransform>(home, "First Lineup Profile").Find("Btn_Close").GetComponent<Button>().onClick.Invoke();
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Dismiss Contract Market");
            Click(home, "Switch Market Roster");
            Check(Control<Text>(home, "Signing Summary").text.Contains("Joins the bench") &&
                !Control<Text>(home, "Signing Summary").text.Contains("or match bonus"),
                "The English offer must describe the placement without denying the configurable bonus.");
            Click(home, "Choose Reserve Slot");
            Click(home, "Compare Reserve Slot " + slot);
            league.ExchangeMobaStarters(slot, (slot + 1) % 5);
            Click(home, "Apply Compared Lineup");
            Check(Control<Text>(home, "Market Status").text.Contains("Substitution failed") &&
                Bench(league).SequenceEqual(recruits.Select(player => player.Id)) && league.Balance == paid,
                "A stale selection cannot displace a different starter.");
            league.ExchangeMobaStarters(slot, (slot + 1) % 5);
            for (int i = 0; i < recruits.Length; i++)
            {
                var pick = home.GetComponentsInChildren<Button>().Where(button => button.name == "Choose Reserve Slot").ElementAt(i);
                Check(pick.IsInteractable() && pick.GetComponentInChildren<Text>().text == "Pick slot", "English slot action.");
                pick.onClick.Invoke();
                Check(ButtonByName(home, "Replace Starter 0").GetComponentInChildren<Text>().text.StartsWith(fps ? "Entry Fragger" : "Top"),
                    "The picker must localize the slot independently of the starter's natural position.");
                Click(home, "Compare Reserve Slot " + slot);
                var incomingCard = Control<RectTransform>(home, "First Lineup Profile").GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
                var outgoingCard = Control<RectTransform>(home, "Second Lineup Profile").GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
                Check((int)Read(incomingCard, "displayedMemberId") == recruits[i].Id &&
                    (int)Read(outgoingCard, "displayedMemberId") == Starters(league)[slot] &&
                    Control<Text>(home, "Proposed Lineup").text.Contains("Win bonus (out → in)"),
                    "Consecutive comparisons must use the current starter and selected reserve.");
                Click(home, "Apply Compared Lineup");
                Check(Starters(league)[slot] == recruits[i].Id && league.Balance == paid && (long)Read(league, "MonthlyPayroll") == payroll &&
                    Control<Text>(home, "Market Status").text.Contains(recruits[i].Draft.PlayerIdentity.Nickname),
                    "Both replacements use the requested slot without another signing fee.");
            }

            var expected = new[] { initial[slot], recruits[0].Id };
            var tomorrow = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", tomorrow);
            var restored = Restore(league, tomorrow);
            Check(Starters(restored).SequenceEqual(Starters(league)) && Bench(league).SequenceEqual(expected) &&
                Bench(restored).SequenceEqual(expected) && restored.Balance == league.Balance &&
                Reserves(restored)[1].Contract.SeasonBonus == recruits[0].Contract.SeasonBonus &&
                PlayerTeam(restored).Members[slot].Contract.SeasonBonus == recruits[1].Contract.SeasonBonus &&
                PlayerTeam(restored).Members[slot].Contract.MatchBonus == recruits[1].Contract.MatchBonus,
                "A next-day reload must keep the replacement priority, contract and actual closing balance.");
            if (!fps)
            {
                var tactics = PlayerTeam(restored).MobaTactics;
                Check(Enumerable.Range(0, 5).All(index => tactics.GetPickPreferences(index).SequenceEqual(
                    PlayerTeam(league).MobaTactics.GetPickPreferences(index))), "The next day retains every starter preference after both types of swap.");
                Check(tactics.GetPickPreferences(slot)[0] == 12 && tactics.GetPickPreferences(5).SequenceEqual(originalPicks) &&
                    tactics.GetPickPreferences(6)[0] == 6, "Two consecutive substitutions keep all three personal orders.");
            }
            PlayerPrefs.SetInt(language, 0);
            ShowMarket(home, restored, tomorrow, null);
            Click(home, "Free Agent");
            Click(home, "Free Agent Squad Options");
            Click(home, "Choose Reserve Slot");
            Click(home, "Replace Starter " + slot);
            Check(Starters(restored).SequenceEqual(initial) && restored.Balance == league.Balance,
                "The first reserve after reopening can restore the original five without a charge.");
            Click(home, "Review Market Reserve 1");
            Check((Member)Read(Read(home, "contractMarketView"), "member") == Reserves(restored)[1],
                "The reopened bench resolves the current order.");
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Renewal Swap " + slot);
            Check(Control<Text>(home, "Contract Details").text.Contains("当前阵容 · 首发") &&
                Control<Text>(home, "Renewal Agreement").text.Contains("阵容承诺 · 替补"),
                "Promoting from contract review must not rewrite the signed role.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Review Market Reserve 1");
            Check(((Member)Read(Read(home, "contractMarketView"), "member")).Id == initial[slot],
                "After substitution the same row opens the displaced starter.");
            Click(home, "Dismiss Contract Market");
            var promoted = Restore(restored, tomorrow);
            Check(Starters(promoted)[slot] == recruits[0].Id && Bench(promoted).SequenceEqual(Bench(restored)) &&
                promoted.Balance == league.Balance, "The contract substitution persists without a second signing fee.");

            var checkpoint = Invoke(league, "CaptureCheckpoint", tomorrow);
            var reserveOrderField = checkpoint.GetType().GetField("reserveOrder", Members);
            if (!fps)
            {
                var field = checkpoint.GetType().GetField("reservePicks", Members);
                var saved = (Array)field.GetValue(checkpoint);
                saved.SetValue(saved.GetValue(1), 0);
                try
                {
                    Invoke(checkpoint, "Restore");
                    throw new InvalidOperationException("A mismatched MOBA bench preference owner was accepted.");
                }
                catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException invalid &&
                    invalid.Message.Contains("pick orders")) { }
                checkpoint = Invoke(league, "CaptureCheckpoint", tomorrow);
                checkpoint.GetType().GetField("hasReservePicks", Members).SetValue(checkpoint, false);
                field.SetValue(checkpoint, null);
            }
            checkpoint.GetType().GetField("hasReserveOrder", Members).SetValue(checkpoint, false);
            reserveOrderField.SetValue(checkpoint, null);
            var legacy = ((LegacyOpeningLeague League, DateTime Day))Invoke(checkpoint, "Restore");
            Check(Starters(legacy.League).SequenceEqual(Starters(league)) &&
                Bench(legacy.League).OrderBy(id => id).SequenceEqual(expected.OrderBy(id => id)),
                "Earlier v1 checkpoints retain all registered players without a bench order.");
            if (!fps)
                Check(PlayerTeam(legacy.League).MobaTactics.GetPickPreferences(slot)[0] == 12 &&
                    Enumerable.Range(5, 2).All(index => PlayerTeam(legacy.League).MobaTactics.GetPickPreferences(index).All(id => id == 0)),
                    "Earlier saves preserve starter picks without assigning template picks to the bench.");
            checkpoint = Invoke(league, "CaptureCheckpoint", tomorrow);
            reserveOrderField.SetValue(checkpoint, new[] { expected[0], expected[0] });
            try
            {
                Invoke(checkpoint, "Restore");
                throw new InvalidOperationException("A duplicated reserve ID was accepted.");
            }
            catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException invalid &&
                invalid.Message.Contains("bench order")) { }
        }

        private static void OpenTeammateReminder(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime date,
            Member requester, bool manage = true)
        {
            Invoke(home, "Show", league, date);
            Invoke(home, "OpenEmail");
            var mailbox = Read(home, "mailbox");
            var groups = (IDictionary)Read(mailbox, "contractReminderGroups");
            Invoke(groups[(requester.Id, date.Ticks)], "Open");
            ((Button)Read(mailbox, "renewReminder")).onClick.Invoke();
            if (manage && home.GetComponentsInChildren<Button>().Any(b => b.name == "Cancel Player Contract"))
                Click(home, "Open Renewal Management");
        }

        private static void ValidateSquadListings(LegacyOpeningHomeView home, LegacyOpeningLeague league, bool planStart)
        {
            var date = league.OpeningDate;
            var market = Read(league, "ContractMarket");
            var listings = ((IEnumerable)Invoke(market, "Listings", date)).Cast<object>().ToArray();
            Invoke(league, "EarnCupPoints", listings.Max(row => (int)Invoke(market, "CupPointsFor", row, date)));
            var requester = PlayerTeam(league).Members[1];
            var roles = league.GameType == LegacyOpeningConfig.Game.FPS
                ? new[] { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" }
                : new[] { "Top", "Jungle", "Mid", "Adc", "Support" };
            Member Player(object row) => (Member)Read(row, "Player");
            int Claim(object row) => 140003 + Array.IndexOf(roles, Player(row).Draft.Positions[0]);
            var quote = listings.First(row => ((string)Invoke(market, "TransferBlock", row, date)).Length == 0 &&
                !(bool)Invoke(market, "SatisfiesTeammateClaim", requester, Claim(row), date) &&
                !(bool)Read(Invoke(Read(league, "Scouting"), "GetSpectatorReport", Player(row).Id, date), "FullKnowledge"));
            int claim = Claim(quote);
            var target = Player(quote);
            long before = league.Balance;
            int points = league.CupPoints;
            int attempts = (int)Invoke(market, "PatienceRemaining", requester, date);
            var original = requester.TeamClaims;
            var claims = typeof(Member).GetField(nameof(Member.TeamClaims));
            // Only the request is controlled. Transfer, scouting, fees and roster are real.
            claims.SetValue(requester, new[] { claim });
            try
            {
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                ShowMarket(home, league, date, "Open Contract Renewals");
                home.GetComponentsInChildren<Button>().Where(b => b.name == "Contract Candidate").ElementAt(1).onClick.Invoke();
                Check(date < requester.Contract.RenewalWindowStart && !ButtonByName(home, "Submit Renewal Offer").IsInteractable() &&
                    Control<Text>(home, "Contract Status").text.Contains("最低星级"), "Allow recruitment before renewal opens.");
                Click(home, "Find Renewal Teammate");
                var embedded = (RectTransform)Read(Read(Read(home, "contractMarketView"), "teammateMarket"), "root");
                Check(!embedded.GetComponentsInChildren<Text>().Any(t => t.name == "Renewal Search Budget"),
                    "An unopened renewal has no signing fee quote.");
                embedded.GetComponentsInChildren<Button>().Single(b => b.name == "Open Unlisted Transfers").onClick.Invoke();
                var directPicker = Read(Read(Read(home, "contractMarketView"), "teammateMarket"), "squadListings");
                var direct = ((IEnumerable)Invoke(directPicker, "FilteredListings")).Cast<object>().ToArray();
                Check((bool)Read(directPicker, "directOffers") && direct.All(row => (bool)Read(row, "Direct") &&
                    Claim(row) == claim && (bool)Invoke(market, "MeetsTransferRequirement", row, date)) &&
                    league.Balance == before && league.CupPoints == points,
                    "Keep the requested role and do not spend when browsing direct offers from a renewal.");
                Click(home, "Listed Players Tab");
                Check(Control<Text>(home, "Contract Market Heading").text.Contains(requester.Draft.PlayerIdentity.Nickname) &&
                    !home.GetComponentsInChildren<Button>().Any(b => b.name == "Open Listed Transfer Filters"),
                    "The listing picker is scoped to the request and leaves saved filters alone.");
                Click(home, "Listed To Free Market");
                embedded.GetComponentsInChildren<Button>().Single(b => b.name == "Close Free Market").onClick.Invoke();
                Check(Control<Text>(home, "Renewal Agreement").text.Contains("现合同") && league.Balance == before &&
                    league.CupPoints == points, "Cancel back to the current contract without spending.");
                Click(home, "Dismiss Contract Market");
                Click(home, "Close Free Market");
                Click(home, "Close Scouting");

                PlayerPrefs.SetInt("ESC2027.Language", 1);
                Invoke(home, "OpenRoster");
                var roster = (LegacyTeamInitView)Read(home, "roster");
                var cards = (LegacyRosterCard[])Read(roster, "members");
                ((Button)Read(cards[1], "SelectionButton")).onClick.Invoke();
                var detail = roster.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                detail.GetComponentInChildren<LegacyOpeningPlayerStatus>().transform.Find("content/emotion")
                    .GetComponent<Button>().onClick.Invoke();
                bool Selected(int index) => ButtonByName(home, "Team Relation Member " + index)
                    .transform.Find("Relation Portrait/select").gameObject.activeInHierarchy;
                Check(Selected(1) && !Selected(0), "Highlight the player whose emotion opened relationships.");
                Click(home, "Find Relation Teammate");
                Click(home, "Review Market Starter 1");
                Check(Control<Text>(home, "Contract Details").text.Contains(requester.Draft.PlayerIdentity.Nickname) &&
                    !home.GetComponentsInChildren<Button>().Any(b => b.name == "Find Renewal Teammate" ||
                        b.name == "Submit Renewal Offer" || b.name == "Manage Player Listing" || b.name == "Toggle Current Contract"),
                    "Inspect the requester without opening a second negotiation or sale.");
                Click(home, "Dismiss Contract Market");
                Click(home, "Open Listed Transfers");
                var picker = Read(Read(Read(home, "teamRelations"), "squadSearch"), "squadListings");
                var filtered = ((IEnumerable)Invoke(picker, "FilteredListings")).Cast<object>().ToArray();
                int index = Array.IndexOf(filtered, quote);
                Check(index >= 0 && filtered.All(row => Claim(row) == claim), "Only primary roles match. Keep unconfirmed candidates.");
                for (int i = 0; i < index / 10; i++)
                    Click(home, "Next Contract Page");
                home.GetComponentsInChildren<Button>().Where(b => b.name == "Contract Candidate").ElementAt(index % 10).onClick.Invoke();
                Check(Control<Text>(home, "Listed Name").text == target.Draft.PlayerIdentity.Nickname, "Open the selected profile.");
                var profile = Control<RectTransform>(home, "Listed Player Profile");
                profile.Find("TabsBg/1 (1)").GetComponent<Button>().onClick.Invoke();
                Click(home, planStart ? "Use Listed Slot" : "Close Listed Profile");
                Click(home, "Review Transfer Terms");
                Check(Control<Text>(home, "Transfer Squad Check").text.Contains("Rating unconfirmed") &&
                    league.Balance == before && league.CupPoints == points, "Warn before paying for an unscouted player.");
                Click(home, "Cancel Transfer Review");
                Click(home, "Review Transfer Terms");
                var accept = ButtonByName(home, "Accept Listed Transfer");
                Click(home, "Accept Listed Transfer");
                accept.onClick.Invoke();
                bool met = (bool)Invoke(market, "ListedTeammateQualifies", quote, date, claim);
                Check(Control<Text>(home, "Contract Status").text.Contains(met ? "Requirement met" : "Requirement still unmet"),
                    "Report the actual rating after transfer.");
                Click(home, "Choose Purchased Slot");
                if (planStart)
                {
                    Check(Control<Text>(home, "Renewal Agreement").text.Contains("Current contract") &&
                        Control<Text>(home, "Contract Details").text.Contains(target.Draft.PlayerIdentity.Nickname),
                        "Inspect the purchased starter's own contract.");
                    Click(home, "Adjust Renewed Lineup");
                    Click(home, "Compare Renewal Swap 0");
                    Click(home, "Apply Compared Lineup");
                    Check(PlayerTeam(league).Members[1] == requester && Reserves(league).Single().Id == target.Id,
                        "Return the requester to the starting lineup.");
                    Click(home, "Adjust Renewed Lineup");
                    Click(home, "Renewal Swap 1");
                    Click(home, "Dismiss Contract Market");
                }
                else
                {
                    Check(Control<Text>(home, "Reserve Slot Heading").text.Contains(target.Draft.PlayerIdentity.Nickname),
                        "Select a slot for the purchased reserve.");
                    Click(home, "Compare Reserve Slot 1");
                    Click(home, "Apply Compared Lineup");
                }
                Check(league.Balance == before - (long)Read(quote, "Cash") &&
                    league.CupPoints == points - (int)Invoke(market, "CupPointsFor", quote, date) &&
                    PlayerTeam(league).Members[1].Id == target.Id && Reserves(league).Single() == requester,
                    "Charge once across both post-purchase lineup paths.");
                Check(ButtonByName(home, "Open Listed Transfers").IsInteractable() == !met &&
                    ButtonByName(home, "Open Unlisted Transfers").IsInteractable() == !met, "Stop buying once the target is met.");
                Click(home, "Close Free Market");
                Check(Selected(5) && Control<Text>(home, "Selected Relation Member").text == requester.Draft.PlayerIdentity.Nickname &&
                    (int)Invoke(market, "PatienceRemaining", requester, date) == attempts, "Follow the original player to the bench.");
                Click(home, "Close Team Relations");
                Check(((TMPro.TMP_Text)Read(detail, "heading")).text == requester.Draft.PlayerIdentity.Nickname,
                    "Refresh the lineup without changing the selected profile.");
                ((Button)Read(roster, "back")).onClick.Invoke();
            }
            finally
            {
                claims.SetValue(requester, original);
                PlayerPrefs.SetInt("ESC2027.Language", 0);
            }
            var tomorrow = date.AddDays(1);
            Invoke(league, "AdvanceManagementDay", tomorrow);
            var reopened = Restore(league, tomorrow);
            Check(PlayerTeam(reopened).Members[1].Id == target.Id && Reserves(reopened).Single().Id == requester.Id &&
                PlayerTeam(reopened).Members[1].Contract.Equals((Terms)Read(quote, "Contract")) &&
                reopened.Balance == league.Balance && reopened.CupPoints == league.CupPoints,
                "Reopen the actual transfer and contract without replaying the temporary request.");
        }

        private static void ValidateRenewalSearch(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime date)
        {
            const string language = "ESC2027.Language";
            PlayerPrefs.SetInt(language, 1);
            var requester = Reserves(league).Single();
            var claims = typeof(Member).GetField(nameof(Member.TeamClaims));
            var original = requester.TeamClaims;
            var market = Read(league, "ContractMarket");
            claims.SetValue(requester, new[] { 140003 });
            long before = league.Balance;
            int attempts = (int)Invoke(market, "PatienceRemaining", requester, date);
            OpenTeammateReminder(home, league, date, requester);
            Click(home, "Next Renewal Clause 4");
            string fee = Control<Text>(home, "Renewal Value 4").text;
            Check(!ButtonByName(home, "Submit Renewal Offer").IsInteractable() &&
                Control<Text>(home, "Contract Status").text.Contains("Minimum stars: 4.5"), "A missing teammate blocks renewal.");
            Click(home, "Find Renewal Teammate");
            Check(Control<Text>(home, "No Scout Candidates").text.Contains("No matching free agents"),
                "Low-rated players cannot fill a high-star requirement.");
            Click(home, "Open Listed Transfers");
            Check(!(bool)Invoke(market, "WindowOpen", date) && Control<Text>(home, "Contract Details").text.Contains("window is closed") &&
                !home.GetComponentsInChildren<Button>().Any(b => b.name == "Confirm Contract Transaction"),
                "A closed transfer window cannot charge or submit an offer.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Start Renewal Search");
            var search = ButtonByName(home, "Start Renewal Search");
            search.onClick.Invoke();
            var scouting = Read(league, "Scouting");
            Check(!search.IsInteractable() && ((Array)Invoke(scouting, "CaptureSeeks")).Length == 1 &&
                Control<Text>(home, "Renewal Search Status").text.Contains("No match guaranteed"),
                "One normal search only, without a guaranteed role or rating.");
            Click(home, "Close Free Market");
            Check(Control<Text>(home, "Renewal Value 4").text == fee && league.Balance == before &&
                (int)Invoke(market, "PatienceRemaining", requester, date) == attempts &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable(), "Searching does not count as a renewal offer.");

            // Restore the real claims before any checkpoint. Only the normal search crosses the day boundary.
            claims.SetValue(requester, original);
            var tomorrow = date.AddDays(1);
            Invoke(league, "AdvanceManagementDay", tomorrow);
            var reopened = Restore(league, tomorrow);
            var task = Invoke(Read(reopened, "Scouting"), "CurrentSeek", (int)Invoke(reopened, "DefaultObserverId", tomorrow));
            Check(task != null && (DateTime)Read(task, "Start") == date, "The search survives a day and reload.");
            PlayerPrefs.SetInt(language, 0);
        }

        private static void ValidateRenewalRecruit(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime date, long renewalFee)
        {
            // Disposable UI fixture only. Do not serialize the controlled rating or claim.
            var requester = Reserves(league).Single();
            var pool = Read(league, "Recruitment");
            var choiceType = pool.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, Members, null, new object[] { 3, 0, 0, 1, 1 }, null);
            var candidate = ((IEnumerable)Invoke(pool, "Market", date)).Cast<object>()
                .First(row => (bool)Read(Invoke(pool, "Quote", row, date, choice), "Accepted"));
            var draft = (LegacyStarterRoster.Starter)Read(candidate, "Player");
            var market = Read(league, "ContractMarket");
            var abilities = typeof(LegacyStarterRoster.Starter).GetField(nameof(draft.Abilities));
            abilities.SetValue(draft, Enumerable.Repeat(68f, draft.Abilities.Count).ToArray());
            string[] roles = league.GameType == LegacyOpeningConfig.Game.FPS
                ? new[] { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" }
                : new[] { "Top", "Jungle", "Mid", "Adc", "Support" };
            int claim = 140003 + Array.IndexOf(roles, draft.Positions[0]);
            Check(Enumerable.Range(140003, 5).Single(id => (bool)Invoke(market, "MatchesTeammateClaim", draft, id)) == claim,
                "Only the primary role can qualify, irrespective of secondary roles.");
            typeof(Member).GetField(nameof(Member.TeamClaims)).SetValue(requester, new[] { claim });
            OpenTeammateReminder(home, league, date, requester);
            Click(home, "Next Renewal Clause 0");
            for (int i = 0; i < 3; i++)
                Click(home, "Next Renewal Clause 1");
            Click(home, "Next Renewal Clause 4");
            Click(home, "Next Renewal Clause 5");
            Click(home, "Find Renewal Teammate");
            Check(Control<Text>(home, "Scout Report Source").text.Contains("已有 0/1 人") &&
                Control<Button>(home, "Free Agent").GetComponentInChildren<Text>().text.Contains(draft.PlayerIdentity.Nickname),
                "Only the qualifying primary role is shown.");
            long before = league.Balance;
            for (int i = 0; i < 3; i++)
                Click(home, "Next Clause 0");
            Click(home, "Next Clause 3");
            Click(home, "Next Clause 4");
            var view = Read(Read(home, "contractMarketView"), "teammateMarket");
            long fee = (long)Read(Invoke(pool, "Quote", candidate, date, Invoke(view, "Choice")), "SigningFee");
            var money = view.GetType().GetMethod("Dollars", BindingFlags.NonPublic | BindingFlags.Static);
            string Amount(long value) => (string)money.Invoke(null, new object[] { value });
            Check(Control<Text>(home, "Renewal Search Budget").text ==
                $"续约签字费 {Amount(renewalFee)}\n两笔合计 {Amount(renewalFee + fee)}" && league.Balance == before,
                "Changing signing terms updates the combined budget without spending it.");
            Click(home, "Plan Free Agent Placement");
            Click(home, "Plan Free Agent Slot 2");
            Click(home, "Submit Free Agent Offer");
            Click(home, "Confirm Free Agent Signing");
            Click(home, "Confirm Free Signing Payment");
            Check(fee > 0 && league.Balance == before - fee && PlayerTeam(league).Members[2].Draft == draft &&
                Control<Text>(home, "No Scout Candidates").text.Contains("已满足此项要求"), "Sign and start once.");
            Check(!home.GetComponentsInChildren<Button>().Any(b => b.name == "Review Signed Player"),
                "Keep the renewal budget clear of the signing shortcut.");
            Click(home, "Review Market Starter 2");
            Check(Control<Text>(home, "Renewal Agreement").text.Contains("现合同") &&
                Control<Text>(home, "Contract Status").text.Contains("不收取费用"), "Review the new signing in Chinese.");
            Click(home, "Dismiss Contract Market");
            Click(home, "Close Free Market");
            Check(Control<Text>(home, "Contract Details").text.Contains(requester.Draft.PlayerIdentity.Nickname) &&
                Control<Text>(home, "Contract Status").text.Contains("已满足队友要求") &&
                ButtonByName(home, "Close Contract Market").GetComponentInChildren<Text>().text == "返回邮箱",
                "Resume the original renewal with the updated squad and mail destination.");
            Click(home, "Submit Renewal Offer");
            Click(home, "Send Player Terms");
            Click(home, "Confirm Player Terms");
            Click(home, "Confirm Renewal Payment");
            Check(league.Balance == before - fee - renewalFee && Invoke(market, "PendingContract", requester, date) != null,
                "The original terms survive the search and only the two confirmed fees are paid.");
        }

        private static IEnumerable WaitForDialogue(LegacyOpeningHomeView home, string name)
        {
            float timeout = Time.realtimeSinceStartup + 20;
            while (!home.GetComponentsInChildren<Button>().Any(button => button.name == name && button.IsInteractable()))
            {
                if (Time.realtimeSinceStartup >= timeout)
                {
                    var actions = home.GetComponentsInChildren<Button>()
                        .Where(button => button.name.Contains("Player Dialogue"))
                        .Select(button => button.name + "=" + button.IsInteractable());
                    Check(false, $"Timed out waiting for {name}. Visible dialogue controls: {string.Join(", ", actions)}.");
                }
                yield return null;
            }
        }

        private static IEnumerable ValidateRenewalConcerns(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime date)
        {
            // Controlled clause only on this disposable squad. Never serialize a substituted claim.
            const string language = "ESC2027.Language";
            PlayerPrefs.SetInt(language, 1);
            var member = Reserves(league).Single();
            var model = Read(league, "TeamRelations");
            var market = Read(league, "ContractMarket");
            Invoke(model, "AdvanceThrough", date.AddDays(-1));
            OpenTeammateReminder(home, league, date, member);
            Click(home, "Next Renewal Clause 0");
            for (int index = 0; index < 3; index++)
                Click(home, "Next Renewal Clause 1");
            Click(home, "Next Renewal Clause 4");
            Click(home, "Next Renewal Clause 5");
            string fee = Control<Text>(home, "Renewal Value 4").text;
            int left = (int)Invoke(market, "PatienceRemaining", member, date);
            long cash = league.Balance;
            Click(home, "Submit Renewal Offer");
            Click(home, "Send Player Terms");
            Click(home, "Dismiss Player Contract");
            Check(ButtonByName(home, "Confirm Contract Transaction").IsInteractable(), "Prepare an accepted paid quote.");
            typeof(Member).GetField(nameof(Member.TeamClaims)).SetValue(member, new[] { 140003 });
            Invoke(model, "AdvanceThrough", date);
            Click(home, "Confirm Contract Transaction");
            Check(Control<Text>(home, "Contract Status").text.Contains("Squad requirement · Unhappy") &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable() &&
                !ButtonByName(home, "Next Renewal Clause 4").IsInteractable() &&
                !Control<Dropdown>(home, "Renewal Title Bonus").interactable &&
                FindRecruit(home, member).transform.Find("Renewal Concern Icon").GetComponent<Image>().sprite != null,
                "A concern arising after acceptance must block the old confirmation and freeze all terms.");
            Click(home, "Renewal Budget");
            Check(Control<Text>(home, "Player Budget Breakdown").text.Contains("Review only") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Reduce Player Offer"),
                "The budget cannot edit a blocked renewal.");
            Click(home, "Close Player Budget");
            Click(home, "Discuss Renewal Concern");
            foreach (var frame in WaitForDialogue(home, "Player Dialogue Reply 0"))
                yield return frame;
            Check(ButtonByName(home, "Confirm Player Dialogue").GetComponentInChildren<Text>().text == "Back to contract",
                "The player may leave without making a promise.");
            Click(home, "Confirm Player Dialogue");
            Check(!(bool)Invoke(model, "HasWaitingEmotion", member.Id), "Returning leaves the original dialogue pending.");
            var first = Invoke(model, "LineupDialogueFor", member.Id);
            var discuss = ButtonByName(home, "Discuss Renewal Concern");
            Check(discuss.GetComponentInChildren<Text>().text == "Discuss the squad" &&
                discuss.transform.Find("Image").GetComponent<Image>().sprite != null,
                "The expanded emotion button must expose its actual caption.");
            Click(home, "Discuss Renewal Concern");
            foreach (var frame in WaitForDialogue(home, "Player Dialogue Reply 2"))
                yield return frame;
            Click(home, "Player Dialogue Reply 2");
            foreach (var frame in WaitForDialogue(home, "Confirm Player Dialogue"))
                yield return frame;
            Click(home, "Confirm Player Dialogue");
            var later = Invoke(model, "RenewalDialogueFor", member.Id);
            Check(later != null && (bool)Read(later, "Reopened") && (DateTime)Read(later, "Day") == date &&
                !((IEnumerable)Read(model, "TeammateDialogues")).Cast<object>().Any(item => (Member)Read(item, "Member") == member) &&
                !(bool)Invoke(model, "TryAnswerTeammate", first, 1) && !(bool)Invoke(model, "HasWaitingEmotion", member.Id) &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable(),
                "Later removes only the notification. The old reply cannot turn it into a cup promise.");
            Click(home, "Renewal Team Relations");
            var talk = ButtonByName(home, "Discuss Player Lineup Again");
            var face = ButtonByName(home, "Toggle Player Salary Emotion").transform.Find("Title/Image").GetComponent<Image>();
            Check(talk.transform.parent.GetComponent<Text>().text.Contains("4.5") &&
                face.sprite.name == "face_9" &&
                talk.transform.parent.Find("Time").GetComponent<Text>().text == "60 days",
                "The original relationship row shows the requested rating and time left.");
            Click(home, "Toggle Player Salary Emotion");
            Check(!talk.gameObject.activeInHierarchy, "Collapse the original list.");
            Click(home, "Toggle Player Salary Emotion");
            Click(home, "Discuss Player Lineup Again");
            foreach (var frame in WaitForDialogue(home, "Player Dialogue Reply 0"))
                yield return frame;
            Click(home, "Player Dialogue Reply 0");
            foreach (var frame in WaitForDialogue(home, "Confirm Player Dialogue"))
                yield return frame;
            Click(home, "Confirm Player Dialogue");
            Check(!talk.IsInteractable() && face.sprite.name == "face_7" &&
                talk.transform.parent.Find("Status").GetComponent<Text>().text == "Reconsidering" &&
                !(bool)Invoke(model, "TryAnswerTeammate", later, 1) &&
                Invoke(model, "LineupDialogueFor", member.Id) == null, "A promised replacement cannot be changed to a cup title.");
            Click(home, "Close Team Relations");
            Check(Control<Text>(home, "Contract Status").text.Contains("Strengthen the squad by") &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Discuss Renewal Concern"),
                "A replacement promise is a one-time decision and does not clear the concern.");
            Click(home, "Renewal Team Relations");
            Check(Control<Text>(home, "Selected Relation Member").text == member.Draft.PlayerIdentity.Nickname &&
                Control<Text>(home, "Selected Relation Status").text.Contains("Reconsidering"),
                "The relationships window focuses the exact player and current promise.");
            Click(home, "Close Team Relations");
            Click(home, "Find Renewal Teammate");
            Click(home, "Close Free Market");
            Check(Control<Text>(home, "Renewal Value 4").text == fee &&
                ButtonByName(home, "Close Contract Market").GetComponentInChildren<Text>().text == "Back to mail" &&
                (int)Invoke(market, "PatienceRemaining", member, date) == left && cash == league.Balance &&
                Invoke(market, "PendingContract", member, date) == null, "Keep the terms, reminder, balance and attempts.");
            var expiry = date.AddDays(60);
            Invoke(model, "AdvanceThrough", expiry);
            Check(((string)Invoke(market, "RenewalBlock", member, expiry)).Contains("Angry") &&
                Invoke(model, "RenewalDialogueFor", member.Id) == null, "A broken promise blocks renewal without a repeat reply.");
            PlayerPrefs.SetInt(language, 0);
        }

        private static long SeedSalaryConcern(object model, Member member, DateTime date)
        {
            var type = model.GetType().GetNestedType("SalaryConcern", BindingFlags.NonPublic);
            var concern = Activator.CreateInstance(type, true);
            long target = member.Contract.MonthlySalary + 1000;
            type.GetField("memberId").SetValue(concern, member.Id);
            type.GetField("demand").SetValue(concern, (float)target);
            type.GetField("complainedTicks").SetValue(concern, date.Ticks);
            type.GetField("cooldownTicks").SetValue(concern, date.Ticks);
            type.GetField("pending").SetValue(concern, true);
            ((IDictionary)Read(model, "salaryConcerns"))[member.Id] = concern;
            return target;
        }

        private static IEnumerable ValidatePlayingTimeRenewal(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            // Real starter terms and a real bench slot. The monthly trigger with played matches
            // is exercised separately by ValidateAppearanceDialogue.
            var member = Reserves(league).Single();
            var day = member.Contract.RenewalWindowStart;
            var model = Read(league, "TeamRelations");
            Invoke(model, "AdvanceThrough", day);
            var player = Invoke(model, "Player", member.Id);
            var cause = player.GetType().GetField("concern", Members);
            Check(member.Contract.IsStarting && cause.GetValue(player).ToString() == "None", "Need an unpromised starter.");
            cause.SetValue(player, Enum.Parse(cause.FieldType, "Appearance"));
            player.GetType().GetField("appearanceComplaintTicks", Members).SetValue(player, day.Ticks);
            player.GetType().GetField("discontentUntilTicks", Members).SetValue(player, day.AddDays(60).Ticks);
            player.GetType().GetField("appearancePending", Members).SetValue(player, true);
            SeedSalaryConcern(model, member, day);
            var first = Invoke(model, "LineupDialogueFor", member.Id);
            Check((bool)Invoke(model, "TryAnswerAppearance", first, false) &&
                !(bool)Invoke(model, "TryAnswerAppearance", first, true), "Postpone once and reject the stale answer.");
            day = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", day);
            league = Restore(league, day);
            member = Reserves(league).Single();
            model = Read(league, "TeamRelations");
            long balance = league.Balance;
            int attempts = (int)Invoke(Read(league, "ContractMarket"), "PatienceRemaining", member, day);
            ShowMarket(home, league, day, "Open Contract Renewals");
            FindRecruit(home, member).onClick.Invoke();
            Check(ButtonByName(home, "Discuss Renewal Concern").GetComponentInChildren<Text>().text == "谈出场机会",
                "A postponed appearance issue remains selectable after reload.");
            Click(home, "Renewal Team Relations");
            var talk = ButtonByName(home, "Discuss Player Lineup Again");
            Check(talk.transform.parent.GetComponent<Text>().text.Contains("40%") &&
                talk.transform.parent.Find("Time").GetComponent<Text>().text == "59 天" &&
                ButtonByName(home, "Discuss Player Salary Again").IsInteractable(),
                "Both event rows have their own action. Postponement did not reset the original deadline.");
            Click(home, "Close Team Relations");
            Click(home, "Discuss Renewal Concern");
            foreach (var frame in WaitForDialogue(home, "Player Dialogue Reply 0"))
                yield return frame;
            Click(home, "Player Dialogue Reply 0");
            foreach (var frame in WaitForDialogue(home, "Confirm Player Dialogue"))
                yield return frame;
            Click(home, "Confirm Player Dialogue");
            Check((bool)Invoke(model, "PromisedPlayingTime", member.Id) &&
                ButtonByName(home, "Discuss Renewal Concern").GetComponentInChildren<Text>().text == "谈薪资" &&
                ButtonByName(home, "Plan Promised Playing Time").GetComponentInChildren<Text>().text == "调整当前阵容" &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable(), "Keep both salary negotiation and lineup access.");
            Click(home, "Plan Promised Playing Time");
            Click(home, "Renewal Swap 2");
            Check(PlayerTeam(league).Members[2] == member && league.Balance == balance &&
                Control<Text>(home, "Contract Status").text.Contains("上月出场记录") &&
                (int)Invoke(Read(league, "ContractMarket"), "PatienceRemaining", member, day) == attempts,
                "Moving into the lineup does not buy a renewal or rewrite last month's games.");
            day = day.AddDays(1);
            Invoke(league, "AdvanceManagementDay", day);
            var reopened = Restore(league, day);
            model = Read(reopened, "TeamRelations");
            Check(PlayerTeam(reopened).Members[2].Id == member.Id && (bool)Invoke(model, "PromisedPlayingTime", member.Id) &&
                Invoke(model, "LineupDialogueFor", member.Id) == null && Invoke(model, "SalaryDialogueFor", member.Id) != null &&
                reopened.Balance == league.Balance, "Retain the starter and separate concerns across a day and reload.");
        }

        private static IEnumerable ValidateSalaryRenewal(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime date, long fee)
        {
            // Seed only the wage demand. The monthly trigger itself is covered in LegacyOpeningSalaryDialogueValidation.
            var member = Reserves(league).Single();
            var model = Read(league, "TeamRelations");
            Invoke(model, "AdvanceThrough", date);
            long target = SeedSalaryConcern(model, member, date);
            var market = Read(league, "ContractMarket");
            var choice = Activator.CreateInstance(Read(league, "Recruitment").GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                Members, null, new object[] { 3, 0, 0, 1, 1 }, null);
            long balance = league.Balance;
            int attempts = (int)Invoke(market, "PatienceRemaining", member, date);
            Check(!(bool)Invoke(market, "TryOfferRenewal", member, date, choice, true) &&
                !(bool)Invoke(market, "TryRenew", member, date, choice, true) &&
                (int)Invoke(market, "PatienceRemaining", member, date) == attempts && balance == league.Balance,
                "A salary concern alone blocks both entry points, without a refusal or fee.");
            Check((bool)Invoke(model, "TryAnswerSalary", Invoke(model, "SalaryDialogueFor", member.Id), 1),
                "A postponed salary decision must survive a checkpoint.");
            league = Restore(league, date);
            member = Reserves(league).Single();
            OpenTeammateReminder(home, league, date, member);
            Check(Control<Text>(home, "Contract Status").text.Contains("薪资 · 观望") &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable(), "Waiting still blocks renewal after reload.");
            Click(home, "Discuss Renewal Concern");
            foreach (var frame in WaitForDialogue(home, "Player Dialogue Reply 0"))
                yield return frame;
            Click(home, "Player Dialogue Reply 0");
            foreach (var frame in WaitForDialogue(home, "Confirm Player Dialogue"))
                yield return frame;
            Click(home, "Confirm Player Dialogue");
            Check((long)Invoke(league, "SalaryOn", member, date) == target && league.Balance == balance &&
                ButtonByName(home, "Submit Renewal Offer").IsInteractable() &&
                !home.GetComponentsInChildren<Button>().Any(button => button.name == "Discuss Renewal Concern"),
                "The raise updates the current salary only. A relief notice must not block renewal.");
            Click(home, "Next Renewal Clause 0");
            for (int index = 0; index < 3; index++)
                Click(home, "Next Renewal Clause 1");
            Click(home, "Next Renewal Clause 4");
            Click(home, "Next Renewal Clause 5");
            Click(home, "Submit Renewal Offer");
            Click(home, "Send Player Terms");
            Click(home, "Confirm Player Terms");
            Click(home, "Confirm Renewal Payment");
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Renewal Swap 2");
            Check(league.Balance == balance - fee, "Only the confirmed renewal charges a signing fee.");
            var tomorrow = date.AddDays(1);
            Invoke(league, "AdvanceManagementDay", tomorrow);
            var reopened = Restore(league, tomorrow);
            var starter = PlayerTeam(reopened).Members[2];
            Check(starter.Id == member.Id && reopened.Balance == league.Balance &&
                (long)Invoke(reopened, "SalaryOn", starter, tomorrow) == target &&
                Invoke(Read(reopened, "ContractMarket"), "PendingContract", starter, tomorrow) != null &&
                !(bool)Invoke(Read(reopened, "TeamRelations"), "HasDiscontent", starter.Id),
                "The raise, relief, new contract, fee and starting role survive the following day.");
        }

        private static void ValidateSquadSorting(LegacyOpeningHomeView home, LegacyOpeningLeague league, Member recruit)
        {
            var view = Read(home, "contractMarketView");
            var market = Read(league, "ContractMarket");
            var original = PlayerTeam(league).Members.Concat(Reserves(league)).ToArray();
            long balance = league.Balance;
            void CheckRows(string field, System.Collections.Generic.IEnumerable<Member> expected)
            {
                Click(home, "Sort Squad " + field);
                var rows = home.GetComponentsInChildren<Button>().Where(b => b.name == "Contract Candidate").ToArray();
                var ordered = expected.ToArray();
                Check(rows.Length == ordered.Length && rows.Select((row, i) => row.GetComponentInChildren<Text>().text
                        .StartsWith(ordered[i].Draft.PlayerIdentity.Nickname + " ·", StringComparison.Ordinal)).All(matches => matches) &&
                    Read(view, "member") == recruit &&
                    league.Balance == balance && PlayerTeam(league).Members.Concat(Reserves(league)).SequenceEqual(original),
                    "Squad order, selection, cash and unchanged lineup: " + field);
            }
            CheckRows("Name", original.OrderBy(p => p.Draft.PlayerIdentity.Nickname));
            CheckRows("Age", original.OrderByDescending(p => p.Draft.PlayerIdentity.BirthDate.Year));
            var arrow = ButtonByName(home, "Sort Squad Age").transform.Find("Image").GetComponent<Image>();
            Check(arrow.gameObject.activeInHierarchy && arrow.sprite != null && Mathf.Approximately(arrow.transform.localEulerAngles.z, 90f) &&
                FindRecruit(home, recruit).GetComponentInChildren<Text>().text.Contains(" 岁"), "Age header and original ascending arrow.");
            CheckRows("Age", original.OrderBy(p => p.Draft.PlayerIdentity.BirthDate.Year));
            Check(Mathf.Approximately(arrow.transform.localEulerAngles.z, 270f), "A second click reverses the age order.");
            CheckRows("Expiry", original.OrderBy(p => p.Contract.EndDate));
            CheckRows("Nation", original.OrderBy(p => p.Draft.PlayerIdentity.Nation));
            CheckRows("Styles", original.OrderBy(p => p.Draft.Development.Styles.Count));
            CheckRows("Rating", original.OrderByDescending(p => (float)Invoke(p.Draft, "GetOverallRating", Read(league, "RatingMagnification"))));
            CheckRows("Value", original.OrderByDescending(p => (long)Invoke(market, "SquadPlayerValue", p)));
            Check(!arrow.gameObject.activeSelf && FindRecruit(home, recruit).GetComponentInChildren<Text>().text.Contains("身价 "),
                "Show the value and hide the previous arrow.");
            CheckRows("Follow", original.OrderByDescending(p => (bool)Invoke(market, "IsFollowed", p.Id)));
            CheckRows("Default", original);
            Click(home, "Sort Squad Position");
            var first = ButtonByName(home, "Contract Candidate");
            Check(first.GetComponentInChildren<Text>().text.Contains("主位置 "), "Separate the normal position from today's role.");
            var chosen = ((IEnumerable)Invoke(view, "SquadResults")).Cast<Member>().First();
            first.onClick.Invoke();
            Check(Read(view, "member") == chosen, "The sorted row opens its own contract.");
            FindRecruit(home, recruit).onClick.Invoke();
            CheckRows("Default", original);
        }

        private static void ValidateSquadFilters(LegacyOpeningHomeView home, LegacyOpeningLeague league, Member recruit)
        {
            const string open = "Open Renewal Filters", apply = "Apply Listed Transfer Filters";
            var market = Read(league, "ContractMarket");
            var view = Read(home, "contractMarketView");
            long balance = league.Balance;
            Button[] Rows() => home.GetComponentsInChildren<Button>().Where(button => button.name == "Contract Candidate").ToArray();
            void FollowReserve()
            {
                var row = FindRecruit(home, recruit);
                var follow = row.transform.parent.GetChild(row.transform.GetSiblingIndex() + 1).GetComponent<Button>();
                Check(follow.name == "Follow Squad Player" && follow.IsInteractable(), "Each squad row has its own follow button.");
                follow.onClick.Invoke();
            }
            FollowReserve();
            ValidateSquadSorting(home, league, recruit);
            Click(home, open);
            Check(Control<Text>(home, "Filter Heading").text == "筛选本队选手" &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable() &&
                !ButtonByName(home, "Sort Squad Age").IsInteractable(), "Squad search covers the negotiation and sort controls.");
            Click(home, "Followed Squad Only");
            Click(home, "Dismiss Listed Transfer Filters");
            Check(Rows().Length == 6 && Read(view, "member") == recruit, "Cancel keeps the whole roster and the selected reserve.");
            Click(home, open);
            Click(home, "Followed Squad Only");
            Control<Dropdown>(home, "Listed Filter Kind").value = 6;
            Control<Dropdown>(home, "Listed Filter Option").value = 1;
            Click(home, apply);
            Check(Rows().Length == 0 && Read(view, "member") == null && Control<Text>(home, "Contract Details").text.Contains("显示全部") &&
                !ButtonByName(home, "Next Expiring Contract").IsInteractable(), "Free agents never appear in our renewals.");
            Click(home, open);
            Click(home, "Edit Listed Filter 0");
            Control<Dropdown>(home, "Listed Filter Comparison").value = 1;
            Click(home, apply);
            Check(Rows().Single().GetComponentInChildren<Text>().text.Contains(" · 替补 · ") &&
                (bool)Invoke(market, "IsFollowed", recruit.Id), "Not a free agent and followed finds the bench player in his actual role.");
            Click(home, "Next Expiring Contract");
            FollowReserve();
            Check(Rows().Length == 0 && Read(view, "member") == null && league.Balance == balance,
                "Unfollowing removes the selected player and cannot charge a fee.");
            Click(home, "Show All Squad Members");
            Check(Rows().Length == 6 && (bool)Read(market, "HasActiveFilters"), "Show all leaves the saved market rules intact.");
            FollowReserve();
        }

        private static void ValidateRenewalCancellation(LegacyOpeningHomeView home, LegacyOpeningLeague state, DateTime date)
        {
            var player = Reserves(state).Single();
            var market = Read(state, "ContractMarket");
            long balance = state.Balance;
            int chances = (int)Invoke(market, "PatienceRemaining", player, date);
            ShowMarket(home, state, date, "Open Contract Renewals");
            Click(home, "Next Expiring Contract");
            foreach (int index in new[] { 0, 1, 1, 1, 4, 5 })
                Click(home, "Next Renewal Clause " + index);
            Click(home, "Submit Renewal Offer");
            Click(home, "Send Player Terms");
            var terms = Invoke(Read(home, "contractMarketView"), "CurrentChoice");
            var sheet = ButtonByName(home, "Cancel Player Contract");
            var profile = ButtonByName(home, "Renewal Player Ability");
            Click(home, "Confirm Player Terms");
            var pay = ButtonByName(home, "Confirm Renewal Payment");
            var cancel = ButtonByName(home, "Cancel Renewal Payment");
            Check(state.Balance == balance && Invoke(market, "PendingContract", player, date) == null &&
                sheet.gameObject.activeInHierarchy && !sheet.IsInteractable() && !profile.IsInteractable() &&
                !home.GetComponentsInChildren<Button>().Any(b => b.name == "Confirm Player Terms") &&
                Control<Text>(home, "Renewal Cancellation Warning").text.Contains("15"), "Review before committing the renewal.");
            sheet.onClick.Invoke();
            Click(home, "Cancel Renewal Payment");
            cancel.onClick.Invoke();
            pay.onClick.Invoke();
            Click(home, "Acknowledge Cancelled Renewal");
            bool ReadOnlyOffer() => !ButtonByName(home, "Send Player Terms").IsInteractable() &&
                Enumerable.Range(0, 7).All(i =>
                {
                    var drop = Control<Dropdown>(home, "Player Clause " + i);
                    return !drop.IsInteractable() && drop.value == (int)Invoke(terms, "Option", i) &&
                        drop.transform.Find("Image (1)").gameObject.activeInHierarchy;
                });
            Check(state.Balance == balance && ReadOnlyOffer() && sheet.IsInteractable() && profile.IsInteractable() &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable() &&
                !ButtonByName(home, "Confirm Contract Transaction").IsInteractable() &&
                !ButtonByName(home, "Next Renewal Clause 1").IsInteractable() &&
                Control<Text>(home, "Contract Status").text.Contains("未扣费"),
                "Only cancelling the expense locks further offers. Repeated payment callbacks cannot sign.");
            Click(home, "Cancel Player Contract");
            Check(ButtonByName(home, "Close Contract Market").IsInteractable() &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable(), "Return to the paused player in the market.");

            var saved = Restore(state, date);
            var restored = Reserves(saved).Single();
            OpenTeammateReminder(home, saved, date, restored, manage: false);
            Check(ReadOnlyOffer() && !home.GetComponentsInChildren<Button>().Any(b => b.name == "Open Renewal Management"),
                "The reminder must recover the cancelled terms with no new offer or management step.");
            Click(home, "Dismiss Player Contract");
            var mailbox = Read(home, "mailbox");
            Check(((Button)Read(mailbox, "renewReminder")).gameObject.activeInHierarchy &&
                ((Text)Read(mailbox, "reminderDetails")).text.Contains("未扣费") &&
                !home.GetComponentsInChildren<Button>().Any(b => b.name == "Close Contract Market"),
                "A paused offer returns directly to the same reminder.");
            market = Read(saved, "ContractMarket");
            var last = date.AddDays(14);
            var next = date.AddDays(15);
            Check(saved.Balance == balance && Invoke(market, "PendingContract", restored, date) == null &&
                (int)Invoke(market, "PatienceRemaining", restored, date) == chances &&
                (DateTime)Invoke(market, "RenewalPausedUntil", restored, last) == next &&
                !(bool)Invoke(market, "TryRenew", restored, last, terms, true) &&
                Invoke(market, "RenewalPausedUntil", restored, next) == null &&
                (bool)Invoke(market, "TryRenew", restored, next, terms, true),
                "Cancellation survives reload without costing patience. Day 14 is blocked and day 15 is eligible again.");
            var paid = Restore(saved, next);
            Check(!ArrivalLetters(paid, next).Any(item => (DateTime)Read(item, "Day") == next),
                "A successful renewal does not announce another signing.");
            Check(paid.Balance == saved.Balance && paid.Balance < balance &&
                Invoke(Read(paid, "ContractMarket"), "PendingContract", Reserves(paid).Single(), next) != null,
                "The later renewal must replay with just its own fee.");
        }

        private static IEnumerator ValidateRenewalLineup(LegacyOpeningHomeView home, LegacyOpeningConfig config,
            LegacyOpeningLeague.ClubIdentity club)
        {
            // Use real offers and eligibility. Never override approval, funds or player claims.
            LegacyOpeningLeague FindClub(out long signingFee, bool starter = false)
            {
                for (int seed = 1729; seed < 1745; seed++)
                {
                    var state = CreateClub(config, club, seed);
                    var recruitment = Read(state, "Recruitment");
                    var choiceType = recruitment.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
                    var choice = Activator.CreateInstance(choiceType, Members, null, new object[] { 3, 0, 0, 1, 1, starter }, null);
                    var candidate = ((IEnumerable)Invoke(recruitment, "Market", state.OpeningDate)).Cast<object>().First();
                    if (!(bool)Invoke(recruitment, "TrySign", candidate, state.OpeningDate, choice))
                        continue;
                    var reserve = Reserves(state).Single();
                    var market = Read(state, "ContractMarket");
                    var day = reserve.Contract.RenewalWindowStart;
                    if (((string)Invoke(market, "RenewalBlock", reserve, day)).Length != 0)
                        continue;
                    var quote = Invoke(market, "QuoteRenewal", reserve, day, choice, true);
                    if ((bool)Read(quote, "Accepted") && (long)Read(quote, "SigningFee") > 0 &&
                        (bool)Invoke(recruitment, "CanAfford", quote))
                    {
                        signingFee = (long)Read(quote, "SigningFee");
                        return state;
                    }
                }
                throw new InvalidOperationException("No eligible paid starter renewal found for " + config.GameType);
            }

            const string language = "ESC2027.Language";
            PlayerPrefs.SetInt(language, 0);
            var league = FindClub(out long expectedFee);
            var recruit = Reserves(league).Single();
            var date = recruit.Contract.RenewalWindowStart;
            league.Settings.SetEmailEnabled(Email.PlayerRenewal, true);
            league.Settings.SetEmailAutoConfirmed(Email.PlayerRenewal, false);
            Invoke(league, "ProcessContractReminders", date);
            ValidateRenewalCancellation(home, Restore(league, date), date);
            foreach (var frame in ValidateRenewalConcerns(home, Restore(league, date), date))
                yield return frame;
            if (league.GameType == LegacyOpeningConfig.Game.MOBA)
            {
                foreach (var frame in ValidatePlayingTimeRenewal(home, FindClub(out _, starter: true)))
                    yield return frame;
                foreach (var frame in ValidateSalaryRenewal(home, Restore(league, date), date, expectedFee))
                    yield return frame;
            }
            ValidateRenewalSearch(home, Restore(league, date), date);
            ValidateRenewalRecruit(home, Restore(league, date), date, expectedFee);
            ShowMarket(home, league, date, "Open Contract Renewals");
            Click(home, "Next Expiring Contract");
            Check((Member)Read(Read(home, "contractMarketView"), "member") == recruit &&
                Control<Text>(home, "Contract Details").text.Contains("当前阵容 · 替补"),
                "The first unsigned expiry must lead to the reserve, not the first starter.");
            ValidateSquadFilters(home, league, recruit);

            // Exhaust cash only on a disposable in-memory round trip, without touching the signing scenario.
            var depleted = Restore(league, date);
            Check((bool)Invoke(depleted, "TryPostDiplomacyCash", date, "Validation", depleted.Balance, 0L) &&
                depleted.Balance == 0, "Prepare a zero balance through the expense ledger.");
            ShowMarket(home, depleted, date, "Open Contract Renewals");
            Click(home, "Next Expiring Contract");
            Click(home, "Next Renewal Clause 4");
            string shortfall = Control<Text>(home, "Renewal Value 4").text;
            var depletedMarket = Read(depleted, "ContractMarket");
            var bench = Reserves(depleted).Single();
            Click(home, "Terminate Player Contract");
            var blockedRelease = ButtonByName(home, "Confirm Player Termination");
            Check(!blockedRelease.IsInteractable() && ((Text)Read(Read(home, "contractMarketView"), "terminationTitle"))
                .text.Contains("资金不足"), "Block an unaffordable termination with the reason.");
            blockedRelease.onClick.Invoke();
            Click(home, "Cancel Player Termination");
            Check(Reserves(depleted).Single() == bench && depleted.Balance == 0, "No release when the club cannot pay.");
            int attempts = (int)Invoke(depletedMarket, "PatienceRemaining", bench, date);
            var blocked = ButtonByName(home, "Submit Renewal Offer");
            Check(!blocked.IsInteractable() && Control<Text>(home, "Contract Status").text.Contains("签字费还差 " + shortfall),
                "A positive fee against zero cash must display the full shortfall.");
            blocked.onClick.Invoke();
            Check((int)Invoke(depletedMarket, "PatienceRemaining", bench, date) == attempts && depleted.Balance == 0 &&
                Invoke(depletedMarket, "PendingContract", bench, date) == null, "An unaffordable offer must not spend negotiation attempts.");

            Click(home, "Renewal Budget");
            Check(Control<Text>(home, "Player Budget Breakdown").text.Contains(shortfall) &&
                !ButtonByName(home, "Next Renewal Clause 4").IsInteractable(), "Renewal budget holds the offer while open.");
            Click(home, "Reduce Player Offer");
            Check(Control<Text>(home, "Renewal Value 4").text != shortfall &&
                (int)Invoke(depletedMarket, "PatienceRemaining", bench, date) == attempts && depleted.Balance == 0 &&
                Invoke(depletedMarket, "PendingContract", bench, date) == null, "Editing from the budget spends no attempt or cash.");

            object OpenNotice(LegacyOpeningLeague state, DateTime today)
            {
                Invoke(home, "Show", state, today);
                Invoke(home, "OpenEmail");
                var mailbox = Read(home, "mailbox");
                var groups = (IDictionary)Read(mailbox, "contractReminderGroups");
                Invoke(groups[(recruit.Id, date.Ticks)], "Open");
                return mailbox;
            }

            var mail = OpenNotice(league, date);
            var action = (Button)Read(mail, "renewReminder");
            action.onClick.Invoke();
            Check(ButtonByName(home, "Send Player Terms").IsInteractable(),
                "An eligible player must negotiate directly from the reminder.");
            Click(home, "Cancel Player Contract");
            Check(action.gameObject.activeInHierarchy && !home.GetComponentsInChildren<Button>().Any(b => b.name == "Close Contract Market"),
                "Closing a direct negotiation must return to its original mail.");
            action.onClick.Invoke();
            Click(home, "Open Renewal Management");
            Check((bool)Read(home, "HasOpenPanel") && Control<Text>(home, "Contract Details").text.Contains(recruit.Draft.PlayerIdentity.Nickname) &&
                ButtonByName(home, "Close Contract Market").GetComponentInChildren<Text>().text == "返回邮箱",
                "Mail opens the right contract even without a free market underneath.");
            Click(home, "Next Renewal Clause 0");
            for (int step = 0; step < 3; step++)
                Click(home, "Next Renewal Clause 1");
            Click(home, "Next Renewal Clause 4");
            Click(home, "Next Renewal Clause 5");
            var titleBonus = Control<Dropdown>(home, "Renewal Title Bonus");
            titleBonus.value = 2;
            string titleAmount = titleBonus.captionText.text;
            string fee = Control<Text>(home, "Renewal Value 4").text;
            long before = league.Balance;
            Click(home, "Submit Renewal Offer");
            Click(home, "Send Player Terms");
            Click(home, "Dismiss Player Contract");
            Click(home, "Sort Squad Follow");
            Check(ButtonByName(home, "Contract Candidate") == FindRecruit(home, recruit) &&
                Read(Read(home, "contractMarketView"), "member") == recruit &&
                ButtonByName(home, "Confirm Contract Transaction").IsInteractable() &&
                Control<Text>(home, "Renewal Value 4").text == fee && league.Balance == before,
                "Moving the followed reserve to the top keeps his accepted offer unpaid.");
            Click(home, "Open Renewal Filters");
            Click(home, "Followed Squad Only");
            Click(home, "Apply Listed Transfer Filters");
            Check(FindRecruit(home, recruit).IsInteractable() && ButtonByName(home, "Confirm Contract Transaction").IsInteractable() &&
                Control<Text>(home, "Renewal Value 4").text == fee && league.Balance == before,
                "Filtering an accepted offer keeps the same player and unpaid fee.");
            Click(home, "Toggle Current Contract");
            Check(!ButtonByName(home, "Confirm Contract Transaction").IsInteractable() &&
                Control<Text>(home, "Renewal Agreement").text.Contains("阵容承诺 · 替补"), "Reviewing an existing deal cannot sign it again.");
            Click(home, "Toggle Current Contract");
            Check(!ButtonByName(home, "Submit Renewal Offer").IsInteractable() &&
                Control<Text>(home, "Renewal Value 4").text == fee && league.Balance == before,
                "Returning to an accepted offer must not resubmit it or charge a fee before confirmation.");
            Click(home, "Confirm Contract Transaction");
            Check(league.Balance == before && Invoke(Read(league, "ContractMarket"), "PendingContract", recruit, date) == null,
                "Reopening accepted terms from the market must still require payment approval.");
            Click(home, "Confirm Renewal Payment");
            long paid = league.Balance;
            var pending = (Terms)Invoke(Read(league, "ContractMarket"), "PendingContract", recruit, date);
            var settings = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true);
            string expiry = (string)settings.GetMethod("FormatDate", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { pending.EndDate, false });
            Check(pending.IsStarting && pending.MatchBonus > 0 && pending.SeasonBonus > 0 && recruit.Contract.SeasonBonus == 0 &&
                Control<Text>(home, "Renewal Agreement").text.Contains("联赛冠军奖 " + titleAmount) &&
                paid == before - expectedFee && Reserves(league).Single() == recruit &&
                Control<Text>(home, "Renewal Agreement").text.Contains("阵容承诺 · 首发") &&
                Control<Text>(home, "Contract Status").text.Contains("已付签字费 " + fee) &&
                !ButtonByName(home, "Next Expiring Contract").IsInteractable(),
                "A role promise is not a lineup change. Signing clears the only outstanding renewal.");
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Adjust Renewed Lineup");
            Check(Reserves(league).Single() == recruit && league.Balance == paid, "Cancelling must not move anyone.");
            var outgoing = PlayerTeam(league).Members[2];
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Compare Renewal Swap 2");
            league.ExchangeMobaStarters(2, 3);
            Click(home, "Apply Compared Lineup");
            Check(Control<Text>(home, "Contract Status").text.Contains("换人未完成") && Reserves(league).Single() == recruit &&
                PlayerTeam(league).Members[3] == outgoing && league.Balance == paid, "A stale slot cannot replace a different player.");
            league.ExchangeMobaStarters(2, 3);
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Compare Renewal Swap 2");
            Check((int)Read(Control<RectTransform>(home, "First Lineup Profile").GetComponentInChildren<LegacyOpeningPlayerDetail>(true),
                "displayedMemberId") == recruit.Id && league.Balance == paid, "The reserve must be the first card. Preview is free.");
            Click(home, "Apply Compared Lineup");
            Check(PlayerTeam(league).Members[2] == recruit && Reserves(league).Single() == outgoing && league.Balance == paid,
                "A confirmed substitution must use the requested slot without another charge.");
            Click(home, "Dismiss Contract Market");
            Check(action.gameObject.activeInHierarchy && action.GetComponentInChildren<Text>(true).text == "查看合同" &&
                ((Text)Read(mail, "reminderDetails")).text.Contains($"已续约，新合同至 {expiry}") &&
                (int)Read(league, "UnconfirmedContractReminders") == 1, "Returning to mail must not acknowledge the notice.");

            var tomorrow = date.AddDays(1);
            Invoke(league, "AdvanceManagementDay", tomorrow);
            var restored = Restore(league, tomorrow);
            PlayerPrefs.SetInt(language, 1);
            var reopened = OpenNotice(restored, tomorrow);
            var view = (Button)Read(reopened, "renewReminder");
            Check(view.GetComponentInChildren<Text>(true).text == "View contract" &&
                ((Text)Read(reopened, "reminderDetails")).text.Contains($"Renewed through {expiry}") &&
                restored.Balance == league.Balance && PlayerTeam(restored).Members[2].Id == recruit.Id &&
                Reserves(restored).Single().Id == outgoing.Id, "Reopening must reconstruct the lineup and the resolved reminder.");
            view.onClick.Invoke();
            Check(ButtonByName(home, "Sort Squad Expiry").GetComponent<Text>().text == "Expiry" &&
                !ButtonByName(home, "Sort Squad Follow").transform.Find("Image").gameObject.activeSelf,
                "Reopen in English with the default squad order.");
            Click(home, "Sort Squad Rating");
            var promoted = PlayerTeam(restored).Members[2];
            var activeTerms = (Terms)Invoke(restored, "ContractAt", promoted, tomorrow);
            string activeEnd = (string)settings.GetMethod("FormatDate", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { activeTerms.EndDate, false });
            string promotedRow = FindRecruit(home, promoted).GetComponentInChildren<Text>().text;
            Check(promotedRow.Contains("Rating: ") && promotedRow.Contains("Ends " + activeEnd),
                "The promoted player shows the rating and the current contract expiry after the next-day reload.");
            Click(home, "Open Renewal Filters");
            Check(Control<Text>(home, "Filter Heading").text == "Filter squad members" &&
                ButtonByName(home, "Edit Listed Filter 0").GetComponentInChildren<Text>().text == "Not a free agent",
                "The shared negative contract rule survives the day and JSON reload.");
            Click(home, "Followed Squad Only");
            Click(home, "Apply Listed Transfer Filters");
            Check(home.GetComponentsInChildren<Button>().Count(button => button.name == "Contract Candidate") == 1 &&
                FindRecruit(home, PlayerTeam(restored).Members[2]).IsInteractable() &&
                ButtonByName(home, "Follow Squad Player").GetComponentInChildren<Text>().text == "Unfollow",
                "Follows survive promotion from bench to starter and a next-day reload.");
            Check(Control<Text>(home, "Renewal Agreement").text.Contains("Promised role · Starter") &&
                Control<Text>(home, "Renewal Agreement").text.Contains("League title bonus " + titleAmount) &&
                Control<Text>(home, "Contract Details").text.Contains("Current lineup · Starter") &&
                !ButtonByName(home, "Confirm Contract Transaction").IsInteractable(), "A signed contract cannot be charged again.");
            Click(home, "Toggle Current Contract");
            Check(Control<Text>(home, "Renewal Agreement").text.Contains("Promised role · Bench") &&
                Control<Text>(home, "Contract Costs").text.Contains("New salary applies from") &&
                !ButtonByName(home, "Submit Renewal Offer").IsInteractable(),
                "The existing bench contract stays separate from the promised starter role until the new term.");
            Click(home, "Toggle Current Contract");
            Check(Control<Text>(home, "Renewal Agreement").text.Contains("Promised role · Starter"),
                "Switch back to the signed renewal without opening a second negotiation.");
            Click(home, "Adjust Renewed Lineup");
            Click(home, "Renewal Swap 0");
            Check(PlayerTeam(restored).Members[2].Id == outgoing.Id && Reserves(restored).Single().Id == recruit.Id &&
                restored.Balance == league.Balance, "A starter can also return to the bench without rewriting the contract.");
            Click(home, "Dismiss Contract Market");
            ((Button)Read(reopened, "confirmReminder")).onClick.Invoke();
            Check((int)Read(restored, "UnconfirmedContractReminders") == 0 && (int)Read(league, "UnconfirmedContractReminders") == 1,
                "Cached rows must acknowledge only the restored notice.");
            ValidateRenewedTermination(home, Restore(restored, tomorrow), tomorrow);
            ValidateListingCover(home, restored, pending);
            PlayerPrefs.SetInt(language, 0);
        }

        private static void ValidateRenewedTermination(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            var reserve = Reserves(league).Single();
            long balance = league.Balance;
            var promotion = Restore(league, day);
            var starter = PlayerTeam(promotion).Members[2];
            long penalty = ((Terms)Invoke(promotion, "ContractAt", starter, day)).Penalty;
            Check((bool)Invoke(Read(promotion, "TeamRelations"), "TryStart", 6, new[] { starter.Id, reserve.Id }, day),
                "Start a team activity with a reserve guest.");
            var promoted = PlayerTeam(promotion).Members.Where(p => p != starter).Select(p => p.Id).Append(reserve.Id).ToArray();
            Check((bool)Invoke(promotion, "TryTerminatePlayer", starter, day, penalty), "Release a starter with cover.");
            promotion = Restore(promotion, day);
            Check(!(bool)Invoke(Read(promotion, "TeamRelations"), "IsBusy", reserve.Id) &&
                PlayerTeam(promotion).Members.Select(p => p.Id).SequenceEqual(promoted) && Reserves(promotion).Length == 0 &&
                promotion.Balance == balance - penalty && Invoke(Read(promotion, "ContractMarket"), "PendingContract",
                    PlayerTeam(promotion).Members[4], day) != null, "Cancel the organizer's plan and promote the reserve without losing their renewal.");
            ShowMarket(home, league, day, "Open Contract Renewals");
            FindRecruit(home, reserve).onClick.Invoke();
            Click(home, "Terminate Player Contract");
            AcknowledgeTerminationWarning(home, true);
            Check(Control<Text>(home, "Termination Effects").text.Contains("No signing fee refund"),
                "Explain that the paid extension will also end.");
            league.ExchangeMobaStarters(0, 1);
            Click(home, "Confirm Player Termination");
            Check(Reserves(league).Single() == reserve && league.Balance == balance, "Reject a stale roster.");
            Click(home, "Cancel Player Termination");
            Click(home, "Terminate Player Contract");
            AcknowledgeTerminationWarning(home, true);
            Click(home, "Confirm Player Termination");
            Click(home, "Cancel Player Termination");
            Check(Reserves(league).Length == 0 && league.Balance == balance - reserve.Contract.Penalty &&
                Invoke(Read(league, "ContractMarket"), "PendingContract", reserve, day) == null,
                "Releasing a reserve cancels the extension and charges only the active contract penalty.");
            Click(home, "Dismiss Contract Market");
            var restored = Restore(league, day);
            Check(Reserves(restored).Length == 0 && restored.Balance == league.Balance &&
                Invoke(Read(restored, "ContractMarket"), "PendingContract", reserve, day) == null,
                "Replaying the signed offer and the termination preserves both expenses without a pending renewal.");
        }

        private static void ValidateListingCover(LegacyOpeningHomeView home, LegacyOpeningLeague league, Terms renewal)
        {
            // Project the summer window for the controls only. Serialized sales use settled seasons in ValidatePendingSale.
            DateTime day = league.NextSeasonStartDate.AddDays(1);
            var seller = Reserves(league).Single();
            var original = PlayerTeam(league).Members.ToArray();
            const int slot = 2;
            long balance = league.Balance;
            Check((long)Invoke(league, "SalaryOn", seller, day) == renewal.MonthlySalary &&
                (bool)Invoke(league, "TryStartReserve", seller, slot) &&
                (bool)Invoke(league, "TryPostListing", seller, day, 0),
                "A renewed player can start and list after the original ownership period.");
            Invoke(home, "Show", league, day);
            Invoke(home, "OpenRecruitment");
            Click(home, "Open Contract Renewals");
            Click(home, "Review Outgoing Sales");
            string name = seller.Draft.PlayerIdentity.Nickname;
            Check(Control<Text>(home, "Sale Review Player").text.Contains(name) &&
                Control<Text>(home, "Sale Review Status").text.Contains("No buyer yet") &&
                Control<Text>(home, "Sale Review Finances").text.Contains("Buyer signs a new contract") &&
                Control<Text>(home, "Sale Projected Starter 4").text.StartsWith(original[slot].Draft.PlayerIdentity.Nickname + " →"),
                "Before bidding, the review must not reveal a future buyer. The first reserve would fill the last slot.");
            Click(home, "Find Sale Cover");
            var market = Read(home, "recruitment");
            var all = ((Array)Invoke(market, "Available")).Cast<object>().ToArray();
            var roles = (string[])Read(market, "Slots");
            Check(Control<Text>(home, "Signing Summary").text.Contains("Monthly pay vs. listed player:"),
                "The free agent quote must distinguish the salary difference from the immediate fee.");
            Click(home, "Filter Sale Cover");
            Check(((Array)Invoke(market, "Available")).Cast<object>().SequenceEqual(all.Where(candidate =>
                    ((LegacyStarterRoster.Starter)Read(candidate, "Player")).Positions.Contains(roles[slot]))) &&
                ButtonByName(home, "Return To Sale Review").GetComponentInChildren<Text>().text.Contains(name),
                "Cover search matches the actual starting slot, including secondary roles, without losing the seller.");
            Click(home, "Filter Sale Cover");
            Click(home, "Return To Sale Review");
            Click(home, "Start Sale Cover 0");
            Check(PlayerTeam(league).Members.SequenceEqual(original) && Reserves(league).Single() == seller &&
                Control<Text>(home, "Sale Projected Starter 2").text.StartsWith(original[slot].Draft.PlayerIdentity.Nickname + " →") &&
                Control<Text>(home, "Sale Review Feedback").text.Contains("Listing unchanged") && league.Balance == balance,
                "An explicit substitution must replace the seller in place, retain the listing and cost nothing.");
            Click(home, "Withdraw Reviewed Listing");
            var view = Read(home, "contractMarketView");
            var dialog = (GameObject)Read(view, "listingDialog");
            var confirm = dialog.transform.Find("Animation/btn/btnConfirm").GetComponent<Button>();
            dialog.transform.Find("Animation/btn/btnCancel").GetComponent<Button>().onClick.Invoke();
            Check(Invoke(league, "ActiveListing", seller.Id) != null, "Cancel must leave the reviewed listing intact.");
            Click(home, "Withdraw Reviewed Listing");
            Check((bool)Invoke(league, "TryWithdrawListing", seller, day), "The listing can change before confirmation.");
            confirm.onClick.Invoke();
            Check(Invoke(league, "ActiveListing", seller.Id) == null && ((Text)Read(view, "listingMessage")).text.Contains("Listing changed") &&
                league.Balance == balance, "A stale withdrawal must not silently relist the player.");
            Invoke(home, "CloseRecruitment");
        }

        internal static bool ValidatePendingSale(LegacyOpeningLeague source, DateTime day)
        {
            object[] Pending(LegacyOpeningLeague state) => ((IEnumerable)Invoke(state, "CaptureOutgoingSales"))
                .Cast<object>().Where(row => (long)Read(row, "closedTicks") == 0 && (int)Read(row, "buyerId") != 0)
                .OrderBy(row => (long)Read(row, "postedTicks")).ThenBy(row => (int)Read(row, "memberId")).ToArray();
            var batch = Pending(source);
            if (batch.Length == 0)
                return false;
            int id = (int)Read(batch[0], "memberId");
            int buyerId = (int)Read(batch[0], "buyerId");
            var league = Restore(source, day);
            var buyer = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", buyerId);
            var seller = PlayerTeam(league).Members.Single(player => player.Id == id);
            var leaving = batch.Select(row => (int)Read(row, "memberId")).ToArray();
            var expected = PlayerTeam(league).Members.Concat(Reserves(league)).Where(player => !leaving.Contains(player.Id))
                .Take(5).Select(player => player.Id).ToArray();
            long before = league.Balance;
            const string key = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(key);
            int language = PlayerPrefs.GetInt(key);
            var canvas = new GameObject("Sale review QA", typeof(Canvas));
            try
            {
                PlayerPrefs.SetInt(key, 0);
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                if (!Application.isPlaying)
                {
                    Invoke(home, "Awake");
                    // An outstanding retirement report can open the inbox during Show in the FPS fixture.
                    var inbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), home.transform, false);
                    Invoke(inbox, "Awake");
                    typeof(LegacyOpeningHomeView).GetField("mailbox", Members).SetValue(home, inbox);
                }
                Invoke(home, "Show", league, day);
                Invoke(home, "OpenRecruitment");
                Click(home, "Open Contract Renewals");
                Click(home, "Review Outgoing Sales");
                Check(Control<Text>(home, "Sale Review Player").text.Contains(seller.Draft.PlayerIdentity.Nickname) &&
                    Control<Text>(home, "Sale Review Status").text.Contains(buyer.Name) &&
                    Control<Text>(home, "Sale Review Status").text.Contains("确认成交邮件后收款") &&
                    (expected.Length == 5 || Control<Text>(home, "Sale Projected Starter 4").text.Contains("缺员")),
                    "Reopening the bid day must show the real buyer, short roster and uncredited income.");
                Click(home, "Withdraw Reviewed Listing");
                var view = Read(home, "contractMarketView");
                var dialog = (GameObject)Read(view, "listingDialog");
                Check(((Text)Read(view, "listingMessage")).text.Contains("取消"), "Withdrawal must warn about cancelling the sale.");
                dialog.transform.Find("Animation/btn/btnConfirm").GetComponent<Button>().onClick.Invoke();
                DateTime delivery = day.AddDays(1);
                Invoke(league, "AdvanceOutgoingSales", delivery);
                var withdrawn = Restore(league, delivery);
                Check(PlayerTeam(withdrawn).Members.Any(player => player.Id == id) &&
                    Invoke(withdrawn, "ActiveListing", id) == null && withdrawn.Balance == before,
                    "Withdrawing a winning bid keeps the player through delivery without credit.");

                var released = Restore(source, day);
                var contracted = PlayerTeam(released).Members.Single(player => player.Id == id);
                long penalty = ((Terms)Invoke(released, "ContractAt", contracted, day)).Penalty;
                Check((bool)Invoke(released, "TryTerminatePlayer", contracted, day, penalty),
                    "Termination cancels an undelivered sale.");
                released = Restore(released, day);
                Invoke(released, "AdvanceOutgoingSales", delivery);
                released = Restore(released, delivery);
                Check(Invoke(released, "ActiveListing", id) == null && released.Balance == before - penalty &&
                    !((IEnumerable)Invoke(released, "CaptureOutgoingSales")).Cast<object>().Any(row =>
                        (int)Read(row, "memberId") == id && (bool)Read(row, "Sold") && (long)Read(row, "closedTicks") == delivery.Ticks),
                    "A cancelled sale cannot deliver or pay after reload.");

                if (source.GameType == LegacyOpeningConfig.Game.MOBA)
                    ValidateSignedCover(home, Restore(source, day), day, id);
                var sold = Restore(source, day);
                Invoke(sold, "AdvanceOutgoingSales", delivery);
                sold = Restore(sold, delivery);
                var arrival = ((LegacyOpeningLeague.LeagueTeam)Invoke(sold, "GetMatchTeam", buyerId)).Members.Single(player => player.Id == id);
                Check(PlayerTeam(sold).Members.Select(player => player.Id).SequenceEqual(expected) &&
                    arrival.Contract.StartDate == delivery && sold.Balance == before && (int)Read(sold, "UnpaidOutgoingSaleReceipts") > 0,
                    "Without withdrawal the whole batch must leave as projected, with a new buyer contract and unpaid receipt.");
                return true;
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(key, language);
                else
                    PlayerPrefs.DeleteKey(key);
                Object.DestroyImmediate(canvas);
            }
        }

        private static void ValidateSignedCover(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day, int sellerId)
        {
            Invoke(home, "Show", league, day);
            Invoke(home, "OpenRecruitment");
            Click(home, "Open Contract Renewals");
            Click(home, "Review Outgoing Sales");
            Click(home, "Find Sale Cover");
            var view = Read(home, "recruitment");
            var recruitment = Read(league, "Recruitment");
            long before = league.Balance;
            long fee = 0;
            foreach (var candidate in ((Array)Invoke(view, "Available")).Cast<object>())
            {
                Invoke(view, "Select", candidate);
                for (int i = 0; i < 3; i++)
                    Click(home, "Next Clause 0");
                Click(home, "Next Clause 3");
                Click(home, "Next Clause 4");
                var quote = Invoke(recruitment, "Quote", candidate, day, Invoke(view, "Choice"));
                if (!(bool)Read(quote, "Accepted") || !(bool)Invoke(recruitment, "CanAfford", quote))
                    continue;
                fee = (long)Read(quote, "SigningFee");
                if (fee > 0)
                    break;
            }
            Check(fee > 0, "The summer market needs an affordable paid offer for the cover scenario.");
            Click(home, "Submit Free Agent Offer");
            Click(home, "Confirm Free Agent Signing");
            Click(home, "Confirm Free Signing Payment");
            var signing = Reserves(league).Single();
            Click(home, "Return To Sale Review");
            Check(Control<Text>(home, "Sale Review Feedback").text.Contains(signing.Draft.PlayerIdentity.Nickname) &&
                league.Balance == before - fee, "Finding cover charges only the signing fee before the sale closes.");
            Click(home, "Start Sale Cover 0");
            Check(Reserves(league).Single().Id == sellerId, "The pending seller moves onto the bench.");
            var reopened = Restore(league, day);
            DateTime delivery = day.AddDays(1);
            Invoke(reopened, "AdvanceOutgoingSales", delivery);
            reopened = Restore(reopened, delivery);
            Check(PlayerTeam(reopened).Members.Any(player => player.Id == signing.Id) &&
                PlayerTeam(reopened).Members.Concat(Reserves(reopened)).All(player => player.Id != sellerId) &&
                reopened.Balance == before - fee && (int)Read(reopened, "UnpaidOutgoingSaleReceipts") > 0,
                "After two reloads the replacement must start, the seller must leave and sale proceeds must await mail.");
        }

        private static void ValidateRenewal(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            ShowMarket(home, league, league.OpeningDate, null);
            Click(home, "Free Agent");
            Click(home, "Free Agent Squad Options");
            Click(home, "Submit Free Agent Offer");
            Click(home, "Confirm Free Agent Signing");
            Click(home, "Confirm Free Signing Payment");
            var recruit = Reserves(league).Single();
            var old = recruit.Contract;
            var date = old.RenewalWindowStart;
            var market = Read(league, "ContractMarket");
            Check(old.EndDate == new DateTime(2017, 6, 30) && date == new DateTime(2017, 4, 1) &&
                league.RegularSeasonEndDate >= date, "The original one-season recruit can renew within the first live season.");
            Check(((string)Invoke(market, "RenewalBlock", recruit, date.AddDays(-1))).Length > 0 &&
                ((string)Invoke(market, "RenewalBlock", recruit, date)).Length == 0 &&
                ((string)Invoke(market, "RenewalBlock", PlayerTeam(league).Members[0], date)).Length > 0,
                "The exact 90-day threshold admits the recruit while the starting contracts remain too early.");
            ShowMarket(home, league, date.AddDays(-1), "Open Contract Renewals");
            FindRecruit(home, recruit).onClick.Invoke();
            Check(!ButtonByName(home, "Submit Renewal Offer").IsInteractable(), "UI enforces the original early-renewal guard.");
            ShowMarket(home, league, date, "Open Contract Renewals");
            FindRecruit(home, recruit).onClick.Invoke();
            var beforeRenewal = Restore(league, date);
            Click(home, "Next Renewal Clause 1");
            Click(home, "Next Renewal Clause 4");
            string due = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1 ? "Due now " : "签约即付 ";
            Check(Control<Text>(home, "Contract Costs").text.Contains(due + Control<Text>(home, "Renewal Value 4").text),
                "The renewal quote must show the same immediate charge as the signing fee clause.");
            Click(home, "Submit Renewal Offer");
            Click(home, "Send Player Terms");
            var confirm = ButtonByName(home, "Confirm Player Terms");
            Click(home, "Confirm Player Terms");
            var payment = ButtonByName(home, "Confirm Renewal Payment");
            Click(home, "Confirm Renewal Payment");
            long settled = league.Balance;
            payment.onClick.Invoke();
            confirm.onClick.Invoke();
            var next = (Terms)Invoke(market, "PendingContract", recruit, date);
            Check(next.StartDate == new DateTime(2017, 7, 1) && next.MonthlySalary != old.MonthlySalary,
                "Accepted renewal schedules the negotiated salary for the next season.");
            Check(settled < league.InitialFunds && settled == league.Balance,
                "Replaying the confirmation must not charge the signing fee again.");
            Check(!confirm.IsInteractable(), "The submitted confirmation must be disabled before end-of-frame cleanup.");
            Check((long)Invoke(league, "SalaryOn", recruit, old.EndDate) == old.MonthlySalary &&
                (long)Invoke(league, "SalaryOn", recruit, next.StartDate) == next.MonthlySalary,
                "Payroll retains the old rate through expiry and adopts the new rate on its effective date.");
            var reopened = Restore(league, date);
            var restoredRecruit = Reserves(reopened).Single();
            var pending = (Terms)Invoke(Read(reopened, "ContractMarket"), "PendingContract", restoredRecruit, date);
            Check(reopened.Balance == settled && pending.StartDate == next.StartDate && pending.MonthlySalary == next.MonthlySalary,
                "The already-paid renewal and its salary survive saving and reopening.");
            ValidateEndorserRenewal(home, beforeRenewal, date, settled, next);
        }

        private static void ValidateEndorserRenewal(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            DateTime day, long expectedBalance, Terms expected)
        {
            var reserve = Reserves(league).Single();
            Invoke(home, "Show", league, day);
            ((Button)Read(Read(home, "businessNav"), "button")).onClick.Invoke();
            Click(home, "Open Business Endorsements");
            Click(home, "Open Business Plan Unlock");
            var unlock = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Unlock Product 1101");
            unlock.Find("Active/Buy/BtnBuy").GetComponent<Button>().onClick.Invoke();
            Click(home, "Confirm Business Plan Unlock");
            Click(home, "Close Business Plan Unlock");
            Click(home, "Business Slot 0");
            Click(home, "Assign Product 1101");
            Click(home, $"Endorser {reserve.Id}");
            var roster = (LegacyTeamInitView)Read(home, "roster");
            var detail = Read(roster, "playerDetail");
            var renew = (Button)Read(detail, "contractRenewalButton");
            Check(renew.isActiveAndEnabled && renew.IsInteractable() &&
                !renew.transform.parent.parent.Find("Cover").gameObject.activeSelf,
                "The reserve can open negotiations from the original player contract.");
            renew.onClick.Invoke();
            Check(Read(Read(home, "contractMarketView"), "member") == reserve, "Retain the reserve's identity.");
            var pay = Control<Dropdown>(home, "Player Clause 1");
            var fee = Control<Dropdown>(home, "Player Clause 4");
            Check(pay.IsInteractable() && fee.IsInteractable(),
                "The endorsement profile opens the original negotiation form directly.");
            pay.value++;
            fee.value++;
            Click(home, "Send Player Terms");
            Click(home, "Confirm Player Terms");
            var transaction = ButtonByName(home, "Confirm Contract Transaction");
            var payment = ButtonByName(home, "Confirm Renewal Payment");
            Click(home, "Confirm Renewal Payment");
            // A successful direct signing has already returned to the original player. Replay queued clicks.
            transaction.onClick.Invoke();
            payment.onClick.Invoke();
            Check(!transaction.gameObject.activeInHierarchy && !payment.gameObject.activeInHierarchy &&
                renew.isActiveAndEnabled && renew.IsInteractable(),
                "Signing returns directly to the endorser and stale confirmations cannot reopen payment.");
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            Check((int)Read(detail, "displayedMemberId") == reserve.Id && league.Balance == expectedBalance &&
                renew.GetComponentInChildren<Text>().text == (english ? "New contract" : "查看新合同") &&
                !((GameObject)Read(detail, "expiringSoon")).activeSelf,
                "The profile must show the reserve's paid renewal, with the same charge as the market.");
            renew.onClick.Invoke();
            Check(!ButtonByName(home, "Confirm Contract Transaction").IsInteractable() &&
                Control<Text>(home, "Renewal Agreement").text.Contains(english ? "New contract" : "新合同"),
                "Reopening the agreement cannot sign again.");
            Check(ButtonByName(home, "Manage Signed Contract").IsInteractable() &&
                  !ButtonByName(home, "Dismiss Contract Market").IsInteractable(),
                "The read-only contract must cover the market until dismissed.");
            Click(home, "Dismiss Player Contract");
            Check(renew.isActiveAndEnabled && renew.IsInteractable() && league.Balance == expectedBalance,
                "Closing the new contract returns to the endorser without charging a second time.");
            ((Button)Read(roster, "back")).onClick.Invoke();
            Check(ButtonByName(home, $"Endorser {reserve.Id}").transform.Find("Bg/select").gameObject.activeInHierarchy &&
                ButtonByName(home, "Assign Product 1101").transform.Find("Active/select").gameObject.activeInHierarchy,
                "Retain both selections even if the player does not meet the plan's follower requirement.");
            Click(home, "Cancel Business Plan");
            var restored = Restore(league, day);
            var player = Reserves(restored).Single();
            var pending = (Terms)Invoke(Read(restored, "ContractMarket"), "PendingContract", player, day);
            Check(restored.Balance == expectedBalance && pending.MonthlySalary == expected.MonthlySalary &&
                pending.StartDate == expected.StartDate && Invoke(Read(restored, "Endorsements"), "ActiveIn", 0) == null &&
                !(bool)Invoke(restored, "NeedsEndorserRenewal", player.Id, player.Contract.EndDate),
                "Cancelling the draft plan keeps the paid renewal across reload without starting a deal.");
        }

        private static void ShowMarket(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day, string tab)
        {
            Invoke(home, "Show", league, day);
            Click(home, "scouting");
            Click(home, "Browse Rival Clubs");
            Click(home, "Open Free Market");
            if (tab != null)
                Click(home, tab);
        }

        private static Button FindRecruit(LegacyOpeningHomeView home, Member recruit) =>
            home.GetComponentsInChildren<Button>().Single(button => button.name == "Contract Candidate" &&
                button.GetComponentInChildren<Text>().text.StartsWith(recruit.Draft.PlayerIdentity.Nickname + " ·", StringComparison.Ordinal));

        private static Member[] Reserves(LegacyOpeningLeague league) => ((IEnumerable)Read(league, "Reserves")).Cast<Member>().ToArray();

        private static LegacyOpeningLeague.LeagueTeam PlayerTeam(LegacyOpeningLeague league) =>
            (LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam");

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day)
        {
            object checkpoint = Invoke(league, "CaptureCheckpoint", day);
            var decoded = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(decoded, "Restore");
            return restored.League;
        }

        private static Button ButtonByName(LegacyOpeningHomeView home, string name) =>
            home.GetComponentsInChildren<Button>().First(button => button.name == name);

        private static T Control<T>(LegacyOpeningHomeView home, string name) where T : Component =>
            home.GetComponentsInChildren<T>().Single(control => control.name == name);

        private static void Click(LegacyOpeningHomeView home, string name)
        {
            var button = ButtonByName(home, name);
            Check(button.IsInteractable(), name + " is interactive.");
            button.onClick.Invoke();
        }

        private static object Read(object target, string name)
        {
            var type = target.GetType();
            return type.GetProperty(name, Members) is { } property ? property.GetValue(target) : type.GetField(name, Members).GetValue(target);
        }

        private static object Invoke(object target, string name, params object[] values) => target.GetType().GetMethods(Members)
            .Single(method => method.Name == name && method.GetParameters().Length == values.Length &&
                method.GetParameters().Select(parameter => parameter.ParameterType).Zip(values,
                    (type, argument) => type.IsInstanceOfType(argument)).All(matches => matches)).Invoke(target, values);

        private static void Check(bool condition, string label)
        {
            if (!condition)
                throw new InvalidOperationException("Original contract market validation failed. " + label);
        }
    }
}
