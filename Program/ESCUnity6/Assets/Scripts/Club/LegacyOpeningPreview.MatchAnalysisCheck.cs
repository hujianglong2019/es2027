#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectAnalysisMail(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsAnalysis";
            var game = fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(Email.Welcome, false);
            source.Settings.SetEmailEnabled(Email.MatchPreAnalyze, true);
            source.Settings.SetEmailAutoConfirmed(Email.MatchPreAnalyze, false);
            source.ConfirmTeam();
            source.ManagerTutorial.SetEnabled(false);
            var day = new DateTime(2017, 2, 2);
            source.MatchMail.AdvanceThrough(day);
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
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the pre-match day.");
            LegacyOpeningMatchMail.Notice Letter(LegacyOpeningLeague state) =>
                state.MatchMail.Visible(day).Single(n => n.type == Email.MatchPreAnalyze);
            var notice = Letter(league);
            var match = league.MatchMail.FindFixture(notice);
            var team = league.GetAiAgedTeam(league.GetMatchTeam(match.Team2Id), day);
            long funds = league.Balance;
            require(notice.Pending && team.Members.Count >= 5, "A league game has five predicted starters.");
            if (button("Close Mailbox") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            foreach (var step in WaitForScreen(snapshot(phase + "Inbox"))) yield return step;
            // Date headers reparent visible row buttons away from their original group objects.
            var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).SingleOrDefault(item =>
                item.name == "Match Analysis Mail Row" && item.Row != null && item.Row.gameObject.activeInHierarchy);
            require(group != null, "The restored analysis must appear in the competition mailbox.");
            ScrollTo(group.Row);
            yield return null;
            ClickStandalone(group.Row.GetComponent<Button>());
            yield return null;
            var letter = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_PreGameAnelyze");
            var scroll = letter.GetComponentInParent<ScrollRect>();
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + page))) yield return step;
            }
            foreach (var step in Capture("Letter")) yield return step;
            var opponent = letter.Find("NextTeam/clubicon/name").GetComponent<Text>();
            var mailbox = letter.GetComponentInParent<LegacyOpeningMailbox>();
            int unread = league.UnreadMailCount;
            require(opponent.cachedTextGenerator.characterCountVisible >= opponent.text.Length,
                "The separate club link beside the pre-match title must be readable.");
            foreach (var step in InspectClubLink(opponent, match.Team2Id, press, button, Capture, require,
                "AnalysisOpponent", mailbox)) yield return step;
            foreach (var step in Capture("AnalysisReturn")) yield return step;
            require(league.Balance == funds && notice.Pending && league.UnreadMailCount == unread &&
                opponent.GetComponent<Button>().IsInteractable(), "Return to the unconfirmed analysis.");
            var key = league.MatchMailKeyPlayer(match, day);
            var keyCard = letter.Find("KeyPlayer/bg/person");
            var name = keyCard.Find("Head/name").GetComponent<Text>();
            require(name.text == key.Draft.PlayerIdentity.Nickname &&
                keyCard.Find("nation/img_nation").GetComponent<Image>().sprite != null, "Show the key player identity.");
            foreach (var text in new[] { name, keyCard.Find("nation/img_nation/nationName").GetComponent<Text>(),
                keyCard.Find("Position/Position/Position1/Text").GetComponent<Text>(), keyCard.Find("start/Text").GetComponent<Text>() })
                require(text.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(text.text) &&
                    text.cachedTextGenerator.characterCountVisible >= text.text.Length, "Visible analysis text: " + text.text);
            Vector2 initialOffset = scroll.content.anchoredPosition;
            int assign = -1;
            bool checkedRelationship = false;
            for (int i = 0; i < 5; ++i)
            {
                var member = team.Members[i];
                var report = league.Scouting.GetSpectatorReport(member.Id, day);
                press("Inspect Predicted Starter " + i);
                yield return null;
                require(letter.gameObject.activeInHierarchy && button("Close Pre-match Player") != null &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name").text ==
                        member.Draft.PlayerIdentity.Nickname, "Inspect the corresponding opponent " + i);
                var view = button("Open Listed Player Relationships");
                var scout = button("Scout Listed Profile");
                require(view.IsInteractable() == report.CanViewRelations && scout.IsInteractable() == !report.FullKnowledge,
                    "Rival actions must respect the scouting report.");
                if (!report.FullKnowledge) assign = i;
                if (i == 0 || i == 4)
                    foreach (var step in Capture(i == 0 ? "First" : "Last")) yield return step;
                if (report.CanViewRelations && !checkedRelationship)
                {
                    ClickStandalone(view);
                    yield return null;
                    require(button("Close Candidate Relationships") != null, "Open the actual relationship preview.");
                    foreach (var step in Capture("Relations")) yield return step;
                    press("Close Candidate Relationships");
                    yield return null;
                    checkedRelationship = true;
                }
            }
            press("Edit Pre-match Player");
            yield return null;
            foreach (var step in Capture("Identity")) yield return step;
            press("Cancel Player Identity");
            yield return null;
            require(assign >= 0, "Find a player with incomplete scouting.");
            int id = team.Members[assign].Id;
            press("Inspect Predicted Starter " + assign);
            yield return null;
            press("Scout Listed Profile");
            yield return null;
            foreach (var step in Capture("Analyst")) yield return step;
            press("Confirm Scout Search");
            yield return null;
            int? analyst = league.Scouting.ActiveInvestigator(id, day);
            require(analyst.HasValue && notice.Pending && league.Balance == funds &&
                button("Close Pre-match Player") != null, "Return to the player with one active investigation.");
            foreach (var step in Capture("Assigned")) yield return step;
            var saved = recoverySave.Load().Restore().League;
            require(Letter(saved).Pending && saved.Scouting.ActiveInvestigator(id, day) == analyst &&
                saved.Scouting.ActiveCount(day) == 1, "Preserve the pending letter and the assigned analyst.");
            press("Scout Listed Profile");
            yield return null;
            foreach (var step in Capture("Progress")) yield return step;
            press("Close Scout Search");
            yield return null;
            press("Close Pre-match Player");
            yield return null;
            foreach (var step in Capture("Back")) yield return step;
            require(letter.gameObject.activeInHierarchy && button("Close Pre-match Player") == null,
                "Keep the same letter on closing the profile.");
            require(league.Scouting.ActiveCount(day) == 1 && notice.Pending, "Keep the same task and pending response.");
            // A short first-game letter fits the entire viewport. Its normalized scroll value is undefined.
            require(Vector2.Distance(initialOffset, scroll.content.anchoredPosition) < 1f,
                $"Keep the same content position {initialOffset} on close, got {scroll.content.anchoredPosition}.");
            press("Confirm Match Analysis Mail");
            yield return null;
            saved = recoverySave.Load().Restore().League;
            require(!Letter(saved).Pending && saved.Scouting.ActiveCount(day) == 1 &&
                saved.Scouting.ActiveInvestigator(id, day) == analyst && saved.Balance == funds,
                "Acknowledgement must not duplicate or cancel the investigation.");
            Debug.Log($"Pre-match scouting passed: 5 starters, relationships {checkedRelationship}, 1 task retained.");
        }
    }
}
#endif
