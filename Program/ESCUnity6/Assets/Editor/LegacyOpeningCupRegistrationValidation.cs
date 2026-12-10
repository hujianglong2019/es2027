using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningCupRegistrationValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly DateTime FebruaryMail = new(2017, 2, 1);
        private static readonly DateTime FebruaryQualifier = new(2017, 2, 14);

        internal static void Run(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var legacy = CreateClub(config);
            Check(!HasPending(Restore(legacy, legacy.OpeningDate, omitRegistration: true)),
                "A previous v1 save introduces no fictional January registration.");

            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
            try
            {
                ValidateRegistration(home, CreateClub(config));
                ValidateSkipAndCalendar(home, CreateClub(config));

                var disabled = CreateClub(config);
                disabled.Settings.SetEmailEnabled(Email.CupRegister, false);
                Invoke(Read(disabled, "CupRegistration"), "ProcessDay", FebruaryMail);
                Check(!HasPending(disabled), "The original disabled mail option does not issue a registration letter.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            Debug.Log("Original first-of-month cup registration, mandatory mailbox, calendar return and v1 persistence validated.");
        }

        private static void ValidateRegistration(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var registration = Read(league, "CupRegistration");
            Invoke(registration, "ProcessDay", FebruaryMail.AddDays(-1));
            Check(!HasPending(league), "The original CupRegister message cannot appear on January 31.");
            Invoke(home, "Show", league, FebruaryMail.AddDays(-1));
            var advancement = (IEnumerator)Invoke(home, "AdvanceToMatchDay", new DateTime(2017, 2, 3));
            while (advancement.MoveNext()) { }
            Check((DateTime)Read(home, "CurrentDate") == FebruaryMail && HasPending(league) &&
                !home.TryShowMatchDay(new DateTime(2017, 2, 3), _ => false),
                "Normal calendar advancement pauses on February 1 before sending the player to the next fixture.");
            string fixtureDates = PlayerPrefs.GetInt("timeformat") is 1 or 2 ? "02/14–02/16" : "14/02–16/02";
            Check(ButtonByName(home, "Toggle Cup Registration 501").GetComponentInChildren<Text>().text.Contains(fixtureDates),
                "The invitation shows the unchanged original dates.");
            Invoke(registration, "ProcessDay", FebruaryMail);
            Check(((IEnumerable)Invoke(registration, "Visible", FebruaryMail)).Cast<object>().Count() == 1,
                "A repeat calendar tick cannot duplicate the monthly letter.");

            Click(home, "Toggle Cup Registration 501");
            Check(!Entered(league) && HasPending(league), "A pending choice cannot create fixtures before confirmation.");
            var pending = Restore(league, FebruaryMail);
            Invoke(home, "Show", pending, FebruaryMail);
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            var registrationRow = mailbox.GetComponentsInChildren<Button>().Single(button =>
                button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text == "本月杯赛报名");
            registrationRow.onClick.Invoke();
            Check(ButtonByName(home, "Toggle Cup Registration 501").GetComponentInChildren<Text>().text.Contains("已选择"),
                "An unconfirmed selection and its pending message survive reload.");
            Click(home, "Clear Cup Registration");
            Check(!ButtonByName(home, "Toggle Cup Registration 501").GetComponentInChildren<Text>().text.Contains("已选择"),
                "Clear removes all tentative entries.");
            Click(home, "Toggle Cup Registration 501");
            var confirm = ButtonByName(home, "Confirm Cup Registration");
            confirm.onClick.Invoke();
            confirm.onClick.Invoke();
            Check(!HasPending(pending) && Entered(pending) && !confirm.gameObject.activeSelf &&
                ((LegacyOpeningLeague.PlayerFixture)Invoke(pending, "GetScheduledPlayerFixture", FebruaryQualifier)).IsCup,
                "Confirmation enters the real bracket once and permits the calendar to move again.");
            var saved = Restore(pending, FebruaryMail);
            Check(!HasPending(saved) && Entered(saved) && Invoke(saved, "GetScheduledPlayerFixture", FebruaryQualifier) != null,
                "The accepted invitation and the actual registration remain in the checkpoint.");
        }

        private static void ValidateSkipAndCalendar(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var registration = Read(league, "CupRegistration");
            Invoke(registration, "ProcessDay", FebruaryMail);
            Invoke(home, "Show", league, FebruaryMail);
            Invoke(home, "OpenSchedule");
            Click(home, "Open Club Cup");
            Check(ButtonByName(home, "Skip Cup Registration").IsInteractable(),
                "Calendar reopens the actual pending monthly invitation.");
            Click(home, "Toggle Cup Registration 501");
            Click(home, "Skip Cup Registration");
            Check(!Entered(league) && !HasPending(league) && Invoke(league, "GetScheduledPlayerFixture", FebruaryQualifier) == null,
                "Skipping clears the optional selections without creating any matches.");
            var skipped = Restore(league, FebruaryMail);
            Invoke(Read(skipped, "CupRegistration"), "ProcessDay", FebruaryMail);
            Invoke(home, "Show", skipped, FebruaryMail);
            Check(!HasPending(skipped) && !Entered(skipped), "A previously skipped registration stays closed after reload.");

            Invoke(home, "OpenSchedule");
            Click(home, "Open Club Cup");
            Click(home, "Next Cup");
            Click(home, "Next Cup");
            Click(home, "Register Cup");
            Check(Entered(skipped) && !HasPending(skipped), "The Calendar can still register before the real event closes.");
            Click(home, "Close Club Cup");
        }

        private static LegacyOpeningLeague CreateClub(LegacyOpeningConfig config)
        {
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Signup Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.Settings.SetEmailEnabled(Email.LeagueSponsorGet, false);
            league.Settings.SetEmailEnabled(Email.CupSponsorRemind, false);
            league.ConfirmTeam();
            return league;
        }

        private static bool HasPending(LegacyOpeningLeague league) => (bool)Read(league, "HasPendingCupRegistration");
        private static bool Entered(LegacyOpeningLeague league) => (bool)Read(Invoke(league, "GetOpeningCup", 501), "Entered");

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day, bool omitRegistration = false)
        {
            object checkpoint = Invoke(league, "CaptureCheckpoint", day);
            var json = JsonUtility.ToJson(checkpoint);
            if (omitRegistration)
            {
                json = json.Replace(",\"cupRegistrations\":[]", "").Replace(",\"cupRegistrations\":null", "");
                Check(!json.Contains("\"cupRegistrations\""), "The fixture omits the new journal.");
            }
            var decoded = JsonUtility.FromJson(json, checkpoint.GetType());
            var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(decoded, "Restore");
            return restored.League;
        }

        private static Button ButtonByName(LegacyOpeningHomeView home, string name) =>
            home.GetComponentsInChildren<Button>().First(button => button.name == name);

        private static void Click(LegacyOpeningHomeView home, string name)
        {
            var button = ButtonByName(home, name);
            Check(button.IsInteractable(), name + " is interactive.");
            button.onClick.Invoke();
        }

        private static object Read(object target, string name) => target.GetType().GetProperty(name, Members).GetValue(target);

        private static object Invoke(object target, string name, params object[] values) => target.GetType().GetMethods(Members)
            .Single(method => method.Name == name && method.GetParameters().Length == values.Length &&
                method.GetParameters().Select(parameter => parameter.ParameterType).Zip(values,
                    (type, argument) => type.IsInstanceOfType(argument)).All(matches => matches)).Invoke(target, values);

        private static void Check(bool condition, string label)
        {
            if (!condition)
                throw new InvalidOperationException("Cup registration validation failed. " + label);
        }
    }
}
