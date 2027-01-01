using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffCenterView
    {
        private LegacyOpeningScoutSearchView taskPicker;
        private GameObject stopTask;
        private Transform searchSlot;
        private Transform[] investigations;
        internal Action<int, int> InvestigationRequested { get; set; }
        internal Action SearchRequested { get; set; }

        private void BindAnalystTasks(Transform content)
        {
            content.Find("select/BtnTask").name = "Staff Analyst Tasks";
            content.Find("select/BtnAbility").name = "Staff Analyst Ability";
            searchSlot = content.Find("seek/content/Item");
            var slots = (RectTransform)content.Find("investigate/content");
            foreach (Transform placeholder in slots)
                placeholder.gameObject.SetActive(false);
            investigations = LegacyOpeningScoutSearchView.InvestigationSlots(slots, font);
            Panel.Wire(searchSlot.Find("Empty/btnSeek"), "Start Staff Search", () =>
            {
                if (SearchRequested != null)
                {
                    SearchRequested();
                    return;
                }
                taskPicker?.Close();
                taskPicker = new LegacyOpeningScoutSearchView(root, profileControls, font, league, day, profileStaffId,
                    _ =>
                    {
                        if (league.ObserverOn(profileStaffId, day) is { } current)
                        {
                            RefreshProfile(current.Staff);
                            staffDetail.SelectObserverTab(true);
                        }
                        else
                            CloseProfile();
                        changed();
                    }, fromStaff: true);
            });

            var source = Resources.Load<GameObject>("UI/Club/analyst_tasks").transform;
            var row = Panel.Clone(source.Find("Seek/Item/Task"), searchSlot, "Task");
            foreach (var label in row.GetComponentsInChildren<Text>(true))
                label.font = font;
            Panel.Place(row, 0, 0, 440, 54);
            row.Find("Left").gameObject.SetActive(false);
            Panel.Place(row.Find("ProgressBg"), 9, 45, 316, 5);
            Panel.Place(row.Find("btncancel"), 335, 10, 95, 33);
        }

        private void ShowAnalystTasks(bool employed)
        {
            var scouting = league.Scouting;
            int analyst = profileStaffId;
            var seek = employed ? scouting.CurrentSeek(analyst) : null;
            var start = searchSlot.Find("Empty/Start Staff Search").GetComponent<Button>();
            start.interactable = employed && scouting.CanSeek(analyst, day);
            start.GetComponentInChildren<Text>(true).text = Localize("搜寻选手", "Find players");
            searchSlot.Find("Empty").gameObject.SetActive(seek == null);
            var row = searchSlot.Find("Task");
            row.gameObject.SetActive(seek != null);
            if (seek != null)
            {
                string analystName = league.StaffRecruitment.ContractStaff(analyst).Name;
                int left = Math.Max(0, (seek.Start.AddDays(scouting.SeekDays) - day).Days);
                var title = Panel.Copy(row, "title");
                Panel.Place(title.transform, 12, 4, 315, 37);
                title.text = Localize($"搜寻选手 · 剩余 {left} 天", $"Player search · {LegacyOpeningScoutingView.Days(left)} left");
                LegacyOpeningScoutSearchView.TaskProgress(row, 1f - (float)left / scouting.SeekDays);
                WireStop(row, "Stop Staff Search", true, analystName,
                    () => scouting.CurrentSeek(analyst) == seek && scouting.StopSeek(analyst, day));
            }

            // Completed reports stay in the market history. Only live assignments occupy a staff slot.
            var tasks = scouting.TasksFor(day, analyst).Where(t => employed && t.Remaining > 0).ToArray();
            for (int i = 0; i < LegacyOpeningScouting.Capacity; i++)
            {
                var active = investigations[i];
                if (i >= tasks.Length)
                {
                    LegacyOpeningScoutSearchView.EmptyInvestigation(active);
                    continue;
                }
                var task = tasks[i];
                var prospect = scouting.Prospect(task.MemberId);
                var rival = scouting.TaskRival(task.MemberId, day);
                var identity = prospect != null ? prospect.Player.PlayerIdentity : rival?.Draft.PlayerIdentity;
                string player = identity?.Nickname ?? Localize("选手已离队", "Player unavailable");
                string caption = rival == null ? player : LegacyOpeningScoutingView.InvestigationName(league, rival, day);
                var label = LegacyOpeningScoutSearchView.ShowInvestigation(active, caption, identity?.Nation,
                    task.Remaining, scouting.Duration);
                var link = label.GetComponent<Button>() ?? label.gameObject.AddComponent<Button>();
                link.onClick.RemoveAllListeners();
                link.targetGraphic = label;
                label.raycastTarget = link.interactable = identity != null && InvestigationRequested != null;
                if (link.interactable)
                    link.onClick.AddListener(() => InvestigationRequested?.Invoke(analyst, task.MemberId));
                WireStop(active, "Stop Staff Investigation " + i, false, player, () =>
                    scouting.ActiveInvestigator(task.MemberId, day, prospect != null) == analyst && scouting.Cancel(task.MemberId, day));
            }
        }

        private void WireStop(Transform row, string id, bool search, string target, Func<bool> stop)
        {
            var cancel = row.Find("btncancel") ?? row.Find(id);
            Panel.Copy(cancel, "cancel").text = Localize("取消", "Cancel");
            Panel.Wire(cancel, id, () =>
            {
                if (!profileControls.interactable)
                    return;
                stopTask = LegacyOpeningScoutSearchView.ConfirmStop(root, profileControls, staffProfile.transform.localScale,
                    font, search, target, () =>
                    {
                        stopTask = null;
                        bool removed = stop();
                        ShowAnalystTasks(league.StaffRecruitment.TermsFor(profileStaffId, day).HasValue);
                        if (removed)
                            changed();
                    });
            });
        }

        private void CloseTaskOverlays()
        {
            taskPicker?.Close();
            taskPicker = null;
            if (stopTask == null)
                return;
            stopTask.SetActive(false);
            UnityEngine.Object.Destroy(stopTask);
            stopTask = null;
            profileControls.interactable = true;
        }
    }
}
