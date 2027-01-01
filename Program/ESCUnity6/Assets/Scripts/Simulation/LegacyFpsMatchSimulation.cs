using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyFpsMatchSimulation
    {
        public const int RegulationRounds = 30;
        public const int OvertimeRounds = 6;
        public const int RoundDurationTicks = 230;
        public const int BombDurationTicks = 80;
        internal const LegacyFpsRulesVersion CurrentRules = LegacyFpsRulesVersion.V19;
        private const int PlantTicks = 4;
        private const int BombEvacuationTicks = 20;
        private const int BombSafetyDistanceSquared = 10 * 10;
        public const int MaxMoney = 16000;
        public const int MaxHealth = 100;

        private static readonly int[] LossRewards = { 1400, 1900, 2400, 2900, 3400 };
        private static readonly float[] BodyMultipliers = { 1.25f, 1f, 1f, 0.75f, 0.5f, 0.5f };
        // The original CfgWeapon rows used by the starting loadout and existing automatic buy behavior.
        private static readonly Weapon Usp = new Weapon("USP", 35, 353, 0.505f, 0.91f, 200);
        private static readonly Weapon Glock = new Weapon("Glock18", 28, 400, 0.47f, 0.90f, 200);
        private static readonly Weapon M4A1 = new Weapon("M4A1", 33, 600, 0.70f, 0.97f, 3100);
        private static readonly Weapon Ak47 = new Weapon("AK47", 36, 600, 0.775f, 0.98f, 2700);

        private readonly LegacyFpsRulesVersion rules;
        private readonly Random random;
        private readonly Player[][] teams = { new Player[5], new Player[5] };
        private readonly Player[] reactionOrder = new Player[10];
        private readonly string[] tacticNames = new string[2];
        private readonly LegacyFpsBattlefield.Tactic[,] tactics = new LegacyFpsBattlefield.Tactic[2, 2];
        private readonly int[] score = new int[2];
        private readonly int[] stageScore = new int[2];
        private readonly int[] lossStreak = new int[2];
        private readonly int[] startingEquipment = new int[2];
        private LegacyFpsStartingUtility[,] startingUtility;
        private readonly int[] roundKills = new int[2];
        private readonly float[] previousTacticCost = new float[2];
        private readonly List<LegacyFpsRoundResult> rounds = new List<LegacyFpsRoundResult>();
        private readonly List<LegacyFpsMatchEvent> events = new List<LegacyFpsMatchEvent>(16);

        private int stageRound;
        private int overtime;
        private int defenseSide;
        private int roundTick;
        private int ratingTickCount;
        private int roundTime;
        private int bombTime;
        private bool roundEnded;
        private bool bombPlanted;
        private bool bombDefused;
        private bool defenseRetaking;
        private Vector2Int bombPosition;
        private List<Vector2Int> bombCover;
        private Vector2Int plantTarget;
        private Player carrier;
        private Player defuser;
        private Player planter;
        private int plantProgress;
        private int defuseProgress;
        private int? winner;

        public LegacyFpsBattlefield Battlefield { get; }
        public IReadOnlyList<LegacyFpsRoundResult> Rounds { get; }
        private int OffenseSide => 1 - defenseSide;
        private int StageLength => overtime == 0 ? RegulationRounds : OvertimeRounds;

        public LegacyFpsMatchSimulation(LegacyFpsMatchInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            rules = input.Rules;
            Battlefield = new LegacyFpsBattlefield(input.MapId);
            random = CreateRandom(input.Seed, rules);
            forceBuyTendencies = new[] { input.FirstForceBuyTendency, input.SecondForceBuyTendency };
            defenseSide = input.FirstOnDefense ? 0 : 1;
            if (input.IncludesKnifeRound)
            {
                var knifeRound = new LegacyFpsKnifeRound(random);
                if (knifeRound.WinnerSide == 1 && knifeRound.FirstOnDefense != input.FirstOnDefense)
                    throw new ArgumentException("The FPS starting side disagrees with the knife-round winner's choice.", nameof(input));
            }
            Rounds = rounds.AsReadOnly();
            TacticCommands = tacticCommands.AsReadOnly();
            tactics[0, 0] = Battlefield.GetTactic(true, input.FirstDefenseTacticId);
            tactics[0, 1] = Battlefield.GetTactic(false, input.FirstOffenseTacticId);
            tactics[1, 0] = Battlefield.GetTactic(true, input.SecondDefenseTacticId);
            tactics[1, 1] = Battlefield.GetTactic(false, input.SecondOffenseTacticId);
            InitializeTacticPower(input);

            for (int slot = 0; slot < 5; slot++)
            {
                teams[0][slot] = new Player(input.First[slot], 0, slot);
                teams[1][slot] = new Player(input.Second[slot], 1, slot);
                reactionOrder[slot] = teams[0][slot];
                reactionOrder[5 + slot] = teams[1][slot];
            }
            StartRound(true);
        }

        public void AdvanceTick()
        {
            if (winner.HasValue)
                return;

            ElapsedTicks++;
            events.Clear();
            if (ElapsedTicks == 1)
                ApplyOpeningRoundPlans();
            if (roundEnded)
                AdvanceRound();

            // After deferred buys and transfers, before any throw or death. Replays rebuild this per round.
            if (roundTick == 0)
            {
                startingUtility = new LegacyFpsStartingUtility[teams.Length, teams[0].Length];
                foreach (Player player in reactionOrder)
                    startingUtility[player.Side, player.Slot] = new LegacyFpsStartingUtility(
                        player.Flashbangs, player.Grenade, player.Smoke);
            }
            roundTick++;
            if (bombPlanted)
                bombTime--;
            else
                roundTime--;

            if (ResolveRound())
                return;

            UpdateCarrier();
            if (bombPlanted && rules < LegacyFpsRulesVersion.V18)
                UpdateRetake();

            // CSGame advances behavior for every eligible player before advancing combat.
            Array.Sort(reactionOrder, CompareReactions);
            if (rules >= LegacyFpsRulesVersion.V15 && roundTick == 1)
            {
                // CSGame clears the map after buying. The first behavior task places each player at spawn.
                droppedPrimaryWeapons.Clear();
                var defenseSpawns = Battlefield.GetSpawns(true);
                var offenseSpawns = Battlefield.GetSpawns(false);
                foreach (Player player in reactionOrder)
                {
                    var spawns = player.Side == defenseSide ? defenseSpawns : offenseSpawns;
                    player.Position = spawns[Roll(0, spawns.Count, "CSMap.GetRandomSpawnTile", player)];
                    player.Destination = player.Position;
                    if (rules >= LegacyFpsRulesVersion.V18)
                    {
                        player.Moving = false;
                        // RoundInit completes on the spawn tick. MoveTactic
                        // selects its first action before Move's first update.
                        SelectTacticOrder(player);
                    }
                }
                ratingTickCount++;
                return;
            }
            foreach (Player player in reactionOrder)
                if (player.IsAlive)
                {
                    // In the original parallel tree SearchWeapon inspects the
                    // neighborhood before Move commits the queued step.
                    if (rules >= LegacyFpsRulesVersion.V18)
                        SearchGroundWeapons(player);
                    AdvancePlayer(player);
                    if (rules >= LegacyFpsRulesVersion.V7)
                    {
                        if (rules < LegacyFpsRulesVersion.V18)
                            SearchGroundWeapons(player);
                        if (player.StimulationCooldown > 0)
                            player.StimulationCooldown--;
                    }
                }
            foreach (Player player in reactionOrder)
                if (player.IsAlive)
                {
                    if (rules >= LegacyFpsRulesVersion.V15)
                        player.Target = SelectCombatTarget(player);
#if UNITY_EDITOR
                    OpeningOrder?.Invoke(roundTick, player.Side, player.Slot, $"combat-{player.Target?.Slot ?? -1}");
#endif
                    if (player.Target is { IsAlive: true } target)
                        Fire(player, target);
                }
            ratingTickCount++;
        }

        // Custom gifts come from the executed receipt on the plan tick, not from a purchase event.
        internal bool HasHistoryEvent => events.Exists(entry => entry.IsBombEvent ||
            entry.Kind is LegacyFpsMatchEventKind.Kill or LegacyFpsMatchEventKind.WeaponPickedUp or
                LegacyFpsMatchEventKind.WeaponTransferred or LegacyFpsMatchEventKind.UtilityLanded ||
            entry.Kind == LegacyFpsMatchEventKind.TacticApplied && entry.Plan.BuyMode == LegacyFpsBuyMode.Custom);

        public LegacyFpsMatchFrame Capture()
        {
            var players = new LegacyFpsPlayerFrame[10];
            for (int side = 0; side < teams.Length; side++)
                foreach (Player player in teams[side])
                    players[5 * side + player.Slot] = CapturePlayer(player);

            return new LegacyFpsMatchFrame(rounds.Count + (roundEnded ? 0 : 1), roundTick,
                roundTime, bombPlanted ? bombTime : roundTime, score[0], score[1], overtime, defenseSide == 0,
                bombPlanted, bombPosition.x, bombPosition.y, winner, rounds.Count == 0 ? null : rounds[rounds.Count - 1],
                players, events.ToArray(), tacticNames[0], tacticNames[1], CaptureBombAction(), receipts[0], receipts[1]);
        }

        private LegacyFpsBombAction? CaptureBombAction()
        {
            if (rules == LegacyFpsRulesVersion.V1 || roundEnded)
                return null;
            if (bombPlanted)
            {
                return !bombDefused && defuseProgress > 0 && defuser is { IsAlive: true } && defuser.Position == bombPosition
                    ? new LegacyFpsBombAction(LegacyFpsBombActionKind.Defuse, defuser.Side, defuser.Slot, defuseProgress, DefuseTicks(defuser))
                    : null;
            }
            if (rules >= LegacyFpsRulesVersion.V18)
            {
                Player leading = null;
                foreach (Player player in teams[OffenseSide])
                    if (player.IsAlive && player.Position == player.PlantTarget && player.PlantProgress > 0 &&
                        (leading == null || player.PlantProgress > leading.PlantProgress))
                        leading = player;
                return leading == null ? null : new LegacyFpsBombAction(LegacyFpsBombActionKind.Plant,
                    leading.Side, leading.Slot, leading.PlantProgress, PlantTicks);
            }
            return plantProgress > 0 && carrier is { IsAlive: true } && carrier.Position == plantTarget
                ? new LegacyFpsBombAction(LegacyFpsBombActionKind.Plant, carrier.Side, carrier.Slot, plantProgress, PlantTicks)
                : null;
        }

        private static int DefuseTicks(Player player) => player.DefuseKit ? 6 : 11;

        private LegacyFpsPlayerFrame CapturePlayer(Player player)
        {
            bool hasArmor = player.IsAlive && player.Armor > 0;
            bool hasKit = player.IsAlive && player.DefuseKit;
            int equipment = player.IsAlive ? EquipmentValue(player) : 0;

            return new LegacyFpsPlayerFrame(player.Side, player.Slot, player.Starter, player.Position.x, player.Position.y,
                Mathf.CeilToInt(player.Health), player.Money, player.Kills, player.Deaths, player.Assists,
                player.IsAlive && player.Weapon.Price > 0 ? player.Weapon.Name : "",
                player.IsAlive ? player.Secondary.Name : "", hasArmor ? Mathf.CeilToInt(player.Armor) : 0,
                hasArmor && player.Helmet, hasKit, player.RoundSpend, player.TotalSpend, equipment, player.Shots, player.Hits,
                player.AwpShots, player.AwpHits, player.Headshots, player.HeadshotKills, player.Damage, GetOriginalRating(player),
                player.IsAlive ? player.Flashbangs : 0, player.IsAlive && player.Grenade, player.IsAlive && player.Smoke,
                player.Facing.x, player.Facing.y, player.IsAlive ? Mathf.CeilToInt(player.ArmorStat) : 0,
                player.IsAlive && player.Target != null && CanAttack(player, player.Target), player.TacticAim);
        }

        private static int EquipmentValue(Player player)
        {
            int equipment = player.Secondary.Price + player.Weapon.Price;
            if (player.Armor > 0)
                equipment += player.Helmet ? 1000 : 650;
            if (player.DefuseKit)
                equipment += 400;
            if (player.Flashbangs != 0)
                equipment += player.Flashbangs * LegacyFpsEquipmentDraft.Item(LegacyFpsEquipmentDraft.Flash).price;
            if (player.Grenade)
                equipment += LegacyFpsEquipmentDraft.Item(LegacyFpsEquipmentDraft.Grenade).price;
            if (player.Smoke)
                equipment += LegacyFpsEquipmentDraft.Item(LegacyFpsEquipmentDraft.Smoke).price;
            return equipment;
        }

        private float GetOriginalRating(Player player)
        {
            // Despite its original field name (_roundCount), the denominator advances at round start and after each live tick.
            // V1 rounded each ratio to single precision before the weighted sum. Without explicit
            // conversions the Win64 JIT can keep the first division at higher precision than the editor.
            double time = ratingTickCount;
            float killRating = (float)(player.Kills / time);
            float survivalRating = (float)((time - player.RatingDeaths) / time);
            float multikillRating = (float)(player.CompletedRoundKillSquares / time);
            return (float)((killRating + (double)0.7f * survivalRating + multikillRating) / 2.7f);
        }

        private void AdvanceRound()
        {
            // CSGame.OverTimeGameInit retains the current sides, resetting the stage scores and economy.
            bool newStage = stageRound == StageLength;
            bool changeSides = !newStage && stageRound == StageLength / 2;
            if (newStage)
            {
                overtime++;
                stageRound = 0;
                Array.Clear(stageScore, 0, stageScore.Length);
                Array.Clear(lossStreak, 0, lossStreak.Length);
            }
            if (changeSides)
                defenseSide = OffenseSide;
            StartRound(newStage || changeSides);
        }

        private void StartRound(bool resetEconomy)
        {
            receipts[0] = receipts[1] = null;
            droppedPrimaryWeapons.Clear();
            roundHadKill = false;
            roundTick = 0;
            roundTime = RoundDurationTicks;
            bombTime = BombDurationTicks;
            roundEnded = false;
            bombPlanted = false;
            bombDefused = false;
            defenseRetaking = false;
            bombPosition = new Vector2Int(-1, -1);
            bombCover = null;
            plantProgress = 0;
            defuseProgress = 0;
            carrier = null;
            defuser = null;
            planter = null;
            stageRound++;
            ratingTickCount++;
            bool deferOpeningPurchase = rules >= LegacyFpsRulesVersion.V13 && rounds.Count == 0;
            bool useTeamPurchases = rules >= LegacyFpsRulesVersion.V14 && !deferOpeningPurchase;

            for (int side = 0; side < 2; side++)
            {
                bool defense = side == defenseSide;
                IReadOnlyList<Vector2Int> spawns = Battlefield.GetSpawns(defense);
                LegacyFpsTacticCommand plan = ApplyRoundPlan(side);
                LegacyFpsBuyMode purchase = ResolvePurchaseMode(side, plan?.BuyMode ?? LegacyFpsBuyMode.Auto);
                LegacyFpsBattlefield.Tactic tactic = ResolveTactic(side, defense, plan?.TacticId);
                LegacyFpsEquipmentDraft custom = null;
                if (plan?.Equipment != null)
                {
                    custom = CaptureEquipmentDraft(side, defense, resetEconomy);
                    if (!custom.TryReplace(plan.Equipment))
                        throw new InvalidOperationException("The frozen FPS loadout no longer matches the round's inventory.");
                }
                tacticNames[side] = tactic.name;
                if (side == 0)
                    CurrentFirstTeamTacticId = tactic.id;
                if (rounds.Count == 0)
                    openingTactics[side] = tactic.id;
                UseTacticPower(side, tactic.id);
                startingEquipment[side] = 0;
                roundKills[side] = 0;
                foreach (Player player in teams[side])
                {
                    // ResetECO and GameInitWeapon remove gear but retain a
                    // survivor's numeric armor stat until a new purchase or death.
                    float retainedArmor = resetEconomy && player.IsAlive && rules >= LegacyFpsRulesVersion.V18
                        ? player.ArmorStat : 0;
                    if (resetEconomy)
                    {
                        player.Money = 800;
                        player.Health = 0;
                    }
                    if (!player.IsAlive)
                    {
                        ResetLoadout(player, defense);
                        player.ArmorStat = retainedArmor;
                    }
                    player.Health = MaxHealth;
                    if (rules < LegacyFpsRulesVersion.V15)
                        player.Position = spawns[Roll(0, spawns.Count, "CSMap.GetRandomSpawnTile", player)];
                    else if (deferOpeningPurchase)
                        player.Position = spawns[player.Slot % spawns.Count];
                    player.Orders = tactic.players[player.Slot].orders;
                    player.OrderIndex = 0;
                    player.OrderSelected = false;
                    player.WaitTicks = 0;
                    player.Path = Array.Empty<Vector2Int>();
                    player.Destination = player.Position;
                    player.PlantProgress = 0;
                    player.DefuseTask = false;
                    player.LastDefuseCheck = null;
                    player.CoverTarget = null;
                    player.SaveGunTarget = null;
                    player.EvacuationTarget = null;
                    player.StimulationTarget = null;
                    player.StimulationCooldown = 0;
                    player.GlobalStimulation = false;
                    player.Face(Vector2Int.zero);
                    player.PathIndex = 0;
                    player.Target = null;
                    player.LastTarget = null;
                    player.ShotStreak = 0;
                    player.NextShotTick = 0;
                    player.LastShotTick = 0;
                    player.RoundKills = 0;
                    // RoundInitCombat preserves the last movement flag. It still
                    // affects spawn order until Move runs in the new round.
                    if (rules < LegacyFpsRulesVersion.V18)
                        player.Moving = false;
                    Array.Clear(player.AttackerDamage, 0, player.AttackerDamage.Length);
                    if (custom != null || useTeamPurchases)
                        continue;
                    int cashBeforeBuy = player.Money;
                    if (!deferOpeningPurchase)
                        BuyRoundEquipment(player, defense, resetEconomy, purchase);
                    player.RoundSpend = cashBeforeBuy - player.Money;
                    player.TotalSpend += player.RoundSpend;
                    startingEquipment[side] += EquipmentValue(player);
                }
                if (custom != null)
                    ApplyCustomEquipment(side, defense, custom);
                else if (useTeamPurchases)
                    BuyTeamRoundEquipment(side, defense, purchase);
                if (custom != null || useTeamPurchases)
                    foreach (var player in teams[side])
                        startingEquipment[side] += EquipmentValue(player);
            }
        }

        private void UpdateCarrier()
        {
            if (bombPlanted || (carrier != null && carrier.IsAlive))
                return;

            // CSTeam.Tick walks all five players when reassigning; the last living slot is retained.
            foreach (Player player in teams[OffenseSide])
                if (player.IsAlive)
                {
                    // CSTeam.Tick assigns a site to every survivor. The last one
                    // only determines when the team must refresh these targets.
                    if (rules >= LegacyFpsRulesVersion.V18)
                    {
                        // The first assignment precedes RoundInit's spawn draw.
                        // Later rounds start from each player's last position.
                        Vector2Int from = rounds.Count == 0 && roundTick == 1 ? Vector2Int.zero : player.Position;
                        player.PlantTarget = Battlefield.NearestBombSite(from);
                    }
                    carrier = player;
                }
            if (carrier != null && carrier.IsAlive)
                plantTarget = Battlefield.NearestBombSite(carrier.Position);
            plantProgress = 0;
        }

        // Several actions use the same hotspot chooser. Record the actual branch,
        // including zero-candidate attempts that leave no random sample.
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void ObserveHotPointSource(Player player, string source)
        {
#if UNITY_EDITOR
            if (rules >= LegacyFpsRulesVersion.V7)
                OpeningOrder?.Invoke(roundTick, player.Side, player.Slot, source);
#endif
        }

        private void AdvancePlayer(Player player)
        {
            player.Moving = false;
            // Only the CT behavior tree checks CanSeeEnemy after MoveTactic.
            // Attackers keep moving until TickCombat acquires a target.
            player.Target = rules < LegacyFpsRulesVersion.V18 || (player.Side == defenseSide && TacticComplete(player))
                ? SelectCombatTarget(player)
                : player.Target is { } current && CanAttack(player, current) ? current : null;
#if UNITY_EDITOR
            OpeningOrder?.Invoke(roundTick, player.Side, player.Slot, $"behavior-{player.Target?.Slot ?? -1}");
#endif
            if (player.Target != null)
            {
                if (rules >= LegacyFpsRulesVersion.V17)
                {
                    // Move, SearchWeapon and MoveTactic run in parallel in the original
                    // behavior tree. Combat stops movement, not the timer of an action
                    // at the current tile. Completed CT routes run CanSeeEnemy -> Hold
                    // before the separate combat tree chooses a shot.
                    bool executing = AdvanceTacticOrder(player, engaged: true);
                    if (rules >= LegacyFpsRulesVersion.V18 && !executing && player.Side == OffenseSide)
                    {
                        // Combat stops Move. The T tree still runs the plant or cover task.
                        if (bombPlanted)
                            MoveToCover(player, engaged: true);
                        else if (player.StimulationTarget == null)
                            AdvancePlant(player, engaged: true);
                        return;
                    }
                    if (!executing && player.Side == defenseSide && player.Position == player.Destination)
                    {
                        ObserveHotPointSource(player, "face-defense");
                        FaceHotPoint(player);
                    }
                }
                if (player == carrier)
                    plantProgress = 0;
                player.PlantProgress = 0;
                // Combat interrupts SaveGun. Its next OnStart rolls another fallback spawn.
                if (rules >= LegacyFpsRulesVersion.V19)
                    player.SaveGunTarget = null;
                if (rules >= LegacyFpsRulesVersion.V18 && player.Side == defenseSide)
                {
                    // The running cover branch rechecks CanC4Defuse before
                    // CanSeeEnemy interrupts it. This can reassign another CT.
                    if (player.CoverTarget.HasValue && defenseRetaking && !bombDefused)
                        UpdateRetake();
                    player.CoverTarget = null;
                    player.DefuseTask = false;
                    player.LastDefuseCheck = null;
                }
                if (player == defuser)
                    defuseProgress = 0;
                return;
            }
            player.LastTarget = null;
            player.ShotStreak = 0;

            if (bombPlanted && rules >= LegacyFpsRulesVersion.V6)
            {
                if (!FollowTactic(player))
                    AdvanceAfterPlant(player);
                return;
            }

            if (bombPlanted && player.Side == defenseSide)
            {
                if (!defenseRetaking || defuser == null)
                    return;
                if (player == defuser)
                    AdvanceDefuser(player);
                else if (player.Position != bombPosition)
                    MoveTo(player, bombPosition);
                return;
            }

            if (bombPlanted)
            {
                if (bombTime <= 20 && player.Orders.Length > 0)
                    MoveTo(player, player.Orders[0].Position);
                return;
            }

            if (FollowTactic(player))
                return;
            if (rules >= LegacyFpsRulesVersion.V7 && RespondToStimulation(player))
                return;
            if (player.Side == defenseSide)
            {
                ObserveHotPointSource(player, "face-defense");
                FaceHotPoint(player);
                return;
            }

            AdvancePlant(player);
        }

        private void AdvancePlant(Player player, bool engaged = false)
        {
            Vector2Int site = rules >= LegacyFpsRulesVersion.V18 ? player.PlantTarget : plantTarget;
            if (player.Position != site)
            {
                player.PlantProgress = 0;
                if (!engaged)
                    MoveTo(player, site);
                return;
            }
            if (player != carrier && rules < LegacyFpsRulesVersion.V18)
            {
                ObserveHotPointSource(player, "face-plant");
                FaceHotPoint(player);
                return;
            }
            if (rules >= LegacyFpsRulesVersion.V7)
                StimulateOpponents(player, Stimulation.BombAction);
            int progress = rules >= LegacyFpsRulesVersion.V18 ? ++player.PlantProgress : ++plantProgress;
            if (progress == 1 && rules >= LegacyFpsRulesVersion.V4)
                Log(LegacyFpsMatchEventKind.BombPlantStarted, player, player.Position);
            if (progress >= PlantTicks)
            {
                bombPlanted = true;
                planter = player;
                bombPosition = player.Position;
                defenseRetaking = DecideRetake();
                if (rules >= LegacyFpsRulesVersion.V7)
                {
                    ClearStimulation(teams[0]);
                    ClearStimulation(teams[1]);
                }
                Award(player, 300);
                Log(LegacyFpsMatchEventKind.BombPlanted, player, bombPosition);
            }
        }

        private void AdvanceDefuser(Player player)
        {
            if (player.Position != bombPosition)
            {
                MoveTo(player, bombPosition);
                return;
            }
            if (rules >= LegacyFpsRulesVersion.V7)
                StimulateOpponents(player, Stimulation.BombAction);
            defuseProgress++;
            if (defuseProgress == 1 && rules >= LegacyFpsRulesVersion.V4)
                Log(LegacyFpsMatchEventKind.BombDefuseStarted, player, bombPosition);
            if (defuseProgress >= DefuseTicks(player))
            {
                bombDefused = true;
                Award(player, 300);
                Log(LegacyFpsMatchEventKind.BombDefused, player, bombPosition);
            }
        }

        private void AdvanceAfterPlant(Player player)
        {
            bool defense = player.Side == defenseSide;
            bool defuse = rules >= LegacyFpsRulesVersion.V18 ?
                defense && defenseRetaking && !bombDefused && RunDefuseTask(player) : player == defuser;
            if (defense && defenseRetaking && defuse && !bombDefused)
            {
                if (rules >= LegacyFpsRulesVersion.V18)
                {
                    player.CoverTarget = null;
                    player.DefuseTask = true;
                }
                AdvanceDefuser(player);
                // DefuseC4 returns Failure on success. The selector immediately
                // starts MoveToC4Cover before the round resolves next tick.
                if (rules < LegacyFpsRulesVersion.V18 || !bombDefused)
                    return;
                MoveToCover(player);
                return;
            }

            player.DefuseTask = false;
            if (bombTime <= BombEvacuationTicks && (!defense || (!defenseRetaking && defuseProgress == 0)))
            {
                EvacuateBombSite(player);
                return;
            }

            if (defense && !defenseRetaking)
            {
                // SaveGun selects one T spawn when the action starts.
                var spawns = Battlefield.GetSpawns(false);
                player.SaveGunTarget ??= spawns[Roll(0, spawns.Count, "CSMap.GetRandomSpawnTile", player)];
                MoveTo(player, player.SaveGunTarget.Value);
                return;
            }

            MoveToCover(player);
        }

        private bool RunDefuseTask(Player player)
        {
            // CanC4Defuse is a lower-priority abort in the CT selector. A running
            // DefuseC4 only checks ownership. Cover polls the condition again,
            // restarting the selector only when its result changes.
            if (player.DefuseTask)
                return player == defuser;
            UpdateRetake();
            bool eligible = player == defuser;
            if (player.LastDefuseCheck == eligible)
                return false;
            player.LastDefuseCheck = eligible;
            player.CoverTarget = null;
            return eligible;
        }

        private void MoveToCover(Player player, bool engaged = false)
        {
            bombCover ??= Battlefield.GetVisibleCover(bombPosition);
            if (bombCover.Count > 0)
            {
                player.CoverTarget ??= bombCover[Roll(0, bombCover.Count)];
                if (player.Position == player.CoverTarget.Value)
                {
                    ObserveHotPointSource(player, "face-cover");
                    FaceHotPoint(player);
                }
                else if (!engaged)
                    MoveTo(player, player.CoverTarget.Value);
            }
        }

        private void EvacuateBombSite(Player player)
        {
            if (player.EvacuationTarget is not { } target || target == player.Position)
            {
                ObserveHotPointSource(player, "face-evacuation");
                FaceHotPoint(player);
                if ((player.Position - bombPosition).sqrMagnitude >= BombSafetyDistanceSquared)
                    return;
                target = Battlefield.FindBombEvacuationTile(player.Position, bombPosition, BombSafetyDistanceSquared);
                player.EvacuationTarget = target;
            }
            MoveTo(player, target);
        }

        // CSTeam.EnterClutch decides whether the defending side commits equipment to the retake.
        private bool DecideRetake()
        {
            int defenders = CountAlive(defenseSide);
            int attackers = CountAlive(OffenseSide);
            float defendingPower = 0;
            float attackingPower = 0;
            int defendingEquipment = 0;
            foreach (Player player in teams[defenseSide])
            {
                if (!player.IsAlive)
                    continue;
                defendingPower += player.Weapon.Price * player.Health;
                defendingEquipment += player.Weapon.Price;
            }
            foreach (Player player in teams[OffenseSide])
                if (player.IsAlive)
                    attackingPower += player.Weapon.Price * player.Health;

            float powerRatio = defendingPower / attackingPower;
            return stageRound == StageLength / 2 || stageScore[OffenseSide] == StageLength / 2
                || defenders > 2 || (defenders - attackers >= -1 && powerRatio > 0.5f)
                || powerRatio > 1f || defendingEquipment < 3000;
        }

        private void UpdateRetake()
        {
            if (rules < LegacyFpsRulesVersion.V6 && !defenseRetaking && bombTime > 20 &&
                CountAlive(defenseSide) - CountAlive(OffenseSide) >= -1)
                defenseRetaking = true;

            if (!defenseRetaking || (defuser != null && defuser.IsAlive && defuseProgress > 0))
                return;

            defuser = null;
            defuseProgress = 0;
            float nearest = rules >= LegacyFpsRulesVersion.V6 ? float.PositiveInfinity : bombTime + 1f;
            foreach (Player player in teams[defenseSide])
            {
                if (!player.IsAlive)
                    continue;
                float time = Vector2Int.Distance(player.Position, bombPosition) - (player.DefuseKit ? 5f : 0f);
                if (time >= nearest)
                    continue;
                defuser = player;
                nearest = time;
            }
            if (rules >= LegacyFpsRulesVersion.V6 && nearest > bombTime + 1f)
                defuser = null;
        }

        // MoveTactic.OnUpdate selects at most one action per update. Even an aim on the
        // current tile with zero wait is consumed on the next update, not on selection.
        private bool AdvanceTacticOrder(Player player, bool engaged = false)
        {
            if (player.OrderSelected)
            {
                var current = player.Orders[player.OrderIndex];
                if (player.Position != current.Position)
                {
                    if (engaged || MoveTo(player, current.Position))
                        return true;
                    // Do not perform an action at an unreachable waypoint.
                }
                else
                {
                    // MoveTactic aims on every waiting tick and on completion, even for a
                    // zero-duration order. A later move, hot point or shot takes precedence.
                    if (current.kind == 1)
                        player.TacticAim = new Vector2Int(current.aimTarget.x, current.aimTarget.y) - player.Position;
                    if (current.IsThrow && player.WaitTicks == current.wait)
                        ApplyUtilityOrder(player, current);
                    if (player.WaitTicks > 0)
                    {
                        player.WaitTicks--;
                        return true;
                    }
                }
                player.OrderSelected = false;
                player.WaitTicks = 0;
                player.OrderIndex++;
#if UNITY_EDITOR
                OpeningOrder?.Invoke(roundTick, player.Side, player.Slot,
                    player.OrderIndex == player.Orders.Length ? "complete" : "advance");
#endif
            }

            if (player.OrderIndex >= player.Orders.Length)
                return false;
            SelectTacticOrder(player);
            var next = player.Orders[player.OrderIndex];
            if (!engaged && player.Position != next.Position)
                MoveTo(player, next.Position);
            return true;
        }

        private void SelectTacticOrder(Player player)
        {
            if (player.OrderIndex >= player.Orders.Length)
                return;
            player.OrderSelected = true;
            player.WaitTicks = player.Orders[player.OrderIndex].wait;
#if UNITY_EDITOR
            OpeningOrder?.Invoke(roundTick, player.Side, player.Slot, "select");
#endif
        }

        private bool FollowTactic(Player player)
        {
            if (rules >= LegacyFpsRulesVersion.V16)
                return AdvanceTacticOrder(player);
            if (player.WaitTicks > 0)
            {
                player.WaitTicks--;
                return true;
            }

            while (player.OrderIndex < player.Orders.Length)
            {
                LegacyFpsBattlefield.Order order = player.Orders[player.OrderIndex];
                bool throwOrder = rules >= LegacyFpsRulesVersion.V3 && order.IsThrow;
                if ((order.kind == 0 || throwOrder) && player.Position != order.Position && MoveTo(player, order.Position))
                    return true;

                player.OrderIndex++;
                if (throwOrder)
                {
                    if (player.Position != order.Position)
                        continue; // An unreachable waypoint cannot trigger an action.
                    ApplyUtilityOrder(player, order);
                    player.WaitTicks = order.wait;
                    return true;
                }
                if (order.wait > 0)
                {
                    player.WaitTicks = order.wait;
                    return true;
                }
            }
            return false;
        }

        private void ApplyUtilityOrder(Player player, LegacyFpsBattlefield.Order order)
        {
            var item = (LegacyFpsUtility)order.kind;
            switch (item)
            {
                case LegacyFpsUtility.Flashbang when player.Flashbangs > 0:
                    player.Flashbangs--;
                    break;
                case LegacyFpsUtility.Grenade when player.Grenade:
                    player.Grenade = false;
                    break;
                case LegacyFpsUtility.Smoke when player.Smoke:
                    player.Smoke = false;
                    break;
                default:
                    return;
            }

            // The original tactics queue their landing callback in the same tick.
            // The available original source does not apply flash, damage or smoke effects.
            events.Add(new LegacyFpsMatchEvent(LegacyFpsMatchEventKind.UtilityLanded, player.Side, player.Slot,
                player.Position.x, player.Position.y, targetX: order.throwTarget.x, targetY: order.throwTarget.y, utility: item));
        }

        private bool MoveTo(Player player, Vector2Int destination)
        {
            if (player.Destination != destination)
            {
                // Move.OnUpdate commits the queued step before BuildPath reads a new target.
                // A signal may redirect the route between two updates, even during combat.
                if (rules >= LegacyFpsRulesVersion.V18 && player.Position != destination &&
                    player.PathIndex < player.Path.Length)
                {
                    player.Position = player.Path[player.PathIndex];
                    player.Moving = true;
                }
                player.Path = rules >= LegacyFpsRulesVersion.V19
                    ? Battlefield.NextStep(player.Position, destination)
                    : Battlefield.FindPath(player.Position, destination);
                player.PathIndex = 0;
                player.Destination = destination;
                if (rules >= LegacyFpsRulesVersion.V15 && player.Path.Length > 0)
                {
                    // Move commits its previously queued tile before preparing the next one.
                    player.Face(player.Path[0] - player.Position);
                    player.Moving = true;
                    return true;
                }
                if (rules >= LegacyFpsRulesVersion.V18 && player.Moving)
                    return true;
            }

            if (player.PathIndex >= player.Path.Length)
                return false;

            var next = player.Path[player.PathIndex++];
            if (rules >= LegacyFpsRulesVersion.V19)
            {
                // Move.OnUpdate consumes the queued tile, then runs A* from that tile on every step.
                player.Path = Battlefield.NextStep(next, destination);
                player.PathIndex = 0;
            }
            if (rules >= LegacyFpsRulesVersion.V15 && player.PathIndex < player.Path.Length)
                player.Face(player.Path[player.PathIndex] - next);
            else if (rules is >= LegacyFpsRulesVersion.V7 and < LegacyFpsRulesVersion.V15)
                player.Face(next - player.Position);
            player.Position = next;
            player.Moving = true;
            return true;
        }

        private Player SelectCombatTarget(Player player)
        {
            // The original CanSeeEnemy keeps the current target while IsCombat can still attack it.
            if (rules >= LegacyFpsRulesVersion.V5 && player.Target is { } target && CanAttack(player, target))
                return target;
            return FindVisibleEnemy(player);
        }

        private Player FindVisibleEnemy(Player player)
        {
            Player closest = null;
            int minimum = int.MaxValue;
            foreach (Player enemy in teams[1 - player.Side])
            {
                int distance = (player.Position - enemy.Position).sqrMagnitude;
                if (distance >= minimum || !CanAttack(player, enemy))
                    continue;
                closest = enemy;
                minimum = distance;
            }
            return closest;
        }

        private bool CanAttack(Player player, Player enemy) =>
            enemy.IsAlive &&
            (rules < LegacyFpsRulesVersion.V5 || (player.Position - enemy.Position).sqrMagnitude <= 100) &&
            Battlefield.IsVisible(player.Position, enemy.Position);

        private static int CompareReactions(Player left, Player right)
        {
            float leftSpeed = left.Starter.Abilities[3] * (left.Moving ? 1f : 1.2f);
            float rightSpeed = right.Starter.Abilities[3] * (right.Moving ? 1f : 1.2f);
            int speed = rightSpeed.CompareTo(leftSpeed);
            return speed != 0 ? speed : (left.Side * 5 + left.Slot).CompareTo(right.Side * 5 + right.Slot);
        }

        private float GetRoundOverall(int side)
        {
            float rosterRating = 0;
            foreach (Player player in teams[side])
                rosterRating += player.Starter.OverallRating;
            float ability = rosterRating / teams[side].Length / 100f;
            float equipment = startingEquipment[side] / 5f / MaxMoney;
            // CSTeam adds the last completed round's cost to the currently selected tactic in live play.
            float tactic = (roundTacticPower[side] ?? 0f) + previousTacticCost[side];
            return (ability + equipment + tactic) / 3f;
        }

        private bool MustHit(int side, int opponent) =>
            (roundKills[opponent] == 4 || roundKills[opponent] > roundKills[side]) &&
            GetRoundOverall(side) > GetRoundOverall(opponent);

        private void Fire(Player attacker, Player target)
        {
            if (!CanAttack(attacker, target))
                return;
            if (rules >= LegacyFpsRulesVersion.V7)
            {
                if (target.Position != attacker.Position)
                    attacker.Face(target.Position - attacker.Position);
                StimulateOpponents(attacker, TacticComplete(attacker) ? Stimulation.Combat : Stimulation.TacticCombat);
            }
            Weapon weapon = attacker.Weapon.Price > 0 ? attacker.Weapon : attacker.Secondary;
            // WeaponCanFire uses the currently held weapon, including pickups.
            bool canFire = rules >= LegacyFpsRulesVersion.V18
                ? attacker.LastShotTick == 0 || roundTick - attacker.LastShotTick >= weapon.AttackTicks
                : roundTick >= attacker.NextShotTick;
            // CSPlayer.TickCombat keeps the target in its combat history even when WeaponCanFire returns false.
            if (canFire || rules >= LegacyFpsRulesVersion.V10)
            {
                attacker.ShotStreak = attacker.LastTarget == target ? attacker.ShotStreak + 1 : 1;
                attacker.LastTarget = target;
            }
            if (!canFire)
                return;

            attacker.LastShotTick = roundTick;
            attacker.NextShotTick = roundTick + weapon.AttackTicks;
            attacker.Shots++;
            if (weapon.Name == Awp.Name)
                attacker.AwpShots++;

            float aim = attacker.Starter.Abilities[0];
            int gap = stageScore[target.Side] - stageScore[attacker.Side];
            if (Roll(3, 7, "CSPlayer.IsHitTarget", attacker) < gap)
                aim += (float)Fraction("CSPlayer.IsHitTarget", attacker) * aim * gap / 15f;

            float dodge = target.Starter.Abilities[1];
            bool hitTarget = (rules >= LegacyFpsRulesVersion.V9 && MustHit(attacker.Side, target.Side)) ||
                Mathf.Max(33f, aim - dodge * 0.9f) > Roll(0, 100, "CSPlayer.IsHitTarget", attacker);
            Log(LegacyFpsMatchEventKind.Shot, attacker, attacker.Position, target, weapon.Name, hitTarget);
            if (!hitTarget)
                return;

            attacker.Hits++;
            if (weapon.Name == Awp.Name)
                attacker.AwpHits++;
            float skillCritical = rules >= LegacyFpsRulesVersion.V11 && attacker.Weapon.Name == Ak47.Name
                ? attacker.Starter.Ak47CriticalBonus * 100f : 0f;
            float critical = Mathf.Clamp(attacker.Starter.Abilities[0] - dodge + skillCritical, 20f, 75f);
            if (attacker.ShotStreak > 1)
                critical = critical / 5f + skillCritical;
            bool headshot = critical > Roll(0, 100, "CSPlayer.IsHitTargetTheHead", attacker);
            if (headshot)
                attacker.Headshots++;
            int bodyIndex = headshot ? -1 : Roll(0, BodyMultipliers.Length, "CSPlayer.GetDPT", attacker);
            float bodyMultiplier = headshot ? 4f : BodyMultipliers[bodyIndex];
            int bullets = Roll(1, weapon.FireRate / 200 + 1, "CSPlayer.GetWeaponDamage", attacker);
            if (rules >= LegacyFpsRulesVersion.V8)
                bullets *= weapon.Pellets;
            float distance = Vector2Int.Distance(attacker.Position, target.Position);
            float damage = weapon.Damage * Mathf.Pow(weapon.RangeModifier, distance / 12.7f) * bullets * bodyMultiplier;
            if (target.Armor > 0 && (headshot ? target.Helmet : bodyIndex == 0 || bodyIndex == 1 || bodyIndex == 2 || bodyIndex == 4))
            {
                float penetration = weapon.ArmorRatio * (headshot ? 0.5f : 1f);
                target.Armor = Mathf.Max(0, target.Armor - damage * (1f - penetration) * 0.5f);
                damage *= penetration;
            }

            float dealt = Mathf.Min(target.Health, damage);
            target.Health -= dealt;
            attacker.Damage += dealt;
            target.AttackerDamage[attacker.Slot] += dealt;
            if (target.IsAlive)
                return;

            if (rules >= LegacyFpsRulesVersion.V7)
            {
                roundHadKill = true;
                DropPrimaryWeapon(target);
            }
            target.Deaths++;
            // CSPlayerCombat.Killed stores the killer's current death total in this original rating field.
            target.RatingDeaths = attacker.Deaths;
            attacker.Kills++;
            attacker.RoundKills++;
            roundKills[attacker.Side]++;
            if (rules >= LegacyFpsRulesVersion.V10)
            {
                attacker.LastTarget = null;
                attacker.ShotStreak = 0;
            }
            if (headshot)
                attacker.HeadshotKills++;
            Award(attacker, weapon.KillReward);
            int assistSlot = -1;
            float assistDamage = 40f;
            for (int slot = 0; slot < target.AttackerDamage.Length; slot++)
            {
                if (slot == attacker.Slot || target.AttackerDamage[slot] <= assistDamage)
                    continue;
                assistDamage = target.AttackerDamage[slot];
                assistSlot = slot;
            }
            if (assistSlot >= 0)
                teams[attacker.Side][assistSlot].Assists++;
            Log(LegacyFpsMatchEventKind.Kill, attacker, target.Position, target, weapon.Name, headshotKill: headshot);
            if (rules >= LegacyFpsRulesVersion.V18 && !bombPlanted && target.Side == defenseSide &&
                CountAlive(defenseSide) > 0 && (AttackersReachSiteFirst(true) || AttackersReachSiteFirst(false)))
                StimulateOpponents(attacker, Stimulation.BombAction);
            if (rules >= LegacyFpsRulesVersion.V6 && bombPlanted && !bombDefused)
            {
                // Only the killer's team re-enters clutch after a kill.
                if (rules < LegacyFpsRulesVersion.V18 || attacker.Side == defenseSide)
                    defenseRetaking = DecideRetake();
                if (rules >= LegacyFpsRulesVersion.V7)
                    ClearStimulation(teams[attacker.Side]);
                if (!defenseRetaking)
                {
                    defuser = null;
                    defuseProgress = 0;
                }
            }
        }

        private bool ResolveRound()
        {
            if (roundTime <= 0 && !bombPlanted)
                EndRound(defenseSide, LegacyFpsRoundReason.TimeExpired);
            else if (bombDefused)
                EndRound(defenseSide, LegacyFpsRoundReason.BombDefused);
            else if (bombPlanted && bombTime <= 0)
            {
                Log(LegacyFpsMatchEventKind.BombExploded, rules >= LegacyFpsRulesVersion.V18 ? planter : carrier, bombPosition);
                ApplyExplosion();
                EndRound(OffenseSide, LegacyFpsRoundReason.BombExploded);
            }
            else if (!bombPlanted && CountAlive(OffenseSide) == 0)
                EndRound(defenseSide, LegacyFpsRoundReason.Elimination);
            else if (CountAlive(defenseSide) == 0)
                EndRound(OffenseSide, LegacyFpsRoundReason.Elimination);
            return roundEnded;
        }

        private void ApplyExplosion()
        {
            foreach (Player[] team in teams)
                foreach (Player player in team)
                {
                    if (!player.IsAlive || !Battlefield.IsVisible(bombPosition, player.Position))
                        continue;

                    int distance = (int)Vector2Int.Distance(bombPosition, player.Position);
                    float range = (distance * (100f / 2.54f) - 75.68f) / 789.2f;
                    float damage = (450.7f / 5f) * Mathf.Exp(-(range * range));
                    // HaveKevlarVest includes the vest-and-helmet combination.
                    if (player.Armor > 0 && (rules >= LegacyFpsRulesVersion.V18 || !player.Helmet))
                    {
                        damage *= 0.5f;
                        player.Armor = Mathf.Max(0, player.Armor - damage * 0.5f);
                    }
                    player.Health = Mathf.Max(0, player.Health - damage);
                }
        }

        private int CountAlive(int side)
        {
            int count = 0;
            foreach (Player player in teams[side])
                if (player.IsAlive)
                    count++;
            return count;
        }

        private void EndRound(int winningSide, LegacyFpsRoundReason reason)
        {
            if (rules >= LegacyFpsRulesVersion.V12)
            {
                // TickRound settles each club and has it choose an economy before updating the next club.
                for (int side = 0; side < teams.Length; side++)
                {
                    SettleRoundMoney(side, winningSide == side, reason);
                    if (!manualPreset[side])
                        automaticPurchase[side] = ChooseAutomaticPurchase(side);
                }
            }
            else
            {
                SettleRoundMoney(winningSide, true, reason);
                SettleRoundMoney(1 - winningSide, false, reason);
            }

            foreach (Player[] team in teams)
                foreach (Player player in team)
                    player.CompletedRoundKillSquares += player.RoundKills * player.RoundKills;

            for (int side = 0; side < teams.Length; side++)
                previousTacticCost[side] = (roundTacticPower[side] ?? 0f) * 0.2f;

            roundEnded = true;
            Player mvp = null;
            LegacyFpsMatchEventKind? mvpObjective = null;
            foreach (Player player in teams[winningSide])
            {
                if (bombDefused && player == defuser || player == planter)
                {
                    mvp = player;
                    mvpObjective = player == defuser ? LegacyFpsMatchEventKind.BombDefused : LegacyFpsMatchEventKind.BombPlanted;
                    break;
                }
                if (player.RoundKills > (mvp?.RoundKills ?? 0))
                    mvp = player;
            }
            rounds.Add(new LegacyFpsRoundResult(rounds.Count + 1, winningSide, score[0], score[1], overtime,
                defenseSide == 0, reason, startingEquipment[0] / 5f, startingEquipment[1] / 5f,
                mvp?.Slot ?? -1, mvp?.RoundKills ?? 0, mvpObjective, roundTacticPower[0], roundTacticPower[1],
                startingUtility));
            if (stageScore[winningSide] > StageLength / 2)
                winner = winningSide;
        }

        private static void ResetLoadout(Player player, bool defense)
        {
            player.Weapon = default;
            player.Secondary = defense ? Usp : Glock;
            player.Armor = 0;
            player.Helmet = false;
            player.DefuseKit = false;
            player.Flashbangs = 0;
            player.Grenade = false;
            player.Smoke = false;
        }

        private void BuyEquipment(Player player, bool defense, bool resetEconomy)
        {
            if (resetEconomy || rules >= LegacyFpsRulesVersion.V12)
                return;
            Weapon rifle = defense ? M4A1 : Ak47;
            if (player.Weapon.Price == 0 && CanAutoBuy(player, rifle.Price))
            {
                player.Weapon = rifle;
                player.Money -= rifle.Price;
                RecordWeaponPurchase(player, rifle);
            }

            if (player.Armor < 50 && CanAutoBuy(player, 1000))
            {
                player.Money -= 1000;
                player.Armor = 100;
                player.Helmet = true;
            }
            else if (player.Armor < 50 && CanAutoBuy(player, 650))
            {
                player.Money -= 650;
                player.Armor = 100;
                player.Helmet = false;
            }

            if (defense && !player.DefuseKit && CanAutoBuy(player, 400))
            {
                player.Money -= 400;
                player.DefuseKit = true;
            }
        }

        // Original CSPlayer.BuyWeapon requires more available cash than the price.
        private bool CanAutoBuy(Player player, int price) =>
            rules >= LegacyFpsRulesVersion.V5 ? player.Money > price : player.Money >= price;

        private void RecordWeaponPurchase(Player buyer, Weapon weapon)
        {
            if (rules >= LegacyFpsRulesVersion.V4)
                Log(LegacyFpsMatchEventKind.WeaponPurchased, buyer, buyer.Position, weaponName: weapon.Name);
        }

        private void Log(LegacyFpsMatchEventKind kind, Player player, Vector2Int position, Player target = null,
            string weaponName = null, bool hitTarget = false, bool headshotKill = false) =>
            events.Add(new LegacyFpsMatchEvent(kind, player.Side, player.Slot, position.x, position.y,
                target?.Side ?? -1, target?.Slot ?? -1, weaponName: weaponName,
                targetX: target?.Position.x ?? -1, targetY: target?.Position.y ?? -1, hitTarget: hitTarget, headshotKill: headshotKill));

        private static void Award(Player player, int amount) => player.Money = Math.Min(MaxMoney, player.Money + amount);

#if UNITY_EDITOR
        public Action<int, string, double, string, int, int> OpeningSample;
        public Action<int, int, int, int> OpeningHold;
        public Action<int, int, int, string> OpeningOrder;

        public void WriteOpeningVisibility(System.IO.TextWriter output)
        {
            for (int x = 0; x < Battlefield.Width; x++)
                for (int y = 0; y < Battlefield.Height; y++)
                {
                    if (!Battlefield.IsWalkable(x, y))
                        continue;
                    var points = Battlefield.GetVisibleHotPoints(new Vector2Int(x, y));
                    var ordered = new List<string>(points.Count);
                    foreach (var point in points)
                        ordered.Add($"{point.x}/{point.y}");
                    output.WriteLine($"{x},{y},{string.Join("|", ordered)}");
                }
        }

        public void WriteOpeningOrders(System.IO.TextWriter output)
        {
            foreach (var team in teams)
                foreach (Player player in team)
                    for (int i = 0; i < player.Orders.Length; i++)
                    {
                        var order = player.Orders[i];
                        output.WriteLine(FormattableString.Invariant($"{player.Side},{player.Slot},{openingTactics[player.Side]},{i},{order.kind},{order.x},{order.y},{order.wait},,"));
                    }
        }

        public void WriteOpeningState(System.IO.TextWriter output)
        {
            foreach (Player p in reactionOrder)
            {
                if (!p.IsAlive)
                    continue;
                var points = Battlefield.GetVisibleHotPoints(p.Position);
                var hot = new List<string>(points.Count);
                foreach (var point in points)
                    hot.Add($"{point.x}/{point.y}");
                output.WriteLine(FormattableString.Invariant($"{roundTick},{p.Side},{p.Slot},{p.Position.x},{p.Position.y},{(TacticComplete(p) ? 1 : 0)},{p.StimulationTarget?.x},{p.StimulationTarget?.y},{p.Facing.x},{p.Facing.y},{string.Join("|", hot)}"));
            }
        }

        public void WriteOpeningQueue(System.IO.TextWriter output)
        {
            foreach (Player p in reactionOrder)
            {
                if (!p.IsAlive)
                    continue;
                var next = p.Path != null && p.PathIndex < p.Path.Length ? p.Path[p.PathIndex] : p.Position;
                output.WriteLine(FormattableString.Invariant($"{roundTick},{p.Side},{p.Slot},{p.Position.x},{p.Position.y},{(p.Moving ? 1 : 0)},{next.x},{next.y}"));
            }
        }

        public void WriteOpeningMovement(System.IO.TextWriter output)
        {
            foreach (Player p in reactionOrder)
                output.WriteLine(FormattableString.Invariant($"{roundTick},{p.Side},{p.Slot},{p.Position.x},{p.Position.y},{p.Destination.x},{p.Destination.y},{p.PathIndex},{p.Path?.Length ?? 0},{p.OrderIndex},{p.Orders.Length},{p.OrderSelected},{p.WaitTicks},{p.Target?.Slot},{p.ShotStreak},{p.StimulationTarget?.x},{p.StimulationTarget?.y},{p.StimulationCooldown}"));
        }
#endif

        private int Roll(int lower, int upper, string source = "Other", Player actor = null)
        {
            if (lower == upper)
                return lower;
            int value = random.Next();
#if UNITY_EDITOR
            OpeningSample?.Invoke(roundTick, "Next", value, source, actor?.Side ?? -1, actor?.Slot ?? -1);
#endif
            return lower + value % (upper - lower);
        }

        private double Fraction(string source, Player actor = null)
        {
            double value = random.NextDouble();
#if UNITY_EDITOR
            OpeningSample?.Invoke(roundTick, "NextDouble", value, source, actor?.Side ?? -1, actor?.Slot ?? -1);
#endif
            return value;
        }

        internal static Random CreateRandom(int seed, LegacyFpsRulesVersion rules) => rules >= LegacyFpsRulesVersion.V15
            ? new LegacyMobaRandom(seed == int.MinValue ? int.MaxValue : seed) : new Random(seed);

        private sealed class Player
        {
            internal readonly LegacyFpsStarter Starter;
            internal readonly int Side;
            internal readonly int Slot;
            internal readonly float[] AttackerDamage = new float[5];
            internal float Health;
            internal float ArmorStat;
            private bool vestEquipped;
            internal float Armor
            {
                get => vestEquipped ? ArmorStat : 0;
                set
                {
                    ArmorStat = value;
                    vestEquipped = value > 0;
                }
            }
            internal int Money;
            internal int Kills;
            internal int Deaths;
            internal int Assists;
            internal int RoundSpend;
            internal int TotalSpend;
            internal int RatingDeaths;
            internal int RoundKills;
            internal int CompletedRoundKillSquares;
            internal int Shots;
            internal int AwpShots;
            internal int AwpHits;
            internal int Hits;
            internal int Headshots;
            internal int HeadshotKills;
            internal float Damage;
            internal int OrderIndex;
            internal bool OrderSelected;
            internal int WaitTicks;
            internal int PathIndex;
            internal int ShotStreak;
            internal int NextShotTick;
            internal int LastShotTick;
            internal int StimulationCooldown;
            internal bool Helmet;
            internal bool DefuseKit;
            internal int Flashbangs;
            internal bool Grenade;
            internal bool Smoke;
            internal bool Moving;
            internal bool GlobalStimulation;
            internal Weapon Weapon;
            internal Weapon Secondary;
            internal Vector2Int Position;
            internal Vector2Int Destination;
            internal Vector2Int PlantTarget;
            internal int PlantProgress;
            internal bool DefuseTask;
            internal bool? LastDefuseCheck;
            internal Vector2Int Facing;
            internal Vector2Int? TacticAim;
            internal Vector2Int? CoverTarget, SaveGunTarget, EvacuationTarget;
            internal Vector2Int? StimulationTarget;
            internal Vector2Int[] Path;
            internal LegacyFpsBattlefield.Order[] Orders;
            internal Player LastTarget;
            internal Player Target;
            internal bool IsAlive => Health > 0;

            internal void Face(Vector2Int direction)
            {
                Facing = direction;
                TacticAim = null;
            }

            internal Player(LegacyFpsStarter starter, int side, int slot)
            {
                Starter = starter;
                Side = side;
                Slot = slot;
            }
        }

        private readonly struct Weapon
        {
            internal readonly string Name;
            internal readonly int Damage;
            internal readonly int FireRate;
            internal readonly float ArmorRatio;
            internal readonly float RangeModifier;
            internal readonly int Price;
            internal readonly int KillReward;
            internal readonly int AttackTicks;
            internal readonly int Pellets;

            internal Weapon(string name, int damage, int fireRate, float armorRatio, float rangeModifier, int price,
                int killReward = 300, int attackTicks = 1, int pellets = 1)
            {
                Name = name;
                Damage = damage;
                FireRate = fireRate;
                ArmorRatio = armorRatio;
                RangeModifier = rangeModifier;
                Price = price;
                KillReward = killReward;
                AttackTicks = attackTicks;
                Pellets = pellets;
            }
        }
    }
}
