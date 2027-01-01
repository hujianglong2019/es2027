using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Research = ESportsClub.Club.LegacyOpeningMobaResearch;
using State = ESportsClub.Club.LegacyOpeningMobaResearch.State;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaResearchView
    {
        private static readonly Color Section = new(.145f, .15f, .19f, .91f);
        private static readonly Color Normal = new(.297f, .298f, .353f);
        private static readonly Color Selected = new(.412f, .38f, .36f);
        private static readonly string[] Roles = { "", "战士", "法师", "刺客", "坦克", "射手", "辅助" };
        private static readonly string[] EnglishRoles = { "", "Fighter", "Mage", "Assassin", "Tank", "Marksman", "Support" };
        private static readonly string[] RoleKeys = { "", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
        private readonly RectTransform root;
        private readonly Func<string, string> localize;
        private readonly Action changed;
        private readonly Action close;
        private readonly Action refreshCaptions;
        private readonly RectTransform panel, form, results;
        private readonly Text memberLabel, formInfo, resultInfo, resultEffect, mastered, feedback, coachHeading, emptySkills;
        private RectTransform resultCard;
        private readonly Button start, learn, discard, forget, equip, priorTarget, nextTarget, priorProject, nextProject;
        private readonly Button priorMastered, nextMastered;
        private readonly Image[] hiddenIcons = new Image[4];
        private readonly Button[] targetRows = new Button[8], levelRows = new Button[5], typeRows = new Button[4];
        private readonly Button[] skillRows = new Button[4], tabs = new Button[2];
        private LegacyOpeningLeague league;
        private DateTime day;
        private Member[] members;
        private int[] targets;
        private string[] types;
        private Research.Project[] projects;
        private readonly Button[] coachCards = new Button[2];
        private LegacyOpeningStaff[] coaches;
        private int? coachId;
        private int memberIndex, page, target, level, typeIndex, projectIndex, skillPage, selectedSkill;
        private bool showingResults, confirmForget;
        private GameObject confirmation;

        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal RectTransform TutorialMasteredSkills => learnedSkills;
        internal RectTransform TutorialStart => (RectTransform)planButton.transform;

        internal LegacyOpeningMobaResearchView(Transform parent, Font font, LegacyOpeningMobaDraftBoard board,
            Action changed, Action close, Action<Member, bool, bool> contract, Action<int> emotion, Action training)
        {
            localize = board.Localize;
            this.changed = changed;
            this.close = close;
            root = Rect("Club MOBA Skill Research", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.07f, 0.89f);
            var frame = Resources.Load<GameObject>("UI/Club/staff_center").transform.Find("UICenter");
            panel = (RectTransform)UnityEngine.Object.Instantiate(frame, root, false);
            panel.name = "MOBA Research Panel";

            Text Line(string name, RectTransform container, string value, int size, float left, float bottom, float right, float top) =>
                Label(name, container, font, value, size, new Vector2(left, bottom), new Vector2(right, top), TextAnchor.MiddleLeft);
            Button ButtonAt(string name, RectTransform container, string value, float left, float bottom, float right, float top, Action action)
            {
                var button = AddButton(name, container, font, value, new Vector2(left, bottom), new Vector2(right, top), () => action());
                button.image.color = Normal;
                return button;
            }

            var title = panel.Find("Title/Text").GetComponent<Text>();
            title.name = "Research Title";
            title.font = font;
            title.text = "MOBA 技巧研发";
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            LegacyOpeningCareerMenu.Bind(panel, "Btn_Close", "Close MOBA Research", () => this.close());
            tabs[0] = ButtonAt("Research New Project Tab", panel, "发起研发", 0.035f, 0.79f, 0.17f, 0.865f, () => Switch(false));
            tabs[1] = ButtonAt("Research Outcomes Tab", panel, "进度与成果", 0.18f, 0.79f, 0.34f, 0.865f, () => Switch(true));

            ButtonAt("Previous Research Member", panel, "◀", 0.392f, 0.79f, 0.45f, 0.865f, () => ChangeMember(-1));
            memberLabel = Line("Research Member", panel, "", 21, 0.52f, 0.79f, 0.67f, 0.865f);
            ButtonAt("Next Research Member", panel, "▶", 0.68f, 0.79f, 0.738f, 0.865f, () => ChangeMember(1));

            form = Pane("Research Configuration", panel, 0.035f, 0.13f, 0.63f, 0.75f, Section);
            results = Pane("Research Progress", panel, 0.035f, 0.13f, 0.63f, 0.75f, Section);
            var skills = Pane("Mastered Research Skills", panel, 0.645f, 0.13f, 0.966f, 0.75f, Section);
            Line("Research Targets Heading", form, "英雄或定位", 20, 0.04f, 0.86f, 0.38f, 0.97f);
            formInfo = Line("Research Cost And Duration", form, "", 19, 0.41f, 0.58f, 0.96f, 0.96f);
            for (int i = 0; i < targetRows.Length; i++)
            {
                int row = i;
                float y = 0.83f - i * 0.088f;
                targetRows[i] = ButtonAt($"Research Target {i}", form, "", 0.04f, y - 0.075f, 0.395f, y, () => ChooseTarget(row));
            }
            priorTarget = ButtonAt("Previous Research Targets", form, "上一页", 0.04f, 0.04f, 0.212f, 0.12f,
                () => { page--; Refresh(); });
            nextTarget = ButtonAt("Next Research Targets", form, "下一页", 0.22f, 0.04f, 0.395f, 0.12f,
                () => { page++; Refresh(); });
            for (int i = 0; i < levelRows.Length; i++)
            {
                int stars = i + 1;
                float x = 0.41f + i * 0.11f;
                levelRows[i] = ButtonAt($"Research Level {stars}", form, $"{stars} 星", x, 0.45f, x + 0.10f, 0.56f,
                    () => { level = stars; ResetConfirmation(); Refresh(); });
            }
            for (int i = 0; i < typeRows.Length; i++)
            {
                int index = i;
                float x = 0.41f + (i % 2) * 0.27f, y = 0.32f - (i / 2) * 0.12f;
                typeRows[i] = ButtonAt($"Research Type {i}", form, "", x, y, x + 0.255f, y + 0.10f,
                    () => { typeIndex = index; ResetConfirmation(); Refresh(); });
            }
            // UIHeroSkillResearch.Row1 uses 70 x 80 portraits, a 30 px gap and the common orange Select sprite.
            coachHeading = Label("Research Coaches", panel, font, "", 17, new Vector2(.75f, .913f), new Vector2(.95f, .94f));
            var marker = Resources.Load<GameObject>("UI/Club/business_endorsement_assign").transform
                .Find("bg/SelectPlan/Player/Row/Member/Bg/select");
            for (int i = 0; i < coachCards.Length; i++)
            {
                var anchor = new Vector2(.805f, .839f);
                var card = Rect($"MOBA Research Coach {i}", panel, anchor, anchor);
                card.sizeDelta = new Vector2(70, 80);
                card.anchoredPosition = new Vector2(i * 100, 0);
                var portrait = card.gameObject.AddComponent<Image>();
                portrait.preserveAspect = true;
                var button = coachCards[i] = card.gameObject.AddComponent<Button>();
                button.targetGraphic = portrait;
                int slot = i;
                button.onClick.AddListener(() =>
                {
                    if (showingResults || slot >= coaches.Length)
                        return;
                    coachId = coaches[slot].Id;
                    ResetConfirmation();
                    Refresh();
                });
                var select = (RectTransform)UnityEngine.Object.Instantiate(marker, card, false);
                select.name = "Select";
                select.anchorMin = select.anchorMax = select.pivot = new Vector2(.5f, .5f);
                select.sizeDelta = new Vector2(80, 21.7f);
                select.anchoredPosition = new Vector2(-.7f, 50.9f);
                select.GetComponent<Image>().raycastTarget = false;
                Label("Coach Name", card, font, "", 16, new Vector2(-.2f, -.32f), new Vector2(1.2f, 0));
            }
            start = ButtonAt("Start MOBA Research", form, "开始研发", 0.41f, 0.043f, 0.955f, 0.145f, Start);

            resultInfo = Line("Research Project Details", results, "", 21, .52f, .60f, .97f, .97f);
            resultEffect = Line("Research Project Effect", results, "", 20, .06f, .34f, .95f, .59f);
            emptySkills = Line("No Mastered Skills", skills, "", 19, .06f, .35f, .94f, .75f);
            emptySkills.alignment = TextAnchor.MiddleCenter;
            foreach (var label in new[] { resultInfo, resultEffect, emptySkills, memberLabel })
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = label.fontSize;
                label.supportRichText = false;
            }
            priorProject = ButtonAt("Previous Research Project", results, "上一项", 0.06f, 0.20f, 0.30f, 0.315f,
                () => { projectIndex--; ResetConfirmation(); Refresh(); });
            nextProject = ButtonAt("Next Research Project", results, "下一项", 0.32f, 0.20f, 0.56f, 0.315f,
                () => { projectIndex++; ResetConfirmation(); Refresh(); });
            discard = ButtonAt("Discard MOBA Research", results, "放弃成果", 0.42f, 0.043f, 0.66f, 0.15f, Discard);
            learn = ButtonAt("Learn MOBA Research", results, "学习技巧", 0.68f, 0.043f, 0.94f, 0.15f, Learn);

            mastered = Line("Research Mastery Capacity", skills, "", 19, 0.06f, 0.83f, 0.94f, 0.96f);
            var hiddenIcon = Resources.LoadAll<Sprite>("UI/common2").First(sprite => sprite.name == "icon_Hidden-visible");
            for (int i = 0; i < skillRows.Length; i++)
            {
                int row = i;
                float y = 0.807f - i * 0.135f;
                skillRows[i] = ButtonAt($"Mastered Skill {i}", skills, "", 0.045f, y - 0.124f, 0.955f, y, () =>
                {
                    selectedSkill = skillPage * skillRows.Length + row;
                    ResetConfirmation();
                    feedback.text = SelectionInfo();
                    Refresh();
                });
                var icon = Rect("Hide", skillRows[i].transform, new Vector2(0, .5f), new Vector2(0, .5f));
                icon.sizeDelta = new Vector2(23, 23);
                icon.anchoredPosition = new Vector2(14, 19);
                hiddenIcons[i] = icon.gameObject.AddComponent<Image>();
                hiddenIcons[i].sprite = hiddenIcon;
                hiddenIcons[i].raycastTarget = false;
            }
            priorMastered = ButtonAt("Previous Mastered Skills", skills, "上一页", 0.06f, 0.16f, 0.47f, 0.25f,
                () => MoveSkillPage(-1));
            nextMastered = ButtonAt("Next Mastered Skills", skills, "下一页", 0.50f, 0.16f, 0.94f, 0.25f,
                () => MoveSkillPage(1));
            equip = ButtonAt("Equip Research Skill", skills, "", 0.06f, 0.04f, 0.47f, 0.135f, Equip);
            forget = ButtonAt("Forget MOBA Skill", skills, "遗忘所选技巧", 0.50f, 0.04f, 0.94f, 0.135f, Forget);
            foreach (var label in new[] { Caption(equip), Caption(forget) })
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = label.fontSize;
            }
            feedback = Line("MOBA Research Feedback", panel, "", 18, 0.037f, 0.024f, 0.966f, 0.12f);
            feedback.resizeTextForBestFit = true;
            feedback.resizeTextMinSize = 13;
            feedback.resizeTextMaxSize = 18;
            foreach (var action in new[] { start, learn, equip })
                LegacyOpeningResearchForm.ActionStyle(action, true);
            foreach (var action in new[] { discard, forget })
                LegacyOpeningResearchForm.ActionStyle(action, false);
            refreshCaptions = BindCaptions(root.gameObject);
            BuildOverview(font, board, contract, emotion, training);
            BuildComparison();
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay, int? projectId = null)
        {
            refreshCaptions();
            league = state;
            day = currentDay.Date;
            members = league.AllPlayerMembers.ToArray();
            var result = state.MobaResearch.Projects.FirstOrDefault(project => project.Id == projectId);
            memberIndex = Math.Max(0, Array.FindIndex(members, member => member.Id == result?.MemberId));
            targets = Enumerable.Range(1, 6).Select(role => -role)
                .Concat(league.DevelopmentRules.Champions.Select(hero => hero.Id)).ToArray();
            target = targets[0];
            page = skillPage = projectIndex = 0;
            coachId = null;
            typeIndex = selectedSkill = -1;
            level = 1;
            showingResults = false;
            ResetConfirmation();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            if (root.rect.width > 0 && root.rect.height > 0)
                panel.localScale = Vector3.one * Mathf.Min(1, root.rect.width / 1110f, root.rect.height / 890f);
            ShowOverviewFor(result?.Id);
        }

        internal void FocusPlayer(int memberId, int heroId, int stars)
        {
            int index = Array.FindIndex(members, candidate => candidate.Id == memberId);
            int hero = Array.IndexOf(targets, heroId);
            if (!IsOpen || index < 0 || hero < 0)
                return;
            memberIndex = index;
            target = heroId;
            level = stars;
            sidebar.Show(league, day, CurrentMember);
            OpenProject(true);
        }

        internal void Close()
        {
            LegacyOpeningResearchForm.Dismiss(confirmation);
            replacement = null;
            picker?.Hide();
            sidebar.ClosePool();
            root.gameObject.SetActive(false);
        }

        private Member CurrentMember => members[memberIndex];
        private Research.Project CurrentProject => projectIndex < projects.Length ? projects[projectIndex] : null;

        private void Refresh(Research.Project focus = null)
        {
            members = league.AllPlayerMembers.ToArray();
            var member = CurrentMember;
            memberLabel.text = member.Draft.PlayerIdentity.Nickname;
            Portrait(compareMember, member);
            form.gameObject.SetActive(!showingResults);
            results.gameObject.SetActive(showingResults);
            Mark(tabs[0], !showingResults);
            Mark(tabs[1], showingResults);
            RefreshForm(member);
            RefreshProjects(member, focus);
            RefreshMastered(member);
        }

        private void RefreshForm(Member member)
        {
            int days = Research.Days(level), cost = Research.Cost(level);
            coaches = league.CoachesOn(day).Select(item => item.Staff).ToArray();
            string coach = RefreshCoaches();
            int available = league.Communication.HeroUnderstanding(member.Id, target);
            float stars = Research.RequiredStars(level);
            string duration = days == 1 ? "1 day" : $"{days} days";
            string rating = stars == 1 ? "1 star" : $"{stars:0.#} stars";
            formInfo.text = TargetName(target) + "\n" + Localize(
                $"{available} 理解可用 · 消耗 {cost}\n{days} 天 · {stars:0.#} 星门槛\n指导教练 {coach}",
                $"Knowledge {available} · Cost {cost}\n{duration} · Min. {rating}\nCoach: {coach}");
            for (int i = 0; i < targetRows.Length; i++)
            {
                int position = page * targetRows.Length + i;
                var row = targetRows[i];
                bool visible = position < targets.Length;
                row.gameObject.SetActive(visible);
                if (visible)
                {
                    int item = targets[position];
                    targetIcons[i].sprite = TargetIcon(item);
                    Caption(row).text = TargetName(item);
                    targetPoints[i].text = league.Communication.HeroUnderstanding(member.Id, item).ToString();
                    Mark(row, item == target);
                }
            }
            priorTarget.interactable = page > 0;
            nextTarget.interactable = (page + 1) * targetRows.Length < targets.Length;
            for (int i = 0; i < levelRows.Length; i++)
            {
                levelRows[i].gameObject.SetActive(target > 0 || i < 3);
                Caption(levelRows[i]).text = Localize($"{i + 1} 星", $"Tier {i + 1}");
                Mark(levelRows[i], i + 1 == level);
            }
            types = league.MobaResearch.SkillTypes(target).ToArray();
            for (int i = 0; i < typeRows.Length; i++)
            {
                typeRows[i].gameObject.SetActive(i < types.Length);
                if (i < types.Length)
                {
                    typeIcons[i].sprite = assets.SkillTypeIcon(types[i]);
                    Caption(typeRows[i]).text = SkillTypeName(types[i]);
                    Mark(typeRows[i], i == typeIndex);
                }
            }
            string blocker = typeIndex < 0 ? Localize("请选择技巧类型。", "Select a skill type.") :
                coaches.Length == 0 ? Localize("需要在任教练指导。", "An active coach is required.") :
                !coachId.HasValue ? Localize("请选择指导教练。", "Select a coach.") :
                league.MobaResearch.StartBlocker(member.Id, target, types[typeIndex], level);
            start.interactable = blocker.Length == 0;
            if (!showingResults && !confirmForget && feedback.text.Length == 0)
                feedback.text = blocker;
        }

        private void RefreshProjects(Member member, Research.Project focus)
        {
            projects = league.MobaResearch.Projects.Where(project => project.MemberId == member.Id).Reverse().ToArray();
            if (focus != null)
                projectIndex = Array.IndexOf(projects, focus);
            projectIndex = Math.Clamp(projectIndex, 0, Math.Max(0, projects.Length - 1));
            var project = CurrentProject;
            priorProject.interactable = projectIndex > 0;
            nextProject.interactable = projectIndex + 1 < projects.Length;
            bool replace = league.MobaResearch.CanMakeRoom(project);
            string blocker = replace ? Localize("容量不足。选择要遗忘的技巧，确认后学习新技巧。",
                "Not enough capacity. Choose skills to forget, then confirm to learn this one.") :
                project?.Status == State.Ready ? league.MobaResearch.LearnBlocker(project.Id) : "";
            learn.gameObject.SetActive(project?.Status == State.Ready);
            learn.interactable = replace || blocker.Length == 0;
            Caption(learn).text = replace ? Localize("腾出容量", "Make room") : Localize("学习技巧", "Learn");
            discard.gameObject.SetActive(project?.Status == State.Ready);
            Caption(discard).text = Localize("放弃成果", "Discard");
            resultCard.gameObject.SetActive(project != null);
            resultInfo.rectTransform.anchorMin = new Vector2(project == null ? .06f : .52f, .60f);
            resultEffect.text = "";
            if (project == null)
                resultInfo.text = Localize("该选手暂无研发项目。", "No research for this player.");
            else
            {
                BindProject(resultCard, project, member);
                string skill = project.Status == State.Running ? SkillTypeName(project.Skill.Type) :
                    localize(league.DevelopmentRules.GetSkillNameKey(project.Skill.EffectId));
                string tier = Localize($"{project.Skill.Stars} 星", $"Tier {project.Skill.Stars}");
                resultInfo.text = $"{TargetName(project.Target)} · {tier} · {skill}\n{StatusName(project.Status)} · {FormatDate(project.DueOn)}\n{project.CoachName}";
                if (Research.IsResult(project))
                {
                    var lane = league.DevelopmentRules.LaneSkill(project.Skill.EffectId);
                    resultEffect.text = LegacyOpeningMobaSkillHint.Panel.EffectDescription(lane, project.Skill.Stars, true);
                    if (blocker.Length > 0)
                        resultEffect.text += "\n" + blocker;
                }
                if (project.Status == State.Ready && project.Skill.HiddenUses > 0)
                    resultInfo.text += "\n" + LegacyOpeningMobaSkillHint.Concealment(project.Skill);
            }
        }

        private void RefreshMastered(Member member)
        {
            var development = member.Draft.Development;
            var entries = development.Skills;
            priorMastered.interactable = skillPage > 0;
            nextMastered.interactable = (skillPage + 1) * skillRows.Length < entries.Count;
            emptySkills.gameObject.SetActive(entries.Count == 0);
            emptySkills.text = Localize("该选手暂无技巧。", "This player has no skills.");
            var pick = league.PreparedMobaDraft?.PickForMember(member.Id);
            mastered.text = Localize("已掌握 · 技巧容量 ", "Skill capacity ") + $"{development.SkillCost:0.#}/{development.Capacity}";
            if (pick is { } current)
                mastered.text += "\n" + Localize("本局英雄 · ", "Current hero · ") + TargetName(current.HeroId);
            for (int i = 0; i < skillRows.Length; i++)
            {
                var row = skillRows[i];
                int index = skillPage * skillRows.Length + i;
                row.gameObject.SetActive(index < entries.Count);
                if (index >= entries.Count)
                    continue;
                var skill = entries[index];
                int scope = skill.HeroId > 0 ? skill.HeroId : -Array.IndexOf(RoleKeys, skill.Character);
                var label = Caption(row);
                hiddenIcons[i].gameObject.SetActive(skill.HiddenUses > 0);
                skillTypes[i].sprite = assets.SkillTypeIcon(skill.Type);
                skillTargets[i].sprite = SkillTarget(skill);
                DrawSegments(skillGrades[i], skill.Stars / 5f);
                BindSkillHint(row.transform, skill, compareHint);
                string tag = pick?.SkillIndex == index + 1 ? Localize("本局已选 · ", "Equipped · ") :
                    CanEquip(index) ? Localize("本局可用 · ", "Eligible · ") : "";
                label.text = tag +
                    $"{skill.Stars}★ {TargetName(scope)} · {localize(league.DevelopmentRules.GetSkillNameKey(skill.EffectId))}";
                Mark(row, index == selectedSkill);
            }
            forget.interactable = selectedSkill >= 0;
            Caption(forget).text = confirmForget ? Localize("确认遗忘", "Forget?") : Localize("遗忘所选技巧", "Forget skill");
            equip.gameObject.SetActive(pick.HasValue);
            ((RectTransform)forget.transform).anchorMin = new Vector2(pick.HasValue ? .50f : .06f, .04f);
            equip.interactable = CanEquip(selectedSkill);
            Caption(equip).text = selectedSkill >= 0 && pick?.SkillIndex == selectedSkill + 1
                ? Localize("本局已选", "Equipped") : Localize("本局装备", "Equip for game");
        }

        private bool CanEquip(int index) => index >= 0 &&
            league.PreparedMobaDraft?.CanEquipFromResearch(memberIndex, CurrentMember.Id, index + 1) == true;

        private string SelectionInfo(bool autoEquipped = false)
        {
            var skills = CurrentMember.Draft.Development.Skills;
            var skill = skills[selectedSkill];
            string info = "";
            if (league.PreparedMobaDraft?.PickForMember(CurrentMember.Id) is { } pick)
            {
                string hero = TargetName(pick.HeroId);
                info = autoEquipped ? Localize($"{hero} · 本局已自动装备。", $"{hero} · Auto-equipped for this game.") :
                    pick.SkillIndex == selectedSkill + 1 ? Localize($"{hero} · 本局已装备。", $"{hero} · Equipped for this game.") :
                    CanEquip(selectedSkill) ? Localize($"{hero} · 可替换本局技巧。", $"{hero} · Can equip for this game.") :
                    Localize($"{hero} · 本局无法装备此技巧。", $"{hero} · Cannot equip this skill for this game.");
            }
            if (skill.HiddenUses > 0)
                info += (info.Length == 0 ? "" : "\n") + LegacyOpeningMobaSkillHint.Concealment(skill) +
                    Localize("。对手自动选禁时可能低估熟练度，英雄仍可被禁用。",
                        ". Auto BP may underestimate mastery. The hero can still be banned.");
            // EMCompetitionMatch charges every concealed copy of the deployed effect.
            bool shared = skills.Where((_, index) => index != selectedSkill)
                .Any(other => other.EffectId == skill.EffectId && other.HiddenUses > 0);
            if (shared)
                info += (info.Length == 0 ? "" : "\n") +
                    Localize("使用此效果结算时，该选手所有同效果隐藏技巧各扣 1 次。",
                        "Playing with this effect costs one use from each of this player's hidden skills with the same effect.");
            return info;
        }

        private void Equip()
        {
            if (!IsOpen || !CanEquip(selectedSkill))
                return;
            league.PreparedMobaDraft.SetPlayerSkill(memberIndex, selectedSkill + 1);
            ResetConfirmation();
            feedback.text = SelectionInfo();
            Refresh();
            changed();
        }

        private void ChangeMember(int step)
        {
            memberIndex = (memberIndex + step + members.Length) % members.Length;
            skillPage = projectIndex = 0;
            selectedSkill = -1;
            ResetConfirmation();
            Refresh();
        }

        private void ChooseTarget(int row)
        {
            target = targets[page * targetRows.Length + row];
            if (target < 0)
                level = Math.Min(3, level);
            typeIndex = -1;
            ResetConfirmation();
            Refresh();
        }

        private void MoveSkillPage(int step)
        {
            int last = Math.Max(0, (CurrentMember.Draft.Development.Skills.Count - 1) / skillRows.Length);
            skillPage = Math.Clamp(skillPage + step, 0, last);
            selectedSkill = -1;
            ResetConfirmation();
            Refresh();
        }

        private void Switch(bool history)
        {
            showingResults = history;
            ResetConfirmation();
            Refresh();
        }

        private string RefreshCoaches()
        {
            coachHeading.gameObject.SetActive(!showingResults);
            coachHeading.text = coaches.Length == 0 ? Localize("尚无教练", "No coaches") : Localize("指导教练", "Research coach");
            var selected = coaches.FirstOrDefault(person => person.Id == coachId);
            coachId = selected?.Id;
            for (int i = 0; i < coachCards.Length; i++)
            {
                var card = coachCards[i];
                card.gameObject.SetActive(!showingResults && i < coaches.Length);
                if (!card.gameObject.activeSelf)
                    continue;
                var person = coaches[i];
                card.image.sprite = LegacyRosterPortraits.ResolveStaff(person.Portrait);
                Caption(card).text = person.Name;
                card.transform.Find("Select").gameObject.SetActive(person.Id == coachId);
            }
            return selected?.Name ?? (coaches.Length == 0 ? Localize("尚无教练", "None") : Localize("未选择", "Not selected"));
        }

        private void Start()
        {
            if (!coachId.HasValue || showingResults || typeIndex < 0 || typeIndex >= types.Length)
                return;
            if (!league.MobaResearch.TryStartWithCoach(CurrentMember.Id, target, types[typeIndex], level, day,
                coachId.Value, out string error))
            {
                feedback.text = error;
                Refresh();
                return;
            }
            projectIndex = 0;
            Switch(true);
            changed();
        }

        private void Learn()
        {
            if (!learn.isActiveAndEnabled || !learn.IsInteractable() || CurrentProject == null)
                return;
            if (league.MobaResearch.CanMakeRoom(CurrentProject))
            {
                OpenRemoval(CurrentProject, returnToMail: false);
                return;
            }
            var prior = league.PreparedMobaDraft?.PickForMember(CurrentMember.Id);
            if (!league.MobaResearch.TryLearn(CurrentProject.Id, out _))
                return;
            ResetConfirmation();
            members = league.AllPlayerMembers.ToArray();
            selectedSkill = CurrentMember.Draft.Development.Skills.Count - 1;
            skillPage = selectedSkill / skillRows.Length;
            bool equipped = prior is { SkillIndex: 0 } &&
                league.PreparedMobaDraft?.PickForMember(CurrentMember.Id)?.SkillIndex == selectedSkill + 1;
            feedback.text = Localize("已学会。", "Skill learned. ") + SelectionInfo(equipped);
            changed();
            Refresh();
        }

        private void Discard()
        {
            if (CurrentProject is not { Status: State.Ready } project || confirmation != null && confirmation.activeSelf)
                return;
            string skill = localize(league.DevelopmentRules.GetSkillNameKey(project.Skill.EffectId));
            string tier = Localize($"{project.Skill.Stars} 星", $"Tier {project.Skill.Stars}");
            int spent = Research.Cost(project.Skill.Stars);
            confirmation = LegacyOpeningResearchForm.ConfirmAction(root, resultInfo.font, "MOBA", project.MemberName,
                $"{TargetName(project.Target)} · {tier} · {skill}", Localize("放弃成果", "Discard result"),
                Localize($"此次成果将作废，已消耗的 {spent} 点英雄理解不会退还。",
                    $"You will lose this result. The {spent} points of hero knowledge spent will not be refunded."), () =>
            {
                if (CurrentProject != project || !league.MobaResearch.TryDiscard(project.Id))
                {
                    Refresh();
                    feedback.text = Localize("研发项目已变化，请重新选择。", "Research changed. Select again.");
                    return;
                }
                ResetConfirmation();
                changed();
                Refresh();
            });
        }

        private void Forget()
        {
            if (selectedSkill < 0)
                return;
            var draft = league.PreparedMobaDraft;
            int id = CurrentMember.Id;
            bool equipped = draft?.PickForMember(id)?.SkillIndex == selectedSkill + 1;
            if (!confirmForget)
            {
                confirmForget = true;
                feedback.text = equipped
                    ? Localize("本局已选此技巧。遗忘后将自动改选，若无适用技巧则留空。",
                        "This skill is equipped. Forgetting it auto-selects another eligible skill, if available.")
                    : Localize("再次点击确认遗忘。", "Click again to forget this skill.");
            }
            else if (league.MobaResearch.TryForget(id, selectedSkill))
            {
                members = league.AllPlayerMembers.ToArray();
                MoveSkillPage(0);
                feedback.text = Localize("已遗忘所选技巧。", "Skill forgotten.");
                if (equipped && draft.PickForMember(id) is { } pick)
                {
                    if (pick.SkillIndex == 0)
                        feedback.text = Localize("已遗忘，本局英雄暂无适用技巧。", "Skill forgotten. No eligible skill remains for this hero.");
                    else
                    {
                        string name = localize(league.DevelopmentRules.GetSkillNameKey(pick.SkillEffectId));
                        feedback.text = Localize($"已遗忘，本局改用{name}。", $"Skill forgotten. Now using {name} for this game.");
                    }
                }
                changed();
            }
            Refresh();
        }

        private void ResetConfirmation()
        {
            confirmForget = false;
            feedback.text = "";
        }

        internal static string RoleName(int id) => id < 0 && id >= -6
            ? Localize($"{Roles[-id]}类", EnglishRoles[-id]) : Localize("通用", "General");

        private string TargetName(int id) => id < 0 && id >= -6 ? RoleName(id) :
            league.DevelopmentRules.ContainsChampion(id) ? localize(league.DevelopmentRules.GetChampion(id).NameKey) : Localize("通用", "General");
        private static string SkillTypeName(string type) => type switch
        {
            "MeleeAttack" => Localize("近身", "Melee"), "Dart" => Localize("爆发", "Burst"),
            "RemotePoke" => Localize("远程", "Ranged"), "Protect" => Localize("支援", "Support"),
            "Common" => Localize("普通", "Normal"), _ => Localize("通用", "General")
        };
        private static string StatusName(State status) => status switch
        {
            State.Running => Localize("研发中", "Researching"), State.Ready => Localize("待学习", "Ready to learn"),
            State.Learned => Localize("已学习", "Learned"), State.Discarded => Localize("已放弃", "Discarded"),
            State.Interrupted => Localize("已中断", "Interrupted"), _ => ""
        };
        private static Text Caption(Button button) => button.GetComponentInChildren<Text>(true);
        private static void Mark(Button button, bool selected)
        {
            button.image.color = selected ? Selected : Normal;
            button.transform.Find("Selected").gameObject.SetActive(selected);
        }
        private static RectTransform Pane(string name, Transform parent, float x0, float y0, float x1, float y1, Color color)
        {
            var rect = Rect(name, parent, new Vector2(x0, y0), new Vector2(x1, y1));
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }
    }
}
