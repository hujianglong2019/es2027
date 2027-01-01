using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Receipt = ESportsClub.Club.LegacyOpeningEndorsements.Receipt;
using Payment = ESportsClub.Club.LegacyOpeningEndorsements.Payment;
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
        private Text endorsementSummary;
        private Button confirmEndorsement, nextEndorsement, locateEndorsement, endorsementLedger, backToCupSponsors;
        private bool allowEndorsementActions;
        private Receipt selectedEndorsement;
        private LegacyOpeningTrainingSidebar endorsementSidebar;
        private int inspectedEndorsementLine;
        private Color endorsementCaptionColor;
        internal Payment? FocusedEndorsementPayment { get; private set; }

        internal event Action EndorsementMailChanged;
        internal event Action<Receipt> EndorsementPaymentsRequested;
        internal Action RestoreEndorsementSource { get; set; }
        internal Action ReturnToCupSponsors { get; private set; }
        internal event Func<Receipt, Action, bool> EndorsementLedgerRequested;
        internal event Func<Receipt, int, Action, bool> RepeatEndorsementRequested;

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
                    group.Initialize(Localize("投资代言", "Endorsements"), () => OpenEndorsementResult(receipt));
                    endorsementGroups.Add(receipt, group);
                }

                string date = receipt.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - receipt.Day).Days);
                group.SetCategoryLabel(Localize("投资代言", "Endorsements"));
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
            FocusedEndorsementPayment = null;
            var items = endorsementScroll.content.Find("Items");
            while (endorsementRows.Count < receipt.lines.Length)
                endorsementRows.Add(Instantiate(endorsementRows[0], items, false));
            for (int i = 0; i < endorsementRows.Count; i++)
            {
                var row = endorsementRows[i];
                row.gameObject.SetActive(i < receipt.lines.Length);
                if (i >= receipt.lines.Length)
                    continue;
                var caption = row.Find("description").GetComponent<Text>();
                caption.supportRichText = false;
                caption.color = endorsementCaptionColor;
                var line = receipt.lines[i];
                var plan = league.Endorsements.PlanFor(line);
                string source = plan.member == 0 ? Localize("投资", "Investment") :
                    Localize($"{plan.nickname} · 代言", $"{plan.nickname} · Endorsement");
                TextLabel(row, "description", source + Localize($" · 第 {line.installment}/{plan.Product.Periods} 期",
                    $" · Payment {line.installment}/{plan.Product.Periods}") +
                    Localize(" · 开始 ", " · Started ") + FormatDate(plan.Start));
                TextLabel(row, "result/title", Localize("投资代言结果", "Business results"));
                TextLabel(row, "result/payback", Localize("本期金额", "This payment"));
                TextLabel(row, "result/payback/value", Money(plan.Product.Installment));
                var body = row.Find("ProductItem");
                PaintProduct(body.Find("Active"), plan.Product);
                body.Find("BtnAdd").gameObject.SetActive(false);
                body.Find("BtnLock").gameObject.SetActive(false);
                body.Find("Active").gameObject.SetActive(true);
                body.Find("Active/days/Slider").gameObject.SetActive(false);
                BindEndorsementPlayer(receipt, i);
            }

            bool changed = !receipt.read;
            receipt.read = true;
            if (league.Settings.IsEmailAutoConfirmed(Email.ClubEndorsementResult))
                changed |= league.Endorsements.TryClaim(receipt, currentDate);
            endorsementPaper.gameObject.SetActive(true);
            RefreshEndorsementConfirmation();
            ResetFinanceMailScroll(endorsementScroll);
            if (changed)
                EndorsementMailChanged?.Invoke();
        }

        private void BindEndorsementPlayer(Receipt receipt, int index)
        {
            var plan = league.Endorsements.PlanFor(receipt.lines[index]);
            var player = plan.member == 0 ? null : LetterPlayer(plan.member).Player;
            FillPlayer(endorsementRows[index].Find("ProductItem/Active/head"), player, sender.font,
                inspect: () => ShowEndorsementPlayer(receipt, index));
        }

        private void ShowEndorsementPlayer(Receipt receipt, int index)
        {
            if (receipt != selectedEndorsement || !endorsementPaper.gameObject.activeInHierarchy ||
                (uint)index >= receipt.lines.Length) return;
            // Resolve this installment's original plan. A later plan can reuse both the product and the slot.
            var plan = league.Endorsements.PlanFor(receipt.lines[index]);
            if (plan.member == 0) return;
            var (player, _, owned) = LetterPlayer(plan.member);
            if (player == null) return;
            if (!owned)
            {
                endorsementSidebar?.Show(league, currentDate, null);
                ShowFormerMember(player);
                return;
            }

            if (departureSidebar != null) departureSidebar.gameObject.SetActive(false);
            inspectedEndorsementLine = index;
            endorsementSidebar ??= CreateMailSidebar("Endorsement", () =>
            {
                // Rebind edited names without reopening (and potentially collecting) the result letter.
                if (selectedEndorsement is not { } current) return;
                for (int i = 0; i < current.lines.Length; i++)
                    BindEndorsementPlayer(current, i);
                ShowEndorsementPlayer(current, inspectedEndorsementLine);
                EndorsementMailChanged?.Invoke();
            });
            endorsementSidebar.Show(league, currentDate, player);
        }

        internal void FocusEndorsementPayment(Payment payment, bool reveal = true)
        {
            if (payment.Report == null || payment.Report != selectedEndorsement)
                return;
            int index = Array.FindIndex(payment.Report.lines, line => line.installment == payment.Number &&
                league.Endorsements.PlanFor(line) == payment.Plan);
            if (index < 0)
                return;
            FocusedEndorsementPayment = payment;
            var row = (RectTransform)endorsementRows[index];
            row.Find("description").GetComponent<Text>().color = new Color32(166, 240, 101, 255);
            if (!reveal)
                return;
            Canvas.ForceUpdateCanvases();
            var content = endorsementScroll.content;
            float overflow = content.rect.height - endorsementScroll.viewport.rect.height;
            if (overflow <= 0)
                return;
            float top = content.InverseTransformPoint(row.TransformPoint(row.rect.max)).y;
            endorsementScroll.StopMovement();
            endorsementScroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((content.rect.yMax - top) / overflow);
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
            endorsementSummary = body.Find("msg").GetComponent<Text>();
            endorsementSummary.text = "";
            endorsementSummary.resizeTextForBestFit = true;
            endorsementSummary.resizeTextMinSize = 14;
            endorsementSummary.resizeTextMaxSize = 20;
            var template = body.Find("Items/item");
            endorsementRows.Add(template);
            endorsementCaptionColor = template.Find("description").GetComponent<Text>().color;
            foreach (var text in template.GetComponentsInChildren<Text>(true))
            {
                text.supportRichText = false;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 13;
                text.resizeTextMaxSize = Mathf.Clamp(text.fontSize, 16, 22);
            }
            // Reuse the product action below the payment, leaving the original cost and portrait intact.
            var repeat = (RectTransform)template.Find("ProductItem/Active/Buy/BtnBuy");
            repeat.SetParent(template.Find("result"), false);
            repeat.name = "Repeat Report Plan";
            repeat.anchoredPosition = new Vector2(399, -38);
            repeat.sizeDelta = new Vector2(202, 36);
            var label = repeat.Find("Text").GetComponent<Text>();
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = 20;
            confirmEndorsement = CreateFinanceMailConfirmation(endorsementPaper, "Confirm Endorsement Result", ClaimEndorsement);
            endorsementLedger = ReportButton("Open Endorsement Ledger", 0);
            endorsementLedger.onClick.AddListener(OpenEndorsementLedger);
            locateEndorsement = ReportButton("Locate Endorsement Payments", 1);
            locateEndorsement.onClick.AddListener(() =>
            {
                if (selectedEndorsement != null)
                    EndorsementPaymentsRequested?.Invoke(selectedEndorsement);
            });
            nextEndorsement = ReportButton("Next Unclaimed Endorsement", 2);
            nextEndorsement.onClick.AddListener(() =>
            {
                if (NextEndorsement() is { } next && endorsementGroups.TryGetValue(next, out var group))
                    group.Open();
            });
            backToCupSponsors = ReportButton("Return To Match Sponsors", 3);
            backToCupSponsors.onClick.AddListener(() =>
            {
                var resume = ReturnToCupSponsors;
                if (resume == null || !backToCupSponsors.isActiveAndEnabled)
                    return;
                LegacyTitleSettingsView.PlayClick();
                gameObject.SetActive(false);
                resume();
            });
        }

        private Button ReportButton(string name, int column)
        {
            var button = Instantiate(confirmEndorsement, confirmEndorsement.transform.parent, false);
            button.name = name;
            button.onClick.RemoveAllListeners();
            ((RectTransform)button.transform).anchoredPosition -= new Vector2(column * 180, 0);
            button.transform.GetChild(1).gameObject.SetActive(false);
            var caption = button.transform.GetChild(0).GetComponent<Text>();
            caption.resizeTextMinSize = 14;
            caption.resizeTextMaxSize = 19;
            caption.resizeTextForBestFit = true;
            return button;
        }

        private Receipt NextEndorsement()
        {
            if (selectedEndorsement == null || selectedEndorsement.Pending)
                return null;
            return league.Endorsements.Visible(currentDate).Where(item => item.Pending)
                .OrderBy(item => item.Day).FirstOrDefault();
        }

        private void ClaimEndorsement()
        {
            if (!confirmEndorsement.isActiveAndEnabled || !league.Endorsements.TryClaim(selectedEndorsement, currentDate))
                return;
            RefreshEndorsementConfirmation();
            EndorsementMailChanged?.Invoke();
        }

        private void RefreshEndorsementConfirmation()
        {
            string status = selectedEndorsement.Pending ? Localize("待领取", "Unclaimed") :
                Localize("已入账 ", "Paid ") + FormatDate(new DateTime(selectedEndorsement.paid));
            endorsementSummary.text = Localize("到期 ", "Due ") + FormatDate(selectedEndorsement.Day) +
                Localize(" · 本封合计 ", " · Report total ") + Money(league.Endorsements.Total(selectedEndorsement)) +
                " · " + status;
            SetFinanceMailConfirmation(confirmEndorsement, selectedEndorsement.Pending);
            bool paid = !selectedEndorsement.Pending && allowEndorsementActions;
            bool ledger = paid && EndorsementLedgerRequested != null;
            confirmEndorsement.gameObject.SetActive(!ledger);
            endorsementLedger.gameObject.SetActive(ledger);
            endorsementLedger.transform.GetChild(0).GetComponent<Text>().text = Localize("查看流水", "View transaction");
            bool available = league.Endorsements.FreeSlot(currentDate) >= 0;
            for (int i = 0; i < selectedEndorsement.lines.Length; i++)
            {
                var button = endorsementRows[i].Find("result/Repeat Report Plan").GetComponent<Button>();
                button.gameObject.SetActive(paid && RepeatEndorsementRequested != null);
                if (!button.gameObject.activeSelf)
                    continue;
                bool ready = league.Endorsements.RepeatProduct(selectedEndorsement, i, currentDate) != null;
                button.interactable = available && ready;
                button.GetComponentInChildren<Text>(true).text = !ready ? Localize("同款进行中", "Plan active") :
                    available ? Localize("再次安排", "Plan again") : Localize("无空位", "No free slots");
                int index = i;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    if (!button.isActiveAndEnabled || !button.IsInteractable() || selectedEndorsement is not { Pending: false } report)
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    if (RepeatEndorsementRequested?.Invoke(report, index, EndorsementReturn(report)) != true)
                        RefreshEndorsementConfirmation();
                });
            }
            locateEndorsement.gameObject.SetActive(EndorsementPaymentsRequested != null);
            locateEndorsement.transform.GetChild(0).GetComponent<Text>().text = Localize("定位期款", "Find payments");
            backToCupSponsors.gameObject.SetActive(ReturnToCupSponsors != null);
            backToCupSponsors.transform.GetChild(0).GetComponent<Text>().text =
                Localize("返回杯赛赞助", "Back to cup sponsors");
            nextEndorsement.gameObject.SetActive(NextEndorsement() != null);
            nextEndorsement.transform.GetChild(0).GetComponent<Text>().text =
                league.Settings.IsEmailAutoConfirmed(Email.ClubEndorsementResult)
                    ? Localize("打开并领取下一封", "Collect next report")
                    : Localize("下一封待领", "Next unclaimed");
            confirmEndorsement.transform.GetChild(0).GetComponent<Text>().text = selectedEndorsement.Pending
                ? Localize("领取款项", "Collect") : Localize("已入账", "Paid");
            endorsementGroups[selectedEndorsement].SetReadState(read: true, selected: true);
            RefreshUnreadCount();
        }

        private Action EndorsementReturn(Receipt report)
        {
            int filter = category.value;
            var origin = returnToSponsor;
            var source = RestoreEndorsementSource;
            var cup = ReturnToCupSponsors;
            bool cupLedger = allowCupLedger;
            var payment = FocusedEndorsementPayment;
            float scroll = endorsementScroll.verticalNormalizedPosition;
            float inbox = list.verticalNormalizedPosition;
            return () =>
            {
                gameObject.SetActive(true);
                transform.SetAsLastSibling();
                SetPreparationOverlay(cup != null);
                returnToSponsor = origin;
                RestoreEndorsementSource = source;
                ReturnToCupSponsors = cup;
                allowCupLedger = cupLedger;
                allowEndorsementActions = true;
                category.SetValueWithoutNotify(filter);
                RefreshInbox(false, endorsement: report);
                list.verticalNormalizedPosition = inbox;
                if (payment is { } original)
                    FocusEndorsementPayment(original, reveal: false);
                endorsementScroll.verticalNormalizedPosition = scroll;
            };
        }

        private void OpenEndorsementLedger()
        {
            if (!endorsementLedger.isActiveAndEnabled || !allowEndorsementActions ||
                selectedEndorsement is not { Pending: false } report || EndorsementLedgerRequested == null)
                return;
            var resume = EndorsementReturn(report);
            if (!EndorsementLedgerRequested(report, resume))
            {
                resume();
                endorsementSummary.text += "\n" + CupLedgerUnavailable;
                ResetFinanceMailScroll(endorsementScroll);
            }
        }

        private void HideEndorsementMail()
        {
            endorsementSidebar?.ClosePool();
            endorsementSidebar?.Show(league, currentDate, null);
            selectedEndorsement = null;
            FocusedEndorsementPayment = null;
            endorsementPaper?.gameObject.SetActive(false);
        }
    }
}
