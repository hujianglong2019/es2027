using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Listing = ESportsClub.Club.LegacyOpeningContractMarket.Listing;
using FilterKind = ESportsClub.Club.LegacyOpeningContractMarket.FilterKind;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using MarketProfile = ESportsClub.Club.LegacyOpeningFreeMarketView;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private readonly RectTransform marketBody;
        private RectTransform originalMarket, results, rules, openMarketMenu;
        private bool includeUnlisted;
        private Button marketPrevious, marketNext, allMembers, listedMembers, favouriteMembers;
        private Text marketCount, marketPage, marketEmpty;
        private readonly List<(Text Label, ListingOrder Kind, RectTransform Arrow)> columns = new();
        private readonly List<(Text Title, Func<string> Caption)> marketCaptions = new();

        private bool HasMarketList => !renewing && squadRequester == null && scoutedListing == null && !outsideMarket;
        private bool InMarketList => HasMarketList && member == null && purchasedPlayer == null;

        private static Button Connect(Transform target, string name, Action click)
        {
            var button = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            if (button.targetGraphic == null)
                button.targetGraphic = target.GetComponent<Graphic>();
            button.name = name;
            button.onClick.AddListener(() => click());
            return button;
        }

        private static void SizeText(Text caption, int minimum = 11)
        {
            caption.resizeTextMaxSize = Math.Max(minimum, caption.fontSize);
            caption.resizeTextMinSize = minimum;
            caption.resizeTextForBestFit = true;
            caption.horizontalOverflow = HorizontalWrapMode.Wrap;
            caption.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void BuildPlayerMarket()
        {
            originalMarket = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/player_market", panel, "Original Transfer Player Market", font).transform;
            var team = originalMarket.Find("TeamMember");
            var bar = team.Find("FilterResult");
            var view = team.Find("Scroll View").GetComponent<ScrollRect>();
            results = view.content;
            results.pivot = new Vector2(.5f, 1);
            view.horizontal = false;
            view.vertical = true;
            view.movementType = ScrollRect.MovementType.Clamped;
            marketEmpty = team.Find("Text").GetComponent<Text>();
            marketEmpty.name = "Contract Details";
            marketCount = bar.Find("FindResult").GetComponent<Text>();
            marketCount.name = "Listed Transfer Filter Result";
            marketCount.rectTransform.sizeDelta = new Vector2(252, 30);
            marketCount.rectTransform.anchoredPosition = new Vector2(85, 1);
            SizeText(marketCount);
            void Caption(Transform title, string zh, string en)
            {
                var label = title.GetComponent<Text>();
                SizeText(label);
                marketCaptions.Add((label, () => Localize(zh, en)));
            }

            Button Tab(string path, string name, string zh, string en, Action choose)
            {
                var tab = bar.Find(path);
                tab.GetComponent<Toggle>().enabled = false;
                tab.Find("Label").GetComponent<Text>().raycastTarget = false;
                var bg = tab.Find("Background").GetComponent<Image>();
                bg.raycastTarget = true;
                Caption(tab.Find("Label"), zh, en);
                var button = Connect(bg.transform, name, choose);
                button.targetGraphic = bg;
                return button;
            }

            listedMembers = Tab("transfer", "Only Listed Players", "转会中心", "Listed players",
                () => ShowOffers(false, false));
            allMembers = Tab("all", "All Transfer Players", "所有在约选手", "All contracted players",
                () => ShowOffers(false, false, true));
            favouriteMembers = Tab("favourites", "Toggle Followed Listings", "收藏选手", "Favourites",
                () => ShowOffers(directOffers, !followedOnly, includeUnlisted));

            marketPrevious = Button("Previous Contract Page", bar, "‹", () => ChangePage(-1), .734f, .15f, .787f, .85f);
            marketNext = Button("Next Contract Page", bar, "›", () => ChangePage(1), .914f, .15f, .967f, .85f);
            marketPage = Label("Transfer List Page", bar, "", 17, .79f, .1f, .91f, .9f, TextAnchor.MiddleCenter);
            var heading = team.Find("title");
            void Sort(string path, ListingOrder field, string zh, string en)
            {
                var target = heading.Find(path);
                var label = target.GetComponent<Text>();
                label.raycastTarget = true;
                Caption(target, zh, en);
                var arrow = (RectTransform)target.Find("Image");
                arrow.name = "Direction";
                columns.Add((label, field, arrow));
                Connect(target, "Sort Listings " + field, () => SortOffers(field));
            }
            Sort("follow", ListingOrder.Follow, "关注", "Follow");
            Sort("potential", ListingOrder.Ability, "评分", "Rating");
            Sort("id", ListingOrder.Name, "ID", "ID");
            Sort("age", ListingOrder.Age, "年龄", "Age");
            Sort("position", ListingOrder.Position, "位置", "Role");
            Sort("club", ListingOrder.Club, "俱乐部", "Club");
            Sort("nation", ListingOrder.Nation, "国家/地区", "Nation");
            Sort("value", ListingOrder.Value, "身价", "Value");

            var filter = originalMarket.Find("Filter");
            var strip = filter.Find("condition");
            rules = filter.Find("Scroll View").GetComponent<ScrollRect>().content;
            Caption(strip.Find("title"), "条件", "Conditions");
            Caption(strip.Find("title2"), "选手能力", "Abilities");
            Caption(strip.Find("btnReset/Text"), "重置条件", "Reset filters");
            Caption(strip.Find("btnSearch/Text"), "搜索选手", "Search players");
            Connect(strip.Find("btnSearch"), "Search Market Rules", () => SearchRules(false));
            var advanced = Button("Open Listed Transfer Filters", strip, "", () => SearchRules(true),
                .651f, .16f, .744f, .82f);
            Caption(advanced.GetComponentInChildren<Text>(true).transform, "高级筛选", "Advanced");
            Connect(strip.Find("btnReset"), "Reset Market Rules", () =>
            {
                HideMarketMenu();
                pendingRules = null;
                league.ContractMarket.RestoreFilters(Array.Empty<LegacyOpeningContractMarket.MarketCondition>());
                page = 0;
                Select(null, null);
                changed();
            });
            void MoreOrder(ListingOrder field, string zh, string en, float left)
            {
                var button = Button("Sort Listings " + field, strip, "", () => SortOffers(field), left, .16f, left + .105f, .82f);
                Caption(button.GetComponentInChildren<Text>(true).transform, zh, en);
            }
            MoreOrder(ListingOrder.Default, "默认排序", "Default", .417f);
            MoreOrder(ListingOrder.Styles, "风格数", "Styles", .534f);
            void Menu(string key, bool abilities)
            {
                var target = strip.Find(key);
                var scroll = target.Find("Scroll View").GetComponent<ScrollRect>();
                var menu = (RectTransform)scroll.transform;
                var template = scroll.content.Find("Item");
                var arrow = target.Find("Arrow").GetComponent<Image>();
                arrow.raycastTarget = false;
                target.GetComponent<Image>().raycastTarget = true;
                Connect(target, abilities ? "Market Abilities" : "Market Conditions", () =>
                {
                    bool show = !menu.gameObject.activeSelf;
                    HideMarketMenu();
                    if (!show) return;
                    // Keep the original menu outside Filter's clipping mask.
                    if (menu.parent != originalMarket)
                        menu.SetParent(originalMarket, true);
                    openMarketMenu = menu;
                    menu.SetAsLastSibling();
                    menu.gameObject.SetActive(true);
                    scroll.verticalNormalizedPosition = 1;
                });
                void Add(FilterKind kind, int ability)
                {
                    var item = Object.Instantiate(template, scroll.content, false);
                    var label = item.Find("year").GetComponent<Text>();
                    SizeText(label);
                    marketCaptions.Add((label, () => ability < 0 ? FilterNames[(int)kind] : AbilityNames[ability]));
                    Connect(item, ability < 0 ? "Choose Market " + kind : "Choose Ability " + ability,
                        () => AddRule(kind, ability));
                    item.gameObject.SetActive(true);
                }
                if (abilities)
                    for (int i = 0; i < AbilityNames.Length; i++) Add(FilterKind.Ability, i);
                else
                    foreach (FilterKind kind in Enum.GetValues(typeof(FilterKind)))
                        if (kind != FilterKind.Ability) Add(kind, -1);
            }
            Menu("condition", false);
            Menu("attribute", true);
        }

        private void HideMarketMenu()
        {
            if (openMarketMenu != null)
                openMarketMenu.gameObject.SetActive(false);
            openMarketMenu = null;
        }

        private void SortOffers(ListingOrder field)
        {
            descending = field != ListingOrder.Default && order == field && !descending;
            order = field;
            page = 0;
            RefreshCandidates(Array.Empty<Member>(), listing != null);
        }

        private void DisplayMarket(bool show)
        {
            if (show && originalMarket == null)
                BuildPlayerMarket();
            CloseMarketSide();
            HideMarketMenu();
            originalMarket?.gameObject.SetActive(show);
            marketBody.gameObject.SetActive(!show);
            if (!show && HasMarketList)
                backLabel.text = Localize("返回名单", "Back to list");
            var status = feedback.rectTransform;
            status.SetParent(show ? originalMarket : marketBody, false);
            status.anchorMin = show ? new Vector2(.027f, .732f) : new Vector2(.44f, .055f);
            status.anchorMax = show ? new Vector2(.966f, .785f) : new Vector2(.975f, .18f);
            status.offsetMin = status.offsetMax = Vector2.zero;
            feedback.raycastTarget = false;
            if (show)
            {
                directTab.gameObject.SetActive(true);
                listedTab.GetComponentInChildren<Text>(true).text = Localize("转会市场", "Transfers");
                HighlightOffers();
            }
            else
            {
                directTab.gameObject.SetActive(!renewing);
                listedTab.GetComponentInChildren<Text>(true).text = Localize("挂牌转会", "Listed players");
            }
            ResizeMarket(show);
        }

        private void ResizeMarket(bool original) =>
            LegacyOpeningTransferWindow.Resize(root, panel, original);

        private void DrawMarket((Member Player, Listing Listing)[] rows)
        {
            foreach (var pair in marketCaptions)
                pair.Title.text = pair.Caption();
            foreach (var (label, kind, arrow) in columns)
            {
                bool sorted = order == kind;
                arrow.gameObject.SetActive(sorted);
                arrow.localEulerAngles = new Vector3(0, 0, descending ? 270 : 90);
                label.color = sorted ? new Color(.36f, .94f, 1f) : new Color(.78f, .81f, .86f);
            }

            static void Mark(Button button, bool selected) =>
                button.transform.Find("Checkmark").gameObject.SetActive(selected);
            Mark(listedMembers, !includeUnlisted && !directOffers && !followedOnly);
            Mark(allMembers, includeUnlisted && !followedOnly);
            Mark(favouriteMembers, followedOnly);
            marketPrevious.interactable = previous.interactable;
            marketNext.interactable = next.interactable;
            marketPage.text = pages.text;
            marketCount.text = filterStatus.text;
            marketEmpty.gameObject.SetActive(rows.Length == 0);
            marketEmpty.text = !league.ContractMarket.WindowOpen(date) ? Localize("转会窗口尚未开放", "The transfer window is closed")
                : followedOnly ? Localize("没有符合条件的收藏选手。再点收藏选手可清除关注筛选。",
                    "No favourites match. Select Favourites again to clear this filter.")
                : Localize("没有符合条件的选手", "No matching players");

            filterDivisions = league.TransferDivisions().ToDictionary(division => division.LeagueId);
            DrawRules();
            Clear(results);
            var source = (RectTransform)originalMarket.Find("TeamMember/Item");
            int start = page * PageSize, count = Math.Min(PageSize, rows.Length - start);
            results.sizeDelta = new Vector2(0, 60 * count);
            results.anchoredPosition = Vector2.zero;
            for (int i = 0; i < count; i++)
                AddOfferRow(source, rows[start + i].Listing, i);
        }

        private void AddOfferRow(RectTransform source, Listing quote, int index)
        {
            var row = Object.Instantiate(source, results, false);
            row.anchoredPosition = new Vector2(0, -60 * index);
            var market = league.ContractMarket;
            var player = quote.Player;
            var draft = market.PlayerAfterAgingOn(player, date).Draft;
            var identity = draft.PlayerIdentity;
            var knowledge = league.Scouting.GetSpectatorReport(player.Id, date);
            Text Cell(string path)
            {
                var text = row.Find(path).GetComponent<Text>();
                SizeText(text);
                return text;
            }
            Cell("nickName").text = identity.Nickname;
            if (order is ListingOrder.Ability or ListingOrder.Styles || followedOnly || includeUnlisted)
            {
                var label = Cell("nickName");
                label.rectTransform.anchoredPosition += Vector2.up * 10;
                var note = Cell("state");
                note.gameObject.SetActive(true);
                note.alignment = TextAnchor.MiddleCenter;
                note.rectTransform.pivot = new Vector2(.5f, .5f);
                note.rectTransform.anchoredPosition = new Vector2(190, -44);
                note.rectTransform.sizeDelta = new Vector2(194, 20);
                note.text = order is ListingOrder.Ability or ListingOrder.Styles ? SortDetail(quote) :
                    quote.Direct ? Localize("未挂牌", "Unlisted") : Localize("挂牌", "Listed");
            }
            Cell("Age").text = (date.Year - identity.BirthDate.Year).ToString();
            var rating = quote.Division.Contracts.RatingMagnification;
            LegacyRosterStars.Bind(row.Find("potential/potential")).Show(
                knowledge.Potential > 0 ? draft.GetPotentialRating(rating) : 0,
                knowledge.Current > 0 ? draft.GetOverallRating(rating) : 0);
            LegacyClubBadgeView.BindOriginal(row.Find("clubicon"))
                .ShowNamedBadge(quote.Seller.Name, quote.Seller.BadgeFigure, league.IdentityEditConfig.Colors);
            var clubName = row.Find("clubicon/name").GetComponent<Text>();
            clubName.gameObject.SetActive(true);
            clubName.text = quote.Seller.Name;
            clubName.font = font;
            clubName.fontSize = 16;
            clubName.lineSpacing = 1;
            clubName.horizontalOverflow = HorizontalWrapMode.Wrap;
            clubName.verticalOverflow = VerticalWrapMode.Overflow;
            clubName.rectTransform.sizeDelta = new Vector2(121, 52);
            SizeText(clubName);
            clubName.alignment = TextAnchor.MiddleLeft;
            clubName.rectTransform.anchoredPosition = new Vector2(86, 0);
            LegacyRosterPortraits.ShowNationFlag(row.Find("Nation").GetComponent<Image>(), identity.Nation);
            row.Find("Position/Position3").gameObject.SetActive(false);
            row.Find("Position/Position2").gameObject.SetActive(false);
            Cell("Position/Position1/Text").text = PositionLabel(draft.Positions[0]);
            row.Find("Position").GetComponent<Button>().enabled = false;
            row.Find("Position/Position1").GetComponent<Button>().enabled = false;
            var eye = row.Find("follow/Image");
            eye.gameObject.SetActive(market.IsFollowed(player.Id));
            Connect(row.Find("follow"), "Follow Listed Player", () => ToggleListedFollow(quote));
            Cell("value").text = knowledge.FullKnowledge ? Money(market.ListedPlayerValue(quote, date)) : "";
            var inspect = row.Find("value/BtnInvestigate");
            inspect.gameObject.SetActive(!knowledge.FullKnowledge);
            Cell("value/BtnInvestigate/Text").text = Localize("考察", "Scout");
            Connect(inspect, "Investigate Transfer Player", () =>
            {
                if (!market.CurrentOffer(quote, date))
                {
                    OpenCandidate(player, quote);
                    return;
                }
                Select(player, quote);
                ScoutSelected();
            });
            Cell("signbtn/Text").text = Localize("协商转会", "Negotiate");
            row.Find("signbtn/yellow").gameObject.SetActive(quote.Direct);
            row.Find("signbtn/green").gameObject.SetActive(!quote.Direct);
            Connect(row.Find("signbtn"), "Negotiate Transfer", () =>
            {
                if (!market.CurrentOffer(quote, date))
                {
                    OpenCandidate(player, quote);
                    return;
                }
                Select(player, quote);
                if (reviewPurchase.interactable) OpenTransferReview();
            });
            var candidate = Connect(row, "Contract Candidate", () => InspectMarketPlayer(quote, row.GetComponent<Image>()));
            candidate.image.color = ListingRowColor(index, false);
            row.gameObject.SetActive(true);
        }
    }
}
