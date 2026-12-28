using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Sale = ESportsClub.Club.LegacyOpeningLeague.SavedOutgoingSale;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningOutgoingSaleTable
    {
        private static readonly (string Key, string Chinese, string English)[] Columns =
        {
            ("date", "日期", "Date"), ("name", "选手", "Player"), ("clubin", "转入俱乐部", "To"),
            ("clubout", "转出俱乐部", "From"), ("fee", "费用", "Fee")
        };

        private LegacyOpeningLeague league;
        private readonly Action<Member> openProfile;
        private readonly RectTransform viewport, content, list, source;
        private readonly Transform headings;
        private readonly ScrollRect scroll;
        private readonly List<RectTransform> rows = new();
        private Sale[] sales;
        private string sortedColumn;
        private bool ascending;

        internal LegacyOpeningOutgoingSaleTable(RectTransform viewport, Font font,
            Action<Member> openProfile)
        {
            this.viewport = viewport;
            this.openProfile = openProfile;
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_player_sale_history");
            content = (RectTransform)UnityEngine.Object.Instantiate(prefab, viewport, false).transform;
            foreach (var text in content.GetComponentsInChildren<Text>(true))
                text.font = font;
            headings = content.Find("title");
            foreach (var (key, _, _) in Columns)
            {
                var field = headings.Find(key);
                field.GetComponent<Button>().onClick.AddListener(() => Sort(key));
            }
            list = (RectTransform)content.Find("TeamMember");
            source = (RectTransform)list.Find("Item");
            source.gameObject.SetActive(false);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
        }

        internal void Show(LegacyOpeningLeague state, IEnumerable<Sale> batch)
        {
            // The inbox reuses this table across career slots, even for receipts on the same date.
            league = state;
            sales = batch.ToArray();
            foreach (var (key, chinese, english) in Columns)
                headings.Find(key).GetComponent<Text>().text = Localize(chinese, english);
            string names = string.Join(Localize("，", ", "), sales.Select(sale => league.SoldPlayerProfile(sale).Draft.PlayerIdentity.Name));
            content.Find("description").GetComponent<Text>().text = Localize(
                sales.Length == 1 ? $"选手{names}已成功交易，祝这名选手在新战队一切顺利。" :
                    $"选手{names}已成功交易，希望他们在新的战队中能有更好的发展。",
                sales.Length == 1 ? $"{names} has transferred. We wish them well at their new club." :
                    $"{names} have transferred. We wish them all the best.");
            sortedColumn = null;
            Sort("date");
        }

        private void Sort(string column)
        {
            Func<Sale, object> getValue = column switch
            {
                "date" => item => item.closedTicks,
                "name" => item => league.SoldPlayerProfile(item).Draft.PlayerIdentity.Nickname,
                "clubin" => item => league.GetMatchTeam(item.buyerId).Name,
                "clubout" => _ => league.PlayerTeam.Name,
                "fee" => item => item.price,
                _ => throw new ArgumentOutOfRangeException(nameof(column))
            };
            ascending = sortedColumn != column || !ascending;
            sortedColumn = column;
            sales = (ascending ? sales.OrderBy(getValue) : sales.OrderByDescending(getValue)).ToArray();
            foreach (Transform header in headings)
            {
                var arrow = header.GetChild(0);
                arrow.gameObject.SetActive(header.name == column);
                arrow.localEulerAngles = new Vector3(0, 0, ascending ? 90 : -90);
            }

            for (int i = 0; i < sales.Length; i++)
            {
                if (i == rows.Count)
                    rows.Add(UnityEngine.Object.Instantiate(source, list, false));
                Bind(rows[i], sales[i], i);
                rows[i].gameObject.SetActive(true);
            }
            for (int i = sales.Length; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);
            RefreshLayout();
        }

        internal void RefreshLayout()
        {
            float scale = Mathf.Clamp(viewport.rect.width / content.rect.width, 0.01f, 1f);
            content.localScale = Vector3.one * scale;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        private void Bind(RectTransform row, Sale sale, int index)
        {
            var player = league.SoldPlayerProfile(sale);
            var buyer = league.GetMatchTeam(sale.buyerId);
            var palette = league.IdentityEditConfig.Colors;
            row.Find("date").GetComponent<Text>().text = LegacyTitleGameSettings.FormatDate(new DateTime(sale.closedTicks));
            row.Find("nickName").GetComponent<Text>().text = player.Draft.PlayerIdentity.Nickname;
            row.Find("price").GetComponent<Text>().text = LegacyTitleGameSettings.FormatMoney(sale.price);
            row.Find("clubiconin").GetComponent<LegacyClubBadgeView>().ShowNamedBadge(buyer.Name, buyer.BadgeFigure, palette);
            row.Find("clubiconout").GetComponent<LegacyClubBadgeView>().ShowNamedBadge(league.PlayerTeam.Name, league.PlayerTeam.BadgeFigure, palette);
            row.GetComponent<Image>().color = new Color(0.3254902f, 0.34509805f, 0.43137255f, index % 2 == 0 ? 0.18f : 0.25f);
            var button = row.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => openProfile(player));
        }
    }
}
