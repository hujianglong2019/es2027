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
    internal sealed partial class LegacyOpeningTraining
    {
        internal void PrepareChampionCandidate(LegacyOpeningLeague.LeagueMember player)
        {
            var draft = player.Draft;
            var ratings = Enumerable.Repeat(draft.Potential / (float)draft.Abilities.Count + .01f,
                draft.Abilities.Count).ToArray();
            league.ReplaceOwnedMember(player, player.WithDraft(draft.WithTraining(ratings, draft.Endurance)));
            potentials[player.Id] = new PotentialEntry { stage = PotentialStage.Closed };
        }
    }

    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectChampionAward(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsChampion";
            var game = fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(Email.Welcome, false);
            // The secretary's cash receipt is a separate setting. 408 must still be delivered.
            source.Settings.SetEmailEnabled(Email.CupSecretaryEnd, false);
            source.Settings.SetEmailEnabled(Email.PlayerExtraPotential, true);
            source.ConfirmTeam();
            source.ManagerTutorial.SetEnabled(false);
            var day = source.OpeningDate;
            int area = fps ? 1003 : 3, city = fps ? 1001 : 1, world = fps ? 1037 : 37;
            var team = source.PlayerTeam.Members.Take(5).ToArray();
            int pick = Array.FindLastIndex(team, p => p.Draft.GetPotentialRating(source.RatingMagnification) <= 92.1f);
            require(pick >= 0, "At least one regional prize candidate meets the cap.");
            var player = team[pick];
            int original = player.Draft.Potential;
            int expected = original + 2 * player.Draft.Abilities.Count;
            source.Training.PrepareChampionCandidate(player);
            foreach (int cup in new[] { city, area, world, area })
                source.QueueCupRewards(cup, 1, day);
            source.QueueCupRewards(fps ? 1002 : 2, 2, day);
            var prizes = source.ChampionAwards.Visible(day).ToArray();
            require(prizes.Length == 3 && source.MandatoryClubMailPending && !source.HasPendingCupRewards &&
                prizes.All(letter => letter.Data.lineup.Length == 5) && prizes.Single(letter => letter.Data.cupId == area)
                    .Data.lineup[pick].gain == expected - original, "Queue each championship once, excluding a runner-up.");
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
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the three player awards.");
            long funds = league.Balance;
            int points = league.CupPoints;
            LegacyOpeningCupChampion.Letter Letter(LegacyOpeningLeague state, int cup) =>
                state.ChampionAwards.Visible(day).Single(item => item.Data.cupId == cup);
            int Limit(LegacyOpeningLeague state) =>
                state.AllPlayerMembers.Single(member => member.Id == player.Id).Draft.Potential;
            LegacyOpeningLeague Saved() => recoverySave.Load().Restore().League;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + page))) yield return step;
            }
            IEnumerable Open(int cup)
            {
                if (button("Close Mailbox") == null)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                    ClickStandalone(nav.GetComponentInChildren<Button>());
                    yield return null;
                }
                var mail = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                    item.name == "Champion Player Mail " + cup && item.Row != null && item.Row.gameObject.activeInHierarchy);
                ScrollTo(mail.Row);
                yield return null;
                ClickStandalone(mail.Row.GetComponent<Button>());
                yield return null;
            }
            bool Mark(int i) => button("Champion Choice " + i).transform.Find("Select").gameObject.activeSelf;
            foreach (var step in Open(area)) yield return step;
            foreach (var step in Capture("Award")) yield return step;
            require(Mark(0) && Enumerable.Range(1, 4).All(i => !Mark(i)) && Limit(league) == original,
                "Preselection must not grant the reward.");
            var gainLabel = button("Champion Choice " + pick).transform.Find("TextMeshPro Text").GetComponent<Text>();
            float starGain = (player.Draft.WithPotential(expected).GetPotentialRating(source.RatingMagnification) -
                player.Draft.GetPotentialRating(source.RatingMagnification)) / 20f;
            require(gainLabel.text.Contains($"+{starGain:0.###}") && gainLabel.cachedTextGenerator.characterCountVisible >=
                gainLabel.text.Length, "Display the true potential delta using the roster's rating scale.");
            press("Champion Choice " + pick);
            yield return null;
            require(Mark(pick) && Enumerable.Range(0, 5).Count(Mark) == 1 && Limit(league) == original,
                "Select one starter without settling.");
            foreach (var step in Capture("Select")) yield return step;
            press("Champion Portrait " + pick);
            yield return null;
            require(button("Close Letter Sidebar") != null && Letter(league, area).Pending && Mark(pick),
                "Inspecting the selected player must not change the reward.");
            foreach (var step in Capture("Profile")) yield return step;
            press("Close Letter Sidebar");
            yield return null;
            press("Close Mailbox");
            yield return null;
            require(Letter(Saved(), area).Pending && Limit(league) == original, "Closing keeps the award unclaimed.");
            foreach (var step in Open(area)) yield return step;
            press("Champion Choice " + pick);
            yield return null;
            press("Give Champion Award");
            foreach (var step in Capture("Given")) yield return step;
            var paid = Letter(league, area);
            require(Limit(league) == expected && !paid.Pending && !league.ChampionAwards.Answer(paid, 1, day) &&
                !button("Give Champion Award").IsInteractable() && !button("Decline Champion Award").IsInteractable(),
                "The displayed regional reward must match the actual potential ceiling.");
            var saved = Saved();
            require(Limit(saved) == expected && Letter(saved, area).Data.choice == pick + 1 &&
                !saved.ChampionAwards.Answer(paid, pick + 1, day), "Restore the exact ceiling and reject a stale claim.");
            foreach (var step in Open(world)) yield return step;
            press("Champion Choice 3");
            yield return null;
            press("Decline Champion Award");
            foreach (var step in Capture("Declined")) yield return step;
            require(!Letter(league, world).Pending && Letter(league, world).Data.choice == 0 &&
                !Enumerable.Range(0, 5).Any(Mark) && Limit(league) == expected, "Decline permanently without a recipient.");
            foreach (var step in Open(city)) yield return step;
            int other = Array.FindIndex(Letter(league, city).Data.lineup, c => c.id != player.Id && c.gain == 0);
            int primary = team[other].Id;
            float morale = league.TeamRelations.GetBaseMorale(primary);
            press("Champion Choice " + other);
            yield return null;
            press("Give Champion Award");
            foreach (var step in Capture("Morale")) yield return step;
            saved = Saved();
            require(saved.TeamRelations.GetBaseMorale(primary) == morale + 3 && !saved.ChampionAwards.Pending &&
                saved.Balance == funds && saved.CupPoints == points && Limit(saved) == expected &&
                !Letter(saved, world).Pending && Letter(saved, world).Data.choice == 0,
                "Grant morale only once, preserving the declined award, cash and points.");
            foreach (var step in Open(area)) yield return step;
            foreach (var step in Capture("Read")) yield return step;
            require(Mark(pick) && !button("Champion Choice 0").IsInteractable() &&
                !button("Give Champion Award").IsInteractable(), "Keep the chosen player read-only.");
            press("Champion Portrait " + pick);
            yield return null;
            require(button("Close Letter Sidebar") != null, "A read-only letter must still open the player.");
            press("Close Letter Sidebar");
            yield return null;
            var legacy = league.CaptureCheckpoint(day);
            var invalid = league.CaptureCheckpoint(day);
            int receipt = Array.FindIndex(invalid.championAwards, row => row.cupId == area);
            invalid.championAwards[receipt].ceiling = int.MaxValue;
            bool rejected = false;
            try { invalid.Restore(); }
            catch (InvalidDataException) { rejected = true; }
            require(rejected, "An invalid ceiling must not replace this player's earned potential.");
            legacy.championAwards = null;
            var prior = legacy.Restore().League;
            prior.QueueCupRewards(area, 1, day);
            require(!prior.ChampionAwards.Visible(day).Any(), "Never backfill a pre-408 save.");
            Debug.Log($"Cup awards settled once: potential +{expected - original}, morale +3, one declined.");
        }
    }
}
#endif
