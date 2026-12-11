using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const string OutgoingSaleSubject = "挂牌选手已成功交易";
        private readonly Dictionary<long, LegacyOpeningMailGroup> outgoingSaleGroups = new();
        private RectTransform outgoingSalePaper, outgoingSaleContent;
        private Text outgoingSaleAmount;
        private LegacyOpeningOutgoingSaleTable outgoingSaleTable;
        private Button claimOutgoingSale;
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
                    group.Initialize("转会", () => OpenOutgoingSale(batch.Key));
                    outgoingSaleGroups.Add(batch.Key, group);
                }
                var day = new DateTime(batch.Key);
                string date = day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - day).Days);
                group.gameObject.SetActive(true);
                group.Show(true, date, OutgoingSaleSubject, SecretaryName, SecretaryPortrait);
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
            outgoingSaleTable.Show(batch);
            outgoingSaleAmount.text = "+" + LegacyTitleGameSettings.FormatMoney(batch.Sum(item => item.price));
            bool paid = batch.First().paidTicks != 0;
            claimOutgoingSale.gameObject.SetActive(!paid);
            outgoingSaleGroups[ticks].SetReadState(paid, selected: true);
            outgoingSalePaper.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            outgoingSaleTable.RefreshLayout();
            var region = outgoingSalePaper.rect.size;
            float scale = Mathf.Min(1, region.x / 1050f);
            outgoingSaleContent.localScale = Vector3.one * Mathf.Max(0.01f, scale);
            RefreshUnreadCount();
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
            var feeLabel = outgoingSaleContent.Find("Describe/zhanshu (1)").GetComponent<Text>();
            feeLabel.rectTransform.SetParent(outgoingSaleContent, false);
            feeLabel.rectTransform.anchoredPosition = new Vector2(-250, 0);
            feeLabel.rectTransform.sizeDelta = new Vector2(180, 30);
            feeLabel.text = "转会费";
            outgoingSaleAmount = outgoingSaleContent.Find("Describe/fee").GetComponent<Text>();
            outgoingSaleAmount.rectTransform.SetParent(outgoingSaleContent, false);
            outgoingSaleAmount.rectTransform.anchoredPosition = new Vector2(-60, 0);
            outgoingSaleContent.Find("Describe").gameObject.SetActive(false);
            var rows = new GameObject("Transfer History Viewport", typeof(RectTransform)).GetComponent<RectTransform>();
            rows.SetParent(outgoingSalePaper, false);
            FitBody(rows);
            rows.offsetMin = new Vector2(0, 112);
            outgoingSaleTable = new LegacyOpeningOutgoingSaleTable(rows, league, sender.font,
                player => SoldProfileRequested?.Invoke(player));
            claimOutgoingSale = outgoingSaleContent.Find("btnOK (1)").GetComponent<Button>();
            var confirmRect = (RectTransform)claimOutgoingSale.transform;
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(0.5f, 0.5f);
            confirmRect.anchoredPosition = new Vector2(305, 0);
            claimOutgoingSale.GetComponentInChildren<Text>().text = "确认";
            claimOutgoingSale.onClick.AddListener(ClaimOutgoingSale);
        }

        private void ClaimOutgoingSale()
        {
            if (!league.TryClaimOutgoingSales(shownOutgoingSaleDay, currentDate))
                return;
            claimOutgoingSale.gameObject.SetActive(false);
            RefreshRetirementReadState(wasRead: false);
        }
    }
}
