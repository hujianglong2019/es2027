using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // UITransfers and the scouting desk share UIObserverTaskPanel's Seek and Investigate pages.
    internal sealed class LegacyOpeningScoutSearchView
    {
        private readonly RectTransform overlay, panel;
        private Action closeSide;
        private bool profileEdited;
        internal Action PlayerEdited { private get; set; }
        private readonly CanvasGroup sourceControls, pickerControls;
        private readonly bool replaceList, fromStaff;
        private readonly LegacyOpeningLeague league;
        private readonly DateTime date;
        private readonly Font font;
        private readonly Action<int> changed;
        private LegacyOpeningStaff.Appointment[] analysts;
        private Transform[] cards = Array.Empty<Transform>();
        private readonly Button confirm;
        private readonly Text details, feedback;
        private int selected;
        private readonly LegacyOpeningRecruitment.Candidate prospect;
        private readonly LegacyOpeningLeague.LeagueMember rival;
        private bool Searching => prospect == null && rival == null;
        private string TargetName => rival != null ? rival.Draft.PlayerIdentity.Nickname : prospect.Player.PlayerIdentity.Nickname;
        private int? investigating;
        private LegacyOpeningScouting.Seek running;

        internal LegacyOpeningScoutSearchView(RectTransform parent, CanvasGroup sourceControls, Font font, LegacyOpeningLeague league,
            DateTime date, int preferred, Action<int> changed, LegacyOpeningRecruitment.Candidate prospect = null,
            LegacyOpeningLeague.LeagueMember rival = null, bool replaceList = false, bool fromStaff = false)
        {
            this.league = league;
            this.date = date;
            this.font = font;
            this.changed = changed;
            this.prospect = prospect;
            this.rival = rival;
            this.fromStaff = fromStaff;
            this.sourceControls = sourceControls;
            this.replaceList = replaceList;
            overlay = (RectTransform)new GameObject("Scout Search", typeof(RectTransform), typeof(Image)).transform;
            overlay.SetParent(parent, false);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().color = new Color(0, 0, 0, .35f);
            panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/observer_search",
                overlay, "UIObserverTaskPanel", font).transform;
            pickerControls = panel.gameObject.AddComponent<CanvasGroup>();
            var size = parent.rect.size;
            if (replaceList)
            {
                // The original investigation takes the transfer window's place on the club canvas.
                var list = (RectTransform)sourceControls.transform;
                panel.localScale = list.localScale;
                panel.anchoredPosition = list.anchoredPosition;
                overlay.GetComponent<Image>().color = Color.clear;
            }
            else if (size.x > 0 && size.y > 0)
                panel.localScale = Vector3.one * Mathf.Min(1, size.x / 1110, size.y / 890);
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
                Fit(label);
            var title = panel.Find("UICenter/Title/Text").GetComponent<Text>();
            title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 228f);
            title.text = rival != null ?
                Localize("考察其他俱乐部选手", "Investigate rival player") : Searching
                ? Localize("搜寻自由选手", "Scout free agents") : Localize("考察自由选手", "Investigate free agent");
            ((RectTransform)title.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Max(241f, Mathf.Min(228f, Mathf.Ceil(title.preferredWidth)) + 74));
            LegacyOpeningCareerMenu.Bind(panel.Find("UICenter"), "Btn_Close", "Close Scout Search", BackToSource);
            panel.Find("Seek").gameObject.SetActive(Searching);
            panel.Find("Investigate").gameObject.SetActive(!Searching);
            var page = panel.Find(Searching ? "Seek" : "Investigate");
            page.Find(Searching ? "Text (3)" : "Text (2)").GetComponent<Text>().text = Localize("选择分析师", "Choose an analyst");
            if (!Searching)
                BindTarget(page);
            LegacyOpeningCareerMenu.Bind(page, "CancelBtn", "Back From Scout Search", BackToSource)
                .GetComponentInChildren<Text>().text = Localize("返回", "Back");
            confirm = LegacyOpeningCareerMenu.Bind(page, "OKButton", "Confirm Scout Search", Submit);
            feedback = Caption(page, "Search Feedback", -245, -394, 525, 64);
            feedback.horizontalOverflow = HorizontalWrapMode.Wrap;
            details = Searching ? Caption(page, "Search Details", 0, -278, 960, 134)
                : Caption(page, "Search Details", 162, 242, 650, 140);

            RefreshAnalysts(preferred);
            if (replaceList)
                LegacyOpeningTransferWindow.Cover((RectTransform)sourceControls.transform, true);
            else
            {
                sourceControls.interactable = false;
                LegacyOpeningModalBackdrop.Show(panel, .9f);
            }
        }

        internal static void ObserverDetails(Transform icon, LegacyOpeningStaff staff, DateTime date)
        {
            icon.GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(staff.Portrait);
            LegacyRosterPortraits.ShowNationFlag(icon.Find("Nation").GetComponent<Image>(), staff.Nation);
            int age = date.Year - staff.BirthDate.Year;
            icon.Find("Age").GetComponent<Text>().text = Localize($"{age} 岁", $"Age {age}");
            icon.Find("observer/observer").GetComponent<Text>().text = Localize("分析师", "Analyst");
            Stars(icon.Find("Overall"), staff.Abilities.Average());
        }

        private void RefreshAnalysts(int preferred)
        {
            var page = panel.Find(Searching ? "Seek" : "Investigate");
            if (!Searching)
            {
                investigating = rival != null ? league.Scouting.ActiveInvestigator(rival.Id, date) :
                    league.Scouting.Investigator(prospect, date);
                if (analysts == null)
                    preferred = investigating ?? preferred;
            }
            foreach (var previous in cards)
            {
                previous.gameObject.SetActive(false);
                Object.Destroy(previous.gameObject);
            }
            analysts = league.ObserversOn(date).ToArray();
            cards = new Transform[analysts.Length];
            var template = page.Find("Item/Observer");
            for (int i = 0; i < analysts.Length; i++)
            {
                int index = i;
                var staff = analysts[i].Staff;
                var card = (RectTransform)Object.Instantiate(template, page, false);
                cards[i] = card;
                card.name = "Search Analyst " + i;
                card.anchoredPosition = Searching ? new Vector2((i % 3 - 1) * 336, 215 - 248 * (i / 3))
                    : new Vector2(-7 + (i % 3 - 1) * 325, 24 - 220 * (i / 3));
                var icon = card.Find("Icon");
                ObserverDetails(icon, staff, date);
                icon.Find("Name").GetComponent<Text>().text = staff.Name;
                // The original busy and selected overlays sit over the card's Select button.
                foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                // UIObserverTaskPanel binds Select and ShowStaffDetail only on a manual card click.
                LegacyOpeningCareerMenu.Bind(card, "Select", "Select Search Analyst " + i, () => InspectAnalyst(index));
                if (!Searching)
                {
                    int active = league.Scouting.ActiveCountFor(date, staff.Id);
                    bool full = active >= LegacyOpeningScouting.Capacity;
                    card.Find("Busy").gameObject.SetActive(investigating == staff.Id || full);
                    card.Find("Busy/Text").GetComponent<Text>().text = investigating == staff.Id
                        ? Localize("考察中", "Investigating") : Localize("名额已满", "Full");
                    Caption(card, "Investigation Capacity", 0, -96, 318, 38).text =
                        Localize("进行中 ", "Active ") + active + "/" + LegacyOpeningScouting.Capacity;
                    continue;
                }
                var task = league.Scouting.CurrentSeek(staff.Id);
                card.Find("Busy").gameObject.SetActive(task != null);
                card.Find("Busy/Text").GetComponent<Text>().text = Localize("搜寻中", "Searching");
                var note = Caption(card, "Search Availability", 0, -119, 318, 70);
                note.text = task != null ? Due(task.Start) : league.Scouting.CanSeek(staff.Id, date)
                    ? Localize("可安排搜寻", "Available") : Localize("暂不可用", "Unavailable");
            }
            int initial = Array.FindIndex(analysts, a => a.Staff.Id == preferred);
            if (initial < 0)
                initial = Array.FindIndex(analysts, a => Searching ? league.Scouting.CanSeek(a.Staff.Id, date)
                    : league.Scouting.ActiveCountFor(date, a.Staff.Id) < LegacyOpeningScouting.Capacity);
            Select(Math.Max(0, initial));
        }

        private void BindTarget(Transform page)
        {
            page.Find("Text (3)").GetComponent<Text>().text = Localize("考察对象 · 点击选手查看资料", "Investigation target · Click the player to view profile");
            var target = page.Find("TargetPlayer");
            var report = rival != null ? league.Scouting.GetSpectatorReport(rival.Id, date) : league.Scouting.ProspectReport(prospect, date);
            RefreshTarget(target, report);
            foreach (var graphic in target.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            LegacyOpeningCareerMenu.Bind(target, "Button", "View Investigation Target", () =>
            {
                if (panel.gameObject.activeInHierarchy && pickerControls.interactable)
                    OpenTarget(prospect, rival);
            });
        }

        private void RefreshTarget(Transform target, LegacyOpeningScouting.Report report)
        {
            var draft = rival != null ? league.ContractMarket.PlayerAfterAgingOn(rival, date).Draft : prospect.Player;
            TargetDetails(target, league, date, draft, report);
            target.Find("Name").GetComponent<Text>().text = draft.PlayerIdentity.Nickname;
        }

        internal static void TargetDetails(Transform target, LegacyOpeningLeague league, DateTime date,
            LegacyStarterRoster.Starter draft, LegacyOpeningScouting.Report report)
        {
            var identity = draft.PlayerIdentity;
            target.Find("Head").GetComponent<LegacyRosterFaceView>().Show(identity.Figure, identity.CustomFigure ?? "");
            int age = date.Year - identity.BirthDate.Year;
            target.Find("Age").GetComponent<Text>().text = Localize($"{age} 岁", $"Age {age}");
            LegacyRosterPortraits.ShowNationFlag(target.Find("Nation").GetComponent<Image>(), identity.Nation);
            var role = target.Find("Position/Position/Position1");
            role.GetComponent<Button>().enabled = false;
            role.Find("Text").GetComponent<Text>().text = LegacyOpeningFreeMarketView.InvestigationRole(league, draft.Positions[0]);
            var stars = target.Find("Overall");
            stars.gameObject.SetActive(report.FullKnowledge);
            if (report.FullKnowledge)
                Stars(stars, draft.GetOverallRating(league.RatingMagnification));
        }

        private RectTransform OpenSide(string title)
        {
            closeSide?.Invoke();
            // UIObserverTaskPanel stays open on the left when UITeamMember is requested.
            // Some callers are nested under a scaled contract form, not the root canvas.
            var canvas = (RectTransform)overlay.GetComponentInParent<Canvas>().rootCanvas.transform;
            var position = panel.anchoredPosition;
            var scale = panel.localScale;
            float fit = Mathf.Min(1, canvas.rect.width / 1920, canvas.rect.height / 1080);
            panel.localScale = Vector3.one * (fit * canvas.lossyScale.x / overlay.lossyScale.x);
            panel.position = canvas.TransformPoint(canvas.rect.center + new Vector2(-76, -8) * fit);
            var profile = (RectTransform)new GameObject(title, typeof(RectTransform)).transform;
            profile.SetParent(panel, false);
            profile.sizeDelta = new Vector2(1920, 1080);
            profile.anchoredPosition = new Vector2(76, 8);
            if (fromStaff)
                sourceControls.gameObject.SetActive(false);
            closeSide = () =>
            {
                if (profile == null || !profile.gameObject.activeSelf) return;
                closeSide = null;
                profile.gameObject.SetActive(false);
                Object.Destroy(profile.gameObject);
                if (fromStaff)
                    sourceControls.gameObject.SetActive(true);
                panel.localScale = scale;
                panel.anchoredPosition = position;
            };
            return profile;
        }

        private void InspectAnalyst(int index)
        {
            if (!pickerControls.interactable || !panel.gameObject.activeInHierarchy || index >= analysts.Length)
                return;
            int id = analysts[index].Staff.Id;
            if (league.ObserverOn(id, date) == null)
            {
                RefreshAnalysts(id);
                return;
            }
            Select(index);
            var host = OpenSide("Scout Analyst Profile");
            var back = closeSide;
            var staff = new LegacyOpeningStaffCenterView(host, font, () =>
            {
                profileEdited = true;
                overlay.GetComponentInParent<LegacyOpeningHomeView>()?.SavePlayerIdentity();
                RefreshAnalysts(id);
            }, null)
            {
                EmbeddedProfile = true,
                OnDismissed = back,
                InvestigationRequested = (_, target) => OpenTarget(league.Scouting.Prospect(target),
                    league.Scouting.TaskRival(target, date))
            };
            closeSide = () => { staff.Close(); back(); };
            // Reuse this search instead of opening the same picker recursively from its task tab.
            if (Searching)
                staff.SearchRequested = () => { closeSide?.Invoke(); confirm.Select(); };
            staff.OpenProfile(league, date, id);
        }

        private void OpenTarget(LegacyOpeningRecruitment.Candidate prospect, LegacyOpeningLeague.LeagueMember rival)
        {
            if (prospect == null && rival == null) return;
            var report = rival != null ? league.Scouting.GetSpectatorReport(rival.Id, date) : league.Scouting.ProspectReport(prospect, date);
            var profile = OpenSide("Scout Target Profile");
            var back = closeSide;
            void Back() => back();

            Transform side;
            if (rival != null)
            {
                var team = league.GetMatchTeam(rival.TeamId);
                var offer = league.ContractMarket.FindOffer(team.Id, rival.Id, date);
                side = LegacyOpeningContractMarketView.RivalProfile(profile, font, league, date, team, rival, report,
                    offer, team.Name, false, Back, out _, Vector2.zero);
            }
            else
            {
                string role = LegacyOpeningFreeMarketView.InvestigationRole(league, prospect.Player.Positions[0]);
                side = LegacyOpeningFreeMarketView.AgentProfile(profile, profile, font, league, date, prospect, role, Back, out _);
            }
            side.name = "Investigation Player Side";
            LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Return To Analyst Selection", Back);
            if (rival != null ? !league.EditableRoster(rival.TeamId, null).Any(m => m.Id == rival.Id)
                : !league.Recruitment.Market(date).Contains(prospect))
                return;
            LegacyOpeningFreeMarketView.BindProfileEditor(side, panel, "Edit Investigation Target", editor =>
            {
                if (rival != null) editor.ShowCurrentTeam(league, rival.Id, rival.TeamId);
                else editor.ShowProspect(league, prospect, date);
            }, () =>
            {
                profileEdited = true;
                overlay.GetComponentInParent<LegacyOpeningHomeView>()?.SavePlayerIdentity();
                Back();
                if (!Searching && this.prospect == prospect && this.rival == rival)
                    RefreshTarget(panel.Find("Investigate/TargetPlayer"), report);
                Select(selected);
                OpenTarget(prospect, rival);
            });
        }

        internal static void Stars(Transform strip, float rating)
        {
            foreach (string path in new[] { "bg/bgStar", "starMask/star" })
            {
                var star = (RectTransform)strip.Find(path);
                for (int i = star.parent.childCount; i < 5; i++)
                    Object.Instantiate(star, star.parent, false).anchoredPosition += Vector2.right * (i * star.sizeDelta.x);
            }
            var mask = (RectTransform)strip.Find("starMask");
            float width = 5 * ((RectTransform)mask.Find("star")).sizeDelta.x;
            mask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width * Mathf.Clamp01(rating / 100));
        }

        private static void Fit(Text label)
        {
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = label.fontSize;
        }

        private Text Caption(Transform parent, string name, int x, int y, int width, int height)
        {
            var label = Object.Instantiate(panel.Find("Seek/Text (3)").GetComponent<Text>(), parent, false);
            label.name = name;
            label.alignment = TextAnchor.MiddleCenter;
            label.rectTransform.anchoredPosition = new Vector2(x, y);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            return label;
        }

        private string Due(DateTime start)
        {
            string day = FormatDate(start.AddDays(league.Scouting.SeekDays));
            return Localize($"预计完成 {day}", $"Due {day}");
        }

        private void Select(int index)
        {
            selected = index;
            var action = confirm.GetComponentInChildren<Text>();
            if (analysts.Length == 0)
            {
                confirm.interactable = false;
                action.text = Searching ? Localize("开始搜寻", "Start search") : Localize("安排考察", "Investigate");
                details.text = Localize("请先聘用分析师。", "Hire an analyst first.");
                feedback.text = "";
                return;
            }
            for (int i = 0; i < cards.Length; i++)
                cards[i].Find("SelectBtn").gameObject.SetActive(i == index);
            var staff = analysts[index].Staff;
            var scouting = league.Scouting;
            if (!Searching)
            {
                var report = rival != null ? scouting.GetSpectatorReport(rival.Id, date) : scouting.ProspectReport(prospect, date);
                var due = date.AddDays(report.Remaining > 0 ? report.Remaining : scouting.Duration);
                bool full = scouting.ActiveCountFor(date, staff.Id) >= LegacyOpeningScouting.Capacity;
                action.text = investigating.HasValue ? Localize("取消考察", "Cancel investigation") : Localize("安排考察", "Investigate");
                // UITransferObserverInvestigatePlayer checks the selected analyst's capacity on click.
                confirm.interactable = investigating.HasValue ? investigating == staff.Id : !report.FullKnowledge;
                details.text = TargetName + " · " + staff.Name +
                    Localize(" · 无考察费", " · No investigation fee") + "\n" +
                    Localize($"了解加成上限 · 能力 {staff.Abilities[0] / 100f:P0} · 潜力 {staff.Abilities[1] / 100f:P0}",
                        $"Maximum gain · Ability {staff.Abilities[0] / 100f:P0} · Potential {staff.Abilities[1] / 100f:P0}") +
                    "\n" + Localize("预计完成 ", "Due ") + FormatDate(due) +
                    (prospect == null ? "" : Localize(" · 签约截止 ", " · Sign by ") + FormatDate(prospect.Expires.AddDays(-1)));
                feedback.text = investigating.HasValue && investigating != staff.Id ? Localize("请选中正在考察的分析师。", "Select the assigned analyst.") :
                    report.FullKnowledge ? Localize("已完全了解。", "Fully scouted.") :
                    !investigating.HasValue && full ? FullInvestigationMessage() :
                    prospect != null && due >= prospect.Expires ? Localize("考察完成时选手已离市，无法获得报告。", "The player will leave the market before the report is available.") :
                    !league.StaffRecruitment.StaysEmployed(staff.Id, date, due, beforeDismissal: true, beforeRetirement: true)
                        ? Localize("分析师预计提前离职，考察将中止。", "The analyst is due to leave before reporting.") :
                    rival != null ? RivalNotice(due) :
                    Localize("签约或离市后考察结束。", "Scouting ends when the player signs or leaves the market.");
                return;
            }
            running = scouting.CurrentSeek(staff.Id);
            action.text = running == null ? Localize("开始搜寻", "Start search") : Localize("停止搜寻", "Stop search");
            confirm.interactable = running != null || scouting.CanSeek(staff.Id, date);
            float current = staff.Abilities[0] / 200f, potential = staff.Abilities[1] / 200f;
            string areas = string.Join(" · ", staff.ScoutingAreas.Select(a => a.DisplayName).Distinct());
            details.text = staff.Name + "\n" + Localize($"了解加成 · 当前能力 {current:P0} · 潜力 {potential:P0}",
                $"Scouting bonus · Current {current:P0} · Potential {potential:P0}") + "\n" + areas;
            int days = scouting.SeekDays;
            var start = running?.Start ?? date;
            if (confirm.interactable && !league.StaffRecruitment.StaysEmployed(staff.Id, start, start.AddDays(days),
                beforeDismissal: true, beforeRetirement: true))
                details.text += "\n" + Localize("按现有安排，分析师无法任职到完成日，搜寻将中止。",
                    "The analyst is due to leave before reporting. The search will end without results.");
            feedback.text = !confirm.interactable ? Localize("该分析师目前无法搜寻。", "This analyst cannot search now.") :
                running != null ? Localize("已有搜寻任务", "Search in progress") + " · " + Due(running.Start) :
                Localize($"搜寻用时 {days} 天 · 无搜寻费", (days == 1 ? "1 day" : $"{days} days") + " · No search fee") +
                    " · " + Due(date);
        }

        private string RivalNotice(DateTime due)
        {
            if (league.IsAiPendingRetirement(rival.Id, date))
                return Localize("选手已申请退役。退役时考察中止，名额释放。",
                    "Retirement pending. Scouting stops and the slot opens when the player retires.");
            var market = league.ContractMarket;
            if (market.WindowCloses(date) is { } closing && market.FindOffer(rival.TeamId, rival.Id, date) is { } offer)
                return due > closing
                    ? Localize($"窗口于 {FormatDate(closing)} 截止，报告将在关窗后完成。",
                        $"The window closes on {FormatDate(closing)}, before the report is due.")
                    : offer.Direct ? Localize("未挂牌也可直接洽谈。报价可能变化，转入本队后考察结束。",
                        "You can approach this unlisted player. The fee may change. Signing ends scouting.")
                    : Localize("其他俱乐部仍可买入，报价也可能变化。转入本队后考察结束。",
                        "Other clubs can still buy the player and the price may change. Signing ends scouting.");
            return Localize("转入本队后考察结束。", "The investigation ends when the player joins your team.");
        }

        private string FullInvestigationMessage()
        {
            const int limit = LegacyOpeningScouting.Capacity;
            bool otherAvailable = league.ObserversOn(date).Any(a => league.Scouting.ActiveCountFor(date, a.Staff.Id) < limit);
            return otherAvailable
                ? Localize($"该分析师已有 {limit} 项考察，请改选其他分析师。",
                    $"This analyst has {limit} active investigations. Choose another analyst.")
                : Localize($"每位分析师的 {limit} 个考察名额都已满。请等待考察完成或取消一项。",
                    $"All analysts have {limit} active investigations. Wait for one to finish or cancel a task.");
        }

        private void ShowFullInvestigation()
        {
            var dialog = TaskDialog(overlay, pickerControls, panel.localScale, font, "Investigation Capacity Notice");
            var box = dialog.transform.Find("Animation");
            box.Find("title").gameObject.SetActive(false);
            box.Find("Image (1)").gameObject.SetActive(false);
            box.Find("content").GetComponent<Text>().text = FullInvestigationMessage();
            box.Find("btn/btnCancel").gameObject.SetActive(false);
            var ok = LegacyOpeningCareerMenu.Bind(box, "btn/btnConfirm", "Dismiss Investigation Capacity Notice", () =>
                DismissDialog(dialog, pickerControls));
            ((RectTransform)ok.transform).anchoredPosition = Vector2.zero;
            ok.GetComponentInChildren<Text>().text = Localize("确定", "OK");
        }

        private void Submit()
        {
            if (!confirm.IsInteractable() || !overlay.gameObject.activeInHierarchy)
                return;
            var staff = analysts[selected].Staff;
            var task = running;
            if (!Searching && !investigating.HasValue && league.ObserverOn(staff.Id, date) != null &&
                league.Scouting.ActiveCountFor(date, staff.Id) >= LegacyOpeningScouting.Capacity)
            {
                ShowFullInvestigation();
                return;
            }
            void Apply()
            {
                if (overlay == null || !overlay.gameObject.activeInHierarchy)
                    return;
                var model = league.Scouting;
                bool ApplyTask()
                {
                    if (rival != null)
                    {
                        if (model.ActiveInvestigator(rival.Id, date) != investigating)
                            return false;
                        return investigating.HasValue
                            ? investigating == staff.Id && model.Cancel(rival.Id, date)
                            : model.InvestigateRival(rival.Id, date, staff.Id);
                    }
                    if (Searching)
                        return model.CurrentSeek(staff.Id) == task &&
                            (task == null ? model.TrySeek(staff.Id, date) : model.StopSeek(staff.Id, date));
                    if (model.Investigator(prospect, date) != investigating)
                        return false;
                    return investigating.HasValue
                        ? investigating == staff.Id && model.Cancel(league.RecruitedMemberId(prospect.Sequence), date)
                        : model.Investigate(prospect, date, staff.Id);
                }
                if (league.ObserverOn(staff.Id, date) == null || !ApplyTask())
                {
                    Select(selected);
                    feedback.text = Localize("任务已变化，请返回并重新选择分析师。", "Assignment changed. Go back and choose an analyst again.");
                    confirm.interactable = false;
                    return;
                }
                Close();
                changed(staff.Id);
            }
            if (task == null && !investigating.HasValue)
            {
                Apply();
                return;
            }
            ConfirmStop(overlay, pickerControls, panel.localScale, font, Searching, Searching ? staff.Name : TargetName, Apply);
        }

        // UIStaffDetail and the scouting desk use the same three investigation slots.
        internal static Transform[] InvestigationSlots(RectTransform host, Font font)
        {
            var slots = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/investigation_slots",
                host, "Investigation Slots", font).transform;
            slots.anchorMin = slots.anchorMax = slots.pivot = new Vector2(.5f, .5f);
            slots.anchoredPosition = Vector2.zero;
            var size = host.rect.size;
            float scale = size.x > 0 && size.y > 0
                ? Mathf.Min(1, size.x / slots.rect.width, size.y / slots.rect.height) : 1;
            slots.localScale = new Vector3(scale, scale, 1);
            slots.gameObject.SetActive(true);
            foreach (var graphic in slots.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            return Enumerable.Range(1, LegacyOpeningScouting.Capacity)
                .Select(i => slots.Find("Item" + i + "/Task")).ToArray();
        }

        internal static void EmptyInvestigation(Transform row)
        {
            row.gameObject.SetActive(false);
            var empty = row.parent.Find("Empty").GetComponent<Text>();
            empty.text = Localize("空闲", "Idle");
            empty.gameObject.SetActive(true);
        }

        internal static Text ShowInvestigation(Transform row, string player, string nation, int remaining,
            int duration, string dueDate = null, string report = null)
        {
            row.parent.Find("Empty").gameObject.SetActive(false);
            row.gameObject.SetActive(true);
            var flag = row.Find("Nation").GetComponent<Image>();
            flag.gameObject.SetActive(!string.IsNullOrEmpty(nation));
            if (flag.gameObject.activeSelf)
                LegacyRosterPortraits.ShowNationFlag(flag, nation);
            var name = row.Find("Name").GetComponent<Text>();
            name.supportRichText = false;
            name.alignment = TextAnchor.MiddleLeft;
            LegacyOpeningExpenseDialog.FitLine(name, 11, 17);
            name.text = player;
            var left = row.Find("Left").GetComponent<Text>();
            left.supportRichText = false;
            left.alignment = TextAnchor.MiddleRight;
            LegacyOpeningExpenseDialog.FitLine(left, 11, 17);
            left.text = remaining > 0
                ? Localize($"剩余 {remaining} 天", LegacyOpeningScoutingView.Days(remaining) + " left") + dueDate
                : report;
            row.Find("ProgressBg").gameObject.SetActive(remaining > 0);
            TaskProgress(row, 1f - (float)remaining / duration);
            return name;
        }

        internal static void TaskProgress(Transform task, float percent)
        {
            var track = task.Find("ProgressBg");
            var bar = (RectTransform)track.Find("Progress");
            // The original task prefab previews 55% via local scale. Runtime width is driven by anchors.
            bar.localScale = Vector3.one;
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(Mathf.Clamp01(percent), 1);
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            bar.GetComponent<Image>().raycastTarget = false;
        }
        private static GameObject TaskDialog(RectTransform parent, CanvasGroup controls, Vector3 scale, Font font, string name)
        {
            var dialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog", parent, name, font);
            controls.interactable = false;
            var shade = dialog.GetComponent<Image>();
            shade.enabled = shade.raycastTarget = true;
            shade.color = new Color(0, 0, 0, .6f);
            var box = (RectTransform)dialog.transform.Find("Animation");
            box.localScale = scale;
            foreach (var label in box.GetComponentsInChildren<Text>(true))
                Fit(label);
            return dialog;
        }

        private static void DismissDialog(GameObject dialog, CanvasGroup controls)
        {
            if (dialog == null || !dialog.activeInHierarchy)
                return;
            controls.interactable = true;
            dialog.SetActive(false);
            Object.Destroy(dialog);
        }

        internal static GameObject ConfirmStop(RectTransform parent, CanvasGroup controls, Vector3 scale, Font font,
            bool searching, string target, Action apply, string analyst = null)
        {
            var dialog = TaskDialog(parent, controls, scale, font, "Stop Search Confirmation");
            var box = dialog.transform.Find("Animation");
            string stop = searching ? Localize("停止搜寻", "Stop search") : Localize("取消考察", "Cancel investigation");
            box.Find("title").GetComponent<Text>().text = string.IsNullOrEmpty(analyst) ? stop : stop + " · " + analyst;
            box.Find("content").GetComponent<Text>().text = !searching
                ? Localize($"取消对 {target} 的考察？本次进度将丢失。",
                    $"Cancel the investigation of {target}? Progress on this assignment will be lost.")
                : Localize($"停止 {target} 的搜寻？本次进度将丢失。",
                $"Stop the search by {target}? All progress on this search will be lost.");
            LegacyOpeningCareerMenu.Bind(box, "btn/btnCancel", "Keep Scout Search", () => DismissDialog(dialog, controls))
                .GetComponentInChildren<Text>().text = searching ? Localize("继续搜寻", "Keep searching") : Localize("继续考察", "Keep investigating");
            LegacyOpeningCareerMenu.Bind(box, "btn/btnConfirm", "Stop Scout Search", () =>
            {
                if (dialog == null || !dialog.activeInHierarchy)
                    return;
                DismissDialog(dialog, controls);
                apply();
            })
                .GetComponentInChildren<Text>().text = stop;
            return dialog;
        }

        private void BackToSource()
        {
            if (overlay == null || !overlay.gameObject.activeSelf) return;
            Close();
            if (!profileEdited) return;
            // A profile edit needs a refresh but must not report an assignment or cancellation.
            if (PlayerEdited != null) PlayerEdited();
            else changed(analysts.Length > 0 ? analysts[selected].Staff.Id : 0);
        }

        internal void Close()
        {
            if (overlay == null || !overlay.gameObject.activeSelf)
                return;
            closeSide?.Invoke();
            if (replaceList)
                LegacyOpeningTransferWindow.Cover((RectTransform)sourceControls.transform, false);
            else
                sourceControls.interactable = true;
            overlay.gameObject.SetActive(false);
            Object.Destroy(overlay.gameObject);
        }
    }
}
