using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningFpsScorecard
    {
        [Serializable]
        public sealed class TeamSnapshot
        {
            [SerializeField] private int teamId;
            [SerializeField] private string name, badgeFigure;

            public int TeamId => teamId;
            public string Name => name;
            public string BadgeFigure => badgeFigure;

            internal TeamSnapshot(Team team) =>
                (teamId, name, badgeFigure) = (team.Id, team.Name, team.BadgeFigure);

            internal TeamSnapshot(LegacyOpeningFpsReplay.TeamAppearance team) =>
                (teamId, name, badgeFigure) = (team.TeamId, team.Name, team.BadgeFigure);

            internal bool IsValid
            {
                get
                {
                    var parts = badgeFigure?.Split('_');
                    return teamId > 0 && name != null && parts?.Length == 6 && parts.All(part =>
                        int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _));
                }
            }
        }

        [Serializable]
        public sealed class Player
        {
            [SerializeField] private int side, slot, memberId, kills, deaths, assists, shots, hits, headshots, headshotKills, totalSpend;
            [SerializeField] private string nickname, figure, customFigure;
            // Optional for older scorecards and scorecards reconstructed solely from replay input.
            [SerializeField] private string nation, region;
            [SerializeField] private string[] positions;
            [SerializeField] private float damage, rating, overallAbility;

            public int Side => side;
            public int Slot => slot;
            public int MemberId => memberId;
            public int Kills => kills;
            public int Deaths => deaths;
            public int Assists => assists;
            public int Shots => shots;
            // Earlier scorecards only stored totals. A missing breakdown is distinct from zero shots.
            [SerializeField] private bool hasAwpStats;
            [SerializeField] private int awpShots, awpHits;
            public bool HasAwpStats => hasAwpStats;
            public int AwpShots => awpShots;
            public int AwpHits => awpHits;
            public int Hits => hits;
            public int Headshots => headshots;
            public int HeadshotKills => headshotKills;
            public int TotalSpend => totalSpend;
            public string Nickname => nickname;
            public string Figure => figure;
            public string CustomFigure => customFigure;
            public float Damage => damage;
            public float Rating => rating;
            internal float OverallAbility => overallAbility;
            internal string Nation => nation;
            internal string Region => region;
            internal IReadOnlyList<string> Positions => positions ?? Array.Empty<string>();

            internal Player(LegacyFpsPlayerFrame frame, LegacyStarterRoster.Starter starter)
                : this(frame, starter.PlayerIdentity.Figure, starter.PlayerIdentity.CustomFigure, starter.GetOverallAbility())
            {
                nation = starter.PlayerIdentity.Nation;
                region = starter.PlayerIdentity.Region;
                positions = starter.Positions.ToArray();
            }

            internal Player(LegacyFpsPlayerFrame frame, string figure, string customFigure, float overallAbility)
            {
                (side, slot, memberId, nickname) = (frame.Side, frame.Slot, frame.MemberId, frame.Nickname);
                (this.figure, this.customFigure, this.overallAbility) = (figure, customFigure, overallAbility);
                (kills, deaths, assists) = (frame.Kills, frame.Deaths, frame.Assists);
                (shots, hits, headshots, headshotKills) = (frame.Shots, frame.Hits, frame.Headshots, frame.HeadshotKills);
                (hasAwpStats, awpShots, awpHits) = (true, frame.AwpShots, frame.AwpHits);
                (totalSpend, damage, rating) = (frame.TotalSpend, frame.Damage, frame.Rating);
            }

            internal bool IsValid => side is 0 or 1 && slot is >= 0 and < 5 && memberId > 0 && nickname != null &&
                (!string.IsNullOrEmpty(figure) || !string.IsNullOrEmpty(customFigure)) &&
                kills >= 0 && deaths >= 0 && assists >= 0 && shots >= 0 && hits >= 0 && hits <= shots &&
                (hasAwpStats || awpShots == 0) && awpShots >= 0 && awpHits >= 0 && awpHits <= awpShots &&
                awpShots <= shots && awpHits <= hits && awpShots - awpHits <= shots - hits &&
                headshots >= 0 && headshots <= hits && headshotKills >= 0 && headshotKills <= headshots && headshotKills <= kills &&
                totalSpend >= 0 && float.IsFinite(damage) && damage >= 0 && float.IsFinite(rating) && rating >= 0 &&
                float.IsFinite(overallAbility) && overallAbility >= 0;
        }

        [Serializable]
        internal sealed class Saved
        {
            public int version;
            public int firstRounds, secondRounds;
            public TeamSnapshot first, second;
            public Player[] players;

            internal LegacyOpeningFpsScorecard Restore() => version == FormatVersion ?
                new LegacyOpeningFpsScorecard(firstRounds, secondRounds, first, second, players) : null;
        }

        private const int FormatVersion = 1;
        private readonly int firstRounds, secondRounds;

        public int WinnerSide => firstRounds > secondRounds ? 0 : 1;
        public TeamSnapshot FirstTeam { get; }
        public TeamSnapshot SecondTeam { get; }
        public IReadOnlyList<Player> Players { get; }

        private LegacyOpeningFpsScorecard(int firstRounds, int secondRounds, TeamSnapshot firstTeam, TeamSnapshot secondTeam, Player[] players)
        {
            if (firstTeam?.IsValid != true || secondTeam?.IsValid != true || firstTeam.TeamId == secondTeam.TeamId ||
                players?.Length != 10 || players.Any(player => player?.IsValid != true) ||
                players.Select(player => player.Side * 5 + player.Slot).Distinct().Count() != 10 ||
                players.Select(player => player.MemberId).Distinct().Count() != 10)
                throw new InvalidDataException("Invalid FPS scorecard: expected both clubs and ten distinct starting slots.");

            this.firstRounds = firstRounds;
            this.secondRounds = secondRounds;
            FirstTeam = firstTeam;
            SecondTeam = secondTeam;
            Players = Array.AsReadOnly(players.OrderBy(player => player.Side).ThenBy(player => player.Slot).ToArray());
        }

        public static LegacyOpeningFpsScorecard Capture(LegacyFpsMatchFrame finalFrame, Team firstTeam, Team secondTeam)
        {
            if (finalFrame == null)
                throw new ArgumentNullException(nameof(finalFrame));
            if (!finalFrame.WinnerSide.HasValue)
                throw new InvalidOperationException("Only the completed FPS match can supply a scorecard.");
            if (firstTeam == null || secondTeam == null)
                throw new ArgumentException("The scorecard needs both teams from kick-off.");

            var rosters = new[] { firstTeam, secondTeam };
            var players = new Player[finalFrame.Players.Count];
            for (int index = 0; index < players.Length; index++)
            {
                var source = finalFrame.Players[index];
                var member = rosters[source.Side].Members.FirstOrDefault(candidate => candidate.Id == source.MemberId);
                if (member == null)
                    throw new InvalidDataException("The final FPS player was not in the opening team.");
                players[index] = new Player(source, member.Draft);
            }
            return new LegacyOpeningFpsScorecard(finalFrame.FirstScore, finalFrame.SecondScore, new TeamSnapshot(firstTeam),
                new TeamSnapshot(secondTeam), players);
        }

        internal static LegacyOpeningFpsScorecard CaptureReplay(LegacyOpeningFpsReplay replay, int firstRounds, int secondRounds)
        {
            var playback = replay.CreatePlayback(firstRounds, secondRounds);
            while (playback.ElapsedTicks < replay.FinishedTick)
                playback.AdvanceTick();

            var finalFrame = playback.Capture();
            var players = finalFrame.Players.Select(frame =>
            {
                var team = frame.Side == 0 ? replay.FirstTeam : replay.SecondTeam;
                var starters = frame.Side == 0 ? replay.Input.First : replay.Input.Second;
                var portrait = team.Portraits[frame.Slot];
                return new Player(frame, portrait.Figure, portrait.CustomFigure, starters[frame.Slot].Abilities.Average());
            }).ToArray();
            return new LegacyOpeningFpsScorecard(finalFrame.FirstScore, finalFrame.SecondScore,
                new TeamSnapshot(replay.FirstTeam), new TeamSnapshot(replay.SecondTeam), players);
        }

        internal bool Matches(LegacyOpeningLeague.PlayerFixture fixture, int playerRounds, int opponentRounds, LegacyOpeningFpsReplay replay) =>
            firstRounds == playerRounds && secondRounds == opponentRounds &&
            FirstTeam.TeamId == fixture.Team1Id && SecondTeam.TeamId == fixture.Team2Id &&
            (replay == null || Players.Select(player => player.MemberId)
                .SequenceEqual(replay.Input.First.Concat(replay.Input.Second).Select(player => player.MemberId)));

        internal Saved CaptureCheckpoint() => new()
        {
            version = FormatVersion, firstRounds = firstRounds, secondRounds = secondRounds,
            first = FirstTeam, second = SecondTeam, players = Players.ToArray()
        };
    }
}
