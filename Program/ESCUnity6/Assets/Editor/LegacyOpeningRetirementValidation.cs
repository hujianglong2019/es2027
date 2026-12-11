using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateRetirement()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            object rules = config.GetType().GetProperty("RetirementRules", Internal).GetValue(config);
            bool Wants(int age, long expected, long salary, float sample) =>
                (bool)InvokeRetirement(rules, "WantsToRetire", age, expected, salary, sample);
            Require(!Wants(22, 1000, 1000, 0f) && Wants(23, 1000, 1000, 0.005f) &&
                !Wants(30, 1000, 1000, 0.02f) && !Wants(25, 1001, 1000, 0f) && !Wants(30, 1000, 0, 0f),
                "Retirement probability must preserve source row order, pay brackets and the missing-contract result.");
            var playerText = Resources.Load<GameObject>("UI/Club/mail_content_player_text");
            Require(playerText != null && playerText.transform.Find("Text").GetComponent<UnityEngine.UI.Text>() is { fontSize: 20 },
                "The individual notice must load the original text layout.");

            const BindingFlags internalStatic = BindingFlags.Static | BindingFlags.NonPublic;
            var closeFor = typeof(LegacyOpeningLeague).GetMethod("PromotionPlayoffDate", internalStatic);
            for (int seed = 17729; seed < 17829; seed++)
            {
                var identity = new LegacyOpeningLeague.ClubIdentity("Retirement Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
                var league = new LegacyOpeningLeague(config, identity, seed, 38467);
                league.SelectLeague(config.LeagueId);
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                league.ConfirmTeam();
                var close = (DateTime)closeFor.Invoke(null, new[] { InvokeRetirement(league, "GetPromotionLeague") });
                DateTime window = close.Date.AddDays(3);
                var market = RetireProperty(league, "Recruitment");
                var examined = new System.Collections.Generic.HashSet<int>();
                for (DateTime day = league.OpeningDate; day < league.RegularFixtures[0].Date.Date; day = day.AddDays(1))
                {
                    foreach (var candidate in ((IEnumerable)InvokeRetirement(market, "Market", day)).Cast<object>().ToArray())
                    {
                        const BindingFlags fields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                        var type = candidate.GetType();
                        int sequence = (int)type.GetField("Sequence", fields).GetValue(candidate);
                        if (!examined.Add(sequence))
                            continue;
                        int id = (int)InvokeRetirement(league, "RecruitedMemberId", sequence);
                        var player = (LegacyStarterRoster.Starter)type.GetField("Player", fields).GetValue(candidate);
                        var sample = (float)InvokeRetirement(league, "RetirementSample", window, id);
                        if (window.Year - player.PlayerIdentity.BirthDate.Year < 23 || sample >= 0.01f)
                            continue;
                        var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
                        var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 3, 0, 0 }, null);
                        if (!(bool)InvokeRetirement(market, "TrySign", candidate, day, choice))
                            continue;
                        ExerciseRetirement(league, id, day, window, player.Positions[0]);
                        Debug.Log($"Opening retirement validation passed for seed {seed}, member {id} on {window:yyyy-MM-dd}.");
                        return;
                    }
                }
            }
            throw new InvalidOperationException("No reproducible natural retirement fixture was found.");
        }

        private static void ExerciseRetirement(LegacyOpeningLeague league, int id, DateTime signing, DateTime window, string position)
        {
            var reserves = (System.Collections.Generic.IReadOnlyList<LegacyOpeningLeague.LeagueMember>)RetireProperty(league, "Reserves");
            var member = reserves.Single(item => item.Id == id);
            int slot = Array.FindIndex(RetirementLineup(league), player => player.Draft.Positions[0] == position);
            Require(slot >= 0 && (bool)InvokeRetirement(league, "TryStartReserve", member, slot),
                "The fixture must start a veteran alongside a same-position replacement.");
            InvokeRetirement(league, "ReplaceTrainingMember", member, 0f, new float[member.Draft.Abilities.Count], member.Draft.Endurance);
            var payroll = RetireProperty(league, "Payroll");
            DateTime payday = new(signing.Year, signing.Month, DateTime.DaysInMonth(signing.Year, signing.Month));
            InvokeRetirement(payroll, "ProcessDay", payday);
            SettleControlledRegularSeason(league, runnerUp: false);
            InvokeRetirement(league, "AdvancePromotionThrough", window);
            var prior = RetirementLineup(league).Select(item => item.Id).ToArray();
            InvokeRetirement(league, "AdvanceRetirements", window.AddDays(-1));
            Require(RetirementLineup(league).Select(item => item.Id).SequenceEqual(prior), "Retirement fired early.");
            InvokeRetirement(league, "AdvanceRetirements", window);
            InvokeRetirement(league, "AdvanceRetirements", window);
            Require(RetirementLineup(league).Length == 5 && !RetirementLineup(league).Any(item => item.Id == id) &&
                reserves.Count == 0 && (bool)RetireProperty(league, "HasPendingRetirementMail"),
                "Retirement must remove the member once, advance the first reserve and produce mandatory mail.");

            var livePayroll = ((IEnumerable)InvokeRetirement(payroll, "Capture")).Cast<object>().Single();
            var (restored, day) = Reload(league, window);
            var savedPayroll = ((IEnumerable)InvokeRetirement(RetireProperty(restored, "Payroll"), "Capture")).Cast<object>().Single();
            Require(JsonUtility.ToJson(livePayroll) == JsonUtility.ToJson(savedPayroll),
                "Retirement must preserve a payroll statement issued while the player was active.");
            Require(day == window && RetirementLineup(restored).Select(item => item.Id)
                .SequenceEqual(RetirementLineup(league).Select(item => item.Id)) &&
                (bool)RetireProperty(restored, "HasPendingRetirementMail"),
                $"Retirement lineup and unread mail must survive save and load. " +
                $"Day {day:yyyy-MM-dd}/{window:yyyy-MM-dd}, members {string.Join(",", RetirementLineup(restored).Select(member => member.Id))}/" +
                $"{string.Join(",", RetirementLineup(league).Select(member => member.Id))}, " +
                $"pending {RetireProperty(restored, "HasPendingRetirementMail")}.");
            var notice = ((IEnumerable)RetireProperty(restored, "RetiredPlayers")).Cast<object>().Single();
            var read = notice.GetType().GetField("Read", Internal);
            var archived = (LegacyOpeningLeague.LeagueMember)notice.GetType().GetField("Member", Internal).GetValue(notice);
            Require(archived.Id == id && archived.Draft.Abilities.Sum() == 0f,
                "The retirement archive must preserve the departing player's attributes.");
            read.SetValue(notice, true);
            InvokeRetirement(restored, "AdvanceRetirements", window.AddDays(2));
            var (second, _) = Reload(restored, window.AddDays(2));
            Require(!(bool)RetireProperty(second, "HasPendingRetirementMail") &&
                ((IEnumerable)RetireProperty(second, "RetirementReports")).Cast<object>().Count() == 1,
                "Reading the club notice and receiving the season list must persist independently.");
        }

        private static LegacyOpeningLeague.LeagueMember[] RetirementLineup(LegacyOpeningLeague league) =>
            ((LegacyOpeningLeague.LeagueTeam)RetireProperty(league, "PlayerTeam")).Members.ToArray();

        private static object RetireProperty(object target, string name) =>
            target.GetType().GetProperty(name, Internal).GetValue(target);

        private static object InvokeRetirement(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Internal).Invoke(target, args);
    }
}
