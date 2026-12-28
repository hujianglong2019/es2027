using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningTransferHistoryValidation
    {
        [MenuItem("Tools/ESports Club/Validate Seasonal Transfer History")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateTransferHistory();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateTransferHistory()
        {
            var league = CreateLeague();
            DateTime opening = league.OpeningDate;
            var recruitment = RetireProperty(league, "Recruitment");
            var market = RetireProperty(league, "ContractMarket");
            var agent = HistoryItems(InvokeRetirement(recruitment, "Market", opening)).First();
            var choiceType = recruitment.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 0, 0, 0, 1 }, null);
            long before = league.Balance;
            Require((bool)InvokeRetirement(recruitment, "TrySign", agent, opening, choice), "A real free agent must accept the paid signing.");
            long fee = before - league.Balance;
            Require(fee > 0, "The accepted offer must include its real signing fee.");
            var signed = HistoryItems(RetireProperty(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single();

            var listing = HistoryItems(InvokeRetirement(market, "Listings", opening)).First();
            var seller = (LegacyOpeningLeague.LeagueTeam)HistoryField(listing, "Seller");
            var listed = (LegacyOpeningLeague.LeagueMember)HistoryField(listing, "Player");
            long price = (long)HistoryField(listing, "Cash");
            InvokeRetirement(league, "EarnCupPoints", (int)InvokeRetirement(market, "CupPointsFor", listing, opening));
            Require(price > 0 && (bool)InvokeRetirement(market, "TryBuy", listing, opening), "A real listed purchase must succeed once its quote can be paid.");

            SettleControlledRegularSeason(league, runnerUp: false);
            DateTime window = league.NextSeasonStartDate;
            league.AdvanceAiMatchesThrough(window);
            InvokeRetirement(league, "ProcessContractDepartures", signed.Contract.EndDate);
            var starters = RetirementLineup(league);
            for (int index = 0; index < 4; index++)
                Require(PostSale(league, starters[index], window, 0), "An eligible starter can be listed in the original window.");
            DateTime checkpoint = window.AddDays(30);
            for (DateTime day = window.AddDays(1); day <= checkpoint; day = day.AddDays(1))
                InvokeRetirement(league, "AdvanceOutgoingSales", day);

            object[] sales = HistoryItems(InvokeRetirement(league, "CaptureOutgoingSales"))
                .Where(item => (bool)RetireProperty(item, "Sold")).ToArray();
            Require(sales.Length > 0, "The fixed market seed realizes at least one sale.");
            long revenue = sales.Sum(item => (long)HistoryField(item, "price"));

            ValidateTransferHistoryModel(league, checkpoint, opening, signed.Id, listed.Id, seller.Id, price, fee, sales.Length, revenue);
            long balance = league.Balance;
            (league, _) = Reload(league, checkpoint);
            Require(league.Balance == balance, "Loading old-format cash and transfer journals must not charge or credit again.");
            ValidateTransferHistoryModel(league, checkpoint, opening, signed.Id, listed.Id, seller.Id, price, fee, sales.Length, revenue);
            ValidateTransferHistoryUi(league, checkpoint, listed.Draft.PlayerIdentity.Nickname, seller.Name, sales.Length);
            Debug.Log("Seasonal transfer history validation passed for original tables, profile links, sale receipts and legacy saves.");
        }

        private static void ValidateTransferHistoryModel(LegacyOpeningLeague league, DateTime day, DateTime opening,
            int signedId, int listedId, int sellerId, long price, long fee, int sales, long revenue)
        {
            var seasons = HistoryItems(InvokeRetirement(league, "GetTransferHistorySeasons", day)).ToArray();
            Require(seasons.Length == 2 &&
                (DateTime)HistoryField(seasons[0], "From") == opening &&
                (DateTime)HistoryField(seasons[1], "From") == league.NextSeasonStartDate,
                "The original selector must retain distinct spring and summer periods with their true boundaries.");
            var spring = InvokeRetirement(league, "GetTransferHistory", seasons[0]);
            var incoming = HistoryItems(HistoryField(spring, "Incoming")).ToArray();
            var signed = incoming.Single(item => ((LegacyOpeningLeague.LeagueMember)HistoryField(item, "Member")).Id == signedId);
            var listed = incoming.Single(item => ((LegacyOpeningLeague.LeagueMember)HistoryField(item, "Member")).Id == listedId);
            var departure = HistoryItems(HistoryField(spring, "Outgoing")).Single();
            Require(incoming.Length == 2 &&
                HistoryField(signed, "OtherClub") == null && (long)HistoryField(signed, "Cash") == fee &&
                ((LegacyOpeningLeague.LeagueTeam)HistoryField(listed, "OtherClub")).Id == sellerId &&
                (long)HistoryField(listed, "Cash") == price &&
                (long)RetireProperty(spring, "Expense") == fee + price &&
                ((LegacyOpeningLeague.LeagueMember)HistoryField(departure, "Member")).Id == signedId &&
                HistoryField(departure, "OtherClub") == null && (long)HistoryField(departure, "Cash") == 0,
                "Paid signing, carried contract and expired departure must retain their actual player, source and fee.");
            var summer = InvokeRetirement(league, "GetTransferHistory", seasons[1]);
            Require(!HistoryItems(HistoryField(summer, "Incoming")).Any() &&
                HistoryItems(HistoryField(summer, "Outgoing")).Count() == sales && (long)RetireProperty(summer, "Income") == revenue,
                "The next season must include only its completed summer sales and sum the real deal prices.");
        }

        private static void ValidateTransferHistoryUi(LegacyOpeningLeague league, DateTime date, string nickname, string sellingClub, int sales)
        {
            var canvas = new GameObject("Transfer History QA", typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int previousLanguage = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 0);
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                typeof(LegacyOpeningHomeView).GetField("league", Internal).SetValue(home, league);
                typeof(LegacyOpeningHomeView).GetField("currentDate", Internal).SetValue(home, date);
                InvokeRetirement(home, "OpenRecruitment");
                SaleButton(home, "Open Transfer History").onClick.Invoke();
                var history = home.GetComponentsInChildren<Dropdown>().Single(button => button.name == "Transfer History Season");
                Text Heading() => home.GetComponentsInChildren<Text>().Single(label => label.name == "Transfer History Heading");
                Require(Heading().text == "转会历史", "Transfer history must open with the Chinese heading.");
                SaleButton(home, "Close Transfer History").onClick.Invoke();
                PlayerPrefs.SetInt(language, 1);
                SaleButton(home, "Open Transfer History").onClick.Invoke();
                Require(Heading().text == "Transfer history" &&
                    home.GetComponentsInChildren<Text>().Any(label => label.text == "Free agent"),
                    "Reopening history in English must refresh the heading and the free signing.");
                var incoming = home.GetComponentsInChildren<RectTransform>().Where(row => row.name == "Incoming Transfer History Row").ToArray();
                var player = incoming.Single(row => row.Find("player").GetComponent<Text>().text == nickname);
                Require(history.options.Count == 2 && incoming.Length == 2 &&
                    player.Find("clubicon/club").GetComponent<Text>().text == sellingClub,
                    "The original prefab must populate both real spring purchases and show the selling club badge name.");

                player.Find("player").GetComponent<Button>().onClick.Invoke();
                var profile = home.GetComponentsInChildren<LegacyTeamInitView>().Single(view => view.name == "Transfer History Player Profile");
                Require(profile.gameObject.activeInHierarchy && !history.gameObject.activeInHierarchy,
                    $"The nickname must open the dossier and hide history: dossier {profile.gameObject.activeSelf}/{profile.gameObject.activeInHierarchy}, " +
                    $"filter {history.gameObject.activeSelf}/{history.gameObject.activeInHierarchy}, panel " +
                    $"{history.transform.parent.parent.gameObject.activeSelf}/{history.transform.parent.parent.gameObject.activeInHierarchy}.");
                if (!Application.isPlaying)
                    InvokeRetirement(profile, "Awake");
                Require(profile.GetComponentsInChildren<Text>(true).Any(text => text.text.Contains("per month") &&
                    text.text.Contains("Expires")), "An English history profile must show the contract in English.");
                SaleButton(profile, "ButtonBack").onClick.Invoke();
                Require(history.gameObject.activeInHierarchy && history.value == 0,
                    "The dossier back button must preserve the selected transfer season.");

                history.value = 1;
                var outgoing = home.GetComponentsInChildren<RectTransform>().Where(row => row.name == "Outgoing Transfer History Row").ToArray();
                Require(outgoing.Length == sales && !home.GetComponentsInChildren<RectTransform>().Any(row => row.name == "Incoming Transfer History Row"),
                    "Changing the dropdown must replace spring rows with only the real summer sales.");
                SaleButton(home, "Close Transfer History").onClick.Invoke();
                Require(!history.gameObject.activeInHierarchy && SaleButton(home, "Open Transfer History").gameObject.activeInHierarchy,
                    "Closing the history must return to the free market.");
                PlayerPrefs.SetInt(language, 0);
                SaleButton(home, "Open Transfer History").onClick.Invoke();
                Require(Heading().text == "转会历史" && home.GetComponentsInChildren<Text>().Any(label => label.text == "自由选手"),
                    "Returning to Chinese must rebuild the original signing labels.");
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(language, previousLanguage);
                else
                    PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas);
            }
        }

        private static object HistoryField(object item, string field) =>
            item.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(item);

        private static System.Collections.Generic.IEnumerable<object> HistoryItems(object items) => ((IEnumerable)items).Cast<object>();
    }
}
