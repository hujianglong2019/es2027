#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectTrainingProfile(bool fps, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            press("Inspect Trainee 0");
            yield return null;
            var detail = home.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            foreach (var step in InspectTraineeContract(detail, press, capture, require)) yield return step;
            if (!fps) CheckActiveContractFees(require);
            ClickStandalone(detail.TutorialAbilityTab);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var scroll = detail.GetComponentInParent<ScrollRect>();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in capture("Profile")) yield return step;
            var heroes = detail.GetComponentInChildren<LegacyOpeningHeroPool>();
            require(!detail.TutorialAbilityTab.IsInteractable() && (heroes == null) == fps,
                "Only MOBA trainees have an active hero pool.");
            if (!fps)
            {
                var more = heroes.transform.Find("DetailBtn").GetComponent<Button>();
                ClickStandalone(more);
                foreach (var step in capture("HeroPool")) yield return step;
                var selector = home.GetComponentsInChildren<LegacyOpeningMobaPickSelector>()
                    .Single(v => v.name == "Training Sidebar Heroes");
                require(!button("Inspect Trainee 0").IsInteractable() && !more.IsInteractable(),
                    "Browsing the hero pool must block the training controls behind it.");
                ClickStandalone(selector.transform.Find("btnOK").GetComponent<Button>());
                yield return null;
                require(!selector.isActiveAndEnabled && more.IsInteractable() && !detail.TutorialAbilityTab.IsInteractable(),
                    "Return to the trainee's ability page after the hero pool.");
            }
            foreach (var step in capture("ProfileBack")) yield return step;
            scroll.verticalNormalizedPosition = 1;
            yield return null;
            ClickStandalone(detail.TutorialOverviewTab);
            yield return null;
            require(detail.TutorialAbilityTab.IsInteractable() && button("Add Training Plan 0").IsInteractable(),
                "Return to training without starting a course.");
        }

        private IEnumerable InspectTraineeContract(LegacyOpeningPlayerDetail detail, Action<string> press,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var scroll = detail.GetComponentInParent<ScrollRect>();
            var icon = scroll.content.Find("contract/contractSelf/contractDetail").GetComponent<Image>();
            require(icon.sprite.name == "tip2", "Restore the original contract information target.");
            for (int index = 0; index < 2; index++)
            {
                var player = league.AllPlayerMembers.ElementAt(index);
                var active = league.ContractAt(player, home.CurrentDate);
                ScrollTo(icon.rectTransform);
                yield return null;
                var pointer = LetterPointer(icon, require);
                ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in capture("ContractDetails" + index)) yield return step;
                var panel = (RectTransform)scroll.transform.Find("Player Contract Details");
                var fields = new[] { "StartDate", "EndDate", "Salary", "SignFee", "TransferFee", "Penalty", "MatchBonus", "SeasonBonus" };
                var amounts = new[] { active.MonthlySalary, 0L, 0L, active.Penalty, active.MatchBonus, active.SeasonBonus };
                var expected = new[] { LegacyTitleGameSettings.FormatDate(active.StartDate), LegacyTitleGameSettings.FormatDate(active.EndDate) }
                    .Concat(amounts.Select(amount => LegacyTitleGameSettings.FormatMoney(amount)));
                require(panel.gameObject.activeInHierarchy && panel.sizeDelta == new Vector2(351, 285) &&
                    fields.Select(path => panel.Find(path).GetComponent<Text>().text).SequenceEqual(expected) &&
                    panel.GetComponentsInChildren<Graphic>().All(graphic => !graphic.raycastTarget) &&
                    panel.GetComponentsInChildren<Text>().All(text => text.text.Length > 0 &&
                        text.cachedTextGenerator.characterCountVisible == text.text.Length),
                    "Display all eight current contract fields without clipping or intercepting clicks.");
                if (index == 0)
                    press("Inspect Trainee 1");
                else
                    ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                yield return null;
                require(!panel.gameObject.activeSelf, "Changing players or ending hover must dismiss the contract.");
            }
            press("Inspect Trainee 0");
            yield return null;
            scroll.verticalNormalizedPosition = 1;
        }

        private static void CheckActiveContractFees(Action<bool, string> require)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var fixture = CreateRenewalClub(config, new LegacyOpeningLeague.ClubIdentity(
                "Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), out var day);
            var arrival = fixture.Recruitment.CompletedSignings.Single();
            var player = fixture.Reserves.Single();
            var current = fixture.ContractAt(player, day);
            var choice = Enumerable.Range(0, config.Contracts.FreeAgentOffers.Choices[3].Length)
                .Select(fee => new LegacyOpeningRecruitment.Choice(3, 0, 0, fee, 1, true))
                .First(terms =>
                {
                    var offer = fixture.ContractMarket.QuoteRenewal(player, day, terms, true);
                    return offer.Accepted && offer.SigningFee > 0 && offer.SigningFee != arrival.Cash &&
                        fixture.Recruitment.CanAfford(offer);
                });
            var quote = fixture.ContractMarket.QuoteRenewal(player, day, choice, true);
            require(fixture.PlayerContractFees(player, current, day).Signing == arrival.Cash &&
                fixture.ContractMarket.TryRenew(player, day, choice, true) &&
                fixture.PlayerContractFees(player, fixture.ContractAt(player, day), day).Signing == arrival.Cash,
                "A pending renewal cannot replace the original signing fee.");
            var start = quote.Terms.PayrollStartAfter(current);
            var renewed = fixture.ContractAt(player, start);
            require(renewed.StartDate == quote.Terms.StartDate &&
                fixture.PlayerContractFees(player, renewed, start).Signing == quote.SigningFee,
                "Use the renewal receipt when the next agreement takes effect.");
            var window = fixture.ContractMarket.WindowsInYear(start.Year)
                .Concat(fixture.ContractMarket.WindowsInYear(start.Year + 1)).First(period => period.End >= start);
            var listingDay = start < window.Start ? window.Start : start;
            long price = fixture.OutgoingListingPrice(player, 0);
            require(fixture.TryPostListing(player, listingDay, 0) &&
                fixture.PlayerContractFees(player, renewed, listingDay).Transfer == price &&
                fixture.TryWithdrawListing(player, listingDay) &&
                fixture.PlayerContractFees(player, renewed, listingDay) == (quote.SigningFee, price),
                "Withdrawing a listing preserves the asking price and the active signing fee.");
        }

        private bool ShowsTrainingCoach(LegacyOpeningStaff staff) =>
            home.GetComponentsInChildren<Transform>().Single(t => t.name == "Original Staff Profile Header")
                .Find("name/name").GetComponent<Text>().text == staff.Name;

        private IEnumerable InspectTwoCoaches(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var training = league.Training;
            var coaches = league.CoachesOn(day).Select(c => c.Staff).ToArray();
            var roster = league.AllPlayerMembers.ToArray();
            var plans = training.PlansOn(day);
            require(coaches.Length == 2 && roster.Count(p => training.GetActive(p.Id)?.CoachId == coaches[1].Id) == 1,
                "Expected a signed second coach with one active trainee after the city cup.");
            int index = Array.FindIndex(roster, m =>
                training.StartBlockWithCoach(m.Id, plans[0].Id, coaches[1].Id, day).Length == 0);
            require(index >= 0, "Expected another player for a second coaching assignment.");
            var member = roster[index];
            var existing = roster.Single(m => training.GetActive(m.Id)?.CoachId == coaches[1].Id);
            button("Add Training Plan " + index).GetComponentInParent<ScrollRect>().verticalNormalizedPosition = index < 3 ? 1 : 0;
            yield return null;
            press("Add Training Plan " + index);
            yield return null;
            int pages = (plans.Count + 1) / 2;
            for (int page = 0; page < pages; page++)
            {
                if (page > 0) press("Next Original Plans");
                yield return null;
                for (int i = 0; i < 2 && page * 2 + i < plans.Count; i++)
                {
                    var card = button("Choose Training Card " + i).transform;
                    var plan = plans[page * 2 + i];
                    var label = card.Find("Name").GetComponent<Text>();
                    require(label.text == LegacyOpeningCoachView.TrainingPlanName(plan) &&
                        card.Find("Icon").GetComponent<Image>().sprite == LegacyOpeningPlayerCardArt.TrainingIcon(plan.Icon),
                        "Each available plan must keep its original name and icon on page " + (page + 1));
                }
                foreach (var step in capture("Page" + (page + 1))) yield return step;
            }
            for (int page = pages - 1; page > 0; page--)
            {
                press("Previous Original Plans");
                yield return null;
            }
            press("Choose Training Card 0");
            var scroll = button("Choose Training Card 0").GetComponentInParent<ScrollRect>();
            var summary = scroll.content.Find("Summary/Content").GetComponent<Text>();
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            Transform Coach(int i) => button("Choose Training Coach " + i).transform;
            int Count(int i) => int.Parse(Coach(i).Find("TeachNum").GetComponent<Text>().text);
            float Bar(int i) => ((RectTransform)Coach(i).Find("energy/value/valuemask")).rect.width;
            float prior = Bar(1);
            require(Count(0) == 0 && Count(1) == 1 && prior > 0, "Both cards must show the current load.");
            foreach (var step in capture("Compare")) yield return step;
            press("Choose Training Coach 1");
            foreach (var step in capture("Second")) yield return step;
            require(ShowsTrainingCoach(coaches[1]) && button("Close Training Sidebar") == null &&
                Count(1) == 2 && Bar(1) < prior && summary.text.Contains(coaches[1].Name) &&
                summary.text.Contains(existing.Draft.PlayerIdentity.Nickname) &&
                Coach(1).Find("Select").gameObject.activeInHierarchy, "A second trainee must reduce the selected coach's effect.");
            long funds = league.Balance;
            press("Edit Profile Staff");
            yield return null;
            var name = home.GetComponentInChildren<LegacyOpeningStaffEditView>().GetComponentInChildren<TMPro.TMP_InputField>();
            require(name.text == coaches[1].Name, "Open the selected coach in the staff editor.");
            name.text = LegacyTitleGameSettings.Localize("林远", "Morgan");
            press("Apply Staff Identity");
            foreach (var step in capture("CoachEdited")) yield return step;
            require(ShowsTrainingCoach(coaches[1]) && coaches[1].Name == LegacyTitleGameSettings.Localize("林远", "Morgan") &&
                Coach(1).Find("name").GetComponent<Text>().text == coaches[1].Name && summary.text.Contains(coaches[1].Name) &&
                Coach(1).Find("Select").gameObject.activeInHierarchy && button("Confirm Training Selection").IsInteractable() &&
                training.GetActive(member.Id) == null && league.Balance == funds,
                "Editing a coach must refresh the quote and keep the pending course uncharged.");
            press("Open Staff Renewal Offer");
            foreach (var step in capture("CoachRenewal")) yield return step;
            press("Close Staff Contract");
            yield return null;
            require(ShowsTrainingCoach(coaches[1]) && summary.text.Contains(coaches[1].Name) && Count(1) == 2,
                "Closing an offer must return to the same coach without discarding the selection.");
            press("Choose Training Coach 0");
            foreach (var step in capture("First")) yield return step;
            require(ShowsTrainingCoach(coaches[0]) && Count(0) == 1 && Count(1) == 1 && Mathf.Approximately(Bar(1), prior) &&
                !Coach(1).Find("Select").gameObject.activeSelf && Coach(0).Find("Select").gameObject.activeInHierarchy &&
                !summary.text.Contains("→") && summary.text.Contains(coaches[0].Name),
                "Switch coaches without leaving the other coach's reduced bar or stale trainees.");
            press("Choose Training Coach 0");
            yield return null;
            require(Count(0) == 0 && Count(1) == 1 && !Coach(0).Find("Select").gameObject.activeSelf &&
                training.GetActive(member.Id) == null, "Clear the quote without starting the course.");
            press("Choose Training Coach 1");
            yield return null;
            press("Confirm Training Selection");
            foreach (var step in capture("BothAssigned")) yield return step;
            var restored = recoverySave.Load().Restore().League;
            require(restored.Training.GetActive(member.Id)?.CoachId == coaches[1].Id &&
                restored.Training.GetActive(existing.Id)?.CoachId == coaches[1].Id &&
                restored.CoachesOn(day).Count() == 2 &&
                restored.TrainingCoach(coaches[1].Id).Name == coaches[1].Name && restored.Balance == funds,
                "Reload the edited coach and both trainees.");
        }

        private IEnumerable InspectSharedTraining(LegacyOpeningLeague fixtureState, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var training = league.Training;
            var course = training.PlansOn(day)[0];
            var coach = league.CoachesOn(day).First().Staff;
            var roster = league.AllPlayerMembers.ToArray();
            var slots = Enumerable.Range(0, roster.Length).Where(i =>
                training.StartBlockWithCoach(roster[i].Id, course.Id, coach.Id, day).Length == 0).Take(3).ToArray();
            require(slots.Length == 3, "Three eligible players for a shared coach.");
            var list = button("Add Training Plan " + slots[0]).GetComponentInParent<ScrollRect>();
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = slots[i];
                var trainee = roster[slot];
                list.verticalNormalizedPosition = slot < 3 ? 1 : 0;
                yield return null;
                press("Add Training Plan " + slot);
                yield return null;
                press("Choose Training Card 0");
                var planner = button("Choose Training Card 0").GetComponentInParent<ScrollRect>();
                var summary = planner.content.Find("Summary/Content").GetComponent<Text>();
                planner.verticalNormalizedPosition = 0;
                yield return null;
                string solo = summary.text;
                var teacher = button("Choose Training Coach 0").transform;
                var count = teacher.Find("TeachNum").GetComponent<Text>();
                require(count.text == i.ToString(), "Only count enrolled players before selection.");
                if (i == 1)
                    foreach (var step in capture("ShareBefore")) yield return step;
                press("Choose Training Coach 0");
                foreach (var step in capture("Guide" + (i + 1))) yield return step;
                require(ShowsTrainingCoach(coach) && count.text == (i + 1).ToString() && summary.text.Contains(coach.Name) &&
                    summary.preferredHeight <= summary.rectTransform.rect.height + 1,
                    "Fit the full summary and count the proposed trainee exactly once.");
                var predicted = slots.Take(i).Select(j =>
                    training.BonusWithAdditionalTrainee(roster[j], coach.Id)).ToArray();
                for (int n = 0; n < i; n++)
                {
                    var existing = roster[slots[n]];
                    float now = training.CoachBonus(existing, coach.Id);
                    require(summary.text.Contains($"{existing.Draft.PlayerIdentity.Nickname}    {now:P1} → {predicted[n]:P1}"),
                        "Name each teammate and preview the change in their coaching bonus.");
                }
                if (i == 1)
                {
                    press("Choose Training Coach 0");
                    foreach (var step in capture("ShareDeselected")) yield return step;
                    require(count.text == "1" && summary.text == solo && training.GetActive(trainee.Id) == null,
                        "Deselecting a coach must restore the solo quote.");
                    press("Choose Training Coach 0");
                    yield return null;
                }
                press("Confirm Training Selection");
                foreach (var step in capture("Enrolled" + (i + 1))) yield return step;
                require(training.GetActive(trainee.Id)?.CoachId == coach.Id &&
                    predicted.Select((bonus, n) => Mathf.Approximately(bonus,
                        training.CoachBonus(roster[slots[n]], coach.Id))).All(ok => ok),
                    "Previewed bonuses must match the committed plans.");
            }

            list.verticalNormalizedPosition = 1;
            yield return null;
            press("Inspect Training Coach " + slots[0]);
            foreach (var step in capture("ActiveCoach")) yield return step;
            require(ShowsTrainingCoach(coach) && button("Close Training Sidebar") == null &&
                slots.All(i => training.GetActive(roster[i].Id)?.CoachId == coach.Id),
                "The running course opens its assigned coach without stopping a trainee.");
            press("Close Staff Contract Profile");
            yield return null;
            foreach (int index in new[] { 0, 2 })
            {
                int slot = slots[index];
                var row = button("End Training Plan " + slot).transform.parent;
                foreach (var step in InspectTrainingHover(row, slot, true, index, button, capture, require))
                    yield return step;
            }
            var player = roster[slots[0]];
            list.verticalNormalizedPosition = 1;
            yield return null;
            press("End Training Plan " + slots[0]);
            yield return new WaitForSecondsRealtime(.35f);
            foreach (var step in capture("CancelPrompt")) yield return step;
            var stop = button("Stop Current Training");
            require(stop != null && button("Keep Current Training") != null &&
                stop.transform.parent.parent.name == "Animation", "Use the two-button dialog to stop training.");
            press("Keep Current Training");
            yield return null;
            require(slots.All(i => training.GetActive(roster[i].Id)?.CoachId == coach.Id), "Keep all three courses.");
            press("End Training Plan " + slots[0]);
            yield return new WaitForSecondsRealtime(.35f);
            press("Stop Current Training");
            foreach (var step in capture("Stopped")) yield return step;
            var saved = recoverySave.Load().Restore().League;
            var stopped = saved.AllPlayerMembers.Single(m => m.Id == player.Id);
            require(saved.Training.GetActive(player.Id) == null &&
                stopped.Draft.Endurance == player.Draft.Endurance - course.EnduranceCost &&
                stopped.Experience == player.Experience - course.ExperienceCost &&
                slots.Skip(1).All(i => saved.Training.GetActive(roster[i].Id)?.CoachId == coach.Id),
                "Stopping one course must not refund costs or stop teammates after reloading.");
            long funds = league.Balance;
            long fee = league.StaffRecruitment.TermsFor(coach.Id, day).Value.Penalty;
            press("Add Training Plan " + slots[0]);
            yield return null;
            press("Choose Training Card 0");
            var picker = button("Choose Training Card 0").GetComponentInParent<ScrollRect>();
            picker.verticalNormalizedPosition = 0;
            yield return null;
            press("Choose Training Coach 0");
            yield return null;
            press("Open Staff Dismissal Expense");
            foreach (var step in capture("CoachExpense")) yield return step;
            press("Cancel Staff Dismissal");
            yield return null;
            require(league.Balance == funds && button("Choose Training Coach 0").transform.Find("Select").gameObject.activeSelf,
                "Cancelling the expense preserves the proposed coach and funds.");
            press("Open Staff Dismissal Expense");
            yield return null;
            press("Confirm Staff Dismissal");
            foreach (var step in capture("CoachLeft")) yield return step;
            var after = recoverySave.Load().Restore().League;
            require(button("Choose Training Coach 0") == null && button("Close Staff Contract Profile") == null &&
                button("Choose Training Card 0").transform.Find("Select").gameObject.activeSelf &&
                after.Balance == funds - fee && !after.CoachesOn(day).Any() && after.Training.GetActive(player.Id) == null &&
                slots.Skip(1).All(i => after.Training.GetActive(roster[i].Id)?.CoachId == 0),
                "After dismissal retain the basic course draft, detach the coach from both courses and charge once.");
            press("Cancel Training Selection");
            yield return null;
            require(slots.All(i => button("Inspect Training Coach " + i) == null),
                "A solo trainee cannot reopen the dismissed coach from the roster.");
            press("Close Club Training");
            yield return null;

            // The original opening roster does not include four simultaneous cap states.
            // Exercise the daily progression rules in a detached home, without writing those fixtures to a slot.
            var capped = fixtureState.AllPlayerMembers.Take(4).ToArray();
            for (int i = 0; i < capped.Length; i++)
            {
                var draft = capped[i].Draft;
                var source = draft.Growth;
                var goals = i == 0 ? Array.Empty<LegacyStarterRoster.PotentialGoal>() :
                    new[] { new LegacyStarterRoster.PotentialGoal(210006, draft.Potential + 10) };
                var growth = new LegacyStarterRoster.Growth(source.ExperienceMax, source.Endurance, source.Personality,
                    source.Patience, source.ContractAttitudeId, source.ConversationPoolId,
                    source.TeamClaims.ToArray(), source.Traits.ToArray(), goals);
                var skills = draft.Abilities.ToArray();
                skills[0] += draft.Potential - skills.Sum() + .01f;
                var full = capped[i].WithDraft(new LegacyStarterRoster.Starter(draft.PlayerIdentity, draft.TemplateId,
                    i == 0 ? (fixtureState.GameType == LegacyOpeningConfig.Game.FPS
                        ? LegacyStarterRoster.FpsSlots : LegacyStarterRoster.MobaSlots).Take(3).ToArray()
                        : draft.Positions.ToArray(), skills, draft.Potential, draft.Fans,
                    draft.BodyEndurance, draft.MentalEndurance, growth, draft.Development));
                fixtureState.ReplaceOwnedMember(capped[i], full);
            }
            day = day.AddDays(1);
            fixtureState.AdvanceManagementDay(day);
            var model = fixtureState.Training;
            foreach (var member in capped.Skip(2))
                require(model.ReplyPotential(member.Id, model.PotentialFor(member.Id),
                    LegacyOpeningTraining.PotentialChoice.Challenge, day), "Accept a breakthrough task.");
            model.CheckBreakthroughWins(capped[3].Id, 16);
            day = day.AddDays(1);
            fixtureState.AdvanceManagementDay(day);
            home.gameObject.SetActive(false);
            var fixture = Instantiate(homePrefab, transform, false);
            fixture.Show(fixtureState, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            var nav = fixture.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "training");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            yield return null;
            var firstRow = button("Add Training Plan 0").transform.parent;
            foreach (var step in InspectTrainingHover(firstRow, 0, false, 3, button, capture, require)) yield return step;
            var messages = LegacyTitleGameSettings.English
                ? new[] { "cannot start", "choose a breakthrough", "breakthrough task", "Breakthrough complete" }
                : new[] { "无法开始", "选择突破方式", "完成选手的突破任务", "突破任务已完成" };
            var stages = new[] { LegacyOpeningTraining.PotentialStage.Dormant, LegacyOpeningTraining.PotentialStage.Offered,
                LegacyOpeningTraining.PotentialStage.Active, LegacyOpeningTraining.PotentialStage.Success };
            for (int i = 0; i < capped.Length; i++)
            {
                var add = button("Add Training Plan " + i);
                add.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = i < 3 ? 1 : 0;
                yield return null;
                int id = capped[i].Id;
                require(model.PotentialFor(id).stage == stages[i], "Expected potential state " + stages[i]);
                press("Add Training Plan " + i);
                yield return new WaitForSecondsRealtime(.35f);
                foreach (var step in capture("Cap" + stages[i])) yield return step;
                var ok = button("Acknowledge Training Limit");
                require(ok != null && button("Keep Current Training") == null && button("Confirm Training Selection") == null &&
                    ((RectTransform)ok.transform).anchoredPosition == Vector2.zero &&
                    ok.transform.parent.parent.Find("content").GetComponent<Text>().text.Contains(messages[i]),
                    "Show one centered button and a localized reason for " + stages[i]);
                press("Acknowledge Training Limit");
                yield return null;
                require(model.GetActive(id) == null && model.PotentialFor(id).stage == stages[i],
                    "Dismissing the warning must not start training or change the goal.");
            }
        }

        private IEnumerable InspectTrainingHover(Transform row, int slot, bool showPlan, int index,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var person = row.Find("Player/person");
            var tags = person.Find("Position/Position");
            var target = (RectTransform)(showPlan ? row.Find("Player/trainIcon") : tags.Find("Position1"));
            var pointer = new PointerEventData(EventSystem.current)
                { position = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)) };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(target),
                "The training icon or position badge must receive the pointer.");
            var hit = hits[0].gameObject;
            if (!showPlan)
                ExecuteEvents.Execute(tags.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture((showPlan ? "ActivePlan" : "Role") + index)) yield return step;
            var popup = (RectTransform)row.GetComponentInParent<ScrollRect>().transform.parent.parent.parent
                .Find(showPlan ? "TrainingPlanPanel" : "Training Ability Hint");
            var corners = new Vector3[4];
            popup.GetWorldCorners(corners);
            require(popup.gameObject.activeInHierarchy && !popup.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget) &&
                corners.All(p => p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height),
                "Keep the tooltip inside the viewport and transparent to pointer events.");
            if (showPlan)
            {
                var plan = league.Training.GetActive(league.AllPlayerMembers.ElementAt(slot).Id).Definition;
                require(popup.Find("Name").GetComponent<Text>().text == LegacyOpeningCoachView.TrainingPlanName(plan) &&
                    popup.Find("Icon").GetComponent<Image>().sprite == target.GetComponent<Image>().sprite &&
                    popup.Find("gameType").GetComponent<Image>().sprite != null &&
                    popup.Find("day/days").GetComponent<Text>().text.Contains(plan.Days.ToString()) &&
                    popup.Find("endurance/Content").Cast<Transform>().Count(t => t.gameObject.activeSelf) == plan.EnduranceCost &&
                    popup.Find("exp/Content").Cast<Transform>().Count(t => t.gameObject.activeSelf) == plan.ExperienceCost &&
                    Enumerable.Range(1, 12).Count(i => popup.Find("attribute" + i).gameObject.activeSelf) == plan.MainFocus.Count(),
                    "The hover card must describe the enrolled plan, including both costs and all focus abilities.");
            }
            else
            {
                var description = popup.Find("content/content").GetComponent<Text>();
                var badge = new Vector3[4];
                target.GetWorldCorners(badge);
                require(description.text.Length > 0 && description.preferredHeight <= description.rectTransform.rect.height + 1 &&
                    (corners[1].y <= badge[0].y || corners[0].y >= badge[1].y),
                    "Show the localized position description without covering the badge.");
                if (index == 3)
                {
                    var left = (RectTransform)tags.Find("Position1");
                    var right = (RectTransform)tags.Find("Position3");
                    require(right.gameObject.activeInHierarchy &&
                        right.anchoredPosition.x - left.anchoredPosition.x >= left.rect.width * 1.99f,
                        "Spread all three playable positions on hover.");
                }
            }
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerClickHandler);
            require(button("Inspect Trainee " + slot).GetComponent<Image>().color.a > 0, "Pass through to the player row.");
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerExitHandler);
            if (!showPlan)
                ExecuteEvents.Execute(tags.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!popup.gameObject.activeSelf, "Hide the plan and position popups on exit.");
        }

        private IEnumerable InspectTrainingReport(bool fps, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var hints = home.GetComponentsInChildren<LegacyOpeningTrainingHint>()
                .Where(h => h.transform.parent.name.StartsWith("Reported Ability ", StringComparison.Ordinal))
                .OrderBy(h => h.transform.parent.GetSiblingIndex()).ToArray();
            require(hints.Length == 5, "Five ability names in the training report.");
            var report = hints[0].GetComponentInParent<ScrollRect>().transform.parent;
            var period = report.Find("Dropdown").GetComponent<Dropdown>();
            var keywords = LegacyTitleGameSettings.English
                ? fps ? new[] { "accuracy", "being hit", "rating", "fires first", "tactic strength" }
                    : new[] { "duels", "teamfights", "gold", "ganks", "supports" }
                : fps ? new[] { "命中率", "被命中", "综合评分", "先开枪", "战术强度" }
                    : new[] { "一对一", "团战", "金币", "首波伤害", "支援队友" };
            var popup = (RectTransform)home.GetComponentsInChildren<Transform>(true)
                .Single(t => t.name == "Training Ability Hint");
            var help = popup.Find("content/content").GetComponent<Text>();
            var corners = new Vector3[4];
            var hits = new System.Collections.Generic.List<RaycastResult>();
            for (int i = 0; i < hints.Length; i++)
            {
                period.value = i % 3;
                Canvas.ForceUpdateCanvases();
                var target = (RectTransform)hints[i].transform;
                var point = target.TransformPoint(new Vector2(target.rect.xMin + 20, target.rect.center.y));
                var pointer = new PointerEventData(EventSystem.current)
                    { position = RectTransformUtility.WorldToScreenPoint(null, point) };
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && hits[0].gameObject == target.gameObject,
                    $"Training ability {i} must receive the pointer.");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in capture("Ability" + i)) yield return step;
                popup.GetWorldCorners(corners);
                require(popup.gameObject.activeInHierarchy && help.text.Contains(keywords[i]) &&
                    help.preferredHeight <= help.rectTransform.rect.height + 1 &&
                    corners.All(p => p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height) &&
                    !popup.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget),
                    $"Fit localized training ability {i} without blocking the report.");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!popup.gameObject.activeSelf, "Leave a report name to dismiss the explanation.");
            }
            period.value = 0;
            foreach (var step in capture("AbilityClosed")) yield return step;
        }
    }
}
#endif
