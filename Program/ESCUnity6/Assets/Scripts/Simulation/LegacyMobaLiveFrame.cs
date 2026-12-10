using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using LanePlan = ESportsClub.Club.LegacyOpeningMobaTactics.LanePlan;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Simulation
{
    internal sealed class LegacyMobaPlayback
    {
        private const int TacticsCooldownSeconds = 300;
        private readonly int[] instructions;
        private bool tacticsRefreshPending;
        private double? finishTransitionAt;

        internal LegacyMobaPlayback(LegacyOpeningMobaMatchInput.Side player)
        {
            instructions = player.CopyLiveInstructions();
            Instructions = Array.AsReadOnly(instructions);
            CustomLanes = player.CustomLanes;
        }

        internal int Speed { get; private set; } = 1;
        internal bool Paused { get; private set; }
        internal bool FastForward { get; private set; }
        internal bool TacticsOpen { get; private set; }
        internal bool TacticsChanged { get; private set; }
        internal LegacyOpeningMobaReplay Recording { get; set; }
        internal IReadOnlyList<int> Instructions { get; }
        internal LanePlan CustomLanes { get; private set; }
        private int nextTacticsSeconds;

        // MobaGame.TickWaitTime divides the original one-second interval by 2^speed.
        internal float SecondsPerTick => 1f / (1 << Speed);
        internal void TogglePause() => Paused = !Paused;
        internal void CycleSpeed() => Speed = Speed % 4 + 1;
        internal bool FinishTransitionOpen => finishTransitionAt.HasValue;
        internal double FinishTransitionElapsed => finishTransitionAt is double started ? Time.unscaledTimeAsDouble - started : 0;
        internal bool FinishTransitionSettled { get; private set; }

        internal bool TryOpenFinishTransition()
        {
            if (FastForward || TacticsOpen || FinishTransitionOpen)
                return false;
            finishTransitionAt = Time.unscaledTimeAsDouble;
            return true;
        }

        internal void AdvanceFinishTransition()
        {
            if (!FastForward && FinishTransitionOpen && FinishTransitionElapsed >= 1)
                Finish();
        }

        internal void SettleFinishTransition() => FinishTransitionSettled = true;

        internal void Finish()
        {
            Paused = false;
            FastForward = true;
        }

        internal int TacticsCooldownAt(int gameSeconds) => Math.Max(0, nextTacticsSeconds - gameSeconds);

        internal bool TryOpenTactics(int gameSeconds)
        {
            if (TacticsOpen || FastForward || FinishTransitionOpen || TacticsCooldownAt(gameSeconds) > 0)
                return false;

            // The original cooldown is five game minutes, starting at the tick where the dialog opens.
            nextTacticsSeconds = gameSeconds + TacticsCooldownSeconds;
            TacticsOpen = true;
            Paused = true;
            return true;
        }

        internal bool CloseTactics(int[] selectedInstructions, LanePlan customLanes)
        {
            if (!TacticsOpen)
                return false;
            bool changed = selectedInstructions != null &&
                (!instructions.SequenceEqual(selectedInstructions) || !CustomLanes.Equals(customLanes));
            if (changed)
            {
                Array.Copy(selectedInstructions, instructions, instructions.Length);
                CustomLanes = customLanes;
                TacticsChanged = true;
            }

            // Cancel restores the values and runs the same original ChangeStrategy(false) as confirmation.
            tacticsRefreshPending = true;
            TacticsOpen = false;
            Paused = false;
            return changed;
        }

        internal bool ConsumeTacticsRefresh()
        {
            bool pending = tacticsRefreshPending;
            tacticsRefreshPending = false;
            return pending;
        }
    }

    internal sealed class LegacyMobaLiveFrame
    {
        internal readonly struct Player
        {
            internal readonly Vector2Int Position;
            internal readonly float Health;
            internal readonly int Kills, Deaths, Assists, LastHits, Level, RespawnSeconds;
            internal readonly float Gold, DamageDealt, DamageTaken;
            internal readonly HeroValue HitPoints, Attack;

            internal Player(LegacyMobaHeroActor hero)
            {
                Position = hero.Position;
                Health = hero.CurrentHealth / hero.MaximumHealth;
                RespawnSeconds = hero.RespawnSeconds;
                (Kills, Deaths, Assists, LastHits) = (hero.Kills, hero.Deaths, hero.Assists, hero.LastHits);
                (Gold, DamageDealt, DamageTaken, Level) = (hero.Gold, hero.DamageDealt, hero.DamageTaken, hero.ChampionLevel);
                var stats = hero.SpectatorStats;
                HitPoints = new HeroValue(stats.BaseHealth, stats.GoldHealth, stats.MonsterHealth);
                Attack = new HeroValue(stats.BaseAttack, stats.GoldAttack, stats.MonsterAttack);
            }
        }

        internal readonly struct HeroValue
        {
            internal readonly float Base, Economy, Monster;
            internal float Total => Base + Economy + Monster;

            internal HeroValue(float basis, float economy, float monster) =>
                (Base, Economy, Monster) = (basis, economy, monster);
        }

        internal readonly struct Marker
        {
            internal readonly Vector2Int Position;
            internal readonly int Side;
            internal readonly float Health;

            internal Marker((int X, int Y) position, int side, LegacyMobaCombatActor actor)
                : this(new Vector2Int(position.X, position.Y), side,
                    actor.IsDead ? 0f : actor.CurrentHealth / actor.MaximumHealth) { }

            internal Marker(Vector2Int position, int side, float health) =>
                (Position, Side, Health) = (position, side, health);
        }

        internal readonly struct Encounter
        {
            internal readonly LegacyMobaEventType Type;
            internal readonly LegacyMobaLane Lane;
            internal readonly int Side, ScheduledSeconds;
            internal readonly bool Finished;

            internal Encounter(LegacyMobaScheduledEvent encounter, bool finished) =>
                (Type, Lane, Side, ScheduledSeconds, Finished) =
                (encounter.Type, encounter.Lane, encounter.AttackingSide, encounter.ScheduledSeconds, finished);
        }

        private static readonly LegacyMobaTowerType[] TowerTypes = LegacyMobaBalance.Towers
            .Select(balance => balance.Type).ToArray();
        private static readonly LegacyMobaMonsterType[] MonsterTypes = LegacyMobaBalance.Monsters
            .Select(balance => balance.Type).ToArray();

        internal readonly LegacyMobaMap Map;
        internal readonly int GameSeconds;
        internal readonly LegacyMobaEventPhase Phase;
        internal readonly Encounter? ActiveEncounter;
        internal readonly IReadOnlyList<Player> Players;
        internal readonly IReadOnlyList<Marker> Towers, Monsters, Waves;
        internal readonly Totals Blue, Red;
        internal readonly float BlueGold, RedGold;

        internal readonly LegacyMobaSpectatorTimeline.Snapshot Economy;

        internal LegacyMobaLiveFrame(LegacyMobaNativeRuntime runtime, Totals blue, Totals red,
            LegacyMobaSpectatorTimeline.Snapshot economy = null)
        {
            var match = runtime.Match;
            var world = match.Battlefield;
            Economy = economy;
            Map = world.Map;
            GameSeconds = match.Clock.GameSeconds;
            Phase = match.Events.Phase;
            if (match.Events.ActiveEvent is { } active)
                ActiveEncounter = new Encounter(active, match.Events.ActiveEventFinished);
            (Blue, Red) = (blue, red);
            (BlueGold, RedGold) = (runtime.GetSide(0).Gold, runtime.GetSide(1).Gold);

            var players = new List<Player>(10);
            var towers = new List<Marker>(2 * TowerTypes.Length);
            var monsters = new List<Marker>(2 * MonsterTypes.Length);
            for (int side = 0; side < 2; side++)
            {
                foreach (LegacyMobaHeroActor hero in world.GetPlayers(side))
                    players.Add(new Player(hero));
                foreach (var type in TowerTypes)
                {
                    var tower = world.GetTower(side, type);
                    towers.Add(new Marker(tower.Position, side, tower));
                }
                foreach (var type in MonsterTypes)
                {
                    var monster = world.GetMonster(side, type);
                    monsters.Add(new Marker(monster.Position, side, monster));
                }
            }
            Players = players.AsReadOnly();
            Towers = towers.AsReadOnly();
            Monsters = monsters.AsReadOnly();
            Waves = world.Waves.Where(wave => !wave.IsDead)
                .Select(wave => new Marker(wave.Position, wave.Side, wave.CurrentHealth / wave.MaximumHealth)).ToList().AsReadOnly();
        }
    }
}
