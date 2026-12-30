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
            var sender = source.AllPlayerMembers.Single(p => p.Id == ids[2]);
            string senderName = LegacyOpeningCommunicationView.MemberName(sender);
            source.Injuries.Restore(new Injuries.Saved
            {
                openDayTicks = day.Ticks,
                notices = new[]
                {
                    new Injuries.NoticeState
                    {
                        dayTicks = day.Ticks, memberId = sender.Id, memberName = senderName, injuryId = 1,
                        type = Injuries.NoticeType.Injured, channel = Injuries.InjuryChannel.Mental
                    }
                },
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
            var notice = source.Injuries.Visible(day).Single();
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            foreach (var step in Capture("InjuryMail")) yield return step;
            string Caption(string id) => home.GetComponentsInChildren<Text>().Single(t => t.name == id).text;
            var letter = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                .Single(g => g.name == "Player Health Mail" && g.Row.gameObject.activeInHierarchy);
            require(home.CurrentDate == day && notice.IsRead && !notice.IsAcknowledged &&
                letter.SenderPortrait != null && Caption("Injury Member Name") == senderName &&
                Caption("Player Health Mail Body") == notice.Body && !notice.Body.Contains("WORD."),
                "Pending health mail must open the sender's original profile without confirming.");
            var portrait = home.GetComponentsInChildren<LegacyRosterFaceView>().Single(face => face.name == "Mail Sender Face");
            var layers = LegacyRosterPortraits.ResolveFace(sender.Draft.PlayerIdentity.Figure);
            require(portrait.transform.Find("hair").GetComponent<Image>().sprite == layers.Hair &&
                portrait.transform.Find("Eyes").GetComponent<Image>().sprite == layers.Eyes &&
                portrait.transform.Find("Eyebrow").GetComponent<Image>().sprite == layers.Brows,
                "Generated senders must not display just the base head.");
            var profile = home.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            var list = profile.GetComponentInParent<ScrollRect>();
            var claims = list.content.Find("Player Team Claims") as RectTransform;
            require(claims != null && sender.TeamClaims.Count > 0 && claims.gameObject.activeInHierarchy,
                "Show the team requirements on the player's original overview.");
            list.StopMovement();
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("Claims")) yield return step;
            void VerifyClaims(LegacyOpeningLeague.LeagueMember person)
            {
                var requirements = claims.Find("content").Cast<Transform>().Where(item =>
                    item.name.StartsWith("Item", StringComparison.Ordinal) && item.gameObject.activeInHierarchy).ToArray();
                require(requirements.Length == person.TeamClaims.Count, "Show one row per requirement.");
                for (int i = 0; i < requirements.Length; i++)
                {
                    int id = person.TeamClaims[i];
                    var label = requirements[i].Find("content").GetComponent<Text>();
                    bool met = source.ContractMarket.ClaimAchieved(person, id, day);
                    require(label.text == source.ContractMarket.RenewalRequirement(person, id) &&
                        label.cachedTextGenerator.characterCountVisible >= label.text.Length &&
                        label.transform.Find("icon").GetComponent<Image>().sprite.name == (met ? "face_1" : "face_3"),
                        "Verify the full requirement and the same decision used by contract negotiations.");
                }
            }
            VerifyClaims(sender);
            float fullHeight = claims.rect.height;
            press("Toggle Player Team Claims");
            for (int i = 0; i < 20 && claims.rect.height > 36f; i++) yield return null;
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("ClaimsFold")) yield return step;
            require(Mathf.Approximately(claims.rect.height, 36f), "Fold the team requirements.");
            press("Toggle Player Team Claims");
            for (int i = 0; i < 20 && claims.rect.height < fullHeight; i++) yield return null;
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("ClaimsReopen")) yield return step;
            require(Mathf.Approximately(claims.rect.height, fullHeight) && source.Balance == funds && !notice.IsAcknowledged,
                "Reading requirements must not change the letter or charge a fee.");
            list.verticalNormalizedPosition = 1f;
            yield return null;
            ClickStandalone(profile.TutorialAbilityTab);
            yield return null;
            require(!claims.gameObject.activeInHierarchy, "Overview requirements leaked to the ability tab.");
            ClickStandalone(profile.TutorialOverviewTab);
            yield return null;
            require(claims.gameObject.activeInHierarchy, "Return to the player's requirements.");
            press("Close Injury Sidebar");
            yield return null;
            require(button("Close Injury Sidebar") == null, "Leaving the profile must keep the letter open.");
            // This isolated club also exercises the original three-row view and a reused sidebar.
            LegacyOpeningLeague.LeagueMember WithClaims(params int[] idsForPlayer) =>
                new(sender.Id, sender.TeamId, sender.Draft, sender.Contract, sender.Experience, sender.Personality,
                    idsForPlayer, sender.Relations);
            var multiple = WithClaims(100001, 100002, 101001);
            source.ReplaceOwnedMember(sender, multiple);
            press("Open Injury Player");
            foreach (var step in Capture("InjuryReopen")) yield return step;
            require(Caption("Injury Member Name") == senderName, "Reopen the same sender from the portrait.");
            list.StopMovement();
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("ClaimsMultiple")) yield return step;
            VerifyClaims(multiple);
            require(source.ContractMarket.ClaimAchieved(multiple, 100001, day) &&
                !source.ContractMarket.ClaimAchieved(multiple, 100002, day) &&
                !source.ContractMarket.ClaimAchieved(multiple, 101001, day) && claims.rect.height > fullHeight,
                "The club meets the division requirement, but has neither a cup win nor a qualifying league record.");
            press("Close Injury Sidebar");
            yield return null;
            var none = WithClaims();
            source.ReplaceOwnedMember(multiple, none);
            press("Open Injury Player");
            yield return null;
            require(!claims.gameObject.activeInHierarchy, "A player without any requirements must leave no stale rows.");
            press("Close Injury Sidebar");
            yield return null;
            source.ReplaceOwnedMember(none, sender);
            press("Open Injury Player");
            yield return null;
            list.StopMovement();
            list.verticalNormalizedPosition = 0f;
            foreach (var step in Capture("ClaimsRestored")) yield return step;
            VerifyClaims(sender);
            require(Mathf.Approximately(claims.rect.height, fullHeight) && !notice.IsAcknowledged && source.Balance == funds,
                "Restoring one requirement must discard extra rows and leave the notice pending.");
            press("View Health From Mail");
            foreach (var step in Capture("InjuryList")) yield return step;
            require(!notice.IsAcknowledged && button("Close Mailbox") == null && source.Balance == funds,
                "Viewing health must neither confirm the letter nor start treatment.");
            press("Close Club Health");
            yield return null;
            ClickStandalone(home.CheckContinueButton);
            yield return null;
            require(button("Acknowledge Player Health Mail") != null && home.CurrentDate == day,
                "An unread or unconfirmed player injury must still block the date.");
            press("Change Training From Mail");
            foreach (var step in Capture("InjuryTraining")) yield return step;
            require(notice.IsAcknowledged && Caption("Training Member Name") == senderName &&
                button("Close Mailbox") == null && source.Balance == funds,
                "Changing training must acknowledge this letter and select its sender.");
            press("Close Club Training");
            yield return null;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email")
                .GetComponentInChildren<Button>());
            yield return null;
            ClickStandalone(letter.Row.GetComponent<Button>());
            foreach (var step in Capture("InjuryRead")) yield return step;
            require(notice.IsAcknowledged && button("Acknowledge Player Health Mail") == null &&
                button("Change Training From Mail") != null && Caption("Injury Member Name") == senderName,
                "The sender's training must remain accessible after confirmation.");
            var other = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                .FirstOrDefault(g => g != letter && g.HasMail && g.Row.gameObject.activeInHierarchy);
            require(other != null, "Need an unrelated message to verify the sender reset.");
            ClickStandalone(other.Row.GetComponent<Button>());
            foreach (var step in Capture("InjurySwitch")) yield return step;
            require(!portrait.gameObject.activeInHierarchy && button("Close Injury Sidebar") == null &&
                button("Open Injury Player") == null, "The next letter inherited the previous sender.");
            press("Close Mailbox");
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
