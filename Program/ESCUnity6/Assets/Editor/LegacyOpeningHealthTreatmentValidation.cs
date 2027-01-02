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
                bool english = PlayerPrefs.GetInt("ESC2027.Language", 0) == 1;
                string Readout(string name) => home.GetComponentsInChildren<Text>().Single(label => label.name == name).text;
                long funds = league.Balance;
                Require(treat.targetGraphic is Image { sprite: not null },
                    "The working treatment action must be the original Health Center button.");
                var inspect = SaleButton(home, "Inspect Injured Player");
                inspect.onClick.Invoke();
                var frame = home.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Health Player Profile");
                var detail = frame.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
                int remaining = HealthValue<int>(league, memberId, "RecoveryDays");
                string factor = HealthValue<float>(league, memberId, "TrainingFactor").ToString("P0");
                Require((int)ReadRegionalCup(detail, "displayedMemberId") == memberId && !treat.IsInteractable() &&
                    Readout("Health Case Summary").Contains((english ? "Training " : "训练效率 ") + factor) &&
                    !Readout("Health Case Summary").Contains(english ? "Match ability" : "比赛能力") &&
                    Readout("Health Case Summary").Contains(english ? (remaining == 1 ? "1 day" : $"{remaining} days") : $"{remaining} 天") &&
                    SaleButton(home, "Treat From Profile").targetGraphic is Image { sprite: not null },
                    "Health details must show this injured player, rest estimate and the original treatment control.");
                if (!Application.isPlaying)
                    InvokeRetirement(detail, "Awake");
                ((Button)ReadRegionalCup(detail, "abilityTab")).onClick.Invoke();
                detail.GetComponentInChildren<LegacyOpeningHeroPool>().transform.Find("DetailBtn").GetComponent<Button>().onClick.Invoke();
                var pool = home.GetComponentsInChildren<LegacyOpeningMobaPickSelector>().Single(item => item.name == "Health Hero Pool");
                Require((int)ReadRegionalCup(pool, "memberId") == memberId && !pool.transform.Find("Select").gameObject.activeSelf &&
                    !SaleButton(home, "Treat From Profile").IsInteractable(), "Hero inspection must block treatment and BP edits.");
                if (!Application.isPlaying)
                    InvokeRetirement(pool, "Awake");
                ((Button)ReadRegionalCup(pool, "close")).onClick.Invoke();
                Require(SaleButton(home, "Treat From Profile").IsInteractable() && !pool.gameObject.activeSelf,
                    "Closing the hero pool must return control to the same case.");
                SaleButton(home, "Back To Health List").onClick.Invoke();
                Require(treat.IsInteractable() && !frame.gameObject.activeInHierarchy && checkpoints == 0 && league.Balance == funds,
                    "Returning to the case list must restore input without payment or save.");
                inspect.onClick.Invoke();
                SaleButton(home, "Treat From Profile").onClick.Invoke();
                Require(TreatmentButton(home, "Confirm Health Treatment") == null &&
                    TreatmentButton(home, "Acknowledge Health Center Required") != null && league.Balance == funds,
                    "Opening treatment before building the facility must show its original warning.");
                SaleButton(home, "Acknowledge Health Center Required").onClick.Invoke();
                treat.onClick.Invoke();
                SaleButton(home, "Review Rehab Construction").onClick.Invoke();
                Require(TreatmentButton(home, "Confirm Construction") != null && league.Balance == funds && checkpoints == 0 &&
                    Readout("Facility Status").Contains(english ? "Build costs left" : "尚需建设费"), "Missing treatment room must open the first prerequisite without payment.");
                SaleButton(home, "Cancel Construction Quote").onClick.Invoke();
                SaleButton(home, "Close Facility").onClick.Invoke();

                BuildTreatmentFacility(league, day);
                league = ReloadWithLegacyInjuryFields(league, day);
                funds = league.Balance;
                var member = RetirementLineup(league).Single(player => player.Id == memberId);
                var config = (LegacyOpeningConfig)typeof(LegacyOpeningLeague).GetField("config", Internal).GetValue(league);
                int fans = (int)InvokeRetirement(RetireProperty(league, "Endorsements"), "Fans", member, day);
                long cost = (long)InvokeRetirement(config.Contracts, "PlayerValueForFans", member.Draft, fans) / 24;
                Require(cost > 0, "The native player value must quote a nonzero original treatment fee.");

                var (poorClub, _) = Reload(league, day);
                var kind = RetireProperty(poorClub, "FinanceLedger").GetType().GetNestedType("Kind", BindingFlags.NonPublic);
                InvokeRetirement(poorClub, "PostCash", day, Enum.Parse(kind, "Payroll"), -poorClub.Balance + cost - 1, "Treatment funds fixture");
                OpenHealthTreatmentFixture(home, poorClub, day);
                SaleButton(home, "Treat Injured Player").onClick.Invoke();
                var confirm = SaleButton(home, "Confirm Health Treatment");
                Require(!confirm.interactable && Readout("Treatment Preview").Contains(TreatmentPrice(1)),
                    "The expense dialog must show the funding gap and disable confirmation.");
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
                    Readout("Treatment Preview").Contains(TreatmentPrice(funds - cost)) &&
                    home.GetComponentsInChildren<Text>().Single(label => label.name == "Treatment Balance").text == TreatmentPrice(funds),
                    "The original expense dialog must show exact treatment and available funds.");
                SaleButton(home, "Cancel Health Treatment").onClick.Invoke();
                Require(league.Balance == funds && !HealthValue<bool>(league, memberId, "Treated") &&
                    checkpoints == 0 && TreatmentButton(home, "Confirm Health Treatment") == null,
                    "Cancel must close the quote without debit, treatment or save.");

                int days = HealthValue<int>(league, memberId, "RecoveryDays");
                var channel = HealthValue<object>(league, memberId, "Channel").ToString();
                float condition = HealthValue<float>(league, memberId, channel);
                SaleButton(home, "Inspect Injured Player").onClick.Invoke();
                SaleButton(home, "Treat From Profile").onClick.Invoke();
                SaleButton(home, "Confirm Health Treatment").onClick.Invoke();
                confirm.onClick.Invoke();
                treat.onClick.Invoke();
                Require(league.Balance == funds - cost && checkpoints == 1 && HealthValue<bool>(league, memberId, "Treated") &&
                    HealthValue<int>(league, memberId, "RecoveryDays") == days && HealthValue<float>(league, memberId, channel) == condition &&
                    !treat.interactable && treat.GetComponentInChildren<Text>().text == (english ? "Treated" : "已治疗"),
                    "One valid confirmation must debit once and lock that injury without an invented recovery bonus.");
                Require(SavedTreatmentCount(league) == 1, "The journal must record exactly one payment.");
                SaleButton(home, "Close Club Health").onClick.Invoke();

                (league, _) = Reload(league, day);
                OpenHealthTreatmentFixture(home, league, day);
                treat = SaleButton(home, "Treat Injured Player");
                SaleButton(home, "Inspect Injured Player").onClick.Invoke();
                var paid = SaleButton(home, "Treat From Profile");
                Require(!paid.interactable && paid.GetComponentInChildren<Text>().text == (english ? "Treated" : "已治疗"),
                    "The restored injury must also be locked in the profile.");
                paid.onClick.Invoke();
                frame.Find("Btn_Close").GetComponent<Button>().onClick.Invoke();
                Require(!frame.gameObject.activeInHierarchy && SaleButton(home, "Inspect Injured Player").IsInteractable(),
                    "The original close icon must restore the health list.");
                treat.onClick.Invoke();
                Require(Readout("Health Payment").Contains(TreatmentPrice(cost)) &&
                    Readout("Health Payment").Contains(TreatmentPrice(funds - cost)) &&
                    league.Balance == funds - cost && !treat.interactable &&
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
                SaleButton(home, "Close Club Health").onClick.Invoke();
                OpenHealthTreatmentFixture(home, twice, secondDay);
                string latest = Readout("Health Payment");
                SaleButton(home, "Health Records Or Plan").onClick.Invoke();
                Require(latest.StartsWith("1/2") && Readout("Health Payment").StartsWith("2/2") &&
                    Readout("Health Payment").Contains(TreatmentPrice(cost)), "The first receipt must survive a second injury and reload.");
                SaleButton(home, "Health Records Or Plan").onClick.Invoke();
                Require(Readout("Health Payment") == latest && twice.Balance == league.Balance && checkpoints == 2,
                    "Browsing back to the latest receipt cannot charge or write a checkpoint.");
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
