using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningRecruitmentValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static void Run(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Market Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.ConfirmTeam();
            var date = league.OpeningDate;
            long salaryBefore = (long)Read(league, "MonthlyPayroll");
            var starterIds = Starters(league);
            var old = Restore(league, date, oldFormat: true);
            Check(Starters(old).SequenceEqual(starterIds) && Reserves(old).Length == 0, "v1 without a signing journal preserves the original team.");

            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
            try
            {
                home.Show(league);
                ButtonByName(home, "scouting").onClick.Invoke();
                Check(home.GetComponentsInChildren<Button>().Count(button => button.name == "Free Agent") == 5, "home navigation opens the five scouted special players.");
                var model = Read(league, "Recruitment");
                var firstFive = ((IEnumerable)Invoke(model, "Market", date)).Cast<object>().ToArray();
                Check(firstFive.All(candidate => Player(candidate).TemplateId == 2999999 &&
                    Player(candidate).PlayerIdentity.Nation is not ("CHN" or "TPE" or "HKG")), "original special template uses the overseas free-agent divisions.");
                int[] oldCandidates = ((IEnumerable)Invoke(Read(old, "Recruitment"), "Market", date)).Cast<object>()
                    .Select(item => (int)Read(item, "Sequence")).ToArray();
                Check(oldCandidates.SequenceEqual(Enumerable.Range(0, 5)), "old saves deterministically open the same market.");

                Click(home, "Free Agent");
                Click(home, "Free Agent Squad Options");
                Click(home, "Next Clause 3");
                var feeText = home.GetComponentsInChildren<Text>().Single(label => label.name == "Contract Value 3").text;
                long fee = long.Parse(feeText.TrimStart('$'), NumberStyles.Number, CultureInfo.InvariantCulture);
                var signButton = ButtonByName(home, "Confirm Free Agent Signing");
                Check(fee > 0 && !signButton.IsInteractable(), "original paid signing fee requires an accepted offer.");
                Click(home, "Submit Free Agent Offer");
                Check(signButton.IsInteractable(), "special free player accepts the original offer.");
                signButton.onClick.Invoke();
                signButton.onClick.Invoke();
                Check(league.Balance == league.InitialFunds && !Reserves(league).Any() && !signButton.IsInteractable(),
                    "Opening payment twice must leave the player and the signing fee untouched.");
                var pay = ButtonByName(home, "Confirm Free Signing Payment");
                pay.onClick.Invoke();
                pay.onClick.Invoke();
                var recruit = Reserves(league).Single();
                Check(league.Balance == league.InitialFunds - fee && Starters(league).SequenceEqual(starterIds), "confirmation debits once and leaves the five starting slots unchanged.");
                Check(recruit.Contract.StartDate == date && recruit.Contract.Seasons == 1 &&
                    recruit.Contract.MonthlySalary > 0 && (long)Read(league, "MonthlyPayroll") == salaryBefore + recruit.Contract.MonthlySalary,
                    "new contract starts now and contributes to the monthly wage bill.");
                var choice = Choice(model, 0, 0, 0, 1);
                Check(!(bool)Invoke(model, "TrySign", firstFive[0], date, choice), "a stale confirmation cannot sign or debit the same candidate again.");

                Click(home, "Start Reserve");
                Check(Starters(league).Contains(recruit.Id) && !Reserves(league).Any(member => member.Id == recruit.Id),
                    "a signed player enters the actual starting lineup.");
                var restored = Restore(league, date);
                Check(restored.Balance == league.Balance && Starters(restored).SequenceEqual(Starters(league)) &&
                    Reserves(restored).Single().Id == Reserves(league).Single().Id, "save/load preserves promoted lineup, reserve and exact balance.");
                Check(((IEnumerable)Invoke(Read(restored, "Recruitment"), "Market", date)).Cast<object>().Count() == 4,
                    "save/load excludes the signed candidate.");
                var fixture = restored.GetNextPlayerFixture(date, _ => false);
                var draft = restored.CreateDueMobaDraft(fixture.Date, _ => false);
                draft.PassRemainingTurns();
                var draftRandom = new System.Random(1729);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(draftRandom);
                Check(draft.CreateMatchInput(1729).Player.Starters.Any(player => player.MemberId == recruit.Id),
                    "the production BO1 input contains the promoted recruit after restart.");

                while (Reserves(league).Length < 5)
                {
                    var candidate = ((IEnumerable)Invoke(model, "Market", date)).Cast<object>().First();
                    Check((bool)Invoke(model, "TrySign", candidate, date, Choice(model, 0, 0, 0, 0)), "free signing option adds a roster member without a transfer fee.");
                }
                Check(league.Balance == league.InitialFunds - fee && Reserves(league).Length == 5, "free signings fill the original maximum ten-player roster without extra charges.");
                DateTime next = date.AddDays(1);
                var replacement = ((IEnumerable)Invoke(model, "Market", next)).Cast<object>().ToArray();
                Check(replacement.Length == 5 && !(bool)Invoke(model, "TrySign", replacement[0], next, choice),
                    "the next day replenishes special players but blocks signings into a full roster.");
                Invoke(home, "Show", league, next);
                Click(home, "scouting");
                Click(home, "Free Agent");
                Click(home, "Free Agent Squad Options");
                var submit = ButtonByName(home, "Submit Free Agent Offer");
                Check(!submit.IsInteractable() && submit.GetComponentInChildren<Text>().text.Contains("10") &&
                    !ButtonByName(home, "Confirm Free Agent Signing").IsInteractable(),
                    "The offer action identifies the ten-player limit even when another message is visible.");
                Click(home, "Review Market Reserve 4");
                Check((LegacyOpeningLeague.LeagueMember)Read(Read(home, "contractMarketView"), "member") == Reserves(league)[4],
                    "A full squad can still inspect the fifth reserve.");
                Click(home, "Close Contract Market");
                Check(!submit.IsInteractable() && league.Balance == league.InitialFunds - fee && Reserves(league).Length == 5,
                    "Contract inspection cannot release a slot or charge a fee.");
                Click(home, "Close Free Market");
                var end = new DateTime(2017, 1, 31);
                var payroll = Read(league, "Payroll");
                Invoke(payroll, "ProcessDay", end);
                Invoke(home, "Show", league, end);
                Invoke(home, "OpenEmail");
                // Signings add other letters. The inbox opens the latest one, not necessarily the payroll.
                var wageMail = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                    .Single(group => group.name == "Monthly Payroll Mail");
                Invoke(wageMail, "Open");
                var payrollItems = home.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Content_Finance 100").Find("Items");
                string[] Wages() => payrollItems.Cast<Transform>().Where(row => row.gameObject.activeSelf && row.name != "Payroll Total")
                    .Select(row => row.Find("value").GetComponent<Text>()).Select(label =>
                    {
                        Check(label.preferredHeight <= label.rectTransform.rect.height, "Wage must fit the original transaction row.");
                        return label.text;
                    }).ToArray();
                Canvas.ForceUpdateCanvases();
                string[] wages = Wages();
                var payrollScroll = payrollItems.GetComponentInParent<ScrollRect>();
                Check(wages.Length == 12 && payrollScroll.verticalNormalizedPosition > .99f,
                    "The original payroll list starts at the first of twelve wages.");
                Click(home, "Next Payroll Page");
                Canvas.ForceUpdateCanvases();
                var statement = ((IEnumerable)Invoke(payroll, "VisibleStatements", end)).Cast<object>().Single();
                var lines = ((IEnumerable)Read(statement, "Salaries")).Cast<object>().ToArray();
                var format = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true)
                    .GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic);
                Check(lines.Length == 12 && payrollScroll.verticalNormalizedPosition < .01f && Wages().SequenceEqual(lines.Select(line =>
                        (string)format.Invoke(null, new object[] { -(long)Read(line, "salary"), false }))),
                    "The continuous list keeps wages in statement order for all ten players and two staff.");
                Click(home, "Previous Payroll Page");
                Check(payrollScroll.verticalNormalizedPosition > .99f && wages.SequenceEqual(Wages()),
                    "Returning to the top preserves all twelve wages.");
                Click(home, "Confirm Payroll");
                var paid = Restore(league, end);
                Check(paid.Balance == league.InitialFunds - fee - (long)Read(league, "MonthlyPayroll") &&
                    Reserves(paid).Length == 5 && Starters(paid).SequenceEqual(Starters(league)),
                    "restart preserves the full lineup and charges each actual expense once.");
                var poor = old;
                var financeKind = Read(poor, "FinanceLedger").GetType().GetNestedType("Kind", BindingFlags.NonPublic);
                Invoke(poor, "PostCash", date, Enum.Parse(financeKind, "Payroll"), -(poor.InitialFunds + 1), "Balance fixture");
                var poorMarket = Read(poor, "Recruitment");
                var free = ((IEnumerable)Invoke(poorMarket, "Market", date)).Cast<object>().First();
                Check(!(bool)Invoke(poorMarket, "TrySign", free, date, Choice(poorMarket, 0, 0, 0, 2)) &&
                    (bool)Invoke(poorMarket, "TrySign", free, date, Choice(poorMarket, 0, 0, 0, 0)) &&
                    poor.Balance == -1, "unaffordable signing fee is blocked, but a zero-cost agreement works in deficit.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            Debug.Log("Original MOBA special free-agent recruitment, reserve promotion, checkpoints and payroll validated.");
        }

        internal static void VerifyEditedRoster(LegacyOpeningConfig.Game game)
        {
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Roster", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.ConfirmTeam();
            var day = league.OpeningDate;
            var market = Read(league, "Recruitment");
            for (int slot = 0; slot < 5; slot++)
            {
                var candidate = ((IEnumerable)Invoke(market, "Market", day)).Cast<object>().First();
                Check((bool)Invoke(market, "TrySign", candidate, day, Choice(market, 0, 0, 0, 0)),
                    "Recruit a reserve for the identity check.");
            }
            var funds = league.Balance;
            var roster = ((IEnumerable)Read(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
            var edits = roster.Select(member =>
            {
                var person = member.Draft.PlayerIdentity;
                return new LegacyOpeningLeague.PlayerEdit(person.Nickname, person.FirstName, person.LastName,
                    person.Nation, person.CustomFigure);
            }).ToArray();
            Check(roster.Length == 10, "Five starters and five reserves fit the original editor.");
            edits[0] = new LegacyOpeningLeague.PlayerEdit("Bench721", "Lee", "Kai", "CHN", "3.png");
            edits[9] = new LegacyOpeningLeague.PlayerEdit("Lead721", "Lin", "Ye", "USA", "23.png");
            var apply = league.GetType().GetMethod("ApplyCurrentPlayerEdits", Members);
            object[] arguments = { roster, edits, -1, null, null };
            Check((LegacyOpeningLeague.PlayerEditRejection)apply.Invoke(league, arguments) ==
                    LegacyOpeningLeague.PlayerEditRejection.None &&
                (bool)Invoke(league, "TryStartReserve", Reserves(league).Last(), 0),
                "Promote the edited reserve after the two-player edit.");
            var loaded = Restore(league, day);
            var current = ((IEnumerable)Read(loaded, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
            Check(current[0].Id == roster[9].Id && current[9].Id == roster[0].Id && loaded.Balance == funds &&
                current[0].Draft.PlayerIdentity.Nickname == "Lead721" && current[0].Draft.PlayerIdentity.CustomFigure == "23.png" &&
                current[0].Draft.PlayerIdentity.Nation == "USA" && current[9].Draft.PlayerIdentity.Nickname == "Bench721" &&
                current[9].Draft.PlayerIdentity.Name == "Kai Lee" && current[9].Draft.PlayerIdentity.CustomFigure == "3.png" &&
                current[0].Draft.Abilities.SequenceEqual(roster[9].Draft.Abilities) &&
                current[0].Contract.MonthlySalary == roster[9].Contract.MonthlySalary,
                "Names and portraits must follow player IDs, leaving salary, skill and balance intact.");
            Debug.Log($"Edited {game} roster validated: ten players, reserve promotion and checkpoint.");
        }

        private static object Choice(object market, params object[] values) =>
            Activator.CreateInstance(market.GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                BindingFlags.Instance | BindingFlags.NonPublic, null, values, CultureInfo.InvariantCulture);

        private static LegacyStarterRoster.Starter Player(object candidate) => (LegacyStarterRoster.Starter)Read(candidate, "Player");

        private static int[] Starters(LegacyOpeningLeague league) =>
            ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).Members.Select(member => member.Id).ToArray();

        private static LegacyOpeningLeague.LeagueMember[] Reserves(LegacyOpeningLeague league) =>
            ((IEnumerable)Read(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day, bool oldFormat = false)
        {
            object checkpoint = Invoke(league, "CaptureCheckpoint", day);
            string json = JsonUtility.ToJson(checkpoint);
            if (oldFormat)
            {
                json = json.Replace(",\"recruitment\":[]", "").Replace(",\"recruitment\":null", "");
                Check(!json.Contains("\"recruitment\""), "old fixture omits the new optional field.");
            }
            var decoded = JsonUtility.FromJson(json, checkpoint.GetType());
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
                throw new InvalidOperationException("Free-agent validation failed. " + label);
        }
    }
}
