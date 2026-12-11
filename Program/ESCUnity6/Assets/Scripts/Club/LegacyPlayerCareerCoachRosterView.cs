using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerCoachRosterView
    {
        [Serializable]
        private sealed class Team
        {
            public int id;
            public string name, portrait;
            public Member[] members;
        }

        [Serializable]
        private sealed class Member
        {
            public int id, position, level;
            public string name, nickname, description;
            public float[] ability;
            public float spirit, stressLimit;
            public LegacyPlayerCareerDraftRules.DraftSkill[] skills;
            public LegacyPlayerCareerDraftRules.Talent[] talents;
        }

        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] AbilityNames = { "对线", "团战", "补刀", "意识", "判断" };
        private readonly Team openingTeam;
        private Team team;
        private readonly GameObject root;
        private readonly Transform rolePanel, abilityPanel, heroPanel, talentPanel;
        private readonly Text name, nickname, club, position, level, experience, spirit, spiritLimit, stress, stressLimit;
        private readonly Text[] abilities;
        private readonly LegacyRosterAbilityPolygon radar;
        private readonly Button heroesButton, talentsButton;
        private readonly RectTransform heroTemplate, talentTemplate;
        private readonly List<RectTransform> heroRows = new(), talentRows = new();
        private readonly ScrollRect heroScroll, talentScroll;
        private readonly Action close;
        private int memberIndex;

        internal LegacyPlayerCareerCoachRosterView(Transform parent, Font font, Action close)
        {
            this.close = close;
            openingTeam = JsonUtility.FromJson<Team>(Resources.Load<TextAsset>("PlayerCareer/CoachScout/team_9902").text);
            root = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/CoachScout/roster", parent, "Original Player Career Coach Roster", font);
            if (root.GetComponent<CanvasGroup>() is { } canvas && canvas != null)
                canvas.alpha = 1f;
            var panel = root.transform;
            rolePanel = panel.Find("RolePanel");
            abilityPanel = panel.Find("AbilityPanel");
            heroPanel = panel.Find("HeroPanel");
            talentPanel = panel.Find("TelentPanel");
            nickname = Read(rolePanel, "NickName", "Player Career Coach Scout Nickname");
            name = Read(rolePanel, "Name");
            club = Read(rolePanel, "Club", "Player Career Coach Scout Club");
            position = Read(rolePanel, "PositionBg/Position", "Player Career Coach Scout Position");
            level = Read(rolePanel, "Level");
            experience = Read(rolePanel, "Exp");
            spirit = Read(abilityPanel, "SpiritLimit/SpiritLimit");
            spiritLimit = Read(abilityPanel, "SpiritLimit/SpiritLimit/SpiritCurrent");
            stress = Read(abilityPanel, "StressLimit/StressLimit");
            stressLimit = Read(abilityPanel, "StressLimit/StressLimit/StressCurrent");
            abilities = Enumerable.Range(1, 5).Select(index => Read(abilityPanel, $"Ability/txt_abilityName{index}")).ToArray();
            radar = abilityPanel.Find("Ability/abilityValue").gameObject.AddComponent<LegacyRosterAbilityPolygon>();
            radar.color = new Color32(95, 188, 183, 168);
            radar.raycastTarget = false;
            var silhouette = Resources.Load<Sprite>(openingTeam.portrait);
            rolePanel.Find("Role").GetComponent<Image>().sprite = silhouette;
            panel.Find("Bg/RoleBg").GetComponent<Image>().sprite = silhouette;
            Read(panel, "Bg/Title").text = "选手资料";
            Read(panel, "Bg/PlayerAbility").text = "比赛能力";
            Read(abilityPanel, "SpiritLimit").text = "当前精神 / 精神上限";
            Read(abilityPanel, "StressLimit").text = "当前压力 / 压力上限";
            Read(heroPanel, "HeroPoolText").text = "英雄池";
            Read(talentPanel, "TalentText").text = "比赛天赋";

            heroScroll = SetupPool(heroPanel, "HeroPool", "item", out heroTemplate);
            talentScroll = SetupPool(talentPanel, "TalentPool", "Item", out talentTemplate);
            var bar = panel.Find("BottomBar");
            Bind(bar, "BtnChangeMember/BtnL", "Previous Player Career Coach Scout Member", null, () => Change(-1));
            Bind(bar, "BtnChangeMember/BtnR", "Next Player Career Coach Scout Member", null, () => Change(1));
            Bind(bar, "BtnBack", "Close Player Career Coach Scout", "返回", Close);
            heroesButton = Bind(bar, "BtnHero", "Open Player Career Coach Scout Heroes", "英雄池", () => ShowTab(false));
            talentsButton = Bind(bar, "BtnTalent", "Open Player Career Coach Scout Talents", "比赛天赋", () => ShowTab(true));
            bar.Find("BtnChangeTeam").gameObject.SetActive(false);
            bar.Find("BtnChangeToHero").gameObject.SetActive(false);
            Hide();
        }

        internal bool IsOpen => root.activeInHierarchy;
        internal int CurrentMemberId => team.members[memberIndex].id;

        internal void Show(LegacyPlayerCareer.PracticeDefinition opponent = null)
        {
            team = opponent == null ? openingTeam : new Team
            {
                id = opponent.id,
                name = opponent.name,
                members = opponent.opponents.Select(member =>
                {
                    var role = LegacyPlayerCareer.CoachScoutRole(opponent.id, member.role);
                    return new Member
                    {
                        id = member.id, position = member.position, level = member.level, name = member.name,
                        nickname = member.nickname, ability = member.ability, spirit = member.spirit,
                        stressLimit = member.stressLimit, skills = role.skills, talents = role.talents
                    };
                }).ToArray()
            };
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            memberIndex = 0;
            ShowTab(false);
            FillMember();
        }

        internal void Hide() => root.SetActive(false);

        internal bool TryBack()
        {
            if (!IsOpen)
                return false;
            Close();
            return true;
        }

        private void Close()
        {
            Hide();
            close?.Invoke();
        }

        private void Change(int direction)
        {
            memberIndex = (memberIndex + direction + team.members.Length) % team.members.Length;
            FillMember();
        }

        private void ShowTab(bool talents)
        {
            heroPanel.gameObject.SetActive(!talents);
            talentPanel.gameObject.SetActive(talents);
            heroesButton.gameObject.SetActive(talents);
            talentsButton.gameObject.SetActive(!talents);
        }

        private void FillMember()
        {
            var player = team.members[memberIndex];
            nickname.text = player.nickname;
            name.text = player.name;
            club.text = team.name;
            position.text = Positions[player.position];
            level.text = player.level.ToString();
            experience.text = $"{LegacyPlayerCareer.ExperienceForLevel(player.level):0}EXP";
            var description = rolePanel.Find("DescBg");
            description.gameObject.SetActive(!string.IsNullOrWhiteSpace(player.description));
            Read(description, "Desc").text = player.description;
            spirit.text = $"{player.spirit:0.#}/";
            spiritLimit.text = $"{player.spirit:0.#}";
            stress.text = "0/";
            stressLimit.text = $"{player.stressLimit:0.#}";
            for (int stat = 0; stat < abilities.Length; stat++)
                abilities[stat].text = $"{AbilityNames[stat]}({(int)player.ability[stat]})";
            radar.Show(player.ability.Select(value => 10f * Mathf.Sqrt(value)).ToArray());
            FillHeroes(player);
            FillTalents(player);
        }

        private void FillHeroes(Member player)
        {
            Clear(heroRows);
            var eligible = LegacyPlayerCareerDraftRules.Original.champions.Select(champion =>
                    (Hero: champion.id, Skill: player.skills.Where(skill => skill.tag == champion.tag &&
                        (skill.hero == champion.id || skill.hero == 0 && champion.characters.Contains(skill.character)))
                        .OrderByDescending(skill => skill.level).FirstOrDefault()))
                .Where(entry => entry.Skill != null).OrderByDescending(entry => entry.Skill.level);

            foreach (var (hero, skill) in eligible)
            {
                var row = AddRow(heroTemplate, heroRows, 123);
                row.name = $"Player Career Coach Scout Hero {hero}";
                row.GetComponent<Button>().interactable = false;
                var champion = LegacyPlayerCareer.Training.heroes.Single(entry => entry.id == hero);
                Read(row, "HeroIcon/Name").text = champion.name;
                Read(row, "HeroIcon/TextLevel").text = skill.level.ToString();
                Icon(row, "HeroIcon/Icon", champion.portrait);
                Icon(row, "Skill/Icon", champion.portrait);
                Read(row, "Skill/Name").text = string.IsNullOrEmpty(skill.effectName) ? skill.name : $"{skill.name}·{skill.effectName}";
                Read(row, "Skill/Level").text = $"{skill.level} ★";
                row.Find("HeroIcon/CharacterIcon").gameObject.SetActive(false);
                row.Find("HeroIcon/select").gameObject.SetActive(false);
                row.Find("Skill/Hint").gameObject.SetActive(false);
                row.Find("Skill/Effect").gameObject.SetActive(false);
                var attack = Array.Find(LegacyPlayerCareer.ResearchRules.attacks, item => item.id == skill.id);
                Icon(row, "Skill/Type", attack?.icon);
            }
            FinishPool(heroScroll, heroRows.Count, 123);
        }

        private void FillTalents(Member player)
        {
            Clear(talentRows);
            foreach (var talent in player.talents)
            {
                var row = AddRow(talentTemplate, talentRows, 121);
                row.name = $"Player Career Coach Scout Talent {talent.id}";
                Read(row, "Name").text = talent.name;
                Read(row, "Desc").text = "";
                if (!string.IsNullOrEmpty(talent.icon))
                    Icon(row, "Icon", talent.icon);
            }
            FinishPool(talentScroll, talentRows.Count, 121);
        }

        private static ScrollRect SetupPool(Transform panel, string name, string rowName, out RectTransform template)
        {
            var scroll = panel.Find("Scroll").GetComponent<ScrollRect>();
            scroll.viewport = (RectTransform)scroll.transform.Find("Viewport");
            scroll.content = (RectTransform)scroll.viewport.Find(name);
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
            if (scroll.viewport.GetComponent<Mask>() == null)
                scroll.viewport.gameObject.AddComponent<RectMask2D>();
            template = (RectTransform)scroll.content.Find(rowName);
            template.gameObject.SetActive(false);
            return scroll;
        }

        private static RectTransform AddRow(RectTransform template, List<RectTransform> rows, float spacing)
        {
            var row = Object.Instantiate(template, template.parent, false);
            row.anchoredPosition = template.anchoredPosition + rows.Count * spacing * Vector2.down;
            row.gameObject.SetActive(true);
            rows.Add(row);
            return row;
        }

        private static void FinishPool(ScrollRect scroll, int count, float spacing)
        {
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(scroll.viewport.rect.height, count * spacing));
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.verticalNormalizedPosition = 1;
        }

        private static void Clear(List<RectTransform> rows)
        {
            foreach (var row in rows)
            {
                row.gameObject.SetActive(false);
                Object.Destroy(row.gameObject);
            }
            rows.Clear();
        }

        private static Button Bind(Transform panel, string path, string name, string label, Action action)
        {
            var button = LegacyOpeningCareerMenu.Bind(panel, path, name, action.Invoke);
            button.gameObject.SetActive(true);
            if (label != null)
                button.GetComponentInChildren<Text>(true).text = label;
            return button;
        }

        private static Text Read(Transform root, string path, string name = null)
        {
            var label = root.Find(path).GetComponent<Text>();
            label.raycastTarget = false;
            if (name != null)
                label.name = name;
            return label;
        }

        private static void Icon(Transform root, string path, string sprite)
        {
            var icon = root.Find(path).GetComponent<Image>();
            icon.sprite = string.IsNullOrEmpty(sprite) ? null : Resources.Load<Sprite>(sprite);
            icon.enabled = icon.sprite != null;
            icon.preserveAspect = true;
        }
    }
}
