using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using Definition = ESportsClub.Simulation.LegacyMobaLaneSkills.Definition;
using Effect = ESportsClub.Simulation.LegacyMobaLaneSkills.Effect;
using MatchClock = ESportsClub.Simulation.LegacyMobaMatchClock;
using Skill = ESportsClub.Club.LegacyStarterRoster.HeroSkill;

namespace ESportsClub.Club
{
    // UISkillDetailHint shares one non-blocking UISKillDetail window across the entire draft.
    public sealed class LegacyOpeningMobaSkillHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        private Panel panel;
        private Skill skill;
        private int level;
        private bool active;
        private bool classOnly;

        internal static string Concealment(Skill skill) => skill.HiddenUses <= 0 ? "" :
            Localize($"隐藏概率 {skill.HidePercent}% · 剩余 {skill.HiddenUses} 次",
                $"Hidden · {skill.HidePercent}% chance · " + (skill.HiddenUses == 1 ? "1 use left" : $"{skill.HiddenUses} uses left"));

        internal static void Bind(Component source, Panel window, Skill candidate, (int Level, string Type) preview,
            bool classOnly = false)
        {
            if (!source.TryGetComponent<LegacyOpeningMobaSkillHint>(out var hint))
                hint = source.gameObject.AddComponent<LegacyOpeningMobaSkillHint>();
            hint.Hide();
            hint.panel = window;
            hint.skill = candidate;
            hint.level = preview.Level;
            hint.active = preview.Type != "NONE";
            hint.classOnly = classOnly;
        }

        public void OnPointerEnter(PointerEventData data) => Show();
        public void OnPointerExit(PointerEventData data) => Hide();
        public void OnSelect(BaseEventData data) => Show();
        public void OnDeselect(BaseEventData data) => Hide();
        private void OnDisable() => Hide();
        private void Show() => panel?.Show((RectTransform)transform, skill, level, active, classOnly);
        private void Hide() => panel?.Hide((RectTransform)transform);

        internal sealed class Panel
        {
            private static readonly string[] Types = { "Dart", "MeleeAttack", "RemotePoke", "Protect", "Common" };
            private readonly RectTransform parent;
            private readonly Font font;
            private readonly Catalog rules;
            private readonly Func<string, string> localize;
            private readonly Func<string, Sprite> typeIcon;
            private readonly Func<Skill, Sprite> targetIcon;
            private readonly bool researchResult;
            private RectTransform root, owner;
            private float originalHeight, originalBody, originalBodyY, originalCounters;

            internal Panel(RectTransform parent, Font font, Catalog rules, Func<string, string> localize,
                Func<string, Sprite> typeIcon, Func<Skill, Sprite> targetIcon, bool researchResult = false)
            {
                this.parent = parent;
                this.font = font;
                this.rules = rules;
                this.localize = localize;
                this.typeIcon = typeIcon;
                this.targetIcon = targetIcon;
                this.researchResult = researchResult;
            }

            internal void Hide(RectTransform source = null)
            {
                if (root == null || source != null && source != owner)
                    return;
                root.gameObject.SetActive(false);
                owner = null;
            }

