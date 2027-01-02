using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Listing = ESportsClub.Club.LegacyOpeningContractMarket.Listing;
using FilterKind = ESportsClub.Club.LegacyOpeningContractMarket.FilterKind;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using MarketProfile = ESportsClub.Club.LegacyOpeningFreeMarketView;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private readonly RectTransform marketBody;
        private RectTransform originalMarket, results, rules, openMarketMenu, marketOfferHint;
        private RectTransform marketMenuDismiss;
        private bool includeUnlisted;
        private const float RowHeight = 60;
        private ScrollRect marketScroll;
        private RectTransform rowTemplate;
        private MarketRow[] marketRows;
        private float marketOffset;
        private readonly Dictionary<int, RectTransform> visibleRows = new();
        private Button marketPrevious, marketNext, allMembers, listedMembers, favouriteMembers;
        private Text marketCount, marketPage, marketEmpty;
        private readonly List<(Text Label, ListingOrder Kind, RectTransform Arrow)> columns = new();
        private readonly List<(Text Title, Func<string> Caption)> marketCaptions = new();

        private bool HasMarketList => !renewing && squadRequester == null && scoutedListing == null && !outsideMarket;
        private bool InMarketList => !renewing && (!outsideMarket || scoutedListing != null);

        private bool CombinedList => includeUnlisted || followedOnly;

        private readonly struct MarketRow
        {
            internal readonly Member Player;
            internal readonly Listing Listing;
            internal readonly Candidate Agent;
            internal readonly int Id;
            internal readonly LegacyOpeningLeague.LeagueTeam Rival;
            internal readonly LegacyOpeningConfig Division;

            internal MarketRow(Member player, Listing quote = null) : this(player, quote?.Seller, quote?.Division) =>
                Listing = quote;

            internal MarketRow(Member player, LegacyOpeningLeague.LeagueTeam rival, LegacyOpeningConfig division) : this() =>
                (Player, Rival, Division, Id) = (player, rival, division, player.Id);

            internal MarketRow(Candidate agent, int id) : this() =>
                (Agent, Id) = (agent, id);

            internal LegacyStarterRoster.Starter Draft => Agent?.Player ?? Player.Draft;
        }

        private LegacyOpeningLeague.LeagueTeam MarketClub(MarketRow row) =>
            row.Agent == null ? row.Rival ?? league.PlayerTeam : null;

        private LegacyStarterRoster.Starter MarketDraft(MarketRow row) => row.Rival == null ? row.Draft :
            league.ContractMarket.PlayerAfterAgingOn(row.Player, date).Draft;

        private float MarketRating(MarketRow row) =>
            row.Division?.Contracts.RatingMagnification ?? league.RatingMagnification;

        private LegacyOpeningScouting.Report MarketKnowledge(MarketRow row) =>
            row.Agent != null ? league.Scouting.ProspectReport(row.Agent, date) :
            row.Rival != null ? league.Scouting.GetSpectatorReport(row.Id, date) :
            new LegacyOpeningScouting.Report(1, 1, 0, 0);

        private long? MarketValue(MarketRow row) =>
            row.Agent != null ? league.ContractMarket.KnownFreeAgentValue(row.Agent, date) :
            row.Rival != null ? league.ContractMarket.RivalValue(row.Player, date) :
            league.ContractMarket.SquadPlayerValue(row.Player);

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

        // UITransferMarket closes each scroll list when the pointer leaves the list itself.
        private sealed class MarketMenuExit : MonoBehaviour, IPointerExitHandler
        {
            internal Action Leave;

            public void OnPointerExit(PointerEventData data)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform,
                        data.position, data.enterEventCamera))
                    Leave?.Invoke();
            }
        }

        // Leave just the two menu buttons clickable so switching lists takes one click.
        private sealed class MarketMenuDismissArea : MonoBehaviour, ICanvasRaycastFilter
        {
            internal RectTransform Conditions, Abilities;

            public bool IsRaycastLocationValid(Vector2 point, Camera camera) =>
                !RectTransformUtility.RectangleContainsScreenPoint(Conditions, point, camera) &&
                !RectTransformUtility.RectangleContainsScreenPoint(Abilities, point, camera);
        }

        private void BuildPlayerMarket()
        {
            originalMarket = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/player_market", panel, "Original Transfer Player Market", font).transform;
            marketOfferHint = LegacyOpeningTrainingHint.Create(originalMarket, font, "Market Negotiation Hint");
            var team = originalMarket.Find("TeamMember");
            var bar = team.Find("FilterResult");
            var view = marketScroll = team.Find("Scroll View").GetComponent<ScrollRect>();
            rowTemplate = (RectTransform)team.Find("Item");
            view.scrollSensitivity = RowHeight;
            view.onValueChanged.AddListener(_ => ScrollMarket());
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
            allMembers = Tab("all", "All Transfer Players", "所有选手", "All players",
                () => ShowOffers(false, false, true));
            favouriteMembers = Tab("favourites", "Toggle Followed Listings", "收藏选手", "Favourites",
                () => ShowOffers(listing?.Direct ?? directOffers, !followedOnly, listing == null && includeUnlisted));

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
                ResetMarketPage();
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
            marketMenuDismiss = Rect("Dismiss Market Menu", originalMarket, 0, 0, 1, 1);
            marketMenuDismiss.gameObject.SetActive(false);
            var shade = Tint(marketMenuDismiss, Color.clear);
            var dismiss = marketMenuDismiss.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = shade;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(HideMarketMenu);
            var area = marketMenuDismiss.gameObject.AddComponent<MarketMenuDismissArea>();
            area.Conditions = (RectTransform)strip.Find("condition");
            area.Abilities = (RectTransform)strip.Find("attribute");
            void Menu(string key, bool abilities)
            {
                var target = strip.Find(key);
                var scroll = target.Find("Scroll View").GetComponent<ScrollRect>();
                var menu = (RectTransform)scroll.transform;
                menu.gameObject.AddComponent<MarketMenuExit>().Leave = () =>
                {
                    if (openMarketMenu == menu) HideMarketMenu();
                };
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
                    // Match the transfer window's backdrop despite the scaled player panel.
                    // Consume the outside click before it can open a rule dropdown or select a player.
                    Vector2 Local(Vector2 corner) => originalMarket.InverseTransformPoint(root.TransformPoint(corner));
                    marketMenuDismiss.offsetMin = Local(root.rect.min) - originalMarket.rect.min;
                    marketMenuDismiss.offsetMax = Local(root.rect.max) - originalMarket.rect.max;
                    marketMenuDismiss.SetAsLastSibling();
                    marketMenuDismiss.gameObject.SetActive(true);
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
            if (marketMenuDismiss != null)
                marketMenuDismiss.gameObject.SetActive(false);
            if (openMarketMenu != null)
                openMarketMenu.gameObject.SetActive(false);
            openMarketMenu = null;
        }

        private void SortOffers(ListingOrder field)
        {
            descending = field != ListingOrder.Default && order == field && !descending;
            order = field;
            ResetMarketPage();
            RefreshCandidates(Array.Empty<Member>(), listing != null);
        }

        private void DisplayMarket(bool show)
        {
            CloseQuoteSide();
            if (show && originalMarket == null)
                BuildPlayerMarket();
            CloseMarketSide();
            HideMarketMenu();
            originalMarket?.gameObject.SetActive(show);
            marketBody.gameObject.SetActive(!show);
            if (HasMarketList)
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
                if (!renewing) HighlightOffers();
            }
            ResizeMarket(show);
        }

        private void ResizeMarket(bool original) =>
            LegacyOpeningTransferWindow.Resize(root, panel, original);

        private void DrawMarket(MarketRow[] rows)
        {
            foreach (var pair in marketCaptions)
                pair.Title.text = pair.Caption();
            foreach (var (label, kind, arrow) in columns)
            {
                label.GetComponent<Button>().interactable = scoutedListing == null;
                bool sorted = order == kind && scoutedListing == null;
                arrow.gameObject.SetActive(sorted);
                arrow.localEulerAngles = new Vector3(0, 0, descending ? 270 : 90);
                label.color = sorted ? new Color(.36f, .94f, 1f) : new Color(.78f, .81f, .86f);
            }

            static void Mark(Button button, bool selected) =>
                button.transform.Find("Checkmark").gameObject.SetActive(selected);
            Mark(listedMembers, !includeUnlisted && !directOffers && !followedOnly);
            Mark(allMembers, includeUnlisted && !followedOnly);
            Mark(favouriteMembers, followedOnly);
            marketCount.text = filterStatus.text;
            marketEmpty.gameObject.SetActive(rows.Length == 0);
            marketEmpty.text = !CombinedList && !league.ContractMarket.WindowOpen(date) ? Localize("转会窗口尚未开放", "The transfer window is closed")
                : followedOnly ? Localize("没有符合条件的收藏选手。再点收藏选手可清除关注筛选。",
                    "No favourites match. Select Favourites again to clear this filter.")
                : Localize("没有符合条件的选手", "No matching players");

            filterDivisions = league.TransferDivisions().ToDictionary(division => division.LeagueId);
            DrawMarketContext();
            Clear(results);
            visibleRows.Clear();
            marketRows = rows;
            // Pad only the last short page so the page shortcuts and wheel share one origin.
            float last = Mathf.Max(0, (rows.Length - 1) / PageSize) * PageSize * RowHeight;
            float height = rows.Length == 0 ? 0 : Mathf.Max(rows.Length * RowHeight, last + marketScroll.viewport.rect.height);
            results.sizeDelta = new Vector2(0, height);
            if (listing != null)
            {
                int index = Array.FindIndex(rows, row => row.Listing == listing);
                int start = Mathf.FloorToInt((marketOffset + .01f) / RowHeight);
                if (index >= 0 && (index < start || index >= start + PageSize))
                    marketOffset = index / PageSize * PageSize * RowHeight;
            }
            SetMarketOffset(marketOffset);
        }

        private void ResetMarketPage()
        {
            page = 0;
            marketOffset = 0;
        }

        private void SetMarketOffset(float position)
        {
            marketScroll.StopMovement();
            float limit = Mathf.Max(0, results.rect.height - marketScroll.viewport.rect.height);
            results.anchoredPosition = new Vector2(0, Mathf.Clamp(position, 0, limit));
            ScrollMarket();
        }

        // The full roster contains thousands of players. Only create rows entering the viewport.
        private void ScrollMarket()
        {
            if (marketRows == null || !InMarketList || !originalMarket.gameObject.activeSelf) return;
            marketOffset = Mathf.Max(0, results.anchoredPosition.y);
            int total = Mathf.Max(1, (marketRows.Length + PageSize - 1) / PageSize);
            // Keep the final group loaded. The viewport can pan within it even at the bottom.
            int start = Mathf.Min((total - 1) * PageSize, Mathf.FloorToInt((marketOffset + .01f) / RowHeight));
            int end = Mathf.Min(start + PageSize, marketRows.Length);
            if (visibleRows.Count > 0 && visibleRows.Count == end - start &&
                visibleRows.ContainsKey(start) && visibleRows.ContainsKey(end - 1)) return;
            page = start / PageSize;
            marketPrevious.interactable = page > 0;
            marketNext.interactable = page + 1 < total;
            marketPage.text = $"{page + 1} / {total}";
            foreach (int old in visibleRows.Keys.Where(i => i < start || i >= end).ToArray())
            {
                var expired = visibleRows[old].gameObject;
                expired.SetActive(false);
                Object.Destroy(expired);
                visibleRows.Remove(old);
            }
            for (int i = start; i < end; ++i)
            {
                if (visibleRows.ContainsKey(i)) continue;
                var item = AddOfferRow(marketRows[i], i);
                visibleRows.Add(i, item);
                item.SetSiblingIndex(i - start);
            }
        }

        private static void ShowMarketInvestigation(Button dispatch, bool active)
        {
            dispatch.interactable = !active;
            var label = dispatch.transform.Find("Text").GetComponent<Text>();
            SizeText(label);
            label.text = active ? Localize("考察中", "Scouting") : Localize("考察", "Scout");
        }

        private RectTransform AddOfferRow(MarketRow entry, int index)
        {
            var row = Object.Instantiate(rowTemplate, results, false);
            row.anchoredPosition = new Vector2(0, -RowHeight * index);
            var market = league.ContractMarket;
            var quote = entry.Listing;
            var player = entry.Player;
            var draft = MarketDraft(entry);
            var identity = draft.PlayerIdentity;
            var knowledge = MarketKnowledge(entry);
            Text Cell(string path)
            {
                var text = row.Find(path).GetComponent<Text>();
                SizeText(text);
                return text;
            }
            Cell("nickName").text = identity.Nickname;
            if (order is ListingOrder.Ability or ListingOrder.Styles || followedOnly || includeUnlisted || squadRequester != null)
            {
                var label = Cell("nickName");
                label.rectTransform.anchoredPosition += Vector2.up * 10;
                var note = Cell("state");
                note.gameObject.SetActive(true);
                note.alignment = TextAnchor.MiddleCenter;
                note.rectTransform.pivot = new Vector2(.5f, .5f);
                note.rectTransform.anchoredPosition = new Vector2(190, -44);
                note.rectTransform.sizeDelta = new Vector2(194, 20);
                note.text = entry.Agent != null ? Localize("自由选手", "Free agent") :
                    quote == null && entry.Rival != null ? Localize("在约", "Under contract") :
                    quote == null ? Localize("本队", "My squad") :
                    squadRequester != null ? (KnownRating(quote) ? Localize("达标", "Meets target") : Localize("星级待核", "Unconfirmed")) :
                    order is ListingOrder.Ability or ListingOrder.Styles ? SortDetail(quote) :
                    quote.Direct ? Localize("未挂牌", "Unlisted") : Localize("挂牌", "Listed");
            }
            Cell("Age").text = (date.Year - identity.BirthDate.Year).ToString();
            var rating = MarketRating(entry);
            LegacyRosterStars.Bind(row.Find("potential/potential")).Show(
                knowledge.Potential > 0 ? draft.GetPotentialRating(rating) : 0,
                knowledge.Current > 0 ? draft.GetOverallRating(rating) : 0);
            var club = MarketClub(entry);
            var badge = row.Find("clubicon");
            badge.gameObject.SetActive(club != null);
            if (club != null)
                LegacyClubBadgeView.BindOriginal(badge).ShowNamedBadge(club.Name, club.BadgeFigure, league.IdentityEditConfig.Colors);
            var clubName = row.Find("clubicon/name").GetComponent<Text>();
            clubName.gameObject.SetActive(true);
            clubName.text = club?.Name ?? "";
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
            eye.gameObject.SetActive(market.IsFollowed(entry.Id));
            var inspect = row.Find("value/BtnInvestigate");
            // UITeamMemberItemBaseinfo.Investigate goes straight to the analyst picker.
            // A running task is managed from the profile or Tasks, never dispatched twice.
            inspect.gameObject.SetActive(entry.Rival != null && !knowledge.FullKnowledge);
            if (inspect.gameObject.activeSelf)
            {
                var dispatch = inspect.GetComponent<Button>();
                dispatch.name = quote == null ? "Investigate Registered Rival" : "Investigate Transfer Player";
                ShowMarketInvestigation(dispatch, knowledge.Remaining > 0);
                dispatch.onClick.AddListener(() =>
                {
                    if (dispatch != null && dispatch.isActiveAndEnabled && dispatch.IsInteractable())
                        ScoutMarketPlayer(entry, dispatch);
                });
            }
            if (quote == null && entry.Rival != null)
            {
                Connect(row.Find("follow"), "Follow Registered Rival", () => ToggleMarketFollow(entry.Id));
                Cell("value").text = knowledge.FullKnowledge ? Money(market.RivalValue(player, date)) : "";
                Cell("signbtn/Text").text = Localize("转会窗关闭", "Window closed");
                var disabled = row.Find("signbtn");
                MarketProfile.BindMarketOfferHint(disabled.GetComponent<Button>(), marketOfferHint, league, date, free: false);
                disabled.name = "Closed Transfer";
                var rival = Connect(row, "Registered Rival", () => InspectRival(entry, row.GetComponent<Image>()));
                rival.image.color = ListingRowColor(index, false);
                row.gameObject.SetActive(true);
                return row;
            }
            if (quote == null)
            {
                Cell("value").text = MarketValue(entry) is long value ? Money(value) : Localize("待考察", "Unknown");
                bool free = entry.Agent != null;
                Connect(row.Find("follow"), free ? "Follow Market Agent" : "Follow Market Teammate",
                    () => ToggleMarketFollow(entry.Id));
                bool canSign = free && FreeAgentRequested != null && league.Recruitment.OffersLeft(entry.Agent, date) > 0;
                Cell("signbtn/Text").text = !free ? Localize("本队选手", "My player") :
                    canSign ? Localize("协商合同", "Negotiate") : Localize("机会用完", "No offers");
                row.Find("signbtn/gray").gameObject.SetActive(!canSign);
                row.Find("signbtn/yellow").gameObject.SetActive(false);
                row.Find("signbtn/green").gameObject.SetActive(canSign);
                var offer = Connect(row.Find("signbtn"), free ? "Negotiate Market Agent" : "Own Player Transfer",
                    () => RequestAgent(entry.Agent, AgentAction.Contract));
                offer.interactable = canSign;
                MarketProfile.BindMarketOfferHint(offer, marketOfferHint, league, date, free, own: !free);
                var inspectOther = Connect(row, free ? "Market Free Agent" : "Market Teammate",
                    () => InspectOtherPlayer(entry, row.GetComponent<Image>()));
                inspectOther.image.color = ListingRowColor(index, false);
                row.gameObject.SetActive(true);
                return row;
            }
            Connect(row.Find("follow"), "Follow Listed Player", () => ToggleListedFollow(quote));
            Cell("value").text = knowledge.FullKnowledge ? Money(market.ListedPlayerValue(quote, date)) : "";
            Cell("signbtn/Text").text = Localize("协商转会", "Negotiate");
            row.Find("signbtn/yellow").gameObject.SetActive(quote.Direct);
            row.Find("signbtn/green").gameObject.SetActive(!quote.Direct);
            var negotiate = Connect(row.Find("signbtn"), "Negotiate Transfer", () =>
            {
                if (!market.CurrentOffer(quote, date))
                {
                    OpenCandidate(player, quote);
                    return;
                }
                Select(player, quote);
                if (reviewPurchase.interactable) OpenTransferReview(returnToMarket: league.Recruitment.IsFullOn(date));
            });
            MarketProfile.BindMarketOfferHint(negotiate, marketOfferHint, league, date, free: false);
            var candidate = Connect(row, "Contract Candidate", () =>
            {
                if (quote == listing || squadRequester != null)
                    OpenCandidate(player, quote);
                else
                    InspectMarketPlayer(quote, row.GetComponent<Image>());
            });
            candidate.image.color = ListingRowColor(index, quote == listing);
            row.gameObject.SetActive(true);
            return row;
        }
    }
}
