#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectCalendarAdvance(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            var game = phase == "FpsAdvance" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            league = new LegacyOpeningLeague(config, club, 17729, 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            league.ManagerTutorial.SetEnabled(false);
            var start = league.OpeningDate;
            var fixture = league.GetNextPlayerFixture(start, _ => false);
            int offset = (fixture.Date.Date - start).Days;
            require(offset == 3, "The first match must appear on the opening strip. Days " + offset);
            home = Instantiate(homePrefab, transform, false);
            home.Show(league, start);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            int days = 0, checkpoints = 0;
            require(LegacyTitleSettingsView.PlayedDays == 0, "Opening the club must not play a day change.");
            home.CalendarDayAdvanced += (from, to) =>
            {
                require(from == start.AddDays(days) && to == from.AddDays(1), "Skipped or repeated calendar day.");
                days++;
                require(LegacyTitleSettingsView.PlayedDays == days, "Play nextday_move once per completed day.");
            };
            Transform Panel() => home.transform.parent.Find("UINextDay");
            // Opening the inbox and reading a letter may also save. Count the day commits separately.
            home.CheckpointChanged += day =>
            {
                require(day == home.CurrentDate, "Checkpoint date disagrees with the current management date.");
                if (Panel() is { } strip && strip.gameObject.activeInHierarchy)
                {
                    checkpoints++;
                    require(day == start.AddDays(checkpoints), "Missing or duplicate calendar checkpoint.");
                }
            };
            ClickStandalone(home.CheckContinueButton);
            var panel = Panel();
            require(panel != null && !home.CheckContinueButton.interactable &&
                panel.Find("Bg").GetComponent<Image>().raycastTarget, "Continue must block management behind the strip.");
            var content = panel.Find("Continue/Scroll View/Viewport/Content");
            var progress = content.Find("Day 3/Title/Process");
            while (days == 0 && progress.localScale.x < .52f) yield return null;
            Canvas.ForceUpdateCanvases();
            var pause = panel.Find("Continue/Pause").GetComponent<Button>();
            bool english = LegacyTitleGameSettings.English;
            require(days == 0 && pause.GetComponentInChildren<Text>().text == (english ? "Pause" : "暂停") &&
                content.Find("Day 3/Title/WeekDay").GetComponent<Text>().text == (english ? "Today" : "今天") &&
                content.Find("Day 3/Title/Day").GetComponent<Text>().text == start.AddDays(1).Day.ToString() &&
                content.Find("Day 3/Title/Wait").gameObject.activeInHierarchy, "Missing active processing date or pause.");
            var card = content.Find($"Day {offset + 2}/Items/Match");
            require(card.gameObject.activeInHierarchy &&
                (!fixture.IsFriendly || !card.Find("leagueIcon").GetComponent<Image>().enabled) &&
                card.Find("clubicon1/name").GetComponent<Text>().text == league.GetMatchTeam(fixture.Team1Id).Name &&
                card.Find("clubicon2/name").GetComponent<Text>().text == league.GetMatchTeam(fixture.Team2Id).Name &&
                card.Find("leagueIcon/name").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0,
                "The next fixture should show its competition and both teams.");
            var file = snapshot(phase + "DayStrip");
            yield return new WaitForEndOfFrame();
            float fraction = progress.localScale.x;
            IEnumerable CaptureTeam(string screen)
            {
                yield return new WaitForSecondsRealtime(.38f);
                require(home.BlurFacility && days == 0 && checkpoints == 0 && home.CurrentDate == start &&
                    !pause.gameObject.activeInHierarchy && Mathf.Approximately(progress.localScale.x, fraction),
                    "A roster must suspend the date strip without committing the day under the player.");
                foreach (var step in WaitForScreen(snapshot(phase + screen))) yield return step;
            }
            bool own = Screen.width == 1920;
            var link = card.Find(own ? "clubicon1/name" : "clubicon2/name").GetComponent<Text>();
            foreach (var step in InspectClubLink(link, own ? fixture.Team1Id : fixture.Team2Id, press, button,
                CaptureTeam, require, own ? "UpcomingHome" : "UpcomingAway")) yield return step;
            require(days == 0 && checkpoints == 0 && pause.IsInteractable(), "Return to the same pending day.");
            ClickStandalone(pause);
            foreach (var step in WaitForScreen(file)) yield return step;
            // The strip is destroyed at the end of the settlement frame, after the date checkpoint.
            float closeBy = Time.realtimeSinceStartup + 4f;
            while (Panel() != null && Time.realtimeSinceStartup < closeBy) yield return null;
            require(Panel() == null && home.CurrentDate == start.AddDays(1) && home.CheckContinueButton.interactable &&
                days == 1 && checkpoints == 1, $"Pause must finish exactly one day. Days {days}, checkpoints {checkpoints}, " +
                $"strip {Panel() != null}, date {home.CurrentDate:yyyy-MM-dd}, continue {home.CheckContinueButton.interactable}.");
            foreach (var step in WaitForScreen(snapshot(phase + "Paused"))) yield return step;
            // Both opening sponsor letters are mandatory. A pause cannot bypass either decision.
            require(league.MandatoryClubMailPending && button("Close Mailbox") != null,
                "Opening sponsor mail must take priority at the first stop.");
            for (int i = 0; i < 3 && league.MandatoryClubMailPending; i++)
            {
                press("Close Mailbox");
                yield return null;
                ClickStandalone(home.CheckContinueButton);
                yield return null;
                require(Panel() == null && days == 1 && button("Close Mailbox") != null,
                    "Continue with an unanswered letter must keep the same date.");
                if (button("Confirm League Sponsor Mail")?.IsInteractable() == true)
                    press("Confirm League Sponsor Mail");
                else
                    press("Confirm Cup Sponsor Mail");
                yield return null;
            }
            require(!league.MandatoryClubMailPending, "The two sponsor letters must be settled.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            require(Panel() != null, "Continue after a pause must open a fresh strip.");
            var next = Panel().Find("Continue");
            while (days == 1 && next.Find("Scroll View/Viewport/Content/Day 3/Title/Process").localScale.x < .5f)
                yield return null;
            ClickStandalone(next.Find("Pause").GetComponent<Button>());
            yield return new WaitForSecondsRealtime(.4f);
            require(Panel() == null && home.CurrentDate == start.AddDays(2) && days == 2 && checkpoints == 2 &&
                !league.MandatoryClubMailPending && home.CheckContinueButton.interactable,
                "A voluntary stop between letters and the match must stay on the next day.");
            foreach (var step in WaitForScreen(snapshot(phase + "VoluntaryStop"))) yield return step;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            require(Panel() != null, "A voluntary stop must be resumable.");
            float deadline = Time.realtimeSinceStartup + 15;
            while (Panel() != null && Time.realtimeSinceStartup < deadline) yield return null;
            require(Panel() == null && home.CurrentDate == fixture.Date.Date && days == offset &&
                checkpoints == days && home.HasOpenPanel, $"Expected match day after resuming. Days {days}, checkpoints {checkpoints}.");
            foreach (var step in WaitForScreen(snapshot(phase + "MatchDay"))) yield return step;
            require(LegacyTitleSettingsView.PlayedDays == offset, "Pausing and resuming must not double the day sound.");
            Debug.Log($"Standalone nextday_move confirmed: {offset} days.");
        }
    }
}
#endif
