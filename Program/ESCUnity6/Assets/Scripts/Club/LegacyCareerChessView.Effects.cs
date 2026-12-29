using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using EffectKind = ESportsClub.Simulation.LegacyCareerChessBoard.TalentBuffKind;
using EffectSource = ESportsClub.Simulation.LegacyCareerChessBoard.EffectSource;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyCareerChessView
    {
        // EMMobaWarChessHeroHud has four slots. Longer descriptions remain in the participant panel.
        private sealed class EffectStrip
        {
            internal readonly RectTransform Root;
            internal readonly (Image Icon, Image Background, Image Border)[] Cells = new (Image, Image, Image)[4];

            internal EffectStrip(RectTransform prefab, RectTransform parent)
            {
                Root = Object.Instantiate(prefab, parent, false);
                Root.name = "buffers";
                foreach (var element in Root.GetComponentsInChildren<Transform>(true))
                    element.gameObject.layer = parent.gameObject.layer;
                for (int slot = 0; slot < Cells.Length; slot++)
                {
                    var cell = Root.GetChild(slot);
                    Cells[slot] = (cell.Find("Icon").GetComponent<Image>(), cell.Find("IconBg").GetComponent<Image>(),
                        cell.Find("IconBg/Kuang").GetComponent<Image>());
                }
            }
        }

        private readonly RectTransform effectStrip;
        private readonly Dictionary<string, Sprite> effectIcons;
        private readonly EffectStrip[] overhead = new EffectStrip[10];
        private readonly List<(EffectKind Kind, int Ability, float Value, int Turns, EffectSource Source, int Threshold)>
            activeEffects = new(8);

        private void RenderOverheadEffects(int index)
        {
            board.CollectBattleEffects(index, activeEffects);
            var strip = overhead[index];
            if (activeEffects.Count == 0)
            {
                if (strip != null && strip.Root.gameObject.activeSelf)
                {
                    strip.Root.gameObject.SetActive(false);
                    healthLabels[index].rectTransform.anchoredPosition = Vector2.zero;
                }
                return;
            }
            strip ??= overhead[index] = new EffectStrip(effectStrip, healthBars[index]);
            strip.Root.gameObject.SetActive(true);
            var number = healthLabels[index].rectTransform;
            var parent = healthBars[index].rect;
            float valueBottom = Mathf.LerpUnclamped(parent.yMin, parent.yMax, number.anchorMin.y);
            float iconsTop = strip.Root.anchoredPosition.y + strip.Root.rect.yMax;
            number.anchoredPosition = new Vector2(0, Mathf.Ceil(iconsTop + 3f - valueBottom));
            for (int i = 0; i < strip.Cells.Length; i++)
            {
                var cell = strip.Cells[i];
                cell.Icon.transform.parent.gameObject.SetActive(i < activeEffects.Count);
                if (i >= activeEffects.Count)
                    continue;
                var effect = activeEffects[i];
                PaintEffect(cell.Icon, cell.Background, cell.Border, effect.Kind, effect.Ability, effect.Value);
            }
        }

        private void PaintEffect(Image icon, Image background, Image border, EffectKind kind, int ability, float value)
        {
            string name = kind switch
            {
                EffectKind.Shield or EffectKind.PhysicalShield or EffectKind.MagicShield => "buff_hp",
                EffectKind.ActionReset or EffectKind.Speed => "buff_move",
                EffectKind.MoveLock => "buff_qita",
                _ => ability switch
                {
                    0 => "buff_hp", 1 => "buff_wg", 2 => "buff_mg", 3 => "buff_wk",
                    4 => "buff_mk", 5 => "buff_wc", 6 => "buff_mc", _ => "buff_qita"
                }
            };
            icon.sprite = effectIcons[name];
            bool negative = value < 0 || kind == EffectKind.MoveLock;
            background.color = negative ? new Color32(50, 31, 33, 255) : new Color32(37, 54, 46, 255);
            border.color = negative ? new Color32(230, 36, 66, 255) : new Color32(53, 224, 131, 255);
        }
    }
}
