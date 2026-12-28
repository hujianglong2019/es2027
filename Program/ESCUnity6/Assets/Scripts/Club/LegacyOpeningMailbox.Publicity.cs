using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Campaign = ESportsClub.Club.LegacyOpeningPublicity.Campaign;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int PublicityCategory = 6;
        private readonly Dictionary<Campaign, LegacyOpeningMailGroup> publicityGroups = new();
        private RectTransform publicityPaper, publicityHint;
        private ScrollRect publicityScroll;
        private Transform publicityChart;
        private Text publicityBody;
        private Button confirmPublicity;
        private Campaign shownCampaign;
        private Coroutine publicityAnimation;

        internal event Action PublicityMailChanged;

        private void RefreshPublicityGroups()
        {
            foreach (var group in publicityGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or PublicityCategory))
                return;

            foreach (var result in league.Publicity.Visible(currentDate))
            {
                if (!publicityGroups.TryGetValue(result, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Publicity Result Mail 202";
                    var row = (RectTransform)group.transform;
                    row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                    group.Initialize(Localize("宣传", "Publicity"), () => OpenPublicityResult(result));
                    publicityGroups.Add(result, group);
                }

                string date = result.MailDay == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - result.MailDay).Days);
                group.SetCategoryLabel(Localize("宣传", "Publicity"));
                group.gameObject.SetActive(true);
                group.Show(true, date, Localize("本次宣传结果", "Campaign results"), SecretaryName, SecretaryPortrait);
                group.SetReadState(result.Data.read, selected: false);
            }
        }

        private void OpenPublicityResult(Campaign result)
        {
            PrepareRetirementMail(publicityGroups[result]);
            if (publicityPaper == null)
                CreatePublicityPaper();

            shownCampaign = result;
            string outlet = LegacyOpeningPublicityView.PlatformName(result.Platform);
            string startDate = LegacyTitleGameSettings.FormatDate(result.Start);
            publicityBody.text = Localize($"于{startDate}在{outlet}媒体发布宣传，结果：",
                $"Results of the campaign launched on {startDate} with {outlet}");
            bool wasRead = result.Data.read;
            bool animate = !result.Data.confirmed && league.Settings.IsEmailAutoConfirmed(Email.ClubPublicityResult);
            result.Data.read = true;
            result.Data.confirmed |= animate;
            publicityPaper.gameObject.SetActive(true);
            ResetFinanceMailScroll(publicityScroll);
            RefreshPublicityConfirmation();
            ShowPublicityChart(animate);
            if (!wasRead || animate)
                PublicityMailChanged?.Invoke();
        }

        private void CreatePublicityPaper()
        {
            publicityPaper = CreateMailPaper("Original Publicity Result 202");
            var viewport = new GameObject("Publicity Result Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.SetParent(publicityPaper, false);
            FitBody(viewportRect);
            viewport.GetComponent<Image>().color = Color.clear;
            var view = LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_publicity_result",
                viewportRect, "Content_PublicityResult", sender.font);
            var body = (RectTransform)view.transform;
            publicityScroll = publicityPaper.gameObject.AddComponent<ScrollRect>();
            publicityScroll.viewport = viewportRect;
            publicityScroll.content = body;
            publicityScroll.horizontal = false;
            publicityScroll.movementType = ScrollRect.MovementType.Clamped;
            publicityScroll.scrollSensitivity = 24;
            LayoutRebuilder.ForceRebuildLayoutImmediate(body);
            float width = publicityPaper.rect.width;
            if (width > 0f && width < body.rect.width)
                body.localScale = Vector3.one * (width / body.rect.width);
            publicityBody = body.Find("Title").GetComponent<Text>();
            publicityChart = body.Find("Content/Impression");
            publicityChart.Find("5").gameObject.SetActive(false);
            publicityHint = LegacyOpeningPublicityView.BindChartHints(publicityPaper, publicityChart, sender.font, true,
                index => (int)(publicityChart.Find($"{index + 1}/value").localScale.y * 125f));
            confirmPublicity = CreateFinanceMailConfirmation(publicityPaper, "Confirm Publicity Result", ConfirmPublicityResult);
        }

        private void ConfirmPublicityResult()
        {
            if (shownCampaign == null || shownCampaign.Data.confirmed)
                return;
            shownCampaign.Data.confirmed = true;
            RefreshPublicityConfirmation();
            ShowPublicityChart(animate: true);
            PublicityMailChanged?.Invoke();
        }

        private void RefreshPublicityConfirmation()
        {
            SetFinanceMailConfirmation(confirmPublicity, !shownCampaign.Data.confirmed);
            publicityGroups[shownCampaign].SetReadState(read: true, selected: true);
            RefreshUnreadCount();
        }

        private void ShowPublicityChart(bool animate)
        {
            animate &= Application.isPlaying;
            LegacyOpeningPublicityView.DrawResult(publicityChart, shownCampaign, animate || !shownCampaign.Data.confirmed ? 0f : 1f);
            if (animate)
                publicityAnimation = StartCoroutine(AnimatePublicityChart(shownCampaign));
        }

        private IEnumerator AnimatePublicityChart(Campaign result)
        {
            float elapsed = 0f;
            int travel = 0;
            for (int i = 0; i < result.After.Length; i++)
                travel = Mathf.Max(travel, Mathf.Abs(result.After[i] - result.Before[i]));
            float seconds = travel / (125f * 0.2f);
            while (elapsed < seconds)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                LegacyOpeningPublicityView.DrawResult(publicityChart, result, Mathf.Min(1f, elapsed / seconds));
            }
            publicityAnimation = null;
        }

        private void HidePublicityMail()
        {
            if (publicityAnimation != null)
                StopCoroutine(publicityAnimation);
            publicityAnimation = null;
            shownCampaign = null;
            publicityHint?.gameObject.SetActive(false);
            publicityPaper?.gameObject.SetActive(false);
        }
    }
}
