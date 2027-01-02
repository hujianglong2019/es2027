#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        // Keep both complaint tracks in the test slot. The advice panel must filter non-waiting
        // events and use the same ordering as the two rows in the relationship window.
        private static void PrepareAdvicePriority(LegacyOpeningTeamRelations.Saved saved, LegacyOpeningLeague team, DateTime day)
        {
            var members = team.AllPlayerMembers.Take(5).ToArray();
            var players = saved.players.ToDictionary(p => p.memberId);
            saved.salaryConcerns = new LegacyOpeningTeamRelations.SalaryConcern[members.Length];
            int[] salaryDays = { 0, 6, 12, 1, 44 };
            int[] lineupDays = { 7, 0, 44, 44, 0 };
            for (int i = 0; i < members.Length; i++)
            {
                int id = members[i].Id;
                if (!players.TryGetValue(id, out var entry))
                    entry = new LegacyOpeningTeamRelations.PlayerEntry
                    {
                        memberId = id, emotion = LegacyOpeningTeamRelations.EmotionState.Calm
                    };
                entry.concern = LegacyOpeningTeamRelations.Concern.Appearance;
                entry.appearanceComplaintTicks = day.Ticks;
                entry.appearancePending = i == 4;
                entry.appearancePromise = lineupDays[i] > 0;
                entry.waitingUntilTicks = lineupDays[i] > 0 ? day.AddDays(lineupDays[i]).Ticks : 0;
                entry.discontentUntilTicks = day.AddDays(60).Ticks;
                if (i == 2)
                {
                    // This is the advice card opened below. Preserve both conversations above three timed effects.
                    entry.promotionMoodUntilTicks = day.AddDays(3).Ticks;
                    entry.matchMood = -1;
                    entry.matchMoodUntilTicks = day.AddDays(1).Ticks;
                    entry.emotion = LegacyOpeningTeamRelations.EmotionState.Low;
                    entry.moodUntilTicks = day.AddDays(4).Ticks;
                }
                players[id] = entry;
                saved.salaryConcerns[i] = new LegacyOpeningTeamRelations.SalaryConcern
                {
                    memberId = id, complainedTicks = day.Ticks, cooldownTicks = day.Ticks, demand = 2500,
                    waitingTicks = salaryDays[i] > 0 ? day.AddDays(salaryDays[i]).Ticks : 0
                };
            }
            saved.players = players.Values.OrderBy(p => p.memberId).ToArray();
        }

        private IEnumerable InspectAdvicePriority(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var ids = league.AllPlayerMembers.Take(5).Select(member => member.Id).ToArray();
            int[] days = { 7, 6, 12, 1, 44 };
            long funds = league.Balance;
            yield return null;
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < ids.Length; i++)
            {
                int id = ids[i];
                var kind = i == 0 ? LegacyOpeningTeamRelations.Concern.Appearance : LegacyOpeningTeamRelations.Concern.Salary;
                require(league.TeamRelations.WaitingAdvice(id) == (kind, days[i]), "First waiting event for slot " + i);
                if (i == 4)
                    require(button("Advice Dialogue " + id) != null && button("Advice Concern " + id) == null,
                        "A pending reply must take priority over an active promise.");
                else
                    CheckDays(i);
            }
            foreach (var step in capture("Waiting")) yield return step;
            press("Advice Concern " + ids[2]);
            foreach (var step in capture("Relations")) yield return step;
            require(button("Discuss Player Salary Again") != null && button("Discuss Player Lineup Again") != null,
                "Both waiting events must remain accessible.");
            const string toggle = "Toggle Player Salary Emotion";
            var scroll = button(toggle).transform.parent.Find("Items").GetComponent<ScrollRect>();
            Transform[] Rows() => scroll.content.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy).ToArray();
            var rows = Rows();
            require(rows.Length == 5 && rows.Skip(2).Select(t => t.name).SequenceEqual(new[]
                { "Promotion Emotion Item", "Match Emotion Item", "Personal Emotion Item" }) &&
                rows.Skip(2).All(t => !t.GetComponentInChildren<Button>().IsInteractable()) &&
                rows[3].Find("Content/Time").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("1 天", "1 day") &&
                button("Discuss Player Salary Again").IsInteractable() && scroll.isActiveAndEnabled,
                "List both concerns first and keep the three timed effects read-only, including a last-day loss.");
            var viewport = scroll.viewport;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(scroll.GetComponentInParent<Canvas>().worldCamera,
                    viewport.TransformPoint(viewport.rect.center)),
                scrollDelta = Vector2.down * 12
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler)
                == scroll.gameObject, "Scroll the visible mood panel without zooming the relationship graph.");
            foreach (var step in capture("MoodEffects")) yield return step;
            var last = rows[4].Find("Content");
            require(scroll.verticalNormalizedPosition < .01f && viewport.rect.Contains(viewport.InverseTransformPoint(last.position)) &&
                last.GetComponent<Text>().text == LegacyTitleGameSettings.Localize("代言让我心情不佳。", "Feeling low after an endorsement.") &&
                last.Find("Time").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("4 天", "4 days"),
                "Reach the endorsement at the bottom with its own deadline.");
            press(toggle);
            yield return null;
            require(Rows().Length == 0 && button("Discuss Player Salary Again") == null, "Fold the entire emotion list.");
            press(toggle);
            yield return null;
            require(Rows().SequenceEqual(rows) && scroll.content.anchoredPosition.y < .01f,
                "Expanding must reuse each row once and return to the conversations.");
            press("Team Relation Member 0");
            yield return null;
            require(Rows().Length == 2, "Changing focus must clear all three effects.");
            press("Team Relation Member 2");
            yield return null;
            require(Rows().SequenceEqual(rows) && button("Discuss Player Salary Again").IsInteractable(),
                "Re-selecting the player must restore the same effects and salary conversation.");
            press("Close Team Relations");
            yield return null;
            press("Advice Dialogue " + ids[4]);
            float deadline = Time.realtimeSinceStartup + 12;
            while (button("Player Dialogue Reply 1") == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            foreach (var step in capture("Reply")) yield return step;
            press("Player Dialogue Reply 1");
            deadline = Time.realtimeSinceStartup + 12;
            while (button("Confirm Player Dialogue") == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            foreach (var step in capture("Decision")) yield return step;
            press("Confirm Player Dialogue");
            yield return null;
            if (button("Close Team Member") != null)
                press("Close Team Member");
            yield return null;
            yield return null;
            foreach (var step in capture("AfterReply")) yield return step;
            for (int i = 0; i < ids.Length; i++)
                CheckDays(i);
            require(league.Balance == funds && button("Advice Dialogue " + ids[4]) == null,
                "Returning to advice must consume only that reply, without awarding a raise.");

            void CheckDays(int i)
            {
                var card = button("Advice Concern " + ids[i]);
                require(card != null && card.IsInteractable(), "Missing waiting card " + i);
                var label = card.transform.Find("Anim/bg/Tip/Msg").GetComponent<Text>();
                string expected = LegacyTitleGameSettings.Localize(days[i] + "天", days[i] == 1 ? "1 day" : days[i] + " days");
                require(label.text == expected && label.cachedTextGenerator.characterCountVisible >= expected.Length,
                    "Visible advice day count " + expected + " for slot " + i);
            }
        }

        private static int InspectRankLevel(string phase) => phase switch
        {
            "Rank2" => 2,
            "Rank3" => 3,
            "Rank10" or "RankReload" => 10,
            _ => 0
        };

        private static void PrepareRelationship(string path, int level)
        {
            var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(path));
            // Friday at noon, after the last invitation. The next visit is available in the training room.
            input.calendar.npcRelations = new[] { new LegacyPlayerCareer.NpcRelation
                { npc = 21, level = level - 1, points = 100, invitedThrough = level - 1 } };
            File.WriteAllText(path, JsonUtility.ToJson(input));
        }

        private IEnumerable InspectRank(string phase, LegacyPlayerCareer career, string path, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const int npc = 21;
            int target = InspectRankLevel(phase);
            bool resume = phase == "RankReload";
            string original = File.ReadAllText(path);
            string tag = LegacyTitleGameSettings.Localize("成长梳理", "Taking Stock");
            void CheckRank()
            {
                var state = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(path));
                require(state.calendar.npcRanks.Count(rank => rank.npc == npc && rank.level == target) == 1 &&
                    state.calendar.npcRelations.Single(r => r.npc == npc).level == target,
                    "Store exactly one rank increase across confirmation and reload.");
            }
            require(career != null && career.Date == new DateTime(2017, 4, 14), "Open the noon relationship sample.");
            if (!resume)
            {
                press("Open Career Menu");
                yield return new WaitForSecondsRealtime(.6f);
                press("Open Career Relationships");
                yield return new WaitForSecondsRealtime(.6f);
                press("Career Contact 21");
                foreach (var step in capture("Relationships")) yield return step;
                require(button("Career Contact 21").transform.Find("Konwn/Name").GetComponent<Text>().text == tag &&
                    button("Travel to Career Contact").IsInteractable(), "A known visitor must offer travel at this hour.");
                var first = button("Career Relationship Reward 1").transform.Find("Desc").GetComponent<Text>();
                require(first.text.Contains(LegacyTitleGameSettings.Localize("基础伤害 50 + 英雄总攻击 × 法师技能",
                    "Base damage 50 + (AD + AP) × Mage score")) &&
                    first.cachedTextGenerator.characterCountVisible >= first.text.Length,
                    "Read the earned area damage formula before selecting a preview hero.");
                if (target == 10)
                {
                    var list = button("Career Relationship Reward 1").GetComponentInParent<ScrollRect>();
                    list.verticalNormalizedPosition = 0;
                    foreach (var step in capture("Rewards")) yield return step;
                    require(button("Career Relationship Reward 9") != null &&
                        button("Career Relationship Reward 10") == null, "List earned rewards only.");
                }
                press("Travel to Career Contact");
                foreach (var step in capture("Visit")) yield return step;
                require(original == File.ReadAllText(path), "Travel alone must not spend the noon slot.");
                var visitor = GetComponentsInChildren<Button>().Single(b =>
                    b.name.StartsWith("Talk to Career NPC ", StringComparison.Ordinal) &&
                    b.GetComponentInChildren<Text>().text == career.NpcName(npc));
                press(visitor.name);
                foreach (var step in capture("Talk")) yield return step;
                require(career.InNpcDialogue, "Enter the visitor's conversation.");
                bool sawChoice = false;
                for (int page = 0; page < 120 && career.InNpcDialogue && career.PendingRelationshipLevel == 0; page++)
                {
                    bool choice = button("Career Outing Choice 0") != null;
                    if (choice && !sawChoice)
                    {
                        foreach (var step in capture("Accept")) yield return step;
                        sawChoice = true;
                    }
                    press(choice ? "Career Outing Choice 0" : "Advance Free Time Dialogue");
                    yield return null;
                }
                require(sawChoice, "The visit should include a decision.");
            }
            require(career.PendingRelationshipActor?.id == npc && career.PendingRelationshipLevel == target,
                "Open the saved rank receipt after the authored conversation.");
            CheckRank();
            yield return new WaitForSecondsRealtime(1.5f);
            foreach (var step in capture("Receipt")) yield return step;
            var panel = GetComponentsInChildren<Transform>().Single(t => t.name == "Original Career Relationship Result");
            var reward = panel.Find("Content/GetTalent");
            require(panel.Find("Content/LevelUp/Tag/Text (5)").GetComponent<Text>().text == tag &&
                reward.gameObject.activeInHierarchy && reward.GetComponent<CanvasGroup>().alpha == 1 &&
                !string.IsNullOrEmpty(reward.Find("Text (2)").GetComponent<Text>().text) &&
                reward.Find("Text (1)").gameObject.activeSelf == (target != 2),
                "Show the earned attribute, skill effect or talent.");
            if (target == 10)
            {
                var detail = reward.Find("Text (3)").GetComponent<Text>();
                require(detail.text.Contains(LegacyTitleGameSettings.Localize("射手技能 × 0.3", "Marksman score × 0.3")) &&
                    detail.text.Contains(LegacyTitleGameSettings.Localize("自身物攻 +20%，持续 20 回合", "Self AD +20% for 20 turns")) &&
                    detail.cachedTextGenerator.characterCountVisible >= detail.text.Length,
                    "Show both the marksman damage coefficient and caster buff on the original and resumed rank receipt.");
            }
            if (phase == "Rank10")
                yield break;
            if (resume)
                require(original == File.ReadAllText(path), "Restoring the receipt must not apply the reward twice.");
            press("Advance Free Time Dialogue");
            yield return null;
            require(career.PendingRelationshipLevel == 0 && !panel.gameObject.activeInHierarchy, "Close the receipt.");
            for (int i = 0; i < 20 && career.InNpcDialogue; i++)
            {
                press(button("Career Outing Choice 0") != null ? "Career Outing Choice 0" : "Advance Free Time Dialogue");
                yield return null;
            }
            foreach (var step in capture("Continue")) yield return step;
            require(!career.InNpcDialogue && !career.IsNoonFreeTime, "Consume one visit and continue the schedule.");
            CheckRank();
        }
    }
}
#endif
