using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        internal const float ActionClockStepSeconds = .25f;
        private const float MaximumAction = 100;
        private const float MinimumAction = -25;
        private const float ActionClockSpeed = 5;
        private static readonly Vector2Int[] Steps =
            { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        private readonly LegacyCareerChessEventInput input;
        private readonly Random random;
        private readonly LegacyCareerChessTerrain terrain;
        private readonly string formation;
        private readonly List<Actor> actors;
        private int actorCursor;
        private int activeIndex = -1;
        private int turns;

        internal bool HeroLinksEnabled { get; }
        internal bool GoldBonusesEnabled { get; }
        internal bool SkillMatchupsEnabled { get; }
        internal LegacyCareerChessOpening Opening { get; }
        private readonly bool originalDuties;

        public LegacyCareerChessBoard(Random random, LegacyCareerChessEventInput input) : this(random, input, true, true) { }

        internal LegacyCareerChessBoard(Random random, LegacyCareerChessEventInput input, bool heroLinks, bool goldBonuses,
            bool skillMatchups = true, bool originalDuties = true)
        {
            HeroLinksEnabled = heroLinks;
            GoldBonusesEnabled = goldBonuses;
            SkillMatchupsEnabled = skillMatchups;
            this.originalDuties = originalDuties;
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            this.input = input ?? throw new ArgumentNullException(nameof(input));
            this.random = random;

            LegacyCareerChessCatalog config = LegacyCareerChessCatalog.Load();
            terrain = new LegacyCareerChessTerrain(config.maps[LegacyCareerChessTerrain.Roll(random, 0, config.maps.Length)],
                random, input);
            var deployment = new LegacyCareerChessDeployment(config, terrain, random, input);
            formation = deployment.Formation;
            Opening = deployment.Opening;
            actors = new List<Actor>(input.Blue.Count + input.Red.Count);
            AddParticipants(input.Blue, 0, deployment.Slots, random);
            AddParticipants(input.Red, 1, deployment.Slots, random);
            CanFight = actors.TrueForAll(actor => actor.Participant.Combat != null);
            if (input.Kind == LegacyCareerChessEventKind.Gank)
                SetGankInitiative(random);
        }

        public LegacyCareerChessFrame Capture()
        {
            var pieces = new LegacyCareerChessPiece[actors.Count];
            for (int index = 0; index < pieces.Length; index++)
            {
                Actor actor = actors[index];
                pieces[index] = new LegacyCareerChessPiece(actor.Participant, actor.Side, actor.Location,
                    actor.Action, actor.MoveRemaining, actor.TurnsTaken, actor.Health, actor.MaximumHealth, actor.Level,
                    actor.Spirit, actor.Stress, actor.SafeRounds);
            }
            return new LegacyCareerChessFrame(terrain.Name, formation, terrain.Width, terrain.Height, input.Kind,
                input.AttackingSide, turns, activeIndex, pieces, terrain.Tiles, Outcome?.WinnerSide);
        }

        // Original Process walks the supplied player order and suspends the same pass while a piece acts.
        public bool Advance(float deltaSeconds)
        {
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            if (activeIndex >= 0 || IsComplete)
                return false;

            TrackCommand(CommandKind.Advance, seconds: deltaSeconds);
            if (actorCursor == 0)
                UpdateTower(deltaSeconds);
            if (IsComplete)
                return false;

            while (actorCursor < actors.Count)
            {
                int index = actorCursor++;
                Actor actor = actors[index];
                if (!actor.IsAlive)
                    continue;
                actor.Action += actor.ActionSpeed * deltaSeconds * ActionClockSpeed;
                if (actor.Action < MaximumAction)
                    continue;
                activeIndex = index;
                AdvanceTalentBuffs(actor);
                float unused = 0f;
                AdvanceTechniqueBuffs(actor, false, ref unused);
                actor.TurnOrigin = actor.Location;
                actor.MoveRemaining = actor.TalentMoveLocked ? 0 : actor.Participant.MoveRange;
                actor.SafeRounds++;
                turns++;
                return true;
            }

            actorCursor = 0;
            return false;
        }

        public IReadOnlyList<Vector2Int> GetLegalMoves()
        {
            if (activeIndex < 0 || actors[activeIndex].MoveRemaining <= 0)
                return Array.Empty<Vector2Int>();

            var cells = new List<Vector2Int>();
            for (int x = 0; x < terrain.Width; x++)
                for (int y = 0; y < terrain.Height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (GetMovePathInternal(cell).Length > 0)
                        cells.Add(cell);
                }
            return cells.AsReadOnly();
        }

        // The original red overlay uses the path without allied pass-through, then
        // removes the blocked endpoint. It must never add that square to legal moves.
        internal IReadOnlyList<Vector2Int> GetMoveWarnings()
        {
            if (activeIndex < 0 || actors[activeIndex].MoveRemaining <= 0)
                return Array.Empty<Vector2Int>();

            var actor = actors[activeIndex];
            var cells = new List<Vector2Int>();
            for (int x = 0; x < terrain.Width; x++)
                for (int y = 0; y < terrain.Height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (cell == actor.Location ||
                        Mathf.Abs(x - actor.Location.x) + Mathf.Abs(y - actor.Location.y) > actor.MoveRemaining)
                        continue;

                    var tile = terrain.Tiles[terrain.Index(cell)];
                    // Clearing _isBlock on the destination leaves obstacles and towers impassable.
                    if (tile != LegacyCareerChessTile.Border &&
                        (tile != LegacyCareerChessTile.Ground || Occupant(cell) == null))
                        continue;
                    var path = FindOriginalPath(actor, cell, blockedPreview: true);
                    if (path.Length >= 2 && path.Length - 2 <= actor.MoveRemaining)
                        cells.Add(cell);
                }
            return cells.AsReadOnly();
        }

        public IReadOnlyList<Vector2Int> GetMovePath(Vector2Int destination) =>
            Array.AsReadOnly(GetMovePathInternal(destination));

        // Retain the actual traversed cells for the live view. The command log
        // already reconstructs these and remains the only persisted input.
        internal IReadOnlyList<Vector2Int> LastMovePath { get; private set; }

        public bool TryMove(Vector2Int destination)
        {
            Vector2Int[] path = GetMovePathInternal(destination);
            if (path.Length == 0)
                return false;
            Actor actor = actors[activeIndex];
            TrackCommand(CommandKind.Move, destination);
            LastMovePath = Array.AsReadOnly(path);
            actor.Location = destination;
            actor.MoveRemaining = actor.Participant.IsManual ? 0 : actor.MoveRemaining - (path.Length - 1);
            CheckForOutcome();
            return true;
        }

        public bool CanUndoMove => activeIndex >= 0 && !IsComplete && actors[activeIndex].Participant.IsManual
            && actors[activeIndex].Location != actors[activeIndex].TurnOrigin;

        public bool TryUndoMove()
        {
            if (!CanUndoMove)
                return false;
            Actor actor = actors[activeIndex];
            TrackCommand(CommandKind.Undo);
            actor.Location = actor.TurnOrigin;
            actor.MoveRemaining = actor.Participant.MoveRange;
            return true;
        }

        public bool EndTurn()
        {
            if (activeIndex < 0 || IsComplete)
                return false;

            TrackCommand(CommandKind.Wait);
            // Wait uses GetPlayerAbility's nonnegative integer, while InitActSpeed keeps the raw attribute.
            float judgement = actors[activeIndex].Participant.Judgement;
            if (input.OriginalWaitJudgement)
                judgement = Mathf.Max(0, (int)judgement);
            FinishTurn(judgement / 5f);
            CheckForOutcome();
            return true;
        }

        private void FinishTurn(float reset, bool techniqueLast = false)
        {
            Actor actor = actors[activeIndex];
            if (actor.ResetTurns > 0)
            {
                reset = actor.ResetValue;
                actor.ResetTurns--;
            }
            if (!techniqueLast)
                AdvanceTechniqueBuffs(actor, true, ref reset);
            FinishRelationTalentBuffs(actor, ref reset);
            if (actor.TalentReset.HasValue)
            {
                reset = actor.TalentReset.Value;
                actor.TalentReset = null;
            }
            // GetInitActValue uses the last installed reset. A kill technique follows the talent's own reset.
            if (techniqueLast)
                AdvanceTechniqueBuffs(actor, true, ref reset);
            actor.Action = Mathf.Max(MinimumAction, reset);
            actor.MoveRemaining = 0;
            actor.TurnsTaken++;
            activeIndex = -1;
        }

        private void AddParticipants(IReadOnlyList<LegacyCareerChessParticipant> team, int side,
            LegacyCareerChessCatalog.Slot[] slots, Random random)
        {
            foreach (LegacyCareerChessParticipant player in team)
            {
                LegacyCareerChessCatalog.Slot slot = slots[actors.Count];
                actors.Add(new Actor(player, side, slot.Location,
                    LegacyCareerChessTerrain.Roll(random, slot.minimum, slot.maximum + 10f), slot.bonuses, GoldBonusesEnabled));
            }
        }

        private void SetGankInitiative(Random random)
        {
            var ranked = new List<Actor>(actors);
            ranked.Sort((left, right) => right.Participant.Consciousness.CompareTo(left.Participant.Consciousness));
            float[] lower = { 70, 60, 50, 30, 25, 20 };
            float[] upper = { 80, 70, 60, 40, 30, 25 };
            for (int index = 0; index < ranked.Count; index++)
            {
                int bracket = Math.Min(index, lower.Length - 1);
                ranked[index].Action = LegacyCareerChessTerrain.Roll(random, lower[bracket], upper[bracket]);
            }

            float blue = LegacyCareerChessDeployment.AverageAwareness(input.Blue);
            float red = LegacyCareerChessDeployment.AverageAwareness(input.Red);
            float advantage = input.AttackingSide == 0 ? blue - red : red - blue;
            float reset = Mathf.Clamp(advantage * 5 + 20, 0, 70);
            if (reset <= 0)
                return;

            foreach (Actor actor in actors)
                if (actor.Side == input.AttackingSide)
                {
                    actor.ResetTurns = 1;
                    actor.ResetValue = reset;
                }
        }

        private Vector2Int[] GetMovePathInternal(Vector2Int destination)
        {
            if (activeIndex < 0)
                return Array.Empty<Vector2Int>();
            Actor actor = actors[activeIndex];
            if (destination == actor.Location || !terrain.CanEnter(destination) || Occupant(destination) != null
                || Mathf.Abs(destination.x - actor.Location.x) + Mathf.Abs(destination.y - actor.Location.y) > actor.MoveRemaining)
                return Array.Empty<Vector2Int>();

            Vector2Int[] path = FindOriginalPath(actor, destination);
            return path.Length - 1 <= actor.MoveRemaining ? path : Array.Empty<Vector2Int>();
        }

        // EMMobaWarChessMap.MakeOne searches by the original integer staggered-grid heuristic.
        // Tile costs remain zero. Ties keep right, left, up, down insertion order.
        private Vector2Int[] FindOriginalPath(Actor actor, Vector2Int destination, bool allowOccupiedGoal = false,
            bool blockedPreview = false)
        {
            var open = new List<Vector2Int> { actor.Location };
            var visited = new bool[terrain.Width * terrain.Height];
            var parents = new Vector2Int[visited.Length];
            visited[terrain.Index(actor.Location)] = true;
            while (open.Count > 0)
            {
                int best = 0;
                for (int index = 1; index < open.Count; index++)
                    if (DistanceScore(open[index], destination) < DistanceScore(open[best], destination))
                        best = index;
                Vector2Int current = open[best];
                open.RemoveAt(best);
                foreach (Vector2Int direction in Steps)
                {
                    Vector2Int next = current + direction;
                    bool previewEnd = blockedPreview && next == destination;
                    if (!previewEnd && !terrain.CanEnter(next))
                        continue;
                    int index = terrain.Index(next);
                    if (visited[index])
                        continue;
                    Actor occupant = Occupant(next);
                    if (occupant != null && !previewEnd && (blockedPreview ||
                        occupant.Side != actor.Side && (!allowOccupiedGoal || next != destination)))
                        continue;

                    visited[index] = true;
                    parents[index] = current;
                    if (next == destination)
                    {
                        var route = new List<Vector2Int> { destination };
                        while (next != actor.Location)
                        {
                            next = parents[terrain.Index(next)];
                            route.Add(next);
                        }
                        route.Reverse();
                        return route.ToArray();
                    }
                    open.Add(next);
                }
            }
            return Array.Empty<Vector2Int>();
        }

        private Actor Occupant(Vector2Int cell)
        {
            foreach (Actor actor in actors)
                if (actor.IsAlive && actor.Location == cell)
                    return actor;
            return null;
        }

        private static int DistanceScore(Vector2Int from, Vector2Int to)
        {
            int x = 10 * (from.x - to.x);
            int y = 10 * (from.y - to.y) + 5 * (from.x % 2 - to.x % 2);
            return (int)Mathf.Sqrt(x * x + y * y);
        }

        private sealed class Actor
        {
            internal readonly LegacyCareerChessParticipant Participant;
            internal readonly int Side;
            internal Vector2Int Location;
            internal Vector2Int TurnOrigin;
            internal float Action;
            internal int? TalentReset;
            internal bool TalentMoveLocked, WantsRetreat;
            internal float ActionSpeed;
            internal int Level;
            internal float Health;
            internal float MaximumHealth;
            internal float Spirit;
            internal float Stress;
            internal int SkillSpiritSpent;
            internal int Kills;
            internal int Assists;
            internal float DamageDealt;
            internal float DamageTaken;
            internal float GainedExperience;
            internal float Gold;
            internal readonly HashSet<Actor> Attackers = new HashSet<Actor>();
            internal Actor LastAttacker;
            internal bool IsAlive => Health > 0;
            internal int MoveRemaining;
            internal int TurnsTaken;
            internal int SafeRounds = RetreatSafeRounds;
            internal int ResetTurns;
            internal float ResetValue;

            private readonly bool goldBonuses;

            internal float BaseAbility(int ability, int level)
            {
                var stats = Participant.Combat;
                return stats.Ability(ability, level) + (goldBonuses ? stats.EarnedBonus(ability, Gold) : 0);
            }

            internal Actor(LegacyCareerChessParticipant participant, int side, Vector2Int position,
                float action, float[] resetBuff, bool goldBonuses)
            {
                this.goldBonuses = goldBonuses;
                Participant = participant;
                Side = side;
                Location = position;
                Action = action;
                ActionSpeed = participant.ActionSpeed;
                Level = participant.Combat?.HeroLevel ?? 0;
                MaximumHealth = participant.Combat?.MaximumHealth ?? participant.Health;
                Health = Mathf.Min(participant.Health, MaximumHealth);
                Spirit = participant.Spirit;
                Stress = participant.Stress;
                if (resetBuff.Length > 0)
                {
                    ResetTurns = resetBuff.Length;
                    ResetValue = resetBuff[0];
                }
            }
        }
    }
}
