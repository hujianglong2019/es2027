#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectHeroCatalog(LegacyPlayerCareer career, string path, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string original = File.ReadAllText(path);
            Transform Element(string id) => GetComponentsInChildren<Transform>().Single(t => t.name == id);
            Button[] Cards() => GetComponentsInChildren<Button>().Where(b =>
                b.name.StartsWith("Career Catalog Hero ", StringComparison.Ordinal)).ToArray();
            string Hero() => Element("hero_details").Find("Name").GetComponent<Text>().text;
            void CheckEffects()
            {
                string name = Hero();
                int id = LegacyPlayerCareer.Training.heroes.Single(item => item.DisplayName == name).id;
                var stats = Simulation.LegacyCareerChessCombatStats.LoadOriginal(id, 1, 901, 0, 0);
                void Check(Text label, string prefix, bool opponent, params string[] effects)
                {
                    string tag = opponent ? "<color=#F14343>" : "<color=#FD8B0E>";
                    string visible = prefix + string.Join("  /  ", effects);
                    string expected = prefix + string.Join("  /  ", effects.Select(effect => tag + effect + "</color>"));
                    require(label.supportRichText && label.text == expected &&
                        label.cachedTextGenerator.characterCountVisible >= visible.Length,
                        $"Keep the complete threshold, signed bonuses and original colours in {name} / {label.name}.");
                }
                int index = 0;
                foreach (var group in stats.LevelBonuses.GroupBy(step => step.Level).OrderBy(group => group.Key))
                    Check(Element($"Career Catalog Level {index++}").GetComponent<Text>(),
                        LegacyTitleGameSettings.Localize($"{group.Key} 级", $"Lv. {group.Key}") + "   ", false,
                        group.Select(step => LegacyCareerChessView.Bonus(step.Ability, step.Value)).ToArray());
                index = 0;
                foreach (var step in stats.GoldSteps)
                    Check(Element($"Career Catalog Eco {index++}").GetComponent<Text>(),
                        LegacyTitleGameSettings.Localize($"{step.Gold} 金币", $"{step.Gold} gold") + "   ", false,
                        LegacyCareerChessView.Bonus(step.Ability, step.Value));
                for (int i = 0; i < (stats.Enemy.Hero == 0 ? 1 : 2); i++)
                {
                    var link = i == 0 ? stats.Ally : stats.Enemy;
                    var row = Element($"Career Catalog Collocation {i}");
                    Check(row.Find("Effect").GetComponent<Text>(), "", i == 1, LegacyCareerChessView.Bonus(link.Ability, link.Value));
                    float right = float.NegativeInfinity;
                    var points = new Vector3[4];
                    foreach (string part in new[] { "Image", "Text", "Icon", "Condition", "Effect" })
                    {
                        ((RectTransform)row.Find(part)).GetWorldCorners(points);
                        require(points[0].x > right, $"Separate the synergy marker, side, hero and bonus at {part}.");
                        right = points[2].x;
                    }
                    require(Vector2.Distance(row.Find("Enable").position, row.Find("Image").position) < .5f,
                        "Keep the active dot inside its ring.");
                }
            }
            void Footer()
            {
                var bar = Element("Career Hero Frame").Find("Research Status Bar/Content");
                require(bar.gameObject.activeInHierarchy && bar.Find("Money").GetComponent<Text>().text ==
                    career.Money.ToString("N0", CultureInfo.InvariantCulture) &&
                    bar.Find("Date").GetComponent<Text>().text.StartsWith(LegacyTitleGameSettings.FormatDate(career.Date),
                        StringComparison.Ordinal), "Keep the current budget and date on every catalog page.");
            }
            press("Back to Free Time Map");
            yield return null;
            press("Career Map Site 5");
            yield return new WaitForSecondsRealtime(.6f);
            press("Open Career Menu");
            yield return new WaitForSecondsRealtime(.6f);
            press("Open Career Hero Catalog");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("List")) yield return step;
            Footer();
            var all = Cards();
            int total = all.Length;
            require(total == 30, "All authored champions must be present.");
            var grid = all[0].GetComponentInParent<ScrollRect>();
            var edge = new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -6) };
            ExecuteEvents.ExecuteHierarchy(all[^1].gameObject, edge, ExecuteEvents.scrollHandler);
            yield return null;
            grid.StopMovement();
            grid.verticalNormalizedPosition = 0;
            ExecuteEvents.Execute(all[^1].gameObject, edge, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture("BottomHint")) yield return step;
            var corners = new Vector3[4];
            var edgeHint = (RectTransform)Element("UICareerChampionWindow");
            edgeHint.GetWorldCorners(corners);
            var camera = edgeHint.GetComponentInParent<Canvas>().worldCamera;
            foreach (var corner in corners)
            {
                var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                require(point.x >= -1 && point.y >= -1 && point.x <= Screen.width + 1 &&
                    point.y <= Screen.height + 1, "Keep a bottom-row hero hint on the screen.");
            }
            ExecuteEvents.Execute(all[^1].gameObject, edge, ExecuteEvents.pointerExitHandler);
            require(!edgeHint.gameObject.activeInHierarchy, "Leaving a hero must dismiss its hint.");
            press("Career Hero Filter 1");
            foreach (var step in capture("Filtered")) yield return step;
            var cards = Cards();
            require(cards.Length > 1 && cards.Length < total, "Limit the list to fighters.");
            string NameOf(int index) => cards[index].transform.Find("Name").GetComponent<Text>().text;
            var input = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(cards[0].gameObject, input, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture("Hint")) yield return step;
            var hint = Element("UICareerChampionWindow");
            require(hint.Find("Name").GetComponent<Text>().text == NameOf(0), "Hover over the first fighter.");
            ClickStandalone(cards[0], PointerEventData.InputButton.Right);
            foreach (var step in capture("Detail")) yield return step;
            Footer();
            CheckEffects();
            var sheet = Element("hero_details").Find("Bg");
            require(sheet.Find("OutPut/OffenseAbility").GetComponent<Text>().text.StartsWith("1.5", StringComparison.Ordinal)
                && sheet.Find("STRONGPERIOD/Value").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.Localize("中期", "Mid game"), "Show the shipped attack range and power spike.");
            require(!hint.gameObject.activeInHierarchy && Hero() == NameOf(0) &&
                !button("Previous Career Catalog Hero").interactable, "Right click should open the first fighter.");
            var enemy = Element("Career Catalog Collocation 1");
            string enemyName = enemy.Find("Condition").GetComponent<Text>().text;
            ClickStandalone(enemy.Find("Icon").GetComponent<Button>());
            yield return null;
            require(Hero() == enemyName, "The enemy portrait should open its own hero.");
            press("Back from Career Hero Catalog");
            yield return null;
            require(Hero() == NameOf(0), "Return to the first hero after inspecting the enemy.");
            press("Next Career Catalog Hero");
            foreach (var step in capture("Next")) yield return step;
            require(Hero() == NameOf(1), "Keep next and previous in the selected role.");
            var ally = Element("Career Catalog Collocation 0");
            string linked = ally.Find("Condition").GetComponent<Text>().text;
            ClickStandalone(ally.Find("Icon").GetComponent<Button>());
            foreach (var step in capture("Synergy")) yield return step;
            require(Hero() == linked && button("Next Career Catalog Hero") == null,
                "A synergy link opens its own hero, outside the page order.");
            press("Back from Career Hero Catalog");
            foreach (var step in capture("Return")) yield return step;
            require(Hero() == NameOf(1), "Return to the linked hero's source.");
            press("Previous Career Catalog Hero");
            yield return null;
            require(Hero() == NameOf(0), "Previous returns to the first fighter.");
            press("Back from Career Hero Catalog");
            yield return new WaitForSecondsRealtime(.6f);
            press("Career Catalog Skill Help");
            foreach (var step in capture("Help")) yield return step;
            Footer();
            press("Back from Career Hero Catalog");
            yield return new WaitForSecondsRealtime(.6f);
            require(Cards().SequenceEqual(cards) && !button("Career Hero Filter 1").interactable,
                "Keep the role filter after closing details and matchups.");
            press("BtnRelation");
            yield return new WaitForSecondsRealtime(.6f);
            press("Career Contact 16");
            foreach (var step in capture("Relations")) yield return step;
            Footer();
            press("Career Relationship Reward 1");
            foreach (var step in capture("Talent")) yield return step;
            var cycle = button("Cycle Career Catalog Talent Level");
            var toggle = button("Toggle Career Catalog Talent");
            foreach (var command in new[] { toggle, cycle })
            {
                var label = command.GetComponentInChildren<Text>();
                var glyph = command.transform.Find("Image").GetComponent<Image>();
                require(glyph.sprite.name == "shubiao2" && glyph.transform.localScale.x > 0 &&
                    command.GetComponent<Image>().color.a == 0 && label.cachedTextGenerator.lineCount == 1 &&
                    label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                    $"Use the catalog's mouse shortcut and an unclipped caption on {command.name}.");
            }
            string level = cycle.GetComponentInChildren<Text>().text;
            press("Cycle Career Catalog Talent Level");
            foreach (var step in capture("Level")) yield return step;
            require(level != cycle.GetComponentInChildren<Text>().text, "Preview another talent level.");
            string changedLevel = cycle.GetComponentInChildren<Text>().text;
            ClickStandalone(Element("Career Catalog Collocation 0").Find("Icon").GetComponent<Button>());
            foreach (var step in capture("LinkedGold")) yield return step;
            require(!cycle.gameObject.activeInHierarchy && button("Toggle Career Catalog Talent") == null,
                "An unrelated hero link must not inherit the reward.");
            press("Back from Career Hero Catalog");
            foreach (var step in capture("LevelReturn")) yield return step;
            require(cycle.gameObject.activeInHierarchy && cycle.GetComponentInChildren<Text>().text == changedLevel,
                "Restore the preview level on returning from a synergy.");
            press("Toggle Career Catalog Talent");
            foreach (var step in capture("Gold")) yield return step;
            CheckEffects();
            require(!cycle.gameObject.activeInHierarchy && Element("hero_details").Find("BasePanel/Eco")
                .gameObject.activeInHierarchy, "Restore hero gold bonuses.");
            string compatible = Hero();
            press("Next Career Catalog Hero");
            foreach (var step in capture("Compatible")) yield return step;
            require(Hero() != compatible, "Cycle through compatible heroes.");
            press("Toggle Career Catalog Talent");
            yield return null;
            require(cycle.gameObject.activeInHierarchy, "Reopen the talent effects.");
            press("Back from Career Hero Catalog");
            yield return new WaitForSecondsRealtime(.6f);
            require(button("Career Contact 16") != null, "Return to relationships.");
            press("BtnHeroPool");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("FilterReturn")) yield return step;
            require(Cards().SequenceEqual(cards), "Keep the role when changing tabs.");
            press("Back from Career Hero Catalog");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in capture("Dorm")) yield return step;
            require(button("Use Original Player Career Computer") != null && original == File.ReadAllText(path),
                "Return to the dorm without spending, advancing time or saving.");
        }
    }
}
#endif
