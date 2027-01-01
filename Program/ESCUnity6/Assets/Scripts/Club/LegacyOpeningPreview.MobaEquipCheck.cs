#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Research = ESportsClub.Club.LegacyOpeningMobaResearch;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectLearnedSkill(Component card, Func<string, IEnumerable> capture,
            Action<bool, string> require, string label)
        {
            ScrollTo((RectTransform)card.transform);
            yield return null;
            var hint = card.GetComponent<LegacyOpeningMobaSkillHint>();
            require(hint != null, "Restore the original skill hover target.");
            var pointer = label == "CompareSkill" || label.StartsWith("ResultSkill", StringComparison.Ordinal)
                ? LetterPointer(hint, require) : new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture(label)) yield return step;
            var detail = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Skill Detail");
            foreach (var field in new[] { "Name", "Content", "Restraint/Kezhi/Text/Text (1)", "Restraint/Beike/Text/Text (1)" })
            {
                var text = detail.Find(field).GetComponent<Text>();
                require(text.text.Length > 0 && text.cachedTextGenerator.characterCountVisible >= text.text.Length,
                    "Visible skill " + field + ": " + text.text);
            }
            if (label.StartsWith("ResultSkill", StringComparison.Ordinal))
            {
                require(!detail.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget),
                    "The skill preview must not block the mailbox.");
                var body = detail.Find("Content").GetComponent<Text>().text;
                require(body.Contains(LegacyTitleGameSettings.Localize("基础效果", "Base effect")) ||
                    body.Contains(LegacyTitleGameSettings.Localize("普通系无法", "Normal skills cannot")),
                    "Result mail must describe the skill before match-specific modifiers.");
                require(detail.Find("Item/Hero").GetComponent<Image>().sprite ==
                    card.transform.parent.Find("Hero").GetComponent<Image>().sprite, "Show the correct research target.");
            }
            if (label == "Skill1")
                require(detail.Find("Content").GetComponent<Text>().text.Contains(LegacyTitleGameSettings.Localize(
                    "基础效果", "Base effect")), "Unassigned hero classes must include the base effect.");
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!detail.gameObject.activeInHierarchy, "Release the previous skill on exit.");
        }

        private IEnumerable InspectResearchRankings(Func<string, Button> button, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var teams = league.GetCupDomesticTeams(league.CommunicationDivisionLevel(home.CurrentDate), home.CurrentDate).ToArray();
            require(teams.Any(t => t.Id == league.PlayerTeam.Id), "Compare the player's own division.");
            for (int column = 0; column <= 5; column++)
            {
                var bar = button("Compare League Skills " + column);
                var pointer = LetterPointer(bar, require);
                ExecuteEvents.Execute(bar.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                yield return null;
                var close = button("Close League Comparison");
                var table = close.transform.parent;
                require(table.name == "SkillInfoDetail" && !table.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget),
                    "Hover opens the original comparison without blocking the research overview.");
                var scores = teams.Select(team =>
                {
                    float Cost(int slot) => Mathf.Clamp(team.Members.ElementAtOrDefault(slot)?.Draft.Development.SkillCost ?? 0, 0, 100);
                    return (team, value: column == 0 ? Enumerable.Range(0, 5).Average(Cost) : Cost(column - 1));
                }).OrderByDescending(entry => entry.value).ToArray();
                for (int i = 0; i < scores.Length; i++)
                {
                    var row = table.Find("Skill Rank " + i);
                    var (team, value) = scores[i];
                    int rank = 1 + scores.Count(other => other.value > value);
                    var badge = row.Find("clubicon");
                    require(row.gameObject.activeInHierarchy && badge.GetComponent<Image>().sprite != null &&
                        badge.Find("Name").GetComponent<Text>().text == team.Name &&
                        row.Find("Points").GetComponent<Text>().text == $"{value:0.##}" &&
                        row.Find("rank").GetComponent<Text>().text == rank.ToString() &&
                        (row.GetComponent<Image>().color.a == 1) == (team.Id == league.PlayerTeam.Id),
                        $"Verify club, shared rank, score and own-team highlight for column {column}, row {i}.");
                }
                if (column == 0)
                    ClickStandalone(bar);
                ExecuteEvents.Execute(bar.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                if (column == 0)
                {
                    foreach (var step in capture("SkillRanking")) yield return step;
                    require(table.gameObject.activeInHierarchy && close.image.raycastTarget,
                        "Click to keep the comparison open after moving off the bar.");
                    ClickStandalone(close);
                }
                require(!table.gameObject.activeInHierarchy, "Dismiss the pinned or hovered comparison.");
            }
        }

        private IEnumerable InspectProjectReplacement(int slot, Research.Project project, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const string learn = "Learn MOBA Research", accept = "Original Skill Removal Accept";
            var draft = league.PreparedMobaDraft;
            var pick = draft.PlayerPicks[slot].Value;
            var before = league.PlayerTeam.Members[slot].Draft.Development.Skills.ToArray();
            Text Field(string name) => home.GetComponentsInChildren<Text>().Single(t => t.name == name);
            var row = button("Review Research Project " + project.Id);
            ScrollTo((RectTransform)row.transform);
            yield return null;
            ClickStandalone(row);
            foreach (var step in capture("AtCapacity")) yield return step;
            string details = Field("Research Project Details").text;
            require(button(learn).GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("腾出容量", "Make room"),
                "Offer replacement on a ready project when the player is full.");
            press("Next Mastered Skills");
            yield return null;
            var compare = button("Mastered Skill 0");
            require(compare.transform.Find("Type").GetComponent<Image>().sprite != null &&
                compare.transform.Find("Hero").GetComponent<Image>().sprite != null &&
                compare.transform.Find("Rating/valuemask") != null, "Show the learned skill and target on the comparison card.");
            foreach (var step in InspectLearnedSkill(compare, capture, require, "CompareSkill")) yield return step;
            press("Mastered Skill 0");
            yield return null;
            string selected = button("Mastered Skill 0").GetComponentInChildren<Text>().text;
            press(learn);
            yield return null;
            require(!button(accept).IsInteractable() && button("Original Skill Removal Player 1") == null,
                "Lock the project owner and require a selection.");
            press("Mark Skill 0");
            yield return null;
            press("Mark Skill 1");
            yield return null;
            require(!button(accept).IsInteractable(), "Two one-point skills cannot pay for a three-point result.");
            var equipped = button("Mark Skill " + (pick.SkillIndex - 1));
            ScrollTo((RectTransform)equipped.transform);
            yield return null;
            require(equipped.transform.Find("Equipped Skill").GetComponent<Text>().text ==
                LegacyTitleGameSettings.Localize("本局已选", "Equipped"), "Identify the deployed copy before removal.");
            ClickStandalone(equipped);
            yield return null;
            press(accept);
            foreach (var step in capture("ReplaceWarning")) yield return step;
            var note = Field("Original Skill Removal Note");
            require(note.text.Contains(LegacyTitleGameSettings.Localize("本局已装备", "equipped")) &&
                note.cachedTextGenerator.characterCountVisible >= note.text.Length,
                "Keep the equipped warning visible through replacement confirmation.");
            press("Original Skill Removal Cancel");
            foreach (var step in capture("ReplaceCancel")) yield return step;
            require(Field("Research Project Details").text == details && button(learn).IsInteractable() &&
                button("Mastered Skill 0").GetComponentInChildren<Text>().text == selected &&
                button("Forget MOBA Skill").IsInteractable() && project.Status == Research.State.Ready &&
                before.SequenceEqual(league.PlayerTeam.Members[slot].Draft.Development.Skills) &&
                draft.PlayerPicks[slot].Value.Equals(pick), "Cancel back to the same project with the inventory and pick intact.");

            press(learn);
            yield return null;
            require(!button(accept).IsInteractable(), "Discard the previous removal confirmation.");
            for (int i = 0; i < 3; i++)
            {
                press("Mark Skill " + i);
                yield return null;
            }
            press(accept);
            foreach (var step in capture("ReplaceConfirm")) yield return step;
            require(project.Status == Research.State.Ready && before.SequenceEqual(league.PlayerTeam.Members[slot].Draft.Development.Skills),
                "First confirmation must leave all old skills intact.");
            press(accept);
            foreach (var step in capture("Learned")) yield return step;
            var skills = league.PlayerTeam.Members[slot].Draft.Development.Skills;
            var current = draft.PlayerPicks[slot].Value;
            var learned = (RectTransform)button("Review Skill " + (skills.Count - 1)).transform;
            var list = learned.GetComponentInParent<ScrollRect>();
            var viewport = list.viewport ?? (RectTransform)list.transform;
            var usage = Field("Skill Capacity Usage");
            require(viewport.rect.Contains(viewport.InverseTransformPoint(learned.TransformPoint(learned.rect.center))) &&
                usage.text.StartsWith(LegacyTitleGameSettings.Localize("已学会", "Learned"), StringComparison.Ordinal) &&
                usage.cachedTextGenerator.characterCountVisible >= usage.text.Length,
                "Reveal the new skill and the complete capacity feedback without another scroll.");
            require(project.Status == Research.State.Learned && !league.MobaResearch.HasPending &&
                skills.SequenceEqual(before.Skip(3).Append(project.Skill)) &&
                current.SkillIndex == pick.SkillIndex - 3 && current.SkillEffectId == pick.SkillEffectId &&
                button("Skill Player " + slot).transform.Find("Image").gameObject.activeInHierarchy &&
                button("Selected Skill Action").IsInteractable(),
                "Return to the owner, preview the appended copy and keep the surviving pick.");
            press("Selected Skill Action");
            foreach (var step in capture("ReplacementEquipped")) yield return step;
            require(draft.PlayerPicks[slot].Value.SkillIndex == skills.Count && !button("Selected Skill Action").IsInteractable(),
                "Equip the new copy, not the first one with the same effect.");
        }

        private IEnumerable InspectParkedResearch(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var draft = league.PreparedMobaDraft;
            press("Return To Club");
            yield return null;
            require(draft != null && draft.IsComplete && !home.IsMobaMatchRunning &&
                league.PreparedMobaDraft == draft, "Park the completed draft without changing its picks.");

            // Two results for the same starter. Claim the newer one directly, then review the older one at capacity.
            var model = league.MobaResearch;
            require(model.Projects.Count == 0, "This sample requires a fresh research ledger.");
            var first = Enumerable.Range(0, draft.PlayerPicks.Count)
                .Where(i => model.SkillTypes(draft.PlayerPicks[i].Value.HeroId).Count > 0)
                .OrderByDescending(i => model.SkillTypes(draft.PlayerPicks[i].Value.HeroId).Count > 1)
                .ThenBy(i => league.PlayerTeam.Members[i].Draft.Development.Capacity).First();
            var pick = draft.PlayerPicks[first].Value;
            var hero = league.DevelopmentRules.GetChampion(pick.HeroId);
            int role = Enumerable.Range(1, 6).First(i => hero.Roles.Contains(LegacyOpeningCommunication.TrainingRole(i)));
            var targets = new[] { -role, pick.HeroId };
            var start = home.CurrentDate.AddDays(-targets.Length * Research.Days(1));
            require(start >= league.OpeningDate, "Allow enough time for two research projects.");
            model.Restore(null, start);
            foreach (int target in targets)
            {
                var types = model.SkillTypes(target);
                string type = types.FirstOrDefault(t => t != model.Projects.FirstOrDefault()?.Skill.Type) ?? types[0];
                league.Communication.AddMatchUnderstanding(pick.MemberId, target, Research.Cost(1));
                require(model.TryStart(pick.MemberId, target, type, 1, start, out var reason),
                    "Schedule a targeted skill: " + reason);
                start = model.Projects[^1].DueOn;
                model.AdvanceThrough(start);
            }
            var sample = model.Capture();
            int capacity = league.PlayerTeam.Members[first].Draft.Development.Capacity;
            require(model.SkillPoints(model.Projects[0].Skill) == 3 && model.SkillPoints(model.Projects[1].Skill) == 1 &&
                capacity >= 7, "This sample requires the original one- and three-point skills.");
            // Leave one point free and at least three removable one-point copies before the equipped slot.
            int general = (capacity - 4) / 3;
            int specific = capacity - 1 - 3 * general;
            sample.roster = new[]
            {
                new Research.SavedRoster
                {
                    member = pick.MemberId,
                    skills = Enumerable.Repeat(sample.projects[1].skill, specific)
                        .Concat(Enumerable.Repeat(sample.projects[0].skill, general)).ToArray()
                }
            };
            model.Restore(sample, home.CurrentDate);
            draft.RefreshPlayerSkills(pick.MemberId);
            draft.SetPlayerSkill(first, 1);
            var result = model.Projects[^1];
            require(model.LearnBlocker(result.Id).Length == 0 && model.HasPending, "Prepare a claimable result.");
            var email = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
            ClickStandalone(email.GetComponentInChildren<Button>());
            yield return null;
            var mail = home.GetComponentInChildren<LegacyOpeningMailbox>();
            var row = mail.ResultRow(false, result.Id);
            ScrollTo(row);
            yield return null;
            ClickStandalone(row.GetComponent<Button>());
            foreach (var step in capture("Ready")) yield return step;
            press("Acknowledge Social Mail");
            yield return null;
            int index = league.PlayerTeam.Members[first].Draft.Development.Skills.Count;
            require(result.Status == Research.State.Learned && draft.CanEquipFromResearch(first, pick.MemberId, index),
                "The newly learned skill must be available in the parked draft.");
            press("View MOBA Research From Mail");
            foreach (var step in capture("Owner")) yield return step;
            var select = button("Review Skill " + (index - 1));
            require(select != null, "Find the new skill for the selected player.");
            foreach (var step in InspectLearnedSkill(select, capture, require, "Hint")) yield return step;
            ClickStandalone(select);
            foreach (var step in capture("Selected")) yield return step;
            var choice = button("Selected Skill Action");
            require(choice != null && choice.IsInteractable() && button("Equip Research Skill") == null &&
                draft.PlayerPicks[first].Value.SkillIndex != index, "Select on the original page without replacing yet.");
            press("Selected Skill Action");
            foreach (var step in capture("Equipped")) yield return step;
            require(!choice.IsInteractable() && draft.PlayerPicks[first].Value.SkillIndex == index &&
                choice.GetComponentInChildren<Text>().text.StartsWith(LegacyTitleGameSettings.Localize("已装备", "Equipped"),
                    StringComparison.Ordinal),
                "Switch the equipped skill exactly once.");
            var stored = recoverySave.Load();
            require(stored.draftAtHome && stored.draft.playerSkills[first] == index &&
                stored.draft.playerHeroes[first] == pick.HeroId, "Record the parked pick and its one-based skill.");
            press("Close MOBA Research");
            yield return null;
            require(mail.ResultRow(false, result.Id).gameObject.activeInHierarchy &&
                button("View MOBA Research From Mail") != null && button("Make Room From Research Mail") == null,
                "Closing the overview must return to the original letter without offering a second claim.");
            press("Close Mailbox");
            yield return null;

            var older = model.Projects[0];
            require(model.CanMakeRoom(older), "Claiming the newer result must fill the player's capacity.");
            var training = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "training");
            ClickStandalone(training.GetComponentInChildren<Button>());
            yield return null;
            press("Open MOBA Skill Research");
            yield return null;
            foreach (var step in InspectResearchRankings(button, capture, require)) yield return step;
            foreach (var step in InspectProjectReplacement(first, older, press, button, capture, require))
                yield return step;
            index = league.PlayerTeam.Members[first].Draft.Development.Skills.Count;
            stored = recoverySave.Load();
            var restored = stored.Restore();
            var restoredDraft = LegacyOpeningMobaDraft.RestoreCompleted(restored.League, restored.Day, stored.draft);
            var restoredPick = restoredDraft.PlayerPicks[first].Value;
            require(stored.draftAtHome && restoredPick.MemberId == pick.MemberId && restoredPick.HeroId == pick.HeroId &&
                restoredPick.SkillIndex == index && restoredPick.SkillEffectId == older.Skill.EffectId &&
                restored.League.PlayerTeam.Members[first].Draft.Development.Skills.SequenceEqual(
                    league.PlayerTeam.Members[first].Draft.Development.Skills) &&
                restored.League.MobaResearch.Projects.Count == 2 &&
                restored.League.MobaResearch.Projects.All(project => project.Status == Research.State.Learned),
                "Restore both results, the exact inventory and the explicitly equipped copy.");
            press("Close MOBA Research");
            yield return null;
            // A parked lineup is locked for transfers but the identity editor stays available.
            int memberId = league.AllPlayerMembers.First().Id;
            press("Inspect Trainee 0");
            yield return null;
            ClickStandalone(home.GetComponentInChildren<LegacyOpeningPlayerDetail>()
                .GetComponentsInChildren<Button>().Single(item => item.name == "editBtn"));
            yield return new WaitForSecondsRealtime(.25f);
            const string nickname = "WWWW WWWWW";
            var edit = home.GetComponentInChildren<LegacyOpeningPlayerEditView>();
            edit.GetComponentsInChildren<TMPro.TMP_InputField>().Single(input => input.name == "NickNameInput").text = nickname;
            ClickStandalone(edit.GetComponentsInChildren<LegacyOpeningEditPortrait>()[2].GetComponent<Button>());
            press("Apply Player Identity");
            foreach (var step in capture("EditedStarter")) yield return step;
            var edited = league.PlayerTeam.Members.Single(member => member.Id == memberId).Draft.PlayerIdentity;
            require(edited.Nickname == nickname && edited.CustomFigure == "11.png", "Apply the parked starter's name and portrait.");
            press("Close Club Training");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            foreach (var step in capture("Resumed")) yield return step;
            var input = draft.CreateMatchInput(1).Player.Starters;
            var starter = input[first];
            var updated = input.Single(member => member.MemberId == memberId);
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var rows = board.transform.Find("UIBanPickNew/Blue").GetComponentsInChildren<LegacyOpeningMobaDraftRow>();
            var starterRow = rows.Single(item => item.name == ((int)updated.Lane).ToString(System.Globalization.CultureInfo.InvariantCulture));
            var nameLabel = starterRow.transform.Find("Member/Head/name").GetComponent<Text>();
            var head = starterRow.GetComponentInChildren<LegacyRosterFaceView>().GetComponentsInChildren<Image>()
                .Single(image => image.name == "head");
            require(updated.Nickname == nickname && updated.CustomFigure == edited.CustomFigure &&
                nameLabel.text == nickname && nameLabel.cachedTextGenerator.lineCount == 1 &&
                head.sprite == LegacyRosterPortraits.ResolvePlayer(edited.CustomFigure),
                $"Show the same edited starter on the returned board and in the match: {nameLabel.text} / {updated.Nickname}.");

            require(league.PreparedMobaDraft == draft && button("BtnPass") != null && starter.MemberId == pick.MemberId &&
                starter.SkillIndex == index && starter.SelectedSkillEffectId == older.Skill.EffectId,
                "Pass the chosen effect to the same starter without rerunning the draft.");
        }
    }
}
#endif
