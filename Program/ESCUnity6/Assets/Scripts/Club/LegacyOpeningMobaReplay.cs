using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using Input = ESportsClub.Club.LegacyOpeningMobaMatchInput;
using Tactics = ESportsClub.Club.LegacyOpeningMobaTactics;

namespace ESportsClub.Club
{
    [Serializable]
    internal sealed class LegacyOpeningMobaReplay
    {
        [Serializable]
        internal struct Starter
        {
            public int id, hero, skill, selectedEffect, activeEffect, mastery;
            public string name, position, figure, customFigure;
            public float recall;
            public float[] abilities, original, morale;

            internal Starter(Input.Starter starter)
            {
                (id, hero, skill, selectedEffect, activeEffect, mastery) =
                    (starter.MemberId, starter.HeroId, starter.SkillIndex, starter.SelectedSkillEffectId,
                     starter.ActiveSkillEffectId, starter.HeroSkillLevel);
                (name, position, figure, customFigure, recall) =
                    (starter.Nickname, starter.MainPosition, starter.Figure, starter.CustomFigure, starter.RecallHealthFraction);
                (abilities, original, morale) = (starter.Abilities.ToArray(), starter.BaseAbilities.ToArray(), starter.MoraleBonuses.ToArray());
            }

            internal bool IsValid => hero > 0 && float.IsFinite(recall) && recall is > 0 and <= 1 &&
                ValidAbilities(abilities) && ValidAbilities(original) && ValidAbilities(morale);

            private static bool ValidAbilities(float[] values) => values is { Length: 5 } && values.All(float.IsFinite);
        }

        [Serializable]
        internal struct Side
        {
            public int[] instructions;
            public bool customLanes;
            public int laneMask;
            public Starter[] starters;

            internal Side(Input.Side side)
            {
                instructions = side.CopyLiveInstructions();
                (customLanes, laneMask) = (side.CustomLanes.Enabled, side.CustomLanes.Mask);
                starters = side.Starters.Select(starter => new Starter(starter)).ToArray();
            }

            internal bool IsValid => ValidOrders(instructions) && ValidMask(laneMask) &&
                starters?.Length == Tactics.StarterCount && starters.All(starter => starter.IsValid);
        }

        [Serializable]
        private struct Order
        {
            public int tick;
            public int[] instructions;
            public bool customLanes;
            public int laneMask;
        }

        [SerializeField] private Side blue, red;
        [SerializeField] private List<Order> orders = new();
        [SerializeField] private int schema = 1;

        internal LegacyOpeningMobaReplay(Input input) => (blue, red) = (new Side(input.Player), new Side(input.Opponent));

        internal void RecordOrders(int tick, LegacyMobaPlayback playback) => orders.Add(new Order
        {
            tick = tick,
            instructions = playback.Instructions.ToArray(),
            customLanes = playback.CustomLanes.Enabled,
            laneMask = playback.CustomLanes.Mask
        });

        internal bool CanPlay(int lastTick)
        {
            if (schema != 1 || !blue.IsValid || !red.IsValid || orders == null)
                return false;
            int previous = LegacyMobaMatchClock.StartingTick - 1;
            foreach (var order in orders)
            {
                if (order.tick <= previous || order.tick >= lastTick || (!ValidOrders(order.instructions) || !ValidMask(order.laneMask)))
                    return false;
                previous = order.tick;
            }
            return true;
        }

        internal Input CreateInput(LegacyOpeningMobaResult result) => new(result.Fixture, result.Seed,
            new Input.Side(result.Fixture.Team1Id, 0, blue), new Input.Side(result.Fixture.Team2Id, 1, red), result.GameNumber);

        internal IEnumerator Rebuild(Input input, LegacyOpeningMobaResult result, List<LegacyMobaLiveFrame> frames)
        {
            var runtime = new LegacyMobaNativeRuntime(input);
            var match = runtime.Match;
            var timeline = new LegacyMobaSpectatorTimeline(runtime);
            int nextOrder = 0;
            void Capture() => frames.Add(new LegacyMobaLiveFrame(runtime, runtime.GetTotals(0), runtime.GetTotals(1), timeline.Capture()));
            Capture();
            while (!match.Clock.Result.HasValue && match.Clock.TickCount < result.FinishedTick)
            {
                if (nextOrder < orders.Count && orders[nextOrder].tick == match.Clock.TickCount)
                {
                    Order order = orders[nextOrder++];
                    runtime.ApplyLiveTactics(order.instructions, new Tactics.LanePlan(order.customLanes, order.laneMask));
                }
                bool advanced = match.AdvanceTick();
                timeline.RecordMinute();
                Capture();
                if (!advanced)
                    break;
                if (frames.Count % 24 == 0)
                    yield return null;
            }

            var final = frames[^1];
            if (match.Clock.Result is not { } ending || match.Clock.TickCount != result.FinishedTick || ending.WinnerSide != result.WinnerSide ||
                ending.Reason != result.Reason || !final.Blue.Equals(result.Player) || !final.Red.Equals(result.Opponent))
                frames.Clear();
        }

        private static bool ValidMask(int mask) => (uint)mask < (1u << (3 * Tactics.StarterCount));

        private static bool ValidOrders(int[] instructions)
        {
            if (instructions?.Length != Tactics.InstructionCount)
                return false;
            for (int i = 0; i < instructions.Length; i++)
            {
                var (min, max) = Tactics.InstructionRange((Tactics.Instruction)i);
                if (instructions[i] < min || instructions[i] > max)
                    return false;
            }
            return true;
        }
    }
}
