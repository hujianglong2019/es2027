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
        private const int PlantTicks = 4;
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
            random = new Random(input.Seed);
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

            roundTick++;
            if (bombPlanted)
                bombTime--;
            else
                roundTime--;

            if (ResolveRound())
                return;

            UpdateCarrier();
            if (bombPlanted)
                UpdateRetake();

            // CSGame advances behavior for every eligible player before advancing combat.
            Array.Sort(reactionOrder, CompareReactions);
            foreach (Player player in reactionOrder)
                if (player.IsAlive)
                    AdvancePlayer(player);
            foreach (Player player in reactionOrder)
                if (player.IsAlive && player.Target != null && player.Target.IsAlive)
                    Fire(player, player.Target);
            ratingTickCount++;
        }

        public LegacyFpsMatchFrame Capture()
        {
            var players = new LegacyFpsPlayerFrame[10];
            for (int side = 0; side < teams.Length; side++)
                foreach (Player player in teams[side])
                    players[5 * side + player.Slot] = CapturePlayer(player);

            return new LegacyFpsMatchFrame(rounds.Count + (roundEnded ? 0 : 1), roundTick,
                bombPlanted ? bombTime : roundTime, score[0], score[1], overtime, defenseSide == 0,
                bombPlanted, bombPosition.x, bombPosition.y, winner, rounds.Count == 0 ? null : rounds[rounds.Count - 1],
                players, events.ToArray(), tacticNames[0], tacticNames[1], CaptureBombAction());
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
                player.Headshots, player.HeadshotKills, player.Damage, GetOriginalRating(player),
                player.IsAlive ? player.Flashbangs : 0, player.IsAlive && player.Grenade, player.IsAlive && player.Smoke);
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
            roundTick = 0;
            roundTime = RoundDurationTicks;
            bombTime = BombDurationTicks;
            roundEnded = false;
            bombPlanted = false;
            bombDefused = false;
            defenseRetaking = false;
            bombPosition = new Vector2Int(-1, -1);
            plantProgress = 0;
            defuseProgress = 0;
            carrier = null;
            defuser = null;
            planter = null;
            stageRound++;
            ratingTickCount++;

            for (int side = 0; side < 2; side++)
            {
                bool defense = side == defenseSide;
                IReadOnlyList<Vector2Int> spawns = Battlefield.GetSpawns(defense);
                LegacyFpsTacticCommand plan = ApplyRoundPlan(side);
                LegacyFpsBattlefield.Tactic tactic = ResolveTactic(side, defense, plan?.TacticId);
                LegacyFpsEquipmentDraft custom = null;
                if (plan?.Equipment != null)
                {
                    custom = CaptureEquipmentDraft(side, defense, resetEconomy);
                    if (!custom.TryReplace(plan.Equipment))
                        throw new InvalidOperationException("The frozen FPS loadout no longer matches the round's inventory.");
                }
                tacticNames[side] = tactic.name;
                if (rounds.Count == 0)
                    openingTactics[side] = tactic.id;
                UseTacticPower(side, tactic.id);
                startingEquipment[side] = 0;
                foreach (Player player in teams[side])
                {
                    if (resetEconomy)
                    {
                        player.Money = 800;
                        player.Health = 0;
                    }
                    if (!player.IsAlive)
                        ResetLoadout(player, defense);
                    player.Health = MaxHealth;
                    player.Position = spawns[Roll(0, spawns.Count)];
                    player.Orders = tactic.players[player.Slot].orders;
                    player.OrderIndex = 0;
                    player.WaitTicks = 0;
                    player.Path = Array.Empty<Vector2Int>();
                    player.Destination = player.Position;
                    player.PathIndex = 0;
                    player.Target = null;
                    player.LastTarget = null;
                    player.ShotStreak = 0;
                    player.NextShotTick = 0;
                    player.RoundKills = 0;
                    player.Moving = false;
                    Array.Clear(player.AttackerDamage, 0, player.AttackerDamage.Length);
                    if (custom != null)
                        continue;
                    int cashBeforeBuy = player.Money;
                    BuyRoundEquipment(player, defense, resetEconomy, plan?.BuyMode ?? LegacyFpsBuyMode.Auto);
                    player.RoundSpend = cashBeforeBuy - player.Money;
                    player.TotalSpend += player.RoundSpend;
                    startingEquipment[side] += EquipmentValue(player);
                }
                if (custom != null)
                {
                    ApplyCustomEquipment(side, defense, custom);
                    foreach (var player in teams[side])
                        startingEquipment[side] += EquipmentValue(player);
                }
            }
        }

        private void UpdateCarrier()
        {
            if (bombPlanted || (carrier != null && carrier.IsAlive))
                return;

            // CSTeam.Tick walks all five players when reassigning; the last living slot is retained.
            foreach (Player player in teams[OffenseSide])
                if (player.IsAlive)
                    carrier = player;
            if (carrier != null && carrier.IsAlive)
                plantTarget = Battlefield.NearestBombSite(carrier.Position);
            plantProgress = 0;
        }

        private void AdvancePlayer(Player player)
        {
            player.Moving = false;
            player.Target = FindVisibleEnemy(player);
            if (player.Target != null)
            {
                if (player == carrier)
                    plantProgress = 0;
                if (player == defuser)
                    defuseProgress = 0;
                return;
            }
            player.LastTarget = null;
            player.ShotStreak = 0;

            if (bombPlanted && player.Side == defenseSide)
            {
                if (!defenseRetaking || defuser == null)
                    return;
                if (player.Position != bombPosition)
                {
                    MoveTo(player, bombPosition);
                    return;
                }

                if (player != defuser)
                    return;
                defuseProgress++;
                if (defuseProgress == 1 && rules == LegacyFpsRulesVersion.V4)
                    Log(LegacyFpsMatchEventKind.BombDefuseStarted, player, bombPosition);
                if (defuseProgress >= DefuseTicks(player))
                {
                    bombDefused = true;
                    Award(player, 300);
                    Log(LegacyFpsMatchEventKind.BombDefused, player, bombPosition);
                }
                return;
            }

            if (bombPlanted)
            {
                if (bombTime <= 20 && player.Orders.Length > 0)
                    MoveTo(player, player.Orders[0].Position);
                return;
            }

            if (FollowTactic(player) || player.Side == defenseSide)
                return;

            if (player.Position != plantTarget)
            {
                MoveTo(player, plantTarget);
                return;
            }
            if (player != carrier)
                return;
            plantProgress++;
            if (plantProgress == 1 && rules == LegacyFpsRulesVersion.V4)
                Log(LegacyFpsMatchEventKind.BombPlantStarted, player, player.Position);
            if (plantProgress >= PlantTicks)
            {
                bombPlanted = true;
                planter = player;
                bombPosition = player.Position;
                defenseRetaking = DecideRetake();
                Award(player, 300);
                Log(LegacyFpsMatchEventKind.BombPlanted, player, bombPosition);
            }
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
            if (!defenseRetaking && bombTime > 20 && CountAlive(defenseSide) - CountAlive(OffenseSide) >= -1)
                defenseRetaking = true;

            if (!defenseRetaking || (defuser != null && defuser.IsAlive && defuseProgress > 0))
                return;

            defuser = null;
            defuseProgress = 0;
            float nearest = bombTime + 1f;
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
        }

        private bool FollowTactic(Player player)
        {
            if (player.WaitTicks > 0)
            {
                player.WaitTicks--;
                return true;
            }

            while (player.OrderIndex < player.Orders.Length)
            {
                LegacyFpsBattlefield.Order order = player.Orders[player.OrderIndex];
                bool throwOrder = (rules is LegacyFpsRulesVersion.V3 or LegacyFpsRulesVersion.V4) && order.IsThrow;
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
                player.Path = Battlefield.FindPath(player.Position, destination);
                player.PathIndex = 0;
                player.Destination = destination;
            }

            if (player.PathIndex >= player.Path.Length)
                return false;

            player.Position = player.Path[player.PathIndex++];
            player.Moving = true;
            return true;
        }

        private Player FindVisibleEnemy(Player player)
        {
            Player closest = null;
            int minimum = int.MaxValue;
            foreach (Player enemy in teams[1 - player.Side])
            {
                int distance = (player.Position - enemy.Position).sqrMagnitude;
                if (!enemy.IsAlive || distance >= minimum || !Battlefield.IsVisible(player.Position, enemy.Position))
                    continue;
                closest = enemy;
                minimum = distance;
            }
            return closest;
        }

        private static int CompareReactions(Player left, Player right)
        {
            float leftSpeed = left.Starter.Abilities[3] * (left.Moving ? 1f : 1.2f);
            float rightSpeed = right.Starter.Abilities[3] * (right.Moving ? 1f : 1.2f);
            int speed = rightSpeed.CompareTo(leftSpeed);
            return speed != 0 ? speed : (left.Side * 5 + left.Slot).CompareTo(right.Side * 5 + right.Slot);
        }

        private void Fire(Player attacker, Player target)
        {
            if (roundTick < attacker.NextShotTick || !Battlefield.IsVisible(attacker.Position, target.Position))
                return;

            Weapon weapon = attacker.Weapon.Price > 0 ? attacker.Weapon : attacker.Secondary;
            attacker.NextShotTick = roundTick + weapon.AttackTicks;
            attacker.Shots++;
            attacker.ShotStreak = attacker.LastTarget == target ? attacker.ShotStreak + 1 : 1;
            attacker.LastTarget = target;

            float aim = attacker.Starter.Abilities[0];
            int gap = stageScore[target.Side] - stageScore[attacker.Side];
            if (Roll(3, 7) < gap)
                aim += (float)random.NextDouble() * aim * gap / 15f;

            float dodge = target.Starter.Abilities[1];
            bool hitTarget = Mathf.Max(33f, aim - dodge * 0.9f) > Roll(0, 100);
            Log(LegacyFpsMatchEventKind.Shot, attacker, attacker.Position, target, weapon.Name, hitTarget);
            if (!hitTarget)
                return;

            attacker.Hits++;
            float critical = Mathf.Clamp(attacker.Starter.Abilities[0] - dodge, 20f, 75f);
            if (attacker.ShotStreak > 1)
                critical /= 5f;
            bool headshot = critical > Roll(0, 100);
            if (headshot)
                attacker.Headshots++;
            int bodyIndex = headshot ? -1 : Roll(0, BodyMultipliers.Length);
            float bodyMultiplier = headshot ? 4f : BodyMultipliers[bodyIndex];
            int bullets = Roll(1, weapon.FireRate / 200 + 1);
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

            target.Deaths++;
            // CSPlayerCombat.Killed stores the killer's current death total in this original rating field.
            target.RatingDeaths = attacker.Deaths;
            attacker.Kills++;
            attacker.RoundKills++;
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
            Log(LegacyFpsMatchEventKind.Kill, attacker, target.Position, target);
        }

        private bool ResolveRound()
        {
            if (roundTime <= 0 && !bombPlanted)
                EndRound(defenseSide, LegacyFpsRoundReason.TimeExpired);
            else if (bombDefused)
                EndRound(defenseSide, LegacyFpsRoundReason.BombDefused);
            else if (bombPlanted && bombTime <= 0)
            {
                Log(LegacyFpsMatchEventKind.BombExploded, carrier, bombPosition);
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
                    if (player.Armor > 0 && !player.Helmet)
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
            bool objectiveWin = reason == LegacyFpsRoundReason.BombDefused || reason == LegacyFpsRoundReason.BombExploded;
            int losingSide = 1 - winningSide;
            int lossReward = LossRewards[Math.Min(lossStreak[losingSide], LossRewards.Length - 1)];

            foreach (Player player in teams[winningSide])
                Award(player, objectiveWin ? 3500 : 3250);
            foreach (Player player in teams[losingSide])
            {
                if (losingSide == OffenseSide && player.IsAlive && !bombDefused)
                    continue;
                Award(player, lossReward + (losingSide == OffenseSide && bombDefused ? 800 : 0));
            }

            foreach (Player[] team in teams)
                foreach (Player player in team)
                    player.CompletedRoundKillSquares += player.RoundKills * player.RoundKills;

            lossStreak[winningSide] = 0;
            lossStreak[losingSide]++;
            stageScore[winningSide]++;
            score[winningSide]++;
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
                mvp?.Slot ?? -1, mvp?.RoundKills ?? 0, mvpObjective, roundTacticPower[0], roundTacticPower[1]));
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
            if (resetEconomy)
                return;
            Weapon rifle = defense ? M4A1 : Ak47;
            if (player.Weapon.Price == 0 && player.Money >= rifle.Price)
            {
                player.Weapon = rifle;
                player.Money -= rifle.Price;
                RecordWeaponPurchase(player, rifle);
            }

            if (player.Armor < 50 && player.Money >= 1000)
            {
                player.Money -= 1000;
                player.Armor = 100;
                player.Helmet = true;
            }
            else if (player.Armor < 50 && player.Money >= 650)
            {
                player.Money -= 650;
                player.Armor = 100;
                player.Helmet = false;
            }

            if (defense && !player.DefuseKit && player.Money >= 400)
            {
                player.Money -= 400;
                player.DefuseKit = true;
            }
        }

        private void RecordWeaponPurchase(Player buyer, Weapon weapon)
        {
            if (rules == LegacyFpsRulesVersion.V4)
                Log(LegacyFpsMatchEventKind.WeaponPurchased, buyer, buyer.Position, weaponName: weapon.Name);
        }

        private void Log(LegacyFpsMatchEventKind kind, Player player, Vector2Int position, Player target = null,
            string weaponName = null, bool hitTarget = false) =>
            events.Add(new LegacyFpsMatchEvent(kind, player.Side, player.Slot, position.x, position.y,
                target?.Side ?? -1, target?.Slot ?? -1, weaponName: weaponName,
                targetX: target?.Position.x ?? -1, targetY: target?.Position.y ?? -1, hitTarget: hitTarget));

        private static void Award(Player player, int amount) => player.Money = Math.Min(MaxMoney, player.Money + amount);

        private int Roll(int lower, int upper) => lower == upper ? lower : lower + random.Next() % (upper - lower);

        private sealed class Player
        {
            internal readonly LegacyFpsStarter Starter;
            internal readonly int Side;
            internal readonly int Slot;
            internal readonly float[] AttackerDamage = new float[5];
            internal float Health;
            internal float Armor;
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
            internal int Hits;
            internal int Headshots;
            internal int HeadshotKills;
            internal float Damage;
            internal int OrderIndex;
            internal int WaitTicks;
            internal int PathIndex;
            internal int ShotStreak;
            internal int NextShotTick;
            internal bool Helmet;
            internal bool DefuseKit;
            internal int Flashbangs;
            internal bool Grenade;
            internal bool Smoke;
            internal bool Moving;
            internal Weapon Weapon;
            internal Weapon Secondary;
            internal Vector2Int Position;
            internal Vector2Int Destination;
            internal Vector2Int[] Path;
            internal LegacyFpsBattlefield.Order[] Orders;
            internal Player LastTarget;
            internal Player Target;
            internal bool IsAlive => Health > 0;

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

            internal Weapon(string name, int damage, int fireRate, float armorRatio, float rangeModifier, int price,
                int killReward = 300, int attackTicks = 1)
            {
                Name = name;
                Damage = damage;
                FireRate = fireRate;
                ArmorRatio = armorRatio;
                RangeModifier = rangeModifier;
                Price = price;
                KillReward = killReward;
                AttackTicks = attackTicks;
            }
        }
    }
}
