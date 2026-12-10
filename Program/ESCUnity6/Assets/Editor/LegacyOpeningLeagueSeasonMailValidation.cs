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
            var canvas = new GameObject("Season Mail Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            try
            {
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
                body.Find("DetailMember/Open Season Mail Standings").GetComponent<Button>().onClick.Invoke();
                var table = body.Find("Season Mail Standings");
                Require(table.gameObject.activeInHierarchy && table.Cast<Transform>().Count(item =>
                    item.name == "RankItem" && item.gameObject.activeInHierarchy) == 12,
                    "The original competition detail control must open the saved final standings.");
                (league, _) = Reload(league, delivery);
                InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery);
                Require((bool)SeasonField(ReadRegionalCup(ReadSeasonMail(league, delivery).Single(), "Data"), "read") &&
                    league.Balance == funds, "Reload must preserve one read summary and the same budget.");

                var legacy = CreateLeague();
                SettleControlledRegularSeason(legacy, runnerUp: false);
                InvokeRegionalCup(legacy, "AdvancePromotionThrough", end);
                InvokeRegionalCup(legacy, "AdvanceLeagueResultMail", delivery);
                mailbox.Show(legacy, delivery);
                yield return null;
                body = mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Content_ThisSeasonResult");
                Require(!body.Find("bestof5/bg/0").gameObject.activeInHierarchy &&
                    !body.Find("DetailMember/seasonReport").GetComponent<Text>().text.Contains("MVP") &&
                    body.Find("Promoted/bg/Team1").gameObject.activeInHierarchy,
                    "Archives without player KDA must still show valid promotion without inventing individual winners.");
                Debug.Log("Original league season mail Play Mode passed: 22 native BO1s and 110 AI series, exact delivery, original season template and standings, read replay, and missing-KDA compatibility.");
            }
            finally
            {
                Object.Destroy(canvas);
            }
        }

        private static object[] ReadSeasonMail(LegacyOpeningLeague league, DateTime day) =>
            RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueResultMail"), "VisibleSeasons", day));

        private static object SeasonField(object target, string name) => target.GetType().GetField(name).GetValue(target);
    }
}
