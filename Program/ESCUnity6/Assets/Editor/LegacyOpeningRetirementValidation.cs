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
            const int seed = 17793;
            var identity = new LegacyOpeningLeague.ClubIdentity("Retirement Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, seed, 38467);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();
            var close = (DateTime)closeFor.Invoke(null, new[] { InvokeRetirement(league, "GetPromotionLeague") });
            DateTime window = close.Date.AddDays(3);
            DateTime signing = league.OpeningDate;
            var market = RetireProperty(league, "Recruitment");
            const int sequence = 4;
            var candidate = ((IEnumerable)InvokeRetirement(market, "Market", signing)).Cast<object>()
                .Single(item => (int)item.GetType().GetField("Sequence", Internal).GetValue(item) == sequence);
            int id = (int)InvokeRetirement(league, "RecruitedMemberId", sequence);
            var player = (LegacyStarterRoster.Starter)candidate.GetType().GetField("Player", Internal).GetValue(candidate);
            var choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 3, 0, 0 }, null);
            Require((bool)InvokeRetirement(market, "TrySign", candidate, signing, choice),
                "The retirement regression fixture must sign the veteran.");
            ExerciseRetirement(league, id, signing, window, player.Positions[0]);
            Debug.Log($"Opening retirement validation passed for seed {seed}, member {id} on {window:yyyy-MM-dd}.");
        }

        private static void ExerciseRetirement(LegacyOpeningLeague league, int id, DateTime signing, DateTime window, string position)
        {
            var reserves = (System.Collections.Generic.IReadOnlyList<LegacyOpeningLeague.LeagueMember>)RetireProperty(league, "Reserves");
            var member = reserves.Single(item => item.Id == id);
            int slot = Array.FindIndex(RetirementLineup(league), player => player.Draft.Positions[0] == position);
            Require(slot >= 0, "The retiring veteran needs a matching starter.");
            LegacyOpeningMobaTactics Tactics(LegacyOpeningLeague state) =>
                ((LegacyOpeningLeague.LeagueTeam)RetireProperty(state, "PlayerTeam")).MobaTactics;
            var promoted = RetirementLineup(league)[slot];
            var returningPicks = Tactics(league).GetPickPreferences(slot).ToArray();
            Require((bool)InvokeRetirement(league, "TryStartReserve", member, slot),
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
            Require(RetirementLineup(restored)[4].Id == promoted.Id &&
                Tactics(league).GetPickPreferences(4).SequenceEqual(returningPicks) &&
                Tactics(restored).GetPickPreferences(4).SequenceEqual(returningPicks),
                "The first reserve keeps their personal picks when promoted after retirement.");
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
            ValidateRetiredPlayerCard(restored, window, notice);
            ValidateRegenYouth(league, restored, window, archived);
            read.SetValue(notice, true);
            InvokeRetirement(restored, "AdvanceRetirements", window.AddDays(2));
            var (second, _) = Reload(restored, window.AddDays(2));
            Require(!(bool)RetireProperty(second, "HasPendingRetirementMail") &&
                !((IEnumerable)RetireProperty(second, "RetirementReports")).Cast<object>().Any(),
                "The read receipt must persist and the original report queue must consume a lone entry before delivery.");
            ValidateRetirementTable(second, RetireProperty(second, "RetirementHistory"), id);
            ValidateLegacyRetirementReport(restored, window.AddDays(2), id);
        }

        private static void ValidateRegenYouth(LegacyOpeningLeague league, LegacyOpeningLeague restored, DateTime day,
            LegacyOpeningLeague.LeagueMember former)
        {
            object market = RetireProperty(league, "Recruitment");
            object restoredMarket = RetireProperty(restored, "Recruitment");
            object youth = ((IEnumerable)InvokeRetirement(market, "UndiscoveredYouth", day)).Cast<object>().Single();
            object reloaded = ((IEnumerable)InvokeRetirement(restoredMarket, "UndiscoveredYouth", day)).Cast<object>().Single();
            var candidate = (LegacyStarterRoster.Starter)youth.GetType().GetField("Player", Internal).GetValue(youth);
            var actual = (LegacyStarterRoster.Starter)reloaded.GetType().GetField("Player", Internal).GetValue(reloaded);
            var expires = (DateTime)reloaded.GetType().GetField("Expires", Internal).GetValue(reloaded);
            Require(candidate.TemplateId == former.Draft.TemplateId && actual.PlayerIdentity.Name == candidate.PlayerIdentity.Name &&
                actual.PlayerIdentity.BirthDate == candidate.PlayerIdentity.BirthDate && actual.Abilities.SequenceEqual(candidate.Abilities) &&
                (expires - day).Days is >= 29 and <= 88,
                "The saved retirement must regenerate the same unscouted free agent from the original template.");
            Require(!((IEnumerable)InvokeRetirement(restoredMarket, "Market", day)).Cast<object>().Contains(reloaded),
                "New retirement youth remain unlisted in the player-facing market until discovered.");
            Require(((IEnumerable)InvokeRetirement(restoredMarket, "UndiscoveredYouth", expires.AddDays(-1))).Cast<object>().Contains(reloaded) &&
                !((IEnumerable)InvokeRetirement(restoredMarket, "UndiscoveredYouth", expires)).Cast<object>().Any(),
                "Unscouted retirement youth must recycle on the original free-agent expiry day.");
        }

        private static void ValidateLegacyRetirementReport(LegacyOpeningLeague league, DateTime date, int memberId)
        {
            var checkpoint = InvokeRetirement(league, "CaptureCheckpoint", date);
            var type = checkpoint.GetType();
            var reportsField = type.GetField("retirementReports");
            var reportType = reportsField.FieldType.GetElementType();
            var report = Activator.CreateInstance(reportType);
            reportType.GetField("dayTicks").SetValue(report, date.Ticks);
            var oldReports = Array.CreateInstance(reportType, 1);
            oldReports.SetValue(report, 0);
            reportsField.SetValue(checkpoint, oldReports);
            var json = JsonUtility.ToJson(checkpoint).Replace(",\"memberIds\":[]", "");
            var saved = JsonUtility.FromJson(json, type);
            var (restored, _) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(saved, "Restore");
            var restoredReport = ((IEnumerable)RetireProperty(restored, "RetirementReports")).Cast<object>().Single();
            var notices = (IEnumerable)restoredReport.GetType().GetField("Members", Internal).GetValue(restoredReport);
            var notice = notices.Cast<object>().Single();
            var member = (LegacyOpeningLeague.LeagueMember)notice.GetType().GetField("Member", Internal).GetValue(notice);
            Require(member.Id == memberId, "Previously delivered retirement mail must remain readable when its save predates member snapshots.");
        }

        private static void ValidateRetirementTable(LegacyOpeningLeague league, object members, int memberId)
        {
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var panel = new GameObject("Retirement Table Test", typeof(RectTransform));
            try
            {
                int clicked = 0;
                const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
                var noticeType = typeof(LegacyOpeningLeague).GetNestedType("RetirementNotice", BindingFlags.NonPublic);
                var method = typeof(LegacyOpeningRegularSeasonValidation).GetMethod(nameof(RecordRetiredClick),
                    BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(noticeType);
                Action<int> record = id => clicked = id;
                var open = method.CreateDelegate(typeof(Action<>).MakeGenericType(noticeType), record);
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningRetirementMailTable", true);
                var table = Activator.CreateInstance(type, fields, null, new object[]
                {
                    (RectTransform)panel.transform, league, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), "退役名单", open
                }, null);
                var content = panel.transform.GetChild(0);
                foreach (int value in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(language, value);
                    InvokeRetirement(table, "Show", members);
                    Require(content.Find("title/age").GetComponent<UnityEngine.UI.Text>().text == (value == 1 ? "Age" : "年龄") &&
                        content.Find("TeamMember").GetChild(1).Find("state").GetComponent<UnityEngine.UI.Text>().text ==
                            (value == 1 ? "Retired" : "退役"),
                        "Retirement headings and reused rows must follow language changes.");
                }
                var sorted = content.Find("title/age");
                sorted.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                var row = (RectTransform)content.Find("TeamMember").GetChild(1);
                Require(sorted.GetChild(0).gameObject.activeSelf && row.gameObject.activeSelf && row.rect.height > 0f &&
                    row.Find("state").GetComponent<UnityEngine.UI.Text>().text == "退役",
                    "The original retirement report must expose its columns and populated rows.");
                row.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Require(clicked == memberId, "Opening a retirement report row must use the archived player.");
            }
            finally
            {
                if (existed)
                    PlayerPrefs.SetInt(language, previous);
                else
                    PlayerPrefs.DeleteKey(language);
                UnityEngine.Object.DestroyImmediate(panel);
            }
        }

        private static void RecordRetiredClick<T>(Action<int> record, T notice)
        {
            var member = (LegacyOpeningLeague.LeagueMember)typeof(T).GetField("Member", Internal).GetValue(notice);
            record(member.Id);
        }

        private static LegacyOpeningLeague.LeagueMember[] RetirementLineup(LegacyOpeningLeague league) =>
            ((LegacyOpeningLeague.LeagueTeam)RetireProperty(league, "PlayerTeam")).Members.ToArray();

        private static object RetireProperty(object target, string name) =>
            target.GetType().GetProperty(name, Internal).GetValue(target);

        private static object InvokeRetirement(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Internal).Invoke(target, args);
    }
}
