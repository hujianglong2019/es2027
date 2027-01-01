using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Notice = ESportsClub.Club.LegacyOpeningLeague.ContractReminder;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly Dictionary<(int Member, long Day), LegacyOpeningMailGroup> contractReminderGroups = new();
        private RectTransform contractReminderPaper, reminderContent;
        private Text reminderDetails, reminderConfirmLabel, reminderName;
        private Transform reminderPortrait;
        private Button confirmReminder, renewReminder, reminderProfile;
        private Notice shownReminder;

        internal event Action<Member> ReminderRenewalRequested, ReminderProfileRequested;

        private static int ReminderCategory(Notice notice) => notice.daysLeft == 1 ? PlayerCategory : TransferCategory;

        private static string ReminderSubject(int daysLeft) => daysLeft == 1
            ? Localize("选手合同明天结束", "Player contract expires tomorrow")
            : Localize("选手合同即将结束", "Player contract expiring soon");

        private void RefreshContractReminderGroups()
        {
            foreach (var group in contractReminderGroups.Values)
                group.gameObject.SetActive(false);
            foreach (var notice in league.ContractReminders)
            {
                if (notice.Day > currentDate.Date || (category.value != 0 && category.value != ReminderCategory(notice)))
                    continue;
                var key = (notice.memberId, notice.dayTicks);
                if (!contractReminderGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Contract Renewal Reminder";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    // A restored career can reuse this row with a new confirmation record.
                    group.Initialize(notice.daysLeft == 1 ? "选手" : "转会", () =>
                    {
                        var current = league.ContractReminders.FirstOrDefault(item => (item.memberId, item.dayTicks) == key);
                        if (current != null)
                            OpenContractReminder(current);
                    });
                    contractReminderGroups.Add(key, group);
                }
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.SetCategoryLabel(notice.daysLeft == 1 ? Localize("选手", "Player") : Localize("转会", "Transfer"));
                group.gameObject.SetActive(true);
                group.Show(true, date, ReminderSubject(notice.daysLeft), SecretaryName, SecretaryPortrait);
                group.SetReadState(notice.confirmed, selected: false);
            }
        }

        private void OpenContractReminder(Notice notice)
        {
            var group = contractReminderGroups[(notice.memberId, notice.dayTicks)];
            PrepareRetirementMail(group);
            if (contractReminderPaper == null)
                CreateContractReminderPaper();
            shownReminder = notice;
            var player = league.ContractReminderPlayer(notice.memberId);
            reminderName.text = player.Draft.PlayerIdentity.Nickname;
            LegacyOpeningContractPortrait.Show(reminderPortrait, player.Draft.PlayerIdentity);
            RefreshRenewalAction();
            UpdateReminderConfirmation();
            contractReminderPaper.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            float scale = Mathf.Clamp(contractReminderPaper.rect.width / reminderContent.rect.width, 0.01f, 1f);
            reminderContent.localScale = Vector3.one * scale;
            LayoutRebuilder.ForceRebuildLayoutImmediate(reminderContent);
            group.SetReadState(notice.confirmed, selected: true);
            RefreshUnreadCount();
        }

        internal void RefreshRenewalAction()
        {
            if (shownReminder == null || contractReminderPaper == null)
                return;
            var player = league.ContractReminderPlayer(shownReminder.memberId);
            var caption = renewReminder.GetComponentInChildren<Text>(true);
            renewReminder.interactable = league.AllPlayerMembers.Contains(player);
            caption.text = Localize("查看合同", "View contract");
            if (!renewReminder.interactable)
            {
                reminderDetails.text = Localize("该选手已离队，无法续约。", "This player has left the club and cannot renew.");
                return;
            }
            var current = league.ContractAt(player, currentDate);
            if (current.EndDate != shownReminder.Day.AddDays(shownReminder.daysLeft))
                reminderDetails.text = Localize($"原提醒已失效。现合同于 {FormatDate(current.EndDate)} 到期。",
                    $"Old reminder. The current contract expires on {FormatDate(current.EndDate)}.");
            else if (league.ContractMarket.PendingContract(player, currentDate) is { } next)
                reminderDetails.text = Localize($"已续约，新合同至 {FormatDate(next.EndDate)}。",
                    $"Renewed through {FormatDate(next.EndDate)}.");
            else if (currentDate.Date <= current.EndDate && league.ContractMarket.RenewalPausedUntil(player, currentDate) is { } resume)
            {
                caption.text = Localize("查看报价", "View offer");
                reminderDetails.text = Localize($"已取消付款，未扣费。{FormatDate(resume)} 前暂停续约。",
                    $"No payment made. Renewal talks paused until {FormatDate(resume)}.");
            }
            else
            {
                caption.text = Localize("续签合同", "Renew contract");
                reminderDetails.text = currentDate.Date == shownReminder.Day
                    ? ReminderSubject(shownReminder.daysLeft) + Localize("，请及时完成续约。", ". Renew it before it expires.")
                    : Localize($"合同于 {FormatDate(current.EndDate)} 到期，请及时续约。", $"Contract expires on {FormatDate(current.EndDate)}. Renew before expiry.");
            }
        }

        private void CreateContractReminderPaper()
        {
            contractReminderPaper = CreateMailPaper("Renewal Reminder Content");
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_player_renewal");
            reminderContent = (RectTransform)Instantiate(prefab, contractReminderPaper, false).transform;
            foreach (var label in reminderContent.GetComponentsInChildren<Text>(true))
                label.font = sender.font;
            reminderDetails = reminderContent.Find("msg").GetComponent<Text>();
            var item = reminderContent.Find("Items/Item (1)");
            item.gameObject.SetActive(true);
            reminderPortrait = item.Find("Head");
            reminderName = reminderPortrait.GetComponentInChildren<Text>(true);
            reminderName.gameObject.SetActive(true);
            item.Find("Finished").gameObject.SetActive(false);
            reminderProfile = item.Find("Button").GetComponent<Button>();
            reminderProfile.onClick.AddListener(() => ReminderProfileRequested?.Invoke(league.ContractReminderPlayer(shownReminder.memberId)));
            renewReminder = item.Find("ButtonRenewal").GetComponent<Button>();
            foreach (var label in new[] { reminderDetails, reminderName, renewReminder.GetComponentInChildren<Text>(true) })
            {
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 12;
                label.resizeTextForBestFit = true;
            }
            renewReminder.onClick.AddListener(() => ReminderRenewalRequested?.Invoke(league.ContractReminderPlayer(shownReminder.memberId)));

            var confirmPrefab = Resources.Load<GameObject>("UI/Club/mail_content_player_sale").transform.Find("btnOK (1)");
            var button = (RectTransform)Instantiate(confirmPrefab, contractReminderPaper, false);
            button.anchorMin = button.anchorMax = new Vector2(0.5f, 0);
            button.anchoredPosition = new Vector2(0, 45);
            confirmReminder = button.GetComponent<Button>();
            reminderConfirmLabel = confirmReminder.GetComponentInChildren<Text>(true);
            reminderConfirmLabel.font = sender.font;
            confirmReminder.onClick.AddListener(ConfirmContractReminder);
        }

        private void UpdateReminderConfirmation()
        {
            confirmReminder.interactable = !shownReminder.confirmed;
            reminderConfirmLabel.text = shownReminder.confirmed ? Localize("已确认", "Confirmed") : Localize("确认", "Confirm");
        }

        private void ConfirmContractReminder()
        {
            if (shownReminder == null || !shownReminder.TryConfirm())
                return;
            UpdateReminderConfirmation();
            RefreshRetirementReadState(wasRead: false);
        }
    }
}
