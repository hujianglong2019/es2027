using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningHealthTreatmentValidation
    {
        [MenuItem("Tools/ESports Club/Validate Health Center Treatment")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateHealthCenterTreatment();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateHealthCenterTreatment()
        {
            var (league, day, memberId, followup) = LegacyOpeningInjuryValidation.CreateHealthTreatmentFixture(new DateTime(2017, 3, 15));
            var canvas = new GameObject("Health Treatment QA", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), canvas.transform, false);
                home.gameObject.SetActive(true);
                if (!Application.isPlaying)
                    InvokeRetirement(home, "Awake");
                int checkpoints = 0;
                var checkpointEvent = typeof(LegacyOpeningHomeView).GetEvent("CheckpointChanged", Internal);
                checkpointEvent.GetAddMethod(true).Invoke(home, new object[] { (Action<DateTime>)(_ => checkpoints++) });

                OpenHealthTreatmentFixture(home, league, day);
                var treat = SaleButton(home, "Treat Injured Player");
                long funds = league.Balance;
                Require(treat.targetGraphic is Image { sprite: not null },
                    "The working treatment action must be the original Health Center button.");
                treat.onClick.Invoke();
                Require(TreatmentButton(home, "Confirm Health Treatment") == null &&
                    TreatmentButton(home, "Acknowledge Health Center Required") != null && league.Balance == funds,
                    "Opening treatment before building the facility must show its original warning.");
                SaleButton(home, "Acknowledge Health Center Required").onClick.Invoke();
                SaleButton(home, "Close Club Health").onClick.Invoke();

                BuildTreatmentFacility(league, day);
                league = ReloadWithLegacyInjuryFields(league, day);
                funds = league.Balance;
                var member = RetirementLineup(league).Single(player => player.Id == memberId);
                var config = (LegacyOpeningConfig)typeof(LegacyOpeningLeague).GetField("config", Internal).GetValue(league);
                long cost = (long)InvokeRetirement(config.Contracts, "PlayerValue", member.Draft) / 24;
                Require(cost > 0, "The native player value must quote a nonzero original treatment fee.");

                var (poorClub, _) = Reload(league, day);
                var kind = RetireProperty(poorClub, "FinanceLedger").GetType().GetNestedType("Kind", BindingFlags.NonPublic);
                InvokeRetirement(poorClub, "PostCash", day, Enum.Parse(kind, "Payroll"), -poorClub.Balance + cost - 1, "Treatment funds fixture");
                OpenHealthTreatmentFixture(home, poorClub, day);
                SaleButton(home, "Treat Injured Player").onClick.Invoke();
                var confirm = SaleButton(home, "Confirm Health Treatment");
                Require(!confirm.interactable, "The expense dialog must disable confirmation when the club cannot pay.");
                confirm.onClick.Invoke();
                Require(poorClub.Balance == cost - 1 && !HealthValue<bool>(poorClub, memberId, "Treated") && checkpoints == 0,
                    "Stale or forced confirmation with insufficient funds cannot modify injury or cash.");
                SaleButton(home, "Cancel Health Treatment").onClick.Invoke();
                SaleButton(home, "Close Club Health").onClick.Invoke();

                OpenHealthTreatmentFixture(home, league, day);
                treat = SaleButton(home, "Treat Injured Player");
                treat.onClick.Invoke();
                confirm = SaleButton(home, "Confirm Health Treatment");
                var displayed = home.GetComponentsInChildren<Text>().Single(label => label.name == "Treatment Fee");
                Require(confirm.interactable && displayed.text == TreatmentPrice(-cost) &&
                    home.GetComponentsInChildren<Text>().Single(label => label.name == "Treatment Balance").text == TreatmentPrice(funds),
                    "The original expense dialog must show exact treatment and available funds.");
                SaleButton(home, "Cancel Health Treatment").onClick.Invoke();
                Require(league.Balance == funds && !HealthValue<bool>(league, memberId, "Treated") &&
                    checkpoints == 0 && TreatmentButton(home, "Confirm Health Treatment") == null,
                    "Cancel must close the quote without debit, treatment or save.");

                int days = HealthValue<int>(league, memberId, "RecoveryDays");
                var channel = HealthValue<object>(league, memberId, "Channel").ToString();
                float condition = HealthValue<float>(league, memberId, channel);
                treat.onClick.Invoke();
                SaleButton(home, "Confirm Health Treatment").onClick.Invoke();
                confirm.onClick.Invoke();
                treat.onClick.Invoke();
                Require(league.Balance == funds - cost && checkpoints == 1 && HealthValue<bool>(league, memberId, "Treated") &&
                    HealthValue<int>(league, memberId, "RecoveryDays") == days && HealthValue<float>(league, memberId, channel) == condition &&
                    !treat.interactable && treat.GetComponentInChildren<Text>().text == "已治疗",
                    "One valid confirmation must debit once and lock that injury without an invented recovery bonus.");
                Require(SavedTreatmentCount(league) == 1, "The journal must record exactly one payment.");
                SaleButton(home, "Close Club Health").onClick.Invoke();

                (league, _) = Reload(league, day);
                OpenHealthTreatmentFixture(home, league, day);
                treat = SaleButton(home, "Treat Injured Player");
                treat.onClick.Invoke();
                Require(league.Balance == funds - cost && !treat.interactable &&
                    TreatmentButton(home, "Confirm Health Treatment") == null && SavedTreatmentCount(league) == 1 && checkpoints == 1,
                    "Reopening v1 must preserve the charge and the lock without billing again.");
                SaleButton(home, "Close Club Health").onClick.Invoke();

                var injuries = RetireProperty(league, "Injuries");
                InvokeRetirement(injuries, "AdvanceTo", day.AddDays(days));
                Require(HealthValue<int>(league, memberId, "InjuryId") == 0 && !HealthValue<bool>(league, memberId, "Treated") &&
                    SavedTreatmentCount(league) == 1,
                    "Ordinary rest must clear the case's treatment lock while retaining the paid expense.");
                var secondDay = LegacyOpeningInjuryValidation.PlayFollowupHealthTreatmentFixture(league, followup, memberId);
                OpenHealthTreatmentFixture(home, league, secondDay);
                treat = SaleButton(home, "Treat Injured Player");
                Require(treat.interactable && HealthValue<int>(league, memberId, "InjuryId") > 0,
                    "A second actual match injury may be treated again.");
                treat.onClick.Invoke();
                SaleButton(home, "Confirm Health Treatment").onClick.Invoke();
                var (twice, savedDate) = Reload(league, secondDay);
                Require(checkpoints == 2 && savedDate == secondDay && twice.Balance == league.Balance &&
                    SavedTreatmentCount(twice) == 2 && HealthValue<bool>(twice, memberId, "Treated"),
                    "Treating the second case must journal a separate expense and survive another restore.");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
            Debug.Log("Health Center treatment passed: original room and expense UI, facility and funds guards, cancel, two real injuries and v1 reload.");
        }

        private static void BuildTreatmentFacility(LegacyOpeningLeague league, DateTime day)
        {
            var construction = RetireProperty(league, "Construction");
            DateTime start = league.OpeningDate;
            foreach (string room in new[] { "BedRoom", "EntertainmentRoom", "Home", "DiningRoom", "PeripheralProducts", "Home", "HealthCenter" })
            {
                Require((bool)InvokeRetirement(construction, "TryOrder", room, start), $"The original construction path must permit {room}.");
                var project = RetireProperty(construction, "Active");
                start = (DateTime)project.GetType().GetField("CompletionDay", Internal).GetValue(project);
                InvokeRetirement(construction, "AdvanceThrough", start);
            }
            Require(start <= day && (int)InvokeRetirement(construction, "GetLevel", "HealthCenter") == 1,
                "The treatment date must follow actual completion of the original level-3 base's Health Center.");
        }

        private static LegacyOpeningLeague ReloadWithLegacyInjuryFields(LegacyOpeningLeague league, DateTime day)
        {
            var snapshot = InvokeRetirement(league, "CaptureCheckpoint", day);
            string json = JsonUtility.ToJson(snapshot).Replace(",\"treatedTicks\":0", "").Replace(",\"treatments\":[]", "");
            Require(!json.Contains("\"treatedTicks\"") && !json.Contains("\"treatments\""),
                "The fixture must exercise a v1 injury journal without treatment fields.");
            var saved = JsonUtility.FromJson(json, snapshot.GetType());
            var (restored, restoredDay) = ((LegacyOpeningLeague, DateTime))InvokeRetirement(saved, "Restore");
            Require(restoredDay == day, "The old injury journal must reopen on its saved date.");
            return restored;
        }

        private static void OpenHealthTreatmentFixture(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            typeof(LegacyOpeningHomeView).GetField("league", Internal).SetValue(home, league);
            typeof(LegacyOpeningHomeView).GetField("currentDate", Internal).SetValue(home, day);
            if (typeof(LegacyOpeningHomeView).GetField("email", Internal).GetValue(home) == null)
                InvokeRetirement(home, "CreateNavigation");
            InvokeRetirement(home, "OpenHealth");
        }

        private static Button TreatmentButton(Component panel, string name) =>
            panel.GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == name);

        private static T HealthValue<T>(LegacyOpeningLeague league, int memberId, string property) =>
            (T)RetireProperty(InvokeRetirement(RetireProperty(league, "Injuries"), "GetHealth", memberId), property);

        private static int SavedTreatmentCount(LegacyOpeningLeague league)
        {
            var saved = InvokeRetirement(RetireProperty(league, "Injuries"), "Capture");
            return ((ICollection)saved.GetType().GetField("treatments").GetValue(saved)).Count;
        }

        private static string TreatmentPrice(long cost)
        {
            var settings = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings");
            return (string)settings.GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { cost, false });
        }
    }
}
