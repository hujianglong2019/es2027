#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Group = ESportsClub.Club.LegacyOpeningCommunication;
using Kind = ESportsClub.Club.LegacyOpeningCommunication.OfferKind;
using Resource = ESportsClub.Club.LegacyOpeningCommunication.ResourceKind;
using Status = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectCommunication(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool trade = phase is "ClubTrade" or "ClubDecline" or "TradeMail", reuse = phase == "CampRepeat";
            bool letter = phase is "TradeMail" or "TrainMail" or "CampEndMail";
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            if (letter)
            {
                foreach (var type in new[] { LegacyOpeningSettings.EmailType.Communication_Trade,
                    LegacyOpeningSettings.EmailType.Communication_Train, LegacyOpeningSettings.EmailType.QuickTrainingEnd })
                {
                    bool selected = type == (trade ? LegacyOpeningSettings.EmailType.Communication_Trade :
                        phase == "TrainMail" ? LegacyOpeningSettings.EmailType.Communication_Train :
                        LegacyOpeningSettings.EmailType.QuickTrainingEnd);
                    source.Settings.SetEmailEnabled(type, selected);
                    source.Settings.SetEmailAutoConfirmed(type, false);
                }
            }
            source.ConfirmTeam();

            // Use actual scheduled requests. Only the date and an earlier camp for the repeat test are staged.
            var day = source.OpeningDate;
            Group.Offer invite = null;
            for (int i = 0; i < 35; i++)
            {
                day = day.AddDays(1);
                var arrivals = source.Communication.AdvanceThrough(day);
                if (trade)
                    invite = arrivals.FirstOrDefault(o => o.Kind == Kind.Trade &&
                        o.Requested.Any(entry => entry.Kind == Resource.Money) &&
                        o.Offered.Any(entry => entry.Kind == Resource.Experience) &&
                        source.Communication.TradeBlocker(o.Id, day).Length == 0);
                else
                    invite = arrivals.FirstOrDefault(o => o.Kind == Kind.Training);
                if (invite == null) continue;
                if (reuse && source.Communication.PreviousTrainingPlan().Count == 0)
                {
                    var first = source.PlayerTeam.Members.First(m => m.Draft.Endurance >= 14);
                    require(source.Communication.TryAcceptTraining(invite.Id, day, 3,
                        new[] { new Group.TrainingSelection(first.Id, new[] { -1, -2 }) }, out string error), error);
                    invite = null;
                    continue;
                }
                if (!reuse || source.Communication.Offers.Any(o => o.Status == Status.Completed)) break;
            }
            require(invite != null && invite.Status == Status.Waiting, "No pending original club invitation.");
            if (phase == "CampEndMail")
            {
                var attendees = source.PlayerTeam.Members.Where(m => source.Communication.TrainingMemberBlocker(m.Id, 3).Length == 0)
                    .Select(m => new Group.TrainingSelection(m.Id, new[] { -1, -2 })).ToArray();
                require(source.Communication.TryAcceptTraining(invite.Id, day, 3, attendees, out string error), error);
                day = invite.CompletesOn;
                source.Communication.AdvanceThrough(day);
                require(invite.Status == Status.Completed && invite.Rewards.Count > 0, "Complete an actual joint camp.");
            }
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
            require(home != null && league != null && home.CurrentDate == day, "Load the club invitation fixture.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;

            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }

            void Toggle(string id) => ClickStandalone(home.GetComponentsInChildren<Toggle>().Single(t => t.name == id));
            var offer = league.Communication.Offers.Single(o => o.Id == invite.Id);
            if (letter)
            {
                foreach (var step in InspectClubLetter(offer, press, button, Capture, require)) yield return step;
                yield break;
            }
            var players = league.PlayerTeam.Members;
            long cash = league.Balance;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "communication").GetComponentInChildren<Button>());
            foreach (var step in Capture("Invites")) yield return step;
            if (!trade)
            {
                press("Communication Training");
                foreach (var step in Capture("Training")) yield return step;
            }
            press("Communication Offer 0");
            foreach (var step in Capture("Terms")) yield return step;
            require(offer.IsRead && offer.Status == Status.Waiting && button("Accept Communication Offer") != null,
                "Opening a pending request must mark just that request as read.");
            if (trade)
            {
                int index = Array.FindIndex(offer.Offered.ToArray(), r => r.Kind == Resource.Experience);
                int slot = Array.FindIndex(players.ToArray(), m => m.Id != offer.Offered[index].MemberId &&
                    m.Experience < m.Draft.Growth.ExperienceMax);
                int member = players[slot].Id;
                float xp = players[slot].Experience;
                press("Change Trade Recipient " + index);
                foreach (var step in Capture("Choose")) yield return step;
                press("Trade Recipient " + slot);
                foreach (var step in Capture("Selected")) yield return step;
                require(offer.Offered[index].MemberId == member && league.Balance == cash, "Select a new recipient before paying.");
                bool decline = phase == "ClubDecline";
                press(decline ? "Decline Communication Offer" : "Accept Communication Offer");
                foreach (var step in Capture("Settled")) yield return step;
                require(button("Accept Communication Offer") == null && button("Acknowledge Trade Result") != null,
                    "Show the trade result once, without another payment button.");
                press("Acknowledge Trade Result");
                yield return null;
                var restored = recoverySave.Load().Restore().League;
                var saved = restored.Communication.Offers.Single(o => o.Id == invite.Id);
                require(saved.Offered[index].MemberId == member && restored.Balance == league.Balance &&
                    (decline ? saved.Status == Status.Declined && league.Balance == cash &&
                        restored.PlayerTeam.Members[slot].Experience == xp
                    : saved.Status == Status.Accepted && league.Balance < cash &&
                        restored.PlayerTeam.Members[slot].Experience > xp),
                    "Only signed trades grant experience and debit funds.");
                Debug.Log($"Standalone club trade paid: {cash - league.Balance}, XP {xp} to {restored.PlayerTeam.Members[slot].Experience}.");
            }
            else
            {
                require(!button("Accept Communication Offer").IsInteractable() &&
                    button("Reuse Communication Plan").IsInteractable() == reuse, "Verify availability before picking participants.");
                var plan = league.Communication.PreviousTrainingPlan();
                var player = reuse ? players.Single(m => m.Id == plan.Single().MemberId) : players.First(m => m.Draft.Endurance >= 11);
                int slot = Array.FindIndex(players.ToArray(), m => m.Id == player.Id);
                int stamina = player.Draft.Endurance;
                if (reuse)
                {
                    press("Reuse Communication Plan");
                    foreach (var step in Capture("Reused")) yield return step;
                    press($"Communication Member Heroes {slot} Slot 1");
                    yield return null;
                    press("Cancel Communication Heroes");
                }
                else
                {
                    Toggle("Communication Duration 2");
                    foreach (var step in Capture("SevenDays")) yield return step;
                    Toggle("Communication Duration 1");
                    yield return null;
                    press("Communication Member " + slot);
                    foreach (var step in Capture("Member")) yield return step;
                    press("Communication Member Heroes " + slot);
                    foreach (var step in Capture("Targets")) yield return step;
                    Toggle("Communication Role 1");
                    foreach (var step in Capture("Filtered")) yield return step;
                    Toggle("Communication Role 0");
                    yield return null;
                    press("Communication Hero 0");
                    yield return null;
                    press("Communication Hero 1");
                    yield return null;
                    press("Communication Hero 6");
                    foreach (var step in Capture("Three")) yield return step;
                    press("Close Communication Heroes");
                }
                foreach (var step in Capture("Ready")) yield return step;
                require(league.PlayerTeam.Members[slot].Draft.Endurance == stamina, "Changing targets must not charge stamina.");
                press("Accept Communication Offer");
                foreach (var step in Capture("Scheduled")) yield return step;
                var restored = recoverySave.Load().Restore().League;
                var saved = restored.Communication.Offers.Single(o => o.Id == offer.Id);
                require(saved.Status == Status.Active && saved.TrainingDays == (reuse ? 3 : 5) &&
                    saved.Selections.Single().MemberId == player.Id &&
                    saved.Selections.Single().HeroIds.SequenceEqual(reuse ? new[] { -1, -2 } : new[] { -1, -2, league.DevelopmentRules.Champions[0].Id }) &&
                    restored.PlayerTeam.Members[slot].Draft.Endurance == stamina - (reuse ? 7 : 11) &&
                    restored.Balance == cash, "Camp duration, participants, ordered targets and cost must survive reload.");
                Debug.Log($"Standalone joint training: {phase}, {saved.TrainingDays} days, {stamina} to {restored.PlayerTeam.Members[slot].Draft.Endurance}.");
            }
            foreach (var step in Capture("History")) yield return step;
            if (!trade)
            {
                press("Communication Offer 0");
                foreach (var step in Capture("Progress")) yield return step;
                require(button("Accept Communication Offer") == null && button("Reuse Communication Plan") == null &&
                    button("Communication Member 0")?.IsInteractable() == false && button("Delete") == null &&
                    button("Communication Member Heroes 0").transform.Find("Icon").gameObject.activeInHierarchy,
                    "An active camp cannot be accepted or charged twice.");
                press("Back To Communication Offers");
                yield return null;
            }
            press("Close Club Communication");
            yield return null;
            require(button("Close Club Communication") == null, "Return to the club.");
        }
    }
}
#endif
