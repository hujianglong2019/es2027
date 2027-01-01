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
        private static void CheckBattleSound(Action click, Action<bool, string> require)
        {
            int before = LegacyTitleSettingsView.PlayedClicks;
            click();
            require(LegacyTitleSettingsView.PlayedClicks == before + 1,
                "Each battle button must play exactly one click1 sound.");
        }

        private IEnumerable InspectManualBattle(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            CheckEditedBattleRoster(require);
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
            var spectator = home.GetComponentsInChildren<Transform>().Single(t => t.name == "MOBA Spectator");
            var battlefield = spectator.Find("Map Area/Battlefield");
            var controls = spectator.Find("UIMobaGameController");
            while (!battlefield.Find("BattleEffect") && button("Fight") == null && home.IsMobaMatchRunning &&
                Time.realtimeSinceStartup < until)
                yield return null;
            var effect = (RectTransform)battlefield.Find("BattleEffect");
            require(effect && !controls.gameObject.activeSelf && !spectator.Find("Battle Orders") &&
                effect.Find("GanTanHao").GetComponent<Image>().sprite.name == "Gantanhao" &&
                effect.Find("Quan (1)").GetComponent<Image>().sprite.name == "Te-xiao_1" &&
                effect.Find("Quan (2)").GetComponent<Image>().sprite.name == "Te-xiao_1",
                "Mark the lane front before asking for a battle order.");
            var gameClock = spectator.Find("GameScoreBoard/stat/Time").GetComponent<Text>();
            string frozen = gameClock.text;
            var pending = home.CaptureCompletedDraft().pendingBattle;
            double started = Time.unscaledTimeAsDouble;
            float firstFrame = Time.unscaledDeltaTime;
            while (effect && Time.unscaledTimeAsDouble < started + .2) yield return null;
            require(effect && effect.Find("Quan (1)").localScale.x > 1 && pending.tick > 0 &&
                pending.index < 0 && gameClock.text == frozen, "Show the expanding ring while the match clock is stopped.");
            foreach (var step in capture("Approach")) yield return step;
            while (button("Fight") == null && home.IsMobaMatchRunning && Time.realtimeSinceStartup < until)
                yield return null;
            require(button("Fight") != null && (!effect || !effect.gameObject.activeSelf) &&
                controls.gameObject.activeSelf && gameClock.text == frozen &&
                Time.unscaledTimeAsDouble - started + firstFrame >= .99 &&
                pending.Equals(home.CaptureCompletedDraft().pendingBattle),
                "Open the same unissued order after one second, independent of the X4 match speed.");
            // Wait for the newly activated order canvas to take part in raycasts.
            yield return null;
            foreach (var step in capture("Prompt")) yield return step;
            var prompt = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "BeginPanel" && t.parent.name == "Battle Orders");
            Button Portrait(string side) => prompt.Find("Champions/" + side + "/Champion/HeroIcon").GetComponent<Button>();
            var strips = prompt.Find("Champions").GetComponentsInChildren<Text>().Where(t => t.name == "TextLevel").ToArray();
            var ranks = Resources.Load<LegacyOpeningMobaDraftBoard>("UI/Club/moba_active_draft");
            bool IsRank(Text value) => Enumerable.Range(0, 6).Any(rank => value.text == ranks.MasteryName(rank)) &&
                value.cachedTextGenerator.lineCount == 1 && value.cachedTextGenerator.characterCountVisible >= value.text.Length;
            require(strips.Length >= 2 && strips.All(IsRank), "Keep each localized mastery readable on its portrait.");
            var rating = prompt.Find("Detail/Player/overall");
            var unknown = prompt.Find("Detail/Player/Unknown");
            ClickStandalone(Portrait("Self"));
            yield return null;
            require(rating.gameObject.activeInHierarchy && !unknown.gameObject.activeInHierarchy &&
                rating.Find("starMask").childCount == 5 && ((RectTransform)rating.Find("starMask")).sizeDelta.x > 0,
                "The first pinned portrait must show the actual home player's overall rating.");
            foreach (var step in capture("HomeStars")) yield return step;
            string homeEffects = prompt.Find("BuffDetail/Effect Viewport/Content").GetComponent<Text>().text;
            ClickStandalone(Portrait("Op"));
            yield return null;
            require(rating.gameObject.activeInHierarchy != unknown.gameObject.activeInHierarchy,
                "A pinned opponent must show either scouted stars or the unknown caption.");
            foreach (var step in capture("RivalStars")) yield return step;
            var effects = (RectTransform)prompt.Find("BuffDetail");
            foreach (var step in InspectLongEffects(effects, capture, require)) yield return step;
            ClickStandalone(Portrait("Self"));
            yield return null;
            var reset = effects.Find("Effect Viewport").GetComponent<ScrollRect>();
            foreach (var step in capture("EffectsReturn")) yield return step;
            require(reset.content.GetComponent<Text>().text == homeEffects,
                "The reopened effect list belongs to a different combatant.");
            require(Mathf.Abs(reset.content.anchoredPosition.y) < .5f,
                $"The restored effect list was scrolled by {reset.content.anchoredPosition.y}.");
            require(reset.verticalScrollbar.gameObject.activeSelf == (reset.content.rect.height > reset.viewport.rect.height + .01f),
                $"Incorrect scrollbar on {reset.content.rect.height} units of text in {reset.viewport.rect.height}.");
            ClickStandalone(Portrait("Self"));
            yield return null;
            CheckBattleSound(() => press("Fight"), require);
            foreach (var step in capture("Orders")) yield return step;
            require(button("Confirm")?.IsInteractable() == true, "Review the selected order before confirming.");
            CheckBattleSound(() => press("Confirm"), require);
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
            var currentLine = page.transform.Find("Log/Current Hit").GetComponent<Text>();
            var history = page.transform.Find("Log/Scroll View/Viewport/Content/Text").GetComponent<Text>();
            string damageKey = Localize("伤害 ", " damage");
            string initialLog = history.text;
            string windup = currentLine.text;
            require(Moved() && history.gameObject.activeInHierarchy && !initialLog.Contains(damageKey) &&
                !windup.Contains(damageKey) && windup.Contains(Localize("目标剩余生命值", "Target HP")),
                "Before impact show the target's current HP without leaking damage or kills.");
            foreach (var step in capture("Attack")) yield return step;
            while (!Visible("Strike Impact") && Time.realtimeSinceStartup < until) yield return null;
            require(Visible("Strike Impact"), "The receiving hero needs the matching impact sprite.");
            var mark = page.GetComponentsInChildren<Image>().Single(image => image.name == "Strike Impact");
            require(mark.sprite.name.StartsWith("icon_attack_", StringComparison.Ordinal) && !mark.raycastTarget,
                "The old common2 impact art must not block the portrait.");
            string resolved = currentLine.text;
            string firstHit = resolved.Split('\n')[0];
            require(resolved.Contains(damageKey) && firstHit.StartsWith(windup.Split('\n')[0], StringComparison.Ordinal) &&
                history.text == initialLog, "The damage and HP must update on the same strike as the impact.");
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
                require(history.text.EndsWith(firstHit, StringComparison.Ordinal) && currentLine.text.Contains(damageKey),
                    "Only earlier hits should appear above the selected one.");
                ClickStandalone(Control("Previous Hit"));
                yield return null;
                require(history.text == initialLog && currentLine.text == resolved, "Stepping back must rewind the log and HP.");
            }
            CheckBattleSound(() => ClickStandalone(Control("Btn_QuickFinish")), require);
            foreach (var step in capture("Summary")) yield return step;
            var names = page.transform.Find("Champions").GetComponentsInChildren<Text>().Where(t => t.name == "Player").ToArray();
            require(names.Length == heroes.Length && names.All(t => t.text.Length >= 14 && !t.text.Contains("…") &&
                t.cachedTextGenerator.characterCountVisible >= t.text.Length), "Show the full name and defeat status by the result bars.");
            var battleRows = page.transform.Find("Champions").GetComponentsInChildren<Text>();
            var levels = battleRows.Where(t => t.name == "Match Level").ToArray();
            var shown = battleRows.Where(t => t.name == "TextLevel").ToArray();
            require(levels.Length == names.Length && levels.All(t => !t.raycastTarget && t.text.StartsWith("Lv.") &&
                t.cachedTextGenerator.characterCountVisible >= t.text.Length) &&
                shown.Length == strips.Length && shown.All(IsRank), "Keep match levels separate from mastery in both teams.");
            ClickStandalone(Control("Replay Battle"));
            until = Time.realtimeSinceStartup + 5;
            while (!Moved() && Time.realtimeSinceStartup < until) yield return null;
            require(Moved() && currentLine.text == windup && history.text == initialLog,
                "A replay must restart at opening health with a clean history.");
            int beforeMute = LegacyTitleSettingsView.PlayedClicks;
            float volume = AudioListener.volume;
            try
            {
                AudioListener.volume = 0;
                ClickStandalone(Control("Btn_QuickFinish"));
                require(LegacyTitleSettingsView.PlayedClicks == beforeMute, "Muted quick finish must remain silent.");
            }
            finally
            {
                AudioListener.volume = volume;
            }
            yield return null;
            CheckBattleSound(() => ClickStandalone(Control("Btn_Back")), require);
            yield return null;
            foreach (var step in InspectManualRetreat(press, button, capture, require)) yield return step;
            press("Btn_Battle");
            require(home.IsMobaMatchRunning && !home.CaptureCompletedDraft().manualBattles,
                "Return to automatic spectating without settling the whole match.");
        }

        private void CheckEditedBattleRoster(Action<bool, string> require)
        {
            Canvas.ForceUpdateCanvases();
            var hud = home.GetComponentsInChildren<Transform>().Single(t => t.name == "MOBA Spectator");
            var labels = hud.GetComponentsInChildren<Text>().Where(t => t.name == "txt_name" &&
                t.transform.parent.name.StartsWith("PlayerInfo", StringComparison.Ordinal)).ToArray();
            string ending = Localize("海岸职业竞技俱乐部训练队长", "NorthWindTrainingCaptain");
            require(labels.Length == 10 && labels.All(t => t.text.EndsWith(ending, StringComparison.Ordinal) &&
                t.cachedTextGenerator.lineCount == 1 && t.cachedTextGenerator.characterCountVisible >= t.text.Length),
                "Display all ten edited nicknames in single rows without covering the hero portraits.");
        }

        private static IEnumerable InspectLongEffects(RectTransform panel, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            // Keep the real opponent's name. Only extend the list of effects to exercise the scrollbar.
            var list = panel.Find("Effect Viewport").GetComponent<ScrollRect>();
            var caption = panel.Find("Title").GetComponent<Text>();
            var body = list.content.GetComponent<Text>();
            var nickname = panel.parent.Find("Detail/Player/name/name").GetComponent<Text>();
            require(nickname.text.StartsWith("B", StringComparison.Ordinal) && nickname.text.Length >= 14,
                "The pinned opponent must retain the full edited nickname.");
            var name = nickname.text + Localize(" · 交锋前", " · Before battle");
            var example = body.text + "\n" + string.Join("\n", Enumerable.Range(1, 5).Select(i =>
                Localize($"海岸职业竞技俱乐部第{i}号练习生 · 熟练度压制 -35% · 无视保护",
                    $"NorthWindAcademyReserve{i} · Mastery -35% · Ignores protection")));
            LegacyOpeningMobaBattlePlayback.ShowEffects(panel, name, example);
            foreach (var step in capture("LongEffects")) yield return step;
            require(nickname.cachedTextGenerator.characterCountVisible >= nickname.text.Length,
                "The full nickname must fit above the rating strip.");
            require(list.verticalScrollbar.gameObject.activeInHierarchy &&
                list.content.rect.height > list.viewport.rect.height && list.verticalNormalizedPosition > .99f &&
                caption.cachedTextGenerator.characterCountVisible >= name.Length &&
                body.cachedTextGenerator.characterCountVisible >= example.Length,
                "The complete matchup list must fit its scroll content and retain the full title.");
            var target = RectTransformUtility.WorldToScreenPoint(null, list.viewport.TransformPoint(list.viewport.rect.center));
            for (int i = 0; i < 18 && list.verticalNormalizedPosition > .01f; i++)
            {
                var pointer = new PointerEventData(EventSystem.current) { position = target, scrollDelta = Vector2.down };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 &&
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler) == list.gameObject,
                    "A wheel event over the pinned matchup must reach the effect list.");
                yield return null;
            }
            require(list.verticalNormalizedPosition < .01f && caption.text == name && body.text == example,
                "The pinned detail must stay open through its last matchup.");
            foreach (var step in capture("LastEffect")) yield return step;
        }

        private string expectedFailedRetreat;

        private IEnumerable InspectFailedRetreatHint(Transform page, string shot, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            yield return null;
            ClickStandalone(page.Find("Pause Battle").GetComponent<Button>());
            yield return null;
            var info = page.Find("Option/Self/i");
            var icon = (RectTransform)info.Find("Image");
            var panel = (RectTransform)info.Find("Panel");
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, icon.TransformPoint(icon.rect.center))
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && hits[0].gameObject == icon.gameObject,
                "The player's retreat info icon must be reachable during a strike.");
            var title = page.Find("Bg/Title").GetComponent<Text>();
            string strike = title.text;
            ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture(shot)) yield return step;
            var body = panel.Find("Text").GetComponent<Text>();
            var border = (RectTransform)panel.Find("Bg");
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(border, body.rectTransform);
            require(panel.gameObject.activeInHierarchy && body.text == expectedFailedRetreat &&
                body.cachedTextGenerator.characterCountVisible >= body.text.Length &&
                border.rect.Contains(bounds.min) && border.rect.Contains(bounds.max) &&
                !panel.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget),
                "Read the original odds and modifiers with the failed outcome, without clipping or blocking input.");
            ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!panel.gameObject.activeSelf && title.text == strike,
                "Leaving the order hint must keep the same paused strike.");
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
            expectedFailedRetreat = detail.text.Replace(Localize("撤退失败则正常交战。", "If retreat fails, fight normally."),
                Localize("撤退失败，正常交战。", "Escape failed. Fighting normally."));
            ExecuteEvents.Execute(escape.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            var after = home.CaptureCompletedDraft();
            require(!tip.gameObject.activeSelf && prompt.Find("Detail").gameObject.activeSelf &&
                before.pinnedBattlePlayer == after.pinnedBattlePlayer && before.pendingBattle.Equals(after.pendingBattle) &&
                before.battleCount == after.battleCount, "Leaving the tooltip must restore the pin and keep the original order.");
            CheckBattleSound(() => ClickStandalone(escape), require);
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
            CheckBattleSound(() => ClickStandalone(notice), require);
            Debug.Log("Battle click1 confirmed for orders, confirmation, skip, back and retreat. Muted skip stayed silent.");
            if (failed)
            {
                var battle = home.GetComponentInChildren<LegacyOpeningMobaBattlePlayback>();
                require(battle != null && battle.transform.Find("Bg/Title").GetComponent<Text>().text
                    .StartsWith(Localize("第 1/", "Hit 1/"), StringComparison.Ordinal),
                    "A failed retreat must start at the first strike after acknowledgement.");
                foreach (var step in InspectFailedRetreatHint(battle.transform, "RetreatOrderHint", capture, require))
                    yield return step;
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
            CheckEditedBattleRoster(require);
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
            if (failed)
            {
                ClickStandalone(page.transform.Find("Replay Battle").GetComponent<Button>());
                foreach (var step in InspectFailedRetreatHint(page.transform, "RetreatReplayHint", capture, require))
                    yield return step;
                ClickStandalone(page.transform.Find("Btn_QuickFinish").GetComponent<Button>());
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
