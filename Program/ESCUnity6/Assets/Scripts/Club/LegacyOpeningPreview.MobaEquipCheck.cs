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
        private IEnumerable InspectLearnedSkill(Button card, Func<string, IEnumerable> capture,
            Action<bool, string> require, string label)
        {
            ScrollTo((RectTransform)card.transform);
            yield return null;
            var hint = card.GetComponent<LegacyOpeningMobaSkillHint>();
            require(hint != null, "Restore the original skill hover target.");
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture(label)) yield return step;
            var detail = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Skill Detail");
            foreach (var field in new[] { "Name", "Content", "Restraint/Kezhi/Text/Text (1)", "Restraint/Beike/Text/Text (1)" })
            {
                var text = detail.Find(field).GetComponent<Text>();
                require(text.text.Length > 0 && text.cachedTextGenerator.characterCountVisible >= text.text.Length,
                    "Visible skill " + field + ": " + text.text);
            }
            if (label == "Skill1")
                require(detail.Find("Content").GetComponent<Text>().text.Contains(LegacyTitleGameSettings.Localize(
                    "基础效果", "Base effect")), "Unassigned hero classes must include the base effect.");
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!detail.gameObject.activeInHierarchy, "Release the previous skill on exit.");
        }

        private IEnumerable InspectParkedResearch(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var draft = league.PreparedMobaDraft;
            press("Return To Club");
            yield return null;
            require(draft != null && draft.IsComplete && !home.IsMobaMatchRunning &&
                league.PreparedMobaDraft == draft, "Park the completed draft without changing its picks.");

            // In the isolated cup sample only, stage a result for a hero actually picked by the team.
            var model = league.MobaResearch;
            require(model.Projects.Count == 0, "This sample requires a fresh research ledger.");
            var first = Enumerable.Range(0, draft.PlayerPicks.Count)
                .Where(i => model.SkillTypes(draft.PlayerPicks[i].Value.HeroId).Count > 0)
                .OrderByDescending(i => draft.PlayerPicks[i].Value.SkillIndex != 0)
                .ThenByDescending(i => league.PlayerTeam.Members[i].Draft.Development.Capacity -
                    league.PlayerTeam.Members[i].Draft.Development.SkillCost).First();
            var pick = draft.PlayerPicks[first].Value;
            int runs = pick.SkillIndex == 0 ? 2 : 1;
            var start = home.CurrentDate.AddDays(-runs * Research.Days(1));
            require(start >= league.OpeningDate, "Research needs at least one prior week.");
            model.Restore(null, start);
            for (int n = 0; n < runs; n++)
            {
                var types = model.SkillTypes(pick.HeroId);
                league.Communication.AddMatchUnderstanding(pick.MemberId, pick.HeroId, Research.Cost(1));
                require(model.TryStart(pick.MemberId, pick.HeroId, types[n % types.Count], 1, start, out var reason),
                    "Schedule a targeted skill: " + reason);
                start = model.Projects[^1].DueOn;
                model.AdvanceThrough(start);
                if (n + 1 < runs)
                    require(model.TryLearn(n + 1, out _), "First skill must fill the previously empty slot.");
            }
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
            press("Close Mailbox");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            foreach (var step in capture("Resumed")) yield return step;
            var starter = draft.CreateMatchInput(1).Player.Starters[first];
            require(league.PreparedMobaDraft == draft && button("BtnPass") != null && starter.MemberId == pick.MemberId &&
                starter.SkillIndex == index && starter.SelectedSkillEffectId == result.Skill.EffectId,
                "Pass the chosen effect to the same starter without rerunning the draft.");
        }
    }
}
#endif
