using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Mail = ESportsClub.Club.LegacyOpeningCupRegistration.Mail;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly Dictionary<Mail, LegacyOpeningMailGroup> registrationGroups = new();
        private Mail showingRegistration;
        private RectTransform registrationPanel, registrationRows;
        private Text registrationHeading, registrationStatus, registrationHeader;
        private Button confirmRegistration, skipRegistration, clearRegistration;
        private GameObject registrationDialog;
        private Action registrationDecision;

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
            DismissRegistrationDialog();
            HideCupNotice();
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
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            showingRegistration = mail;
            registrationList.verticalNormalizedPosition = 1;
            registrationScroll.verticalNormalizedPosition = 1;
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

        private void DismissRegistrationDialog()
        {
            registrationDecision = null;
            registrationDialog?.SetActive(false);
        }

        private void ReviewRegistration(bool skip)
        {
            if (showingRegistration is not { IsConfirmed: false } mail || registrationDecision != null)
                return;
            var choices = mail.Options.Where(item => mail.IsSelected(item.Id) && !item.Entered).ToArray();
            if (choices.Length == 0)
            {
                // Acknowledging a locked invitation or skipping an empty letter discards no choices.
                if (skip) ConfirmRegistration(true);
                return;
            }

            if (registrationDialog == null)
            {
                // The backdrop stretches to its parent. UIEmail itself is only the inbox column.
                var center = Vector2.one * .5f;
                var cover = Rect("Cup Registration Cover", transform, center, center);
                registrationDialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog", cover,
                    "Cup Registration Dialog", sender.font);
                var shade = registrationDialog.GetComponent<Image>();
                shade.enabled = shade.raycastTarget = true;
                shade.color = new Color(0, 0, 0, .4f);
                var panel = registrationDialog.transform.Find("Animation");
                LegacyOpeningCareerMenu.Bind(panel, "btn/btnCancel", "Cancel Cup Registration", DismissRegistrationDialog);
                LegacyOpeningCareerMenu.Bind(panel, "btn/btnConfirm", "Accept Cup Registration", () =>
                {
                    if (!registrationDialog.activeInHierarchy) return;
                    var decision = registrationDecision;
                    DismissRegistrationDialog();
                    decision?.Invoke();
                });
            }
            // UIEmailContentCup.ConfirmCallback only commits on OK. Retain the letter and its
            // scroll position on cancel, and never accept a changed selection under this prompt.
            registrationDecision = () =>
            {
                if (showingRegistration != mail || mail.IsConfirmed) return;
                if (!choices.SequenceEqual(mail.Options.Where(item => mail.IsSelected(item.Id) && !item.Entered)))
                {
                    UpdateRegistrationPanel(Localize("报名状态有变，请重新核对。", "The entries changed. Review your selection."));
                    return;
                }
                ConfirmRegistration(skip);
            };
            HideRegistrationPreview();
            registrationScroll.StopMovement();
            registrationList.StopMovement();
            var dialog = registrationDialog.transform;
            var frame = (RectTransform)dialog.parent;
            var host = (RectTransform)transform.parent;
            frame.sizeDelta = host.rect.size;
            frame.position = host.TransformPoint(host.rect.center);
            transform.SetAsLastSibling();
            frame.SetAsLastSibling();
            registrationDialog.SetActive(true);
            var box = dialog.Find("Animation");
            string question = skip ? Localize("确定放弃已选的杯赛吗？", "Skip the selected cups?") :
                Localize("确定要完成杯赛报名？", "Confirm cup registration?");
            string names = string.Join(English ? ", " : "、", choices.Select(item => LegacyOpeningCupDefinition.DisplayName(item.Name)));
            RegistrationText(box.Find("title").GetComponent<Text>(), Localize("杯赛报名", "Cup registration"), 26, TextAnchor.MiddleCenter);
            RegistrationText(box.Find("content").GetComponent<Text>(), question + "\n\n" + names, 20, TextAnchor.MiddleCenter);
            box.Find("btn/Cancel Cup Registration/Text").GetComponent<Text>().text = Localize("取消", "Cancel");
            box.Find("btn/Accept Cup Registration/Text").GetComponent<Text>().text = Localize("确定", "OK");
            if (Application.isPlaying) LegacyOpeningModalBackdrop.Show(dialog, .65f);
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
            HideRegistrationPreview();
            registrationPanel.gameObject.SetActive(true);
            registrationHeading.text = English ? FormattableString.Invariant($"Cup registration · {mail.Day:MMMM yyyy}") :
                FormattableString.Invariant($"{mail.Day:yyyy年M月}杯赛报名");
            confirmRegistration.GetComponentInChildren<Text>(true).text = Localize("确认报名", "Register");
            bool automaticOnly = mail.Options.Count == 0;
            bool didNotQualify = automaticOnly && mail.Invitations.All(option => option.DidNotQualify);
            skipRegistration.GetComponentInChildren<Text>(true).text = automaticOnly
                ? Localize("知道了", "OK") : Localize("跳过此信", "Skip letter");
            RegistrationText(registrationHeader, didNotQualify ? Localize("未入围", "Not qualified") :
                automaticOnly ? Localize("已获资格", "Qualified") :
                Localize("可报名赛事", "Cup invitations"), 19, TextAnchor.MiddleLeft);
            int count = mail.Options.Count(item => mail.IsSelected(item.Id) && !item.Cup.Entered);
            registrationStatus.text = feedback.Length != 0 ? feedback :
                didNotQualify ? Localize("本队未入围，参赛名额已满。点击赛事图标查看分组和赛程。",
                    "Your team did not qualify. All places are filled. Open the event icon for groups and fixtures.") :
                automaticOnly ? Localize("已获得参赛资格，已自动报名。点击赛事图标查看分组和赛程。",
                    "Qualified and entered automatically. Open the event icon for groups and fixtures.") :
                mail.IsConfirmed ? Localize("报名信已处理，详情可查赛程。", "Letter processed. Open Details for fixtures.") :
                count > 0 ? Localize($"已选 {count} 项。确认后生成赛程，跳过将清空选择。",
                    count == 1 ? "1 cup selected. Register to draw fixtures. Skipping clears your selection." :
                    $"{count} cups selected. Register to draw fixtures. Skipping clears your selection.") :
                Localize("详情可查赛制和奖励。跳过后仍可在截止前从日历报名。",
                    "See Details for prizes and formats. If you skip, you can still enter from the calendar before the deadline.");
            confirmRegistration.interactable = clearRegistration.interactable = count > 0;
            confirmRegistration.gameObject.SetActive(!mail.IsConfirmed && !automaticOnly);
            skipRegistration.gameObject.SetActive(!mail.IsConfirmed);
            clearRegistration.gameObject.SetActive(!mail.IsConfirmed && !automaticOnly);
            registrationGroups[mail].SetReadState(mail.IsRead, selected: true);
            RefreshUnreadCount();

            autoRegistration.gameObject.SetActive(!mail.IsConfirmed && !automaticOnly);
            autoRegistration.GetComponentInChildren<Text>(true).text = Localize("自动选择", "Auto select");
            clearRegistration.GetComponentInChildren<Text>(true).text = Localize("清空", "Clear");
            var options = mail.Invitations;
            bool canSelect = mail.Options.Any(option => !mail.IsSelected(option.Id) &&
                league.CupRegistration.BlockSelection(mail, option, currentDate).Length == 0);
            autoRegistration.interactable = !mail.IsConfirmed && canSelect;
            for (int i = 0; i < registrationItems.Count; i++)
                registrationItems[i].gameObject.SetActive(i < options.Count);
            for (int i = 0; i < options.Count; i++)
            {
                if (i >= registrationItems.Count)
                    registrationItems.Add(Instantiate(registrationItem, registrationRows, false));
                BindRegistrationRow(registrationItems[i], mail, options[i]);
            }
            registrationRows.sizeDelta = new Vector2(0, 120 * options.Count);
            ShowRegistrationCalendar(mail);
            LayoutRebuilder.ForceRebuildLayoutImmediate(registrationRows);
        }

        private readonly List<RectTransform> registrationItems = new();
        private readonly List<RectTransform> registrationDays = new();
        private RectTransform registrationItem, registrationCalendar;
        private RectTransform registrationPreview, previewPointer;
        private Button autoRegistration;
        private ScrollRect registrationList, registrationScroll;

        private void AutoSelectRegistration()
        {
            var mail = showingRegistration;
            if (mail == null || mail.IsConfirmed)
                return;
            bool changed = false;
            foreach (var option in mail.Options)
                if (!mail.IsSelected(option.Id) && !option.Cup.Entered &&
                    league.CupRegistration.BlockSelection(mail, option, currentDate).Length == 0)
                    changed |= league.CupRegistration.Toggle(mail, option.Id, currentDate);
            if (!changed)
                return;
            UpdateRegistrationPanel();
            CupRegistrationChanged?.Invoke();
        }

        private void OpenInvitedCup(Mail mail, int id)
        {
            if (showingRegistration != mail)
                return;
            HideRegistrationPreview();
            if (LegacyOpeningWorldCup.Supports(league.GameType, id))
            {
                var viewed = currentDate.Year == mail.Day.Year ? currentDate : new DateTime(mail.Day.Year, 12, 31);
                WorldCupDetailsRequested?.Invoke(viewed, id);
                return;
            }
            CupDetailsRequested?.Invoke(mail, id, selected =>
            {
                if (showingRegistration == mail)
                    ToggleRegistration(selected);
            });
        }

        private static void RegistrationText(Text text, string value, int size, TextAnchor alignment)
        {
            text.text = value;
            text.fontSize = text.resizeTextMaxSize = size;
            text.resizeTextMinSize = Math.Min(14, size);
            text.resizeTextForBestFit = true;
            text.alignment = alignment;
            text.raycastTarget = false;
        }

        private static void RegistrationBox(Transform node, float left, float top, float width, float height)
        {
            var rect = (RectTransform)node;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void RegistrationLogo(Image target, string icon)
        {
            target.sprite = string.IsNullOrEmpty(icon) ? null : Resources.Load<Sprite>("UI/cuplogo/" + icon);
            target.preserveAspect = true;
            target.enabled = target.sprite != null;
        }

        private void BindRegistrationRow(RectTransform row, Mail mail, LegacyOpeningCupRegistration.Option option)
        {
            int id = option.Id;
            string key = id.ToString(CultureInfo.InvariantCulture);
            row.name = "Cup Invitation " + key;
            row.gameObject.SetActive(true);
            var details = row.GetComponentsInChildren<Button>(true)[0];
            var toggle = row.GetComponentsInChildren<Button>(true)[1];
            string icon = option.Icon;
            var background = row.Find("IconBg").GetComponent<Image>();
            int suffix = icon?.IndexOf("bg_", StringComparison.Ordinal) ?? -1;
            background.sprite = suffix < 0 ? null : Resources.LoadAll<Sprite>("UI/cuplogoBg")
                .FirstOrDefault(sprite => sprite.name == "cup_" + icon.Substring(suffix));
            background.enabled = background.sprite != null;
            background.raycastTarget = false;
            background.color = new Color32(155, 164, 192, 255);
            details.name = "Cup Details " + key;
            toggle.name = "Toggle Cup Registration " + key;
            details.onClick.RemoveAllListeners();
            details.onClick.AddListener(() => OpenInvitedCup(mail, id));
            toggle.onClick.RemoveAllListeners();
            toggle.onClick.AddListener(() => ToggleRegistration(id));
            bool selected = mail.IsSelected(id);
            string reason = !selected ? league.CupRegistration.BlockSelection(mail, option, currentDate) : "";
            bool conflict = option.World == null && !selected && !option.Entered && !mail.IsConfirmed && reason.Length != 0;
            string state = option.DidNotQualify ? Localize("未获参赛资格", "Did not qualify") :
                option.Entered ? Localize("已报名", "Registered") : mail.IsConfirmed ? Localize("未报名", "Not entered") :
                selected ? Localize("已选择", "Selected") : conflict ? Localize("不可选", "Unavailable") : Localize("选择", "Select");
            string range = FormatShortDate(option.FirstDay) + "–" + FormatShortDate(option.LastDay);
            var time = row.GetComponentsInChildren<Text>(true).First(label => label.name == "Time");
            time.transform.SetParent(toggle.transform, false);
            time.transform.SetAsFirstSibling();
            var name = row.Find("Name").GetComponent<Text>();
            RegistrationBox(details.transform, 7, 34, 84, 84);
            // The original Select image is disabled. Its narrow SelectBg alone cannot
            // receive clicks on the date and cup name in the wider registration row.
            var hit = toggle.GetComponent<Image>();
            hit.color = Color.clear;
            hit.enabled = hit.raycastTarget = true;
            hit.canvasRenderer.cullTransparentMesh = false;
            RegistrationBox(toggle.transform, 96, 0, 283, 120);
            RegistrationBox(toggle.transform.Find("SelectBg"), 234, 33, 49, 87);
            RegistrationBox(time.transform, 7, 4, 232, 28);
            RegistrationBox(name.transform, 103, 37, 220, option.DidNotQualify ? 48 : 76);
            name.transform.SetAsLastSibling();
            RegistrationText(time, option.DidNotQualify ? range : range + "   " + state, 19, TextAnchor.MiddleLeft);
            RegistrationText(name, LegacyOpeningCupDefinition.DisplayName(option.Name), 22, TextAnchor.MiddleLeft);
            time.color = selected || option.Entered ? new Color32(108, 231, 183, 255) :
                conflict ? new Color32(255, 183, 139, 255) : new Color32(192, 215, 234, 255);
            name.color = Color.white;
            var select = toggle.transform.Find("SelectBg/Select");
            select.gameObject.SetActive(selected || option.Entered || option.DidNotQualify);
            select.GetComponent<Image>().color = option.DidNotQualify ? new Color32(0, 0, 0, 77) : new Color32(89, 184, 183, 255);
            select.Find("Lock").gameObject.SetActive(option.World != null);
            var noQualifier = select.Find("Lock/NoQualifier").GetComponent<Text>();
            noQualifier.gameObject.SetActive(option.DidNotQualify);
            if (option.DidNotQualify)
            {
                RegistrationBox(noQualifier.transform, -202, -5, 199, 24);
                RegistrationText(noQualifier, state, 17, TextAnchor.MiddleLeft);
            }
            toggle.transform.Find("SelectBg/No").gameObject.SetActive(conflict);
            toggle.interactable = option.World == null && !mail.IsConfirmed && !option.Entered && !conflict;
            details.transform.Find("Level").gameObject.SetActive(false);
            details.transform.Find("LevelIcon").gameObject.SetActive(false);
            RegistrationLogo(details.GetComponent<Image>(), icon);
            var pointer = (RectTransform)row.Find("Pointer");
            RegistrationBox(pointer, 342, 5, 24, 24);
            pointer.gameObject.SetActive(true);
            pointer.SetAsLastSibling();
            var trigger = pointer.GetComponent<EventTrigger>() ?? pointer.gameObject.AddComponent<EventTrigger>();
            trigger.triggers.Clear();
            void Bind(EventTriggerType type, Action<PointerEventData> action)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(data => action((PointerEventData)data));
                trigger.triggers.Add(entry);
            }
            string eligibility = option.DidNotQualify ? state :
                option.World != null ? Localize("自动获得参赛资格", "Qualified automatically") :
                toggle.interactable && !selected ? Localize("可报名", "Eligible") : state;
            Bind(EventTriggerType.PointerEnter, _ => ShowRegistrationPreview(pointer, option, eligibility));
            Bind(EventTriggerType.PointerExit, _ =>
            {
                if (previewPointer == pointer)
                    HideRegistrationPreview();
            });
            // EventTrigger receives these before its parent ScrollRect. Keep the list draggable over the icon.
            Bind(EventTriggerType.Scroll, registrationList.OnScroll);
            Bind(EventTriggerType.InitializePotentialDrag, registrationList.OnInitializePotentialDrag);
            Bind(EventTriggerType.BeginDrag, registrationList.OnBeginDrag);
            Bind(EventTriggerType.Drag, registrationList.OnDrag);
            Bind(EventTriggerType.EndDrag, registrationList.OnEndDrag);
        }

        private void HideRegistrationPreview()
        {
            previewPointer = null;
            registrationPreview.gameObject.SetActive(false);
        }

        private void PositionRegistrationPreview(Vector2 _)
        {
            if (previewPointer == null)
                return;
            var bounds = registrationPanel.rect;
            var size = registrationPreview.rect.size;
            var corner = registrationPanel.InverseTransformPoint(previewPointer.TransformPoint(previewPointer.rect.max));
            float top = bounds.yMax - corner.y;
            if (top > bounds.height * .5f)
                top += previewPointer.rect.height - size.y;
            registrationPreview.anchoredPosition = new Vector2(
                Mathf.Clamp(corner.x - bounds.xMin, 0, bounds.width - size.x),
                -Mathf.Clamp(top, 0, bounds.height - size.y));
        }

        private void ShowRegistrationPreview(RectTransform pointer, LegacyOpeningCupRegistration.Option option, string eligibility)
        {
            var detail = registrationPreview;
            var levels = option.Cup?.Definition;
            var world = option.World;
            var rewards = world == null ? option.Cup.Rewards : league.WorldCupRewards(option.Id);
            string tier = levels?.Tier ?? "WORLD";
            void Label(string path, string text, int size = 17) =>
                RegistrationText(detail.Find(path).GetComponent<Text>(), text, size, TextAnchor.MiddleCenter);
            LegacyOpeningCupView.BindCupLogo(detail.Find("Top"), option.Icon);
            Label("Top/Name", LegacyOpeningCupDefinition.DisplayName(option.Name), 20);
            Label("Top/Time", $"{FormatDate(option.FirstDay)} – {FormatDate(option.LastDay)}");
            Label("Mid/Value", Localize("等级", "Tier"));
            Label("Mid/Value/Text", LegacyOpeningCupView.TierName(tier));
            var icon = detail.Find("Mid/Value/Icon").GetComponent<Image>();
            string spriteName = "cup_" + tier.ToLowerInvariant();
            icon.sprite = Resources.LoadAll<Sprite>("UI/cup").FirstOrDefault(sprite => sprite.name == spriteName);
            icon.enabled = icon.sprite != null;
            void Meter(string path, string caption, float level)
            {
                Label(path, caption);
                LegacyOpeningScoutSearchView.Stars(detail.Find(path + "/Star"), level * 20);
            }
            Meter("Mid/Bonus", Localize("奖金", "Prize money"), levels?.BonusLevel ?? world.BonusLevel);
            Meter("Mid/Challenge", Localize("挑战性", "Difficulty"), levels?.ChallengeLevel ?? world.ChallengeLevel);
            Meter("Mid/Fans", Localize("影响力", "Prestige"), levels?.FansLevel ?? world.FansLevel);
            Label("Mid2/Text", Localize("参赛资格", "Eligibility"));
            Label("Qualifier", eligibility, 15);
            void Prize(int rank, string key, string place)
            {
                var line = detail.Find($"Bottom/Bg/Rank{rank}");
                long amount = rewards?.Prize(rank) ?? 0;
                line.gameObject.SetActive(amount > 0);
                // The original medal image and its caption have the same name.
                RegistrationText(line.GetComponentsInChildren<Text>(true).Single(text => text.name == key),
                    place, 16, TextAnchor.MiddleCenter);
                RegistrationText(line.Find(key + "Bonus").GetComponent<Text>(), FormatMoney(amount), 18, TextAnchor.MiddleRight);
            }
            Prize(1, "First", Localize("冠军", "1st"));
            Prize(2, "Second", Localize("亚军", "2nd"));
            Prize(3, "Third", rewards?.Prize(4) > 0 ? Localize("3–4 名", "3rd–4th") : Localize("季军", "3rd"));
            previewPointer = pointer;
            detail.SetAsLastSibling();
            detail.gameObject.SetActive(true);
            PositionRegistrationPreview(default);
        }

        private void ShowRegistrationCalendar(Mail mail)
        {
            var month = mail.Day;
            var names = registrationCalendar.Find("MonthPanelTitle");
            for (int i = 0; i < 7; i++)
                RegistrationText(names.GetChild(i).GetComponent<Text>(), English
                    ? CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)i)
                    : new[] { "日", "一", "二", "三", "四", "五", "六" }[i], 26, TextAnchor.MiddleCenter);
            var panel = (RectTransform)registrationCalendar.Find("MonthPanel");
            var template = (RectTransform)panel.Find("Day");
            template.gameObject.SetActive(false);
            int offset = (int)month.DayOfWeek;
            int count = DateTime.DaysInMonth(month.Year, month.Month);
            for (int i = 0; i < 42; i++)
            {
                if (registrationDays.Count <= i)
                    registrationDays.Add(Instantiate(template, panel, false));
                var cell = registrationDays[i];
                int day = i - offset + 1;
                cell.gameObject.SetActive(day > 0 && day <= count);
                if (!cell.gameObject.activeSelf)
                    continue;
                cell.name = "Registration Day " + day.ToString(CultureInfo.InvariantCulture);
                RegistrationBox(cell, i % 7 * 156.3f + 1, i / 7 * 132.2f + 1, 154, 130);
                var date = month.AddDays(day - 1);
                var selected = mail.Invitations.FirstOrDefault(option => (option.Entered || mail.IsSelected(option.Id)) &&
                    date >= option.FirstDay && date <= option.LastDay);
                var contents = cell.Find("Day");
                var badge = cell.Find("cup");
                foreach (Transform child in cell)
                    child.gameObject.SetActive(child == contents || selected.Id != 0 && child == badge);
                contents.Find("TransferTextBG").gameObject.SetActive(false);
                contents.SetAsLastSibling();
                var dayShade = contents.GetComponent<Image>();
                dayShade.raycastTarget = false;
                dayShade.color = selected.Id == 0 ? Color.clear : new Color32(46, 138, 147, 68);
                var label = contents.Find("Text_Day").GetComponent<Text>();
                RegistrationBox(label.transform, 3, 1, 38, 32);
                RegistrationText(label, day.ToString(CultureInfo.InvariantCulture), 26, TextAnchor.MiddleCenter);
                label.color = date == currentDate.Date ? new Color32(255, 198, 73, 255) : Color.white;
                if (selected.Id == 0)
                    continue;
                var logo = badge.Find("Icon").GetComponent<Image>();
                logo.sprite = Resources.LoadAll<Sprite>("UI/cup")
                    .FirstOrDefault(sprite => sprite.name == selected.Icon);
                logo.enabled = logo.sprite != null;
                var cupName = badge.Find("Name").GetComponent<Text>();
                RegistrationBox(cupName.transform, 2, 77, 150, 52);
                RegistrationText(cupName, LegacyOpeningCupDefinition.DisplayName(selected.Name), 24, TextAnchor.MiddleCenter);
                cupName.color = Color.white;
                var link = badge.GetComponent<Button>();
                link.onClick.RemoveAllListeners();
                link.onClick.AddListener(() => OpenInvitedCup(mail, selected.Id));
            }
        }

        private void CreateRegistrationPanel()
        {
            registrationPanel = CreateMailPaper("Cup Registration Report");
            var viewport = Rect("Registration Viewport", registrationPanel, Vector2.zero, Vector2.one);
            viewport.offsetMin = new Vector2(0, 48);
            viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            registrationScroll = registrationPanel.gameObject.AddComponent<ScrollRect>();
            registrationScroll.horizontal = false;
            registrationScroll.viewport = viewport;
            registrationScroll.movementType = ScrollRect.MovementType.Clamped;
            registrationScroll.scrollSensitivity = 35;
            var content = LoadSponsorPart("Content_CupSignUp", viewport);
            content.GetComponent<ContentSizeFitter>().enabled = false;
            content.GetComponent<VerticalLayoutGroup>().enabled = false;
            content.gameObject.SetActive(true);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(1055, 576);
            registrationScroll.content = content;
            registrationHeading = content.Find("TitleContent").GetComponent<Text>();
            RegistrationBox(registrationHeading.transform, 0, 0, 1055, 40);
            RegistrationText(registrationHeading, "", 24, TextAnchor.MiddleLeft);
            registrationHeading.name = "Cup Registration Heading";
            registrationCalendar = (RectTransform)content.Find("Calendar");
            RegistrationBox(registrationCalendar, 393, 44, 1095, 875);
            var header = content.Find("CupListTitle");
            RegistrationBox(header, 0, 44, 379, 41);
            registrationHeader = header.Find("Text").GetComponent<Text>();
            RegistrationBox(header.Find("Text"), 8, 2, 145, 37);
            autoRegistration = header.Find("BtnAuto").GetComponent<Button>();
            clearRegistration = header.Find("BtnClear").GetComponent<Button>();
            RegistrationBox(autoRegistration.transform, 155, 6, 113, 30);
            RegistrationBox(clearRegistration.transform, 274, 6, 99, 30);
            autoRegistration.transform.localScale = Vector3.one;
            autoRegistration.name = "Auto Cup Registration";
            clearRegistration.name = "Clear Cup Registration";
            autoRegistration.onClick.AddListener(AutoSelectRegistration);
            clearRegistration.onClick.AddListener(ClearRegistration);
            foreach (var button in new[] { clearRegistration, autoRegistration })
            {
                var label = button.GetComponentInChildren<Text>(true);
                FitBody(label.rectTransform);
                RegistrationText(label, "", 18, TextAnchor.MiddleCenter);
            }
            var listView = Rect("Registration Choices", content, Vector2.up, Vector2.up);
            RegistrationBox(listView, 0, 87, 379, 485);
            listView.gameObject.AddComponent<RectMask2D>();
            listView.gameObject.AddComponent<Image>().color = Color.clear;
            registrationList = listView.gameObject.AddComponent<ScrollRect>();
            registrationList.horizontal = false;
            registrationList.viewport = listView;
            registrationList.movementType = ScrollRect.MovementType.Clamped;
            registrationList.scrollSensitivity = 40;
            registrationRows = (RectTransform)content.Find("CupList");
            registrationRows.SetParent(listView, false);
            registrationRows.anchorMin = Vector2.up;
            registrationRows.anchorMax = Vector2.one;
            registrationRows.pivot = new Vector2(.5f, 1);
            registrationRows.anchoredPosition = Vector2.zero;
            registrationList.content = registrationRows;
            registrationItem = (RectTransform)registrationRows.Find("CupItem");
            registrationItem.GetComponent<LayoutElement>().minHeight = 120;
            registrationItem.gameObject.SetActive(false);
            // Keep the original card outside both nested scroll masks and let the pointer reach the rows below.
            registrationPreview = (RectTransform)content.Find("CupDetail");
            registrationPreview.SetParent(registrationPanel, false);
            registrationPreview.Find("Qualifier").GetComponent<ContentSizeFitter>().enabled = false;
            RegistrationBox(registrationPreview.Find("Mid/Value/Text"), 100, 0, 118, 22);
            foreach (var graphic in registrationPreview.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            registrationList.onValueChanged.AddListener(PositionRegistrationPreview);
            registrationScroll.onValueChanged.AddListener(PositionRegistrationPreview);
            registrationStatus = PayrollLabel(registrationPanel, "Cup Registration Status", "", 18, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.right, new Vector2(2, 1), new Vector2(-3, 46));
            registrationStatus.color = new Color32(255, 216, 134, 255);
            var footer = LoadSponsorPart("SponsorMailControls", registrationPanel);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            confirmRegistration = footer.GetComponentInChildren<Button>(true);
            confirmRegistration.name = "Confirm Cup Registration";
            skipRegistration = Instantiate(confirmRegistration, footer, false);
            skipRegistration.name = "Skip Cup Registration";
            ((RectTransform)skipRegistration.transform).anchoredPosition -= new Vector2(166, 0);
            confirmRegistration.onClick.AddListener(() => ReviewRegistration(false));
            skipRegistration.onClick.AddListener(() => ReviewRegistration(true));
        }
    }
}
