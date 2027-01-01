using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static ESportsClub.Club.LegacyTitleGameSettings;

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
            public string name, nickname, description, portrait;
            public float[] ability;
            public float spirit, stressLimit;
            public LegacyPlayerCareerDraftRules.DraftSkill[] skills;
            public LegacyPlayerCareerDraftRules.Talent[] talents;
        }

        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] AbilityNames = { "对线", "团战", "补刀", "意识", "判断" };
        private static readonly string[] EnglishAbilities = { "Laning", "Teamfights", "Last hits", "Awareness", "Judgment" };
        private readonly Action refreshCaptions;
        private readonly Team openingTeam;
        private Team team;
        private Team lineupHome, lineupAway;
        private Button switchLineup;
        private LegacyPlayerCareer home, career;
        private LegacyPlayerCareerMemberHeroes memberHeroes;
        private LegacyCareerTalentWindow skillHint;
        private RectTransform hoveredSkill;
        private readonly Button food;
        private Action<int> openFood;
        private readonly GameObject root;
        private readonly Transform rolePanel, abilityPanel, heroPanel, talentPanel;
        private readonly Text name, nickname, club, position, level, experience, spirit, spiritLimit, stress, stressLimit;
        private readonly Text[] abilities;
        private RectTransform abilityHint;
        private readonly Text nextLevel;
        private readonly Image portrait, portraitBackground;
        private readonly Sprite silhouette;
        private readonly LegacyRosterAbilityPolygon radar;
        private readonly Button heroesButton, talentsButton, backButton, previousMember, nextMember;
        private readonly RectTransform heroTemplate, talentTemplate;
        private readonly List<RectTransform> heroRows = new(), talentRows = new();
        private readonly ScrollRect heroScroll, talentScroll;
        private readonly Action close;
        private int memberIndex;
        private GameObject teamPanel;
        private GameObject statusPanel;
        private Button statusDetail, statusBack;
        private bool fromStatus;
        private ScrollRect teamScroll;
        private Button detail, listBack;
        private readonly List<Button> cards = new();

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
            foreach (var value in new[] { nickname, name, club })
                FitIdentity(value);
            position = Read(rolePanel, "PositionBg/Position", "Player Career Coach Scout Position");
            FitRow(position, 22);
            level = Read(rolePanel, "Level");
            experience = Read(rolePanel, "Exp");
            spirit = Read(abilityPanel, "SpiritLimit/SpiritLimit");
            spiritLimit = Read(abilityPanel, "SpiritLimit/SpiritLimit/SpiritCurrent");
            stress = Read(abilityPanel, "StressLimit/StressLimit");
            stressLimit = Read(abilityPanel, "StressLimit/StressLimit/StressCurrent");
            // The current values fit their preferred width. On a 1:1 canvas Unity can round
            // that width down and wrap the slash below the visible line.
            foreach (var value in new[] { spirit, stress })
            {
                value.horizontalOverflow = HorizontalWrapMode.Overflow;
                value.verticalOverflow = VerticalWrapMode.Overflow;
            }
            abilities = Enumerable.Range(1, 5).Select(index => Read(abilityPanel, $"Ability/txt_abilityName{index}")).ToArray();
            radar = abilityPanel.Find("Ability/abilityValue").gameObject.AddComponent<LegacyRosterAbilityPolygon>();
            radar.color = new Color32(95, 188, 183, 168);
            radar.raycastTarget = false;
            silhouette = Resources.Load<Sprite>(openingTeam.portrait);
            portrait = rolePanel.Find("Role").GetComponent<Image>();
            portraitBackground = panel.Find("Bg/RoleBg").GetComponent<Image>();
            nextLevel = Read(panel, "Bg/LevelText (1)");
            nextLevel.resizeTextForBestFit = true;
            nextLevel.resizeTextMinSize = 12;
            nextLevel.resizeTextMaxSize = 22;
            Read(panel, "Bg/Title").text = "选手资料";
            var abilityTitle = Read(panel, "Bg/PlayerAbility");
            abilityTitle.text = "比赛能力";
            FitRow(abilityTitle, 26);
            Read(abilityPanel, "SpiritLimit").text = "当前精神 / 精神上限";
            Read(abilityPanel, "StressLimit").text = "当前压力 / 压力上限";
            Read(heroPanel, "HeroPoolText").text = "英雄池";
            FitRow(Read(heroPanel, "HeroPoolText"), 26);
            FitRow(Read(talentPanel, "TalentText"), 26);
            Read(talentPanel, "TalentText").text = "比赛天赋";

            heroScroll = SetupPool(heroPanel, "HeroPool", "item", out heroTemplate);
            talentScroll = SetupPool(talentPanel, "TalentPool", "Item", out talentTemplate);
            var bar = panel.Find("BottomBar");
            previousMember = Bind(bar, "BtnChangeMember/BtnL", "Previous Player Career Coach Scout Member", null, () => Change(-1));
            nextMember = Bind(bar, "BtnChangeMember/BtnR", "Next Player Career Coach Scout Member", null, () => Change(1));
            backButton = Bind(bar, "BtnBack", "Close Player Career Coach Scout", "返回", Close);
            heroesButton = Bind(bar, "BtnHero", "Open Player Career Coach Scout Heroes", "英雄池", () => ShowTab(false));
            talentsButton = Bind(bar, "BtnTalent", "Open Player Career Coach Scout Talents", "比赛天赋", () => ShowTab(true));
            bar.Find("BtnChangeTeam").gameObject.SetActive(false);
            bar.Find("BtnChangeToHero").gameObject.SetActive(false);
            var scene = Resources.Load<GameObject>("PlayerCareer/FreeTime/scene_actions");
            food = UnityEngine.Object.Instantiate(scene.transform.Find("Item").GetComponent<Button>(), panel, false);
            food.name = "Open Career Member Bag";
            var foodRect = (RectTransform)food.transform;
            foodRect.anchorMin = foodRect.anchorMax = new Vector2(1, 1);
            foodRect.pivot = new Vector2(.5f, .5f);
            foodRect.anchoredPosition = new Vector2(-220, -65);
            var foodIcon = food.transform.Find("Image").GetComponent<Image>();
            foodIcon.sprite = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").First(icon => icon.name == "icon_kuaican");
            foodIcon.preserveAspect = true;
            foodIcon.rectTransform.sizeDelta = new Vector2(36, 36);
            foodIcon.rectTransform.anchoredPosition = new Vector2(-75, 0);
            var foodLabel = Read(food.transform, "Text");
            foodLabel.font = font;
            FitRow(foodLabel, 23);
            food.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                openFood?.Invoke(CurrentMemberId);
            });
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root);
            Hide();
        }

        private bool Listing => teamPanel != null && teamPanel.activeInHierarchy;
        private bool ShowingStatus => statusPanel != null && statusPanel.activeInHierarchy;
        internal bool IsOpen => root.activeInHierarchy || Listing || ShowingStatus || memberHeroes?.IsOpen == true;
        internal bool InTeamMenu => home != null && (Listing || ShowingStatus);
        internal int CurrentMemberId => team.members[memberIndex].id;

        internal void ShowRival(LegacyPlayerCareer state, LegacyPlayerCareer.PracticeDefinition opponent, int slot = 0)
        {
            career = state;
            Show(opponent, slot);
        }

        internal void Show(LegacyPlayerCareer.PracticeDefinition opponent = null, int slot = 0)
        {
            Hide();
            home = null;
            food.gameObject.SetActive(false);
            refreshCaptions();
            team = opponent == null ? openingTeam : RivalTeam(opponent);
            OpenRoster(slot);
        }

        internal void ShowTeam(LegacyPlayerCareer state, Action<int> showBag, bool startOnStatus)
        {
            Hide();
            fromStatus = startOnStatus;
            openFood = showBag;
            home = career = state;
            refreshCaptions();
            food.gameObject.SetActive(state.CanOpenFoodBag);
            food.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("使用食品", "Use food");
            team = HomeTeam(state);
            if (fromStatus) ShowStatus();
            else ShowList();
        }

        private Team RivalTeam(LegacyPlayerCareer.PracticeDefinition opponent) => new Team
        {
            id = opponent.id,
            name = opponent.name,
            members = opponent.opponents.Select(member =>
            {
                var role = LegacyPlayerCareer.CoachScoutRole(opponent.id, member.role);
                var limits = career.RivalLimits(member);
                return new Member
                {
                    id = member.id, position = member.position, level = member.level, name = member.name,
                    nickname = member.nickname, portrait = member.portrait, ability = member.ability, spirit = limits.Spirit,
                    stressLimit = limits.Stress, skills = role.skills, talents = role.talents
                };
            }).ToArray()
        };

        private static Team HomeTeam(LegacyPlayerCareer state) => new Team
        {
            name = state.TeamName,
            members = state.TeamMembers().Select(id =>
            {
                var member = state.PracticeMember(id);
                return new Member
                {
                    id = id, position = id == 0 ? state.PlayerRole.position : member.position,
                    name = id == 0 ? state.PlayerName : state.ActorName(id),
                    nickname = id == 0 ? state.PlayerNickname : member.nickname, portrait = member.portrait,
                    level = state.SettledMemberLevel(id), ability = state.TeamMemberAttributes(id).Ability,
                    skills = state.TeamMemberSkills(id), talents = state.ChessOwnedTalents(id, false)
                };
            }).ToArray()
        };

        internal void ShowLineup(LegacyPlayerCareer state, bool away, int slot)
        {
            Hide();
            career = state;
            lineupHome = HomeTeam(state);
            lineupAway = RivalTeam(state.ActivePracticeOpponent);
            home = away ? null : state;
            team = away ? lineupAway : lineupHome;
            food.gameObject.SetActive(false);
            refreshCaptions();
            switchLineup ??= Bind(root.transform.Find("BottomBar"), "BtnChangeTeam",
                "Switch Player Career Lineup Team", null, SwitchLineup);
            switchLineup.gameObject.SetActive(true);
            switchLineup.GetComponentInChildren<Text>(true).text = Localize("切换队伍", "Switch team");
            OpenRoster(slot);
        }

        private void SwitchLineup()
        {
            if (lineupHome == null || !root.activeInHierarchy)
                return;
            home = team == lineupHome ? null : career;
            team = home == null ? lineupAway : lineupHome;
            memberIndex = 0;
            FillMember();
        }

        private void ShowStatus()
        {
            memberIndex = Array.FindIndex(team.members, member => member.id == 0);
            if (statusPanel == null)
            {
                statusPanel = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/status_panel",
                    root.transform.parent, "Career Player Status", nickname.font);
                var bar = statusPanel.transform.Find("BottomBar");
                statusDetail = Bind(bar, "BtnDetail", "Open Career Status Details", null, OpenSelf);
                statusBack = CreateBack(bar, "Close Career Status");
                LegacyPlayerCareerPanelEntrance.Attach(statusPanel);
                foreach (var label in statusPanel.GetComponentsInChildren<Text>(true))
                {
                    if (label.GetComponent<ContentSizeFitter>() != null) continue;
                    label.resizeTextMaxSize = Mathf.Max(16, label.fontSize);
                    label.resizeTextMinSize = 12;
                    label.resizeTextForBestFit = true;
                }
            }
            statusPanel.SetActive(true);
            statusPanel.transform.SetAsLastSibling();
            RefreshBottom(statusBack);
            statusDetail.GetComponentInChildren<Text>(true).text = Localize("查看详情", "View details");
            statusBack.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
            PopulateStatus(statusPanel.transform.Find("StatusPanel"), home, Portrait(team.members[memberIndex]));
        }

        internal static void PopulateStatus(Transform panel, LegacyPlayerCareer home, Sprite portrait)
        {
            void Set(string path, string value) => Read(panel, path).text = value;
            var growth = home.LadderMemberProgress(0);
            int remaining = Mathf.CeilToInt(LegacyPlayerCareer.ExperienceForLevel(growth.Level) - growth.Experience);
            Set("Level", $"Lv.{growth.Level}");
            Read(panel, "Level").verticalOverflow = VerticalWrapMode.Overflow;
            Set("Level/Exp", Localize("下一级 ", "Next level ") + Mathf.Max(0, remaining) + " EXP");
            panel.Find("Role").GetComponent<Image>().sprite =
                panel.Find("Bg/RoleBg").GetComponent<Image>().sprite = portrait;
            var limits = home.TeamMemberAttributes(0);
            var current = home.FoodRecipientStats(0);
            void Meter(string key, string title, float value, float max)
            {
                string path = key + "Limit";
                Set(path, title);
                path += "/" + path;
                Set(path, $"{value:0.#}/");
                Set(path + "/" + key + "Current", $"{max:0.#}");
            }
            Meter("Spirit", Localize("精神 / 上限", "Spirit / Max"), current.Spirit, limits.SpiritLimit);
            Meter("Stress", Localize("压力 / 上限", "Stress / Max"), current.Stress, limits.StressLimit);
            Meter("Stamina", Localize("行动力 / 上限", "Stamina / Max"), home.Stamina, LegacyPlayerCareer.Original.startingStamina);
            Set("Bg/SocietyAbility", Localize("社会属性 · 本级可用进度", "Traits · Available points this level"));
            string[] keys = { "De", "Zhi", "Ti", "Mei", "Lao" };
            for (int i = 0; i < keys.Length; i++)
            {
                var stat = home.StatusTrait(i);
                var badge = panel.Find("Bg/" + keys[i]);
                var row = panel.Find("Ability" + keys[i]);
                var name = Read(badge, "Text");
                var count = Read(row, "ProgressText");
                var track = (RectTransform)row.Find("ProgressBar");
                name.text = stat.Name;
                count.text = $"{stat.Available}/{stat.Span}";
                // UICareerStatusPanel places a single character in each hexagon in both
                // original languages. Give full English names a line above the same track.
                // Use absolute positions so reopening either status panel cannot accumulate offsets.
                name.alignment = English ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                name.rectTransform.anchoredPosition = English ? new Vector2(265, 24) : new Vector2(69.3f, 0);
                name.rectTransform.sizeDelta = English ? new Vector2(240, 36) : new Vector2(64, 64);
                count.alignment = English ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                count.fontSize = count.resizeTextMaxSize = English ? 22 : 18;
                count.rectTransform.anchoredPosition = English ? new Vector2(142.5f, 54) : new Vector2(8.3f, 29.2f);
                count.rectTransform.sizeDelta = English ? new Vector2(110, 32) : new Vector2(379.88f, 30);
                ((RectTransform)badge.Find("Image (6)")).anchoredPosition = new Vector2(305.9f, English ? 3.5f : 19.4f);
                track.anchoredPosition = new Vector2(197.5f, English ? 36.7f : 46.7f);
                var fill = (RectTransform)track.Find("Progress");
                fill.sizeDelta = new Vector2(381.9f * stat.Available / stat.Span, fill.sizeDelta.y);
                // UICareerNavStatusAbility uses one marker per unlocked level over a fixed track.
                foreach (var layer in new[] { row.Find("Back"), row.Find("Front") })
                {
                    ((RectTransform)layer).anchoredPosition = new Vector2(15.4f, English ? -9.4f : .6f);
                    while (layer.childCount < 3)
                        Object.Instantiate(layer.GetChild(0), layer, false);
                    for (int j = 0; j < layer.childCount; j++)
                        layer.GetChild(j).gameObject.SetActive(layer.name == "Back" || j < stat.Level);
                }
            }
            Set("SNS/Level", home.CareerSocialLevel.ToString());
            Set("SNS/Title", home.CareerSocialTitle);
            // Align both labels inside the angled lower edge of the original SNS background.
            // Both the schedule and the status page can reuse this panel after a language change.
            void SocialRow(string labelPath, string label, string valuePath, string value)
            {
                var caption = Read(panel, "SNS/Bg/" + labelPath);
                var amount = Read(panel, "SNS/" + valuePath);
                caption.text = label;
                amount.text = value;
                caption.alignment = TextAnchor.MiddleRight;
                caption.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 164);
                caption.rectTransform.anchoredPosition = new Vector2(-106, caption.rectTransform.anchoredPosition.y);
                amount.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 236);
                amount.rectTransform.anchoredPosition = new Vector2(120, amount.rectTransform.anchoredPosition.y);
            }
            SocialRow("Text", Localize("粉丝", "Fans"), "CurrentFans", home.CareerFans.ToString());
            int salaryBonus = (home.CareerSocialLevel - 1) * 100;
            SocialRow("Text (1)", Localize("工资加成", "Salary bonus"), "CurrentEffect",
                salaryBonus > 0 ? $"+{salaryBonus}G" : Localize("无", "None"));
            Set("SNS/Bg/TextNextLevel", Localize("下一级", "Next level"));
            Set("SNS/NextLevel", home.CareerSocialNextLevel == 0 ? "—" :
                home.CareerSocialNextLevel + Localize(" 粉丝", " fans"));
            bool upcoming = home.TryNextFreeTimeMatch(out var date, out var opponent);
            Set("Bg/NextMatch", upcoming ? Localize("下一场比赛", "Next match") : Localize("暂无比赛", "No upcoming match"));
            var match = panel.Find("NextMatchDetail");
            match.gameObject.SetActive(upcoming);
            if (!upcoming) return;
            Icon(match, "Club1", "PlayerCareer/" + home.Logo);
            Icon(match, "Club2", opponent.logo);
            Read(match, "Club1/name1").text = home.TeamName;
            Read(match, "Club2/name2").text = opponent.name;
            // UICareerNavStatus shows the opposing team's title here, not the name of the event.
            var title = Read(match, "title");
            title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 520);
            title.text = string.IsNullOrWhiteSpace(opponent.title) ? "" :
                Localize("对手头衔 · ", "Opponent · ") + LegacyPlayerCareerView.CompetitionTitle(opponent.title);
            Read(match, "NextMatchDate").text = date.ToString(Localize("M月d日", "MMM d"), System.Globalization.CultureInfo.InvariantCulture);
            int days = (date - home.Date).Days;
            Read(match, "NextMatchTime").text = Localize($"{days} 天后", days == 1 ? "1 day left" : $"{days} days left");
        }

        private void OpenSelf()
        {
            statusPanel.SetActive(false);
            OpenRoster(memberIndex);
        }

        private Button CreateBack(Transform bar, string buttonName)
        {
            var footer = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/scene_bottom", bar.parent,
                "Career Navigation Footer", nickname.font);
            var button = footer.transform.Find("Content/BtnBack").GetComponent<Button>();
            button.name = buttonName;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); Close(); });
            return button;
        }

        private void RefreshBottom(Button back)
        {
            var footer = back.transform.parent;
            Read(footer, "Money").text = home.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            string time = home.IsNoonFreeTime ? Localize("午间", "Noon") : Localize("晚上", "Evening");
            Read(footer, "Date").text = LegacyTitleGameSettings.FormatDate(home.Date) + "    " + time;
        }

        private void ShowList()
        {
            root.SetActive(false);
            if (teamPanel == null)
            {
                teamPanel = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/CoachScout/team_panel",
                    root.transform.parent, "Career Home Team List", nickname.font);
                teamScroll = teamPanel.GetComponentInChildren<ScrollRect>(true);
                teamScroll.viewport.anchorMax = Vector2.one;
                var bar = teamPanel.transform.Find("BottomBar");
                detail = Bind(bar, "BtnDetail", "Open Career Team Details", null, OpenSelected);
                listBack = CreateBack(bar, "Close Career Team List");
                LegacyPlayerCareerPanelEntrance.Attach(teamPanel);
            }
            teamPanel.SetActive(true);
            teamPanel.transform.SetAsLastSibling();
            RefreshBottom(listBack);
            detail.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("查看详情", "View details");
            listBack.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("返回", "Back");
            var template = teamScroll.content.Find("Item");
            for (int i = 0; i < team.members.Length; i++)
            {
                var player = team.members[i];
                if (i == cards.Count)
                {
                    int index = i;
                    var card = Object.Instantiate(template, teamScroll.content, false).GetComponent<Button>();
                    card.targetGraphic = card.GetComponent<Image>();
                    card.onClick.AddListener(() =>
                    {
                        LegacyTitleSettingsView.PlayClick();
                        if (memberIndex == index)
                            OpenSelected();
                        else
                            SelectCard(index);
                    });
                    card.gameObject.AddComponent<RectMask2D>();
                    FitIdentity(Read(card.transform, "NickName"));
                    FitIdentity(Read(card.transform, "Name"));
                    cards.Add(card);
                }
                var row = cards[i].transform;
                row.name = "Career Team Card " + player.id;
                row.gameObject.SetActive(true);
                row.Find("Role").GetComponent<Image>().sprite = Portrait(player);
                Read(row, "NickName").text = player.nickname;
                Read(row, "Name").text = player.name;
                var cardLevel = Read(row, "Level");
                cardLevel.text = "Lv." + player.level;
                cardLevel.color = new Color32(255, 207, 57, 255);
                Read(row, "PositionBg/Position").text = LegacyMobaEnglish.LaneNames(Positions)[player.position];
                foreach (var label in row.GetComponentsInChildren<Text>(true))
                {
                    label.resizeTextMaxSize = label.fontSize;
                    label.resizeTextMinSize = 12;
                    label.resizeTextForBestFit = true;
                }
            }
            for (int i = team.members.Length; i < cards.Count; i++)
                cards[i].gameObject.SetActive(false);
            SelectCard(0);
        }

        private void SelectCard(int index)
        {
            memberIndex = index;
            for (int i = 0; i < team.members.Length; i++)
            {
                var row = cards[i].transform;
                row.Find("Select").gameObject.SetActive(i == index);
                row.Find("Image (4)").GetComponent<Image>().color = i == index
                    ? new Color(.146f, .662f, .647f, .302f) : Color.clear;
            }
            teamScroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)teamScroll.transform);
            float overflow = teamScroll.content.rect.width - teamScroll.viewport.rect.width;
            if (overflow > 0)
            {
                var card = (RectTransform)cards[index].transform;
                float left = card.anchoredPosition.x + card.rect.xMin;
                float offset = Mathf.Clamp(teamScroll.horizontalNormalizedPosition * overflow,
                    left + card.rect.width - teamScroll.viewport.rect.width, left);
                teamScroll.horizontalNormalizedPosition = Mathf.Clamp01(offset / overflow);
            }
        }

        private void OpenSelected()
        {
            teamPanel.SetActive(false);
            OpenRoster(memberIndex);
        }

        private void OpenRoster(int index)
        {
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            memberIndex = Mathf.Max(0, index);
            ShowTab(false);
            FillMember();
        }

        internal void Hide()
        {
            ClearSkillHint();
            lineupHome = lineupAway = null;
            if (switchLineup != null)
                switchLineup.gameObject.SetActive(false);
            memberHeroes?.Hide();
            if (statusPanel != null)
                statusPanel.SetActive(false);
            root.SetActive(false);
            if (teamPanel != null)
                teamPanel.SetActive(false);
        }

        internal void UpdateShortcuts()
        {
            if (memberHeroes?.IsOpen == true)
            {
                memberHeroes.UpdateShortcuts();
                return;
            }
            if (!IsOpen)
                return;
            if (Input.GetKeyDown(KeyCode.LeftArrow))
                Shortcut(KeyCode.LeftArrow);
            else if (Input.GetKeyDown(KeyCode.RightArrow))
                Shortcut(KeyCode.RightArrow);
            else if (Input.GetKeyDown(KeyCode.Space))
                Shortcut(KeyCode.Space);
            else if (lineupHome != null && Input.GetKeyDown(KeyCode.Q))
                Shortcut(KeyCode.Q);
        }

        internal void Shortcut(KeyCode key)
        {
            if (!IsOpen || memberHeroes?.IsOpen == true)
                return;
            if (ShowingStatus)
            {
                if (key == KeyCode.Space) OpenSelf();
                return;
            }
            switch (key)
            {
                case KeyCode.Q: SwitchLineup(); break;
                case KeyCode.UpArrow when Listing:
                case KeyCode.LeftArrow: Change(-1); break;
                case KeyCode.DownArrow when Listing:
                case KeyCode.RightArrow: Change(1); break;
                case KeyCode.Space:
                    if (Listing) OpenSelected();
                    else ShowTab(heroPanel.gameObject.activeSelf);
                    break;
            }
        }

        internal bool TryBack()
        {
            if (memberHeroes?.IsOpen == true)
            {
                memberHeroes.Back();
                return true;
            }
            if (!IsOpen)
                return false;
            Close();
            return true;
        }

        private void Close()
        {
            ClearSkillHint();
            if (home != null && lineupHome == null && root.activeSelf)
            {
                root.SetActive(false);
                if (fromStatus)
                {
                    ShowStatus();
                    return;
                }
                teamPanel.SetActive(true);
                SelectCard(memberIndex);
                return;
            }
            Hide();
            close?.Invoke();
        }

        private void Change(int direction)
        {
            memberIndex = (memberIndex + direction + team.members.Length) % team.members.Length;
            if (Listing) SelectCard(memberIndex);
            else FillMember();
        }

        private void ShowTab(bool talents)
        {
            ClearSkillHint();
            heroPanel.gameObject.SetActive(!talents);
            talentPanel.gameObject.SetActive(talents);
            heroesButton.gameObject.SetActive(talents);
            talentsButton.gameObject.SetActive(!talents);
        }

        private Sprite Portrait(Member player)
        {
            var art = home == null ? silhouette : Resources.Load<Sprite>(player.id == 0
                ? "PlayerCareer/Qualifier/Artwork/UI_0000_主角" : $"PlayerCareer/Qualifier/actor_{player.id}");
            return art != null ? art : silhouette;
        }

        private void FillMember()
        {
            var player = team.members[memberIndex];
            portrait.sprite = portraitBackground.sprite = Portrait(player);
            nextLevel.text = LegacyTitleGameSettings.Localize("下一级", "Next level");
            nickname.text = player.nickname;
            name.text = player.name;
            club.text = team.name;
            position.text = LegacyMobaEnglish.LaneNames(Positions)[player.position];
            Read(previousMember.transform.parent, "Text (1)").text = Localize("切换选手", "Switch player");
            level.text = player.level.ToString();
            experience.text = $"{LegacyPlayerCareer.ExperienceForLevel(player.level):0}EXP";
            var description = rolePanel.Find("DescBg");
            description.gameObject.SetActive(!string.IsNullOrWhiteSpace(player.description));
            Read(description, "Desc").text = player.description;
            spirit.text = $"{player.spirit:0.#}/";
            spiritLimit.text = $"{player.spirit:0.#}";
            stress.text = "0/";
            stressLimit.text = $"{player.stressLimit:0.#}";
            RefreshCondition();
            FillAbilities(player.ability);
            BindAbilityHints();
            FillHeroes(player);
            FillTalents(player.talents);
        }

        // UICareerTeamMember attaches UIHintCustom to the five radar labels and both
        // condition headers. Bind here so the separate in-battle sheet keeps its own input.
        private void BindAbilityHints()
        {
            if (abilityHint != null)
                return;
            abilityHint = LegacyOpeningTrainingHint.Create(root.transform, nickname.font, "Career Roster Ability Hint");
            void Hint(Text label, string chinese, string english, bool above = false)
            {
                label.raycastTarget = true;
                label.gameObject.AddComponent<LegacyOpeningTrainingHint>()
                    .BindText(abilityHint, null, null, () => Localize(chinese, english), preferAbove: above);
            }

            Hint(abilities[0], "影响一对一和小规模战斗的表现。", "Affects performance in duels and small skirmishes.");
            Hint(abilities[1], "影响大规模团战的表现。", "Affects performance in large teamfights.");
            Hint(abilities[2], "影响选手在线上赚取金币的能力。", "Affects how much gold the player earns in lane.");
            Hint(abilities[3], "影响遭遇敌方突袭时安全撤退的概率。", "Affects the chance of escaping an enemy gank.");
            Hint(abilities[4], "影响战斗中的行动速度。", "Affects how quickly the player acts in combat.");
            Hint(Read(abilityPanel, "SpiritLimit"), "选手在比赛中消耗精神来使用天赋。", "Players spend spirit to use talents in combat.", above: true);
            Hint(Read(abilityPanel, "StressLimit"), "压力会影响选手在比赛中的表现。", "Stress affects the player's performance in matches.", above: true);
        }

        private void FillAbilities(IReadOnlyList<float> values)
        {
            var labels = English ? EnglishAbilities : AbilityNames;
            for (int stat = 0; stat < abilities.Length; stat++)
                abilities[stat].text = $"{labels[stat]}({(int)values[stat]})";
            radar.Show(values.Select(value => 10f * Mathf.Sqrt(value)).ToArray());
        }

        internal void RefreshCondition()
        {
            if (home == null || !root.activeInHierarchy)
                return;
            int id = CurrentMemberId;
            var limits = home.TeamMemberAttributes(id);
            var current = home.FoodRecipientStats(id);
            var growth = home.LadderMemberProgress(id);
            float remaining = LegacyPlayerCareer.ExperienceForLevel(growth.Level) - growth.Experience;
            experience.text = $"{Mathf.Max(0, Mathf.CeilToInt(remaining))}EXP";
            spirit.text = $"{current.Spirit:0.#}/";
            spiritLimit.text = $"{limits.SpiritLimit:0.#}";
            stress.text = $"{current.Stress:0.#}/";
            stressLimit.text = $"{limits.StressLimit:0.#}";
        }

        private void OpenMemberHero(int id)
        {
            ClearSkillHint();
            var member = team.members[memberIndex];
            memberHeroes ??= new LegacyPlayerCareerMemberHeroes(root.transform.parent, nickname.font, () =>
            {
                // Management can forget a skill, so returning must rebuild the list and any equipped skill.
                if (home != null)
                    team.members[memberIndex].skills = home.TeamMemberSkills(CurrentMemberId);
                OpenRoster(memberIndex);
            });
            var head = string.IsNullOrEmpty(member.portrait) ? null : Resources.Load<Sprite>(member.portrait);
            root.SetActive(false);
            memberHeroes.Show(career, id, head != null ? head : Portrait(member), member.skills, home != null && lineupHome == null && member.id == 0);
        }

        private void FillHeroes(Member player)
        {
            ClearSkillHint();
            // UICareerTeamMember uses the first skill after the original star sort, including ties.
            // Supply only this member's visible skills, never a fallback role's full skill set.
            var pool = LegacyPlayerCareerDraftRules.PreviewPool(null,
                player.skills ?? Array.Empty<LegacyPlayerCareerDraftRules.DraftSkill>());
            var eligible = LegacyPlayerCareerDraftRules.Original.champions.Select(champion =>
                    (Hero: champion.id, Skill: pool[champion.id]))
                .Where(entry => entry.Skill != null).OrderByDescending(entry => entry.Skill.level);

            FillHeroRows(eligible);
        }

        private void ClearSkillHint()
        {
            hoveredSkill = null;
            skillHint?.Root.gameObject.SetActive(false);
            abilityHint?.gameObject.SetActive(false);
        }

        private void BindSkillHint(RectTransform target, LegacyPlayerCareerDraftRules.DraftSkill skill)
        {
            // Restore the prefab's transparent skill region. Clicks and wheel events still bubble to the row and pool.
            target.GetComponent<Image>().raycastTarget = true;
            var hover = target.gameObject.AddComponent<LegacyCareerTalentHint>();
            hover.Preview = () =>
            {
                if (skillHint == null)
                {
                    skillHint = new LegacyCareerTalentWindow(root.transform, nickname.font, "Career Roster Skill Tooltip");
                    var window = skillHint.Root;
                    window.anchorMin = window.anchorMax = new Vector2(.5f, .5f);
                    window.anchoredPosition = new Vector2(-96, 40);
                    window.sizeDelta = new Vector2(580, 410);
                    window.Find("ContentDesc/Desc").GetComponent<Text>().supportRichText = true;
                    foreach (var graphic in window.GetComponentsInChildren<Graphic>(true))
                        graphic.raycastTarget = false;
                }
                hoveredSkill = target;
                skillHint.Root.SetAsLastSibling();
                LegacyPlayerCareerResearchView.ShowSkillHint(skillHint, skill);
            };
            hover.Dismiss = () =>
            {
                if (hoveredSkill == target)
                    ClearSkillHint();
            };
        }

        private void FillHeroRows(IEnumerable<(int Hero, LegacyPlayerCareerDraftRules.DraftSkill Skill)> eligible,
            float spacing = 139)
        {
            Clear(heroRows);
            foreach (var (hero, skill) in eligible)
            {
                var row = AddRow(heroTemplate, heroRows, spacing);
                row.name = $"Player Career Coach Scout Hero {hero}";
                var button = row.GetComponent<Button>();
                // The battle sheet binds its own combat-only skill hints to these rows.
                button.interactable = career != null;
                if (career != null)
                {
                    foreach (var graphic in row.GetComponentsInChildren<Graphic>(true))
                        graphic.raycastTarget = false;
                    var hit = row.GetComponent<Image>() ?? row.gameObject.AddComponent<Image>();
                    hit.color = Color.clear;
                    hit.raycastTarget = true;
                    button.targetGraphic = hit;
                    button.onClick.AddListener(() =>
                    {
                        LegacyTitleSettingsView.PlayClick();
                        OpenMemberHero(hero);
                    });
                }
                var champion = LegacyPlayerCareer.Training.heroes.Single(entry => entry.id == hero);
                // The 2017 prefab leaves the copy inactive and uses a runtime background.
                var card = row.Find("HeroIcon/Bg").GetComponent<Image>();
                if (career != null)
                {
                    Color tier = LegacyOpeningMobaPickSelector.MasteryColor(skill.level);
                    card.color = new Color(tier.r, tier.g, tier.b, .9f);
                }
                else
                    card.color = new Color(.14f, .17f, .23f, .9f);
                FitRow(Read(row, "HeroIcon/Name"), 22, 166, 30, 207, 52);
                FitRow(Read(row, "Skill/Name"), 19, 159, 59, 5, 9);
                FitRow(Read(row, "Skill/Level"), 17, 145, 27, 5, -34);
                Read(row, "HeroIcon/Name").text = champion.DisplayName;
                LegacyPlayerCareerPreparationView.ShowMasteryLabel(Read(row, "HeroIcon/TextLevel"), skill.level);
                Icon(row, "HeroIcon/Icon", champion.portrait);
                Icon(row, "Skill/Icon", champion.portrait);
                Read(row, "Skill/Name").text = string.IsNullOrEmpty(skill.DisplayEffect) ? skill.DisplayName : $"{skill.DisplayName}·{skill.DisplayEffect}";
                Read(row, "Skill/Level").text = $"{skill.level} ★";
                row.Find("HeroIcon/CharacterIcon").gameObject.SetActive(false);
                row.Find("HeroIcon/select").gameObject.SetActive(false);
                var target = (RectTransform)row.Find("Skill/Hint");
                target.gameObject.SetActive(career != null);
                if (career != null)
                    BindSkillHint(target, skill);
                row.Find("Skill/Effect").gameObject.SetActive(false);
                var attack = Array.Find(LegacyPlayerCareer.ResearchRules.attacks, item => item.id == skill.id);
                Icon(row, "Skill/Type", attack?.icon);
            }
            FinishPool(heroScroll, heroRows.Count, spacing);
        }

        private void FillTalents(IEnumerable<LegacyPlayerCareerDraftRules.Talent> talents, bool battle = false)
        {
            Clear(talentRows);
            foreach (var talent in talents)
            {
                var row = AddRow(talentTemplate, talentRows, 121);
                row.name = $"Player Career Coach Scout Talent {talent.id}";
                var title = Read(row, "Name");
                title.text = talent.DisplayName;
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 14;
                title.resizeTextMaxSize = 24;
                var description = Read(row, "Desc");
                string requirement = talent.characters == null ? "" : LegacyPlayerCareer.TalentRequirement(talent);
                int id = battle ? talent.id : LegacyPlayerCareerDraftRules.ReleasedTalentId(talent.id);
                int? cost = ESportsClub.Simulation.LegacyCareerChessBoard.TalentCost((uint)id);
                string spirit = cost.HasValue ? Localize($"消耗 {cost} 精神", $"Cost {cost} spirit") :
                    battle ? Localize("本局无法使用", "Unavailable in this encounter") : "";
                description.text = string.Join(" · ", new[] { spirit, requirement }.Where(value => value.Length > 0));
                description.gameObject.SetActive(description.text.Length > 0);
                description.resizeTextForBestFit = true;
                description.resizeTextMinSize = 12;
                description.resizeTextMaxSize = 20;
                if (description.gameObject.activeSelf)
                {
                    title.rectTransform.anchoredPosition = new Vector2(30, 21);
                    title.rectTransform.sizeDelta = new Vector2(450, 40);
                    description.rectTransform.anchoredPosition = new Vector2(30, -21);
                    description.rectTransform.sizeDelta = new Vector2(450, 42);
                    description.alignment = title.alignment;
                }
                if (!string.IsNullOrEmpty(talent.icon))
                    Icon(row, "Icon", talent.icon);
            }
            FinishPool(talentScroll, talentRows.Count, 121);
        }

        // UICareerTeamMember uses the encounter order on each side, not the full coach roster.
        internal sealed class Battle
        {
            private readonly LegacyPlayerCareerCoachRosterView sheet;
            private readonly RectTransform root;
            private readonly Transform arrows;
            private readonly Button switchTeam, champion, aim;
            private readonly LegacyCareerTalentWindow hint;
            private readonly Action<int> back, showHero;
            private readonly Action<int, uint> target;
            private readonly Action<int[], int> inspectHero;
            private readonly Action<int, int> openMemberHeroes;
            private Button selectedHero;
            private Color heroNameColor;
            private LegacyPlayerCareer career;
            private LegacyCareerChessFrame frame;
            private LegacyCareerChessBoard board;
            private LegacyPlayerCareerDraftRules.Talent[] talents;
            private bool ladder;
            private int index;
            private uint preview;
            private (int Side, LegacyCareerChessParticipant Participant)[] members;
            private LegacyCareerChessParticipant Player => members[index].Participant;
            internal bool Open => sheet.IsOpen;

            internal Battle(Transform parent, Font font, Action<int> back, Action<int> showHero, Action<int, uint> target,
                Action<int[], int> inspectHero, Action<int, int> openMemberHeroes)
            {
                this.inspectHero = inspectHero;
                this.openMemberHeroes = openMemberHeroes;
                this.back = back;
                this.showHero = showHero;
                this.target = target;
                sheet = new LegacyPlayerCareerCoachRosterView(parent, font, null);
                root = (RectTransform)sheet.root.transform;
                root.name = "Chess Player Profile";
                sheet.food.gameObject.SetActive(false);
                sheet.rolePanel.Find("DescBg").gameObject.SetActive(false);
                var bar = root.Find("BottomBar");
                arrows = bar.Find("BtnChangeMember");
                foreach (var text in root.GetComponentsInChildren<Text>(true))
                {
                    text.supportRichText = false;
                    if (text.GetComponent<ContentSizeFitter>() == null)
                        LegacyPlayerCareerHeroCatalogView.Fit(text);
                }
                Wire(sheet.previousMember.transform, "Previous Chess Player", KeyCode.LeftArrow);
                Wire(sheet.nextMember.transform, "Next Chess Player", KeyCode.RightArrow);
                // The imported arrows overlap. Keep both hit areas clear of the ordinal.
                ((RectTransform)sheet.nextMember.transform).anchoredPosition = new Vector2(-46, 0);
                arrows.GetComponentInChildren<Text>(true).rectTransform.offsetMin = new Vector2(113, -40);
                switchTeam = Wire(bar.Find("BtnChangeTeam"), "Switch Chess Player Team", KeyCode.Q);
                champion = Wire(bar.Find("BtnChangeToHero"), "Show Chess Player Hero", KeyCode.T);
                Wire(sheet.talentsButton.transform, "Show Chess Player Talents", KeyCode.Space);
                Wire(sheet.heroesButton.transform, "Show Chess Player Heroes", KeyCode.Space);
                Wire(sheet.backButton.transform, "Close Chess Player Profile", KeyCode.Escape);
                LegacyPlayerCareerHeroCatalogView.EnableScroll(sheet.heroScroll);
                LegacyPlayerCareerHeroCatalogView.EnableScroll(sheet.talentScroll);
                // The original single-line item needs room for both the cost and the class requirement.
                sheet.talentTemplate.sizeDelta = new Vector2(sheet.talentTemplate.sizeDelta.x, 110);
                sheet.talentTemplate.anchoredPosition = new Vector2(sheet.talentTemplate.anchoredPosition.x, -55);
                hint = new LegacyCareerTalentWindow(root, font, "Chess Player Skill Hint");
                hint.Root.anchorMin = new Vector2(.035f, .21f);
                hint.Root.anchorMax = new Vector2(.31f, .63f);
                aim = LegacyOpeningBusinessView.AddButton("Aim Chess Player Talent", root, font, "",
                    new Vector2(.035f, .135f), new Vector2(.31f, .203f), Aim);
                LegacyCareerTalentWindow.FrameButtons(aim);
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                    button.navigation = new Navigation { mode = Navigation.Mode.None };

                Button Wire(Transform node, string name, KeyCode key)
                {
                    var button = node.GetComponent<Button>();
                    button.onClick = new Button.ButtonClickedEvent();
                    node.name = name;
                    node.gameObject.SetActive(true);
                    button.interactable = true;
                    node.GetComponent<Image>().raycastTarget = true;
                    button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); Shortcut(key); });
                    return button;
                }
            }

            internal void Show(LegacyPlayerCareer state, LegacyCareerChessFrame paused, LegacyCareerChessBoard battle,
                int selected, bool isLadder)
            {
                career = state;
                frame = paused;
                board = battle;
                ladder = isLadder;
                members = frame.Pieces.Select(p => (p.Side, p.Participant)).ToArray();
                OpenAt(selected);
            }

            // Before the player commits to the fight, reading the assembled lineup cannot
            // create a board, advance the random stream or consume the option to withdraw.
            internal void ShowEncounter(LegacyPlayerCareer state, LegacyCareerChessEventInput input, int selected)
            {
                career = state;
                frame = null;
                board = null;
                ladder = false;
                members = input.Blue.Select(p => (0, p)).Concat(input.Red.Select(p => (1, p))).ToArray();
                OpenAt(selected);
            }

            private void OpenAt(int selected)
            {
                sheet.refreshCaptions();
                root.SetAsLastSibling();
                root.gameObject.SetActive(true);
                Resize();
                switchTeam.GetComponentInChildren<Text>(true).text = Localize("切换队伍", "Switch team");
                champion.GetComponentInChildren<Text>(true).text = Localize("当前英雄", "Current hero");
                sheet.nextLevel.text = Localize("下一级", "Next level");
                sheet.ShowTab(false);
                Select(selected);
            }

            internal void Resize()
            {
                var size = ((RectTransform)root.parent).rect.size;
                root.localScale = Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f);
            }

            internal void Hide()
            {
                sheet.Hide();
                career = null;
                frame = null;
                board = null;
                talents = null;
                members = null;
            }

            internal void UpdateShortcuts()
            {
                Resize();
                foreach (var key in ProfileKeys)
                    if (Input.GetKeyDown(key))
                    {
                        Shortcut(key);
                        break;
                    }
            }

            private static readonly KeyCode[] ProfileKeys =
                { KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Q, KeyCode.T, KeyCode.Space };

            internal bool Shortcut(KeyCode key)
            {
                if (!Open)
                    return false;
                switch (key)
                {
                    case KeyCode.Escape:
                        Hide();
                        back(index);
                        break;
                    case KeyCode.T:
                        Hide();
                        showHero(index);
                        break;
                    case KeyCode.Space:
                        sheet.ShowTab(!sheet.talentPanel.gameObject.activeSelf);
                        ResetPreview();
                        break;
                    case KeyCode.Q:
                        for (int i = 0; i < members.Length; i++)
                            if (members[i].Side != members[index].Side)
                            {
                                Select(i);
                                break;
                            }
                        break;
                    case KeyCode.LeftArrow:
                    case KeyCode.RightArrow:
                        int step = key == KeyCode.LeftArrow ? -1 : 1;
                        int next = index;
                        do
                            next = (next + members.Length + step) % members.Length;
                        while (members[next].Side != members[index].Side);
                        if (next != index)
                            Select(next);
                        break;
                }
                return true;
            }

            private void Select(int selected)
            {
                index = selected;
                var player = Player;
                var profile = frame == null
                    ? new LegacyPlayerCareer.ChessMemberProfile(career, player, player.Spirit, player.Stress, false)
                    : career.ChessProfile(frame, board.Outcome, index, ladder);
                int count = members.Count(other => other.Side == members[index].Side);
                int number = members.Take(index).Count(other => other.Side == members[index].Side) + 1;
                arrows.gameObject.SetActive(count > 1);
                arrows.GetComponentInChildren<Text>(true).text = Localize($"选手 {number}/{count}", $"Player {number}/{count}");
                switchTeam.gameObject.SetActive(count < members.Length);
                sheet.name.text = profile.Name;
                sheet.nickname.text = profile.Nickname;
                sheet.club.text = profile.Club;
                sheet.position.text = LegacyMobaEnglish.LaneNames(Positions)[player.Position];
                sheet.level.text = profile.Level.ToString();
                sheet.experience.text = profile.RemainingExperience is int xp ? $"{xp} EXP" : "?";
                sheet.spirit.text = $"{profile.Spirit:0.#}/";
                sheet.spiritLimit.text = $"{player.SpiritLimit:0.#}";
                sheet.stress.text = $"{profile.Stress:0.#}/";
                sheet.stressLimit.text = $"{player.StressLimit:0.#}";
                sheet.FillAbilities(profile.Abilities);
                sheet.portrait.sprite = sheet.portraitBackground.sprite = player.MemberId < 0 ? sheet.silhouette :
                    Resources.Load<Sprite>(player.MemberId == 0 ? "PlayerCareer/Qualifier/Artwork/UI_0000_主角" :
                        $"PlayerCareer/Qualifier/actor_{player.MemberId}") ?? sheet.silhouette;

                var pool = career.ChessHeroPool(player.MemberId, ladder);
                selectedHero = null;
                Read(sheet.heroPanel, "HeroPoolText").text = pool.Length == 0 ? Localize("暂无英雄", "No heroes") :
                    ladder ? PoolHint :
                    Localize("英雄池 · 最高星级技巧", "Hero pool · Top skills by star rating");
                sheet.FillHeroRows(pool.Select(entry => (entry.Hero, entry.Skills[0])), sheet.heroTemplate.rect.height);
                for (int i = 0; i < pool.Length; i++)
                {
                    var entry = pool[i];
                    var row = sheet.heroRows[i];
                    row.Find("HeroIcon/select").gameObject.SetActive(entry.Hero == player.HeroId);
                    var button = row.GetComponent<Button>();
                    button.onClick = new Button.ButtonClickedEvent();
                    button.interactable = ladder;
                    if (!ladder)
                        continue;
                    LegacyCareerChessView.PoolPortrait(row, () =>
                    {
                        sheet.heroScroll.StopMovement();
                        openMemberHeroes(index, entry.Hero);
                    }, () => inspectHero(pool.Select(item => item.Hero).ToArray(), entry.Hero));
                    button.onClick.AddListener(() =>
                    {
                        if (!Open || !sheet.heroPanel.gameObject.activeSelf)
                            return;
                        LegacyTitleSettingsView.PlayClick();
                        if (selectedHero == button)
                        {
                            sheet.heroScroll.StopMovement();
                            inspectHero(pool.Select(item => item.Hero).ToArray(), entry.Hero);
                            return;
                        }
                        ClearHeroSelection();
                        selectedHero = button;
                        var label = Read(row, "HeroIcon/Name");
                        heroNameColor = label.color;
                        label.color = new Color32(255, 219, 135, 255);
                        Read(sheet.heroPanel, "HeroPoolText").text =
                            Localize("再点所选英雄查看资料", "Click the same hero for details");
                        hint.Root.gameObject.SetActive(true);
                        hint.ShowSkillEffect(Read(row, "HeroIcon/Name").text, string.Join("\n", entry.Skills.Select(skill =>
                            $"{skill.level} ★ {skill.DisplayName}" + (string.IsNullOrEmpty(skill.DisplayEffect) ? "" : " · " + skill.DisplayEffect))));
                    });
                }
                talents = career.ChessOwnedTalents(player.MemberId, ladder);
                Read(sheet.talentPanel, "TalentText").text = talents.Length == 0 ? Localize("暂无比赛天赋", "No match talents") :
                    Localize("比赛天赋 · 选择查看效果", "Match talents · Select to view effects");
                sheet.FillTalents(talents, battle: true);
                for (int i = 0; i < talents.Length; i++)
                {
                    var talent = talents[i];
                    var row = sheet.talentRows[i];
                    row.name = $"Chess Player Talent {talent.id}";
                    if (talent.id == player.TalentId)
                    {
                        var title = Read(row, "Name");
                        title.text += Localize(" · 已装备", " · Equipped");
                        title.color = new Color32(255, 219, 135, 255);
                    }
                    row.Find("Bg").GetComponent<Image>().raycastTarget = true;
                    row.gameObject.AddComponent<LegacyCareerTalentHint>().Preview = () => Preview(talent);
                    var button = row.GetComponent<Button>() ?? row.gameObject.AddComponent<Button>();
                    button.targetGraphic = row.Find("Bg").GetComponent<Image>();
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                    button.onClick = new Button.ButtonClickedEvent();
                    button.onClick.AddListener(() => Preview(talent));
                }
                ResetPreview();
            }

            private static string PoolHint => Localize("点头像看英雄池 · 点技巧预览", "Portrait for pool · Skill for preview");

            private void ClearHeroSelection()
            {
                if (selectedHero == null)
                    return;
                Read(selectedHero.transform, "HeroIcon/Name").color = heroNameColor;
                Read(sheet.heroPanel, "HeroPoolText").text = PoolHint;
                selectedHero = null;
            }

            private void ResetPreview()
            {
                ClearHeroSelection();
                preview = 0;
                aim.gameObject.SetActive(false);
                hint.Root.gameObject.SetActive(false);
                if (!sheet.talentPanel.gameObject.activeSelf)
                    return;
                var first = talents.FirstOrDefault(talent => talent.id == Player.TalentId) ?? talents.FirstOrDefault();
                if (first != null)
                    Preview(first);
            }

            private void Preview(LegacyPlayerCareerDraftRules.Talent talent)
            {
                if (!Open || !sheet.talentPanel.gameObject.activeSelf)
                    return;
                preview = (uint)talent.id;
                hint.Root.gameObject.SetActive(true);
                hint.ShowSkillEffect(talent.DisplayName, LegacyCareerChessView.PlayerTalentText(board, index, Player, talent));
                aim.gameObject.SetActive(board != null && index == frame.ActiveIndex && Player.IsManual &&
                    !board.IsComplete && preview == board.ActiveTalentId);
                if (!aim.gameObject.activeSelf)
                    return;
                bool enough = frame.Pieces[index].Spirit >= board.ActiveTalentCost;
                aim.interactable = enough && board.GetLegalTalentTargets().Count > 0;
                aim.GetComponentInChildren<Text>().text = !enough ? Localize("精神不足", "Not enough spirit") :
                    aim.interactable ? Localize("返回战棋选择目标", "Resume and select target") : Localize("暂无可选目标", "No valid targets");
            }

            private void Aim()
            {
                if (Open && aim.isActiveAndEnabled && aim.IsInteractable())
                    target(index, preview);
            }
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
            scroll.StopMovement();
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

        private static void FitIdentity(Text label)
        {
            label.supportRichText = false;
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = 12;
            label.resizeTextForBestFit = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.lineSpacing = .92f;
        }

        private static void FitRow(Text label, int maxSize)
        {
            label.gameObject.SetActive(true);
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = maxSize;
            label.resizeTextForBestFit = true;
        }

        private static void FitRow(Text label, int maxSize, float width, float height, float x, float y)
        {
            FitRow(label, maxSize);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.rectTransform.anchoredPosition = new Vector2(x, y);
            label.alignment = TextAnchor.MiddleCenter;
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
