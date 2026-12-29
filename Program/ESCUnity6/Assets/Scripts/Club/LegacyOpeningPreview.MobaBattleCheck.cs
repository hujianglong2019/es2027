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
        private IEnumerable InspectManualBattle(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            press("Btn_Battle");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var mode = button("Btn_Battle").transform.Find("Text").GetComponent<Text>();
            require(mode.cachedTextGenerator.lineCount == 1 && mode.cachedTextGenerator.characterCountVisible >= mode.text.Length,
                "The manual mode caption must fit in the live controls.");
            for (int i = 0; i < 3 && button("Btn_PlaySpeed").GetComponentInChildren<Text>().text != "X4"; i++)
                press("Btn_PlaySpeed");
            press("Btn_Play");
            float until = Time.realtimeSinceStartup + 90;
            while (button("Fight") == null && home.IsMobaMatchRunning && Time.realtimeSinceStartup < until)
                yield return null;
            require(button("Fight") != null, "Manual mode must open the battle orders.");
            // Wait for the newly activated order canvas to take part in raycasts.
            yield return null;
            foreach (var step in capture("Prompt")) yield return step;
            var prompt = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "BeginPanel" && t.parent.name == "Battle Orders");
            Button Portrait(string side) => prompt.Find("Champions/" + side + "/Champion/HeroIcon").GetComponent<Button>();
            var rating = prompt.Find("Detail/Player/overall");
            var unknown = prompt.Find("Detail/Player/Unknown");
            ClickStandalone(Portrait("Self"));
            yield return null;
            require(rating.gameObject.activeInHierarchy && !unknown.gameObject.activeInHierarchy &&
                rating.Find("starMask").childCount == 5 && ((RectTransform)rating.Find("starMask")).sizeDelta.x > 0,
                "The first pinned portrait must show the actual home player's overall rating.");
            foreach (var step in capture("HomeStars")) yield return step;
            ClickStandalone(Portrait("Op"));
            yield return null;
            require(rating.gameObject.activeInHierarchy != unknown.gameObject.activeInHierarchy,
                "A pinned opponent must show either scouted stars or the unknown caption.");
            foreach (var step in capture("RivalStars")) yield return step;
            ClickStandalone(Portrait("Op"));
            yield return null;
            press("Fight");
            foreach (var step in capture("Orders")) yield return step;
            require(button("Confirm")?.IsInteractable() == true, "Review the selected order before confirming.");
            press("Confirm");
            until = Time.realtimeSinceStartup + 10;
            var page = home.GetComponentInChildren<LegacyOpeningMobaBattlePlayback>();
            while (page == null && Time.realtimeSinceStartup < until)
            {
                yield return null;
                page = home.GetComponentInChildren<LegacyOpeningMobaBattlePlayback>();
            }
            require(page != null, "Expected the live battle result page.");
            Button Control(string name) => page.transform.Find(name).GetComponent<Button>();
            var heroes = page.GetComponentsInChildren<RectTransform>().Where(rect => rect.name == "Champion" &&
                rect.parent.name.StartsWith("Combatant ", StringComparison.Ordinal)).ToArray();
            require(heroes.Length >= 2 && Control("Btn_QuickFinish").isActiveAndEnabled,
                "Need a resolved encounter with both sides in the animation.");
            bool Moved() => heroes.Any(rect => Mathf.Abs(rect.anchoredPosition.x) > 211);
            bool Visible(string name) => page.GetComponentsInChildren<Image>().Any(image => image.name == name);
            until = Time.realtimeSinceStartup + 5;
            while (!Moved() && Time.realtimeSinceStartup < until) yield return null;
            require(Moved(), "An attack must follow its original side's clip.");
            foreach (var step in capture("Attack")) yield return step;
            while (!Visible("Strike Impact") && Time.realtimeSinceStartup < until) yield return null;
            require(Visible("Strike Impact"), "The receiving hero needs the matching impact sprite.");
            var mark = page.GetComponentsInChildren<Image>().Single(image => image.name == "Strike Impact");
            require(mark.sprite.name.StartsWith("icon_attack_", StringComparison.Ordinal) && !mark.raycastTarget,
                "The old common2 impact art must not block the portrait.");
            Debug.Log("Manual battle contact " + mark.sprite.name);
            foreach (var step in capture("Impact")) yield return step;
            ClickStandalone(Control("Pause Battle"));
            foreach (var step in capture("Hold")) yield return step;
            require(!Moved() && !Visible("Strike Impact") && !Visible("Strike HP Shine"),
                "A paused strike must display settled health without a stale flash.");
            if (Control("Next Hit").IsInteractable())
            {
                ClickStandalone(Control("Next Hit"));
                foreach (var step in capture("NextHit")) yield return step;
                ClickStandalone(Control("Previous Hit"));
                yield return null;
            }
            ClickStandalone(Control("Btn_QuickFinish"));
            foreach (var step in capture("Summary")) yield return step;
            ClickStandalone(Control("Replay Battle"));
            until = Time.realtimeSinceStartup + 5;
            while (!Moved() && Time.realtimeSinceStartup < until) yield return null;
            require(Moved(), "Replaying the encounter must restart the original attack.");
            ClickStandalone(Control("Btn_QuickFinish"));
            yield return null;
            ClickStandalone(Control("Btn_Back"));
            yield return null;
            press("Btn_Battle");
            require(home.IsMobaMatchRunning, "Finish the encounter without settling the whole match.");
        }
    }
}
#endif
