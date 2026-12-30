using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningFpsReplay
    {
        private const int FormatVersion = 1;
        private const int DefaultTactic = int.MinValue;

        public readonly struct Portrait
        {
            public int MemberId { get; }
            public string Figure { get; }
            public string CustomFigure { get; }

            internal Portrait(int memberId, string figure, string customFigure) =>
                (MemberId, Figure, CustomFigure) = (memberId, figure, customFigure ?? string.Empty);
        }

        public sealed class TeamAppearance
        {
            public int TeamId { get; }
            public string Name { get; }
            public string BadgeFigure { get; }
            public IReadOnlyList<Portrait> Portraits { get; }

            internal TeamAppearance(int teamId, string name, string badgeFigure, Portrait[] portraits)
            {
                if (teamId <= 0 || name == null || !IsBadgeFigure(badgeFigure) || portraits.Length != 5 ||
                    portraits.Any(portrait => string.IsNullOrEmpty(portrait.Figure) && string.IsNullOrEmpty(portrait.CustomFigure)))
                    throw new ArgumentException("An FPS replay must have both original club badges and its five player portraits.");
                (TeamId, Name, BadgeFigure, Portraits) = (teamId, name, badgeFigure, Array.AsReadOnly(portraits));
            }

            private static bool IsBadgeFigure(string value)
            {
                if (LegacyClubBadgeView.IsTeamBadge(value) || LegacyClubBadgeView.IsCustomBadge(value))
                    return true;
                var parts = value?.Split('_');
                return parts?.Length == 6 && parts.All(part =>
                    int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _));
            }
        }

        public LegacyFpsMatchInput Input { get; }
        public TeamAppearance FirstTeam { get; }
        public TeamAppearance SecondTeam { get; }
        public IReadOnlyList<LegacyFpsTacticCommand> Commands { get; }
        public int FinishedTick { get; }

        private LegacyOpeningFpsReplay(LegacyFpsMatchInput input, TeamAppearance firstTeam, TeamAppearance secondTeam,
            IReadOnlyList<LegacyFpsTacticCommand> commands, int finishedTick)
        {
            if (finishedTick <= 0)
                throw new ArgumentOutOfRangeException(nameof(finishedTick));
            if (!input.First.Select(player => player.MemberId).SequenceEqual(firstTeam.Portraits.Select(player => player.MemberId)) ||
                !input.Second.Select(player => player.MemberId).SequenceEqual(secondTeam.Portraits.Select(player => player.MemberId)))
                throw new ArgumentException("Replay portraits must be in the simulation's original starting slots.");

            var copied = commands.ToArray();
            int previousTick = -1;
            foreach (var command in copied)
            {
                if (command == null || command.Tick < 0 || command.Tick < previousTick || command.Tick >= finishedTick ||
                    command.Round < 1 || (command.Round == 1 && command.Tick != 0) ||
                    command.Side is not (0 or 1) || !Enum.IsDefined(typeof(LegacyFpsBuyMode), command.BuyMode) ||
                    ((command.BuyMode == LegacyFpsBuyMode.Custom) != (command.Equipment != null)))
                    throw new ArgumentException("FPS replay round instructions must be valid and in accepted tick order.", nameof(commands));
                previousTick = command.Tick;
            }
            (Input, FirstTeam, SecondTeam, Commands, FinishedTick) = (input, firstTeam, secondTeam, Array.AsReadOnly(copied), finishedTick);
        }

        public static LegacyOpeningFpsReplay Capture(LegacyFpsMatchInput input, Team firstTeam, Team secondTeam,
            IReadOnlyList<LegacyFpsTacticCommand> commands, int finishedTick)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            return new LegacyOpeningFpsReplay(input, CaptureTeam(firstTeam, input.First), CaptureTeam(secondTeam, input.Second),
                commands ?? throw new ArgumentNullException(nameof(commands)), finishedTick);
        }

        private static TeamAppearance CaptureTeam(Team team, IReadOnlyList<LegacyFpsStarter> starters)
        {
            if (team == null)
                throw new ArgumentNullException(nameof(team));
            var portraits = new Portrait[starters.Count];
            for (int index = 0; index < starters.Count; index++)
            {
                var member = team.Members.FirstOrDefault(candidate => candidate.Id == starters[index].MemberId);
                if (member == null)
                    throw new ArgumentException("The snapshotted club has no matching FPS starter for the recorded simulation.", nameof(team));
                var person = member.Draft.PlayerIdentity;
                portraits[index] = new Portrait(member.Id, person.Figure, person.CustomFigure);
            }
            return new TeamAppearance(team.Id, team.Name, team.BadgeFigure, portraits);
        }

        public LegacyOpeningFpsReplayPlayback CreatePlayback(int playerRounds, int opponentRounds) =>
            new(this, playerRounds, opponentRounds);

        internal bool Matches(LegacyOpeningLeague.PlayerFixture fixture, int seed, int mapId) =>
            Input.Seed == seed && Input.MapId == mapId && FirstTeam.TeamId == fixture.Team1Id && SecondTeam.TeamId == fixture.Team2Id;

        internal Saved CaptureCheckpoint() => new()
        {
            version = FormatVersion,
            rules = (int)Input.Rules,
            finishedTick = FinishedTick,
            firstOnOffense = !Input.FirstOnDefense,
            knifeRound = Input.IncludesKnifeRound,
            firstForceBuyTendency = Input.FirstForceBuyTendency,
            secondForceBuyTendency = Input.SecondForceBuyTendency,
            first = new SavedTeam(FirstTeam, Input.First),
            second = new SavedTeam(SecondTeam, Input.Second),
            tactics = new[] { Encode(Input.FirstDefenseTacticId), Encode(Input.FirstOffenseTacticId),
                Encode(Input.SecondDefenseTacticId), Encode(Input.SecondOffenseTacticId) },
            tacticRatings = Input.TacticRatings.ToArray(),
            commands = Commands.Select(command => new SavedCommand(command)).ToArray()
        };

        private static int Encode(int? tacticId) => tacticId ?? DefaultTactic;
        private static int? Decode(int tacticId) => tacticId == DefaultTactic ? null : tacticId;

        [Serializable]
        internal sealed class Saved
        {
            public int version, rules, finishedTick;
            public int firstForceBuyTendency, secondForceBuyTendency;
            public bool firstOnOffense, knifeRound;
            public SavedTeam first, second;
            public int[] tactics;
            public LegacyFpsTacticRating[] tacticRatings;
            public SavedCommand[] commands;

            // The envelope still identifies participants when this build cannot simulate the rules.
            internal bool HasUnsupportedRules => version == FormatVersion &&
                !LegacyFpsMatchInput.Supports((LegacyFpsRulesVersion)rules);

            internal void ValidateRoster(LegacyOpeningLeague.PlayerFixture fixture, LegacyOpeningFpsScorecard statistics)
            {
                if (finishedTick <= 0 || tactics?.Length != 4 ||
                    first?.teamId != fixture.Team1Id || second?.teamId != fixture.Team2Id ||
                    first.players?.Length != 5 || second.players?.Length != 5)
                    throw new InvalidDataException("Invalid FPS recording teams or participants.");
                var ids = first.players.Concat(second.players).Select(player => player.id).ToArray();
                if (ids.Distinct().Count() != 10 || (statistics != null &&
                    !ids.SequenceEqual(statistics.Players.Select(player => player.MemberId))))
                    throw new InvalidDataException("Invalid FPS recording teams or participants.");
            }

            internal LegacyOpeningFpsReplay Restore(int seed, int mapId)
            {
                // Score-only saves and recordings with unknown versions retain their result page.
                var matchRules = (LegacyFpsRulesVersion)rules;
                if (version != FormatVersion || !LegacyFpsMatchInput.Supports(matchRules))
                    return null;
                if (tactics?.Length != 4 || first?.players?.Length != 5 || second?.players?.Length != 5)
                    throw new InvalidDataException("The FPS replay is missing its original tactics or starters.");
                try
                {
                    var input = new LegacyFpsMatchInput(seed, first.RestoreStarters(matchRules), second.RestoreStarters(matchRules),
                        Decode(tactics[0]), Decode(tactics[1]), Decode(tactics[2]), Decode(tactics[3]), mapId, tacticRatings,
                        firstOnDefense: !firstOnOffense, includesKnifeRound: knifeRound, rules: matchRules,
                        firstForceBuyTendency: matchRules >= LegacyFpsRulesVersion.V12 ? firstForceBuyTendency : 2,
                        secondForceBuyTendency: matchRules >= LegacyFpsRulesVersion.V12 ? secondForceBuyTendency : 2);
                    return new LegacyOpeningFpsReplay(input, first.RestoreAppearance(), second.RestoreAppearance(),
                        (commands ?? Array.Empty<SavedCommand>()).Select(command => command.Restore()).ToArray(), finishedTick);
                }
                catch (ArgumentException exception)
                {
                    throw new InvalidDataException("Invalid FPS replay capture in checkpoint.", exception);
                }
            }
        }

        [Serializable]
        internal sealed class SavedTeam
        {
            public int teamId;
            public string name, badgeFigure;
            public SavedPlayer[] players;

            internal SavedTeam(TeamAppearance team, IReadOnlyList<LegacyFpsStarter> starters)
            {
                (teamId, name, badgeFigure) = (team.TeamId, team.Name, team.BadgeFigure);
                players = starters.Select((starter, index) => new SavedPlayer(starter, team.Portraits[index])).ToArray();
            }

            internal LegacyFpsStarter[] RestoreStarters(LegacyFpsRulesVersion rules) => players.Select(player =>
                new LegacyFpsStarter(player.id, player.nickname, player.abilities,
                    rules >= LegacyFpsRulesVersion.V9 ? player.overallRating : null,
                    rules >= LegacyFpsRulesVersion.V11 ? player.ak47CriticalBonus : 0f,
                    rules >= LegacyFpsRulesVersion.V11
                        ? LegacyOpeningFpsResearch.ReplaySkills(player.skillIds, player.ak47CriticalBonus) : null)).ToArray();

            internal TeamAppearance RestoreAppearance() => new(teamId, name, badgeFigure,
                players.Select(player => new Portrait(player.id, player.figure, player.customFigure)).ToArray());
        }

        [Serializable]
        internal struct SavedPlayer
        {
            public int id;
            public string nickname, figure, customFigure;
            public float[] abilities;
            public float overallRating;
            public float ak47CriticalBonus;
            public int[] skillIds;

            internal SavedPlayer(LegacyFpsStarter starter, Portrait portrait) =>
                (id, nickname, figure, customFigure, abilities, overallRating, ak47CriticalBonus, skillIds) =
                    (starter.MemberId, starter.Nickname, portrait.Figure, portrait.CustomFigure, starter.Abilities.ToArray(),
                        starter.OverallRating, starter.Ak47CriticalBonus, starter.SkillIds.ToArray());
        }

        [Serializable]
        internal struct SavedCommand
        {
            public int tick, round, side, tacticId;
            public bool defense;
            public LegacyFpsBuyMode buyMode;
            public LegacyFpsEquipmentOrder[] equipment;

            internal SavedCommand(LegacyFpsTacticCommand command) => (tick, round, side, tacticId, defense, buyMode, equipment) =
                (command.Tick, command.Round, command.Side, Encode(command.TacticId), command.IsDefense, command.BuyMode,
                    command.Equipment?.ToArray());

            internal LegacyFpsTacticCommand Restore()
            {
                if (buyMode != LegacyFpsBuyMode.Custom && equipment is { Length: > 0 })
                    throw new InvalidDataException("A non-custom FPS instruction contains an equipment assignment.");
                return new LegacyFpsTacticCommand(tick, round, side, defense, Decode(tacticId), buyMode,
                    buyMode == LegacyFpsBuyMode.Custom ? equipment ?? Array.Empty<LegacyFpsEquipmentOrder>() : null);
            }
        }
    }

    public sealed class LegacyOpeningFpsReplayPlayback
    {
        private readonly LegacyOpeningFpsReplay replay;
        private readonly LegacyFpsMatchSimulation simulation;
        private readonly int playerRounds, opponentRounds;
        private int nextCommand;

        public LegacyFpsBattlefield Battlefield => simulation.Battlefield;
        public int ElapsedTicks => simulation.ElapsedTicks;
        internal int CompletedRounds => simulation.Rounds.Count;
        internal bool HasHistoryEvent => simulation.HasHistoryEvent;

        internal LegacyOpeningFpsReplayPlayback(LegacyOpeningFpsReplay replay, int playerRounds, int opponentRounds,
            bool recordPresetReceipts = false)
        {
            this.replay = replay;
            this.playerRounds = playerRounds;
            this.opponentRounds = opponentRounds;
            simulation = new LegacyFpsMatchSimulation(replay.Input) { RecordPresetReceipts = recordPresetReceipts };
        }

        public LegacyFpsMatchFrame Capture() => simulation.Capture();

        internal static void ApplyCommands(LegacyFpsMatchSimulation simulation,
            IReadOnlyList<LegacyFpsTacticCommand> commands, ref int nextCommand)
        {
            while (nextCommand < commands.Count && commands[nextCommand].Tick == simulation.ElapsedTicks)
            {
                var command = commands[nextCommand++];
                bool opening = command.Round == 1;
                bool applied = opening
                    ? simulation.IsRoundDefense(command.Side, true) == command.IsDefense &&
                        simulation.TrySetOpeningRoundPlan(command.Side, command.TacticId, command.BuyMode, command.Equipment)
                    : simulation.NextRound == command.Round && simulation.IsNextRoundDefense(command.Side) == command.IsDefense &&
                        simulation.TrySetNextRoundPlan(command.Side, command.TacticId, command.BuyMode, command.Equipment);
                if (!applied)
                    throw new InvalidDataException("The saved FPS instruction cannot be applied in this round.");
            }
        }

        public void AdvanceTick()
        {
            if (ElapsedTicks >= replay.FinishedTick)
                return;

            ApplyCommands(simulation, replay.Commands, ref nextCommand);
            int rounds = simulation.Rounds.Count;
            simulation.AdvanceTick();
            if (simulation.Rounds.Count != rounds || ElapsedTicks == replay.FinishedTick)
            {
                var frame = simulation.Capture();
                if (frame.WinnerSide.HasValue != (ElapsedTicks == replay.FinishedTick) ||
                    (frame.WinnerSide.HasValue && (frame.FirstScore != playerRounds || frame.SecondScore != opponentRounds ||
                        nextCommand != replay.Commands.Count)))
                    throw new InvalidDataException("FPS playback disagrees with the saved finish time or score.");
            }
        }
    }
}
