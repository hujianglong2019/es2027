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
        private readonly List<RectTransform> trainingRows = new();
        private ScrollRect trainingScroll;
        private Button openTrainingPlan;
        private Text trainingHeading;

        internal event Action TrainingPlanRequested;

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
                group.Show(true, date, Localize("选手训练报告", "Player training report"), SecretaryName, SecretaryPortrait);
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
            {
                CloseLetterMember();
                trainingGroups[showingTraining.Day].SetReadState(showingTraining.IsRead, selected: false);
            }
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
            trainingScroll.StopMovement();
            trainingScroll.verticalNormalizedPosition = 1;
            if (changed)
                TrainingReportChanged?.Invoke();
        }

        private void ShowTrainingPage()
        {
            trainingPanel.gameObject.SetActive(true);
            trainingHeading.text = Localize("选手训练报告", "Player training report");
            var report = showingTraining;
            var completion = report.Completions[traineeIndex];
            trainingReportMember.text = LegacyOpeningTrainingView.ResultTitle(league, completion);
            trainingReportDetails.text = LegacyOpeningTrainingView.FormatGrowth(league, completion, showNet: false);
            SetReportText(viewTrainingResult.GetComponentInChildren<Text>(true), Localize("查看明细", "Details"), 19);
            SetReportText(openTrainingPlan.GetComponentInChildren<Text>(true), Localize("训练计划", "Training plan"), 19);
            SetFinanceMailConfirmation(acknowledgeTraining, !report.IsAcknowledged);
            viewTrainingResult.gameObject.SetActive(report.IsRecent(currentDate) &&
                league.AllPlayerMembers.Any(item => item.Id == completion.MemberId));
            trainingReportPage.text = $"{traineeIndex + 1} / {report.Completions.Count}  ·  {completion.MemberName}";
            trainingReportPage.supportRichText = false;
            bool paged = report.Completions.Count > 1;
            previousTrainee.gameObject.SetActive(paged);
            nextTrainee.gameObject.SetActive(paged);
            trainingReportPage.gameObject.SetActive(true);
            previousTrainee.interactable = traineeIndex > 0;
            nextTrainee.interactable = traineeIndex + 1 < report.Completions.Count;
            acknowledgeTraining.gameObject.SetActive(!report.IsAcknowledged);
            BindReportPlayers(report);
            trainingGroups[report.Day].SetReadState(report.IsRead, selected: true);
            RefreshUnreadCount();
        }

        private void CreateTrainingPanel()
        {
            trainingPanel = CreateMailPaper("Training Report Panel");
            trainingScroll = CreateClubLetterScroll(trainingPanel, "training", "Content_PlayerAttribute");
            var content = trainingScroll.content;
            var rows = (RectTransform)content.Find("players");
            if (rows.TryGetComponent<LayoutGroup>(out var layout)) layout.enabled = false;
            var template = rows.Find("item");
            template.gameObject.SetActive(false);
            var description = (RectTransform)content.Find("description");
            PlaceLetterRow(description, 0, 70);
            var title = (RectTransform)content.Find("title");
            PlaceLetterRow(title, 71, 54);
            title.gameObject.SetActive(true);
            // This game has five attributes. The source's sixth label and page arrows stay hidden.
            title.Find("Btn_UILast").gameObject.SetActive(false);
            title.Find("Btn_UINext").gameObject.SetActive(false);
            trainingHeading = Label("Training Report Heading", content, sender.font, "", 21,
                Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            trainingReportMember = Label("Training Report Member", content, sender.font, "", 21,
                Vector2.zero, Vector2.one, TextAnchor.MiddleRight);
            trainingReportDetails = Label("Training Report Growth", content, sender.font, "", 19,
                Vector2.zero, Vector2.one, TextAnchor.UpperLeft);
            trainingReportDetails.resizeTextForBestFit = true;
            trainingReportDetails.resizeTextMinSize = 14;
            trainingReportDetails.resizeTextMaxSize = 19;
            acknowledgeTraining = CreateFinanceMailConfirmation(trainingPanel, "Acknowledge Training Report", () =>
            {
                if (ConfirmTrainingLetter()) ShowTrainingPage();
            });
            var footer = acknowledgeTraining.transform.parent;
            Button ActionButton(string name, int distance, Action action)
            {
                var button = Instantiate(acknowledgeTraining, footer, false);
                button.name = name;
                ((RectTransform)button.transform).anchoredPosition += Vector2.left * distance;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => action());
                return button;
            }
            openTrainingPlan = ActionButton("Open Training Plan From Report", 165, () =>
            {
                if (showingTraining == null) return;
                if (!showingTraining.IsAcknowledged && !ConfirmTrainingLetter()) return;
                TrainingPlanRequested?.Invoke();
            });
            viewTrainingResult = ActionButton("View Training From Report", 330, () =>
            {
                if (showingTraining != null)
                    TrainingResultRequested?.Invoke(showingTraining.Completions[traineeIndex].MemberId, showingTraining.Day);
            });
            trainingReportPage = Label("Training Report Page", footer, sender.font, "", 18,
                new Vector2(.065f, .06f), new Vector2(.43f, .94f));
            trainingReportPage.resizeTextForBestFit = true;
            trainingReportPage.resizeTextMinSize = 12;
            trainingReportPage.resizeTextMaxSize = 18;
            previousTrainee = AddButton("Previous Training Report Member", footer, sender.font, "‹",
                new Vector2(.01f, .10f), new Vector2(.06f, .9f), () => { --traineeIndex; ShowTrainingPage(); });
            nextTrainee = AddButton("Next Training Report Member", footer, sender.font, "›",
                new Vector2(.435f, .10f), new Vector2(.485f, .9f), () => { ++traineeIndex; ShowTrainingPage(); });
        }

        private bool ConfirmTrainingLetter()
        {
            if (showingTraining == null || !league.Training.TryAcknowledge(showingTraining)) return false;
            TrainingReportChanged?.Invoke();
            return true;
        }

        private void BindReportPlayers(Report report)
        {
            var content = trainingScroll.content;
            var description = ClubLetterText(content, "description", Localize(
                "上排为训练前数值，未结训者显示报告当日数值。下排为净变化和年龄衰减，衰减已计入净变化。\n点击头像查看资料，选择结训选手查看明细。",
                "Top row shows starting ratings for finishers and report-day ratings for others. Net change includes aging loss.\nSelect a finisher for details or a portrait for the profile."));
            description.alignment = TextAnchor.MiddleLeft;
            description.color = new Color32(201, 208, 221, 255);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            description.resizeTextMaxSize = description.fontSize = 19;
            var title = content.Find("title");
            ClubLetterText(title, "player", Localize("选手", "Player"));
            var labels = title.Find("attributes");
            var names = LegacyOpeningTrainingView.AbilityNames(league);
            for (int i = 0; i < labels.childCount; i++)
            {
                var label = labels.GetChild(i).GetComponent<Text>();
                label.gameObject.SetActive(i < names.Count);
                if (i < names.Count) SetReportText(label, names[i], 19);
            }

            var panel = (RectTransform)content.Find("players");
            int height = report.Players.Count * 65;
            PlaceLetterRow(panel, 126, height);
            panel.gameObject.SetActive(true);
            var template = (RectTransform)panel.Find("item");
            for (int i = trainingRows.Count; i < report.Players.Count; i++)
                trainingRows.Add(Instantiate(template, panel, false));
            for (int i = 0; i < trainingRows.Count; ++i)
            {
                var row = trainingRows[i];
                row.gameObject.SetActive(i < report.Players.Count);
                if (i >= report.Players.Count) continue;
                PlaceLetterRow(row, 65 * i, 62);
                BindTrainingRow(row, i, report);
            }
            int y = 136 + height;
            PlaceLetterRow(trainingHeading.rectTransform, y, 36);
            PlaceLetterRow(trainingReportMember.rectTransform, y, 36);
            trainingHeading.rectTransform.sizeDelta = new Vector2(290, 36);
            trainingHeading.rectTransform.anchoredPosition += Vector2.left * 370;
            trainingReportMember.rectTransform.sizeDelta = new Vector2(720, 36);
            trainingReportMember.rectTransform.anchoredPosition += Vector2.right * 155;
            PlaceLetterRow(trainingReportDetails.rectTransform, y + 40, 154);
            content.sizeDelta = new Vector2(1055, y + 204);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        private static void SetReportText(Text label, string value, int maxSize)
        {
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.fontSize = label.resizeTextMaxSize = maxSize;
            label.text = value;
        }

        private void BindTrainingRow(RectTransform row, int index, Report report)
        {
            var record = report.Players[index];
            var result = report.Completions.FirstOrDefault(entry => entry.MemberId == record.id);
            bool finished = result != null;
            bool selected = finished && result == report.Completions[traineeIndex];
            var button = LegacyOpeningSocialPanel.Wire(row, "Training Table Row " + index, () =>
            {
                if (!finished || showingTraining != report) return;
                traineeIndex = report.Completions.TakeWhile(entry => entry != result).Count();
                ShowTrainingPage();
            });
            button.transition = Selectable.Transition.None;
            button.interactable = finished;
            button.image.color = selected ? new Color32(54, 104, 146, 170) :
                row.parent.Find("item").GetComponent<Image>().color;
            var head = row.Find("Head");
            var member = league.AllPlayerMembers.FirstOrDefault(player => player.Id == record.id);
            var retired = member == null ? league.RetiredPlayers.FirstOrDefault(item =>
                item.Member.Id == record.id && item.Day <= currentDate) : null;
            var face = member ?? retired?.Member;
            if (face != null)
                LegacyOpeningTeamBuildingView.ShowPortrait(head, face);
            else
                foreach (string part in new[] { "hair", "head", "bread", "glass", "Eyebrow", "Eyes" })
                    head.Find(part)?.gameObject.SetActive(false);
            var portrait = LegacyOpeningSocialPanel.Wire(head, "Head", () =>
            {
                if (showingTraining != report || !row.gameObject.activeInHierarchy) return;
                var current = league.AllPlayerMembers.FirstOrDefault(player => player.Id == record.id);
                if (current != null) ShowLetterMember(current);
                else if (retired != null) RetiredProfileRequested?.Invoke(retired);
            });
            portrait.interactable = face != null;
            var nickname = head.GetComponentsInChildren<Text>(true).First(label => label.gameObject.activeSelf);
            SetReportText(nickname, result?.MemberName ?? record.name, 29);
            string status;
            if (finished)
            {
                var plan = league.Training.FindPlanOn(result.PlanId, result.Started, beforeDismissal: true);
                status = plan == null ? Localize("已结训", "Completed") : LegacyOpeningCoachView.TrainingPlanName(plan);
            }
            else
                status = record.training ? Localize("训练中", "In training") : Localize("未训练", "No training");
            var badge = ClubLetterText(row, "havetrain", status, 10);
            badge.rectTransform.sizeDelta = new Vector2(144, 27);
            badge.rectTransform.anchoredPosition = new Vector2(-383, -16);
            badge.resizeTextMaxSize = badge.fontSize = 18;
            badge.color = finished ? new Color32(107, 229, 130, 255) : Color.white;
            var before = result?.Before ?? record.attributes;
            for (int i = 0; i < 6; ++i)
            {
                var start = row.Find("OriginalValue").GetChild(i).GetComponent<Text>();
                start.gameObject.SetActive(i < before.Count);
                if (i < before.Count)
                    SetReportText(start, Mathf.FloorToInt(before[i]).ToString(CultureInfo.InvariantCulture), 19);
                float net = finished && i < before.Count ? result.After[i] - before[i] : 0f;
                float aging = finished && i < result.AgingReduction.Count ? result.AgingReduction[i] : 0f;
                ShowDelta("AddValue", "up", i, net, i < before.Count);
                ShowDelta("ReduceValue", "down", i, aging, i < before.Count);
            }

            void ShowDelta(string path, string arrow, int i, float delta, bool visible)
            {
                var icons = row.Find(path + "Icon").GetChild(i);
                var value = row.Find(path).GetChild(i).GetComponent<Text>();
                bool changed = visible && Mathf.Abs(delta) >= .01f;
                icons.gameObject.SetActive(visible);
                icons.Find("cp").gameObject.SetActive(visible && !changed);
                icons.Find(arrow).gameObject.SetActive(changed && delta > 0);
                value.gameObject.SetActive(changed);
                if (!changed) return;
                SetReportText(value, delta.ToString("0.00", CultureInfo.InvariantCulture), 17);
                value.color = arrow == "up" && delta > 0 ? new Color32(107, 229, 130, 255) :
                    new Color32(248, 121, 121, 255);
            }
        }
    }
}
