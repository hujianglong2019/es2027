using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Campaign = ESportsClub.Club.LegacyOpeningStaffRecruitment.Campaign;
using Staff = ESportsClub.Club.LegacyOpeningStaff;
using static ESportsClub.Club.LegacyOpeningCareerMenu;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningStaffCenterView
    {
        private readonly RectTransform root;
        private readonly Font font;
        private readonly Action changed, scout;
        private GameObject center, recruitment, expense, contract;
        private LegacyOpeningLeague league;
        private DateTime day;
        private Campaign report;
        private Staff candidate;
        private Button recruit, postRecruitment, confirmCost, offer;
        private Image cityIcon;
        private Dropdown[] terms;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningStaffCenterView(Transform parent, Font font, Action changed, Action scout)
        {
            this.font = font;
            this.changed = changed;
            this.scout = scout;
            root = new GameObject("Staff Center Layer", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = new Color(0.02f, 0.035f, 0.06f, 0.92f);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            day = date.Date;
            center ??= CreateCenter();
            Activate(center);
            ShowCenter();
        }

        internal void OpenOffer(LegacyOpeningLeague state, DateTime date, Campaign from, int id)
        {
            league = state;
            day = date.Date;
            report = from;
            candidate = league.StaffRecruitment.Candidate(id);
            contract ??= CreateOffer();
            Activate(contract);
            var tr = contract.transform;
            ShowStaffHead(tr.Find("Player/head"), candidate);
            tr.Find("Player/contract/value").GetComponent<Text>().text = "身价 " + Money(candidate.Value);
            tr.Find("Player/contract").GetComponentsInChildren<Text>(true)
                .Where(label => label.name is "salary" or "salaryUnitl").ToList().ForEach(label => label.text = "");
            ResetOfferResult();
            for (int clause = 0; clause < terms.Length; clause++)
            {
                int index = clause;
                terms[clause].ClearOptions();
                terms[clause].AddOptions(Enumerable.Range(0, league.StaffRecruitment.Options(clause).Length).Select(option =>
                {
                    long value = league.StaffRecruitment.Amount(candidate, index, option);
                    return index == 1 ? value + " 赛季" : Money(value);
                }).ToList());
                terms[clause].SetValueWithoutNotify(0);
            }
            RefreshOffer();
        }

        internal void Close()
        {
            root.gameObject.SetActive(false);
            if (expense != null)
                expense.SetActive(false);
        }

        private void Activate(GameObject panel)
        {
            if (center != null)
                center.SetActive(center == panel);
            if (recruitment != null)
                recruitment.SetActive(recruitment == panel);
            if (contract != null)
                contract.SetActive(contract == panel);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            panel.SetActive(true);
            Canvas.ForceUpdateCanvases();
            var view = (RectTransform)panel.transform;
            float scale = Mathf.Clamp(Mathf.Min(root.rect.width / 1120, root.rect.height / 895), 0.1f, 1f);
            view.localScale = new Vector3(scale, scale, 1);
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
            Bind(panel.transform, "UICenter/Btn_Close", "Close Staff Center", Close);
            recruit = Bind(panel.transform, "List/Observer/RecruitBtn", "Open City Observer Recruitment", OpenRecruitment);
            recruit.GetComponentInChildren<Text>(true).text = "招聘分析师";
            var search = Bind(panel.transform, "List/Observer/SeekBtn", "Open Staff Scouting", () => { Close(); scout(); });
            search.GetComponentInChildren<Text>(true).text = "考察";
            var coach = panel.transform.Find("List/Coach");
            coach.Find("RecruitBtn").gameObject.SetActive(false);
            coach.Find("Recruiting").gameObject.SetActive(false);
            coach.Find("Coach1/Empty").gameObject.SetActive(false);
            coach.Find("Coach1/Lock").gameObject.SetActive(false);
            coach.Find("Coach1/Recruiting").gameObject.SetActive(false);
            coach.Find("Coach1/Coach").gameObject.SetActive(true);
            coach.Find("Coach2/Empty").gameObject.SetActive(false);
            coach.Find("Coach2/Coach").gameObject.SetActive(false);
            coach.Find("Coach2/Recruiting").gameObject.SetActive(false);
            coach.Find("Coach2/Lock").gameObject.SetActive(true);
            coach.Find("Coach2/Lock/Text").GetComponent<Text>().text = "获得一个城市级杯赛冠军";
            panel.transform.Find("List/Secretary/Text").GetComponent<Text>().text = "秘书";
            coach.Find("Text").GetComponent<Text>().text = "教练";
            panel.transform.Find("List/Observer/Text").GetComponent<Text>().text = "分析师";
            return panel;
        }

        private void ShowCenter()
        {
            var list = center.transform.Find("List");
            var secretary = list.Find("Secretary/Bg/Head");
            secretary.Find("name").GetComponent<Text>().text = league.Secretary.Name == LegacyOpeningLeague.DefaultSecretaryName
                ? "幻月" : league.Secretary.Name;
            secretary.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(league.Secretary.Portrait);
            ShowStaffHead(list.Find("Coach/Coach1/Coach"), league.Coach.Value.Staff);
            var observerPanel = list.Find("Observer");
            var observers = league.ObserversOn(day).ToArray();
            int available = league.StaffObserverCapacity(day);
            for (int index = 0; index < 5; index++)
            {
                var slot = observerPanel.Find("O" + (index + 1));
                bool occupied = index < observers.Length;
                bool locked = index >= available;
                slot.Find("Empty").gameObject.SetActive(!occupied && !locked);
                slot.Find("Locked").gameObject.SetActive(locked);
                var head = slot.Find("ObserverHead");
                head.gameObject.SetActive(occupied);
                if (occupied)
                    ShowStaffHead(head, observers[index].Staff);
            }
            observerPanel.Find("O2/Locked/Text").GetComponent<Text>().text = "战队进行3场比赛";

            var model = league.StaffRecruitment;
            var active = model.Active;
            var recruiting = observerPanel.Find("Recruiting");
            recruiting.gameObject.SetActive(active != null);
            recruit.gameObject.SetActive(active == null);
            if (active != null)
            {
                int remaining = (model.EndsOn(active) - day).Days;
                recruiting.Find("Text").GetComponent<Text>().text = "招聘中";
                recruiting.Find("Time").GetComponent<Text>().text = $"剩余 {remaining} 天";
                recruiting.Find("Bg/Progress").localScale = new Vector3(1f - remaining / (float)model.City.Days, 1, 1);
            }
        }

        private void OpenRecruitment()
        {
            if (league.StaffRecruitment.Active != null)
                return;
            recruitment ??= CreateRecruitment();
            var model = league.StaffRecruitment;
            Activate(recruitment);
            cityIcon.sprite = Resources.LoadAll<Sprite>("UI/common2").First(sprite => sprite.name == model.City.Icon);
            var icon = cityIcon.transform;
            icon.Find("Name").GetComponent<Text>().text =
                (league.GameType == LegacyOpeningConfig.Game.FPS ? "FPS" : "MOBA") + "分析师城市招聘";
            icon.Find("Desc").GetComponent<Text>().text = "在当地城市范围内展开针对分析师岗位的招聘，能找到一些可用的人才";
            icon.Find("Cost").GetComponent<Text>().text = Money(model.City.Cost);
            icon.Find("Time").GetComponent<Text>().text = model.City.Days + " 天";
            postRecruitment.interactable = false;
        }

        private GameObject CreateRecruitment()
        {
            var panel = LoadPane("staff_city_recruit", "Original Staff Recruitment");
            Bind(panel.transform, "UICenter/Btn_Close", "Close City Observer Recruitment", () => { Activate(center); ShowCenter(); });
            var view = panel.transform.Find("Recruit");
            view.Find("Target").GetComponent<Text>().text = "分析师";
            postRecruitment = Bind(view, "OKButton", "Post City Observer Recruitment", OpenExpense);
            postRecruitment.GetComponentInChildren<Text>(true).text = "确认";
            var row = (RectTransform)view.Find("Item");
            var scroll = view.Find("Scroll View").GetComponent<ScrollRect>();
            row.SetParent(scroll.content, false);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 1);
            row.anchoredPosition = Vector2.zero;
            row.gameObject.SetActive(true);
            row.Find("Locked").gameObject.SetActive(false);
            var pick = row.GetComponent<Button>() ?? row.gameObject.AddComponent<Button>();
            pick.targetGraphic = row.Find("Bg").GetComponent<Image>();
            row.name = "Select City Observer Recruitment";
            pick.onClick.AddListener(() => postRecruitment.interactable = true);
            cityIcon = row.Find("Bg/Icon").GetComponent<Image>();
            return panel;
        }

        private void OpenExpense()
        {
            if (expense == null)
            {
                expense = Instantiate("UI/Club/health_treatment_expense", root, "Staff Recruitment Expense", font);
                var dialog = expense.transform.Find("Panel");
                Bind(dialog, "btnCancel", "Cancel Staff Recruitment Expense", () => expense.SetActive(false));
                confirmCost = Bind(dialog, "btnConfirm", "Confirm Staff Recruitment Expense", ConfirmRecruitment);
            }
            var pane = expense.transform.Find("Panel");
            var row = pane.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
            string fee = Money(-league.StaffRecruitment.City.Cost);
            row.Find("name").GetComponent<Text>().text = "招聘分析师";
            row.Find("cost").GetComponent<Text>().text = fee;
            pane.Find("total/cost").GetComponent<Text>().text = fee;
            pane.Find("current/finance").GetComponent<Text>().text = Money(league.Balance);
            confirmCost.interactable = league.StaffRecruitment.CanStart(day);
            expense.transform.SetAsLastSibling();
            expense.SetActive(true);
        }

        private void ConfirmRecruitment()
        {
            if (!expense.activeSelf || !league.StaffRecruitment.TryStart(day))
                return;
            expense.SetActive(false);
            Activate(center);
            ShowCenter();
            changed();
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
            offer = Bind(panel.transform, "BtnOffer", "Submit Staff Contract", SubmitOffer);
            offer.GetComponentInChildren<Text>(true).text = "提交报价";
            Bind(panel.transform, "BtnCancel", "Close Staff Contract", Close).GetComponentInChildren<Text>(true).text = "取消";
            Bind(panel.transform, "ResultPanel/AgreePanel/Button", "Acknowledge Staff Signing", Close);
            Bind(panel.transform, "ResultPanel/RefusePanel/Button", "Acknowledge Staff Offer Refusal", () =>
            {
                ResetOfferResult();
                RefreshOffer();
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
            string block = league.StaffRecruitment.SignBlock(report, candidate.Id, day);
            contract.transform.Find("Warning").GetComponent<Text>().text = block;
            offer.interactable = block.Length == 0;
            foreach (var choice in terms)
                choice.interactable = offer.interactable;
        }

        private void SubmitOffer()
        {
            if (!offer.interactable)
                return;
            bool signed = league.StaffRecruitment.TryOffer(report, candidate.Id, terms[0].value, terms[1].value, terms[2].value, day);
            var result = contract.transform.Find(signed ? "ResultPanel/AgreePanel" : "ResultPanel/RefusePanel");
            result.parent.gameObject.SetActive(true);
            result.gameObject.SetActive(true);
            result.Find(signed ? "AgreeText" : "RefuseText").GetComponent<Text>().text = signed
                ? candidate.Name + "接受了合同报价。" : candidate.Name + "拒绝了合同报价。";
            offer.interactable = false;
            changed();
        }

        internal static void ShowStaffHead(Transform head, Staff staff)
        {
            if (head == null)
                return;
            var name = head.Find("Name") ?? head.Find("name");
            if (name != null)
                name.GetComponent<Text>().text = staff.Name;
            var portrait = (head.Find("Head") ?? head.Find("head") ?? head).GetComponent<Image>();
            if (portrait != null)
                portrait.sprite = LegacyRosterPortraits.ResolveStaff(staff.Portrait);
            var flag = head.Find("nation")?.GetComponent<Image>();
            if (flag != null && LegacyRosterPortraits.TryFindNationFlag(staff.Nation, out var sprite))
                flag.sprite = sprite;
            var mask = (RectTransform)(head.Find("overall/starMask") ?? head.Find("Overall/starMask"));
            if (mask != null && mask.parent is RectTransform track)
                mask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    track.sizeDelta.x * Mathf.Clamp01(staff.Abilities.DefaultIfEmpty(0).Average() / 100f));
        }

        private static string Money(long amount) => LegacyTitleGameSettings.FormatMoney(amount);
    }
}
