using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningBusinessView
    {
        private readonly RectTransform root;
        private readonly Text heading, score;
        private readonly Button leagueSponsorTab;
        private readonly Text[] status = new Text[LegacyOpeningCupSponsors.SlotCount];
        private readonly Button[] select = new Button[LegacyOpeningCupSponsors.SlotCount];
        private readonly Button[,] offerButtons = new Button[LegacyOpeningCupSponsors.SlotCount, 3];
        private readonly int[,] offerIds = new int[LegacyOpeningCupSponsors.SlotCount, 3];
        private readonly Action changed;
        private LegacyOpeningLeague league;
        private Fixture fixture;
        private DateTime day;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningBusinessView(Transform parent, Font font, Action changed, Action close, Action openLeague)
        {
            this.changed = changed;
            root = Rect("Business Sponsors", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.038f, 0.06f, 0.88f);
            var panel = Rect("Business Sponsor Panel", root, new Vector2(0.15f, 0.15f), new Vector2(0.85f, 0.85f));
            panel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.15f, 0.23f);
            heading = Label("Business Sponsor Heading", panel, font, "", 28,
                new Vector2(0.06f, 0.85f), new Vector2(0.61f, 0.97f), TextAnchor.MiddleLeft);
            score = Label("Business Sponsor Score", panel, font, "", 18,
                new Vector2(0.06f, 0.75f), new Vector2(0.94f, 0.86f), TextAnchor.MiddleLeft);
            AddButton("Close Business", panel, font, "关闭", new Vector2(0.83f, 0.86f), new Vector2(0.94f, 0.95f),
                () => close());
            leagueSponsorTab = AddButton("Open League Sponsors", panel, font, "联赛赞助", new Vector2(0.64f, 0.86f),
                new Vector2(0.80f, 0.95f), () => openLeague());

            for (int i = 0; i < LegacyOpeningCupSponsors.SlotCount; i++)
            {
                int slot = i;
                float x = i == 0 ? 0.06f : 0.515f;
                var card = Rect($"Sponsor Contract {i}", panel, new Vector2(x, 0.10f), new Vector2(x + 0.425f, 0.72f));
                card.gameObject.AddComponent<Image>().color = new Color(0.14f, 0.21f, 0.30f);
                status[i] = Label($"Sponsor Status {i}", card, font, "", 19, new Vector2(0.06f, 0.77f),
                    new Vector2(0.94f, 0.97f), TextAnchor.MiddleLeft);
                select[i] = AddButton($"Select Cup Sponsor {i}", card, font, "", new Vector2(0.06f, 0.45f),
                    new Vector2(0.94f, 0.67f), () => Choose(slot));
                for (int j = 0; j < offerButtons.GetLength(1); j++)
                {
                    int offer = j;
                    float y = 0.56f - 0.19f * j;
                    offerButtons[i, j] = AddButton($"Sign Cup Sponsor {i} {j}", card, font, "",
                        new Vector2(0.06f, y), new Vector2(0.94f, y + 0.15f), () => Sign(slot, offer));
                }
            }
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

        internal void Show(LegacyOpeningLeague state, DateTime date, Fixture cup)
        {
            league = state;
            day = date.Date;
            fixture = cup;
            leagueSponsorTab.gameObject.SetActive(cup == null);
            league.CupSponsors.ProcessDay(day);
            Refresh();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private void Refresh()
        {
            var sponsors = league.CupSponsors;
            heading.text = fixture == null ? "商业经营 · 杯赛赞助" : league.GetCupMatchLabels(fixture).Name + " · 赞助";
            score.text = FormattableString.Invariant($"赞助积分  {sponsors.Score(day)}");
            for (int i = 0; i < LegacyOpeningCupSponsors.SlotCount; i++)
            {
                var contract = sponsors.Active(i);
                var available = sponsors.Offers(i);
                status[i].text = contract.Offer == null ? $"赞助合同 {i + 1} · 待签约"
                    : $"{contract.Offer.Name} · 剩余 {contract.Remaining} 场杯赛";
                bool canChoose = fixture != null && contract.Offer != null;
                select[i].gameObject.SetActive(canChoose);
                if (canChoose)
                {
                    var terms = sponsors.Terms(contract.Offer, fixture);
                    bool selected = sponsors.Selected(fixture) == i;
                    string detail = terms.Rank > 0 && terms.Cash > 0
                        ? FormattableString.Invariant($"前 {terms.Rank} 名  {LegacyTitleGameSettings.FormatMoney(terms.Cash)}") : "本赛事无赞助奖金";
                    select[i].GetComponentInChildren<Text>().text = $"{(selected ? "已选" : "选择")} · {detail}";
                    select[i].interactable = sponsors.CanSelect(fixture);
                }
                for (int j = 0; j < offerButtons.GetLength(1); j++)
                {
                    var button = offerButtons[i, j];
                    bool visible = contract.Offer == null && j < available.Count;
                    button.gameObject.SetActive(visible);
                    if (!visible)
                        continue;
                    var offer = available[j];
                    offerIds[i, j] = offer.Id;
                    button.GetComponentInChildren<Text>().text = FormattableString.Invariant(
                        $"签约  {offer.Name} · {offer.Uses} 场杯赛");
                }
            }
        }

        private void Sign(int slot, int offer)
        {
            if (!league.CupSponsors.TrySign(slot, offerIds[slot, offer], day))
                return;
            Refresh();
            changed();
        }

        private void Choose(int slot)
        {
            var sponsors = league.CupSponsors;
            if (!sponsors.TrySelect(fixture, sponsors.Selected(fixture) == slot ? -1 : slot))
                return;
            Refresh();
            changed();
        }

        internal static Button AddButton(string name, Transform parent, Font font, string caption, Vector2 min,
            Vector2 max, UnityAction click)
        {
            var target = Rect(name, parent, min, max);
            var image = target.gameObject.AddComponent<Image>();
            image.color = new Color(0.21f, 0.32f, 0.44f);
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            Label("Label", target, font, caption, 18, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
