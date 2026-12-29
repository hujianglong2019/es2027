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
        private IEnumerable InspectCareerSwap(LegacyPlayerCareer career, Action<string> press,
            Action<bool, string> require, Func<string, string> snapshot)
        {
            int[] Picks(LegacyPlayerCareer state) => state.PracticeDraftDecisions.Select(d => d.HeroId).ToArray();
            Transform Control(string name) => GetComponentsInChildren<Button>().Single(x => x.name == name).transform;
            var before = Picks(career);
            require(before.Length == 16 && before.Distinct().Count() == 16, "Incomplete or duplicate draft.");
            string root = Application.persistentDataPath;
            string Saved() => JsonUtility.ToJson(LegacyPlayerCareerStore.Discover(root).First().Checkpoint.Value);
            string checkpoint = Saved();
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftDuty"))) yield return frame;
            press("Player Career Preparation Tab BP");
            yield return null;
            var header = Control("Player Career Preparation Tab BP");
            require(!header.GetComponent<Button>().IsInteractable() && Control("Player Career Preparation Tab Duty").GetComponent<Button>().enabled &&
                !Control("Player Career Preparation Tab Tactic").GetComponent<Button>().enabled,
                "The BP tab is selected and only the unlocked setup stages should be accessible.");
            foreach (var frame in WaitForScreen(snapshot("DraftPicks"))) yield return frame;
            var legend = Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences");
            foreach (int source in new[] { 0, 4 })
            {
                string button = $"Exchange Player Career Hero {source}";
                var position = Control(button).position;
                press(button);
                yield return null;
                var initiator = Control($"Receive Player Career Hero {source}");
                var panel = initiator.parent.parent;
                require(panel.name == "HeroExchangePanel" && Vector3.Distance(position, panel.position) < 1,
                    "The original exchange strip must follow the selected player.");
                var pool = career.PracticeDraftPool(0, source);
                float right = -1;
                for (int i = 0; i < 5; i++)
                {
                    var card = Control($"Receive Player Career Hero {i}");
                    var icon = (RectTransform)card.Find("Hero/Icon");
                    var bounds = new Vector3[4];
                    icon.GetWorldCorners(bounds);
                    int stars = pool[career.PracticePick(0, i).HeroId]?.level ?? 0;
                    require(icon.GetComponent<Image>().sprite != null &&
                        card.Find("Hero/Level").GetComponent<Text>().text == legend.MasteryName(stars) &&
                        card.Find("Select").gameObject.activeSelf == (i == source), "Incorrect hero rank or current owner.");
                    require(bounds[0].x > right && bounds[2].x <= Screen.width && bounds[0].y >= 0 && bounds[2].y <= Screen.height,
                        $"Cropped or overlapping exchange cards at {source}/{i}: {bounds[0]} – {bounds[2]}.");
                    right = bounds[2].x;
                }
                foreach (var frame in WaitForScreen(snapshot(source == 0 ? "DraftTop" : "DraftSupport"))) yield return frame;
                if (source == 0)
                {
                    press("Receive Player Career Hero 0");
                    yield return null;
                    require(Saved() == checkpoint && Picks(career).SequenceEqual(before), "Cancelling a swap saved changes.");
                    continue;
                }
                var target = Control("Receive Player Career Hero 0");
                ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                require(panel.parent.Find("Tips").GetComponent<Text>().text.Count(c => c == '→') == 2,
                    "Both assignments must be visible before swapping.");
                foreach (var frame in WaitForScreen(snapshot("DraftPreview"))) yield return frame;
                press("Receive Player Career Hero 0");
                yield return null;
            }
            (before[6], before[14]) = (before[14], before[6]);
            var slot = LegacyPlayerCareerStore.Discover(root).First();
            var restored = new LegacyPlayerCareer(slot.Store, slot.Checkpoint.Value);
            require(Picks(career).SequenceEqual(before) && Picks(restored).SequenceEqual(before),
                "Only top and support may exchange heroes, including on reload.");
            foreach (var frame in WaitForScreen(snapshot("DraftSwapped"))) yield return frame;
            press("Player Career Preparation Tab Duty");
            yield return null;
            require(Control("Player Career Preparation Tab BP").GetComponent<Button>().IsInteractable() &&
                !Control("Player Career Preparation Tab Duty").GetComponent<Button>().IsInteractable(), "Return to the active duty stage.");
            foreach (var frame in WaitForScreen(snapshot("DraftReturn"))) yield return frame;
            string currentDuty = Saved();
            for (int side = 0; side < 2; side++)
                for (int slotIndex = 0; slotIndex < 5; slotIndex++)
                {
                    var fighter = career.PrepareCombatant(side, slotIndex, career.PracticePick(side, slotIndex).HeroId);
                    require(fighter.SpiritLimit == 50 && fighter.StressLimit == 90,
                        $"Release opening limits differ for {side}/{slotIndex}: {fighter.SpiritLimit}/{fighter.StressLimit}");
                }
            for (int i = 0; i < 5; i++)
            {
                var card = GetComponentsInChildren<Dropdown>().Single(t => t.name == $"Player Career Duty {i}").transform.parent;
                var fighter = career.PrepareCombatant(0, i, career.PracticePick(0, i).HeroId);
                string stress = $"{career.MatchOpeningStress(fighter.MemberId):0.#}/{fighter.StressLimit:0.#}";
                string spirit = $"{career.MatchOpeningSpirit(fighter.MemberId, fighter.SpiritLimit):0.#}/{fighter.SpiritLimit:0.#}";
                require(card.Find("Role/Spirit").GetComponent<Text>().text == spirit &&
                    card.Find("Role/Stress").GetComponent<Text>().text == stress &&
                    card.Find("HeroIcon/TextLevel").GetComponent<Text>().text == legend.MasteryName(career.PracticeHeroMastery(0, i)),
                    $"Duty card {i} must show current values and live limits.");
            }
            require(Saved() == currentDuty, "Looking up a combatant must not consume the next match seed.");
            Debug.Log($"Career exchange saved top {before[6]}, support {before[14]}. All 16 choices restored.");

            press("Continue Player Career Preparation");
            yield return null;
            require(career.Node.action == "PracticeTalents", "Duty selection must open the talents stage.");
            foreach (var frame in WaitForScreen(snapshot("DraftTalents"))) yield return frame;
            press("Continue Player Career Preparation");
            yield return null;
            require(career.Node.action == "PracticeTactics", "Move from talents to match tactics.");
            foreach (var frame in WaitForScreen(snapshot("DraftTactics"))) yield return frame;
            press("Start Player Career Practice Match");
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftLoading"))) yield return frame;
            while (!playerCareer.StandaloneMatchReady) yield return null;
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftField"))) yield return frame;
            var ready = Saved();
            Button[] Cards() => GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Participant ",
                StringComparison.Ordinal)).ToArray();
            // Use the normal clock, processing one second per frame up to the first encounter.
            for (int n = 0; n < 180 && Cards().Length == 0; n++)
            {
                playerCareer.AdvancePracticeMatch(1f);
                yield return null;
            }
            playerCareer.AdvancePracticeMatch(1f);
            yield return null;
            var cards = Cards();
            require(cards.Length >= 2, "Both teams must take part in the first encounter.");
            foreach (var card in cards)
            {
                int side = card.name[^3] - '1', slotIndex = card.name[^1] - '1';
                var hero = card.transform.Find("Hero");
                var rank = legend.MasteryName(career.PracticeHeroMastery(side, slotIndex));
                require(hero.Find("Level").GetComponent<Text>().text == rank &&
                    int.TryParse(card.transform.Find("lv/lv").GetComponent<Text>().text, out int level) && level > 0 &&
                    card.transform.Find("hp/img_hp").localScale.x is >= 0 and <= 1 &&
                    card.transform.Find("Statuts/Spirit/Progress/SpiritValue").localScale.x is >= 0 and <= 1 &&
                    card.transform.Find("Statuts/Stress/Progress/StressValue").localScale.y is >= 0 and <= 1,
                    "Each combatant needs separate mastery, in-match level and remaining health.");
            }
            foreach (var frame in WaitForScreen(snapshot("DraftEncounter"))) yield return frame;
            press("Compare Career Encounter");
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftCompare"))) yield return frame;
            press("Inspect Encounter Hero 0");
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftAlly"))) yield return frame;
            press("Switch Career Combatant Team");
            yield return null;
            foreach (var frame in WaitForScreen(snapshot("DraftOpponent"))) yield return frame;
            playerCareer.ExitPracticeMatch();
            yield return null;
            require(Saved() == ready, "Inspecting the first encounter must not settle a match.");
            press("Start Career Encounter");
            yield return null;
            require(playerCareer.StandaloneHasBoard && Saved() == ready, "Enter the original board before settling the match.");
            foreach (var frame in WaitForScreen(snapshot("DraftBoard"))) yield return frame;
            Debug.Log($"Practice live encounter entered for {cards.Length} participants without changing the match save.");
        }
    }
}
#endif
