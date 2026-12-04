using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningValidation
    {
        [MenuItem("Tools/ESports Club/Validate Original Opening Data")]
        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", Game.MOBA, 2, Finance.Normal);
            Require(config.Division == "CN" && config.LeagueId == 231 && config.ClubSlots.Count == 12,
                "China MOBA level 2 should resolve to the original 12-club league 231.");
            Require(config.InitialFunds == 300000 && config.InitialCredit == 5,
                "Normal finance should use the original funds and credit.");
            Require(config.PlayerSlotIndex == 3 && config.PlayerSlot.ClubId == 1043 &&
                config.PlayerSlot.Name == "APPA" && config.PlayerSlot.TeamTemplateId == 22302,
                "The player must replace the fourth configuration slot.");
            Require(config.PlayerSlot.FixedMemberIds.Count == 0 &&
                config.PlayerSlot.RandomMembers.Take(5).Select(template => template.Id)
                    .SequenceEqual(new[] { 2231004, 2232004, 2233004, 2234004, 2235004 }),
                "The original random member template order must be retained.");
            var top = config.PlayerSlot.RandomMembers[0];
            Require(top.AbilityLevel == 1211 && top.MinAge == 17 && top.MaxAge == 23 &&
                top.Positions.SequenceEqual(new[] { "team_top" }),
                "The top lane starter should reference the original ability, age range and position pool.");
            Require(config.Nicknames.Contains("3Points") && config.FirstNames.Contains("\u4E16") &&
                config.LastNames.Contains("\u674E"), "The name pools must retain the original Chinese characters.");

            var matches = LegacyRegularSchedule.BuildFirstSeason(config, LegacyOpeningConfig.StartDate);
            var first = matches.First(match => match.ScheduledClub1Id == config.PlayerSlot.ClubId ||
                match.ScheduledClub2Id == config.PlayerSlot.ClubId);
            Require(first.MatchId == 3 && first.RoundIndex == 0 && first.ScheduledClub1Id == 1048 &&
                first.ScheduledClub2Id == 1043 && config.ClubSlots.Single(slot => slot.ClubId == 1048).Name == "Mad Dog" &&
                first.Date == new DateTime(2017, 2, 3, 11, 0, 0),
                "The first fixture should be against Mad Dog at 11:00 on February 3.");
            Require(first.GetClubModeSides(config.PlayerSlot.ClubId) == (1043, 1048),
                "Club mode should place the player on side one without changing the schedule order.");
            Require(matches.Count == 132 && matches.Select(match => match.RoundIndex).Distinct().Count() == 22,
                "The original double round robin should contain 22 rounds and 132 fixtures.");

            // Fingerprint of all fixtures from the Unity 5 rules and league 231 data, in original match ID order.
            string rows = string.Join("\n", matches.Select(m => FormattableString.Invariant(
                $"{m.SeasonId},{m.MatchId},{m.RoundIndex},{m.Date:yyyyMMddHH},{m.Team1Index},{m.Team2Index},{m.ScheduledClub1Id},{m.ScheduledClub2Id},{m.MatchType}")));
            using var sha256 = SHA256.Create();
            string digest = BitConverter.ToString(sha256.ComputeHash(Encoding.ASCII.GetBytes(rows)))
                .Replace("-", "").ToLower(CultureInfo.InvariantCulture);
            Require(digest == "2f9b9afc758fa33ce0e1c7d0a2d4bb0cc130a7ead1af2adb2c99055cca9a81e3",
                $"The regular schedule differs from the original source fixture set: {digest}.");

            RequireRejected(() => LegacyOpeningConfig.Load("INVALID", Game.MOBA, 2, Finance.Normal), "nation");
            RequireRejected(() => LegacyOpeningConfig.Load("CHN", Game.MOBA, 5, Finance.Normal), "level");
            RequireRejected(() => LegacyOpeningConfig.Load("CHN", (Game)99, 2, Finance.Normal), "game");
            Debug.Log("Legacy opening validation passed: league 231, 12 club slots, 22 rounds, 132 fixtures.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static void RequireRejected(Action action, string parameter)
        {
            try
            {
                action();
            }
            catch (ArgumentException error) when (error.ParamName == parameter)
            {
                return;
            }
            throw new InvalidOperationException($"Opening configuration accepted invalid '{parameter}'.");
        }
    }
}
