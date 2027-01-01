using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;
using DraftMode = ESportsClub.Club.LegacyPlayerCareer.DraftMode;
using Player = ESportsClub.Club.LegacyPlayerCareer.PracticePlayer;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerPracticeView
    {
        private readonly string[] Positions = English
            ? new[] { "Top", "Jungler", "Mid", "ADC", "Support", "Reserve" }
            : new[] { "上单", "打野", "中单", "射手", "辅助", "替补" };
        private readonly LegacyPlayerCareer.PracticeDefinition rules = LegacyPlayerCareer.Practice;
        private readonly RectTransform opponent, overview, preferences, swapPanel;
        private readonly Transform[] starters, rivals, preferenceRows, banSlots;
        private readonly Button[] replacementChoices, draftModes, pickButtons;
        private readonly Text[] replacementLabels;
        private readonly Button bansButton;
        private readonly Text reserve, preferenceCopy, overviewBack, preferencesBack;
        private readonly Transform preferenceCover;
        private readonly Dictionary<int, Sprite> portraits, heroArt;
        private readonly Action<Func<bool>> progress;
        private LegacyPlayerCareerTrainingHeroes heroPicker;
        private LegacyPlayerCareerCoachRosterView playerDetails;
        private RectTransform detailsLayer;
        private LegacyPlayerCareer career;
        private int targetSlot;

        internal LegacyPlayerCareerPracticeView(Transform parent, Font font, Action<Func<bool>> act, Action close)
        {
            progress = act;
            portraits = rules.squad.Concat(rules.opponents).ToDictionary(player => player.id,
                player => Resources.Load<Sprite>(player.portrait));
            heroArt = LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id, hero => Resources.Load<Sprite>(hero.portrait));

            opponent = Load("opponent", parent);
            TextAt(opponent, "Bg/Title").text = Localize("友谊赛对手选择", "Choose a friendly opponent");
            var countLabel = TextAt(opponent, "Times");
            countLabel.text = Localize("今天友谊赛可用次数 ", "Friendlies available today ") + $"{rules.todayAvailable}/{rules.maxDaily}";
            countLabel.gameObject.SetActive(true);
            var item = opponent.Find("Content/Viewport/Content/Item");
            item.gameObject.SetActive(true);
            item.Find("Selected").gameObject.SetActive(true);
            item.Find("Reward").gameObject.SetActive(false);
            TextAt(item, "Name").text = rules.name;
            var enemyCards = Expand(item.Find("Members/Member"), rules.opponents.Length, horizontal: true);
            for (int i = 0; i < enemyCards.Length; i++)
            {
                var member = rules.opponents[i];
                enemyCards[i].Find("Icon").GetComponent<Image>().sprite = portraits[member.id];
                TextAt(enemyCards[i], "Level").text = $"Lv. {member.level}";
                TextAt(enemyCards[i], "Position/Text").text = Positions[member.position];
                enemyCards[i].name = $"Career Practice Opponent {member.nickname}";
                int slot = i;
                BindPlayer(enemyCards[i], () => InspectPlayer(true, slot, true));
            }
            var matchButton = opponent.Find("BtnConfirm").GetComponent<Button>();
            matchButton.gameObject.name = "Confirm Player Career Practice Opponent";
            matchButton.GetComponentInChildren<Text>(true).text = Localize("确定", "Confirm");
            matchButton.onClick.AddListener(() => act(() => career.SelectPracticeOpponent(rules.id)));

            frame = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/pre_match",
                parent, "Original Career Pre-Match", font).transform;
            overview = Load("overview", frame);
            BindFrame(act);
            TextAt(overview, "Middle/VS/Score1").text = "0";
            TextAt(overview, "Middle/VS/Score2").text = "0";
            TextAt(overview, "Middle/VS/Changci").text = Localize("第1场", "Game 1");
            TextAt(overview, "Middle/VS/BO").text = $"BO{rules.bestOf}";
            starters = Expand(overview.Find("Middle/Team1/Members/Member"), 5);
            rivals = Expand(overview.Find("Middle/Team2/Members/Member"), 5);
            for (int index = 0; index < starters.Length; index++)
            {
                int slot = index;
                starters[index].name = $"Career Practice Starter {slot}";
                rivals[index].name = $"Career Practice Rival {slot}";
                var change = starters[index].Find("BtnChange").GetComponent<Button>();
                change.gameObject.name = $"Swap Player Career Starter {slot}";
                LegacyPlayerCareerInterfaceAudio.Bind(change, LegacyPlayerCareerInterfaceAudio.Cue.Select);
                change.onClick.AddListener(() => OpenSwap(slot));
                BindPlayer(starters[index], () => InspectPlayer(false, slot));
                BindPlayer(rivals[index], () => InspectPlayer(true, slot));
            }
            reserve = Label("Player Career Practice Reserve", overview, font, "", 19,
                new Vector2(.204f, .02f), new Vector2(.48f, .075f), TextAnchor.MiddleLeft);
            FitNickname(reserve);
            overviewBack = Back(overview, "Return from Player Career Practice Overview", font, close);
            swapPanel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/player_select",
                overview, "Player Career Lineup Swap", font).transform;
            replacementChoices = new Button[6];
            replacementLabels = new Text[6];
            BindSwapPicker(act);

            preferences = Load("preferences", frame);
            TextAt(preferences, "Top/Text").text = Localize("禁用&选用设置", "Pick and ban settings");
            TextAt(preferences, "Mid/Ban/Bg/Text").text = Localize("禁用", "Bans");
            TextAt(preferences, "Mid/Pick/Bg/Text").text = Localize("选用", "Picks");
            preferenceCopy = TextAt(preferences, "Top/Desc");
            preferenceCover = preferences.Find("Mid/Cover");
            draftModes = new[] { "BtnAuto", "BtnCustom", "BtnHand" }.Select((name, index) =>
            {
                var mode = (DraftMode)index;
                var button = preferences.Find("Top/" + name).GetComponent<Button>();
                button.name = $"Set Player Career Draft {mode}";
                var caption = TextAt(button.transform, "Text");
                caption.text = mode switch
                {
                    DraftMode.FullAuto => Localize("全自动", "Full auto"),
                    DraftMode.CustomAuto => Localize("自定义自动", "Custom auto"),
                    _ => Localize("手动", "Manual")
                };
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = Math.Min(14, caption.fontSize);
                caption.resizeTextMaxSize = caption.fontSize;
                LegacyPlayerCareerInterfaceAudio.Bind(button, LegacyPlayerCareerInterfaceAudio.Cue.Select);
                button.onClick.AddListener(() => act(() => career.SetPracticeDraftMode(mode)));
                return button;
            }).ToArray();
            bansButton = preferences.Find("Mid/Ban/BtnBan").GetComponent<Button>();
            bansButton.name = "Edit Player Career Ban Priorities";
            bansButton.GetComponentInChildren<Text>(true).text = Localize("设置禁用", "Set bans");
            LegacyPlayerCareerInterfaceAudio.Bind(bansButton);
            bansButton.onClick.AddListener(() => OpenHeroPicker(-1));
            banSlots = Expand(preferences.Find("Mid/Ban/BanList/Item"), 6, horizontal: true);
            preferenceRows = Expand(preferences.Find("Mid/Pick/PickList/Item"), 5);
            pickButtons = new Button[preferenceRows.Length];
            for (int index = 0; index < pickButtons.Length; index++)
            {
                int slot = index;
                var button = preferenceRows[index].Find("PickBtn").GetComponent<Button>();
                button.name = $"Edit Player Career Pick Priorities {slot}";
                button.GetComponentInChildren<Text>(true).text = Localize("设置选用", "Set picks");
                LegacyPlayerCareerInterfaceAudio.Bind(button);
                button.onClick.AddListener(() => OpenHeroPicker(career.TeamMembers()[slot]));
                pickButtons[index] = button;
            }
            preferencesBack = Back(preferences, "Return from Player Career Draft Preferences", font, close);

            Hide();
        }

        internal void Release()
        {
            Hide();
            Object.Destroy(frame.gameObject);
            Object.Destroy(opponent.gameObject);
        }

        internal void Hide()
        {
            heroPicker?.Hide();
            playerDetails?.Hide();
            if (detailsLayer != null)
                detailsLayer.gameObject.SetActive(false);
            opponent.gameObject.SetActive(false);
            frame.gameObject.SetActive(false);
            overview.gameObject.SetActive(false);
            preferences.gameObject.SetActive(false);
        }

        internal void Show(LegacyPlayerCareer currentCareer)
        {
            career = currentCareer;
            overviewBack.text = preferencesBack.text = career.IsEveningPractice ? Localize("返回", "Back") : Localize("主菜单", "Main Menu");
            overviewBack.GetComponentInParent<Button>(true).gameObject.SetActive(!career.IsQualifierMatch);
            preferencesBack.GetComponentInParent<Button>(true).gameObject.SetActive(!career.IsQualifierMatch);
            Hide();
            switch (career.Node.action)
            {
                case "PracticeOpponent":
                    opponent.Find("Times").gameObject.SetActive(!career.UsesOpeningSchedule);
                    opponent.gameObject.SetActive(true);
                    break;
                case "PracticeLineup":
                    RefreshLineup();
                    overview.gameObject.SetActive(true);
                    ShowFrame(false);
                    break;
                case "PracticePreferences":
                    RefreshPreferences();
                    preferences.gameObject.SetActive(true);
                    ShowFrame(true);
                    break;

            }
        }

        private void RefreshLineup()
        {
            swapCover.gameObject.SetActive(false);
            swapPanel.gameObject.SetActive(false);
            TextAt(overview, "Middle/VS/Date").text = LegacyTitleGameSettings.FormatDate(career.Date);
            var team = TextAt(overview, "Middle/Team1/Team/Text");
            FitNickname(team);
            team.text = career.TeamName;
            overview.Find("Middle/Team1/Team").GetComponent<Image>().sprite = Resources.Load<Sprite>("PlayerCareer/" + career.Logo);
            var opponentTeam = career.ActivePracticeOpponent;
            TextAt(overview, "Middle/Team2/Team/Text").text = opponentTeam.name;
            overview.Find("Middle/Team2/Team").GetComponent<Image>().sprite = Resources.Load<Sprite>(opponentTeam.logo);
            var lineup = career.TeamMembers();
            for (int i = 0; i < starters.Length; i++)
            {
                RenderMember(starters[i], career.PracticeMember(lineup[i]), Name(lineup[i]));
                var rival = opponentTeam.opponents[i];
                RenderMember(rivals[i], rival, rival.nickname);
            }
            reserve.text = Localize("替补：", "Reserve: ") + Name(lineup[^1]);
        }

        private void OpenSwap(int slot)
        {
            guide.gameObject.SetActive(false);
            targetSlot = slot;
            var members = career.TeamMembers();
            for (int i = 0; i < replacementChoices.Length; i++)
            {
                var choice = replacementChoices[i];
                choice.gameObject.SetActive(i != slot);
                if (i == slot)
                    continue;
                var member = career.PracticeMember(members[i]);
                replacementLabels[i].text = Name(member.id);
                var role = member.id == 0 ? career.PlayerRole.position : member.position;
                TextAt(choice.transform, "Position/Text").text = Positions[role];
                choice.transform.Find("Role").GetComponent<Image>().sprite = portraits[member.id];
            }
            swapCover.SetAsLastSibling();
            swapCover.gameObject.SetActive(true);
            swapPanel.SetAsLastSibling();
            swapPanel.gameObject.SetActive(true);
            var local = overview.InverseTransformPoint(starters[slot].position);
            var point = local - (Vector3)overview.rect.min;
            swapPanel.anchoredPosition = new Vector2(112, Mathf.Clamp(point.y - overview.rect.height + 44, -630, -140));
            Canvas.ForceUpdateCanvases();
            swapPanel.GetComponent<ScrollRect>().verticalNormalizedPosition = 1;
            guide.gameObject.SetActive(false);
        }

        private void RefreshPreferences()
        {
            var mode = career.PreferredDraftMode;
            preferenceCopy.text = !English ? rules.preferenceNotes[(int)mode] : mode switch
            {
                DraftMode.FullAuto => "Automatic picks and bans use both teams' hero mastery.",
                DraftMode.CustomAuto => "Automatic picks and bans follow the priorities below.",
                _ => "Choose heroes and bans manually during the draft."
            };
            for (int i = 0; i < draftModes.Length; i++)
                draftModes[i].interactable = i != (int)mode;
            bool custom = mode == DraftMode.CustomAuto;
            preferenceCover.gameObject.SetActive(!custom);
            bansButton.interactable = custom;
            RenderPriorityIcons(banSlots, career.PracticeBans);
            var lineup = career.TeamMembers();
            for (int i = 0; i < preferenceRows.Length; i++)
            {
                var row = preferenceRows[i];
                RenderMember(row.Find("Player"), career.PracticeMember(lineup[i]), Name(lineup[i]));
                pickButtons[i].interactable = custom;
                RenderPriorityIcons(row.Find("Pick").Cast<Transform>().ToArray(), career.PracticePicks(lineup[i]));
            }
        }

        private void OpenHeroPicker(int member)
        {
            guide.gameObject.SetActive(false);
            heroPicker ??= new LegacyPlayerCareerTrainingHeroes(frame, preferenceCopy.font, progress, draft: true);
            heroPicker.ShowDraft(career, member);
        }

        private static void BindPlayer(Transform card, Action inspect)
        {
            var button = card.GetComponent<Button>();
            button.interactable = true;
            LegacyPlayerCareerInterfaceAudio.Bind(button, LegacyPlayerCareerInterfaceAudio.Cue.Select);
            button.onClick.AddListener(inspect.Invoke);
        }

        private void InspectPlayer(bool away, int slot, bool selecting = false)
        {
            if (playerDetails?.IsOpen == true || swapPanel.gameObject.activeInHierarchy)
                return;
            var parent = selecting ? opponent : frame;
            if (detailsLayer == null)
            {
                detailsLayer = Rect("Practice Lineup Profile", parent, Vector2.zero, Vector2.one);
                detailsLayer.gameObject.AddComponent<Image>().color = Color.clear;
                playerDetails = new LegacyPlayerCareerCoachRosterView(detailsLayer, reserve.font,
                    () => detailsLayer.gameObject.SetActive(false));
            }
            detailsLayer.SetParent(parent, false);
            detailsLayer.SetAsLastSibling();
            detailsLayer.gameObject.SetActive(true);
            LegacyOpeningModalBackdrop.Show(detailsLayer, .86f);
            if (selecting)
                playerDetails.ShowRival(career, rules, slot);
            else
                playerDetails.ShowLineup(career, away, slot);
        }

        internal void UpdateShortcuts()
        {
            playerDetails?.UpdateShortcuts();
            heroPicker?.UpdateShortcuts();
        }
        private void RenderPriorityIcons(IReadOnlyList<Transform> slots, IReadOnlyList<int> choices)
        {
            for (int index = 0; index < slots.Count; index++)
            {
                var slot = slots[index];
                var icon = slot.Find("Icon").GetComponent<Image>();
                icon.gameObject.SetActive(index < choices.Count);
                icon.sprite = index < choices.Count ? heroArt[choices[index]] : null;
                slot.Find("Ban").gameObject.SetActive(index >= choices.Count);
            }
        }

        internal static void FitNickname(Text label)
        {
            label.supportRichText = false;
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = 11;
            label.resizeTextForBestFit = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.lineSpacing = .92f;
        }

        internal static void DraftNickname(Transform role, string name)
        {
            // The two original text boxes overlap. Leave room for a second line between role and level.
            var nickname = role.Find("Name").GetComponent<Text>();
            FitNickname(nickname);
            nickname.rectTransform.anchoredPosition = new Vector2(nickname.rectTransform.anchoredPosition.x, -13);
            nickname.rectTransform.sizeDelta = new Vector2(124, 35);
            nickname.text = name;
            var level = role.Find("Level").GetComponent<Text>();
            level.rectTransform.anchoredPosition = new Vector2(level.rectTransform.anchoredPosition.x, -45);
            level.rectTransform.sizeDelta = new Vector2(98, 27);
            level.resizeTextForBestFit = true;
            level.resizeTextMinSize = 12;
            level.resizeTextMaxSize = 20;
            level.horizontalOverflow = HorizontalWrapMode.Wrap;
            level.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void RenderMember(Transform card, Player member, string name)
        {
            if (!portraits.TryGetValue(member.id, out var portrait))
                portraits[member.id] = portrait = Resources.Load<Sprite>(member.portrait);
            card.Find("Role").GetComponent<Image>().sprite = portrait;
            var nickname = TextAt(card, "Name");
            FitNickname(nickname);
            nickname.text = name;
            int level = career.IsFollowUpMatch && member.id >= 0 ? career.SettledMemberLevel(member.id) : member.level;
            TextAt(card, "Level").text = $"Lv. {level}";
            int position = member.id == 0 ? career.PlayerRole.position : member.position;
            TextAt(card, "Position/Text").text = Positions[position];
        }

        private string Name(int id) => id == 0 ? career.PlayerNickname : career.PracticeMember(id).nickname;

        private static Transform[] Expand(Transform template, int count, bool horizontal = false)
        {
            var parent = template.parent;
            if (!parent.TryGetComponent<LayoutGroup>(out _))
            {
                var group = horizontal ? (HorizontalOrVerticalLayoutGroup)parent.gameObject.AddComponent<HorizontalLayoutGroup>() :
                    parent.gameObject.AddComponent<VerticalLayoutGroup>();
                group.childControlWidth = group.childControlHeight = false;
                group.childForceExpandWidth = group.childForceExpandHeight = false;
                group.spacing = 4f;
            }
            template.gameObject.SetActive(true);
            var result = new Transform[count];
            result[0] = template;
            for (int i = 1; i < count; i++)
                result[i] = Object.Instantiate(template, parent, false);
            return result;
        }

        private static Text TextAt(Transform root, string path)
        {
            var label = root.Find(path).GetComponent<Text>();
            if (path is "Mid/Ban/Bg/Text" or "Mid/Pick/Bg/Text" or
                "Bg/Title" or "Position/Text" or "Level" or "Middle/VS/Changci" or "Middle/VS/BO")
                LegacyTitleGameSettings.FitCaption(label);
            return label;
        }

        private static RectTransform Load(string name, Transform parent) =>
            (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/" + name), parent, false).transform;
    }
}
