using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int TransferCategory = 5;
        private LegacyOpeningMailGroup winterTransferGroup;
        private RectTransform winterTransferPanel;
        private ScrollRect winterTransferScroll;
        private Text winterTransferBody, winterTransferDates, winterTransferTitle;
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
            winterTransferGroup.Show(true, date, WinterSubject, SecretaryName, SecretaryPortrait);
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
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            if (winterTransferPanel == null)
                CreateWinterTransferPanel();
            showingWinterTransfer = notice;
            DateTime closes = league.ContractMarket.WindowCloses(notice.OpensOn).Value;
            winterTransferTitle.text = WinterSubject;
            winterTransferBody.text = Localize("冬季转会期内，可在转会中心买入选手或将队员挂牌出售。",
                "During the winter transfer window, you can buy players or list them for sale.");
            winterTransferDates.text = Localize("挂牌转会开放日期", "Listed transfer dates") +
                $"\n{FormatDate(notice.OpensOn)} – {FormatDate(closes)}";
            UpdateWinterTransferPanel();
            ResetFinanceMailScroll(winterTransferScroll);
        }

        private void UpdateWinterTransferPanel()
        {
            bool pending = !showingWinterTransfer.Acknowledged;
            winterTransferGroup.SetReadState(!pending, selected: true);
            winterTransferPanel.gameObject.SetActive(true);
            SetFinanceMailConfirmation(acknowledgeWinterTransfer, pending);
            acknowledgeWinterTransfer.gameObject.SetActive(pending);
            openWinterMarket.interactable = league.ContractMarket.WindowStart(currentDate) == showingWinterTransfer.OpensOn;
            openWinterMarket.GetComponentInChildren<Text>(true).text = openWinterMarket.interactable
                ? Localize("去转会中心", "Transfer center") : Localize("本期已结束", "Window closed");
            RefreshUnreadCount();
        }

        private void AcknowledgeWinterTransfer(bool openMarket)
        {
            var action = openMarket ? openWinterMarket : acknowledgeWinterTransfer;
            if (showingWinterTransfer == null || !action.isActiveAndEnabled || !action.IsInteractable() ||
                league.GetWinterTransferNotice(currentDate) != showingWinterTransfer ||
                openMarket && league.ContractMarket.WindowStart(currentDate) != showingWinterTransfer.OpensOn)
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
            // SendTransferWindowOpen uses Content_OnlyText and the common secretary header.
            winterTransferPanel = CreateMailPaper("Winter Transfer Notice");
            winterTransferTitle = sharedSubject;
            winterTransferScroll = CreatePlayerLetter(winterTransferPanel, out winterTransferBody);
            winterTransferScroll.content.name = "Content_OnlyText";
            winterTransferDates = Instantiate(winterTransferBody, winterTransferScroll.content, false);
            winterTransferDates.name = "Winter Window Dates";
            acknowledgeWinterTransfer = CreateFinanceMailConfirmation(winterTransferPanel,
                "Acknowledge Winter Transfer", () => AcknowledgeWinterTransfer(false));
            openWinterMarket = Instantiate(acknowledgeWinterTransfer, acknowledgeWinterTransfer.transform.parent, false);
            openWinterMarket.name = "Open Winter Transfer Market";
            ((RectTransform)openWinterMarket.transform).anchoredPosition += Vector2.left * 165;
            openWinterMarket.transform.GetChild(1).gameObject.SetActive(false);
            openWinterMarket.onClick = new Button.ButtonClickedEvent();
            openWinterMarket.onClick.AddListener(() => AcknowledgeWinterTransfer(true));
        }
    }
}
