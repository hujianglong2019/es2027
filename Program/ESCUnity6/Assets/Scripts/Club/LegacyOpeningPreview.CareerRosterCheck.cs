#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectCareerRoster(LegacyPlayerCareer career, string path, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string original = File.ReadAllText(path);
            Text Nick() => GetComponentsInChildren<Text>().Single(t => t.name == "Player Career Coach Scout Nickname");
            void Complete(Text value, string text)
            {
                require(value.text == text && value.cachedTextGenerator.characterCountVisible >= text.Length,
                    "Show the entire player or team identity in " + value.name);
            }
            Button Hero() => GetComponentsInChildren<Button>().First(b =>
                b.name.StartsWith("Player Career Coach Scout Hero ", StringComparison.Ordinal));
            var pointer = new PointerEventData(EventSystem.current);
            bool english = LegacyTitleGameSettings.English;
            var keywords = english
                ? new[] { "duels", "teamfights", "gold", "gank", "quickly", "talents", "Stress" }
                : new[] { "一对一", "团战", "金币", "撤退", "行动速度", "天赋", "压力" };
            (GameObject Target, GameObject Popup) HoverAbility(int index)
            {
                var sheet = Nick().transform.parent.parent;
                string field = index < 5 ? $"Ability/txt_abilityName{index + 1}" : index == 5 ? "SpiritLimit" : "StressLimit";
                var source = (RectTransform)sheet.Find("AbilityPanel/" + field);
                var camera = sheet.GetComponentInParent<Canvas>().worldCamera;
                pointer.position = RectTransformUtility.WorldToScreenPoint(camera, source.TransformPoint(source.rect.center));
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && hits[0].gameObject == source.gameObject, "Unreachable member stat " + field);
                ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Canvas.ForceUpdateCanvases();
                var popup = (RectTransform)sheet.Find("Career Roster Ability Hint");
                var text = popup.Find("content/content").GetComponent<Text>();
                require(text.isActiveAndEnabled && text.text.Contains(keywords[index]) &&
                    text.cachedTextGenerator.characterCountVisible >= text.text.Length &&
                    popup.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                    !RectTransformUtility.RectangleContainsScreenPoint(popup, pointer.position, camera),
                    "Show the full localized explanation away from " + field);
                if (index >= 5)
                {
                    var lowerEdge = source.InverseTransformPoint(popup.TransformPoint(popup.rect.min));
                    require(lowerEdge.y >= source.rect.yMax, "Condition hints must leave both values visible.");
                }
                return (source.gameObject, popup.gameObject);
            }
            RectTransform HoverSkill(LegacyPlayerCareerDraftRules.DraftSkill[] known)
            {
                Canvas.ForceUpdateCanvases();
                var row = Hero();
                var skill = (RectTransform)row.transform.Find("Skill/Hint");
                var camera = row.GetComponentInParent<Canvas>().worldCamera;
                pointer.position = RectTransformUtility.WorldToScreenPoint(camera, skill.TransformPoint(skill.rect.center));
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && hits[0].gameObject == skill.gameObject &&
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(skill.gameObject) == row.gameObject &&
                    ExecuteEvents.GetEventHandler<IScrollHandler>(skill.gameObject) == row.GetComponentInParent<ScrollRect>().gameObject,
                    "Reach the skill without taking clicks or scrolling away from the hero pool.");
                ExecuteEvents.Execute(skill.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Canvas.ForceUpdateCanvases();
                var window = GetComponentsInChildren<RectTransform>().Single(t => t.name == "Career Roster Skill Tooltip");
                var detail = window.Find("ContentDesc/Desc").GetComponent<Text>();
                int hero = int.Parse(row.name.Substring("Player Career Coach Scout Hero ".Length));
                var learned = LegacyPlayerCareerDraftRules.PreviewPool(null, known)[hero];
                var action = LegacyPlayerCareer.ResearchRules.attacks.Single(a => a.id == learned.id);
                var effect = LegacyPlayerCareer.ResearchRules.effects.FirstOrDefault(e => e.id == learned.effect);
                require(detail.cachedTextGenerator.characterCountVisible > 0 && detail.text.Contains(action.DisplayDescription) &&
                    (effect == null || detail.text.Contains(effect.DisplayName)) &&
                    !RectTransformUtility.RectangleContainsScreenPoint(window, pointer.position, camera) &&
                    window.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
                    "Show the learned attack and its own effect beside the selected hero.");
                return window;
            }
            press("Back to Free Time Map");
            yield return null;
            press("Career Map Site 5");
            yield return new WaitForSecondsRealtime(.6f);
            require(career.TryNextFreeTimeMatch(out _, out var opponent) && !string.IsNullOrEmpty(opponent.title),
                "The roster fixture must have an upcoming opponent.");
            press("Exit Career Free Time");
            foreach (var step in capture("ScheduleScout")) yield return step;
            const string scout = "Open Career Schedule Opponent";
            var inspect = button(scout);
            Complete(inspect.GetComponentInChildren<Text>(), english ? "Scout" : "查看对手");
            var crest = inspect.transform.parent.Find("Club2");
            Complete(crest.Find("name2").GetComponent<Text>(), opponent.name);
            ClickStandalone(crest.GetComponent<Button>());
            foreach (var step in capture("ScheduleOpponent")) yield return step;
            Complete(Nick(), opponent.opponents[0].nickname);
            require(button("Open Career Member Bag") == null, "Do not allow feeding a scheduled opponent.");
            press("Previous Player Career Coach Scout Member");
            yield return null;
            Complete(Nick(), opponent.opponents.Last().nickname);
            press("Close Player Career Coach Scout");
            yield return null;
            press(scout);
            yield return null;
            Complete(Nick(), opponent.opponents[0].nickname);
            playerCareer.ExitPracticeMatch();
            yield return null;
            require(button(scout) == inspect && button("Exit Career Free Time") == null &&
                File.ReadAllText(path) == original, "Both opponent links must return to the same schedule without writing.");
            press("Open Player Career Free Time");
            yield return new WaitForSecondsRealtime(.6f);
            require(button("Use Original Player Career Computer") != null, "Resume the dorm after scouting.");
            foreach (var step in capture("Next")) yield return step;
            var card = button("Open Career Next Match");
            require(card != null && card.GetComponent<CanvasGroup>().alpha == 1 &&
                ((RectTransform)card.transform).anchoredPosition == Vector2.zero, "Show the complete fixture card.");
            press("Open Career Next Match");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("Opponent")) yield return step;
            string first = Nick().text;
            require(button("Open Career Member Bag") == null, "Never offer food to an opponent.");
            for (int i = 0; i < keywords.Length; i++)
            {
                var help = HoverAbility(i);
                if (i == 3)
                    foreach (var step in capture("AwarenessHint")) yield return step;
                ExecuteEvents.Execute(help.Target, pointer, ExecuteEvents.pointerExitHandler);
                require(!help.Popup.activeSelf && Nick().text == first, "Leave the stat hint on the same opponent.");
            }
            var rival = LegacyPlayerCareer.CoachScoutRole(opponent.id, opponent.opponents[0].role);
            var preview = HoverSkill(rival.skills);
            foreach (var step in capture("ScoutSkill")) yield return step;
            ExecuteEvents.Execute(Hero().transform.Find("Skill/Hint").gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!preview.gameObject.activeSelf, "Clear the roster tooltip on pointer exit.");
            HoverSkill(rival.skills);
            press("Next Player Career Coach Scout Member");
            require(!preview.gameObject.activeSelf, "Never carry the previous member's skill into a new profile.");
            foreach (var step in capture("NextOpponent")) yield return step;
            require(first != Nick().text, "Show a different opponent.");
            press("Open Player Career Coach Scout Talents");
            foreach (var step in capture("Talent")) yield return step;
            press("Open Player Career Coach Scout Heroes");
            foreach (var step in capture("Heroes")) yield return step;
            var stressHelp = HoverAbility(6);
            press("Previous Player Career Coach Scout Member");
            yield return null;
            require(first == Nick().text && !stressHelp.Popup.activeSelf, "Restore the first opponent without the stress hint.");
            int selectedHero = int.Parse(Hero().name.Substring("Player Career Coach Scout Hero ".Length));
            press(Hero().name);
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("AwayPool")) yield return step;
            require(button("Manage Career Member Skills") == null &&
                button("Inspect Career Member Hero") != null, "Rival skills are view-only.");
            var activePool = GetComponentsInChildren<Transform>().Single(t => t.name == "Career Member Hero Pool");
            var activeSkill = activePool.GetComponentsInChildren<LegacyCareerHeroPointer>()
                .First(t => t.name.StartsWith("Career Member Skill ", StringComparison.Ordinal));
            activeSkill.OnPointerEnter(pointer);
            foreach (var step in capture("SkillHint")) yield return step;
            var hint = activePool.Find("Career Member Skill Tooltip");
            require(hint != null && hint.gameObject.activeInHierarchy &&
                hint.Find("ContentDesc/Desc").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0,
                "Hovering a learned skill shows its description.");
            activeSkill.OnPointerExit(pointer);
            require(!hint.gameObject.activeSelf, "Clear the hover detail when leaving the skill.");
            const string memberCard = "Choose Career Member Hero ";
            int adjacent = selectedHero + 1;
            var other = button(memberCard + adjacent);
            var profile = CheckPickerHint(other, adjacent, require);
            var chosenName = activePool.Find("Detail/Hero/Name").GetComponent<Text>();
            Complete(profile.Find("Name").GetComponent<Text>(), other.transform.parent.Find("Name").GetComponent<Text>().text);
            Complete(chosenName, button(memberCard + selectedHero).transform.parent.Find("Name").GetComponent<Text>().text);
            require(activeSkill.gameObject.activeInHierarchy && !hint.gameObject.activeSelf &&
                ExecuteEvents.GetEventHandler<IScrollHandler>(other.gameObject) == activePool.Find("Pool/Heros").gameObject,
                "Compare another hero without replacing the selected skills or blocking the hero grid.");
            foreach (var step in capture("HeroHint")) yield return step;
            press("Inspect Career Member Hero");
            foreach (var step in capture("Inspect")) yield return step;
            require(!profile.gameObject.activeSelf, "Close the pool preview when entering the catalog.");
            press("Next Career Catalog Hero");
            foreach (var step in capture("NextHero")) yield return step;
            press("Back from Career Hero Catalog");
            yield return new WaitForSecondsRealtime(.6f);
            require(CheckPickerHint(other, adjacent, require) == profile, "Reuse the hero preview after leaving the catalog.");
            ClickStandalone(other, PointerEventData.InputButton.Right);
            yield return null;
            require(!profile.gameObject.activeSelf && button("Back from Career Hero Catalog") != null,
                "Right-click the previewed hero through the nonblocking hint.");
            press("Back from Career Hero Catalog");
            yield return new WaitForSecondsRealtime(.6f);
            Complete(chosenName, other.transform.parent.Find("Name").GetComponent<Text>().text);
            CheckPickerHint(other, adjacent, require);
            IEnumerable Pick(string name, int value)
            {
                var menu = activePool.Find("Pool/" + name).GetComponent<Dropdown>();
                ClickStandalone(menu);
                yield return null;
                foreach (var step in capture(name + value)) yield return step;
                ClickStandalone(menu.GetComponentsInChildren<Toggle>()[value]);
                for (int i = 0; i < 60 && menu.transform.Find("Dropdown List") != null; i++) yield return null;
                require(menu.value == value, "Change the visible " + name + " option.");
            }
            foreach (var step in Pick("Sort", 1)) yield return step;
            require(!profile.gameObject.activeSelf, "Do not leave a preview pinned to a hero after sorting.");
            foreach (var step in Pick("Filter", 1)) yield return step;
            require(button("Choose Career Member Hero -1") != null, "Always retain common roles when filtering by mastery.");
            foreach (var step in Pick("Filter", 0)) yield return step;
            press("Filter Career Member Role 1");
            foreach (var step in capture("Fighters")) yield return step;
            require(button("Choose Career Member Hero -1") != null && button("Choose Career Member Hero -2") == null,
                "Keep only the selected common role when filtering.");
            press("Choose Career Member Hero -1");
            foreach (var step in capture("Common")) yield return step;
            ExecuteEvents.Execute(button(memberCard + "-1").gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            require(button("Inspect Career Member Hero") == null && !profile.gameObject.activeSelf,
                "A common role has no single-hero detail or hover preview.");
            press("Close Career Member Heroes");
            yield return null;
            require(Nick().text == first, "Back to the same opponent.");
            press("Close Player Career Coach Scout");
            yield return null;
            press("Open Career Menu");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("Status")) yield return step;
            var status = GetComponentsInChildren<Transform>().Single(t => t.name == "Career Player Status")
                .Find("StatusPanel");
            Text Label(string path) => status.Find(path).GetComponent<Text>();
            var heading = Label("NextMatchDetail/title");
            Complete(heading, (english ? "Opponent · " : "对手头衔 · ") +
                LegacyPlayerCareerView.CompetitionTitle(opponent.title));
            var salary = Label("SNS/Bg/Text (1)");
            Complete(salary, english ? "Salary bonus" : "工资加成");
            Complete(Label("SNS/CurrentFans"), career.CareerFans.ToString());
            var effect = Label("SNS/CurrentEffect");
            int bonus = (career.CareerSocialLevel - 1) * 100;
            Complete(effect, bonus > 0 ? $"+{bonus}G" : english ? "None" : "无");
            var r = salary.rectTransform;
            require(heading.cachedTextGenerator.lineCount == 1 && salary.cachedTextGenerator.lineCount == 1 &&
                r.anchoredPosition.x + r.rect.xMin >= -190 &&
                r.anchoredPosition.x + r.rect.xMax < effect.rectTransform.anchoredPosition.x + effect.rectTransform.rect.xMin,
                "Keep the salary label off the clipped corner and out of the bonus value.");
            press("Open Career Status Details");
            foreach (var step in capture("Self")) yield return step;
            var nickname = Nick();
            Complete(nickname, career.PlayerNickname);
            Complete(nickname.transform.parent.Find("Name").GetComponent<Text>(), career.PlayerName);
            Complete(nickname.transform.parent.Find("Player Career Coach Scout Club").GetComponent<Text>(), career.TeamName);
            var spiritHelp = HoverAbility(5);
            foreach (var step in capture("SpiritHint")) yield return step;
            ExecuteEvents.Execute(spiritHelp.Target, pointer, ExecuteEvents.pointerExitHandler);
            press("Open Career Member Bag");
            foreach (var step in capture("Bag")) yield return step;
            press("Close Career Goods");
            yield return null;
            var homePreview = HoverSkill(career.TeamMemberSkills(0));
            press(Hero().name);
            require(!homePreview.gameObject.activeSelf, "Open the hero pool through the hovered skill and close its hint.");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("HomePool")) yield return step;
            press("Manage Career Member Skills");
            foreach (var step in capture("Manage")) yield return step;
            int index = career.ResearchDraftSkills.First().index;
            press("Select Player Career Learned Skill " + index);
            yield return null;
            press("Forget Selected Player Career Skill");
            foreach (var step in capture("Question")) yield return step;
            press("Cancel Forget Player Career Skill");
            yield return null;
            require(File.ReadAllText(path) == original, "Browsing and declining must not change the save.");
            press("Forget Selected Player Career Skill");
            yield return null;
            press("Confirm Forget Player Career Skill");
            foreach (var step in capture("Forgotten")) yield return step;
            var slot = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(item => item.Store.FileName == Path.GetFileName(path));
            var saved = slot.Store.Load();
            var loaded = new LegacyPlayerCareer(slot.Store, saved);
            require(loaded.ResearchDraftSkills.All(skill => skill.index != index) && loaded.IsNoonFreeTime &&
                loaded.Money == career.Money && loaded.Date == career.Date, "Reload the changed skill set without advancing time.");
            string changed = File.ReadAllText(path);
            press("Close Player Career Skill Manage");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("Updated")) yield return step;
            press("Close Career Member Heroes");
            yield return null;
            press("Close Player Career Coach Scout");
            yield return new WaitForSecondsRealtime(.6f);
            press("Open Career Home Team");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("Team")) yield return step;
            var travel = (LegacyPlayerCareerFreeTimeView)typeof(LegacyPlayerCareerView).GetField("freeTime",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(playerCareer);
            var members = career.TeamMembers();
            bool Highlighted(int member) => button("Career Team Card " + member).transform.Find("Select").gameObject.activeInHierarchy;
            require(Highlighted(members.First()) && travel.TryMenuShortcut(KeyCode.UpArrow) && Highlighted(members.Last()) &&
                travel.TryMenuShortcut(KeyCode.DownArrow) && Highlighted(members.First()),
                "Cycle through the roster and wrap without opening a profile or leaving the team tab.");
            require(travel.TryMenuShortcut(KeyCode.LeftArrow) && button("Open Career Status Details") != null,
                "Left from the team list must open Status.");
            yield return null;
            require(travel.TryMenuShortcut(KeyCode.RightArrow) && button("Open Career Team Details") != null,
                "Right from Status must reopen the team list.");
            yield return null;
            require(travel.TryMenuShortcut(KeyCode.RightArrow) && button("Career Catalog Skill Help") != null &&
                button("Open Career Team Details") == null, "Right from the team list must open Heroes.");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("TeamToHeroes")) yield return step;
            press("BtnRelation");
            yield return new WaitForSecondsRealtime(.6f);
            press("BtnTeam");
            yield return new WaitForSecondsRealtime(.6f);
            require(Highlighted(members.First()) && File.ReadAllText(path) == changed,
                "Return from Relationships to the first team card without changing the save.");
            int teammate = career.TeamMembers().First(id => id > 0);
            press("Career Team Card " + teammate);
            foreach (var step in capture("Member")) yield return step;
            require(button("Open Career Member Bag") != null && !travel.TryMenuShortcut(KeyCode.LeftArrow) &&
                !travel.TryMenuShortcut(KeyCode.RightArrow), "The open teammate sheet owns the arrow keys and the food action.");
            // FreeNoon is an early Unity 6 checkpoint with no per-player scrim readings.
            // A new career uses the released roster, independently of that legacy fallback.
            require(saved.rosterVersion == 0 && saved.teamPressureVersion == 0 &&
                (saved.practiceResult.teamSpirit?.Length ?? 0) == 0, "Use the original pre-cap April fixture.");
            var fresh = new LegacyPlayerCareer(null);
            var released = fresh.TeamMemberAttributes(teammate);
            require(released.SpiritLimit == 50 && released.StressLimit == 90 &&
                fresh.FoodRecipientStats(teammate) == (0f, 50f), "New teammates must keep the released limits and zero stress.");
            foreach (int id in members)
            {
                Canvas.ForceUpdateCanvases();
                var sheet = Nick().transform.parent.parent.Find("AbilityPanel");
                var caps = loaded.TeamMemberAttributes(id);
                var values = loaded.FoodRecipientStats(id);
                if (id != 0)
                {
                    int level = loaded.SettledMemberLevel(id);
                    require(caps.SpiritLimit == 49 + level && caps.StressLimit == 50 + level &&
                        values == (0f, caps.SpiritLimit), "An old teammate must retain zero stress and the original level-based caps.");
                }
                Complete(Nick(), id == 0 ? loaded.PlayerNickname : loaded.PracticeMember(id).nickname);
                Complete(sheet.Find("SpiritLimit/SpiritLimit").GetComponent<Text>(), $"{values.Spirit:0.#}/");
                Complete(sheet.Find("SpiritLimit/SpiritLimit/SpiritCurrent").GetComponent<Text>(), $"{caps.SpiritLimit:0.#}");
                Complete(sheet.Find("StressLimit/StressLimit").GetComponent<Text>(), $"{values.Stress:0.#}/");
                Complete(sheet.Find("StressLimit/StressLimit/StressCurrent").GetComponent<Text>(), $"{caps.StressLimit:0.#}");
                if (id == 20)
                    foreach (var step in capture("MemberLimits")) yield return step;
                press("Next Player Career Coach Scout Member");
                yield return null;
            }
            require(Nick().text == loaded.PracticeMember(teammate).nickname && File.ReadAllText(path) == changed,
                "Switching through all six profiles must return to the original teammate without writing the slot.");
            press(Hero().name);
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("TeamPool")) yield return step;
            require(button("Manage Career Member Skills") == null, "Do not forget a teammate's skill.");
            press("Close Career Member Heroes");
            yield return null;
            press("Close Player Career Coach Scout");
            yield return new WaitForSecondsRealtime(.6f);
            press("Close Career Team List");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("Restored")) yield return step;
            require(button("Use Original Player Career Computer") != null && changed == File.ReadAllText(path),
                "Return to the dorm without another save.");
        }
    }
}
#endif
