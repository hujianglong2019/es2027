using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Catalog = ESportsClub.Club.LegacyOpeningFacilityCatalog;
using Construction = ESportsClub.Club.LegacyOpeningConstruction;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFacilityView
    {
        private static (string Prefab, string Section) Panel(string id) => id switch
        {
            Catalog.Home => ("home", null),
            Catalog.TrainingRoom => ("training_room", null),
            "BedRoom" => ("rest_room", null),
            "EntertainmentRoom" => ("entertainment_room", null),
            "Gym" => ("gym", null),
            "DiningRoom" => ("dining_room", null),
            "HealthCenter" => ("health_center", "TabInfo"),
            "Media" => ("media_room", "UIPublicityBase"),
            "PeripheralProducts" => ("peripheral_room", "HomePanel"),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        private static Text Copy(Transform root, string path) => root.Find(path).GetComponent<Text>();

        private static void Fit(Text text)
        {
            text.resizeTextMaxSize = Math.Max(16, text.fontSize);
            text.resizeTextMinSize = 13;
            text.resizeTextForBestFit = true;
            text.raycastTarget = false;
        }

        private static void Position(RectTransform item, int index, float stride)
        {
            item.anchorMin = item.anchorMax = item.pivot = new Vector2(.5f, 1);
            // Width differs from the ScrollRect by the reserved scrollbar gutter.
            item.anchoredPosition = new Vector2(-6, -index * stride);
        }

        private void InitNavigation()
        {
            Fit(title);
            var bar = card.Find("UINavBar");
            var template = (RectTransform)bar.Find("Item");
            var scroll = bar.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.content.sizeDelta = new Vector2(0, 87 * Catalog.Rooms.Length - 10);
            scroll.content.anchoredPosition = Vector2.zero;
            foreach (var room in Catalog.Rooms)
            {
                string id = room.Id;
                var item = UnityEngine.Object.Instantiate(template, scroll.content, false);
                item.name = "Room " + id;
                item.Find("Text Pro").gameObject.SetActive(false);
                var caption = Copy(item, "Name");
                Fit(caption);
                caption.horizontalOverflow = HorizontalWrapMode.Wrap;
                var button = item.GetComponent<Button>();
                button.interactable = true;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    if (IsOpen && !confirmation.activeSelf)
                        OpenRoom(id);
                });
                navigation.Add(id, item);
                item.gameObject.SetActive(true);
            }
        }

        private void RefreshNavigation(Construction model)
        {
            Copy(card, "UINavBar/Title/Text").text = Localize("俱乐部", "Club");
            int home = model.GetLevel(Catalog.Home);
            int position = 0;
            bool Locked(string id) => id != Catalog.Home && home < model.Catalog.UnlockLevel(id);
            // The original navigation lists completed rooms first, then available sites, then locked rooms.
            foreach (var room in Catalog.Rooms.OrderBy(row => model.GetLevel(row.Id) > 0 ? 0 : Locked(row.Id) ? 2 : 1))
            {
                string id = room.Id;
                var item = navigation[id];
                Position(item, position++, 87);
                bool locked = Locked(id);
                bool building = model.Active?.Quote.RoomId == id;
                int level = model.GetLevel(id);
                item.GetComponent<Image>().color = locked ? new Color32(145, 76, 90, 46) : new Color32(79, 85, 113, 46);
                Copy(item, "Name").text = id == "PeripheralProducts" ? Localize("周边室", "Merch room") : Catalog.DisplayName(id);
                item.Find("Select").gameObject.SetActive(id == current);
                item.Find("Lock").gameObject.SetActive(locked);
                item.Find("Build").gameObject.SetActive(building);
                var pips = item.Find("Level");
                pips.gameObject.SetActive(!locked);
                for (int i = 0; i < pips.childCount; i++)
                {
                    var slot = pips.GetChild(i);
                    slot.gameObject.SetActive(i < model.Catalog.MaxLevel(id));
                    var fill = slot.Find("Image");
                    fill.gameObject.SetActive(i < level || building && i == level);
                    fill.GetComponent<Image>().color = building && i == level ?
                        new Color32(255, 173, 111, 255) : new Color32(94, 107, 169, 255);
                }
            }
        }

        private void RefreshRoom(Construction model)
        {
            var page = pages[current];
            int level = model.GetLevel(current);
            int home = model.GetLevel(Catalog.Home);
            var quote = model.GetQuote(current);
            var next = page.Find("LevelUp");
            bool isBase = current == Catalog.Home;
            bool building = model.Active?.Quote.RoomId == current;
            bool full = quote.Level == 0;
            var icon = page.Find("Info/HomeImage").GetComponent<Image>();
            icon.sprite = RoomIcon(model, current, home, level);
            icon.preserveAspect = true;
            Copy(page, "Info/HomeDesc").text = Description(model, current, home);
            next.gameObject.SetActive(!full);
            if (isBase)
            {
                var summary = (RectTransform)page.Find("Info");
                summary.anchoredPosition = new Vector2(full ? 0 : -334, -224);
                summary.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, full ? 700 : 413);
                Copy(summary, "HomeDesc").rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, full ? 670 : 371);
                ShowSummary(model, page, home);
                if (!full)
                {
                    Copy(next, "Unlock/Text").text = Localize("解锁", "Unlocks");
                    Copy(next, "Unlock").text = string.Join("\n", model.Catalog.AvailableRooms(quote.Level)
                        .Except(model.Catalog.AvailableRooms(home)).Select(Catalog.DisplayName));
                    Copy(next, "Time/Text").text = Localize("花费时间", "Time needed");
                    Copy(next, "Cost/Text").text = Localize("花费资金", "Cost");
                }
            }
            else
            {
                var info = (RectTransform)page.Find("CurLevel");
                // UIFacilityInfoBase expands the current room to fill the former upgrade area at max level.
                info.anchoredPosition = new Vector2(246.2f, full ? 1 : 250);
                info.sizeDelta = new Vector2(556, full ? 763.79f : 280);
                Copy(info, "Text").text = Localize("信息", "Information");
                Copy(info, "LevelText").text = Localize("等级", "Level");
                Copy(info, "Level").text = level == 0 ? Localize("未建造", "Not built") : level.ToString();
                Copy(info, "FuncText").text = Localize("效果", "Effect");
                Copy(info, "Func").text = level == 0 ? "–" : RoomEffect(model, current, level);
                Copy(info, "FeeText").text = Localize("每月维护费", "Monthly upkeep");
                Copy(info, "Fee").text = Currency(model.MonthlyFee(current));
                if (!full)
                {
                    var captions = next.Cast<Transform>().Where(child => child.name == "Text")
                        .OrderByDescending(child => ((RectTransform)child).anchoredPosition.y).ToArray();
                    captions[0].GetComponent<Text>().text = Localize("花费时间", "Time needed");
                    captions[1].GetComponent<Text>().text = Localize("花费资金", "Cost");
                    Copy(next, "FeeText").text = Localize("每月维护费", "Monthly upkeep");
                    Copy(next, "Fee").text = Currency(quote.Terms.MonthlyFee);
                    Copy(next, "FuncText").text = Localize("效果", "Effect");
                    Copy(next, "Func").text = RoomEffect(model, current, quote.Level);
                }
            }
            if (full)
                return;

            Copy(next, "Level").text = (building, level) switch
            {
                (true, 0) => Localize("正在建造 1 级", "Building level 1"),
                (true, _) => Localize($"正在升至 {quote.Level} 级", $"Upgrading to level {quote.Level}"),
                (false, 0) => Localize("建造 1 级", "Build level 1"),
                _ => Localize($"升到等级 {quote.Level}", $"Upgrade to level {quote.Level}")
            };
            Copy(next, "Time").text = Duration(quote.Terms.Days);
            Copy(next, "Cost").text = Currency(quote.Terms.Price);
            var reason = Copy(next, "DisableText");
            reason.text = building ? "" : quote.Requirement;
            if (!isBase)
                reason.rectTransform.anchoredPosition = new Vector2(-104, reason.rectTransform.anchoredPosition.y);
            foreach (string path in new[] { "BtnBuild", "BtnLevelUp" })
            {
                var action = next.Find(path);
                if (action == null)
                    continue;
                bool build = path == "BtnBuild";
                action.gameObject.SetActive(!building && build == (level == 0));
                action.GetComponent<Button>().interactable = quote.IsAvailable;
                Copy(action, "Text").text = build ? Localize("建造", "Build") : Localize("升级", "Upgrade");
            }
            Progress(next.Find("slider"), building ? model.Active : null);
        }

        private void Progress(Transform bar, Construction.Project project)
        {
            bar.gameObject.SetActive(project != null);
            if (project == null)
                return;
            int days = Math.Max(0, (project.CompletionDay - day.Date).Days);
            float ratio = 1 - Mathf.Clamp01(days / (float)Math.Max(1, project.Quote.Terms.Days));
            var fill = (RectTransform)bar.Find("sVlue");
            fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, ((RectTransform)bar).rect.width * ratio);
            if (bar.Find("Text") is { } label)
            {
                var rect = (RectTransform)label;
                var clock = (RectTransform)bar.Find("Image");
                clock.anchoredPosition = new Vector2(-213, 0);
                rect.anchoredPosition = new Vector2(16, 0);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 406);
                var text = label.GetComponent<Text>();
                text.alignment = TextAnchor.MiddleCenter;
                text.text = Localize($"剩余 {Duration(days)} · {FormatDate(project.CompletionDay)} 完工",
                    $"{Duration(days)} left · Due {FormatDate(project.CompletionDay)}");
            }
        }

        private void ShowSummary(Construction model, Transform page, int level)
        {
            var list = page.Find("RoomList");
            Copy(list, "Bg/Text").text = Localize("设施名称", "Facility");
            Copy(list, "Bg/Text (1)").text = Localize("等级", "Level");
            Copy(list, "Bg/Text (2)").text = Localize("每月维护费", "Monthly upkeep");
            Copy(list, "Bg/Text (3)").text = Localize("状态", "Status");
            var scroll = list.Find("Scroll View").GetComponent<ScrollRect>();
            var rooms = Catalog.Rooms.Where(row => row.Id != Catalog.Home && model.Catalog.UnlockLevel(row.Id) <= level)
                .OrderByDescending(row => model.GetLevel(row.Id) > 0).ToArray();
            scroll.content.sizeDelta = new Vector2(0, rooms.Length * 72 - 2);
            scroll.content.anchoredPosition = Vector2.zero;
            var template = (RectTransform)list.Find("RoomItem");
            while (roster.Count < rooms.Length)
            {
                int index = roster.Count;
                var item = UnityEngine.Object.Instantiate(template, scroll.content, false);
                Position(item, index, 72);
                item.Find("Bg").GetComponent<Image>().color = new Color32(79, 85, 113, (byte)(index % 2 == 0 ? 46 : 64));
                var button = item.gameObject.GetComponent<Button>() ?? item.gameObject.AddComponent<Button>();
                button.targetGraphic = item.Find("Bg").GetComponent<Image>();
                button.targetGraphic.raycastTarget = true;
                roster.Add(item);
            }
            for (int i = 0; i < roster.Count; i++)
            {
                var row = roster[i];
                row.gameObject.SetActive(i < rooms.Length);
                if (i >= rooms.Length)
                    continue;
                string id = rooms[i].Id;
                int built = model.GetLevel(id);
                bool building = model.Active?.Quote.RoomId == id;
                Copy(row, "Name").text = Catalog.DisplayName(id);
                Copy(row, "Level").text = built.ToString();
                Copy(row, "Fee").text = Currency(model.MonthlyFee(id));
                Copy(row, "State").text = building
                    ? built == 0 ? Localize("建设中", "Building") : Localize("升级中", "Upgrading")
                    : built == 0 ? Localize("未建造", "Not built") : Localize("运营中", "In use");
                Progress(row.Find("slider"), building ? model.Active : null);
                var control = row.GetComponent<Button>();
                control.name = "Review Room " + id;
                control.onClick.RemoveAllListeners();
                control.onClick.AddListener(() => OpenRoom(id));
            }
        }

        internal static Sprite RoomIcon(Construction model, string current, int home, int level)
        {
            bool isBase = current == Catalog.Home;
            int block = isBase ? home : Math.Max(home, model.Catalog.UnlockLevel(current));
            string key = current switch
            {
                "Gym" => "GYMRoom",
                "HealthCenter" => "HealthCenterRoom",
                "Media" => "MediaRoom",
                "PeripheralProducts" => "PeripheralProductsRoom",
                _ => current
            };
            string asset = block + key + (isBase ? "" : Math.Max(1, level).ToString());
            return Resources.Load<Sprite>("Build/Facility/Icon/" + asset) ??
                throw new InvalidOperationException($"Missing preview for {asset}.");
        }

        internal static string Description(Construction model, string current, int home)
        {
            if (current == Catalog.Home)
            {
                string rooms = string.Join(Localize("、", ", "), model.Catalog.AvailableRooms(home).Select(Catalog.DisplayName));
                return Localize($"俱乐部{home}级基地\n已解锁设施：{rooms}。", $"Level {home} base\n{rooms}");
            }
            return current switch
            {
                Catalog.TrainingRoom => Localize("训练房为选手提供更好的训练条件。", "Players train more effectively in the training room."),
                "BedRoom" => Localize("休息室可以帮助选手恢复耐力。", "Players recover stamina in the rest room."),
                "EntertainmentRoom" => Localize("娱乐室让选手放松心情，缓和队内矛盾。", "The games room helps players relax and ease tensions."),
                "Gym" => Localize("健身房能帮助选手在获胜时吸引更多粉丝。", "The gym helps players attract more fans when they win."),
                "DiningRoom" => Localize("餐厅改善选手的伙食，提升获胜后的士气。", "Better meals can boost morale after a win."),
                "HealthCenter" => Localize("康复中心提供伤病治疗，帮助耐力不足的选手恢复。", "The rehab center treats injuries and helps exhausted players recover."),
                "Media" => Localize("媒体室为俱乐部开放公关推广渠道，影响不同群体对俱乐部的好感。",
                    "The media room opens up publicity channels to improve the club's reputation with different audiences."),
                "PeripheralProducts" => Localize("周边室为俱乐部提供投资代言名额。", "The merchandise room lets your club take on endorsement deals."),
                _ => throw new ArgumentOutOfRangeException(nameof(current))
            };
        }

        internal static string RoomEffect(Construction construction, string id, int level)
        {
            var (chance, gain) = construction.RoomEffect(id, level);
            return id switch
            {
                Catalog.TrainingRoom => FormatEffect(construction.GetTrainingEffect(level)),
                "BedRoom" => Localize($"{chance:0%} 概率积累 {gain:0.#} 点耐力恢复", $"{chance:0%} chance to bank {gain:0.#} stamina"),
                "EntertainmentRoom" => Localize($"{chance:0%} 概率触发调解保护，{gain:0%} 免于生气",
                    $"{chance:0%} chance of mediation, then {gain:0%} to avoid anger"),
                "Gym" => Localize($"{chance:0%} 概率增加 {gain:0%} 胜场涨粉", $"{chance:0%} chance of +{gain:0%} fans on wins"),
                "DiningRoom" => Localize($"获胜时 {chance:0%} 概率增加 {gain:0.#} 点士气", $"{chance:0%} chance of +{gain:0.#} morale on a win"),
                "HealthCenter" => Localize($"耐力不高于 3 时 {chance:0%} 概率多恢复 {(int)gain} 点",
                    $"At 3 stamina or below, {chance:0%} chance to recover {(int)gain} extra"),
                "PeripheralProducts" => EndorsementSlots(LegacyOpeningEndorsements.SlotLevels.Count(required => required <= level)),
                "Media" => Channels(LegacyOpeningPublicity.Platforms.Count(platform => platform.RequiredLevel <= level)),
                _ => throw new ArgumentOutOfRangeException(nameof(id))
            };

            static string Channels(int count) =>
                Localize($"可使用 {count} 个公关推广渠道", count == 1 ? "1 publicity channel available" : $"{count} publicity channels available");
        }
    }
}
