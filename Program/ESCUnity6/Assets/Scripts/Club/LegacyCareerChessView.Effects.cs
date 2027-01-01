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
        // HeroHud/Item/Tip in Sim/MobaWarChess. Button is a transparent holder in the
        // source prefab. Keep all picking on the board underneath the target.
        private sealed class TargetTip
        {
            private readonly RectTransform root;
            private readonly GameObject opponent, ally;
            private bool visible;

            internal TargetTip(RectTransform bar, Sprite background, Sprite attack, Sprite support)
            {
                RectTransform Part(string name, RectTransform parent, float width, float height, float y, Sprite sprite)
                {
                    var rect = LegacyOpeningScheduleView.Rect(name, parent, Vector2.one * .5f, Vector2.one * .5f);
                    rect.gameObject.layer = parent.gameObject.layer;
                    rect.sizeDelta = new Vector2(width, height);
                    rect.anchoredPosition = new Vector2(0, y);
                    if (sprite != null)
                    {
                        var image = rect.gameObject.AddComponent<Image>();
                        image.sprite = sprite;
                        image.raycastTarget = false;
                    }
                    return rect;
                }
                root = Part("Tip", bar, 61, 75, 0, background);
                root.pivot = new Vector2(.5f, 0);
                var holder = Part("Button", root, 107, 189, -57, null);
                opponent = Part("Op", holder, 42, 42, 63.5f, attack).gameObject;
                ally = Part("Self", holder, 39, 46, 63.5f, support).gameObject;
                Hide();
            }

            internal void Hide()
            {
                visible = false;
                root.localScale = new Vector3(1, 0, 1);
                root.gameObject.SetActive(false);
            }

            internal void Aim(bool show, bool enemy, RectTransform number)
            {
                visible = show;
                if (!show)
                    return;
                // This HUD also shows numeric health above the original four effect slots.
                var bar = ((RectTransform)root.parent).rect;
                float top = Mathf.LerpUnclamped(bar.yMin, bar.yMax, number.anchorMax.y) + number.anchoredPosition.y;
                root.anchoredPosition = Vector2.up * (top + 2);
                opponent.SetActive(enemy);
                ally.SetActive(!enemy);
                root.gameObject.SetActive(true);
            }

            internal void Tick(float seconds)
            {
                if (!root.gameObject.activeSelf)
                    return;
                float y = Mathf.MoveTowards(root.localScale.y, visible ? 1f : 0f, seconds / .1f);
                root.localScale = new Vector3(1, y, 1);
                if (y == 0 && !visible)
                    root.gameObject.SetActive(false);
            }
        }

        private readonly TargetTip[] targetTips = new TargetTip[10];

        // Ten heroes and the tower share one action track. Retain the original
        // action-value anchors and move only badges that crowd their neighbours.
        private readonly Text[] gaugeValues = new Text[11];
        private readonly int[] gaugeOrder = new int[11];
        private readonly (float Start, int Count)[] gaugeGroups = new (float, int)[11];

        private void LayoutGauges()
        {
            RectTransform Marker(int i) => i == speedMarkers.Length ? towerMarker : speedMarkers[i];
            int count = 0;
            for (int i = 0; i < gaugeValues.Length; i++)
            {
                var marker = Marker(i);
                if (!marker.gameObject.activeSelf)
                    continue;
                int at = count++;
                while (at > 0)
                {
                    int previous = gaugeOrder[at - 1];
                    float delta = marker.anchorMin.x - Marker(previous).anchorMin.x;
                    if (delta > 0 || delta == 0 && previous != frame.ActiveIndex)
                        break;
                    gaugeOrder[at--] = previous;
                }
                gaugeOrder[at] = i;
            }

            float width = progress.rect.width;
            float gap = speedMarkers[0].rect.width + 6;
            // Neighbouring runs that overlap share a centre, preserving their order.
            // Removing one gap per index makes each merged run a weighted average.
            int groups = 0;
            for (int i = 0; i < count; i++)
            {
                float start = Marker(gaugeOrder[i]).anchorMin.x * width - gap * i;
                int size = 1;
                while (groups > 0 && gaugeGroups[groups - 1].Start > start)
                {
                    var left = gaugeGroups[--groups];
                    start = (left.Start * left.Count + start * size) / (left.Count + size);
                    size += left.Count;
                }
                gaugeGroups[groups++] = (start, size);
            }
            int placed = 0;
            for (int i = 0; i < groups; i++)
            {
                var group = gaugeGroups[i];
                float start = Mathf.Clamp(group.Start, 0, width - gap * (count - 1));
                for (int j = 0; j < group.Count; j++, placed++)
                {
                    int index = gaugeOrder[placed];
                    var marker = Marker(index);
                    float shift = start + gap * placed - marker.anchorMin.x * width;
                    marker.anchoredPosition = new Vector2(shift, 0);
                    // Show the actual charge opposite the lane name if displaced by a point or more.
                    var value = gaugeValues[index];
                    bool displaced = Mathf.Abs(shift) >= width / 125f;
                    value.gameObject.SetActive(displaced);
                    if (!displaced)
                        continue;
                    bool tower = marker == towerMarker;
                    int side = tower ? 1 - frame.AttackingSide : frame.Pieces[index].Side;
                    float charge = tower ? board.TowerActionValue : frame.Pieces[index].ActionValue;
                    value.rectTransform.anchoredPosition = new Vector2(0, side == 0 ? -46 : 46);
                    value.text = Mathf.FloorToInt(Mathf.Min(charge, 100)) + "%";
                }
            }
        }

        private readonly Image[] overheadAttacks = new Image[10];
        private const float AttackIconSize = 34f;
        private static readonly Vector2 SkillOffset = new(-60.6f, 4.8f), SkillValueOffset = new(3.3f, -5.9f);

        private static Sprite AttackSprite(string path) => string.IsNullOrEmpty(path) ? null : Resources.Load<Sprite>(path);

        // HeroHud/Item/skill/value in Sim/MobaWarChess displays _skillAttack on both teams.
        // Its parent image and border are disabled in the prefab. Only the value is visible.
        private void BindOverheadAttacks()
        {
            var attacks = LegacyPlayerCareer.ResearchRules.attacks;
            for (int index = 0; index < overheadAttacks.Length; index++)
            {
                var combat = index < frame.Pieces.Count ? frame.Pieces[index].Participant.Combat : null;
                var sprite = combat == null ? null : AttackSprite(System.Array.Find(attacks,
                    attack => attack.id == combat.AttackSkillId)?.icon);
                var icon = overheadAttacks[index];
                if (icon == null)
                {
                    if (sprite == null)
                        continue;
                    var bar = healthBars[index];
                    var center = Vector2.one * .5f;
                    var skill = LegacyOpeningScheduleView.Rect("skill", bar, center, center);
                    skill.gameObject.layer = bar.gameObject.layer;
                    skill.sizeDelta = Vector2.one * 28;
                    skill.anchoredPosition = SkillOffset;
                    var value = LegacyOpeningScheduleView.Rect("value", skill, center, center);
                    value.gameObject.layer = bar.gameObject.layer;
                    value.sizeDelta = Vector2.one * AttackIconSize;
                    value.anchoredPosition = SkillValueOffset;
                    icon = overheadAttacks[index] = value.gameObject.AddComponent<Image>();
                    icon.raycastTarget = false;
                }
                icon.sprite = sprite;
                icon.transform.parent.gameObject.SetActive(sprite != null);
            }
        }

        private struct HealthPlacement
        {
            internal RectTransform Bar;
            internal Vector2 Origin, Point;
            internal float Height;
        }

        private readonly HealthPlacement[] placements = new HealthPlacement[10];
        private readonly Rect[] healthBounds = new Rect[10];

        // Keep the original HP anchor until projected bars meet in the full-board view.
        // Work in HUD coordinates so the same spacing holds at either canvas scale.
        private void PositionHealthBars()
        {
            Vector2 size = healthContainer.rect.size;
            var hp = (RectTransform)healthFill[0].transform.parent;
            var iconMin = SkillOffset + SkillValueOffset - Vector2.one * (AttackIconSize * .5f);
            float width = hp.anchoredPosition.x + hp.rect.xMax - iconMin.x;
            float spacing = width + 8f;
            int count = 0;
            for (int i = 0; i < frame.Pieces.Count; i++)
            {
                var bar = healthBars[i];
                if (!frame.Pieces[i].IsAlive || !bar.gameObject.activeSelf)
                    continue;
                var anchor = stage.PortraitViewport(i, .65f);
                bar.anchorMin = bar.anchorMax = anchor;
                var point = Vector2.Scale(size, anchor);
                var number = healthLabels[i].rectTransform;
                float top = Mathf.LerpUnclamped(bar.rect.yMin, bar.rect.yMax, number.anchorMax.y)
                    + number.anchoredPosition.y;
                // Insertion order from near to far lets the back row clear the front row's
                // numbers and any active buff strip without moving a bar down into its hero.
                int at = count++;
                while (at > 0 && placements[at - 1].Origin.y > point.y)
                {
                    placements[at] = placements[at - 1];
                    at--;
                }
                placements[at] = new HealthPlacement { Bar = bar, Origin = point, Point = point, Height = top - iconMin.y + 4f };
            }

            // The imported HP background is wider than its Item parent. Spread a crowded row
            // about its original centre, preserving the frame, fill, effect icons and label sizes.
            for (int pass = 0; pass < count; pass++)
            {
                bool changed = false;
                for (int i = 0; i < count; i++)
                    for (int j = i + 1; j < count; j++)
                    {
                        ref var a = ref placements[i];
                        ref var b = ref placements[j];
                        if (b.Origin.y - a.Origin.y > 20f)
                            break;
                        float gap = b.Point.x - a.Point.x;
                        if (Mathf.Abs(gap) >= spacing || Mathf.Abs(gap) < 1f)
                            continue;
                        float shift = Mathf.Sign(gap) * (spacing - Mathf.Abs(gap)) * .5f;
                        a.Point.x -= shift;
                        b.Point.x += shift;
                        changed = true;
                    }
                if (!changed)
                    break;
            }
            for (int i = 0; i < count; i++)
            {
                ref var current = ref placements[i];
                for (int j = 0; j < i; j++)
                {
                    ref var front = ref placements[j];
                    if (Mathf.Abs(front.Point.x - current.Point.x) < spacing - 3f)
                        current.Point.y = Mathf.Max(current.Point.y, front.Point.y + front.Height);
                }
                current.Bar.anchoredPosition = current.Point - current.Origin;
                // The imported frame extends 1.5 px beyond the HP image on the right.
                healthBounds[i] = new Rect(current.Point + iconMin, new Vector2(width + 2f, current.Height));
            }
            popText.Arrange(healthBounds, count);
        }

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
                EffectKind.MoveLock or EffectKind.PlayerTransfer => "buff_qita",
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
