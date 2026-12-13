using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Research = ESportsClub.Club.LegacyOpeningMobaResearch;
using State = ESportsClub.Club.LegacyOpeningMobaResearch.State;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaResearchView
    {
        private static readonly Color Background = new(0.10f, 0.16f, 0.24f);
        private static readonly Color Section = new(0.075f, 0.115f, 0.18f);
        private static readonly Color Normal = new(0.18f, 0.27f, 0.37f);
        private static readonly Color Selected = new(0.22f, 0.45f, 0.51f);
        private static readonly string[] Roles = { "", "战士", "法师", "刺客", "坦克", "射手", "辅助" };
        private static readonly string[] RoleKeys = { "", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
        private readonly RectTransform root;
        private readonly Func<string, string> localize;
        private readonly Action changed;
        private readonly Action close;
        private readonly RectTransform form, results;
        private readonly Text memberLabel, formInfo, resultInfo, mastered, feedback;
        private readonly Button start, switchCoach, learn, discard, forget, priorTarget, nextTarget, priorProject, nextProject;
        private readonly Button[] targetRows = new Button[8], levelRows = new Button[5], typeRows = new Button[4];
        private readonly Button[] skillRows = new Button[4], tabs = new Button[2];
        private LegacyOpeningLeague league;
        private DateTime day;
        private Member[] members;
        private int[] targets;
        private string[] types;
        private Research.Project[] projects;
        private LegacyOpeningStaff.Appointment[] coaches;
        private int coachIndex;
        private int memberIndex, page, target, level, typeIndex, projectIndex, skillPage, selectedSkill;
        private bool showingResults, confirmForget, confirmDiscard;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningMobaResearchView(Transform parent, Font font, Func<string, string> localize,
            Action changed, Action close)
        {
            this.localize = localize;
            this.changed = changed;
            this.close = close;
            root = Rect("Club MOBA Skill Research", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.07f, 0.89f);
            var panel = Pane("MOBA Research Panel", root, 0.08f, 0.10f, 0.92f, 0.90f, Background);

            Text Line(string name, RectTransform container, string value, int size, float left, float bottom, float right, float top) =>
                Label(name, container, font, value, size, new Vector2(left, bottom), new Vector2(right, top), TextAnchor.MiddleLeft);
            Button ButtonAt(string name, RectTransform container, string value, float left, float bottom, float right, float top, Action action) =>
                AddButton(name, container, font, value, new Vector2(left, bottom), new Vector2(right, top), () => action());

            Line("Research Title", panel, "MOBA 技巧研发", 28, 0.035f, 0.89f, 0.43f, 0.98f);
            ButtonAt("Close MOBA Research", panel, "返回", 0.87f, 0.905f, 0.97f, 0.97f, this.close);
            tabs[0] = ButtonAt("Research New Project Tab", panel, "发起研发", 0.035f, 0.79f, 0.17f, 0.865f, () => Switch(false));
            tabs[1] = ButtonAt("Research Outcomes Tab", panel, "进度与成果", 0.18f, 0.79f, 0.34f, 0.865f, () => Switch(true));

            ButtonAt("Previous Research Member", panel, "◀", 0.392f, 0.79f, 0.45f, 0.865f, () => ChangeMember(-1));
            memberLabel = Line("Research Member", panel, "", 21, 0.46f, 0.79f, 0.67f, 0.865f);
            ButtonAt("Next Research Member", panel, "▶", 0.68f, 0.79f, 0.738f, 0.865f, () => ChangeMember(1));

            form = Pane("Research Configuration", panel, 0.035f, 0.13f, 0.63f, 0.75f, Section);
            results = Pane("Research Progress", panel, 0.035f, 0.13f, 0.63f, 0.75f, Section);
            var skills = Pane("Mastered Research Skills", panel, 0.645f, 0.13f, 0.966f, 0.75f, Section);
            Line("Research Targets Heading", form, "英雄或定位", 20, 0.04f, 0.86f, 0.38f, 0.97f);
            formInfo = Line("Research Cost And Duration", form, "", 19, 0.41f, 0.58f, 0.96f, 0.96f);
            for (int i = 0; i < targetRows.Length; i++)
            {
                int row = i;
                float y = 0.83f - i * 0.091f;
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
            switchCoach = ButtonAt("Select MOBA Research Coach", form, "换教练", 0.41f, 0.043f, 0.585f, 0.145f, ChangeCoach);
            start = ButtonAt("Start MOBA Research", form, "开始研发", 0.60f, 0.043f, 0.955f, 0.145f, Start);

            resultInfo = Line("Research Project Details", results, "", 21, 0.06f, 0.36f, 0.94f, 0.97f);
            priorProject = ButtonAt("Previous Research Project", results, "上一项", 0.06f, 0.20f, 0.30f, 0.315f,
                () => { projectIndex--; ResetConfirmation(); Refresh(); });
            nextProject = ButtonAt("Next Research Project", results, "下一项", 0.32f, 0.20f, 0.56f, 0.315f,
                () => { projectIndex++; ResetConfirmation(); Refresh(); });
            discard = ButtonAt("Discard MOBA Research", results, "放弃成果", 0.42f, 0.043f, 0.66f, 0.15f, Discard);
            learn = ButtonAt("Learn MOBA Research", results, "学习技巧", 0.68f, 0.043f, 0.94f, 0.15f, Learn);

            mastered = Line("Research Mastery Capacity", skills, "", 19, 0.06f, 0.83f, 0.94f, 0.96f);
            for (int i = 0; i < skillRows.Length; i++)
            {
                int row = i;
                float y = 0.79f - i * 0.13f;
                skillRows[i] = ButtonAt($"Mastered Skill {i}", skills, "", 0.06f, y - 0.10f, 0.94f, y, () =>
                {
                    selectedSkill = skillPage * skillRows.Length + row;
                    ResetConfirmation();
                    Refresh();
                });
            }
            ButtonAt("Previous Mastered Skills", skills, "上一页", 0.06f, 0.16f, 0.47f, 0.25f,
                () => MoveSkillPage(-1));
            ButtonAt("Next Mastered Skills", skills, "下一页", 0.50f, 0.16f, 0.94f, 0.25f,
                () => MoveSkillPage(1));
            forget = ButtonAt("Forget MOBA Skill", skills, "遗忘所选技巧", 0.12f, 0.04f, 0.88f, 0.135f, Forget);
            feedback = Line("MOBA Research Feedback", panel, "", 18, 0.037f, 0.024f, 0.966f, 0.12f);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay, int? projectId = null)
        {
            league = state;
            day = currentDay.Date;
            members = league.AllPlayerMembers.ToArray();
            var result = state.MobaResearch.Projects.FirstOrDefault(project => project.Id == projectId);
            memberIndex = Math.Max(0, Array.FindIndex(members, member => member.Id == result?.MemberId));
            targets = Enumerable.Range(1, 6).Select(role => -role)
                .Concat(league.DevelopmentRules.Champions.Select(hero => hero.Id)).ToArray();
            target = targets[0];
            page = skillPage = projectIndex = coachIndex = 0;
            typeIndex = selectedSkill = -1;
            level = 1;
            showingResults = projectId.HasValue;
            ResetConfirmation();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Refresh();
            if (result != null && Array.IndexOf(projects, result) >= 0)
            {
                projectIndex = Array.IndexOf(projects, result);
                Refresh();
            }
        }

        internal void Close() => root.gameObject.SetActive(false);

        private Member CurrentMember => members[memberIndex];
        private Research.Project CurrentProject => projectIndex < projects.Length ? projects[projectIndex] : null;

        private void Refresh()
        {
            members = league.AllPlayerMembers.ToArray();
            var member = CurrentMember;
            memberLabel.text = member.Draft.PlayerIdentity.Nickname;
            form.gameObject.SetActive(!showingResults);
            results.gameObject.SetActive(showingResults);
            Mark(tabs[0], !showingResults);
            Mark(tabs[1], showingResults);
            RefreshForm(member);
            RefreshProjects(member);
            RefreshMastered(member);
        }

        private void RefreshForm(Member member)
        {
            int days = Research.Days(level), cost = Research.Cost(level);
            coaches = league.CoachesOn(day).ToArray();
            coachIndex = Math.Clamp(coachIndex, 0, Math.Max(0, coaches.Length - 1));
            string coach = coaches.Length == 0 ? "尚无教练" : coaches[coachIndex].Staff.Name;
            switchCoach.gameObject.SetActive(coaches.Length > 1);
            formInfo.text = $"{TargetName(target)}\n{league.Communication.HeroUnderstanding(member.Id, target)} 理解可用 · 消耗 {cost}\n{days} 天 · {Research.RequiredStars(level):0.#} 星门槛\n指导教练 {coach}";
            for (int i = 0; i < targetRows.Length; i++)
            {
                int position = page * targetRows.Length + i;
                var row = targetRows[i];
                bool visible = position < targets.Length;
                row.gameObject.SetActive(visible);
                if (visible)
                {
                    int item = targets[position];
                    Caption(row).text = $"{TargetName(item)}  {league.Communication.HeroUnderstanding(member.Id, item)}";
                    Mark(row, item == target);
                }
            }
            priorTarget.interactable = page > 0;
            nextTarget.interactable = (page + 1) * targetRows.Length < targets.Length;
            for (int i = 0; i < levelRows.Length; i++)
            {
                levelRows[i].gameObject.SetActive(target > 0 || i < 3);
                Mark(levelRows[i], i + 1 == level);
            }
            types = league.MobaResearch.SkillTypes(target).ToArray();
            for (int i = 0; i < typeRows.Length; i++)
            {
                typeRows[i].gameObject.SetActive(i < types.Length);
                if (i < types.Length)
                {
                    Caption(typeRows[i]).text = SkillTypeName(types[i]);
                    Mark(typeRows[i], i == typeIndex);
                }
            }
            string blocker = typeIndex < 0 ? "请选择技巧类型。" :
                league.MobaResearch.StartBlocker(member.Id, target, types[typeIndex], level);
            start.interactable = blocker.Length == 0;
            if (!showingResults && !confirmForget && feedback.text.Length == 0)
                feedback.text = blocker;
        }

        private void RefreshProjects(Member member)
        {
            projects = league.MobaResearch.Projects.Where(project => project.MemberId == member.Id).Reverse().ToArray();
            projectIndex = Math.Clamp(projectIndex, 0, Math.Max(0, projects.Length - 1));
            var project = CurrentProject;
            priorProject.interactable = projectIndex > 0;
            nextProject.interactable = projectIndex + 1 < projects.Length;
            string blocker = project?.Status == State.Ready ? league.MobaResearch.LearnBlocker(project.Id) : "";
            learn.gameObject.SetActive(project?.Status == State.Ready);
            learn.interactable = blocker.Length == 0;
            discard.gameObject.SetActive(project?.Status == State.Ready);
            Caption(discard).text = confirmDiscard ? "确认放弃" : "放弃成果";
            if (project == null)
                resultInfo.text = "该选手暂无研发项目。";
            else
            {
                string skill = project.Status == State.Running ? SkillTypeName(project.Skill.Type) :
                    localize(league.DevelopmentRules.GetSkillNameKey(project.Skill.EffectId));
                resultInfo.text = $"{TargetName(project.Target)} · {project.Skill.Stars} 星 · {skill}\n{StatusName(project.Status)} · {project.DueOn:yyyy-MM-dd}\n{project.CoachName}\n{blocker}";
            }
        }

        private void RefreshMastered(Member member)
        {
            var development = member.Draft.Development;
            var entries = development.Skills;
            mastered.text = $"已掌握 · 技巧容量 {development.SkillCost:0.#}/{development.Capacity}";
            for (int i = 0; i < skillRows.Length; i++)
            {
                var row = skillRows[i];
                int index = skillPage * skillRows.Length + i;
                row.gameObject.SetActive(index < entries.Count);
                if (index >= entries.Count)
                    continue;
                var skill = entries[index];
                int scope = skill.HeroId > 0 ? skill.HeroId : -Array.IndexOf(RoleKeys, skill.Character);
                Caption(row).text = $"{skill.Stars}★ {TargetName(scope)} · {localize(league.DevelopmentRules.GetSkillNameKey(skill.EffectId))}";
                Mark(row, index == selectedSkill);
            }
            forget.interactable = selectedSkill >= 0;
            Caption(forget).text = confirmForget ? "确认遗忘" : "遗忘所选技巧";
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

        private void ChangeCoach()
        {
            if (coaches.Length <= 1)
                return;
            coachIndex = (coachIndex + 1) % coaches.Length;
            Refresh();
        }

        private void Start()
        {
            if (coaches.Length == 0 || typeIndex < 0 || typeIndex >= types.Length)
                return;
            if (!league.MobaResearch.TryStartWithCoach(CurrentMember.Id, target, types[typeIndex], level, day,
                coaches[coachIndex].Staff.Id, out string error))
            {
                feedback.text = error;
                return;
            }
            projectIndex = 0;
            Switch(true);
            changed();
        }

        private void Learn()
        {
            if (CurrentProject == null || !league.MobaResearch.TryLearn(CurrentProject.Id, out _))
                return;
            ResetConfirmation();
            feedback.text = "已学会，可在该技巧适用英雄的 BP 中使用。";
            changed();
            Refresh();
        }

        private void Discard()
        {
            if (CurrentProject == null)
                return;
            if (!confirmDiscard)
                confirmDiscard = true;
            else if (league.MobaResearch.TryDiscard(CurrentProject.Id))
            {
                ResetConfirmation();
                changed();
            }
            Refresh();
        }

        private void Forget()
        {
            if (!confirmForget)
                confirmForget = true;
            else if (league.MobaResearch.TryForget(CurrentMember.Id, selectedSkill))
            {
                selectedSkill = -1;
                MoveSkillPage(0);
                changed();
            }
            Refresh();
        }

        private void ResetConfirmation()
        {
            confirmForget = confirmDiscard = false;
            feedback.text = "";
        }

        private string TargetName(int id) => id < 0 && id >= -6 ? $"{Roles[-id]}类" :
            league.DevelopmentRules.ContainsChampion(id) ? localize(league.DevelopmentRules.GetChampion(id).NameKey) : "通用";
        private static string SkillTypeName(string type) => type switch
        {
            "MeleeAttack" => "近战", "Dart" => "突袭", "RemotePoke" => "远程消耗", "Protect" => "保护",
            _ => "通用"
        };
        private static string StatusName(State status) => status switch
        {
            State.Running => "研发中", State.Ready => "待学习", State.Learned => "已学习",
            State.Discarded => "已放弃", State.Interrupted => "已中断", _ => ""
        };
        private static Text Caption(Button button) => button.GetComponentInChildren<Text>(true);
        private static void Mark(Button button, bool selected) => button.image.color = selected ? Selected : Normal;
        private static RectTransform Pane(string name, Transform parent, float x0, float y0, float x1, float y1, Color color)
        {
            var rect = Rect(name, parent, new Vector2(x0, y0), new Vector2(x1, y1));
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }
    }
}
