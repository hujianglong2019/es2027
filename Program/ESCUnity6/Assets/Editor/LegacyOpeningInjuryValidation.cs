using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningInjuryValidation
    {
        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            LegacyOpeningMobaSeriesValidation.ValidateHealthForLineupChange();
            var (league, member, matchDay, nextMatch, expectedChannel, seed) = PlayNativeFixture();
            var injuries = Read(league, "Injuries");
            var afterMatch = Invoke(injuries, "GetHealth", member.Id);

            var old = Reload(league, matchDay, omitInjuries: true);
            Require(Read<float>(Invoke(Read(old, "Injuries"), "GetHealth", member.Id), "Mental") == 100f,
                "An older checkpoint defaults to healthy without retroactive injuries.");
            league = Reload(league, matchDay);
            injuries = Read(league, "Injuries");
            var nextDraft = league.CreateDueMobaDraft(nextMatch, _ => false);
            CompleteDraft(nextDraft);
            var healthyInput = Starter(nextDraft.CreateMatchInput(721), member.Id);
            Invoke(injuries, "AdvanceTo", matchDay);
            Require(Close(Read<float>(Invoke(injuries, "GetHealth", member.Id), "Mental"), Read<float>(afterMatch, "Mental")),
                "No injury roll or recovery happens a second time on the fixture day.");

            var delivery = matchDay.AddDays(1);
            var randomState = Random.state;
            float expectedUnrelatedRandom = Random.value;
            Random.state = randomState;
            Invoke(injuries, "AdvanceTo", delivery);
            Require(Random.value == expectedUnrelatedRandom, "Injury rolls must preserve the other Unity random streams.");
            var hurt = Invoke(injuries, "GetHealth", member.Id);
            int injuryId = Read<int>(hurt, "InjuryId");
            string channel = Read(hurt, "Channel").ToString();
            Require(injuryId > 0 && channel == expectedChannel && Read<int>(hurt, "RecoveryDays") == 38 &&
                Read<float>(hurt, channel) == 0f && Read<float>(hurt, "MatchAbilityFactor") == 0.5f &&
                Read<float>(hurt, "TrainingFactor") == (injuryId <= 4 ? 0.1f : 0.5f),
                "The original injury channel resets on delivery, reduces ability and uses its original training coefficient.");
            var injuredInput = Starter(nextDraft.CreateMatchInput(721), member.Id);
            Require(injuredInput.Abilities.Zip(healthyInput.Abilities, (hurtAbility, healthyAbility) =>
                    Close(hurtAbility, healthyAbility * 0.5f)).All(equal => equal),
                "The injured player still starts and the actual native input receives the worst original fitness band.");

            var notice = Notice(injuries, delivery, member.Id, "Injured");
            Require(Read<bool>(injuries, "HasPending") && !Read<bool>(notice, "IsRead") &&
                Read<string>(notice, "InjuryName") == Read<string>(hurt, "InjuryName"),
                "The injury has a mandatory, correctly named 403 report.");
            Invoke(injuries, "MarkRead", notice);
            Require(Read<bool>(notice, "IsRead") && !Read<bool>(notice, "IsAcknowledged") &&
                Read<bool>(injuries, "HasPending"), "Reading an injury report does not clear its response requirement.");
            league = Reload(league, delivery);
            injuries = Read(league, "Injuries");
            notice = Notice(injuries, delivery, member.Id, "Injured");
            Require(Read<bool>(notice, "IsRead") && !Read<bool>(notice, "IsAcknowledged") &&
                (bool)Invoke(injuries, "TryAcknowledge", notice) && !(bool)Invoke(injuries, "TryAcknowledge", notice) &&
                Read(injuries, "HasPending") is true,
                "The saved response flag and the separate deterioration report must replay without duplicate acknowledgement.");
            var warning = Notice(injuries, delivery, member.Id, "Deteriorated");
            Require((bool)Invoke(injuries, "TryAcknowledge", warning), "The separate condition warning can be acknowledged.");

            VerifyTraining(league, member.Id, delivery, Read<float>(hurt, "TrainingFactor"));
            Invoke(injuries, "AdvanceTo", delivery.AddDays(37));
            Require(Read<int>(Invoke(injuries, "GetHealth", member.Id), "InjuryId") == injuryId,
                "An injury is still active until the affected condition reaches 100.");
            var recovered = delivery.AddDays(38);
            Invoke(injuries, "AdvanceTo", recovered);
            Require(Read<int>(Invoke(injuries, "GetHealth", member.Id), "InjuryId") == 0 &&
                Read<string>(Notice(injuries, recovered, member.Id, "Recovered"), "InjuryName") == Read<string>(hurt, "InjuryName"),
                "Thirty-eight non-match days restore the original condition and send a recovery response.");
            Debug.Log($"Injuries passed: actual BO1 {matchDay:yyyy-MM-dd}, Unity seed {seed}, member {member.Id}, " +
                $"{channel} injury {injuryId}, original match/training factors, recovery and checkpoint replay.");
        }

        internal static (LegacyOpeningLeague League, DateTime Day, int MemberId) CreateHealthMailFixture()
        {
            var (league, member, matchDay, _, _, _) = PlayNativeFixture();
            var delivery = matchDay.AddDays(1);
            object injuries = Read(league, "Injuries");
            Invoke(injuries, "AdvanceTo", delivery);
            Require(!Read<bool>(Notice(injuries, delivery, member.Id, "Injured"), "IsAcknowledged"),
                "The actual fixture must leave a newly delivered injury response pending.");
            return (league, delivery, member.Id);
        }

        internal static (LegacyOpeningLeague League, DateTime Day, int MemberId, DateTime Followup) CreateHealthTreatmentFixture(DateTime earliest)
        {
            var (league, member, matchDay, _, _, seed) = PlayNativeFixture(earliest);
            DateTime delivery = matchDay.AddDays(1);
            Invoke(Read(league, "Injuries"), "AdvanceTo", delivery);
            return (league, delivery, member.Id, GetFollowupInjuryMatch(league, member.Id, matchDay, seed));
        }

        internal static DateTime PlayFollowupHealthTreatmentFixture(LegacyOpeningLeague league, DateTime day, int memberId)
        {
            var injuries = Read(league, "Injuries");
            Invoke(injuries, "AdvanceTo", day);
            var players = (IDictionary)Read(injuries, "players");
            var row = players[memberId];
            var rowType = row.GetType();
            rowType.GetField("mental").SetValue(row, 12f);
            rowType.GetField("physical").SetValue(row, 12f);
            players[memberId] = row;
            PlayHealthFixture(league, day);
            var delivery = day.AddDays(1);
            Invoke(injuries, "AdvanceTo", delivery);
            return delivery;
        }

        private static (LegacyOpeningLeague League, LegacyOpeningLeague.LeagueMember Member,
            DateTime MatchDay, DateTime NextMatch, string Channel, int Seed) PlayNativeFixture(DateTime? earliest = null)
        {
            var scenario = FindNaturalInjuryFixture(earliest);
            var (league, member, matchDay, _, _, _) = scenario;
            var injuries = Read(league, "Injuries");
            var healthy = Invoke(injuries, "GetHealth", member.Id);
            Require(Read<float>(healthy, "Mental") == 100f && Read<float>(healthy, "Physical") == 100f &&
                Read<float>(healthy, "MatchAbilityFactor") == 1f, "A new career must start healthy.");
            SeedLowCondition(injuries, member.Id, matchDay);

            var (input, result) = PlayHealthFixture(league, matchDay);
            var afterMatch = Invoke(injuries, "GetHealth", member.Id);
            float ageFactor = Math.Max(0f, 1f - 0.2f * Math.Max(0, matchDay.Year - member.Draft.PlayerIdentity.BirthDate.Year - 23));
            float Remaining(float endurance) => Math.Max(0f, 12f - (4f + 6f * (100f - ageFactor * endurance) / 100f));
            Require(Close(Read<float>(afterMatch, "Mental"), Remaining(member.Draft.MentalEndurance)) &&
                Close(Read<float>(afterMatch, "Physical"), Remaining(member.Draft.BodyEndurance)) &&
                Read<int>(afterMatch, "InjuryId") == 0,
                "A settled level-two BO1 spends the original age-adjusted health cost without rolling during the match.");
            Require(!league.TryRecordMobaResult(input, result.Clock, result.Player, result.Opponent, result.Statistics),
                "A repeat completion must not spend health twice.");
            return scenario;
        }

        private static (LegacyOpeningMobaMatchInput, LegacyOpeningMobaMatchRunResult) PlayHealthFixture(
            LegacyOpeningLeague league, DateTime matchDay)
        {
            var input = DraftInput(league, matchDay);
            LegacyOpeningMobaMatchRunResult? result = null;
            var runner = LegacyMobaNativeRunner.Run(input, completed => result = completed);
            while (runner.MoveNext()) { }
            Require(result.HasValue && result.Value.Statistics != null &&
                league.TryRecordMobaResult(input, result.Value.Clock, result.Value.Player, result.Value.Opponent, result.Value.Statistics),
                "Use a completed native fixture to update the health model.");
            return (input, result.Value);
        }

        private static void VerifyTraining(LegacyOpeningLeague league, int memberId, DateTime day, float expectedFactor)
        {
            // Keep the same paid course, roster and health remainder in both replay branches.
            // Clearing only the injury isolates the original training multiplier.
            var healthy = Reload(league, day, omitInjuries: true);
            var normalTraining = Read(healthy, "Training");
            var injuredTraining = Read(league, "Training");
            var initial = Owned(league, memberId).Draft.Abilities.ToArray();
            Require((bool)Invoke(normalTraining, "TryStart", memberId, 10101, false, day) &&
                (bool)Invoke(injuredTraining, "TryStart", memberId, 10101, false, day),
                "Injury changes the course effect while normal enrolment remains available.");
            Invoke(normalTraining, "AdvanceThrough", day.AddDays(1));
            Invoke(injuredTraining, "AdvanceThrough", day.AddDays(1));
            var normal = Owned(healthy, memberId).Draft.Abilities.Zip(initial, (after, before) => after - before).ToArray();
            var injured = Owned(league, memberId).Draft.Abilities.Zip(initial, (after, before) => after - before).ToArray();
            Require(normal.Any(gain => gain > 0) && injured.Zip(normal, (gain, control) =>
                    Math.Abs(gain - control * expectedFactor) < 0.00002f).All(equal => equal) &&
                (bool)Invoke(injuredTraining, "TryStop", memberId, day.AddDays(1)),
                "Actual training applies the injury multiplier and can still be interrupted manually.");
        }

        private static (LegacyOpeningLeague League, LegacyOpeningLeague.LeagueMember Member,
            DateTime MatchDay, DateTime NextMatch, string Channel, int Seed) FindNaturalInjuryFixture(DateTime? earliest)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Injury Validation", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var state = Random.state;
            try
            {
                for (int seed = 38467; seed < (earliest.HasValue ? 38520 : 38475); seed++)
                {
                    var league = new LegacyOpeningLeague(config, identity, 17729, seed);
                    league.SelectLeague(config.LeagueId);
                    league.ConfirmTeam();
                    var roster = league.Teams[config.PlayerSlotIndex].Members;
                    var rounds = league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct().ToArray();
                    for (int round = 0; round < rounds.Length - 1; round++)
                        foreach (var member in roster)
                        {
                            if (earliest.HasValue && rounds[round] < earliest.Value)
                                continue;

                            string channel = InjuryRoll(league, member.Id, rounds[round], seed);
                            if (channel != null && (!earliest.HasValue ||
                                GetFollowupInjuryMatch(league, member.Id, rounds[round], seed) != default))
                                return (league, member, rounds[round], rounds[round + 1], channel, seed);
                        }
                }
            }
            finally
            {
                Random.state = state;
            }
            throw new InvalidOperationException("No scheduled fixture exercises the original low-condition injury probability.");
        }

        private static DateTime GetFollowupInjuryMatch(LegacyOpeningLeague league, int memberId, DateTime first, int seed)
        {
            var state = Random.state;
            try
            {
                return league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct().FirstOrDefault(day =>
                    day >= first.AddDays(40) && InjuryRoll(league, memberId, day, seed) != null);
            }
            finally
            {
                Random.state = state;
            }
        }

        private static string InjuryRoll(LegacyOpeningLeague league, int memberId, DateTime day, int seed)
        {
            int ordinal = (day - league.OpeningDate).Days;
            Random.InitState(unchecked(seed * 397 ^ memberId * 1664525 ^ ordinal * 1013904223));
            if (Random.Range(0f, 1f) < 1f / 60f)
                return "Mental";
            return Random.Range(0f, 1f) < 1f / 60f ? "Physical" : null;
        }

        private static void SeedLowCondition(object injuries, int memberId, DateTime day)
        {
            object saved = Invoke(injuries, "Capture");
            var savedType = saved.GetType();
            savedType.GetField("openDayTicks").SetValue(saved, day.Ticks);
            var players = savedType.GetField("players");
            var rowType = players.FieldType.GetElementType();
            object row = Activator.CreateInstance(rowType, Members, null, new object[] { memberId }, null);
            rowType.GetField("mental").SetValue(row, 12f);
            rowType.GetField("physical").SetValue(row, 12f);
            rowType.GetField("mentalWarningArmed").SetValue(row, true);
            var rows = Array.CreateInstance(rowType, 1);
            rows.SetValue(row, 0);
            players.SetValue(saved, rows);
            Invoke(injuries, "Restore", saved, day);
        }

        private static LegacyOpeningLeague Reload(LegacyOpeningLeague league, DateTime day, bool omitInjuries = false)
        {
            var snapshot = Invoke(league, "CaptureCheckpoint", day);
            var type = snapshot.GetType();
            object restored = JsonUtility.FromJson(JsonUtility.ToJson(snapshot), type);
            if (omitInjuries)
                type.GetField("injuries").SetValue(restored, null);
            var (result, restoredDay) = ((LegacyOpeningLeague, DateTime))Invoke(restored, "Restore");
            Require(restoredDay == day, "The injury checkpoint must keep the actual career date.");
            return result;
        }

        private static object Notice(object injuries, DateTime day, int memberId, string type) =>
            ((IEnumerable)Invoke(injuries, "Visible", day)).Cast<object>().Single(notice =>
                Read<int>(notice, "MemberId") == memberId && Read<DateTime>(notice, "Day") == day &&
                Read(notice, "Type").ToString() == type);

        private static LegacyOpeningMobaMatchInput DraftInput(LegacyOpeningLeague league, DateTime day)
        {
            var draft = league.CreateDueMobaDraft(day, _ => false);
            CompleteDraft(draft);
            return draft.CreateMatchInput(1729);
        }

        private static void CompleteDraft(LegacyOpeningMobaDraft draft)
        {
            draft.PassRemainingTurns();
            var random = new System.Random(1729);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
        }

        private static LegacyOpeningMobaMatchInput.Starter Starter(LegacyOpeningMobaMatchInput input, int memberId) =>
            input.Player.Starters.Single(starter => starter.MemberId == memberId);

        private static LegacyOpeningLeague.LeagueMember Owned(LegacyOpeningLeague league, int memberId) =>
            ((IEnumerable)Read(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().Single(member => member.Id == memberId);

        private static object Invoke(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Members).Invoke(target, args);

        private static T Read<T>(object target, string name) => (T)Read(target, name);

        private static object Read(object target, string name) =>
            target.GetType().GetProperty(name, Members) is { } property ? property.GetValue(target) :
                target.GetType().GetField(name, Members).GetValue(target);

        private static bool Close(float actual, float expected) => Math.Abs(actual - expected) < 0.00002f;

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
