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
            public int potential; // Absent in older recordings. Never substitute a later roster value.

            internal Starter(Input.Starter starter)
            {
                (id, hero, skill, selectedEffect, activeEffect, mastery) =
                    (starter.MemberId, starter.HeroId, starter.SkillIndex, starter.SelectedSkillEffectId,
                     starter.ActiveSkillEffectId, starter.HeroSkillLevel);
                (name, position, figure, customFigure, recall) =
                    (starter.Nickname, starter.MainPosition, starter.Figure, starter.CustomFigure, starter.RecallHealthFraction);
                potential = starter.Potential;
                (abilities, original, morale) = (starter.Abilities.ToArray(), starter.BaseAbilities.ToArray(), starter.MoraleBonuses.ToArray());
            }

            // Native morale can suppress the selected effect but never substitute another one.
            // Draft skills are one-based. An empty suggestion list yields the default
            // (0, 0) pair. Do not resolve old selections against today's player skills.
            internal bool IsValid => hero > 0 && potential >= 0 && mastery >= 0 && skill >= 0 && (skill != 0 || selectedEffect == 0) &&
                (activeEffect == 0 || activeEffect == selectedEffect) &&
                float.IsFinite(recall) && recall is > 0 and <= 1 &&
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

            internal bool IsValid => Tactics.ValidOrders(instructions) && ValidMask(laneMask) &&
                starters?.Length == Tactics.StarterCount && starters.All(starter => starter.IsValid);
        }

        [Serializable]
        internal struct Order
        {
            public int tick;
            public int[] instructions;
            public bool customLanes;
            public int laneMask;
        }

        [Serializable]
        internal struct Decision
        {
            public int tick, period, side, slots, index;
            public LegacyMobaEventType type;
            public LegacyMobaLane lane;
            public LegacyMobaBattleOptionKind kind;

            internal bool Valid(bool pending) => period is >= 0 and <= 3 && side is 0 or 1 &&
                (index is >= 0 and <= 3 || pending && index == -1 && kind == LegacyMobaBattleOptionKind.Fight) &&
                (slots & ~1023) == 0 && (slots & 31) != 0 && (slots >> 5) != 0 &&
                Enum.IsDefined(typeof(LegacyMobaEventType), type) && Enum.IsDefined(typeof(LegacyMobaLane), lane) &&
                Enum.IsDefined(typeof(LegacyMobaBattleOptionKind), kind);

            internal bool Matches(LegacyMobaNativeRuntime.Battle battle, bool pending = false)
            {
                var id = battle.Identity;
                return tick == id.tick && period == id.period && side == id.side && slots == id.slots &&
                    type == id.type && lane == id.lane && (pending && index == -1 ||
                        index >= 0 && index < battle.Options.Count && kind == battle.Options[index].Kind);
            }
        }

        internal static bool ValidDecisions(IReadOnlyList<Decision> history, int count, int throughTick)
        {
            if (count != (history?.Count ?? 0))
                return false;
            int previous = LegacyMobaMatchClock.StartingTick;
            for (int i = 0; i < count; i++)
            {
                var entry = history[i];
                if (entry.tick <= previous || entry.tick > throughTick || !entry.Valid(false))
                    return false;
                previous = entry.tick;
            }
            return true;
        }

        [SerializeField] private Side blue, red;
        [SerializeField] private List<Order> orders = new();
        [SerializeField] private List<Decision> decisions = new();
        [SerializeField] private int decisionCount;
        [SerializeField] private int schema;
        [SerializeField] private long fixtureTicks;
        [SerializeField] private int seasonId, matchId, team1, team2, gameNumber, seed;

        internal LegacyOpeningMobaReplay(Input input)
        {
            (blue, red) = (new Side(input.Player), new Side(input.Opponent));
            // Schema 1 recorded the draft and orders only. New recordings also identify
            // the game, including series with unchanged lineups and repeated draft picks.
            schema = 2;
            var fixture = input.Fixture;
            (fixtureTicks, seasonId, matchId) = (fixture.Date.Ticks, fixture.SeasonId, fixture.MatchId);
            (team1, team2, gameNumber, seed) = (input.Player.TeamId, input.Opponent.TeamId, input.GameNumber, input.Seed);
        }

        internal void RecordOrders(int tick, LegacyMobaPlayback playback) => orders.Add(new Order
        {
            tick = tick,
            instructions = playback.Instructions.ToArray(),
            customLanes = playback.CustomLanes.Enabled,
            laneMask = playback.CustomLanes.Mask
        });

        internal Order[] CaptureOrders() => orders.ToArray();
        internal Decision[] CaptureDecisions() => decisions.ToArray();
        internal void RecordDecision(Decision decision)
        {
            schema = 3;
            decisions.Add(decision);
            decisionCount = decisions.Count;
        }

        internal bool CanPlay(int lastTick)
        {
            if (schema is not (1 or 2 or 3) || (schema == 3) != (decisionCount > 0) ||
                !ValidDecisions(decisions, decisionCount, lastTick - 1) || lastTick <= LegacyMobaMatchClock.StartingTick ||
                !blue.IsValid || !red.IsValid || orders == null)
                return false;
            // A draft shares one hero pool across both sides. Check the recording itself,
            // even when an old result has no scorecard or the roster has since changed.
            var heroes = new HashSet<int>();
            bool UniqueSide(Side side)
            {
                var members = new HashSet<int>();
                foreach (var starter in side.starters)
                    if (!members.Add(starter.id) || !heroes.Add(starter.hero))
                        return false;
                return true;
            }
            if (!UniqueSide(blue) || !UniqueSide(red))
                return false;
            return ValidOrders(orders, lastTick);
        }

        internal static bool ValidOrders(IEnumerable<Order> orders, int lastTick)
        {
            // Both recording formats pause the game at dialog open. Cancellation also
            // records a refresh and consumes the full game-time cooldown.
            long availableAt = (long)LegacyMobaMatchClock.StartingTick * LegacyMobaMatchClock.SecondsPerTick;
            foreach (var order in orders)
            {
                long seconds = (long)order.tick * LegacyMobaMatchClock.SecondsPerTick;
                if (seconds < availableAt || order.tick >= lastTick ||
                    !Tactics.ValidOrders(order.instructions) || !ValidMask(order.laneMask))
                    return false;
                availableAt = seconds + LegacyMobaPlayback.TacticsCooldownSeconds;
            }
            return true;
        }

        internal bool MatchesResult(LegacyOpeningMobaResult result)
        {
            if (!CanPlay(result.FinishedTick))
                return false;
            var fixture = result.Fixture;
            if (schema >= 2 && (gameNumber != result.GameNumber || seed != result.Seed ||
                fixtureTicks != fixture.Date.Ticks || seasonId != fixture.SeasonId || matchId != fixture.MatchId ||
                team1 != fixture.Team1Id || team2 != fixture.Team2Id))
                return false;
            // Older games lack individual statistics. Never compare historical substitutions
            // with the current roster. Native scorecards and replay starters are both in lane order.
            var card = result.Statistics;
            return card == null || (Matches(blue, card.Player) && Matches(red, card.Opponent));

            static bool Matches(Side side, IReadOnlyList<LegacyOpeningMobaResult.PlayerStatistics> stats)
            {
                for (int slot = 0; slot < side.starters.Length; slot++)
                    if (side.starters[slot].id != stats[slot].MemberId || side.starters[slot].hero != stats[slot].HeroId)
                        return false;
                return true;
            }
        }

        internal Input CreateInput(LegacyOpeningMobaResult result) => new(result.Fixture, result.Seed,
            new Input.Side(result.Fixture.Team1Id, 0, blue), new Input.Side(result.Fixture.Team2Id, 1, red), result.GameNumber);

        // Closing the dialog always refreshes strategy. Only an actual change belongs
        // in the event feed, including a return to the initial orders after an edit.
        internal bool ChangedOrdersAt(int index) => ChangeAt(index) != null;

        internal Tactics.LiveChange ChangeAt(int index)
        {
            var current = orders[index];
            var previous = index == 0 ? new Order
            {
                instructions = blue.instructions, customLanes = blue.customLanes, laneMask = blue.laneMask
            } : orders[index - 1];
            return Tactics.LiveChange.Compare(previous.instructions, new Tactics.LanePlan(previous.customLanes, previous.laneMask),
                current.instructions, new Tactics.LanePlan(current.customLanes, current.laneMask));
        }

        internal IEnumerator Rebuild(Input input, LegacyOpeningMobaResult result, List<LegacyMobaLiveFrame> frames) =>
            RebuildCore(input, result, frames, finalOnly: false);

        internal IEnumerator RebuildFinal(Input input, LegacyOpeningMobaResult result, List<LegacyMobaLiveFrame> frames) =>
            RebuildCore(input, result, frames, finalOnly: true);

        private IEnumerator RebuildCore(Input input, LegacyOpeningMobaResult result, List<LegacyMobaLiveFrame> frames,
            bool finalOnly)
        {
            frames.Clear();
            if (!MatchesResult(result))
                yield break;
            var runtime = new LegacyMobaNativeRuntime(input);
            var match = runtime.Match;
            var timeline = new LegacyMobaSpectatorTimeline(runtime);
            int nextOrder = 0, nextDecision = 0;
            var history = decisions ?? new List<Decision>();
            void Capture(Tactics.LiveChange changed) => frames.Add(new LegacyMobaLiveFrame(runtime, runtime.GetTotals(0),
                runtime.GetTotals(1), timeline.Capture(), changed));
            // A post-game chart needs the full event timeline but only the last player snapshot.
            int steps = 1;
            if (!finalOnly)
                Capture(null);
            while (!match.Clock.Result.HasValue && match.Clock.TickCount < result.FinishedTick)
            {
                Tactics.LiveChange changed = null;
                if (nextOrder < orders.Count && orders[nextOrder].tick == match.Clock.TickCount)
                {
                    if (!finalOnly)
                        changed = ChangeAt(nextOrder);
                    Order order = orders[nextOrder++];
                    runtime.ApplyLiveTactics(order.instructions, new Tactics.LanePlan(order.customLanes, order.laneMask));
                }
                bool advanced = runtime.AdvanceRecorded(history, ref nextDecision);
                timeline.RecordMinute();
                if (!finalOnly)
                    Capture(changed);
                if (!advanced)
                    break;
                if (++steps % 24 == 0)
                    yield return null;
            }

            if (finalOnly)
                Capture(null);
            var final = frames[^1];
            if (match.Clock.Result is not { } ending || match.Clock.TickCount != result.FinishedTick || ending.WinnerSide != result.WinnerSide ||
                ending.Reason != result.Reason || !final.Blue.Equals(result.Player) || !final.Red.Equals(result.Opponent) ||
                nextOrder != orders.Count || nextDecision != decisionCount ||
                !MatchesStatistics(result.Statistics, runtime.CaptureScorecard()))
                frames.Clear();
        }

        // Names are presentation data. A replay must reproduce the actual per-lane match statistics.
        private static bool MatchesStatistics(LegacyOpeningMobaResult.Scorecard saved, LegacyOpeningMobaResult.Scorecard rebuilt)
        {
            if (saved == null)
                return true;
            return MatchesTeam(saved.Player, rebuilt.Player) && MatchesTeam(saved.Opponent, rebuilt.Opponent);

            static bool MatchesTeam(IReadOnlyList<LegacyOpeningMobaResult.PlayerStatistics> expected,
                IReadOnlyList<LegacyOpeningMobaResult.PlayerStatistics> actual)
            {
                for (int slot = 0; slot < expected.Count; slot++)
                {
                    var a = expected[slot];
                    var b = actual[slot];
                    if (a.MemberId != b.MemberId || a.HeroId != b.HeroId ||
                        a.Kills != b.Kills || a.Deaths != b.Deaths || a.Assists != b.Assists ||
                        a.LastHits != b.LastHits || a.Gold != b.Gold ||
                        (a.HasDamage && (!b.HasDamage || a.DamageDealt != b.DamageDealt || a.DamageTaken != b.DamageTaken)))
                        return false;
                }
                return true;
            }
        }

        private static bool ValidMask(int mask) => (uint)mask < (1u << (3 * Tactics.StarterCount));
    }
}
