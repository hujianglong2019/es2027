using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using Position = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;
using Lane = ESportsClub.Simulation.LegacyMobaLane;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaSpectatorValidation
    {
        private const string Controls = "UIMobaGameController/bg/";
        private const string Clock = "GameScoreBoard/stat/Time";
        private const string Feed = "GameLogger/Scroll View/Viewport/Content/TextMeshPro Text";
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int CustomMask = (1 << 10) | (1 << 2) | (1 << 8);
        private static readonly Lane[] DefaultLanes = { Lane.TopLane, Lane.MidLane, Lane.MidLane, Lane.BotLane, Lane.BotLane };
        private static readonly Lane[] SelectedLanes = { Lane.BotLane, Lane.MidLane, Lane.TopLane, Lane.MidLane, Lane.BotLane };

        internal static IEnumerator Run()
        {
            foreach (bool applyTactics in new[] { false, true })
            {
                var match = RunMatch(applyTactics);
                try
                {
                    while (match.MoveNext())
                        yield return match.Current;
                }
                finally
                {
                    (match as IDisposable)?.Dispose();
                }
            }
            var rotation = LegacyOpeningCupValidation.ValidateSeriesRotation();
            try
            {
                while (rotation.MoveNext())
                    yield return rotation.Current;
            }
            finally
            {
                (rotation as IDisposable)?.Dispose();
            }
        }

        internal static IEnumerator ValidateDeciderPause(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input)
        {
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            Bound<Button>(board, "pass").onClick.Invoke();
            double until = Time.realtimeSinceStartupAsDouble + 10;
            while (ActiveSpectator(home) == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            var spectator = ActiveSpectator(home);
            Require(spectator != null && input.GameNumber == 5, "Enter the live BO5 decider.");
            Button Control(string path) => spectator.Find(Controls + path).GetComponent<Button>();
            string TimeText() => spectator.Find(Clock).GetComponent<Text>().text;
            string Cooldown() => spectator.Find(Controls + "PauseText").GetComponent<Text>().text;
            Control("Btn_PlaySpeed").onClick.Invoke();
            spectator.Find("PlayerInfoRed (4)").GetComponent<Button>().onClick.Invoke();
            spectator.Find("Spectator Ability/ToggleGroup/hero").GetComponent<Toggle>().isOn = true;
            Control("BTN/Btn_Tactic").onClick.Invoke();
            var dialog = spectator.Find("Live Tactics");
            var defence = dialog.Find("Tactics Panel/Late/Defense/Dropdown").GetComponent<Dropdown>();
            var routing = dialog.Find("Tactics Panel/Late/Attack/CustomPanel");
            Require(defence.value == 1 && routing.gameObject.activeInHierarchy &&
                routing.Find("Mid/Positions/Position 0").GetComponent<Toggle>().isOn,
                "The restored BO5 decider must start with the pregame defense and custom Top assignment.");
            // uGUI creates the dropdown's fade runner in Start, after this tactics panel is activated.
            yield return null;
            defence.Show();
            Require(defence.transform.Find("Dropdown List") != null, "Expand the live defense options.");
            LiveKey(dialog, KeyCode.Return);
            LiveKey(dialog, KeyCode.Escape);
            Require(dialog.gameObject.activeInHierarchy && !dialog.Find("Cancel Confirmation").gameObject.activeSelf,
                "While a list is open, neither shortcut may close the editor or ask to discard orders.");
            defence.Hide();
            until = Time.realtimeSinceStartupAsDouble + 2;
            while (defence.transform.Find("Dropdown List") != null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            defence.value = (defence.value + 1) % defence.options.Count;
            int pendingDefence = defence.value;
            CheckLiveShortcuts(dialog, defence);
            string editingAt = TimeText();
            (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, 0, editing: true);
            until = Time.realtimeSinceStartupAsDouble + 10;
            while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            dialog = CheckRestoredEditor(spectator, editingAt, false);
            defence = dialog.Find("Tactics Panel/Late/Defense/Dropdown").GetComponent<Dropdown>();
            Require(defence.value == pendingDefence &&
                (int)input.Player.GetType().GetProperty("DefenceAttitude", Fields).GetValue(input.Player) == 1 &&
                dialog.Find("Tactics Panel/Late/Attack/CustomPanel/Mid/Positions/Position 0").GetComponent<Toggle>().isOn,
                "Keep the pending decider defense separate from the original match input.");
            LiveKey(dialog, KeyCode.Return);
            string orderedAt = TimeText();
            until = Time.realtimeSinceStartupAsDouble + 6;
            while (TimeText() == orderedAt && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Control("BTN/Btn_Economic").onClick.Invoke();
            string[] GoldRows() => Enumerable.Range(0, 10).Select(i =>
                spectator.Find("Spectator Economy/MobaPlayers").GetChild(i).Find("Slider/Position").GetComponent<Text>().text).ToArray();
            var goldBefore = GoldRows();
            string pausedAt = TimeText(), remaining = Cooldown();
            Require(pausedAt != orderedAt && remaining.Length > 0 && !remaining.Contains("05:00"),
                "The game must advance after the order before pausing.");
            (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, 1);
            until = Time.realtimeSinceStartupAsDouble + 10;
            while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Require(spectator != null && TimeText() == pausedAt && Cooldown() == remaining &&
                Control("Btn_Play").image.sprite.name == "btn_play" && !Control("BTN/Btn_Tactic").IsInteractable(),
                "Resume after the order without resetting the game clock or cooldown.");
            CheckSpectatorView(spectator, "X2", true, PlayerPrefs.GetInt("ESC2027.Language", 0) == 1);
            Require(!Control("BTN/Btn_Economic").IsInteractable() && Control("BTN/Btn_Statistic").IsInteractable() &&
                goldBefore.SequenceEqual(GoldRows()), "Restore the live decider's gold rankings during the original cooldown.");
            Click(spectator.Find("Spectator Economy/CloseBtn").GetComponent<Button>());
            Require(Control("Btn_Play").image.sprite.name == "btn_play" && TimeText() == pausedAt &&
                Control("BTN/Btn_Economic").IsInteractable(), "Close the decider chart without restarting the clock.");
            string[] liveBattle = null;
            var battle = ValidateBattleOrders(home, league, input, 1, (state, match, view, summary) =>
                (league, input, spectator, liveBattle) = (state, match, view, summary));
            while (battle.MoveNext())
                yield return battle.Current;
            Control("Btn_Finish").onClick.Invoke();
            until = Time.realtimeSinceStartupAsDouble + 20;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            var games = league.GetMobaGames(input.Fixture);
            Require(games.Count == 5 && league.GetMobaResult(input.Fixture) == games[4] &&
                games[4].Seed == input.Seed && games.Count(game => game.WinnerSide == games[4].WinnerSide) == 3,
                "Only the decider may settle the resumed BO5.");
            var report = home.transform.Find("MOBA Result/Result Panel");
            Require(report.Find("Watch MOBA Replay").gameObject.activeInHierarchy &&
                LegacyMobaNativeClubValidation.DisplayedScore(report) == (games[4].WinnerSide == 0 ? "3 : 2" : "2 : 3"),
                "Offer the deciding replay with the correct final score.");
            report.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
            var day = input.Fixture.Date.Date;
            var restored = LegacyOpeningCupValidation.Restore(league, day);
            var fixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                .GetMethod("FindScheduledPlayerFixture", Fields).Invoke(restored, new object[] { input.Fixture.Date,
                    ReadFixtureId("SeasonId"), ReadFixtureId("MatchId") });
            object ReadFixtureId(string name) => input.Fixture.GetType().GetProperty(name, Fields).GetValue(input.Fixture);
            Require(restored.GetMobaGames(fixture).Count == 5 && restored.GetMobaResult(fixture)?.Seed == input.Seed &&
                restored.GetDuePlayerFixture(day, _ => false) == null, "The resumed series must stay settled after reload.");
            var settledTeam = (LegacyOpeningLeague.LeagueTeam)typeof(LegacyOpeningLeague)
                .GetProperty("PlayerTeam", Fields).GetValue(restored);
            Require(settledTeam.MobaTactics.GetInstruction(Instruction.DefenceAttitude) == 2 &&
                ReadLanePlan(settledTeam.MobaTactics).Equals(CreateLanePlan(true, 1 << 5)),
                "The last live defense replaces the pregame order without clearing the unchanged custom assignment.");
            typeof(LegacyOpeningHomeView).GetMethod("Show", Fields, null,
                new[] { typeof(LegacyOpeningLeague), typeof(DateTime) }, null).Invoke(home, new object[] { restored, day });
            Require(home.ShowMobaResult(restored.GetMobaResult(fixture)), "Reopen the settled decider.");
            var charts = ValidateFinalReview(home, report, restored.GetMobaResult(fixture), startWithGold: false);
            while (charts.MoveNext())
                yield return charts.Current;
            report.Find("Watch MOBA Replay").GetComponent<Button>().onClick.Invoke();
            until = Time.realtimeSinceStartupAsDouble + 15;
            Scrollbar bar = null;
            while (bar == null && Time.realtimeSinceStartupAsDouble < until)
            {
                spectator = ActiveSpectator(home);
                bar = spectator?.Find("Progress/Slider")?.GetComponent<Scrollbar>();
                if (bar == null)
                    yield return null;
            }
            Require(bar != null, "Rebuild the deciding replay from the reloaded orders.");
            CheckSpectatorView(spectator, "X1", false, PlayerPrefs.GetInt("ESC2027.Language", 0) == 1);
            bar.value = 1;
            string feed = spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text;
            string change = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1 ? "Tactics updated" : "已调整赛中战术";
            Require(feed.Contains(orderedAt + "  " + change) && feed.IndexOf(change, StringComparison.Ordinal) ==
                feed.LastIndexOf(change, StringComparison.Ordinal), "Replay the order once at its original time.");
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            CheckBattleReplay(spectator, feed, english, liveBattle);
            var resultButton = Control("BTN/Btn_GameResult");
            Require(resultButton.gameObject.activeInHierarchy && resultButton.IsInteractable() &&
                resultButton.GetComponentInChildren<Text>().text == (english ? "Game result" : "比赛结果") &&
                Control("Btn_Play").image.sprite.name == "btn_play", "The final frame must offer the selected game report.");
            resultButton.onClick.Invoke();
            Require(ActiveSpectator(home) == null && report.gameObject.activeInHierarchy &&
                report.Find("Close MOBA Result").GetComponent<Button>().IsInteractable() &&
                restored.GetMobaGames(fixture).Count == 5 && restored.GetDuePlayerFixture(day, _ => false) == null,
                "Return from replay without settling another game.");
            ValidatePerformance(report, restored.GetMobaResult(fixture), english);
            SelectMvp(report, restored.GetMobaResult(fixture), english, expectReplay: true);
            ValidateReportStarter(report, restored.GetMobaResult(fixture), english);
            report.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
        }

        private static void CheckSpectatorView(Transform spectator, string speed, bool redSupport, bool english)
        {
            var panel = spectator.Find("Spectator Ability");
            string Caption(string path) => panel.Find(path).GetComponent<Text>().text;
            Require(spectator.Find(Controls + "Btn_PlaySpeed/Text").GetComponent<Text>().text == speed &&
                spectator.Find("PlayerInfoRed (4)/selected").gameObject.activeInHierarchy == redSupport &&
                spectator.Find("PlayerInfo/selected").gameObject.activeInHierarchy == !redSupport &&
                panel.Find("ToggleGroup/hero").GetComponent<Toggle>().isOn == redSupport &&
                panel.Find("HeroAbility/Image").gameObject.activeInHierarchy == redSupport &&
                panel.Find("attribute").gameObject.activeInHierarchy == !redSupport,
                "Keep the paused speed, selected row and tab together, isolated from replays.");
            Require(Caption("ToggleGroup/player/Label") == (english ? "Player stats" : "选手属性") &&
                Caption("ToggleGroup/hero/Label") == (english ? "Hero stats" : "英雄属性") &&
                Caption("HeroAbility/Image/Attack") == (english ? "Attack" : "攻击力") &&
                Caption("HeroAbility/Image/Defence") == (english ? "Max HP" : "最大生命值") &&
                Caption("HeroAbility/Image/Economic/text") == (english ? "Gold" : "经济") &&
                Caption("HeroAbility/Image/Dragon/text") == (english ? "Monster buffs" : "野怪增益"),
                "Localize both tabs and the stat breakdown in the current language.");
        }

        private static void CheckBattleReplay(Transform spectator, string feed, bool english, string[] live)
        {
            string action = english ? "Battle order · " : "交锋指令 · ";
            Require(spectator.Find(Controls + "BTN/Btn_Battle") == null && spectator.Find("Battle Orders") == null &&
                feed.Split(new[] { action }, StringSplitOptions.None).Length == 2,
                "Replay exactly one confirmed battle order, without an editable decision or a second prompt.");
            Transform Page() => spectator.Find("Battle Result/BattlePanel");
            Button Control(string path) => spectator.Find(Controls + path).GetComponent<Button>();
            Button Item(string name) => Page().Find(name).GetComponent<Button>();
            string Caption(Button button) => button.transform.Find("Text").GetComponent<Text>().text;
            string At() => spectator.Find(Clock).GetComponent<Text>().text;
            var bar = spectator.Find("Progress/Slider").GetComponent<Scrollbar>();
            var review = Control("BTN/Btn_Tactic");
            var play = Control("Btn_Play");
            string finalTime = At();
            Require(Caption(review) == (english ? "Review battles" : "交锋回看"), "Offer only recorded battles during replay.");
            Click(review);
            Require(Page() != null && !bar.IsInteractable() && !play.IsInteractable() &&
                !Control("BTN/Btn_GameResult").IsInteractable() && !review.IsInteractable() &&
                !Item("Previous Battle").IsInteractable() && !Item("Next Battle").IsInteractable() &&
                Page().Find("Bg/Title").GetComponent<Text>().text == (english ? "Battle 1/1" : "交锋 1/1") &&
                Caption(Item("Btn_Back")) == (english ? "Back to replay" : "返回录像") &&
                Caption(Item("Seek Battle")) == (english ? "Jump to battle" : "定位到此处"),
                "Lock the timeline and result while reviewing the sole recorded encounter.");
            string log = Page().Find("Log/Scroll View/Viewport/Content/Text").GetComponent<Text>().text;
            var gains = Page().Find("Champions/Self").GetComponentsInChildren<Text>()
                .Where(text => text.name is "ExpValue" or "GoldValue").Select(text => text.text);
            Require(gains.Append(log).SequenceEqual(live), "Rebuild the exact live order, outcome, strikes, XP and gold.");
            var economy = Page().Find("Champions/Op").GetComponentsInChildren<Button>().First(b => b.name == "Economy");
            Click(economy);
            Require(economy.transform.Find("Pinned Effect").gameObject.activeInHierarchy &&
                Page().Find("BuffDetail/Title").GetComponent<Text>().text.Contains(english ? "At battle start" : "交锋开始时") &&
                !Page().GetComponentsInChildren<Button>().Any(b => b.name == "Buff") && At() == finalTime,
                "Inspect opening effects in replay without a fabricated strike or a timeline jump.");
            string[] hits = log.Replace("\r\n", "\n").Split('\n');
            Require(Item("Replay Battle").isActiveAndEnabled == (hits.Length > 1), "Do not invent strikes for a withdrawn attack.");
            if (hits.Length > 1)
            {
                Click(Item("Replay Battle"));
                Click(Item("Pause Battle"));
                string Strike() => Page().Find("Log/Current Hit").GetComponent<Text>().text.Split('\n')[0];
                Require(!Item("Seek Battle").isActiveAndEnabled && Strike() == hits[1], "Replay from hit one.");
                var effects = Page().GetComponentsInChildren<Button>().Where(button => button.name == "Buff").ToArray();
                Require(effects.Length == 2, "Only the attacker and defender have a modifier for the selected hit.");
                Click(effects[0]);
                Require(Page().Find("BuffDetail/Title").GetComponent<Text>().text.Contains(english ? "This hit" : "本击") &&
                    Page().Find("BuffDetail").gameObject.activeInHierarchy, "Inspect the reconstructed strike without issuing another order.");
                if (hits.Length > 2)
                {
                    Click(Item("Next Hit"));
                    Require(Strike() == hits[2], "Inspect the next recorded hit.");
                    Click(Item("Previous Hit"));
                    Require(Strike() == hits[1], "Return to the first hit without advancing the game.");
                }
                Click(Item("Btn_QuickFinish"));
            }
            Click(Item("Btn_Back"));
            Require(Page() == null && bar.IsInteractable() && At() == finalTime && play.image.sprite.name == "btn_play" &&
                Control("BTN/Btn_GameResult").IsInteractable(), "Return to the same paused final frame.");
            Click(play);
            Click(review);
            Require(!Page().Find("BuffDetail").gameObject.activeSelf, "Review pins belong only to the open replay panel.");
            Click(Item("Btn_Back"));
            Require(bar.value == 0 && play.image.sprite.name == "btn_pause", "Return to a playing replay at its previous position.");
            Click(Control("BTN/Btn_Statistic"));
            var chart = spectator.Find("Spectator Statistics");
            Click(review);
            Click(Item("Seek Battle"));
            Require(!chart.gameObject.activeSelf && log.StartsWith(At() + " · ", StringComparison.Ordinal) &&
                play.image.sprite.name == "btn_play" && spectator.Find("Battle Orders") == null,
                "Jump from a paused chart to the resolved tick without entering live orders.");
            bar.value = 1;
            Require(At() == finalTime && spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text == feed,
                "Seeking back through the order must not duplicate any strike or event.");
        }

        private static IEnumerator ValidateBattleOrders(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input, int orderCount,
            Action<LegacyOpeningLeague, LegacyOpeningMobaMatchInput, Transform, string[]> recovered)
        {
            const string panel = "Battle Orders/BeginPanel";
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            var spectator = ActiveSpectator(home);
            Button Control(string path) => spectator.Find(Controls + path).GetComponent<Button>();
            Button Mode() => Control("BTN/Btn_Battle");
            string Caption(Button button) => button.GetComponentInChildren<Text>().text;
            string At() => spectator.Find(Clock).GetComponent<Text>().text;
            object Draft() => typeof(LegacyOpeningHomeView).GetMethod("CaptureCompletedDraft", Fields).Invoke(home, null);
            object Read(object owner, string name) => owner.GetType().GetField(name).GetValue(owner);
            Require(Caption(Mode()) == (english ? "Battles · Auto" : "交锋：自动"), "Default to uninterrupted spectating.");
            Click(Mode());
            for (int i = 0; i < 3 && Caption(Control("Btn_PlaySpeed")) != "X4"; i++)
                Click(Control("Btn_PlaySpeed"));
            Click(Control("Btn_Play"));
            double until = Time.realtimeSinceStartupAsDouble + 60;
            while (spectator != null && spectator.Find(panel) == null && home.IsMobaMatchRunning &&
                Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            var prompt = spectator != null ? spectator.Find(panel) : null;
            Require(prompt != null && !Mode().IsInteractable() && !Control("Btn_Play").IsInteractable() &&
                !Control("Btn_Finish").IsInteractable() && !Control("BTN/Btn_Tactic").IsInteractable() &&
                !prompt.Find("Confirm").GetComponent<Button>().IsInteractable(),
                "Stop only when both sides are ready. Block competing controls and require a selection.");
            string prior = At();
            string title = prompt.Find("Text").GetComponent<Text>().text;
            int Pinned() => (int)Read(Draft(), "pinnedBattlePlayer");
            string PinnedEffect() => Read(Draft(), "pinnedBattleEffect").ToString();
            string BuffText(Transform owner) => owner.Find("BuffDetail/Effect Viewport/Content").GetComponent<Text>().text;
            string CardText(Transform owner, string path) => owner.Find("Detail/" + path).GetComponent<Text>().text;
            void Hover(Transform icon, bool enter)
            {
                var data = new PointerEventData(EventSystem.current);
                if (enter)
                    ExecuteEvents.Execute(icon.gameObject, data, ExecuteEvents.pointerEnterHandler);
                else
                    ExecuteEvents.Execute(icon.gameObject, data, ExecuteEvents.pointerExitHandler);
            }
            void CheckParticipant(Transform owner, Transform icon, LegacyOpeningMobaMatchInput.Starter player)
            {
                var card = owner.Find("Detail");
                var ranks = english ? new[] { "Amateur", "Pro", "Expert Pro", "Elite Pro", "Master", "Legendary" } :
                    new[] { "路人", "普通职业", "职业高手", "职业顶级", "王者级", "传奇级" };
                Require(icon.Find("TextLevel").GetComponent<Text>().text == ranks[player.HeroSkillLevel],
                    "The portrait must show the player's mastery of this hero, not their in-game level.");
                Require(card.gameObject.activeInHierarchy && card.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                    card.Find("Champion/HeroIcon/Icon").GetComponent<Image>().sprite == icon.Find("Icon").GetComponent<Image>().sprite &&
                    (string.IsNullOrWhiteSpace(player.Nickname) || CardText(owner, "Player/name/name") == player.Nickname) &&
                    CardText(owner, "Player/Position").StartsWith(english ? "Playing " : "本局 ", StringComparison.Ordinal) &&
                    CardText(owner, "Champion/HeroIcon/TextLevel") == (english ? "Mastery " : "熟练度 ") + player.HeroSkillLevel &&
                    CardText(owner, "Champion/Eco").Length > 0 && CardText(owner, "Champion/Item/Name").Length > 0 &&
                    CardText(owner, "Champion/Item/Level").StartsWith(english ? "HP\n" : "生命值\n", StringComparison.Ordinal) &&
                    card.Find("Champion/Item/Effect").gameObject.activeSelf == (player.SkillIndex > 0) &&
                    card.Find("Champion/Item/Type").gameObject.activeSelf == (player.SelectedSkillEffectId != 0) &&
                    Enumerable.Range(1, 5).All(i => CardText(owner, $"Player/attribute/ability/txt_abilityName{i}/txt_ability{i}").Length > 0),
                    "Inspect this game's actual player, hero, skill and scouted stats without blocking the portrait.");
                var rating = card.Find("Player/overall");
                object Property(object obj, string name) => obj.GetType().GetProperty(name, Fields).GetValue(obj);
                var scouting = Property(league, "Scouting");
                var report = scouting.GetType().GetMethod("GetSpectatorReport", Fields).Invoke(scouting,
                    new object[] { player.MemberId, input.Fixture.Date });
                float Knowledge(string key) => (float)report.GetType().GetField(key, Fields).GetValue(report);
                bool known = input.Player.Starters.Contains(player) || Knowledge("Current") + Knowledge("Potential") > 0;
                Require(rating.gameObject.activeInHierarchy == known && card.Find("Player/Unknown").gameObject.activeInHierarchy != known,
                    "An unscouted opponent must not inherit the last participant's rating.");
                if (!known)
                    return;
                var abilities = (IReadOnlyList<float>)Property(player, "BaseAbilities");
                var scale = (float)Property(league, "RatingMagnification");
                var potential = (int)Property(player, "Potential");
                float Width(float total) => Mathf.Min(100, total / abilities.Count * scale) * .8f;
                float current = abilities.Sum();
                Require(rating.Find("starMask").childCount == 5 && rating.Find("bg").childCount == 5 &&
                    Mathf.Abs(((RectTransform)rating.Find("starMask")).sizeDelta.x - Width(current)) < .01f &&
                    Mathf.Abs(((RectTransform)rating.Find("bg")).sizeDelta.x - Width(potential > 0 ? potential : current)) < .01f,
                    "Display the participant's original ability and potential on both order and replay cards.");
            }
            var blue = prompt.Find("Champions/Self/Champion/HeroIcon");
            var red = prompt.Find("Champions/Op/Champion/HeroIcon");
            Hover(blue, true);
            string blueName = CardText(prompt, "Player/name/name");
            string blueEffects = BuffText(prompt);
            Require(prompt.Find("Detail").gameObject.activeInHierarchy && Pinned() == 0 &&
                prompt.Find("BuffDetail").gameObject.activeInHierarchy &&
                prompt.Find("BuffDetail").GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                !string.IsNullOrEmpty(blueName) && !string.IsNullOrEmpty(blueEffects),
                "Preview opening effects against the opposing lineup without changing the pending order.");
            Hover(blue, false);
            Require(!prompt.Find("Detail").gameObject.activeSelf && !prompt.Find("BuffDetail").gameObject.activeSelf,
                "Leave the unpinned portrait and its effects.");
            Click(red.GetComponent<Button>());
            int rival = Pinned();
            string opening = BuffText(prompt);
            Require(opening.Contains(english ? "HP from gold +" : "金币提供的生命值 +") &&
                opening.Contains(blueName) && blueEffects.Contains(CardText(prompt, "Player/name/name")) &&
                PinnedEffect() == "None",
                "Use each side's own opener. A pending portrait is not a pinned strike effect.");
            Require(rival is >= 6 and <= 10, "Use the opponent's lineup slot, not the compact row number.");
            CheckParticipant(prompt, red, input.Opponent.Starters[rival - 6]);
            // This cup can start with every rival known. Exercise a completely blank report on
            // the same pinned icon, restoring the actual dated report before continuing play.
            var viewer = typeof(LegacyOpeningHomeView).GetField("mobaSpectator", Fields).GetValue(home);
            var hud = viewer.GetType().GetField("details", Fields).GetValue(viewer);
            var applyReport = hud.GetType().GetMethod("SetRivalKnowledge", Fields);
            var blank = Activator.CreateInstance(applyReport.GetParameters()[1].ParameterType);
            try
            {
                applyReport.Invoke(hud, new object[] { rival - 1, blank });
                Hover(blue, true);
                Hover(blue, false);
                Require(!prompt.Find("Detail/Player/overall").gameObject.activeInHierarchy &&
                    prompt.Find("Detail/Player/Unknown").gameObject.activeInHierarchy &&
                    CardText(prompt, "Player/Unknown") == (english ? "Unknown" : "未知") &&
                    Enumerable.Range(1, 5).All(i => CardText(prompt, $"Player/attribute/ability/txt_abilityName{i}/txt_ability{i}") ==
                        (english ? "Unknown" : "未知")), "No rating or ability may leak across a change to an unknown rival.");
                Debug.Log("Battle card hides stars and all five abilities on a blank scouting report.");
            }
            finally
            {
                hud.GetType().GetMethod("SetKnowledge", Fields).Invoke(hud, new object[] { rival - 1, input.Fixture.Date });
            }
            Hover(blue, true);
            Hover(blue, false);
            CheckParticipant(prompt, red, input.Opponent.Starters[rival - 6]);
            Require(red.Find("select").gameObject.activeInHierarchy &&
                prompt.Find("Combatant").GetComponent<Text>().text.Contains(CardText(prompt, "Player/name/name")),
                "Inspect a real opponent before issuing an order.");
            var options = prompt.Find("Options/OptionItem").GetComponentsInChildren<Button>();
            Require(options.Length is >= 2 and <= 4, "Use the active encounter's option row.");
            var fight = options.Single(button => button.name == "Fight");
            var alternative = options.First(button => button.name != "Fight");
            var choice = input.GameNumber == 5 ? fight : alternative;
            Click(choice == fight ? alternative : fight);
            Click(choice);
            string expected = choice.name;
            string effect = prompt.Find("Effect").GetComponent<Text>().text;
            foreach (var option in options.Where(item => item.name is not ("GiveUp" or "Fight")))
            {
                var hint = prompt.Find("OptionDetail");
                Hover(option.transform, true);
                Require(hint.gameObject.activeInHierarchy && !prompt.Find("Detail").gameObject.activeSelf &&
                    !prompt.Find("BuffDetail").gameObject.activeSelf && hint.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                    hint.Find("Bg/Title").GetComponent<Text>().text == option.transform.Find("Text").GetComponent<Text>().text &&
                    hint.Find("Text").GetComponent<Text>().text.Length > 0, "Inspect the hovered order, not the selected one.");
                Hover(option.transform, false);
                Require(!hint.gameObject.activeSelf && Pinned() == rival && prompt.Find("Detail").gameObject.activeInHierarchy &&
                    prompt.Find("BuffDetail").gameObject.activeInHierarchy && BuffText(prompt) == opening &&
                    prompt.Find("Effect").GetComponent<Text>().text == effect,
                    "Restore the pinned rival and selected order after reading a different option.");
            }
            var draft = Draft();
            Require((bool)Read(draft, "manualBattles") && (int)Read(draft, "battleCount") == 0 &&
                Read(Read(draft, "pendingBattle"), "kind").ToString() == choice.name && effect.Length > 0,
                "Preview two different orders without issuing either one.");
            (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, orderCount);
            until = Time.realtimeSinceStartupAsDouble + 10;
            while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            prompt = spectator?.Find(panel);
            Require(prompt != null && At() == prior && prompt.Find("Text").GetComponent<Text>().text == title &&
                prompt.Find("Effect").GetComponent<Text>().text == effect &&
                Caption(Mode()) == (english ? "Battles · Manual" : "交锋：手动"),
                "Restore exactly the same participants, battle time, preview and unissued order.");
            red = prompt.Find("Champions/Op/Champion/HeroIcon");
            Require(Pinned() == rival && red.Find("select").gameObject.activeInHierarchy &&
                prompt.Find("BuffDetail").gameObject.activeInHierarchy && BuffText(prompt) == opening,
                "Restore the selected opponent and all opening modifiers.");
            CheckParticipant(prompt, red, input.Opponent.Starters[rival - 6]);
            Click(red.GetComponent<Button>());
            Require(Pinned() == 0 && !prompt.Find("Detail").gameObject.activeSelf &&
                prompt.Find("Effect").GetComponent<Text>().text == effect, "Unpin without changing the preview.");
            Click(red.GetComponent<Button>());
            const string result = "Battle Result/BattlePanel";
            Transform Page() => spectator.Find(result);
            Button ActionButton(string path) => Page().Find(path).GetComponent<Button>();
            string StrikeText() => Page().Find("Log/Current Hit").GetComponent<Text>().text;
            int PausedHit() => (int)Read(Draft(), "pausedBattleHit");
            void CheckWithdrawal(string order)
            {
                var page = Page();
                var notice = page.parent.Find("EscapeFail") ?? page.parent.Find("EscapeSuccess") ?? page.parent.Find("AIGiveup");
                if (notice == null)
                {
                    Require(order != "Escape" && page.gameObject.activeInHierarchy, "A retreat must stop for acknowledgement.");
                    return;
                }
                bool failed = notice.name == "EscapeFail";
                string time = At();
                Require(!page.gameObject.activeSelf && notice.gameObject.activeInHierarchy && !Mode().IsInteractable() &&
                    !Control("Btn_Finish").IsInteractable() && (int)Read(Draft(), "battleCount") == 1 &&
                    (bool)Read(Draft(), "reviewingBattle") && (!failed || order == "Escape"),
                    "The acknowledgement blocks playback and the HUD after one committed decision.");
                Click((failed ? notice : notice.Find("View Battle Report")).GetComponent<Button>());
                Require(page.gameObject.activeInHierarchy && !notice.gameObject.activeSelf && At() == time &&
                    ActionButton("Btn_QuickFinish").isActiveAndEnabled == failed && (int)Read(Draft(), "battleCount") == 1,
                    "Show the first strike or the zero-hit report without advancing or issuing another order.");
            }
            // Exercise a fight even when the BO3's existing alternative cancels the attack.
            // Restore the same unissued checkpoint afterwards to keep both paths independent.
            var beforeOrder = LegacyOpeningCupValidation.CaptureParked(home, league, input.Fixture.Date.Date);
            if (expected != "Fight")
                Click(prompt.Find("Options/OptionItem/Fight").GetComponent<Button>());
            Click(prompt.Find("Confirm").GetComponent<Button>());
            until = Time.realtimeSinceStartupAsDouble + 5;
            while (Page() == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Require(Page() != null && Pinned() == 0, "Resolve the confirmed fight and drop the preview selection.");
            CheckWithdrawal("Fight");
            if (ActionButton("Btn_QuickFinish").isActiveAndEnabled)
            {
                Require(!ActionButton("Btn_Back").isActiveAndEnabled && !Control("Btn_Play").IsInteractable() &&
                    !Control("Btn_Finish").IsInteractable() && PausedHit() == 0 &&
                    Caption(ActionButton("Btn_QuickFinish")) == (english ? "Skip to result" : "快速结束交锋") &&
                    !Page().GetComponentsInChildren<Text>().Any(text => text.name == "GoldValue"),
                    "Play the encounter before displaying its rewards. Do not offer match fast-forward.");
                var info = Page().Find("Option/Self/i");
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(info.Find("Image").gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Require(info.Find("Panel").gameObject.activeInHierarchy &&
                    info.Find("Panel/Text").GetComponent<Text>().text.Contains(english ? "no extra modifiers" : "不追加指令加成"),
                    "Show the actual order in the original option viewer.");
                ExecuteEvents.Execute(info.Find("Image").gameObject, pointer, ExecuteEvents.pointerExitHandler);
                string beforeContact = StrikeText();
                var effects = Page().GetComponentsInChildren<Button>().Where(b => b.name == "Buff").ToArray();
                Require(effects.Length == 2 && effects.All(b => b.image.sprite.name.StartsWith("icon_buff_")) &&
                    beforeContact.Contains(english ? "Target HP" : "目标剩余生命值"), "Highlight the source and target of the current hit.");
                foreach (var button in effects)
                {
                    Click(button);
                    bool attacking = button.transform.parent.parent.Find("Champion/HeroIcon/select").gameObject.activeSelf;
                    string label = attacking ? (english ? "Player ability" : "选手能力") : (english ? "Protection" : "保护");
                    Require(Page().Find("BuffDetail").gameObject.activeInHierarchy &&
                        Page().Find("BuffDetail/Effect Viewport/Content").GetComponent<Text>().text.Contains(label),
                        "Inspect the actual damage modifiers of both combatants.");
                }
                string first = StrikeText();
                Require(first.Contains(english ? " damage" : "伤害 ") &&
                    first.Split('\n')[0].StartsWith(beforeContact.Split('\n')[0], StringComparison.Ordinal),
                    "Inspecting a strike must resolve the same attack and target before saving the pause.");
                Require(PausedHit() == 1 && PinnedEffect() == "Hit" && !ActionButton("Previous Hit").IsInteractable(),
                    "Inspecting the first hit should pause only its presentation.");
                string time = At();
                string prefix = $"Champions/Op/Combatant {rival - 6}/Buffs/";
                foreach (var row in Page().Find("Champions").GetComponentsInChildren<Transform>()
                    .Where(t => t.name == "Buffs").ToArray())
                {
                    foreach (string key in new[] { "Economy", "Matchups", "Team", "FirstTrait" })
                        Require(row.Find(key).GetComponent<Button>().isActiveAndEnabled, "Missing participant effect " + key);
                    foreach (var icon in row.GetComponentsInChildren<Button>().Where(b => b.name != "Buff"))
                    {
                        Hover(icon.transform, true);
                        Require(icon.image.sprite.name.StartsWith("icon_buff_") && BuffText(Page()).Length > 0 &&
                            Page().Find("BuffDetail/Title").GetComponent<Text>().text.Contains(english ? "At battle start" : "交锋开始时") &&
                            (icon.name is not ("FirstTrait" or "SecondTrait") ||
                                icon.image.sprite.name.StartsWith("icon_buff_champion_character_") &&
                                BuffText(Page()).Contains(english ? "Rating " : "强度 ")),
                            "Inspect the participant's available effects separately.");
                        Hover(icon.transform, false);
                    }
                }
                Require(PinnedEffect() == "Hit" && Page().Find("BuffDetail/Title").GetComponent<Text>().text.Contains(
                    english ? "This hit" : "本击"), "Restore the pinned effect after hovering another participant.");
                Click(ActionButton(prefix + "Economy"));
                Require(Pinned() == rival && PinnedEffect() == "Economy" && opening.StartsWith(BuffText(Page()), StringComparison.Ordinal),
                    "Gold contributions come from the opening lineup, before kill rewards.");
                Click(ActionButton(prefix + "Matchups"));
                string matchups = BuffText(Page());
                Require(PinnedEffect() == "Matchups" && opening.EndsWith(matchups, StringComparison.Ordinal) &&
                    Page().Find(prefix + "Matchups/Pinned Effect").gameObject.activeInHierarchy,
                    "Pin the same player's matchup list without issuing a second order.");
                if (ActionButton("Next Hit").IsInteractable())
                {
                    Click(ActionButton("Next Hit"));
                    Require(PausedHit() == 2 && Pinned() == rival && BuffText(Page()) == matchups &&
                        ActionButton("Previous Hit").IsInteractable(), "Step forward while keeping the opening matchups.");
                    Click(ActionButton("Previous Hit"));
                    Require(PausedHit() == 1 && StrikeText() == first && !ActionButton("Previous Hit").IsInteractable(),
                        "Step back to the same hit and stop at its boundary.");
                }
                (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, orderCount);
                until = Time.realtimeSinceStartupAsDouble + 10;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(spectator != null && Page() != null && At() == time && PausedHit() == 1 && StrikeText() == first &&
                    PinnedEffect() == "Matchups" && Pinned() == rival && BuffText(Page()) == matchups &&
                    Page().Find(prefix + "Matchups/Pinned Effect").gameObject.activeInHierarchy &&
                    !Page().Find("Detail").gameObject.activeSelf && (int)Read(Draft(), "battleCount") == 1,
                    "Rebuild the pinned matchup from one committed decision.");
                Click(ActionButton(prefix + "Matchups"));
                Require(PinnedEffect() == "None" && Pinned() == 0 && PausedHit() == 1 &&
                    !Page().Find("BuffDetail").gameObject.activeSelf, "Unpin the effect without resuming.");
                Click(ActionButton("Pause Battle"));
                Require(PausedHit() == 0, "Clear the paused hit when resuming playback.");
                until = Time.realtimeSinceStartupAsDouble + 5;
                while (first == StrikeText() && ActionButton("Btn_QuickFinish").isActiveAndEnabled &&
                    Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                if (!ActionButton("Btn_QuickFinish").isActiveAndEnabled)
                    Click(ActionButton("Replay Battle")); // A single hit can end the encounter.
                else
                    Require(first != StrikeText(), "Advance through the combat sequence while the game clock is stopped.");
                var playerRow = Page().Find("Champions/Self").GetComponentsInChildren<Button>()
                    .First(button => button.name == "HeroIcon");
                int lane = int.Parse(playerRow.transform.parent.parent.name.Split(' ')[1], CultureInfo.InvariantCulture);
                Click(playerRow);
                Require(Pinned() == lane + 1, "Pin the actual participant and pause at this hit.");
                CheckParticipant(Page(), playerRow.transform, input.Player.Starters[lane]);
                int inspectedHit = PausedHit();
                Click(playerRow);
                Require(Pinned() == 0 && PausedHit() == inspectedHit && !Page().Find("Detail").gameObject.activeSelf,
                    "Unpinning leaves playback paused at the same hit.");
                Click(playerRow);
                string hp = CardText(Page(), "Champion/Item/Level");
                string level = CardText(Page(), "Champion/Level");
                int cursor = PausedHit();
                string paused = StrikeText();
                float[] Health() => Page().GetComponentsInChildren<Image>().Where(image => image.name == "HP")
                    .Select(image => image.transform.localScale.x).ToArray();
                var health = Health();
                Require(cursor > 0 && At() == time && health.Length >= 2, "Pause on a resolved strike, not a new tick.");
                (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, orderCount);
                until = Time.realtimeSinceStartupAsDouble + 10;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(spectator != null && At() == time && Page() != null && PausedHit() == cursor && StrikeText() == paused &&
                    health.SequenceEqual(Health()) && Caption(ActionButton("Pause Battle")) == (english ? "Resume playback" : "继续播放"),
                    "Rebuild the paused strike, health bars and controls from the same committed order.");
                var restoredIcon = Page().Find($"Champions/Self/Combatant {lane}/Champion/HeroIcon");
                Require(Pinned() == lane + 1 && hp == CardText(Page(), "Champion/Item/Level") &&
                    level == CardText(Page(), "Champion/Level"), "Keep the pinned player's health and level at the saved hit.");
                CheckParticipant(Page(), restoredIcon, input.Player.Starters[lane]);
                Click(ActionButton("Btn_QuickFinish"));
                Require(Pinned() == 0 && !Page().Find("Detail").gameObject.activeSelf && PinnedEffect() == "None" &&
                    !Page().Find("BuffDetail").gameObject.activeSelf && !ActionButton("Next Hit").isActiveAndEnabled &&
                    !ActionButton("Previous Hit").isActiveAndEnabled, "Clear the paused card and strike controls at the result.");
                Hover(restoredIcon, true);
                CheckParticipant(Page(), restoredIcon, input.Player.Starters[lane]);
                Hover(restoredIcon, false);
                string SummaryText() => Page().Find("Log/Scroll View/Viewport/Content/Text").GetComponent<Text>().text;
                string fullLog = SummaryText();
                Click(ActionButton(prefix + "Team"));
                Require(PinnedEffect() == "Team" && PausedHit() == 0,
                    "Pin the lineup effect on the summary after skipping the remaining strikes.");
                Click(ActionButton("Replay Battle"));
                Require(StrikeText() == beforeContact && At() == time && PausedHit() == 0 && Pinned() == 0 &&
                    PinnedEffect() == "None" && !Page().Find("BuffDetail").gameObject.activeSelf,
                    "Restart at hit one without a stale player or a second order.");
                Click(ActionButton("Pause Battle"));
                Require(PausedHit() == 1 && StrikeText() == first && At() == time,
                    "Pausing the replay must reveal the same resolved first hit.");
                Click(ActionButton("Btn_QuickFinish"));
                Require(ActionButton("Btn_Back").isActiveAndEnabled && fullLog == SummaryText() &&
                    (int)Read(Draft(), "battleCount") == 1 && At() == time, "Finish both viewings with one unchanged decision.");
            }
            else
                Require(!ActionButton("Replay Battle").isActiveAndEnabled &&
                    Page().Find("Log/Scroll View/Viewport/Content/Text").GetComponent<Text>().text
                        .Contains(english ? "Opponent withdrew" : "对方撤退"),
                    "A zero-round opponent withdrawal has no hits to replay.");
            if (expected != "Fight")
            {
                (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, orderCount, beforeOrder: beforeOrder);
                until = Time.realtimeSinceStartupAsDouble + 10;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                prompt = spectator?.Find(panel);
                Require(prompt != null && prompt.Find("Effect").GetComponent<Text>().text == effect,
                    "Restore the untouched alternative before confirming it.");
                Click(prompt.Find("Confirm").GetComponent<Button>());
                until = Time.realtimeSinceStartupAsDouble + 5;
                while (Page() == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(Page() != null, "Resolve the alternative after reloading the unissued choice.");
                CheckWithdrawal(expected);
                if (ActionButton("Btn_QuickFinish").isActiveAndEnabled)
                    Click(ActionButton("Btn_QuickFinish"));
            }
            string[] Review()
            {
                var page = spectator.Find(result);
                Require(page != null && page.gameObject.activeInHierarchy && ActionButton("Btn_Back").isActiveAndEnabled && PausedHit() == 0 &&
                    !Mode().IsInteractable() && !Control("Btn_Play").IsInteractable() &&
                    Caption(page.Find("Btn_Back").GetComponent<Button>()) == (english ? "Resume game" : "继续比赛"),
                    "Keep the post-battle report open until the manager returns.");
                var gains = page.Find("Champions/Self").GetComponentsInChildren<Text>()
                    .Where(text => text.name is "ExpValue" or "GoldValue").Select(text => text.text).ToArray();
                Require(gains.Length >= 2 && gains.Length % 2 == 0 && gains.All(value => int.TryParse(value, out int n) && n >= 0),
                    "Show XP and gold from this battle for each participant on our side.");
                if (expected == "GiveUp")
                    Require(!ActionButton("Replay Battle").isActiveAndEnabled && gains.All(value => value == "0"), "Calling off the attack must not award combat gains.");
                string log = page.Find("Log/Scroll View/Viewport/Content/Text").GetComponent<Text>().text;
                Require(log.StartsWith(At() + " · ", StringComparison.Ordinal), "The battle result uses the resolved tick.");
                return gains.Append(log).ToArray();
            }
            var summary = Review();
            Require(summary.Last().Contains(english ? "Click a portrait or icon" : "点击头像或图标"),
                "Explain how to inspect the report even when no strikes can be replayed.");
            string resolved = At();
            string resultRow = $"Champions/Op/Combatant {rival - 6}/";
            var portrait = ActionButton(resultRow + "Champion/HeroIcon");
            Click(portrait);
            Require(Pinned() == rival && PinnedEffect() == "None" && PausedHit() == 0 &&
                portrait.transform.Find("select").gameObject.activeInHierarchy &&
                !Page().GetComponentsInChildren<Button>().Any(button => button.name == "Buff"),
                "Pin a participant at the result without selecting an attacker or inventing a hit.");
            CheckParticipant(Page(), portrait.transform, input.Opponent.Starters[rival - 6]);
            Click(ActionButton(resultRow + "Buffs/Economy"));
            string resultEconomy = BuffText(Page());
            Require(Pinned() == rival && PinnedEffect() == "Economy" && PausedHit() == 0 &&
                resultEconomy.Length > 0 && opening.StartsWith(resultEconomy, StringComparison.Ordinal) &&
                !portrait.transform.Find("select").gameObject.activeSelf &&
                Page().Find("BuffDetail/Title").GetComponent<Text>().text.Contains(english ? "At battle start" : "交锋开始时"),
                "Show opening gold bonuses separately from the rewards on the resolved tick.");
            Hover(portrait.transform, true);
            Hover(portrait.transform, false);
            Require(Page().Find("BuffDetail").gameObject.activeInHierarchy && BuffText(Page()) == resultEconomy,
                "Restore the pinned effect after temporarily inspecting the final health.");
            draft = Draft();
            var history = (Array)Read(draft, "battles");
            Require(prior != resolved && history.Length == 1 && (int)Read(draft, "battleCount") == 1 &&
                (int)Read(Read(draft, "pendingBattle"), "tick") == 0 &&
                (int)Read(history.GetValue(0), "tick") == (int)Read(draft, "liveTick") &&
                Read(history.GetValue(0), "kind").ToString() == expected &&
                (bool)Read(draft, "reviewingBattle"), "Apply exactly the previewed order, then pause on its result.");
            (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, orderCount);
            until = Time.realtimeSinceStartupAsDouble + 10;
            while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Require(spectator != null && At() == resolved && spectator.Find(panel) == null &&
                summary.SequenceEqual(Review()) &&
                spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text.Contains(english ? "Battle order · " : "交锋指令 · "),
                "Replay the committed encounter into a paused checkpoint without asking twice.");
            Require(Pinned() == rival && PinnedEffect() == "Economy" && BuffText(Page()) == resultEconomy &&
                Page().Find(resultRow + "Buffs/Economy/Pinned Effect").gameObject.activeInHierarchy,
                "Restore the report pin on the same participant even if no strike was recorded.");
            Click(ActionButton(resultRow + "Buffs/Economy"));
            Require(Pinned() == 0 && PinnedEffect() == "None" && !Page().Find("BuffDetail").gameObject.activeSelf,
                "Clear the pin without resuming or changing the battle result.");
            Click(ActionButton(resultRow + "Buffs/Matchups"));
            Click(spectator.Find(result + "/Btn_Back").GetComponent<Button>());
            Click(Mode());
            draft = Draft();
            Require(Pinned() == 0 && PinnedEffect() == "None" && PausedHit() == 0 &&
                !(bool)Read(draft, "reviewingBattle") && !(bool)Read(draft, "manualBattles") &&
                Control("Btn_Play").image.sprite.name == "btn_pause" && Control("Btn_Finish").IsInteractable(),
                "Continue after the battle and restore automatic orders without changing the committed decision.");
            recovered(league, input, spectator, summary);
        }

        internal static IEnumerator ValidateReserveReplay(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input, bool firstWin)
        {
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            Click(Bound<Button>(board, "pass"));
            double until = Time.realtimeSinceStartupAsDouble + 5;
            while (ActiveSpectator(home) == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            var spectator = ActiveSpectator(home);
            Require(spectator != null && home.IsMobaMatchRunning, "Start the restored second game from the report.");
            string prior = firstWin ? "1:0" : "0:1";
            var reserve = input.Player.Starters[0];
            var changed = typeof(LegacyOpeningHomeView).GetEvent("CheckpointChanged", Fields);
            void SaveAction(Action close)
            {
                int writes = 0;
                Action<DateTime> checkpoint = _ => writes++;
                changed.GetAddMethod(true).Invoke(home, new object[] { checkpoint });
                try { close(); }
                finally { changed.GetRemoveMethod(true).Invoke(home, new object[] { checkpoint }); }
                Require(writes == 1, "Checkpoint once per pause, view change, edit or tactics close before the next frame.");
            }
            SaveAction(() => Click(spectator.Find(Controls + "Btn_Play").GetComponent<Button>()));
            SaveAction(() => Click(spectator.Find(Controls + "BTN/Btn_Statistic").GetComponent<Button>()));
            var damageChart = spectator.Find("Spectator Statistics");
            SaveAction(() => Click(damageChart.Find("Red/TeamRed/4/Data/HeroIcon/productIcon").GetComponent<Button>()));
            Require(!damageChart.gameObject.activeSelf && spectator.Find("PlayerInfoRed (4)/selected").gameObject.activeInHierarchy,
                "Inspect the opposing support from the chart without inheriting the template player's selection.");
            SaveAction(() => spectator.Find("Spectator Ability/ToggleGroup/hero").GetComponent<Toggle>().isOn = true);
            SaveAction(() => Click(spectator.Find(Controls + "Btn_PlaySpeed").GetComponent<Button>()));
            string pausedAt = spectator.Find(Clock).GetComponent<Text>().text;
            var initialScore = LiveScore();
            (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, 0);
            until = Time.realtimeSinceStartupAsDouble + 10;
            while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Require(spectator != null && spectator.Find(Clock).GetComponent<Text>().text == pausedAt &&
                initialScore.Equals(LiveScore()) && spectator.Find(Controls + "Btn_Play").GetComponent<Button>().image.sprite.name == "btn_play" &&
                spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>().IsInteractable() &&
                spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text.Contains("已恢复比赛进度"),
                "Resume before the first order with no synthetic cooldown or extra game.");
            CheckSpectatorView(spectator, "X2", true, false);
            Button ChartButton(string name) => spectator.Find(Controls + "BTN/Btn_" + name).GetComponent<Button>();
            SaveAction(() => Click(ChartButton("Statistic")));
            var stats = spectator.Find("Spectator Statistics");
            SaveAction(() => stats.Find("Touggle/1").GetComponent<Toggle>().isOn = false);
            SaveAction(() => Click(ChartButton("Economic")));
            Require(!stats.gameObject.activeSelf && !ChartButton("Economic").IsInteractable() &&
                ChartButton("Statistic").IsInteractable(), "Switch charts without resuming the second game.");
            var goldChart = spectator.Find("Spectator Economy");
            var reserveRow = goldChart.Find("MobaPlayers").Cast<Transform>()
                .First(row => row.Find("Position").GetComponent<Text>().text.Contains(reserve.Nickname));
            SaveAction(() => Click(reserveRow.Find("HeroIcon/productIcon").GetComponent<Button>()));
            Require(!goldChart.gameObject.activeSelf && spectator.Find("PlayerInfo/selected").gameObject.activeInHierarchy &&
                spectator.Find(Clock).GetComponent<Text>().text == pausedAt,
                "The gold ranking must point to the substitute's actual slot and stay paused.");
            SaveAction(() => Click(spectator.Find("PlayerInfoRed (4)").GetComponent<Button>()));
            SaveAction(() => Click(spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>()));
            EditLiveOrders(spectator);
            var pending = spectator.Find("Live Tactics");
            SaveAction(() => LiveKey(pending, KeyCode.Escape));
            (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, 0, editing: true, discardPrompt: true);
            until = Time.realtimeSinceStartupAsDouble + 10;
            while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            pending = CheckRestoredEditor(spectator, pausedAt, true);
            Require(initialScore.Equals(LiveScore()) && !spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text.Contains("已调整赛中战术"),
                "Reopening a prompt cannot execute a proposed order.");
            SaveAction(() => LiveKey(pending, KeyCode.Escape));
            var midGank = pending.Find("Tactics Panel/Early/Gank/Mid/Dropdown").GetComponent<Dropdown>();
            CheckLiveShortcuts(pending, midGank);
            var substitute = pending.Find("Tactics Panel/Late/Attack/CustomPanel/Bot/Positions/Position 0").GetComponent<Toggle>();
            Require(midGank.value == 3 && substitute.isOn &&
                substitute.GetComponentInChildren<Text>().text == $"上单\n{reserve.Nickname}",
                "Keep the substitute's name, custom lane and roaming order before applying.");
            SaveAction(() => LiveKey(pending, KeyCode.Return));
            Require(!pending.gameObject.activeSelf, "Return must close the restored editor.");
            string log = spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text;
            Require(log.Contains("第2局 · 赛前 " + prior) && log.Contains($"上单 → 下路 ({reserve.Nickname})"),
                "The live order must name the incoming starter and use the score before this game.");
            (object Blue, object Red, object BlueGold, object RedGold) LiveScore()
            {
                var view = typeof(LegacyOpeningHomeView).GetField("mobaSpectator", Fields).GetValue(home);
                var frame = view.GetType().GetField("previous", Fields).GetValue(view);
                object Value(string name) => frame.GetType().GetField(name, Fields).GetValue(frame);
                return (Value("Blue"), Value("Red"), Value("BlueGold"), Value("RedGold"));
            }
            for (int count = 1; count <= 2; count++)
            {
                var before = LiveScore();
                string at = spectator.Find(Clock).GetComponent<Text>().text;
                bool english = count == 2;
                PlayerPrefs.SetInt("ESC2027.Language", english ? 1 : 0);
                if (english)
                    SaveAction(() => Click(ChartButton("Statistic")));
                (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, count);
                until = Time.realtimeSinceStartupAsDouble + 10;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(spectator != null, "Return to the interrupted game.");
                CheckSpectatorView(spectator, english ? "X4" : "X2", true, english);
                var play = spectator.Find(Controls + "Btn_Play").GetComponent<Button>();
                var adjust = spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>();
                string feedText = spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text;
                Require(before.Equals(LiveScore()) && play.image.sprite.name == "btn_play" && !adjust.IsInteractable() &&
                    adjust.GetComponentInChildren<Text>().text == (english ? "Tactical pause" : "战术暂停") &&
                    spectator.Find(Controls + "Btn_Finish/Text").GetComponent<Text>().text == (english ? "Finish game" : "结束比赛") &&
                    !spectator.Find(Controls + "BTN/Btn_GameResult").gameObject.activeSelf &&
                    spectator.Find(Clock).GetComponent<Text>().text == at &&
                    spectator.Find(Controls + "PauseText").GetComponent<Text>().text ==
                        (english ? "Available in 05:00" : "05:00后可以再次调整") &&
                    feedText.Contains(english ? "Chart restored. Closing it keeps the game paused." : "点击播放继续") &&
                    feedText.Contains(english ? $"Top → Bot ({reserve.Nickname})" : $"上单 → 下路 ({reserve.Nickname})"),
                    "Recover paused with the historical substitute, original clock, order and full cooldown.");
                if (english)
                {
                    stats = spectator.Find("Spectator Statistics");
                    Require(stats != null && stats.gameObject.activeInHierarchy && !ChartButton("Statistic").IsInteractable() &&
                        !stats.Find("Touggle/1").GetComponent<Toggle>().isOn && stats.Find("Touggle/2").GetComponent<Toggle>().isOn &&
                        stats.Find("Touggle/2/Label").GetComponent<Text>().text == "Damage from heroes" &&
                        stats.Find("Blue/TeamBlue/0/Data/Position").GetComponent<Text>().text.Contains(reserve.Nickname),
                        "Keep the substitute and independent filters through tactics, discard, language change and reload.");
                    for (int row = 0; row < 10; row++)
                    {
                        var bars = stats.Find((row < 5 ? "Blue/TeamBlue/" : "Red/TeamRed/") + row % 5 + "/Data/Slider");
                        Require(!bars.GetChild(0).gameObject.activeSelf && bars.GetChild(1).gameObject.activeSelf,
                            "Restore the actual damage bars on both sides.");
                    }
                    SaveAction(() => stats.Find("Touggle/2").GetComponent<Toggle>().isOn = false);
                    SaveAction(() => Click(stats.Find("CloseBtn").GetComponent<Button>()));
                    Require(!stats.gameObject.activeSelf && play.image.sprite.name == "btn_play" && ChartButton("Statistic").IsInteractable(),
                        "Close the chart and keep the match paused.");
                    break;
                }
                for (int i = 0; i < 2; i++)
                    Click(spectator.Find(Controls + "Btn_PlaySpeed").GetComponent<Button>());
                Click(play);
                until = Time.realtimeSinceStartupAsDouble + 25;
                while (!adjust.IsInteractable() && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                SaveAction(() => Click(ChartButton("Economic")));
                string goldTime = spectator.Find(Clock).GetComponent<Text>().text;
                (string, Vector2)[] GoldMarkers()
                {
                    var content = spectator.Find("Spectator Economy/Scroll View/Viewport/Content");
                    return content.GetComponentsInChildren<RectTransform>()
                        .Where(node => node.name.StartsWith("Gap ") || node.name.StartsWith("Event "))
                        .Select(node => (node.name, node.anchoredPosition)).ToArray();
                }
                var markers = GoldMarkers();
                var goldScore = LiveScore();
                // Exercise a scrollable chart even when the seeded game is only six minutes in.
                var scroll = spectator.Find("Spectator Economy/Scroll View").GetComponent<ScrollRect>();
                scroll.viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, scroll.content.rect.width - 20);
                Canvas.ForceUpdateCanvases();
                scroll.horizontalNormalizedPosition = .25f;
                Require(Mathf.Abs(scroll.horizontalNormalizedPosition - .25f) < .001f,
                    "Move away from the latest minute before the simulated quit.");
                (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, count);
                until = Time.realtimeSinceStartupAsDouble + 10;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(spectator != null && goldScore.Equals(LiveScore()) &&
                    spectator.Find(Clock).GetComponent<Text>().text == goldTime && !ChartButton("Economic").IsInteractable() &&
                    spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text.Contains("已恢复图表") &&
                    markers.SequenceEqual(GoldMarkers()), "Rebuild the live gold graph at the saved tick after cooldown.");
                var restoredGold = spectator.Find("Spectator Economy");
                var chartView = typeof(LegacyOpeningHomeView).GetMethod("CaptureCompletedDraft", Fields).Invoke(home, null);
                var savedCharts = chartView.GetType().GetField("liveCharts").GetValue(chartView);
                Require((int)savedCharts.GetType().GetField("goldFromRightPermille").GetValue(savedCharts) == 750,
                    "Keep the scroll position through a quit before inertia settles and a reload at full width.");
                if (markers.Any(item => item.Item1.StartsWith("Event ")))
                {
                    int focused = InspectMinuteEvent(spectator, restoredGold, SaveAction);
                    var focus = typeof(LegacyOpeningHomeView).GetMethod("CaptureCompletedDraft", Fields).Invoke(home, null);
                    Require((int)focus.GetType().GetField("livePlayer").GetValue(focus) == focused &&
                        goldScore.Equals(LiveScore()), "Checkpoint the inspected player without advancing the game.");
                    if (focused != 9)
                        SaveAction(() => Click(spectator.Find("PlayerInfoRed (4)").GetComponent<Button>()));
                    SaveAction(() => Click(ChartButton("Economic")));
                    restoredGold = spectator.Cast<Transform>().Single(child =>
                        child.name == "Spectator Economy" && child.gameObject.activeSelf);
                }
                SaveAction(() => Click(ChartButton("Tactic")));
                Require(!restoredGold.gameObject.activeSelf,
                    "Opening tactics must dismiss the chart before saving the edit.");
                var dialog = spectator.Find("Live Tactics");
                var defence = dialog.Find("Tactics Panel/Late/Defense/Dropdown").GetComponent<Dropdown>();
                Require(defence.value == 2, "The next tactics dialog must use the recovered orders.");
                SaveAction(() => defence.value = 0);
                SaveAction(() => dialog.Find("Tactics Panel/Late/Attack/CustomPanel/Top/Positions/Position 0")
                    .GetComponent<Toggle>().isOn = true);
                SaveAction(() => LiveKey(dialog, KeyCode.Escape));
                string secondPause = spectator.Find(Clock).GetComponent<Text>().text;
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                (league, input) = LegacyOpeningCupValidation.RestoreLiveOrders(home, league, input, 1, editing: true, discardPrompt: true);
                until = Time.realtimeSinceStartupAsDouble + 10;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                dialog = CheckRestoredEditor(spectator, secondPause, true);
                Require(dialog.Find("Tactics Panel/Late/Defense/Dropdown").GetComponent<Dropdown>().value == 0 &&
                    dialog.Find("Tactics Panel/Late/Attack/CustomPanel/Top/Positions/Position 0").GetComponent<Toggle>().isOn,
                    "Restore the second draft over the first applied order in the newly selected language.");
                SaveAction(() => Click(dialog.Find("Cancel Confirmation/Animation/btn/btnConfirm").GetComponent<Button>()));
            }
            string[] liveBattle = null;
            var battle = ValidateBattleOrders(home, league, input, 2, (state, match, view, summary) =>
                (league, input, spectator, liveBattle) = (state, match, view, summary));
            while (battle.MoveNext())
                yield return battle.Current;
            Click(spectator.Find(Controls + "Btn_Finish").GetComponent<Button>());
            until = Time.realtimeSinceStartupAsDouble + 15;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            var games = league.GetMobaGames(input.Fixture);
            Require(!home.IsMobaMatchRunning && games.Count == 2 && games[1].Seed == input.Seed &&
                games[1].Statistics.Player[0].MemberId == reserve.MemberId && games[0].Statistics.Player[0].MemberId != reserve.MemberId,
                "The native result must retain the substitute and must not overwrite game one.");

            var day = input.Fixture.Date.Date;
            var restored = LegacyOpeningCupValidation.Restore(league, day);
            var fixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                .GetMethod("FindScheduledPlayerFixture", Fields).Invoke(restored, new object[] { input.Fixture.Date,
                    typeof(LegacyOpeningLeague.PlayerFixture).GetProperty("SeasonId", Fields).GetValue(input.Fixture),
                    typeof(LegacyOpeningLeague.PlayerFixture).GetProperty("MatchId", Fields).GetValue(input.Fixture) });
            var tactics = restored.Teams.Single(team => team.Id == input.Player.TeamId).MobaTactics;
            Require(tactics.GetInstruction(Instruction.DefenceAttitude) == 2 &&
                ReadLanePlan(tactics).Equals(CreateLanePlan(true, CustomMask)),
                "The confirmed orders must reach the team after the game and survive reopening.");
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            typeof(LegacyOpeningHomeView).GetMethod("Show", Fields, null,
                new[] { typeof(LegacyOpeningLeague), typeof(DateTime) }, null).Invoke(home, new object[] { restored, day });
            Button review = null;
            if (restored.GetMobaResult(fixture) == null)
            {
                Require(home.TryShowMatchDay(day, _ => false), "Prepare game three after a native 1-1.");
                var overview = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                review = Bound<ScrollRect>(overview, "pastRecords").content.GetChild(0).GetComponent<Button>();
                Click(review);
            }
            else
                Require(home.ShowMobaResult(restored.GetMobaGames(fixture)[1]), "Open the sweep after reload.");
            var panel = home.transform.Find("MOBA Result/Result Panel");
            var replay = panel.Find("Watch MOBA Replay").GetComponent<Button>();
            var previous = panel.Find("Previous Game").GetComponent<Button>();
            var next = panel.Find("Next Game").GetComponent<Button>();
            var reloaded = restored.GetMobaGames(fixture);
            Require(reloaded[1].Statistics.Player.SequenceEqual(games[1].Statistics.Player) &&
                reloaded[1].Statistics.Opponent.SequenceEqual(games[1].Statistics.Opponent),
                "JSON must preserve all ten players' native damage, including the substitute.");
            Click(panel.Find("Show Game Performance").GetComponent<Button>());
            ValidatePerformance(panel, games[1], true);
            SelectMvp(panel, reloaded[0], true, expectReplay: false);
            SelectMvp(panel, reloaded[1], true, expectReplay: true);
            ValidateReportStarter(panel, reloaded[1], true);
            Click(previous);
            ValidatePerformance(panel, games[0], true);
            ValidateReportStarter(panel, reloaded[0], true);
            Require(!replay.gameObject.activeSelf && !panel.Find("Btn_Economic").gameObject.activeSelf &&
                !panel.Find("Btn_Statistic").gameObject.activeSelf && LegacyMobaNativeClubValidation.DisplayedScore(panel) ==
                (firstWin ? "1 : 0" : "0 : 1") && next.GetComponentInChildren<Text>().text == "Next report",
                "An earlier result without a recording must never offer the substitute's replay.");
            Click(next);
            ValidatePerformance(panel, games[1], true);
            var charts = ValidateFinalReview(home, panel, reloaded[1], startWithGold: true);
            while (charts.MoveNext())
                yield return charts.Current;
            ValidatePerformance(panel, games[1], true);
            var rivalName = panel.Find("Game Performance/team2/player5/name").GetComponent<Button>();
            Click(rivalName);
            var appearances = panel.parent.Find("MOBA Report Player/Profiles/Game Player");
            var watch = appearances.Find("Watch Player Replay").GetComponent<Button>();
            Click(appearances.Find("Appearance 1").GetComponent<Button>());
            Require(!watch.IsInteractable() && !replay.gameObject.activeSelf &&
                appearances.Find("Appearance/nickName").GetComponent<Text>().text == reloaded[0].Statistics.Opponent[4].Nickname,
                "An earlier appearance without video must not inherit the second game's recording.");
            Click(appearances.Find("Appearance 2").GetComponent<Button>());
            Click(watch);
            until = Time.realtimeSinceStartupAsDouble + 15;
            Scrollbar bar = null;
            while (bar == null && Time.realtimeSinceStartupAsDouble < until)
            {
                spectator = ActiveSpectator(home);
                bar = spectator?.Find("Progress/Slider")?.GetComponent<Scrollbar>();
                if (bar == null)
                    yield return null;
            }
            Require(bar != null && spectator.Find("PlayerInfoRed (4)/selected").gameObject.activeInHierarchy &&
                !spectator.Find("PlayerInfo/selected").gameObject.activeInHierarchy && !appearances.gameObject.activeInHierarchy,
                "Rebuild the actual second game with the saved order and focus the recorded opposing support.");
            var feed = spectator.Find(Feed).GetComponent<TextMeshProUGUI>();
            Button ReplayControl(string path) => spectator.Find(Controls + path).GetComponent<Button>();
            var resultButton = ReplayControl("BTN/Btn_GameResult");
            var replayPlay = ReplayControl("Btn_Play");
            Require(!resultButton.gameObject.activeSelf && !previous.IsInteractable() &&
                ReplayControl("BTN/Btn_Economic").GetComponentInChildren<Text>().text == "Gold" &&
                ReplayControl("BTN/Btn_Statistic").GetComponentInChildren<Text>().text == "Stats" &&
                ReplayControl("Btn_Finish").GetComponentInChildren<Text>().text == "Back",
                "Keep the report locked behind playback and hide the final result before the last tick.");
            float beforeEnd = 1f - 1f / (games[1].FinishedTick - LegacyMobaMatchClock.StartingTick);
            bar.value = beforeEnd;
            var drag = bar.GetComponent<EventTrigger>();
            var pointer = new PointerEventData(EventSystem.current);
            drag.OnPointerDown(pointer);
            bar.value = 1;
            drag.OnPointerUp(pointer);
            Click(ReplayControl("BTN/Btn_Economic"));
            InspectMinuteEvent(spectator, spectator.Find("Spectator Economy"), action => action());
            CheckBattleReplay(spectator, feed.text, true, liveBattle);
            Require(feed.text.Contains($"Top → Bot ({reserve.Nickname})") &&
                feed.text.Split(new[] { "Tactics updated" }, StringSplitOptions.None).Length == 2 &&
                !feed.text.Contains("Tactical pause restored") && resultButton.gameObject.activeInHierarchy &&
                !spectator.Find(Controls + "GameEndCover").gameObject.activeSelf &&
                replayPlay.image.sprite.name == "btn_play" && spectator.Find(Controls + "PauseText").GetComponent<Text>().text == "Press Play to restart",
                "Dragging even one tick to the end must pause with the historical five and a restart hint.");
            Click(replayPlay);
            Require(bar.value == 0 && !resultButton.gameObject.activeSelf && replayPlay.image.sprite.name == "btn_pause" &&
                feed.text.Contains("Game 2 · Pre-game score " + prior) && !feed.text.Contains("Tactics updated"),
                "Restart must restore the pre-game score without leaking future orders.");
            Click(ReplayControl("BTN/Btn_Economic"));
            var economy = spectator.Find("Spectator Economy");
            bar.value = beforeEnd;
            Require(!economy.gameObject.activeSelf, "Seeking must close the previous tick's economy graph.");
            Click(replayPlay);
            until = Time.realtimeSinceStartupAsDouble + 5;
            while (ActiveSpectator(home) != null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Require(appearances.gameObject.activeInHierarchy && watch.IsInteractable() && !previous.IsInteractable() &&
                appearances.Find("Appearance/nickName").GetComponent<Text>().text == reloaded[1].Statistics.Opponent[4].Nickname,
                "Natural completion returns to the same appearance before unlocking the scorecard.");
            Click(appearances.Find("Close Player Report").GetComponent<Button>());
            Require(ActiveSpectator(home) == null && panel.gameObject.activeInHierarchy && previous.IsInteractable() &&
                restored.GetMobaGames(fixture).Count == 2 && restored.GetMobaGames(fixture)[1] == reloaded[1],
                "Natural completion must unlock the same second game without settling another game.");
            ValidatePerformance(panel, games[1], true);
            Click(panel.Find("Show Game Performance").GetComponent<Button>());
            Require(panel.Find("MOBA Scoreboard/Common").gameObject.activeInHierarchy &&
                !panel.Find("Game Performance").gameObject.activeSelf, "Return to the selected game's overview.");
            if (review != null)
            {
                Click(panel.Find("Close MOBA Result").GetComponent<Button>());
                Require(review.isActiveAndEnabled && review.IsInteractable() &&
                    restored.GetDuePlayerFixture(day, _ => false) == fixture &&
                    ReadLanePlan(tactics).Equals(CreateLanePlan(true, CustomMask)),
                    "Return to the pending decider with the live orders intact.");
            }
        }

        private static IEnumerator ValidateFinalReview(LegacyOpeningHomeView home, Transform panel,
            LegacyOpeningMobaResult game, bool startWithGold)
        {
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            var review = panel.parent.Find("Final Review");
            var source = panel.Find(startWithGold ? "Btn_Economic" : "Btn_Statistic").GetComponent<Button>();
            var proceed = panel.Find("Close MOBA Result").GetComponent<Button>();
            string score = LegacyMobaNativeClubValidation.DisplayedScore(panel);
            string caption = startWithGold ? (english ? "Gold" : "经济") : (english ? "Damage" : "伤害");
            Require(source.GetComponentInChildren<Text>().text == caption, "Offer the selected game's chart in the current language.");
            Click(source);
            double until = Time.realtimeSinceStartupAsDouble + 15;
            while (!review.gameObject.activeInHierarchy && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            int seconds = game.FinishedTick * LegacyMobaMatchClock.SecondsPerTick;
            string time = FormattableString.Invariant($"{seconds / 60:00}:{seconds % 60:00}");
            Require(review.gameObject.activeInHierarchy && ActiveSpectator(home) == null && !proceed.IsInteractable() &&
                review.Find(Controls + "Game Time").GetComponent<Text>().text ==
                    (english ? $"Game {game.GameNumber} · Final {time}" : $"第 {game.GameNumber} 局 · 终场 {time}"),
                "A final review must use the selected finish tick, lock continuation and never start playback.");
            var cover = review.Find(Controls + "GameEndCover").GetComponent<Image>();
            Require(cover.isActiveAndEnabled && cover.raycastTarget && cover.rectTransform.sizeDelta == new Vector2(460, 67) &&
                cover.rectTransform.anchoredPosition == new Vector2(457, 0) &&
                review.Find(Controls + "BTN/Btn_Tactic/Text").GetComponent<Text>().text == (english ? "Tactical pause" : "战术暂停"),
                "Only the final charts should mask the original play and tactics area.");
            foreach (string path in new[] { "Btn_Play", "Btn_PlaySpeed", "BTN/Btn_Tactic" })
            {
                var locked = review.Find(Controls + path).GetComponent<Button>();
                Require(locked.isActiveAndEnabled && !locked.IsInteractable(), "Keep the covered buttons visible but inactive.");
            }
            var players = game.Statistics.Player.Concat(game.Statistics.Opponent).ToArray();
            var roles = english ? new[] { "Top", "Jungler", "Mid", "ADC", "Support" } :
                new[] { "上路", "打野", "中路", "下路", "辅助" };
            Button Tab(string name) => review.Find(Controls + "BTN/" + name).GetComponent<Button>();
            for (int pass = 0; pass < 2; pass++)
            {
                bool gold = pass == 0 ? startWithGold : !startWithGold;
                var chart = review.Find(gold ? "Spectator Economy" : "Spectator Statistics");
                Require(chart != null && chart.gameObject.activeInHierarchy &&
                    !Tab(gold ? "Btn_Economic" : "Btn_Statistic").IsInteractable() &&
                    chart.Find("CloseBtn/Text").GetComponent<Text>().text == (english ? "Close" : "关闭"),
                    "The original controls must reflect the open chart.");
                if (gold)
                {
                    var rows = chart.Find("MobaPlayers");
                    var order = Enumerable.Range(0, players.Length).OrderByDescending(i => players[i].Gold)
                        .ThenBy(i => i % 5).ThenBy(i => i / 5).ToArray();
                    for (int i = 0; i < order.Length; i++)
                    {
                        var row = rows.GetChild(i);
                        var player = players[order[i]];
                        string label = row.Find("Position").GetComponent<Text>().text;
                        Require(label.Contains(player.Nickname) && label.Contains(english ? "Main: " : "主位置 ") &&
                            row.Find("Slider/Position").GetComponent<Text>().text == ((int)player.Gold).ToString(),
                            "Gold rankings must follow the recorded players after substitution and reload.");
                    }
                    Require(chart.Find("Scroll View/Viewport/Content/Blue/DrawPanels").GetComponent<MaskableGraphic>() != null,
                        "The end-of-game graph must be present.");
                    ValidateMinuteEvents(chart, english);
                }
                else
                {
                    Require(chart.Find("Touggle/1/Label").GetComponent<Text>().text == (english ? "Damage to heroes" : "对英雄造成的伤害") &&
                        chart.Find("Touggle/2/Label").GetComponent<Text>().text == (english ? "Damage from heroes" : "承受的英雄伤害"),
                        "Damage filters must describe hero combat in both languages.");
                    for (int i = 0; i < players.Length; i++)
                    {
                        var row = chart.Find((i < 5 ? "Blue/TeamBlue/" : "Red/TeamRed/") + (i % 5) + "/Data");
                        var bars = row.Find("Slider");
                        string expected = string.IsNullOrWhiteSpace(players[i].Nickname) ? roles[i % 5] :
                            players[i].Nickname + "\n" + roles[i % 5];
                        Require(row.Find("Position").GetComponent<Text>().text == expected &&
                            bars.GetChild(0).GetComponentInChildren<Text>().text == players[i].DamageDealt.ToString("0") &&
                            bars.GetChild(1).GetComponentInChildren<Text>().text == players[i].DamageTaken.ToString("0"),
                            "All ten damage rows must match the selected game's recorded starters and scorecard.");
                    }
                    chart.Find("Touggle/1").GetComponent<Toggle>().isOn = false;
                    var first = chart.Find("Blue/TeamBlue/0/Data/Slider");
                    Require(!first.GetChild(0).gameObject.activeSelf && first.GetChild(1).gameObject.activeSelf,
                        "Hide outgoing damage independently of incoming damage.");
                }
                if (pass == 0)
                    Click(Tab(gold ? "Btn_Statistic" : "Btn_Economic"));
                else if (!startWithGold)
                {
                    // Allow deferred destruction of the previous statistics window before revisiting it.
                    yield return null;
                    Click(Tab("Btn_Statistic"));
                    var reopened = review.Find("Spectator Statistics");
                    Require(!reopened.Find("Touggle/1").GetComponent<Toggle>().isOn &&
                        reopened.Find("Touggle/2").GetComponent<Toggle>().isOn,
                        "Keep the player's damage filter when switching charts for the same game.");
                    Click(reopened.Find("CloseBtn").GetComponent<Button>());
                }
                else
                    Click(Tab("Btn_GameResult"));
                Require(!chart.gameObject.activeSelf, "The outgoing chart must stop accepting input immediately.");
            }
            Require(!review.gameObject.activeSelf && source.IsInteractable() && proceed.IsInteractable() &&
                LegacyMobaNativeClubValidation.DisplayedScore(panel) == score && !home.IsMobaMatchRunning,
                "Closing a final review must restore the same report and continuation action.");
        }

        private static void SelectMvp(Transform panel, LegacyOpeningMobaResult game, bool english, bool expectReplay)
        {
            Click(panel.Find("Show Game MVP").GetComponent<Button>());
            var card = panel.Find($"Game MVP/Game {game.GameNumber}");
            var winners = game.WinnerSide == 0 ? game.Statistics.Player : game.Statistics.Opponent;
            var player = winners.Max(p => p.Rating) == 0
                ? winners.Reverse().OrderByDescending(p => (int)p.Gold).First()
                : winners.OrderByDescending(p => p.Rating).ThenByDescending(p => p.Kills).First();
            string Field(string path) => card.Find(path).GetComponent<Text>().text;
            var head = card.Find("Head");
            var face = head.Find("head");
            var fallback = head.GetComponent<Image>().sprite;
            bool hasFace = face != null && face.gameObject.activeInHierarchy && face.GetComponent<Image>().sprite != null;
            Require(hasFace ? fallback == null : !expectReplay && fallback != null,
                "Show the starter's face when recorded, or an old record's hero without stale face layers.");
            Require(card.gameObject.activeInHierarchy && !panel.Find("Game Performance").gameObject.activeSelf &&
                !panel.Find("MOBA Scoreboard/Common").gameObject.activeSelf &&
                Field("dk/MVP") == (english ? $"Game {game.GameNumber} · MVP" : $"第 {game.GameNumber} 局 · MVP") &&
                Field("Team") == panel.Find($"MOBA Scoreboard/GameScoreBoard/clubicon{game.WinnerSide + 1}/name").GetComponent<Text>().text &&
                (string.IsNullOrWhiteSpace(player.Nickname) || Field("nickName") == player.Nickname) &&
                Field("Hero").Length > 0 &&
                Field("MvpKDA/Kill") == (english ? "Kills" : "击杀") &&
                Field("MvpKDA/Assist") == (english ? "Assists" : "助攻") &&
                Field("MvpKDA/Death") == (english ? "Deaths" : "死亡") &&
                Field("MvpKDA/Rating") == (english ? "Rating" : "评分") &&
                Field("MvpKDA/Kill/Value") == player.Kills.ToString(CultureInfo.InvariantCulture) &&
                Field("MvpKDA/Assist/Value") == player.Assists.ToString(CultureInfo.InvariantCulture) &&
                Field("MvpKDA/Death/Value") == player.Deaths.ToString(CultureInfo.InvariantCulture) &&
                Field("MvpKDA/Rating/Value") == player.Rating.ToString("0.00", CultureInfo.InvariantCulture),
                "Each card must show that game's winning starter and statistics after reload.");
            Click(card.GetComponent<Button>());
            Require(!panel.Find("Game MVP").gameObject.activeSelf &&
                panel.Find("Watch MOBA Replay").gameObject.activeSelf == expectReplay,
                "Opening a card must update replay availability for that game.");
            ValidatePerformance(panel, game, english);
        }

        private static int InspectMinuteEvent(Transform spectator, Transform chart, Action<Action> invoke)
        {
            string time = spectator.Find(Clock).GetComponent<Text>().text;
            var marker = chart.Find("Scroll View/Viewport/Content").GetComponentsInChildren<EventTrigger>()
                .Where(item => item.name.StartsWith("Event ")).OrderBy(item => item.name.EndsWith("Kill")).Last();
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right };
            marker.OnPointerEnter(pointer);
            marker.OnPointerClick(pointer);
            var rows = chart.Find("Minute Events/Event List/Viewport/Events");
            var row = rows.GetChild(rows.childCount - 1);
            var attacker = row.Find("Kill/productIcon").GetComponent<Button>();
            var victim = row.Find("killed/productIcon").GetComponent<Button>();
            Require(attacker != null && (!marker.name.EndsWith("Kill") || victim != null),
                "Offer both player portraits for kills and only the attacker for towers.");
            var target = victim != null ? victim : attacker;
            var sprite = target.GetComponent<Image>().sprite;
            invoke(() => Click(target));
            var selected = spectator.Cast<Transform>().Single(child => child.name.StartsWith("PlayerInfo") &&
                child.Find("selected") != null && child.Find("selected").gameObject.activeSelf);
            bool red = selected.name.StartsWith("PlayerInfoRed");
            Require(!chart.gameObject.activeSelf && spectator.Find(Clock).GetComponent<Text>().text == time &&
                selected.Find(red ? "champion (1)" : "champion").GetComponent<Image>().sprite == sprite,
                "Inspect the actual hero from the final row without restarting or seeking.");
            return (red ? 5 : 0) + (selected.name.Contains("(") ? int.Parse(selected.name.Split('(')[1].TrimEnd(')')) : 0);
        }

        private static void ValidateMinuteEvents(Transform chart, bool english)
        {
            var tooltip = chart.Find("Economy Tooltip/Economy Tooltip Text").GetComponent<Text>();
            var preview = chart.Find("Economy Tooltip/Marker Matchup");
            var guide = chart.Find("Scroll View/Viewport/Content/Blue/Hline");
            var events = chart.Find("Scroll View/Viewport/Content").GetComponentsInChildren<EventTrigger>()
                .Where(item => item.name.StartsWith("Event ")).GroupBy(item => item.name.Split(' ')[2]);
            var pointer = new PointerEventData(EventSystem.current);
            foreach (var minute in events)
            {
                string summary = null;
                foreach (var marker in minute)
                {
                    marker.OnPointerEnter(pointer);
                    Require(guide.gameObject.activeInHierarchy && preview.gameObject.activeInHierarchy &&
                        preview.Find("Kill/productIcon").GetComponent<Image>().sprite != null &&
                        preview.Find("killed/productIcon").GetComponent<Image>().sprite != null &&
                        tooltip.text.Contains(english ? "Right-click" : "右键"),
                        "Final review must show the matchup and the full minute shortcut.");
                    summary ??= tooltip.text;
                    var parts = marker.name.Split(' ');
                    string side = parts[1] == "0" ? (english ? "Blue" : "蓝方") : (english ? "Red" : "红方");
                    string action = parts[3] == "Tower" ? (english ? "Last attacking player" : "最后攻击的选手")
                        : (english ? " defeated " : " 击杀 ");
                    Require(tooltip.gameObject.activeInHierarchy && tooltip.text == summary && summary.StartsWith(minute.Key + ":00\n") &&
                        summary.Split('\n').Any(line => line.StartsWith(side + " · ") && line.Contains(action)),
                        "All markers must expose both teams' kills and towers for the same minute.");
                    var right = new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Right, dragging = true };
                    marker.OnPointerClick(right);
                    Require(chart.Find("Minute Events") == null, "Dragging across the graph cannot open an event list.");
                    right.dragging = false;
                    marker.OnPointerClick(right);
                    var list = chart.Find("Minute Events/Event List");
                    var rows = list.Find("Viewport/Events");
                    var descriptions = rows.Cast<Transform>().Select(row => row.Find("Description").GetComponent<Text>().text);
                    Require(descriptions.SequenceEqual(summary.Split('\n').Skip(1).Take(rows.childCount)) &&
                        rows.childCount == summary.Split('\n').Length - 2 &&
                        rows.GetComponentsInChildren<Button>().All(button => !button.isActiveAndEnabled) &&
                        list.Find("Minute").GetComponent<Text>().text == minute.Key + ":00   " +
                            (english ? "Events this minute" : "本分钟事件") +
                            (rows.childCount > 7 ? (english ? " · Scroll for more" : " · 滚动查看更多") : ""),
                        "The final chart must list every event in order without a live player action.");
                    Click(list.Find("Back to Economy").GetComponent<Button>());
                    Require(chart.gameObject.activeInHierarchy && !list.gameObject.activeInHierarchy,
                        "Back must keep the same economy chart open.");
                    marker.OnPointerExit(pointer);
                    Require(!tooltip.gameObject.activeInHierarchy && !guide.gameObject.activeSelf && !preview.gameObject.activeSelf,
                        "Leaving the marker must dismiss the minute details and guide.");
                }
            }
        }

        private static void ValidateReportStarter(Transform panel, LegacyOpeningMobaResult game, bool english)
        {
            var source = panel.Find("Game Performance/team1/player1/name").GetComponent<Button>();
            Click(source);
            var layer = panel.parent.Find("MOBA Report Player");
            var snapshot = layer.Find("Profiles/Game Player");
            var current = layer.Find("Profiles/Current Player");
            var profile = current.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
            int id = game.Statistics.Player[0].MemberId;
            Require(!source.IsInteractable() && !panel.Find("Close MOBA Result").GetComponent<Button>().IsInteractable() &&
                (int)typeof(LegacyOpeningPlayerDetail).GetField("displayedMemberId", Fields).GetValue(profile) == id &&
                snapshot.Find("Appearance/nickName").GetComponent<Text>().text == game.Statistics.Player[0].Nickname &&
                snapshot.Find("Title/Text").GetComponent<Text>().text == (english ? "Game performance" : "逐局表现") &&
                !snapshot.Find("Appearance " + game.GameNumber).GetComponent<Button>().IsInteractable(),
                "A name must open the actual starter's record and current profile, including after substitution.");
            if (game.Fixture.BestOf == 3)
            {
                var absent = snapshot.Find("Appearance " + (3 - game.GameNumber)).GetComponent<Button>();
                Require(!absent.IsInteractable() && absent.GetComponentInChildren<Text>().text.EndsWith("Did not play") &&
                    snapshot.Find("Watch Player Replay").GetComponent<Button>().IsInteractable() == (game.GameNumber == 2),
                    "Never substitute the current occupant of the lane for an earlier player or lend their replay.");
            }
            var ability = Bound<Button>(profile, "abilityTab");
            if (ability.IsInteractable())
                Click(ability);
            var more = profile.GetComponentInChildren<LegacyOpeningHeroPool>(true).transform.Find("DetailBtn").GetComponent<Button>();
            Click(more);
            var pool = layer.GetComponentInChildren<LegacyOpeningMobaPickSelector>();
            Require(pool != null && !more.IsInteractable() &&
                (int)pool.GetType().GetField("memberId", Fields).GetValue(pool) == id &&
                pool.GetType().GetField("tactics", Fields).GetValue(pool) == null,
                "The current hero pool in a report is read-only and bound to the selected player.");
            pool.Close();
            Click(current.Find("Profile Lineup Action").GetComponent<Button>());
            Require(source.IsInteractable() && panel.parent.Find("MOBA Report Player") == null,
                "Close the hero pool and profile without leaving the selected game.");
        }

        internal static void ValidatePerformance(Transform panel, LegacyOpeningMobaResult result, bool english)
        {
            var table = panel.Find("Game Performance");
            var stats = result.Statistics;
            var players = stats.Player.Concat(stats.Opponent).ToArray();
            Require(table.gameObject.activeInHierarchy && !panel.Find("MOBA Scoreboard/Common").gameObject.activeSelf &&
                !panel.Find("Match Morale").gameObject.activeSelf &&
                panel.Find("Show Game Performance/Label").GetComponent<Text>().text == (english ? "Overview" : "本局概览") &&
                table.Find("team1/title/Output").GetComponent<Text>().text == (english ? "Damage dealt" : "伤害输出") &&
                table.Find("team2/title/Sufferdamage").GetComponent<Text>().text == (english ? "Damage taken" : "承受伤害"),
                "Show both teams in the selected language without covering another table.");
            int bestDamage = Array.FindIndex(players, row => row.DamageDealt == players.Max(p => p.DamageDealt));
            var winners = result.WinnerSide == 0 ? stats.Player : stats.Opponent;
            int mvp = winners.Max(p => p.Rating) == 0
                ? Enumerable.Range(0, 5).Reverse().OrderByDescending(i => (int)winners[i].Gold).First()
                : Enumerable.Range(0, 5).OrderByDescending(i => winners[i].Rating).ThenByDescending(i => winners[i].Kills).First();
            for (int i = 0; i < players.Length; i++)
            {
                var player = players[i];
                var row = table.Find($"team{i / 5 + 1}/player{i % 5 + 1}");
                Text Cell(string key) => row.Find(key).GetComponent<Text>();
                string nickname = Cell("name").text;
                Require(Cell("name").raycastTarget && Cell("name").GetComponent<Button>() != null &&
                    Cell("k").color == (player.Kills == players.Max(p => p.Kills) ? Color.yellow : Color.white) &&
                    Cell("d").color == (player.Deaths == players.Min(p => p.Deaths) ? Color.yellow : Color.white) &&
                    Cell("a").color == (player.Assists == players.Max(p => p.Assists) ? Color.yellow : Color.white),
                    "Link both teams' names and highlight every tie, minimizing only deaths.");
                Require(player.HasDamage && nickname.StartsWith("MVP · ") == (i == result.WinnerSide * 5 + mvp) &&
                    (string.IsNullOrWhiteSpace(player.Nickname) || nickname.EndsWith(player.Nickname)) &&
                    row.Find("HeroIcon").GetComponent<Image>().sprite != null && Cell("HeroName").text.Length > 0 &&
                    Cell("OutPut").text == ((int)player.DamageDealt).ToString("N0", CultureInfo.InvariantCulture) &&
                    Cell("OutPut").color == (i == bestDamage ? Color.yellow : Color.white) &&
                    Cell("Suffer").text == ((int)player.DamageTaken).ToString("N0", CultureInfo.InvariantCulture) &&
                    Cell("Rating").text == ((player.Kills + player.Assists) / (float)(player.Deaths + 1))
                        .ToString("0.00", CultureInfo.InvariantCulture),
                    "Use the selected game's starters, MVP, damage leaders and unrounded rating inputs.");
            }
        }

        private static IEnumerator RunMatch(bool applyTactics)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Spectator Probe", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            var date = new DateTime(2017, 2, 3);
            var fixture = league.GetDuePlayerFixture(date, _ => false);
            var teamTactics = league.Teams.Single(team => team.Id == fixture.Team1Id).MobaTactics;
            teamTactics.SetInstructionOption(Instruction.MidGank, 0);
            int originalRoam = teamTactics.GetInstruction(Instruction.JungleGank);
            var canvas = new GameObject("Spectator Test Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int originalLanguage = PlayerPrefs.GetInt(languageKey);
            try
            {
                PlayerPrefs.SetInt(languageKey, applyTactics ? 0 : 1);
                home.Show(league);
                home.EnableNativeMobaMatchRunner();
                Require(home.TryShowMatchDay(date, _ => false), "Open the first league BO1 for the spectator probe.");
                var prepare = Bound<Button>(home.GetComponentInChildren<LegacyOpeningMobaOverview>(), "startMatch");
                Click(prepare);
                Click(prepare);
                Click(prepare);
                var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                typeof(LegacyOpeningMobaDraftBoard).GetField("random", Fields).SetValue(board, new System.Random(1729));
                var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraftBoard).GetField("draft", Fields).GetValue(board);
                typeof(LegacyOpeningMobaDraft).GetField("simulationSeed", Fields).SetValue(draft, 1729);
                var start = Bound<Button>(board, "pass");
                Click(start);
                if (applyTactics)
                {
                    ValidateDefenceScheduling(draft.CreateMatchInput(1729));
                    ValidateCustomRouting(draft.CreateMatchInput(1729));
                }
                Click(start);

                Transform spectator = null;
                double until = Time.realtimeSinceStartupAsDouble + 5;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(spectator != null && home.IsMobaMatchRunning && !start.IsInteractable(),
                    "The original Start Match control must switch to the live spectator and lock the draft.");
                var map = spectator.Find("Map Area/Battlefield");
                var heroMarkers = map.Find("Heroes");
                Canvas.ForceUpdateCanvases();
                var mapRect = ((RectTransform)map).rect;
                Require(map.Find("Terrain").GetComponent<Image>().sprite == Resources.Load<Sprite>("UI/moba_spectator_map") &&
                    map.Find("Towers").childCount == 20 && heroMarkers.childCount == 10 &&
                    Mathf.Abs(mapRect.width - mapRect.height) < 1f &&
                    spectator.Find("PlayerInfo/champion").GetComponent<Image>().sprite != null &&
                    spectator.Find("PlayerInfoRed (4)/champion (1)").GetComponent<Image>().sprite != null,
                    "The spectator must show the actual square map with the original map artwork, towers and both drafted lineups.");

                var heroHealth = heroMarkers.Find("Hero 1/HPBar");
                Require(heroHealth.GetComponent<Image>().sprite != null &&
                    heroHealth.Find("hp").GetComponent<Image>().sprite != null &&
                    heroHealth.gameObject.activeInHierarchy &&
                    !map.Find("Towers/Tower 1/HPBar").gameObject.activeSelf,
                    "The original hero health art must render at full health, while undamaged tower bars remain hidden.");

                var pause = spectator.Find(Controls + "Btn_Play").GetComponent<Button>();
                Click(pause);
                var timer = spectator.Find(Clock).GetComponent<Text>();
                string pausedAt = timer.text;
                double remainPausedUntil = Time.realtimeSinceStartupAsDouble + 0.65;
                while (Time.realtimeSinceStartupAsDouble < remainPausedUntil)
                    yield return null;
                Require(timer.text == pausedAt && league.GetMobaResult(fixture) == null &&
                    pause.image.sprite.name == "btn_play",
                    "Pausing must stop the real match clock without settling the fixture.");

                var selected = spectator.Find("PlayerInfoRed (4)");
                Require(selected.Find("lv/position").GetComponent<Text>().text == (applyTactics ? "辅助" : "Support") &&
                    spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text.Contains(applyTactics ? "战斗开始" : "Match started"),
                    "The opening event and red support row must use the selected spectator language.");
                Click(selected.GetComponent<Button>());
                var heroToggle = spectator.Find("Spectator Ability/ToggleGroup/hero").GetComponent<Toggle>();
                heroToggle.isOn = true;
                Require(selected.Find("selected").gameObject.activeInHierarchy &&
                    spectator.Find("Spectator Ability/HeroAbility/Image").gameObject.activeInHierarchy,
                    "Selecting the red support must update the original row selection and hero attributes.");
                Click(spectator.Find(Controls + "BTN/Btn_Economic").GetComponent<Button>());
                var economy = spectator.Find("Spectator Economy");
                Require(economy != null && economy.gameObject.activeInHierarchy,
                    "Economy must open the original popup over the paused match.");
                Click(economy.Find("CloseBtn").GetComponent<Button>());
                Click(spectator.Find(Controls + "BTN/Btn_Statistic").GetComponent<Button>());
                var statistics = spectator.Find("Spectator Statistics");
                Require(statistics != null && statistics.gameObject.activeInHierarchy,
                    "Statistics must open the original damage popup.");
                Click(statistics.Find("CloseBtn").GetComponent<Button>());
                Require(timer.text == pausedAt && pause.image.sprite.name == "btn_play",
                    "Closing a details popup must leave the match paused.");

                var oldTacticsButton = spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>();
                PlayerPrefs.SetInt(languageKey, 0);
                SetLiveOrders(spectator, applyTactics);
                Require(!oldTacticsButton.IsInteractable() &&
                    spectator.Find(Controls + "PauseText").GetComponent<Text>().text == "05:00后可以再次调整" &&
                    teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                    "Closing the original tactics pause starts the cooldown without changing the saved club during play.");
                home.gameObject.SetActive(false);
                home.gameObject.SetActive(true);
                Require(!home.IsMobaMatchRunning && ActiveSpectator(home) == null && start.IsInteractable() &&
                    league.GetMobaResult(fixture) == null && board.gameObject.activeInHierarchy,
                    "Disabling the live view must discard the running simulation and restore the same draft for retry.");
                Click(start);
                until = Time.realtimeSinceStartupAsDouble + 5;
                while ((spectator = ActiveSpectator(home)) == null && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(spectator != null && spectator.Find(Clock).GetComponent<Text>().text == "01:00",
                    "Retry must create a new spectator at the original opening clock.");
                var tacticsButton = spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>();
                Require(tacticsButton.IsInteractable() && teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                    "A canceled match must reset the live-only tactics and cooldown.");
                if (applyTactics)
                {
                    SetLiveOrders(spectator, confirm: true);
                    string liveFeed = spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text;
                    Require(liveFeed.Contains("01:00  已调整赛中战术") && liveFeed.Contains("自定义分路") &&
                        liveFeed.Contains("上单 → 下路") && liveFeed.Contains("打野 → 自动"),
                        "The live feed must report the chosen route and unassigned jungler immediately.");
                }
                var speed = spectator.Find(Controls + "Btn_PlaySpeed").GetComponent<Button>();
                for (int step = 0; step < 3; step++)
                    Click(speed);
                Require(speed.transform.Find("Text").GetComponent<Text>().text == "X4",
                    "The playback rate must cycle through the original speed levels.");

                var marker = (RectTransform)spectator.Find("Map Area/Battlefield/Heroes/Hero 1");
                Vector2 initialPosition = marker.anchorMin;
                var blueScore = spectator.Find("GameScoreBoard/stat/kill/kill1").GetComponent<Text>();
                var redScore = spectator.Find("GameScoreBoard/stat/kill/kill2").GetComponent<Text>();
                until = Time.realtimeSinceStartupAsDouble + 10;
                while (redScore.text != "2" && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                Require(marker.anchorMin != initialPosition && blueScore.text == "1" &&
                    redScore.text == "2" && int.Parse(spectator.Find("PlayerInfo/eco/txt_tip").GetComponent<Text>().text) > 0 &&
                    spectator.Find(Feed).GetComponent<TextMeshProUGUI>().text.Contains("次击杀") &&
                    spectator.Find("Map Area/Battlefield/Creep Waves").childCount > 0,
                    "Observed movement, lane waves, economy and combat must report actual live match state.");

                var feed = spectator.Find(Feed).GetComponent<TextMeshProUGUI>();
                var liveClock = spectator.Find(Clock).GetComponent<Text>();
                bool blueGank = false;
                until = Time.realtimeSinceStartupAsDouble + 5;
                while (string.CompareOrdinal(liveClock.text, "04:00") < 0 && Time.realtimeSinceStartupAsDouble < until)
                {
                    blueGank |= feed.text.Contains("Spectator Probe · 中路支援集结");
                    yield return null;
                }
                Require(string.CompareOrdinal(liveClock.text, "04:00") >= 0 && blueGank != applyTactics,
                    "Both confirmed self-focus orders must cancel the original scheduled blue gank at 03:57.");
                if (applyTactics)
                {
                    Require(!tacticsButton.IsInteractable() && spectator.Find(Controls + "PauseText").GetComponent<Text>().text == "02:00后可以再次调整" &&
                        teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                        "The tactics cooldown must use the game clock and leave the unfinished match uncommitted.");
                    until = Time.realtimeSinceStartupAsDouble + 5;
                    while (!tacticsButton.IsInteractable() && Time.realtimeSinceStartupAsDouble < until)
                        yield return null;
                    Require(tacticsButton.IsInteractable() && string.CompareOrdinal(liveClock.text, "06:00") >= 0,
                        "The original five game-minute tactics cooldown must expire while playing.");
                    Click(tacticsButton);
                    var panel = spectator.Find("Live Tactics/Tactics Panel");
                    var attack = panel.Find("Late/Attack");
                    var routing = attack.Find("CustomPanel");
                    var bot = routing.Find("Bot/Positions/Position 0").GetComponent<Toggle>();
                    Require(routing.gameObject.activeInHierarchy && bot.isOn,
                        "Reopening confirmed tactics must show the active custom routing and the selected bottom lane.");
                    attack.Find("Toggles/Common").GetComponent<Toggle>().isOn = true;
                    Require(!routing.gameObject.activeInHierarchy, "Switching to common orders must hide custom lane choices.");
                    attack.Find("Toggles/Custom").GetComponent<Toggle>().isOn = true;
                    Require(routing.gameObject.activeInHierarchy && bot.isOn,
                        "Re-enabling custom routing must retain its last position assignments.");
                    routing.Find("Top/Positions/Position 0").GetComponent<Toggle>().isOn = true;
                    Require(!bot.isOn, "A player can be assigned to only one lane in the original custom panel.");
                    panel.Find("Early/Gank/Jungle/Dropdown").GetComponent<Dropdown>().value = 0;
                    CancelLiveOrders(spectator.Find("Live Tactics"));
                }

                Click(spectator.Find(Controls + "Btn_Play").GetComponent<Button>());
                string pausedClock = liveClock.text;
                var finish = spectator.Find(Controls + "Btn_Finish").GetComponent<Button>();
                PlayerPrefs.SetInt(languageKey, applyTactics ? 0 : 1);
                Click(finish);
                var transition = spectator.Find("UIFinishMatch");
                var finishBoard = (RectTransform)transition.Find("GameBoard");
                var progress = finishBoard.Find("progress").GetComponent<Slider>();
                Require(transition.gameObject.activeInHierarchy && finishBoard.anchoredPosition.y == 277 && progress.value == 0 &&
                    finishBoard.Find("txt_team1").GetComponent<Text>().text == league.PlayerClub.Name &&
                    finishBoard.Find("txt_team2").GetComponent<Text>().text.Length != 0 &&
                    finishBoard.Find("players_team1").childCount == 5 && finishBoard.Find("players_team1 (1)").childCount == 5 &&
                    finishBoard.Find("txt_hintInfo").GetComponent<Text>().text.StartsWith(applyTactics ? "技巧与提示：" : "Tip: ") &&
                    transition.GetComponentsInChildren<Text>(true).Any(label => label.text == (applyTactics ? "模拟比赛 …" : "Simulating match …")) &&
                    !finish.IsInteractable() && !tacticsButton.IsInteractable() && league.GetMobaResult(fixture) == null,
                    "Finish must open the original team and roster loading prefab before settlement.");
                PlayerPrefs.SetInt(languageKey, 0);
                finish.onClick.Invoke();
                Require(spectator.Cast<Transform>().Count(child => child.name == "UIFinishMatch") == 1,
                    "Repeated finish input must retain just one transition.");
                double transitionStart = Time.unscaledTimeAsDouble;
                while (Time.unscaledTimeAsDouble - transitionStart < 0.4)
                    yield return null;
                Require(liveClock.text == pausedClock && finishBoard.anchoredPosition.y < 277 && progress.value == 0 &&
                    home.IsMobaMatchRunning && league.GetMobaResult(fixture) == null,
                    "A paused match must retain its real tick while the board moves before the original fast-forward delay.");
                until = Time.realtimeSinceStartupAsDouble + 10;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < until)
                    yield return null;
                var result = league.GetMobaResult(fixture);
                Require(result != null && result.Seed == 1729 &&
                    ActiveSpectator(home) == null && home.transform.Find("MOBA Result").gameObject.activeInHierarchy,
                    "Finishing a paused match must run the rest of the same match and open its actual scorecard.");
                if (!applyTactics)
                    Require(result.FinishedTick == 578 && result.WinnerSide == 0 && result.Player.Kills == 14 &&
                        result.Opponent.Kills == 8 && result.Player.Towers == 6 &&
                        teamTactics.GetInstruction(Instruction.JungleGank) == originalRoam,
                        "The match without changed tactics must keep the original BO1 result.");
                else
                    ValidateSavedTactics(league, date, fixture.Team1Id);
                var replay = ValidateReplay(home, league, date, result, applyTactics);
                while (replay.MoveNext())
                    yield return replay.Current;
                Debug.Log(applyTactics
                    ? "Live tactics passed confirm/cancel, original game-time cooldown, gank suppression, defence scheduling, custom routing and save round trip."
                    : "Native spectator passed pacing, cancellation/retry, live-map combat and true quick settlement.");
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(languageKey, originalLanguage);
                else
                    PlayerPrefs.DeleteKey(languageKey);
                home.gameObject.SetActive(false);
                Object.Destroy(canvas);
            }
        }

        private static void LiveKey(Transform dialog, KeyCode key)
        {
            var keys = dialog.GetComponent<LegacyMobaLiveTacticsKeys>();
            Require(keys != null && keys.isActiveAndEnabled, "The live tactics editor must own the shortcut.");
            var handler = (Action<KeyCode>)typeof(LegacyMobaLiveTacticsKeys).GetField("handle", Fields).GetValue(keys);
            handler(key);
        }

        private static void CheckLiveShortcuts(Transform dialog, Dropdown order)
        {
            var apply = dialog.Find("Button_OK").GetComponent<Button>();
            var question = dialog.Find("Cancel Confirmation/Animation/btn");
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            LiveKey(dialog, KeyCode.Escape);
            Require(question.gameObject.activeInHierarchy && !apply.IsInteractable() && !order.IsInteractable() &&
                question.Find("btnCancel/Text").GetComponent<Text>().text == (english ? "Keep editing" : "继续编辑") &&
                question.Find("btnConfirm/Text").GetComponent<Text>().text == (english ? "Discard" : "放弃修改"),
                "The discard prompt must lock the orders and distinguish both actions.");
            apply.onClick.Invoke();
            Require(question.gameObject.activeInHierarchy, "A stale apply event cannot commit through the prompt.");
            LiveKey(dialog, KeyCode.Escape);
            Require(!question.gameObject.activeInHierarchy && order.IsInteractable() && apply.IsInteractable(),
                "Escape returns to editing without ending the pause.");
        }

        private static Transform CheckRestoredEditor(Transform spectator, string time, bool discardPrompt)
        {
            bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
            Require(spectator != null && spectator.Find(Clock).GetComponent<Text>().text == time,
                "Rebuild the live clock up to the opening tick of the unconfirmed pause.");
            var dialog = spectator.Find("Live Tactics");
            var question = dialog.Find("Cancel Confirmation/Animation");
            Require(dialog.gameObject.activeInHierarchy && question.gameObject.activeInHierarchy == discardPrompt &&
                dialog.Find("Button_OK").GetComponent<Button>().IsInteractable() == !discardPrompt &&
                dialog.Find("Button_OK/Text").GetComponent<Text>().text == (english ? "Apply and resume" : "应用并继续") &&
                dialog.Find("Tactical Pause Status").GetComponent<Text>().text.StartsWith(time + (english ? " · Tactics restored" : " · 已恢复战术草稿")) &&
                question.Find("content").GetComponent<Text>().text.Contains(english ? "five-minute" : "5 分钟") &&
                question.Find("btn/btnCancel/Text").GetComponent<Text>().text == (english ? "Keep editing" : "继续编辑"),
                "Restore the pending changes, prompt state and local action labels.");
            foreach (var path in new[] { "Btn_Play", "Btn_PlaySpeed", "Btn_Finish", "BTN/Btn_Tactic", "BTN/Btn_Economic", "BTN/Btn_Statistic" })
                Require(!spectator.Find(Controls + path).GetComponent<Button>().IsInteractable(),
                    "Keep spectator controls locked until the manager resolves the pause.");
            return dialog;
        }

        private static void SetLiveOrders(Transform spectator, bool confirm)
        {
            Click(spectator.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>());
            EditLiveOrders(spectator);
            var dialog = spectator.Find("Live Tactics");
            if (confirm)
                Click(dialog.Find("Button_OK").GetComponent<Button>());
            else
                CancelLiveOrders(dialog);
        }

        private static void EditLiveOrders(Transform spectator)
        {
            var dialog = spectator.Find("Live Tactics");
            var panel = dialog.Find("Tactics Panel");
            var midGank = panel.Find("Early/Gank/Mid/Dropdown").GetComponent<Dropdown>();
            Require(panel.gameObject.activeInHierarchy &&
                !spectator.Find(Controls + "Btn_Finish").GetComponent<Button>().IsInteractable() &&
                midGank.options.Count == 4 && midGank.options[0].text == "游走上路",
                "The original tactics pause locks playback and omits the self-lane option for mid.");
            panel.Find("Early/Gank/Jungle/Dropdown").GetComponent<Dropdown>().value = 4;
            midGank.value = 3;
            panel.Find("Early/Lane/Top/Dropdown").GetComponent<Dropdown>().value = 0;
            panel.Find("Late/Defense/Dropdown").GetComponent<Dropdown>().value = 2;
            var attack = panel.Find("Late/Attack");
            var routing = attack.Find("CustomPanel");
            Require(!routing.gameObject.activeInHierarchy, "The original common mode hides per-position controls.");
            attack.Find("Toggles/Custom").GetComponent<Toggle>().isOn = true;
            routing.Find("Bot/Positions/Position 0").GetComponent<Toggle>().isOn = true;
            var jungle = routing.Find("Bot/Positions/Position 1").GetComponent<Toggle>();
            jungle.isOn = true;
            jungle.isOn = false;
            routing.Find("Top/Positions/Position 2").GetComponent<Toggle>().isOn = true;
            routing.Find("Mid/Positions/Position 3").GetComponent<Toggle>().isOn = true;
        }

        private static void CancelLiveOrders(Transform tactics)
        {
            Click(tactics.Find("Button_Cancel").GetComponent<Button>());
            var confirm = tactics.Find("Cancel Confirmation/Animation/btn/btnConfirm").GetComponent<Button>();
            Require(confirm.gameObject.activeInHierarchy && tactics.gameObject.activeInHierarchy,
                "Canceling an edit must ask for confirmation before discarding the draft orders.");
            Click(confirm);
        }

        private static IEnumerator ValidateReplay(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            DateTime date, LegacyOpeningMobaResult result, bool applyTactics)
        {
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Fields)
                .Invoke(league, new object[] { date });
            var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))saved.GetType().GetMethod("Restore", Fields).Invoke(saved, null);
            typeof(LegacyOpeningHomeView).GetMethod("Show", Fields, null,
                new[] { typeof(LegacyOpeningLeague), typeof(DateTime) }, null).Invoke(home, new object[] { restored, date });
            var fixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague).GetMethod("GetScheduledPlayerFixture", Fields)
                .Invoke(restored, new object[] { date });
            ValidateHeadToHead(home, restored, fixture, applyTactics);
            Click(Bound<Button>(home, "dateButton"));
            Click(ArchiveButton("Open Match Archive"));
            var row = home.GetComponentsInChildren<Text>().Single(item => item.name == "Archive Game 0");
            Require(row.text.Contains(ReportDate(date)) &&
                row.text.Contains($"{result.Player.Kills} : {result.Opponent.Kills}"),
                "The history must match the restored date and actual MOBA kills.");
            Click(ArchiveButton("Archive Year"));
            Click(ArchiveButton("Archive Filter Replays"));
            Click(ArchiveButton("Archive Competition"));
            Require(row.gameObject.activeInHierarchy, "The actual recording must match the year, league and has-replay filters.");
            Click(ArchiveButton("Archive Competition"));
            Require(!row.gameObject.activeInHierarchy, "A regular league result must be excluded by the cup filter.");
            for (int step = 0; step < 3; step++)
                Click(ArchiveButton("Archive Competition"));
            Click(ArchiveButton("Archive Watch 0"));
            var resultPage = home.transform.Find("MOBA Result/Result Panel");

            Button ArchiveButton(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
            Transform overlay = null;
            Scrollbar bar = null;
            double until = Time.realtimeSinceStartupAsDouble + 10;
            while (bar == null && Time.realtimeSinceStartupAsDouble < until)
            {
                overlay = ActiveSpectator(home);
                bar = overlay?.Find("Progress/Slider")?.GetComponent<Scrollbar>();
                if (bar == null)
                    yield return null;
            }
            Require(bar != null, "Rebuild the automatic replay and timeline.");
            var noBattles = overlay.Find(Controls + "BTN/Btn_Tactic").GetComponent<Button>();
            Require(!noBattles.IsInteractable() && noBattles.GetComponentInChildren<Text>().text ==
                (PlayerPrefs.GetInt("ESC2027.Language", 0) == 1 ? "No manual battles" : "无手动交锋"),
                "An automatic replay must not offer live tactical orders or invented battle records.");
            var pause = overlay.Find(Controls + "Btn_Play").GetComponent<Button>();
            var clock = overlay.Find(Clock).GetComponent<Text>();
            var feed = overlay.Find(Feed).GetComponent<TextMeshProUGUI>();
            var statsButton = overlay.Find(Controls + "BTN/Btn_Statistic").GetComponent<Button>();
            var goldButton = overlay.Find(Controls + "BTN/Btn_Economic").GetComponent<Button>();
            var report = overlay.Find(Controls + "BTN/Btn_GameResult").gameObject;
            Click(statsButton);
            string held = clock.text;
            yield return null;
            Click(goldButton);
            Require(pause.image.sprite.name == "btn_play" && clock.text == held && !goldButton.IsInteractable(),
                "Keep the replay paused across a switch from statistics to economy.");
            Click(overlay.Find("Spectator Economy/CloseBtn").GetComponent<Button>());
            until = Time.realtimeSinceStartupAsDouble + 4;
            while (clock.text == held && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            Require(pause.image.sprite.name == "btn_pause" && clock.text != held,
                "Closing the chart must resume a playing replay.");
            Click(statsButton);
            Click(overlay.Find("Spectator Statistics/Red/TeamRed/4/Data/HeroIcon/productIcon").GetComponent<Button>());
            Require(pause.image.sprite.name == "btn_play" && overlay.Find("PlayerInfoRed (4)/selected").gameObject.activeInHierarchy,
                "Inspecting the opposing support must keep the replay paused.");
            Click(pause);
            Click(goldButton);
            var gold = overlay.Find("Spectator Economy");
            bar.value = 1f;
            Require(!gold.gameObject.activeSelf && report.activeSelf && pause.image.sprite.name == "btn_play" &&
                clock.text == $"{result.FinishedTick * 3 / 60:00}:{result.FinishedTick * 3 % 60:00}" &&
                overlay.Find("GameScoreBoard/stat/kill/kill1").GetComponent<Text>().text == result.Player.Kills.ToString(),
                "Seeking to the end must expose the exact saved finish tick and kills.");
            string completeFeed = feed.text;
            yield return null;
            Click(statsButton);
            Click(overlay.Find("Spectator Statistics/CloseBtn").GetComponent<Button>());
            Require(report.activeSelf && bar.value == 1f && pause.image.sprite.name == "btn_play" && feed.text == completeFeed,
                "Closing a final-frame chart must not restart the replay or leave for the report.");
            int Total(string pattern) => System.Text.RegularExpressions.Regex.Matches(completeFeed, pattern)
                .Cast<System.Text.RegularExpressions.Match>().Sum(match => int.Parse(match.Groups[1].Value));
            var players = result.Statistics.Player.Concat(result.Statistics.Opponent).ToArray();
            Require(Total(@"获得 (\d+) 次击杀") == players.Sum(player => player.Kills) &&
                Total(@"阵亡 (\d+) 次") == players.Sum(player => player.Deaths) &&
                Total(@"获得 (\d+) 次助攻") == players.Sum(player => player.Assists),
                "Replayed combat events must account for all ten players' scorecard totals.");
            ValidateReplayAssists(home, completeFeed, players.Select(player => player.Assists).ToArray());
            Require(Total(@"摧毁 (\d+) 座防御塔") == result.Player.Towers + result.Opponent.Towers &&
                Total(@"击杀 (\d+) 条巨龙") == result.Player.Dragons + result.Opponent.Dragons,
                "Replay objective totals must match both teams on the scorecard.");
            const string change = "已调整赛中战术";
            Require(completeFeed.Split(new[] { change }, StringSplitOptions.None).Length == (applyTactics ? 2 : 1) &&
                (!applyTactics || completeFeed.Contains("01:00  " + change) &&
                    completeFeed.Contains("上单 → 下路") && completeFeed.Contains("打野 → 自动")),
                "Only confirmed changes should appear at the pause time. Canceling the second edit adds no entry.");
            bar.value = 0f;
            Require(clock.text == "01:00" && !feed.text.Contains("次击杀") &&
                !feed.text.Contains("阵亡") && !feed.text.Contains("次助攻") && !feed.text.Contains("（助攻：") &&
                !feed.text.Contains("座防御塔") && !feed.text.Contains("条巨龙") && !feed.text.Contains(change),
                "Rewinding to the beginning must rewind the clock and remove future log entries.");
            bar.value = 1f;
            Require(feed.text == completeFeed, "Seeking forward again must restore the event feed exactly once.");
            Click(goldButton);
            Click(pause);
            Require(bar.value == 0f && !report.activeSelf && pause.image.sprite.name == "btn_pause" && goldButton.IsInteractable(),
                "Only an explicit restart may dismiss the chart and play from the beginning.");
            Click(statsButton);
            Click(overlay.Find(Controls + "Btn_Finish").GetComponent<Button>());
            Require(ActiveSpectator(home) == null && resultPage.gameObject.activeInHierarchy &&
                restored.GetMobaGames(fixture).Count == 1,
                "Leaving a replay returns to the scorecard without settling the game again.");
            var page = typeof(LegacyOpeningHomeView).GetField("mobaResult", Fields).GetValue(home);
            var game = restored.GetMobaResult(fixture);
            var totals = resultPage.Find("Blue Totals").GetComponent<Text>().text;
            var error = resultPage.Find("MOBA Replay Error").GetComponent<Text>();
            var recording = typeof(LegacyOpeningMobaResult).GetProperty("Replay", Fields);
            var original = recording.GetValue(game);
            // Only the detached checkpoint is modified. Lose the recording between the click and first frame.
            string[] entries = { "Watch MOBA Replay", "Btn_Economic", "Btn_Statistic" };
            foreach (string entry in entries)
            {
                Click(resultPage.Find(entry).GetComponent<Button>());
                try
                {
                    recording.SetValue(game, null);
                    yield return null;
                    yield return null;
                }
                finally
                {
                    recording.SetValue(game, original);
                }
                Require(error.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(error.text) &&
                    ActiveSpectator(home) == null && typeof(LegacyOpeningHomeView).GetField("mobaReplayCoroutine", Fields).GetValue(home) == null &&
                    !resultPage.parent.Find("Final Review").gameObject.activeSelf &&
                    entries.All(name => !resultPage.Find(name).gameObject.activeSelf) &&
                    resultPage.Find("Close MOBA Result").GetComponent<Button>().IsInteractable() &&
                    resultPage.Find("Blue Totals").GetComponent<Text>().text == totals &&
                    restored.GetMobaGames(fixture).Count == 1, "A failed replay must keep the original scorecard accessible.");
                page.GetType().GetMethod("SelectGame", Fields).Invoke(page, new object[] { 0 });
                Require(!error.gameObject.activeSelf && entries.All(name => resultPage.Find(name).gameObject.activeSelf),
                    "A temporary playback failure must not remove a recording or persist an error on the next view.");
            }
            Debug.Log("Original replay progress passed history filters, checkpoint restore, exact final score, rewind, and exit without settlement.");
        }

        private static void ValidateReplayAssists(LegacyOpeningHomeView home, string feed, int[] scorecard)
        {
            object Read(object item, string name) => item.GetType().GetField(name, Fields).GetValue(item);
            var viewer = Read(home, "mobaReplay");
            var events = (IEnumerable)Read(Read(Read(viewer, "previous"), "Economy"), "Events");
            string[] names = (string[])Read(viewer, "combatNames");
            string[] lanes = { "上单", "打野", "中单", "ADC", "辅助" };
            Require(names.Length == scorecard.Length && names.Select((name, slot) =>
                name == lanes[slot % lanes.Length] || name.EndsWith($"({lanes[slot % lanes.Length]})", StringComparison.Ordinal)).All(ok => ok),
                "Battle log names must distinguish players by their original positions.");
            var lines = feed.Split('\n');
            var credited = new int[scorecard.Length];
            int assisted = 0;
            foreach (var entry in events)
            {
                if (Read(entry, "Victim") is not Position victim)
                    continue;
                var helpers = (IReadOnlyList<Position>)Read(entry, "Assistants");
                if (helpers.Count == 0)
                    continue;
                int side = (int)Read(entry, "Side");
                var killer = (Position)Read(entry, "Actor");
                Require(!helpers.Contains(killer) && helpers.Distinct().Count() == helpers.Count,
                    "The killer cannot assist the same kill. Multiple hits grant only one assist per teammate.");
                int Slot(Position role) => side * lanes.Length + (int)role;
                foreach (var helper in helpers)
                    credited[Slot(helper)]++;
                string target = names[(1 - side) * lanes.Length + (int)victim];
                string attribution = target + "（助攻：" + string.Join("、", helpers.Select(role => names[Slot(role)])) + "）";
                Require(lines.Any(line => line.Contains("  " + names[Slot(killer)] + " ") && line.Contains(attribution)),
                    "The replay log must pair each victim with the corresponding killer and helpers.");
                assisted++;
            }
            Require(assisted > 0 && credited.SequenceEqual(scorecard) &&
                feed.Split(new[] { "（助攻：" }, StringSplitOptions.None).Length == assisted + 1,
                "Every scorecard assist must appear once against the right player, without inventing solo-kill helpers.");
        }


        private static void ValidateReportFollow(LegacyOpeningHomeView home, Transform report, LegacyOpeningLeague league,
            LegacyOpeningMobaResult game, bool english)
        {
            var source = report.Find("MOBA Scoreboard/Common/Statistics/team2/player2/name").GetComponent<Button>();
            Click(source);
            var rival = game.Statistics.Opponent[1];
            var profile = report.parent.Find("MOBA Report Player/Profiles/Scouting Profile");
            var follow = profile.Find("Follow Match Player").GetComponent<Button>();
            var mark = follow.transform.Find("Background/Checkmark").gameObject;
            Require(!mark.activeSelf && follow.GetComponentInChildren<Text>().text == (english ? "Follow" : "关注") &&
                profile.Find("Investigation Name").GetComponent<Text>().text == rival.Nickname &&
                profile.Find("Investigation Knowledge").gameObject.activeInHierarchy &&
                profile.GetComponentInChildren<LegacyOpeningPlayerDetail>(true) == null,
                "The rival name opens the scouted profile, never the private squad panel.");
            var changed = typeof(LegacyOpeningHomeView).GetEvent("CheckpointChanged", Fields);
            int writes = 0;
            Action<DateTime> observe = _ => writes++;
            changed.GetAddMethod(true).Invoke(home, new object[] { observe });
            try
            {
                Click(follow);
                Require(writes == 1 && mark.activeSelf &&
                    follow.GetComponentInChildren<Text>().text == (english ? "Unfollow" : "取消关注"),
                    "Follow by member ID and request just one checkpoint.");
                var restored = LegacyOpeningCupValidation.Restore(league, game.Fixture.Date.Date);
                var market = typeof(LegacyOpeningLeague).GetProperty("ContractMarket", Fields).GetValue(restored);
                Require((bool)market.GetType().GetMethod("IsFollowed", Fields).Invoke(market, new object[] { rival.MemberId }),
                    "A reopened scouting list must contain the actual opposing jungler.");
                Click(follow);
                Require(writes == 2 && !mark.activeSelf, "Unfollow the same player without touching match progress.");
            }
            finally { changed.GetRemoveMethod(true).Invoke(home, new object[] { observe }); }
            Click(profile.Find("Close Scouting Profile").GetComponent<Button>());
            Require(source.IsInteractable() && league.GetMobaResult(game.Fixture) == game,
                "Return to the same head-to-head scorecard after managing follows.");
        }

        private static void ValidateHeadToHead(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture first, bool english)
        {
            var later = league.RegularFixtures.Select(match => match.Date.Date).Distinct()
                .Where(day => day > first.Date.Date).OrderBy(day => day)
                .Select(day => league.GetDuePlayerFixture(day, _ => false)).Where(match => match != null).ToArray();
            var rematch = later.First(match => match.Team2Id == first.Team2Id);
            var other = later.First(match => match.Team2Id != first.Team2Id);
            var overview = (LegacyOpeningMobaOverview)typeof(LegacyOpeningHomeView)
                .GetMethod("GetPregame", Fields).Invoke(home, null);
            int originalLanguage = PlayerPrefs.GetInt("ESC2027.Language", 0);
            PlayerPrefs.SetInt("ESC2027.Language", english ? 1 : 0);
            try
            {
                overview.Show(league, rematch);
                var list = Bound<ScrollRect>(overview, "pastRecords");
                var button = list.content.GetComponentsInChildren<Button>().Single();
                var game = league.GetMobaResult(first);
                string Cell(string name) => button.transform.Find(name).GetComponent<Text>().text;
                Require(list.transform.parent.Find("title").GetComponent<Text>().text ==
                    (english ? "Head-to-head" : "交手记录") && Cell("date") == ReportDate(first.Date) &&
                    Cell("cp").Length > 0 && Cell("vs") == (game.WinnerSide == 0 ? "BO1 1 : 0" : "BO1 0 : 1") &&
                    Cell("t1") == league.Teams.Single(team => team.Id == first.Team1Id).Name &&
                    Cell("t2") == league.Teams.Single(team => team.Id == first.Team2Id).Name &&
                    Cell("View Report") == (english ? "View report" : "查看战报"),
                    "Show both clubs and the saved first leg on the original meeting row.");
                Click(button);
                var report = home.transform.Find("MOBA Result/Result Panel");
                Require(report.Find("Match Details").GetComponent<Text>().text.Contains(ReportDate(first.Date)) &&
                    report.Find("Watch MOBA Replay").GetComponent<Button>().IsInteractable() &&
                    report.Find("Watch MOBA Replay").gameObject.activeInHierarchy &&
                    !report.Find("Leave MOBA Result").gameObject.activeSelf, "Open the recorded first leg read-only.");
                ValidateReportFollow(home, report, league, game, english);
                Click(report.Find("Close MOBA Result").GetComponent<Button>());
                Require(button.IsInteractable() && league.GetMobaResult(rematch) == null, "Return without playing the rematch.");
                overview.Show(league, other);
                Require(list.content.GetComponentsInChildren<Button>().Length == 0 && list.content.rect.height == 0,
                    "Switching opponents must clear pooled meetings.");
                overview.Show(league, rematch);
                Require(list.content.GetComponentsInChildren<Button>().Single() == button, "Reuse one row when returning.");
                Click(Bound<Button>(overview, "close"));
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", originalLanguage);
            }
        }

        private static void ValidateSavedTactics(LegacyOpeningLeague league, DateTime date, int teamId)
        {
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", Fields)
                .Invoke(league, new object[] { date });
            string json = JsonUtility.ToJson(checkpoint);
            var saved = JsonUtility.FromJson(json, checkpoint.GetType());
            var (restored, _) = ((LegacyOpeningLeague, DateTime))saved.GetType().GetMethod("Restore", Fields).Invoke(saved, null);
            foreach (var state in new[] { league, restored })
            {
                var tactics = state.Teams.Single(team => team.Id == teamId).MobaTactics;
                Require(tactics.GetInstruction(Instruction.JungleGank) == 4 && tactics.GetInstruction(Instruction.MidGank) == 4 &&
                    tactics.GetInstruction(Instruction.TopAttitude) == 0 && tactics.GetInstruction(Instruction.DefenceAttitude) == 2,
                    "Match settlement and reload must retain only the confirmed live tactics.");
            }
            Require(json.Contains(",\"mobaCustomLanes\":true") && json.Contains($",\"mobaCustomLaneMask\":{CustomMask}") &&
                ReadLanePlan(restored.Teams.Single(team => team.Id == teamId).MobaTactics).Equals(
                    ReadLanePlan(league.Teams.Single(team => team.Id == teamId).MobaTactics)),
                "Settlement and reload must retain the exact confirmed routing mode and original bit mask.");
            string oldJson = json.Replace(",\"mobaDefenceAttitude\":2", string.Empty)
                .Replace(",\"mobaCustomLanes\":true", string.Empty)
                .Replace($",\"mobaCustomLaneMask\":{CustomMask}", string.Empty);
            Require(oldJson.Length < json.Length, "The tactics compatibility probe must omit the newly saved fields.");
            var old = JsonUtility.FromJson(oldJson, checkpoint.GetType());
            var (oldLeague, _) = ((LegacyOpeningLeague, DateTime))old.GetType().GetMethod("Restore", Fields).Invoke(old, null);
            var oldTactics = oldLeague.Teams.Single(team => team.Id == teamId).MobaTactics;
            Require(oldTactics.GetInstruction(Instruction.DefenceAttitude) == 0 &&
                ReadLanePlan(oldTactics).Equals(CreateLanePlan(enabled: false, mask: 0)),
                "Old checkpoints must use conservative defence and default automated routing.");
        }

        private static void ValidateDefenceScheduling(LegacyOpeningMobaMatchInput input)
        {
            var (runtime, match) = CreateRuntime(input);
            Require(runtime.GetSide(0).DefenseAttitude == 0, "An unchanged club must keep the original conservative defence.");
            var orders = input.Player.TeamInstructions.Concat(new[] { 2 }).ToArray();
            ApplyLiveOrders(runtime, orders, enabled: true);
            Require(runtime.GetSide(0).DefenseAttitude == 2, "The live instruction must reach the native scheduler's team state.");

            match.Events.RecordEscape(2);
            match.Events.TowerDestroyed(0, LegacyMobaTowerType.InnerTowerTop);
            var combat = match.Events.PendingEvents.Single(action => action.Type == LegacyMobaEventType.Combat);
            Require(match.Events.Phase == LegacyMobaEventPhase.Late && match.Events.InferiorSide == 0 &&
                combat.AttackingSide == 1 && combat.Defenders.Count == 5,
                "The original aggressive late defence requires all five players in the scheduled fight.");
            Require(HasLanes(runtime, 0, DefaultLanes) && HasLanes(runtime, 1, DefaultLanes),
                "The player's custom routes must not override the stronger opponent's lanes.");
        }

        private static void ValidateCustomRouting(LegacyOpeningMobaMatchInput input)
        {
            var (runtime, match) = CreateRuntime(input);
            var orders = input.Player.TeamInstructions.Concat(new[] { 0 }).ToArray();
            ApplyLiveOrders(runtime, orders, enabled: true);
            var earlyLanes = new[] { Lane.TopLane, Lane.None, Lane.MidLane, Lane.BotLane, Lane.BotLane };
            match.AdvanceTick();
            Require(match.Events.Phase == LegacyMobaEventPhase.Early && HasLanes(runtime, 0, earlyLanes),
                "An early custom plan must preserve the original opening lane assignments and jungling.");
            while (match.Events.Phase == LegacyMobaEventPhase.Early && match.AdvanceTick()) { }
            Require(match.Events.Phase == LegacyMobaEventPhase.Middle && HasLanes(runtime, 0, earlyLanes),
                "Custom lane assignments must stay inactive during the middle phase.");
            while (!match.Events.InLate && match.AdvanceTick()) { }
            Require(match.Events.Phase == LegacyMobaEventPhase.Late && match.Events.InferiorSide == 1 &&
                HasLanes(runtime, 0, SelectedLanes) && HasLanes(runtime, 1, SelectedLanes),
                "During ordinary late play, both teams must follow the advantageous blue plan by position.");
            ApplyLiveOrders(runtime, orders, enabled: false);
            Require(HasLanes(runtime, 0, DefaultLanes) && HasLanes(runtime, 1, DefaultLanes),
                "Switching back to the original automatic mode must refresh both teams immediately.");
            ApplyLiveOrders(runtime, orders, enabled: true);
            Require(HasLanes(runtime, 0, SelectedLanes) && HasLanes(runtime, 1, SelectedLanes),
                "Re-enabling the same plan mid-match must restore the selected routes without changing inferiority.");

            match.Events.TowerDestroyed(1, LegacyMobaTowerType.InhibTowerBot);
            Require(match.Events.DeepLate &&
                HasLanes(runtime, 0, Lane.BotLane, Lane.BotLane, Lane.BotLane, Lane.BotLane, Lane.BotLane) &&
                HasLanes(runtime, 1, Lane.TopLane, Lane.BotLane, Lane.MidLane, Lane.BotLane, Lane.BotLane),
                "The original deep-late attack and defence routes must override the stored custom plan.");
        }

        private static object ReadLanePlan(LegacyOpeningMobaTactics tactics) =>
            typeof(LegacyOpeningMobaTactics).GetProperty("CustomLanes", Fields).GetValue(tactics);

        private static object CreateLanePlan(bool enabled, int mask)
        {
            var type = typeof(LegacyOpeningMobaTactics).GetProperty("CustomLanes", Fields).PropertyType;
            return Activator.CreateInstance(type, Fields, null, new object[] { enabled, mask }, null);
        }

        private static (ILegacyMobaMatchRuntime Runtime, LegacyMobaMatchSimulation Match) CreateRuntime(LegacyOpeningMobaMatchInput input)
        {
            var type = typeof(LegacyMobaNativeRunner).Assembly.GetType("ESportsClub.Simulation.LegacyMobaNativeRuntime", true);
            var runtime = (ILegacyMobaMatchRuntime)Activator.CreateInstance(type, Fields, null, new object[] { input }, null);
            return (runtime, (LegacyMobaMatchSimulation)type.GetProperty("Match", Fields).GetValue(runtime));
        }

        private static void ApplyLiveOrders(ILegacyMobaMatchRuntime runtime, int[] orders, bool enabled) =>
            runtime.GetType().GetMethod("ApplyLiveTactics", Fields)
                .Invoke(runtime, new object[] { orders, CreateLanePlan(enabled, CustomMask) });

        private static bool HasLanes(ILegacyMobaMatchRuntime runtime, int side, params Lane[] expected)
        {
            for (int i = 0; i < expected.Length; i++)
            {
                var position = (Position)i;
                var lane = expected[i];
                if (lane == Lane.None ? runtime.HasTask(side, position) : !runtime.GetLanePlayers(side, lane).Contains(position))
                    return false;
            }
            return true;
        }

        private static Transform ActiveSpectator(LegacyOpeningHomeView home)
        {
            var view = home.transform.Find("MOBA Spectator");
            return view != null && view.gameObject.activeInHierarchy ? view : null;
        }

        private static string ReportDate(DateTime date) => (string)typeof(LegacyOpeningLeague).Assembly
            .GetType("ESportsClub.Club.LegacyTitleGameSettings")
            .GetMethod("FormatDate", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { date, false });

        private static T Bound<T>(Object owner, string property) where T : Object =>
            (T)new SerializedObject(owner).FindProperty(property).objectReferenceValue;

        private static void Click(Button button)
        {
            Require(button != null && button.isActiveAndEnabled && button.IsInteractable(),
                $"The spectator control must be available: {button?.name}.");
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current)
                { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
