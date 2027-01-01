using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Skill = ESportsClub.Club.LegacyStarterRoster.HeroSkill;
using Research = ESportsClub.Club.LegacyOpeningMobaResearch;
using State = ESportsClub.Club.LegacyOpeningMobaResearch.State;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaResearchView
    {
        private RectTransform original, overview, development, learnedSkills, leagueInfo;
        private LegacyOpeningTrainingSidebar sidebar;
        private LegacyOpeningMobaDraftBoard assets;
        private LegacyOpeningMobaSkillGuide guide;
        private LegacyOpeningTrainingTargets picker;
        private Font font;
        private Text skillUsage;
        private Button skillAction;
        private readonly Dictionary<int, Image> skillFaces = new();
        private LegacyOpeningMobaSkillHint.Panel learnedHint, compareHint;
        private RectTransform compareMember;
        private readonly Image[] targetIcons = new Image[8], typeIcons = new Image[4];
        private readonly Text[] targetPoints = new Text[8];
        private readonly Image[] skillTypes = new Image[4], skillTargets = new Image[4];
        private readonly RectTransform[] skillGrades = new RectTransform[4];
        private Button planButton, historyButton, forgetButton, poolButton, recordsButton, viewsButton;
        private ScrollRect players, ongoing;
        private readonly ScrollRect[] skillColumns = new ScrollRect[2];
        private readonly Button[] filters = new Button[7];
        private readonly List<RectTransform> portraits = new();
        private readonly List<RectTransform> activeProjects = new();
        private readonly List<RectTransform>[] skillCards = { new(), new() };
        private readonly int[] visibleCards = new int[2];
        private int roleFilter;
        private Transform headings;
        private RectTransform rankTable;
        private Image rankHit;
        private readonly List<RectTransform> rankRows = new();
        private (LegacyOpeningLeague.LeagueTeam Team, float[] Scores)[] leagueScores;
        private string[] leaguePositions;
        private bool rankPinned;
        private int ranking = -1;

        private void BuildOverview(Font regular, LegacyOpeningMobaDraftBoard board,
            Action<Member, bool, bool> contract, Action<int> emotion, Action backToTraining)
        {
            font = regular;
            assets = board;
            original = Rect("Original Research", root, Vector2.zero, Vector2.one);
            overview = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/training_main", original,
                "Training Research Overview", font).transform;
            overview.Find("TrainingBase").gameObject.SetActive(false);
            development = (RectTransform)overview.Find("UITeamTacticsDevelop");
            development.gameObject.SetActive(true);
            var shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                overview, "Research Window", font).transform;
            shell.SetAsFirstSibling();
            shell.anchoredPosition = Vector2.zero;
            shell.gameObject.SetActive(true);
            shell.Find("Time").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close MOBA Research", () => close());
            headings = shell.Find("TabsBg");
            Wire(headings.Find("1 (0)"), "Research Basic Training", backToTraining);
            Wire(headings.Find("1 (2)"), "Research Skill Counters", ShowCounters);
            headings.Find("1 (3)").gameObject.SetActive(false);
            headings.Find("1 (4)").gameObject.SetActive(false);
            historyButton = AddButton("Review Research", overview, font, "",
                new Vector2(.693f, .948f), new Vector2(.878f, .991f), () => Review(false));
            viewsButton = AddButton("Return to Research Overview", panel, font, "",
                new Vector2(.46f, .947f), new Vector2(.728f, .99f), ShowOverview);

            sidebar = new LegacyOpeningTrainingSidebar(original, contract, emotion, () =>
            {
                ShowOverview();
                changed();
            });
            leagueInfo = (RectTransform)development.Find("Info");
            learnedSkills = (RectTransform)development.Find("Detail/PanelSkill");
            players = development.Find("Detail/PanelPlayer/MemberScroll").GetComponent<ScrollRect>();
            ongoing = development.Find("Develop/Scroll View").GetComponent<ScrollRect>();
            var blank = ongoing.content.Find("Item");
            resultCard = LegacyOpeningResearchForm.ProjectCard(blank, results, "MOBA Project Summary");
            resultCard.anchoredPosition = new Vector2(14, -17);
            resultCard.localScale = Vector3.one * 1.04f;
            planButton = Wire(blank.Find("Empty/SkillAdd"), "New Original Research", () => OpenProject(false));
            recordsButton = Wire(development.Find("Detail/ButtonSkill"), "Open Player Research History", () => Review(true));
            forgetButton = Wire(learnedSkills.Find("ButtonForget"), "Open Original Skill Forget", OpenForget);
            poolButton = Wire(learnedSkills.Find("ButtonHeroPool"), "Research Hero Pool", sidebar.InspectTraineeHeroes);
            var choice = Clone(forgetButton.transform, learnedSkills, "Selected Skill Action");
            choice.anchoredPosition = new Vector2(456, -59);
            choice.sizeDelta = new Vector2(253, 25);
            skillAction = Wire(choice, choice.name, ApplySkillChoice);
            var capacity = learnedSkills.Find("HeroPoolDeep");
            skillUsage = Object.Instantiate(capacity.Find("Current").GetComponent<Text>(), capacity, false);
            skillUsage.name = "Skill Capacity Usage";
            skillUsage.GetComponent<LayoutElement>().ignoreLayout = true;
            skillUsage.alignment = TextAnchor.MiddleRight;
            skillUsage.rectTransform.anchoredPosition = new Vector2(476, -16.6f);
            skillUsage.rectTransform.sizeDelta = new Vector2(155, 30);
            skillColumns[0] = learnedSkills.Find("GeneralScroll").GetComponent<ScrollRect>();
            skillColumns[1] = learnedSkills.Find("SpecialScroll").GetComponent<ScrollRect>();
            for (int i = 0; i < filters.Length; i++)
            {
                int index = i;
                filters[i] = Wire(learnedSkills.Find("Buttons").GetChild(i), "Mastery Role " + i, () =>
                {
                    roleFilter = index;
                    selectedSkill = -1;
                    RenderSkills();
                });
            }
            BuildRankings();
        }

        private void BuildRankings()
        {
            rankTable = (RectTransform)overview.Find("SkillInfoDetail");
            var title = rankTable.Find("Title");
            var template = rankTable.Find("Item");
            // Keep the original badge, name and rank columns, with room for the comparison score.
            rankTable.sizeDelta = new Vector2(364, rankTable.sizeDelta.y);
            foreach (var line in new[] { title, template })
            {
                line.GetComponent<LayoutElement>().preferredWidth = rankTable.sizeDelta.x;
                var score = Label("Points", line, font, "", line == title ? 18 : 16, Vector2.zero, Vector2.one);
                Place(score.transform, 231, 4, 72, 34);
            }
            Place(title.Find("Text_Team"), 12, 4, 210, 34);
            Place(template.Find("clubicon"), 9, 6, 30, 30);
            Place(template.Find("rank"), 305, 4, 55, 34);
            Place(title.Find("Text_Rank"), 305, 4, 55, 34);
            Copy(title, "Text_Rank").alignment = TextAnchor.MiddleCenter;
            template.gameObject.SetActive(false);
            foreach (var graphic in rankTable.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            rankHit = Wire(rankTable.Find("Bg"), "Close League Comparison", HideRanking).image;
            HideRanking();

            string[] hit = { "Total", "Top", "Jun", "Mid", "Adc", "Sup" };
            for (int i = 0; i < hit.Length; i++)
            {
                int column = i;
                var bar = (RectTransform)leagueInfo.Find("Hint" + hit[i]);
                Wire(bar, "Compare League Skills " + i, () =>
                {
                    if (rankPinned && ranking == column)
                        HideRanking();
                    else
                        ShowRanking(bar, column, true);
                });
                var trigger = bar.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                enter.callback.AddListener(_ => { if (!rankPinned) ShowRanking(bar, column, false); });
                exit.callback.AddListener(_ => { if (!rankPinned && ranking == column) HideRanking(); });
                trigger.triggers.Add(enter);
                trigger.triggers.Add(exit);
            }
        }

        private void HideRanking()
        {
            ranking = -1;
            rankPinned = false;
            rankTable.gameObject.SetActive(false);
        }

        private void ShowRanking(RectTransform bar, int column, bool pin)
        {
            rankHit.raycastTarget = rankPinned = pin;
            if (ranking == column)
                return;
            ranking = column;
            CopyText(rankTable, "Title/Text_Team", leaguePositions[column] + Localize(" · 战队", " · Team"));
            CopyText(rankTable, "Title/Points", Localize("点数", "Points"));
            CopyText(rankTable, "Title/Text_Rank", Localize("排名", "Rank"));
            var sorted = leagueScores.OrderByDescending(entry => entry.Scores[column]).ToArray();
            var template = rankTable.Find("Item");
            while (rankRows.Count < sorted.Length)
                rankRows.Add(Clone(template, rankTable, "Skill Rank " + rankRows.Count));
            int place = 0;
            for (int i = 0; i < rankRows.Count; i++)
            {
                var row = rankRows[i];
                row.gameObject.SetActive(i < sorted.Length);
                if (i >= sorted.Length)
                    continue;
                var team = sorted[i].Team;
                float score = sorted[i].Scores[column];
                // UITeamTacticsDevelopInfoDetail assigns competition ranks (1, 1, 3).
                if (i == 0 || score != sorted[i - 1].Scores[column])
                    place = i + 1;
                row.GetComponent<Image>().color = team.Id == league.PlayerTeam.Id
                    ? template.GetComponent<Image>().color : new Color32(79, 85, 113, (byte)(i % 2 == 0 ? 77 : 46));
                LegacyClubBadgeView.BindOriginal(row.Find("clubicon")).ShowNamedBadge(team.Name, team.BadgeFigure,
                    league.IdentityEditConfig.Colors);
                CopyText(row, "clubicon/Name", team.Name);
                CopyText(row, "Points", $"{score:0.##}");
                CopyText(row, "rank", place.ToString());
            }
            rankTable.position = bar.TransformPoint(new Vector2(bar.rect.xMax, bar.rect.yMin));
            rankTable.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rankTable);
            float available = rankTable.localPosition.y - overview.rect.yMin;
            rankTable.localScale = Vector3.one * Mathf.Min(1, available / rankTable.rect.height);
        }

        private void ShowCounters()
        {
            if (guide == null)
            {
                guide = Object.Instantiate(Resources.Load<LegacyOpeningMobaSkillGuide>("UI/Club/moba_skill_guide"), original, false);
                guide.Bind(league.DevelopmentRules, (view, id, stars) => assets.ShowGuideHero(league, view, id, stars),
                    () => { guide.gameObject.SetActive(false); overview.gameObject.SetActive(true); });
            }
            overview.gameObject.SetActive(false);
            guide.transform.SetAsLastSibling();
            guide.Show();
        }

        private void ShowOverview() => ShowOverviewFor(null);

        private void ShowOriginal()
        {
            panel.gameObject.SetActive(false);
            root.GetComponent<Image>().color = Color.clear;
            original.gameObject.SetActive(true);
        }

        private void ShowOverviewFor(int? focus)
        {
            learnedHint ??= new LegacyOpeningMobaSkillHint.Panel(original, font, league.DevelopmentRules,
                localize, assets.SkillTypeIcon, SkillTarget);
            compareHint ??= new LegacyOpeningMobaSkillHint.Panel(panel, font, league.DevelopmentRules,
                localize, assets.SkillTypeIcon, SkillTarget);
            members = league.AllPlayerMembers.ToArray();
            memberIndex = Math.Clamp(memberIndex, 0, Math.Max(0, members.Length - 1));
            ShowOriginal();
            overview.gameObject.SetActive(true);
            if (guide != null)
                guide.gameObject.SetActive(false);
            if (projectView != null)
                projectView.gameObject.SetActive(false);
            if (forgetView != null)
                forgetView.gameObject.SetActive(false);
            picker?.Hide();
            SetValue(Caption(historyButton), Localize("研发对比", "Compare projects"));
            SetValue(Caption(viewsButton), Localize("技巧总览", "Skill overview"));
            CopyText(overview, "Research Window/Title/Text", Localize("训练", "Training"), false);
            CopyText(headings, "Research Basic Training/Text", Localize("基础训练", "Basic training"));
            CopyText(headings, "1 (1)/Text", Localize("技巧研发", "Skill research"));
            CopyText(headings, "Research Skill Counters/Text", Localize("技巧克制", "Skill counters"));
            AlignBusinessTab(headings, "1 (1)");
            SetValue(Caption(recordsButton), Localize("选手技巧", "Player skills"));
            SetValue(Caption(forgetButton), Localize("技巧遗忘", "Forget skills"));
            SetValue(Caption(poolButton), Localize("选手英雄池", "Hero pool"));
            CopyText(learnedSkills, "GeneralText", Localize("通用技巧", "General skills"));
            CopyText(learnedSkills, "SpecialText", Localize("特定英雄技巧", "Hero-specific skills"));
            CopyText(development, "Develop/Text", Localize("技巧研发", "Skill research"));
            SetValue(Caption(planButton), Localize("研发新技巧", "Research a skill"));
            foreach (var button in new[] { historyButton, planButton, recordsButton, forgetButton, poolButton })
                button.interactable = members.Length > 0;
            for (int i = 0; i < filters.Length; i++)
                SetValue(Caption(filters[i]), i == 0 ? Localize("所有", "All") : LegacyOpeningCommunicationView.Role(i));

            HideRanking();
            RenderLeagueSkills();
            RenderProjects(focus);
            var template = development.Find("Detail/PanelPlayer/Item");
            while (portraits.Count < members.Length)
            {
                int index = portraits.Count;
                var item = Clone(template, players.content, "Skill Player " + index);
                Wire(item, item.name, () => SelectPlayer(index));
                item.anchoredPosition = new Vector2(5, -103.8f * index);
                portraits.Add(item);
            }
            for (int i = 0; i < portraits.Count; i++)
            {
                var item = portraits[i];
                item.gameObject.SetActive(i < members.Length);
                if (i < members.Length)
                    Portrait(item.Find("Member"), members[i]);
            }
            SetHeight(players.content, members.Length * 103.8f);
            players.StopMovement();
            players.verticalNormalizedPosition = members.Length <= 5 ? 1 : 1 - Mathf.Clamp01(memberIndex / (members.Length - 4.9f));
            SelectPlayer(memberIndex);
        }

        private void ShowLearnedSkill(Research.Project project)
        {
            ShowOverview();
            // TryLearn appends the new copy. Matching by effect would select an older duplicate.
            selectedSkill = CurrentMember.Draft.Development.Skills.Count - 1;
            skillColumns[project.Skill.HeroId > 0 ? 1 : 0].verticalNormalizedPosition = 0;
            SetValue(skillUsage, Localize("已学会 · ", "Learned · ") + skillUsage.text);
            UpdateSkillChoice();
        }

        private void SelectPlayer(int index)
        {
            memberIndex = index;
            selectedSkill = -1;
            projectIndex = skillPage = 0;
            roleFilter = 0;
            for (int i = 0; i < members.Length; i++)
                portraits[i].Find("Image").gameObject.SetActive(i == index);
            sidebar.Show(league, day, members.ElementAtOrDefault(index));
            RenderSkills();
        }

        private static void Portrait(Transform head, Member member)
        {
            LegacyOpeningFpsTacticManagerView.BindPortrait(head, member);
            CopyText(head, "nickname", LegacyOpeningCommunicationView.MemberName(member));
        }

        private void RenderLeagueSkills()
        {
            var clubs = league.GetCupDomesticTeams(league.CommunicationDivisionLevel(day), day).ToArray();
            string[] columns = { "Total", "Top", "Jungle", "Mid", "Adc", "Support" };
            leaguePositions = new[] { Localize("综合", "Overall"), Localize("上单", "Top"), Localize("打野", "Jungle"),
                Localize("中单", "Mid"), Localize("射手", "ADC"), Localize("辅助", "Support") };
            CopyText(leagueInfo, "Text", Localize("选手技巧实力水平", "Skill strength by position"));
            CopyText(leagueInfo, "Legend/Player/Text", Localize("选手", "Your team"));
            CopyText(leagueInfo, "Legend/Average/Text", Localize("联赛平均", "Average"));
            CopyText(leagueInfo, "Legend/Best/Text", Localize("联赛最高", "Best"));
            // Original UITeamTacticsDevelopInfo includes vacant positions as zero and caps each at 100.
            // Overall best is one team's average across its five positions.
            float[] Points(LegacyOpeningLeague.LeagueTeam team)
            {
                var values = new float[6];
                for (int j = 1; j < values.Length; j++)
                    values[j] = Mathf.Clamp(team.Members.ElementAtOrDefault(j - 1)?.Draft.Development.SkillCost ?? 0, 0, 100);
                values[0] = values.Skip(1).Average();
                return values;
            }
            var own = Points(league.PlayerTeam);
            leagueScores = clubs.Select(team => (team, Points(team))).ToArray();
            for (int i = 0; i < columns.Length; i++)
            {
                var bars = leagueInfo.Find(columns[i]);
                CopyText(bars, "Text", leaguePositions[i]);
                Bar("Progress", own[i]);
                Bar("Average", leagueScores.Length == 0 ? 0 : leagueScores.Average(score => score.Scores[i]));
                Bar("Best", leagueScores.Length == 0 ? 0 : leagueScores.Max(score => score.Scores[i]));
                void Bar(string path, float value)
                {
                    var rect = (RectTransform)bars.Find(path);
                    rect.sizeDelta = new Vector2(1.28f * value, rect.sizeDelta.y);
                }
            }
        }

        private void RenderSkills()
        {
            for (int i = 0; i < filters.Length; i++)
                filters[i].interactable = members.Length > 0 && i != roleFilter;
            Array.Clear(visibleCards, 0, visibleCards.Length);
            skillFaces.Clear();
            var capacity = learnedSkills.Find("HeroPoolDeep");
            capacity.gameObject.SetActive(members.Length > 0);
            if (members.Length > 0)
            {
                var depth = CurrentMember.Draft.Development;
                CopyText(capacity, "Current", Localize("选手英雄池深度", "Hero pool depth"));
                RenderDepth(capacity.Find("CurrentBar"), depth.SkillCost, depth.Capacity);
                SetValue(skillUsage, $"{depth.SkillCost:0.##} / {depth.Capacity:0.##}");
                var skills = depth.Skills;
                for (int i = 0; i < skills.Count; i++)
                {
                    var skill = skills[i];
                    bool hero = skill.HeroId > 0;
                    if (roleFilter > 0 && !(hero ? league.DevelopmentRules.GetChampion(skill.HeroId).Roles.Contains(RoleKeys[roleFilter])
                        : skill.Character == RoleKeys[roleFilter]))
                        continue;
                    int column = hero ? 1 : 0;
                    int slot = visibleCards[column]++;
                    var list = skillCards[column];
                    if (slot == list.Count)
                        list.Add(Clone(learnedSkills.Find("Item"), skillColumns[column].content, "Skill Entry"));
                    var row = list[slot];
                    row.anchoredPosition = new Vector2(5, -72 * slot);
                    RenderSkill(row, skill);
                    int skillIndex = i;
                    var face = Wire(row, "Review Skill " + i, () =>
                    {
                        selectedSkill = skillIndex;
                        UpdateSkillChoice();
                    });
                    skillFaces.Add(i, face.GetComponent<Image>());
                }
            }
            for (int i = 0; i < 2; i++)
            {
                for (int j = visibleCards[i]; j < skillCards[i].Count; j++)
                    skillCards[i][j].gameObject.SetActive(false);
                SetHeight(skillColumns[i].content, visibleCards[i] * 72);
                skillColumns[i].StopMovement();
                skillColumns[i].verticalNormalizedPosition = 1;
            }
            UpdateSkillChoice();
        }

        private void UpdateSkillChoice()
        {
            var pick = members.Length == 0 ? null : league.PreparedMobaDraft?.PickForMember(CurrentMember.Id);
            int equipped = (pick?.SkillIndex ?? 0) - 1;
            bool selected = skillFaces.ContainsKey(selectedSkill);
            foreach (var entry in skillFaces)
            {
                bool deployed = entry.Key == equipped;
                entry.Value.color = deployed ? new Color(.38f, .88f, .52f, .32f) : entry.Key == selectedSkill
                    ? new Color(1f, .65f, .28f, .32f) : Color.clear;
            }

            skillAction.gameObject.SetActive(selected || pick.HasValue);
            if (!skillAction.gameObject.activeSelf)
                return;
            if (pick is not { } current)
            {
                skillAction.interactable = true;
                SetValue(Caption(skillAction), Localize("技巧对比", "Compare skill"));
                return;
            }

            bool allowed = selected && CanEquip(selectedSkill);
            bool equippedNow = equipped >= 0 && (selected ? selectedSkill == equipped : skillFaces.ContainsKey(equipped));
            string action = equippedNow ? Localize("已装备", "Equipped") : !selected ? Localize("选技巧", "Pick a skill") :
                allowed ? Localize("装备", "Equip") : Localize("不适用", "Unavailable");
            skillAction.interactable = allowed;
            SetValue(Caption(skillAction), action + " · " + TargetName(current.HeroId));
        }

        private void ApplySkillChoice()
        {
            if (!IsOpen || !overview.gameObject.activeInHierarchy || !skillFaces.ContainsKey(selectedSkill))
                return;
            if (league.PreparedMobaDraft?.PickForMember(CurrentMember.Id) == null)
            {
                Review(false, selectedSkill);
                return;
            }
            if (!CanEquip(selectedSkill))
                return;
            league.PreparedMobaDraft.SetPlayerSkill(memberIndex, selectedSkill + 1);
            UpdateSkillChoice();
            changed();
        }

        private static void RenderDepth(Transform bar, float used, float limit)
        {
            var grid = bar.Find("UIbarFront").GetComponent<GridLayoutGroup>();
            ResizeCells(bar.Find("UIbarBG"), bar.Find("bgItem"), Mathf.CeilToInt(limit / 10));
            ResizeCells(grid.transform, bar.Find("frontItem"), Mathf.CeilToInt(used / 10));
            float units = used / 10;
            ((RectTransform)grid.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                units * grid.cellSize.x + Mathf.Floor(units) * grid.spacing.x);
        }

        private Sprite SkillTarget(Skill skill) => skill.HeroId == 0
            ? assets.SkillClassIcon(skill.Character)
            : LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(skill.HeroId).Image);

        private void RenderSkill(Transform item, Skill skill)
        {
            item.gameObject.SetActive(true);
            string name = localize(league.DevelopmentRules.GetSkillNameKey(skill.EffectId));
            CopyText(item, "Name", name);
            item.Find("Type").GetComponent<Image>().sprite = assets.SkillTypeIcon(skill.Type);
            item.Find("Hero").GetComponent<Image>().sprite = SkillTarget(skill);
            item.Find("Hero").GetComponent<Image>().preserveAspect = true;
            DrawSegments(item.Find("Effect/value"), skill.Stars / 5f);
            item.Find("Hide")?.gameObject.SetActive(skill.HiddenUses > 0);
            item.Find("Hint").gameObject.SetActive(false);

            BindSkillHint(item, skill, learnedHint);
        }

        private void BindSkillHint(Transform item, Skill skill, LegacyOpeningMobaSkillHint.Panel hint)
        {
            // A general skill has no single mastery value until an applicable hero is picked.
            int hero = skill.HeroId;
            if (hero == 0 && league.PreparedMobaDraft?.PickForMember(CurrentMember.Id) is { } pick &&
                LegacyStarterDevelopmentRules.Catalog.AppliesTo(skill, league.DevelopmentRules.GetChampion(pick.HeroId)))
                hero = pick.HeroId;
            var preview = hero == 0 ? (0, "NONE") :
                LegacyOpeningMobaDraft.PreviewMemberSkill(league, CurrentMember, true, hero, skill.EffectId);
            LegacyOpeningMobaSkillHint.Bind(item, hint, skill, preview, hero == 0);
        }

        private void RenderProjects(int? focus)
        {
            var active = league.MobaResearch.Projects.Where(project => project.Status is State.Running or State.Ready &&
                members.Any(player => player.Id == project.MemberId)).OrderBy(project => project.DueOn).ToArray();
            var blank = planButton.transform.parent.parent;
            while (activeProjects.Count < active.Length)
            {
                var card = Clone(blank, ongoing.content, "Research in progress");
                card.Find("Empty").gameObject.SetActive(false);
                foreach (var button in card.GetComponentsInChildren<Button>(true))
                    button.enabled = false;
                activeProjects.Add(card);
            }
            for (int i = 0; i < activeProjects.Count; i++)
            {
                var row = activeProjects[i];
                row.gameObject.SetActive(i < active.Length);
                if (i >= active.Length)
                    continue;
                row.anchoredPosition = new Vector2(6.5f, -184 * i);
                var entry = active[i];
                int player = Array.FindIndex(members, m => m.Id == entry.MemberId);
                var doing = row.Find("Doing");
                doing.gameObject.SetActive(true);
                Wire(row, "Review Research Project " + entry.Id, () => Review(true, project: entry));
                BindProject(doing, entry, members[player]);
            }
            blank.SetAsLastSibling();
            ((RectTransform)blank).anchoredPosition = new Vector2(6.5f, -184 * active.Length);
            SetHeight(ongoing.content, (active.Length + 1) * 184);
            ongoing.StopMovement();
            int target = focus.HasValue ? Array.FindIndex(active, project => project.Id == focus.Value) : -1;
            ongoing.verticalNormalizedPosition = target <= 0 ? 1 : 1f - (float)target / (active.Length - 1);
        }

        private void BindProject(Transform doing, Research.Project entry, Member member)
        {
            CopyText(doing, "MemberText", Localize("选手", "Player"));
            Portrait(doing.Find("Member"), member);
            CopyText(doing, "Skill/Title", StatusName(entry.Status));
            CopyText(doing, "Skill/HeroText", Localize("研发目标", "Target"));
            CopyText(doing, "Skill/CoachText", Localize("教练", "Coach"));
            CopyText(doing, "Skill/Hero/Name", TargetName(entry.Target));
            var face = doing.Find("Skill/Hero/Icon").GetComponent<Image>();
            face.sprite = TargetIcon(entry.Target);
            face.preserveAspect = true;
            var trainer = league.TrainingCoach(entry.CoachId);
            var head = doing.Find("Skill/Coach").GetComponent<Image>();
            head.enabled = trainer != null;
            if (trainer != null)
                head.sprite = LegacyRosterPortraits.ResolveStaff(trainer.Portrait);
            CopyText(doing, "Skill/Coach/name", entry.CoachName);
            float fraction = (float)(day - entry.StartedOn).Days / Math.Max(1, (entry.DueOn - entry.StartedOn).Days);
            var fill = (RectTransform)doing.Find("Progress/Progress");
            fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1);
            CopyText(doing, "Progress/Text", FormatShortDate(entry.DueOn));
        }

        private Sprite TargetIcon(int id) => id < 0 ? assets.SkillClassIcon(RoleKeys[-id])
            : LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(id).Image);

        private bool SelectProjectOwner(Research.Project project)
        {
            members = league.AllPlayerMembers.ToArray();
            int owner = Array.FindIndex(members, member => member.Id == project.MemberId);
            if (owner < 0 || !league.MobaResearch.Projects.Contains(project))
                return false;
            memberIndex = owner;
            return true;
        }

        private void Review(bool resultsOnly, int skill = -1, Research.Project project = null)
        {
            if (members.Length == 0 || project != null && !SelectProjectOwner(project))
                return;
            showingResults = resultsOnly;
            projectIndex = 0;
            selectedSkill = skill;
            skillPage = Math.Max(0, selectedSkill / skillRows.Length);
            ShowReview(project);
        }

        // The comparison keeps the overview's player, type, target and five-segment rating art.
        private void BuildComparison()
        {
            var card = learnedSkills.Find("Item");
            viewsButton.image.color = historyButton.image.color = Normal;
            compareMember = Clone(development.Find("Detail/PanelPlayer/Item/Member"), panel, "Player Portrait");
            compareMember.anchorMin = compareMember.anchorMax = new Vector2(.486f, .828f);
            compareMember.pivot = new Vector2(.5f, .5f);
            compareMember.anchoredPosition = Vector2.zero;
            compareMember.localScale = Vector3.one * .85f;
            compareMember.Find("nickname").gameObject.SetActive(false);
            foreach (var graphic in compareMember.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;

            var highlight = ongoing.content.Find("Item/Doing/Skill/Hero/CharacterIcon/select")
                .GetComponent<Image>().color;
            foreach (var button in tabs.Concat(targetRows).Concat(levelRows).Concat(typeRows).Concat(skillRows))
            {
                var selected = Rect("Selected", button.transform, Vector2.zero, Vector2.right);
                selected.pivot = new Vector2(.5f, 0);
                selected.sizeDelta = new Vector2(0, 3);
                var line = selected.gameObject.AddComponent<Image>();
                line.color = highlight;
                line.raycastTarget = false;
                selected.gameObject.SetActive(false);
            }

            Image Icon(Button owner, string path, Vector2 anchor, float x, float width, float height)
            {
                var node = Clone(card.Find(path), owner.transform, path);
                node.anchorMin = node.anchorMax = anchor;
                node.pivot = new Vector2(.5f, .5f);
                node.anchoredPosition = new Vector2(x, 0);
                node.sizeDelta = new Vector2(width, height);
                var image = node.GetComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                return image;
            }

            void Inset(Button owner, float left, float right, float bottom = 0)
            {
                var text = Caption(owner);
                text.rectTransform.offsetMin = new Vector2(left, bottom);
                text.rectTransform.offsetMax = new Vector2(-right, 0);
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 12;
                text.resizeTextMaxSize = text.fontSize;
            }

            var left = new Vector2(0, .5f);
            for (int i = 0; i < targetRows.Length; i++)
            {
                var row = targetRows[i];
                targetIcons[i] = Icon(row, "Hero", left, 23, 32, 36);
                Inset(row, 46, 52);
                Caption(row).alignment = TextAnchor.MiddleLeft;
                var points = targetPoints[i] = Label("Knowledge", row.transform, font, "", 17,
                    new Vector2(.77f, 0), new Vector2(.95f, 1), TextAnchor.MiddleRight);
                points.color = new Color(1, .78f, .46f);
                points.resizeTextForBestFit = true;
                points.resizeTextMinSize = 12;
                points.resizeTextMaxSize = 17;
                points.raycastTarget = false;
            }
            for (int i = 0; i < typeRows.Length; i++)
            {
                typeIcons[i] = Icon(typeRows[i], "Type", left, 26, 42, 42);
                Inset(typeRows[i], 46, 4);
            }
            for (int i = 0; i < skillRows.Length; i++)
            {
                var row = skillRows[i];
                skillTypes[i] = Icon(row, "Type", left, 33, 51, 51);
                skillTargets[i] = Icon(row, "Hero", new Vector2(1, .5f), -30, 45, 56);
                var bar = skillGrades[i] = Clone(card.Find("Effect/value"), row.transform, "Rating");
                bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(.5f, 0);
                bar.anchoredPosition = new Vector2(0, 3);
                bar.localScale = Vector3.one * .72f;
                foreach (var graphic in bar.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                hiddenIcons[i].transform.SetAsLastSibling();
                Inset(row, 60, 55, 19);
            }
        }

        private void ShowReview(Research.Project project)
        {
            original.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);
            root.GetComponent<Image>().color = Color.clear;
            LegacyOpeningModalBackdrop.Show(panel, .68f);
            ResetConfirmation();
            Refresh(project);
            if (selectedSkill >= 0)
                feedback.text = SelectionInfo();
        }
    }
}
