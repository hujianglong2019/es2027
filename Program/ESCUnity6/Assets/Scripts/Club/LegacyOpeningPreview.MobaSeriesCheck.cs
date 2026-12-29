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
            int bestOf = phase.StartsWith("MobaWorld", StringComparison.Ordinal) ? 5 : 3;
            int previous = phase.EndsWith("Next", StringComparison.Ordinal) ? 1 : 0;
            require(fixture != null && fixture.BestOf == bestOf && league.GetMobaGames(fixture).Count == previous &&
                league.GetMobaResult(fixture) == null, "Resume the correct incomplete series.");
            IEnumerable Capture(string scene)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + scene))) yield return step;
            }
            if (button("Btn_StartMatch") == null)
                ClickStandalone(home.CheckContinueButton);
            yield return null;
            float limit = Time.realtimeSinceStartup + 15;
            while (button("Btn_StartMatch") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Pregame")) yield return step;
            require(button("Btn_StartMatch")?.IsInteractable() == true, "Open the live pregame via Continue.");
            press("Btn_StartMatch");
            foreach (var step in Capture("Tactics")) yield return step;
            press("Btn_StartMatch");
            foreach (var step in Capture("Settings")) yield return step;
            press("Btn_StartMatch");
            foreach (var step in Capture("Draft")) yield return step;
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            require(board != null && board.Fixture == fixture, "Expected the same competition and opponent.");
            if (!board.IsComplete && previous > 0 && button("BtnHand")?.IsInteractable() == true)
            {
                press("BtnHand");
                yield return null;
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
            press("BtnPass");
            limit = Time.realtimeSinceStartup + 40;
            while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Live")) yield return step;
            require(home.IsMobaMatchRunning, "Use the production spectator.");
            press("Btn_PlaySpeed");
            yield return null;
            press("Btn_Play");
            foreach (var step in Capture("Pause")) yield return step;
            require(home.IsMobaMatchRunning && league.GetMobaGames(fixture).Count == previous, "Pause cannot settle a partial game.");
            press("Btn_Play");
            yield return null;
            press("Btn_Finish");
            foreach (var step in Capture("Finish")) yield return step;
            limit = Time.realtimeSinceStartup + 120;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Score")) yield return step;
            var games = league.GetMobaGames(fixture);
            require(!home.IsMobaMatchRunning && games.Count == previous + 1 && games[^1].Statistics != null &&
                games[^1].CanReplay, "A native game must save its statistics and replay.");
            var score = league.GetMobaSeriesScore(fixture);
            require(score.Blue + score.Red == games.Count && (league.GetMobaResult(fixture) != null) ==
                (Math.Max(score.Blue, score.Red) > bestOf / 2), "End a series only at the winning threshold.");
            if (button("Btn_GameResult") != null) press("Btn_GameResult");
            foreach (var step in Capture("Report")) yield return step;
            if (previous > 0)
            {
                press("Previous Game");
                foreach (var step in Capture("Earlier")) yield return step;
                press("Next Game");
                yield return null;
            }
            press("Show Game MVP");
            foreach (var step in Capture("Mvp")) yield return step;
            press("Show Game MVP");
            yield return null;
            press("Watch MOBA Replay");
            limit = Time.realtimeSinceStartup + 25;
            while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Replay")) yield return step;
            press("Btn_Finish");
            yield return null;
            if (league.GetMobaResult(fixture) == null)
            {
                press("Close MOBA Result");
                foreach (var step in Capture("NextGame")) yield return step;
                require(button("Btn_StartMatch") != null && league.GetNextMobaGameNumber(fixture) == games.Count + 1,
                    "Continue to the correct next game.");
            }
            require(league.GetMobaSeriesScore(fixture) == score, "Reviewing a game must never score twice.");
            Debug.Log($"Standalone MOBA series verified: {phase}, BO{bestOf}, {score.Blue}-{score.Red}.");
        }
    }
}
#endif
