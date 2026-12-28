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
        private Research.TechniqueKnowledge[] techniqueSnapshot;
        private Research.LearnedSkill[] learnedSnapshot;
        private bool confirmingRemoval;

        private void OpenRemoval()
        {
            if (CurrentMember() == null)
                return;
            overview.gameObject.SetActive(false);
            if (removal == null)
            {
                removal = new Form(original, regular, "fps_skill_forget", "FPS Skill Removal",
                    new[] { "Player", "Map", "Konwledge", "Skill" }, SubmitRemoval, ShowOverview);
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
            removal.ShowPlayers(league.AllPlayerMembers.ToArray(), memberIndex, SelectOwner, null);
            for (int i = 0; i < markAll.Length; i++)
            {
                int group = i;
                var check = markAll[i];
                int count = GroupLength(i);
                check.gameObject.SetActive(count > 0);
                check.SetIsOnWithoutNotify(count != 0 && marked[i].Count == count);
                CopyText(check.transform, "Label", Localize("全选", "All"));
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
                SetValue(removal.Note, Localize("遗忘无法撤销。", "Cannot be undone. ") + removal.Note.text);
                return;
            }
            int player = CurrentMember().Id;
            var materials = marked[0].Select(i => options[i]).GroupBy(item => (item.mapId, item.level))
                .Select(g => new Research.Knowledge
                { memberId = player, mapId = g.Key.mapId, level = g.Key.level, count = g.Count() }).ToArray();
            var techniques = marked[1].Select(i => techniqueSnapshot[i]).ToArray();
            if (Model.TryForgetSelection(player, materials, techniques, learnedSnapshot, marked[2].ToArray()))
            {
                changed();
                ShowOverview();
            }
            else
            {
                SelectOwner(memberIndex);
                SetValue(removal.Note, Localize("库存已变化，请重新选择。", "Inventory changed. Select again."));
            }
        }
    }
}
