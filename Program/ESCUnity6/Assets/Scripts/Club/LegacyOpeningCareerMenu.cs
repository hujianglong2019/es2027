using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Entry = ESportsClub.Club.LegacyOpeningCareerLibrary.Entry;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCareerMenu
    {
        private enum Page { Title, Modes, Manager, Story }

        private readonly Action refreshCaptions;
        private readonly GameObject root, exitDialog;
        private readonly RectTransform[] panels;
        private readonly LegacyOpeningTitleAnimation animation;
        private readonly Button resume, load, storyResume, storyLoad;
        private readonly Text notice;
        private readonly LegacyOpeningTitleSaves savePanel;
        private readonly UnityAction<string> open;
        private readonly Func<string> latestPlayerCareer;
        private IReadOnlyList<Entry> entries = Array.Empty<Entry>();
        private Page page = Page.Manager;
        private Func<IReadOnlyList<Entry>> refreshEntries;
        private Func<Entry, bool> deleteEntry;
        private UnityAction browseDirectory;
        private Func<Entry> latestRecovery;
        private Action<string, string> importStory, importManager;
        private Func<string[]> originalCopies = () => Array.Empty<string>();

        internal LegacyOpeningCareerMenu(Transform parent, Font font, UnityAction newGame,
            UnityAction<string> open, UnityAction playerCareer, UnityAction showSettings = null,
            Func<string> latestPlayerCareer = null, UnityAction continuePlayerCareer = null,
            UnityAction loadPlayerCareer = null)
        {
            this.open = open;
            this.latestPlayerCareer = latestPlayerCareer;
            root = Instantiate("Title/login", parent, "Career Menu", font);
            animation = root.AddComponent<LegacyOpeningTitleAnimation>();
            var title = Panel("Main");
            var modes = Panel("Game");
            var manager = Panel("ManagerMode");
            var story = Panel("ChallengeMode");
            panels = new[] { title, modes, manager, story };

            root.transform.Find("EnglishBg").gameObject.SetActive(true);
            root.transform.Find("ChineseBg").gameObject.SetActive(false);
            root.transform.Find("ManagerMode_ModNewGame").gameObject.SetActive(false);

            BindMenu(title, "EnterMode", "Enter Career Game", () => Select(Page.Modes));
            var workshop = BindMenu(title, "Mod", "Open Career Workshop", null, true);
            BindMenu(title, "Setting", "Open Career Title Settings", showSettings);
            // UILogin.ShowRegsiter opens the distribution client's online browser.
            // The original registration row has no second line of its own.
            var register = title.Find("Register");
            if (register.Find("Newgame1 (1)") == null)
                Object.Instantiate(workshop.transform.Find("Newgame1 (1)"), register, false).name = "Newgame1 (1)";
            BindMenu(title, "Register", "Register Career Player", null, true);
            BindMenu(title, "Exit", "Exit Career Game", () => exitDialog.SetActive(true));

            BindMenu(modes, "ManagerMode", "Open Career Manager Mode", () => Select(Page.Manager));
            var storyMode = BindMenu(modes, "ChallengeMode", "Open Career Story Mode", () => Select(Page.Story));
            storyMode.transform.Find("Lock (1)").gameObject.SetActive(false);
            BindMenu(modes, "NetworkMode", "Open Career Network Mode", null, true);
            BindMenu(modes, "Back", "Back To Career Title", ShowTitle).transform.Find("Newgame1")
                .GetComponent<Text>().text = "\u8fd4\u56de";

            resume = BindMenu(manager, "Continue", "Continue Latest Career", Continue);
            BindMenu(manager, "Newgame", "New Career", newGame);
            load = BindMenu(manager, "Loadgame", "Open Career Slots", ShowSlots);
            BindMenu(manager, "Back", "Back To Game Modes", () => Select(Page.Modes));

            storyResume = BindMenu(story, "Continue", "Continue Latest Player Career", continuePlayerCareer);
            BindMenu(story, "Newgame", "Open Player Career", playerCareer);
            storyLoad = BindMenu(story, "Loadgame", "Open Player Career Slots", loadPlayerCareer);
            BindMenu(story, "Back", "Back From Story Mode", () => Select(Page.Modes));

            notice = Label("Career Menu Notice", root.transform, font, "", 20,
                new Vector2(.08f, .035f), new Vector2(.92f, .10f), TextAnchor.MiddleLeft);
            notice.raycastTarget = false;
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root);
            savePanel = new LegacyOpeningTitleSaves(root.transform, font, "Career Save Slots",
                "Career Save Slot", "Confirm Career Load", "Cancel Career Load");
            exitDialog = Instantiate("Title/dialog", root.transform, "Career Exit Confirmation", font);
            var dialog = exitDialog.transform.Find("Animation");
            dialog.localScale = Vector3.one;
            dialog.Find("title").GetComponent<Text>().text = "\u9000\u51fa";
            Bind(dialog, "btn/btnCancel", "Cancel Career Exit", () => exitDialog.SetActive(false));
            Bind(dialog, "btn/btnConfirm", "Confirm Career Exit", Application.Quit);
            refreshCaptions += LegacyTitleGameSettings.BindCaptions(exitDialog);
            exitDialog.SetActive(false);
            Hide();

            RectTransform Panel(string path) => (RectTransform)root.transform.Find(path);
        }

        internal void Show(IReadOnlyList<Entry> slots, string message = "")
        {
            RefreshLanguage();
            entries = slots;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            savePanel.Hide();
            exitDialog.SetActive(false);
            notice.text = message;
            var latest = Latest();
            resume.interactable = latest != null;
            load.interactable = entries.Count != 0 || originalCopies().Length > 0;
            UpdateResumeSubtitle(latest);
            Select(page, false);
        }

        internal void BindFileManagement(Func<IReadOnlyList<Entry>> refresh, Func<Entry, bool> delete, UnityAction browse)
        {
            refreshEntries = refresh;
            deleteEntry = delete;
            browseDirectory = browse;
        }

        internal void BindManagerImport(Action<string, string> import) => importManager = import;

        internal void BindStoryImport(Action<string, string> import) => importStory = import;

        internal void BindOriginalCopies(Func<string[]> copies) => originalCopies = copies;

        internal void BindLatestRecovery(Func<Entry> latest) => latestRecovery = latest;

        internal Transform Root => root.transform;

        internal void RefreshLanguage() => refreshCaptions();

        internal bool TryCancelFromKeyboard()
        {
            if (exitDialog.activeInHierarchy)
            {
                exitDialog.SetActive(false);
                return true;
            }
            return savePanel.TryCancelFromKeyboard();
        }

        internal bool ShowSaveError(string message) => savePanel.ShowFileError(message);

        internal void ShowTitle() => Select(Page.Title);
        internal void Hide() => root.SetActive(false);

        private Entry Latest() => latestRecovery?.Invoke() ?? entries.FirstOrDefault(item => item.Available);

        private void UpdateResumeSubtitle(Entry latest) => UpdateSubtitle(resume, latest?.Day is DateTime day
            ? $"{latest.DisplayName}    {LegacyTitleGameSettings.FormatDate(day)}" : "");

        private void Continue()
        {
            var latest = Latest();
            if (latest != null)
                open(latest.FileName);
        }

        private void ShowSlots()
        {
            var slots = RefreshSlots();
            savePanel.Show(slots, refreshEntries == null ? null : RefreshSlots, browseDirectory);
        }

        private IReadOnlyList<LegacyOpeningTitleSaves.Slot> RefreshSlots()
        {
            if (refreshEntries != null)
            {
                entries = refreshEntries();
                var latest = Latest();
                resume.interactable = latest != null;
                load.interactable = entries.Count != 0 || originalCopies().Length > 0;
                UpdateResumeSubtitle(latest);
            }
            return entries.Select(entry => new LegacyOpeningTitleSaves.Slot(entry.DisplayName, entry.Day,
                entry.ModifiedAtUtc, entry.Available ? (UnityAction)(() => open(entry.FileName)) : null,
                deleteEntry == null ? null : () => deleteEntry(entry), automatic: entry.Automatic,
                pendingTacticsGame: entry.PendingTacticsGame, card: entry))
                .Concat(originalCopies().Select(path => LegacyOpeningTitleSaves.ReadOriginalSlot(path, importStory, importManager))).ToArray();
        }

        internal string[] OriginalStories() => originalCopies()
            .Where(path => path.EndsWith(".savCareer", StringComparison.OrdinalIgnoreCase)).ToArray();

        internal void RefreshStorySaves()
        {
            string description = latestPlayerCareer?.Invoke();
            bool hasSave = !string.IsNullOrEmpty(description);
            UpdateSubtitle(storyResume, description);
            storyResume.interactable = hasSave;
            storyLoad.interactable = hasSave || OriginalStories().Length != 0;
        }

        private void Select(Page next, bool animate = true)
        {
            page = next;
            if (page == Page.Story)
                RefreshStorySaves();
            for (int index = 0; index < panels.Length; index++)
                panels[index].gameObject.SetActive(index == (int)page);
            animation.Enter(panels[(int)page], animate && root.activeInHierarchy);
        }

        private static void UpdateSubtitle(Button button, string value)
        {
            var subtitle = button.transform.Find("Newgame1 (1)");
            var label = subtitle.GetComponent<Text>();
            bool hasSave = !string.IsNullOrEmpty(value);
            var caption = button.transform.Find("Newgame1").GetComponent<RectTransform>();
            var position = caption.anchoredPosition;
            caption.anchoredPosition = new Vector2(position.x, hasSave ? 9f : 0f);
            subtitle.gameObject.SetActive(hasSave);
            label.supportRichText = false;
            label.text = value ?? "";
            if (!hasSave)
                return;

            // The imported save line is translucent and extends beyond the button.
            // Align both modes to the original caption and leave room for the date.
            var line = label.rectTransform;
            line.offsetMin = new Vector2(caption.offsetMin.x, 4f);
            line.offsetMax = new Vector2(-12f, -50f);
            label.color = new Color32(205, 223, 245, 255);
            label.raycastTarget = false;
            label.fontSize = 22;
            LegacyTitleGameSettings.FitCaption(label);
        }

        private static Button BindMenu(Transform parent, string path, string name, UnityAction action,
            bool keepUnavailableText = false)
        {
            var button = Bind(parent, path, name, action);
            var caption = button.transform.Find("Newgame1").GetComponent<Text>();
            var subtitle = button.transform.Find("Newgame1 (1)");
            if (subtitle != null)
            {
                subtitle.gameObject.SetActive(keepUnavailableText);
                if (keepUnavailableText)
                {
                    var hint = subtitle.GetComponent<Text>();
                    hint.text = "本版本未开放";
                    hint.color = new Color32(183, 194, 213, 255);
                    LegacyTitleGameSettings.FitCaption(hint);
                }
            }
            var restColor = new Color32(129, 192, 255, 255);
            caption.color = restColor;
            var trigger = button.gameObject.AddComponent<EventTrigger>();
            Register(EventTriggerType.PointerEnter, () =>
            {
                if (!button.IsInteractable())
                    return;
                caption.color = Color.white;
                button.transform.localScale = Vector3.one * 1.07f;
            });
            Register(EventTriggerType.PointerExit, () =>
            {
                caption.color = restColor;
                button.transform.localScale = Vector3.one;
            });
            return button;

            void Register(EventTriggerType type, UnityAction callback)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(_ => callback());
                trigger.triggers.Add(entry);
            }
        }

        internal static GameObject Instantiate(string path, Transform parent, string name, Font font)
        {
            var prefab = Resources.Load<GameObject>(path) ??
                         throw new InvalidOperationException($"Missing title prefab {path}.");
            GameObject instance = Object.Instantiate(prefab, parent, false);
            instance.name = name;
            if (path == "PlayerCareer/Room/dialogue")
                LegacyPlayerCareerDialogueOption.Bind(instance.transform.Find("DialogueOptionsGroup/Options/Option").gameObject);
            foreach (var label in instance.GetComponentsInChildren<Text>(true))
                label.font = font;
            return instance;
        }

        internal static void ReleaseInstance(GameObject instance)
        {
            if (instance == null) return;
            instance.SetActive(false);
            if (Application.isPlaying) Object.Destroy(instance);
            else Object.DestroyImmediate(instance);
        }

        internal static void PrepareTab(Button button)
        {
            Transform tabs = button.transform.parent;
            if (tabs == null || tabs.name != "TabsBg" || !button.TryGetComponent(out Image tab)) return;
            // The original slanted tabs overlap by -spacing. The visible boundary at
            // mid-height is halfway through that overlap, independent of caption width.
            if (!tab.enabled)
            {
                tab.color = Color.clear;
                tab.enabled = true;
            }
            if (tabs.TryGetComponent(out HorizontalLayoutGroup layout))
            {
                float inset = Mathf.Max(0, -layout.spacing * .5f);
                tab.raycastPadding = new Vector4(inset, 0, inset, 0);
            }
            tab.raycastTarget = true;
            button.targetGraphic = tab;
            foreach (var label in button.GetComponentsInChildren<Text>(true))
                label.raycastTarget = false;
            // A decorative title overlaps the first tab on some business pages.
            var title = tabs.parent?.Find("Title");
            if (title != null && !title.TryGetComponent<Button>(out _))
                foreach (var graphic in title.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            var marker = tabs.Find("Btn_Select");
            if (marker != null && marker.TryGetComponent(out Image highlight))
                highlight.raycastTarget = false;
        }

        internal static Button Bind(Transform panel, string path, string name, UnityAction action)
        {
            var button = panel.Find(path).GetComponent<Button>();
            // UICenter mirrors its close artwork. Keep its hit rectangle facing the canvas.
            if (path == "Btn_Close" && button.transform.localScale.x < 0f &&
                button.transform.Find("Close Hit Area") == null)
            {
                var hit = LegacyOpeningScheduleView.Rect("Close Hit Area", button.transform, Vector2.zero, Vector2.one);
                hit.localScale = new Vector3(-1, 1, 1);
                hit.gameObject.AddComponent<Image>().color = Color.clear;
            }
            PrepareTab(button);
            button.name = name;
            button.onClick.RemoveAllListeners();
            button.interactable = action != null;
            if (action != null)
                button.onClick.AddListener(() =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    action();
                });
            if (button.targetGraphic != null)
                button.targetGraphic.raycastTarget = true;
            return button;
        }
    }
}
