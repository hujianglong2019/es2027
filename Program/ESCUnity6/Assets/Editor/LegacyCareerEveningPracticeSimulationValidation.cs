using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyCareerEveningPracticeSimulationValidation
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags HiddenStatic = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly Assembly Gameplay = typeof(LegacyOpeningLeague).Assembly;
        private static readonly Type Career = Gameplay.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
        private static readonly Type Store = Gameplay.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true);
        private static readonly Type Match = Gameplay.GetType("ESportsClub.Simulation.LegacyCareerPracticeMatch", true);

        private static readonly string[][] OpponentNames =
        {
            new[] { "Urk", "Seven", "HitHim", "PickMe", "Gggg" },
            new[] { "Red Rose", "Black Rose", "Blue Rose", "Pink Rose", "Yellow Rose" },
            new[] { "HotWater", "Simple 8", "Maze", "DouBa", "IceBall" }
        };

        private static readonly int[][] FirstWinClasses = { new[] { 2, 1 }, new[] { 4, 3 }, new[] { 5, 6 } };

        // CfgCareerRole._baseAbility, in the five original lanes. These fifteen roles have zero per-level ability growth.
        private static readonly float[][] OpponentAbilities =
        {
            new float[] { 10, 11, 7, 10, 7 }, new float[] { 8, 7, 8, 9, 8 }, new float[] { 10, 9, 9, 8, 9 },
            new float[] { 6, 10, 10, 7, 7 }, new float[] { 6, 6, 8, 10, 10 },
            new float[] { 10, 11, 7, 10, 7 }, new float[] { 8, 7, 8, 9, 8 }, new float[] { 9, 8, 8, 7, 8 },
            new float[] { 7, 11, 11, 8, 8 }, new float[] { 6, 6, 8, 10, 10 },
            new float[] { 9, 8, 7, 10, 6 }, new float[] { 8, 7, 8, 9, 7 }, new float[] { 10, 9, 9, 8, 9 },
            new float[] { 7, 11, 11, 8, 8 }, new float[] { 6, 6, 8, 10, 10 }
        };

        public static void Run()
        {
            string directory = Path.Combine(Path.GetTempPath(), "es2027-career-evening-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var random = UnityEngine.Random.state;
            var files = new List<string>();
            try
            {
                var opening = OpenCareer(LegacyCareerPracticeMatchValidation.PracticeFixture(1, playerBenched: false), out string path);
                var firstMatch = OpenMatch(opening, 1);
                LegacyCareerPracticeMatchValidation.ResolveMatch(firstMatch);
                Do(opening, "RecordPracticeResult", firstMatch);
                ReachEvening(opening);
                string evening = File.ReadAllText(path);

                var traces = new HashSet<string>();
                for (int id = 101; id <= 103; id++)
                {
                    var career = OpenCareer(evening, out string matchPath);
                    int seed = Prepare(career, id, 8129);
                    var match = OpenMatch(career, seed);
                    var field = (LegacyMobaBattlefield)Read(match, "Battlefield");
                    var input = (LegacyOpeningMobaMatchInput)Read(match, "Input");
                    int team = id - 101;
                    Require(input.Opponent.TeamId == id && input.GameNumber == 1 && input.Seed == seed &&
                        ((IReadOnlyList<int>)Read(match, "OpponentLevels")).SequenceEqual(new[] { 3, 3, 3, 3, 3 }),
                        $"Team {id} must enter the native BO1 with its actual five role levels.");
                    Require(field.TickCount == 20 && field.GetPlayers(0).All(actor => actor.Position == Vector2Int.zero),
                        "An evening game must begin on the same original map while roles retain their career levels.");
                    for (int seat = 0; seat < 5; seat++)
                    {
                        var starter = input.Opponent.Starters[seat];
                        var pick = Call(career, "PracticePick", 1, seat);
                        var skill = Read(pick, "Skill");
                        var actor = (LegacyMobaHeroActor)field.GetPlayers(1)[seat];
                        Require(starter.MemberId == -(1001001 + team * 1000 + seat) && starter.Nickname == OpponentNames[team][seat] &&
                            starter.Abilities.SequenceEqual(OpponentAbilities[team * 5 + seat]) &&
                            starter.HeroId == (int)Read(pick, "HeroId") && starter.SkillIndex == SkillField("index") &&
                            starter.ActiveSkillEffectId == SkillField("effect"),
                            $"Enemy seat {seat} must use team {id}'s original player, five abilities and chosen BP slot.");
                        Require(actor.MemberId == starter.MemberId && actor.Position == new Vector2Int(17, 17) &&
                            actor.ChampionLevel == 1 && actor.Spirit == 52 && actor.SpiritLimit == 52 &&
                            actor.Stress == 0 && actor.StressLimit == 53,
                            $"Team {id} role level three must affect mental resources while the hero begins at level one.");

                        int SkillField(string name) => skill == null ? 0 : (int)skill.GetType().GetField(name, Instance).GetValue(skill);
                    }
                    var playerStarter = input.Player.Starters.Single(starter => starter.MemberId == 0);
                    var playerActor = (LegacyMobaHeroActor)field.GetPlayers(0)[(int)playerStarter.Lane];
                    var role = Read(career, "PlayerRole");
                    var raw = (float[])role.GetType().GetField("baseAbility", Instance).GetValue(role);
                    var growth = (float[])role.GetType().GetField("addAbilityPerLevel", Instance).GetValue(role);
                    int roleLevel = (int)Call(career, "SettledMemberLevel", 0);
                    Require(playerActor.Stress == (float)Read(career, "Stress") && playerActor.StressLimit == 50 + roleLevel &&
                        playerActor.SpiritLimit == 49 + roleLevel && ((IReadOnlyList<float>)Read(playerStarter, "BaseAbilities"))
                            .SequenceEqual(raw.Select((value, index) => value + growth[index] * (roleLevel - 1))),
                        "The native live map must use the career player's current pressure and already-earned role growth.");
                    var (events, _, _) = LegacyCareerPracticeMatchValidation.ResolveMatch(match);
                    Require(Read(match, "Result") is LegacyMobaMatchClock.Finish finish && events.Count > 0 &&
                        (finish.Reason == LegacyMobaMatchClock.EndReason.NexusDestroyed &&
                            field.GetTower(1 - finish.WinnerSide, LegacyMobaTowerType.Nexus).IsDead ||
                         finish.Reason == LegacyMobaMatchClock.EndReason.TimeLimit && field.TickCount == 2400) &&
                        !(bool)Call(match, "AdvanceTick"),
                        $"Team {id} requires real map and chess play through an original terminal rule.");
                    var result = (LegacyMobaMatchClock.Finish)Read(match, "Result");
                    string trace = string.Join(",", events.Select(entry => $"{entry.Kind}@{entry.Tick}"));
                    Require(traces.Add(trace), "Different real opponent lineups must produce distinct native encounter traces.");
                    bool won = result.WinnerSide == 0;
                    int money = (int)Read(career, "Money");
                    Do(career, "RecordPracticeResult", match);
                    var rewards = ((IEnumerable)Read(career, "PendingPracticeFirstWinRewards")).Cast<object>().ToArray();
                    Require(rewards.Select(reward => (int)reward.GetType().GetField("character", Instance).GetValue(reward))
                            .SequenceEqual(won ? FirstWinClasses[team] : Array.Empty<int>()) &&
                        !(bool)Call(career, "RecordPracticeResult", match),
                        $"Only the first actual win against team {id} may produce that team's original first-win rewards.");
                    Do(career, "ConfirmPracticeResult");
                    var reloaded = OpenCareer(File.ReadAllText(matchPath), out _);
                    Require((int)Read(reloaded, "CompletedEveningPracticeCount") == 1 &&
                        (bool)Call(reloaded, "HasDefeatedEveningTeam", id) == won &&
                        (int)Read(reloaded, "Money") == money + (won ? 100 : 0),
                        $"The match against team {id} must archive its real outcome and pay correctly across reload.");
                    float pressure = (float)Read(reloaded, "Stress");
                    if (id == 101)
                    {
                        Do(reloaded, "TryAdvanceEveningCalendar");
                        ReachEvening(reloaded);
                        var repeat = OpenMatch(reloaded, Prepare(reloaded, id, 8130));
                        var repeatMap = (LegacyMobaBattlefield)Read(repeat, "Battlefield");
                        var repeatPlayer = repeatMap.GetPlayers(0).Cast<LegacyMobaHeroActor>().Single(hero => hero.MemberId == 0);
                        Require(pressure > 0 && Mathf.Approximately(repeatPlayer.Stress, pressure) &&
                            (bool)Call(reloaded, "HasDefeatedEveningTeam", id) == won,
                            $"A repeat kickoff must restore pressure {pressure} (actual {repeatPlayer.Stress}) and first-win history {won}.");
                    }
                    Debug.Log($"Evening team {id} verified: heroes {string.Join(",", input.Opponent.Starters.Select(player => player.HeroId))}, " +
                        $"seed {seed}, {events.Count} original chess encounters, winner {result.WinnerSide} at tick {field.TickCount} ({result.Reason}), " +
                        $"{rewards.Length} first-win rewards, saved player pressure {pressure}.");
                }
            }
            finally
            {
                UnityEngine.Random.state = random;
                foreach (string file in files)
                {
                    File.Delete(file);
                    File.Delete(file + ".lock");
                }
                Directory.Delete(directory);
            }

            object OpenCareer(string checkpoint, out string file)
            {
                var store = Store.GetMethod("New", HiddenStatic).Invoke(null, new object[] { directory });
                file = Path.Combine(directory, (string)Store.GetField("FileName", Instance).GetValue(store));
                files.Add(file);
                File.WriteAllText(file, checkpoint);
                return Career.GetConstructors(Instance).Single().Invoke(new[] { store, Call(store, "Load") });
            }
        }

        private static int Prepare(object career, int opponent, int randomSeed)
        {
            Do(career, "SelectPracticeOpponent", opponent);
            Do(career, "ConfirmPracticeLineup");
            Do(career, "EnterPracticeTutorial");
            Do(career, "BeginPracticeDraft", 1729);
            for (int turn = 0; turn < 16; turn++)
                Do(career, "AdvancePracticeDraft");
            UnityEngine.Random.InitState(randomSeed);
            for (int page = 0; page < 3; page++)
                Do(career, "AdvancePracticePreparation");
            return (int)Call(career, "PreparePracticeSimulationSeed");
        }

        private static void ReachEvening(object career)
        {
            for (int action = 0; action < 50; action++)
            {
                if ((bool)Read(career, "HasPendingSettlementAllocation") &&
                    LegacyPlayerCareerAbilityAllocationValidation.DismissSettlementAllocation(career))
                    continue;
                var node = Read(career, "Node");
                string id = (string)node.GetType().GetField("id", Instance).GetValue(node);
                if (id == "evening3:free")
                    return;
                string kind = (string)node.GetType().GetField("action", Instance).GetValue(node);
                switch (kind)
                {
                    case "PracticeResult": Do(career, "ConfirmPracticeResult"); break;
                    case "PracticeNextMorning":
                    case "PracticeNextNoon":
                    case "PracticeNextEvening": Do(career, "ContinueThirdDayTransition"); break;
                    case "CareerCalendarTransition": Do(career, "TryContinueCareerCalendarTransition"); break;
                    case "TrainingPlan": Do(career, "ChooseTrainingPlan", 10001); break;
                    case "TrainingHero": Do(career, "ChooseTrainingHero", 28); break;
                    case "TrainingResult": Do(career, "SettleTraining"); break;
                    default: Do(career, "Advance", 0); break;
                }
            }
            throw new InvalidOperationException("The real Gaint result and story did not unlock the evening opponents.");
        }

        private static object OpenMatch(object career, int seed) =>
            Activator.CreateInstance(Match, Instance, null, new[] { career, (object)seed }, null);

        private static object Read(object target, string name) =>
            target.GetType().GetProperty(name, Instance).GetValue(target);

        private static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Instance).Single(candidate =>
                candidate.Name == method && candidate.GetParameters().Length == args.Length).Invoke(target, args);

        private static void Do(object target, string method, params object[] args) =>
            Require((bool)Call(target, method, args), $"The actual evening flow rejected {method}.");

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
