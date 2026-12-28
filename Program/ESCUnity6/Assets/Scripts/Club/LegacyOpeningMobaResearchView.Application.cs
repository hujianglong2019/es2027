using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Research = ESportsClub.Club.LegacyOpeningMobaResearch;
using State = ESportsClub.Club.LegacyOpeningMobaResearch.State;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaResearchView
    {
        private LegacyOpeningResearchForm application, deletion;
        private RectTransform projectView => application?.View;
        private RectTransform forgetView => deletion?.View;
        private readonly List<RectTransform> starOptions = new(), typesAvailable = new(), tutors = new();
        private Transform goal;
        private int applicant, subject;

        private void OpenProject(bool fromAdvice)
        {
            if (members.Length == 0)
                return;
            if (application == null)
            {
                application = new LegacyOpeningResearchForm(original, font, "moba_skill_research", "Original Research Application",
                    new[] { "Player", "Hero", "Level", "Skill", "Coach", "Summary" }, BeginResearch, ShowOverview);
                goal = application[1].Find("Row1/Hero");
                Wire(goal, "Choose Research Subject", ChooseSubject);
                CopyText(goal, "Hero/Exp", "").name = "Research Knowledge";
                application[1].Find("No").gameObject.SetActive(false);
                application[4].Find("Row1/Title").gameObject.SetActive(false);
                for (int i = 0; i < 5; i++)
                {
                    int stars = i + 1;
                    var item = Repeat(starOptions, application[2].Find("Levels"), "LevelItem", i, 155, 0);
                    item.Find("HeroIcon").GetComponent<Button>().enabled = false;
                    Wire(item, "Research Mastery " + stars, () => { level = stars; DrawApplication(); });
                }
            }
            application.Begin(Localize("技巧研发", "Skill research"), Localize("选择选手", "Select a player"),
                Localize("英雄理解选择", "Select hero knowledge"), Localize("英雄熟练度", "Hero mastery"),
                Localize("技巧", "Skill"), Localize("教练", "Coach"), Localize("总结", "Summary"));
            overview.gameObject.SetActive(false);
            coaches = league.CoachesOn(day).Select(item => item.Staff).ToArray();
            applicant = fromAdvice ? memberIndex : -1;
            subject = fromAdvice ? target : 0;
            typeIndex = -1;
            coachId = null;
            if (!fromAdvice)
                level = 1;
            DrawApplication();
        }

        private static RectTransform Repeat(List<RectTransform> items, Transform parent, string name, int index, float dx, float dy)
        {
            if (index == items.Count)
            {
                var item = index == 0 ? (RectTransform)parent.Find(name) : Clone(items[0], parent, name);
                var first = index == 0 ? item.anchoredPosition : items[0].anchoredPosition;
                item.anchoredPosition = first + new Vector2(dx * index, dy * index);
                items.Add(item);
            }
            items[index].gameObject.SetActive(true);
            return items[index];
        }

        private void PickApplicant(int index)
        {
            if (index == applicant)
                return;
            memberIndex = applicant = index;
            subject = 0;
            level = 1;
            typeIndex = -1;
            sidebar.Show(league, day, CurrentMember);
            DrawApplication();
        }

        private void ChooseSubject()
        {
            if (applicant < 0)
                return;
            picker ??= new LegacyOpeningTrainingTargets(original, font, TargetName, true);
            projectView.gameObject.SetActive(false);
            sidebar.Show(league, day, null);
            picker.Open(league, members[applicant], subject == 0 ? null : new[] { subject }, 0,
                subject == 0 ? -1 : subject, chosen =>
                {
                    subject = chosen.Single();
                    typeIndex = -1;
                    level = 1;
                    ResumeApplication();
                }, ResumeApplication);
        }

        private void ResumeApplication()
        {
            projectView.gameObject.SetActive(true);
            sidebar.Show(league, day, CurrentMember);
            DrawApplication();
        }

        private void DrawApplication()
        {
            bool picked = applicant >= 0;
            bool assigned = picked && subject != 0;
            application.ShowPlayers(members, applicant, PickApplicant,
                m => league.MobaResearch.Projects.Any(p => p.MemberId == m.Id && p.Status == State.Running));
            var choosePlayer = Localize("需要先选定一个选手", "Select a player first");
            var chooseSubject = Localize("需要先选定一个英雄或定位", "Select a hero or role first");
            DisplaySection(1, "Row1", picked, choosePlayer);
            DisplaySection(2, "Levels", assigned, chooseSubject);
            DisplaySection(3, "Row1", assigned, chooseSubject);
            DisplaySection(4, "Row1", coaches.Length > 0, Localize("暂无在任教练", "No coaches available"));
            goal.Find("Hero").gameObject.SetActive(assigned);
            goal.Find("Add").gameObject.SetActive(!assigned);
            CopyText(goal, "Add/Text", Localize("选择英雄", "Choose hero"));
            int balance = assigned ? league.Communication.HeroUnderstanding(members[applicant].Id, subject) : 0;
            if (assigned)
            {
                goal.Find("Hero/Icon").GetComponent<Image>().sprite = TargetIcon(subject);
                CopyText(goal, "Hero/Name", TargetName(subject));
                CopyText(goal, "Hero/Research Knowledge", balance.ToString());
                DrawMastery(members[applicant]);
                DrawTypes();
            }
            ShowCoaches();
            projectView.Find("Btn/cost").gameObject.SetActive(assigned);
            int cost = Research.Cost(level);
            var price = CopyText(projectView, "Btn/cost/Text", cost.ToString());
            price.color = cost <= balance ? new Color(.64f, .94f, .39f) : new Color(1, .34f, .32f);
            string reason = !picked ? choosePlayer : !assigned ? chooseSubject :
                typeIndex < 0 ? Localize("请选择技巧类型", "Select a skill type") :
                !coachId.HasValue ? Localize("请选择指导教练", "Select a coach") :
                league.MobaResearch.StartBlocker(CurrentMember.Id, subject, types[typeIndex], level);
            application.Confirm.interactable = reason.Length == 0;
            int span = Research.Days(level);
            string end = FormatDate(day.AddDays(span));
            SetValue(application.Note, reason.Length > 0 ? reason :
                Localize($"预计 {end} 完成，剩余理解 {balance - cost}", $"Finishes {end} · {balance - cost} knowledge left"));
            string summary = "";
            if (assigned)
            {
                string skill = typeIndex < 0 ? "" : SkillTypeName(types[typeIndex]);
                string mentor = coaches.FirstOrDefault(staff => staff.Id == coachId)?.Name ?? "";
                summary = $"{LegacyOpeningCommunicationView.MemberName(CurrentMember)} · {TargetName(subject)} · " +
                    $"{Mastery(level)}  {skill}  {mentor}\n" +
                    Localize($"英雄理解 {balance}，消耗 {cost}，研发 {span} 天，预计 {end} 完成。",
                        $"Knowledge {balance} · Cost {cost} · {span} " + (span == 1 ? "day" : "days") + $" · Finishes {end}");
            }
            CopyText(application[5], "Content", summary);
        }

        private void DisplaySection(int index, string content, bool show, string hint)
        {
            var section = application[index];
            section.Find(content).gameObject.SetActive(show);
            var warning = CopyText(section, "Warning1", hint);
            warning.gameObject.SetActive(!show);
        }

        private string Mastery(int stars) => Resources.Load<LegacyOpeningMobaPickSelector>(
            "UI/Club/moba_pick_preferences").MasteryName(stars);

        private void DrawMastery(Member member)
        {
            float rating = member.Draft.GetOverallRating(league.RatingMagnification) / 20f;
            for (int i = 0; i < starOptions.Count; i++)
            {
                int stars = i + 1;
                var node = starOptions[i];
                float needed = Research.RequiredStars(stars);
                bool unavailable = subject < 0 && stars > 3;
                bool locked = unavailable || rating < needed;
                node.GetComponent<Button>().interactable = !locked;
                node.Find("HeroIcon/Icon").GetComponent<Image>().sprite = TargetIcon(subject);
                node.Find("HeroIcon/TextBg").GetComponent<Image>().color = LegacyOpeningMobaPickSelector.MasteryColor(stars);
                node.Find("HeroIcon/Bg/select").gameObject.SetActive(level == stars);
                CopyText(node, "HeroIcon/TextLevel", Mastery(stars));
                node.Find("Lock").gameObject.SetActive(locked);
                CopyText(node, "Lock/Text", unavailable ? Localize("定位最高 3 级", "Role cap 3") :
                    Localize($"需要{needed:0.#}星选手", $"Needs {needed:0.#}★"));
            }
        }

        private void DrawTypes()
        {
            types = league.MobaResearch.SkillTypes(subject).ToArray();
            for (int i = 0; i < types.Length; i++)
            {
                int slot = i;
                var row = Repeat(typesAvailable, application[3].Find("Row1"), "Skill", i, 127, 0);
                Wire(row, "Research Category " + i, () => { typeIndex = slot; DrawApplication(); });
                row.Find("Select").gameObject.SetActive(typeIndex == i);
                row.Find("Item/Type").GetComponent<Image>().sprite = assets.SkillTypeIcon(types[i]);
                CopyText(row, "Item/Name", Localize(SkillTypeName(types[i]) + "系", SkillTypeName(types[i])));
            }
            for (int i = types.Length; i < typesAvailable.Count; i++)
                typesAvailable[i].gameObject.SetActive(false);
        }

        private void ShowCoaches()
        {
            for (int i = 0; i < coaches.Length; i++)
            {
                var staff = coaches[i];
                var row = Repeat(tutors, application[4].Find("Row1"), "Coach", i, 105, 0);
                row.Find("Bg").GetComponent<Button>().enabled = false;
                Wire(row, "Research Guide " + i, () => { coachId = staff.Id; DrawApplication(); });
                row.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(staff.Portrait);
                CopyText(row, "Head/Name", staff.Name);
                row.Find("Select").gameObject.SetActive(staff.Id == coachId);
                row.Find("busy").gameObject.SetActive(false);
            }
            for (int i = coaches.Length; i < tutors.Count; i++)
                tutors[i].gameObject.SetActive(false);
        }

        private void BeginResearch()
        {
            if (!application.Confirm.isActiveAndEnabled || !application.Confirm.IsInteractable() || applicant != memberIndex ||
                !coachId.HasValue || typeIndex < 0 || typeIndex >= types.Length)
                return;
            application.Confirm.interactable = false;
            if (!league.MobaResearch.TryStartWithCoach(CurrentMember.Id, subject, types[typeIndex], level, day, coachId, out string issue))
            {
                DrawApplication();
                SetValue(application.Note, issue);
                return;
            }
            target = subject;
            page = Math.Max(0, Array.IndexOf(targets, target)) / targetRows.Length;
            changed();
            ShowOverview();
        }
    }
}
