using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Entry = ESportsClub.Club.LegacyPlayerCareerStore.Entry;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerTitleSaves
    {
        private const int OriginalSlotCount = 20;
        private const float RowStride = 155f;
        private const string LoadCaption = "\u8f7d\u5165\u6e38\u620f";
        private const string Weekdays = "\u65e5\u4e00\u4e8c\u4e09\u56db\u4e94\u516d";

        private readonly Action refreshCaptions;
        private readonly GameObject root;
        private readonly LegacyPlayerCareerSaveDialog confirmation;
        private readonly ScrollRect scroll;
        private readonly Button prototype, confirm, delete;
        private readonly List<Button> rows = new();
        private IReadOnlyList<Entry> entries;
        private Action<Entry> open;
        private int selected;
        private readonly bool saving;
        private readonly Text funds, date, destinationTitle;
        private string activeFile;
        private Action cancelled;

        internal LegacyPlayerCareerTitleSaves(Transform parent, Font font, bool saving = false)
        {
            this.saving = saving;
            root = Instantiate("Title/story-saves", parent, "Player Career Title Saves", font);
            var container = (RectTransform)root.transform;
            container.anchorMin = Vector2.zero;
            container.anchorMax = Vector2.one;
            container.sizeDelta = Vector2.zero;
            string heading = saving ? "保存游戏" : LoadCaption;
            container.Find("Bg/Title").GetComponent<Text>().text = heading;

            var panel = Instantiate("Title/story-save-panel", container, "Original Story Save Cards", font).transform;
            panel.Find("Pool/Title").GetComponent<Text>().text = "\u9009\u62e9\u5b58\u6863";
            delete = Bind(panel, "Btn/BtnDelete", "Delete Player Career Save", AskDelete);
            delete.transform.Find("Text").GetComponent<Text>().text = "删除";
            var cancel = Bind(panel, "Btn/BtnBack", "Cancel Player Career Title Load", Cancel);
            cancel.gameObject.SetActive(true);
            cancel.transform.Find("Text")
                .GetComponent<Text>().text = "返回";
            confirm = Bind(panel, "Btn/BtnConfirm", "Confirm Player Career Title Load", ShowConfirmation);
            confirm.transform.Find("Text").GetComponent<Text>().text = "\u786e\u5b9a";

            scroll = panel.Find("Pool/Saves").GetComponent<ScrollRect>();
            foreach (var layout in scroll.content.GetComponents<LayoutGroup>())
                layout.enabled = false;
            prototype = scroll.content.Find("Item").GetComponent<Button>();
            prototype.gameObject.SetActive(false);

            confirmation = root.AddComponent<LegacyPlayerCareerSaveDialog>();
            confirmation.Bind(panel, font, delete);
            refreshCaptions = BindCaptions(root);
            if (saving)
            {
                root.name = "Player Career Computer Saves";
                var shade = LegacyOpeningScheduleView.Rect("Story Save Backdrop", container, Vector2.zero, Vector2.one);
                shade.SetAsFirstSibling();
                shade.gameObject.AddComponent<Image>().color = new Color(.16f, .14f, .20f, .86f);
                var bar = Instantiate("PlayerCareer/Practice/receipt_bottom", container, "Original Computer Save Footer", font);
                bar.transform.SetAsLastSibling();
                bar.transform.Find("Content/BtnBack").gameObject.SetActive(false);
                foreach (var item in bar.GetComponentsInChildren<Graphic>(true))
                    item.raycastTarget = false;
                funds = bar.transform.Find("Content/Money").GetComponent<Text>();
                date = bar.transform.Find("Content/Date").GetComponent<Text>();
                destinationTitle = panel.Find("Pool/Title").GetComponent<Text>();
                cancel.name = "Close Player Career Computer Saves";
                confirm.name = "Confirm Player Career Computer Save";
            }
            cancel.transform.SetAsLastSibling();
            Hide();
        }

        internal void ShowDestinations(IReadOnlyList<Entry> slots, LegacyPlayerCareer state, Action<Entry> write, Action cancel)
        {
            activeFile = state.SaveFileName;
            var destinations = new List<Entry> { null };
            destinations.AddRange(slots);
            Show(destinations, write, cancel);
            funds.text = state.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            date.text = LegacyTitleGameSettings.FormatDate(state.Date) + "   " +
                LegacyPlayerCareer.TimeLabel(state.Date, state.Node.id);
            destinationTitle.text =
                Localize("选择存档保存的位置", "Choose where to save");
        }

        internal bool TryBack()
        {
            if (!root.activeInHierarchy)
                return false;
            if (confirmation.Open)
                confirmation.Back();
            else
                Cancel();
            return true;
        }

        private void Cancel()
        {
            var callback = cancelled;
            Hide();
            callback?.Invoke();
        }

        internal void Show(IReadOnlyList<Entry> slots, Action<Entry> openSlot, Action cancel = null)
        {
            cancelled = cancel;
            refreshCaptions();
            open = openSlot;
            root.transform.SetAsLastSibling();
            confirmation.Dismiss();
            root.SetActive(true);
            Populate(slots);
            LegacyOpeningModalBackdrop.Show(root.transform, .93f);
        }

        private void Populate(IReadOnlyList<Entry> slots)
        {
            entries = slots;
            int count = saving ? entries.Count : Math.Max(OriginalSlotCount, entries.Count);
            int latest = saving ? 0 : -1;
            for (int index = 0; index < count; index++)
            {
                if (index == rows.Count)
                    AddRow(index);
                var entry = index < entries.Count ? entries[index] : null;
                BindRow(rows[index], entry, index);
                if (latest < 0 && entry?.Checkpoint.HasValue == true)
                    latest = index;
            }
            for (int index = count; index < rows.Count; index++)
                rows[index].gameObject.SetActive(false);
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, count * RowStride);
            scroll.content.anchoredPosition = Vector2.zero;
            scroll.StopMovement();
            selected = -1;
            Select(latest);
        }

        internal void Hide()
        {
            confirmation.Dismiss();
            root.SetActive(false);
            open = null;
            cancelled = null;
        }

        private void AddRow(int index)
        {
            var row = Object.Instantiate(prototype, scroll.content, false);
            row.name = saving ? $"Player Career Computer Slot {index}" : $"Player Career Title Save Slot {index}";
            row.onClick.RemoveAllListeners();
            row.onClick.AddListener(() =>
            {
                if (confirmation.Open || !row.interactable)
                    return;
                if (selected == index)
                    ShowConfirmation();
                else
                    Select(index);
            });
            row.targetGraphic.raycastTarget = true;
            row.transform.Find("select").GetComponent<Image>().raycastTarget = false;
            var rect = (RectTransform)row.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -index * RowStride);
            rows.Add(row);
        }

        private void BindRow(Button row, Entry entry, int index)
        {
            var data = entry?.Checkpoint;
            var card = row.transform.Find("Panel");
            card.gameObject.SetActive(data.HasValue);
            row.transform.Find("No").gameObject.SetActive(!data.HasValue);
            row.transform.Find("select").gameObject.SetActive(false);
            var number = row.transform.Find("Number/Text").GetComponent<Text>();
            number.horizontalOverflow = HorizontalWrapMode.Overflow;
            bool current = saving && entry?.Store.FileName == activeFile;
            number.text = current ? Localize("当前", "Current") :
                saving && entry == null ? "+" : (saving ? index : index + 1).ToString();
            row.interactable = (saving && entry == null) || (data.HasValue && !current);
            row.gameObject.SetActive(true);
            if (data is not { } save)
            {
                row.transform.Find("No/Text").GetComponent<Text>().text =
                    saving && entry == null ? Localize("新建存档", "New save") :
                    entry == null ? Localize("\u65e0\u5b58\u6863", "Empty") : Localize("\u65e0\u6cd5\u8bfb\u53d6", "Unreadable");
                return;
            }

            DateTime day = LegacyPlayerCareer.CareerDateFor(save);
            Set("Text", day.ToString("MM/dd", System.Globalization.CultureInfo.InvariantCulture));
            Set("Text (1)", English ? day.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture) : "\u661f\u671f" + Weekdays[(int)day.DayOfWeek]);
            Set("Text (2)", LegacyPlayerCareer.TimeLabel(day, save.node));
            Set("Text (3)", save.nickname);
            Set("Text (4)", $"LV {LegacyPlayerCareer.CheckpointMemberLevel(save, 0)}");
            Set("Text (5)/Text (6)", FormatDate(entry.Modified.ToLocalTime(), true));
            // Preserve the original two-line card and use its spare annotation for the saved activity.
            string node = save.node ?? "";
            bool dorm = node is "noon3:room" or "calendar:noon:room" ||
                node.StartsWith("noon3:rest-", StringComparison.Ordinal) ||
                node.StartsWith("calendar:noon:rest-", StringComparison.Ordinal);
            var activity = card.Find("Mod").GetComponent<Text>();
            activity.raycastTarget = false;
            activity.text = save.ladder.attempt.hero != 0 ? LegacyPlayerCareerView.LadderStage(save) :
                dorm ? Localize("宿舍", "Dorm") + " · " + entry.Modified.ToLocalTime().ToString("HH:mm:ss") : "";
            activity.gameObject.SetActive(activity.text.Length > 0);

            void Set(string path, string text)
            {
                var label = card.Find(path).GetComponent<Text>();
                label.supportRichText = false;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = Mathf.Max(18, label.fontSize);
                label.resizeTextForBestFit = true;
                label.text = text;
            }
        }

        private void Select(int index)
        {
            if (selected >= 0)
                rows[selected].transform.Find("select").gameObject.SetActive(false);
            selected = index;
            if (selected >= 0)
                rows[selected].transform.Find("select").gameObject.SetActive(true);
            confirm.gameObject.SetActive(selected >= 0);
            delete.gameObject.SetActive(CanDelete);
        }

        private bool CanDelete => selected >= 0 && selected < entries.Count &&
            entries[selected]?.Checkpoint.HasValue == true && entries[selected].Store.FileName != activeFile;

        private void AskDelete()
        {
            if (!CanDelete || confirmation.Open)
                return;
            var target = entries[selected];
            var save = target.Checkpoint.Value;
            int number = saving ? selected : selected + 1;
            // The original story row always shows MM/dd, including in day-first locales.
            string day = LegacyPlayerCareer.CareerDateFor(save).ToString("yyyy/MM/dd",
                System.Globalization.CultureInfo.InvariantCulture);
            string caption = $"{save.nickname} · {day}";
            confirmation.Show(Localize($"确定删除第 {number} 个存档（{caption}）吗？",
                    $"Delete save {number} ({caption})?"), "Confirm Player Career Save Deletion", () =>
            {
                if (!CanDelete || entries[selected] != target)
                    return;
                try
                {
                    target.Store.Delete(target.Modified);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    confirmation.Show(Localize("存档已变更或无法删除，请重新打开列表。",
                        "The save changed or could not be deleted. Reopen the list."),
                        "Career Save Deletion Failed", null, Cancel);
                    return;
                }
                var remaining = new List<Entry>(entries);
                remaining.RemoveAt(selected);
                Populate(remaining);
            });
        }

        private void ShowConfirmation()
        {
            if (selected < 0 || confirmation.Open)
                return;
            string prompt = !saving ? Localize("是否载入游戏？", "Load this save?") :
                entries[selected] == null ? Localize("新建独立存档？", "Create a separate save?") :
                    Localize($"覆盖第 {selected} 个存档？原进度将丢失。", $"Overwrite save {selected}? Its progress will be lost.");
            confirmation.Show(prompt, saving ? "Write Player Career Computer Save" : "Load Selected Player Career",
                OpenSelected);
        }

        private void OpenSelected()
        {
            if (selected < 0 || open == null)
                return;
            var callback = open;
            var entry = entries[selected];
            Hide();
            callback(entry);
        }
    }
}
