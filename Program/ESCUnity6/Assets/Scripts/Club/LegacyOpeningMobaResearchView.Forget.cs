using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaResearchView
    {
        private readonly List<RectTransform> forgetRows = new();
        private readonly HashSet<int> selectedForRemoval = new();
        private Toggle allSkills;
        private bool verifyingRemoval;

        private LegacyOpeningMobaResearch.Project mailReward;
        private LegacyStarterRoster.HeroSkill[] shownSkills;

        internal void MakeRoom(LegacyOpeningMobaResearch.Project project)
        {
            if (!league.MobaResearch.CanMakeRoom(project))
                return;
            memberIndex = Array.FindIndex(members, entry => entry.Id == project.MemberId);
            if (memberIndex < 0)
                return;
            mailReward = project;
            OpenForget();
        }

        private void LeaveForget()
        {
            if (mailReward != null)
                close();
            else
                ShowOverview();
        }

        private void OpenForget()
        {
            if (members.Length == 0)
                return;
            if (deletion == null)
            {
                deletion = new LegacyOpeningResearchForm(original, font, "moba_skill_forget", "Original Skill Removal",
                    new[] { "Player", "Skill" }, ForgetSelected, LeaveForget);
                allSkills = deletion[1].Find("Toggle").GetComponent<Toggle>();
                allSkills.transform.Find("Button").gameObject.SetActive(false);
                allSkills.transform.SetAsLastSibling();
                allSkills.gameObject.AddComponent<Image>().color = Color.clear;
                allSkills.onValueChanged.AddListener(check =>
                {
                    selectedForRemoval.Clear();
                    if (check)
                        selectedForRemoval.UnionWith(Enumerable.Range(0, CurrentMember.Draft.Development.Skills.Count));
                    RefreshRemoval();
                });
                var template = deletion[1].Find("Row1/Skill");
                template.gameObject.SetActive(false);
                deletion[1].Find("Warning1").gameObject.SetActive(false);
            }
            overview.gameObject.SetActive(false);
            deletion.Begin(Localize("技巧遗忘", "Forget skills"), Localize("选择选手", "Select a player"),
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
            if (mailReward != null)
                deletion.ShowPlayers(new[] { CurrentMember }, 0, _ => { }, null);
            else
                deletion.ShowPlayers(members, index, ForgetPlayer, null);
            var skills = CurrentMember.Draft.Development.Skills;
            shownSkills = skills.ToArray();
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
                    forgetRows.Add(card);
                }
                var item = forgetRows[i];
                RenderSkill(item, skills[i]);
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
            var skills = CurrentMember.Draft.Development.Skills;
            float cost = selectedForRemoval.Sum(i => league.MobaResearch.SkillPoints(skills[i]));
            int count = selectedForRemoval.Count;
            for (int i = 0; i < skills.Count; i++)
                forgetRows[i].Find("Select").gameObject.SetActive(selectedForRemoval.Contains(i));
            allSkills.interactable = skills.Count > 0;
            allSkills.SetIsOnWithoutNotify(count > 0 && count == skills.Count);
            deletion.Confirm.interactable = count > 0 && league.RunningMobaDraft == null;
            if (mailReward != null)
            {
                var model = league.MobaResearch;
                var data = CurrentMember.Draft.Development;
                float required = data.SkillCost + model.SkillPoints(mailReward.Skill) - data.Capacity;
                deletion.Confirm.interactable &= model.CanMakeRoom(mailReward) && cost >= required;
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
                SetValue(deletion.Note, equipped
                    ? Localize("包括本局已装备技巧。遗忘后将自动重选，无法撤销。",
                        "Includes an equipped skill. The game will reselect if possible. This cannot be undone.")
                    : Localize("遗忘后无法撤销，是否继续？", "Forgetting these skills is permanent. Continue?"));
                CopyText(deletion.Confirm.transform, "Text", mailReward == null
                    ? Localize("确认遗忘", "Forget skills") : Localize("确认替换", "Confirm"));
                if (mailReward != null)
                    SetValue(deletion.Note, Localize("遗忘所选技巧并学习新成果，无法撤销。", "Forget the selected skills and learn the new one? This cannot be undone."));
                return;
            }
            deletion.Confirm.interactable = false;
            if (mailReward != null)
            {
                if (league.MobaResearch.TryReplaceAndLearn(mailReward.Id, shownSkills, selectedForRemoval.ToArray()))
                {
                    changed();
                    LeaveForget();
                }
                else
                {
                    ForgetPlayer(memberIndex);
                    SetValue(deletion.Note, Localize("技巧或容量已变化，请返回邮件重新选择。", "Skills or capacity changed. Reopen the mail."));
                }
                return;
            }
            if (league.MobaResearch.TryForgetMany(id, selectedForRemoval))
                changed();
            ShowOverview();
        }
    }
}