            internal void Show(RectTransform source, Skill skill, int level, bool active, bool classOnly)
            {
                if (!source.gameObject.activeInHierarchy)
                    return;
                if (root == null)
                {
                    root = UnityEngine.Object.Instantiate(Resources.Load<RectTransform>("UI/Club/moba_skill_detail"), parent, false);
                    root.name = "Skill Detail";
                    root.anchorMin = root.anchorMax = parent.pivot;
                    originalHeight = root.rect.height;
                    originalBody = ((RectTransform)root.Find("Content")).rect.height;
                    originalBodyY = ((RectTransform)root.Find("Content")).anchoredPosition.y;
                    originalCounters = ((RectTransform)root.Find("Restraint")).anchoredPosition.y;
                }
                owner = source;
                root.SetAsLastSibling();
                root.gameObject.SetActive(true);
                var definition = rules.LaneSkill(skill.EffectId);
                string type = definition.Type;
                Label(root.Find("Name"), localize(rules.GetSkillNameKey(skill.EffectId)) + " · " + TypeName(type), 20);
                var item = root.Find("Item");
                item.Find("Type").GetComponent<Image>().sprite = typeIcon(type);
                var target = item.Find("Hero").GetComponent<Image>();
                target.sprite = targetIcon(skill);
                target.preserveAspect = true;
                item.GetComponentInChildren<LegacyRosterSegmentedBar>().Show(skill.Stars / 5f);
                string stars = Localize($"{skill.Stars} 星", skill.Stars == 1 ? "1 star" : $"{skill.Stars} stars");
                // A research report has no match context, even for a hero-specific result.
                bool baseEffect = classOnly || researchResult;
                int effectLevel = Math.Clamp(baseEffect ? skill.Stars : level, 1, 5);
                string description;
                if (!baseEffect && !active)
                    description = Localize("士气较差，本局装备后也不会生效。", "Bad morale disables this skill even if equipped.");
                else
                    description = EffectDescription(definition, effectLevel, baseEffect);
                if (classOnly)
                    description += "\n" + Localize("选择该类别的英雄后，熟练度和士气会影响本局效果。",
                        "Select a hero to see how mastery and morale affect this skill.");
                string hidden = skill.HiddenUses > 0 ? " · " + Concealment(skill) : "";
                var body = (RectTransform)root.Find("Content");
                Label(body, stars + hidden + " · " + description, 16);
                // The original box is too short for a concealed skill with two translated effects.
                float extra = Mathf.Clamp(Mathf.Ceil(body.GetComponent<Text>().preferredHeight) + 4 - originalBody,
                    0, Mathf.Max(0, parent.rect.height - originalHeight));
                body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, originalBody + extra);
                body.anchoredPosition = new Vector2(body.anchoredPosition.x, originalBodyY - extra * .5f);
                var counters = (RectTransform)root.Find("Restraint");
                counters.anchoredPosition = new Vector2(counters.anchoredPosition.x, originalCounters - extra);
                root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, originalHeight + extra);
                Relations("Kezhi", Localize("同熟练度 · 克制", "Equal mastery · Counters"), other => rules.Counters(type, other));
                Relations("Beike", Localize("同熟练度 · 被克制", "Equal mastery · Countered by"), other => rules.Counters(other, type));

                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, source);
                var area = parent.rect;
                Vector2 half = root.rect.size / 2f;
                float x = bounds.center.x < area.center.x ? bounds.max.x + half.x + 10 : bounds.min.x - half.x - 10;
                root.anchoredPosition = new Vector2(Mathf.Clamp(x, area.xMin + half.x, area.xMax - half.x),
                    Mathf.Clamp(bounds.center.y, area.yMin + half.y, area.yMax - half.y));
            }

            private void Relations(string name, string heading, Func<string, bool> applies)
            {
                var group = root.Find("Restraint/" + name);
                Label(group.Find("Text/Text (1)"), heading, 17);
                var types = Types.Where(applies).ToArray();
                group.Find("None").gameObject.SetActive(types.Length == 0);
                Label(group.Find("None/Text (1)"), Localize("无", "None"), 16);
                for (int i = 0; i < 4; i++)
                {
                    var row = group.Find(i == 0 ? "Item" : $"Item ({i})");
                    row.gameObject.SetActive(i < types.Length);
                    if (i >= types.Length)
                        continue;
                    row.Find("Icon").GetComponent<Image>().sprite = typeIcon(types[i]);
                    Label(row.Find("Name"), TypeName(types[i]), 16);
                }
            }

            private void Label(Transform node, string copy, int size)
            {
                if (!node.TryGetComponent<Text>(out var label))
                {
                    label = node.gameObject.AddComponent<Text>();
                    label.font = font;
                    label.fontSize = label.resizeTextMaxSize = size;
                    label.resizeTextMinSize = 12;
                    label.resizeTextForBestFit = true;
                    label.alignment = TextAnchor.MiddleCenter;
                    label.supportRichText = label.raycastTarget = false;
                }
                label.text = copy;
            }

            internal static string EffectDescription(Simulation.LegacyMobaLaneSkills.Skill definition, int effectLevel, bool baseEffect)
            {
                if (definition.Type == "Common")
                    return Localize("普通系无法形成技巧克制，对线时不会触发扣减小兵收益的效果。",
                        "Normal skills cannot counter other types, so they cannot deny minion rewards in lane.");
                return (baseEffect ? Localize("基础效果", "Base effect") :
                    Localize($"对线效果 {effectLevel} 级", $"Lane effect Lv. {effectLevel}")) + "\n" +
                    string.Join("\n", definition.Mastery[effectLevel - 1].Select(Describe));
            }

            internal static string TypeName(string type) => type switch
            {
                "Dart" => Localize("爆发系", "Burst"),
                "MeleeAttack" => Localize("近身系", "Melee"),
                "RemotePoke" => Localize("远程系", "Ranged"),
                "Protect" => Localize("辅助系", "Support"),
                "Common" => Localize("普通系", "Normal"),
                _ => Localize("无生效技巧", "No active skill")
            };

            // Lane damage uses multiples of the normal hit. Convert hero ticks to game time.
            private static string Describe(Definition data)
            {
                int chance = Mathf.RoundToInt(data.First * 100);
                int hits = (int)data.First;
                int count = data.Second;
                switch (data.Kind)
                {
                    case Effect.AttckCD:
                        return Localize($"冷却 {count * MatchClock.SecondsPerTick} 秒，下次消耗额外造成 {hits} 倍攻击伤害。",
                            $"After {count * MatchClock.SecondsPerTick} s, the next trade adds {hits}× attack damage.");
                    case Effect.EveryAttckChance:
                        return Localize($"每次消耗有 {chance}% 概率额外造成 {count} 倍攻击伤害。",
                            $"{chance}% chance per trade to add {count}× attack damage.");
                    case Effect.AttckTimesCD:
                        return Localize($"冷却 {data.Third * MatchClock.SecondsPerTick} 秒，接下来 {count} 次消耗各追加 {hits} 倍攻击伤害。",
                            $"After {data.Third * MatchClock.SecondsPerTick} s, each of the next {count} trades adds {hits}× attack damage.");
                    case Effect.RangeAlliesTimesAddAttck:
                        string allies = count == 1 ? "1 ally" : $"{count} allies";
                        return Localize($"{hits} 格内最多 {count} 名队友，每 {data.Third + 1} 次消耗追加 {data.Fourth} 倍攻击伤害。",
                            $"Up to {allies} within {hits} tiles gain {data.Fourth}× extra attack damage every {data.Third + 1} trades.");
                    case Effect.RangeEnemyTimesReduceAttck:
                        return Localize("削弱敌方攻击的效果在当前对线中不会触发。",
                            "Enemy attack reduction does not trigger in lane.");
                    default:
                        string reward = data.Kind == Effect.LostCreepMoneyChance ? Localize("金币", "gold") :
                            data.Kind == Effect.LostCreepExpChance ? Localize("经验", "XP") : Localize("金币和经验", "gold and XP");
                        string minions = count == 1 ? "1 minion" : $"{count} minions";
                        return Localize($"克制时有 {chance}% 概率让对手少获 {count} 个小兵的{reward}。",
                            $"When countering, deny {reward} from {minions} with {chance}% probability.");
                }
            }
        }
    }
}
