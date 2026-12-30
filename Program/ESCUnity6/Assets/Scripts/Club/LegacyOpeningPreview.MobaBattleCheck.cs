#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Option = ESportsClub.Simulation.LegacyMobaBattleOptionKind;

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
            foreach (var step in InspectManualRetreat(press, button, capture, require)) yield return step;
            press("Btn_Battle");
            require(home.IsMobaMatchRunning && !home.CaptureCompletedDraft().manualBattles,
                "Return to automatic spectating without settling the whole match.");
        }

        private IEnumerable InspectManualRetreat(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            // Early ganks and duels only offer a fighting retreat or calling off the attack.
            // Use the live controls to reach a team fight with an actual escape roll.
            bool checkedBanner = false;
            while (home.IsMobaMatchRunning)
            {
                while (home.IsMobaMatchRunning && button("Fight") == null) yield return null;
                if (!home.IsMobaMatchRunning) break;
                yield return null;
                if (button("Escape") != null) break;
                press(button("GiveUp") != null ? "GiveUp" : button("FightAndEscape") != null ? "FightAndEscape" : "Fight");
                press("Confirm");
                while (home.IsMobaMatchRunning && !button("Btn_Battle").IsInteractable())
                {
                    yield return null;
                    if (button("EscapeSuccess") != null) press("EscapeSuccess");
                    else if (button("AIGiveup") != null) press("AIGiveup");
                    else if (home.GetComponentInChildren<LegacyOpeningMobaBattlePlayback>() is { } page)
                    {
                        // The result can be instantiated by the previous click in this frame.
                        // Wait for the new panel to render before checking the real raycast.
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        var skip = page.transform.Find("Btn_QuickFinish").GetComponent<Button>();
                        if (skip.isActiveAndEnabled)
                        {
                            ClickStandalone(skip);
                            yield return null;
                        }
                        if (!checkedBanner && page.transform.Find("Retreat Banner") is RectTransform banner)
                        {
                            checkedBanner = true;
                            var image = banner.GetComponent<Image>();
                            require(image.enabled && !image.raycastTarget && Mathf.Abs(banner.anchoredPosition.x) < 1,
                                "The fighting retreat should start at the centre without blocking inspection.");
                            foreach (var step in capture("FightingRetreat")) yield return step;
                            float until = Time.realtimeSinceStartup + 3;
                            while (image.enabled && Time.realtimeSinceStartup < until) yield return null;
                            require(!image.enabled && banner.anchoredPosition.x < 0 &&
                                banner.Find("Text").GetComponent<Text>().text == Localize("我方撤退成功", "Our team withdrew"),
                                "An ordered fighting retreat must settle at the home team's order.");
                        }
                        ClickStandalone(page.transform.Find("Btn_Back").GetComponent<Button>());
                    }
                }
            }

            var escape = button("Escape");
            require(escape != null, "Expected a team fight offering retreat.");
            var prompt = escape.GetComponentsInParent<RectTransform>().Single(t => t.name == "BeginPanel");
            var chance = escape.transform.Find("EscapeChance").GetComponent<Text>();
            Vector2 Position(string name) => ((RectTransform)prompt.Find("Options/OptionItem/" + name)).anchoredPosition;
            var attack = Position("FullOutput");
            var retreat = Position("Escape");
            require(attack.x < 0 && attack.y > 0 && retreat.x > 0 && retreat.y < 0 &&
                Position("Fight") == new Vector2(retreat.x, attack.y) &&
                Position("CounterAttack") == new Vector2(attack.x, retreat.y),
                "A four-order encounter should keep the two original columns and row order.");
            var tip = prompt.Find("OptionDetail");
            var rival = prompt.Find("Champions/Op/Champion/HeroIcon").GetComponent<Button>();
            ClickStandalone(rival);
            press("Fight");
            var before = home.CaptureCompletedDraft();
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(escape.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture("RetreatOdds")) yield return step;
            var detail = tip.Find("Text").GetComponent<Text>();
            var frame = (RectTransform)tip.Find("Bg");
            var description = RectTransformUtility.CalculateRelativeRectTransformBounds(frame, detail.rectTransform);
            require(frame.rect.Contains(description.min) && frame.rect.Contains(description.max),
                "The retreat calculation and failure rule must stay inside the visible border.");
            require(tip.gameObject.activeInHierarchy && !tip.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget) &&
                detail.text.Contains(Localize("基础成功率", "Base chance")) &&
                detail.text.Contains(Localize("意识差距", "Awareness difference")) && chance.text.Contains("%") &&
                detail.text.EndsWith(Localize("撤退失败则正常交战。", "If retreat fails, fight normally."), StringComparison.Ordinal) &&
                detail.text.Contains(chance.text) && detail.cachedTextGenerator.characterCountVisible >= detail.text.Length &&
                !prompt.Find("Detail").gameObject.activeSelf && before.pinnedBattlePlayer > 5,
                "Read the complete breakdown without covering a button or retaining the rival card.");
            ExecuteEvents.Execute(escape.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            var after = home.CaptureCompletedDraft();
            require(!tip.gameObject.activeSelf && prompt.Find("Detail").gameObject.activeSelf &&
                before.pinnedBattlePlayer == after.pinnedBattlePlayer && before.pendingBattle.Equals(after.pendingBattle) &&
                before.battleCount == after.battleCount, "Leaving the tooltip must restore the pin and keep the original order.");
            ClickStandalone(escape);
            require(prompt.Find("Effect").GetComponent<Text>().text.Contains(chance.text),
                "The selected retreat must quote the same probability as the tooltip.");
            press("Confirm");
            float deadline = Time.realtimeSinceStartup + 5;
            while (home.IsMobaMatchRunning && button("EscapeSuccess") == null && button("EscapeFail") == null &&
                Time.realtimeSinceStartup < deadline)
                yield return null;
            var notice = button("EscapeSuccess") ?? button("EscapeFail");
            require(notice != null, "A retreat roll must stop for acknowledgement.");
            bool failed = notice.name == "EscapeFail";
            var resolved = home.CaptureCompletedDraft();
            require(resolved.reviewingBattle && resolved.battleCount == before.battleCount + 1 &&
                resolved.battles[^1].tick == before.pendingBattle.tick && resolved.battles[^1].kind == Option.Escape &&
                resolved.pendingBattle.tick == 0 && !button("Btn_Battle").IsInteractable() && !button("Btn_Finish").IsInteractable() &&
                home.GetComponentInChildren<LegacyOpeningMobaBattlePlayback>() == null &&
                notice.transform.Find("Text").GetComponent<Text>().text ==
                    (failed ? Localize("撤退失败", "Retreat failed") : Localize("撤退成功", "Retreat successful")),
                "Commit one decision and wait behind the original feedback panel.");
            foreach (var step in capture(notice.name)) yield return step;
            ClickStandalone(notice);
            if (failed)
            {
                var battle = home.GetComponentInChildren<LegacyOpeningMobaBattlePlayback>();
                require(battle != null && battle.transform.Find("Bg/Title").GetComponent<Text>().text
                    .StartsWith(Localize("第 1/", "Hit 1/"), StringComparison.Ordinal),
                    "A failed retreat must start at the first strike after acknowledgement.");
                yield return null;
                ClickStandalone(battle.transform.Find("Btn_QuickFinish").GetComponent<Button>());
                foreach (var step in capture("RetreatResult")) yield return step;
                ClickStandalone(battle.transform.Find("Btn_Back").GetComponent<Button>());
            }
            var resumed = home.CaptureCompletedDraft();
            require(!resumed.reviewingBattle && resumed.liveTick == resolved.liveTick &&
                resumed.battleCount == resolved.battleCount && button("Btn_Battle").IsInteractable() &&
                button("Btn_Finish").IsInteractable(), "Resume at this tick without issuing the order twice.");
        }

        private IEnumerable InspectRetreatReplay(LegacyOpeningMobaResult game, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var decisions = game.Replay.CaptureDecisions();
            require(decisions.Length > 1 && decisions[^1].kind == Option.Escape, "The replay must include the final retreat.");
            float deadline = Time.realtimeSinceStartup + 15;
            while (button("Btn_Tactic")?.IsInteractable() != true && Time.realtimeSinceStartup < deadline) yield return null;
            press("Btn_Tactic");
            yield return null;
            for (int i = 1; i < decisions.Length && button("Next Battle")?.IsInteractable() == true; i++)
            {
                press("Next Battle");
                yield return null;
            }
            var page = home.GetComponentInChildren<LegacyOpeningMobaBattlePlayback>();
            require(page != null && button("EscapeFail") == null && button("EscapeSuccess") == null && button("Fight") == null,
                "Replay a committed retreat without prompting for a second decision or acknowledgement.");
            var log = page.transform.Find("Log/Scroll View/Viewport/Content/Text").GetComponent<Text>().text;
            bool failed = log.Contains(Localize("撤退失败 · ", "Escape failed · "));
            require(log.Contains(Localize(" · 撤退 · ", " · Retreat · ")) &&
                (failed || log.Contains(Localize("我方撤退成功", "Our team withdrew"))) &&
                page.transform.Find("Replay Battle").gameObject.activeSelf == failed,
                "Only a failed retreat has strikes to replay.");
            if (!failed)
            {
                var rewards = page.GetComponentsInChildren<Text>().Where(t => t.name is "ExpValue" or "GoldValue").ToArray();
                require(rewards.Length >= 2 && rewards.All(t => t.text == "0"),
                    "An immediate retreat cannot award experience or gold.");
            }
            foreach (var step in capture("RetreatReplay")) yield return step;
            ClickStandalone(page.transform.Find("Btn_Back").GetComponent<Button>());
            yield return null;
            require(button("Btn_Finish").IsInteractable() && game.Replay.CaptureDecisions().SequenceEqual(decisions),
                "Leave the report with the original recording intact.");
        }
    }
}
#endif
