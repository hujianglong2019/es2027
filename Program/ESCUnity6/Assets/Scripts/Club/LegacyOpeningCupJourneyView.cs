using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Cup = ESportsClub.Club.LegacyOpeningCupRewards.Catalog.Cup;
using World = ESportsClub.Club.LegacyOpeningWorldCup;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal sealed class CupJourneyEntry
        {
            internal readonly Cup Cup;
            internal readonly DateTime Start;
            internal readonly bool Knockout;
            internal readonly (int Year, int Rank) Best, Recent;
            internal readonly int Times;

            internal CupJourneyEntry(Cup cup, DateTime start, bool knockout, IEnumerable<(int Year, int Rank)> finishes)
            {
                (Cup, Start, Knockout) = (cup, start, knockout);
                // EMCup.CupFinish shares a semifinal history entry. Keep the exact paid rank in the ledger.
                var records = finishes.OrderBy(row => row.Year)
                    .Select(row => (row.Year, Rank: knockout && row.Rank == 4 ? 3 : row.Rank)).ToArray();
                Best = records.OrderBy(row => row.Rank).FirstOrDefault();
                Recent = records.LastOrDefault();
                Times = records.Count(row => row.Rank == Best.Rank);
            }
        }

        internal CupJourneyEntry[] CupJourneyThrough(DateTime day)
        {
            // Some imported finishes no longer have a letter or a traceable payment. Count each edition once.
            var results = new Dictionary<(int Cup, int Year), int>();
            if (OriginalManager?.cupRecords != null)
                foreach (var record in OriginalManager.cupRecords)
                {
                    var final = new DateTime(record.finalDay);
                    if (final <= day.Date)
                        results[(record.cup, final.Year)] = record.rank;
                }
            foreach (var award in CupRewards.ResultsThrough(day))
                results.TryAdd((award.CupId, award.Day.Year), award.Rank);
            // The final is visible before its next-day award. Do not advance any matches when browsing.
            foreach (var cup in CalendarCupEntries(day.Year))
                if (cup.LastDay == day.Date && cup.FinalRank() is int rank)
                    results.TryAdd((cup.Id, cup.Year), rank);

            var entries = new List<CupJourneyEntry>();
            void Add(int id, DateTime start, bool knockout)
            {
                entries.Add(new CupJourneyEntry(CupNoticeDefinition(id), start, knockout,
                    results.Where(pair => pair.Key.Cup == id).Select(pair => (pair.Key.Year, pair.Value))));
            }
            foreach (var cup in GetOpeningCups(day.Year))
                Add(cup.Id, cup.FirstDay, cup.Definition.PlayoffRoundCount > 0);
            foreach (int id in GameType == LegacyOpeningConfig.Game.FPS
                ? new[] { World.FpsMidSeason, World.FpsGlobalFinals } : new[] { World.MidSeason, World.GlobalFinals })
            {
                var cup = WorldCups.Definition(id, day.Year);
                if (cup.KnockoutDates[^1].Date == day.Date)
                    foreach (var result in GetWorldCupAwardsDue(day.Date.AddDays(1)))
                        if (result.CupId == id && result.Delivery == day.Date.AddDays(1))
                            results.TryAdd((id, day.Year), result.Rank);
                Add(id, cup.FirstMatch.Date, true);
            }
            return entries.OrderBy(entry => entry.Best.Rank == 0 ? int.MaxValue : entry.Best.Rank)
                .ThenBy(entry => entry.Start).ThenBy(entry => entry.Cup.Id).ToArray();
        }
    }

    internal sealed partial class LegacyOpeningCupView
    {
        private LegacyOpeningCupJourneyView journey;
        private bool returnToJourney;

        internal void ShowJourney(LegacyOpeningLeague state, DateTime day)
        {
            league = state;
            today = day.Date;
            journey ??= new LegacyOpeningCupJourneyView((RectTransform)root.transform, title.font, Close, OpenJourneyCup);
            archivedReceipt?.Hide();
            shell.gameObject.SetActive(false);
            root.transform.SetAsLastSibling();
            root.GetComponent<Image>().color = new Color(.035f, .05f, .08f, .92f);
            root.SetActive(true);
            journey.Show(state, today);
        }

        private void OpenJourneyCup(int id)
        {
            journey.Hide();
            returnToJourney = true;
            if (World.Supports(league.GameType, id))
                ShowWorldEdition(league, today, id);
            else
                ShowEdition(league, today, league.GetOpeningCupEdition(id, today.Year));
        }

        private void CloseCupDetails()
        {
            if (!returnToJourney)
            {
                Close();
                return;
            }
            returnToJourney = false;
            world = null;
            ShowJourney(league, today);
        }
    }

    internal sealed class LegacyOpeningCupJourneyView
    {
        private static readonly string[] Tiers = { "All", "MINI", "AREA", "IC", "WORLD" };
        private static readonly Color[] Colors =
        {
            new Color32(255, 255, 255, 64), new Color32(255, 170, 70, 255),
            new Color32(120, 99, 188, 255), new Color32(196, 104, 91, 255)
        };
        private readonly RectTransform shell, page, template;
        private readonly ScrollRect scroll;
        private readonly List<RectTransform> rows = new();
        private readonly Dictionary<string, Sprite> sprites;
        private readonly Action<int> open;
        private LegacyOpeningLeague.CupJourneyEntry[] entries;
        private string filter = "All";

        internal LegacyOpeningCupJourneyView(RectTransform parent, Font font, Action close, Action<int> open)
        {
            this.open = open;
            sprites = Resources.LoadAll<Sprite>("UI/cup").ToDictionary(sprite => sprite.name);
            shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                parent, "Championship Journey", font).transform;
            shell.Find("Time").gameObject.SetActive(false);
            shell.Find("TabsBg").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Cup Journey", () => close());
            page = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/UIChampionshipJourney",
                shell, "UIChampionshipJourney", font).transform;
            page.anchoredPosition = Vector2.zero;
            scroll = page.Find("ScrollView").GetComponent<ScrollRect>();
            template = (RectTransform)page.Find("CupItem");
            template.gameObject.SetActive(false);
            foreach (var label in page.GetComponentsInChildren<Text>(true))
            {
                label.supportRichText = false;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = Mathf.Clamp(label.fontSize, 17, 25);
                label.raycastTarget = false;
            }
            // The prefab's 300-unit name extends past the 272-unit card on both sides.
            foreach (RectTransform card in template)
            {
                var name = card.Find("Name").GetComponent<Text>();
                name.rectTransform.sizeDelta = new Vector2(card.rect.width - 14, 28);
                name.resizeTextMinSize = 14;
            }
            foreach (string tier in Tiers)
            {
                var toggle = page.Find("Toggles/Toggle" + tier).GetComponent<Toggle>();
                toggle.gameObject.AddComponent<Image>().color = Color.clear;
                toggle.onValueChanged.AddListener(selected =>
                {
                    if (!selected || entries == null || filter == tier)
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    filter = tier;
                    Refresh(true);
                });
            }
        }

        internal void Hide() => shell.gameObject.SetActive(false);

        internal void Show(LegacyOpeningLeague league, DateTime day)
        {
            entries = league.CupJourneyThrough(day);
            shell.gameObject.SetActive(true);
            var size = ((RectTransform)shell.parent).rect.size;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1120f, size.y / 900f) : 1;
            shell.localScale = new Vector3(scale, scale, 1);
            shell.anchoredPosition = new Vector2(-76, -8);
            var tab = (RectTransform)shell.Find("Title");
            var heading = tab.Find("Text").GetComponent<Text>();
            heading.text = Localize("冠军之路", "Championship Journey");
            // Keep the sliced tab flush left and leave its diagonal right edge clear of the last letter.
            tab.pivot = new Vector2(0, .5f);
            tab.anchoredPosition = new Vector2(0, tab.anchoredPosition.y);
            tab.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(249.3f, Mathf.Ceil(heading.preferredWidth) + 80));
            Caption(page, "CupPoints/Text", Localize("杯赛积分", "Cup points"));
            Caption(page, "CupPoints/PointsValue", league.CupPoints.ToString(CultureInfo.InvariantCulture));
            foreach (string tier in Tiers)
            {
                var toggle = page.Find("Toggles/Toggle" + tier);
                toggle.GetComponent<Toggle>().SetIsOnWithoutNotify(filter == tier);
                Caption(toggle, "Label", tier == "All" ? Localize("全部", "All") : LegacyOpeningCupView.TierName(tier));
            }
            FitIntercontinentalFilter();
            Refresh(false);
        }

        private void FitIntercontinentalFilter()
        {
            var tier = (RectTransform)page.Find("Toggles/ToggleIC");
            var label = tier.Find("Label").GetComponent<Text>();
            label.rectTransform.offsetMin = new Vector2(64, label.rectTransform.offsetMin.y);
            // Use the gap after All. Keep the checkboxes, icons and the rightmost World filter aligned.
            float width = Mathf.Max(158, Mathf.Ceil(label.preferredWidth) + 80);
            float extra = width - tier.rect.width;
            tier.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            tier.anchoredPosition -= Vector2.right * (extra / 2);
            ((RectTransform)tier.Find("Image")).anchoredPosition -= Vector2.right * (extra / 2);
            ((RectTransform)page.Find("Toggles/ToggleAREA")).anchoredPosition -= Vector2.right * extra;
            ((RectTransform)page.Find("Toggles/ToggleMINI")).anchoredPosition -= Vector2.right * extra;
        }

        private static void Caption(Transform parent, string path, string text) =>
            parent.Find(path).GetComponent<Text>().text = text;

        private void Refresh(bool reset)
        {
            var visible = entries.Where(entry => filter == "All" || filter == entry.Cup.Type).ToArray();
            int count = (visible.Length + 2) / 3;
            float stride = template.rect.height + 10;
            for (int i = 0; i < count; i++)
            {
                if (rows.Count <= i)
                {
                    var row = UnityEngine.Object.Instantiate(template, scroll.content, false);
                    row.anchorMin = row.anchorMax = row.pivot = new Vector2(.5f, 1);
                    row.anchoredPosition = new Vector2(0, -5 - stride * i);
                    rows.Add(row);
                }
                var line = rows[i];
                line.gameObject.SetActive(true);
                for (int column = 0; column < 3; column++)
                {
                    int index = i * 3 + column;
                    var card = line.GetChild(column);
                    card.gameObject.SetActive(index < visible.Length);
                    if (index < visible.Length)
                        Bind(card, visible[index]);
                }
            }
            for (int i = count; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, stride * count);
            if (reset)
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition = Vector2.zero;
            }
        }

        private void Bind(Transform card, LegacyOpeningLeague.CupJourneyEntry entry)
        {
            var cup = entry.Cup;
            var button = card.GetComponent<Button>();
            if (button.targetGraphic == null)
            {
                var hit = card.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                button.targetGraphic = hit;
                button.transition = Selectable.Transition.None;
            }
            button.name = "Cup Journey Event " + cup.Id;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); open(cup.Id); });
            Caption(card, "Name", LegacyOpeningCupDefinition.DisplayName(cup.Name));
            card.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>("UI/cuplogo/" + cup.Icon);
            LegacyOpeningCupView.BindCupBackground(card.Find("IconBg").GetComponent<Image>(), cup.Icon);
            card.Find("Type").GetComponent<Image>().sprite = sprites["cup_" + cup.Type.ToLowerInvariant()];
            int medal = entry.Best.Rank is >= 1 and <= 3 ? entry.Best.Rank : 0;
            var trophy = card.Find("Cup").GetComponent<Image>();
            trophy.sprite = sprites["cup_" + (medal == 0 ? 4 : medal)];
            trophy.color = medal == 0 ? new Color32(0, 0, 0, 88) : Color.white;
            var glow = card.Find("Bg/BgJb").GetComponent<Image>();
            glow.gameObject.SetActive(medal != 0);
            glow.color = card.Find("Bg/BgTop").GetComponent<Image>().color = Colors[medal];
            Caption(card, "Optimal", Localize("最佳成绩", "Best"));
            Caption(card, "Recent", Localize("最近成绩", "Latest"));
            Caption(card, "Aggregate", Localize("累计成绩", "Total"));
            string Place(int rank) => rank switch
            {
                1 => Localize("冠军", "Champion"),
                2 => Localize("亚军", "Runner-up"),
                3 when !entry.Knockout => Localize("季军", "Third"),
                <= 4 => Localize("四强", "Top 4"),
                <= 8 => Localize("八强", "Top 8"),
                <= 16 => Localize("十六强", "Top 16"),
                _ => Localize("参赛", "Entered")
            };
            string Finish((int Year, int Rank) result) => result.Rank == 0 ? "—" : $"{result.Year}  {Place(result.Rank)}";
            Caption(card, "Optimal/OptimalValue", Finish(entry.Best));
            Caption(card, "Recent/RecentValue", Finish(entry.Recent));
            Caption(card, "Aggregate/AggregatelValue", medal == 0 ? "—" : $"{Place(medal)} × {entry.Times}");
        }
    }
}
