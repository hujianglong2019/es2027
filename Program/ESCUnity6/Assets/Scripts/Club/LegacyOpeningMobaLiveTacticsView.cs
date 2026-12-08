using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using LanePlan = ESportsClub.Club.LegacyOpeningMobaTactics.LanePlan;
using static ESportsClub.Club.LegacyOpeningMobaSpectatorView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaLiveTacticsView
    {
        private static readonly string[] Titles = { "打野游走", "中单游走", "上路态度", "中路态度", "下路态度", "防守态度" };
        private static readonly string[] Roaming = { "游走中路", "游走上路", "游走下路", "全面游走", "关注自身" };
        private static readonly string[] LaneAttitude = { "保守", "普通", "激进" };
        private static readonly Color Selected = new(0.18f, 0.48f, 0.67f);
        private static readonly Color Available = new(0.17f, 0.26f, 0.38f);
        private readonly GameObject root;
        private readonly RectTransform common;
        private readonly RoutingOptions routing;
        private readonly Button commonTab, routingTab;
        private readonly int[] selected = new int[LegacyOpeningMobaTactics.InstructionCount];
        private readonly Image[][] buttons = new Image[LegacyOpeningMobaTactics.InstructionCount][];

        internal LegacyOpeningMobaLiveTacticsView(Transform parent, Font font, Action<int[], LanePlan> close)
        {
            var overlay = Rect("Live Tactics", parent, 0, 1, 0, 1);
            root = overlay.gameObject;
            root.AddComponent<Image>().color = new Color(0.015f, 0.025f, 0.055f, 0.82f);
            var panel = Rect("Tactics Panel", overlay, 0.16f, 0.84f, 0.11f, 0.89f);
            panel.gameObject.AddComponent<Image>().color = new Color(0.078f, 0.12f, 0.19f);
            Label("Title", panel, font, "赛中战术", 27, 0.04f, 0.96f, 0.895f, 0.985f);
            commonTab = MakeButton("Show Common Tactics", panel, font, "常用战术", 0.036f, 0.223f, 0.791f, 0.879f).Button;
            routingTab = MakeButton("Show Lane Routing", panel, font, "自定义分路", 0.23f, 0.427f, 0.791f, 0.879f).Button;
            commonTab.onClick.AddListener(() => SelectTab(custom: false));
            routingTab.onClick.AddListener(() => SelectTab(custom: true));
            common = Rect("Common Tactics", panel, 0.036f, 0.964f, 0.175f, 0.765f);
            routing = new RoutingOptions(Rect("Lane Routing", panel, 0.036f, 0.964f, 0.175f, 0.765f), font);
            for (int row = 0; row < buttons.Length; row++)
            {
                int index = row;
                var instruction = (Instruction)index;
                var (min, max) = LegacyOpeningMobaTactics.InstructionRange(instruction);
                float top = 1f - index / (float)buttons.Length;
                var item = Rect(instruction.ToString(), common, 0, 1, top - 0.145f, top);
                Label("Instruction", item, font, Titles[index], 19, 0.015f, 0.20f, 0, 1, TextAnchor.MiddleLeft);
                buttons[index] = new Image[max - min + 1];
                float width = 0.79f / buttons[index].Length;
                var labels = instruction is Instruction.JungleGank or Instruction.MidGank ? Roaming : LaneAttitude;
                for (int raw = min; raw <= max; raw++)
                {
                    int value = raw;
                    float left = 0.21f + (raw - min) * width;
                    var option = MakeButton($"Option {raw}", item, font, labels[raw], left, left + width - 0.009f,
                        0.11f, 0.89f);
                    buttons[index][raw - min] = option.Button.image;
                    option.Button.onClick.AddListener(() =>
                    {
                        selected[index] = value;
                        Highlight(index);
                    });
                }
            }
            MakeButton("Cancel Tactics", panel, font, "取消", 0.62f, 0.77f, 0.047f, 0.157f)
                .Button.onClick.AddListener(() =>
                {
                    root.SetActive(false);
                    close(null, default);
                });
            MakeButton("Confirm Tactics", panel, font, "确认", 0.79f, 0.94f, 0.047f, 0.157f)
                .Button.onClick.AddListener(() =>
                {
                    root.SetActive(false);
                    close(selected, routing.Plan);
                });
            root.SetActive(false);
        }

        internal void Open(IReadOnlyList<int> instructions, LanePlan lanes)
        {
            for (int i = 0; i < selected.Length; i++)
            {
                selected[i] = instructions[i];
                Highlight(i);
            }
            routing.Load(lanes);
            SelectTab(lanes.Enabled);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }

        private void Highlight(int instruction)
        {
            var (min, _) = LegacyOpeningMobaTactics.InstructionRange((Instruction)instruction);
            for (int i = 0; i < buttons[instruction].Length; i++)
                buttons[instruction][i].color = min + i == selected[instruction] ? Selected : Available;
        }

        private void SelectTab(bool custom)
        {
            common.gameObject.SetActive(!custom);
            routing.Root.SetActive(custom);
            commonTab.image.color = custom ? Available : Selected;
            routingTab.image.color = custom ? Selected : Available;
        }

        private sealed class RoutingOptions
        {
            private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
            private static readonly string[] Lanes = { "自动", "上路", "中路", "下路" };
            private readonly Button automatic, custom;
            private readonly Button[,] choices = new Button[Positions.Length, Lanes.Length];
            internal GameObject Root { get; }
            internal LanePlan Plan { get; private set; }

            internal RoutingOptions(RectTransform root, Font font)
            {
                Root = root.gameObject;
                automatic = MakeButton("Automatic Routing", root, font, "系统分配", 0f, 0.21f, 0.861f, 1f).Button;
                custom = MakeButton("Custom Routing", root, font, "自定义分配", 0.225f, 0.45f, 0.861f, 1f).Button;
                automatic.onClick.AddListener(() => Load(new LanePlan(false, Plan.Mask)));
                custom.onClick.AddListener(() => Load(new LanePlan(true, Plan.Mask)));
                Label("Routing Rules", root, font, "中后期按优势方分路，劣势方同位置跟随。深后期按主攻线调度。",
                    17, 0.015f, 0.985f, 0.727f, 0.85f, TextAnchor.MiddleLeft);

                for (int position = 0; position < Positions.Length; position++)
                {
                    int slot = position;
                    float top = 0.708f - position * 0.141f;
                    var row = Rect($"Position {slot}", root, 0, 1, top - 0.124f, top);
                    Label("Position", row, font, Positions[position], 19, 0.015f, 0.20f, 0f, 1f, TextAnchor.MiddleLeft);
                    for (int option = 0; option < Lanes.Length; option++)
                    {
                        int lane = option - 1;
                        float left = 0.21f + option * 0.1975f;
                        var choice = MakeButton($"Lane {lane}", row, font, Lanes[option], left, left + 0.187f, 0.03f, 0.97f).Button;
                        choice.onClick.AddListener(() => Load(Plan.WithAssignment(slot, lane)));
                        choices[slot, option] = choice;
                    }
                }
            }

            internal void Load(LanePlan plan)
            {
                Plan = plan;
                automatic.image.color = plan.Enabled ? Available : Selected;
                custom.image.color = plan.Enabled ? Selected : Available;
                for (int position = 0; position < Positions.Length; position++)
                {
                    int assignment = plan.GetAssignment(position);
                    for (int option = 0; option < Lanes.Length; option++)
                    {
                        var choice = choices[position, option];
                        choice.interactable = plan.Enabled;
                        choice.image.color = option - 1 == assignment ? Selected : Available;
                    }
                }
            }
        }
    }
}
