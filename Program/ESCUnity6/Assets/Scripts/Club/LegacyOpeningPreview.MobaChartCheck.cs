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
        private static Transform ChartPanel(string name) => GameObject.Find(name).transform;

        private static void CheckDamageColumns(bool dealt, bool taken, Action<bool, string> require)
        {
            var stats = ChartPanel("Spectator Statistics");
            require(stats.Find("Touggle/1").GetComponent<Toggle>().isOn == dealt &&
                stats.Find("Touggle/2").GetComponent<Toggle>().isOn == taken, "Check both damage filters.");
            foreach (var path in new[] { "Blue/TeamBlue", "Red/TeamRed" })
            {
                var rows = stats.Find(path);
                for (int i = 0; i < 5; i++)
                {
                    var bars = rows.Find($"{i}/Data/Slider");
                    require(bars.GetChild(0).gameObject.activeSelf == dealt && bars.GetChild(1).gameObject.activeSelf == taken,
                        "Apply damage filters to all ten players.");
                }
            }
        }

        // The isolated MobaCup run supplies independent process restarts with its actual autosaves.
        private void SaveChartSample(string name)
        {
            var checkpoint = (recoverySave ?? save).Load();
            string sample = Path.Combine(Application.dataPath, "..", "Samples", name + ".json");
            File.WriteAllText(sample, JsonUtility.ToJson(checkpoint));
        }

        private IEnumerable InspectRestoredCharts(string phase, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            bool order = phase == "MobaOrdersResume";
            bool stats = phase == "MobaStatsResume";
            string target = order ? "Cancel Confirmation" : stats ? "Spectator Statistics" : "Spectator Economy";
            float until = Time.realtimeSinceStartup + 30;
            while (!GameObject.Find(target) && Time.realtimeSinceStartup < until) yield return null;
            require(home.IsMobaMatchRunning && GameObject.Find(target) != null, "Reopen the paused match in " + target);
            foreach (var step in capture("Restored")) yield return step;
            var draft = home.CaptureCompletedDraft();
            require(draft.liveTick > 0 && draft.liveCharts.hideDealt && !draft.liveCharts.hideTaken,
                "The saved match must keep the two filter settings.");
            if (order)
            {
                require(draft.pendingDiscardPrompt && draft.pendingTactics.customLanes, "Reopen the pending custom routing.");
                var dialog = ChartPanel(target).Find("Animation");
                ClickStandalone(dialog.Find("btn/btnCancel").GetComponent<Button>());
                foreach (var step in capture("Edit")) yield return step;
                var resume = home.CaptureCompletedDraft();
                require(!resume.pendingDiscardPrompt && resume.pendingTactics.laneMask == draft.pendingTactics.laneMask &&
                    resume.pendingTactics.instructions.SequenceEqual(draft.pendingTactics.instructions),
                    "Continue editing the restored orders, including the custom lane assignment.");
                ClickStandalone(ChartPanel("Live Tactics").Find("Button_Cancel").GetComponent<Button>());
                yield return null;
                ClickStandalone(dialog.Find("btn/btnConfirm").GetComponent<Button>());
                foreach (var step in capture("Discarded")) yield return step;
                require(!button("Btn_Tactic").interactable && !GameObject.Find("Live Tactics"),
                    "Discard the restored orders and retain the cooldown.");
            }
            else
            {
                if (stats) CheckDamageColumns(false, true, require);
                ClickStandalone(ChartPanel(target).Find("CloseBtn").GetComponent<Button>());
                foreach (var step in capture("Paused")) yield return step;
                require(home.CaptureCompletedDraft().liveTick == draft.liveTick && button("Btn_Play").IsInteractable() &&
                    button("Btn_Play").image.sprite.name == "btn_play",
                    "Reviewing a saved chart must not advance the match.");
            }
        }

        private IEnumerable InspectSpectatorHeroes(RectTransform hud, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var draft = home.CaptureCompletedDraft();
            string before = JsonUtility.ToJson(draft);
            var ids = draft.playerHeroes.Concat(draft.opponentHeroes).ToArray();
            require(ids.Length == 10 && draft.liveTick > 0, "Inspect the two complete lineups during the paused game.");
            var panel = (RectTransform)hud.Find("Spectator Hero Detail");
            var info = panel.Find("BaseInfo");
            var board = Resources.Load<LegacyOpeningMobaDraftBoard>("UI/Club/moba_active_draft");
            var corners = new Vector3[4];
            Transform Row(int i) => hud.Find((i < 5 ? "PlayerInfo" : "PlayerInfoRed") + (i % 5 == 0 ? "" : $" ({i % 5})"));
            PointerEventData Hover(int i)
            {
                var icon = Row(i).Find(i < 5 ? "champion" : "champion (1)");
                var pointer = DraftPointerAt(icon);
                var hit = pointer.pointerCurrentRaycast.gameObject;
                require(hit && ExecuteEvents.GetEventHandler<IPointerEnterHandler>(hit) == icon.gameObject &&
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == Row(i).gameObject,
                    $"Hover hero {i} while leaving the click on its player row. Hit {hit?.name}.");
                ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Canvas.ForceUpdateCanvases();
                return pointer;
            }
            for (int i = 0; i < ids.Length; i++)
            {
                var pointer = Hover(i);
                if (i == 0 || i == 9)
                    foreach (var step in capture(i == 0 ? "BlueHero" : "RedHero")) yield return step;
                var hero = league.DevelopmentRules.GetChampion(ids[i]);
                panel.GetWorldCorners(corners);
                require(panel.gameObject.activeInHierarchy && panel.Find("Skill") == null &&
                    corners.All(p => hud.rect.Contains(hud.InverseTransformPoint(p))) &&
                    !RectTransformUtility.RectangleContainsScreenPoint(panel, pointer.position, pointer.enterEventCamera) &&
                    !panel.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget),
                    $"Fit hero {i}'s public profile beside its portrait without intercepting input.");
                require(DisplayedChampion(info, board).Id == hero.Id &&
                    Mathf.Approximately(info.Find("ATT1/slider/sVlue").localScale.x, hero.Defense / 10f) &&
                    Mathf.Approximately(info.Find("ATT2/slider/sVlue").localScale.x, hero.Offense / 10f) &&
                    info.Find("EquipmentReq/StrongTime (1)").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0 &&
                    panel.Find("Collocation/BeRestraint/text").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("劣势英雄", "Weak against"),
                    $"Show the drafted champion, attributes and matchups for player {i}.");
                ExecuteEvents.ExecuteHierarchy(pointer.pointerCurrentRaycast.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!panel.gameObject.activeSelf, "Leaving a spectator portrait hides the hero detail.");
            }
            require(JsonUtility.ToJson(home.CaptureCompletedDraft()) == before, "Hovering must not change the paused match or selection.");
            int other = draft.livePlayer == 9 ? 0 : 9;
            var click = Hover(other);
            click.pointerPressRaycast = click.pointerCurrentRaycast;
            var target = click.pointerCurrentRaycast.gameObject;
            ExecuteEvents.ExecuteHierarchy(target, click, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(target, click, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(target, click, ExecuteEvents.pointerClickHandler);
            require(!panel.gameObject.activeSelf && Row(other).Find("selected").gameObject.activeInHierarchy &&
                home.CaptureCompletedDraft().livePlayer == other, "Click through the portrait to select the actual starter.");
            ClickStandalone(Row(draft.livePlayer).GetComponent<Button>());
            require(JsonUtility.ToJson(home.CaptureCompletedDraft()) == before, "Return to the same paused view and game tick.");
            Hover(draft.livePlayer);
            require(panel.gameObject.activeSelf, "Leave the profile open as the statistics window takes focus.");
        }

        private IEnumerable InspectLiveCharts(bool saveSamples, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var hud = (RectTransform)ChartPanel("MOBA Spectator");
            foreach (var step in InspectSpectatorHeroes(hud, capture, require)) yield return step;
            var clock = hud.Find("GameScoreBoard/stat/Time").GetComponent<Text>();
            string pausedAt = clock.text;
            bool Paused() => button("Btn_Play").image.sprite.name == "btn_play";
            var hints = hud.GetComponentsInChildren<LegacyOpeningMobaDraftHeroHint>(true);
            void CheckHints(bool available) => require(hints.Length == 10 && hints.All(h => h.isActiveAndEnabled == available) &&
                !hud.Find("Spectator Hero Detail").gameObject.activeSelf, "Only the exposed lineup can show a hero profile.");
            press("Btn_Statistic");
            foreach (var step in capture("Stats")) yield return step;
            CheckHints(false);
            CheckDamageColumns(true, true, require);
            var stats = ChartPanel("Spectator Statistics");
            ClickStandalone(stats.Find("Touggle/1").GetComponent<Toggle>());
            foreach (var step in capture("Filtered")) yield return step;
            CheckDamageColumns(false, true, require);
            if (saveSamples) SaveChartSample("MobaStatsResume");
            ClickStandalone(stats.Find("CloseBtn").GetComponent<Button>());
            yield return null;
            press("Btn_Economic");
            foreach (var step in capture("Gold")) yield return step;
            CheckHints(false);
            if (saveSamples) SaveChartSample("MobaGoldResume");
            ClickStandalone(ChartPanel("Spectator Economy").Find("CloseBtn").GetComponent<Button>());
            yield return null;
            CheckHints(true);
            require(Paused() && clock.text == pausedAt, "Closing either chart must preserve a manual pause.");
            press("Btn_Play");
            yield return null;
            press("Btn_Economic");
            string held = clock.text;
            yield return null;
            press("Btn_Statistic");
            foreach (var step in capture("ChartSwitch")) yield return step;
            require(Paused() && clock.text == held && !GameObject.Find("Spectator Economy"),
                "Switch charts without advancing the running match.");
            CheckDamageColumns(false, true, require);
            ClickStandalone(ChartPanel("Spectator Statistics").Find("CloseBtn").GetComponent<Button>());
            require(!Paused() && (recoverySave ?? save).Load().draft.liveCharts.open == LegacyOpeningSave.LiveChart.None,
                "Resume play and clear the open chart from the checkpoint.");
            float limit = Time.realtimeSinceStartup + 4;
            while (clock.text == held && Time.realtimeSinceStartup < limit) yield return null;
            require(clock.text != held, "Closing the last chart must restart the match clock.");
            press("Btn_Play");
            require(Paused(), "Allow a new manual pause after the temporary chart pause.");
            press("Btn_Tactic");
            foreach (var step in capture("TacticalPause")) yield return step;
            CheckHints(false);
            var tactics = ChartPanel("Live Tactics");
            var panel = tactics.Find("Tactics Panel");
            var instructions = panel.Find("Early/Gank/Jungle").GetComponentInChildren<Dropdown>();
            int original = instructions.value;
            ClickStandalone(instructions);
            yield return null;
            ClickStandalone(instructions.transform.Find("Dropdown List").GetComponentsInChildren<Toggle>()
                [(original + 1) % instructions.options.Count]);
            for (int i = 0; i < 60 && instructions.transform.Find("Dropdown List") != null; i++) yield return null;
            var custom = panel.Find("Late/Attack/Toggles/Custom").GetComponent<Toggle>();
            if (!custom.isOn) ClickStandalone(custom);
            yield return null;
            var lanes = panel.Find("Late/Attack/CustomPanel/Top/Positions");
            var choice = lanes.GetComponentsInChildren<Toggle>().First(t => !t.isOn && t.IsInteractable());
            ClickStandalone(choice);
            foreach (var step in capture("CustomLane")) yield return step;
            require(instructions.value != original && custom.isOn && choice.isOn, "Change one instruction and the custom lane.");
            ClickStandalone(tactics.Find("Button_Cancel").GetComponent<Button>());
            foreach (var step in capture("Discard")) yield return step;
            if (saveSamples) SaveChartSample("MobaOrdersResume");
            var dialog = ChartPanel("Cancel Confirmation").Find("Animation");
            ClickStandalone(dialog.Find("btn/btnCancel").GetComponent<Button>());
            yield return null;
            require(instructions.value != original && choice.isOn, "Going back to the editor must retain the pending orders.");
            ClickStandalone(tactics.Find("Button_Cancel").GetComponent<Button>());
            yield return null;
            ClickStandalone(dialog.Find("btn/btnConfirm").GetComponent<Button>());
            foreach (var step in capture("Resume")) yield return step;
            require(!button("Btn_Tactic").interactable && home.IsMobaMatchRunning, "Resume with the five-minute cooldown.");
        }

        private static IEnumerable InspectGoldLeads(Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var chart = (RectTransform)ChartPanel("Spectator Economy");
            var scroll = chart.Find("Scroll View").GetComponent<ScrollRect>();
            var line = (RectTransform)scroll.content.Find("Blue/Hline");
            var corners = new Vector3[4];
            int tested = 0;
            foreach (string side in new[] { "Blue", "Red" })
            {
                var card = (RectTransform)chart.Find(side + "Detal");
                var markers = scroll.content.Find(side).GetComponentsInChildren<RectTransform>()
                    .Where(node => node.name.StartsWith("Gap ", StringComparison.Ordinal) && node.anchoredPosition.y != 0);
                foreach (var marker in markers)
                {
                    var pointer = DraftPointerAt(marker);
                    if (pointer.pointerCurrentRaycast.gameObject != marker.gameObject)
                        continue;
                    ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    foreach (var step in capture("GoldLead" + side)) yield return step;
                    var label = card.Find("Text").GetComponent<Text>();
                    string leader = side == "Blue" ? LegacyTitleGameSettings.Localize("蓝方领先", "Blue leads by") :
                        LegacyTitleGameSettings.Localize("红方领先", "Red leads by");
                    card.GetWorldCorners(corners);
                    require(card.gameObject.activeInHierarchy && label.text.StartsWith(marker.name.Substring(4) + ":00\n" + leader) &&
                        label.cachedTextGenerator.characterCountVisible >= label.text.Length &&
                        corners.All(p => chart.rect.Contains(chart.InverseTransformPoint(p))) &&
                        !card.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget) &&
                        DraftPointerAt(marker).pointerCurrentRaycast.gameObject == marker.gameObject,
                        $"Hover the {side} lead without clipping the minute, amount or original team card.");
                    require(line.gameObject.activeInHierarchy && !line.GetComponent<Image>().raycastTarget &&
                        Mathf.Abs(line.InverseTransformPoint(marker.position).x - line.rect.center.x) < 1f &&
                        !chart.Find("Economy Tooltip").gameObject.activeSelf,
                        "Align the minute guide with the gold point without showing an event summary.");
                    ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                    require(!card.gameObject.activeSelf && !line.gameObject.activeSelf,
                        "Leaving the gold point must clear the readout and its guide.");
                    ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    pointer.scrollDelta = Vector2.down;
                    ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.scrollHandler);
                    require(!card.gameObject.activeSelf && !line.gameObject.activeSelf,
                        "Scrolling from a gold point must clear both overlays.");
                    tested++;
                    break;
                }
            }
            require(tested > 0, "The finished match must expose a gold advantage marker through the chart viewport.");
        }

        private static IEnumerable InspectFinalCharts(IReadOnlyList<LegacyOpeningMobaResult> games, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            Button Tab(string id) => ChartPanel("Final Review").GetComponentsInChildren<Button>().Single(b => b.name == id);
            IEnumerable Open(string button)
            {
                press(button);
                float until = Time.realtimeSinceStartup + 25;
                while (GameObject.Find("Final Review") == null && Time.realtimeSinceStartup < until) yield return null;
                require(GameObject.Find("Final Review") != null, "The match must reach its final frame before showing charts.");
            }
            foreach (var step in Open("Btn_Economic")) yield return step;
            foreach (var step in capture("EndGold")) yield return step;
            foreach (var step in InspectGoldLeads(capture, require)) yield return step;
            ClickStandalone(Tab("Btn_Statistic"));
            foreach (var step in capture("EndStats")) yield return step;
            CheckDamageColumns(false, true, require);
            ClickStandalone(Tab("Btn_GameResult"));
            yield return null;
            if (games.Count > 1)
            {
                press("Previous Game");
                yield return null;
                if (games[^2].CanReplay)
                {
                    foreach (var step in Open("Btn_Statistic")) yield return step;
                    foreach (var step in capture("PreviousStats")) yield return step;
                    CheckDamageColumns(true, true, require);
                    ClickStandalone(Tab("Btn_GameResult"));
                    yield return null;
                }
                else
                {
                    foreach (var step in capture("PreviousSummary")) yield return step;
                    require(button("Btn_Statistic") == null && button("Btn_Economic") == null,
                        "An old scorecard without a recording must not show charts for the new game.");
                }
                press("Next Game");
                yield return null;
            }
            foreach (var step in Open("Btn_Statistic")) yield return step;
            foreach (var step in capture("ReopenStats")) yield return step;
            CheckDamageColumns(false, true, require);
            ClickStandalone(Tab("Btn_GameResult"));
            foreach (var step in capture("Return")) yield return step;
        }
    }
}
#endif
