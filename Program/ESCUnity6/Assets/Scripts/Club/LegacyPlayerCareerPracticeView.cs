using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;
using DraftMode = ESportsClub.Club.LegacyPlayerCareer.DraftMode;
using Player = ESportsClub.Club.LegacyPlayerCareer.PracticePlayer;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerPracticeView
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助", "替补" };
        private readonly LegacyPlayerCareer.PracticeDefinition rules = LegacyPlayerCareer.Practice;
        private readonly RectTransform opponent, overview, preferences, tutorial, swapPanel, heroPicker;
        private readonly Transform[] starters, rivals, preferenceRows, banSlots;
        private readonly Button[] replacementChoices, draftModes, pickButtons;
        private readonly Text[] replacementLabels;
        private readonly Button bansButton;
        private readonly Text reserve, preferenceCopy, tutorialPhase, priority, pickerTitle;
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
            var countLabel = TextAt(opponent, "Times");
            countLabel.text = $"今天友谊赛可用次数 {rules.todayAvailable}/{rules.maxDaily}";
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
            matchButton.GetComponentInChildren<Text>(true).text = "确定";
            matchButton.onClick.AddListener(() => act(() => career.SelectPracticeOpponent(rules.id)));

            overview = Load("overview", parent);
            TextAt(overview, "Middle/VS/Score1").text = "0";
            TextAt(overview, "Middle/VS/Score2").text = "0";
            TextAt(overview, "Middle/VS/Changci").text = "第1场";
            TextAt(overview, "Middle/VS/BO").text = $"BO{rules.bestOf}";
            TextAt(overview, "Middle/Team2/Team/Text").text = rules.name;
            overview.Find("Middle/Team2/Team").GetComponent<Image>().sprite = Resources.Load<Sprite>(rules.logo);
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
                RenderMember(rivals[index], rules.opponents[index], rules.opponents[index].nickname);
            }
            reserve = Label("Player Career Practice Reserve", overview, font, "", 23, new Vector2(.06f, .049f),
                new Vector2(.34f, .113f), TextAnchor.MiddleLeft);
            AddButton("Confirm Player Career Practice Lineup", overview, font, "继续", new Vector2(.78f, .043f),
                new Vector2(.94f, .113f), () => act(() => career.ConfirmPracticeLineup()));
            AddButton("Return from Player Career Practice Overview", overview, font, "主菜单", new Vector2(.65f, .043f),
                new Vector2(.76f, .113f), () => close());
            swapPanel = Rect("Player Career Practice Lineup Swap", overview, new Vector2(.31f, .20f), new Vector2(.69f, .80f));
            Surface(swapPanel);
            Label("Swap Career Player Heading", swapPanel, font, "交换队员位置", 30, new Vector2(.08f, .88f), new Vector2(.92f, .98f));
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
            AddButton("Cancel Player Career Lineup Swap", swapPanel, font, "返回", new Vector2(.34f, .037f), new Vector2(.66f, .134f),
                () => swapPanel.gameObject.SetActive(false));

            preferences = Load("preferences", parent);
            preferenceCopy = TextAt(preferences, "Top/Desc");
            preferenceCover = preferences.Find("Mid/Cover");
            draftModes = new[] { "BtnAuto", "BtnCustom", "BtnHand" }.Select((name, index) =>
            {
                var mode = (DraftMode)index;
                var button = preferences.Find("Top/" + name).GetComponent<Button>();
                button.name = $"Set Player Career Draft {mode}";
                button.onClick.AddListener(() => act(() => career.SetPracticeDraftMode(mode)));
                return button;
            }).ToArray();
            bansButton = preferences.Find("Mid/Ban/BtnBan").GetComponent<Button>();
            bansButton.name = "Edit Player Career Ban Priorities";
            bansButton.GetComponentInChildren<Text>(true).text = "设置禁用";
            bansButton.onClick.AddListener(() => OpenHeroPicker(-1));
            banSlots = Expand(preferences.Find("Mid/Ban/BanList/Item"), 6, horizontal: true);
            preferenceRows = Expand(preferences.Find("Mid/Pick/PickList/Item"), 5);
            pickButtons = new Button[preferenceRows.Length];
            for (int index = 0; index < pickButtons.Length; index++)
            {
                int slot = index;
                var button = preferenceRows[index].Find("PickBtn").GetComponent<Button>();
                button.name = $"Edit Player Career Pick Priorities {slot}";
                button.GetComponentInChildren<Text>(true).text = "设置选用";
                button.onClick.AddListener(() => OpenHeroPicker(career.TeamMembers()[slot]));
                pickButtons[index] = button;
            }
            AddButton("Proceed to Player Career Draft Tutorial", preferences, font, "下一步", new Vector2(.78f, .043f),
                new Vector2(.94f, .113f), () => act(() => career.EnterPracticeTutorial()));
            AddButton("Return from Player Career Draft Preferences", preferences, font, "主菜单", new Vector2(.65f, .043f),
                new Vector2(.76f, .113f), () => close());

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
                var button = AddButton($"Select Player Career Draft Hero {hero.id}", pool, font, hero.name,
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
            AddButton("Confirm Player Career Hero Priorities", heroPicker, font, "确定", new Vector2(.74f, .038f), new Vector2(.94f, .13f),
                () => act(() => targetMember == -1 ? career.SavePracticeBans(pendingHeroes) : career.SavePracticePicks(targetMember, pendingHeroes)));
            AddButton("Cancel Player Career Hero Priorities", heroPicker, font, "返回", new Vector2(.53f, .038f), new Vector2(.72f, .13f),
                () => heroPicker.gameObject.SetActive(false));

            tutorial = Rect("Original Player Career Practice Tutorial Entry", parent, Vector2.zero, Vector2.one);
            Surface(tutorial);
            Label("Player Career Draft Tutorial Title", tutorial, font, "训练赛赛前教学", 38,
                new Vector2(.08f, .78f), new Vector2(.92f, .88f), TextAnchor.MiddleLeft);
            tutorialPhase = Label("Player Career First Draft Phase", tutorial, font, "", 26,
                new Vector2(.08f, .58f), new Vector2(.92f, .73f), TextAnchor.MiddleLeft);
            Label("Player Career Draft Tutorial Dialogue", tutorial, font, rules.tutorial[0], 23,
                new Vector2(.08f, .49f), new Vector2(.92f, .58f), TextAnchor.MiddleLeft);
            Label("Player Career Practice Board Status", tutorial, font, "赛前进度已保存。棋盘对局与赛后结算待迁移。", 26,
                new Vector2(.08f, .35f), new Vector2(.92f, .49f), TextAnchor.MiddleLeft);
            AddButton("Return from Player Career Practice Tutorial", tutorial, font, "主菜单", new Vector2(.76f, .075f),
                new Vector2(.92f, .15f), () => close());
            Hide();
        }

        internal void Hide()
        {
            foreach (var panel in new[] { opponent, overview, preferences, tutorial })
                panel.gameObject.SetActive(false);
        }

        internal void Show(LegacyPlayerCareer currentCareer)
        {
            career = currentCareer;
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
                case "PracticeTutorial":
                    tutorialPhase.text = $"第1场  BO{rules.bestOf}   {career.TeamName}   vs   {rules.name}\n" +
                        $"禁用方式：{(career.EffectivePracticeDraftMode == DraftMode.Hand ? "手动" : "自动")}   首轮：蓝方禁用";
                    tutorial.gameObject.SetActive(true);
                    break;
            }
        }

        private void RefreshLineup()
        {
            swapPanel.gameObject.SetActive(false);
            TextAt(overview, "Middle/VS/Date").text = career.Date.ToString("yyyy/MM/dd");
            TextAt(overview, "Middle/Team1/Team/Text").text = career.TeamName;
            overview.Find("Middle/Team1/Team").GetComponent<Image>().sprite = Resources.Load<Sprite>("PlayerCareer/" + career.Logo);
            var lineup = career.TeamMembers();
            for (int i = 0; i < starters.Length; i++)
                RenderMember(starters[i], career.PracticeMember(lineup[i]), Name(lineup[i]));
            reserve.text = $"替补：{Name(lineup[^1])}";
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
            preferenceCopy.text = rules.preferenceNotes[(int)mode];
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
            pickerTitle.text = member == -1 ? "设置禁用优先级" : $"{Name(member)} 的选用优先级";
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
            pendingHeroes.Select(id => LegacyPlayerCareer.Training.heroes.Single(hero => hero.id == id).name));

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
            card.Find("Role").GetComponent<Image>().sprite = portraits[member.id];
            TextAt(card, "Name").text = name;
            TextAt(card, "Name").supportRichText = false;
            TextAt(card, "Level").text = $"Lv. {member.level}";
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
