using System;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Strike = ESportsClub.Simulation.LegacyMobaLiveFrame.BattleResult.Strike;
using BattleCard = ESportsClub.Club.LegacyOpeningMobaSpectatorDetails.BattleCard;
using Effect = ESportsClub.Club.LegacyOpeningSave.BattleEffect;
using Entry = ESportsClub.Simulation.LegacyMobaOriginalBattleRules.EntryEffects;
using BuffKind = ESportsClub.Simulation.LegacyMobaOriginalBattleRules.BuffKind;

namespace ESportsClub.Club
{
    // Visual playback of an already committed decision. Never advance the match or issue another order here.
    internal sealed partial class LegacyOpeningMobaBattlePlayback : MonoBehaviour
    {
        private sealed class Row
        {
            internal RectTransform Champion;
            internal Vector2 Origin;
            internal Text Name, Level;
            internal GameObject Dead, Attack, Target, Reward;
            internal Transform Health;
            internal readonly Image[] Icons = new Image[(int)Effect.SecondTrait + 1];

            internal void Rest() => Champion.anchoredPosition = Origin;
            internal void Show(string name, int level, float hp, bool attacking, bool hit, bool summary)
            {
                Name.text = name + (hp <= 0 ? Localize(" · 阵亡", " · Dead") : "");
                Name.color = hit ? new Color32(255, 165, 135, 255) : Color.white;
                Level.text = $"Lv.{level}";
                Dead.SetActive(hp <= 0);
                Health.localScale = new Vector3(Mathf.Clamp01(hp), 1, 1);
                Attack.SetActive(attacking);
                Target.SetActive(hit);
                if (Reward != null)
                    Reward.SetActive(summary);
            }
        }

        private readonly Row[] rows = new Row[10];
        private readonly Text[] counters = new Text[2];
        private LegacyMobaLiveFrame frame;
        private LegacyMobaPlayback playback;
        private string[] names;
        private Text title, caption;
        private Button quick, back, pause, replay, previous, next;
        private Button[] reviewButtons;
        private string reviewTitle;
        private GameObject orders;
        private ScrollRect log;
        private Text lines;
        private string summary;
        private Vector2 fullLogMargin;
        private (float Health, float Max, int Level)[] visiblePlayers;
        private RectTransform detail;
        private BattleCard participant;
        private int pinned = -1;
        private Effect pinnedEffect;
        private RectTransform selection;
        private Sprite other, ability;
        private int current, hover = -1;
        private bool paused;
        private float elapsed;
        // BattleCo waits once before combat, then plays a 0.42 s attack and a 0.25 s reaction.
        private const float OpeningDelay = .5f;
        private const float HitDuration = Motion.ContactAt + .25f;

        private static string Pair(Strike hit, string[] names)
        {
            string round = hit.Round == 0 ? Localize("先手", "Initiative") : Localize($"第 {hit.Round} 回合", $"Round {hit.Round}");
            return $"{round} · {names[hit.Attacker]} → {names[hit.Target]}";
        }

        internal static string Describe(Strike hit, string[] names) => Pair(hit, names) +
            Localize($" · 伤害 {hit.Damage}", $" · {hit.Damage} damage") +
            (hit.Killed ? Localize(" · 击杀", " · Kill") : "");

