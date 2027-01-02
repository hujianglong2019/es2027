#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectResearchSlots(LegacyPlayerCareer career, string save, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string original = File.ReadAllText(save);
            var before = career.ResearchDraftSkills;
            var last = before[^1];
            int knowledge = career.HeroUnderstanding(5);
            require(career.CanOpenResearch && before.Count == 6 && career.ResearchCapacity == 6 &&
                last.hero == 5 && career.Date == new DateTime(2017, 4, 28), "Use the rank-four April playthrough.");
            yield return new WaitForSecondsRealtime(1.2f);
            foreach (var step in capture("Evening")) yield return step;
            press("Enter Free Time Activity");
            AdvanceCoachLine(press);
            foreach (var step in capture("Coach")) yield return step;
            press("Player Career Coach Choice 4");
            foreach (var step in capture("Full")) yield return step;
            var manage = GetComponentsInChildren<RectTransform>().Single(t => t.name == "Original Player Career Skill Manage");
            var count = manage.Find("Top/ForgetTitle/Count").GetComponent<Text>();
            var hint = manage.Find("Top/ForgetTitle/Title (1)").GetComponent<Text>();
            bool english = LegacyTitleGameSettings.English;
            bool SeparateLabels()
            {
                var label = hint.rectTransform;
                var number = count.rectTransform;
                float right = label.TransformPoint(label.rect.max).x;
                float left = number.TransformPoint(number.rect.min).x;
                return right < left && hint.cachedTextGenerator.characterCountVisible >= hint.text.Length &&
                    count.cachedTextGenerator.characterCountVisible >= count.text.Length;
            }
            const string forget = "Forget Selected Player Career Skill";
            require(SeparateLabels() && count.text == "6/6" && hint.text.Contains(english ? "Full" : "已满") &&
                !button(forget).IsInteractable(), "The full skill list must explain why research paused.");
            string select = "Select Player Career Learned Skill " + last.index;
            var scroll = button(select).GetComponentInParent<ScrollRect>();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, scroll.viewport.TransformPoint(scroll.viewport.rect.center)),
                scrollDelta = Vector2.down * 16
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(scroll.transform), "Scroll to skill six.");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler);
            yield return null;
            press(select);
            foreach (var step in capture("Sixth")) yield return step;
            require(button(forget).IsInteractable(), "The last learned skill must be selectable.");
            press(forget);
            foreach (var step in capture("Confirm")) yield return step;
            var speech = GetComponentsInChildren<RectTransform>()
                .Single(t => t.name == "Original Player Career Forget Skill Confirmation")
                .Find("SubtitlesGroup/Speech").GetComponent<Text>();
            require(speech.text.Contains(last.DisplayName) && speech.text.Contains(last.DisplayEffect) &&
                speech.text.Contains(english ? "#6" : "第 6 项") && speech.text.Contains(english ? "not be refunded" : "不会返还") &&
                speech.preferredHeight <= speech.rectTransform.rect.height + 1, "Identify the exact row, skill, effect and cost.");
            press("Cancel Forget Player Career Skill");
            foreach (var step in capture("Cancel")) yield return step;
            require(File.ReadAllText(save) == original && count.text == "6/6" && button(forget).IsInteractable(),
                "Cancelling keeps the selected skill and leaves the save intact.");
            press(forget);
            yield return null;
            press("Confirm Forget Player Career Skill");
            foreach (var step in capture("Freed")) yield return step;
            var store = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(item => item.Store.FileName == Path.GetFileName(save)).Store;
            var restored = new LegacyPlayerCareer(store, store.Load());
            require(SeparateLabels() && count.text == "5/6" && !button(forget).IsInteractable() && !hint.text.Contains(english ? "Full" : "已满") &&
                restored.ResearchCapacity == 6 && restored.HeroUnderstanding(5) == knowledge &&
                restored.ResearchDraftSkills.Select(item => item.index).SequenceEqual(before.Take(5).Select(item => item.index)),
                "Keep the awarded slot and remove only the selected skill, without a refund.");
            press("Close Player Career Skill Manage");
            foreach (var step in capture("Research")) yield return step;
            require(button("Next Player Career Research Step") != null, "Return to research once a slot is free.");
        }

        private IEnumerator InspectHeroResearch(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string source = Path.Combine(Application.dataPath, "..", "Samples", phase + ".json");
            string save = Path.Combine(Application.persistentDataPath, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
            File.Copy(source, save);
            File.SetLastWriteTimeUtc(save, DateTime.UtcNow);
            string original = File.ReadAllText(save);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Story Mode");
            yield return null;
            press("Continue Latest Player Career");
            while (loadingProfile) yield return null;
            yield return null;

            var career = playerCareer.StandaloneCareer;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                string file = snapshot(phase + page);
                foreach (var step in WaitForScreen(file)) yield return step;
            }
            if (phase == "ResearchSlots")
            {
                foreach (var step in InspectResearchSlots(career, save, press, button, Capture, require)) yield return step;
                yield break;
            }
            require(career.CanOpenResearch && career.HeroUnderstanding(5) == 65 &&
                career.HeroUnderstanding(6) == 63 && career.ResearchHeroSkillLevel(5) == 0 &&
                career.ResearchHeroSkillLevel(6) == 1, "Expected the imported May research state.");
            foreach (var step in Capture("Evening")) yield return step;
            press("Enter Free Time Activity");
            AdvanceCoachLine(press);
            foreach (var step in Capture("Coach")) yield return step;
            // This imported evening already earned the first ladder goal. Return to that exact reward, without another claim.
            press("Player Career Coach Choice 2");
            yield return null;
            AdvanceCoachLine(press);
            yield return null;
            press("Previous Player Career Ladder Goal");
            foreach (var step in Capture("Earned")) yield return step;
            const string reward = "Player Career Ladder Reward 2250 0";
            require(button(reward) != null, "Find the original earned technique.");
            press(reward);
            foreach (var step in Capture("Direct")) yield return step;
            require(button("Close Player Career Research") != null && GetComponentsInChildren<Text>().Any(t =>
                t.text.Contains(LegacyTitleGameSettings.English ? "Ladder reward" : "天梯奖励")),
                "An earned effect can enter research with the reward visible.");
            press("Close Player Career Research");
            foreach (var step in Capture("GoalBack")) yield return step;
            require(button(reward) != null && button("Next Player Career Ladder Goal") != null &&
                GetComponentsInChildren<RectTransform>().Any(t => t.name == "Player Career Ladder Effect Hint") &&
                File.ReadAllText(save) == original, "Restore the earned reward without writing or collecting again.");
            press("Close Player Career Ladder Goals");
            yield return null;
            press("Player Career Coach Choice 4");
            foreach (var step in Capture("Heroes")) yield return step;

            RawImage Background()
            {
                var room = GetComponentsInChildren<RawImage>().Single(image => image.name == "Research Office");
                var frozen = GetComponentsInChildren<RawImage>().Single(image => image.name == "Modal Background" &&
                    image.transform.parent == room.transform.parent && image.texture != null);
                require(room.texture != null && frozen.texture is RenderTexture && !room.raycastTarget,
                    "The office must remain behind one blurred sheet.");
                return frozen;
            }
            var sheet = Background();
            var texture = sheet.texture;
            void CheckDescription(string part, params string[] expected)
            {
                var section = GetComponentsInChildren<RectTransform>().Single(t => t.name == "Original Player Career Research");
                var label = section.Find(part).GetComponent<Text>();
                require(label.isActiveAndEnabled && label.cachedTextGenerator.characterCountVisible >= label.text.Length &&
                    expected.All(value => label.text.Contains(value)), $"Missing or clipped research text on {part}: {label.text}");
            }
            bool english = LegacyTitleGameSettings.English;
            void CheckStage(string current)
            {
                foreach (string name in new[] { "Hero", "Level", "Type", "Effect", "Preview" })
                {
                    var tab = button("Open Player Career Research " + name);
                    require((tab.image.overrideSprite != tab.image.sprite) == (name == current),
                        $"Only the current research step may use selected art: {name} on {current}.");
                }
                require(Background() == sheet && sheet.texture == texture, "Do not replace the scene between pages.");
            }
            CheckStage("Hero");
            press("Filter Player Career Research Role 1");
            foreach (var step in Capture("Role")) yield return step;
            const string prefix = "Select Player Career Research Hero ";
            var targets = GetComponentsInChildren<Button>().Where(item =>
                item.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            require(targets.Length > 1 && button("Select Player Career Research Class 1") != null &&
                button("Select Player Career Research Class 2") == null, "Show only the selected class.");
            var hint = CheckPickerHint(targets[0], int.Parse(targets[0].name.Substring(prefix.Length)), require);
            CheckDescription("UICareerChampionWindow/Name");
            CheckDescription("UICareerChampionWindow/bg/Move/Text (1)", english ? "Movement" : "移动范围");
            foreach (var step in Capture("HeroHint")) yield return step;
            ClickStandalone(targets[0], PointerEventData.InputButton.Right);
            foreach (var step in Capture("HeroDetail")) yield return step;
            require(!hint.gameObject.activeSelf && !button("Previous Career Catalog Hero").IsInteractable() &&
                button("Next Career Catalog Hero").IsInteractable(),
                "The first filtered hero must not have a prior class card.");
            press("Next Career Catalog Hero");
            foreach (var step in Capture("HeroNext")) yield return step;
            press("Previous Career Catalog Hero");
            yield return null;
            press("Back from Career Hero Catalog");
            foreach (var step in Capture("RoleBack")) yield return step;
            CheckStage("Hero");
            require(button(targets[0].name) == targets[0] && button("Select Player Career Research Class 2") == null &&
                !button("Next Player Career Research Step").IsInteractable() && File.ReadAllText(save) == original,
                "Inspection cannot select a research target, clear a filter, or spend knowledge.");
            require(!button("Filter Player Career Research Role 1").IsInteractable() &&
                button("Filter Player Career Research Role 0").IsInteractable(), "Only the active class is disabled.");
            press("Filter Player Career Research Role 0");
            foreach (var step in Capture("AllRoles")) yield return step;
            require(!button("Filter Player Career Research Role 0").IsInteractable() &&
                button("Filter Player Career Research Role 1").IsInteractable() &&
                button("Select Player Career Research Class 2") != null, "Reactivate all classes and reset the marker.");

            Dropdown Menu(string id) => GetComponentsInChildren<Dropdown>().Single(menu => menu.name == id);
            IEnumerable Pick(string id, int value)
            {
                var menu = Menu(id);
                ClickStandalone(menu);
                yield return new WaitForSecondsRealtime(.24f);
                foreach (var step in Capture(id)) yield return step;
                ClickStandalone(menu.GetComponentsInChildren<Toggle>().ElementAt(value));
                for (int i = 0; i < 45 && menu.transform.Find("Dropdown List") != null; i++) yield return null;
                require(menu.value == value, "Select the original research " + id + " option.");
            }

            foreach (var step in Pick("Filter", 6)) yield return step;
            foreach (var step in Pick("Sort", 2)) yield return step;
            foreach (var step in Capture("ByKnowledge")) yield return step;
            var candidate = button(prefix + 5);
            require(candidate != null && button(prefix + 6) == null &&
                candidate.transform.parent.GetComponentsInChildren<Button>().First(b => b.name.StartsWith(prefix)) == candidate &&
                button("Select Player Career Research Class 1") != null,
                "Keep the class cards above the untrained heroes in descending knowledge order.");
            press(prefix + 5);
            foreach (var step in Capture("Target")) yield return step;
            const string next = "Next Player Career Research Step";
            var targetSlot = button("Clear Player Career Research Target");
            require(CheckPickerHint(targetSlot, 5, require) == hint, "Preview the selected research hero in the same window.");
            CheckDescription("UICareerChampionWindow/Name");
            var chosenIcon = targetSlot.transform.Find("Item/Bg/Icon").GetComponent<Image>();
            var heroPortrait = chosenIcon.sprite;
            foreach (var step in Capture("TargetHint")) yield return step;
            press("Select Player Career Research Class 1");
            yield return null;
            var pointer = new PointerEventData(EventSystem.current);
            var classCard = button("Select Player Career Research Class 1");
            ExecuteEvents.Execute(classCard.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(targetSlot.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            require(chosenIcon.sprite != heroPortrait && chosenIcon.sprite == classCard.transform.Find("Icon").GetComponent<Image>().sprite,
                "Replace the previous hero portrait with the selected class icon.");
            require(!hint.gameObject.activeSelf && button(next).IsInteractable() && button("Inspect Player Career Research Hero") == null,
                "A class research target must replace the selected hero without retaining its tooltip or details.");
            press(targetSlot.name);
            yield return null;
            require(!button(next).IsInteractable() && File.ReadAllText(save) == original, "Clearing a target must not spend knowledge.");
            press(prefix + 5);
            yield return null;
            CheckPickerHint(targetSlot, 5, require);
            press(targetSlot.name);
            yield return null;
            require(!hint.gameObject.activeSelf && !button(next).IsInteractable(), "Removing the hero must close its preview.");
            press(prefix + 5);
            yield return null;
            CheckPickerHint(targetSlot, 5, require);
            press(next);
            yield return null;
            require(!hint.gameObject.activeSelf, "Dismiss the selected hero when entering the level page.");
            press("Select Player Career Research Level 1");
            foreach (var step in Capture("Level")) yield return step;
            CheckStage("Level");
            for (int tier = 1; tier <= 5; tier++)
            {
                var row = button("Select Player Career Research Level " + tier).transform;
                var price = row.Find("UnderstandCount").GetComponent<Text>();
                int cost = LegacyPlayerCareer.ResearchSkillCost(tier);
                require(price.text == cost.ToString() && price.cachedTextGenerator.vertexCount >= 4 * price.text.Length &&
                    (price.color.g > price.color.r) == (cost <= 65),
                    $"The real price and affordability color must be visible for tier {tier}.");
            }
            press(next);
            yield return null;
            press("Select Player Career Research Attack 301");
            foreach (var step in Capture("Attack")) yield return step;
            CheckStage("Type");
            string enemy = english ? "One enemy" : "敌方单体";
            string reach = english ? "Hero attack range" : "英雄攻击距离";
            string damage = english ? "physical attack × mastery factor" : "物攻 × 熟练度系数";
            CheckDescription("TypePanel/Deail/Content/ContentDesc/Desc", enemy, reach, damage);
            press(next);
            yield return null;
            press("Select Player Career Research Effect 40409014");
            foreach (var step in Capture("Effect")) yield return step;
            CheckStage("Effect");
            string self = english ? "Self" : "自身";
            CheckDescription("EffectPanel/Deail/Content/ContentDesc/Desc", self, "+10%");
            press(next);
            foreach (var step in Capture("Preview")) yield return step;
            CheckStage("Preview");
            CheckDescription("PreviewPanel/Content/Desc", enemy, reach, damage);
            CheckDescription("PreviewPanel/Content/EffectDesc", self, "+10%");
            require(File.ReadAllText(save) == original && career.HeroUnderstanding(5) == 65,
                "Viewing the preview must not spend hero knowledge.");
            press("Start Player Career Research");
            foreach (var step in Capture("Receipt")) yield return step;
            var store = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(item => item.Store.FileName == Path.GetFileName(save)).Store;
            var restored = new LegacyPlayerCareer(store, store.Load());
            var entry = restored.PendingResearch;
            require(entry is { hero: 5, level: 1, attack: 301, effect: 40409014 } &&
                restored.HeroUnderstanding(5) == 55 && restored.ResearchHeroSkillLevel(5) == 1,
                "The pending receipt must preserve the new skill and one payment.");
            press("Manage Player Career Research Result");
            foreach (var step in Capture("Skills")) yield return step;
            require(Background() == sheet && sheet.texture == texture, "Retain the office through receipt and management.");
            press("Select Player Career Learned Skill " + entry.Value.index);
            foreach (var step in Capture("Inspect")) yield return step;
            var details = GetComponentsInChildren<RectTransform>().Single(node => node.name == "Career Learned Skill Details");
            require(details.Find("ContentDesc/Desc").GetComponent<Text>().text.Contains("10%"),
                "The selected skill must show both attack and effect information.");
            string learned = File.ReadAllText(save);
            press("Forget Selected Player Career Skill");
            foreach (var step in Capture("Forget")) yield return step;
            press("Cancel Forget Player Career Skill");
            foreach (var step in Capture("Keep")) yield return step;
            require(File.ReadAllText(save) == learned && button("Forget Selected Player Career Skill").interactable,
                "Cancelling must preserve the selected skill and leave the slot untouched.");
            var confirmed = new LegacyPlayerCareer(store, store.Load());
            require(!confirmed.PendingResearch.HasValue && confirmed.HeroUnderstanding(5) == 55 &&
                confirmed.ResearchDraftSkills.Count(skill => skill.index == entry.Value.index) == 1,
                "Managing a learned skill must not charge twice.");
            foreach (var step in InspectLongSkillList(confirmed, button, Capture, require)) yield return step;
            require(File.ReadAllText(save) == learned, "Scrolling the isolated list must not change the original slot.");
            Debug.Log("Standalone career research passed: hero 5, tier 1, 301 + 40409014, knowledge 65 -> 55, receipt reloaded.");
        }

        private IEnumerable InspectLongSkillList(LegacyPlayerCareer isolated, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var original = button("Close Player Career Skill Manage").GetComponentsInParent<RectTransform>()
                .Single(t => t.name == "Original Player Career Skill Manage");
            var font = original.GetComponentInChildren<Text>(true).font;
            var host = new GameObject("Expanded skill list fixture", typeof(RectTransform)).GetComponent<RectTransform>();
            host.SetParent(original.parent, false);
            host.anchorMin = Vector2.zero;
            host.anchorMax = Vector2.one;
            host.offsetMin = host.offsetMax = Vector2.zero;
            original.gameObject.SetActive(false);
            try
            {
                isolated.PrepareLongSkillList();
                var skills = isolated.ResearchDraftSkills;
                var view = new LegacyPlayerCareerResearchView(host, font, () => { });
                var first = skills.First();
                var last = skills.Last();
                require(skills.Count >= 8 && first.hero == 6 && last.hero == 5, "Expected two distinct hero skills.");
                view.ShowSelect(isolated, last.hero, last.index);
                foreach (var step in capture("LastSkill")) yield return step;
                RectTransform Row(int index) => (RectTransform)button("Select Player Career Learned Skill " + index).transform;
                var scroll = Row(last.index).GetComponentInParent<ScrollRect>();
                bool Visible(int index)
                {
                    var row = Row(index);
                    var bounds = new Vector3[4];
                    row.GetWorldCorners(bounds);
                    return bounds.All(corner =>
                    {
                        float y = scroll.viewport.InverseTransformPoint(corner).y;
                        return y >= scroll.viewport.rect.yMin - 1 && y <= scroll.viewport.rect.yMax + 1;
                    });
                }
                require(Visible(last.index) && !Visible(first.index) && Row(last.index).Find("Skill/Select").gameObject.activeSelf,
                    "Open a long list with the equipped technique fully visible.");
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(null,
                        scroll.viewport.TransformPoint(scroll.viewport.rect.center)),
                    scrollDelta = Vector2.up * 16
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(scroll.transform),
                    "The skill panel must receive the wheel even over a disabled skill.");
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler);
                foreach (var step in capture("FirstSkill")) yield return step;
                require(Visible(first.index) && !Visible(last.index), "Scroll to the first skill.");
                pointer.scrollDelta *= -1;
                EventSystem.current.RaycastAll(pointer, hits);
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler);
                yield return null;
                require(Visible(last.index), "Scroll back to the equipped skill.");
                view.Hide();
                view.ShowSelect(isolated, first.hero, first.index);
                foreach (var step in capture("ReopenSkills")) yield return step;
                require(Visible(first.index) && !Visible(last.index) && Row(first.index).Find("Skill/Select").gameObject.activeSelf,
                    "Switch heroes without retaining the last hero's scroll position.");
            }
            finally
            {
                Destroy(host.gameObject);
                original.gameObject.SetActive(true);
            }
        }
    }

    internal sealed partial class LegacyPlayerCareer
    {
        // Only on a separate, freshly restored model. Exercise UI overflow, not capacity progression.
        internal void PrepareLongSkillList()
        {
            var members = current.imported.members;
            int player = Array.FindIndex(members, member => member.id == 0);
            members[player].skills = members.OrderBy(member => member.id != 0)
                .SelectMany(member => member.skills ?? Array.Empty<ResearchEntry>())
                .Take(7).Select((skill, index) =>
                {
                    skill.index = 1000 + index;
                    return skill;
                }).ToArray();
        }
    }
}
#endif
