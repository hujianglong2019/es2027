using System.Collections.Generic;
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
        private RectTransform trainingContent;
        private readonly List<RectTransform> memberCards = new();
        private readonly Toggle[] duration = new Toggle[3];
        private Button acceptTraining, refuseTraining, backTraining;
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
                Place(node, 19 + 331 * i, 9, 304, 38);
                duration[i] = BindChoice(node, node.name, () => ChangeDuration(slot));
                duration[i].transition = Selectable.Transition.None;
                node.Find("Image").gameObject.SetActive(false);
                node.Find("enduranceBar").gameObject.SetActive(false);
                node.Find("frontItem").gameObject.SetActive(false);
                DrawBar(node.Find("UISizeBar"), 13, 51, 278, 16, LegacyOpeningCommunication.TrainingOptions[i].EnduranceCost / 15f);
            }
            trainingContent.Find("Player/Player").gameObject.SetActive(false);
            trainingContent.Find("Player/Warning2").gameObject.SetActive(false);
            trainingReport = Label("Communication Results", trainingContent, font, "", 20,
                Vector2.zero, Vector2.one, TextAnchor.UpperLeft);
            var actions = trainingPanel.Find("Btn");
            actions.Find("btnRecord").gameObject.SetActive(false);
            acceptTraining = Wire(actions.Find("btnConfirm"), "Accept Communication Offer", AcceptOffer);
            refuseTraining = Wire(actions.Find("btnRefuse"), "Decline Communication Offer", DeclineOffer);
            backTraining = Wire(actions.Find("btnCancel"), "Back To Communication Offers", () => SelectOffer(null));
            Place(refuseTraining.transform, 67, 11, 160, 34);
            Place(backTraining.transform, 255, 11, 160, 34);
            Place(acceptTraining.transform, 443, 11, 207, 34);
            trainingFeedback = Label("Communication Feedback", trainingPanel, font, "", 17, Vector2.zero, Vector2.one,
                TextAnchor.MiddleLeft);
            Place(trainingFeedback.transform, 24, 820, 410, 48);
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
            Caption(acceptTraining).text = Localize("安排集训", "Schedule training");
            Caption(refuseTraining).text = Localize("拒绝", "Decline");
            Caption(backTraining).text = Localize("返回", "Back");
            trainingReport.gameObject.SetActive(!picking);
            if (!picking)
            {
                trainingReport.text = TrainingResults(offer);
                Place(trainingReport.transform, 32, 124, 977, 480);
                float height = Mathf.Max(480, trainingReport.preferredHeight + 30);
                SetHeight(trainingReport.transform, height);
                SetHeight(trainingContent, 140 + height);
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
                Caption(duration[i]).text = Localize($"{option.Days} 天 · 耐力 {option.EnduranceCost}",
                    $"{option.Days} days · {option.EnduranceCost} stamina");
                duration[i].SetIsOnWithoutNotify(i == durationIndex);
                duration[i].interactable = i != durationIndex;
                duration[i].image.color = i == durationIndex ? new Color(0.23f, 0.51f, 0.33f) : new Color(0.34f, 0.37f, 0.46f);
            }
            int cost = LegacyOpeningCommunication.TrainingOptions[durationIndex].EnduranceCost;
            while (memberCards.Count < roster.Length)
                AddMemberCard(section, memberCards.Count);
            for (int i = 0; i < memberCards.Count; i++)
            {
                memberCards[i].gameObject.SetActive(i < roster.Length);
                if (i < roster.Length)
                    ShowMemberCard(memberCards[i], roster[i], cost);
            }
            int heightNeeded = 48 + (roster.Length + 2) / 3 * 198;
            Place(section, 0, 282, 1038, heightNeeded);
            SetHeight(trainingContent, 290 + heightNeeded);
            acceptTraining.interactable = participants.Count != 0;
        }

        private void AddMemberCard(Transform section, int index)
        {
            var card = Clone(section.Find("Player"), section, $"Communication Member {index}");
            memberCards.Add(card);
            Place(card, 8 + index % 3 * 342, 44 + index / 3 * 198, 334, 192);
            Wire(card, card.name, () => ToggleParticipant(Roster()[index].Id));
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
                Wire(node, name, () => OpenHeroSelection(Roster()[index].Id, slot));
                Wire(node.Find("Icon/Delete"), "Delete", () =>
                {
                    int id = Roster()[index].Id;
                    if (chosenHeroes.TryGetValue(id, out var targets) && slot < targets.Count)
                    {
                        targets.RemoveAt(slot);
                        Refresh();
                    }
                });
            }
            var summary = Label("Training Stamina", card, font, "", 15, Vector2.zero, Vector2.one);
            Place(summary.transform, 45, 146, 272, 28);
            var exp = Label("Training XP", card, font, "", 15, Vector2.zero, Vector2.one);
            Place(exp.transform, 45, 119, 272, 28);
            card.Find("Busy").SetAsLastSibling();
            card.Find("Warning").SetAsLastSibling();
        }

        private void ShowMemberCard(Transform card, Member member, int cost)
        {
            string block = Blocked(member.Id);
            bool busy = league.Communication.IsTraining(member.Id);
            bool selected = participants.Contains(member.Id);
            bool enabled = block.Length == 0;
            var targets = chosenHeroes.GetValueOrDefault(member.Id);
            card.GetComponent<Button>().interactable = enabled;
            card.Find("Bg/Selected").gameObject.SetActive(selected);
            card.Find("Busy").gameObject.SetActive(busy);
            Copy(card, "Busy/Text").text = block;
            card.Find("Warning").gameObject.SetActive(!busy && !enabled);
            Copy(card, "Warning/enduranceWarning/Text").text = block;
            var portrait = card.Find("Person");
            LegacyOpeningTeamBuildingView.ShowPortrait(portrait, member);
            Copy(portrait, "nickName").text = MemberName(member);
            Copy(card, "expBar").text = Localize("经验", "XP");
            int maximum = member.Draft.Growth.ExperienceMax;
            int stamina = member.Draft.Endurance;
            int capacity = member.Draft.Growth.Endurance;
            Copy(card, "Training XP").text = $"{member.Experience:0.#}/{maximum}";
            Copy(card, "Training Stamina").text = enabled ? $"{stamina} → {stamina - cost} / {capacity}" : $"{stamina}/{capacity}";
            DrawBar(card.Find("expBar/UISizeBar"), 34, 2, 270, 20, member.Experience / Mathf.Max(1, maximum));
            DrawBar(card.Find("enduranceBar/UISizeBar"), 30, 1, 270, 19,
                (stamina - (enabled ? cost : 0)) / (float)Mathf.Max(1, capacity));
            var heroes = card.Find("Heroes");
            heroes.GetComponent<Text>().text = Localize("集训目标", "Training targets");
            for (int i = 0; i < 3; i++)
            {
                var node = heroes.GetChild(i);
                node.GetComponent<Button>().interactable = selected && enabled;
                var icon = node.Find("Icon").GetComponent<Image>();
                bool assigned = selected && targets != null && i < targets.Count;
                icon.gameObject.SetActive(assigned);
                node.Find("Add").gameObject.SetActive(selected && !assigned);
                if (assigned)
                    icon.sprite = TargetIcon(targets[i]);
            }
        }

        private static void DrawBar(Transform bar, float x, float y, float width, float height, float fraction)
        {
            Place(bar, x, y, width, height);
            bar.Find("shine").gameObject.SetActive(false);
            foreach (string part in new[] { "UIbarBG", "UIbarFront" })
            {
                bool foreground = part == "UIbarFront";
                var grid = bar.Find(part).GetComponent<GridLayoutGroup>();
                var cell = bar.Find(foreground ? "frontItem" : "bgItem");
                cell.gameObject.SetActive(false);
                grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
                grid.constraintCount = 1;
                grid.cellSize = new Vector2(width / 20 - 1, height);
                grid.spacing = new Vector2(1, 0);
                if (grid.transform.childCount == 0)
                    for (int i = 0; i < 20; i++)
                        Clone(cell, grid.transform, $"Segment {i}");
                Place(grid.transform, 0, 0, foreground ? width * Mathf.Clamp01(fraction) : width, height);
            }
        }
    }
}
