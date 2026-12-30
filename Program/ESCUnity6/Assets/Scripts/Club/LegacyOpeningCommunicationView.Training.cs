using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Offer = ESportsClub.Club.LegacyOpeningCommunication.Offer;
using Status = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCommunicationView
    {
        private sealed class TraineeSlot
        {
            internal readonly RectTransform Card;
            internal int MemberId;

            internal TraineeSlot(RectTransform card) => Card = card;
        }

        private static readonly string[] TraineeStats = { "expBar", "enduranceBar", "Training XP", "Training Stamina" };
        private RectTransform trainingContent, traineeWindow;
        private LegacyOpeningPlayerDetail traineeProfile;
        private Text traineeTitle;
        private System.Action refreshTraineeCaptions;
        private readonly List<TraineeSlot> memberCards = new();
        private readonly Toggle[] duration = new Toggle[3];
        private Button acceptTraining, refuseTraining, backTraining, reuseTraining;
        private Text trainingFeedback, trainingTerms, trainingReport;

        private void SetupTraining()
        {
            // The invitation and the list share the original UICenter title and its close action.
            trainingPanel.Find("UICenter").gameObject.SetActive(false);
            trainingPanel.Find("Bg").gameObject.SetActive(false);
            trainingPanel.Find("Title").gameObject.SetActive(false);
            trainingContent = trainingPanel.Find("Scroll View").GetComponent<ScrollRect>().content;
            foreach (string header in new[] { "Focus", "Time", "Player" })
                trainingContent.Find(header + "/Title/Button").gameObject.SetActive(false);
            var focus = trainingContent.Find("Focus");
            trainingTerms = Copy(focus, "TextPosition");
            trainingTerms.name = "Communication Terms";
            trainingTerms.alignment = TextAnchor.MiddleCenter;
            Place(trainingTerms.transform, 12, 39, 1014, 62);
            focus.Find("TextHero").gameObject.SetActive(false);
            SetHeight(focus, 106);
            Place(trainingContent.Find("Time"), 0, 106, 1038, 176);
            var selections = trainingContent.Find("Time/Selections");
            var template = selections.Find("1");
            template.gameObject.SetActive(false);
            for (int i = 0; i < duration.Length; i++)
            {
                int slot = i;
                var node = Clone(template, selections, $"Communication Duration {i}");
                node.anchoredPosition += new Vector2(246 * i, 0);
                duration[i] = BindChoice(node, node.name, () => ChangeDuration(slot));
                duration[i].transition = Selectable.Transition.None;
                int cost = LegacyOpeningCommunication.TrainingOptions[i].EnduranceCost;
                var cell = (RectTransform)node.Find("frontItem");
                float start = 10 - (cost - 1) * 7.5f;
                ((RectTransform)node.Find("enduranceBar")).anchoredPosition = new Vector2(start - 17.5f, -49);
                for (int unit = 0; unit < cost; unit++)
                {
                    var tick = unit == 0 ? cell : Clone(cell, node, $"Stamina {unit}");
                    tick.anchoredPosition = new Vector2(start + unit * 15, -50);
                    tick.GetComponent<Image>().raycastTarget = false;
                }
            }
            trainingContent.Find("Player/Player").gameObject.SetActive(false);
            trainingContent.Find("Player/Warning2").gameObject.SetActive(false);
            trainingReport = Label("Communication Results", trainingContent, font, "", 20,
                Vector2.zero, Vector2.one, TextAnchor.UpperLeft);
            var actions = trainingPanel.Find("Btn");
            reuseTraining = Wire(actions.Find("btnRecord"), "Reuse Communication Plan", ReusePlan);
            acceptTraining = Wire(actions.Find("btnConfirm"), "Accept Communication Offer", AcceptOffer);
            refuseTraining = Wire(actions.Find("btnRefuse"), "Decline Communication Offer", DeclineOffer);
            backTraining = Wire(actions.Find("btnCancel"), "Back To Communication Offers", () => SelectOffer(null));
            // The four footer buttons retain their original positions in UITeamQuickTraining.
            trainingFeedback = Label("Communication Feedback", trainingPanel, font, "", 17, Vector2.zero, Vector2.one,
                TextAnchor.MiddleLeft);
            Place(trainingFeedback.transform, 18, 819, 250, 52);
            trainingFeedback.resizeTextForBestFit = true;
            trainingFeedback.resizeTextMinSize = 13;
            trainingFeedback.resizeTextMaxSize = 17;
        }

        // UITeamQuickTraining.Player invokes both UITeamMemberHead.ShowUITeamMember
        // and UICommunicationTrain.SelectMember. Closing the side sheet keeps the draft.
        private void ToggleParticipant(int memberId)
        {
            if (!trainingPanel.gameObject.activeInHierarchy || Selected is not { Status: Status.Waiting } ||
                Blocked(memberId).Length != 0)
                return;
            var member = league.AllPlayerMembers.First(player => player.Id == memberId);
            trainingContent.GetComponentInParent<ScrollRect>().StopMovement();
            bool selected = participants.Add(memberId);
            if (!selected)
                participants.Remove(memberId);
            Refresh();
            ShowTrainee(member);
            string name = MemberName(member);
            trainingFeedback.text = selected ? Localize($"已选择 {name}", $"Selected {name}") :
                Localize($"已取消选择 {name}", $"Deselected {name}");
        }

        private void ShowTrainee(Member member)
        {
            if (traineeProfile == null)
            {
                traineeProfile = LegacyOpeningFpsTacticManagerView.CreateProfile(trainingPanel, out var window);
                traineeWindow = (RectTransform)window.transform;
                window.name = "Communication Trainee Profile";
                // UICenterSide is authored relative to the full canvas, not the invitation.
                traineeWindow.anchoredPosition -= panel.anchoredPosition;
                var scroll = (RectTransform)traineeProfile.GetComponentInParent<ScrollRect>(true).transform;
                scroll.anchoredPosition = new Vector2(232.5f, -460);
                scroll.sizeDelta = new Vector2(435, 803);
                LegacyOpeningCareerMenu.Bind(traineeWindow, "Btn_Close", "Close Communication Trainee",
                    () => window.SetActive(false)).transform.SetAsLastSibling();
                traineeTitle = Copy(traineeWindow, "Title/Text");
                LegacyOpeningPlayerDetail.FitIdentity(traineeTitle);
                refreshTraineeCaptions = BindCaptions(window);
            }

            traineeWindow.gameObject.SetActive(true);
            refreshTraineeCaptions();
            traineeTitle.text = MemberName(member);
            traineeProfile.SetVisible(true);
            traineeProfile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(day)),
                league.IdentityEditConfig.Colors);
            traineeProfile.Show(member, league, LegacyOpeningCoachView.TrainingPositionName, day);
            traineeProfile.ShowOverview();
        }

        private void ReusePlan()
        {
            if (Selected is not { Status: Status.Waiting } || tab != LegacyOpeningCommunication.OfferKind.Training)
                return;
            int applied = 0;
            var plan = league.Communication.PreviousTrainingPlan();
            foreach (var previous in plan)
            {
                if (Blocked(previous.MemberId).Length != 0) continue;
                participants.Add(previous.MemberId);
                chosenHeroes[previous.MemberId] = new List<int>(previous.HeroIds);
                applied++;
            }
            Refresh();
            trainingFeedback.text = applied == plan.Count
                ? Localize($"已沿用 {applied} 人的方案", $"Applied to {applied} of {plan.Count}")
                : Localize($"沿用 {applied} 人，跳过忙碌或耐力不足的选手", $"Applied to {applied} of {plan.Count}. Busy or tired players skipped.");
        }
        private void ShowTraining(Offer offer)
        {
            bool picking = offer.Status == Status.Waiting;
            Copy(trainingContent, "Focus/Title").text = Localize($"{offer.ClubName} · 集训重点", $"{offer.ClubName} · Training focus");
            trainingTerms.text = $"{StatusText(offer)}\n{TrainingFocus(offer)}";
            trainingContent.Find("Time").gameObject.SetActive(picking);
            var section = trainingContent.Find("Player");
            section.gameObject.SetActive(picking);
            acceptTraining.gameObject.SetActive(picking);
            refuseTraining.gameObject.SetActive(picking);
            reuseTraining.gameObject.SetActive(picking);
            reuseTraining.interactable = picking && league.Communication.PreviousTrainingPlan().Count != 0;
            Caption(reuseTraining).text = Localize("沿用上次方案", "Use last plan");
            Caption(acceptTraining).text = Localize("同意", "Accept");
            Caption(refuseTraining).text = Localize("拒绝", "Decline");
            Caption(backTraining).text = Localize("返回", "Back");
            trainingReport.gameObject.SetActive(!picking);
            if (!picking)
            {
                ShowTrainingRecord(offer, section);
                return;
            }

            var roster = Roster();
            Copy(trainingContent, "Time/Title").text = Localize("集训时间", "Training duration");
            Copy(trainingContent, "Time/Desc").text = Localize("每位参加集训的选手都会消耗相应的耐力。", "Stamina cost applies to each participant.");
            Copy(section, "Title").text = Localize($"参加选手 {participants.Count}/{roster.Length}",
                $"Participants {participants.Count}/{roster.Length}");
            for (int i = 0; i < duration.Length; i++)
            {
                var option = LegacyOpeningCommunication.TrainingOptions[i];
                Copy(duration[i].transform, "Time").text = Localize($"{option.Days} 天", $"{option.Days} days");
                duration[i].SetIsOnWithoutNotify(i == durationIndex);
                duration[i].interactable = i != durationIndex;
            }
            int cost = LegacyOpeningCommunication.TrainingOptions[durationIndex].EnduranceCost;
            SetHeight(trainingContent, DrawTrainees(section, roster, cost));
            acceptTraining.interactable = participants.Count != 0;
        }

        private int DrawTrainees(Transform section, Member[] members, int cost, Offer report = null)
        {
            // UICommunicationNewTrainItem renders the signed IDs in order, even after a lineup change.
            int count = report?.Selections.Count ?? members.Length;
            while (memberCards.Count < count)
                AddMemberCard(section, memberCards.Count);
            for (int i = 0; i < memberCards.Count; i++)
            {
                var slot = memberCards[i];
                slot.Card.gameObject.SetActive(i < count);
                if (i >= count) continue;
                var saved = report?.Selections[i];
                slot.MemberId = saved?.MemberId ?? members[i].Id;
                var member = saved.HasValue ? members.FirstOrDefault(m => m.Id == slot.MemberId) : members[i];
                ShowMemberCard(slot, member, cost, saved?.HeroIds);
            }
            int height = 48 + (count + 2) / 3 * 198;
            int top = report == null ? 282 : 106;
            Place(section, 0, top, 1038, height);
            return top + height + 8;
        }

        private void ShowTrainingRecord(Offer offer, Transform section)
        {
            int top = 124;
            if ((offer.Status is Status.Active or Status.Completed) && offer.Selections.Count > 0)
            {
                section.gameObject.SetActive(true);
                int days = Mathf.Max(0, (offer.CompletesOn - day).Days);
                string left = days == 1 ? "1 day left" : $"{days} days left";
                Copy(section, "Title").text = offer.Status == Status.Completed
                    ? Localize($"已完成 {offer.TrainingDays} 天集训", $"{offer.TrainingDays} days of training completed")
                    : Localize($"参加选手 · 共 {offer.TrainingDays} 天，剩余 {days} 天",
                        $"Participants · {offer.TrainingDays} days · {left}");
                top = DrawTrainees(section, Roster(), 0, offer);
            }
            trainingReport.text = TrainingResults(offer);
            Place(trainingReport.transform, 32, top, 977, 100);
            float height = Mathf.Max(100, trainingReport.preferredHeight + 30);
            SetHeight(trainingReport.transform, height);
            SetHeight(trainingContent, top + height + 16);
        }

        private void AddMemberCard(Transform section, int index)
        {
            var card = Clone(section.Find("Player"), section, $"Communication Member {index}");
            var trainee = new TraineeSlot(card);
            memberCards.Add(trainee);
            Place(card, 8 + index % 3 * 342, 44 + index / 3 * 198, 334, 192);
            Wire(card, card.name, () => ToggleParticipant(trainee.MemberId));
            card.Find("Person/id").gameObject.SetActive(false);
            card.Find("Person/nickName").gameObject.SetActive(true);
            Place(card.Find("Person/nickName"), -5, 86, 112, 25);
            card.Find("Busy").GetComponent<Button>().interactable = false;
            card.Find("Warning").GetComponent<Button>().interactable = false;
            for (int j = 0; j < 3; j++)
            {
                int slot = j;
                var node = card.Find($"Heroes/{slot}");
                string name = $"Communication Member Heroes {index}" + (slot == 0 ? "" : $" Slot {slot}");
                Wire(node, name, () => OpenHeroSelection(trainee.MemberId, slot));
                Wire(node.Find("Icon/Delete"), "Delete", () =>
                {
                    int id = trainee.MemberId;
                    if (participants.Contains(id) && chosenHeroes.TryGetValue(id, out var targets) && slot < targets.Count)
                    {
                        targets.RemoveAt(slot);
                        Refresh();
                    }
                });
            }
            var departed = Label("Former Trainee", card, font, "", 16, Vector2.zero, Vector2.one);
            Place(departed.transform, 12, 122, 310, 49);
            var summary = Label("Training Stamina", card, font, "", 15, Vector2.zero, Vector2.one);
            Place(summary.transform, 228, 146, 65, 25);
            var exp = Label("Training XP", card, font, "", 15, Vector2.zero, Vector2.one);
            Place(exp.transform, 228, 119, 72, 25);
            card.Find("Busy").SetAsLastSibling();
            card.Find("Warning").SetAsLastSibling();
        }

        private Member FormerTrainee(int id)
        {
            var former = league.RetiredPlayers.LastOrDefault(entry => entry.Member.Id == id)?.Member ??
                league.ContractDepartures.LastOrDefault(entry => entry.Member.Id == id)?.Member;
            if (former != null) return former;
            var sale = league.OutgoingSaleReceipts.SelectMany(group => group).LastOrDefault(entry => entry.memberId == id);
            return sale == null ? null : league.SoldPlayerProfile(sale);
        }

        private void ShowMemberCard(TraineeSlot slot, Member member, int cost, IReadOnlyList<int> savedTargets)
        {
            var card = slot.Card;
            bool editing = savedTargets == null;
            string block = editing ? Blocked(slot.MemberId) : "";
            bool busy = editing && league.Communication.IsTraining(slot.MemberId);
            bool selected = !editing || participants.Contains(slot.MemberId);
            bool enabled = editing && block.Length == 0;
            var targets = savedTargets ?? chosenHeroes.GetValueOrDefault(slot.MemberId);
            card.GetComponent<Button>().interactable = enabled;
            card.Find("Bg/Selected").gameObject.SetActive(selected);
            card.Find("Busy").gameObject.SetActive(busy);
            Copy(card, "Busy/Text").text = block;
            card.Find("Warning").gameObject.SetActive(editing && !busy && !enabled);
            Copy(card, "Warning/enduranceWarning/Text").text = block;
            var portrait = card.Find("Person");
            var player = member ?? FormerTrainee(slot.MemberId);
            portrait.gameObject.SetActive(player != null);
            if (player != null)
            {
                LegacyOpeningTeamBuildingView.ShowPortrait(portrait, player);
                Copy(portrait, "nickName").text = MemberName(player);
            }
            // Departure records are not snapshots of stamina and XP on the training date.
            var departed = Copy(card, "Former Trainee");
            departed.gameObject.SetActive(member == null);
            foreach (string field in TraineeStats)
                card.Find(field).gameObject.SetActive(member != null);
            if (member == null)
                departed.text = (player == null ? MemberName(null, slot.MemberId) + " · " : "") + Localize("已离队", "Left the club");
            else
            {
                Copy(card, "expBar").text = Localize("经验", "XP");
                int maximum = member.Draft.Growth.ExperienceMax;
                int stamina = member.Draft.Endurance;
                int capacity = member.Draft.Growth.Endurance;
                Copy(card, "Training XP").text = $"{member.Experience:0.#}/{maximum}";
                Copy(card, "Training Stamina").text = enabled ? $"{stamina}→{stamina - cost}" : $"{stamina}/{capacity}";
                DrawBar(card.Find("expBar/UISizeBar"), false, member.Experience, maximum);
                DrawBar(card.Find("enduranceBar/UISizeBar"), true, stamina, capacity, enabled ? cost : 0);
            }
            var heroes = card.Find("Heroes");
            heroes.GetComponent<Text>().text = Localize("集训目标", "Training targets");
            for (int i = 0; i < 3; i++)
            {
                var node = heroes.GetChild(i);
                // The original disables the target button itself so an unselected slot clicks through to Player.
                var pick = node.GetComponent<Button>();
                pick.enabled = selected;
                pick.interactable = selected && enabled;
                var icon = node.Find("Icon").GetComponent<Image>();
                bool assigned = !busy && targets != null && i < targets.Count;
                icon.gameObject.SetActive(assigned);
                node.Find("Add").gameObject.SetActive(editing && !assigned);
                node.Find("Icon/Delete").gameObject.SetActive(selected && enabled);
                if (assigned)
                    icon.sprite = TargetIcon(targets[i]);
            }
        }

        private static void DrawBar(Transform bar, bool stamina, float amount, int maximum, int cost = 0)
        {
            int count = Mathf.Clamp(maximum, 1, 30);
            const float width = 182f;
            float step = width / count;
            Place(bar, stamina ? 30 : 34, stamina ? 1 : 2, width, 17);
            bar.Find("shine").gameObject.SetActive(false);
            bar.Find("UIbarBG").gameObject.SetActive(false);
            var front = bar.Find("UIbarFront");
            var grid = front.GetComponent<GridLayoutGroup>();
            grid.enabled = false;
            var mask = front.GetComponent<Mask>();
            if (mask != null) mask.enabled = false;
            if (front.TryGetComponent<Image>(out var image)) image.enabled = false;
            Place(front, 0, 0, width, 17);
            var cell = bar.Find("frontItem");
            var background = bar.Find("bgItem");
            cell.gameObject.SetActive(false);
            background.gameObject.SetActive(false);
            while (front.childCount < count)
                Clone(cell, front, $"Segment {front.childCount}");
            var gain = stamina ? new Color(.65f, .94f, .40f) : cell.GetComponent<Image>().color;
            var empty = new Color(.286f, .31f, .373f);
            for (int i = 0; i < front.childCount; i++)
            {
                var segment = front.GetChild(i);
                segment.gameObject.SetActive(i < count);
                if (i >= count) continue;
                Place(segment, i * step, 0, step - 1.2f, 16);
                float unit = (i + .5f) * maximum / count;
                segment.GetComponent<Image>().color = unit <= amount - cost ? gain
                    : unit <= amount ? new Color(.72f, .27f, .31f) : empty;
            }
        }
    }
}
