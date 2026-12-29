using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Award = ESportsClub.Club.LegacyOpeningCupRewards.Award;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int CupCompetitionCategory = 1;
        private readonly Dictionary<Award, LegacyOpeningMailGroup> cupRewardGroups = new();
        private Award showingCupReward, historicalCupReward;
        private RectTransform cupRewardPanel;
        private Text cupRewardHeading, cupRank, cupPrize, cupSponsorResult, cupPointsAward, cupRewardStatus;
        private Text cupSponsorCash, secondSponsorCash, cupTotal, cupPrevious, cupCashHeading, cupPointsHeading;
        private Button confirmCupReward, nextCupReward, previousCupReward, returnCupReward;
        private Button prizeLedger, bonusLedger, secondBonusLedger;
        private bool allowCupLedger;

        internal event Action CupRewardsChanged;
        internal event Func<Award, Kind, Action, bool> CupLedgerRequested;

        private static string RewardSubject(Award award) =>
            LegacyOpeningCupDefinition.DisplayName(award.CupName) + Localize("结算", " prize statement");

        private Award RefreshCupRewardGroups()
        {
            foreach (var group in cupRewardGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value != 0 && category.value != CupCompetitionCategory)
                return null;
            var visible = league.CupRewards.Visible(currentDate).ToArray();
            foreach (var award in visible)
            {
                if (!cupRewardGroups.TryGetValue(award, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Cup Reward Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize("比赛", () => OpenCupReward(award));
                    cupRewardGroups.Add(award, group);
                }
                group.gameObject.SetActive(true);
                var date = award.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - award.Day).Days);
                group.SetCategoryLabel(Localize("比赛", "Match"));
                group.Show(true, date, RewardSubject(award), SecretaryName, SecretaryPortrait);
                group.SetReadState(award.IsRead, showingCupReward == award);
            }
            return visible.FirstOrDefault(award => !award.IsClaimed) ?? visible.FirstOrDefault();
        }

        private void LayoutCupRewardGroups(ref float y, float gap, bool immediate)
        {
            foreach (var entry in cupRewardGroups.OrderByDescending(entry => entry.Key.Day).ThenBy(entry => entry.Key.CupId))
            {
                var group = entry.Value;
                if (!group.gameObject.activeSelf)
                    continue;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -y);
                y += group.StepLayout(immediate) + gap;
            }
        }

        private void HideCupReward()
        {
            if (showingCupReward != null)
                cupRewardGroups[showingCupReward].SetReadState(showingCupReward.IsRead, selected: false);
            showingCupReward = null;
            historicalCupReward = null;
            if (cupRewardPanel != null)
                cupRewardPanel.gameObject.SetActive(false);
        }

        private void OpenCupReward(Award award)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HidePayroll();
            HideCupReward();
            if (cupRewardPanel == null)
                CreateCupRewardPanel();

            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            showingFacility = false;
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);
            message.SetActive(false);

            showingCupReward = award;
            bool changed = !award.IsRead;
            award.IsRead = true;
            if (league.Settings.IsEmailAutoConfirmed(Email.CupSecretaryEnd))
                changed |= league.CupRewards.TryClaimOn(award, currentDate);
            UpdateCupRewardPanel(award);
            if (changed)
                CupRewardsChanged?.Invoke();
        }

        private void ConfirmCupReward()
        {
            if (historicalCupReward != null || !confirmCupReward.gameObject.activeInHierarchy ||
                !league.CupRewards.TryClaimOn(showingCupReward, currentDate))
                return;
            UpdateCupRewardPanel(showingCupReward);
            CupRewardsChanged?.Invoke();
        }

        private void UpdateCupRewardPanel(Award award)
        {
            // Keep the inbox selection on the live letter, even for editions outside its 30-day window.
            bool history = historicalCupReward != null;
            cupRewardPanel.gameObject.SetActive(true);
            string cupName = LegacyOpeningCupDefinition.DisplayName(award.CupName);
            // The original secretary comments on the result instead of repeating the mail subject.
            cupRewardHeading.text = history ? RewardSubject(award) + " · " + FormatDate(award.Day) :
                award.Rank == 1 ? Localize($"我们拿下了{cupName}的冠军！", $"We won the {cupName}!") :
                Localize($"本届{cupName}已经结束。", $"Our run in the {cupName} has ended.");
            cupRank.text = string.Format(CultureInfo.InvariantCulture, Localize("最终名次  第 {0} 名", "Final rank  {0}"), award.Rank);
            var previous = league.CupRewards.PreviousResult(award);
            previousCupReward.gameObject.SetActive(previous != null);
            previousCupReward.GetComponentInChildren<Text>(true).text = Localize("查看上次参赛明细", "Previous entry details");
            returnCupReward.gameObject.SetActive(history);
            returnCupReward.GetComponentInChildren<Text>(true).text = Localize("返回原信", "Back to message");
            cupPrevious.gameObject.SetActive(previous != null);
            if (previous != null)
                cupPrevious.text = Localize(
                    $"上次参赛（{previous.Day.Year}）  第 {previous.Rank} 名 · 奖金合计 {Money(previous.Cash)} · 杯赛积分 +{previous.Points}",
                    $"Last entry ({previous.Day.Year})  Rank {previous.Rank} · Total prize {Money(previous.Cash)} · Cup points +{previous.Points}");
            SetRewardAmount(cupPrize, award.Cash - award.SponsorCash);
            SetRewardAmount(cupTotal, award.Cash);
            var receipt = league.CupSponsors.Receipt(award.CupId, award.Rank, award.Day);
            cupSponsorResult.gameObject.SetActive(receipt.Sponsor != null);
            cupCashHeading.text = Localize("奖金明细", "Prize breakdown");
            bool canCheck = !history && award.IsClaimed && allowCupLedger && CupLedgerRequested != null &&
                LegacyOpeningCupRewards.InMailbox(award, currentDate);
            SetCupLink(prizeLedger, Localize("杯赛奖金 · ", "Cup prize · ") + cupName,
                canCheck && award.Cash > award.SponsorCash);
            UpdateSponsorAmounts(award, receipt.Sponsor?.DisplayName, canCheck);
            cupTotal.transform.parent.Find("title").GetComponent<Text>().text = Localize("现金合计", "Total cash");
            if (receipt.Sponsor != null)
            {
                string result = LegacyOpeningBusinessView.SponsorOutcome(receipt.Target, receipt.Bonus, award.SponsorCash);
                cupSponsorResult.text = receipt.Sponsor.DisplayName + " · " + result +
                    Localize(" · 已用 1 次", " · 1 use consumed");
            }
            cupPointsHeading.text = Localize("杯赛积分", "Cup points");
            cupPointsAward.text = "+" + award.Points.ToString(CultureInfo.InvariantCulture);
            cupRewardStatus.text = award.IsClaimed ? Localize("奖励已入账", "Reward credited") : Localize("待确认", "Pending");
            if (award.ClaimedOn is DateTime paid && paid != award.Day)
                cupRewardStatus.text += " · " + FormatDate(paid);
            if (history)
                cupRewardStatus.text = Localize("往届记录（只读）", "Past entry (read-only)") + " · " + cupRewardStatus.text;
            confirmCupReward.GetComponentInChildren<Text>(true).text = Localize("确认领取", "Claim reward");
            confirmCupReward.gameObject.SetActive(!history && !award.IsClaimed);
            nextCupReward.gameObject.SetActive(!history && award.IsClaimed && NextCupReward() != null);
            nextCupReward.GetComponentInChildren<Text>(true).text =
                league.Settings.IsEmailAutoConfirmed(Email.CupSecretaryEnd)
                    ? Localize("打开并领取下一封", "Open & claim next")
                    : Localize("查看下一封待领", "Next unclaimed");
            if (history)
                return;
            cupRewardGroups[award].SetReadState(award.IsRead, selected: true);
            RefreshUnreadCount();
        }

        private static void SetRewardAmount(Text label, long cash)
        {
            SetFinanceAmount(label, cash);
            if (cash > 0)
                label.text = "+" + label.text;
        }

        private void UpdateSponsorAmounts(Award award, string currentBrand, bool canCheck)
        {
            // A converted letter can have two separate bonuses even when the contracts have
            // expired. Both lines link to the same posted transaction. Never post extra cash.
            var source = league.OriginalPrize(award.CupId, award.Day);
            bool detailed = source?.bonuses is { Length: > 0 and <= LegacyOpeningCupSponsors.SlotCount };
            bool two = detailed && source.bonuses.Length == 2;
            bool show = detailed || currentBrand != null || award.SponsorCash > 0;
            bonusLedger.gameObject.SetActive(show);
            secondBonusLedger.gameObject.SetActive(two);
            if (!show)
                return;

            Show(bonusLedger, cupSponsorCash, 0);
            if (two)
                Show(secondBonusLedger, secondSponsorCash, 1);

            void Show(Button link, Text amount, int index)
            {
                long cash = detailed ? source.bonuses[index] : award.SponsorCash;
                string brand = detailed ? LegacyOpeningCupSponsors.OriginalRewardBrand(source.sponsorIds[index]) : currentBrand;
                string caption = Localize("赞助奖金", "Sponsor bonus");
                if (!string.IsNullOrWhiteSpace(brand))
                    caption += " · " + brand;
                else if (two)
                    caption += " " + (index + 1);
                SetRewardAmount(amount, cash);
                SetCupLink(link, caption, canCheck && cash > 0);
            }
        }

        internal static Button BindCupLink(Transform row, Action open)
        {
            var link = row.gameObject.AddComponent<Button>();
            link.targetGraphic = row.Find("title").GetComponent<Text>();
            link.onClick.AddListener(() =>
            {
                if (!link.isActiveAndEnabled)
                    return;
                LegacyTitleSettingsView.PlayClick();
                open();
            });
            return link;
        }

        internal static void SetCupLink(Button link, string label, bool enabled)
        {
            link.enabled = enabled;
            ((Text)link.targetGraphic).text = enabled ? label + Localize(" · 查看流水  >", " · View transaction  >") : label;
        }

        internal static string CupLedgerUnavailable => Localize("无法唯一匹配这笔流水，请在赛季财务中核对。",
            "No unique transaction found. Check season finances.");

        private void OpenCupLedger(Kind kind)
        {
            var award = showingCupReward;
            if (historicalCupReward != null || award is not { IsClaimed: true } || CupLedgerRequested == null ||
                !allowCupLedger || !LegacyOpeningCupRewards.InMailbox(award, currentDate))
                return;
            var origin = returnToSponsor;
            int filter = category.value;
            void ReturnToReward()
            {
                gameObject.SetActive(true);
                transform.SetAsLastSibling();
                returnToSponsor = origin;
                allowCupLedger = true;
                category.SetValueWithoutNotify(filter);
                RefreshInbox(false, reward: award);
            }
            if (!CupLedgerRequested(award, kind, ReturnToReward))
            {
                ReturnToReward();
                cupRewardStatus.text = CupLedgerUnavailable;
            }
        }

        private Award NextCupReward() => league.CupRewards.Visible(currentDate)
            .Where(item => !item.IsClaimed && cupRewardGroups.ContainsKey(item))
            .OrderBy(item => item.Day).ThenBy(item => item.CupId).FirstOrDefault();

        private void CreateCupRewardPanel()
        {
            cupRewardPanel = CreateMailPaper("Cup Reward Report");
            var body = LoadSponsorPart("Content_CupSecretaryEnd", cupRewardPanel);
            // Keep the original layout groups so hiding an absent sponsor also closes the gap.
            body.GetComponent<VerticalLayoutGroup>().spacing = 4;
            cupRewardHeading = body.Find("information").GetComponent<Text>();
            cupRewardHeading.name = "Cup Reward Heading";
            cupRewardHeading.color = Color.white;
            SetLine(cupRewardHeading, 26, 38);
            LegacyOpeningMailGroup.FitLabel(cupRewardHeading, 17);
            cupRank = Detail("Cup Reward Rank", 22, 1);
            cupPrevious = Detail("Cup Reward Previous", 20, 2);
            cupSponsorResult = Detail("Cup Sponsor Result", 19, 3);
            cupRewardStatus = Detail("Cup Reward Status", 20, body.childCount);
            cupCashHeading = body.Find("title/Text").GetComponent<Text>();
            cupCashHeading.name = "Cup Reward Breakdown";
            cupPointsHeading = body.Find("title_points/Text").GetComponent<Text>();
            cupPointsHeading.name = "Cup Reward Points Heading";
            cupPointsAward = body.Find("CupPoints/Value").GetComponent<Text>();
            cupPointsAward.name = "Cup Reward Points";
            cupPointsAward.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 130);
            var icon = body.Find("CupPoints/Image").GetComponent<Image>();
            icon.name = "Cup Points Icon";
            icon.raycastTarget = false;

            var template = body.Find("Items/item");
            cupPrize = AmountRow("Cup Reward Prize");
            cupSponsorCash = AmountRow("Cup Reward Sponsor");
            prizeLedger = BindCupLink(cupPrize.transform.parent, () => OpenCupLedger(Kind.TournamentPrize));
            bonusLedger = BindCupLink(cupSponsorCash.transform.parent, () => OpenCupLedger(Kind.Sponsorship));
            prizeLedger.name = "Cup Reward Prize Ledger";
            bonusLedger.name = "Cup Reward Bonus Ledger";
            secondSponsorCash = AmountRow("Cup Reward Second Sponsor");
            secondBonusLedger = BindCupLink(secondSponsorCash.transform.parent, () => OpenCupLedger(Kind.Sponsorship));
            secondBonusLedger.name = "Cup Reward Second Bonus Ledger";
            cupTotal = AmountRow("Cup Reward Total");
            var footer = LoadSponsorPart("SponsorMailControls", cupRewardPanel);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            confirmCupReward = footer.GetComponentInChildren<Button>();
            confirmCupReward.name = "Confirm Cup Reward";
            nextCupReward = Instantiate(confirmCupReward, footer, false);
            nextCupReward.name = "Next Unclaimed Cup Reward";
            // Keep a second click on Claim from opening another letter.
            var nextRect = (RectTransform)nextCupReward.transform;
            nextRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 210);
            nextRect.anchoredPosition -= new Vector2(180, 0);
            confirmCupReward.onClick.AddListener(ConfirmCupReward);
            nextCupReward.onClick.AddListener(() =>
            {
                if (historicalCupReward == null && showingCupReward is { IsClaimed: true } && NextCupReward() is { } next)
                    cupRewardGroups[next].Open();
            });
            previousCupReward = HistoryButton("Previous Cup Reward", 5);
            returnCupReward = HistoryButton("Return To Cup Reward", 245);
            previousCupReward.onClick.AddListener(() =>
            {
                if (showingCupReward != null &&
                    league.CupRewards.PreviousResult(historicalCupReward ?? showingCupReward) is { } previous)
                {
                    historicalCupReward = previous;
                    UpdateCupRewardPanel(previous);
                }
            });
            returnCupReward.onClick.AddListener(() =>
            {
                if (historicalCupReward == null)
                    return;
                historicalCupReward = null;
                UpdateCupRewardPanel(showingCupReward);
            });
            foreach (var label in cupRewardPanel.GetComponentsInChildren<Text>(true))
            {
                label.font = sender.font;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 12;
                label.resizeTextForBestFit = true;
            }

            Button HistoryButton(string name, float x)
            {
                var button = Instantiate(confirmCupReward, footer, false);
                button.name = name;
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 0.5f);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 220);
                rect.anchoredPosition = new Vector2(x, 0);
                return button;
            }

            void SetLine(Text text, int size, int height)
            {
                text.alignment = TextAnchor.MiddleLeft;
                text.fontSize = size;
                text.raycastTarget = false;
                var layout = text.GetComponent<LayoutElement>();
                layout.minHeight = layout.preferredHeight = height;
            }

            Text Detail(string name, int size, int order)
            {
                var text = Instantiate(cupRewardHeading, body, false);
                text.name = name;
                text.transform.SetSiblingIndex(order);
                SetLine(text, size, 30);
                return text;
            }

            Text AmountRow(string name)
            {
                var row = Instantiate(template, template.parent, false);
                row.gameObject.SetActive(true);
                var title = row.Find("title").GetComponent<Text>();
                title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 650);
                title.resizeTextMaxSize = title.fontSize;
                title.resizeTextMinSize = 14;
                title.resizeTextForBestFit = true;
                var value = row.Find("value").GetComponent<Text>();
                value.name = name;
                return value;
            }
        }
    }
}
