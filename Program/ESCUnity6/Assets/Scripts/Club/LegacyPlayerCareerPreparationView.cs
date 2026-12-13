using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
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

        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private readonly RectTransform frame, duty, talents, tactics;
        private readonly Text tutorial, backCaption;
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
        private readonly Wording text;
        private readonly Func<Func<bool>, bool> act;
        private LegacyPlayerCareer career;
        private int talentPosition;
        private int confirmedOnFrame = -1;

        internal LegacyPlayerCareerPreparationView(Transform parent, Font font, Func<Func<bool>, bool> act,
            Action close, Action reviewDraft)
        {
            this.act = act;
            text = JsonUtility.FromJson<Wording>(Resources.Load<TextAsset>("PlayerCareer/Practice/preparation_text").text);
            frame = Load("preparation_frame", parent);
            frame.name = "Original Player Career Match Preparation";
            duty = Load("duty", frame);
            talents = Load("talents", frame);
            tactics = Load("tactics", frame);
            frame.Find("Top").SetAsLastSibling();

            var top = frame.Find("Top");
            tabs = new[] { "BP", "Duty", "Skill", "Tactic" }.Select(name =>
            {
                var tab = ButtonAt(top, "Btn" + name, "Player Career Preparation Tab " + name);
                tab.transform.SetAsLastSibling();
                return tab;
            }).ToArray();
            tabs[0].onClick.AddListener(() => reviewDraft());
            for (int index = 1; index < tabs.Length; index++)
            {
                int stage = index;
                tabs[index].onClick.AddListener(() => act(() => career.OpenPracticeSetupStage(stage)));
            }
            var bottom = frame.Find("Bottom");
            bottom.SetAsLastSibling();
            next = Footer("BtnNext", "Continue Player Career Preparation", "下一步");
            start = Footer("BtnStart", "Start Player Career Practice Match", "开始比赛");
            var back = AddButton("Return from Player Career Preparation", frame, font, "主菜单",
                new Vector2(.11f, .035f), new Vector2(.24f, .088f), close.Invoke);
            backCaption = back.GetComponentInChildren<Text>();

            tutorial = Label("Player Career Preparation Tutorial Dialogue", frame, font, "", 21,
                new Vector2(.26f, .023f), new Vector2(.75f, .1f));
            tutorial.resizeTextForBestFit = true;
            tutorial.resizeTextMinSize = 16;
            tutorial.resizeTextMaxSize = 22;

            TextAt(duty, "Right/Title/Text").name = "Player Career Practice Duty Assignments";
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
                talentPosition = Math.Max(0, current.TeamMembers().Take(5).ToList().IndexOf(0));
            career = current;
            string action = career.Node.action;
            int stage = action == "PracticeDuty" ? 1 : action == "PracticeTalents" ? 2 : 3;
            frame.gameObject.SetActive(true);
            duty.gameObject.SetActive(stage == 1);
            talents.gameObject.SetActive(stage == 2);
            tactics.gameObject.SetActive(stage == 3);
            for (int index = 0; index < tabs.Length; index++)
                tabs[index].interactable = index != stage && index <= career.PracticeSetupUnlocked;
            next.gameObject.SetActive(stage < 3);
            start.gameObject.SetActive(stage == 3);
            tutorial.gameObject.SetActive(!career.IsFollowUpMatch);
            backCaption.text = career.IsEveningPractice ? "返回" : "主菜单";
            backCaption.GetComponentInParent<Button>(true).gameObject.SetActive(!career.IsQualifierMatch);

            var steps = LegacyPlayerCareerDraftRules.Original.tutorial;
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
                item.Find("Selected").gameObject.SetActive(eligible && selectedId == talent.id);
                item.Find("Disabled").gameObject.SetActive(!eligible);
                RenderTalent(item.Find("Skill"), talent);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)talentItem.parent);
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
                string.Format(text.missingLane, "<color=red>" + string.Join("、", missing) + "</color>");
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
            var name = TextAt(row, "Role/Name");
            name.text = id == 0 ? career.PlayerNickname : member.nickname;
            name.gameObject.SetActive(true);
            name.supportRichText = false;
            TextAt(row, "Role/Position/Text").text = Positions[position];
            int level = career.IsFollowUpMatch && id >= 0 ? career.SettledMemberLevel(id) : member.level;
            TextAt(row, "Role/Level").text = $"Lv. {level}";
            ImageAt(row, "Role/Icon").sprite = Resources.Load<Sprite>(member.portrait);
            row.Find("Role/Spirit").gameObject.SetActive(false);
            row.Find("Role/Stress").gameObject.SetActive(false);
            ImageAt(row, "HeroIcon/Icon").sprite = Resources.Load<Sprite>(hero.portrait);
            TextAt(row, "HeroIcon/TextLevel").text = pick.Skill == null ? "" : $"Lv. {pick.Skill.level}";
            row.Find("HeroIcon/CharacterIcon").gameObject.SetActive(false);
        }

        private void RenderTalent(Transform root, Talent talent)
        {
            TextAt(root, "Name").text = talent.name;
            TextAt(root, "Cost").text = $"{text.spirit} {talent.cost}";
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
