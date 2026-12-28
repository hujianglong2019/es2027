using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Configuration;
using UnityEngine;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningMatchFollowers
    {
        private sealed class Division
        {
            internal readonly int[] Gain, Threshold;
            internal readonly float WinMin, WinMax, LossMin, LossMax;

            internal Division(LuaTable row, int level)
            {
                const string name = "CfgFansAdd";
                Gain = Integers(row, "addFans", name);
                Threshold = Integers(row, "maxFans", name);
                using var win = Table(row, "addFansRange", name);
                using var loss = Table(row, "reduceFansRange", name);
                WinMin = (float)Number(win, 1, name);
                WinMax = (float)Number(win, 2, name);
                LossMin = (float)Number(loss, 1, name);
                LossMax = (float)Number(loss, 2, name);
                if (Integer(row, "leagueLevel", name) != level || Gain.Length == 0 || Gain.Length != Threshold.Length ||
                    Gain.Any(value => value <= 0) || Threshold.Any(value => value <= 0) ||
                    !(WinMin > 0f && WinMax >= WinMin && float.IsFinite(WinMax)) ||
                    !(LossMin > 0f && LossMax >= LossMin && float.IsFinite(LossMax)))
                    throw new InvalidDataException("Invalid original match followers table.");
            }
        }

        private static readonly Lazy<Division[]> Original = new(() =>
        {
            using var lua = new LuaEnv();
            using var rows = LuaConfigLoader.LoadTable(lua,
                Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgFansAdd.lua"), "CfgFansAdd");
            return Enumerable.Range(1, 4).Select(level =>
            {
                using var row = Table(rows, level, "CfgFansAdd");
                return new Division(row, level);
            }).ToArray();
        });

        internal static (int Base, int Audience) Calculate(int level, int clubCount, int clubRank, int playerRank,
            int current, bool won, float audience, (float Chance, float Gain) gym, System.Random random)
        {
            var division = Original.Value[level - 1];
            int group = Math.Min(division.Gain.Length - 1, clubRank / Math.Max(1, clubCount / division.Gain.Length));
            if (!won)
                return (-Math.Min(current, (int)(division.Gain[group] * Roll(division.LossMin, division.LossMax))), 0);

            float min = division.WinMin, max = division.WinMax;
            if (playerRank is >= 1 and <= 5)
            {
                float step = (max - min) / 5f;
                min += (5 - playerRank) * step;
                max = min + step;
            }
            int gain = (int)(division.Gain[group] * Roll(min, max));
            if (current >= division.Threshold[group])
                gain = (int)(gain * .1f);
            else if (gym.Chance > 0 && random.NextDouble() < gym.Chance)
                gain = (int)(gain * (1f + gym.Gain));
            return (gain, (int)(gain * (audience - 1f)));

            float Roll(float low, float high) => low + (high - low) * (float)random.NextDouble();
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        internal long ClubFollowers(DateTime day) => AllPlayerMembers.Sum(member => (long)Endorsements.Fans(member, day));

        internal long PlayerValuation(LeagueMember member, DateTime day, long contractValue) =>
            MatchMail.FanDelta(member.Id, day) == 0 ? contractValue : config.Contracts.PlayerValueForFans(member.Draft, Endorsements.Fans(member, day));

        internal Dictionary<int, int> MatchFollowerRanks(PlayerFixture fixture)
        {
            var ranks = new Dictionary<int, int>();
            if (GameType == LegacyOpeningConfig.Game.FPS)
            {
                foreach (var game in GetFpsGames(fixture))
                    if (game.Statistics is { } fps)
                        AddRanks(fps.Players.Where(player => player.Side == 0)
                            .Select(player => (player.MemberId, LegacyOpeningTraining.MatchRating(player.Kills, player.Deaths, player.Assists))));
            }
            else
            {
                // The original final result keeps the first participation for each distinct player in a series.
                foreach (var game in GetMobaGames(fixture))
                    if (game.Statistics is { } scorecard)
                        AddRanks(scorecard.Player.Select(player => (player.MemberId,
                            LegacyOpeningTraining.MatchRating(player.Kills, player.Deaths, player.Assists))));
            }
            return ranks;

            void AddRanks(IEnumerable<(int MemberId, float Rating)> participants)
            {
                var players = participants.ToArray();
                foreach (var player in players)
                    ranks.TryAdd(player.MemberId, 1 + players.Count(other => other.Rating > player.Rating));
            }
        }

        internal LegacyOpeningMatchMail.FollowerChange[] MatchFollowerChanges(PlayerFixture fixture)
        {
            var ranks = MatchFollowerRanks(fixture);
            if (ranks.Count == 0)
                return Array.Empty<LegacyOpeningMatchMail.FollowerChange>();

            var enrolled = LeagueOptions.Single(option => option.Id == GetEnrolledLeagueId(fixture.Date));
            // EMMatch reads the league table before it adds the result to the standings.
            var standings = CalculateStandings(GetActiveRegularFixtures(fixture.Date), fixture.Date.Date, fixture);
            int clubRank = Math.Max(0, standings.Rows.FirstOrDefault(row => row.IsPlayer).Rank - 1);
            var (blue, red) = MatchMail.SeriesScore(fixture);
            var gym = Construction.GetGymFollowersOn(fixture.Date);
            float audience = Publicity.AudienceFollowers(fixture.Date);
            var roster = AllPlayerMembers.ToDictionary(member => member.Id);
            var changes = new List<LegacyOpeningMatchMail.FollowerChange>(ranks.Count);
            foreach (var (id, rank) in ranks)
            {
                if (!roster.TryGetValue(id, out var member))
                    continue;
                var random = new System.Random(unchecked(gameSeed ^ fixture.SeasonId * 397 ^
                    fixture.MatchId * 7919 ^ fixture.Date.DayOfYear * 1013 ^ id * 16777619));
                var delta = LegacyOpeningMatchFollowers.Calculate(enrolled.Level, enrolled.ClubCount, clubRank, rank,
                    Endorsements.Fans(member, fixture.Date), blue > red, audience, gym, random);
                changes.Add(new LegacyOpeningMatchMail.FollowerChange
                {
                    memberId = id, name = member.Draft.PlayerIdentity.Nickname ?? member.Draft.PlayerIdentity.Name ?? "",
                    baseAmount = delta.Base, audienceAmount = delta.Audience
                });
            }
            return changes.ToArray();
        }
    }
}
