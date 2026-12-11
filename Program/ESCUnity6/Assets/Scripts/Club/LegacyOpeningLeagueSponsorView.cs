using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningLeagueSponsorView
    {
        private readonly RectTransform root;
        private readonly Text status, settlement;
        private readonly Button[] contracts = new Button[6];
        private readonly Button claim;
        private readonly Action changed;
        private LegacyOpeningLeague league;
        private DateTime day;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningLeagueSponsorView(Transform parent, Font font, Action changed, Action back, Action close)
        {
            this.changed = changed;
            root = Rect("League Sponsors", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.038f, 0.06f, 0.88f);
            var panel = Rect("League Sponsor Panel", root, new Vector2(0.15f, 0.15f), new Vector2(0.85f, 0.85f));
            panel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.15f, 0.23f);
            Label("League Sponsor Heading", panel, font, "商业经营 · 联赛赞助", 28,
                new Vector2(0.06f, 0.85f), new Vector2(0.60f, 0.97f), TextAnchor.MiddleLeft);
            AddButton("Open Cup Sponsors", panel, font, "杯赛赞助", new Vector2(0.64f, 0.86f),
                new Vector2(0.80f, 0.95f), () => back());
            AddButton("Close League Sponsors", panel, font, "关闭", new Vector2(0.83f, 0.86f),
                new Vector2(0.94f, 0.95f), () => close());
            status = Label("League Sponsor Status", panel, font, "", 19, new Vector2(0.06f, 0.68f),
                new Vector2(0.94f, 0.83f), TextAnchor.MiddleLeft);

            for (int i = 0; i < contracts.Length; i++)
            {
                int index = i;
                float x = i % 2 == 0 ? 0.06f : 0.52f;
                float y = 0.56f - (i / 2) * 0.135f;
                contracts[i] = AddButton($"Sign League Sponsor {i}", panel, font, "",
                    new Vector2(x, y), new Vector2(x + 0.42f, y + 0.11f), () => Sign(index));
            }

            settlement = Label("League Sponsor Settlement", panel, font, "", 18, new Vector2(0.06f, 0.06f),
                new Vector2(0.66f, 0.22f), TextAnchor.MiddleLeft);
            claim = AddButton("Claim League Sponsor Payment", panel, font, "确认领取", new Vector2(0.72f, 0.09f),
                new Vector2(0.94f, 0.19f), Claim);
            Close();
        }

        internal void BindBusinessTabs(Font font, Action publicity, Action endorsements)
        {
            var panel = root.GetChild(0);
            AddButton("Open Business Publicity", panel, font, "公关推广", new Vector2(0.48f, 0.86f),
                new Vector2(0.62f, 0.95f), () => publicity());
            AddButton("Open Business Endorsements", panel, font, "投资代言", new Vector2(0.32f, 0.86f),
                new Vector2(0.46f, 0.95f), () => endorsements());
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            day = date.Date;
            league.LeagueSponsors.Advance(day);
            Refresh();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private void Refresh()
        {
            var sponsors = league.LeagueSponsors;
            var active = sponsors.ContractOn(day);
            var available = sponsors.OffersOn(day);
            status.text = active.Offer == null ? "待签约 · 签约时领取首期赞助款"
                : day <= active.Ends
                    ? FormattableString.Invariant($"{active.Offer.Name} · 合约至 {LegacyTitleGameSettings.FormatDate(active.Ends)}")
                    : FormattableString.Invariant($"{active.Offer.Name} · 合约已于 {LegacyTitleGameSettings.FormatDate(active.Ends)} 到期");
            for (int i = 0; i < contracts.Length; i++)
            {
                bool visible = i < available.Count;
                contracts[i].gameObject.SetActive(visible);
                if (visible)
                {
                    var offer = available[i];
                    contracts[i].GetComponentInChildren<Text>().text = FormattableString.Invariant(
                        $"签约 {offer.Name} · {offer.Months} 个月 · {LegacyTitleGameSettings.FormatMoney(sponsors.SigningAmount(offer))}");
                }
            }

            var next = sponsors.Pending(day).FirstOrDefault();
            bool pending = next.contract > 0;
            claim.gameObject.SetActive(pending);
            var payment = pending ? next : sponsors.LastPayment(day);
            if (payment.contract == 0)
            {
                settlement.text = "暂无联赛赞助款";
                return;
            }
            string kind = payment.kind switch
            {
                LegacyOpeningLeagueSponsors.Funding.Signing => "签约款",
                LegacyOpeningLeagueSponsors.Funding.Promotion => "赛季成绩奖金",
                _ => "续季赞助款"
            };
            var date = new DateTime(payment.dayTicks);
            settlement.text = FormattableString.Invariant(
                $"{(pending ? "待领取" : "已到账")} · {kind} · {LegacyTitleGameSettings.FormatMoney(sponsors.Amount(payment))}  {LegacyTitleGameSettings.FormatShortDate(date)}");
        }

        private void Sign(int index)
        {
            var sponsors = league.LeagueSponsors;
            var available = sponsors.OffersOn(day);
            if (index >= available.Count || !sponsors.TrySign(available[index].Key, day))
                return;
            Refresh();
            changed();
        }

        private void Claim()
        {
            var sponsors = league.LeagueSponsors;
            var payment = sponsors.Pending(day).FirstOrDefault();
            if (!sponsors.TryClaim(payment, day))
                return;
            Refresh();
            changed();
        }
    }
}
