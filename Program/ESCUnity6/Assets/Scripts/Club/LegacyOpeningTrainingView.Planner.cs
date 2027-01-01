using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Plan = ESportsClub.Club.LegacyOpeningCoachOptions.TrainingPlan;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTrainingView
    {
        private RectTransform planWindow, planContent;
        private readonly RectTransform[] sections = new RectTransform[4];
        private static readonly int[] OpenHeight = { 150, 700, 230, 163 };
        private readonly bool[] collapsed = new bool[4];
        private int summaryHeight = 100;
        private readonly Button[] cards = new Button[2], instructors = new Button[2];
        private readonly List<Button> pageButtons = new();
        private int currentPage, planTrainee;
        private Button backPage, forwardPage, submit, discard, planPerson;
        private Text quote;
        private ScrollRect planScroll;
        private Plan choice;
        private LegacyOpeningStaff instructor;
        private IReadOnlyList<Plan> available;
        private LegacyOpeningStaff[] coaches;

        private void CreatePlanner()
        {
            planWindow = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/training_plan", original,
                "Original Training Planner", nativeFont).transform;
            var shell = planWindow.Find("UICenter");
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Training Planner", CancelPlan);
            discard = LegacyOpeningCareerMenu.Bind(planWindow, "Btn/btnCancel", "Cancel Training Selection", CancelPlan);
            submit = LegacyOpeningCareerMenu.Bind(planWindow, "Btn/btnConfirm", "Confirm Training Selection", StartPlan);
            quote = Label("Training Selection Cost", planWindow, nativeFont, "", 19, new Vector2(.02f, .005f),
                new Vector2(.61f, .063f), TextAnchor.MiddleLeft);
            planScroll = planWindow.Find("Scroll View").GetComponent<ScrollRect>();
            planContent = planScroll.content;
            string[] keys = { "Player", "Activities", "Coach", "Summary" };
            for (int i = 0; i < keys.Length; i++)
            {
                int section = i;
                sections[i] = (RectTransform)planContent.Find(keys[i]);
                var toggle = sections[i].Find("Title/Button");
                BindAction(toggle, "Toggle Plan " + keys[i], () =>
                {
                    collapsed[section] = !collapsed[section];
                    ArrangeSections();
                });
            }
            planPerson = BindAction(sections[0].Find("Player/person"), "Inspect Planned Trainee",
                () => SelectTrainee(memberIndex, false));
            var pages = sections[1].Find("Title");
            backPage = BindAction(pages.Find("BtnLeft"), "Previous Original Plans", () => Flip(currentPage - 1));
            forwardPage = BindAction(pages.Find("BtnRight"), "Next Original Plans", () => Flip(currentPage + 1));
            for (int i = 0; i < cards.Length; i++)
            {
                int slot = i;
                var card = pages.Find("TrainingPlan" + (i + 1));
                foreach (var button in card.GetComponentsInChildren<Button>(true))
                    button.enabled = false;
                foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                cards[i] = BindAction(card.Find("Bg"), "Choose Training Card " + i, () =>
                {
                    choice = available[currentPage * cards.Length + slot];
                    DrawChoice();
                });
                instructors[i] = BindAction(sections[2].Find("Coach" + (i + 1)), "Choose Training Coach " + i, () =>
                {
                    instructor = instructor == coaches[slot] ? null : coaches[slot];
                    DrawChoice();
                    InspectTrainingCoach(coaches[slot]);
                });
            }
        }

        private void OpenPlan(int index)
        {
            var member = members[index];
            if (league.Training.GetActive(member.Id) != null)
                return;
            SelectTrainee(index, false);
            if (member.Draft.GetOverallAbility() >= member.Draft.Potential)
            {
                ShowPotentialLimit(member);
                return;
            }
            planTrainee = member.Id;
            if (planWindow == null)
                CreatePlanner();
            nativeBase.gameObject.SetActive(false);
            planWindow.gameObject.SetActive(true);
            planWindow.SetAsLastSibling();
            ReadTrainingOptions();
            choice = null;
            instructor = null;
            Array.Clear(collapsed, 0, collapsed.Length);
            var title = CopyText(planWindow, "UICenter/Title/Text", Localize("特殊训练选择", "Special training"), false);
            ((RectTransform)title.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Ceil(title.preferredWidth) + 64);
            CopyText(discard.transform, "Text", Localize("取消", "Cancel"));
            CopyText(submit.transform, "Text", Localize("确定", "Confirm"));
            CopyText(sections[0], "Title", Localize("选手", "Player"));
            CopyText(sections[1], "Title", Localize("训练计划", "Training plan"));
            CopyText(sections[2], "Title", Localize("教练", "Coach"));
            CopyText(sections[3], "Title", Localize("总结", "Summary"));
            CopyText(sections[2], "CoachGuideWarning", CoachingTip);
            DrawPerson(planPerson.transform, member, planPerson);
            ArrangeSections();
            Flip(0);
            planScroll.StopMovement();
            planScroll.verticalNormalizedPosition = 1;
        }

        private void ReadTrainingOptions()
        {
            available = league.Training.PlansOn(day);
            coaches = league.CoachesOn(day).Select(entry => entry.Staff).ToArray();
        }

        private void ArrangeSections()
        {
            int height = 0;
            for (int i = 0; i < sections.Length; i++)
            {
                var box = sections[i];
                box.anchoredPosition = new Vector2(0, -height);
                int size = collapsed[i] ? 40 : OpenHeight[i];
                if (i == 3 && !collapsed[i])
                    size += summaryHeight - 100;
                box.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size);
                box.Find("Title").GetChild(0).GetChild(0).localEulerAngles = new Vector3(0, 0, collapsed[i] ? 0 : -90);
                height += size;
            }
            planContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            planScroll.StopMovement();
            planScroll.verticalNormalizedPosition = Mathf.Clamp01(planScroll.verticalNormalizedPosition);
        }

        private void Flip(int page)
        {
            int pages = Math.Max(1, (available.Count + cards.Length - 1) / cards.Length);
            currentPage = Math.Clamp(page, 0, pages - 1);
            backPage.interactable = currentPage > 0;
            forwardPage.interactable = currentPage < pages - 1;
            var nav = sections[1].Find("Title/Navigation");
            int count = Math.Min(16, pages);
            while (pageButtons.Count < count)
            {
                int offset = pageButtons.Count;
                var item = offset == 0 ? nav.Find("1") : Object.Instantiate(pageButtons[0].transform, nav, false);
                item.name = "Training Card Page " + offset;
                item.GetComponent<Image>().sprite = null;
                pageButtons.Add(item.GetComponent<Button>());
            }
            int first = PageStart(pages, count);
            for (int i = 0; i < pageButtons.Count; i++)
            {
                var button = pageButtons[i];
                button.gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                button.onClick.RemoveAllListeners();
                int target = first + i;
                button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); Flip(target); });
                ((RectTransform)button.transform).anchoredPosition = new Vector2(50 * (i - .5f * (count - 1)), 0);
                CopyText(button.transform, "Text", (target + 1).ToString());
                button.image.color = target == currentPage ? new Color32(89, 98, 120, 255) : new Color32(59, 65, 80, 255);
            }
            for (int i = 0; i < cards.Length; i++)
            {
                int index = currentPage * cards.Length + i;
                cards[i].transform.parent.gameObject.SetActive(index < available.Count);
                if (index < available.Count)
                    DrawCard(cards[i].transform, available[index], members[memberIndex]);
            }
            DrawChoice();
        }

        private int PageStart(int pages, int count) => Math.Clamp(currentPage - count / 2, 0, pages - count);

        private void DrawCard(Transform card, Plan plan, Member player)
        {
            CopyText(card, "Name", LegacyOpeningCoachView.TrainingPlanName(plan));
            CopyText(card, "CoachText", Localize("教练", "Coach"));
            card.Find("Icon").GetComponent<Image>().sprite = LegacyOpeningPlayerCardArt.TrainingIcon(plan.Icon);
            var source = league.Training.IsBasicPlan(plan.Id) ? null :
                coaches.FirstOrDefault(staff => staff.TrainingPlans.Any(item => item.Id == plan.Id));
            var head = card.Find("Coach/CoachHead");
            head.gameObject.SetActive(source != null);
            var basic = CopyText(card, "Coach/Basic", Localize("俱乐部基础训练", "Basic club training"));
            basic.gameObject.SetActive(source == null);
            if (source != null)
            {
                head.GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(source.Portrait);
                CopyText(head, "Text", source.Name);
            }
            DrawPlanDetails(card, plan, player);
        }

        // The active plan uses the same rows and costs, without the coach picker or purchase warnings.
        private void DrawPlanDetails(Transform card, Plan plan, Member player = null)
        {
            CopyText(card, "location", Localize("位置", "Position"));
            Positions(card.Find("location/Position"), plan.Positions, card.GetComponent<Button>(), player != null);
            CopyText(card, "age", Localize("年龄区间", "Age range"));
            CopyText(card, "age/age", $"{plan.MinAge}–{plan.MaxAge}");
            CopyText(card, "endurance", Localize("耐力消耗", "Stamina cost"));
            CopyText(card, "exp", Localize("经验消耗", "XP cost"));
            SetCost("endurance", plan.EnduranceCost, player != null && player.Draft.Endurance < plan.EnduranceCost,
                Localize("体力不足", "Not enough stamina"));
            SetCost("exp", plan.ExperienceCost, player != null && player.Experience < plan.ExperienceCost, Localize("经验不足", "Not enough XP"));
            CopyText(card, "day", Localize("训练时长", "Duration"));
            CopyText(card, "day/days", Duration(plan.Days));
            CopyText(card, "effect", Localize("训练效果", "Training effect"));
            var names = AbilityNames(league);
            var focus = plan.MainFocus.OrderBy(id => id).ToArray();
            for (int i = 0; i < 12; i++)
            {
                var attribute = card.Find("attribute" + (i + 1));
                attribute.gameObject.SetActive(i < focus.Length);
                if (i >= focus.Length)
                    continue;
                SetValue(attribute.GetComponent<Text>(), names[focus[i] - 1]);
                DrawSegments(attribute.Find(i == 0 ? "value" : $"value ({i})"), plan.Effects[i] / 5f);
            }

            void SetCost(string key, int cost, bool warning, string message)
            {
                var content = card.Find(key + "/Content");
                ResizeCells(content, content.GetChild(0), cost);
                if (player == null)
                    return;
                var alert = card.Find($"{key}/{key}Warning");
                alert.gameObject.SetActive(warning);
                CopyText(alert, "Text", message);
            }
        }

        private void DrawChoice()
        {
            var member = members[memberIndex];
            DrawResources(sections[0], member, choice?.ExperienceCost ?? 0, choice?.EnduranceCost ?? 0);
            for (int i = 0; i < cards.Length; i++)
            {
                var bg = cards[i].transform;
                int index = currentPage * cards.Length + i;
                bool selected = choice != null && index < available.Count && available[index].Id == choice.Id;
                bg.Find("Select").gameObject.SetActive(selected);
                bg.parent.Find("Select (1)").gameObject.SetActive(selected);
                var staffCard = instructors[i].transform;
                staffCard.gameObject.SetActive(i < coaches.Length);
                var empty = sections[2].Find("Empty" + (i + 1));
                empty.gameObject.SetActive(i >= coaches.Length);
                CopyText(empty, "Text", Localize("无", "None"));
                if (i >= coaches.Length)
                    continue;
                var staff = coaches[i];
                bool chosen = staff == instructor;
                staffCard.Find("Select").gameObject.SetActive(chosen);
                CopyText(staffCard, "Bg/TeachNumText", Localize("指导数量", "Trainees"));
                CopyText(staffCard, "Bg/effect", Localize("训练效果", "Training effect"));
                int guided = members.Count(m => league.Training.GetActive(m.Id)?.CoachId == staff.Id);
                int shown = guided + (chosen ? 1 : 0);
                CopyText(staffCard, "TeachNum", shown.ToString());
                DrawCoach(staffCard, staff, league.Training.CoachEffectForCount(member, staff.Id, shown));
            }
            submit.interactable = false;
            if (choice == null)
            {
                quote.color = Color.white;
                SetValue(quote, Localize("请选择训练计划", "Choose a training plan"));
                UpdateSummary("");
                return;
            }
            int coachId = instructor?.Id ?? 0;
            string reason = league.Training.StartBlockWithCoach(member.Id, choice.Id, coachId, day);
            submit.interactable = reason.Length == 0;
            SetValue(quote, reason.Length > 0 ? reason : RemainingResources(member, choice));
            quote.color = reason.Length > 0 ? new Color32(255, 143, 118, 255) : Color.white;
            string name = LegacyOpeningCoachView.TrainingPlanName(choice);
            string end = FormatDate(day.AddDays(choice.Days));
            string guidance = instructor == null ? Localize("自主训练", "Solo training") :
                $"{instructor.Name} (+{league.Training.CoachBonus(member, coachId):P1})";
            string summary = $"{Name(member)} · {name} · {guidance}\n" + Localize(
                $"体力 −{choice.EnduranceCost} · 经验 −{choice.ExperienceCost} · 预计结业 {end}",
                $"Stamina −{choice.EnduranceCost} · XP −{choice.ExperienceCost} · Finishes {end}");
            if (instructor != null)
            {
                var affected = members.Where(m => league.Training.GetActive(m.Id)?.CoachId == coachId)
                    .Select(m =>
                    {
                        float now = league.Training.CoachBonus(m, coachId);
                        float after = league.Training.BonusWithAdditionalTrainee(m, coachId);
                        return $"{Name(m)}    {now:P1} → {after:P1}";
                    }).ToArray();
                if (affected.Length > 0)
                    summary += "\n" + Localize("队友指导加成（当前 → 开始后）", "Teammate bonuses (now → after start)") +
                        "\n" + string.Join("\n", affected);
            }
            UpdateSummary(summary);
        }

        private void UpdateSummary(string summary)
        {
            var text = CopyText(sections[3], "Content", summary, false);
            int height = Math.Max(100, Mathf.CeilToInt(text.preferredHeight) + 4);
            if (height == summaryHeight)
                return;
            bool atBottom = planScroll.verticalNormalizedPosition < .01f;
            summaryHeight = height;
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            ArrangeSections();
            if (atBottom)
                planScroll.verticalNormalizedPosition = 0;
        }

        private void CancelPlan()
        {
            planWindow.gameObject.SetActive(false);
            nativeBase.gameObject.SetActive(true);
            RefreshRoster();
        }

        private void StartPlan()
        {
            if (!submit.isActiveAndEnabled || !submit.IsInteractable() || choice == null ||
                memberIndex >= members.Length || planTrainee != members[memberIndex].Id)
                return;
            submit.interactable = false;
            if (!league.Training.TryStartWithCoach(planTrainee, choice.Id, instructor?.Id ?? 0, day))
            {
                DrawChoice();
                return;
            }
            changed();
            CancelPlan();
        }
    }
}
