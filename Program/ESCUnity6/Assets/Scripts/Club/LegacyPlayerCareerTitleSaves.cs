using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private IReadOnlyList<Entry> entries, discovered;
        private Action<Entry> open;
        private Action<string, string> import;
        private string[] sourcePaths;
        // Read-only cards never become manual destinations or deletion targets.
        private readonly Dictionary<int, OriginalCard> originals = new();
        private sealed class OriginalCard
        {
            internal string Path, Reason;
            internal LegacyPlayerCareer.Checkpoint? Data;
            internal DateTime Modified;
        }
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

            // The original button bar reserved the last 255 units for a separate back action.
            // Our back button is part of the horizontal layout, so include that space again.
            var actions = (RectTransform)panel.Find("Btn");
            actions.offsetMax = new Vector2(0, actions.offsetMax.y);
            scroll = panel.Find("Pool/Saves").GetComponent<ScrollRect>();
            // We position the rows ourselves. The prefab's fitter otherwise resets
            // the content height to zero and makes all but the first screen unreachable.
            if (scroll.content.TryGetComponent<ContentSizeFitter>(out var fitter))
                fitter.enabled = false;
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
                shade.gameObject.AddComponent<Image>().color = new Color(.045f, .04f, .065f, .52f);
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

        internal void ShowDestinations(IReadOnlyList<Entry> slots, LegacyPlayerCareer state, Action<Entry, int> write, Action cancel)
        {
            Show(slots, target => write(target, selected + 1), cancel, state.SaveFileName);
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

        internal void Show(IReadOnlyList<Entry> slots, Action<Entry> openSlot, Action cancel = null,
            string currentFile = null, string[] originals = null, Action<string, string> importCopy = null)
        {
            // The running career can be reloaded, but must not be deleted while it is still open.
            activeFile = currentFile;
            cancelled = cancel;
            refreshCaptions();
            open = openSlot;
            import = importCopy;
            sourcePaths = !saving && currentFile == null && importCopy != null ? originals : null;
            root.transform.SetAsLastSibling();
            confirmation.Dismiss();
            root.SetActive(true);
            Populate(slots);
            LegacyOpeningModalBackdrop.Show(root.transform, .93f);
        }

        private IEnumerable<OriginalCard> ReadOriginals(IReadOnlyList<Entry> slots)
        {
            if (sourcePaths == null) yield break;
            var known = new HashSet<string>(slots.Select(entry => entry.Checkpoint?.originalCopyId));
            foreach (string path in sourcePaths)
            {
                var card = new OriginalCard { Path = path };
                if (LegacyPlayerCareer.TryConvertOriginal(path, out var save, out card.Reason))
                {
                    // An imported and progressed career always takes precedence over its source.
                    if (!known.Add(save.originalCopyId)) continue;
                    card.Data = save;
                    try { card.Modified = File.GetLastWriteTimeUtc(path); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                }
                yield return card;
            }
        }

        private void Populate(IReadOnlyList<Entry> slots)
        {
            discovered = slots;
            originals.Clear();
            var copies = ReadOriginals(slots).ToArray();
            // Reserve manual destinations before placing older saves in discovery order. Keep every
            // file visible, including duplicate slot claims from copies and libraries over 20 files.
            int count = Math.Max(OriginalSlotCount, slots.Count + copies.Length + (saving ? 1 : 0));
            var ordered = new Entry[count];
            var unnumbered = new List<Entry>();
            Entry newest = null;
            foreach (var entry in slots)
            {
                if (newest == null && entry.Checkpoint.HasValue) newest = entry;
                int number = entry.Checkpoint?.manualSlot ?? 0;
                if (number > 0 && number <= count && ordered[number - 1] == null)
                    ordered[number - 1] = entry;
                else
                    unnumbered.Add(entry);
            }
            int free = 0;
            foreach (var entry in unnumbered)
            {
                while (ordered[free] != null) free++;
                ordered[free++] = entry;
            }
            entries = ordered;
            int initial = saving ? Array.IndexOf(ordered, null) : newest == null ? -1 : Array.IndexOf(ordered, newest);
            foreach (var copy in copies)
            {
                while (ordered[free] != null) free++;
                if (initial < 0 && copy.Data.HasValue) initial = free;
                originals.Add(free++, copy);
            }
            for (int index = 0; index < count; index++)
            {
                if (index == rows.Count)
                    AddRow(index);
                BindRow(rows[index], ordered[index], index);
            }
            for (int index = count; index < rows.Count; index++)
                rows[index].gameObject.SetActive(false);
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, count * RowStride);
            scroll.StopMovement();
            Canvas.ForceUpdateCanvases();
            float height = (scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform).rect.height;
            float offset = Mathf.Max(0, (initial + 1) * RowStride - height);
            scroll.content.anchoredPosition = Vector2.up * offset;
            selected = -1;
            Select(initial);
        }

        internal void Hide()
        {
            confirmation.Dismiss();
            root.SetActive(false);
            open = null;
            import = null;
            sourcePaths = null;
            originals.Clear();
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
            originals.TryGetValue(index, out var copy);
            var data = entry?.Checkpoint ?? copy?.Data;
            var card = row.transform.Find("Panel");
            card.gameObject.SetActive(data.HasValue);
            row.transform.Find("No").gameObject.SetActive(!data.HasValue);
            row.transform.Find("select").gameObject.SetActive(false);
            var number = row.transform.Find("Number/Text").GetComponent<Text>();
            number.horizontalOverflow = HorizontalWrapMode.Overflow;
            bool current = saving && entry?.Store.FileName == activeFile;
            number.text = (index + 1).ToString();
            var colors = row.colors;
            colors.disabledColor = current ? prototype.colors.normalColor : prototype.colors.disabledColor;
            row.colors = colors;
            row.interactable = copy != null || (saving && entry == null) || (data.HasValue && !current);
            row.gameObject.SetActive(true);
            if (data is not { } save)
            {
                row.transform.Find("No/Text").GetComponent<Text>().text =
                    copy != null ? Localize("原版副本 · 查看原因", "Original · Details") :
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
            DateTime modified = copy?.Modified ?? entry.Modified;
            Set("Text (5)/Text (6)", modified == default ? "" : FormatDate(modified.ToLocalTime(), true));
            // Preserve the original two-line card and use its spare annotation for the saved activity.
            string node = save.node ?? "";
            bool dorm = node is "noon3:room" or "calendar:noon:room" ||
                node.StartsWith("noon3:rest-", StringComparison.Ordinal) ||
                node.StartsWith("calendar:noon:rest-", StringComparison.Ordinal);
            var activity = card.Find("Mod").GetComponent<Text>();
            activity.raycastTarget = false;
            activity.color = current ? new Color32(20, 28, 42, 255) :
                prototype.transform.Find("Panel/Mod").GetComponent<Text>().color;
            activity.fontStyle = current ? FontStyle.Bold : FontStyle.Normal;
            activity.text = copy != null ? Localize("原版副本", "Original") :
                current ? Localize("当前存档", "Current save") :
                save.ladder.attempt.hero != 0 ? LegacyPlayerCareerView.LadderStage(save) :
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
                MarkSelected(rows[selected], false);
            selected = index;
            if (selected >= 0)
                MarkSelected(rows[selected], true);
            confirm.gameObject.SetActive(selected >= 0);
            delete.gameObject.SetActive(CanDelete);
            FocusCareerSlot();
        }

        // UICareerSaveLoadItem selects its highlighted button even with Navigation.None.
        // Only the computer and in-career settings supply an active file. Let uGUI issue
        // Submit once to that row, leaving the subsequent decision to the confirmation.
        private void FocusCareerSlot()
        {
            if (activeFile == null || !root.activeInHierarchy || confirmation.Open ||
                selected < 0 || selected >= entries.Count || EventSystem.current == null ||
                EventSystem.current.alreadySelecting)
                return;
            var row = rows[selected];
            if (row.isActiveAndEnabled && row.IsInteractable())
                row.Select();
        }

        internal bool KeepCareerSlotFocus()
        {
            if (!root.activeInHierarchy || activeFile == null)
                return false;
            // A click on the scroll background can clear selection. Never take focus
            // from a live control, in particular the default Cancel choice.
            var focus = EventSystem.current?.currentSelectedGameObject;
            if (focus == null || !focus.activeInHierarchy)
                FocusCareerSlot();
            return true;
        }

        private void MarkSelected(Button row, bool active)
        {
            row.transform.Find("select").gameObject.SetActive(active);
            var colors = row.colors;
            colors.normalColor = active ? colors.highlightedColor : prototype.colors.normalColor;
            row.colors = colors;
        }

        private bool CanDelete => selected >= 0 && selected < entries.Count &&
            entries[selected]?.Checkpoint.HasValue == true && entries[selected].Store.FileName != activeFile;

        private void AskDelete()
        {
            if (!CanDelete || confirmation.Open)
                return;
            var target = entries[selected];
            var save = target.Checkpoint.Value;
            int number = selected + 1;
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
                var remaining = new List<Entry>(discovered);
                remaining.Remove(target);
                Populate(remaining);
            }, FocusCareerSlot);
        }

        private void ShowConfirmation()
        {
            if (selected < 0 || confirmation.Open)
                return;
            if (originals.TryGetValue(selected, out var copy))
            {
                if (copy.Data is not { } data)
                {
                    confirmation.Show(copy.Reason, "Unavailable Original Career", null, FocusCareerSlot);
                    return;
                }
                confirmation.Show(Localize($"将 {data.nickname} 导入独立存档？原版副本会保留。",
                        $"Import {data.nickname} into a separate slot? The original copy will be kept."),
                    "Import Selected Player Career", () =>
                    {
                        var load = import;
                        Hide();
                        load(copy.Path, data.originalCopyId);
                    }, FocusCareerSlot);
                return;
            }
            string prompt = !saving ? Localize("是否载入游戏？", "Load this save?") :
                entries[selected] == null ?
                    Localize($"在第 {selected + 1} 个位置新建独立存档？", $"Create a separate save in slot {selected + 1}?") :
                    Localize($"覆盖第 {selected + 1} 个存档？原进度将丢失。", $"Overwrite save {selected + 1}? Its progress will be lost.");
            confirmation.Show(prompt, saving ? "Write Player Career Computer Save" : "Load Selected Player Career",
                OpenSelected, FocusCareerSlot);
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
