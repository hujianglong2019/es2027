#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectYouthCup(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsYouth";
            int id = fps ? 1501 : 501;
            var game = fps ? Game.FPS : Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Youth Cup", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(Email.Welcome, false);
            source.Settings.SetEmailEnabled(Email.CupRegister, false);
            source.ConfirmTeam();
            source.ManagerTutorial.SetEnabled(false);
            var cup = source.GetOpeningCup(id);
            DateTime day = cup.FirstDay;
            require(day == new DateTime(2017, 2, 14) && cup.Register(new DateTime(2017, 2, 1)),
                "The original Youth Cup opens for registration before the February 14 qualifier.");
            source.AdvanceAiMatchesThrough(day);
            source.AdvanceOpeningCupThrough(day);
            source.CupSponsors.ProcessDay(day);
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonUtility.ToJson(source.CaptureCheckpoint(day)));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league?.GameType == game && home.CurrentDate == day &&
                league.GetDuePlayerFixture(day, _ => false)?.CompetitionId == id,
                "Load the registered opening qualifier.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            yield return null;
            require(button("Btn_StartMatch") != null, "Open the Youth Cup pregame from the manager home.");
            foreach (var step in WaitForScreen(snapshot(phase + "Pregame"))) yield return step;
            if (fps)
            {
                void CheckSponsors()
                {
                    Canvas.ForceUpdateCanvases();
                    var label = button("Open Match Cup Sponsors").GetComponentInChildren<Text>();
                    require(label.text == LegacyTitleGameSettings.Localize("杯赛赞助", "Cup sponsors") &&
                        label.cachedTextGenerator.vertexCount > 0 && label.cachedTextGenerator.characterCountVisible > 0 &&
                        !label.canvasRenderer.cull && label.canvasRenderer.GetInheritedAlpha() > .9f,
                        "The bottom FPS sponsor shortcut must display its own caption.");
                }
                CheckSponsors();
                foreach (var helpStep in InspectClubTip(button("Cup Sponsor Help"), "Match Cup Sponsor", "SponsorHelp",
                    LegacyTitleGameSettings.Localize("选择杯赛赞助", "Cup Sponsorship"),
                    stage => WaitForScreen(snapshot(phase + stage)), require))
                    yield return helpStep;
                var shortcut = button("Open Match Cup Sponsors");
                var start = button("Btn_StartMatch");
                var details = button("BtnDetail");
                press("BtnDetail");
                yield return null;
                press("Cup Overview Prizes");
                foreach (var step in WaitForScreen(snapshot(phase + "Prizes"))) yield return step;
                require(!start.IsInteractable() && !details.IsInteractable() &&
                    details.GetComponentInChildren<Text>().canvasRenderer.GetInheritedAlpha() == 0,
                    "Hide FPS preparation under prize details without unloading its cup tab.");
                press("Back From Cup Schedule");
                yield return null;
                CheckSponsors();
                require(start.IsInteractable() && details.IsInteractable(), "Dismiss prizes back to FPS pregame.");
                press("Open Match Cup Sponsors");
                yield return null;
                press("Open Business Publicity");
                foreach (var step in WaitForScreen(snapshot(phase + "Publicity"))) yield return step;
                require(!start.IsInteractable() && !shortcut.IsInteractable() &&
                    shortcut.GetComponentInChildren<Text>().canvasRenderer.GetInheritedAlpha() == 0,
                    "Hide FPS preparation and prevent an accidental start under the publicity page.");
                press("Return to Business Sponsors");
                yield return null;
                press("Sign Cup Sponsor 0 0");
                yield return null;
                require(button("Back To Cup Sponsors") != null, "The shortcut must show the active cup offers.");
                foreach (var step in WaitForScreen(snapshot(phase + "Compare"))) yield return step;
                press("Back To Cup Sponsors");
                yield return null;
                press("Close Business");
                yield return null;
                CheckSponsors();
                require(button("Btn_StartMatch")?.IsInteractable() == true &&
                    league.GetDuePlayerFixture(day, _ => false)?.CompetitionId == id,
                    "Closing offers returns to the same fixture before the intro.");
                foreach (var step in WaitForScreen(snapshot(phase + "Returned"))) yield return step;
            }
            for (int step = 0; step < 3; step++)
            {
                require(transform.Find("Youth Cup Intro") == null, "Do not start the movie when inspecting a tab.");
                press("Btn_StartMatch");
                yield return null;
            }
            var film = transform.Find("Youth Cup Intro/Youth Cup Film");
            require(film != null && !home.CanLeaveCareer && !home.TogglePauseFromKeyboard(),
                "The intro must precede the draft and block navigation.");
            var movie = film.GetComponent<VideoPlayer>();
            var raw = film.GetComponent<RawImage>();
            double started = Time.realtimeSinceStartupAsDouble;
            while (movie != null && (movie.frame < 12 || raw.texture == null)) yield return null;
            require(movie != null && movie.audioOutputMode == VideoAudioOutputMode.None && movie.audioTrackCount == 0 &&
                raw.texture.width == 1920 && raw.texture.height == 1080, "Decode the shared silent 1080p film.");
            foreach (var step in WaitForScreen(snapshot(phase + "Opening"))) yield return step;
            while (movie != null && movie.frame < 46) yield return null;
            require(movie != null && movie.frame >= 46, "Reach the logo using the original movie frames.");
            foreach (var step in WaitForScreen(snapshot(phase + "Logo"))) yield return step;
            while (film != null && film.gameObject.activeInHierarchy) yield return null;
            yield return null;
            double elapsed = Time.realtimeSinceStartupAsDouble - started;
            require(elapsed >= 2.3 && elapsed < 8 && (fps ? transform.Find("FPS Map Draft") != null :
                home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>() != null),
                $"The movie must hand off to the original draft once, after playback ({elapsed:F2}s).");
            foreach (var step in WaitForScreen(snapshot(phase + "Draft"))) yield return step;
            string banned = null;
            int turns = 0;
            Transform Cards() => transform.Find("FPS Map Draft/MapSelect/Content");
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            if (fps)
            {
                Button Ready() => Cards().Cast<Transform>().Select(card => card.Find("btnBan").GetComponent<Button>())
                    .FirstOrDefault(b => b.isActiveAndEnabled && b.IsInteractable());
                while (Ready() == null) yield return null;
                banned = Ready().transform.parent.name;
                ClickStandalone(Ready());
                yield return null;
                press("Pause FPS Veto");
                yield return null;
                turns = league.PendingFpsVeto(fixture).Turn;
                require(turns > 0, "The veto stores the opening ban.");
            }
            else
            {
                var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
                if (!board.IsComplete)
                    press("BtnPass");
                yield return null;
                require(board.IsComplete, "Finish the Youth Cup draft before returning to the club.");
                press("Return To Club");
                yield return null;
                require(home.DraftAtHome, "The completed draft must be parked.");
            }
            foreach (var step in WaitForScreen(snapshot(phase + "Paused"))) yield return step;
            press("Open Club Pause Menu");
            yield return null;
            press("Return to Career Menu");
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && home.CurrentDate == day && league.GameType == game, "Reload the same qualifier.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            yield return null;
            if (fps)
            {
                fixture = league.GetDuePlayerFixture(day, _ => false);
                require(league.PendingFpsVeto(fixture)?.Turn == turns, "Keep the actual veto turn after reload.");
                press("Btn_StartMatch");
                yield return null;
                require(Cards() != null && Cards().Find(banned + "/Ban").gameObject.activeInHierarchy,
                    "The opening ban must be visible immediately on the resumed map draft.");
            }
            else
                require(home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>()?.IsComplete == true,
                    "The finished draft must reopen directly.");
            require(transform.Find("Youth Cup Intro") == null, "Never repeat the intro while resuming the draft.");
            foreach (var step in WaitForScreen(snapshot(phase + "Restored"))) yield return step;
            Debug.Log($"Youth Cup intro verified {id} elapsed={elapsed:F2}s, draft restored.");
        }
    }
}
#endif
