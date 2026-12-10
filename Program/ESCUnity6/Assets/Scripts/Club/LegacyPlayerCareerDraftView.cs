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
        private readonly Dictionary<int, Sprite> players, heroArt;
        private readonly Dictionary<int, string> heroNames;
        private readonly Text phase, tip, tutorial, duty, skipCaption;
        private readonly Image tutorialPanel;
        private readonly Button skip;
        private readonly LegacyPlayerCareerDraftPlayback playback;
        private readonly Func<Func<bool>, bool> act;
        private LegacyPlayerCareer career;

        internal LegacyPlayerCareerDraftView(Transform parent, Font font, Func<Func<bool>, bool> act, Action close)
        {
            this.act = act;
            var practice = LegacyPlayerCareer.Practice;
            players = practice.squad.Concat(practice.opponents).ToDictionary(p => p.id, p => Resources.Load<Sprite>(p.portrait));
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
            Hide(board, "BanPanel/Controller", "Bottom/BtnCollocationView", "Bottom/BtnHeroView", "Bottom/BtnDetail", "Bottom/BtnStart");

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
            duty = Label("Player Career Practice Duty Assignments", tutorialSurface, font, "", 22, new Vector2(.08f, .08f),
                new Vector2(.92f, .53f));

            var originalSkip = board.Find("Bottom/BtnStep");
            skip = AddButton("Skip Player Career Draft Tutorial", board, font, "跳过",
                new Vector2(.76f, .035f), new Vector2(.94f, .088f), Skip);
            var buttonImage = skip.GetComponent<Image>();
            buttonImage.sprite = originalSkip.Find("Image").GetComponent<Image>().sprite;
            buttonImage.type = Image.Type.Sliced;
            skipCaption = skip.GetComponentInChildren<Text>(true);
            originalSkip.gameObject.SetActive(false);
            AddButton("Return from Player Career Practice Tutorial", board, font, "主菜单", new Vector2(.11f, .035f),
                new Vector2(.24f, .088f), () => close());
            playback = board.gameObject.AddComponent<LegacyPlayerCareerDraftPlayback>();
            Hide();
        }

        internal void Hide() => board.gameObject.SetActive(false);

        internal void Show(LegacyPlayerCareer currentCareer)
        {
            career = currentCareer;
            var source = LegacyPlayerCareerDraftRules.Original;
            bool complete = career.Node.action == "PracticeDuty";
            bool started = career.PracticeDraftStarted;
            phase.text = $"第1场  BO{LegacyPlayerCareer.Practice.bestOf}   {career.TeamName} vs {LegacyPlayerCareer.Practice.name}";
            tutorial.text = complete ? string.Join("\n", source.tutorial.Skip(2).Take(2)) :
                started ? "" : string.Join("\n", source.tutorial.Take(2));
            tutorialPanel.gameObject.SetActive(complete || !started);
            tutorial.rectTransform.anchorMin = new Vector2(.08f, complete ? .53f : .12f);
            tutorial.rectTransform.anchorMax = new Vector2(.92f, complete ? .94f : .88f);
            duty.gameObject.SetActive(complete);
            if (complete)
                duty.text = string.Join("\n", career.TeamMembers().Take(5).Select((id, slot) => $"{Name(id)}    {Duties[source.slotDuties[slot]]}"));
            skipCaption.text = "跳过";
            skip.gameObject.SetActive(!complete && !started);

            RenderClub(0, career.TeamName, "PlayerCareer/" + career.Logo);
            RenderClub(1, LegacyPlayerCareer.Practice.name, LegacyPlayerCareer.Practice.logo);
            for (int side = 0; side < 2; side++)
            {
                var lineup = side == 0 ? career.TeamMembers() : LegacyPlayerCareer.Practice.opponents.Select(member => member.id).ToArray();
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = lineup[slot];
                    var member = career.PracticeMember(id);
                    var row = picks[side, slot];
                    row.Find("Role/Icon").GetComponent<Image>().sprite = players[member.id];
                    TextAt(row, "Role/Name").text = Name(id);
                    TextAt(row, "Role/Name").supportRichText = false;
                    TextAt(row, "Role/Level").text = $"Lv. {member.level}";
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
            var config = LegacyPlayerCareer.Practice;
            if (complete)
                tip.text = "禁选完成 · 职责分配";
            else if (turn < config.banSides.Length)
                tip.text = $"{Sides[config.banSides[turn]]}禁用英雄  {turn + 1}/{config.banSides.Length}";
            else
            {
                int position = config.pickOrder[turn - config.banSides.Length];
                tip.text = $"{Sides[position / 10]}{Positions[position % 10]}选择英雄  {turn - config.banSides.Length + 1}/{config.pickOrder.Length}";
            }

            board.gameObject.SetActive(true);
            playback.Schedule(started && !complete ? AdvanceTurn : null);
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
            TextAt(row, "Hero/Hero/Level").text = move.Skill == null ? "" : $"Lv. {move.Skill.level}";
            if (move.Skill == null)
                return;
            row.Find("Skill").gameObject.SetActive(true);
            TextAt(row, "Skill/Level").text = $"Lv. {move.Skill.level}";
            TextAt(row, "Skill/Name").text = move.Skill.name;
        }

        private static Text TextAt(Transform root, string path) => root.Find(path).GetComponent<Text>();

        private static void Hide(Transform root, params string[] paths)
        {
            foreach (string path in paths)
                root.Find(path).gameObject.SetActive(false);
        }
    }
}