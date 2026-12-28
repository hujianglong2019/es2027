using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly Dictionary<long, LegacyOpeningMailGroup> outgoingSaleGroups = new();
        private RectTransform outgoingSalePaper, outgoingSaleContent;
        private Text outgoingSaleAmount, outgoingSaleFee, outgoingSaleStatus;
        private LegacyOpeningOutgoingSaleTable outgoingSaleTable;
        private Button claimOutgoingSale, recruitAfterSale;
        internal event Action SaleMarketRequested;
        private DateTime shownOutgoingSaleDay;
        internal event Action<LegacyOpeningLeague.LeagueMember> SoldProfileRequested;

        private void RefreshOutgoingSaleGroups()
        {
            foreach (var row in outgoingSaleGroups.Values)
                row.gameObject.SetActive(false);
            if (category.value is not (0 or TransferCategory))
                return;
            foreach (var batch in league.OutgoingSaleReceipts.Where(batch => batch.Key <= currentDate.Date.Ticks))
            {
                if (!outgoingSaleGroups.TryGetValue(batch.Key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Outgoing Sale Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize(category.options[TransferCategory].text, () => OpenOutgoingSale(batch.Key));
                    outgoingSaleGroups.Add(batch.Key, group);
                }
                var day = new DateTime(batch.Key);
                string date = day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - day).Days);
                group.gameObject.SetActive(true);
                group.SetCategoryLabel(category.options[TransferCategory].text);
                string subject = Localize("挂牌选手已成功交易", batch.Count() == 1 ? "Listed player sold" : "Listed players sold");
                group.Show(true, date, subject, SecretaryName, SecretaryPortrait);
                group.SetReadState(batch.First().paidTicks != 0, selected: false);
            }
        }

        private void OpenOutgoingSale(long ticks)
        {
            var batch = league.OutgoingSaleReceipts.First(item => item.Key == ticks);
            PrepareRetirementMail(outgoingSaleGroups[ticks]);
            if (outgoingSalePaper == null)
                CreateOutgoingSalePaper();
            shownOutgoingSaleDay = new DateTime(ticks);
            outgoingSaleTable.Show(league, batch);
            outgoingSaleFee.text = Localize("转会费", "Transfer fee");
            claimOutgoingSale.GetComponentInChildren<Text>(true).text = Localize("确认收款", "Collect fee");
            outgoingSaleAmount.text = "+" + LegacyTitleGameSettings.FormatMoney(batch.Sum(item => item.price));
            bool paid = batch.First().paidTicks != 0;
            ShowSalePayment(batch.First().paidTicks);
            outgoingSaleGroups[ticks].SetReadState(paid, selected: true);
            outgoingSalePaper.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            outgoingSaleTable.RefreshLayout();
            var region = outgoingSalePaper.rect.size;
            float scale = Mathf.Min(1, region.x / 1050f);
            outgoingSaleContent.localScale = Vector3.one * Mathf.Max(0.01f, scale);
            RefreshUnreadCount();
        }

        internal void RefreshSalePayment()
        {
            var batch = league.OutgoingSaleReceipts.FirstOrDefault(item => item.Key == shownOutgoingSaleDay.Ticks);
            if (batch != null)
                ShowSalePayment(batch.First().paidTicks);
        }

        private void ShowSalePayment(long paidTicks)
        {
            bool paid = paidTicks != 0;
            claimOutgoingSale.gameObject.SetActive(!paid);
            recruitAfterSale.gameObject.SetActive(paid && SaleMarketRequested != null && !league.Recruitment.IsFull);
            recruitAfterSale.GetComponentInChildren<Text>(true).text = Localize("去签约补位", "Find replacements");
            string state = paid ? Localize("已入账 · ", "Credited on ") + FormatDate(new DateTime(paidTicks)) :
                Localize("待收款", "Not yet credited");
            string balance = FormatMoney(league.Balance);
            int vacancies = LegacyOpeningMobaTactics.StarterCount - league.PlayerTeam.Members.Count;
            outgoingSaleStatus.text = state + Localize($" · 当前余额 {balance}", $" · Current balance: {balance}");
            if (vacancies > 0)
                outgoingSaleStatus.text += Localize($" · 首发缺 {vacancies} 人",
                    vacancies == 1 ? " · 1 starter needed" : $" · {vacancies} starters needed");
        }

        private void CreateOutgoingSalePaper()
        {
            outgoingSalePaper = CreateMailPaper("Outgoing Sale Receipt");
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_player_sale");
            outgoingSaleContent = (RectTransform)Instantiate(prefab, outgoingSalePaper, false).transform;
            outgoingSaleContent.anchorMin = outgoingSaleContent.anchorMax = new Vector2(0.5f, 0);
            outgoingSaleContent.anchoredPosition = new Vector2(0, 60);
            foreach (var label in outgoingSaleContent.GetComponentsInChildren<Text>(true))
                label.font = sender.font;
            outgoingSaleFee = outgoingSaleContent.Find("Describe/zhanshu (1)").GetComponent<Text>();
            outgoingSaleFee.rectTransform.SetParent(outgoingSaleContent, false);
            outgoingSaleFee.rectTransform.anchoredPosition = new Vector2(-300, 0);
            outgoingSaleFee.rectTransform.sizeDelta = new Vector2(180, 30);
            outgoingSaleAmount = outgoingSaleContent.Find("Describe/fee").GetComponent<Text>();
            outgoingSaleAmount.rectTransform.SetParent(outgoingSaleContent, false);
            outgoingSaleAmount.rectTransform.anchoredPosition = new Vector2(-20, 0);
            outgoingSaleAmount.rectTransform.sizeDelta = new Vector2(340, 30);
            outgoingSaleAmount.resizeTextForBestFit = true;
            outgoingSaleAmount.resizeTextMinSize = 14;
            outgoingSaleAmount.resizeTextMaxSize = 20;
            outgoingSaleContent.Find("Describe").gameObject.SetActive(false);
            var rows = new GameObject("Transfer History Viewport", typeof(RectTransform)).GetComponent<RectTransform>();
            rows.SetParent(outgoingSalePaper, false);
            FitBody(rows);
            rows.offsetMin = new Vector2(0, 112);
            outgoingSaleTable = new LegacyOpeningOutgoingSaleTable(rows, sender.font,
                player => SoldProfileRequested?.Invoke(player));
            claimOutgoingSale = outgoingSaleContent.Find("btnOK (1)").GetComponent<Button>();
            var confirmRect = (RectTransform)claimOutgoingSale.transform;
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(0.5f, 0.5f);
            confirmRect.anchoredPosition = new Vector2(305, 0);
            confirmRect.sizeDelta = new Vector2(240, 36);
            recruitAfterSale = Instantiate(claimOutgoingSale, outgoingSaleContent, false);
            recruitAfterSale.name = "Recruit After Sale";
            recruitAfterSale.onClick.AddListener(() =>
            {
                if (recruitAfterSale.gameObject.activeInHierarchy)
                    SaleMarketRequested?.Invoke();
            });
            outgoingSaleStatus = Instantiate(outgoingSaleAmount, outgoingSaleContent, false);
            outgoingSaleStatus.name = "Sale Payment Status";
            outgoingSaleStatus.rectTransform.anchoredPosition = new Vector2(0, -35);
            outgoingSaleStatus.rectTransform.sizeDelta = new Vector2(980, 30);
            outgoingSaleStatus.alignment = TextAnchor.MiddleCenter;
            claimOutgoingSale.onClick.AddListener(ClaimOutgoingSale);
        }

        private void ClaimOutgoingSale()
        {
            if (!claimOutgoingSale.gameObject.activeInHierarchy || !league.TryClaimOutgoingSales(shownOutgoingSaleDay, currentDate))
                return;
            RefreshSalePayment();
            RefreshRetirementReadState(wasRead: false);
        }
    }
}
