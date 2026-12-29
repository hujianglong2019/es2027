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
        private Transform searchSlot, investigations;
        internal Action<int, int> InvestigationRequested { get; set; }

        private void BindAnalystTasks(Transform content)
        {
            content.Find("select/BtnTask").name = "Staff Analyst Tasks";
            content.Find("select/BtnAbility").name = "Staff Analyst Ability";
            searchSlot = content.Find("seek/content/Item");
            investigations = content.Find("investigate/content");
            Panel.Wire(searchSlot.Find("Empty/btnSeek"), "Start Staff Search", () =>
            {
                taskPicker?.Close();
                taskPicker = new LegacyOpeningScoutSearchView(root, profileControls, font, league, day, profileStaffId,
                    _ => { ShowAnalystTasks(true); changed(); });
            });

            // Team setup has the empty slots. Active rows use the same progress and cancel controls as transfers.
            var source = Resources.Load<GameObject>("UI/Club/analyst_tasks").transform;
            void AddTask(Transform target, string path)
            {
                var row = Panel.Clone(source.Find(path), target, "Task");
                foreach (var label in row.GetComponentsInChildren<Text>(true))
                    label.font = font;
                Panel.Place(row, 0, 0, 440, 54);
                row.Find("Left").gameObject.SetActive(false);
                var progress = row.Find("ProgressBg");
                Panel.Place(progress, 9, 45, 316, 5);
                Panel.Place(row.Find("btncancel"), 335, 10, 95, 33);
            }
            AddTask(searchSlot, "Seek/Item/Task");
            for (int i = 1; i <= LegacyOpeningScouting.Capacity; i++)
                AddTask(investigations.Find("Item" + i), "Investigate/Item/Task1/Task");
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
                var slot = investigations.Find("Item" + (i + 1));
                var empty = Panel.Copy(slot, "Empty");
                empty.text = Localize("空闲", "Empty");
                empty.gameObject.SetActive(i >= tasks.Length);
                var active = slot.Find("Task");
                active.gameObject.SetActive(i < tasks.Length);
                if (i >= tasks.Length)
                    continue;
                var task = tasks[i];
                var prospect = scouting.Prospect(task.MemberId);
                var rival = scouting.TaskRival(task.MemberId, day);
                var flag = active.Find("Nation").GetComponent<Image>();
                Panel.Place(flag.transform, 11, 9, 43, 26);
                flag.raycastTarget = false;
                var label = Panel.Copy(active, "Name");
                label.supportRichText = false;
                label.alignment = TextAnchor.MiddleLeft;
                LegacyOpeningExpenseDialog.FitLine(label, 12, 17);
                Panel.Place(label.transform, 65, 1, 258, 42);
                var link = label.GetComponent<Button>() ?? label.gameObject.AddComponent<Button>();
                link.onClick.RemoveAllListeners();
                bool available = prospect != null || rival != null;
                flag.gameObject.SetActive(available);
                label.raycastTarget = link.interactable = available && InvestigationRequested != null;
                link.targetGraphic = label;
                string player = Localize("选手已离队", "Player unavailable");
                if (available)
                {
                    var identity = prospect != null ? prospect.Player.PlayerIdentity : rival.Draft.PlayerIdentity;
                    LegacyRosterPortraits.ShowNationFlag(flag, identity.Nation);
                    player = identity.Nickname;
                    link.onClick.AddListener(() => InvestigationRequested?.Invoke(analyst, task.MemberId));
                }
                label.text = player + "\n" + Localize($"剩余 {task.Remaining} 天", LegacyOpeningScoutingView.Days(task.Remaining) + " left");
                LegacyOpeningScoutSearchView.TaskProgress(active, 1f - (float)task.Remaining / scouting.Duration);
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
