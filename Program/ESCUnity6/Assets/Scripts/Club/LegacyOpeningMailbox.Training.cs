using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Report = ESportsClub.Club.LegacyOpeningTraining.Report;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int TeamCategory = 2;
        private readonly Dictionary<DateTime, LegacyOpeningMailGroup> trainingGroups = new();
        private Report showingTraining;
        private RectTransform trainingPanel;
        private Text trainingReportMember, trainingReportDetails, trainingReportPage;
        private Button acknowledgeTraining, previousTrainee, nextTrainee, viewTrainingResult;
        private int traineeIndex;
        private Action refreshTrainingCaptions;

        internal event Action TrainingReportChanged;
        internal event Action<int, DateTime> TrainingResultRequested;

        private Report RefreshTrainingGroups()
        {
            foreach (var group in trainingGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value != 0 && category.value != TeamCategory)
                return null;
            var visible = league.Training.Visible(currentDate).ToArray();
            foreach (var report in visible)
            {
                var day = report.Day;
                if (!trainingGroups.TryGetValue(day, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Training Completion Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize(Localize("队伍", "Team"), () =>
                    {
                        var current = league.Training.Visible(currentDate).FirstOrDefault(item => item.Day == day);
                        if (current != null)
                            OpenTrainingReport(current);
                    });
                    trainingGroups.Add(day, group);
                }
                group.gameObject.SetActive(true);
                string date = day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - day).Days);
                group.SetCategoryLabel(Localize("队伍", "Team"));
                group.Show(true, date, Localize("选手训练报告", "Player training report"), LegacyOpeningLeague.WelcomeLetter.Sender);
                group.SetReadState(report.IsRead, showingTraining == report);
            }
            return visible.FirstOrDefault(report => !report.IsAcknowledged) ?? visible.FirstOrDefault();
        }

        private void LayoutTrainingGroups(ref float y, float gap, bool immediate)
        {
            foreach (var item in trainingGroups.OrderByDescending(entry => entry.Key))
            {
                var group = item.Value;
                if (!group.gameObject.activeSelf)
                    continue;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -y);
                y += group.StepLayout(immediate) + gap;
            }
        }

        private void HideTrainingReport()
        {
            if (showingTraining != null)
                trainingGroups[showingTraining.Day].SetReadState(showingTraining.IsRead, selected: false);
            showingTraining = null;
            if (trainingPanel != null)
                trainingPanel.gameObject.SetActive(false);
        }

        private void OpenTrainingReport(Report report)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            showingTraining = report;
            traineeIndex = 0;
            bool changed = !report.IsRead;
            league.Training.MarkRead(report);
            if (league.Settings.IsEmailAutoConfirmed(Email.PlayerTrainingResult))
                changed |= league.Training.TryAcknowledge(report);
            if (trainingPanel == null)
                CreateTrainingPanel();
            ShowTrainingPage();
            if (changed)
                TrainingReportChanged?.Invoke();
        }

        private void ShowTrainingPage()
        {
            refreshTrainingCaptions();
            var report = showingTraining;
            var completion = report.Completions[traineeIndex];
            trainingReportMember.text = LegacyOpeningTrainingView.ResultTitle(league, completion);
            trainingReportDetails.text = LegacyOpeningTrainingView.FormatGrowth(league, completion, showNet: false);
            viewTrainingResult.GetComponentInChildren<Text>(true).text = Localize("查看训练", "View training");
            viewTrainingResult.gameObject.SetActive(report.IsRecent(currentDate) &&
                league.AllPlayerMembers.Any(item => item.Id == completion.MemberId));
            trainingReportPage.text = FormattableString.Invariant($"{traineeIndex + 1} / {report.Completions.Count}");
            bool paged = report.Completions.Count > 1;
            previousTrainee.gameObject.SetActive(paged);
            nextTrainee.gameObject.SetActive(paged);
            trainingReportPage.gameObject.SetActive(paged);
            previousTrainee.interactable = traineeIndex > 0;
            nextTrainee.interactable = traineeIndex + 1 < report.Completions.Count;
            acknowledgeTraining.gameObject.SetActive(!report.IsAcknowledged);
            trainingPanel.gameObject.SetActive(true);
            trainingGroups[report.Day].SetReadState(report.IsRead, selected: true);
            RefreshUnreadCount();
        }

        private void CreateTrainingPanel()
        {
            var source = (RectTransform)message.transform;
            trainingPanel = Rect("Training Report Panel", source.parent, source.anchorMin, source.anchorMax);
            trainingPanel.pivot = source.pivot;
            trainingPanel.sizeDelta = source.sizeDelta;
            trainingPanel.anchoredPosition = source.anchoredPosition;
            trainingPanel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f);
            Label("Training Report Heading", trainingPanel, sender.font, "选手训练报告", 27,
                new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.97f), TextAnchor.MiddleLeft);
            trainingReportMember = Label("Training Report Member", trainingPanel, sender.font, "", 21,
                new Vector2(0.06f, 0.70f), new Vector2(0.94f, 0.83f), TextAnchor.MiddleLeft);
            trainingReportDetails = Label("Training Report Growth", trainingPanel, sender.font, "", 20,
                new Vector2(0.06f, 0.22f), new Vector2(0.94f, 0.68f), TextAnchor.MiddleLeft);
            trainingReportPage = Label("Training Report Page", trainingPanel, sender.font, "", 18,
                new Vector2(0.16f, 0.06f), new Vector2(0.28f, 0.18f));
            previousTrainee = AddButton("Previous Training Report Member", trainingPanel, sender.font, "‹",
                new Vector2(0.06f, 0.06f), new Vector2(0.15f, 0.18f), () => { traineeIndex--; ShowTrainingPage(); });
            nextTrainee = AddButton("Next Training Report Member", trainingPanel, sender.font, "›",
                new Vector2(0.29f, 0.06f), new Vector2(0.38f, 0.18f), () => { traineeIndex++; ShowTrainingPage(); });
            viewTrainingResult = AddButton("View Training From Report", trainingPanel, sender.font, "",
                new Vector2(0.40f, 0.06f), new Vector2(0.67f, 0.18f), () =>
                {
                    if (showingTraining != null)
                        TrainingResultRequested?.Invoke(showingTraining.Completions[traineeIndex].MemberId, showingTraining.Day);
                });
            acknowledgeTraining = AddButton("Acknowledge Training Report", trainingPanel, sender.font, "确认",
                new Vector2(0.69f, 0.06f), new Vector2(0.94f, 0.18f), () =>
                {
                    if (!league.Training.TryAcknowledge(showingTraining))
                        return;
                    ShowTrainingPage();
                    TrainingReportChanged?.Invoke();
                });
            refreshTrainingCaptions = BindCaptions(trainingPanel.gameObject);
        }
    }
}
