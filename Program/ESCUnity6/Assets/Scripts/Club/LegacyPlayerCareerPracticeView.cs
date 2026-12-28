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
    internal sealed class LegacyPlayerCareerPracticeView
    {
        private readonly string[] Positions = English
            ? new[] { "Top", "Jungler", "Mid", "ADC", "Support", "Reserve" }
            : new[] { "上单", "打野", "中单", "射手", "辅助", "替补" };
        private readonly LegacyPlayerCareer.PracticeDefinition rules = LegacyPlayerCareer.Practice;
        private readonly RectTransform opponent, overview, preferences, swapPanel, heroPicker;
        private readonly Transform[] starters, rivals, preferenceRows, banSlots;
        private readonly Button[] replacementChoices, draftModes, pickButtons;
        private readonly Text[] replacementLabels;
        private readonly Button bansButton;
        private readonly Text reserve, preferenceCopy, priority, pickerTitle, overviewBack, preferencesBack;
        private readonly Transform preferenceCover;
        private readonly Dictionary<int, Sprite> portraits, heroArt;
        private readonly List<int> pendingHeroes = new();
        private LegacyPlayerCareer career;
        private int targetSlot, targetMember;

        internal LegacyPlayerCareerPracticeView(Transform parent, Font font, Action<Func<bool>> act, Action close)
        {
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
                enemyCards[i].GetComponent<Button>().interactable = false;
            }
            var matchButton = opponent.Find("BtnConfirm").GetComponent<Button>();
            matchButton.gameObject.name = "Confirm Player Career Practice Opponent";
            matchButton.GetComponentInChildren<Text>(true).text = Localize("确定", "Confirm");
            matchButton.onClick.AddListener(() => act(() => career.SelectPracticeOpponent(rules.id)));

            overview = Load("overview", parent);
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
                change.onClick.AddListener(() => OpenSwap(slot));
                starters[index].GetComponent<Button>().onClick.AddListener(() => OpenSwap(slot));
                rivals[index].GetComponent<Button>().interactable = false;
            }
            reserve = Label("Player Career Practice Reserve", overview, font, "", 23, new Vector2(.06f, .049f),
                new Vector2(.34f, .113f), TextAnchor.MiddleLeft);
            AddButton("Confirm Player Career Practice Lineup", overview, font, Localize("继续", "Continue"), new Vector2(.78f, .043f),
                new Vector2(.94f, .113f), () => act(() => career.ConfirmPracticeLineup()));
            overviewBack = AddButton("Return from Player Career Practice Overview", overview, font, Localize("主菜单", "Main Menu"), new Vector2(.65f, .043f),
                new Vector2(.76f, .113f), close.Invoke).GetComponentInChildren<Text>();
            swapPanel = Rect("Player Career Practice Lineup Swap", overview, new Vector2(.31f, .20f), new Vector2(.69f, .80f));
            Surface(swapPanel);
            Label("Swap Career Player Heading", swapPanel, font, Localize("交换队员位置", "Swap players"), 30, new Vector2(.08f, .88f), new Vector2(.92f, .98f));
            replacementChoices = new Button[6];
            replacementLabels = new Text[6];
            for (int index = 0; index < replacementChoices.Length; index++)
            {
                int slot = index;
                float top = .87f - index * .119f;
                replacementChoices[index] = AddButton($"Choose Player Career Lineup Slot {slot}", swapPanel, font, "",
                    new Vector2(.08f, top - .096f), new Vector2(.92f, top), () => act(() => career.SwapPracticeLineup(targetSlot, slot)));
                replacementLabels[index] = replacementChoices[index].GetComponentInChildren<Text>();
            }
            AddButton("Cancel Player Career Lineup Swap", swapPanel, font, Localize("返回", "Back"), new Vector2(.34f, .037f), new Vector2(.66f, .134f),
                () => swapPanel.gameObject.SetActive(false));

            preferences = Load("preferences", parent);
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
                button.onClick.AddListener(() => act(() => career.SetPracticeDraftMode(mode)));
                return button;
            }).ToArray();
            bansButton = preferences.Find("Mid/Ban/BtnBan").GetComponent<Button>();
            bansButton.name = "Edit Player Career Ban Priorities";
            bansButton.GetComponentInChildren<Text>(true).text = Localize("设置禁用", "Set bans");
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
                button.onClick.AddListener(() => OpenHeroPicker(career.TeamMembers()[slot]));
                pickButtons[index] = button;
            }
            AddButton("Proceed to Player Career Draft Tutorial", preferences, font, Localize("下一步", "Next"), new Vector2(.78f, .043f),
                new Vector2(.94f, .113f), () => act(() => career.EnterPracticeTutorial()));
            preferencesBack = AddButton("Return from Player Career Draft Preferences", preferences, font, Localize("主菜单", "Main Menu"), new Vector2(.65f, .043f),
                new Vector2(.76f, .113f), close.Invoke).GetComponentInChildren<Text>();

            heroPicker = Rect("Player Career Practice Hero Priorities", preferences, new Vector2(.065f, .05f), new Vector2(.935f, .95f));
            Surface(heroPicker);
            pickerTitle = Label("Player Career Practice Priority Heading", heroPicker, font, "", 27,
                new Vector2(.06f, .86f), new Vector2(.94f, .95f), TextAnchor.MiddleLeft);
            var pool = Rect("Player Career Practice Hero Pool", heroPicker, new Vector2(.05f, .23f), new Vector2(.95f, .84f));
            const int columns = 10, rows = 3;
            for (int index = 0; index < LegacyPlayerCareer.Training.heroes.Length; index++)
            {
                var hero = LegacyPlayerCareer.Training.heroes[index];
                float x = (index % columns) / (float)columns;
                float y = 1f - (index / columns + 1f) / rows;
                var button = AddButton($"Select Player Career Draft Hero {hero.id}", pool, font, hero.DisplayName,
                    new Vector2(x + .004f, y + .012f), new Vector2(x + .096f, y + .32f), () => ToggleHero(hero.id));
                var label = (RectTransform)button.GetComponentInChildren<Text>().transform;
                label.anchorMin = Vector2.zero;
                label.anchorMax = new Vector2(1, .3f);
                label.offsetMin = label.offsetMax = Vector2.zero;
                label.GetComponent<Text>().resizeTextForBestFit = true;
                var icon = Rect("Original Career Hero Portrait", button.transform, new Vector2(.11f, .32f), new Vector2(.89f, .96f));
                var image = icon.gameObject.AddComponent<Image>();
                image.sprite = heroArt[hero.id];
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            priority = Label("Player Career Hero Priority Order", heroPicker, font, "", 20,
                new Vector2(.06f, .145f), new Vector2(.94f, .22f), TextAnchor.MiddleLeft);
            AddButton("Confirm Player Career Hero Priorities", heroPicker, font, Localize("确定", "Confirm"), new Vector2(.74f, .038f), new Vector2(.94f, .13f),
                () => act(() => targetMember == -1 ? career.SavePracticeBans(pendingHeroes) : career.SavePracticePicks(targetMember, pendingHeroes)));
            AddButton("Cancel Player Career Hero Priorities", heroPicker, font, Localize("返回", "Back"), new Vector2(.53f, .038f), new Vector2(.72f, .13f),
                () => heroPicker.gameObject.SetActive(false));

            Hide();
        }

        internal void Release()
        {
            Hide();
            foreach (var panel in new[] { opponent, overview, preferences })
                Object.Destroy(panel.gameObject);
        }

        internal void Hide()
        {
            foreach (var panel in new[] { opponent, overview, preferences })
                panel.gameObject.SetActive(false);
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
                    opponent.gameObject.SetActive(true);
                    break;
                case "PracticeLineup":
                    RefreshLineup();
                    overview.gameObject.SetActive(true);
                    break;
                case "PracticePreferences":
                    RefreshPreferences();
                    preferences.gameObject.SetActive(true);
                    break;

            }
        }

        private void RefreshLineup()
        {
            swapPanel.gameObject.SetActive(false);
            TextAt(overview, "Middle/VS/Date").text = career.Date.ToString("yyyy/MM/dd");
            TextAt(overview, "Middle/Team1/Team/Text").text = career.TeamName;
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
            targetSlot = slot;
            for (int i = 0; i < replacementChoices.Length; i++)
            {
                replacementChoices[i].interactable = i != slot;
                replacementLabels[i].text = $"{Positions[i]}   {Name(career.TeamMembers()[i])}";
            }
            swapPanel.SetAsLastSibling();
            swapPanel.gameObject.SetActive(true);
        }

        private void RefreshPreferences()
        {
            heroPicker.gameObject.SetActive(false);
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
            targetMember = member;
            pendingHeroes.Clear();
            pendingHeroes.AddRange(member == -1 ? career.PracticeBans : career.PracticePicks(member));
            pickerTitle.text = member == -1 ? Localize("设置禁用优先级", "Ban priorities") : Localize($"{Name(member)} 的选用优先级", $"Pick priorities for {Name(member)}");
            UpdatePriority();
            heroPicker.SetAsLastSibling();
            heroPicker.gameObject.SetActive(true);
        }

        private void ToggleHero(int id)
        {
            if (!pendingHeroes.Remove(id) && pendingHeroes.Count < 6)
                pendingHeroes.Add(id);
            UpdatePriority();
        }

        private void UpdatePriority() => priority.text = $"{pendingHeroes.Count} / 6   " + string.Join("  →  ",
            pendingHeroes.Select(id => LegacyPlayerCareer.Training.heroes.Single(hero => hero.id == id).DisplayName));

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

        private void RenderMember(Transform card, Player member, string name)
        {
            if (!portraits.TryGetValue(member.id, out var portrait))
                portraits[member.id] = portrait = Resources.Load<Sprite>(member.portrait);
            card.Find("Role").GetComponent<Image>().sprite = portrait;
            TextAt(card, "Name").text = name;
            TextAt(card, "Name").supportRichText = false;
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

        private static void Surface(RectTransform panel) =>
            panel.gameObject.AddComponent<Image>().color = new Color(.07f, .13f, .20f);

        private static Text TextAt(Transform root, string path) => root.Find(path).GetComponent<Text>();

        private static RectTransform Load(string name, Transform parent) =>
            (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/" + name), parent, false).transform;
    }
}
