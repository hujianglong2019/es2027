using System;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Plan = ESportsClub.Club.LegacyOpeningCoachOptions.TrainingPlan;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningTrainingValidation
    {
        [MenuItem("Tools/ESports Club/Validate Individual Training")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateIndividualTraining();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateIndividualTraining()
        {
            VerifyTrainingCourses();
            VerifyTrainingBoundary();
            VerifyTrainingExperience();
            Debug.Log("Individual training validated: plan costs, concurrent coach load, daily growth, cancellation, checkpoint, reports and native match XP.");
        }

        private static void VerifyTrainingCourses()
        {
            var league = CreateLeague();
            var control = CreateLeague();
            var loneCoach = CreateLeague();
            var training = ReadRegionalCup(league, "Training");
            var day = league.OpeningDate;
            var members = TrainingMembers(league);
            Member first = members[0];
            Member second = members[1];
            Member withdrawn = members[2];
            var plans = ((System.Collections.Generic.IEnumerable<Plan>)ReadRegionalCup(training, "Plans")).ToArray();
            Plan plan = plans[0];
            Require(plans.Take(5).Select(row => row.Id).SequenceEqual(new[] { 10101, 10201, 10301, 10401, 10501 }) &&
                plan.EnduranceCost == 4 && plan.ExperienceCost == 2 && plan.Days == 7 && first.Experience == 5f,
                "The five original affordable opening plans must come from CfgTraining and CfgCommon.");
            Require((bool)InvokeRegionalCup(training, "TryStart", first.Id, plan.Id, true, day) &&
                (bool)InvokeRegionalCup(training, "TryStart", second.Id, plan.Id, true, day) &&
                (bool)InvokeRegionalCup(training, "TryStart", withdrawn.Id, plan.Id, false, day) &&
                !(bool)InvokeRegionalCup(training, "TryStart", first.Id, plan.Id, true, day) &&
                (int)ReadRegionalCup(training, "GuidedCount") == 2,
                "Start must debit three distinct courses; the original coach may guide several players at a reduced rate.");
            var enrolled = TrainingMember(league, first.Id);
            Require(enrolled.Experience == 3f && enrolled.Draft.Endurance == first.Draft.Endurance - 4 &&
                enrolled.Draft.Abilities.SequenceEqual(first.Draft.Abilities),
                "Pay fixed experience and endurance immediately without adding ability on opening day.");
            var unguided = ReadRegionalCup(control, "Training");
            var one = ReadRegionalCup(loneCoach, "Training");
            Require((bool)InvokeRegionalCup(unguided, "TryStart", first.Id, plan.Id, false, day) &&
                (bool)InvokeRegionalCup(one, "TryStart", first.Id, plan.Id, true, day),
                "Identical generated players support an original coach-rate comparison.");
            DateTime next = day.AddDays(1);
            InvokeRegionalCup(training, "AdvanceThrough", next);
            InvokeRegionalCup(training, "AdvanceThrough", next);
            InvokeRegionalCup(unguided, "AdvanceThrough", next);
            InvokeRegionalCup(one, "AdvanceThrough", next);
            float Ability(LegacyOpeningLeague club) => TrainingMember(club, first.Id).Draft.Abilities[0];
            Require(Ability(loneCoach) > Ability(league) && Ability(league) > Ability(control) &&
                Ability(control) > first.Draft.Abilities[0] &&
                TrainingMember(league, first.Id).Draft.Endurance == enrolled.Draft.Endurance + 1,
                "The first elapsed day grows ability, coach load reduces the bonus, and endurance recovers once.");

            Require((bool)InvokeRegionalCup(training, "TryStop", withdrawn.Id, next) &&
                !(bool)InvokeRegionalCup(training, "TryStop", withdrawn.Id, next),
                "Stopping an active course works once.");
            var stopped = TrainingMember(league, withdrawn.Id);
            Require(stopped.Experience == 3f, "Stopping does not refund original course costs.");
            var resumed = ReloadTraining(league, next);
            var restored = ReadRegionalCup(resumed, "Training");
            var restoredActive = InvokeRegionalCup(restored, "GetActive", first.Id);
            Require((int)ReadRegionalCup(restored, "GuidedCount") == 2 &&
                (DateTime)ReadRegionalCup(restoredActive, "EndsOn") == day.AddDays(plan.Days) &&
                TrainingMember(resumed, first.Id).Experience == enrolled.Experience &&
                Ability(resumed) == Ability(league),
                "Training checkpoint must preserve current values, course dates and staff load without debiting twice.");

            DateTime lastGrowth = day.AddDays(plan.Days - 1);
            foreach (var state in new[] { training, restored })
                InvokeRegionalCup(state, "AdvanceThrough", lastGrowth);
            float final = Ability(league);
            DateTime completion = day.AddDays(plan.Days);
            foreach (var state in new[] { training, restored })
                InvokeRegionalCup(state, "AdvanceThrough", completion);
            Require(Ability(league) == Ability(resumed) &&
                TrainingMember(resumed, withdrawn.Id).Draft.Abilities.SequenceEqual(stopped.Draft.Abilities) &&
                (int)ReadRegionalCup(restored, "GuidedCount") == 0,
                "Reloaded training must match the uninterrupted plan and release the coach at completion.");

            var report = RegionalCupItems(InvokeRegionalCup(restored, "Visible", completion)).Single();
            var lines = RegionalCupItems(ReadRegionalCup(report, "Completions")).ToArray();
            float completionBonus = ((System.Collections.Generic.IReadOnlyList<float>)ReadRegionalCup(lines[0], "FacilityBonus"))[0];
            Require((DateTime)ReadRegionalCup(report, "Day") == completion && lines.Length == 2 &&
                Math.Abs(Ability(league) - final - completionBonus) < 0.00001f &&
                lines.Select(line => (int)ReadRegionalCup(line, "MemberId")).SequenceEqual(new[] { first.Id, second.Id }) &&
                ((System.Collections.Generic.IEnumerable<float>)ReadRegionalCup(lines[0], "Before")).SequenceEqual(first.Draft.Abilities) &&
                ((System.Collections.Generic.IEnumerable<float>)ReadRegionalCup(lines[0], "After"))
                    .SequenceEqual(TrainingMember(resumed, first.Id).Draft.Abilities) &&
                (bool)ReadRegionalCup(resumed, "MandatoryClubMailPending") &&
                (int)ReadRegionalCup(resumed, "UnreadMailCount") == 1,
                "Two completed courses share one mandatory 404 mail with the exact before/after attributes.");
            InvokeRegionalCup(restored, "MarkRead", report);
            Require((bool)ReadRegionalCup(restored, "HasPending") && (int)ReadRegionalCup(restored, "UnreadCount") == 0 &&
                (bool)InvokeRegionalCup(restored, "TryAcknowledge", report) &&
                !(bool)InvokeRegionalCup(restored, "TryAcknowledge", report),
                "Reading leaves the original report action pending; acknowledging settles it once.");
            var readBack = ReadRegionalCup(ReloadTraining(resumed, completion), "Training");
            InvokeRegionalCup(readBack, "AdvanceThrough", completion);
            var archived = RegionalCupItems(InvokeRegionalCup(readBack, "Visible", completion)).Single();
            Require((bool)ReadRegionalCup(archived, "IsAcknowledged") && !(bool)ReadRegionalCup(readBack, "HasPending"),
                "Acknowledge state and a single historical completion report must survive reload.");

            var old = CreateLeague();
            var oldTraining = ReadRegionalCup(old, "Training");
            InvokeRegionalCup(oldTraining, "Restore", null, completion);
            Require(TrainingMember(old, first.Id).Experience == 5f &&
                (bool)InvokeRegionalCup(oldTraining, "TryStart", first.Id, plan.Id, false, completion),
                "A pre-training checkpoint keeps its initial experience and can start courses on the reload date.");
        }

        private static void VerifyTrainingExperience()
        {
            var league = CreateLeague();
            DateTime day = league.FriendlyFixtures.Min(fixture => fixture.Date).Date;
            var before = TrainingMembers(league).ToDictionary(member => member.Id);
            PlayRegionalGame(league, day, native: true, win: false);
            var fixture = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(league, "GetScheduledPlayerFixture", day);
            var result = league.GetMobaResult(fixture);
            var stats = result.Statistics.Player;
            float Kda(LegacyOpeningMobaResult.PlayerStatistics row) => (row.Kills + row.Assists) / (float)(row.Deaths + 1);
            var rival = (LegacyOpeningLeague.LeagueTeam)InvokeRegionalCup(league, "GetMatchTeam", fixture.Team2Id);
            float rivalBest = rival.Members.Max(member => member.Draft.Abilities.Sum());
            bool received = false;
            foreach (var row in stats)
            {
                Member original = before[row.MemberId];
                Member member = TrainingMember(league, row.MemberId);
                int rank = 1 + stats.Count(other => Kda(other) > Kda(row));
                bool won = result.WinnerSide == 0;
                float award = original.Draft.Abilities.Sum() > rivalBest + 240f ? 0f :
                    0.34f * (1f + (rank <= 2 ? 0.5f : 0f) + (won && rank == 1 ? 0.5f : 0f) + (won ? 0.5f : 0f));
                Require(Math.Abs(member.Experience - Math.Min(original.Draft.Growth.ExperienceMax, original.Experience + award)) < 0.00001f &&
                    member.Draft.Endurance == original.Draft.Growth.Endurance - 1,
                    "A completed native map earns its source KDA rank, MVP and win bonuses, and consumes one endurance.");
                received |= award > 0f;
            }
            Require(received, "At least one opening participant must earn genuine map experience.");
            var resumed = ReloadTraining(league, day);
            foreach (Member member in TrainingMembers(league))
            {
                var after = TrainingMember(resumed, member.Id);
                Require(after.Experience == member.Experience && after.Draft.Endurance == member.Draft.Endurance,
                    "The training checkpoint must preserve real earned experience and spent endurance without replay.");
            }
        }

        private static void VerifyTrainingBoundary()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Training Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(config.LeagueId);
            var edits = league.CapturePlayerEdits();
            var player = edits[0];
            edits[0] = new LegacyOpeningLeague.PlayerEdit(" ", "Avery", "Shore", player.Nation, player.CustomFigure);
            league.ApplyPlayerEdits(edits);
            Require(league.CapturePlayerEdits()[0].Nickname == " ",
                "The original identity flow can preserve a whitespace-only nickname.");
            league.ConfirmTeam();
            var member = TrainingMembers(league)[0];
            Require(member.Draft.Potential > 140f, "The controlled attribute fixture must leave original potential for growth.");
            float[] borderline = { 99.99f, 10f, 10f, 10f, 10f };
            InvokeRegionalCup(league, "ReplaceTrainingMember", member, member.Experience,
                Array.AsReadOnly(borderline), member.Draft.Endurance);
            var training = ReadRegionalCup(league, "Training");
            var day = league.OpeningDate;
            Require((bool)InvokeRegionalCup(training, "TryStart", member.Id, 10101, false, day),
                "The player with an empty nickname can start the original training course.");
            InvokeRegionalCup(training, "AdvanceThrough", day.AddDays(1));
            Require(TrainingMember(league, member.Id).Draft.Abilities[0] > 100f,
                "The original daily addition can take a sub-100 attribute over 100.");
            InvokeRegionalCup(training, "AdvanceThrough", day.AddDays(2));
            Require(TrainingMember(league, member.Id).Draft.Abilities[0] == 100f,
                "The original next training day caps an existing 100 or higher ability before calculating growth.");
            DateTime finish = day.AddDays(7);
            InvokeRegionalCup(training, "AdvanceThrough", finish);
            var copy = ReadRegionalCup(ReloadTraining(league, finish), "Training");
            var report = RegionalCupItems(InvokeRegionalCup(copy, "Visible", finish)).Single();
            var completion = RegionalCupItems(ReadRegionalCup(report, "Completions")).Single();
            Require((string)ReadRegionalCup(completion, "MemberName") == member.Draft.PlayerIdentity.Name,
                "An empty nickname falls back to the player's regular name in the saved completion mail.");
        }

        private static LegacyOpeningLeague ReloadTraining(LegacyOpeningLeague club, DateTime day)
        {
            var training = ReadRegionalCup(club, "Training");
            object snapshot = InvokeRegionalCup(training, "Capture", day);
            object saved = JsonUtility.FromJson(JsonUtility.ToJson(snapshot), snapshot.GetType());
            var restored = CreateLeague();
            InvokeRegionalCup(ReadRegionalCup(restored, "Training"), "Restore", saved, day);
            return restored;
        }

        private static Member[] TrainingMembers(LegacyOpeningLeague league) =>
            RegionalCupItems(ReadRegionalCup(league, "AllPlayerMembers")).Cast<Member>().ToArray();

        private static Member TrainingMember(LegacyOpeningLeague league, int id) =>
            TrainingMembers(league).Single(member => member.Id == id);
    }
}
