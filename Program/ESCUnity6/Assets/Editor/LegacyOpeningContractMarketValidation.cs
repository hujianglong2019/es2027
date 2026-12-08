using System;
using System.Collections;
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

        private static LegacyOpeningLeague CreateClub(LegacyOpeningConfig config, LegacyOpeningLeague.ClubIdentity club, int seed)
        {
            var league = new LegacyOpeningLeague(config, club, gameSeed: seed, unitySeed: 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.ConfirmTeam();
            return league;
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
            var confirmation = ButtonByName(home, "Confirm Contract Transaction");
            Check(!confirmation.IsInteractable() && !(bool)Invoke(model, "TryBuy", quote, day),
                "A zero-point opening cannot buy a listed player.");
            Invoke(league, "EarnCupPoints", points);
            Check(!(bool)Invoke(model, "TryBuy", quote, new DateTime(2017, 1, 31)), "Points never bypass the window.");
            ShowMarket(home, league, day, "Open Listed Transfers");
            Click(home, "Contract Candidate");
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

        private static void ValidateRenewal(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            ShowMarket(home, league, league.OpeningDate, null);
            Click(home, "Submit Free Agent Offer");
            Click(home, "Confirm Free Agent Signing");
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
            Click(home, "Next Renewal Clause 1");
            Click(home, "Next Renewal Clause 4");
            Click(home, "Submit Renewal Offer");
            var confirm = ButtonByName(home, "Confirm Contract Transaction");
            Click(home, "Confirm Contract Transaction");
            long settled = league.Balance;
            confirm.onClick.Invoke();
            var next = (Terms)Invoke(market, "PendingContract", recruit, date);
            Check(next.StartDate == new DateTime(2017, 7, 1) && next.MonthlySalary != old.MonthlySalary &&
                settled < league.InitialFunds && settled == league.Balance && !confirm.IsInteractable(),
                "Accepted renewal charges the signing fee once and schedules the authentic next-season date.");
            Check((long)Invoke(league, "SalaryOn", recruit, old.EndDate) == old.MonthlySalary &&
                (long)Invoke(league, "SalaryOn", recruit, next.StartDate) == next.MonthlySalary,
                "Payroll retains the old rate through expiry and adopts the new rate on its effective date.");
            var reopened = Restore(league, date);
            var restoredRecruit = Reserves(reopened).Single();
            var pending = (Terms)Invoke(Read(reopened, "ContractMarket"), "PendingContract", restoredRecruit, date);
            Check(reopened.Balance == settled && pending.StartDate == next.StartDate && pending.MonthlySalary == next.MonthlySalary,
                "The already-paid renewal and its salary survive saving and reopening.");
        }

        private static void ShowMarket(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day, string tab)
        {
            Invoke(home, "Show", league, day);
            Click(home, "scouting");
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
