using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Research = ESportsClub.Club.LegacyOpeningMobaResearch;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaResearchView
    {
        private readonly List<RectTransform> forgetRows = new();
        private readonly HashSet<int> selectedForRemoval = new();
        private Toggle allSkills;
        private bool verifyingRemoval;

        private Research.Project replacement;
        private bool returnToMail;
        private LegacyStarterRoster.HeroSkill[] shownSkills;

        internal void MakeRoom(Research.Project project) => OpenRemoval(project, returnToMail: true);

        private void OpenForget() => OpenRemoval(null, returnToMail: false);

        private void LeaveForget(bool learned)
        {
            if (!forgetView.gameObject.activeInHierarchy)
                return;
            var project = replacement;
            replacement = null;
            if (returnToMail)
            {
                close();
                return;
            }
            if (project == null || !SelectProjectOwner(project))
                ShowOverview();
            else if (learned)
                ShowLearnedSkill(project);
            else
            {
                forgetView.gameObject.SetActive(false);
                if (!CurrentMember.Draft.Development.Skills.SequenceEqual(shownSkills))
                {
                    selectedSkill = -1;
                    skillPage = 0;
                }
                ShowReview(project);
            }
        }

        private void OpenRemoval(Research.Project project, bool returnToMail)
        {
            if (!IsOpen || members.Length == 0)
                return;
            if ((project != null || returnToMail) &&
                (!league.MobaResearch.CanMakeRoom(project) || !SelectProjectOwner(project)))
                return;
            replacement = project;
            this.returnToMail = returnToMail;
            if (deletion == null)
            {
                deletion = new LegacyOpeningResearchForm(original, font, "moba_skill_forget", "Original Skill Removal",
                    new[] { "Player", "Skill" }, ForgetSelected, () => LeaveForget(false));
                allSkills = deletion[1].Find("Toggle").GetComponent<Toggle>();
                allSkills.transform.Find("Button").gameObject.SetActive(false);
                allSkills.transform.SetAsLastSibling();
                allSkills.gameObject.AddComponent<Image>().color = Color.clear;
                allSkills.onValueChanged.AddListener(check =>
                {
                    selectedForRemoval.Clear();
                    if (check)
                        selectedForRemoval.UnionWith(Enumerable.Range(0, shownSkills.Length));
                    RefreshRemoval();
                });
                var template = deletion[1].Find("Row1/Skill");
                template.gameObject.SetActive(false);
                deletion[1].Find("Warning1").gameObject.SetActive(false);
            }
            overview.gameObject.SetActive(false);
            ShowOriginal();
            string heading = project == null ? Localize("选择选手", "Select a player") :
                Localize("待学习 · ", "To learn · ") + TargetName(project.Target) + " · " +
                localize(league.DevelopmentRules.GetSkillNameKey(project.Skill.EffectId)) + $"  {project.Skill.Stars}★";
            deletion.Begin(project == null ? Localize("技巧遗忘", "Forget skills") : Localize("技巧替换", "Replace skills"), heading,
                Localize("选择要遗忘的英雄技巧", "Select skills to forget"));
            CopyText(allSkills.transform, "Label", Localize("全选", "All"));
            CopyText(deletion[1], "No", Localize("该选手暂无技巧", "This player has no skills."));
            ForgetPlayer(memberIndex);
        }

        private void ForgetPlayer(int index)
        {
            memberIndex = index;
            selectedForRemoval.Clear();
            sidebar.Show(league, day, CurrentMember);
            if (replacement != null)
                deletion.ShowPlayers(new[] { CurrentMember }, 0, _ => { }, null);
            else
                deletion.ShowPlayers(members, index, ForgetPlayer, null);
            var skills = CurrentMember.Draft.Development.Skills;
            shownSkills = skills.ToArray();
            int equipped = league.PreparedMobaDraft?.PickForMember(CurrentMember.Id)?.SkillIndex ?? 0;
            for (int i = 0; i < skills.Count; i++)
            {
                int selected = i;
                if (i == forgetRows.Count)
                {
                    var list = deletion[1].Find("Row1");
                    var card = Clone(list.Find("Skill"), list, "Mark Skill " + i);
                    card.anchoredPosition = new Vector2(29 + 329 * (i % 3), -23 - 108 * (i / 3));
                    Wire(card, card.name, () =>
                    {
                        if (!selectedForRemoval.Add(selected))
                            selectedForRemoval.Remove(selected);
                        RefreshRemoval();
                    });
                    // The original Forget badge occupies the middle of the card's bottom strip.
                    Label("Capacity Cost", card, font, "", 16, Vector2.zero, new Vector2(.32f, .31f));
                    Label("Equipped Skill", card, font, "", 16, new Vector2(.68f, 0), new Vector2(1, .31f));
                    forgetRows.Add(card);
                }
                var item = forgetRows[i];
                RenderSkill(item, skills[i]);
                float points = league.MobaResearch.SkillPoints(skills[i]);
                CopyText(item, "Capacity Cost", Localize($"{points:0.##} 点", points == 1 ? "1 pt" : $"{points:0.##} pts"));
                CopyText(item, "Equipped Skill", equipped == i + 1 ? Localize("本局已选", "Equipped") : "");
                CopyText(item, "Select/Image (1)/Text", Localize("遗忘", "Forget"));
            }
            for (int i = skills.Count; i < forgetRows.Count; i++)
                forgetRows[i].gameObject.SetActive(false);
            deletion[1].Find("No").gameObject.SetActive(skills.Count == 0);
            deletion.SetRowHeight(1, 74 + Math.Max(1, (skills.Count + 2) / 3) * 108);
            RefreshRemoval();
        }

        private void RefreshRemoval()
        {
            verifyingRemoval = false;
            var model = league.MobaResearch;
            float cost = selectedForRemoval.Sum(i => model.SkillPoints(shownSkills[i]));
            int count = selectedForRemoval.Count;
            for (int i = 0; i < shownSkills.Length; i++)
                forgetRows[i].Find("Select").gameObject.SetActive(selectedForRemoval.Contains(i));
            allSkills.interactable = shownSkills.Length > 0;
            allSkills.SetIsOnWithoutNotify(count > 0 && count == shownSkills.Length);
            deletion.Confirm.interactable = count > 0 && league.RunningMobaDraft == null;
            if (replacement != null)
            {
                var data = CurrentMember.Draft.Development;
                float required = data.SkillCost + model.SkillPoints(replacement.Skill) - data.Capacity;
                deletion.Confirm.interactable &= model.CanMakeRoom(replacement) && cost >= required;
                CopyText(deletion.Confirm.transform, "Text", Localize("遗忘并学习", "Replace"));
                SetValue(deletion.Note, Localize($"需释放 {required:0.##} 点容量，已选 {cost:0.##} 点",
                    $"Capacity needed: {required:0.##} · Selected: {cost:0.##}"));
                return;
            }
            CopyText(deletion.Confirm.transform, "Text", Localize("确定", "Confirm"));
            SetValue(deletion.Note, Localize($"已选 {count} 项，释放 {cost:0.##} 点容量",
                $"Selected {count} · Capacity freed {cost:0.##}"));
        }

        private void ForgetSelected()
        {
            if (!deletion.Confirm.isActiveAndEnabled || !deletion.Confirm.IsInteractable() || selectedForRemoval.Count == 0)
                return;
            int id = CurrentMember.Id;
            if (!verifyingRemoval)
            {
                verifyingRemoval = true;
                int choice = league.PreparedMobaDraft?.PickForMember(id)?.SkillIndex ?? 0;
                bool equipped = selectedForRemoval.Contains(choice - 1);
                string warning = replacement == null
                    ? Localize("遗忘后无法撤销，是否继续？", "Forget these skills? This cannot be undone.")
                    : Localize("遗忘所选技巧并学习新成果，无法撤销。", "Replace these skills with the new one? This is permanent.");
                if (equipped)
                    warning = Localize("含本局已装备技巧，将自动改选可用技巧。\n", "An equipped skill will be lost. Auto-pick will run again.\n") + warning;
                SetValue(deletion.Note, warning);
                CopyText(deletion.Confirm.transform, "Text", replacement == null
                    ? Localize("确认遗忘", "Forget skills") : Localize("确认替换", "Confirm"));
                return;
            }
            deletion.Confirm.interactable = false;
            if (replacement != null)
            {
                var model = league.MobaResearch;
                if (model.Projects.Contains(replacement) &&
                    model.TryReplaceAndLearn(replacement.Id, shownSkills, selectedForRemoval.ToArray()))
                {
                    changed();
                    LeaveForget(true);
                }
                else
                {
                    verifyingRemoval = false;
                    SetValue(deletion.Note, Localize("技巧或容量已变化，请取消后重新选择。", "Skills or capacity changed. Cancel and try again."));
                }
                return;
            }
            if (league.MobaResearch.TryForgetMany(id, selectedForRemoval))
                changed();
            ShowOverview();
        }
    }
}
