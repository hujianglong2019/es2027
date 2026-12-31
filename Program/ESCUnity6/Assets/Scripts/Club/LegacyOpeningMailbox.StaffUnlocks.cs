using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;
using Unlock = ESportsClub.Club.LegacyOpeningStaffRecruitment.Unlock;
using Method = ESportsClub.Club.LegacyOpeningStaffRecruitment.Method;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private RectTransform unlockPaper;
        internal event Action<Method> UnlockStaffRequested;

        private void HideStaffUnlock()
        {
            if (unlockPaper == null) return;
            unlockPaper.gameObject.SetActive(false);
            Destroy(unlockPaper.gameObject);
            unlockPaper = null;
        }

        internal void RefreshStaffUnlock()
        {
            if (showingSocial?.StaffUnlock is not { } notice || unlockPaper == null) return;
            HideStaffUnlock();
            ShowStaffUnlock(notice);
        }

        private void ShowStaffUnlock(Unlock notice)
        {
            var paper = unlockPaper = CreateMailPaper("Staff Unlock Letter");
            bool seats = notice.methodId == 0;
            var scroll = CreateClubLetterScroll(paper, seats ? "staff_position" : "staff_recruit",
                seats ? "Content_StaffPositionUnlock" : "Content_StaffRecruitUnlock");
            var content = scroll.content;
            content.sizeDelta = new Vector2(1055, seats ? 390 : 260);
            bool coach = notice.role == Role.Coach;
            string job = coach
                ? Localize("教练可以指导特训、提供训练计划并组织团建。", "Coaches guide training, provide plans and lead team activities.")
                : Localize("分析师可以考察选手的能力与潜力。", "Analysts scout players and assess their potential.");
            string description = seats
                ? coach ? Localize("可以招募更多教练了。", "You can now hire another coach.")
                        : Localize("可以招募更多分析师了。", "You can now hire more analysts.")
                : coach ? Localize("已解锁新的教练招聘方式。", "A new coach recruitment method is available.")
                        : Localize("已解锁新的分析师招聘方式。", "A new analyst recruitment method is available.");
            var intro = ClubLetterText(content, "content", description + "\n" + job);
            PlaceLetterRow(intro.rectTransform, 3, 90);
            intro.alignment = TextAnchor.MiddleLeft;
            intro.resizeTextMaxSize = intro.fontSize = 20;
            if (seats)
                ShowUnlockedSeats(content, notice);
            else
                ShowUnlockedMethod(content, notice);

            Button confirm = null;
            confirm = CreateFinanceMailConfirmation(paper, "Acknowledge Social Mail", () =>
            {
                if (paper != unlockPaper || showingSocial?.StaffUnlock != notice || !notice.Confirm()) return;
                Mark();
                SocialNoticeChanged?.Invoke();
            });
            Mark();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.verticalNormalizedPosition = 1;

            void Mark()
            {
                SetFinanceMailConfirmation(confirm, notice.Pending);
                confirm.name = notice.Pending ? "Acknowledge Social Mail" : "Acknowledged Staff Unlock";
                socialGroups[showingSocial.Key].SetReadState(notice.read, selected: true);
                RefreshUnreadCount();
            }
        }

        private void ShowUnlockedSeats(Transform content, Unlock notice)
        {
            bool coach = notice.role == Role.Coach;
            content.Find("Coach").gameObject.SetActive(coach);
            content.Find("Observer").gameObject.SetActive(!coach);
            var panel = content.Find(coach ? "Coach" : "Observer");
            panel.Find("SeekBtn")?.gameObject.SetActive(false);
            var roster = league.StaffOn(notice.role, currentDate).ToArray();
            int used = 0;
            for (int i = 0; i < (coach ? 2 : 5); i++)
            {
                var cell = panel.Find((coach ? "Coach" : "O") + (i + 1));
                var head = cell.Find(coach ? "Coach" : "ObserverHead");
                var empty = cell.Find("Empty");
                var locked = cell.Find(coach ? "Lock" : "Locked");
                bool unlocked = league.IsStaffSlotUnlocked(notice.role, i, currentDate);
                bool occupied = unlocked && used < roster.Length;
                head.gameObject.SetActive(occupied);
                empty.gameObject.SetActive(unlocked && !occupied);
                locked.gameObject.SetActive(!unlocked);
                cell.Find("Recruiting")?.gameObject.SetActive(false);
                if (occupied)
                {
                    var person = roster[used++].Staff;
                    LegacyOpeningStaffCenterView.ShowStaffHead(head, person);
                    LegacyOpeningSocialPanel.Wire(head, "Unlock Staff Profile " + i, () =>
                    {
                        if (showingSocial?.StaffUnlock == notice) StaffContractProfileRequested?.Invoke(person.Id);
                    });
                }
                else if (!unlocked)
                    SlotLabel(locked, "Text", UnlockRequirement(coach, i));
                else
                {
                    var add = empty.Find("Add");
                    var mark = add.Find("Unlocked");
                    mark.gameObject.SetActive(notice.slots.Contains(i));
                    if (mark.gameObject.activeSelf)
                    {
                        SlotLabel(add, "Unlocked", UnlockRequirement(coach, i));
                        SlotLabel(mark, "Text", Localize("已解锁", "Unlocked"));
                    }
                    LegacyOpeningSocialPanel.Wire(add, "Fill Unlocked Slot " + i, () =>
                    {
                        if (showingSocial?.StaffUnlock == notice) UnlockStaffRequested?.Invoke(null);
                    });
                }
            }

            static void SlotLabel(Transform parent, string path, string text)
            {
                var label = ClubLetterText(parent, path, text, 11);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.alignment = TextAnchor.MiddleCenter;
                label.fontSize = label.resizeTextMaxSize = 16;
                label.raycastTarget = false;
            }
        }

        private static string UnlockRequirement(bool coach, int i) => coach
            ? Localize("赢得城市杯冠军", "Win a city cup")
            : i switch
            {
                1 => Localize("战队参加 3 场比赛", "Play 3 matches"),
                2 => Localize("战队赢得 5 场比赛", "Win 5 matches"),
                3 => Localize("战队进入甲级联赛", "Reach Division 1"),
                4 => Localize("战队进入超级联赛", "Reach the Super League"),
                _ => ""
            };

        private void ShowUnlockedMethod(Transform content, Unlock notice)
        {
            var model = league.StaffRecruitment;
            var method = model.Methods.Single(entry => entry.Id == notice.methodId);
            var slot = content.Find("Item/Bg");
            var icon = slot.Find("Icon");
            icon.GetComponent<Image>().sprite = Resources.LoadAll<Sprite>("UI/common2").First(s => s.name == method.Icon);
            Write(icon, "Name", Localize($"{league.GameType}{method.RoleName}{method.Tier}招聘",
                $"{league.GameType} · {method.DisplayTier} · {method.DisplayRole}"));
            Write(icon, "Desc", method.Description);
            Write(icon, "CostTime", Localize("用时", "Duration"));
            Write(icon, "CostText", Localize("费用", "Cost"));
            Write(icon, "Time", method.Days + Localize(" 天", method.Days == 1 ? " day" : " days"));
            Write(icon, "Cost", FormatMoney(method.Cost));
            var active = model.ActiveFor(notice.role);
            slot.Find("SelectBtn").gameObject.SetActive(false);
            slot.Find("Recruit").gameObject.SetActive(active == null);
            Write(slot, "Recruit/Text", Localize("招聘", "Recruit"));
            var progress = slot.Find("Recruiting");
            progress.gameObject.SetActive(active != null);
            if (active != null)
            {
                int remaining = Math.Max(0, (model.EndsOn(active) - currentDate.Date).Days);
                Write(progress, "Text", Localize("招聘中", "Recruiting"));
                Write(progress, "Time", Localize($"剩余 {remaining} 天", remaining == 1 ? "1 day left" : $"{remaining} days left"));
                progress.Find("Bg/Progress").localScale = new Vector3(
                    Mathf.Clamp01(1f - remaining / (float)model.MethodFor(active).Days), 1f, 1f);
            }
            var button = LegacyOpeningSocialPanel.Wire(slot, "Recruit From Unlock", () =>
            {
                if (showingSocial?.StaffUnlock == notice && model.ActiveFor(notice.role) == null)
                    UnlockStaffRequested?.Invoke(method);
            });
            button.interactable = active == null && model.IsAvailable(method, currentDate);

            static void Write(Transform parent, string path, string value)
            {
                var label = ClubLetterText(parent, path, value, 12);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.raycastTarget = false;
            }
        }
    }
}
