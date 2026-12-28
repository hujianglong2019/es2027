using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int TransferCategory = 5;
        private LegacyOpeningMailGroup winterTransferGroup;
        private RectTransform winterTransferPanel;
        private Text winterTransferDates, winterTransferTitle;
        private static string WinterSubject => Localize("冬季转会窗口已开放", "Winter transfer window open");
        private Button acknowledgeWinterTransfer, openWinterMarket;
        private LegacyOpeningWinterTransfer showingWinterTransfer;

        internal event Action WinterTransferChanged, WinterMarketRequested;

        private LegacyOpeningWinterTransfer RefreshWinterTransferGroup()
        {
            var notice = category.value is 0 or TransferCategory ? league.GetWinterTransferNotice(currentDate) : null;
            if (notice == null)
            {
                if (winterTransferGroup != null)
                    winterTransferGroup.gameObject.SetActive(false);
                return null;
            }
            if (winterTransferGroup == null)
            {
                winterTransferGroup = Instantiate(groupTemplate, list.content, false);
                winterTransferGroup.name = "Winter Transfer Mail";
                var rect = (RectTransform)winterTransferGroup.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                winterTransferGroup.Initialize(category.options[TransferCategory].text, () => OpenWinterTransfer(league.GetWinterTransferNotice(currentDate)));
            }
            winterTransferGroup.gameObject.SetActive(true);
            string date = notice.OpensOn == currentDate.Date ? todayLabel :
                string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - notice.OpensOn).Days);
            winterTransferGroup.SetCategoryLabel(category.options[TransferCategory].text);
            winterTransferGroup.Show(true, date, WinterSubject, LegacyOpeningLeague.WelcomeLetter.Sender);
            winterTransferGroup.SetReadState(notice.Acknowledged, showingWinterTransfer == notice);
            return notice;
        }

        private void LayoutWinterTransferGroup(ref float y, float gap, bool immediate)
        {
            if (winterTransferGroup == null || !winterTransferGroup.gameObject.activeSelf)
                return;
            ((RectTransform)winterTransferGroup.transform).anchoredPosition = new Vector2(0, -y);
            y += winterTransferGroup.StepLayout(immediate) + gap;
        }

        private void HideWinterTransfer()
        {
            if (showingWinterTransfer != null)
                winterTransferGroup.SetReadState(showingWinterTransfer.Acknowledged, selected: false);
            showingWinterTransfer = null;
            if (winterTransferPanel != null)
                winterTransferPanel.gameObject.SetActive(false);
        }

        private void OpenWinterTransfer(LegacyOpeningWinterTransfer notice)
        {
            HidePlayerReports();
            if (notice == null)
                return;
            HideRegistration();
            HideCupReward();
            HidePayroll();
            HideSponsor();
            HideWinterTransfer();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            if (winterTransferPanel == null)
                CreateWinterTransferPanel();
            showingWinterTransfer = notice;
            DateTime closes = league.ContractMarket.WindowCloses(notice.OpensOn).Value;
            winterTransferTitle.text = WinterSubject;
            winterTransferDates.text = Localize("挂牌转会开放日期", "Listed transfer dates") +
                $"\n{FormatDate(notice.OpensOn)} – {FormatDate(closes)}";
            acknowledgeWinterTransfer.GetComponentInChildren<Text>(true).text = Localize("确认", "Confirm");
            openWinterMarket.GetComponentInChildren<Text>(true).text = Localize("去转会中心", "Transfer center");
            UpdateWinterTransferPanel();
        }

        private void UpdateWinterTransferPanel()
        {
            winterTransferGroup.SetReadState(showingWinterTransfer.Acknowledged, selected: true);
            winterTransferPanel.gameObject.SetActive(true);
            acknowledgeWinterTransfer.gameObject.SetActive(!showingWinterTransfer.Acknowledged);
            openWinterMarket.interactable = league.ContractMarket.WindowOpen(currentDate);
            RefreshUnreadCount();
        }

        private void AcknowledgeWinterTransfer(bool openMarket)
        {
            if (showingWinterTransfer == null)
                return;
            bool changed = showingWinterTransfer.TryAcknowledge();
            UpdateWinterTransferPanel();
            if (changed)
                WinterTransferChanged?.Invoke();
            if (openMarket)
                WinterMarketRequested?.Invoke();
        }

        private void CreateWinterTransferPanel()
        {
            var original = (RectTransform)message.transform;
            winterTransferPanel = Rect("Winter Transfer Notice", original.parent, original.anchorMin, original.anchorMax);
            winterTransferPanel.pivot = original.pivot;
            winterTransferPanel.sizeDelta = original.sizeDelta;
            winterTransferPanel.anchoredPosition = original.anchoredPosition;
            winterTransferPanel.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.17f, 0.24f, 0.98f);
            winterTransferTitle = Label("Winter Window Heading", winterTransferPanel, sender.font, "", 27,
                new Vector2(0.07f, 0.77f), new Vector2(0.93f, 0.95f), TextAnchor.MiddleLeft);
            winterTransferDates = Label("Winter Window Dates", winterTransferPanel, sender.font, "", 22,
                new Vector2(0.07f, 0.42f), new Vector2(0.93f, 0.74f), TextAnchor.MiddleLeft);
            acknowledgeWinterTransfer = AddButton("Acknowledge Winter Transfer", 0.44f, 0.65f, false);
            openWinterMarket = AddButton("Open Winter Transfer Market", 0.67f, 0.93f, true);

            Button AddButton(string name, float left, float right, bool toMarket)
            {
                var rect = Rect(name, winterTransferPanel, new Vector2(left, 0.10f), new Vector2(right, 0.25f));
                var background = rect.gameObject.AddComponent<Image>();
                background.color = new Color(0.19f, 0.30f, 0.43f, 1f);
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.onClick.AddListener(() => AcknowledgeWinterTransfer(toMarket));
                Label("Label", rect, sender.font, "", 20, Vector2.zero, Vector2.one);
                return button;
            }
        }
    }
}
