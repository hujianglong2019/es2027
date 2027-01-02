using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine.UI;
using Campaign = ESportsClub.Club.LegacyOpeningStaffRecruitment.Campaign;
using Method = ESportsClub.Club.LegacyOpeningStaffRecruitment.Method;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;
using Staff = ESportsClub.Club.LegacyOpeningStaff;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;
using Sequence = ESportsClub.Club.LegacyManagerTutorial.Sequence;
using static ESportsClub.Club.LegacyOpeningCareerMenu;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffCenterView
    {
        private readonly RectTransform root;
        private readonly Font font;
        private readonly Action changed, scout;
        private GameObject center, recruitment, expense, contract, capacityNotice;
        private readonly Dictionary<GameObject, Action> captionRefresh = new();

        private void RefreshPanelCaptions(GameObject panel)
        {
            // Bind before any person, salary or campaign data is displayed.
            if (captionRefresh.TryGetValue(panel, out var refresh))
            {
                refresh();
                return;
            }
            captionRefresh.Add(panel, BindCaptions(panel));
        }
        private LegacyOpeningLeague league;
        private DateTime day;
        private Campaign report;
        private Staff candidate;
        private Button recruit, recruitCoach, postRecruitment, confirmCost, offer;
        private RectTransform recruitRows, recruitTemplate;
        private Method selectedMethod;
        private Role recruitmentRole;
        private Dropdown[] terms;
        private LegacyManagerTutorialOverlay tutorial;
        private LegacyOpeningStaffEditView editor;
        internal Action<bool> OfferVisibilityChanged { get; set; }
        internal Action OnDismissed { get; set; }
        internal bool EmbeddedProfile { get; set; }

        internal bool IsOpen => root.gameObject.activeInHierarchy || closeStaffClub != null;

        internal LegacyOpeningStaffCenterView(Transform parent, Font font, Action changed, Action scout)
        {
            this.font = font;
            this.changed = changed;
            this.scout = scout;
            root = new GameObject("Staff Center Layer", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            day = date.Date;
            center ??= CreateCenter();
            Activate(center);
            ShowCenter();
            ShowTutorial();
        }

        internal void OpenOffer(LegacyOpeningLeague state, DateTime date, Campaign from, int id)
        {
            // Content_StaffRecruitResult opens the profile before SignUpStaff checks the role's vacancies.
            if (!OpenCandidateProfile(state, date, from, id))
                return;
            string full = league.StaffRecruitment.CapacityBlock(from, day);
            if (full.Length == 0)
            {
                ShowOffer(state, date, from, id, false);
                return;
            }
            if (capacityNotice == null)
            {
                capacityNotice = Instantiate("Title/dialog", root, "Staff Capacity Notice", font);
                var shade = capacityNotice.GetComponent<Image>();
                shade.enabled = shade.raycastTarget = true;
                shade.color = new Color(0, 0, 0, .6f);
                var box = capacityNotice.transform.Find("Animation");
                box.Find("title").gameObject.SetActive(false);
                box.Find("Image (1)").gameObject.SetActive(false);
                box.Find("btn/btnCancel").gameObject.SetActive(false);
                var ok = Bind(box, "btn/btnConfirm", "Dismiss Staff Capacity Notice", () =>
                {
                    capacityNotice.SetActive(false);
                    profileControls.interactable = true;
                });
                ((RectTransform)ok.transform).anchoredPosition = Vector2.zero;
            }
            var panel = capacityNotice.transform.Find("Animation");
            panel.localScale = staffProfile.transform.localScale;
            panel.Find("content").GetComponent<Text>().text = full;
            panel.Find("btn/Dismiss Staff Capacity Notice").GetComponentInChildren<Text>(true).text = Localize("确定", "OK");
            profileControls.interactable = false;
            capacityNotice.transform.SetAsLastSibling();
            capacityNotice.SetActive(true);
        }

        private void ShowOffer(LegacyOpeningLeague state, DateTime date, Campaign from, int id, bool renew)
        {
            league = state;
            day = date.Date;
            report = from;
            renewing = renew;
            candidate = renew ? league.StaffRecruitment.ContractStaff(id) : league.StaffRecruitment.Candidate(id);
            contract ??= CreateOffer();
            Activate(contract);
            offer.GetComponentInChildren<Text>(true).text = Localize("提交报价", "Submit offer");
            var tr = contract.transform;
            ShowStaffHead(tr.Find("Player/head"), candidate);
            tr.Find("Player/contract/value").GetComponent<Text>().text = Localize("身价 ", "Value ") + Money(candidate.Value);
            ResetOfferResult();
            for (int clause = 0; clause < terms.Length; clause++)
            {
                int index = clause;
                terms[clause].ClearOptions();
                terms[clause].AddOptions(Enumerable.Range(0, league.StaffRecruitment.Options(clause).Length).Select(option =>
                {
                    long value = league.StaffRecruitment.Amount(candidate, index, option);
                    return index == 1 ? value + Localize(" 赛季", value == 1 ? " season" : " seasons") : Money(value);
                }).ToList());
            }
            ShowNegotiation();
        }

        internal void Close()
        {
            closeStaffClub?.Invoke();
            OnDismissed = null;
            CancelTutorial();
            CloseTaskOverlays();
            OfferVisibilityChanged?.Invoke(false);
            root.gameObject.SetActive(false);
            if (editor != null)
                editor.gameObject.SetActive(false);
            if (expense != null)
                expense.SetActive(false);
            if (dismissal != null)
                dismissal.SetActive(false);
            if (capacityNotice != null)
                capacityNotice.SetActive(false);
            var teamPage = profileTeamPage;
            profileTeamPage = null;
            if (teamPage?.IsOpen == true)
                teamPage.RefreshAfterProfile();
        }

        private void Activate(GameObject panel)
        {
            RefreshPanelCaptions(panel);
            // A training sidebar shares the page with the course picker. Offers remain modal.
            if (EmbeddedProfile)
                root.GetComponent<Image>().raycastTarget = panel != staffProfile;
            OfferVisibilityChanged?.Invoke(panel == contract);
            if (panel != center)
                CancelTutorial();
            if (center != null)
                center.SetActive(center == panel || panel == staffProfile && profileFromCenter);
            if (recruitment != null)
                recruitment.SetActive(recruitment == panel);
            if (contract != null)
                contract.SetActive(contract == panel);
            if (staffProfile != null)
            {
                // Keep the employee visible alongside the proposed terms, as in UIContractStaff.
                staffProfile.SetActive(staffProfile == panel || panel == contract);
                profileControls.interactable = panel == staffProfile;
            }
            panel.transform.SetAsLastSibling();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            panel.SetActive(true);
            Canvas.ForceUpdateCanvases();
            var view = (RectTransform)panel.transform;
            bool mainPage = panel == center || panel == recruitment || panel == contract;
            float scale = Mathf.Clamp(Mathf.Min(root.rect.width / (mainPage ? 1271 : 1120), root.rect.height / 895), 0.1f, 1f);
            view.localScale = new Vector3(scale, scale, 1);
            if (mainPage) view.anchoredPosition = new Vector2(-76, -8) * scale;
        }

        private GameObject LoadPane(string resource, string name)
        {
            var node = Instantiate("UI/Club/" + resource, root, name, font);
            var rect = (RectTransform)node.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            return node;
        }

        private GameObject CreateCenter()
        {
            var panel = LoadPane("staff_center", "Original Staff Center");
            Bind(panel.transform, "UICenter/Btn_Close", "Close Staff Center", () =>
            {
                var resume = OnDismissed;
                Close();
                resume?.Invoke();
            });
            Bind(panel.transform, "List/Secretary/Bg/EditBtn", "Edit Current Staff", () => EditCurrentStaff());
            recruit = Bind(panel.transform, "List/Observer/RecruitBtn", "Open City Observer Recruitment",
                () => OpenRecruitment(Role.Observer));
            recruit.GetComponentInChildren<Text>(true).text = "招聘分析师";
            var search = Bind(panel.transform, "List/Observer/SeekBtn", "Open Staff Scouting", () => { Close(); scout(); });
            search.GetComponentInChildren<Text>(true).text = "考察";
            var coach = panel.transform.Find("List/Coach");
            recruitCoach = Bind(coach, "RecruitBtn", "Open Coach Recruitment", () => OpenRecruitment(Role.Coach));
            recruitCoach.GetComponentInChildren<Text>(true).text = "招聘教练";
            coach.Find("Coach2/Lock/Text").GetComponent<Text>().text = "获得一个城市级杯赛冠军";
            // UIStaffCenter uses the same recruitment action for each vacancy and its role button.
            for (int i = 0; i < 2; i++)
                Bind(coach, $"Coach{i + 1}/Empty/Add", $"Staff Coach Vacancy {i}", () => OpenRecruitment(Role.Coach));
            for (int i = 0; i < 5; i++)
                Bind(panel.transform, $"List/Observer/O{i + 1}/Empty/Add", $"Staff Observer Vacancy {i}",
                    () => OpenRecruitment(Role.Observer));
            void Heading(string path, string text)
            {
                var label = panel.transform.Find(path).GetComponent<Text>();
                LegacyTitleGameSettings.FitCaption(label);
                label.text = text;
            }
            Heading("List/Secretary/Text", "秘书");
            Heading("List/Coach/Text", "教练");
            Heading("List/Observer/Text", "分析师");
            return panel;
        }

        private void EditCurrentStaff(int? focus = null)
        {
            bool applicant = focus.HasValue && !league.StaffRecruitment.TermsFor(focus.Value, day).HasValue;
            if ((focus.HasValue ? staffProfile?.activeInHierarchy != true ||
                    applicant && !league.StaffRecruitment.CanEditApplicant(profileReport, focus.Value, day) :
                    center?.activeInHierarchy != true) ||
                editor != null && editor.gameObject.activeSelf)
                return;
            if (editor == null)
            {
                var prefab = Resources.Load<LegacyOpeningStaffEditView>("UI/Club/staff_member_edit");
                editor = UnityEngine.Object.Instantiate(prefab, root, false);
                editor.name = "Current Staff Editor";
                editor.Applied += () =>
                {
                    if (center != null && center.activeInHierarchy)
                        ShowCenter();
                    if (staffProfile != null && staffProfile.activeInHierarchy)
                        RefreshProfile(league.StaffRecruitment.TermsFor(profileStaffId, day)?.Staff ??
                            league.StaffRecruitment.Candidate(profileStaffId));
                    changed();
                };
            }
            editor.ShowCurrentTeam(league, day, focus, applicant ? profileReport : null);
        }

        internal static string AnalystSlotRequirement(int index) => index switch
        {
            1 => Localize("战队进行3场比赛", "Play 3 matches"),
            2 => Localize("战队获得5场比赛的胜利", "Win 5 matches"),
            3 => Localize("战队进入甲级联赛", "Reach Division 1"),
            4 => Localize("战队进入超级联赛", "Reach the Super League"),
            _ => ""
        };

        private void ShowCenter()
        {
            var list = center.transform.Find("List");
            var secretary = list.Find("Secretary/Bg/Head");
            // The secretary has no nationality picker. Do not display the prefab's placeholder flag.
            secretary.Find("nation").gameObject.SetActive(false);
            var secretaryLabel = secretary.Find("name").GetComponent<Text>();
            secretaryLabel.supportRichText = false;
            LegacyTitleGameSettings.FitCaption(secretaryLabel);
            secretaryLabel.text = league.Secretary.Name == LegacyOpeningLeague.DefaultSecretaryName
                ? Localize("俱乐部秘书", "Club Secretary") : league.Secretary.Name;
            secretary.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(league.Secretary.Portrait);
            var coachPanel = list.Find("Coach");
            var observerPanel = list.Find("Observer");
            RefreshSlots(coachPanel, Role.Coach, "Coach", "Coach", "Lock", 2);
            RefreshSlots(observerPanel, Role.Observer, "O", "ObserverHead", "Locked", 5);
            for (int index = 1; index < 5; index++)
                observerPanel.Find("O" + (index + 1) + "/Locked/Text").GetComponent<Text>().text = AnalystSlotRequirement(index);
            RefreshRecruiting(coachPanel, recruitCoach, Role.Coach);
            RefreshRecruiting(observerPanel, recruit, Role.Observer);
        }

        private void ShowTutorial()
        {
            var guide = league.ManagerTutorial;
            if (tutorial != null || !guide.ShouldShow(Sequence.StaffRecruitment))
                return;

            // The old staff flag covers the three introductions shown in the roster.
            bool showBriefing = guide.ShouldShow(Sequence.Staff);
            var coach = (RectTransform)center.transform.Find("List/Coach");
            var observer = (RectTransform)center.transform.Find("List/Observer");
            string recruitmentTip = Localize("通过发布招聘信息即可在一段时间后获得求职申请。", "Post a job opening and wait for applications.");
            var steps = new List<Step>();
            if (showBriefing)
                steps.Add(new Step(Localize("为了让俱乐部健康成长，专业的职员队伍是必不可少的。", "Your club needs a professional staff to grow.")));
            steps.Add(new Step(Localize("让我来简单说明一下如何招聘教练和分析师吧。", "Let me show you how to recruit coaches and analysts.")));
            if (showBriefing)
                steps.Add(new Step(Localize("教练能够给选手提供各种不同的特训计划和团建活动。随着俱乐部的成长，我们能够招聘的教练也会增多。", "Coaches offer training plans and team activities. As your club grows, you can hire more coaches."), coach));
            steps.Add(new Step(recruitmentTip, RecruitmentTutorialTarget(recruitCoach)));
            if (showBriefing)
                steps.Add(new Step(Localize("分析师能够在世界范围内搜寻潜在的选手，是我们俱乐部未来主力选手的重要来源。", "Analysts scout players around the world to find your future starters."), observer));
            steps.Add(new Step(recruitmentTip, RecruitmentTutorialTarget(recruit)));

            tutorial = LegacyManagerTutorialOverlay.Show(root, font, league, "Manager Staff Tutorial", null, () =>
            {
                tutorial = null;
                guide.Finish(Sequence.Staff);
                guide.Finish(Sequence.StaffRecruitment);
                changed();
            }, steps.ToArray());
        }

        private static RectTransform RecruitmentTutorialTarget(Button button) =>
            (RectTransform)(button.gameObject.activeInHierarchy ? button.transform : button.transform.parent.Find("Recruiting"));

        internal void CancelTutorial()
        {
            if (tutorial != null)
                tutorial.Cancel();
            tutorial = null;
        }

        private void RefreshSlots(Transform panel, Role role, string prefix, string headPath, string lockPath, int count)
        {
            var staff = league.StaffOn(role, day).ToArray();
            int indexInRoster = 0;
            for (int index = 0; index < count; index++)
            {
                var slot = panel.Find(prefix + (index + 1));
                bool unlocked = league.IsStaffSlotUnlocked(role, index, day);
                bool occupied = unlocked && indexInRoster < staff.Length;
                var vacancy = slot.Find("Empty");
                vacancy.gameObject.SetActive(unlocked && !occupied);
                if (unlocked && !occupied)
                    vacancy.GetComponentInChildren<Button>(true).interactable = league.StaffRecruitment.ActiveFor(role) == null;
                slot.Find(lockPath).gameObject.SetActive(!unlocked);
                var head = slot.Find(headPath);
                head.gameObject.SetActive(occupied);
                if (occupied)
                {
                    var person = staff[indexInRoster++].Staff;
                    ShowStaffHead(head, person);
                    BindStaffProfileCard(head, person.Id);
                }
                slot.Find("Recruiting")?.gameObject.SetActive(false);
            }
        }

        private void RefreshRecruiting(Transform panel, Button button, Role role)
        {
            var model = league.StaffRecruitment;
            var active = model.ActiveFor(role);
            var recruiting = panel.Find("Recruiting");
            recruiting.gameObject.SetActive(active != null);
            button.gameObject.SetActive(active == null);
            if (active == null)
                return;
            int remaining = (model.EndsOn(active) - day).Days;
            recruiting.Find("Text").GetComponent<Text>().text = Localize("招聘中", "Recruiting");
            recruiting.Find("Time").GetComponent<Text>().text = Localize($"剩余 {remaining} 天", remaining == 1 ? "1 day left" : $"{remaining} days left");
            recruiting.Find("Bg/Progress").localScale = new Vector3(1f - remaining / (float)model.MethodFor(active).Days, 1, 1);
        }

        private bool recruitmentFromLetter;

        internal void ShowRecruitment(LegacyOpeningLeague state, DateTime date, Role role, int? methodId = null)
        {
            league = state;
            day = date.Date;
            center ??= CreateCenter();
            OpenRecruitment(role, methodId);
        }

        private void OpenRecruitment(Role role, int? methodId = null)
        {
            var model = league.StaffRecruitment;
            if (model.ActiveFor(role) != null)
                return;
            recruitment ??= CreateRecruitment();
            recruitmentFromLetter = methodId.HasValue;
            recruitmentRole = role;
            selectedMethod = null;
            Activate(recruitment);
            string roleName = role == Role.Coach ? Localize("教练", "Coach") : Localize("分析师", "Analyst");
            var view = recruitment.transform.Find("Recruit");
            const LegacyOpeningSettings.EmailType result = LegacyOpeningSettings.EmailType.StaffRecruitResult;
            view.Find("Recruitment Result Notice").GetComponent<Text>().text =
                !league.Settings.IsEmailEnabled(result)
                    ? Localize("招聘结果邮件已关闭，仍会扣费。请先到设置中开启邮件，才能与候选人谈判。",
                        "Recruitment emails are off. You will still be charged. Enable these emails in Settings to negotiate with candidates.")
                    : league.Settings.IsEmailAutoConfirmed(result)
                        ? Localize("招聘结果邮件会自动确认，无法与候选人谈判。请先到设置中关闭自动确认。",
                            "Recruitment emails are confirmed automatically. Turn off auto-confirm in Settings to negotiate with candidates.")
                        : Localize("招聘结果将通过邮件发送。收到邮件后，可与候选人谈判签约。",
                            "You will receive the recruitment results by email. Open the message to negotiate a contract with a candidate.");
            view.Find("Target").GetComponent<Text>().text = roleName;
            view.Find("TargetTitle").GetComponent<Text>().text = roleName;
            postRecruitment.name = role == Role.Coach ? "Post Coach Recruitment" : "Post City Observer Recruitment";
            postRecruitment.interactable = false;
            for (int index = recruitRows.childCount - 1; index >= 0; index--)
            {
                var child = recruitRows.GetChild(index).gameObject;
                child.SetActive(false);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(child);
                else
                    UnityEngine.Object.DestroyImmediate(child);
            }

            var icons = Resources.LoadAll<Sprite>("UI/common2");
            int rowIndex = 0;
            foreach (var method in model.Methods.Where(entry => entry.Role == role))
            {
                string tier = method.DisplayTier;
                bool unlocked = model.IsAvailable(method, day);
                var row = UnityEngine.Object.Instantiate(recruitTemplate, recruitRows, false);
                row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -rowIndex++ * (recruitTemplate.sizeDelta.y + 10));
                var icon = row.Find("Bg/Icon").GetComponent<Image>();
                icon.sprite = icons.First(sprite => sprite.name == method.Icon);
                icon.transform.Find("Name").GetComponent<Text>().text = Localize(league.GameType + roleName + tier + "招聘", $"{league.GameType} · {tier} · {roleName}");
                icon.transform.Find("Desc").GetComponent<Text>().text = method.Description;
                icon.transform.Find("Cost").GetComponent<Text>().text = Money(method.Cost);
                icon.transform.Find("Time").GetComponent<Text>().text = method.Days + Localize(" 天", method.Days == 1 ? " day" : " days");
                row.Find("Locked").gameObject.SetActive(!unlocked);
                row.Find("Text").GetComponent<Text>().text = unlocked ? "" : model.MethodRequirement(method);
                var pick = row.Find("Bg/SelectBtn").GetComponent<Button>();
                pick.name = "Select " + (method.Icon == "icon_city" ? "City" : method.Icon == "icon_region" ? "Regional" : "Global") +
                    (role == Role.Coach ? " Coach Recruitment" : " Observer Recruitment");
                pick.targetGraphic = row.Find("Bg").GetComponent<Image>();
                pick.transition = Selectable.Transition.None;
                SetRecruitmentMark(pick, false);
                pick.targetGraphic.GetComponent<CanvasGroup>().alpha = unlocked ? 1f : 0.5f;
                pick.interactable = unlocked;
                pick.onClick.AddListener(() => SelectMethod(method, pick));
                row.gameObject.SetActive(true);
                if (method.Id == methodId && unlocked) SelectMethod(method, pick);
            }
            recruitRows.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowIndex * (recruitTemplate.sizeDelta.y + 10));
        }

        private static void SetRecruitmentMark(Button button, bool selected)
        {
            // Two children are named Image. The transparent hit area must remain active.
            foreach (Transform child in button.transform)
                if (child.TryGetComponent<Image>(out var mark) && mark.sprite != null)
                    mark.gameObject.SetActive(selected);
        }

        private void SelectMethod(Method method, Button button)
        {
            if (method.Role != recruitmentRole || !league.StaffRecruitment.IsAvailable(method, day))
                return;
            var normal = new Color(0.3254902f, 0.5921569f, 0.85882354f, 0.19607843f);
            foreach (var row in recruitRows.GetComponentsInChildren<Button>())
            {
                SetRecruitmentMark(row, row == button);
                row.targetGraphic.color = normal;
            }
            button.targetGraphic.color = new Color(0.15686275f, 0.49019608f, 0.6039216f, 0.3019608f);
            selectedMethod = method;
            postRecruitment.interactable = true;
        }

        private GameObject CreateRecruitment()
        {
            var panel = LoadPane("staff_city_recruit", "Original Staff Recruitment");
            void Back() => ReturnFromRecruitment();
            Bind(panel.transform, "UICenter/Btn_Close", "Close City Observer Recruitment", Back);
            var view = panel.transform.Find("Recruit");
            Bind(view, "CancelBtn", "Cancel Staff Recruitment", Back);
            postRecruitment = Bind(view, "OKButton", "Post City Observer Recruitment", OpenExpense);
            postRecruitment.GetComponentInChildren<Text>(true).text = Localize("确认", "Confirm");
            var notice = LegacyOpeningScheduleView.Label("Recruitment Result Notice", view, font, "", 18,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), TextAnchor.MiddleLeft);
            notice.rectTransform.sizeDelta = new Vector2(631, 66);
            notice.rectTransform.anchoredPosition = new Vector2(-218, -398);
            notice.resizeTextMinSize = 14;
            notice.color = new Color(1f, .65f, .19f);
            recruitTemplate = (RectTransform)view.Find("Item");
            recruitTemplate.gameObject.SetActive(false);
            recruitRows = view.Find("Scroll View").GetComponent<ScrollRect>().content;
            return panel;
        }

        private void OpenExpense()
        {
            if (selectedMethod == null)
                return;
            if (expense == null)
            {
                expense = Instantiate("UI/Club/health_treatment_expense", root, "Staff Recruitment Expense", font);
                var dialog = expense.transform.Find("Panel");
                Bind(dialog, "btnCancel", "Cancel Staff Recruitment Expense", () => expense.SetActive(false));
                confirmCost = Bind(dialog, "btnConfirm", "Confirm Staff Recruitment Expense", ConfirmRecruitment);
            }
            string title = Localize("招聘" + selectedMethod.RoleName, "Recruit " + selectedMethod.DisplayRole);
            string detail = selectedMethod.DisplayTier + Localize($"招聘 · {selectedMethod.Days} 天",
                selectedMethod.Days == 1 ? " · 1 day" : $" · {selectedMethod.Days} days");
            ShowStaffExpense(expense, confirmCost, title, detail, selectedMethod.Cost,
                league.StaffRecruitment.CanStartMethod(selectedMethod, day));
        }

        private void ShowStaffExpense(GameObject panel, Button confirm, string title, string detail, long cost, bool allowed)
        {
            RefreshPanelCaptions(panel);
            var pane = panel.transform.Find("Panel");
            var row = pane.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
            string fee = Money(-cost);
            var heading = pane.Find("title").GetComponent<Text>();
            heading.text = allowed ? title : !league.CanAffordCash(cost) ? Localize("资金不足", "Insufficient funds") :
                Localize("暂不可用", "Unavailable");
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 14;
            heading.resizeTextMaxSize = Math.Max(14, heading.fontSize);
            var label = row.Find("name").GetComponent<Text>();
            label.supportRichText = false;
            label.text = detail;
            row.Find("cost").GetComponent<Text>().text = fee;
            pane.Find("total/cost").GetComponent<Text>().text = fee;
            pane.Find("current/finance").GetComponent<Text>().text = Money(league.Balance);
            confirm.interactable = allowed;
            LegacyOpeningExpenseDialog.Show(pane);
        }

        private void ConfirmRecruitment()
        {
            if (!expense.activeSelf || !league.StaffRecruitment.TryStartMethod(selectedMethod, day))
                return;
            expense.SetActive(false);
            ReturnFromRecruitment();
            changed();
        }

        private void ReturnFromRecruitment()
        {
            if (recruitmentFromLetter)
            {
                Close();
                return;
            }
            Activate(center);
            ShowCenter();
        }

        private GameObject CreateOffer()
        {
            var panel = LoadPane("staff_contract_offer", "Original Staff Contract");
            var body = panel.transform.Find("Scroll View/Viewport/Content");
            terms = new[]
            {
                body.Find("Item1/item/Dropdown").GetComponent<Dropdown>(),
                body.Find("Item1 (1)/item/Dropdown (1)").GetComponent<Dropdown>(),
                body.Find("Item1 (2)/item/Dropdown (2)").GetComponent<Dropdown>()
            };
            terms[0].name = "Staff Contract Salary";
            terms[1].name = "Staff Contract Duration";
            terms[2].name = "Staff Contract Penalty";
            BindNegotiation(panel.transform);
            offer = Bind(panel.transform, "BtnOffer", "Submit Staff Contract", SubmitOffer);
            Bind(panel.transform, "BtnCancel", "Close Staff Contract", CloseOffer);
            Bind(panel.transform, "ResultPanel/AgreePanel/Button", "Acknowledge Staff Signing", CloseOffer);
            Bind(panel.transform, "ResultPanel/RefusePanel/Button", "Acknowledge Staff Offer Refusal", () =>
            {
                ResetOfferResult();
                if (league.StaffRecruitment.Patience(candidate, day) <= 0)
                {
                    CloseOffer();
                    return;
                }
                ShowNegotiation();
            });
            return panel;
        }

        private void ResetOfferResult()
        {
            var result = contract.transform.Find("ResultPanel");
            for (int index = 0; index < result.childCount; index++)
                result.GetChild(index).gameObject.SetActive(false);
        }

        private void RefreshOffer()
        {
            string block = renewing ? league.StaffRecruitment.RenewalBlock(candidate.Id, day) :
                league.StaffRecruitment.SignBlock(report, candidate.Id, day);
            ShowNegotiationResponse(block);
            offer.interactable = block.Length == 0;
            foreach (var choice in terms)
                choice.interactable = offer.interactable;
        }

        private void SubmitOffer()
        {
            if (!offer.interactable)
                return;
            bool signed = renewing
                ? league.StaffRecruitment.TryRenew(candidate.Id, terms[0].value, terms[1].value, terms[2].value, day)
                : league.StaffRecruitment.TryOffer(report, candidate.Id, terms[0].value, terms[1].value, terms[2].value, day);
            foreach (var choice in terms)
                choice.interactable = false;
            var result = contract.transform.Find(signed ? "ResultPanel/AgreePanel" : "ResultPanel/RefusePanel");
            result.parent.gameObject.SetActive(true);
            result.gameObject.SetActive(true);
            var outcome = result.Find(signed ? "AgreeText" : "RefuseText").GetComponent<Text>();
            outcome.supportRichText = false;
            outcome.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 444);
            outcome.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 86);
            LegacyOpeningExpenseDialog.FitLine(outcome, 13, 24);
            outcome.text = signed
                ? candidate.Name + Localize("接受了合同报价。", " accepted the offer.") : candidate.Name + Localize("拒绝了合同报价。", " declined the offer.");
            ShowNegotiationResponse("", signed);
            offer.interactable = false;
            changed();
        }

        internal static void ShowStaffHead(Transform head, Staff staff)
        {
            if (head == null)
                return;
            var name = head.Find("Name") ?? head.Find("name");
            if (name != null)
            {
                var caption = name.GetComponent<Text>();
                caption.supportRichText = false;
                LegacyTitleGameSettings.FitCaption(caption);
                caption.text = staff.Name;
            }
            var portrait = (head.Find("Head") ?? head.Find("head") ?? head).GetComponent<Image>();
            if (portrait != null)
                portrait.sprite = LegacyRosterPortraits.ResolveStaff(staff.Portrait);
            var flag = head.Find("nation")?.GetComponent<Image>();
            if (flag != null)
                LegacyRosterPortraits.ShowNationFlag(flag, staff.Nation);
            var stars = head.Find("overall") ?? head.Find("Overall");
            if (stars != null)
                LegacyOpeningScoutSearchView.Stars(stars, staff.Abilities.DefaultIfEmpty(0).Average());
        }

        private static string Money(long amount) => LegacyTitleGameSettings.FormatMoney(amount);
    }
}
