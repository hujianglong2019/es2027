using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFreeMarketView
    {
        private static readonly Color Panel = new(0.10f, 0.15f, 0.23f);
        private static readonly Color ButtonColor = new(0.16f, 0.23f, 0.34f);
        private static readonly Color Highlight = new(0.18f, 0.38f, 0.53f);
        private static readonly Color Muted = new(0.69f, 0.77f, 0.86f);
        private static readonly string[] Roles = { "上路", "打野", "中路", "下路", "辅助" };

        private readonly RectTransform root, candidateViewport, candidates, reserves, contract;
        private readonly ScrollRect candidateScroll;
        private readonly Font font;
        private readonly Action changed;
        private readonly Text count, details, total, status;
        private readonly Text[] clauses = new Text[5];
        private readonly Button negotiate, sign, listedTransfers, renewals;
        private readonly int[] options = new int[5];
        private LegacyOpeningLeague league;
        private LegacyOpeningRecruitment.Candidate selected;
        private DateTime date;
        private bool negotiated;
        private LegacyOpeningTransferHistoryView history;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningFreeMarketView(Transform parent, Font font, Action changed, Action closed,
            Action openTransfers, Action openRenewals)
        {
            this.font = font;
            this.changed = changed;
            root = Rect("Club Free Market", parent, 0, 0, 1, 1);
            root.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.88f);
            var panel = Rect("Market Panel", root, 0.07f, 0.09f, 0.93f, 0.91f);
            panel.gameObject.AddComponent<Image>().color = Panel;
            Label("Market Heading", panel, "转会中心 · 自由市场", 27, 0.025f, 0.9f, 0.33f, 0.98f);
            listedTransfers = Button("Open Listed Transfers", panel, "挂牌转会", openTransfers, 0.35f, 0.90f, 0.48f, 0.96f);
            renewals = Button("Open Contract Renewals", panel, "合同续约", openRenewals, 0.50f, 0.90f, 0.63f, 0.96f);
            Button("Open Transfer History", panel, "转会历史", OpenHistory, 0.65f, 0.90f, 0.78f, 0.96f);
            count = Label("Roster Count", panel, "", 15, 0.79f, 0.9f, 0.86f, 0.98f);
            Button("Close Free Market", panel, "返回考察", closed, 0.87f, 0.9f, 0.975f, 0.96f);

            Label("Available Heading", panel, "自由选手", 19, 0.025f, 0.81f, 0.30f, 0.9f).color = Muted;
            Label("Reserve Heading", panel, "俱乐部替补 · 点击换入推荐位置", 17, 0.025f, 0.41f, 0.39f, 0.48f).color = Muted;
            candidateViewport = Rect("Free Player Viewport", panel, 0.025f, 0.49f, 0.38f, 0.81f);
            candidateViewport.gameObject.AddComponent<RectMask2D>();
            candidateViewport.gameObject.AddComponent<Image>().color = Color.clear;
            candidates = Rect("Free Players", candidateViewport, 0f, 1f, 1f, 1f);
            candidates.pivot = Vector2.up;
            candidateScroll = candidateViewport.gameObject.AddComponent<ScrollRect>();
            candidateScroll.viewport = candidateViewport;
            candidateScroll.content = candidates;
            candidateScroll.horizontal = false;
            candidateScroll.movementType = ScrollRect.MovementType.Clamped;
            candidateScroll.scrollSensitivity = 35f;
            reserves = Rect("Signed Reserves", panel, 0.025f, 0.065f, 0.38f, 0.41f);

            contract = Rect("Free Agent Contract", panel, 0.41f, 0.065f, 0.975f, 0.87f);
            details = Label("Candidate Details", contract, "", 21, 0, 0.84f, 1, 1);
            string[] terms = { "月薪", "合同赛季", "违约金", "签字费", "胜场奖金" };
            for (int i = 0; i < clauses.Length; i++)
            {
                int index = i;
                float top = 0.80f - i * 0.097f;
                Label("Clause " + i, contract, terms[i], 18, 0, top - 0.08f, 0.38f, top);
                Button("Previous Clause " + i, contract, "‹", () => Change(index, -1), 0.38f, top - 0.08f, 0.47f, top);
                clauses[i] = Label("Contract Value " + i, contract, "", 18, 0.48f, top - 0.08f, 0.89f, top, TextAnchor.MiddleCenter);
                Button("Next Clause " + i, contract, "›", () => Change(index, 1), 0.91f, top - 0.08f, 1, top);
            }

            total = Label("Signing Summary", contract, "", 18, 0, 0.25f, 1, 0.332f);
            status = Label("Market Status", panel, "", 17, 0.41f, 0.035f, 0.975f, 0.13f);
            status.color = Muted;
            negotiate = Button("Submit Free Agent Offer", contract, "提交报价", Negotiate, 0, 0.13f, 0.46f, 0.23f);
            sign = Button("Confirm Free Agent Signing", contract, "确认签约", Sign, 0.54f, 0.13f, 1, 0.23f);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            league = state;
            date = day.Date;
            selected = league.Recruitment.Market(date).FirstOrDefault();
            Array.Clear(options, 0, options.Length);
            negotiated = false;
            status.text = league.NeedsStartingPlayers ? "战队需要最少5人" : "";
            listedTransfers.interactable = league.GameType == LegacyOpeningConfig.Game.MOBA;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Refresh();
        }

        internal void Close()
        {
            history?.Close();
            root.gameObject.SetActive(false);
        }

        private void OpenHistory()
        {
            history ??= new LegacyOpeningTransferHistoryView(root, font);
            history.Show(league, date);
        }

        private LegacyOpeningRecruitment.Choice Choice() => new(options[0], options[1], options[2], options[3], options[4]);

        private void Refresh()
        {
            var market = league.Recruitment;
            var available = market.Market(date);
            count.text = $"队员 {league.AllPlayerMembers.Count()}/{LegacyOpeningRecruitment.RosterLimit}";
            Clear(candidates);
            int candidateRows = Math.Max(5, available.Count);
            candidates.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, candidateViewport.rect.height * candidateRows / 5f);
            for (int i = 0; i < available.Count; i++)
            {
                var candidate = available[i];
                var player = candidate.Player;
                Row(candidates, "Free Agent", $"{player.PlayerIdentity.Nickname}  ·  {Role(player)}", i,
                    () => Select(candidate), candidate == selected, rowCount: candidateRows);
            }

            Clear(reserves);
            for (int i = 0; i < league.Reserves.Count; i++)
            {
                var reserve = league.Reserves[i];
                Row(reserves, "Start Reserve", $"{reserve.Draft.PlayerIdentity.Nickname}  ·  {Role(reserve.Draft)}" +
                    $"  ·  {Dollars(league.SalaryOn(reserve, date))}/月", i, () => Promote(reserve), enabled: league.RunningMobaDraft == null && league.SalaryOn(reserve, date) > 0);
            }

            contract.gameObject.SetActive(selected != null);
            if (selected == null)
                return;

            var draft = selected.Player;
            details.text = $"{draft.PlayerIdentity.Nickname}  ·  {Role(draft)}\n" +
                $"{draft.PlayerIdentity.Nation} · {draft.PlayerIdentity.Region}  |  能力 {draft.GetOverallRating(league.RatingMagnification):0.0}";
            if (selected.ScoutKnowledge is { } knowledge)
                details.text += $"\n球探了解加成 · 当前 {knowledge.Current:P0} · 潜力 {knowledge.Potential:P0}";
            var offer = market.Quote(selected, date, Choice());
            clauses[0].text = Dollars(offer.Terms.MonthlySalary);
            clauses[1].text = $"{offer.Terms.Seasons} 赛季 · {offer.Terms.EndDate:yyyy-MM-dd} 到期";
            clauses[2].text = Dollars(offer.Terms.Penalty);
            clauses[3].text = Dollars(offer.SigningFee);
            clauses[4].text = Dollars(offer.Terms.MatchBonus);
            total.text = $"替补合同 · 转会费 $0 · 无比赛奖金\n账户 {Dollars(league.Balance)}  |  签约即付 {Dollars(offer.SigningFee)}";
            bool usable = !market.IsFull && league.RunningMobaDraft == null;
            negotiate.interactable = usable;
            sign.interactable = usable && negotiated && offer.Accepted && market.CanAfford(offer);
            if (market.IsFull)
                status.text = "队伍已达 10 人，仍可查看球员。";
        }

        private void Change(int clause, int direction)
        {
            int count = league.Recruitment.Rules.Choices[clause].Length;
            options[clause] = (options[clause] + count + direction) % count;
            negotiated = false;
            status.text = "";
            Refresh();
        }

        private void Select(LegacyOpeningRecruitment.Candidate player)
        {
            selected = player;
            Array.Clear(options, 0, options.Length);
            negotiated = false;
            status.text = "";
            Refresh();
        }

        private void Negotiate()
        {
            var offer = league.Recruitment.Quote(selected, date, Choice());
            negotiated = offer.Accepted;
            status.text = !offer.Accepted ? "选手拒绝了这份报价。" :
                league.Recruitment.CanAfford(offer) ? "选手已接受报价。确认后立即加入俱乐部。" : "选手已接受报价，但账户余额不足。";
            Refresh();
        }

        private void Sign()
        {
            if (!negotiated || selected == null)
                return;
            string name = selected.Player.PlayerIdentity.Nickname;
            bool fillsStartingSlot = league.NeedsStartingPlayers;
            if (!league.Recruitment.TrySign(selected, date, Choice()))
                return;
            Select(league.Recruitment.Market(date).FirstOrDefault());
            status.text = fillsStartingSlot ? $"{name} 已签约并加入首发名单。" : $"{name} 已签约并加入替补名单。";
            changed();
        }

        private void Promote(LegacyOpeningLeague.LeagueMember reserve)
        {
            int slot = RoleIndex(reserve.Draft);
            if (slot >= league.PlayerTeam.Members.Count)
                return;
            var outgoing = league.PlayerTeam.Members[slot];
            if (!league.TryStartReserve(reserve, slot))
                return;
            status.text = $"{reserve.Draft.PlayerIdentity.Nickname} 已首发，{outgoing.Draft.PlayerIdentity.Nickname} 转为替补。";
            Refresh();
            changed();
        }

        private static string Dollars(long amount) => LegacyTitleGameSettings.FormatMoney(amount);

        private int RoleIndex(LegacyStarterRoster.Starter player) => league.GameType == LegacyOpeningConfig.Game.FPS
            ? player.Positions[0] switch { "EntryFragger" => 0, "Support" => 1, "Lurker" => 2, "IGL" => 3, "Sniper" => 4,
                _ => throw new InvalidOperationException("The original FPS player has no supported role.") }
            : player.Positions[0] switch
        {
            "Top" => 0, "Jungle" => 1, "Mid" => 2, "Adc" => 3, "Support" => 4,
            _ => throw new InvalidOperationException("The original MOBA player has no supported role.")
        };

        private string Role(LegacyStarterRoster.Starter player) => league.GameType == LegacyOpeningConfig.Game.FPS
            ? player.Positions[0] : Roles[RoleIndex(player)];

        private void Row(RectTransform parent, string name, string text, int index, Action click,
            bool selected = false, bool enabled = true, int rowCount = 5)
        {
            float top = 1f - (float)index / rowCount;
            var button = Button(name, parent, text, click, 0, top - 0.9f / rowCount, 1, top);
            button.interactable = enabled;
            if (selected)
                button.image.color = Highlight;
        }

        private Button Button(string name, Transform parent, string text, Action click,
            float left, float bottom, float right, float top)
        {
            var rect = Rect(name, parent, left, bottom, right, top);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = ButtonColor;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => click());
            Label("Label", rect, text, 17, 0.02f, 0, 0.98f, 1, TextAnchor.MiddleCenter);
            return button;
        }

        private Text Label(string name, Transform parent, string value, int size,
            float left, float bottom, float right, float top, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = Rect(name, parent, left, bottom, right, top).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = alignment;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static RectTransform Rect(string name, Transform parent, float left, float bottom, float right, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Clear(Transform rows)
        {
            foreach (Transform row in rows)
            {
                row.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(row.gameObject);
            }
        }
    }

    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningFreeMarketView recruitment;
        private LegacyOpeningContractMarketView contractMarketView;
        private bool returnToRenewalMail, returnToRosterListing;

        private void OpenRecruitment()
        {
            if (advancing != null || DraftOpen || recruitment?.IsOpen == true)
                return;
            recruitment ??= new LegacyOpeningFreeMarketView(transform, date.font, () =>
            {
                RefreshBalance();
                CheckpointChanged?.Invoke(currentDate);
            }, CloseRecruitment, () => OpenContractMarket(false), () => OpenContractMarket(true));
            recruitment.Show(league, currentDate);
        }

        private void OpenContractMarket(bool renew)
        {
            contractMarketView ??= new LegacyOpeningContractMarketView(transform, date.font, () =>
            {
                RefreshBalance();
                CheckpointChanged?.Invoke(currentDate);
            }, ReturnFromContractMarket);
            contractMarketView.Show(league, currentDate, renew);
        }

        private void OpenRenewalFromMail(LegacyOpeningLeague.LeagueMember player)
        {
            if (advancing != null || DraftOpen || !league.AllPlayerMembers.Contains(player))
                return;
            returnToRenewalMail = true;
            mailbox.gameObject.SetActive(false);
            OpenContractMarket(true);
            contractMarketView.SelectRenewalMember(player);
        }

        private void OpenListingFromRoster(LegacyOpeningLeague.LeagueMember player)
        {
            if (advancing != null || DraftOpen || league.OutgoingListingBlock(player, currentDate).Length != 0)
                return;
            returnToRosterListing = true;
            OpenContractMarket(true);
            contractMarketView.SelectRenewalMember(player);
            contractMarketView.OpenSelectedListing();
        }

        private void ReturnFromContractMarket()
        {
            if (returnToRosterListing)
            {
                returnToRosterListing = false;
                roster.RefreshPlayerEdits();
                return;
            }
            if (returnToRenewalMail)
            {
                returnToRenewalMail = false;
                mailbox.gameObject.SetActive(true);
                return;
            }
            recruitment?.Show(league, currentDate);
        }

        private void CloseRecruitment()
        {
            returnToRenewalMail = false;
            returnToRosterListing = false;
            contractMarketView?.Close();
            recruitment?.Close();
        }
    }
}
