using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using BattleEffect = ESportsClub.Club.LegacyOpeningSave.BattleEffect;
using UnityEngine;
using LanePlan = ESportsClub.Club.LegacyOpeningMobaTactics.LanePlan;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Simulation
{
    internal sealed class LegacyMobaPlayback
    {
        internal const int TacticsCooldownSeconds = 300;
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
        internal LegacyOpeningMobaTactics.LiveChange LastChange { get; private set; }
        internal event Action OrdersRecorded;
        internal event Action SpectatorPaused;
        internal LegacyOpeningMobaReplay Recording { get; set; }
        internal bool ManualBattles { get; set; }
        internal LegacyOpeningMobaReplay.Decision PendingBattle { get; set; }
        internal bool ReviewingBattle { get; set; }
        internal int PausedBattleHit { get; set; }
        internal int PinnedBattlePlayer { get; set; }
        internal BattleEffect PinnedBattleEffect { get; set; }

        internal void PinPendingPlayer(int player)
        {
            if (!BattleOpen || BattleIndex >= 0 || player == PinnedBattlePlayer)
                return;
            PinnedBattlePlayer = player;
            SpectatorPaused?.Invoke();
        }

        internal void SaveBattlePosition(int hit, int player = 0, BattleEffect effect = BattleEffect.None)
        {
            if (!ReviewingBattle || hit == PausedBattleHit && player == PinnedBattlePlayer && effect == PinnedBattleEffect)
                return;
            PausedBattleHit = hit;
            PinnedBattlePlayer = player;
            PinnedBattleEffect = effect;
            SpectatorPaused?.Invoke();
        }

        internal bool BattleOpen { get; private set; }
        internal int BattleIndex { get; private set; }
        internal event Action<LegacyMobaNativeRuntime.Battle> BattleRequested;

        internal void RequestBattle(LegacyMobaNativeRuntime.Battle battle)
        {
            bool restoring = PendingBattle.tick != 0;
            if (restoring && !PendingBattle.Matches(battle, pending: true))
                throw new InvalidOperationException("The unissued order belongs to another battle.");
            if (!restoring)
            {
                var draft = battle.Identity;
                draft.index = -1;
                PendingBattle = draft;
            }
            BattleIndex = -1;
            BattleOpen = true;
            BattleRequested(battle);
            // Save the preceding complete tick and the next, as yet unresolved, choice.
            if (!restoring)
                SpectatorPaused?.Invoke();
        }

        internal void PreviewBattle(int index, LegacyMobaBattleOptionKind kind)
        {
            if (!BattleOpen || BattleIndex >= 0 || PendingBattle.index == index)
                return;
            var draft = PendingBattle;
            draft.index = index;
            draft.kind = kind;
            PendingBattle = draft;
            SpectatorPaused?.Invoke();
        }

        internal void ChooseBattle(int index)
        {
            if (BattleOpen && BattleIndex < 0 && PendingBattle.index == index)
                BattleIndex = index;
        }

        internal void CompleteBattle()
        {
            BattleOpen = false;
            PendingBattle = default;
            PinnedBattlePlayer = 0;
            PinnedBattleEffect = BattleEffect.None;
            Paused = ReviewingBattle = true;
            OrdersRecorded?.Invoke();
        }

        internal void ContinueAfterBattle()
        {
            if (!ReviewingBattle)
                return;
            PausedBattleHit = 0;
            PinnedBattlePlayer = 0;
            PinnedBattleEffect = BattleEffect.None;
            Paused = ReviewingBattle = false;
            SpectatorPaused?.Invoke();
        }
        internal IReadOnlyList<int> Instructions { get; }
        internal LanePlan CustomLanes { get; private set; }
        private int nextTacticsSeconds;

        // MobaGame.TickWaitTime divides the original one-second interval by 2^speed.
        internal float SecondsPerTick => 1f / (1 << Speed);
        internal void TogglePause()
        {
            Paused = !Paused;
            if (Paused)
                SpectatorPaused?.Invoke();
        }
        internal void CycleSpeed() => Speed = Speed % 4 + 1;
        internal bool FinishTransitionOpen => finishTransitionAt.HasValue;
        internal double FinishTransitionElapsed => finishTransitionAt is double started ? Time.unscaledTimeAsDouble - started : 0;
        internal bool FinishTransitionSettled { get; private set; }

        internal bool TryOpenFinishTransition()
        {
            if (FastForward || TacticsOpen || BattleOpen || ReviewingBattle || FinishTransitionOpen)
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
            if (TacticsOpen || BattleOpen || ReviewingBattle || FastForward || FinishTransitionOpen || TacticsCooldownAt(gameSeconds) > 0)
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
            // Apply the whole set or treat it like a cancellation. A truncated edit
            // must not combine a new lane plan with the previous instructions.
            LastChange = LegacyOpeningMobaTactics.LiveChange.Compare(instructions, CustomLanes, selectedInstructions, customLanes);
            bool changed = LastChange != null;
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
            if (Recording != null)
            {
                // Save before the next frame, even if the manager pauses again immediately.
                Recording.RecordOrders((nextTacticsSeconds - TacticsCooldownSeconds) / LegacyMobaMatchClock.SecondsPerTick, this);
                OrdersRecorded?.Invoke();
            }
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
            internal readonly float Health, CurrentHealth, MaximumHealth;
            internal readonly int Kills, Deaths, Assists, LastHits, Level, RespawnSeconds;
            internal readonly float Gold, DamageDealt, DamageTaken;
            internal readonly HeroValue HitPoints, Attack;

            internal readonly bool Recalling, Consuming;

            internal Player(LegacyMobaHeroActor hero, bool recalling, bool consuming)
            {
                Recalling = recalling;
                Consuming = consuming;
                Position = hero.Position;
                CurrentHealth = hero.CurrentHealth;
                MaximumHealth = hero.MaximumHealth;
                Health = CurrentHealth / MaximumHealth;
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

            // The live list drops dead waves and reuses their slots. Keep the identity
            // of each spawn when finding its last rendered position, including replays.
            internal readonly (int Spawn, int Side, LegacyMobaLane Lane) WaveKey;

            internal Marker(LegacyMobaLaneCreeps.Wave wave)
                : this(wave.Position, wave.Side, wave.CurrentHealth / wave.MaximumHealth) =>
                WaveKey = (wave.SpawnGameSeconds, wave.Side, wave.Lane);

            internal Marker((int X, int Y) position, int side, LegacyMobaCombatActor actor)
                : this(new Vector2Int(position.X, position.Y), side,
                    actor.IsDead ? 0f : actor.CurrentHealth / actor.MaximumHealth) { }

            internal Marker(Vector2Int position, int side, float health)
            {
                (Position, Side, Health) = (position, side, health);
                WaveKey = default;
            }
        }

        // Derived from the native battle, including fractional shared XP. Do not
        // infer rewards from whole-tick deltas, which also contain ordinary farming.
        internal sealed class BattleResult
        {
            internal int Winner = -1, Withdrawal = -1;
            internal readonly float[] Experience = new float[5];
            internal readonly int[] Gold = new int[5];
            internal LegacyMobaBattleOption Choice, Response;
            internal LegacyMobaNativeRuntime.EscapeOdds? RetreatOdds;
            internal int RetreatRounds;
            internal readonly List<Strike> Hits = new();
            internal LegacyMobaOriginalBattleRules.EntryEffects[] Effects;

            internal bool HasEffect(int slot, BattleEffect effect, int hit)
            {
                // Zero is the report, including withdrawals with no strikes. Only entry effects survive.
                if (hit < 0 || hit > Hits.Count || slot < 0 || slot >= Effects.Length || Effects[slot] == null)
                    return false;
                return effect switch
                {
                    BattleEffect.Hit => hit > 0 && (Hits[hit - 1].Attacker == slot || Hits[hit - 1].Target == slot),
                    BattleEffect.Equipment => Effects[slot].Equipment != 0,
                    BattleEffect.StrongPeriod => Effects[slot].StrongPeriod > 0,
                    BattleEffect.FirstTrait => Effects[slot].Traits.Length > 0,
                    BattleEffect.SecondTrait => Effects[slot].Traits.Length > 1,
                    BattleEffect.Economy or BattleEffect.Matchups or BattleEffect.Team => true,
                    _ => false
                };
            }

            internal enum Impact { Normal, AttackerCountered, DefenderCountered }
            internal (float Health, float Max, int Level)[] Opening;

            internal static (float Health, float Max, int Level)[] CapturePlayers(LegacyMobaHeroActor[][] teams)
            {
                var players = new (float, float, int)[10];
                foreach (var team in teams)
                    foreach (var hero in team)
                        players[Slot(hero)] = (hero.CurrentHealth, hero.MaximumHealth, hero.ChampionLevel);
                return players;
            }
            // Copy values after the kill rewards. A level-up can heal every surviving ally.
            // These frames are rebuilt from the decision stream, never serialized as match input.
            internal readonly struct Strike
            {
                internal readonly int Round, Attacker, Target, Damage;
                internal readonly bool Killed;
                internal readonly LegacyMobaAttackModifiers Attack;
                internal readonly LegacyMobaDefenseModifiers Defense;
                internal readonly (float Health, float Max, int Level)[] Players;

                internal readonly Impact Contact;

                internal Strike(LegacyMobaBattleHit hit, int completed, LegacyMobaHeroActor[][] teams,
                    LegacyMobaOriginalBattleRules rules)
                {
                    Round = hit.GankInitiative ? 0 : completed + 1;
                    Attacker = Slot(hit.Attacker);
                    Target = Slot(hit.Target);
                    Damage = (int)hit.ReceivedDamage;
                    Killed = hit.Target.IsDead;
                    Attack = hit.Attack;
                    Defense = hit.Defense;
                    Players = CapturePlayers(teams);
                    // UIMobaSimBattle tests the attacker's disadvantage first. Damage also
                    // includes equipment and traits and cannot identify a skill counter.
                    Contact = rules.IsSkillRestrained(hit.Attacker, hit.Target) ? Impact.AttackerCountered :
                        rules.IsSkillRestrained(hit.Target, hit.Attacker) ? Impact.DefenderCountered : Impact.Normal;
                }
            }

            internal void RecordReward(LegacyMobaFighter hero, float experience, int gold)
            {
                if (hero.Side != 0)
                    return;
                Experience[(int)hero.Role] += experience;
                Gold[(int)hero.Role] += gold;
            }

            private static int Slot(LegacyMobaFighter hero) => hero.Side * 5 + (int)hero.Role;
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
        internal readonly int GameSeconds, ResumeTick;
        internal readonly LegacyOpeningMobaTactics.LiveChange ReplayChange;
        internal readonly LegacyMobaEventPhase Phase;
        internal readonly Encounter? ActiveEncounter;
        internal readonly LegacyOpeningMobaReplay.Decision? BattleOrder;
        internal readonly BattleResult Battle;
        internal readonly IReadOnlyList<Player> Players;
        internal readonly IReadOnlyList<Marker> Towers, Monsters, Waves;
        internal readonly Totals Blue, Red;
        internal readonly float BlueGold, RedGold;

        internal readonly LegacyMobaSpectatorTimeline.Snapshot Economy;

        internal LegacyMobaLiveFrame(LegacyMobaNativeRuntime runtime, Totals blue, Totals red,
            LegacyMobaSpectatorTimeline.Snapshot economy = null, LegacyOpeningMobaTactics.LiveChange replayChange = null)
        {
            var match = runtime.Match;
            var world = match.Battlefield;
            Economy = economy;
            ReplayChange = replayChange;
            Map = world.Map;
            GameSeconds = match.Clock.GameSeconds;
            if (runtime.LastDecision.tick == match.Clock.TickCount)
                (BattleOrder, Battle) = (runtime.LastDecision, runtime.LastBattle);
            // An end transition can keep the terminal frame visible before settlement.
            ResumeTick = match.Clock.Result.HasValue ? 0 : match.Clock.TickCount;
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
                    players.Add(new Player(hero, runtime.ChannelingRecall(hero), runtime.IsConsuming(hero)));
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
                .Select(wave => new Marker(wave)).ToList().AsReadOnly();
        }
    }
}