        internal void Bind(LegacyMobaLiveFrame resolved, LegacyMobaPlayback controls, string[] players, BattleCard card)
        {
            participant = card;
            frame = resolved;
            playback = controls;
            names = players;
            title = transform.Find("Bg/Title").GetComponent<Text>();
            back = transform.Find("Btn_Back").GetComponent<Button>();
            quick = transform.Find("Btn_QuickFinish").GetComponent<Button>();
            orders = transform.Find("Option").gameObject;
            detail = (RectTransform)transform.Find("BuffDetail");
            detail.gameObject.SetActive(false);
            foreach (var graphic in detail.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            log = transform.Find("Log/Scroll View").GetComponent<ScrollRect>();
            log.gameObject.SetActive(true);
            fullLogMargin = ((RectTransform)log.transform).offsetMin;
            lines = log.content.Find("Text").GetComponent<Text>();
            summary = lines.text;
            caption = Instantiate(title, log.transform.parent, false);
            caption.name = "Current Hit";
            caption.rectTransform.anchoredPosition = new Vector2(0, -48);
            caption.rectTransform.sizeDelta = new Vector2(1215, 62);
            caption.alignment = TextAnchor.MiddleLeft;
            caption.supportRichText = false;
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 14;
            caption.fontSize = caption.resizeTextMaxSize = 23;
            caption.color = Color.white;
            caption.raycastTarget = false;

            var sprites = Resources.LoadAll<Sprite>("UI/common2");
            motion = new Motion(sprites);
            Sprite Icon(string key) => sprites.First(sprite => sprite.name == "icon_buff_" + key);
            other = Icon("other");
            var order = frame.BattleOrder.Value;
            ability = order.type switch
            {
                LegacyMobaEventType.Combat => Icon("playerAttribute_teamfight"),
                LegacyMobaEventType.Kill => Icon("playerAttribute_solo"),
                _ => other
            };
            var icons = new Sprite[(int)Effect.SecondTrait + 1];
            icons[(int)Effect.Hit] = other;
            icons[(int)Effect.Economy] = Icon("economic");
            icons[(int)Effect.Matchups] = Icon("skill_berestraint");
            icons[(int)Effect.Team] = Icon("teammate_buff");
            icons[(int)Effect.Equipment] = Icon("equip_require");
            icons[(int)Effect.StrongPeriod] = Icon("strongPeriod");
            for (int side = 0; side < 2; side++)
            {
                string team = side == 0 ? "Self" : "Op";
                BindOrder(orders.transform.Find(team), side, side == 0 ? frame.Battle.Choice : frame.Battle.Response);
                for (int lane = 0; lane < 5; lane++)
                {
                    int slot = side * 5 + lane;
                    if ((order.slots & (1 << slot)) == 0)
                        continue;
                    var traits = frame.Battle.Effects[slot].Traits;
                    for (int i = 0; i < traits.Length && i < 2; i++)
                        icons[(int)Effect.FirstTrait + i] = Icon("champion_character_" + traits[i].Name.ToLowerInvariant());
                    BindRow(slot, (RectTransform)transform.Find($"Champions/{team}/Combatant {lane}"), icons);
                }
            }

            // Keep the original back and quick-finish buttons in their shared slot.
            pause = CopyButton("Pause Battle");
            replay = CopyButton("Replay Battle");
            previous = CopyButton("Previous Hit", -139);
            next = CopyButton("Next Hit", 139);
            SetLabel(previous, Localize("上一击", "Previous hit"));
            SetLabel(next, Localize("下一击", "Next hit"));
            previous.onClick.AddListener(() => Step(-1));
            next.onClick.AddListener(() => Step(1));
            SetLabel(replay, Localize("回看交锋", "Replay battle"));
            SetLabel(quick, Localize("快速结束交锋", "Skip to result"));
            quick.onClick.AddListener(LegacyTitleSettingsView.PlayClick);
            quick.onClick.AddListener(() => ShowSummary());
            replay.onClick.AddListener(() => StartPlayback(0));
            pause.onClick.AddListener(() => SetPaused(!paused));
            if (frame.Battle.Hits.Count > 0 && (controls.BattleOpen || controls.PausedBattleHit > 0))
                StartPlayback(controls.PausedBattleHit);
            else
                ShowSummary(controls.ReviewingBattle);
        }

        internal void Dismiss()
        {
            var cover = transform.parent.gameObject;
            cover.SetActive(false);
            cover.name = "Closed Battle Result";
            Destroy(cover);
        }

        internal void BindReview(int index, int count, Action<int> open, Action seek)
        {
            reviewTitle = Localize($"交锋 {index + 1}/{count}", $"Battle {index + 1}/{count}");
            title.text = reviewTitle;
            reviewButtons = new[]
            {
                ActionButton("Previous Battle", -229, Localize("上次交锋", "Previous battle"), index > 0, () => open(index - 1)),
                ActionButton("Seek Battle", 0, Localize("定位到此处", "Jump to battle"), true, seek),
                ActionButton("Next Battle", 229, Localize("下次交锋", "Next battle"), index + 1 < count, () => open(index + 1))
            };

            Button ActionButton(string name, float x, string label, bool enabled, Action action)
            {
                var button = CopyButton(name, x);
                var rect = (RectTransform)button.transform;
                rect.sizeDelta = new Vector2(207, rect.sizeDelta.y);
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() =>
                {
                    Dismiss();
                    action();
                });
                button.interactable = enabled;
                SetLabel(button, label);
                button.gameObject.SetActive(true);
                return button;
            }
        }

