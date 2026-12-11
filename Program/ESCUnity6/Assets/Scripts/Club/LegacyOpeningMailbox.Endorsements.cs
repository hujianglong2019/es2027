using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Receipt = ESportsClub.Club.LegacyOpeningEndorsements.Receipt;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using static ESportsClub.Club.LegacyOpeningEndorsementView;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int EndorsementCategory = 7;
        private readonly Dictionary<Receipt, LegacyOpeningMailGroup> endorsementGroups = new();
        private readonly List<Transform> endorsementRows = new();
        private RectTransform endorsementPaper;
        private ScrollRect endorsementScroll;
        private Button confirmEndorsement;
        private Receipt selectedEndorsement;

        internal event Action EndorsementMailChanged;

        private void RefreshEndorsementGroups()
        {
            foreach (var group in endorsementGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or EndorsementCategory))
                return;

            foreach (var receipt in league.Endorsements.Visible(currentDate))
            {
                if (!endorsementGroups.TryGetValue(receipt, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = $"Endorsement Result Mail 204 {receipt.Day:yyyyMMdd}";
                    var row = (RectTransform)group.transform;
                    row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                    group.Initialize("投资代言", () => OpenEndorsementResult(receipt));
                    endorsementGroups.Add(receipt, group);
                }

                string date = receipt.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - receipt.Day).Days);
                group.gameObject.SetActive(true);
                group.Show(true, date, LegacyOpeningEndorsements.Subject, SecretaryName, SecretaryPortrait);
                group.SetReadState(receipt.read, selected: false);
            }
        }

        private void OpenEndorsementResult(Receipt receipt)
        {
            PrepareRetirementMail(endorsementGroups[receipt]);
            if (endorsementPaper == null)
                CreateEndorsementPaper();

            selectedEndorsement = receipt;
            var items = endorsementScroll.content.Find("Items");
            while (endorsementRows.Count < receipt.lines.Length)
                endorsementRows.Add(Instantiate(endorsementRows[0], items, false));
            for (int i = 0; i < endorsementRows.Count; i++)
            {
                var row = endorsementRows[i];
                row.gameObject.SetActive(i < receipt.lines.Length);
                if (i >= receipt.lines.Length)
                    continue;
                var line = receipt.lines[i];
                var plan = league.Endorsements.PlanFor(line);
                TextLabel(row, "description", plan.member == 0 ? "投资已完成" :
                    $"{plan.nickname}为以下商品进行了代言第{(receipt.Day - plan.Start).Days / 7}期");
                TextLabel(row, "result/title", "投资代言结果");
                TextLabel(row, "result/payback", "收入回报");
                TextLabel(row, "result/payback/value", Money(plan.Product.Installment));
                var body = row.Find("ProductItem");
                PaintProduct(body.Find("Active"), plan.Product);
                body.Find("BtnAdd").gameObject.SetActive(false);
                body.Find("BtnLock").gameObject.SetActive(false);
                body.Find("Active").gameObject.SetActive(true);
                body.Find("Active/days/Slider").gameObject.SetActive(false);
                FillPlayer(body.Find("Active/head"),
                    league.AllPlayerMembers.FirstOrDefault(member => member.Id == plan.member), sender.font);
            }

            bool changed = !receipt.read;
            receipt.read = true;
            if (league.Settings.IsEmailAutoConfirmed(Email.ClubEndorsementResult))
                changed |= league.Endorsements.TryClaim(receipt, currentDate);
            endorsementPaper.gameObject.SetActive(true);
            ResetFinanceMailScroll(endorsementScroll);
            RefreshEndorsementConfirmation();
            if (changed)
                EndorsementMailChanged?.Invoke();
        }

        private void CreateEndorsementPaper()
        {
            endorsementPaper = CreateMailPaper("Original Endorsement Result 204");
            var viewport = new GameObject("Endorsement Result Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.SetParent(endorsementPaper, false);
            FitBody(viewportRect);
            viewport.GetComponent<Image>().color = Color.clear;
            var view = LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_endorsement_result",
                viewportRect, "Content_EndorsementResult", sender.font);
            var body = (RectTransform)view.transform;
            endorsementScroll = endorsementPaper.gameObject.AddComponent<ScrollRect>();
            endorsementScroll.viewport = viewportRect;
            endorsementScroll.content = body;
            endorsementScroll.horizontal = false;
            endorsementScroll.movementType = ScrollRect.MovementType.Clamped;
            endorsementScroll.scrollSensitivity = 24;
            float width = endorsementPaper.rect.width;
            if (width > 0f && width < body.rect.width)
                body.localScale = Vector3.one * (width / body.rect.width);
            body.Find("msg").GetComponent<Text>().text = "";
            endorsementRows.Add(body.Find("Items/item"));
            confirmEndorsement = CreateFinanceMailConfirmation(endorsementPaper, "Confirm Endorsement Result", ClaimEndorsement);
        }

        private void ClaimEndorsement()
        {
            if (!league.Endorsements.TryClaim(selectedEndorsement, currentDate))
                return;
            RefreshEndorsementConfirmation();
            EndorsementMailChanged?.Invoke();
        }

        private void RefreshEndorsementConfirmation()
        {
            SetFinanceMailConfirmation(confirmEndorsement, selectedEndorsement.Pending);
            endorsementGroups[selectedEndorsement].SetReadState(read: true, selected: true);
            RefreshUnreadCount();
        }

        private void HideEndorsementMail()
        {
            selectedEndorsement = null;
            endorsementPaper?.gameObject.SetActive(false);
        }
    }
}
