using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Award = ESportsClub.Club.LegacyOpeningCupRewards.Award;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int CupCompetitionCategory = 1;
        private readonly Dictionary<Award, LegacyOpeningMailGroup> cupRewardGroups = new();
        private Award showingCupReward;
        private RectTransform cupRewardPanel;
        private Text cupRewardHeading, cupRank, cupPrize, cupPointsAward, cupRewardStatus;
        private Button confirmCupReward;

        internal event Action CupRewardsChanged;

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
                group.Show(true, date, award.CupName + "结算", LegacyOpeningLeague.WelcomeLetter.Sender);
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
                changed |= league.CupRewards.TryClaim(award);
            UpdateCupRewardPanel(award);
            if (changed)
                CupRewardsChanged?.Invoke();
        }

        private void ConfirmCupReward()
        {
            if (!league.CupRewards.TryClaim(showingCupReward))
                return;
            UpdateCupRewardPanel(showingCupReward);
            CupRewardsChanged?.Invoke();
        }

        private void UpdateCupRewardPanel(Award award)
        {
            cupRewardPanel.gameObject.SetActive(true);
            cupRewardHeading.text = award.CupName + "结算";
            cupRank.text = string.Format(CultureInfo.InvariantCulture, "最终名次  第 {0} 名", award.Rank);
            cupPrize.text = FormattableString.Invariant($"杯赛奖金  {LegacyTitleGameSettings.FormatMoney(award.Cash - award.SponsorCash)}");
            if (award.SponsorCash > 0)
                cupPrize.text += FormattableString.Invariant($"    赞助  {LegacyTitleGameSettings.FormatMoney(award.SponsorCash)}");
            cupPointsAward.text = string.Format(CultureInfo.InvariantCulture, "杯赛积分  +{0}", award.Points);
            cupRewardStatus.text = award.IsClaimed ? "奖励已入账" : "待确认";
            confirmCupReward.gameObject.SetActive(!award.IsClaimed);
            cupRewardGroups[award].SetReadState(award.IsRead, selected: true);
            RefreshUnreadCount();
        }

        private void CreateCupRewardPanel()
        {
            var source = (RectTransform)message.transform;
            var panel = new GameObject("Cup Reward Report", typeof(RectTransform), typeof(Image));
            cupRewardPanel = (RectTransform)panel.transform;
            cupRewardPanel.SetParent(source.parent, false);
            cupRewardPanel.anchorMin = source.anchorMin;
            cupRewardPanel.anchorMax = source.anchorMax;
            cupRewardPanel.pivot = source.pivot;
            cupRewardPanel.sizeDelta = source.sizeDelta;
            cupRewardPanel.anchoredPosition = source.anchoredPosition;
            panel.GetComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f, 0.98f);

            cupRewardHeading = CupMailLine("Cup Reward Heading", 26, -65, -15);
            cupRank = CupMailLine("Cup Reward Rank", 22, -127, -77);
            cupPrize = CupMailLine("Cup Reward Prize", 22, -183, -133);
            cupPointsAward = CupMailLine("Cup Reward Points", 22, -239, -189);
            cupRewardStatus = PayrollLabel(cupRewardPanel, "Cup Reward Status", "", 20, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.right, new Vector2(26, 10), new Vector2(-170, 52));

            var button = new GameObject("Confirm Cup Reward", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)button.transform;
            rect.SetParent(cupRewardPanel, false);
            rect.anchorMin = rect.anchorMax = Vector2.right;
            rect.offsetMin = new Vector2(-152, 10);
            rect.offsetMax = new Vector2(-26, 52);
            var background = button.GetComponent<Image>();
            background.color = new Color(0.14f, 0.39f, 0.44f);
            confirmCupReward = button.GetComponent<Button>();
            confirmCupReward.targetGraphic = background;
            confirmCupReward.onClick.AddListener(ConfirmCupReward);
            PayrollLabel(rect, "Confirm Cup Reward Label", "确认领取", 20, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private Text CupMailLine(string name, int fontSize, int bottom, int top) =>
            PayrollLabel(cupRewardPanel, name, "", fontSize, TextAnchor.MiddleLeft, Vector2.up, Vector2.one,
                new Vector2(26, bottom), new Vector2(-26, top));
    }
}
