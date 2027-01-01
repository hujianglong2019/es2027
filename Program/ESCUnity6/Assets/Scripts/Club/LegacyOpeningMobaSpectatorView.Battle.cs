using System;
using System.Collections.Generic;
using System.Text;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Option = ESportsClub.Simulation.LegacyMobaBattleOptionKind;
using Battle = ESportsClub.Simulation.LegacyMobaNativeRuntime.Battle;
using BattleCard = ESportsClub.Club.LegacyOpeningMobaSpectatorDetails.BattleCard;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaSpectatorView
    {
        internal static string BattleName(Option kind) => kind switch
        {
            Option.Fight => Localize("正面交战", "Fight"),
            Option.GiveUp => Localize("放弃进攻", "Call off attack"),
            Option.Escape => Localize("撤退", "Retreat"),
            Option.FightAndEscape => Localize("边打边撤", "Fighting retreat"),
            Option.FullOutput => Localize("全力输出", "All-out attack"),
            Option.CounterAttack => Localize("防守反击", "Counterattack"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        internal static string BattleEffect(LegacyMobaBattleOption choice, int retreat, float? escapeChance = null)
        {
            string Rounds(int n) => n == 1 ? "1 round" : $"{n} rounds";
            int first = choice.FirstRounds, second = choice.SecondRounds;
            string a = choice.FirstValue.ToString("0%"), b = choice.SecondValue.ToString("0%");
            return choice.Kind switch
            {
                Option.Fight => Localize("正常交战，不追加指令加成。", "Fight with no extra modifiers from this order."),
                Option.GiveUp => Localize("取消本次进攻，比赛继续。", "Skip this attack and continue the game."),
                Option.Escape when escapeChance.HasValue => Localize($"撤退成功率 {escapeChance.Value:0%}。失败则正常交战。",
                    $"{escapeChance.Value:0%} chance to escape. If it fails, fight normally."),
                Option.Escape => Localize("撤退失败，正常交战。", "Escape failed. Fighting normally."),
                Option.FightAndEscape when retreat == 0 => Localize("立即撤退，无需交战。", "Withdraw immediately without fighting."),
                Option.FightAndEscape => Localize($"全队伤害加成 −{a}，坚持 {retreat} 回合后撤退。",
                    $"Team damage bonus drops by {a}. Survive {Rounds(retreat)} to withdraw."),
                Option.FullOutput => Localize($"前 {first} 回合，中单与 ADC 优先攻击敌方双核的概率 +{a}。本次交锋全队保护 −{b}。",
                    $"Mid and ADC gain +{a} chance to target enemy carries for {Rounds(first)}. Team protection −{b} this battle."),
                Option.CounterAttack => Localize($"前 {first} 回合，上单和中单吸引攻击的概率 +{a}。前 {second} 回合全队伤害加成 −{b}。",
                    $"Top and Mid gain +{a} chance to draw attacks for {Rounds(first)}. Team damage bonus −{b} for {Rounds(second)}."),
                _ => throw new ArgumentOutOfRangeException(nameof(choice))
            };
        }

        private RectTransform BattlePanel(RectTransform overlay, string name, string resource, string panelName)
        {
            setPlaybackControls(false);
            tacticsButton.interactable = false;
            var cover = Rect(name, overlay, 0, 1, 0, 1);
            cover.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .67f);
            var panel = UnityEngine.Object.Instantiate(Resources.Load<RectTransform>("UI/Club/" + resource), cover, false);
            panel.name = panelName;
            panel.anchorMin = panel.anchorMax = Vector2.one * .5f;
            panel.sizeDelta = new Vector2(1920, 1080);
            if (overlay.rect.width > 0 && overlay.rect.height > 0)
                panel.localScale = Vector3.one * Mathf.Min(overlay.rect.width / 1920, overlay.rect.height / 1080);
            SetBattleFont(panel);
            return panel;
        }

        private void SetBattleFont(Transform panel)
        {
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
            {
                label.font = battleFont;
                label.supportRichText = false;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 13;
                label.resizeTextForBestFit = true;
                label.alignment = TextAnchor.MiddleCenter;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        internal static string EscapeDetail(LegacyMobaNativeRuntime.EscapeOdds odds, bool failed)
        {
            string Signed(float value) => value.ToString("+0.#%;-0.#%;0%");
            var text = Localize("基础成功率", "Base chance") + "  " + odds.Base.ToString("0%") +
                "\n" + Localize("意识差距", "Awareness difference") + "  " + Signed(odds.Awareness);
            if (odds.Attitude != 0)
                text += "\n" + (odds.Attitude > 0 ? Localize("我方保守", "Cautious defence") :
                    Localize("对方激进", "Aggressive attack")) + "  " + Signed(odds.Attitude);
            return text + "\n" + Localize("撤退成功率", "Retreat chance") + "  " + Mathf.Clamp01(odds.Total).ToString("0%") +
                (failed ? Localize("\n撤退失败，正常交战。", "\nEscape failed. Fighting normally.")
                    : Localize("\n撤退失败则正常交战。", "\nIf retreat fails, fight normally."));
        }

        internal static void FitOrderDetail(RectTransform tip, Text tipBody)
        {
            // Allow five lines for the odds, optional attitude modifier and failure explanation.
            tip.sizeDelta = new Vector2(350, 240);
            // The replay prefab leaves 85 pixels below its border for the result overlay.
            var frame = (RectTransform)tip.Find("Bg");
            frame.offsetMin = frame.offsetMax = Vector2.zero;
            tipBody.rectTransform.anchorMin = tipBody.rectTransform.anchorMax = Vector2.up;
            tipBody.rectTransform.pivot = Vector2.one * .5f;
            tipBody.rectTransform.anchoredPosition = new Vector2(175, -140);
            tipBody.rectTransform.sizeDelta = new Vector2(320, 170);
            tipBody.lineSpacing = 1f;
            tipBody.resizeTextMaxSize = 18;
            tipBody.alignment = TextAnchor.MiddleLeft;
        }

        private void ShowBattleHero(Transform icon, int slot, LegacyOpeningMobaDraftBoard copy)
        {
            // UIHeroPoolItem uses the player's mastery of this champion in both phases of the encounter.
            int rank = Mathf.Clamp(mastery[slot], 0, 5);
            var color = LegacyOpeningMobaPickSelector.MasteryColor(rank);
            icon.Find("Bg").GetComponent<Image>().color = color;
            icon.Find("Bg/BgKuang").GetComponent<Image>().color = color;
            var strip = icon.Find("TextLevel").GetComponent<Text>();
            strip.resizeTextMinSize = 12;
            strip.text = copy.MasteryName(rank);
            var image = icon.Find("Icon").GetComponent<Image>();
            image.sprite = portraits[slot];
            image.preserveAspect = true;
        }

        private void OpenBattle(RectTransform overlay, LegacyOpeningLeague league, Battle battle)
        {
            var panel = BattlePanel(overlay, "Battle Orders", "moba_battle_choice", "BeginPanel");
            var cover = panel.parent;
            var id = battle.Identity;
            var title = panel.Find("Text").GetComponent<Text>();
            title.text = FormatTime(id.tick * LegacyMobaMatchClock.SecondsPerTick) + " · " + LaneName(id.lane) +
                EventName(id.type) + (id.side == 0 ? Localize(" · 我方进攻", " · Attacking") : Localize(" · 我方防守", " · Defending"));
            Text Caption(string name, Vector2 position, Vector2 size)
            {
                var text = UnityEngine.Object.Instantiate(title, panel, false);
                text.name = name;
                text.color = TextColor;
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = Vector2.one * .5f;
                text.rectTransform.anchoredPosition = position;
                text.rectTransform.sizeDelta = size;
                text.fontSize = text.resizeTextMaxSize = 20;
                text.resizeTextMinSize = 16;
                return text;
            }

            var info = Caption("Combatant", new Vector2(0, 0), new Vector2(153, 376));
            var copy = Resources.Load<LegacyOpeningMobaDraftBoard>("UI/Club/moba_active_draft");
            var participant = new BattleCard(details, panel, 552);
            var resultPanel = Resources.Load<RectTransform>("UI/Club/moba_battle_result");
            var template = resultPanel.Find("BuffDetail");
            var effects = UnityEngine.Object.Instantiate((RectTransform)template, panel, false);
            effects.name = "BuffDetail";
            effects.gameObject.SetActive(false);
            foreach (var graphic in effects.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            SetBattleFont(effects);
            Action pinned = null;
            GameObject highlight = null;
            for (int side = 0; side < 2; side++)
            {
                var team = panel.Find(side == 0 ? "Champions/Self" : "Champions/Op");
                team.GetComponent<Text>().text = teamNames[side];
                var heroes = battle.Teams[side];
                for (int i = 0; i < 5; i++)
                {
                    var card = team.Find(i == 0 ? "Champion" : $"Champion ({i})");
                    card.gameObject.SetActive(i < heroes.Length);
                    if (i >= heroes.Length)
                        continue;
                    var hero = heroes[i];
                    var starter = hero.Starter;
                    int slot = side * LegacyOpeningMobaTactics.StarterCount + (int)hero.Role;
                    var icon = card.Find("HeroIcon");
                    ShowBattleHero(icon, slot, copy);
                    card.Find("Level").GetComponent<Text>().text = $"Lv.{hero.ChampionLevel}";
                    card.Find("HP/sVlue").localScale = new Vector3(Mathf.Clamp01(hero.CurrentHealth / hero.MaximumHealth), 1, 1);
                    var selected = icon.Find("select").gameObject;
                    selected.SetActive(false);
                    void Inspect()
                    {
                        if (highlight != null)
                            highlight.SetActive(false);
                        highlight = selected;
                        selected.SetActive(true);
                        string skill = starter.SelectedSkillEffectId == 0 ? Localize("未装备技巧", "No skill equipped") :
                            copy.Localize(league.DevelopmentRules.GetSkillNameKey(starter.SelectedSkillEffectId));
                        if (starter.SelectedSkillEffectId != 0 && starter.ActiveSkillEffectId == 0)
                            skill += Localize("\n士气较差，未生效", "\nInactive due to low morale");
                        string name = copy.Localize(league.DevelopmentRules.GetChampion(starter.HeroId).NameKey);
                        string health = $"{Mathf.Max(0, Mathf.CeilToInt(hero.CurrentHealth))}/{Mathf.CeilToInt(hero.MaximumHealth)}";
                        info.text = $"{playerNames[slot]}\n{name}\n\n" +
                            Localize($"生命值\n{health}\n攻击力 {(int)hero.GetAttack()}\n熟练度 {starter.HeroSkillLevel}",
                                $"HP\n{health}\nAttack {(int)hero.GetAttack()}\nMastery {starter.HeroSkillLevel}") +
                            "\n\n" + skill;
                    }
                    void PreviewPlayer()
                    {
                        participant.Show(slot, hero.ChampionLevel, hero.CurrentHealth, hero.MaximumHealth);
                        effects.anchoredPosition = new Vector2(slot < 5 ? 552 : -552, 60);
                        LegacyOpeningMobaBattlePlayback.ShowEffects(effects,
                            playerNames[slot] + Localize(" · 交锋前", " · Before battle"),
                            LegacyOpeningMobaBattlePlayback.Preview(battle.Effects[slot], playerNames));
                    }
                    void Pin()
                    {
                        Inspect();
                        bool clear = playback.PinnedBattlePlayer == slot + 1;
                        pinned = clear ? null : PreviewPlayer;
                        playback.PinPendingPlayer(clear ? 0 : slot + 1);
                        RestoreCard();
                    }
                    BattleCard.Bind(icon, PreviewPlayer, RestoreCard, Pin);
                    if (highlight == null || playback.PinnedBattlePlayer == slot + 1)
                        Inspect();
                    if (playback.PinnedBattlePlayer == slot + 1)
                        pinned = PreviewPlayer;
                }
            }
            void RestoreCard()
            {
                if (pinned == null)
                {
                    participant.Hide();
                    effects.gameObject.SetActive(false);
                }
                else
                    pinned();
            }
            RestoreCard();

            var description = Caption("Effect", new Vector2(0, -222), new Vector2(632, 48));
            description.text = Localize("悬停头像查看选手与交锋前的对位效果，点击固定或取消固定。选择指令查看效果。",
                "Hover over a portrait for stats and matchups. Click to pin or unpin. Select an order to preview its effect.");
            var confirm = UnityEngine.Object.Instantiate(gameResult, panel, false);
            confirm.name = "Confirm";
            var submit = (RectTransform)confirm.transform;
            submit.anchorMin = submit.anchorMax = Vector2.one * .5f;
            submit.anchoredPosition = new Vector2(0, -392);
            confirm.gameObject.SetActive(true);
            confirm.interactable = false;
            SetCaption(confirm, Localize("执行指令", "Issue order"));
            int selection = -1;
            confirm.onClick.AddListener(() =>
            {
                if (selection < 0 || playback.BattleIndex >= 0)
                    return;
                LegacyTitleSettingsView.PlayClick();
                playback.ChooseBattle(selection);
                cover.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(cover.gameObject);
            });

            var row = (RectTransform)panel.Find("Options/OptionItem");
            row.anchorMin = Vector2.zero;
            row.anchorMax = Vector2.one;
            row.offsetMin = row.offsetMax = Vector2.zero;
            foreach (Transform child in row)
                child.gameObject.SetActive(false);
            // The original order and playback info panels use the same frame and icon.
            // Hovering a different order must not overwrite the saved selection or pin.
            var infoTemplate = resultPanel.Find("Option/Self/i");
            var tip = UnityEngine.Object.Instantiate((RectTransform)infoTemplate.Find("Panel"), panel, false);
            tip.name = "OptionDetail";
            tip.anchorMin = tip.anchorMax = Vector2.one * .5f;
            tip.gameObject.SetActive(false);
            SetBattleFont(tip);
            foreach (var graphic in tip.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            var tipTitle = tip.Find("Bg/Title").GetComponent<Text>();
            var tipBody = tip.Find("Text").GetComponent<Text>();
            FitOrderDetail(tip, tipBody);
            float chance = Mathf.Clamp01(battle.Escape.Total);
            // UIMobaSimBattle.ShowOptions fills the original 629-wide Options grid
            // in row order. A two-order encounter still uses the top row.
            const float columnWidth = 629f / 2;
            Text chosen = null;
            for (int i = 0; i < battle.Options.Count; i++)
            {
                int index = i;
                var option = battle.Options[i];
                var rect = (RectTransform)row.Find(option.Kind.ToString());
                rect.gameObject.SetActive(true);
                rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
                rect.sizeDelta = new Vector2(columnWidth - 120, 36);
                rect.anchoredPosition = new Vector2((i % 2 - .5f) * columnWidth, 28 - i / 2 * 56);
                var label = rect.Find("Text").GetComponent<Text>();
                label.text = BattleName(option.Kind);
                var button = rect.GetComponent<Button>();
                string effect = BattleEffect(option, battle.RetreatRounds, chance);
                void Preview()
                {
                    if (chosen != null)
                        chosen.color = Color.white;
                    chosen = label;
                    chosen.color = title.color;
                    selection = index;
                    description.text = effect;
                    confirm.interactable = true;
                    SetCaption(confirm, Localize("执行 · ", "Issue · ") + label.text);
                    playback.PreviewBattle(index, option.Kind);
                }
                if (option.Kind is Option.Fight or Option.GiveUp)
                    button.onClick.AddListener(Preview);
                else
                {
                    var icon = UnityEngine.Object.Instantiate(infoTemplate.Find("Image").GetComponent<Image>(), rect, false);
                    icon.name = "i";
                    // The icon sits outside the button face. Let it forward hover and click to the order.
                    icon.raycastTarget = true;
                    icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(1, .5f);
                    bool hasCounter = option.Kind is Option.Escape or Option.FightAndEscape;
                    icon.rectTransform.anchoredPosition = new Vector2(hasCounter ? 54 : 18, 0);
                    icon.rectTransform.sizeDelta = new Vector2(20, 20);
                    SetSingleLine(label, label.text);
                    if (hasCounter)
                    {
                        var counter = UnityEngine.Object.Instantiate(label, rect, false);
                        counter.name = option.Kind == Option.Escape ? "EscapeChance" : "Counter";
                        counter.rectTransform.anchorMin = counter.rectTransform.anchorMax = new Vector2(1, .5f);
                        counter.rectTransform.pivot = new Vector2(0, .5f);
                        counter.rectTransform.anchoredPosition = new Vector2(2, 0);
                        counter.rectTransform.sizeDelta = new Vector2(42, 36);
                        counter.raycastTarget = true;
                        counter.text = option.Kind == Option.Escape ? chance.ToString("0%") :
                            Localize($"{battle.RetreatRounds}回", $"{battle.RetreatRounds}R");
                    }
                    BattleCard.Bind(rect, () =>
                    {
                        participant.Hide();
                        effects.gameObject.SetActive(false);
                        tipTitle.text = label.text;
                        tipBody.text = option.Kind == Option.Escape ? EscapeDetail(battle.Escape, failed: false) : effect;
                        tip.anchoredPosition = new Vector2(rect.anchoredPosition.x > 0 ? 506 : -506, -310);
                        tip.gameObject.SetActive(true);
                    }, () =>
                    {
                        tip.gameObject.SetActive(false);
                        RestoreCard();
                    }, Preview);
                }
                // A restored pending order previews silently. Only a deliberate click plays click1.
                button.onClick.AddListener(LegacyTitleSettingsView.PlayClick);
                if (playback.PendingBattle.index == index)
                    Preview();
                if (i == 0 || playback.PendingBattle.index == index)
                    button.Select();
            }
        }

        private static string BattleOutcome(LegacyMobaLiveFrame frame)
        {
            var report = frame.Battle;
            if (report.Withdrawal == 0)
                return Localize("我方撤退成功", "Our team withdrew");
            if (report.Withdrawal == 1)
                return Localize("对方撤退", "Opponent withdrew");
            if (report.Winner < 0)
                return Localize("已取消进攻", "Attack called off");
            string failed = frame.BattleOrder.Value.kind == Option.Escape ? Localize("撤退失败 · ", "Escape failed · ") : "";
            return failed + (report.Winner == 0 ? Localize("交锋获胜", "Battle won") : Localize("交锋失利", "Battle lost"));
        }

        private bool hasReplayBattles;

        // Only confirmed orders have a reconstructed strike history. Index actual frames,
        // never infer a battle from a kill, a forming encounter or an automatic tick.
        internal void BindReplayBattles(IReadOnlyList<LegacyMobaLiveFrame> frames, LegacyOpeningMobaReplayProgress cursor)
        {
            var indices = new List<int>();
            for (int i = 0; i < frames.Count; i++)
                if (frames[i].BattleOrder.HasValue && frames[i].Battle != null)
                    indices.Add(i);
            if (indices.Count == 0)
            {
                SetCaption(tacticsButton, Localize("无手动交锋", "No manual battles"));
                return;
            }

            hasReplayBattles = true;
            var hud = root.GetComponent<CanvasGroup>();
            tacticsButton.onClick.AddListener(() =>
            {
                if (cursor.Dragging || !hud.interactable)
                    return;
                bool resume = !playback.Paused;
                if (resume)
                    playback.TogglePause();
                refreshPlayback();
                hud.interactable = false;
                int last = indices.FindLastIndex(tick => tick <= cursor.Current);
                Open(Math.Max(0, last));

                void Open(int index)
                {
                    int tick = indices[index];
                    var battle = ShowBattleResult(frames[tick], () => Return(false));
                    battle.BindReview(index, indices.Count, Open, () => Return(true));

                    void Return(bool seek)
                    {
                        hud.interactable = true;
                        if (seek)
                        {
                            details.CloseOverlay();
                            cursor.GoTo(tick);
                        }
                        else if (resume)
                            playback.TogglePause();
                        setPlaybackControls(true);
                        tacticsButton.interactable = true;
                        refreshPlayback();
                        tacticsButton.Select();
                    }
                }
            });
        }

        private LegacyOpeningMobaBattlePlayback ShowBattleResult(LegacyMobaLiveFrame frame, Action returnToReplay = null)
        {
            var panel = BattlePanel((RectTransform)root.transform, "Battle Result", "moba_battle_result", "BattlePanel");
            if (returnToReplay != null)
                panel.parent.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var report = frame.Battle;
            var order = frame.BattleOrder.Value;
            var title = panel.Find("Bg/Title").GetComponent<Text>();
            var copy = Resources.Load<LegacyOpeningMobaDraftBoard>("UI/Club/moba_active_draft");
            for (int side = 0; side < 2; side++)
            {
                string team = side == 0 ? "Self" : "Op";
                panel.Find("Bg/" + team).GetComponent<Text>().text = teamNames[side];
                var template = (RectTransform)panel.Find("Champions/" + team + "/Item");
                template.gameObject.SetActive(false);
                int row = 0;
                for (int lane = 0; lane < LegacyOpeningMobaTactics.StarterCount; lane++)
                {
                    int slot = side * LegacyOpeningMobaTactics.StarterCount + lane;
                    if ((order.slots & (1 << slot)) == 0)
                        continue;
                    var item = UnityEngine.Object.Instantiate(template, template.parent, false);
                    item.name = "Combatant " + lane;
                    item.anchoredPosition += Vector2.down * ((template.sizeDelta.y + 20) * row++);
                    var icon = item.Find("Champion/HeroIcon");
                    ShowBattleHero(icon, slot, copy);
                    var label = UnityEngine.Object.Instantiate(title, item, false);
                    label.name = "Player";
                    label.rectTransform.anchoredPosition = new Vector2(side == 0 ? -36 : 36, 4);
                    label.rectTransform.sizeDelta = new Vector2(240, 30);
                    label.raycastTarget = false;
                    if (side == 0)
                    {
                        var result = item.Find("Result");
                        result.Find("ExpText").GetComponent<Text>().text = Localize("经验", "XP");
                        result.Find("ExpValue").GetComponent<Text>().text = ((int)report.Experience[lane]).ToString();
                        result.Find("GoldText").GetComponent<Text>().text = Localize("金币", "Gold");
                        result.Find("GoldValue").GetComponent<Text>().text = report.Gold[lane].ToString();
                    }
                    item.gameObject.SetActive(true);
                }
            }

            var log = new StringBuilder(FormatTime(frame.GameSeconds) + " · " + LaneName(order.lane) + EventName(order.type) +
                (order.side == 0 ? Localize(" · 我方进攻", " · Attacking") : Localize(" · 我方防守", " · Defending")) +
                " · " + BattleName(order.kind) + " · " + BattleOutcome(frame));
            log.Append(Localize(" · 点击头像或图标可固定详情，再点取消。效果以交锋开始时为准。",
                " · Click a portrait or icon to pin or unpin details. Effects reflect the start of battle."));
            foreach (var hit in report.Hits)
                log.AppendLine().Append(LegacyOpeningMobaBattlePlayback.Describe(hit, playerNames));
            var scroll = panel.Find("Log/Scroll View").gameObject.AddComponent<ScrollRect>();
            var viewport = (RectTransform)scroll.transform.Find("Viewport");
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            var image = viewport.GetComponent<Image>();
            image.enabled = image.raycastTarget = true;
            image.color = Color.clear;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 32;
            scroll.viewport = viewport;
            scroll.content = (RectTransform)viewport.Find("Content");
            var lines = scroll.content.Find("Text").GetComponent<Text>();
            lines.gameObject.SetActive(true);
            lines.resizeTextForBestFit = false;
            lines.fontSize = 20;
            lines.alignment = TextAnchor.UpperLeft;
            lines.text = log.ToString();
            float height = lines.preferredHeight + 10;
            lines.rectTransform.sizeDelta = new Vector2(-10, height);
            scroll.content.sizeDelta = new Vector2(0, height + 4);
            scroll.verticalNormalizedPosition = 1;
            var back = panel.Find("Btn_Back").GetComponent<Button>();
            SetCaption(back, returnToReplay != null ? Localize("返回录像", "Back to replay") : Localize("继续比赛", "Resume game"));
            var battle = panel.gameObject.AddComponent<LegacyOpeningMobaBattlePlayback>();
            void Close()
            {
                battle.Dismiss();
                if (returnToReplay != null)
                {
                    returnToReplay();
                    return;
                }
                playback.ContinueAfterBattle();
                setPlaybackControls(true);
                refreshPlayback();
                RefreshTacticsButton(frame.GameSeconds);
            }
            back.onClick.AddListener(LegacyTitleSettingsView.PlayClick);
            back.onClick.AddListener(Close);
            battle.Bind(frame, playback, playerNames, new BattleCard(details, panel, 740));
            // Only a newly issued order gets the original acknowledgement. Saved
            // reports and replay frames already represent the completed decision.
            if (playback.BattleOpen && (order.kind == Option.Escape || report.Withdrawal >= 0 && report.Hits.Count == 0))
                ShowRetreatNotice(panel, report.Withdrawal, Close);
            return battle;
        }

        private void ShowRetreatNotice(RectTransform panel, int withdrawal, Action resume)
        {
            // Keep the resolved frame, but hold its first strike until the manager clicks.
            panel.gameObject.SetActive(false);
            var notice = UnityEngine.Object.Instantiate(Resources.Load<RectTransform>("UI/Club/moba_battle_retreat"),
                panel.parent, false);
            notice.localScale = panel.localScale;
            notice.name = withdrawal switch { 0 => "EscapeSuccess", 1 => "AIGiveup", _ => "EscapeFail" };
            SetBattleFont(notice);
            var title = notice.Find("Text").GetComponent<Text>();
            var hint = notice.Find("Text (1)").GetComponent<Text>();
            var proceed = notice.GetComponent<Button>();
            bool failed = withdrawal < 0;
            SetSingleLine(title, withdrawal switch
            {
                0 => Localize("撤退成功", "Retreat successful"),
                1 => Localize("对方放弃", "Opponent withdrew"),
                _ => Localize("撤退失败", "Retreat failed")
            });
            hint.text = failed ? Localize("点击迎战", "Click to fight") : Localize("点击继续比赛", "Click to resume");
            if (failed)
            {
                // EscapeFail uses the same original gradient with a red tint.
                proceed.image.color = new Color32(231, 0, 32, 255);
                title.color = Color.red;
                title.GetComponent<Shadow>().effectColor = new Color32(26, 0, 0, 255);
            }
            else
            {
                // Preserve access to pinned effects and the zero-hit report as an alternative to returning directly.
                var review = UnityEngine.Object.Instantiate(gameResult, notice, false);
                review.name = "View Battle Report";
                var rect = (RectTransform)review.transform;
                rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
                rect.anchoredPosition = new Vector2(0, -158);
                review.gameObject.SetActive(true);
                SetCaption(review, Localize("查看交锋结果", "Battle report"));
                review.onClick.AddListener(() => Continue(true));
            }
            proceed.onClick.AddListener(() => Continue(failed));
            proceed.Select();

            void Continue(bool showPanel)
            {
                if (!notice.gameObject.activeInHierarchy)
                    return;
                LegacyTitleSettingsView.PlayClick();
                notice.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(notice.gameObject);
                if (!showPanel)
                {
                    resume();
                    return;
                }
                panel.gameObject.SetActive(true);
                panel.Find(failed ? "Pause Battle" : "Btn_Back").GetComponent<Button>().Select();
            }
        }
    }
}
