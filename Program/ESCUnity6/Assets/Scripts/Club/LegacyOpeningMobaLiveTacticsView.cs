using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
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
        private readonly int[] selected = new int[LegacyOpeningMobaTactics.InstructionCount];
        private readonly Image[][] buttons = new Image[LegacyOpeningMobaTactics.InstructionCount][];

        internal LegacyOpeningMobaLiveTacticsView(Transform parent, Font font, Action<int[]> close)
        {
            var overlay = Rect("Live Tactics", parent, 0, 1, 0, 1);
            root = overlay.gameObject;
            root.AddComponent<Image>().color = new Color(0.015f, 0.025f, 0.055f, 0.82f);
            var panel = Rect("Tactics Panel", overlay, 0.16f, 0.84f, 0.15f, 0.85f);
            panel.gameObject.AddComponent<Image>().color = new Color(0.078f, 0.12f, 0.19f);
            Label("Title", panel, font, "赛中战术", 27, 0.04f, 0.96f, 0.84f, 0.97f);
            for (int row = 0; row < buttons.Length; row++)
            {
                int index = row;
                var instruction = (Instruction)index;
                var (min, max) = LegacyOpeningMobaTactics.InstructionRange(instruction);
                float top = 0.83f - index * 0.107f;
                var item = Rect(instruction.ToString(), panel, 0.036f, 0.964f, top - 0.097f, top);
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
                    close(null);
                });
            MakeButton("Confirm Tactics", panel, font, "确认", 0.79f, 0.94f, 0.047f, 0.157f)
                .Button.onClick.AddListener(() =>
                {
                    root.SetActive(false);
                    close(selected);
                });
            root.SetActive(false);
        }

        internal void Open(IReadOnlyList<int> instructions)
        {
            for (int i = 0; i < selected.Length; i++)
            {
                selected[i] = instructions[i];
                Highlight(i);
            }
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }

        private void Highlight(int instruction)
        {
            var (min, _) = LegacyOpeningMobaTactics.InstructionRange((Instruction)instruction);
            for (int i = 0; i < buttons[instruction].Length; i++)
                buttons[instruction][i].color = min + i == selected[instruction] ? Selected : Available;
        }
    }
}
