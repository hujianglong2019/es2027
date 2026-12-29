#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectManagerDraft(LegacyOpeningMobaDraftBoard board, bool complete,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var entry = board.transform.Find("UIBanPickNew/BtnDetail").GetComponent<Button>();
            float until = Time.realtimeSinceStartup + 8;
            while (!entry.IsInteractable() && Time.realtimeSinceStartup < until) yield return null;
            require(entry.IsInteractable() && board.IsComplete == complete, "Expected a player turn or completed draft.");
            ClickStandalone(entry);
            yield return null;
            var overlay = board.transform.Find("Draft Details");
            var frame = overlay.Find("Details Frame");
            var left = frame.Find("Blue Details");
            var right = frame.Find("Red Details");
            var confirm = frame.Find("Confirm Selection").GetComponent<Button>();
            Button[] Cards(Transform side) => side.Find("Hero Pool Viewport/Viewport/Hero Pool")
                .GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled &&
                    b.name.StartsWith("Hero ", StringComparison.Ordinal)).ToArray();
            require(overlay.gameObject.activeInHierarchy && !entry.IsInteractable() && confirm.IsInteractable() == complete,
                "The detail view must exclusively own draft input.");
            foreach (var step in capture(complete ? "DraftDetails" : "DraftBan")) yield return step;
            foreach (var side in new[] { left, right })
            {
                var cards = Cards(side);
                require(cards.Length > 15 && side.Find("Club Badge").GetComponent<LegacyClubBadgeView>() != null,
                    "Both sides need a crest and a scrollable hero pool.");
                float pitch = cards[1].transform.position.x - cards[0].transform.position.x;
                require(pitch > 0 && cards.Take(5).All(card =>
                    Mathf.Abs(card.transform.position.y - cards[0].transform.position.y) < 1 &&
                    card.transform.Find("HeroIcon/Icon").GetComponent<Image>().sprite != null &&
                    card.transform.Find("HeroIcon/TextLevel").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0)
                    && cards[5].transform.position.y < cards[0].transform.position.y - pitch,
                    "The original hero grid must have five distinct portraits per row and visible levels.");
            }
            if (!complete)
            {
                ClickStandalone(Cards(right)[0]);
                yield return null;
                if (!confirm.IsInteractable())
                    ClickStandalone(Cards(right)[1]);
                require(confirm.IsInteractable() && right.Find("Hero Profile").gameObject.activeInHierarchy,
                    "Choosing an available hero for inspection should enable confirmation.");
                foreach (var step in capture("DraftPending")) yield return step;
                ClickStandalone(frame.Find("Compare Target").GetComponent<Button>());
                foreach (var step in capture("DraftCompare")) yield return step;
                ClickStandalone(frame.Find("Close Details").GetComponent<Button>());
            }
            else
            {
                var profile = left.Find("Hero Profile/Viewport/Content");
                var skillPanel = (RectTransform)profile.Find("Skill");
                var pairs = profile.Find("Collocation/Title/Button").GetComponent<Button>();
                var heading = skillPanel.Find("Title/Button").GetComponent<Button>();
                ClickStandalone(pairs);
                yield return null;
                require(skillPanel.anchoredPosition.y > -350, "Collapsing matchups must lift the skill list.");
                ClickStandalone(heading);
                yield return null;
                require(skillPanel.Find("Skill Status").GetComponent<CanvasGroup>().alpha == 0,
                    "Collapsing skills must also disable their inputs.");
                foreach (var step in capture("DraftFolded")) yield return step;
                ClickStandalone(heading);
                ClickStandalone(pairs);
                yield return null;
                var optionsForLane = skillPanel.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled &&
                    b.name.StartsWith("Hero Skill ") && b.IsInteractable()).ToArray();
                string marker = LegacyTitleGameSettings.English ? "Equipped" : "已选";
                var replacement = optionsForLane.FirstOrDefault(b => !b.GetComponentInChildren<Text>().text.StartsWith(marker));
                require(replacement != null && optionsForLane.Length >= 2, "The opening starter should have another skill.");
                ClickStandalone(replacement);
                yield return null;
                require(replacement.GetComponentInChildren<Text>().text.StartsWith(marker) &&
                    optionsForLane.Count(b => b.GetComponentInChildren<Text>().text.StartsWith(marker)) == 1,
                    "Only the replacement skill may be equipped in the selected lane.");
                foreach (var step in capture("DraftEquipped")) yield return step;
                foreach (var side in new[] { left, right })
                {
                    ClickStandalone(side.Find("Member List").GetComponent<Button>());
                    foreach (var step in capture(side == left ? "DraftMembers" : "DraftRivals")) yield return step;
                    var list = overlay.Find("Member List Layer/AllPanel");
                    require(!confirm.IsInteractable() && list.GetComponentsInChildren<Button>().Count(b =>
                        b.isActiveAndEnabled && b.IsInteractable()) == 5, "Only the five visible starters may receive input.");
                    ClickStandalone(list.Find("Starter 5").GetComponent<Button>());
                    yield return null;
                    require(confirm.IsInteractable(), "Selecting a lane should restore draft controls.");
                }
                foreach (var step in capture("DraftTarget")) yield return step;
                foreach (var side in new[] { left, right })
                    require(side.Find("Hero Profile").gameObject.activeInHierarchy &&
                        side.Find("Hero Profile/Viewport/Content/BaseInfo/HeroIcon/productIcon").GetComponent<Image>().sprite != null,
                        "The comparison should show both selected heroes.");
                var role = right.Find("Role Filter").GetComponent<Dropdown>();
                ClickStandalone(role);
                yield return new WaitForSecondsRealtime(.24f);
                foreach (var step in capture("DraftRoleOptions")) yield return step;
                var options = role.GetComponentsInChildren<Toggle>().Where(t => t.isActiveAndEnabled).ToArray();
                require(options.Length == 7, "The role list must offer All and six roles.");
                int count = Cards(right).Length;
                ClickStandalone(options[1]);
                yield return new WaitForSecondsRealtime(.26f);
                require(role.value == 1 && Cards(right).Length < count, "Selecting a role must filter that side.");
                foreach (var step in capture("DraftFilter")) yield return step;
                require(right.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Hero Skill "))
                    .All(b => !b.IsInteractable()), "Opposing skills must stay read-only.");
                ClickStandalone(confirm);
            }
            yield return null;
            require(!overlay.gameObject.activeInHierarchy && entry.IsInteractable() && board.IsComplete == complete,
                "Closing details changed the draft or left the board blocked.");
            if (complete)
                foreach (var step in capture("DraftReturn")) yield return step;
        }
    }
}
#endif
