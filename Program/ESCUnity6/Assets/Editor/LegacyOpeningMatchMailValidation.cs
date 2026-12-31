using System;
using System.Collections;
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
        internal static IEnumerator ValidateMatchMail()
        {
            var league = CreateLeague();
            league.Settings.SetEmailEnabled(Email.MatchPreAnalyze, true);
            league.Settings.SetEmailEnabled(Email.MatchResult, true);
            var matchDay = new DateTime(2017, 2, 3);
            var delivery = matchDay.AddDays(-1);
            InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "AdvanceThrough", new DateTime(2017, 1, 21));
            Require(!RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "Visible", delivery)).Any(),
                "The first friendly must not create a league pre-match letter.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                PlayerPrefs.SetInt(language, 0);
                Button ButtonNamed(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
                var advance = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Internal).GetValue(home);
                void OpenLetter(string name)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
                    ((Button)typeof(LegacyOpeningHomeNav).GetField("button", Internal).GetValue(nav)).onClick.Invoke();
                    var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item => item.name == name);
                    var row = (Button)typeof(LegacyOpeningMailGroup).GetField("row", Internal).GetValue(group);
                    Require(row.gameObject.activeInHierarchy, $"The restored mail row {name} must be visible.");
                    row.onClick.Invoke();
                }

                void Show(DateTime date)
                {
                    InvokeRegionalCup(home, "Show", league, date);
                    home.EnableNativeMobaMatchRunner();
                }
                object Notice(Email type, DateTime day) => RegionalCupItems(
                    InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "Visible", day))
                    .Single(letter => (Email)ReadRegionalCup(letter, "type") == type);

                Show(delivery.AddDays(-1));
                var step = ContinueSummer2019Calendar(home, advance, delivery);
                while (step.MoveNext())
                    yield return step.Current;
                var pre = Notice(Email.MatchPreAnalyze, delivery);
                var fixture = LookupSpring2020Fixture(league, matchDay);
                var opponent = league.Teams.Single(team => team.Id == fixture.Team2Id);
                var paper = home.GetComponentsInChildren<RectTransform>().Single(rect => rect.name == "Content_PreGameAnelyze");
                Require((DateTime)ReadRegionalCup(pre, "Day") == delivery && (bool)ReadRegionalCup(pre, "Pending") &&
                    paper.Find("NextTeam/value").GetComponent<Text>().text == $"下一场比赛 {opponent.Name}" &&
                    Enumerable.Range(0, 5).All(slot => paper.Find("DetailMember/bg").GetChild(slot).Find("head")
                        .GetComponent<Image>().sprite != null) && ButtonNamed("Confirm Match Analysis Mail").IsInteractable() &&
                    !home.TryShowMatchDay(matchDay, _ => false),
                    "The day before the first league round must show the original analysis, actual opponent and five portraits, and pause until confirmation.");

                (league, _) = Reload(league, delivery);
                Show(delivery);
                OpenLetter("Match Analysis Mail Row");
                ButtonNamed("Confirm Match Analysis Mail").onClick.Invoke();
                Require(!(bool)ReadRegionalCup(Notice(Email.MatchPreAnalyze, delivery), "Pending"),
                    "The restored analysis must confirm only its own fixture.");
                step = ContinueSummer2019Calendar(home, advance, matchDay);
                while (step.MoveNext())
                    yield return step.Current;
                fixture = LookupSpring2020Fixture(league, matchDay);
                StartNativeMatch(home, 1729);
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (CareerButton(home, "Btn_Finish") == null && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                ButtonNamed("Btn_Finish").onClick.Invoke();
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var result = league.GetMobaResult(fixture);
                Require(result?.Statistics != null, "The real February match must have saved ten-player statistics.");
                ButtonNamed("Close MOBA Result").onClick.Invoke();
                advance.onClick.Invoke();
                OpenLetter("Match Result Mail Row");
                var letter = Notice(Email.MatchResult, matchDay);
                long beforeSettlement = league.Balance;
                int beforeCredit = MatchMailCredit(league);
                long beforeFans = MatchClubFollowers(league, matchDay);
                var fans = MatchFollowerRows(letter);
                var receipt = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_GameEndResult");
                Require(fans.Length == 5 && receipt.Find("FansChange/title2/Text").GetComponent<Text>().text.Contains("选手粉丝变化") &&
                    receipt.Find("FansChange/Mask2").GetComponentsInChildren<Text>().Length == 10,
                    "The native MOBA result must show all five pending follower changes.");
                Require(receipt.Find("Endurance/Mask0").GetComponentsInChildren<LegacyRosterExperienceBar>().Length == 5 &&
                    receipt.Find("Exp/Mask0").GetComponentsInChildren<LegacyRosterExperienceBar>().Length == 5 &&
                    receipt.Find("SkillItem/Mask0").GetComponentsInChildren<Transform>()
                        .Any(t => t.name.StartsWith("Match Knowledge Gain ", StringComparison.Ordinal)),
                    "Show the five players' actual stamina, match XP and hero knowledge.");
                long revenue = result.WinnerSide == 0 ? 500 : 200;
                Require(MatchMailAmounts(letter) == (revenue, 0L, 1),
                    "The native MOBA result must preserve the level-two receipt before confirmation.");
                string score = result.WinnerSide == 0 ? "1 - 0" : "0 - 1";
                Require((DateTime)ReadRegionalCup(letter, "Day") == matchDay && (bool)ReadRegionalCup(letter, "Pending") &&
                    home.GetComponentsInChildren<Text>().Any(label => label.text == score) &&
                    ButtonNamed("Confirm Match Result Mail").IsInteractable(),
                    "The native final must deliver a separate same-day letter with the true score.");
                ButtonNamed("GameStat").onClick.Invoke();
                Require(home.GetComponentsInChildren<RectTransform>().Any(rect => rect.name == "MOBA Result"),
                    "The original match row statistics action must open the saved native scorecard.");
                ButtonNamed("Close MOBA Result").onClick.Invoke();

                (league, _) = Reload(league, matchDay);
                league.Settings.SetEmailAutoConfirmed(Email.MatchResult, true);
                (league, _) = Reload(league, matchDay);
                Show(matchDay);
                OpenLetter("Match Result Mail Row");
                deadline = Time.realtimeSinceStartupAsDouble + 4;
                while (ButtonNamed("Confirm Match Result Mail").IsInteractable() && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                ButtonNamed("GameVideo").onClick.Invoke();
                deadline = Time.realtimeSinceStartupAsDouble + 20;
                while (!home.GetComponentsInChildren<Scrollbar>().Any(bar => bar.name == "Slider") &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(home.GetComponentsInChildren<Scrollbar>().Any(bar => bar.name == "Slider"),
                    "The original match mail video action must open a saved native replay after reload.");
                ButtonNamed("Btn_Finish").onClick.Invoke();
                ButtonNamed("Close MOBA Result").onClick.Invoke();
                Require(!(bool)ReadRegionalCup(Notice(Email.MatchResult, matchDay), "Pending") &&
                    !(bool)ReadRegionalCup(Notice(Email.MatchPreAnalyze, matchDay), "Pending"),
                    "The original automatic result reply and the earlier manual analysis response must both survive restore.");
                Require(league.Balance == beforeSettlement + revenue && MatchMailCredit(league) == beforeCredit + 1 &&
                    MatchClubFollowers(league, matchDay) == beforeFans + fans.Sum(row => (int)ReadRegionalCup(row, "Quoted")),
                    "The MOBA automatic confirmation must post cash, credit and followers exactly once.");
                InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "RecordResult", LookupSpring2020Fixture(league, matchDay));
                Notice(Email.MatchResult, matchDay);
                LegacyOpeningMobaSeriesValidation.ValidateMatchSettlement();
                ValidateSameDayMatchReceipts();
                Debug.Log("Original match mail passed: day-before analysis, native result, statistics and replay, required replies, deduplication and checkpoint.");
            }
            finally
            {
                if (existed)
                    PlayerPrefs.SetInt(language, previous);
                else
                    PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateSameDayMatchReceipts()
        {
            var league = CreateLeague();
            var registration = new DateTime(2017, 2, 1);
            var day = new DateTime(2017, 2, 9);
            RegisterRegionalCups(league, registration, 5);
            PlayRegionalDays(league, registration, day.AddDays(-1));
            OpenRegionalCupRound(league, day);
            league.Settings.SetEmailEnabled(Email.MatchResult, true);
            var mail = ReadRegionalCup(league, "MatchMail");
            for (int match = 0; match < 2; match++)
            {
                var fixture = league.GetDuePlayerFixture(day, _ => false);
                Require(fixture is { IsCup: true, CompetitionId: 5 }, "Both results must come from separate original cup matches.");
                PlayRegionalGame(league, day, native: false, win: true);
                InvokeRegionalCup(mail, "RecordResult", fixture);
            }

            object[] Letters() => RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "MatchMail"), "Visible", day))
                .Where(letter => (Email)ReadRegionalCup(letter, "type") == Email.MatchResult &&
                    (DateTime)ReadRegionalCup(letter, "Day") == day).OrderBy(letter => (int)ReadRegionalCup(letter, "matchId")).ToArray();
            var letters = Letters();
            Require(letters.Length == 2 && letters.Select(letter => ReadRegionalCup(letter, "matchId")).Distinct().Count() == 2 &&
                letters.All(letter => MatchMailAmounts(letter) == (100L, 0L, 1)),
                "The two same-day cup wins must each prepare a separate default-level receipt.");
            long balance = league.Balance;
            int credit = MatchMailCredit(league);
            Require((bool)InvokeRegionalCup(mail, "TryAcknowledge", letters[1]), "The second receipt can be confirmed first.");
            (league, _) = Reload(league, day);
            letters = Letters();
            mail = ReadRegionalCup(league, "MatchMail");
            Require(letters.Length == 2 && (bool)ReadRegionalCup(letters[0], "Pending") &&
                !(bool)ReadRegionalCup(letters[1], "Pending") && league.Balance == balance + 100 &&
                MatchMailCredit(league) == credit + 1 &&
                (bool)InvokeRegionalCup(mail, "TryAcknowledge", letters[0]) &&
                !(bool)InvokeRegionalCup(mail, "TryAcknowledge", letters[1]),
                "Reload must distinguish the pending and confirmed receipts from the same date.");
            var ledger = InvokeRegionalCup(ReadRegionalCup(league, "FinanceLedger"), "Capture");
            var rows = RegionalCupItems(ReadRegionalCup(ledger, "entries")).Where(row =>
                ReadRegionalCup(row, "kind").ToString() == "MatchRevenue" &&
                (DateTime)ReadRegionalCup(row, "Day") == day).ToArray();
            Require(league.Balance == balance + 200 && MatchMailCredit(league) == credit + 2 &&
                rows.Length == 2 && rows.All(row => (long)ReadRegionalCup(row, "amount") == 100),
                "Each receipt must contribute one ledger entry even when the amounts and dates match.");
            Debug.Log("Same-day MOBA match finance passed: two receipt keys, separate payments and pending state after reload.");
        }
    }
}
