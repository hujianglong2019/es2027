using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using DraftMode = ESportsClub.Club.LegacyPlayerCareer.DraftMode;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerDraftView
    {
        private static string[] Positions => LegacyPlayerCareerPreparationView.Positions;
        private static string Side(int side) => side == 0 ? Localize("蓝方", "Blue ") : Localize("红方", "Red ");

        private readonly RectTransform board;
        private readonly Button[] preparationTabs;
        private readonly Transform combinations;
        private readonly Button showLinks, showPicks;
        private string pickTip;
        private bool englishNames;
        private readonly Transform[,] bans = new Transform[2, 3], picks = new Transform[2, 5];
        private readonly Transform[] clubs;
        private readonly Dictionary<int, Sprite> heroArt;
        private readonly Dictionary<int, string> heroNames;
        private readonly Text phase, tip, skipCaption, backCaption, readyCaption;
        private readonly LegacyPlayerCareerPreparationGuide guide;
        private readonly Button skip, reviewBack, manualChoice, allHeroes;
        private readonly Transform controller;
        private readonly Toggle[] modes = new Toggle[3];
        private bool retryTurn;
        private readonly Button[] skillButtons = new Button[5];
        private readonly Button[] exchanges = new Button[5], targets = new Button[5];
        private readonly string[] swapDescriptions = new string[5];
        private readonly RectTransform exchangePanel;
        private readonly Action reviewDraft;
        private readonly Font font;
        private LegacyPlayerCareerDraftHeroPicker manualPicker;
        private LegacyPlayerCareerDraftDetail detail;
        private LegacyPlayerCareerResearchView playerSkillPicker;
        private readonly LegacyPlayerCareerDraftSuggestions suggestions;
        private int inspectedSlot;
        private readonly LegacyPlayerCareerDraftPlayback playback;
        private readonly Func<Func<bool>, bool> act;
        private LegacyPlayerCareer career;

        internal LegacyPlayerCareerDraftView(Transform parent, Font font, Func<Func<bool>, bool> act, Action close,
            Action returnToPreparation, Action reviewDraft)
        {
            this.reviewDraft = reviewDraft;
            this.act = act;
            this.font = font;
            heroArt = LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id, hero => Resources.Load<Sprite>(hero.portrait));
            englishNames = English;
            heroNames = LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id, hero => hero.DisplayName);
            board = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/draft_board"), parent, false).transform;
            board.name = "Original Player Career Draft Board";
            board.anchorMin = Vector2.zero;
            board.anchorMax = Vector2.one;
            board.offsetMin = board.offsetMax = Vector2.zero;

            var backdrop = Object.Instantiate(
                Resources.Load<GameObject>("PlayerCareer/Practice/preparation_frame"), board, false).transform;
            backdrop.name = "Draft Preparation Frame";
            backdrop.SetAsFirstSibling();
            backdrop.Find("Bottom").gameObject.SetActive(false);
            preparationTabs = LegacyPlayerCareerPreparationView.PrepareTabs(backdrop.Find("Top"), font);
            for (int i = 1; i < preparationTabs.Length; i++)
            {
                int stage = i;
                preparationTabs[i].onClick.AddListener(() =>
                {
                    if (!reviewBack.gameObject.activeSelf || stage > career.PracticeSetupUnlocked)
                        return;
                    int current = career.Node.action == "PracticeDuty" ? 1 : career.Node.action == "PracticeTalents" ? 2 : 3;
                    if (current == stage)
                        LeaveDraft();
                    else
                        act(() => career.OpenPracticeSetupStage(stage));
                });
            }
            clubs = new[] { board.Find("ClubiconBlue"), board.Find("ClubiconRed") };
            var pickLists = new[] { board.Find("PickPanel/PickBlue"), board.Find("PickPanel/PickRed") };
            for (int side = 0; side < 2; side++)
            {
                var template = pickLists[side].Find("Player");
                for (int index = 0; index < 5; index++)
                {
                    var row = index == 0 ? template : Object.Instantiate(template, template.parent, false);
                    row.gameObject.SetActive(true);
                    row.name = $"Player Career Draft {side} Pick {index}";
                    Hide(row, "Hero/Select", "Hero/Hero/Hint", "Skill/Effect", "Skill/Icon", "Skill/Hint", "Exchange", "SelectSkill");
                    picks[side, index] = row;
                }
                var banList = board.Find(side == 0 ? "BanPanel/BanBlue" : "BanPanel/BanRed");
                for (int index = 0; index < banList.childCount; index++)
                {
                    var slot = banList.GetChild(index);
                    slot.gameObject.SetActive(index < 3);
                    if (index >= 3)
                        continue;
                    slot.name = $"Player Career Draft {side} Ban {index}";
                    Hide(slot, "tip", "select", "Hero/Icon/select", "Hero/Icon/Hint");
                    bans[side, index] = slot;
                }
            }
            for (int index = 0; index < skillButtons.Length; index++)
            {
                int slot = index;
                skillButtons[slot] = Bind(picks[0, slot].Find("SelectSkill"), $"Change Player Career Draft Skill {slot}",
                    () =>
                    {
                        LegacyPlayerCareerInterfaceAudio.Play(board, LegacyPlayerCareerInterfaceAudio.Cue.Select);
                        OpenSkillPicker(slot);
                    });
                exchanges[slot] = Bind(picks[0, slot].Find("Exchange"), $"Exchange Player Career Hero {slot}",
                    () => OpenExchange(slot));
                // The scroll selection belongs to SelectSkill, not to the hero portrait.
                var marker = skillButtons[slot].transform.Find("Select");
                marker.GetComponent<Button>().enabled = false;
                marker.GetComponent<Image>().raycastTarget = false;
                marker.gameObject.SetActive(false);
                // Keep the original exchange icon above the row's hit area.
                skillButtons[slot].transform.SetAsLastSibling();
                exchanges[slot].transform.SetAsLastSibling();
            }
            var ready = (RectTransform)board.Find("Bottom/BtnStart");
            ready.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            ready.pivot = new Vector2(.5f, .5f);
            ready.anchorMin = ready.anchorMax = new Vector2(.91f, .5f);
            ready.anchoredPosition = Vector2.zero;
            readyCaption = TextAt(ready, "Text (1)");
            readyCaption.font = font;
            readyCaption.raycastTarget = false;
            readyCaption.resizeTextForBestFit = true;
            readyCaption.resizeTextMinSize = 16;
            readyCaption.resizeTextMaxSize = 24;
            reviewBack = Bind(ready, "Return to Player Career Preparation", LeaveDraft);

            void LeaveDraft()
            {
                if (career.AwaitingDraftConfirmation)
                    act(career.ConfirmPracticeDraft);
                else
                    returnToPreparation();
            }
            controller = board.Find("BanPanel/Controller");
            foreach (DraftMode mode in Enum.GetValues(typeof(DraftMode)))
            {
                var toggle = modes[(int)mode] = controller.Find(mode.ToString()).GetComponent<Toggle>();
                var label = TextAt(toggle.transform, "Label");
                label.font = font;
                label.text = mode switch
                {
                    DraftMode.FullAuto => Localize("全自动", "Full auto"),
                    DraftMode.CustomAuto => Localize("自定义自动", "Custom auto"),
                    _ => Localize("手动", "Manual")
                };
                toggle.onValueChanged.AddListener(active => ChangeMode(mode, active));
            }
            combinations = board.Find("ColloactionPanel"); // Original prefab spelling.
            showLinks = Switch("BtnCollocationView", true);
            showPicks = Switch("BtnHeroView", false);

            Button Switch(string name, bool links)
            {
                var control = (RectTransform)board.Find("Bottom/" + name);
                // Keep clear of the migrated preparation and menu buttons.
                control.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                control.anchorMin = control.anchorMax = new Vector2(.5f, .5f);
                control.anchoredPosition = Vector2.zero;
                var label = TextAt(control, "Text");
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 16;
                label.resizeTextMaxSize = 24;
                return Bind(control, name, () => ToggleLinks(links));
            }

            var key = board.Find("Bottom/BtnDetail");
            var listKey = (RectTransform)Object.Instantiate(key, key.parent, false);
            allHeroes = Bind(listKey, "Open Player Career Manual Draft Heroes", OpenManualPicker);
            listKey.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            listKey.anchorMin = listKey.anchorMax = new Vector2(.85f, .5f);
            listKey.anchoredPosition = Vector2.zero;
            listKey.Find("Image").GetComponent<Image>().sprite =
                Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").Single(sprite => sprite.name == "shubiao1");
            manualChoice = Bind(key, "Open Player Career Draft Details", OpenDetail);
            var detailKey = (RectTransform)manualChoice.transform;
            detailKey.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            detailKey.anchorMin = detailKey.anchorMax = new Vector2(.674f, .5f);
            detailKey.anchoredPosition = Vector2.zero;

            phase = Label("Player Career First Draft Phase", board, font, "", 22, new Vector2(.01f, .919f),
                new Vector2(.255f, .99f));
            phase.resizeTextForBestFit = true;
            phase.resizeTextMinSize = 13;
            phase.resizeTextMaxSize = 22;
            phase.supportRichText = false;
            tip = TextAt(board, "Tips");
            tip.raycastTarget = false;
            tip.resizeTextForBestFit = true;
            tip.resizeTextMinSize = 18;
            tip.resizeTextMaxSize = 30;
            guide = LegacyPlayerCareerPreparationGuide.Create(board, font, true);

            exchangePanel = (RectTransform)Object.Instantiate(
                Resources.Load<GameObject>("PlayerCareer/Practice/draft_exchange"), board, false).transform;
            exchangePanel.name = "HeroExchangePanel";
            // The two original Bg siblings are the click-away button and the painted card strip.
            // The extracted prefab no longer carries the button's SetActive(false) callback.
            var exchangeBackdrop = exchangePanel.Cast<Transform>().Single(t => t.name == "Bg" && t.GetComponent<Button>() != null);
            Bind(exchangeBackdrop, "Cancel Player Career Hero Exchange", () => ExchangeWith(exchangeSource));
            var templateItem = exchangePanel.Find("Content/Item");
            for (int i = 0; i < targets.Length; i++)
            {
                int slot = i;
                var item = Object.Instantiate(templateItem, templateItem.parent, false);
                item.gameObject.SetActive(true);
                targets[i] = Bind(item, $"Receive Player Career Hero {i}", () => ExchangeWith(slot));
                item.Find("Hero/Icon").GetComponent<Image>().raycastTarget = true;
                // Keep the icon and rank legible. The board's own Tips area previews both assignments.
                var events = item.gameObject.AddComponent<EventTrigger>();
                void Listen(EventTriggerType type, Action handler)
                {
                    var entry = new EventTrigger.Entry { eventID = type };
                    entry.callback.AddListener(_ => { if (exchangePanel.gameObject.activeInHierarchy) handler(); });
                    events.triggers.Add(entry);
                }
                Listen(EventTriggerType.PointerEnter, () => tip.text = swapDescriptions[slot]);
                Listen(EventTriggerType.Select, () => tip.text = swapDescriptions[slot]);
                Listen(EventTriggerType.PointerExit, () => tip.text = ExchangePrompt);
            }
            var step = (RectTransform)board.Find("Bottom/BtnStep");
            step.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            step.pivot = new Vector2(.5f, .5f);
            step.anchorMin = step.anchorMax = new Vector2(.33f, .5f);
            step.anchoredPosition = Vector2.zero;
            skip = Bind(step, "BtnStep", Skip);
            skipCaption = TextAt(step, "Text (1)");
            skipCaption.font = font;
            skipCaption.raycastTarget = false;
            skipCaption.resizeTextForBestFit = true;
            skipCaption.resizeTextMinSize = 16;
            skipCaption.resizeTextMaxSize = 24;
            backCaption = LegacyPlayerCareerPreparationView.CreateReturnButton(step.parent,
                "Return from Player Career Practice Tutorial", font, close, .5f);
            backCaption.transform.parent.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            suggestions = new LegacyPlayerCareerDraftSuggestions(board, font, heroArt, heroNames, CloseSuggestions);
            playback = board.gameObject.AddComponent<LegacyPlayerCareerDraftPlayback>();
            playback.CanStep = () => CanStep || CanConfirmDraft;
            playback.OpenHeroes = () =>
            {
                if (detail?.Open == true)
                    detail.UseSpace();
                else
                    OpenDetail();
            };
            playback.UpdateDetail = () => detail?.UpdateShortcuts();
            playback.SwitchView = () =>
            {
                if (showPicks.gameObject.activeInHierarchy)
                    ToggleLinks(false);
                else if (showLinks.gameObject.activeInHierarchy)
                    ToggleLinks(true);
            };
            Hide();
        }

        internal void Release()
        {
            Hide();
            Object.Destroy(board.gameObject);
        }

        internal void Hide()
        {
            detail?.Hide();
            manualPicker?.Hide();
            playerSkillPicker?.Hide();
            suggestions.Hide();
            board.gameObject.SetActive(false);
        }

        internal void Show(LegacyPlayerCareer currentCareer, bool review = false)
        {
            career = currentCareer;
            if (englishNames != English)
            {
                englishNames = English;
                foreach (var hero in LegacyPlayerCareer.Training.heroes)
                    heroNames[hero.id] = hero.DisplayName;
            }
            exchangePanel.gameObject.SetActive(false);
            detail?.Hide();
            manualPicker?.Hide();
            CloseSuggestions();

            TextAt(showLinks.transform, "Text").text = Localize("英雄搭配", "Hero synergy");
            TextAt(showPicks.transform, "Text").text = Localize("返回禁选", "Back to draft");
            combinations.gameObject.SetActive(false);
            board.Find("PickPanel").gameObject.SetActive(true);
            showPicks.gameObject.SetActive(false);
            showLinks.gameObject.SetActive(review || career.PracticeDraftStarted);
            bool complete = review;
            bool started = career.PracticeDraftStarted;
            var opponent = career.ActivePracticeOpponent;
            backCaption.text = career.IsEveningPractice ? Localize("返回", "Back") : Localize("主菜单", "Main Menu");
            backCaption.GetComponentInParent<Button>(true).gameObject.SetActive(!career.IsQualifierMatch);
            phase.text = Localize("第1场", "Game 1") + $"  BO{opponent.bestOf}   {career.TeamName} vs {opponent.name}";
            bool guided = !started && !career.IsFollowUpMatch;
            bool coached = career.CoachDemonstratesBan && LegacyTitleGameSettings.TutorialEnabled;
            var step = (RectTransform)skip.transform;
            step.anchorMin = step.anchorMax = new Vector2(guided ? .919f : .33f, .5f);
            reviewBack.gameObject.SetActive(review);
            reviewBack.name = career.AwaitingDraftConfirmation ? "Confirm Player Career Draft" : "Return to Player Career Preparation";
            readyCaption.text = career.AwaitingDraftConfirmation ? Localize("下一步", "Next") : Localize("返回", "Back");
            LegacyPlayerCareerPreparationView.ShowStage(preparationTabs, 0, review ? career.PracticeSetupUnlocked : 0);
            retryTurn = false;
            skip.name = started ? "BtnStep" : "Skip Player Career Draft Tutorial";
            skipCaption.text = started ? Localize("自动完成禁选", "Auto-finish draft") :
                career.IsFollowUpMatch ? Localize("开始禁选", "Start draft") : Localize("跳过", "Skip");
            skip.gameObject.SetActive(!complete && (!started || career.CanSwitchDraftMode));
            controller.gameObject.SetActive(!complete && (coached || career.CanSwitchDraftMode));
            if (controller.gameObject.activeSelf)
            {
                foreach (var mode in modes)
                    mode.interactable = !coached;
                if (coached)
                    modes[(int)DraftMode.Hand].SetIsOnWithoutNotify(true);
                else
                    RefreshModes();
            }

            RenderClub(0, career.TeamName, "PlayerCareer/" + career.Logo);
            RenderClub(1, opponent.name, opponent.logo);
            for (int side = 0; side < 2; side++)
            {
                var lineup = side == 0 ? career.TeamMembers() : opponent.opponents.Select(member => member.id).ToArray();
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = lineup[slot];
                    var member = career.PracticeMember(id);
                    var row = picks[side, slot];
                    row.Find("Role/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(member.portrait);
                    LegacyPlayerCareerPracticeView.DraftNickname(row.Find("Role"), Name(id));
                    int level = career.IsFollowUpMatch && id >= 0 ? career.SettledMemberLevel(id) : member.level;
                    var levelLabel = TextAt(row, "Role/Level");
                    levelLabel.text = $"Lv. {level}";
                    levelLabel.color = new Color32(255, 211, 45, 255);
                    var lane = TextAt(row, "Role/Position/Text");
                    FitCaption(lane);
                    lane.text = Positions[slot];
                    row.Find("Hero/Empty").gameObject.SetActive(true);
                    Hide(row, "Hero/Hero", "Hero/Select", "Skill");
                }
                for (int slot = 0; slot < 3; slot++)
                {
                    var ban = bans[side, slot];
                    Hide(ban, "Hero", "suo", "select");
                    ban.Find("add").gameObject.SetActive(true);
                }
            }
            foreach (var move in career.PracticeDraftDecisions)
            {
                if (move.IsBan)
                    RenderBan(bans[move.Side, move.Slot], move.HeroId);
                else
                    RenderPick(picks[move.Side, move.Slot], move);
            }

            if ((started || coached) && !complete)
            {
                var current = CurrentTurn;
                var marker = current.IsBan ? bans[current.Side, current.Slot].Find("select") :
                    picks[current.Side, current.Slot].Find("Hero/Select");
                marker.GetComponent<Image>().raycastTarget = false;
                marker.gameObject.SetActive(true);
            }
            int turn = career.PracticeDraftTurn;
            var config = career.ActivePracticeOpponent;
            if (complete)
                tip.text = Localize("禁选完成 · 职责分配", "Draft complete · Assign duties");
            else if (turn < config.banSides.Length)
                tip.text = $"{Side(config.banSides[turn])}{Localize("禁用英雄", "ban")}  {turn + 1}/{config.banSides.Length}";
            else
            {
                int position = config.pickOrder[turn - config.banSides.Length];
                tip.text = $"{Side(position / 10)}{Positions[position % 10]}{Localize("选择英雄", " pick")}  {turn - config.banSides.Length + 1}/{config.pickOrder.Length}";
            }

            if (coached)
                ShowRecommendations();
            bool waitingForPlayer = !complete && career.PracticeDraftNeedsInput;
            manualChoice.gameObject.SetActive(waitingForPlayer || review);
            allHeroes.gameObject.SetActive(waitingForPlayer);
            var allCaption = TextAt(allHeroes.transform, "Text");
            LegacyPlayerCareerHeroCatalogView.Fit(allCaption);
            allCaption.text = Localize("全部英雄", "All heroes");
            if (waitingForPlayer || review)
            {
                if (waitingForPlayer)
                    ShowRecommendations();
                var caption = TextAt(manualChoice.transform, "Text");
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 18;
                caption.resizeTextMaxSize = 26;
                caption.text = Localize("禁选详情", "Draft details");
            }
            for (int slot = 0; slot < skillButtons.Length; slot++)
            {
                bool inspect = review && career.CanExchangePracticeHeroes;
                skillButtons[slot].gameObject.SetActive(inspect || review && CanSelectMatchSkill(slot));
                exchanges[slot].gameObject.SetActive(review && career.CanExchangePracticeHeroes);
            }
            if (review && career.CanExchangePracticeHeroes)
                tip.text = Localize("点击蓝方选手查看技巧，点击双箭头交换英雄", "Select a blue player for skills or the double arrow to swap heroes");

            // Leave room under the original coach column for exchange, skill management and back.
            var menu = (RectTransform)backCaption.transform.parent;
            menu.anchorMin = menu.anchorMax = new Vector2(review ? .21f : .06f, .5f);
            if (review && career.CanExchangePracticeHeroes)
                OpenSkillPicker(0);
            board.gameObject.SetActive(true);
            board.SetAsLastSibling();
            guide.Show(career, guided ? 0 : -1, skip);
            if (coached)
                playback.Schedule(null, CurrentTurn.Side);
            else
                ScheduleTurn();
        }

        private bool CanStep => skip.gameObject.activeInHierarchy && !combinations.gameObject.activeSelf &&
            manualPicker?.Open != true && detail?.Open != true && playerSkillPicker?.IsOpen != true &&
            !exchangePanel.gameObject.activeSelf;

        private bool CanConfirmDraft => reviewBack.gameObject.activeInHierarchy && reviewBack.IsInteractable() &&
            !combinations.gameObject.activeSelf && manualPicker?.Open != true && detail?.Open != true &&
            playerSkillPicker?.IsOpen != true && !exchangePanel.gameObject.activeSelf;

        internal bool TryConfirm()
        {
            if (!board.gameObject.activeInHierarchy)
                return false;
            if (!playback.TakeReturn() || guide.ReadFromKeyboard())
                return true;
            if (CanStep)
                Skip();
            else if (CanConfirmDraft)
                reviewBack.onClick.Invoke();
            return true;
        }

        private void RefreshModes()
        {
            for (int index = 0; index < modes.Length; index++)
                modes[index].SetIsOnWithoutNotify(index == (int)career.EffectivePracticeDraftMode);
        }

        private void ChangeMode(DraftMode mode, bool active)
        {
            if (active && CanStep && career.CanSwitchDraftMode && mode != career.EffectivePracticeDraftMode)
            {
                if (playback.SwitchMode(() => act(() => career.SwitchPracticeDraftMode(mode))))
                    return;
                if (!career.PracticeDraftNeedsInput)
                    playback.Cancel();
                ShowDraftError(retryCurrent: !career.PracticeDraftNeedsInput);
            }
            RefreshModes();
        }

        private (bool IsBan, int Side, int Slot) CurrentTurn =>
            LegacyPlayerCareerDraftRules.Turn(career.ActivePracticeOpponent, career.PracticeDraftTurn);

        private void ScheduleTurn()
        {
            if (retryTurn || !career.PracticeDraftStarted || reviewBack.gameObject.activeSelf)
            {
                playback.Cancel();
                return;
            }
            int side = career.CanSwitchDraftMode ? CurrentTurn.Side : -1;
            playback.Schedule(career.PracticeDraftNeedsInput ? null : AdvanceTurn, side);
        }

        private void ToggleLinks(bool visible, bool playClick = true)
        {
            if (manualPicker?.Open == true || detail?.Open == true || playerSkillPicker?.IsOpen == true || exchangePanel.gameObject.activeSelf)
                return;
            bool review = reviewBack.gameObject.activeSelf;
            if (playClick)
                LegacyPlayerCareerInterfaceAudio.Play(board);
            playback.ShowSynergy(visible);
            bool manual = !review && career.PracticeDraftNeedsInput;
            board.Find("PickPanel").gameObject.SetActive(!visible);
            combinations.gameObject.SetActive(visible);
            controller.gameObject.SetActive(!visible && career.CanSwitchDraftMode);
            skip.gameObject.SetActive(!visible && career.CanSwitchDraftMode);
            showLinks.gameObject.SetActive(!visible);
            showPicks.gameObject.SetActive(visible);
            manualChoice.gameObject.SetActive(!visible && (manual || review));
            allHeroes.gameObject.SetActive(!visible && manual);
            if (!visible)
            {
                tip.text = pickTip;
                if (manual)
                    ShowRecommendations();
                else if (review && career.CanExchangePracticeHeroes)
                    OpenSkillPicker(inspectedSlot);
                return;
            }

            CloseSuggestions();
            pickTip = tip.text;
            tip.text = Localize("同队搭配 · 两名英雄须同场存活", "Synergy requires both allies alive in battle");
            for (int side = 0; side < 2; side++)
            {
                string team = side == 0 ? "Blue" : "Red";
                var list = combinations.Find(team).GetComponent<ScrollRect>();
                var rows = list.content;
                var lineup = career.PracticeDraftDecisions.Where(d => !d.IsBan && d.Side == side)
                    .OrderBy(d => d.Slot).ToArray();
                int count = 0;
                foreach (var pick in lineup)
                {
                    var link = LegacyCareerChessCombatStats.AllyLink(pick.HeroId);
                    if (!lineup.Any(other => other.Slot != pick.Slot && other.HeroId == link.Hero))
                        continue;

                    var row = count < rows.childCount ? rows.GetChild(count) : Object.Instantiate(rows.GetChild(0), rows, false);
                    count++;
                    row.gameObject.SetActive(true);
                    row.Find("Hero/Hint").gameObject.SetActive(false);
                    row.Find("Hero/Icon").GetComponent<Image>().sprite = heroArt[pick.HeroId];
                    int level = career.PracticeHeroMastery(side, pick.Slot);
                    ShowMastery(row.Find("Hero"), level);
                    string effect = LegacyCareerChessView.Bonus(link.Ability, link.Value);
                    string note = link.Ability == 0 ? Localize("（生命不变）", " (HP unchanged)") :
                        link.Ability is 1 or 2 ? Localize("（仅面板）", " (stats only)") : "";
                    var desc = TextAt(row, "Desc");
                    if (side == 0)
                        BindLinkExchange(row, desc, pick.Slot, review && career.CanExchangePracticeHeroes);
                    desc.resizeTextForBestFit = true;
                    desc.resizeTextMinSize = 15;
                    desc.resizeTextMaxSize = 20;
                    desc.text = $"{Positions[pick.Slot]} · {heroNames[pick.HeroId]}\n" +
                        Localize($"与{heroNames[link.Hero]}同场\n自身{effect}{note}",
                            $"With {heroNames[link.Hero]}\nSelf: {effect}{note}");
                }
                for (int i = count; i < rows.childCount; i++)
                    rows.GetChild(i).gameObject.SetActive(false);
                var empty = TextAt(combinations, team + "Empty");
                empty.text = side == 0 ? Localize("蓝方暂无搭配", "Blue team: no synergy yet") :
                    Localize("红方暂无搭配", "Red team: no synergy yet");
                empty.gameObject.SetActive(count == 0);
                list.StopMovement();
                rows.anchoredPosition = Vector2.zero;
            }
        }

        private void BindLinkExchange(Transform row, Text desc, int slot, bool available)
        {
            // Rows are pooled and may be rebound to another owner after a saved swap.
            var icon = row.Find("Exchange");
            if (icon == null && available)
            {
                var rect = (RectTransform)Object.Instantiate(exchanges[slot].transform, row, false);
                rect.name = "Exchange";
                rect.anchorMin = rect.anchorMax = new Vector2(1, .5f);
                rect.anchoredPosition = new Vector2(-30, 0);
                icon = rect;
            }
            desc.rectTransform.sizeDelta = new Vector2(available ? 295 : 345, 118);
            desc.rectTransform.anchoredPosition = new Vector2(available ? 257 : 282, -72);
            if (icon == null)
                return;
            icon.gameObject.SetActive(available);
            var button = icon.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            if (available)
                button.onClick.AddListener(() =>
                {
                    ToggleLinks(false, playClick: false);
                    OpenExchange(slot);
                });
        }

        private void ShowMastery(Transform card, int level) =>
            LegacyPlayerCareerPreparationView.ShowMastery(card, level, font);

        private static string ExchangePrompt => Localize("交换英雄 · 双方自动选择技巧\n点击空白处或当前英雄取消",
            "Swap heroes · Skills auto-selected for both\nClick outside or select the current hero to cancel");
        private int exchangeSource;
        private int? exchangeCoachSlot;

        private void OpenExchange(int source)
        {
            LegacyPlayerCareerInterfaceAudio.Play(board, LegacyPlayerCareerInterfaceAudio.Cue.Select);
            exchangeCoachSlot = suggestions.SkillsVisible ? inspectedSlot : (int?)null;
            CloseSuggestions();
            manualChoice.gameObject.SetActive(false);
            showLinks.gameObject.SetActive(false);
            exchangeSource = source;
            exchangePanel.position = exchanges[source].transform.position;
            exchangePanel.gameObject.SetActive(true);
            exchangePanel.SetAsLastSibling();
            tip.text = ExchangePrompt;
            int offered = career.PracticePick(0, source).HeroId;
            for (int i = 0; i < targets.Length; i++)
            {
                skillButtons[i].gameObject.SetActive(false);
                exchanges[i].gameObject.SetActive(false);
                int hero = career.PracticePick(0, i).HeroId;
                var item = targets[i].transform;
                var card = item.Find("Hero");
                card.Find("Icon").GetComponent<Image>().sprite = heroArt[hero];
                item.Find("Select").gameObject.SetActive(i == source);
                // GetHeroSkillLevel uses the initiator's highest compatible skill, even for a teammate's hero.
                var incoming = career.AutomaticPracticeSkill(source, hero);
                ShowMastery(card, incoming?.level ?? 0);
                swapDescriptions[i] = i == source
                    ? Positions[i] + " · " + heroNames[hero] + " · " + Localize("取消", "Cancel")
                    : Preview(source, hero, incoming) + "\n" + Preview(i, offered, career.AutomaticPracticeSkill(i, offered));
            }

            string Preview(int slot, int hero, LegacyPlayerCareerDraftRules.DraftSkill skill) =>
                Positions[slot] + " → " + heroNames[hero] + " · " +
                (skill == null ? Localize("无适用技巧", "No compatible skill") : $"{skill.DisplayName} Lv. {skill.level}") +
                (career.ExchangeResetsTalent(slot, hero) ? Localize(" · 将重置天赋", " · Talent will reset") : "");
        }

        private void ExchangeWith(int target)
        {
            LegacyPlayerCareerInterfaceAudio.Play(board, LegacyPlayerCareerInterfaceAudio.Cue.Select);
            if (target == exchangeSource)
            {
                Show(career, review: true);
                if (exchangeCoachSlot.HasValue)
                    OpenSkillPicker(exchangeCoachSlot.Value);
                else
                    CloseSuggestions();
                return;
            }
            if (!act(() => career.TryExchangePracticeHeroes(exchangeSource, target)))
            {
                tip.text = Localize("交换未保存，请重试", "Swap not saved. Try again.");
                return;
            }
            reviewDraft();
            OpenSkillPicker(exchangeSource);
            tip.text = Localize("英雄已交换，双方技巧已重新匹配", "Heroes swapped. Skills updated for both players.");
        }

        private void OpenDetail()
        {
            if (detail?.Open == true || !manualChoice.gameObject.activeInHierarchy || manualPicker?.FilterOpen == true ||
                playerSkillPicker?.IsOpen == true || exchangePanel.gameObject.activeSelf)
                return;
            bool review = reviewBack.gameObject.activeSelf;
            if (!review && !career.PracticeDraftNeedsInput)
                return;
            detail ??= new LegacyPlayerCareerDraftDetail(board, font, heroArt, slot =>
            {
                if (!reviewBack.gameObject.activeSelf)
                    return;
                Show(career, review: true);
                OpenSkillPicker(slot);
            });
            if (review)
                detail.Show(career, inspectedSlot);
            else
                detail.ShowTurn(career, manualPicker?.Open == true ? manualPicker.Choice : 0, LockHero);
        }

        private bool LockHero(int hero)
        {
            if (!career.PracticeDraftNeedsInput)
                return false;
            bool ban = CurrentTurn.IsBan;
            if (!act(() => career.TryLockPracticeHero(hero)))
                return false;
            playback.PlayDecision(ban);
            return true;
        }

        private void OpenManualPicker()
        {
            if (!allHeroes.gameObject.activeInHierarchy || !career.PracticeDraftNeedsInput ||
                detail?.Open == true || manualPicker?.Open == true)
                return;
            var turn = LegacyPlayerCareerDraftRules.Turn(career.ActivePracticeOpponent, career.PracticeDraftTurn);
            manualPicker ??= new LegacyPlayerCareerDraftHeroPicker(board, font, heroArt,
                hero => detail?.Open != true && LockHero(hero), OpenDetail);
            manualPicker.Show(career, turn.IsBan, turn.Slot);
        }

        private bool CanSelectMatchSkill(int slot)
        {
            if (career.IsFollowUpMatch && career.TeamMembers()[slot] == 0)
                return career.CompatibleResearchSkills(career.PracticePick(0, slot).HeroId).Any();
            return career.PracticeDraftSkills(slot).Count > 0;
        }

        private void ShowRecommendations()
        {
            int turn = career.PracticeDraftTurn;
            suggestions.ShowHeroes(career, hero =>
            {
                if (manualPicker?.Open == true || detail?.Open == true || career.PracticeDraftTurn != turn || !career.CanLockPracticeHero(hero))
                    return;
                if (!LockHero(hero))
                    tip.text = Localize("未能保存禁选，请重试", "Draft not saved. Try again.");
            });
        }

        private void CloseSuggestions()
        {
            suggestions.Hide();
            skillButtons[inspectedSlot].transform.Find("Select").gameObject.SetActive(false);
        }

        private void OpenSkillPicker(int slot)
        {
            CloseSuggestions();
            inspectedSlot = slot;
            skillButtons[slot].transform.Find("Select").gameObject.SetActive(true);
            var pick = career.PracticePick(0, slot);
            bool player = career.IsFollowUpMatch && career.TeamMembers()[slot] == 0;
            var skills = player ? career.CompatibleResearchSkills(pick.HeroId).OrderByDescending(skill => skill.level).ToArray()
                : career.PracticeDraftSkills(slot);
            // The tutorial can show its automatic assignment but cannot persist configured locks.
            if (!career.IsFollowUpMatch && pick.Skill != null)
                skills = new[] { pick.Skill };
            int equipped = career.PracticeMatchSkill(0, slot)?.index ?? 0;
            suggestions.ShowSkills(slot, pick.HeroId, skills, equipped, Equip,
                career.CanExchangePracticeHeroes ? () => OpenExchange(slot) : null,
                player && skills.Count > 0 ? Manage : null);

            void Equip(int index)
            {
                if (career.PracticePick(0, slot).HeroId != pick.HeroId || index == equipped)
                    return;
                if (!act(() => player ? career.TrySelectResearchMatchSkill(pick.HeroId, index)
                    : career.TryChoosePracticeDraftSkill(slot, index)))
                {
                    tip.text = Localize("技巧未保存，请重试", "Skill not saved. Try again.");
                    return;
                }
                LegacyPlayerCareerInterfaceAudio.Play(board, LegacyPlayerCareerInterfaceAudio.Cue.Select);
                reviewDraft();
                OpenSkillPicker(slot);
                tip.text = Positions[slot] + Localize("已装备：", " equipped: ") + career.PracticeMatchSkill(0, slot).DisplayName;
            }

            void Manage()
            {
                playerSkillPicker ??= new LegacyPlayerCareerResearchView(board, font, () =>
                {
                    int previousSlot = inspectedSlot;
                    Show(career, review: true);
                    OpenSkillPicker(previousSlot);
                });
                suggestions.Hide();
                manualChoice.gameObject.SetActive(false);
                showLinks.gameObject.SetActive(false);
                playerSkillPicker.ShowSelect(career, pick.HeroId, equipped, slot);
            }
        }

        internal bool TryBack()
        {
            if (!board.gameObject.activeInHierarchy)
                return false;
            if (detail?.TryBack() == true)
                return true;
            if (playerSkillPicker?.TryBack() == true)
                return true;
            if (manualPicker?.TryBack() == true)
                return true;
            if (exchangePanel.gameObject.activeSelf)
                ExchangeWith(exchangeSource);
            else if (combinations.gameObject.activeSelf)
                ToggleLinks(false);
            else if (suggestions.SkillsVisible)
                CloseSuggestions();
            else if (reviewBack.gameObject.activeSelf)
                reviewBack.onClick.Invoke();
            else
                return false;
            return true;
        }

        private static Button Bind(Transform control, string name, UnityEngine.Events.UnityAction action)
        {
            var button = control.GetComponent<Button>() ?? control.gameObject.AddComponent<Button>();
            button.targetGraphic ??= control.GetComponentInChildren<Graphic>(true);
            control.name = name;
            button.onClick.AddListener(action);
            return button;
        }

        private void Skip()
        {
            if (!CanStep)
                return;
            playback.Cancel();
            if (!career.PracticeDraftStarted)
            {
                if (!act(() => career.BeginPracticeDraft()))
                    ShowDraftError();
            }
            else if (retryTurn)
                AdvanceTurn();
            else if (!act(career.FinishPracticeDraft))
                ShowDraftError();
        }

        private void AdvanceTurn()
        {
            bool audible = career.CanSwitchDraftMode;
            bool ban = CurrentTurn.IsBan;
            if (!act(() => career.AdvancePracticeDraft()))
                ShowDraftError(retryCurrent: true);
            else if (audible)
                playback.PlayDecision(ban);
        }

        private void ShowDraftError(bool retryCurrent = false)
        {
            tip.text = Localize("未能保存禁选，请重试", "Draft not saved. Try again.");
            if (!retryCurrent)
                return;
            // A failed AI turn must be retryable without handing every later manual turn to AI.
            retryTurn = true;
            showLinks.gameObject.SetActive(false);
            skipCaption.text = Localize("重试本轮", "Retry turn");
            skip.gameObject.SetActive(true);
        }

        private string Name(int id) => id == 0 ? career.PlayerNickname : career.PracticeMember(id).nickname;

        private void RenderClub(int side, string name, string logo)
        {
            var club = clubs[side];
            var label = club.GetComponentsInChildren<Text>(true).Single(text => text.name == "name");
            label.gameObject.SetActive(true);
            label.supportRichText = false;
            // Preserve the original outer team names, with room in the middle for the draft prompt.
            label.alignment = side == 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
            label.resizeTextMaxSize = 30;
            label.text = name;
            club.Find("logo").GetComponent<Image>().sprite = Resources.Load<Sprite>(logo);
        }

        private void RenderBan(Transform slot, int hero)
        {
            slot.Find("add").gameObject.SetActive(false);
            slot.Find("suo").gameObject.SetActive(true);
            slot.Find("Hero").gameObject.SetActive(true);
            var icon = slot.Find("Hero/Icon").GetComponent<Image>();
            icon.sprite = heroArt[hero];
            icon.preserveAspect = true;
            TextAt(slot, "Hero/Icon/productname").text = heroNames[hero];
        }

        private void RenderPick(Transform row, LegacyPlayerCareerDraftRules.Decision move)
        {
            row.Find("Hero/Empty").gameObject.SetActive(false);
            row.Find("Hero/Hero").gameObject.SetActive(true);
            var icon = row.Find("Hero/Hero/Icon").GetComponent<Image>();
            icon.sprite = heroArt[move.HeroId];
            icon.preserveAspect = true;
            TextAt(row, "Hero/Hero/Name").text = heroNames[move.HeroId];
            int mastery = career.PracticeHeroMastery(move.Side, move.Slot);
            ShowMastery(row.Find("Hero/Hero"), mastery);
            var skill = career.PracticeMatchSkill(move.Side, move.Slot);
            if (skill == null)
                return;
            row.Find("Skill").gameObject.SetActive(true);
            TextAt(row, "Skill/Level").text = $"Lv. {skill.level}";
            var name = TextAt(row, "Skill/Name");
            name.text = skill.DisplayName;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 13;
            name.resizeTextMaxSize = 20;
            var attack = Array.Find(LegacyPlayerCareer.ResearchRules.attacks, item => item.id == skill.id);
            var type = row.Find("Skill/Icon").GetComponent<Image>();
            type.sprite = string.IsNullOrEmpty(attack?.icon) ? null : Resources.Load<Sprite>(attack.icon);
            type.gameObject.SetActive(type.sprite != null);
            var strength = row.Find("Skill/Effect");
            strength.gameObject.SetActive(true);
            var mask = (RectTransform)strength.Find("value/valuemask");
            mask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 113.2f * Mathf.Clamp(skill.level, 0, 5) / 5f);
        }

        private static Text TextAt(Transform root, string path) => root.Find(path).GetComponent<Text>();

        private static void Hide(Transform root, params string[] paths)
        {
            foreach (string path in paths)
                root.Find(path).gameObject.SetActive(false);
        }
    }
}
