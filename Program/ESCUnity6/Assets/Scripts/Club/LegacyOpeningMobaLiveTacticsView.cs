using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using LanePlan = ESportsClub.Club.LegacyOpeningMobaTactics.LanePlan;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaLiveTacticsView
    {
        private static readonly string[] GankOptions = { "游走中路", "游走上路", "游走下路", "全面游走", "关注自身" };
        private static readonly string[] GankDescriptions = { "将更多尝试游走敌方中路", "将更多尝试游走敌方上路",
            "将更多尝试游走敌方下路", "根据场上形势游走", "将更多关注自身，不游走" };
        private static readonly string[] Attitudes = { "保守", "普通", "激进" };
        private static readonly string[] AttitudeDescriptions = { "将血量维持在一个安全的水平",
            "平衡自身发育和安全保障", "残血也会待在线上努力发育" };
        private static readonly string[] DefenceDescriptions = { "收缩防线，不主动参与进攻。",
            "尽量维持好兵线，并找机会尝试主动团战。", "在守卫兵线的同时，积极主动的寻找攻击机会。" };
        private static readonly string[] PositionNames = { "上单", "打野", "中单", "ADC", "辅助" };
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
        private LanePlan plan;

        internal LegacyOpeningMobaLiveTacticsView(Transform parent, Action<int[], LanePlan> close)
        {
            root = Load("spectator_tactics", parent);
            root.name = "Live Tactics";
            var panel = Load("spectator_tactics_body", root.transform).transform;
            panel.name = "Tactics Panel";
            var confirm = root.transform.Find("Button_OK").GetComponent<Button>();
            var cancel = root.transform.Find("Button_Cancel").GetComponent<Button>();
            confirm.transform.SetAsLastSibling();
            cancel.transform.SetAsLastSibling();

            cancelDialog = Load("spectator_tactics_cancel", root.transform);
            cancelDialog.name = "Cancel Confirmation";
            var dialog = cancelDialog.transform.Find("Animation");
            dialog.Find("content").GetComponent<Text>().text = "取消将不会保存和应用所做出的改变，确定要返回吗？";
            dialog.Find("title").gameObject.SetActive(false);
            dialog.Find("Image (1)").gameObject.SetActive(false);
            dialog.Find("btn/btnCancel").GetComponent<Button>().onClick.AddListener(() => cancelDialog.SetActive(false));
            dialog.Find("btn/btnConfirm").GetComponent<Button>().onClick.AddListener(() =>
            {
                cancelDialog.SetActive(false);
                root.SetActive(false);
                close(null, default);
            });
            confirm.onClick.AddListener(() =>
            {
                root.SetActive(false);
                close(selected, plan);
            });
            cancel.onClick.AddListener(() => cancelDialog.SetActive(true));

            for (int i = 0; i < dropdowns.Length; i++)
            {
                int row = i;
                var instruction = (Instruction)row;
                var (minimum, _) = LegacyOpeningMobaTactics.InstructionRange(instruction);
                var block = panel.Find(InstructionPaths[row]);
                var options = IsGank(instruction) ? GankOptions : Attitudes;
                var dropdown = block.Find("Dropdown").GetComponent<Dropdown>();
                dropdown.ClearOptions();
                dropdown.AddOptions(options.Skip(minimum).ToList());
                descriptions[row] = block.Find("Desc").GetComponent<Text>();
                dropdowns[row] = dropdown;
                dropdown.onValueChanged.AddListener(value =>
                {
                    selected[row] = value + minimum;
                    RefreshDescription(row);
                });
            }

            var attack = panel.Find("Late/Attack");
            commonPanel = attack.Find("CommonPanel").gameObject;
            customPanel = attack.Find("CustomPanel").gameObject;
            warning = attack.Find("CustomPanel/Warning").GetComponent<Text>();
            useCommon = attack.Find("Toggles/Common").GetComponent<Toggle>();
            useCustom = attack.Find("Toggles/Custom").GetComponent<Toggle>();
            useCommon.onValueChanged.AddListener(value =>
            {
                if (value)
                    RefreshRouting(new LanePlan(false, plan.Mask));
            });
            useCustom.onValueChanged.AddListener(value =>
            {
                if (value)
                    RefreshRouting(new LanePlan(true, plan.Mask));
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
                    choice.GetComponentInChildren<Text>(true).text = PositionNames[slot];
                    choice.onValueChanged.AddListener(value => RefreshRouting(plan.WithAssignment(position, value ? route : -1)));
                    choices[lane, slot] = choice;
                }
            }
            cancelDialog.SetActive(false);
            root.SetActive(false);
        }

        internal void Open(IReadOnlyList<int> instructions, LanePlan lanes)
        {
            for (int i = 0; i < selected.Length; i++)
            {
                var (minimum, _) = LegacyOpeningMobaTactics.InstructionRange((Instruction)i);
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
            descriptions[row].text = source[selected[row]];
        }

        private void RefreshRouting(LanePlan value)
        {
            plan = value;
            useCommon.SetIsOnWithoutNotify(!plan.Enabled);
            useCustom.SetIsOnWithoutNotify(plan.Enabled);
            commonPanel.SetActive(!plan.Enabled);
            customPanel.SetActive(plan.Enabled);
            var unassigned = new List<string>();
            for (int position = 0; position < PositionNames.Length; position++)
            {
                int assignment = plan.GetAssignment(position);
                for (int lane = 0; lane < LaneNames.Length; lane++)
                    choices[lane, position].SetIsOnWithoutNotify(assignment == lane);
                if (assignment < 0)
                    unassigned.Add(PositionNames[position]);
            }
            warning.text = unassigned.Count > 0 ?
                $"<color=red>{string.Join(",", unassigned)}</color>未分路，将由系统自动分配。" : "";
        }

        private static bool IsGank(Instruction instruction) => instruction is Instruction.JungleGank or Instruction.MidGank;

        private static GameObject Load(string name, Transform parent) =>
            UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/" + name), parent, false);
    }
}
