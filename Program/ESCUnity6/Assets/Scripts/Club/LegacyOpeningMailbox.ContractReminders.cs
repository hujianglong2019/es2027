using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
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
                    group.Initialize(notice.daysLeft == 1 ? "选手" : "转会", () => OpenContractReminder(notice));
                    contractReminderGroups.Add(key, group);
                }
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.gameObject.SetActive(true);
                group.Show(true, date, notice.daysLeft == 1 ? "选手合同明天结束" : "选手合同即将结束", SecretaryName, SecretaryPortrait);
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
            reminderDetails.text = notice.daysLeft == 1 ? "选手合同明天结束，请及时完成续约。" : "选手合同即将结束，请及时完成续约。";
            reminderName.text = player.Draft.PlayerIdentity.Nickname;
            LegacyOpeningContractPortrait.Show(reminderPortrait, player.Draft.PlayerIdentity);
            renewReminder.interactable = league.AllPlayerMembers.Contains(player);
            UpdateReminderConfirmation();
            contractReminderPaper.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            float scale = Mathf.Clamp(contractReminderPaper.rect.width / reminderContent.rect.width, 0.01f, 1f);
            reminderContent.localScale = Vector3.one * scale;
            LayoutRebuilder.ForceRebuildLayoutImmediate(reminderContent);
            group.SetReadState(notice.confirmed, selected: true);
            RefreshUnreadCount();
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
            renewReminder.GetComponentInChildren<Text>(true).text = "续签合同";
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
            reminderConfirmLabel.text = shownReminder.confirmed ? "已确认" : "确认";
        }

        private void ConfirmContractReminder()
        {
            if (shownReminder == null || shownReminder.confirmed)
                return;
            shownReminder.confirmed = true;
            UpdateReminderConfirmation();
            RefreshRetirementReadState(wasRead: false);
        }
    }
}
