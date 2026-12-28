using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Mail = ESportsClub.Club.LegacyOpeningCupRegistration.Mail;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly Dictionary<Mail, LegacyOpeningMailGroup> registrationGroups = new();
        private Mail showingRegistration;
        private RectTransform registrationPanel, registrationRows;
        private Text registrationHeading, registrationStatus;
        private Button confirmRegistration, skipRegistration, clearRegistration;

        internal event Action CupRegistrationChanged;
        internal event Action<Mail, int, Action<int>> CupDetailsRequested;

        private Mail RefreshRegistrationGroups()
        {
            foreach (var group in registrationGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value != 0 && category.value != CupCompetitionCategory)
                return null;
            var visible = league.CupRegistration.Visible(currentDate).ToArray();
            foreach (var mail in visible)
            {
                if (!registrationGroups.TryGetValue(mail, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Cup Registration Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize("比赛", () => OpenRegistration(mail));
                    registrationGroups.Add(mail, group);
                }

                group.gameObject.SetActive(true);
                string date = mail.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - mail.Day).Days);
                group.SetCategoryLabel(Localize("比赛", "Match"));
                group.Show(true, date, Localize("本月杯赛报名", "Monthly cup registration"), LegacyOpeningLeague.WelcomeLetter.Sender);
                group.SetReadState(mail.IsRead, showingRegistration == mail);
            }
            return visible.FirstOrDefault(mail => !mail.IsConfirmed) ?? visible.FirstOrDefault();
        }

        private void LayoutRegistrationGroups(ref float y, float gap, bool immediate)
        {
            foreach (var entry in registrationGroups.OrderByDescending(entry => entry.Key.Day))
            {
                var group = entry.Value;
                if (!group.gameObject.activeSelf)
                    continue;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -y);
                y += group.StepLayout(immediate) + gap;
            }
        }

        private void HideRegistration()
        {
            if (showingRegistration != null)
                registrationGroups[showingRegistration].SetReadState(showingRegistration.IsRead, selected: false);
            showingRegistration = null;
            if (registrationPanel != null)
                registrationPanel.gameObject.SetActive(false);
        }

        private void OpenRegistration(Mail mail)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            if (registrationPanel == null)
                CreateRegistrationPanel();

            message.SetActive(false);
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            showingFacility = false;
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            showingRegistration = mail;
            bool changed = !mail.IsRead;
            mail.IsRead = true;
            UpdateRegistrationPanel();
            if (changed)
                CupRegistrationChanged?.Invoke();
        }

        private void ToggleRegistration(int cupId)
        {
            if (!league.CupRegistration.Toggle(showingRegistration, cupId, currentDate))
                return;
            UpdateRegistrationPanel();
            CupRegistrationChanged?.Invoke();
        }

        private void ClearRegistration()
        {
            if (!league.CupRegistration.Clear(showingRegistration, currentDate))
                return;
            UpdateRegistrationPanel();
            CupRegistrationChanged?.Invoke();
        }

        private void ConfirmRegistration(bool skip)
        {
            if (showingRegistration is not { IsConfirmed: false } mail)
                return;
            if (skip)
                league.CupRegistration.Clear(mail, currentDate);
            string reason = league.CupRegistration.Confirm(mail, currentDate);
            UpdateRegistrationPanel(reason);
            CupRegistrationChanged?.Invoke();
        }

        private void UpdateRegistrationPanel(string feedback = "")
        {
            var mail = showingRegistration;
            registrationPanel.gameObject.SetActive(true);
            registrationHeading.text = English ? FormattableString.Invariant($"Cup registration · {mail.Day:MMMM yyyy}") :
                FormattableString.Invariant($"{mail.Day:yyyy年M月}杯赛报名");
            confirmRegistration.GetComponentInChildren<Text>(true).text = Localize("确认报名", "Register");
            skipRegistration.GetComponentInChildren<Text>(true).text = Localize("跳过此信", "Skip letter");
            clearRegistration.GetComponentInChildren<Text>(true).text = Localize("清空选择", "Clear selection");
            int count = mail.Options.Count(item => mail.IsSelected(item.Id) && !item.Cup.Entered);
            registrationStatus.text = feedback.Length != 0 ? feedback :
                mail.IsConfirmed ? Localize("报名信已处理，详情可查赛程。", "Letter processed. Open Details for fixtures.") :
                count > 0 ? Localize($"已选 {count} 项。确认后生成赛程，跳过将清空选择。",
                    count == 1 ? "1 cup selected. Register to draw fixtures. Skipping clears your selection." :
                    $"{count} cups selected. Register to draw fixtures. Skipping clears your selection.") :
                Localize("详情可查赛制和奖励。跳过后仍可在截止前从日历报名。",
                    "See Details for prizes and formats. If you skip, you can still enter from the calendar before the deadline.");
            confirmRegistration.interactable = clearRegistration.interactable = count > 0;
            confirmRegistration.gameObject.SetActive(!mail.IsConfirmed);
            skipRegistration.gameObject.SetActive(!mail.IsConfirmed);
            clearRegistration.gameObject.SetActive(!mail.IsConfirmed);
            registrationGroups[mail].SetReadState(mail.IsRead, selected: true);
            RefreshUnreadCount();

            foreach (Transform child in registrationRows)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            for (int i = 0; i < mail.Options.Count; i++)
            {
                var option = mail.Options[i];
                bool selected = mail.IsSelected(option.Id);
                string reason = !selected ? league.CupRegistration.BlockSelection(mail, option, currentDate) : "";
                string state = option.Cup.Entered ? Localize("已报名", "Registered") : mail.IsConfirmed ? Localize("未报名", "Not entered") :
                    selected ? Localize("已选择", "Selected") : reason.Length != 0 ?
                        Localize("不可选，见详情", "Unavailable · See details") : Localize("选择", "Select");
                string name = FormattableString.Invariant($"{LegacyOpeningCupDefinition.DisplayName(option.Cup.Name)}  {LegacyTitleGameSettings.FormatShortDate(option.Cup.FirstDay)}–{LegacyTitleGameSettings.FormatShortDate(option.Cup.LastDay)}  ·  {state}");
                float rowHeight = 1f / Math.Max(mail.Options.Count, 5);
                float top = 1f - i * rowHeight;
                string objectName = "Toggle Cup Registration " + option.Id.ToString(CultureInfo.InvariantCulture);
                var button = RegistrationButton(registrationRows, objectName, name, new Vector2(0f, top - rowHeight + 0.015f),
                    new Vector2(0.84f, top), Vector2.zero, Vector2.zero, () => ToggleRegistration(option.Id));
                RegistrationButton(registrationRows, "Cup Details " + option.Id.ToString(CultureInfo.InvariantCulture),
                    Localize("详情", "Details"), new Vector2(0.85f, top - rowHeight + 0.015f),
                    new Vector2(1f, top), Vector2.zero, Vector2.zero, () =>
                    {
                        if (showingRegistration == mail)
                            CupDetailsRequested?.Invoke(mail, option.Id, id =>
                            {
                                if (showingRegistration == mail)
                                    ToggleRegistration(id);
                            });
                    });
                button.interactable = !mail.IsConfirmed && !option.Cup.Entered && (selected || reason.Length == 0);
            }
        }

        private void CreateRegistrationPanel()
        {
            var source = (RectTransform)message.transform;
            var panel = new GameObject("Cup Registration Report", typeof(RectTransform), typeof(Image));
            registrationPanel = (RectTransform)panel.transform;
            registrationPanel.SetParent(source.parent, false);
            registrationPanel.anchorMin = source.anchorMin;
            registrationPanel.anchorMax = source.anchorMax;
            registrationPanel.pivot = source.pivot;
            registrationPanel.sizeDelta = source.sizeDelta;
            registrationPanel.anchoredPosition = source.anchoredPosition;
            panel.GetComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f, 0.98f);

            registrationHeading = PayrollLabel(registrationPanel, "Cup Registration Heading", "", 26, TextAnchor.MiddleLeft,
                Vector2.up, Vector2.one, new Vector2(26, -58), new Vector2(-26, -10));
            registrationStatus = PayrollLabel(registrationPanel, "Cup Registration Status", "", 18, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.right, new Vector2(26, 64), new Vector2(-26, 102));

            registrationStatus.resizeTextForBestFit = true;
            registrationStatus.resizeTextMinSize = 12;
            registrationStatus.resizeTextMaxSize = 18;
            registrationRows = (RectTransform)new GameObject("Cup Registration Choices", typeof(RectTransform)).transform;
            registrationRows.SetParent(registrationPanel, false);
            registrationRows.anchorMin = Vector2.zero;
            registrationRows.anchorMax = Vector2.one;
            registrationRows.offsetMin = new Vector2(26, 109);
            registrationRows.offsetMax = new Vector2(-26, -69);

            confirmRegistration = RegistrationButton(registrationPanel, "Confirm Cup Registration", "确认报名", Vector2.right, Vector2.right,
                new Vector2(-152, 10), new Vector2(-26, 52), () => ConfirmRegistration(false));
            skipRegistration = RegistrationButton(registrationPanel, "Skip Cup Registration", "跳过此信", Vector2.right, Vector2.right,
                new Vector2(-287, 10), new Vector2(-161, 52), () => ConfirmRegistration(true));
            clearRegistration = RegistrationButton(registrationPanel, "Clear Cup Registration", "清空选择", Vector2.zero, Vector2.zero,
                new Vector2(26, 10), new Vector2(141, 52), ClearRegistration);
        }

        private Button RegistrationButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Action onClick)
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var image = node.GetComponent<Image>();
            image.color = new Color(0.16f, 0.28f, 0.39f);
            var button = node.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
            var text = PayrollLabel(rect, "Label", label, 18, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = 18;
            return button;
        }
    }
}
