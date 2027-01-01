using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;
using Tactic = ESportsClub.Club.LegacyPlayerCareer.PracticeTactic;
using Talent = ESportsClub.Club.LegacyPlayerCareerDraftRules.Talent;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerPreparationView
    {
        [Serializable]
        private sealed class Wording
        {
            public string[] duties, keyOptions, keyDetails, controlOptions, controlDetails, laneMode;
            public string[] gankOptions, gankDetails, laneOptions, laneDetails, defenseOptions, defenseDetails;
            public string spirit, missingLane;
        }

        private static readonly string[] ChinesePositions = { "上单", "打野", "中单", "射手", "辅助" };
        internal static string[] Positions => LegacyMobaEnglish.LaneNames(ChinesePositions);

        // Keep the authored option order, including the omitted first option for mid roam.
        private static Wording ReadWording() => !English
            ? JsonUtility.FromJson<Wording>(Resources.Load<TextAsset>("PlayerCareer/Practice/preparation_text").text)
            : new Wording
            {
                duties = new[] { "Raid the back line", "Disrupt", "Front line", "Back line", "Support" },
                keyOptions = new[] { "Laning", "Mid to late game" },
                keyDetails = new[] { "Control fights you join during laning and the late game.",
                    "Control fights you join in the mid and late game." },
                controlOptions = new[] { "Self only", "Full team" },
                controlDetails = new[] { "Control only your own player in fights.", "Control all teammates in fights." },
                laneMode = new[] { "Standard", "Custom" },
                gankOptions = new[] { "Gank mid", "Gank top", "Gank bottom", "Roam freely", "Do not roam" },
                gankDetails = new[] { "Prioritize mid lane.", "Prioritize top lane.", "Prioritize bottom lane.",
                    "Roam as opportunities arise.", "Focus on your own progress." },
                laneOptions = new[] { "Cautious", "Balanced", "Aggressive" },
                laneDetails = new[] { "Keep health at a safe level.", "Balance farming and safety.",
                    "Stay in lane to farm even at low health." },
                defenseOptions = new[] { "Cautious", "Balanced", "Aggressive" },
                defenseDetails = new[] { "Fall back and avoid initiating fights.", "Hold lanes and look for team fights.",
                    "Defend lanes and actively seek opportunities to attack." },
                spirit = "Spirit",
                missingLane = "Unassigned players will be placed automatically: {0}."
            };

        private static readonly string[] EnglishTutorial =
        {
            "Use the draft to select heroes for both teams.",
            "I'll handle this draft. Select Skip to continue.",
            "Duties determine where each player starts a fight.",
            "For this practice match, select Next to continue.",
            "Choose a talent to use in this match. It can change the outcome of a fight.",
            "Keep the default talent and select Next.",
            "Set the team's tactical priorities and style here.",
            "Self only lets you control your player in fights. Full team lets you control everyone on your side.",
            "You lead this match. Select Start Game when ready."
        };
        internal static string GuideLine(int step) => English ? EnglishTutorial[step - 1] : step switch
        {
            5 => "在这里选择本场比赛使用的天赋，它会影响战斗结果。",
            8 => "“专注自身”只控制自己的选手。\n“指挥全队”可控制己方所有选手。",
            9 => "这场由你指挥。准备好后，点击“开始比赛”。",
            _ => LegacyPlayerCareerDraftRules.Original.tutorial[step - 1]
        };
        private readonly RectTransform frame, duty, talents, tactics;
        private readonly Text backCaption;
        private readonly LegacyPlayerCareerPreparationGuide guide;
        private readonly Button[] tabs;
        private readonly Button next, start;
        private readonly Transform[] dutyRows, talentRows, dutyMarkers;
        private readonly Dropdown[] dutyOptions;
        private readonly TacticEditor tacticEditor;
        private readonly Transform selectedTalent, emptyTalent, talentItem, talentRight;
        private readonly List<Transform> talentItems = new();
        private readonly GameObject talentPoint;
        private readonly RectTransform comparison;
        private readonly LegacyCareerTalentWindow talentWindow;
        private readonly Button cycleTalent, cycleHero, cycleLevel, equipPair;
        private readonly Image previewPortrait, partnerPortrait;
        private readonly LegacyCareerTalentHint equippedHint;
        private readonly Text pairSummary;
        private IReadOnlyList<Talent> previewTalents;
        private Func<bool> applyPair;
        private int previewIndex, previewOwner;
        private readonly Wording text;
        private readonly Func<Func<bool>, bool> act;
        private LegacyPlayerCareer career;
        private int talentPosition;
        private int confirmedOnFrame = -1;

        internal LegacyPlayerCareerPreparationView(Transform parent, Font font, Func<Func<bool>, bool> act,
            Action close, Action reviewDraft)
        {
            this.act = act;
            text = ReadWording();
            frame = Load("preparation_frame", parent);
            frame.name = "Original Player Career Match Preparation";
            duty = Load("duty", frame);
            talents = Load("talents", frame);
            tactics = Load("tactics", frame);
            frame.Find("Top").SetAsLastSibling();

            var top = frame.Find("Top");
            // These headings are baked into the prefabs. Bind before renaming the
            // controls. RenderStory recreates this panel when the language changes.
            if (English)
            {
                void Caption(Transform section, string path, string value)
                {
                    var label = TextAt(section, path);
                    label.text = value;
                    FitCaption(label);
                }
                Caption(talents, "Center/Bg/Title", "Equipped talent");
                Caption(talents, "Center/Slots/Slot/Empty/Name", "Empty");
                Caption(talents, "Right/Title", "Available talents");
            }
            tabs = PrepareTabs(top, font);
            tabs[0].onClick.AddListener(() => reviewDraft());
            for (int index = 1; index < tabs.Length; index++)
            {
                int stage = index;
                tabs[index].onClick.AddListener(() => act(() => career.OpenPracticeSetupStage(stage)));
            }
            var bottom = frame.Find("Bottom");
            bottom.SetAsLastSibling();
            next = Footer("BtnNext", "Continue Player Career Preparation", Localize("下一步", "Next"));
            start = Footer("BtnStart", "Start Player Career Practice Match", Localize("开始比赛", "Start Game"));
            backCaption = CreateReturnButton(frame, "Return from Player Career Preparation", font, close, .062f);

            guide = LegacyPlayerCareerPreparationGuide.Create(frame, font, false);

            var dutyTitle = TextAt(duty, "Right/Title/Text");
            dutyTitle.name = "Player Career Practice Duty Assignments";
            dutyTitle.text = Localize(dutyTitle.text, "Duty assignments");
            dutyRows = Expand(duty.Find("Left/Players/Item"));
            dutyOptions = new Dropdown[dutyRows.Length];
            dutyMarkers = duty.Find("Right/Content").Cast<Transform>().Select(row => row.Find("Positions")).ToArray();
            for (int assignment = 0; assignment < dutyMarkers.Length; assignment++)
                TextAt(dutyMarkers[assignment].parent, "Text").text = text.duties[assignment];
            duty.Find("Right/Positions").gameObject.SetActive(false);
            for (int index = 0; index < dutyRows.Length; index++)
            {
                int position = index;
                var dropdown = DropdownAt(dutyRows[index], "Dropdown", $"Player Career Duty {position}", text.duties);
                dropdown.onValueChanged.AddListener(value =>
                {
                    LegacyPlayerCareerInterfaceAudio.Play(dropdown);
                    if (!act(() => career.SetPracticeDuty(position, value)))
                        dropdown.SetValueWithoutNotify(career.PracticeDuties[position]);
                });
                dutyOptions[index] = dropdown;
            }

            talentRows = Expand(talents.Find("Left/Players/Item"));
            for (int index = 0; index < talentRows.Length; index++)
            {
                int position = index;
                ButtonAt(talentRows[index], "", $"Player Career Talent Player {position}").onClick.AddListener(() =>
                {
                    LegacyPlayerCareerInterfaceAudio.Play(talentRows[position]);
                    talentPosition = position;
                    RenderTalents();
                });
            }
            var point = talents.Find("Center/Points/Item");
            point.gameObject.SetActive(true);
            talentPoint = point.GetChild(0).gameObject;
            talents.Find("Center/Slots/Slot").gameObject.SetActive(true);
            selectedTalent = ButtonAt(talents, "Center/Slots/Slot/Skill", "Remove Player Career Talent").transform;
            emptyTalent = talents.Find("Center/Slots/Slot/Empty");
            LegacyPlayerCareerInterfaceAudio.Bind(selectedTalent.GetComponent<Button>(), LegacyPlayerCareerInterfaceAudio.Cue.Select);
            selectedTalent.GetComponent<Button>().onClick.AddListener(() => act(() => career.SetPracticeTalent(talentPosition, 0)));
            talentRight = talents.Find("Right");
            talentItem = ButtonAt(talentRight, "Scroll View/Viewport/Content/Item", "Select Player Career Talent").transform;
            talentItems.Add(talentItem);
            comparison = Rect("Compare Career Talents", talents.Find("Center"), new Vector2(.04f, .083f), new Vector2(.96f, .693f));
            cycleTalent = PreviewTab(0, "Cycle Career Match Talent", 0, .505f,
                () => PreviewTalent((previewIndex + 1) % previewTalents.Count));
            cycleLevel = PreviewTab(1, "Cycle Career Match Talent Level", .495f, 1,
                () => { talentWindow.CycleLevel(); RenderPair(); });
            talentWindow = new LegacyCareerTalentWindow(comparison, font, "Career Match Talent Effects");
            talentWindow.Root.anchorMin = new Vector2(0, .36f);
            talentWindow.Root.anchorMax = new Vector2(1, .895f);
            cycleHero = PreviewSlot("Cycle Career Talent Hero", 0, .25f, () => RenderPair(true));
            previewPortrait = ImageAt(cycleHero.transform, "Icon");
            partnerPortrait = Rect("Career Talent Partner", comparison, new Vector2(.008f, .108f),
                new Vector2(.136f, .243f)).gameObject.AddComponent<Image>();
            partnerPortrait.preserveAspect = true;
            partnerPortrait.raycastTarget = false;
            pairSummary = Label("Career Talent Pair Summary", comparison, font, "", 20,
                new Vector2(0, .106f), new Vector2(1, .245f));
            equipPair = PreviewSlot("Equip Career Talent Pair", .10f, 0, () =>
            {
                if (applyPair != null && !act(applyPair))
                    pairSummary.text = Localize("未保存，请重新核对阵容后重试。", "Not saved. Check your lineup and try again.");
            });
            // The original equipped slot and the right-hand offers both have a
            // UICareerSkillHint. Returning to the slot must not trigger removal.
            equippedHint = selectedTalent.gameObject.AddComponent<LegacyCareerTalentHint>();

            tacticEditor = new TacticEditor(tactics,
                (field, choice) => act(() => career.SetPracticeTactic(field, choice)),
                (position, lane) => act(() => career.SetPracticeLane(position, lane)));
            Hide();

            static void Place(Transform node, float left, float bottom, float right, float top)
            {
                var rect = (RectTransform)node;
                rect.anchorMin = new Vector2(left, bottom);
                rect.anchorMax = new Vector2(right, top);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }

            Button PreviewButton(Button source, string name, Action action)
            {
                var button = Object.Instantiate(source, comparison, false);
                button.name = name;
                button.gameObject.SetActive(true);
                button.onClick = new Button.ButtonClickedEvent();
                LegacyPlayerCareerInterfaceAudio.Bind(button, LegacyPlayerCareerInterfaceAudio.Cue.Select);
                button.onClick.AddListener(action.Invoke);
                foreach (var graphic in button.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = graphic.transform == button.transform;
                foreach (var label in button.GetComponentsInChildren<Text>(true))
                {
                    label.font = font;
                    label.supportRichText = false;
                    label.alignment = TextAnchor.MiddleCenter;
                    LegacyPlayerCareerHeroCatalogView.Fit(label);
                    label.resizeTextMaxSize = 21;
                }
                return button;
            }

            Button PreviewTab(int source, string name, float left, float right, Action action)
            {
                var button = PreviewButton(tabs[source], name, action);
                Place(button.transform, left, .91f, right, 1);
                Place(button.transform.Find("Text"), .075f, .03f, .925f, .97f);
                return button;
            }

            Button PreviewSlot(string name, float inset, float bottom, Action action)
            {
                var button = PreviewButton(selectedTalent.GetComponent<Button>(), name, action);
                var row = button.transform;
                Place(row, inset, bottom, 1 - inset, bottom + .095f);
                var background = Object.Instantiate(selectedTalent.parent.Find("Bg"), row, false);
                background.name = "Bg";
                background.SetAsFirstSibling();
                foreach (var graphic in background.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                var border = ImageAt(background, "Image (1)");
                Place(border.transform, 0, 0, 1, 1);
                var colors = ColorBlock.defaultColorBlock;
                colors.normalColor = border.color;
                colors.highlightedColor = new Color32(255, 212, 128, 255);
                border.color = Color.white;
                button.transition = Selectable.Transition.ColorTint;
                button.targetGraphic = border;
                button.colors = colors;
                Place(row.Find("Icon"), .025f, .10f, .12f, .90f);
                ImageAt(row, "Icon").preserveAspect = true;
                Place(row.Find("Name"), .13f, .04f, .72f, .96f);
                Place(row.Find("Cost"), .73f, .04f, .974f, .96f);
                return button;
            }

            Button Footer(string source, string name, string label)
            {
                var button = ButtonAt(bottom, source, name);
                var rect = (RectTransform)button.transform;
                rect.SetParent(frame, false);
                rect.anchorMin = rect.anchorMax = new Vector2(.94f, .062f);
                rect.pivot = new Vector2(1f, .5f);
                rect.anchoredPosition = Vector2.zero;
                TextAt(rect, "Text (1)").text = label;
                button.onClick.AddListener(Confirm);
                return button;
            }
        }

        // Use the original scene exit plate with a back arrow. Esc has its own behavior
        // in pre-match panels, so the bottom bar's Esc keycap would be misleading here.
        internal static Text CreateReturnButton(Transform parent, string name, Font font, Action close, float anchorY)
        {
            var button = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/map_exit", parent, name, font)
                .GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.06f, anchorY);
            rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = Vector2.zero;
            var icon = rect.Find("Image").GetComponent<Image>();
            icon.sprite = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").Single(sprite => sprite.name == "icon_back");
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var label = TextAt(rect, "Text");
            label.raycastTarget = false;
            FitCaption(label);
            button.onClick.AddListener(close.Invoke);
            return label;
        }

        internal void Hide() => frame.gameObject.SetActive(false);

        internal void Release()
        {
            Hide();
            Object.Destroy(frame.gameObject);
        }

        internal void ConfirmFromKeyboard()
        {
            if (!frame.gameObject.activeInHierarchy || guide.ReadFromKeyboard() || frame.GetComponentsInChildren<Dropdown>()
                .Any(dropdown => dropdown.transform.Find("Dropdown List") != null))
                return;
            Confirm();
        }

        private void Confirm()
        {
            if (confirmedOnFrame == Time.frameCount)
                return;
            confirmedOnFrame = Time.frameCount;
            act(career.AdvancePracticePreparation);
        }

        internal void Show(LegacyPlayerCareer current)
        {
            if (career != current)
            {
                talentPosition = Math.Max(0, current.TeamMembers().Take(5).ToList().IndexOf(0));
                talentWindow.ResetLevel();
            }
            career = current;
            string action = career.Node.action;
            int stage = action == "PracticeDuty" ? 1 : action == "PracticeTalents" ? 2 : 3;
            frame.gameObject.SetActive(true);
            duty.gameObject.SetActive(stage == 1);
            talents.gameObject.SetActive(stage == 2);
            tactics.gameObject.SetActive(stage == 3);
            ShowStage(tabs, stage, career.PracticeSetupUnlocked);
            next.gameObject.SetActive(stage < 3);
            start.gameObject.SetActive(stage == 3);
            backCaption.text = career.IsEveningPractice ? Localize("返回", "Back") : Localize("主菜单", "Main Menu");
            backCaption.GetComponentInParent<Button>(true).gameObject.SetActive(!career.IsQualifierMatch);

            guide.Show(career, stage, stage < 3 ? next : start);
            switch (stage)
            {
                case 1:
                    RenderDuties();
                    break;
                case 2:
                    RenderTalents();
                    break;
                case 3:
                    tacticEditor.Render(career.PracticeTactics, career.PracticeCustomLanes);
                    break;
            }
        }

        private void RenderDuties()
        {
            for (int position = 0; position < 5; position++)
            {
                RenderPlayer(dutyRows[position], position);
                dutyOptions[position].SetValueWithoutNotify(career.PracticeDuties[position]);
                for (int role = 0; role < dutyMarkers.Length; role++)
                {
                    var marker = dutyMarkers[role].GetChild(position);
                    marker.gameObject.SetActive(career.PracticeDuties[position] == role);
                    var dutyLane = TextAt(marker, "Text");
                    LegacyTitleGameSettings.FitCaption(dutyLane);
                    dutyLane.text = Positions[position];
                }
            }
        }

        private void RenderTalents()
        {
            for (int i = 0; i < talentRows.Length; i++)
            {
                RenderPlayer(talentRows[i], i);
                talentRows[i].Find("Selected").gameObject.SetActive(i == talentPosition);
            }
            int selectedId = career.PracticeSelectedTalent(0, talentPosition);
            bool player = career.TeamMembers()[talentPosition] == 0;
            var offered = career.PracticeOwnedTalents(0, talentPosition);
            var selected = offered.FirstOrDefault(talent => talent.id == selectedId);
            selectedTalent.gameObject.SetActive(selected != null);
            selectedTalent.GetComponent<Button>().interactable = player;
            emptyTalent.gameObject.SetActive(selected == null);
            talentPoint.SetActive(selected != null);
            if (selected != null)
                RenderTalent(selectedTalent, selected);
            talentRight.gameObject.SetActive(player);
            previewTalents = player ? offered : selected == null ? Array.Empty<Talent>() : new[] { selected };
            comparison.gameObject.SetActive(previewTalents.Count > 0);
            int equipped = selected == null ? -1 : previewTalents.ToList().IndexOf(selected);
            equippedHint.Preview = equipped < 0 ? null : () => PreviewTalent(equipped);
            if (previewTalents.Count > 0)
                PreviewTalent(Math.Max(0, equipped));
            if (!player)
                return;
            while (talentItems.Count < offered.Count)
            {
                var item = Object.Instantiate(talentItem, talentItem.parent, false);
                EnsureRaycast(item);
                talentItems.Add(item);
            }
            int hero = career.PracticePick(0, talentPosition).HeroId;
            for (int index = 0; index < talentItems.Count; index++)
            {
                var item = talentItems[index];
                item.gameObject.SetActive(index < offered.Count);
                if (index >= offered.Count)
                    continue;
                var talent = offered[index];
                int target = selectedId == talent.id ? 0 : talent.id;
                bool eligible = career.PracticeTalentEligible(talent, hero);
                var button = item.GetComponent<Button>();
                button.name = index == 0 ? "Select Player Career Talent" : $"Select Player Career Talent {talent.id}";
                button.interactable = eligible;
                button.onClick.RemoveAllListeners();
                LegacyPlayerCareerInterfaceAudio.Bind(button, LegacyPlayerCareerInterfaceAudio.Cue.Select);
                button.onClick.AddListener(() => act(() => career.SetPracticeTalent(talentPosition, target)));
                var hint = item.GetComponent<LegacyCareerTalentHint>() ?? item.gameObject.AddComponent<LegacyCareerTalentHint>();
                int slot = index;
                hint.Preview = () => PreviewTalent(slot);
                item.Find("Selected").gameObject.SetActive(eligible && selectedId == talent.id);
                item.Find("Disabled").gameObject.SetActive(!eligible);
                RenderTalent(item.Find("Skill"), talent, eligible ? "" : LegacyPlayerCareer.TalentRequirement(talent));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)talentItem.parent);
        }

        private void PreviewTalent(int index)
        {
            previewIndex = index;
            previewOwner = talentPosition;
            RenderPair();
        }

        private void RenderPair(bool cycle = false)
        {
            int player = talentPosition;
            bool editable = career.TeamMembers()[player] == 0;
            var talent = previewTalents[previewIndex];
            int Hero(int slot) => career.PracticePick(0, slot).HeroId;
            string Name(int id) => LegacyPlayerCareer.Training.heroes.Single(hero => hero.id == id).DisplayName;
            var candidates = Enumerable.Range(0, 5)
                .Where(slot => (slot == player || editable && career.CanExchangePracticeHeroes) &&
                    career.PracticeTalentEligible(talent, Hero(slot)))
                .OrderBy(slot => slot == player ? -1 : slot).ToList();
            int index = candidates.IndexOf(previewOwner);
            if (index < 0)
                index = 0;
            else if (cycle)
                index = (index + 1) % candidates.Count;
            bool available = candidates.Count > 0;
            int owner = previewOwner = available ? candidates[index] : player;
            int incoming = available ? Hero(owner) : 0;
            int outgoing = Hero(player);
            bool swap = player != owner;
            bool equipped = !swap && career.PracticeSelectedTalent(0, player) == talent.id;
            cycleTalent.interactable = previewTalents.Count > 1;
            cycleTalent.GetComponentInChildren<Text>().text = (cycleTalent.interactable
                ? Localize("切换天赋", "Next talent") : Localize("天赋预览", "Talent preview")) +
                $"  {previewIndex + 1}/{previewTalents.Count}";
            cycleLevel.interactable = available;
            cycleLevel.GetComponentInChildren<Text>().text = talentWindow.LevelCaption;
            talentWindow.Show(talent, incoming);
            previewPortrait.enabled = available;
            previewPortrait.sprite = available ? ImageAt(talentRows[owner], "HeroIcon/Icon").sprite : null;
            cycleHero.interactable = candidates.Count > 1;
            var heroName = TextAt(cycleHero.transform, "Name");
            heroName.rectTransform.anchorMin = new Vector2(available ? .13f : .03f, .04f);
            heroName.rectTransform.anchorMax = new Vector2(cycleHero.interactable ? .72f : .97f, .96f);
            heroName.text = !available ? Localize("没有匹配的英雄", "No compatible hero") :
                $"{Positions[owner]} · {Name(incoming)}  {index + 1}/{candidates.Count}";
            var heroAction = TextAt(cycleHero.transform, "Cost");
            heroAction.gameObject.SetActive(cycleHero.interactable);
            heroAction.text = Localize("切换英雄 →", "Next hero →");
            partnerPortrait.gameObject.SetActive(swap);
            partnerPortrait.sprite = swap ? ImageAt(talentRows[owner], "Role/Icon").sprite : null;
            pairSummary.rectTransform.anchorMin = new Vector2(swap ? .15f : 0, .106f);
            pairSummary.alignment = swap ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            pairSummary.text = !editable ? Localize("只能调整自己的天赋。", "You can only change your own talent.") :
                !available ? Localize("可切换天赋，或返回 BP 查看阵容。", "Try another talent or review your picks in BP.") :
                swap ? SwapDetails() :
                equipped ? Localize("已装备 · 点击上方天赋可卸下", "Equipped · Click the equipped talent above to remove it") :
                    Localize("装备到当前英雄，保留双方技巧。", "Equip on your current hero. Skills stay unchanged.");
            equipPair.gameObject.SetActive(editable && available);
            applyPair = null;
            if (!editable || !available)
                return;
            equipPair.interactable = !equipped;
            RenderTalent(equipPair.transform, talent);
            TextAt(equipPair.transform, "Name").text = equipped ? Localize("已装备", "Equipped") :
                swap ? Localize("确认交换英雄并装备", "Confirm swap and equip") : Localize("装备天赋", "Equip talent");
            if (!equipped)
                applyPair = () => career.TryEquipPracticePair(player, owner, outgoing, incoming, talent.id);

            string SwapDetails()
            {
                string Assignment(int slot, int hero)
                {
                    var skill = career.AutomaticPracticeSkill(slot, hero);
                    string label = skill == null ? Localize("无技巧", "No skill") : $"{skill.DisplayName} {skill.level} ★";
                    return $"{Positions[slot]} → {Name(hero)} · {label}";
                }
                var partner = career.DefaultPracticeTalent(0, owner, outgoing);
                string partnerTalent = partner?.DisplayName ?? Localize("无天赋", "No talent");
                return Localize($"双方自动重选技巧 · 队友天赋：{partnerTalent}",
                    $"Auto-select both skills · Teammate talent: {partnerTalent}") +
                    $"\n{Assignment(player, incoming)}\n{Assignment(owner, outgoing)}";
            }
        }

        private void RenderPlayer(Transform row, int position)
        {
            int id = career.TeamMembers()[position];
            var member = career.PracticeMember(id);
            var pick = career.PracticePick(0, position);
            var hero = LegacyPlayerCareer.Training.heroes.Single(config => config.id == pick.HeroId);
            var stats = career.PrepareCombatant(0, position, hero.id);
            row.Find("Role/Name").gameObject.SetActive(false);
            var lane = TextAt(row, "Role/Position/Text");
            LegacyTitleGameSettings.FitCaption(lane);
            lane.text = Positions[position];
            var level = TextAt(row, "Role/Level");
            level.text = $"Lv.{stats.Level}";
            level.color = new Color32(255, 207, 57, 255);
            ImageAt(row, "Role/Icon").sprite = Resources.Load<Sprite>(member.portrait);
            ShowState("Spirit", Localize("精神", "Spirit"), career.MatchOpeningSpirit(id, stats.SpiritLimit), stats.SpiritLimit);
            ShowState("Stress", Localize("压力", "Stress"), career.MatchOpeningStress(id), stats.StressLimit);
            void ShowState(string key, string title, float current, float limit)
            {
                var amount = TextAt(row, "Role/" + key);
                amount.gameObject.SetActive(true);
                amount.text = $"{current:0.#}/{limit:0.#}";
                FitCaption(amount);
                TextAt(amount.transform, "Text").text = title;
            }

            ImageAt(row, "HeroIcon/Icon").sprite = Resources.Load<Sprite>(hero.portrait);
            ShowMastery(row.Find("HeroIcon"), career.PracticeHeroMastery(0, position));
            row.Find("HeroIcon/CharacterIcon").gameObject.SetActive(false);
        }

        internal static void ShowMasteryLabel(Text label, int level, Font font = null)
        {
            if (font != null)
                label.font = font;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 20;
            label.text = LegacyPlayerCareerResearchView.MasteryName(level);
        }

        internal static void ShowMastery(Transform card, int level, Font font = null, Transform background = null)
        {
            ShowMasteryLabel((card.Find("Level") ?? card.Find("TextLevel")).GetComponent<Text>(), level, font);
            // Role cards group their frames. Exchange and synergy cards use the root image.
            Color rank = LegacyOpeningMobaPickSelector.MasteryColor(level);
            void Tint(Image image) => image.color = new Color(rank.r, rank.g, rank.b, image.color.a);
            var group = background ?? card.Find("Bg") ?? card.Find("Bg (1)");
            if (group != null)
                foreach (var image in group.GetComponentsInChildren<Image>(true))
                    Tint(image);
            else
                Tint(card.GetComponent<Image>());
        }
        internal static Button[] PrepareTabs(Transform top, Font font)
        {
            return new[] { "BP", "Duty", "Skill", "Tactic" }.Select(name =>
            {
                var tab = ButtonAt(top, "Btn" + name, "Player Career Preparation Tab " + name);
                LegacyPlayerCareerInterfaceAudio.Bind(tab);
                var label = TextAt(tab.transform, "Text");
                label.font = font;
                if (English)
                    label.text = name switch { "Duty" => "Duties", "Skill" => "Talents", "Tactic" => "Tactics", _ => "BP" };
                FitCaption(label);
                return tab;
            }).ToArray();
        }

        internal static void ShowStage(Button[] tabs, int stage, int available)
        {
            var top = tabs[0].transform.parent;
            for (int i = 0; i < tabs.Length; i++)
            {
                // The disabled sprite is gold and marks the current page only. Other locked tabs have covers.
                tabs[i].interactable = i != stage;
                if (i == 0)
                    continue;
                var cover = top.Find(i == 1 ? "CoverDuty" : i == 2 ? "CoverSkill" : "CoverTactic");
                cover.SetAsLastSibling();
                cover.gameObject.SetActive(i > available);
                tabs[i].enabled = i <= available;
            }
        }
        private static void FitCaption(Text label)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Math.Min(14, label.fontSize);
            label.resizeTextMaxSize = label.fontSize;
        }

        private void RenderTalent(Transform root, Talent talent, string requirement = "")
        {
            var name = TextAt(root, "Name");
            name.text = talent.DisplayName + (requirement.Length == 0 ? "" : "\n" + requirement);
            FitCaption(name);
            var cost = TextAt(root, "Cost");
            cost.text = $"{text.spirit} {talent.cost}";
            FitCaption(cost);
            ImageAt(root, "Icon").sprite = Resources.Load<Sprite>(talent.icon);
        }

        private static Button ButtonAt(Transform root, string path, string name)
        {
            var node = string.IsNullOrEmpty(path) ? root : root.Find(path);
            var button = node.GetComponent<Button>();
            button.name = name;
            EnsureRaycast(node);
            return button;
        }

        private static Dropdown DropdownAt(Transform root, string path, string name, System.Collections.Generic.IEnumerable<string> values)
        {
            var node = root.Find(path);
            var dropdown = node.GetComponent<Dropdown>();
            dropdown.name = name;
            EnsureRaycast(node);
            dropdown.ClearOptions();
            dropdown.AddOptions(values.ToList());
            return dropdown;
        }

        private static Toggle ToggleAt(Transform node, string name, string label)
        {
            node.name = name;
            var toggle = node.GetComponent<Toggle>();
            if (toggle == null)
                toggle = node.gameObject.AddComponent<Toggle>();
            // The three lane templates used the original UIToggle subclass. Unity's Toggle needs
            // an explicit graphic or every position appears checked, even when the saved mask is correct.
            if (toggle.graphic == null)
            {
                toggle.targetGraphic = ImageAt(node, "Background");
                toggle.graphic = ImageAt(node, "Background/Checkmark");
                toggle.toggleTransition = Toggle.ToggleTransition.None;
                toggle.graphic.canvasRenderer.SetAlpha(toggle.isOn ? 1f : 0f);
            }
            EnsureRaycast(node);
            TextAt(node, "Label").text = label;
            return toggle;
        }

        private static void EnsureRaycast(Transform item)
        {
            var image = item.GetComponent<Image>();
            if (image == null)
                image = item.gameObject.AddComponent<Image>();
            if (image.color.a < .01f || image.sprite == null)
                image.color = new Color(1f, 1f, 1f, .012f);
            image.raycastTarget = true;
        }

        private static Transform[] Expand(Transform template)
        {
            template.gameObject.SetActive(true);
            return Enumerable.Range(0, 5).Select(index => index == 0 ? template :
                Object.Instantiate(template, template.parent, false)).ToArray();
        }

        private static RectTransform Load(string resource, Transform parent)
        {
            var result = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/" + resource), parent, false).transform;
            result.anchorMin = Vector2.zero;
            result.anchorMax = Vector2.one;
            result.offsetMin = result.offsetMax = Vector2.zero;
            return result;
        }

        private static Text TextAt(Transform root, string path) => root.Find(path).GetComponent<Text>();
        private static Image ImageAt(Transform root, string path) => root.Find(path).GetComponent<Image>();
    }
}
