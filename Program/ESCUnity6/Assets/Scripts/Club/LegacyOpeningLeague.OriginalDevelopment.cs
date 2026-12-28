using System;
using System.IO;
using System.Linq;
using Conditions = ESportsClub.Club.LegacyOpeningInjuries;
using Relations = ESportsClub.Club.LegacyOpeningTeamRelations;
using TrainingState = ESportsClub.Club.LegacyOpeningTraining;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        // Only seed a new converted slot. Later loads have their own training, injury and morale snapshots.
        private void StartOriginalDevelopment(DateTime day)
        {
            var players = OriginalManager.squad;
            var health = new Conditions.PlayerState[players.Length];
            var morale = new Relations.PlayerEntry[players.Length];
            var training = Training.Capture(day);
            training.throughTicks = day.Ticks;
            int sinceFriday = ((int)day.DayOfWeek - (int)DayOfWeek.Friday + 7) % 7;
            TrainingState.Benchmark Benchmark(DateTime date, float[] values) =>
                new(date < OpeningDate ? OpeningDate : date, values);

            for (int index = 0; index < players.Length; index++)
            {
                int id = firstPlayerMemberId + index;
                var state = players[index].development;
                if (state == null || state.treated || state.course != 0 ||
                    state.mentalInjury != 0 && state.physicalInjury != 0)
                    throw new InvalidDataException("Unsupported original training or treatment in progress.");
                health[index] = new Conditions.PlayerState(id)
                {
                    mental = state.mental, physical = state.physical,
                    mentalWarningArmed = state.mentalWarning, physicalWarningArmed = state.physicalWarning,
                    injuryId = state.mentalInjury != 0 ? state.mentalInjury : state.physicalInjury,
                    channel = state.mentalInjury != 0 ? Conditions.InjuryChannel.Mental :
                        state.physicalInjury != 0 ? Conditions.InjuryChannel.Physical : Conditions.InjuryChannel.None
                };
                morale[index] = new Relations.PlayerEntry
                {
                    memberId = id, baseMorale = state.morale, emotion = Relations.EmotionState.Calm
                };
                int slot = Array.FindIndex(training.players, entry => entry.id == id);
                if (slot < 0)
                    throw new InvalidDataException("Original training record has no local player.");
                if (state.potentialState != 0 || state.potentialLevel != 0)
                {
                    // Original MemberUpgradeState stores Failed before Success. Failed is already final.
                    var stage = state.potentialState switch
                    {
                        0 => TrainingState.PotentialStage.Dormant,
                        1 => TrainingState.PotentialStage.Offered,
                        2 => TrainingState.PotentialStage.Active,
                        3 => TrainingState.PotentialStage.Closed,
                        4 => TrainingState.PotentialStage.Success,
                        _ => throw new InvalidDataException("Invalid original player challenge.")
                    };
                    training.players[slot].potential = new TrainingState.PotentialEntry
                    {
                        stage = stage, level = state.potentialLevel, count = state.potentialCount,
                        hasGame = state.potentialHasProgress, startTicks = state.potentialStarted,
                        ceiling = players[index].potential,
                        goal = stage is TrainingState.PotentialStage.Dormant or TrainingState.PotentialStage.Closed
                            ? 0 : players[index].potentialClaims[state.potentialLevel]
                    };
                }
                training.players[slot].benchmarks = new[]
                {
                    Benchmark(day.AddDays(-sinceFriday), state.week),
                    Benchmark(day.AddDays(1 - day.Day), state.month),
                    Benchmark(day.AddDays(1 - day.DayOfYear), state.year)
                };
            }
            Training.Restore(training, day);
            Injuries.Restore(new Conditions.Saved { openDayTicks = day.Ticks, players = health }, day);
            TeamRelations.Restore(new Relations.Saved { throughTicks = day.Ticks, nextId = 1, players = morale }, day);
        }

        private LegacyOpeningCommunication.SavedUnderstanding[] OriginalUnderstanding() =>
            OriginalManager.squad.SelectMany((person, index) => person.development.understanding
                .Where(value => value.target < 0 || DevelopmentRules.ContainsChampion(value.target))
                .Select(value =>
                new LegacyOpeningCommunication.SavedUnderstanding
                {
                    member = firstPlayerMemberId + index, hero = value.target, amount = value.amount
                })).ToArray();
    }
}
