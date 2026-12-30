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
        private IEnumerator InspectHeroResearch(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            const string phase = "HeroResearch";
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
            require(career.CanOpenResearch && career.HeroUnderstanding(5) == 65 &&
                career.HeroUnderstanding(6) == 63 && career.ResearchHeroSkillLevel(5) == 0 &&
                career.ResearchHeroSkillLevel(6) == 1, "Expected the imported May research state.");
            foreach (var step in Capture("Evening")) yield return step;
            press("Enter Free Time Activity");
            foreach (var step in Capture("Coach")) yield return step;
            press("Player Career Coach Choice 4");
            foreach (var step in Capture("Heroes")) yield return step;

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
            const string prefix = "Select Player Career Research Hero ";
            var candidate = button(prefix + 5);
            require(candidate != null && button(prefix + 6) == null &&
                candidate.transform.parent.GetComponentsInChildren<Button>().First(b => b.name.StartsWith(prefix)) == candidate &&
                button("Select Player Career Research Class 1") != null,
                "Keep the class cards above the untrained heroes in descending knowledge order.");
            press(prefix + 5);
            foreach (var step in Capture("Target")) yield return step;
            const string next = "Next Player Career Research Step";
            press(next);
            yield return null;
            press("Select Player Career Research Level 1");
            foreach (var step in Capture("Level")) yield return step;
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
            press(next);
            yield return null;
            press("Select Player Career Research Effect 40409014");
            foreach (var step in Capture("Effect")) yield return step;
            press(next);
            foreach (var step in Capture("Preview")) yield return step;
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
