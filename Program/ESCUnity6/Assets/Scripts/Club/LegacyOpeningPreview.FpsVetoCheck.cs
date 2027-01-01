#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static void CheckVetoMapNames(Transform page, Action<bool, string> require)
        {
            Canvas.ForceUpdateCanvases();
            var cards = page.Find("MapSelect/Content");
            var corners = new Vector3[4];
            Rect Bounds(Transform item)
            {
                ((RectTransform)item).GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            foreach (var map in LegacyFpsBattlefield.AvailableMaps)
            {
                var card = cards.Find($"Map {map.MapId}");
                var name = card.Find("name").GetComponent<Text>();
                var line = Bounds(name.transform);
                require(name.isActiveAndEnabled && name.text == map.Name &&
                    name.cachedTextGenerator.characterCountVisible == map.Name.Length &&
                    name.cachedTextGenerator.lineCount == 1 && line.yMax <= Bounds(card.Find("Image")).yMin &&
                    line.yMin >= Bounds(card.Find("Text")).yMax,
                    $"Read the whole map name {map.Name} between its thumbnail and strength bars.");
                foreach (string key in new[] { "btnBan", "btnPick", "btnVS" })
                {
                    var button = card.Find(key).GetComponent<Button>();
                    if (!button.isActiveAndEnabled)
                        continue;
                    var hit = DraftPointerAt(button.transform).pointerCurrentRaycast.gameObject;
                    require(!line.Overlaps(Bounds(button.transform)) && button.IsInteractable() &&
                        hit != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == button.gameObject,
                        $"Read {map.Name} and reach {key} independently on its map card.");
                }
            }
        }

        private IEnumerable InspectVetoLineup(LegacyOpeningLeague source, LegacyOpeningLeague.PlayerFixture fixture,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var page = transform.Find("FPS Map Draft");
            CheckVetoMapNames(page, require);
            var starter = page.Find("Members1/Veto Starter 0").GetComponent<Button>();
            var opponent = page.Find("Members2/Veto Starter 0").GetComponent<Button>();
            var backdrop = page.GetComponent<Image>();
            require(backdrop.enabled && backdrop.color == Color.black && !opponent.enabled &&
                new[] { starter, opponent }.All(row => row.transform.Find("Head/Morale").GetComponent<Image>().color != Color.white),
                "Show both teams' morale over the map background. Only my own roster is editable.");
            var starters = source.GetFpsLineups(fixture).Player;
            for (int slot = 0; slot < 2; slot++)
            {
                string nickname = starters[slot].Draft.PlayerIdentity.Nickname;
                var label = page.Find("Members1/Veto Starter " + slot + "/Head").GetComponentsInChildren<Text>()
                    .Single(item => item.name == "name" && item.text == nickname);
                require(label.cachedTextGenerator.characterCountVisible == nickname.Length &&
                    label.cachedTextGenerator.lineCount == 1, "Keep the full starter nickname on one line.");
            }
            var rating = page.Find("FPS Veto Rating");
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(starter.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            require(rating.gameObject.activeInHierarchy && rating.Find("content/content").GetComponent<Text>().text.Length > 0,
                "Show the current and potential star rating for the hovered starter.");
            foreach (var step in capture("VetoRating")) yield return step;
            ExecuteEvents.Execute(starter.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!rating.gameObject.activeSelf, "Clear rating on exit.");

            var veto = source.OpenFpsVeto(fixture);
            int turn = veto.Turn;
            var original = starters.ToArray();
            Transform Plan() => transform.Find("FPS Veto Lineup/Assignment");
            void Press(string name) => ClickStandalone(Plan().Find(name).GetComponent<Button>());
            string Caption(string name) => Plan().Find(name).GetComponent<Text>().text;
            ClickStandalone(starter);
            yield return null;
            Press("Next");
            string before = Caption("Starter");
            require(Caption("Candidate").Contains(original[1].Draft.PlayerIdentity.Nickname) &&
                Caption("Assignment").Contains(original[0].Draft.PlayerIdentity.Nickname) &&
                Caption("Starting Abilities").Length > 0 && Caption("Win Bonuses").Length > 0,
                "Preview both proposed roles, abilities and win bonuses.");
            foreach (var step in capture("VetoLineup")) yield return step;
            Press("Switch FPS Slot");
            require(before != Caption("Starter") && Caption("Candidate").Contains(original[0].Draft.PlayerIdentity.Nickname),
                "Inspect the other starter in the same proposed exchange.");
            foreach (var step in capture("VetoExchange")) yield return step;
            Press("Return");
            yield return null;
            require(source.GetFpsLineups(fixture).Player.SequenceEqual(original), "Discard the proposed switch.");
            ClickStandalone(starter);
            yield return null;
            Press("Next");
            Press("Confirm");
            require(source.GetFpsLineups(fixture).Player[0].Id == original[1].Id, "Apply a swap from map veto.");
            foreach (var step in capture("VetoApplied")) yield return step;
            Press("Next");
            Press("Confirm");
            Press("Return");
            yield return null;
            require(source.GetFpsLineups(fixture).Player.SequenceEqual(original) &&
                source.OpenFpsVeto(fixture) == veto && veto.Turn == turn && page.GetComponent<CanvasGroup>().interactable,
                "Restore both starters and resume the original veto turn.");
        }

        private IEnumerable InspectDaggerComparison(Transform knife, Func<string, IEnumerable> capture,
            Action<bool, string> require, Action<string> select)
        {
            var panel = knife.Find("ChooseSidePanel");
            var compare = panel.Find("Btn_VS").GetComponent<Button>();
            var settings = panel.Find("Opening Round Settings").GetComponent<Toggle>();
            var ct = panel.Find("CT").GetComponent<Button>();
            var attack = panel.Find("T").GetComponent<Button>();
            bool Visible(Button side)
            {
                var icon = side.transform.Find("Normal").GetComponent<Image>();
                return icon.gameObject.activeInHierarchy && icon.color.a > .99f && icon.canvasRenderer.GetAlpha() > .99f;
            }
            require(Visible(ct) != Visible(attack), "The selected side must have a visible colour emblem.");
            ClickStandalone(compare);
            foreach (var step in capture("DaggerStats")) yield return step;
            var stats = knife.Find("FPS Tactic Comparison");
            require(!panel.gameObject.activeSelf && stats.gameObject.activeInHierarchy, "Pause side selection.");
            ClickStandalone(stats.Find("Btn_Finish").GetComponent<Button>());
            yield return null;
            require(!settings.isOn && panel.gameObject.activeInHierarchy, "Close without changing the opening plan.");
            ClickStandalone(compare);
            yield return null;
            var tactic = knife.Find("FPS Tactic Comparison/TacticScroll View 1").GetComponentsInChildren<Button>()
                .First(button => button.name.StartsWith("Tactic ") && button.IsInteractable());
            ClickStandalone(tactic);
            foreach (var step in capture("DaggerPlan")) yield return step;
            require(settings.isOn && panel.gameObject.activeInHierarchy, "Pick the opening tactic and enable setup.");
            if (panel.Find("Win").gameObject.activeInHierarchy)
            {
                var other = ct.IsInteractable() ? ct : attack;
                var original = other == ct ? attack : ct;
                ClickStandalone(other);
                yield return new WaitForSecondsRealtime(.3f);
                require(Visible(other) && !Visible(original) && settings.isOn &&
                    settings.transform.Find("Label").GetComponent<Text>().text.Contains(
                        LegacyTitleGameSettings.Localize("已换边", "Side changed")),
                    "Switching sides clears the previously chosen tactic and keeps opening setup enabled.");
                foreach (var step in capture("SideSwitch")) yield return step;
                ClickStandalone(original);
            }
            ClickStandalone(settings);
            require(!settings.isOn, "Allow starting with automatic round one buys again.");
            if (select == null) yield break;
            ClickStandalone(compare);
            yield return null;
            var opening = knife.Find("FPS Tactic Comparison/TacticScroll View 1").GetComponentsInChildren<Button>()
                .First(button => button.name.StartsWith("Tactic ") && button.IsInteractable());
            select(opening.name);
            ClickStandalone(opening);
            yield return null;
        }
    }
}
#endif
