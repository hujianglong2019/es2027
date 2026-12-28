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
        internal static IEnumerator ValidateLeagueRoundMail()
        {
            var league = CreateLeague();
            league.Settings.SetEmailEnabled(Email.FinanceMonthReport, false);
            league.Settings.SetEmailEnabled(Email.CupRegister, false);
            DateTime kickoff = league.RegularFixtures[0].Date.Date;
            DateTime delivery = kickoff.AddDays(1);
            league.AdvanceAiMatchesThrough(kickoff);
            InvokeRegionalCup(league, "AdvanceLeagueResultMail", kickoff);
            Require(!ReadRounds(league, kickoff).Any(), "Round mail must wait until the day after kickoff.");
            InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery);
            Require(!ReadRounds(league, delivery).Any(), "An unfinished player match must not appear as a settled result.");
            PlayRegionalGame(league, kickoff, native: true, win: true);

            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int previousLanguage = PlayerPrefs.GetInt(languageKey);
            var canvas = new GameObject("Round Mail Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
            try
            {
                InvokeRegionalCup(home, "Show", league, kickoff);
                var advance = (Button)ReadRegionalCup(home, "continueButton");
                Require(advance.IsInteractable(), "The completed regular fixture must allow the real Home calendar to continue.");
                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 12;
                while ((DateTime)ReadRegionalCup(home, "CurrentDate") < delivery && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var round = ReadRounds(league, delivery).Single();
                Require((DateTime)ReadRegionalCup(round, "Day") == delivery &&
                    !(bool)ReadRegionalCup(round, "IsRead") &&
                    !(bool)ReadRegionalCup(league, "MandatoryClubMailPending"),
                    "The next calendar day must deliver one unread, optional round mail.");
                Require(RegionalCupItems(ReadRegionalCup(round, "Standings")).Count() == 12 &&
                    RegionalCupItems(ReadRegionalCup(round, "Scores")).Count() == 6,
                    "The notification must capture the whole league table and all regular fixtures.");
                home.gameObject.SetActive(false);

                (league, _) = Reload(league, delivery);
                var restored = ReadRounds(league, delivery).Single();
                Require(!(bool)ReadRegionalCup(restored, "IsRead"),
                    "The v1 checkpoint must preserve unread mail alongside the settled match data.");
                long funds = league.Balance;
                PlayerPrefs.SetInt(languageKey, 0);
                var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
                mailbox.Show(league, delivery);
                yield return null;

                var body = mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Content_ThisRoundResult");
                var ranks = body.Find("TeamRank").Cast<Transform>().Where(item => item.gameObject.activeSelf && item.name == "RankItem").ToArray();
                var matches = body.Find("Matchs").Cast<Transform>().Where(item => item.gameObject.activeSelf && item.name == "MatchItem").ToArray();
                Require(((Text)ReadRegionalCup(mailbox, "sharedSubject")).text == "\u672c\u8f6e\u6bd4\u8d5b\u7ed3\u679c" &&
                    ranks.Length == 12 && matches.Length == 6 &&
                    body.Find("league/leagueIcon").GetComponent<Image>().sprite.name ==
                    ((Image)ReadRegionalCup(mailbox, "senderPortrait")).sprite.name &&
                    body.rect.height > ((RectTransform)body.parent).rect.height &&
                    ranks.All(item => item.Find("clubicon/logo").GetComponent<Image>().sprite != null),
                    "Original paper must show the correct sender, rendered club badges, full ranks and a scrollable match list.");
                var player = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(league, "GetScheduledPlayerFixture", kickoff);
                string playerName = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(league, "PlayerTeam")).Name;
                var row = matches.Single(item => item.Find("Text").GetComponent<Text>().text == playerName);
                var (blue, red) = ((int Blue, int Red))InvokeRegionalCup(league, "GetMobaSeriesScore", player);
                Require(row.Find("Text (1)").GetComponent<Text>().text == $"{blue} : {red}" &&
                    (bool)ReadRegionalCup(restored, "IsRead") && league.Balance == funds,
                    "The mailbox must show the real player score and mark the optional mail read without moving funds.");
                PlayerPrefs.SetInt(languageKey, 1);
                mailbox.Show(league, delivery);
                InvokeRegionalCup(mailbox, "OpenLeagueResultMail", restored);
                yield return null;
                body = mailbox.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Content_ThisRoundResult");
                Require(((Text)ReadRegionalCup(mailbox, "sharedSubject")).text == "Round results" &&
                    body.Find("Text").GetComponent<Text>().text.StartsWith("Round 1 was fiercely contested.") &&
                    body.Find("Matchs").Cast<Transform>().Any(item => item.gameObject.activeSelf && item.name == "MatchItem" &&
                        item.Find("Text").GetComponent<Text>().text == playerName &&
                        item.Find("Text (1)").GetComponent<Text>().text == $"{blue} : {red}") && league.Balance == funds,
                    "A translated round report must keep the archived pairing and score.");
                (league, _) = Reload(league, delivery);
                InvokeRegionalCup(league, "AdvanceLeagueResultMail", delivery);
                Require((bool)ReadRegionalCup(ReadRounds(league, delivery).Single(), "IsRead"),
                    "The same calendar day must preserve the read marker and must not issue a second round report.");

                var oldArchive = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Internal)
                    .Invoke(league, new object[] { delivery });
                oldArchive.GetType().GetField("leagueResultMail").SetValue(oldArchive, null);
                var serialized = JsonUtility.FromJson(JsonUtility.ToJson(oldArchive), oldArchive.GetType());
                var (oldLeague, _) = ((LegacyOpeningLeague, DateTime))oldArchive.GetType().GetMethod("Restore", Internal).Invoke(serialized, null);
                Require(!ReadRounds(oldLeague, delivery).Any(), "A v1 checkpoint without a round journal must load without backfilling old mail.");
                Debug.Log("Original league round mail Play Mode passed: actual calendar, authentic round scores and rank ancestry, original scrollable competition paper, and v1 replay.");
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(languageKey, previousLanguage);
                else PlayerPrefs.DeleteKey(languageKey);
                Object.Destroy(canvas);
            }
        }

        private static object[] ReadRounds(LegacyOpeningLeague league, DateTime day) =>
            RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(league, "LeagueResultMail"), "Visible", day)).ToArray();
    }
}
