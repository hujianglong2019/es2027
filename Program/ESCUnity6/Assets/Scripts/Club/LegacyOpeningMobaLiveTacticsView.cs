using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using LanePlan = ESportsClub.Club.LegacyOpeningMobaTactics.LanePlan;

namespace ESportsClub.Club
{
    // Handle Return before EventSystem can submit the previously focused toggle or button.
    [DefaultExecutionOrder(-200)]
    public sealed class LegacyMobaLiveTacticsKeys : MonoBehaviour
    {
        internal Action<KeyCode> handle;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                handle(KeyCode.Escape);
            else if (Input.GetKeyDown(KeyCode.Return))
                handle(KeyCode.Return);
        }
    }

    internal sealed class LegacyOpeningMobaLiveTacticsView
    {
        private static readonly string[] GankOptions = { "游走中路", "游走上路", "游走下路", "全面游走", "关注自身" };
        private static readonly string[] GankDescriptions = { "将更多尝试游走敌方中路", "将更多尝试游走敌方上路",
            "将更多尝试游走敌方下路", "根据场上形势游走", "将更多关注自身，不游走" };
        private static readonly string[] Attitudes = { "保守", "普通", "激进" };
        private static readonly string[] AttitudeDescriptions = { "将血量维持在一个安全的水平",
            "平衡自身发育和安全保障", "残血也会待在线上努力发育" };
        private static readonly string[] DefenceDescriptions = { "收缩防线，不主动参与进攻。",
            "尽量维持好兵线，并找机会尝试主动团战。", "在守卫兵线的同时，积极主动地寻找攻击机会。" };
        private static readonly string[] PositionNames = { "上单", "打野", "中单", "ADC", "辅助" };
        // Build 3483620 english.po, TACTICMOBA and SIM_MOBA.TACTICSETTING.
        private static readonly string[] LaneNames = { "Top", "Mid", "Bot" };
        private static readonly string[] InstructionPaths = { "Early/Gank/Jungle", "Early/Gank/Mid", "Early/Lane/Top",
            "Early/Lane/Mid", "Early/Lane/AdcAndSupport", "Late/Defense" };

        private readonly GameObject root, cancelDialog, commonPanel, customPanel;
        private readonly Dropdown[] dropdowns = new Dropdown[InstructionPaths.Length];
        private readonly Text[] descriptions = new Text[InstructionPaths.Length];
        private readonly int[] selected = new int[InstructionPaths.Length];
        private readonly Toggle[,] choices = new Toggle[LaneNames.Length, PositionNames.Length];
        private readonly Toggle useCommon, useCustom;
        private readonly Text warning;
        private readonly Action refreshCaptions;
        private readonly RectTransform preparationShell;
        private readonly Text preparationStatus;
        private readonly Button saveAs;
        private bool saving;
        private readonly Action<bool> setEditing;
        private readonly Text keepLabel, discardLabel, prompt, applyLabel, pauseStatus;
        private readonly Action showDiscard;
        private LanePlan plan;
        internal event Action Edited;

        internal static string DefenceLabel(int value) => LegacyTitleGameSettings.English
            ? LegacyMobaEnglish.InstructionOptions(Instruction.DefenceAttitude)[value] : Attitudes[value];

        internal LegacyOpeningMobaLiveTacticsView(Transform parent, Action<int[], LanePlan> close, bool preparation = false)
        {
            root = Load("spectator_tactics", parent);
            root.name = "Live Tactics";
            var panel = Load("spectator_tactics_body", root.transform).transform;
            panel.name = "Tactics Panel";
            var confirm = root.transform.Find("Button_OK").GetComponent<Button>();
            var cancel = root.transform.Find("Button_Cancel").GetComponent<Button>();
            applyLabel = confirm.transform.Find("Text").GetComponent<Text>();
            confirm.transform.SetAsLastSibling();
            cancel.transform.SetAsLastSibling();
            if (preparation)
            {
                preparationShell = PrepareWindow(panel, confirm, cancel);
                // The original title ends at x=249, the relocated Cancel button starts at x=577.
                preparationStatus = UnityEngine.Object.Instantiate(preparationShell.Find("Title/Text").GetComponent<Text>(),
                    preparationShell, false);
                preparationStatus.name = "Preparation Status";
                preparationStatus.raycastTarget = false;
                preparationStatus.resizeTextMinSize = 13;
                preparationStatus.resizeTextMaxSize = 17;
                preparationStatus.alignment = TextAnchor.MiddleCenter;
                var area = preparationStatus.rectTransform;
                area.anchorMin = area.anchorMax = new Vector2(0f, 1f);
                area.anchoredPosition = new Vector2(490f, -28f);
                area.sizeDelta = new Vector2(158f, 42f);
                saveAs = UnityEngine.Object.Instantiate(confirm, preparationShell, false);
                saveAs.name = "Save Preparation As";
                saveAs.onClick = new Button.ButtonClickedEvent();
                var saveArea = (RectTransform)saveAs.transform;
                saveArea.anchorMin = saveArea.anchorMax = new Vector2(0f, 1f);
                saveArea.anchoredPosition = new Vector2(331f, -28f);
                saveArea.sizeDelta = new Vector2(140f, saveArea.sizeDelta.y);
            }
            else
            {
                // Use the free left side of the original 1060-wide footer, beside the two action buttons.
                pauseStatus = UnityEngine.Object.Instantiate(applyLabel, root.transform, false);
                pauseStatus.name = "Tactical Pause Status";
                pauseStatus.raycastTarget = false;
                pauseStatus.color = Color.white;
                pauseStatus.alignment = TextAnchor.MiddleLeft;
                pauseStatus.resizeTextForBestFit = true;
                pauseStatus.resizeTextMinSize = 14;
                pauseStatus.resizeTextMaxSize = 18;
                var area = pauseStatus.rectTransform;
                area.anchorMin = area.anchorMax = new Vector2(.5f, 0);
                area.anchoredPosition = new Vector2(-215, ((RectTransform)confirm.transform).anchoredPosition.y);
                area.sizeDelta = new Vector2(570, 30);
                pauseStatus.text = "";
            }

            cancelDialog = Load("spectator_tactics_cancel", root.transform);
            cancelDialog.name = "Cancel Confirmation";
            var dialog = cancelDialog.transform.Find("Animation");
            // Keep the original dialog opaque over dense order and player labels, including on resume.
            var backdrop = dialog.GetComponent<Image>();
            var tint = backdrop.color;
            tint.a = 1;
            backdrop.color = tint;
            prompt = dialog.Find("content").GetComponent<Text>();
            prompt.text = "取消将不会保存和应用所做出的改变，确定要返回吗？";
            dialog.Find("title").gameObject.SetActive(false);
            dialog.Find("Image (1)").gameObject.SetActive(false);
            var editorInput = (preparationShell != null ? preparationShell : panel).gameObject.AddComponent<CanvasGroup>();
            var keep = dialog.Find("btn/btnCancel").GetComponent<Button>();
            var discard = dialog.Find("btn/btnConfirm").GetComponent<Button>();
            keepLabel = keep.transform.Find("Text").GetComponent<Text>();
            discardLabel = discard.transform.Find("Text").GetComponent<Text>();
            setEditing = editing =>
            {
                editorInput.interactable = editing;
                confirm.interactable = cancel.interactable = editing;
            };
            keep.onClick.AddListener(() =>
            {
                if (!cancelDialog.activeInHierarchy)
                    return;
                cancelDialog.SetActive(false);
                setEditing(true);
                cancel.Select();
                Edited?.Invoke();
            });
            discard.onClick.AddListener(() =>
            {
                if (!cancelDialog.activeInHierarchy)
                    return;
                cancelDialog.SetActive(false);
                root.SetActive(false);
                close(null, default);
            });
            confirm.onClick.AddListener(() =>
            {
                if (saving || cancelDialog.activeSelf || !root.activeInHierarchy)
                    return;
                root.SetActive(false);
                close(selected, plan);
            });
            showDiscard = () =>
            {
                setEditing(false);
                cancelDialog.SetActive(true);
                keep.Select();
            };
            cancel.onClick.AddListener(() =>
            {
                if (saving || cancelDialog.activeSelf || !root.activeInHierarchy)
                    return;
                showDiscard();
                Edited?.Invoke();
            });
            root.AddComponent<LegacyMobaLiveTacticsKeys>().handle = key =>
            {
                if (saving || !root.activeInHierarchy || dropdowns.Any(d => d.transform.Find("Dropdown List") != null))
                    return;
                if (cancelDialog.activeSelf)
                {
                    // Return belongs to the focused dialog button. Escape keeps the draft.
                    if (key == KeyCode.Escape)
                        keep.onClick.Invoke();
                    return;
                }
                if (key == KeyCode.Escape)
                    cancel.onClick.Invoke();
                else if (!preparation && key == KeyCode.Return)
                {
                    EventSystem.current?.SetSelectedGameObject(null);
                    confirm.onClick.Invoke();
                }
            };

            for (int i = 0; i < dropdowns.Length; i++)
            {
                int row = i;
                var instruction = (Instruction)row;
                var (minimum, _) = LegacyOpeningMobaTactics.InstructionRange(instruction);
                var block = panel.Find(InstructionPaths[row]);
                var dropdown = block.Find("Dropdown").GetComponent<Dropdown>();
                descriptions[row] = block.Find("Desc").GetComponent<Text>();
                dropdowns[row] = dropdown;
                dropdown.onValueChanged.AddListener(value =>
                {
                    selected[row] = value + minimum;
                    RefreshDescription(row);
                    Edited?.Invoke();
                });
            }

            var attack = panel.Find("Late/Attack");
            commonPanel = attack.Find("CommonPanel").gameObject;
            customPanel = attack.Find("CustomPanel").gameObject;
            warning = attack.Find("CustomPanel/Warning").GetComponent<Text>();
            warning.resizeTextForBestFit = true;
            warning.resizeTextMinSize = 13;
            warning.resizeTextMaxSize = warning.fontSize;
            warning.verticalOverflow = VerticalWrapMode.Truncate;
            useCommon = attack.Find("Toggles/Common").GetComponent<Toggle>();
            useCustom = attack.Find("Toggles/Custom").GetComponent<Toggle>();
            useCommon.onValueChanged.AddListener(value =>
            {
                if (value)
                    ChangeRouting(new LanePlan(false, plan.Mask));
            });
            useCustom.onValueChanged.AddListener(value =>
            {
                if (value)
                    ChangeRouting(new LanePlan(true, plan.Mask));
            });
            for (int lane = 0; lane < LaneNames.Length; lane++)
            {
                var laneOptions = attack.Find($"CustomPanel/{LaneNames[lane]}/Positions");
                var template = laneOptions.GetChild(0).GetComponent<Toggle>();
                for (int slot = 0; slot < PositionNames.Length; slot++)
                {
                    int position = slot;
                    int route = lane;
                    var choice = slot == 0 ? template : UnityEngine.Object.Instantiate(template, laneOptions, false);
                    choice.name = $"Position {position}";
                    var label = choice.GetComponentInChildren<Text>(true);
                    label.supportRichText = false;
                    label.alignment = TextAnchor.MiddleCenter;
                    label.rectTransform.sizeDelta = new Vector2(98f, 36f);
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = 16;
                    choice.onValueChanged.AddListener(value => ChangeRouting(plan.WithAssignment(position, value ? route : -1)));
                    choices[lane, slot] = choice;
                }
            }
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root);
            cancelDialog.SetActive(false);
            root.SetActive(false);
        }

        // UIMobaTacticSettingsWindow uses UICenter around the same settings as the live editor.
        private RectTransform PrepareWindow(Transform panel, Button confirm, Button cancel)
        {
            root.name = "MOBA Preparation Tactics";
            var overlay = (RectTransform)root.transform;
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.Find("Bg").gameObject.SetActive(false);
            // Use the spectator dimmer only during a live match.
            overlay.GetComponent<Image>().color = Color.clear;
            var shell = (RectTransform)Load("business_publicity_shell", overlay).transform;
            shell.name = "UICenter";
            shell.anchoredPosition = Vector2.zero;
            shell.Find("Time").gameObject.SetActive(false);
            shell.Find("TabsBg").gameObject.SetActive(false);
            var title = shell.Find("Title/Text").GetComponent<Text>();
            title.text = "战术设置";
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 16;
            title.resizeTextMaxSize = title.fontSize;
            shell.Find("Btn_Close").GetComponent<Button>().onClick.AddListener(() => cancel.onClick.Invoke());
            panel.SetParent(shell, false);
            ((RectTransform)panel).anchoredPosition = new Vector2(0f, -25f);
            Place(cancel, -420f);
            Place(confirm, -207f);
            return shell;

            void Place(Button button, float x)
            {
                var rect = (RectTransform)button.transform;
                rect.SetParent(shell, false);
                rect.anchorMin = rect.anchorMax = Vector2.one;
                rect.anchoredPosition = new Vector2(x, -28f);
            }
        }

        internal void Dismiss()
        {
            saving = false;
            cancelDialog.SetActive(false);
            root.SetActive(false);
        }

        internal void DestroyWindow() => UnityEngine.Object.Destroy(root);

        internal (LegacyOpeningMobaReplay.Order Edit, bool DiscardPrompt) Capture(int tick) =>
            (new LegacyOpeningMobaReplay.Order
            {
                tick = tick, instructions = (int[])selected.Clone(), customLanes = plan.Enabled, laneMask = plan.Mask
            }, cancelDialog.activeSelf);

        internal void OpenPreparation(IReadOnlyList<int> instructions, LanePlan lanes, IReadOnlyList<string> starters,
            bool restored, bool discardPrompt, Action<Action> openSave)
        {
            Open(instructions, lanes, starters);
            saveAs.gameObject.SetActive(openSave != null);
            saveAs.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("游戏另存为", "Save as");
            saveAs.onClick.RemoveAllListeners();
            if (openSave != null)
                saveAs.onClick.AddListener(() =>
                {
                    if (saving || !saveAs.isActiveAndEnabled || !saveAs.IsInteractable())
                        return;
                    saving = true;
                    setEditing(false);
                    EventSystem.current?.SetSelectedGameObject(null);
                    openSave(() =>
                    {
                        if (!saving || !root.activeInHierarchy)
                            return;
                        saving = false;
                        setEditing(true);
                        saveAs.Select();
                    });
                });
            applyLabel.text = LegacyTitleGameSettings.Localize("应用战术", "Apply tactics");
            prompt.text = LegacyTitleGameSettings.Localize("放弃本次修改并保留原战术？",
                "Discard these changes and keep the previous tactics?");
            preparationStatus.text = restored
                ? LegacyTitleGameSettings.Localize("已恢复草稿\n尚未应用", "Draft restored\nNot applied")
                : LegacyTitleGameSettings.Localize("应用后生效", "Apply to confirm");
            if (discardPrompt)
                showDiscard();
            else
                dropdowns[0].Select();
        }

        internal void OpenLive(IReadOnlyList<int> instructions, LanePlan lanes, IReadOnlyList<string> starters,
            string time, bool restored, bool discardPrompt)
        {
            Open(instructions, lanes, starters);
            applyLabel.text = LegacyTitleGameSettings.Localize("应用并继续", "Apply and resume");
            prompt.text = LegacyTitleGameSettings.Localize("放弃本次修改并按原战术继续比赛？战术暂停仍需冷却 5 分钟（比赛时间）。",
                "Discard these changes and resume with the previous tactics? The five-minute game-time cooldown still applies.");
            pauseStatus.text = time + " · " + (restored
                ? LegacyTitleGameSettings.Localize("已恢复战术草稿，尚未应用", "Tactics restored for editing. Changes not applied yet.")
                : LegacyTitleGameSettings.Localize("战术暂停 · 确认后生效", "Tactical pause · Confirm to apply changes"));
            if (discardPrompt)
                showDiscard();
            else
                dropdowns[0].Select();
        }

        private void Open(IReadOnlyList<int> instructions, LanePlan lanes, IReadOnlyList<string> starters)
        {
            bool english = LegacyTitleGameSettings.English;
            refreshCaptions();
            cancelDialog.SetActive(false);
            setEditing(true);
            keepLabel.text = english ? "Keep editing" : "继续编辑";
            discardLabel.text = english ? "Discard" : "放弃修改";
            if (preparationShell != null)
            {
                var size = ((RectTransform)root.transform.parent).rect.size;
                float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1f, size.x / 1115f, size.y / 895f) : 1f;
                preparationShell.localScale = Vector3.one * scale;
                cancelDialog.transform.Find("Animation").localScale = preparationShell.localScale;
            }
            useCommon.transform.Find("Label").GetComponent<Text>().text = english ? "Standard" : "常规";
            useCustom.transform.Find("Label").GetComponent<Text>().text = english ? "Custom" : "自定义";
            var roles = LegacyMobaEnglish.LaneNames(PositionNames);
            for (int lane = 0; lane < LaneNames.Length; lane++)
            {
                var label = customPanel.transform.Find(LaneNames[lane]).GetComponent<Text>();
                label.text = english ? LaneNames[lane] : lane == 0 ? "上路" : lane == 1 ? "中路" : "下路";
                for (int slot = 0; slot < roles.Length; slot++)
                {
                    var name = starters[slot];
                    choices[lane, slot].GetComponentInChildren<Text>(true).text =
                        string.IsNullOrWhiteSpace(name) || name == roles[slot] ? roles[slot] : $"{roles[slot]}\n{name}";
                }
            }
            for (int i = 0; i < selected.Length; i++)
            {
                var (minimum, _) = LegacyOpeningMobaTactics.InstructionRange((Instruction)i);
                var options = english ? LegacyMobaEnglish.InstructionOptions((Instruction)i) :
                    IsGank((Instruction)i) ? GankOptions : Attitudes;
                dropdowns[i].ClearOptions();
                dropdowns[i].AddOptions(options.Skip(minimum).ToList());
                selected[i] = instructions[i];
                dropdowns[i].SetValueWithoutNotify(selected[i] - minimum);
                RefreshDescription(i);
            }
            RefreshRouting(lanes);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }

        private void RefreshDescription(int row)
        {
            var instruction = (Instruction)row;
            var source = instruction == Instruction.DefenceAttitude ? DefenceDescriptions :
                IsGank(instruction) ? GankDescriptions : AttitudeDescriptions;
            descriptions[row].text = LegacyMobaEnglish.InstructionDescription(instruction, selected[row], source);
        }

        private void ChangeRouting(LanePlan value)
        {
            if (value.Enabled == plan.Enabled && value.Mask == plan.Mask)
                return;
            RefreshRouting(value);
            Edited?.Invoke();
        }

        private void RefreshRouting(LanePlan value)
        {
            plan = value;
            useCommon.SetIsOnWithoutNotify(!plan.Enabled);
            useCustom.SetIsOnWithoutNotify(plan.Enabled);
            commonPanel.SetActive(!plan.Enabled);
            customPanel.SetActive(plan.Enabled);
            var unassigned = new List<string>();
            var positions = LegacyMobaEnglish.LaneNames(PositionNames);
            for (int position = 0; position < PositionNames.Length; position++)
            {
                int assignment = plan.GetAssignment(position);
                for (int lane = 0; lane < LaneNames.Length; lane++)
                {
                {
                    var choice = choices[lane, position];
                    bool assigned = assignment == lane;
                    choice.SetIsOnWithoutNotify(assigned);
                    choice.GetComponentInChildren<Text>(true).color = assigned ? Color.black : Color.white;
                }
                }
                if (assignment < 0)
                    unassigned.Add(positions[position]);
            }
            string missing = $"<color=red>{string.Join(LegacyTitleGameSettings.English ? ", " : "、", unassigned)}</color>";
            warning.text = unassigned.Count == 0 ? "" : LegacyTitleGameSettings.Localize(
                $"{missing}未分路，将由系统自动分配。", $"Automatic lanes: {missing}");
        }

        internal static string DescribeChange(LegacyOpeningMobaTactics.LiveChange change) =>
            DescribeTeamChange(change, null);

        internal static string DescribeTeamChange(LegacyOpeningMobaTactics.LiveChange change, IReadOnlyList<string> starters)
        {
            if (change == null)
                return "";
            bool english = LegacyTitleGameSettings.English;
            var labels = english
                ? new[] { "Jungler", "Mid roam", "Top", "Mid", "Bot", "Defense" }
                : new[] { "打野", "中路游走", "上路", "中路", "下路", "防守" };
            var parts = new List<string>();
            foreach (var (kind, value) in change.Orders)
            {
                var options = english ? LegacyMobaEnglish.InstructionOptions(kind) : IsGank(kind) ? GankOptions : Attitudes;
                parts.Add(labels[(int)kind] + (english ? ": " : "：") + options[value]);
            }
            if (change.Routing is { } routing)
            {
                parts.Add(routing.Enabled ? LegacyTitleGameSettings.Localize("自定义分路", "Custom lanes")
                    : LegacyTitleGameSettings.Localize("常规分路", "Standard lanes"));
                if (!routing.Enabled && change.AssignmentsChanged)
                    parts.Add(LegacyTitleGameSettings.Localize("备用自定义分路", "Saved custom lanes (inactive)"));
                if (routing.Enabled || change.AssignmentsChanged)
                    parts.Add(DescribeAssignments(routing, starters));
            }
            return LegacyTitleGameSettings.Localize("已调整赛中战术", "Tactics updated") + " · " + string.Join(" / ", parts);
        }

        internal static string DescribeAssignments(LanePlan routing, IReadOnlyList<string> starters)
        {
            var roles = LegacyMobaEnglish.LaneNames(PositionNames);
            var lanes = LegacyTitleGameSettings.English ? LaneNames : new[] { "上路", "中路", "下路" };
            var parts = new string[roles.Length];
            for (int slot = 0; slot < roles.Length; slot++)
            {
                int lane = routing.GetAssignment(slot);
                string name = starters == null || starters[slot] == roles[slot] ? "" : $" ({starters[slot]})";
                parts[slot] = roles[slot] + " → " + (lane < 0 ? LegacyTitleGameSettings.Localize("自动", "Auto") : lanes[lane]) + name;
            }
            return string.Join(" / ", parts);
        }

        private static bool IsGank(Instruction instruction) => instruction is Instruction.JungleGank or Instruction.MidGank;

        private static GameObject Load(string name, Transform parent) =>
            UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/" + name), parent, false);
    }
}
