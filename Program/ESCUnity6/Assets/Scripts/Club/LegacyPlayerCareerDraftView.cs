using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerDraftView
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] Sides = { "蓝方", "红方" };
        private static readonly string[] Duties = { "突袭敌方后排", "干扰", "前排", "后排", "辅助" };
        private readonly RectTransform board;
        private readonly Transform[,] bans = new Transform[2, 3], picks = new Transform[2, 5];
        private readonly Transform[] clubs;
        private readonly Dictionary<int, Sprite> heroArt;
        private readonly Dictionary<int, string> heroNames;
        private readonly Text phase, tip, tutorial, skipCaption, backCaption;
        private readonly Image tutorialPanel;
        private readonly Button skip, reviewBack, manualChoice;
        private readonly Button[] skillButtons = new Button[5];
        private readonly Font font;
        private LegacyPlayerCareerDraftHeroPicker manualPicker;
        private LegacyPlayerCareerResearchView playerSkillPicker;
        private RectTransform skillPicker;
        private readonly LegacyPlayerCareerDraftPlayback playback;
        private readonly Func<Func<bool>, bool> act;
        private LegacyPlayerCareer career;

        internal LegacyPlayerCareerDraftView(Transform parent, Font font, Func<Func<bool>, bool> act, Action close, Action returnToPreparation)
        {
            this.act = act;
            this.font = font;
            heroArt = LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id, hero => Resources.Load<Sprite>(hero.portrait));
            heroNames = LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id, hero => hero.name);
            board = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/draft_board"), parent, false).transform;
            board.name = "Original Player Career Draft Board";
            board.anchorMin = Vector2.zero;
            board.anchorMax = Vector2.one;
            board.offsetMin = board.offsetMax = Vector2.zero;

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
                    () => OpenSkillPicker(slot));
                Label("Draft Skill Action", skillButtons[slot].transform, font, "选择技巧", 18,
                    new Vector2(.72f, 0), Vector2.one);
            }
            Hide(board, "BanPanel/Controller", "Bottom/BtnCollocationView", "Bottom/BtnHeroView", "Bottom/BtnStart");
            manualChoice = Bind(board.Find("Bottom/BtnDetail"), "Open Player Career Manual Draft Heroes", OpenManualPicker);

            phase = Label("Player Career First Draft Phase", board, font, "", 24, new Vector2(.28f, .91f),
                new Vector2(.72f, .96f));
            tip = TextAt(board, "Tips");
            var tutorialSurface = Rect("Player Career Draft Tutorial", board, new Vector2(.38f, .28f),
                new Vector2(.62f, .69f));
            tutorialPanel = tutorialSurface.gameObject.AddComponent<Image>();
            tutorialPanel.color = new Color32(17, 25, 40, 249);
            tutorialPanel.raycastTarget = false;
            tutorial = Label("Player Career Draft Tutorial Dialogue", tutorialSurface, font, "", 22, new Vector2(.08f, .53f),
                new Vector2(.92f, .94f));
            tutorial.resizeTextForBestFit = true;
            tutorial.resizeTextMinSize = 16;
            tutorial.resizeTextMaxSize = 23;
            var originalSkip = board.Find("Bottom/BtnStep");
            skip = AddButton("Skip Player Career Draft Tutorial", board, font, "跳过",
                new Vector2(.76f, .035f), new Vector2(.94f, .088f), Skip);
            var buttonImage = skip.GetComponent<Image>();
            buttonImage.sprite = originalSkip.Find("Image").GetComponent<Image>().sprite;
            buttonImage.type = Image.Type.Sliced;
            skipCaption = skip.GetComponentInChildren<Text>(true);
            originalSkip.gameObject.SetActive(false);
            backCaption = AddButton("Return from Player Career Practice Tutorial", board, font, "主菜单", new Vector2(.11f, .035f),
                new Vector2(.24f, .088f), close.Invoke).GetComponentInChildren<Text>();
            reviewBack = AddButton("Return to Player Career Preparation", board, font, "返回",
                new Vector2(.76f, .035f), new Vector2(.94f, .088f), () => returnToPreparation());
            playback = board.gameObject.AddComponent<LegacyPlayerCareerDraftPlayback>();
            Hide();
        }

        internal void Hide()
        {
            manualPicker?.Hide();
            playerSkillPicker?.Hide();
            if (skillPicker != null)
                skillPicker.gameObject.SetActive(false);
            board.gameObject.SetActive(false);
        }

        internal void Show(LegacyPlayerCareer currentCareer, bool review = false)
        {
            career = currentCareer;
            manualPicker?.Hide();
            if (skillPicker != null)
                skillPicker.gameObject.SetActive(false);
            var source = LegacyPlayerCareerDraftRules.Original;
            bool complete = review;
            bool started = career.PracticeDraftStarted;
            var opponent = career.ActivePracticeOpponent;
            backCaption.text = career.IsEveningPractice ? "返回" : "主菜单";
            backCaption.GetComponentInParent<Button>(true).gameObject.SetActive(!career.IsQualifierMatch);
            phase.text = $"第1场  BO{opponent.bestOf}   {career.TeamName} vs {opponent.name}";
            tutorial.text = started || career.IsFollowUpMatch ? "" : string.Join("\n", source.tutorial.Take(2));
            tutorialPanel.gameObject.SetActive(!started && !career.IsFollowUpMatch);
            tutorial.rectTransform.anchorMin = new Vector2(.08f, .12f);
            tutorial.rectTransform.anchorMax = new Vector2(.92f, .88f);
            reviewBack.gameObject.SetActive(review);
            skipCaption.text = career.IsFollowUpMatch ? "开始禁选" : "跳过";
            skip.gameObject.SetActive(!complete && !started);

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
                    TextAt(row, "Role/Name").text = Name(id);
                    TextAt(row, "Role/Name").supportRichText = false;
                    int level = career.IsFollowUpMatch && id >= 0 ? career.SettledMemberLevel(id) : member.level;
                    TextAt(row, "Role/Level").text = $"Lv. {level}";
                    TextAt(row, "Role/Position/Text").text = Positions[slot];
                    row.Find("Hero/Empty").gameObject.SetActive(true);
                    Hide(row, "Hero/Hero", "Skill");
                }
                for (int slot = 0; slot < 3; slot++)
                {
                    var ban = bans[side, slot];
                    Hide(ban, "Hero", "suo");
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

            int turn = career.PracticeDraftTurn;
            var config = career.ActivePracticeOpponent;
            if (complete)
                tip.text = "禁选完成 · 职责分配";
            else if (turn < config.banSides.Length)
                tip.text = $"{Sides[config.banSides[turn]]}禁用英雄  {turn + 1}/{config.banSides.Length}";
            else
            {
                int position = config.pickOrder[turn - config.banSides.Length];
                tip.text = $"{Sides[position / 10]}{Positions[position % 10]}选择英雄  {turn - config.banSides.Length + 1}/{config.pickOrder.Length}";
            }

            bool waitingForPlayer = !complete && career.PracticeDraftNeedsInput;
            manualChoice.gameObject.SetActive(waitingForPlayer);
            if (waitingForPlayer)
            {
                var currentTurn = LegacyPlayerCareerDraftRules.Turn(config, turn);
                manualChoice.GetComponentInChildren<Text>(true).text = currentTurn.IsBan ? "禁用" : "选用";
            }
            for (int slot = 0; slot < skillButtons.Length; slot++)
                skillButtons[slot].gameObject.SetActive(review && CanSelectMatchSkill(slot));

            board.gameObject.SetActive(true);
            board.SetAsLastSibling();
            playback.Schedule(started && !complete && !waitingForPlayer ? AdvanceTurn : null);
        }

        private void OpenManualPicker()
        {
            if (!career.PracticeDraftNeedsInput)
                return;
            var turn = LegacyPlayerCareerDraftRules.Turn(career.ActivePracticeOpponent, career.PracticeDraftTurn);
            manualPicker ??= new LegacyPlayerCareerDraftHeroPicker(board, font, heroArt, hero =>
                act(() => career.TryLockPracticeHero(hero)));
            manualPicker.Show(career, turn.IsBan ? "禁用英雄" : $"为{Positions[turn.Slot]}选择英雄");
        }

        private bool CanSelectMatchSkill(int slot)
        {
            if (career.IsFollowUpMatch && career.TeamMembers()[slot] == 0)
                return career.CompatibleResearchSkills(career.PracticePick(0, slot).HeroId).Any();
            return career.PracticeDraftSkills(slot).Count > 0;
        }

        private void OpenSkillPicker(int slot)
        {
            if (career.IsFollowUpMatch && career.TeamMembers()[slot] == 0)
            {
                playerSkillPicker ??= new LegacyPlayerCareerResearchView(board, font, () => Show(career, review: true));
                playerSkillPicker.ShowSelect(career, career.PracticePick(0, slot).HeroId);
                return;
            }

            var skills = career.PracticeDraftSkills(slot);
            if (skills.Count == 0)
                return;
            if (skillPicker != null)
            {
                skillPicker.gameObject.SetActive(false);
                Object.Destroy(skillPicker.gameObject);
            }
            skillPicker = Rect("Original Player Career Draft Skills", board, new Vector2(.33f, .16f), new Vector2(.67f, .86f));
            var surface = skillPicker.gameObject.AddComponent<Image>();
            surface.color = new Color32(20, 30, 43, 255);
            Label("Draft Skill Heading", skillPicker, font, $"{Positions[slot]}技巧", 26,
                new Vector2(.07f, .88f), new Vector2(.93f, .97f));
            var window = Rect("Draft Skill Scroll", skillPicker, new Vector2(.08f, .17f), new Vector2(.92f, .86f));
            window.gameObject.AddComponent<RectMask2D>();
            var rows = Rect("Draft Skill Rows", window, new Vector2(0, 1), Vector2.one);
            rows.pivot = new Vector2(.5f, 1f);
            var layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandHeight = false;
            layout.spacing = 5;
            rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = window.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = window;
            scroll.content = rows;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            int selectedSkill = career.PracticePick(0, slot).Skill?.index ?? 0;
            foreach (var skill in skills)
            {
                int index = skill.index;
                var button = AddButton($"Choose Player Career Draft Skill {index}", rows, font,
                    $"Lv. {skill.level}    {skill.name}    {skill.effectName}", Vector2.zero, Vector2.one,
                    () => act(() => career.TryChoosePracticeDraftSkill(slot, index)));
                ((RectTransform)button.transform).sizeDelta = new Vector2(0, 49);
                button.interactable = index != selectedSkill;
            }
            AddButton("Close Player Career Draft Skills", skillPicker, font, "返回",
                new Vector2(.28f, .035f), new Vector2(.72f, .135f), () => skillPicker.gameObject.SetActive(false));
            skillPicker.SetAsLastSibling();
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
            if (career.PracticeDraftStarted)
                AdvanceTurn();
            else
                act(() => career.BeginPracticeDraft());
        }

        private void AdvanceTurn()
        {
            if (act(() => career.AdvancePracticeDraft()))
                return;
            skipCaption.text = "重试";
            skip.gameObject.SetActive(true);
        }

        private string Name(int id) => id == 0 ? career.PlayerNickname : career.PracticeMember(id).nickname;

        private void RenderClub(int side, string name, string logo)
        {
            var club = clubs[side];
            var label = club.GetComponentsInChildren<Text>(true).Single(text => text.name == "name");
            label.gameObject.SetActive(true);
            label.supportRichText = false;
            label.text = name;
            club.Find("logo").GetComponent<Image>().sprite = Resources.Load<Sprite>(logo);
        }

        private void RenderBan(Transform slot, int hero)
        {
            slot.Find("add").gameObject.SetActive(false);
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
            TextAt(row, "Hero/Hero/Level").text = mastery > 0 ? $"Lv. {mastery}" : "";
            var skill = career.PracticeMatchSkill(move.Side, move.Slot);
            if (skill == null)
                return;
            row.Find("Skill").gameObject.SetActive(true);
            TextAt(row, "Skill/Level").text = $"Lv. {skill.level}";
            TextAt(row, "Skill/Name").text = skill.name;
        }

        private static Text TextAt(Transform root, string path) => root.Find(path).GetComponent<Text>();

        private static void Hide(Transform root, params string[] paths)
        {
            foreach (string path in paths)
                root.Find(path).gameObject.SetActive(false);
        }
    }
}