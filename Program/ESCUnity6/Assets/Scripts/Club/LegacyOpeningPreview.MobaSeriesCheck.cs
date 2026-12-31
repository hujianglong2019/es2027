#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectMobaSeries(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string sample = Path.Combine(Application.dataPath, "..", "Samples", phase + ".json");
            string path = Path.Combine(Application.persistentDataPath, "legacy-opening." +
                Guid.NewGuid().ToString("N") + ".json");
            File.Copy(sample, path);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == Path.GetFileName(path),
                "The MOBA series did not load through the title.");
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            var fixture = league.GetDuePlayerFixture(home.CurrentDate, _ => false);
            int bestOf = phase == "MobaSponsorStart" ? 1 : phase.StartsWith("MobaWorld", StringComparison.Ordinal) ? 5 : 3;
            int previous = phase is "MobaWorldDecider" or "MobaWorldNews" ? 4 :
                phase == "MobaCupReports" || phase.EndsWith("Next", StringComparison.Ordinal) ? 1 : 0;
            require(fixture != null && fixture.BestOf == bestOf && league.GetMobaGames(fixture).Count == previous &&
                league.GetMobaResult(fixture) == null, "Resume the correct incomplete series.");
            if (phase == "MobaBattle")
            {
                // The isolated series must take the same edited names into orders, combat and replays.
                Rename(null);
                Rename(fixture.Team1Id == league.PlayerTeam.Id ? fixture.Team2Id : fixture.Team1Id);
                void Rename(int? rival)
                {
                    var members = league.EditableRoster(rival, null).ToArray();
                    var edits = members.Select((member, i) =>
                    {
                        var old = member.Draft.PlayerIdentity;
                        string prefix = rival.HasValue ? "B" : "A";
                        string name = prefix + (i + 1) + LegacyTitleGameSettings.Localize("海岸职业竞技俱乐部训练队长", "NorthWindTrainingCaptain");
                        return new LegacyOpeningLeague.PlayerEdit(name, old.FirstName, old.LastName, old.Nation, old.CustomFigure);
                    }).ToArray();
                    require(league.ApplyCurrentPlayerEdits(members, edits, out _, rival) == LegacyOpeningLeague.PlayerEditRejection.None,
                        "Apply the long player names before the series.");
                }
            }
            IEnumerable Capture(string scene)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + scene))) yield return step;
            }
            if (phase == "MobaWorldNews")
            {
                foreach (var step in InspectWorldNews(fixture, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaStatsResume" or "MobaGoldResume" or "MobaOrdersResume")
            {
                foreach (var step in InspectRestoredCharts(phase, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase == "MobaTacticResumeNext")
            {
                foreach (var step in InspectPreparationSave(true, press, Capture, require)) yield return step;
                yield break;
            }
            if (phase == "MobaCup")
            {
                foreach (var step in EnterCalendarCup(fixture, press, button, Capture, require)) yield return step;
            }
            else if (button("Btn_StartMatch") == null)
                ClickStandalone(home.CheckContinueButton);
            yield return null;
            float limit = Time.realtimeSinceStartup + 15;
            while (button("Btn_StartMatch") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Pregame")) yield return step;
            require(button("Btn_StartMatch")?.IsInteractable() == true, "Open the live pregame via Continue.");
            void SingleLine(Text label)
            {
                var layout = label.cachedTextGenerator;
                require(layout.lineCount == 1 && layout.characterCountVisible >= label.text.Length,
                    $"Clipped match caption {label.text} ({layout.lineCount} lines, {layout.characterCountVisible} visible).");
            }
            var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            SingleLine(pregame.transform.Find("UICenter/Title/Text").GetComponent<Text>());
            if (phase == "MobaCupReports")
            {
                foreach (var step in InspectPregameCupReport(fixture, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaSponsorStart" or "MobaSponsorNext")
            {
                foreach (var step in InspectCupPreparation(pregame, fixture, press, button, Capture, require)) yield return step;
                if (phase == "MobaSponsorStart") yield break;
            }
            if (fixture.IsWorldCup)
            {
                press("BtnDetail");
                foreach (var step in Capture("Cup")) yield return step;
                press("Cup Schedule Tab");
                foreach (var step in Capture("Tree")) yield return step;
                var tree = button("Close Club Cup").transform.parent.Find("Schedule/KnockOut");
                var pair = tree.GetComponentsInChildren<RectTransform>()
                    .Single(row => row.name.StartsWith("Cup Pair ", StringComparison.Ordinal) &&
                        (row.Find("Team1/IsPlayer").gameObject.activeInHierarchy ||
                         row.Find("Team2/IsPlayer").gameObject.activeInHierarchy));
                bool first = pair.Find("Team1/IsPlayer").gameObject.activeInHierarchy;
                var (ours, theirs) = league.GetMobaSeriesScore(fixture);
                require(pair.Find("Team1/Score").GetComponent<Text>().text == (first ? ours : theirs).ToString() &&
                    pair.Find("Team2/Score").GetComponent<Text>().text == (first ? theirs : ours).ToString(),
                    "Semifinal scores must follow the draw, including a partial series.");
                press("Close Club Cup");
                yield return null;
                require(button("Btn_StartMatch")?.IsInteractable() == true && league.GetMobaGames(fixture).Count == previous,
                    "Return to the same pregame without advancing.");
            }
            press("Btn_StartMatch");
            foreach (var step in Capture("Tactics")) yield return step;
            var tactics = home.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
            bool rotate = phase == "MobaBenchNext";
            int formerStarter = league.PlayerTeam.Members[0].Id;
            int newStarter = formerStarter;
            if (rotate)
            {
                var before = league.Balance;
                newStarter = league.Reserves.Single().Id;
                foreach (var step in InspectBenchPool(tactics, Capture, require, SingleLine))
                    yield return step;
                var row = tactics.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>().First();
                ClickStandalone(row.Change);
                yield return null;
                var substitute = tactics.GetComponentsInChildren<Button>().Single(b =>
                    b.GetComponentsInChildren<Text>().Any(text => text.text.StartsWith("Bench · ", StringComparison.Ordinal) ||
                        text.text.StartsWith("替补 · ", StringComparison.Ordinal)));
                var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                UnityEngine.EventSystems.ExecuteEvents.Execute(substitute.gameObject, pointer,
                    UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                foreach (var step in Capture("Compare")) yield return step;
                require(tactics.transform.Find("MOBA Swap Comparison").gameObject.activeInHierarchy &&
                    league.PlayerTeam.Members[0].Id == formerStarter && league.Balance == before,
                    "Inspecting the replacement must not change the starter or the balance.");
                ClickStandalone(substitute);
                foreach (var step in Capture("Substitute")) yield return step;
                require(league.PlayerTeam.Members[0].Id == newStarter && league.Reserves.Single().Id == formerStarter &&
                    league.GetMobaGames(fixture).Single().Statistics.Player[0].MemberId == formerStarter,
                    "Changing the second lineup must not overwrite the first game's top laner.");
                ClickStandalone(tactics.transform.Find("MOBA Lineup Profile/Btn_Close").GetComponent<Button>());
                yield return null;
                ClickStandalone(tactics.transform.Find("Attitude/Button").GetComponent<Button>());
                foreach (var step in InspectPreparationSave(false, press, Capture, require)) yield return step;
            }
            SingleLine(tactics.GetComponentsInChildren<Text>().First(label => label.text is "射手和辅助" or "ADC & Support"));
            press("Btn_StartMatch");
            foreach (var step in Capture("Settings")) yield return step;
            if (rotate)
                foreach (var step in InspectPickPriority(Capture, require)) yield return step;
            press("Btn_StartMatch");
            foreach (var step in Capture("Draft")) yield return step;
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            require(board != null && board.Fixture == fixture, "Expected the same competition and opponent.");
            if (phase == "MobaCup")
                foreach (var step in InspectManagerDraft(board, false, Capture, require)) yield return step;
            if (!board.IsComplete && previous > 0)
            {
                if (button("BtnHand")?.IsInteractable() == true)
                {
                    press("BtnHand");
                    yield return null;
                }
                float until = Time.realtimeSinceStartup + 12;
                Button Choice() => board.GetComponentsInChildren<LegacyOpeningMobaDraftHero>()
                    .SelectMany(item => item.GetComponentsInChildren<Button>())
                    .FirstOrDefault(b => b.IsInteractable() && b.name is "Pick" or "Ban");
                while (!board.IsComplete && Choice() == null && Time.realtimeSinceStartup < until) yield return null;
                require(Choice() != null, "Manual draft needs a selectable hero.");
                ClickStandalone(Choice());
                foreach (var step in Capture("Manual")) yield return step;
            }
            if (!board.IsComplete)
            {
                press("BtnPass");
                foreach (var step in Capture("Complete")) yield return step;
            }
            require(board.IsComplete && button("BtnPass")?.IsInteractable() == true, "The draft must be ready to play.");
            if (phase == "MobaCup")
                foreach (var step in InspectManagerDraft(board, true, Capture, require)) yield return step;
            if (phase == "MobaSkills")
                foreach (var step in InspectParkedResearch(press, button, Capture, require)) yield return step;
            press("BtnPass");
            foreach (var step in InspectManagerMatchLoading(fixture, false, Capture, require)) yield return step;
            limit = Time.realtimeSinceStartup + 40;
            while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Live")) yield return step;
            require(home.IsMobaMatchRunning, "Use the production spectator.");
            var hud = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "MOBA Spectator");
            var title = hud.Find("GameLogger/Panel/Title").GetComponent<Text>();
            require(title.text == LegacyTitleGameSettings.Localize("比赛战报", "Match log"), "Translate the live match log.");
            SingleLine(title);
            var roles = hud.GetComponentsInChildren<Text>().Where(t => t.name == "position" && t.transform.parent.name == "lv").ToArray();
            require(roles.Length == 10, "Show all ten player positions.");
            foreach (var role in roles) SingleLine(role);
            foreach (string key in new[] { "Btn_Battle", "Btn_Economic", "Btn_Statistic", "Btn_Tactic", "Btn_Finish" })
                SingleLine(button(key).transform.Find("Text").GetComponent<Text>());
            press("Btn_PlaySpeed");
            yield return null;
            press("Btn_Play");
            foreach (var step in Capture("Pause")) yield return step;
            require(home.IsMobaMatchRunning && league.GetMobaGames(fixture).Count == previous, "Pause cannot settle a partial game.");
            bool charts = phase is "MobaCup" or "MobaCupNext" or "MobaChartsNext";
            if (charts)
            {
                foreach (var step in InspectLiveCharts(phase == "MobaCup", press, button, Capture, require)) yield return step;
            }
            else if (phase == "MobaBattle")
            {
                foreach (var step in InspectManualBattle(press, button, Capture, require)) yield return step;
            }
            else press("Btn_Play");
            yield return null;
            press("Btn_Finish");
            var transition = home.GetComponentInChildren<LegacyOpeningMobaFinishView>();
            if (transition != null)
            {
                var card = (RectTransform)transition.transform.Find("GameBoard");
                limit = Time.realtimeSinceStartup + 3;
                while (card != null && card.anchoredPosition.y > -card.rect.height / 2 &&
                    Time.realtimeSinceStartup < limit) yield return null;
            }
            foreach (var step in Capture("Finish")) yield return step;
            if (transition != null)
            {
                SingleLine(transition.transform.Find("GameBoard/txt_vs").GetComponent<Text>());
                var names = transition.GetComponentsInChildren<Text>().Where(t => t.name == "name" && t.transform.parent.name == "Head").ToArray();
                require(names.Length == 10 && names.All(t => t.cachedTextGenerator.characterCountVisible >= t.text.Length),
                    "Show all ten starter names under their portraits while simulating.");
            }
            limit = Time.realtimeSinceStartup + 120;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Score")) yield return step;
            var games = league.GetMobaGames(fixture);
            require(!home.IsMobaMatchRunning && games.Count == previous + 1 && games[^1].Statistics != null &&
                games[^1].CanReplay, "A native game must save its statistics and replay.");
            if (rotate)
                require(games[0].Statistics.Player[0].MemberId == formerStarter &&
                    games[1].Statistics.Player[0].MemberId == newStarter,
                    "Game reports must keep both starting lineups after the substitution.");
            var score = league.GetMobaSeriesScore(fixture);
            require(score.Blue + score.Red == games.Count && (league.GetMobaResult(fixture) != null) ==
                (Math.Max(score.Blue, score.Red) > bestOf / 2), "End a series only at the winning threshold.");
            if (button("Btn_GameResult") != null) press("Btn_GameResult");
            foreach (var step in Capture("Report")) yield return step;
            if (charts)
                foreach (var step in InspectFinalCharts(games, press, button, Capture, require)) yield return step;
            foreach (var step in InspectMobaReport(games, press, button, Capture, require, SingleLine))
                yield return step;
            press("Show Game MVP");
            foreach (var step in Capture("Mvp")) yield return step;
            bool usePlayer = phase is "MobaCup" or "MobaChartsNext" or "MobaWorldDecider";
            if (usePlayer)
            {
                foreach (var step in InspectReportPlayers(games, press, button, Capture, require, SingleLine)) yield return step;
            }
            else
            {
                press("Show Game MVP");
                yield return null;
                press("Watch MOBA Replay");
            }
            limit = Time.realtimeSinceStartup + 25;
            while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Replay")) yield return step;
            if (phase == "MobaBattle")
                foreach (var step in InspectRetreatReplay(games[^1], press, button, Capture, require)) yield return step;
            if (usePlayer)
            {
                var selected = home.GetComponentsInChildren<Transform>().Single(t =>
                    t.name == "selected" && t.parent.name.StartsWith("PlayerInfo", StringComparison.Ordinal));
                require(selected.parent.name == "PlayerInfoRed (1)", "Replay must focus on the actual opposing starter.");
            }
            press("Btn_Finish");
            yield return null;
            if (usePlayer)
            {
                foreach (var step in Capture("ReplayReturn")) yield return step;
                require(button("Watch Player Replay") != null, "Return to the same player report.");
                press("Close Player Report");
                yield return null;
            }
            if (league.GetMobaResult(fixture) == null)
            {
                press("Close MOBA Result");
                foreach (var step in Capture("NextGame")) yield return step;
                require(button("Btn_StartMatch") != null && league.GetNextMobaGameNumber(fixture) == games.Count + 1,
                    "Continue to the correct next game.");
            }
            if (phase == "MobaCup") SaveChartSample("MobaChartsNext");
            if (phase is "MobaCup" or "MobaWorld")
                foreach (var step in InspectPregameCupReport(fixture, press, button, Capture, require)) yield return step;
            require(league.GetMobaSeriesScore(fixture) == score, "Reviewing a game must never score twice.");
            Debug.Log($"Standalone MOBA series verified: {phase}, BO{bestOf}, {score.Blue}-{score.Red}.");
        }
    }
}
#endif
