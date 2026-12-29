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
    internal sealed class LegacyPlayerCareerPreparationView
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
            "Focus on yourself to let teammates act independently, or command the team to control everyone.",
            "You can lead this match. Select Start Game when ready."
        };
        internal static string[] Tutorial => English ? EnglishTutorial : LegacyPlayerCareerDraftRules.Original.tutorial;
        private readonly RectTransform frame, duty, talents, tactics;
        private readonly Text tutorial, backCaption;
        private static LegacyOpeningMobaPickSelector masteryLegend;
        private readonly Button[] tabs;
        private readonly Button next, start;
        private readonly Transform[] dutyRows, talentRows, dutyMarkers;
        private readonly Dropdown[] dutyOptions, tacticOptions;
        private readonly (Tactic Field, int Offset, string[] Details, Text Description)[] tacticBindings;
        private readonly (Tactic Field, Toggle[] Options, Text Description, string[] Details)[] pairs;
        private readonly Toggle[,] laneOptions = new Toggle[3, 5];
        private readonly Transform selectedTalent, emptyTalent, talentItem, talentRight, commonLanes, customLanes;
        private readonly List<Transform> talentItems = new();
        private readonly GameObject talentPoint;
        private readonly RectTransform comparison;
        private readonly LegacyCareerTalentWindow talentWindow;
        private readonly Button cycleTalent, cycleHero, cycleLevel, equipPair;
        private readonly Image previewPortrait;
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
                var panel = tactics.Find("TacticSetting");
                Caption(panel, "Key", "Match focus");
                Caption(panel, "Control", "Control mode");
                Caption(panel, "Early", "Laning phase");
                Caption(panel, "Early/Gank/Title", "Roaming and ganks");
                Caption(panel, "Early/Lane/Title", "Lane approach");
                Caption(panel, "Early/Lane/AdcAndSupport", "Duo lane");
                Caption(panel, "Late", "Mid to late game");
                Caption(panel, "Late/Attack/Title", "Lane assignments");
                Caption(panel, "Late/Attack/CommonPanel/Text", "Players switch lanes automatically as the match develops.");
                Caption(panel, "Late/Attack/CustomPanel/Top", "Top");
                Caption(panel, "Late/Attack/CustomPanel/Mid", "Mid");
                Caption(panel, "Late/Attack/CustomPanel/Bot", "Bottom");
                Caption(panel, "Late/Defense/Title", "Defense");
                Caption(panel, "Late/Defense/Strategy", "Defensive approach");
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
            var back = AddButton("Return from Player Career Preparation", frame, font, Localize("主菜单", "Main Menu"),
                new Vector2(.11f, .035f), new Vector2(.24f, .088f), close.Invoke);
            backCaption = back.GetComponentInChildren<Text>();

            tutorial = Label("Player Career Preparation Tutorial Dialogue", frame, font, "", 21,
                new Vector2(.26f, .023f), new Vector2(.75f, .1f));
            tutorial.resizeTextForBestFit = true;
            tutorial.resizeTextMinSize = 16;
            tutorial.resizeTextMaxSize = 22;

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
            selectedTalent.GetComponent<Button>().onClick.AddListener(() => act(() => career.SetPracticeTalent(talentPosition, 0)));
            talentRight = talents.Find("Right");
            talentItem = ButtonAt(talentRight, "Scroll View/Viewport/Content/Item", "Select Player Career Talent").transform;
            talentItems.Add(talentItem);
            comparison = Rect("Compare Career Talents", talents.Find("Center"), new Vector2(.04f, .083f), new Vector2(.96f, .693f));
            cycleTalent = AddButton("Cycle Career Match Talent", comparison, font, "",
                new Vector2(0, .91f), new Vector2(.48f, 1), () => PreviewTalent((previewIndex + 1) % previewTalents.Count));
            cycleLevel = AddButton("Cycle Career Match Talent Level", comparison, font, "",
                new Vector2(.5f, .91f), Vector2.one, () => { talentWindow.CycleLevel(); RenderPair(); });
            talentWindow = new LegacyCareerTalentWindow(comparison, font, "Career Match Talent Effects");
            talentWindow.Root.anchorMin = new Vector2(0, .36f);
            talentWindow.Root.anchorMax = new Vector2(1, .895f);
            cycleHero = AddButton("Cycle Career Talent Hero", comparison, font, "",
                new Vector2(0, .25f), new Vector2(1, .345f), () => RenderPair(true));
            previewPortrait = Rect("Hero", cycleHero.transform, new Vector2(.02f, .06f), new Vector2(.11f, .94f))
                .gameObject.AddComponent<Image>();
            previewPortrait.preserveAspect = true;
            previewPortrait.raycastTarget = false;
            cycleHero.GetComponentInChildren<Text>(true).rectTransform.anchorMin = new Vector2(.12f, 0);
            pairSummary = Label("Career Talent Pair Summary", comparison, font, "", 20,
                new Vector2(0, .106f), new Vector2(1, .245f));
            equipPair = AddButton("Equip Career Talent Pair", comparison, font, "",
                new Vector2(.12f, 0), new Vector2(.88f, .095f), () =>
                {
                    if (applyPair != null && !act(applyPair))
                        pairSummary.text = Localize("未保存，请重新核对阵容后重试。", "Not saved. Check your lineup and try again.");
                });
            LegacyCareerTalentWindow.FrameButtons(cycleTalent, cycleLevel, cycleHero, equipPair);

            var setting = tactics.Find("TacticSetting");
            pairs = new[]
            {
                Pair(Tactic.KeyPeriod, "Key/Toggles/Early", "Key/Toggles/Mid", text.keyOptions, "Key/Desc", text.keyDetails),
                Pair(Tactic.Control, "Control/Toggles/Single", "Control/Toggles/Team", text.controlOptions, "Control/Desc", text.controlDetails),
                Pair(Tactic.CustomLane, "Late/Attack/Toggles/Common", "Late/Attack/Toggles/Custom", text.laneMode, null, null)
            };
            TextAt(setting, "Early/Gank/Jungle").text = Positions[1];
            TextAt(setting, "Early/Gank/Mid").text = Positions[2];
            TextAt(setting, "Early/Lane/Top").text = Positions[0];
            TextAt(setting, "Early/Lane/Mid").text = Positions[2];
            tacticOptions = new Dropdown[6];
            tacticBindings = new[]
            {
                Choice(Tactic.JungleRoam, 0, "Early/Gank/Jungle", text.gankOptions, text.gankDetails, 0),
                Choice(Tactic.MidRoam, 1, "Early/Gank/Mid", text.gankOptions, text.gankDetails, 1),
                Choice(Tactic.TopAttitude, 0, "Early/Lane/Top", text.laneOptions, text.laneDetails, 2),
                Choice(Tactic.MidAttitude, 0, "Early/Lane/Mid", text.laneOptions, text.laneDetails, 3),
                Choice(Tactic.BottomAttitude, 0, "Early/Lane/AdcAndSupport", text.laneOptions, text.laneDetails, 4),
                Choice(Tactic.Defense, 0, "Late/Defense", text.defenseOptions, text.defenseDetails, 5)
            };

            commonLanes = setting.Find("Late/Attack/CommonPanel");
            customLanes = setting.Find("Late/Attack/CustomPanel");
            string[] lanes = { "Top", "Mid", "Bot" };
            for (int index = 0; index < lanes.Length; index++)
            {
                int lane = index;
                var buttons = Expand(customLanes.Find(lanes[index] + "/Positions/0"));
                for (int j = 0; j < buttons.Length; j++)
                {
                    int position = j;
                    var option = ToggleAt(buttons[j], $"Player Career Custom Lane {lane} {position}", Positions[position]);
                    laneOptions[lane, position] = option;
                    option.onValueChanged.AddListener(value => act(() => career.SetPracticeLane(position, value ? lane : -1)));
                }
            }
            Hide();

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

            (Tactic, Toggle[], Text, string[]) Pair(Tactic field, string first, string second, string[] options,
                string detailsPath, string[] details)
            {
                var buttons = new[] { ToggleAt(setting.Find(first), $"Player Career Tactic {field} 0", options[0]),
                    ToggleAt(setting.Find(second), $"Player Career Tactic {field} 1", options[1]) };
                for (int i = 0; i < buttons.Length; i++)
                {
                    int choice = i;
                    var button = buttons[i];
                    button.onValueChanged.AddListener(value =>
                    {
                        if (!value || !act(() => career.SetPracticeTactic(field, choice)))
                            button.SetIsOnWithoutNotify(career.PracticeTactics[(int)field] == choice);
                    });
                }
                return (field, buttons, detailsPath == null ? null : TextAt(setting, detailsPath), details);
            }

            (Tactic, int, string[], Text) Choice(Tactic field, int offset, string path, string[] options,
                string[] details, int index)
            {
                var dropdown = DropdownAt(setting, path + "/Dropdown", "Player Career Tactic " + field, options.Skip(offset));
                tacticOptions[index] = dropdown;
                dropdown.onValueChanged.AddListener(value =>
                {
                    if (!act(() => career.SetPracticeTactic(field, value + offset)))
                        dropdown.SetValueWithoutNotify(career.PracticeTactics[(int)field] - offset);
                });
                return (field, offset, details, TextAt(setting, path + "/Desc"));
            }
        }

        internal void Hide() => frame.gameObject.SetActive(false);

        internal void Release()
        {
            Hide();
            Object.Destroy(frame.gameObject);
        }

        internal void ConfirmFromKeyboard()
        {
            if (!frame.gameObject.activeInHierarchy || frame.GetComponentsInChildren<Dropdown>()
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
            tutorial.gameObject.SetActive(!career.IsFollowUpMatch);
            backCaption.text = career.IsEveningPractice ? Localize("返回", "Back") : Localize("主菜单", "Main Menu");
            backCaption.GetComponentInParent<Button>(true).gameObject.SetActive(!career.IsQualifierMatch);

            var steps = Tutorial;
            switch (stage)
            {
                case 1:
                    tutorial.text = string.Join("\n", steps.Skip(2).Take(2));
                    RenderDuties();
                    break;
                case 2:
                    tutorial.text = string.Join("\n", steps.Skip(4).Take(2));
                    RenderTalents();
                    break;
                case 3:
                    tutorial.text = string.Join("\n", steps.Skip(6));
                    RenderTactics();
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
                    TextAt(marker, "Text").text = Positions[position];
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
            if (previewTalents.Count > 0)
                PreviewTalent(Math.Max(0, previewTalents.ToList().IndexOf(selected)));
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
            cycleHero.GetComponentInChildren<Text>().text = !available ? Localize("没有匹配的英雄", "No compatible hero") :
                $"{Positions[owner]} · {Name(incoming)}  {index + 1}/{candidates.Count}" +
                (cycleHero.interactable ? Localize("  切换英雄 →", "  Next hero →") : "");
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
            equipPair.GetComponentInChildren<Text>().text = equipped ? Localize("已装备", "Equipped") :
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

        private void RenderTactics()
        {
            var plan = career.PracticeTactics;
            foreach (var pair in pairs)
            {
                int value = plan[(int)pair.Field];
                for (int i = 0; i < pair.Options.Length; i++)
                    pair.Options[i].SetIsOnWithoutNotify(i == value);
                if (pair.Description != null)
                    pair.Description.text = pair.Details[value];
            }
            for (int i = 0; i < tacticBindings.Length; i++)
            {
                var binding = tacticBindings[i];
                int value = plan[(int)binding.Field];
                tacticOptions[i].SetValueWithoutNotify(value - binding.Offset);
                binding.Description.text = binding.Details[value];
            }
            bool custom = plan[(int)Tactic.CustomLane] == 1;
            commonLanes.gameObject.SetActive(!custom);
            customLanes.gameObject.SetActive(custom);
            var missing = Enumerable.Range(0, 5).Where(position => career.PracticeCustomLanes[position] < 0)
                .Select(position => Positions[position]).ToArray();
            TextAt(customLanes, "Warning").text = missing.Length == 0 ? "" :
                string.Format(text.missingLane, "<color=red>" + string.Join(Localize("、", ", "), missing) + "</color>");
            for (int lane = 0; lane < 3; lane++)
                for (int position = 0; position < 5; position++)
                    laneOptions[lane, position].SetIsOnWithoutNotify(career.PracticeCustomLanes[position] == lane);
        }

        private void RenderPlayer(Transform row, int position)
        {
            int id = career.TeamMembers()[position];
            var member = career.PracticeMember(id);
            var pick = career.PracticePick(0, position);
            var hero = LegacyPlayerCareer.Training.heroes.Single(config => config.id == pick.HeroId);
            var stats = career.PrepareCombatant(0, position, hero.id);
            row.Find("Role/Name").gameObject.SetActive(false);
            TextAt(row, "Role/Position/Text").text = Positions[position];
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

        internal static void ShowMastery(Transform card, int level, Font font = null)
        {
            if (!masteryLegend)
                masteryLegend = Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences");
            var label = (card.Find("Level") ?? card.Find("TextLevel")).GetComponent<Text>();
            if (font != null)
                label.font = font;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 20;
            label.text = masteryLegend.MasteryName(level);
            // Role cards group their frames. Exchange and synergy cards use the root image.
            Color rank = LegacyOpeningMobaPickSelector.MasteryColor(level);
            void Tint(Image image) => image.color = new Color(rank.r, rank.g, rank.b, image.color.a);
            var group = card.Find("Bg") ?? card.Find("Bg (1)");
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
            {
                toggle = node.gameObject.AddComponent<Toggle>();
                toggle.targetGraphic = ImageAt(node, "Background");
                toggle.graphic = ImageAt(node, "Background/Checkmark");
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