        private Button CopyButton(string name, float x = -485)
        {
            var button = Instantiate(quick, transform, false);
            button.name = name;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, -457.9f);
            return button;
        }

        private static void SetLabel(Button button, string text) => button.transform.Find("Text").GetComponent<Text>().text = text;

        private void BindOrder(Transform node, int side, LegacyMobaBattleOption option)
        {
            var label = node.GetComponent<Text>();
            label.rectTransform.anchoredPosition = new Vector2(side == 0 ? -500 : 420, 2);
            label.rectTransform.sizeDelta = new Vector2(240, 48);
            label.text = LegacyOpeningMobaSpectatorView.BattleName(option?.Kind ?? LegacyMobaBattleOptionKind.Fight);
            var counterLabel = node.Find("Counter").GetComponent<Text>();
            bool withdrawing = option?.Kind == LegacyMobaBattleOptionKind.FightAndEscape;
            counterLabel.gameObject.SetActive(withdrawing);
            if (withdrawing)
                counters[side] = counterLabel;
            var info = node.Find("i");
            info.gameObject.SetActive(option != null);
            if (option == null)
                return;
            var panel = (RectTransform)info.Find("Panel");
            panel.gameObject.SetActive(false);
            panel.anchoredPosition = new Vector2(side == 0 ? 172 : -185, -124.5f);
            foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            panel.Find("Bg/Title").GetComponent<Text>().text = label.text;
            var text = panel.Find("Text").GetComponent<Text>();
            if (side == 0 && option.Kind == LegacyMobaBattleOptionKind.Escape &&
                frame.Battle.Withdrawal < 0 && frame.Battle.RetreatOdds is { } odds)
            {
                LegacyOpeningMobaSpectatorView.FitOrderDetail(panel, text);
                // Center the longer calculation between the teams, below the strike counter.
                panel.anchoredPosition = new Vector2(282, -155);
                text.text = LegacyOpeningMobaSpectatorView.EscapeDetail(odds, failed: true);
            }
            else
            {
                text.rectTransform.anchoredPosition = new Vector2(175, -116);
                text.rectTransform.sizeDelta = new Vector2(320, 126);
                text.text = LegacyOpeningMobaSpectatorView.BattleEffect(option, frame.Battle.RetreatRounds);
            }
            var icon = info.Find("Image").GetComponent<Image>();
            icon.raycastTarget = true;
            var events = icon.gameObject.AddComponent<EventTrigger>().triggers;
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                hover = rows.Length + side;
                participant.Hide();
                detail.gameObject.SetActive(false);
                panel.gameObject.SetActive(true);
            });
            events.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                if (hover == rows.Length + side)
                {
                    hover = -1;
                    RestoreInspection();
                }
                panel.gameObject.SetActive(false);
            });
            events.Add(exit);
        }

        private void BindRow(int slot, RectTransform root, Sprite[] sprites)
        {
            var icon = root.Find("Champion/HeroIcon");
            BattleCard.Bind(icon, () =>
            {
                hover = rows.Length + 2 + slot;
                detail.gameObject.SetActive(false);
                ShowParticipant(slot);
            }, () =>
            {
                if (hover != rows.Length + 2 + slot)
                    return;
                hover = -1;
                RestoreInspection();
            }, () =>
            {
                SetPaused(true, pinned == slot && pinnedEffect == Effect.None ? -1 : slot);
            });
            var champion = (RectTransform)root.Find("Champion");
            // The changing in-match level must not replace mastery on the hero portrait.
            var level = Instantiate(icon.Find("TextLevel").GetComponent<Text>(), root, false);
            level.name = "Match Level";
            level.rectTransform.anchoredPosition = ((RectTransform)root.Find("HPRect")).anchoredPosition;
            level.rectTransform.sizeDelta = new Vector2(104, 26);
            level.fontSize = level.resizeTextMaxSize = 18;
            level.color = Color.white;
            level.raycastTarget = false;
            var shadow = level.GetComponent<Shadow>() ?? level.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(1, -1);
            rows[slot] = new Row
            {
                Champion = champion, Origin = champion.anchoredPosition, Name = root.Find("Player").GetComponent<Text>(),
                Level = level, Dead = icon.Find("Image").gameObject,
                Attack = icon.Find("select").gameObject, Target = root.Find("Champion/Select").gameObject,
                Reward = root.Find("Result")?.gameObject, Health = root.Find("HPRect/Kuang/HP")
            };
            if (selection == null)
            {
                selection = Instantiate((RectTransform)icon.Find("select"), transform, false);
                selection.name = "Pinned Effect";
                selection.GetComponent<Image>().raycastTarget = false;
                selection.sizeDelta = new Vector2(35, 35);
                selection.gameObject.SetActive(false);
            }
            // Clone the bare template before binding the original. Cloning a bound icon
            // would also duplicate its Button and EventTrigger.
            var template = root.Find("Buffs/Buff").GetComponent<Image>();
            for (int i = sprites.Length - 1; i > 0; i--)
            {
                var kind = (Effect)i;
                if (kind != Effect.Hit && !frame.Battle.HasEffect(slot, kind, 0))
                    continue;
                var image = kind == Effect.Hit ? template : Instantiate(template, template.transform.parent, false);
                if (kind != Effect.Hit)
                    image.name = kind.ToString();
                image.sprite = sprites[i];
                image.raycastTarget = true;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = Vector2.one * .5f;
                image.rectTransform.sizeDelta = new Vector2(32, 32);
                image.gameObject.AddComponent<Button>().targetGraphic = image;
                rows[slot].Icons[i] = image;
                BindEffect(slot, kind, image);
            }
        }

        private void BindEffect(int slot, Effect kind, Image image)
        {
            int token = 32 + slot * 10 + (int)kind;
            BattleCard.Bind(image.transform, () =>
            {
                hover = token;
                Inspect(slot, kind);
            }, () =>
            {
                if (hover != token)
                    return;
                hover = -1;
                RestoreInspection();
            }, () =>
            {
                if (!frame.Battle.HasEffect(slot, kind, current))
                    return;
                if (pinned == slot && pinnedEffect == kind)
                    SetPaused(true);
                else
                    SetPaused(true, slot, kind);
            });
        }

        private void ShowParticipant(int slot)
        {
            if (slot < 0)
                participant.Hide();
            else if (current > 0)
            {
                var (health, max, level) = visiblePlayers[slot];
                participant.Show(slot, level, health, max);
            }
            else
            {
                var player = frame.Players[slot];
                participant.Show(slot, player.Level, player.CurrentHealth, player.MaximumHealth);
            }
        }

        private void StartPlayback(int saved)
        {
            hover = -1;
            if (retreatBanner != null)
                retreatBanner.gameObject.SetActive(false);
            if (reviewButtons != null)
                foreach (var button in reviewButtons)
                    button.gameObject.SetActive(false);
            back.gameObject.SetActive(false);
            replay.gameObject.SetActive(false);
            ((RectTransform)log.transform).offsetMin = fullLogMargin + Vector2.up * 67;
            orders.transform.Find("Self/i/Panel").gameObject.SetActive(false);
            orders.transform.Find("Op/i/Panel").gameObject.SetActive(false);
            orders.SetActive(true);
            caption.gameObject.SetActive(true);
            quick.gameObject.SetActive(true);
            pause.gameObject.SetActive(true);
            previous.gameObject.SetActive(true);
            next.gameObject.SetActive(true);
            DrawHit(Mathf.Max(1, saved));
            SetPaused(saved > 0, saved > 0 ? playback.PinnedBattlePlayer - 1 : -1,
                saved > 0 ? playback.PinnedBattleEffect : Effect.None);
            pause.Select();
        }

        private void Step(int delta)
        {
            int number = current + delta;
            if (current == 0 || number < 1 || number > frame.Battle.Hits.Count)
                return;
            hover = -1;
            DrawHit(number);
            // Keep following the same player. Only the two participants in this hit
            // have a hit-specific modifier card.
            SetPaused(true, pinned, frame.Battle.HasEffect(pinned, pinnedEffect, current) ? pinnedEffect : Effect.None);
        }

        private void SetPaused(bool value, int player = -1, Effect effect = Effect.None)
        {
            paused = value && current > 0;
            if (current == 0)
            {
                if (pinned >= 0)
                    rows[pinned].Attack.SetActive(false);
                if (player >= 0 && effect == Effect.None)
                    rows[player].Attack.SetActive(true);
            }
            pinned = player;
            pinnedEffect = effect;
            selection.gameObject.SetActive(effect != Effect.None);
            if (effect != Effect.None)
            {
                selection.SetParent(rows[pinned].Icons[(int)effect].transform, false);
                selection.anchoredPosition = Vector2.zero;
            }
            SetLabel(pause, paused ? Localize("继续播放", "Resume playback") : Localize("暂停交锋", "Pause battle"));
            if (paused)
            {
                // A pinned strike and a restored strike both show the resolved health.
                motion.Reset();
                elapsed = Mathf.Max(elapsed, Motion.ContactAt);
                DisplayHealth(frame.Battle.Hits[current - 1], true);
            }
            RestoreInspection();
            playback.SaveBattlePosition(paused ? current : 0, pinned + 1, effect);
        }

        private void RestoreInspection()
        {
            if (pinnedEffect != Effect.None)
                Inspect(pinned, pinnedEffect);
            else
            {
                detail.gameObject.SetActive(false);
                ShowParticipant(pinned);
            }
        }

        private void DrawEffects(int i)
        {
            int position = 0;
            var icons = rows[i].Icons;
            for (int j = 1; j < icons.Length; j++)
            {
                var image = icons[j];
                if (image == null)
                    continue;
                bool visible = frame.Battle.HasEffect(i, (Effect)j, current);
                image.gameObject.SetActive(visible);
                if (visible)
                    image.rectTransform.anchoredPosition = new Vector2((i < 5 ? 1 : -1) * (122 - 35 * position++), -14);
            }
        }

        private void DrawHit(int number)
        {
            current = number;
            elapsed = number == 1 ? -OpeningDelay : 0;
            previous.interactable = current > 1;
            next.interactable = current < frame.Battle.Hits.Count;
            var hit = frame.Battle.Hits[current - 1];
            // The gank initiative does not consume a retreat round. Count the current round until its last hit.
            foreach (var counterLabel in counters)
                if (counterLabel != null)
                    counterLabel.text = (frame.Battle.RetreatRounds - Mathf.Max(0, hit.Round - 1)).ToString();
            title.text = Localize($"第 {current}/{frame.Battle.Hits.Count} 击", $"Hit {current}/{frame.Battle.Hits.Count}");
            motion.Begin(rows, hit);
            DisplayHealth(hit, false);
            for (int i = 0; i < rows.Length; i++)
                if (rows[i] != null) DrawEffects(i);
            rows[hit.Attacker].Icons[(int)Effect.Hit].sprite = ability;
            rows[hit.Target].Icons[(int)Effect.Hit].sprite = other;
            // The current strike has its own live line below the scrolling history. Stepping
            // backward must also remove later hits from the log, including kills from a previous replay.
            string start = Localize("交锋开始。悬停查看详情，点击头像或效果暂停并固定，再点取消固定。",
                "Battle started. Hover for details. Click a portrait or effect to pause and pin it. Click again to unpin.");
            var history = new System.Text.StringBuilder(start);
            for (int i = 0; i < number - 1; i++)
                history.AppendLine().Append(Describe(frame.Battle.Hits[i], names));
            WriteLog(history.ToString(), false);
        }

        private void WriteLog(string content, bool fromTop)
        {
            log.StopMovement();
            lines.text = content;
            float height = lines.preferredHeight + 10;
            lines.rectTransform.sizeDelta = new Vector2(-10, height);
            log.content.sizeDelta = new Vector2(0, height + 4);
            log.verticalNormalizedPosition = fromTop ? 1 : 0;
        }

        private static string Value(string zh, string en, float value) =>
            Localize(zh, en) + "  " + value.ToString("+0.#%;-0.#%;0%");

        private static string Economy(Entry e) =>
            Localize($"金币 {e.Gold}\n金币提供的攻击力 +{e.GoldAttack}\n金币提供的生命值 +{e.GoldHealth}",
                $"Gold {e.Gold}\nAttack from gold +{e.GoldAttack}\nHP from gold +{e.GoldHealth}");

        private static string Matchups(Entry e, string[] players)
        {
            var lines = e.Matchups.Select(pair =>
            {
                string modifier = pair.Mastery != 0 ? Value("熟练度压制", "Mastery", pair.Mastery) :
                    pair.Skill != 0 ? Value("技巧克制", "Skill", pair.Skill) : Localize("无惩罚", "No penalty");
                return players[pair.Slot] + " · " + modifier +
                    (pair.IgnoresProtection ? Localize(" · 无视保护", " · Ignores protection") : "");
            });
            return Localize("攻击以下对手时", "When attacking each opponent") + "\n" + string.Join("\n", lines);
        }

        internal static string Preview(Entry entry, string[] players) => string.Join("\n",
            Economy(entry), Value("装备需求", "Equipment needs", entry.Equipment),
            Value("强势期", "Power spike", entry.StrongPeriod),
            Value("阵容配合与克制", "Synergy and counters", entry.Partners - entry.Counters),
            Matchups(entry, players));

        private string TraitDescription(LegacyMobaOriginalBattleRules.Trait trait)
        {
            var lanes = LegacyMobaEnglish.LaneNames(new[] { "上单", "打野", "中单", "ADC", "辅助" });
            string DescribeBuff(LegacyMobaOriginalBattleRules.Buff buff)
            {
                string roles = string.Join(" / ", buff.Positions.Select(position => lanes[(int)position]));
                return buff.Kind switch
                {
                    BuffKind.AttractDamage => Value("吸引攻击概率", "Chance to draw attacks", buff.Value),
                    BuffKind.IgnoreAttractToPosition => Value($"优先攻击 {roles} 的概率", $"Chance to prioritize {roles}", buff.Value),
                    BuffKind.AddDamageToPosition => Value($"对 {roles} 的伤害修正", $"Damage modifier vs. {roles}", buff.Value),
                    BuffKind.Protect => Value("自身保护", "Self protection", buff.Value),
                    // DefenseModifiers uses the attacker's party for this position check.
                    BuffKind.ProtectPosition => Value($"该英雄所在队伍攻击 {roles} 时，目标获得的保护", $"Target protection when this hero’s team attacks {roles}", buff.Value),
                    BuffKind.AddDamage => Value("伤害修正", "Damage modifier", buff.Value),
                    BuffKind.AddDamageByTick => Value("此前每连击一次的伤害加成", "Bonus per prior consecutive attack", buff.Value),
                    BuffKind.OddEvenDamage => Value("此前连击偶数次（含 0）", "Even prior attack count (incl. 0)", buff.Value)
                        + "\n" + Value("此前连击奇数次", "Odd prior attack count", buff.AlternateValue),
                    _ => throw new System.ArgumentOutOfRangeException(nameof(buff))
                };
            }
            return participant.TraitName(trait.Name) + Localize($" · 强度 {trait.Rank}", $" · Rating {trait.Rank}") +
                "\n\n" + string.Join("\n", trait.Buffs.Select(DescribeBuff)) + "\n\n" +
                Localize("以上为特性数值。本击实际修正见攻守图标。", "Trait values only. Check the attack and defense icons for this hit.");
        }

        private string TeamEffects(Entry entry)
        {
            string Players(int slots) => slots == 0 ? "" :
                "\n" + string.Join(" / ", names.Where((_, index) => (slots & (1 << index)) != 0));
            return Value("队友配合", "Ally synergy", entry.Partners) + Players(entry.PartnerSlots) + "\n" +
                Value("对手克制", "Enemy counters", -entry.Counters) + Players(entry.CounterSlots) + "\n" +
                Value("阵容伤害修正", "Lineup damage modifier", entry.Partners - entry.Counters) + "\n\n" +
                Localize("实际攻击按当时存活的参战者计算。", "Each hit counts only participants still alive at that point.");
        }

        // Keep the original frame and title fixed. Only long content accepts pointer input,
        // so a short hover card can never cover a portrait or block its click.
        internal static void ShowEffects(RectTransform panel, string heading, string description)
        {
            panel.gameObject.SetActive(true);
            var caption = panel.Find("Title").GetComponent<Text>();
            var viewport = (RectTransform)panel.Find("Effect Viewport");
            if (viewport == null)
            {
                var original = panel.Find("Content").GetComponent<Text>();
                caption.rectTransform.sizeDelta = new Vector2(339, 46);
                caption.rectTransform.anchoredPosition = new Vector2(0, 148);
                viewport = LegacyOpeningScheduleView.Rect("Effect Viewport", panel, Vector2.zero, Vector2.one);
                viewport.offsetMin = new Vector2(14, 14);
                viewport.offsetMax = new Vector2(-14, -60);
                viewport.gameObject.AddComponent<RectMask2D>();
                viewport.gameObject.AddComponent<Image>().color = Color.clear;
                var scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 45;
                scroll.viewport = viewport;
                scroll.content = original.rectTransform;
                scroll.content.SetParent(viewport, false);
                scroll.content.anchorMin = Vector2.up;
                scroll.content.anchorMax = Vector2.one;
                scroll.content.pivot = new Vector2(.5f, 1);
                scroll.content.anchoredPosition = Vector2.zero;
                scroll.content.sizeDelta = Vector2.zero;
                original.raycastTarget = false;
                original.resizeTextForBestFit = false;
                original.fontSize = 18;
                original.horizontalOverflow = HorizontalWrapMode.Wrap;
                original.verticalOverflow = VerticalWrapMode.Overflow;
                original.alignment = TextAnchor.MiddleLeft;

                var track = LegacyOpeningScheduleView.Rect("Effect Scrollbar", panel, Vector2.right, Vector2.one);
                track.offsetMin = new Vector2(-19, 14);
                track.offsetMax = new Vector2(-9, -60);
                var handle = LegacyOpeningScheduleView.Rect("Handle", track, Vector2.zero, Vector2.one);
                track.gameObject.AddComponent<Image>().color = new Color32(44, 51, 69, 255);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.direction = Scrollbar.Direction.BottomToTop;
                bar.targetGraphic = handle.gameObject.AddComponent<Image>();
                bar.targetGraphic.color = new Color32(161, 192, 216, 255);
                bar.handleRect = handle;
                scroll.verticalScrollbar = bar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }

            var list = viewport.GetComponent<ScrollRect>();
            var content = list.content.GetComponent<Text>();
            if (caption.text == heading && content.text == description)
                return;
            caption.text = heading;
            content.text = description;
            viewport.offsetMax = new Vector2(-14, -60);
            bool overflow = content.preferredHeight > viewport.rect.height;
            if (overflow)
                viewport.offsetMax = new Vector2(-25, -60);
            viewport.GetComponent<Image>().raycastTarget = overflow;
            // Apply before the next pointer event, then let AutoHide keep it in sync on later frames.
            list.verticalScrollbar.gameObject.SetActive(overflow);
            float height = overflow ? Mathf.Ceil(content.preferredHeight) : viewport.rect.height;
            list.content.sizeDelta = new Vector2(0, height);
            list.StopMovement();
            list.content.anchoredPosition = Vector2.zero;
        }

        private void Inspect(int slot, Effect kind)
        {
            if (!frame.Battle.HasEffect(slot, kind, current))
                return;
            participant.Hide();
            detail.anchoredPosition = new Vector2(slot < 5 ? 744 : -744, 40);
            if (kind != Effect.Hit)
            {
                var entry = frame.Battle.Effects[slot];
                string heading = names[slot] + Localize(" · 交锋开始时", " · At battle start");
                ShowEffects(detail, heading, kind switch
                {
                    Effect.Economy => Economy(entry),
                    Effect.Matchups => Matchups(entry, names),
                    Effect.Team => TeamEffects(entry),
                    Effect.Equipment => Value("装备需求伤害修正", "Equipment damage modifier", entry.Equipment) + "\n" + Economy(entry),
                    Effect.StrongPeriod => Value("强势期伤害修正", "Power spike damage modifier", entry.StrongPeriod),
                    Effect.FirstTrait => TraitDescription(entry.Traits[0]),
                    Effect.SecondTrait => TraitDescription(entry.Traits[1]),
                    _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
                });
                return;
            }
            var hit = frame.Battle.Hits[current - 1];
            bool attack = hit.Attacker == slot;
            string titleText = names[slot] + (attack ? Localize(" · 本击进攻", " · This hit · Attack") :
                Localize(" · 本击防守", " · This hit · Defense"));
            if (attack)
            {
                var a = hit.Attack;
                ShowEffects(detail, titleText, string.Join("\n",
                    Value("选手能力", "Player ability", a.PlayerAttributes),
                    Value("  其中队友影响", "  Includes teammate effect", a.TeammateContribution),
                    Value("英雄特性与指令", "Traits and orders", a.ChampionRole),
                    Value("装备需求", "Equipment needs", a.Gold),
                    Value("强势期", "Power spike", a.StrongPeriod),
                    Value("阵容配合与克制", "Synergy and counters", a.Coordination),
                    Value("熟练度压制", "Mastery disadvantage", a.Mastery),
                    Value("技巧克制", "Skill counter", a.SkillCounter)));
            }
            else
            {
                var d = hit.Defense;
                ShowEffects(detail, titleText, Value("保护", "Protection", d.Protection) + "\n" +
                    (d.IsRestrained ? Localize("受到压制，本击保护不生效。", "Countered. Protection is ignored for this hit.") :
                        Localize("本击按该比例减伤。负值会增加伤害。", "Reduces damage from this hit. Negative protection increases damage.")));
            }
        }

        private void Update()
        {
            if (current == 0)
            {
                MoveRetreatBanner();
                return;
            }
            if (paused || hover >= 0)
                return;
            // A long frame while loading the panel must not consume the entire wind-up or hit flash.
            // Only the presentation clock is limited. The encounter is already resolved.
            elapsed += Mathf.Min(.1f, Time.unscaledDeltaTime);
            if (elapsed < 0) return;
            if (motion.Sample(elapsed))
                DisplayHealth(frame.Battle.Hits[current - 1], true);
            if (elapsed < HitDuration)
                return;
            if (current < frame.Battle.Hits.Count)
                DrawHit(current + 1);
            else
                ShowSummary();
        }

        private void ShowSummary(bool restoring = false)
        {
            motion.Reset();
            ShowFightingRetreat(current > 0);
            current = 0;
            hover = -1;
            orders.SetActive(false);
            pause.gameObject.SetActive(false);
            previous.gameObject.SetActive(false);
            next.gameObject.SetActive(false);
            quick.gameObject.SetActive(false);
            caption.gameObject.SetActive(false);
            title.text = reviewTitle ?? Localize("交锋结果", "Battle result");
            if (reviewButtons != null)
                foreach (var button in reviewButtons)
                    button.gameObject.SetActive(true);
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null)
                    continue;
                var hero = frame.Players[i];
                rows[i].Show(names[i], hero.Level, hero.Health, false, false, true);
                DrawEffects(i);
            }
            SetPaused(false, restoring ? playback.PinnedBattlePlayer - 1 : -1,
                restoring ? playback.PinnedBattleEffect : Effect.None);
            ((RectTransform)log.transform).offsetMin = fullLogMargin;
            WriteLog(summary, true);
            replay.gameObject.SetActive(frame.Battle.Hits.Count > 0);
            back.gameObject.SetActive(true);
            back.Select();
        }
    }
}
