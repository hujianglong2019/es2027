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
        private Form removal;
        private readonly Toggle[] markAll = new Toggle[3];
        private readonly HashSet<int>[] marked = { new(), new(), new() };
        private Research.Knowledge[] mapSnapshot;
        private Research.TechniqueKnowledge[] techniqueSnapshot;
        private Research.LearnedSkill[] learnedSnapshot;
        private bool confirmingRemoval;

        private readonly Action leaveResearch;
        private Research.Project mailReward;

        internal void MakeRoom(Research.Project project)
        {
            if (!Model.CanMakeRoom(project))
                return;
            memberIndex = Array.FindIndex(league.AllPlayerMembers.ToArray(), member => member.Id == project.memberId);
            if (memberIndex < 0)
                return;
            mailReward = project;
            OpenRemoval();
        }

        private void LeaveRemoval()
        {
            if (mailReward != null)
                leaveResearch();
            else
                ShowOverview();
        }

        private void OpenRemoval()
        {
            if (CurrentMember() == null)
                return;
            overview.gameObject.SetActive(false);
            if (removal == null)
            {
                removal = new Form(original, regular, "fps_skill_forget", "FPS Skill Removal",
                    new[] { "Player", "Map", "Konwledge", "Skill" }, SubmitRemoval, LeaveRemoval);
                for (int i = 0; i < 3; i++)
                {
                    int group = i;
                    var toggle = removal[i + 1].Find("Toggle").GetComponent<Toggle>();
                    markAll[i] = toggle;
                    toggle.transform.SetAsLastSibling();
                    toggle.gameObject.AddComponent<Image>().color = Color.clear;
                    toggle.onValueChanged.AddListener(check =>
                    {
                        marked[group].Clear();
                        if (check)
                            marked[group].UnionWith(Enumerable.Range(0, GroupLength(group)));
                        RefreshRemoval();
                    });
                }
            }
            removal.Begin(Localize("技巧遗忘", "Forget skills"), Localize("选择选手", "Select a player"),
                Localize("选择地图理解", "Select map knowledge"), Localize("选择技巧理解", "Select techniques"),
                Localize("选择技巧", "Select learned skills"));
            SelectOwner(memberIndex);
        }

        private void SelectOwner(int index)
        {
            SelectPlayer(index);
            int player = CurrentMember().Id;
            options = MaterialCards(player);
            mapSnapshot = mailReward is { IsSkill: false } ? Model.MapMaterials(player).ToArray() : null;
            techniqueSnapshot = Model.TechniqueMaterials(player).ToArray();
            learnedSnapshot = Model.Learned(player).ToArray();
            foreach (var selection in marked)
                selection.Clear();
            RefreshRemoval();
        }

        private int GroupLength(int group) => group == 0 ? options.Length :
            group == 1 ? techniqueSnapshot.Length : learnedSnapshot.Length;

        private void RefreshRemoval()
        {
            confirmingRemoval = false;
            if (mailReward != null)
                removal.ShowPlayers(new[] { CurrentMember() }, 0, _ => { }, null);
            else
                removal.ShowPlayers(league.AllPlayerMembers.ToArray(), memberIndex, SelectOwner, null);
            for (int i = 0; i < markAll.Length; i++)
            {
                int group = i;
                var check = markAll[i];
                int count = GroupLength(i);
                check.gameObject.SetActive(count > 0);
                check.SetIsOnWithoutNotify(count != 0 && marked[i].Count == count);
                CopyText(check.transform, "Label", group == 0 && mapSnapshot != null && mapSnapshot.Sum(m => (long)m.count) > count
                    ? Localize("全选当前列表", "All shown") : Localize("全选", "All"));
                Grid(removal[i + 1], count, (card, index) =>
                {
                    Wire(card, $"FPS Forget Entry {group} {index}", () =>
                    {
                        if (!marked[group].Add(index))
                            marked[group].Remove(index);
                        RefreshRemoval();
                    });
                    bool selected = marked[group].Contains(index);
                    if (group == 0)
                    {
                        var item = options[index];
                        SelectableIcon(card, planImages[item.mapId], Research.MapName(item.mapId), selected, item.level);
                    }
                    else if (group == 1)
                    {
                        var item = techniqueSnapshot[index];
                        SelectableIcon(card, TechniqueIcon(item.knowledgeId), Research.TechniqueName(item.knowledgeId), selected);
                        CopyText(card, "Icon/LVBG/LV", "×" + item.count);
                    }
                    else
                    {
                        DrawSkill(card, learnedSnapshot[index]);
                        card.Find("Select").gameObject.SetActive(selected);
                    }
                });
            }
            if (mailReward != null)
            {
                bool skill = mailReward.IsSkill;
                int player = mailReward.memberId;
                removal.SetRows(skill ? 0 : Rows(removal[1], options.Length, ""), 0,
                    skill ? Rows(removal[3], learnedSnapshot.Length, "") : 0);
                long needed = skill ? Model.UsedSkillCapacity(player) + Research.SkillCost(mailReward.level) - Model.SkillCapacity(player)
                    : Model.KnowledgeCount(player) + 1 - Research.Capacity;
                int freed = skill ? marked[2].Sum(i => Research.SkillCost(Research.SkillLevel(learnedSnapshot[i].skillId)))
                    : marked[0].Count;
                removal.Confirm.interactable = Model.CanMakeRoom(mailReward) && freed >= needed;
                SetValue(removal.Note, skill
                    ? Localize($"需释放 {needed} 点容量，已选 {freed} 点", $"Capacity needed: {needed} · Selected: {freed}")
                    : Localize($"至少遗忘 {needed} 份地图理解，已选 {freed} 份", $"Forget at least {needed} · Selected {freed}"));
                SetCaption(removal.Confirm, "遗忘并领取", "Replace");
                return;
            }
            removal.SetRows(Rows(removal[1], options.Length, Localize("暂无地图理解", "No map knowledge")),
                Rows(removal[2], techniqueSnapshot.Length, Localize("暂无技巧理解", "No techniques")),
                Rows(removal[3], learnedSnapshot.Length, Localize("暂无技巧", "No learned skills")));
            long techniques = marked[1].Sum(i => (long)techniqueSnapshot[i].count);
            int maps = marked[0].Count, skills = marked[2].Count;
            removal.Confirm.interactable = maps + techniques + skills > 0;
            SetValue(removal.Note, Localize($"地图理解 {maps} 份 · 技巧理解 {techniques} 份 · 技巧 {skills} 项",
                $"Maps × {maps} · Techniques × {techniques} · Skills × {skills}"));
            SetCaption(removal.Confirm, "遗忘", "Forget");
        }

        private void SubmitRemoval()
        {
            if (!removal.View.gameObject.activeInHierarchy || !removal.Confirm.IsInteractable())
                return;
            if (!confirmingRemoval)
            {
                confirmingRemoval = true;
                SetCaption(removal.Confirm, "确认遗忘", "Confirm");
                if (mapSnapshot != null)
                {
                    int count = marked[0].Count;
                    long after = mapSnapshot.Sum(m => (long)m.count) - count + 1;
                    SetValue(removal.Note, Localize($"永久遗忘 {count} 份，领取 1 份后持有 {after}/{Research.Capacity}。",
                        $"Permanently forget {count} and claim 1? {after}/{Research.Capacity} left."));
                    return;
                }
                SetValue(removal.Note, mailReward == null
                    ? Localize("遗忘无法撤销。", "Cannot be undone. ") + removal.Note.text
                    : Localize("遗忘所选内容并领取新成果，无法撤销。", "Forget the selection and claim the result? This cannot be undone."));
                return;
            }
            int player = CurrentMember().Id;
            var materials = marked[0].Select(i => options[i]).GroupBy(item => (item.mapId, item.level))
                .Select(g => new Research.Knowledge
                { memberId = player, mapId = g.Key.mapId, level = g.Key.level, count = g.Count() }).ToArray();
            var techniques = marked[1].Select(i => techniqueSnapshot[i]).ToArray();
            bool applied = mailReward == null
                ? Model.TryForgetSelection(player, materials, techniques, learnedSnapshot, marked[2].ToArray())
                : Model.TryReplaceAndClaim(mailReward.id, learnedSnapshot, marked[2].ToArray(), materials, mapSnapshot);
            if (applied)
            {
                changed();
                LeaveRemoval();
            }
            else
            {
                SelectOwner(memberIndex);
                SetValue(removal.Note, Localize("库存已变化，请重新选择。", "Inventory changed. Select again."));
            }
        }
    }
}
