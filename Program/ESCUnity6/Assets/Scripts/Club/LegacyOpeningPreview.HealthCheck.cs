#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Injuries = ESportsClub.Club.LegacyOpeningInjuries;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectHealth(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            bool fps = phase == "FpsHealth";
            var config = LegacyOpeningConfig.Load("CHN", fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA,
                2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
            var rooms = source.Construction;
            for (int i = 0; i < 7 && !source.Injuries.HasTreatmentRoom; i++)
            {
                string room = rooms.RehabPlan(day).Next;
                require(rooms.TryOrder(room, day), "Cannot order " + room);
                day = rooms.Active.CompletionDay;
                rooms.AdvanceThrough(day);
            }
            require(source.Injuries.HasTreatmentRoom, "Rehab construction did not finish.");
            // Only this in-memory club gets two conditions. Never touch an existing save.
            var ids = source.AllPlayerMembers.Take(3).Select(p => p.Id).ToArray();
            source.Injuries.Restore(new Injuries.Saved
            {
                openDayTicks = day.Ticks,
                players = new[]
                {
                    new Injuries.PlayerState(ids[0]) { physical = 14, channel = Injuries.InjuryChannel.Physical, injuryId = 1 },
                    new Injuries.PlayerState(ids[2]) { mental = 20, channel = Injuries.InjuryChannel.Mental, injuryId = 1 }
                }
            }, day);
            long funds = source.Balance;
            var quote = source.Injuries.QuoteTreatment(ids[2], day).Value;
            league = source;
            source.ManagerTutorial.SetEnabled(false);
            home = Instantiate(homePrefab, transform, false);
            home.Show(source, day);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + page))) yield return step;
            }
            Button[] Entries(string id) => home.GetComponentsInChildren<Button>().Where(b => b.name == id).ToArray();
            foreach (var step in Capture("Home")) yield return step;
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "construction");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            yield return null;
            press("Room HealthCenter");
            foreach (var step in Capture("Room")) yield return step;
            press("Open Club Health");
            foreach (var step in Capture("List")) yield return step;
            var injuries = Entries("Inspect Injured Player");
            require(injuries.Length == 2 && Entries("Treat Injured Player").Length == 2,
                "Two injured members must sort ahead of their healthy teammates.");
            ClickStandalone(injuries[1]);
            foreach (var step in Capture("Profile")) yield return step;
            var patient = home.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            ClickStandalone(patient.GetComponentsInChildren<Button>().Single(item => item.name == "editBtn"));
            foreach (var step in Capture("Editor")) yield return step;
            var input = home.GetComponentInChildren<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<TMPro.TMP_InputField>().Single(item => item.name == "NickNameInput");
            require(!button("Treat From Profile").IsInteractable() &&
                input.text == source.AllPlayerMembers.First(m => m.Id == ids[2]).Draft.PlayerIdentity.Nickname,
                "The sorted injury profile must edit the correct player and block treatment.");
            input.text = "River92";
            press("Apply Player Identity");
            yield return new WaitForSecondsRealtime(.2f);
            foreach (var step in Capture("Edited")) yield return step;
            require(source.AllPlayerMembers.First(m => m.Id == ids[2]).Draft.PlayerIdentity.Nickname == "River92" &&
                button("Treat From Profile").IsInteractable() && source.Balance == funds &&
                source.Injuries.QuoteTreatment(ids[2], day)?.cost == quote.cost,
                "Refresh the injury sheet without changing the quote or paying for treatment.");
            if (!fps)
            {
                var detail = home.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                ClickStandalone(detail.TutorialAbilityTab);
                yield return null;
                Canvas.ForceUpdateCanvases();
                detail.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0f;
                foreach (var step in Capture("Abilities")) yield return step;
                ClickStandalone(detail.GetComponentInChildren<LegacyOpeningHeroPool>()
                    .transform.Find("DetailBtn").GetComponent<Button>());
                foreach (var step in Capture("Heroes")) yield return step;
                var pool = home.GetComponentsInChildren<LegacyOpeningMobaPickSelector>().Single(v => v.name == "Health Hero Pool");
                require(!button("Treat From Profile").IsInteractable(), "A hero preview must block payment.");
                ClickStandalone(pool.transform.Find("btnOK").GetComponent<Button>());
                yield return null;
            }
            press("Back To Health List");
            yield return null;
            require(injuries[1].IsInteractable() && source.Balance == funds, "Inspecting a condition charged money.");
            ClickStandalone(injuries[1]);
            yield return null;
            press("Treat From Profile");
            foreach (var step in Capture("Quote")) yield return step;
            CheckVisibleCharge(button("Confirm Health Treatment"), quote.cost, require);
            press("Cancel Health Treatment");
            yield return null;
            require(source.Balance == funds && !source.Injuries.GetHealth(ids[2]).Treated,
                "Cancelling must not treat the player.");
            ClickStandalone(Entries("Treat Injured Player")[1]);
            yield return null;
            press("Confirm Health Treatment");
            foreach (var step in Capture("Paid")) yield return step;
            var paid = Entries("Treat Injured Player");
            require(source.Balance == funds - quote.cost && !source.Injuries.GetHealth(ids[0]).Treated &&
                source.Injuries.GetHealth(ids[2]).Treated && source.Injuries.TreatmentHistory.Count == 1 &&
                paid[0].interactable && !paid[1].interactable, "Charge once for the selected member only.");
            press("Close Club Health");
            yield return null;
            require(button("Close Club Health") == null, "Close the health list.");
            Debug.Log($"Standalone health passed: {phase}, two injuries, cancelled, paid {quote.cost} once.");
        }
    }
}
#endif
