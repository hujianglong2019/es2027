using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Listing = ESportsClub.Club.LegacyOpeningContractMarket.Listing;
using Choice = ESportsClub.Club.LegacyOpeningRecruitment.Choice;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private const int PageSize = 10;
        private readonly Font font;
        private readonly Action changed, returned;
        private readonly RectTransform root, panel, entries, clauses;
        private readonly Text heading, details, costs, feedback, pages;
        private readonly Text[] selections = new Text[6];
        private readonly Button previous, next, offer, confirm, transferHistory;
        private LegacyOpeningTransferHistoryView history;
        private readonly int[] choice = new int[5];
        private LegacyOpeningLeague league;
        private DateTime date;
        private int page;
        private bool renewing, starter, accepted;
        private Member member;
        private Listing listing;

        internal LegacyOpeningContractMarketView(Transform parent, Font font, Action changed, Action returned)
        {
            this.font = font;
            this.changed = changed;
            this.returned = returned;
            root = Rect("Opening Contract Market", parent, 0f, 0f, 1f, 1f);
            Tint(root, new Color(0.035f, 0.05f, 0.08f, 0.96f));
            panel = Rect("Contract Market Panel", root, 0.07f, 0.09f, 0.93f, 0.91f);
            Tint(panel, new Color(0.10f, 0.15f, 0.23f));
            heading = Label("Contract Market Heading", panel, "", 27, 0.025f, 0.90f, 0.70f, 0.985f);
            Button("Close Contract Market", panel, "返回市场", () => { Close(); returned(); }, 0.87f, 0.9f, 0.975f, 0.96f);
            transferHistory = Button("Open Listed Transfer History", panel, "转会历史", OpenHistory, 0.72f, 0.9f, 0.85f, 0.96f);
            entries = Rect("Contract Candidates", panel, 0.025f, 0.14f, 0.41f, 0.88f);
            previous = Button("Previous Contract Page", panel, "上一页", () => ChangePage(-1), 0.025f, 0.067f, 0.14f, 0.126f);
            next = Button("Next Contract Page", panel, "下一页", () => ChangePage(1), 0.295f, 0.067f, 0.41f, 0.126f);
            pages = Label("Contract Pages", panel, "", 17, 0.145f, 0.067f, 0.29f, 0.126f, TextAnchor.MiddleCenter);
            details = Label("Contract Details", panel, "", 21, 0.44f, 0.70f, 0.975f, 0.88f);
            costs = Label("Contract Costs", panel, "", 17, 0.44f, 0.265f, 0.975f, 0.39f);
            feedback = Label("Contract Status", panel, "", 17, 0.44f, 0.055f, 0.975f, 0.18f);
            offer = Button("Submit Renewal Offer", panel, "提交续约报价", Submit, 0.44f, 0.18f, 0.68f, 0.255f);
            confirm = Button("Confirm Contract Transaction", panel, "确认", Confirm, 0.705f, 0.18f, 0.975f, 0.255f);

            sale = Button("Manage Player Listing", panel, "挂牌出售", OpenListing,
                0.44f, 0.39f, 0.68f, 0.44f);
            clauses = Rect("Renewal Clauses", panel, 0.44f, 0.46f, 0.975f, 0.70f);
            string[] labels = { "阵容承诺", "月薪", "合同长度", "违约金", "签字费", "胜场奖金" };
            for (int i = 0; i < selections.Length; i++)
            {
                int index = i;
                float top = 1f - i / (float)selections.Length;
                float bottom = top - 0.15f;
                Label("Renewal Clause " + i, clauses, labels[i], 17, 0, bottom, 0.32f, top);
                Button("Previous Renewal Clause " + i, clauses, "‹", () => Alter(index, -1), 0.32f, bottom, 0.43f, top);
                selections[i] = Label("Renewal Value " + i, clauses, "", 17, 0.44f, bottom, 0.88f, top, TextAnchor.MiddleCenter);
                Button("Next Renewal Clause " + i, clauses, "›", () => Alter(index, 1), 0.89f, bottom, 1, top);
            }
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime today, bool renew)
        {
            league = state;
            date = today.Date;
            page = 0;
            renewing = renew;
            transferHistory.gameObject.SetActive(!renew);
            directListing = false;
            panel.gameObject.SetActive(true);
            Select(null, null);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        internal void Close()
        {
            history?.Close();
            listingDialog?.SetActive(false);
            listingWarning?.SetActive(false);
            root.gameObject.SetActive(false);
        }

        private void OpenHistory()
        {
            history ??= new LegacyOpeningTransferHistoryView(root, font);
            history.Show(league, date);
        }

        internal void SelectRenewalMember(Member player)
        {
            int index = Array.IndexOf(league.AllPlayerMembers.ToArray(), player);
            if (renewing && index >= 0)
            {
                page = index / PageSize;
                Select(player, null);
            }
        }

        private void ChangePage(int direction)
        {
            page += direction;
            Refresh();
        }

        private void Select(Member player, Listing row)
        {
            member = player;
            listing = row;
            starter = player != null && league.PlayerTeam.Members.Contains(player);
            accepted = false;
            Array.Clear(choice, 0, choice.Length);
            feedback.text = "";
            Refresh();
        }

        private void Refresh()
        {
            var market = league.ContractMarket;
            heading.text = renewing ? "俱乐部合同 · 续约" :
                market.WindowCloses(date) is { } closing
                    ? FormattableString.Invariant($"转会中心 · 挂牌转会  {LegacyTitleGameSettings.FormatDate(closing)} 截止")
                    : "转会中心 · 挂牌转会";
            var rows = renewing
                ? league.AllPlayerMembers.Select(player => (Player: player, Listing: (Listing)null)).ToArray()
                : market.Listings(date).Select(row => (Player: row.Player, Listing: row)).ToArray();
            int totalPages = Math.Max(1, (rows.Length + PageSize - 1) / PageSize);
            previous.interactable = page > 0;
            next.interactable = page + 1 < totalPages;
            pages.text = $"{page + 1} / {totalPages}";
            Clear(entries);
            int i = 0;
            foreach (var row in rows.Skip(page * PageSize).Take(PageSize))
            {
                float top = 1f - i++ / (float)PageSize;
                string source = renewing
                    ? $" · {LegacyTitleGameSettings.FormatShortDate(league.ContractAt(row.Player, date).EndDate)} 到期"
                    : $" · {row.Listing.Seller.Name} · {market.CupPointsFor(row.Listing, date)} 分";
                if (renewing && league.ActiveListing(row.Player.Id) != null)
                    source += " · 已挂牌";
                var button = Button("Contract Candidate", entries, row.Player.Draft.PlayerIdentity.Nickname + source,
                    () => Select(row.Player, row.Listing), 0, top - 0.092f, 1, top);
                if (member == row.Player)
                    button.image.color = new Color(0.18f, 0.38f, 0.53f);
            }

            RefreshListing();
            offer.gameObject.SetActive(renewing && member != null);
            clauses.gameObject.SetActive(renewing && member != null);
            confirm.gameObject.SetActive(member != null);
            confirm.GetComponentInChildren<Text>(true).text = renewing ? "确认续约" : "确认带合同转会";
            if (member == null)
            {
                costs.text = "";
                details.text = !renewing && !market.WindowOpen(date) ? "当前处于转会窗外。" :
                    renewing ? "选择队员查看合同与续约日期。" : $"可用杯赛积分 {league.CupPoints}\n选择挂牌选手查看原合同与转会费用。";
                return;
            }

            var current = renewing ? league.ContractAt(member, date) : listing.Contract;
            details.text = $"{member.Draft.PlayerIdentity.Nickname}  ·  {member.Draft.Positions[0]}\n" +
                $"现合同 {current.StartDate:yyyy-MM-dd} 至 {current.EndDate:yyyy-MM-dd}，月薪 {Money(current.MonthlySalary)}";
            if (!renewing)
            {
                costs.text = $"{listing.Seller.Name} · 保留原合同\n需 {Money(listing.Cash)} 和 {market.CupPointsFor(listing, date)} 杯赛积分（现有 {league.CupPoints}）";
                string blocked = market.TransferBlock(listing, date);
                confirm.interactable = blocked.Length == 0;
                feedback.text = blocked;
                return;
            }

            string reason = market.RenewalBlock(member, date);
            var pending = market.PendingContract(member, date);
            if (pending is { } future)
            {
                costs.text = $"已签新合同 · {future.StartDate:yyyy-MM-dd} 生效 · {Money(future.MonthlySalary)}/月";
                clauses.gameObject.SetActive(false);
            }
            else
            {
                var quote = market.QuoteRenewal(member, date, CurrentChoice(), starter);
                selections[0].text = starter ? "首发" : "替补";
                selections[1].text = Money(quote.Terms.MonthlySalary);
                selections[2].text = $"{quote.Terms.Seasons} 赛季";
                selections[3].text = Money(quote.Terms.Penalty);
                selections[4].text = Money(quote.SigningFee);
                selections[5].text = Money(quote.Terms.MatchBonus);
                costs.text = $"拟于 {quote.Terms.StartDate:yyyy-MM-dd} 生效，{quote.Terms.EndDate:yyyy-MM-dd} 到期\n" +
                    $"协商机会 {market.PatienceRemaining(member, date)}";
                if (reason.Length == 0 && !league.Recruitment.CanAfford(quote))
                    reason = "签字费超出可用资金。";
            }
            offer.interactable = reason.Length == 0;
            confirm.interactable = accepted && reason.Length == 0;
            if (reason.Length != 0)
                feedback.text = reason;
        }

        private void Alter(int index, int direction)
        {
            if (index == 0)
                starter = !starter;
            else
            {
                int length = league.Recruitment.Rules.Choices[index - 1].Length;
                choice[index - 1] = (choice[index - 1] + direction + length) % length;
            }
            feedback.text = "";
            accepted = false;
            Refresh();
        }

        private Choice CurrentChoice() => new(choice[0], choice[1], choice[2], choice[3], choice[4]);

        private void Submit()
        {
            if (member == null || !renewing || !offer.interactable)
                return;
            accepted = league.ContractMarket.TryOfferRenewal(member, date, CurrentChoice(), starter);
            feedback.text = accepted ? "选手接受报价，请确认签约。" : "选手拒绝了报价。";
            if (!accepted)
                changed();
            Refresh();
        }

        private void Confirm()
        {
            if (member == null || !confirm.interactable)
                return;
            if (renewing)
            {
                if (!accepted || !league.ContractMarket.TryRenew(member, date, CurrentChoice(), starter))
                    return;
                accepted = false;
                Refresh();
            }
            else
            {
                if (!league.ContractMarket.TryBuy(listing, date))
                    return;
                string name = member.Draft.PlayerIdentity.Nickname;
                if (page > 0 && league.ContractMarket.Listings(date).Count <= page * PageSize)
                    page--;
                Select(null, null);
                feedback.text = $"{name} 已携原合同加入替补。";
            }
            changed();
        }

        private static string Money(long amount) => LegacyTitleGameSettings.FormatMoney(amount);

        private Button Button(string name, Transform parent, string title, Action click, float x, float y, float right, float top)
        {
            var rect = Rect(name, parent, x, y, right, top);
            var image = Tint(rect, new Color(0.16f, 0.23f, 0.34f));
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => click());
            Label("Label", rect, title, 17, 0.02f, 0, 0.98f, 1, TextAnchor.MiddleCenter);
            return button;
        }

        private Text Label(string name, Transform parent, string title, int size, float x, float y, float right, float top,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var label = Rect(name, parent, x, y, right, top).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = Color.white;
            label.supportRichText = label.raycastTarget = false;
            label.alignment = anchor;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            label.text = title;
            return label;
        }

        private static Image Tint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float right, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Clear(Transform list)
        {
            for (int index = list.childCount - 1; index >= 0; index--)
            {
                var row = list.GetChild(index).gameObject;
                row.SetActive(false);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(row);
                else
                    UnityEngine.Object.DestroyImmediate(row);
            }
        }
    }
}
