using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Research = ESportsClub.Club.LegacyOpeningFpsResearch;
using Form = ESportsClub.Club.LegacyOpeningResearchForm;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFpsResearchView
    {
        private RectTransform original, overview;
        private Transform info, inventory, skillList, projectTemplate;
        private Text title, notice;
        private Button compare, overviewButton, knowledgeButton, skillsButton, clearButton, newMap, newSkill;
        private ScrollRect portraitList, mapList, techniqueList, abilityList, timeline;
        private Dropdown mapFilter;
        private Font regular;
        private LegacyOpeningTrainingSidebar sidebar;
        private bool viewingSkills;
        internal bool IsOpen => root.gameObject.activeInHierarchy;
        private Research Model => league.FpsResearch;
        private readonly int[] mapIds = LegacyFpsBattlefield.AvailableMaps.Select(map => map.MapId).ToArray();
        private readonly Dictionary<int, Sprite> planImages = new();
        private Dictionary<string, Sprite> symbols;
        private static readonly string[] Techniques =
        {
            "icon_desert", "icon_ak", "icon_m4", "icom_awp", "icon_crossfire", "icon_camp", "icon_peek", "icon_push", "icon_utility"
        };

        private void BuildOverview(Font font, Action exit, Action<Member, bool, bool> contract, Action<int> emotion)
        {
            regular = font;
            original = Rect("Original FPS Research", root, Vector2.zero, Vector2.one);
            overview = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/fps_research_home", original,
                "FPS Research Overview", font).transform;
            var shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                overview, "Research Window", font).transform;
            shell.SetAsFirstSibling();
            shell.anchoredPosition = Vector2.zero;
            shell.gameObject.SetActive(true);
            shell.Find("Time").gameObject.SetActive(false);
            shell.Find("TabsBg").gameObject.SetActive(false);
            title = shell.Find("Title/Text").GetComponent<Text>();
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Leave FPS Research", () => exit());
            sidebar = new LegacyOpeningTrainingSidebar(original, contract, emotion, () =>
            {
                ShowOverview();
                changed();
            });
            compare = AddButton("Compare FPS Projects", overview, font, "", new Vector2(.69f, .948f),
                new Vector2(.879f, .991f), () => InspectProject(null));
            overviewButton = AddButton("Return to FPS Overview", center, font, "", new Vector2(.46f, .947f),
                new Vector2(.728f, .99f), ShowOverview);
            notice = Label("FPS Inventory Detail", overview, font, "", 18, new Vector2(.24f, .945f),
                new Vector2(.68f, .99f), TextAnchor.MiddleLeft);

            info = overview.Find("Skill/Info");
            var detail = overview.Find("Skill/Detail");
            portraitList = detail.Find("PanelPlayer/MemberScroll").GetComponent<ScrollRect>();
            inventory = detail.Find("PanelKnowlegde");
            skillList = detail.Find("PanelSkill");
            mapList = inventory.Find("Maps/HeroScroll").GetComponent<ScrollRect>();
            techniqueList = inventory.Find("Knowlegde/SkillScroll").GetComponent<ScrollRect>();
            abilityList = skillList.Find("Skill/SKillScroll").GetComponent<ScrollRect>();
            mapFilter = skillList.Find("Skill/Dropdown_Map").GetComponent<Dropdown>();
            mapFilter.onValueChanged.AddListener(_ => ShowLearned());
            knowledgeButton = Wire(detail.Find("ButtonKnowlegde"), "View FPS Knowledge", () => SelectInventory(false));
            skillsButton = Wire(detail.Find("ButtonSkill"), "View FPS Skills", () => SelectInventory(true));
            clearButton = Wire(detail.Find("ButtonForget"), "Forget FPS Materials", OpenRemoval);

            timeline = overview.Find("Skill/Develop/Scroll View").GetComponent<ScrollRect>();
            projectTemplate = timeline.content.Find("Item");
            resultCard = LegacyOpeningResearchForm.ProjectCard(projectTemplate, this.details.transform.parent, "FPS Project Summary");
            newMap = Wire(projectTemplate.Find("Empty/UnderstandingAdd"), "Open FPS Map Application", () => OpenApplication(false));
            newSkill = Wire(projectTemplate.Find("Empty/SkillAdd"), "Open FPS Skill Application", () => OpenApplication(true));
            symbols = Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
            foreach (int map in mapIds)
                planImages[map] = Resources.Load<Sprite>("UI/fps_" + LegacyFpsBattlefield.GetMapDefinition(map).Name.ToLowerInvariant());
        }

        private static void SetCaption(Button b, string cn, string en) => SetValue(b.GetComponentInChildren<Text>(true), Localize(cn, en));

        private void ShowDetail()
        {
            original.gameObject.SetActive(false);
            center.gameObject.SetActive(true);
            root.GetComponent<Image>().color = Color.clear;
            LegacyOpeningModalBackdrop.Show(center, .68f);
            SetCaption(overviewButton, "研发总览", "Research overview");
            FitCenter(center);
            Refresh();
        }

        private void InspectProject(Research.Project project)
        {
            if (project != null)
                memberIndex = Array.FindIndex(league.AllPlayerMembers.ToArray(), candidate => candidate.Id == project.memberId);
            memberPage = Math.Max(0, memberIndex / members.Length);
            focusedProject = project?.id;
            SelectReward(project);
            coachIndex = learnedIndex = 0;
            confirmingForget = false;
            ShowDetail();
        }

        private void ShowOverview() => ShowOverviewFor(null);

        private void ShowOverviewFor(int? focus)
        {
            center.gameObject.SetActive(false);
            root.GetComponent<Image>().color = Color.clear;
            original.gameObject.SetActive(true);
            overview.gameObject.SetActive(true);
            mapApplication?.View.gameObject.SetActive(false);
            skillApplication?.View.gameObject.SetActive(false);
            removal?.View.gameObject.SetActive(false);
            SetValue(title, Localize("FPS 研发", "FPS research"), false);
            SetCaption(compare, "研发对比", "Compare projects");
            SetCaption(knowledgeButton, "理解", "Knowledge");
            SetCaption(skillsButton, "选手技巧", "Player skills");
            SetCaption(clearButton, "遗忘", "Forget");
            SetCaption(newMap, "地图理解研发", "Map knowledge");
            SetCaption(newSkill, "技巧研发", "Skill research");
            CopyText(overview, "Skill/Develop/TitleBg/Text", Localize("地图和技巧研发", "Research projects"));
            CopyText(overview, "Skill/Detail/PanelPlayer/MemberText", Localize("选手", "Players"));
            CopyText(inventory, "ExpName", Localize("地图理解", "Map knowledge"));
            CopyText(inventory, "SkillName", Localize("技巧理解", "Techniques"));
            CopyText(skillList, "Skill/SKillTitle", Localize("已学技巧", "Learned skills"));
            mapFilter.ClearOptions();
            mapFilter.AddOptions(new[] { Localize("所有地图", "All maps") }.Concat(mapIds.Select(Research.MapName)).ToList());

            var roster = league.AllPlayerMembers.ToArray();
            memberIndex = roster.Length == 0 ? -1 : Math.Clamp(memberIndex, 0, roster.Length - 1);
            foreach (var option in new[] { newMap, newSkill, clearButton })
                option.interactable = roster.Length != 0;
            var template = overview.Find("Skill/Detail/PanelPlayer/Item");
            ResizeCells(portraitList.content, template, roster.Length);
            for (int i = 0; i < roster.Length; i++)
            {
                int index = i;
                var item = (RectTransform)portraitList.content.GetChild(i);
                Wire(item, "FPS Research Player " + i, () => SelectPlayer(index));
                item.anchoredPosition = new Vector2(5, -103.8f * i);
                DrawPlayer(item.Find("Member"), roster[i]);
            }
            SetHeight(portraitList.content, 104 * roster.Length);
            portraitList.StopMovement();
            portraitList.verticalNormalizedPosition = roster.Length <= 5 ? 1 : 1 - Mathf.Clamp01(memberIndex / (roster.Length - 4.9f));
            ShowProficiency();
            RenderProjects(focus);
            SelectPlayer(memberIndex);
        }

        private static void DrawPlayer(Transform head, Member player)
        {
            LegacyOpeningFpsTacticManagerView.BindPortrait(head, player);
            CopyText(head, "nickname", LegacyOpeningCommunicationView.MemberName(player));
        }

        private void SelectPlayer(int i)
        {
            memberIndex = i;
            // UITeamTacticsDevelopSkillFps starts each player's list on all maps.
            mapFilter.SetValueWithoutNotify(0);
            mapFilter.RefreshShownValue();
            OpenResearchPlayer(CurrentMember());
            for (int j = 0; j < portraitList.content.childCount; j++)
                portraitList.content.GetChild(j).Find("Image").gameObject.SetActive(j == i);
            SelectInventory(viewingSkills);
        }

        private void OpenResearchPlayer(Member member)
        {
            if (coachSidebar?.IsOpen == true)
                coachSidebar.Close();
            sidebar.Show(league, day, member);
        }

        private void ShowProficiency()
        {
            CopyText(info, "titleBg/title", Localize("地图熟练度", "Map proficiency"));
            CopyText(info, "topText", Localize("最高等级", "Maximum level"));
            CopyText(info, "averageText", Localize("联赛平均", "League average"));
            var teams = league.GetCupDomesticTeams(league.CommunicationDivisionLevel(day), day).ToArray();
            float Score(LegacyOpeningLeague.LeagueTeam team, int map)
            {
                return (float)team.Members.Select(player => Model.Learned(player.Id).Where(skill => skill.mapId == map)
                    .Select(skill => Research.SkillLevel(skill.skillId)).DefaultIfEmpty(0).Max()).DefaultIfEmpty(0).Average();
            }
            var bars = info.Find("Scroll View/Viewport/Content");
            ResizeCells(bars, bars.GetChild(0), mapIds.Length);
            float total = 0, average = 0;
            for (int i = 0; i < mapIds.Length; i++)
            {
                int map = mapIds[i];
                float value = Score(league.PlayerTeam, map);
                float leagueMean = teams.Select(team => Score(team, map)).DefaultIfEmpty(0).Average();
                Bar(bars.GetChild(i), Research.MapName(map), value, leagueMean);
                total += value;
                average += leagueMean;
            }
            Bar(info.Find("Total"), Localize("综合", "Overall"), total / mapIds.Length, average / mapIds.Length);
            void Bar(Transform node, string caption, float levelValue, float mean)
            {
                CopyText(node, "Text", caption);
                node.Find("Progress").localScale = new Vector3(1, levelValue / 5f, 1);
                SetHeight((RectTransform)node.Find("Average"), mean * 24);
            }
        }

        private void SelectInventory(bool skills)
        {
            viewingSkills = skills;
            knowledgeButton.interactable = skills;
            skillsButton.interactable = !skills;
            inventory.gameObject.SetActive(!skills);
            skillList.gameObject.SetActive(skills);
            SetValue(notice, "");
            if (skills)
                ShowLearned();
            else
                ShowKnowledge();
        }

        private static void Icon(Transform node, Sprite sprite)
        {
            var image = node.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.enabled = sprite != null;
        }

        private Sprite TechniqueIcon(int id) => symbols.GetValueOrDefault(Techniques[id - 2]);
        private Sprite SkillIcon(int id) => symbols.GetValueOrDefault(Research.SkillIcon(id));

        private Research.Knowledge[] MaterialCards(int player) => Model.MapMaterials(player)
            .SelectMany(m => Enumerable.Repeat(new Research.Knowledge
                { memberId = player, mapId = m.mapId, level = m.level, count = 1 }, Math.Min(m.count, Research.Capacity)))
            .Take(Research.Capacity).ToArray();

        private void ShowKnowledge()
        {
            var player = CurrentMember();
            long mapCount = player == null ? 0 : Model.KnowledgeCount(player.Id);
            var cards = player == null ? Array.Empty<Research.Knowledge>() : MaterialCards(player.Id);
            var techniques = player == null ? Array.Empty<Research.TechniqueKnowledge>() : Model.TechniqueMaterials(player.Id).ToArray();
            CopyText(inventory, "ExpNum", $"{mapCount}/{Research.Capacity}");
            CopyText(inventory, "SkillNum", $"{techniques.Length}/{Research.Capacity}");
            Fill(mapList, "Item", cards.Length, (item, index) =>
            {
                var material = cards[index];
                Icon(item.Find("Icon/Icon"), planImages[material.mapId]);
                DrawSegments(item.Find("Icon/value"), material.level / 5f);
                return Research.MapName(material.mapId) + " · " + Tier(material.level);
            });
            Fill(techniqueList, "Item2", techniques.Length, (item, index) =>
            {
                var technique = techniques[index];
                Icon(item.Find("Icon/Icon"), TechniqueIcon(technique.knowledgeId));
                CopyText(item, "Icon/CountBg/Count", technique.count.ToString());
                return Research.TechniqueName(technique.knowledgeId) + " × " + technique.count;
            });

            void Fill(ScrollRect scroll, string path, int count, Func<Transform, int, string> bind)
            {
                // The legacy inventory keeps five rows of nine slots even when empty.
                ResizeCells(scroll.content, inventory.Find(path + "/Knowlegde"), Research.Capacity);
                for (int i = 0; i < Research.Capacity; i++)
                {
                    var item = (RectTransform)scroll.content.GetChild(i);
                    item.anchorMin = item.anchorMax = Vector2.up;
                    item.anchoredPosition = new Vector2(30 + 62 * (i % 9), -34 - 69 * (i / 9));
                    item.Find("Icon").gameObject.SetActive(i < count);
                    string text = i < count ? bind(item, i) : "";
                    Wire(item, path + " FPS Material " + i, () => SetValue(notice, text)).interactable = i < count;
                }
                SetHeight(scroll.content, 345);
                scroll.verticalNormalizedPosition = 1;
            }
        }

        private void ShowLearned()
        {
            var player = CurrentMember();
            int capacity = player == null ? 0 : Model.SkillCapacity(player.Id);
            int cost = player == null ? 0 : Model.UsedSkillCapacity(player.Id);
            CopyText(skillList, "Current", $"{cost}/{capacity}");
            var bar = skillList.Find("CurrentBar");
            // UITeamTacticsDevelopSkillFps displays one segment per ten capacity points.
            FillBar("UIbarBG", "bgItem", capacity);
            FillBar("UIbarFront", "frontItem", Math.Min(capacity, cost));
            void FillBar(string name, string template, int points)
            {
                var group = (RectTransform)bar.Find(name);
                var grid = group.GetComponent<GridLayoutGroup>();
                float ticks = Mathf.Min(points * .1f, 10f);
                grid.cellSize = new Vector2(34, 20);
                grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
                grid.constraintCount = 1;
                ResizeCells(group, bar.Find(template), Mathf.CeilToInt(ticks));
                group.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    ticks * grid.cellSize.x + Mathf.Floor(ticks) * grid.spacing.x);
            }
            int filter = mapFilter.value == 0 ? 0 : mapIds[mapFilter.value - 1];
            var visible = player == null ? Array.Empty<Research.LearnedSkill>() :
                Model.Learned(player.Id).Where(skill => filter == 0 || skill.mapId == filter).ToArray();
            ResizeCells(abilityList.content, skillList.Find("Skill/Items/Item"), visible.Length);
            SetHeight(abilityList.content, 82 * ((visible.Length + 1) / 2));
            for (int i = 0; i < visible.Length; i++)
            {
                var row = (RectTransform)abilityList.content.GetChild(i);
                var skill = visible[i];
                row.anchoredPosition = new Vector2(5 + (i % 2) * 288, -5 - (i / 2) * 82);
                DrawSkill(row, skill);
                Wire(row, "Inspect FPS Skill " + i, () =>
                    SetValue(notice, Research.SkillName(skill.skillId) + " · " + Research.MapName(skill.mapId) +
                        " · " + Tier(Research.SkillLevel(skill.skillId))));
            }
            if (visible.Length == 0)
                SetValue(notice, Localize("暂无符合条件的技巧", "No matching skills"));
            else
                SetValue(notice, "");
            abilityList.verticalNormalizedPosition = 1;
        }

        private void DrawSkill(Transform item, Research.LearnedSkill skill)
        {
            CopyText(item, "Name", Research.SkillName(skill.skillId));
            Icon(item.Find("Map"), planImages[skill.mapId]);
            Icon(item.Find("Icon"), SkillIcon(skill.skillId));
            DrawSegments(item.Find("Effect/value"), Research.SkillLevel(skill.skillId) / 5f);
        }

        private readonly List<RectTransform> projectCards = new();

        private void BindProject(Transform details, Research.Project project, Member member, bool timelineEntry = false)
        {
            CopyText(details, "MemberText", Localize("选手", "Player"));
            var player = details.Find("Member");
            DrawPlayer(player, member);
            if (timelineEntry)
                BindProjectProfile(player, "nickname", () => OpenResearchPlayer(member));
            CopyText(details, "HeroText", Tier(project.level));
            Icon(details.Find("Map/Icon"), planImages[project.mapId]);
            CopyText(details, "Map/Name", Research.MapName(project.mapId));
            var staff = project.IsSkill ? league.TrainingCoach(project.coachId) : null;
            var coach = details.Find("Coach");
            coach.gameObject.SetActive(staff != null);
            if (staff != null)
            {
                Icon(coach, LegacyRosterPortraits.ResolveStaff(staff.Portrait));
                CopyText(details, "Coach/name", staff.Name);
                CopyText(details, "Coach/CoachText", Localize("教练", "Coach"));
                if (timelineEntry)
                    BindProjectProfile(coach, "name", league.StaffRecruitment.StaysEmployed(staff.Id, project.StartedOn, day)
                        ? () => OpenResearchCoach(staff.Id) : null);
            }
            float elapsed = (float)(day - project.StartedOn).TotalDays;
            int days = (project.DueOn - project.StartedOn).Days;
            ((RectTransform)details.Find("Progress/Progress")).anchorMax = new Vector2(Mathf.Clamp01(elapsed / days), 1);
            CopyText(details, "Progress/Text", project.state == Research.State.Ready ?
                Localize("待领取", "Ready to claim") : FormatShortDate(project.DueOn));
        }

        // The original Doing/Member and Doing/Coach have their own buttons. The
        // rest of the card still opens the project, including an unclaimed result.
        private static void BindProjectProfile(Transform head, string namePath, Action inspect)
        {
            var name = head.Find(namePath).GetComponent<Text>();
            name.rectTransform.sizeDelta = new Vector2(92, 29);
            LegacyOpeningFpsPresentation.FitRosterName(name, name.text, 18);
            Bind(head.GetComponent<Image>());
            Bind(name);

            void Bind(Graphic target)
            {
                target.raycastTarget = true;
                var link = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
                link.targetGraphic = target;
                link.transition = Selectable.Transition.None;
                link.interactable = inspect != null;
                link.onClick.RemoveAllListeners();
                link.onClick.AddListener(() =>
                {
                    if (!link.isActiveAndEnabled || !link.IsInteractable())
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    inspect();
                });
            }
        }

        private void RenderProjects(int? focus)
        {
            var roster = league.AllPlayerMembers.ToDictionary(member => member.Id);
            var projects = Model.CurrentProjects.Where(p => roster.ContainsKey(p.memberId)).OrderBy(p => p.DueOn).ToArray();
            while (projectCards.Count < projects.Length)
            {
                var card = Clone(projectTemplate, timeline.content, "FPS Research Project");
                card.Find("Empty").gameObject.SetActive(false);
                card.Find("Doing").gameObject.SetActive(true);
                projectCards.Add(card);
            }
            for (int i = 0; i < projectCards.Count; i++)
            {
                var card = projectCards[i];
                card.gameObject.SetActive(i < projects.Length);
                if (i >= projects.Length)
                    continue;
                var project = projects[i];
                Wire(card, "Inspect FPS Project " + project.id, () => InspectProject(project));
                card.anchoredPosition = new Vector2(0, -165 * i);
                var details = card.Find("Doing");
                BindProject(details, project, roster[project.memberId], timelineEntry: true);
            }
            projectTemplate.Find("Doing").gameObject.SetActive(false);
            projectTemplate.Find("Empty").gameObject.SetActive(true);
            projectTemplate.SetAsLastSibling();
            ((RectTransform)projectTemplate).anchoredPosition = new Vector2(0, -165 * projects.Length);
            SetHeight(timeline.content, 165 * (projects.Length + 1));
            timeline.StopMovement();
            int target = focus.HasValue ? Array.FindIndex(projects, project => project.id == focus.Value) : -1;
            timeline.verticalNormalizedPosition = target <= 0 ? 1 : 1f - (float)target / (projects.Length - 1);
        }
    }
}
