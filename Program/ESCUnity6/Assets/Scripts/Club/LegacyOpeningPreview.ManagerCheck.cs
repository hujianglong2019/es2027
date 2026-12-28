#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        internal Button CheckContinueButton => continueButton;

        internal void CheckHomeCounters()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var amount in new[] { cupPoints, funds, credit })
            {
                var caption = amount.transform.parent.Find("name").GetComponent<Text>();
                var a = caption.rectTransform;
                var b = amount.rectTransform;
                if (a.anchoredPosition.x + a.rect.xMax + 4 > b.anchoredPosition.x + b.rect.xMin)
                    throw new InvalidOperationException("Overlapping counter: " + caption.text);
                foreach (var label in new[] { caption, amount })
                {
                    var cached = label.cachedTextGenerator;
                    if (cached.lineCount != 1 || cached.characterCountVisible < label.text.Length)
                        throw new InvalidOperationException("Incomplete counter: " + label.text);
                }
            }
        }
    }

    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectReserveRoom(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Rich);
            var club = new LegacyOpeningLeague.ClubIdentity("Training", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
            var choice = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
            require(source.Recruitment.Market(day).Any(member => source.Recruitment.TrySign(member, day, choice)),
                "No reserve signed for the upgraded training room.");
            var model = source.Construction;
            foreach (string room in new[] { "BedRoom", "EntertainmentRoom", "Home", "DiningRoom", "PeripheralProducts",
                         "Home", "HealthCenter", "TrainingRoom" })
            {
                require(model.TryOrder(room, day), "Room unavailable: " + room);
                day = model.Active.CompletionDay;
                model.AdvanceThrough(day);
            }

            string path = Path.Combine(Application.persistentDataPath, "legacy-opening." +
                Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(source.CaptureCheckpoint(day)));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == Path.GetFileName(path) &&
                home.CurrentDate == day && facility != null && facility.name.StartsWith("BuildLevel3", StringComparison.Ordinal),
                "The upgraded base did not reload through the title.");
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            var rooms = facility.GetComponentsInChildren<Transform>().Select(t => t.name).ToArray();
            require(rooms.Contains("TrainingRoom2") && !rooms.Contains("TrainingRoom1") && rooms.Contains("HealthCenterRoom1"),
                "The wrong training or treatment room was loaded.");
            var seats = facility.GetComponentsInChildren<LegacyFacilityItem>()
                .Where(i => i.Type == LegacyFacilityItem.ItemType.Computer).Select(i => i.transform).ToArray();
            var starter = league.PlayerTeam.Members[0];
            var incoming = league.Reserves.Single();
            foreach (var phase in new[] { "TrainingRoomReserve", "TrainingRoomSwap" })
            {
                if (phase == "TrainingRoomSwap")
                {
                    require(league.TryStartReserve(incoming, 0) && league.Reserves.Single().Id == starter.Id,
                        "The signed substitute could not start.");
                    yield return null;
                }
                yield return null;
                yield return null;
                var players = league.AllPlayerMembers.ToArray();
                var actors = facility.GetComponentsInChildren<Animator>()
                    .Where(t => t.name.StartsWith("Club Player ", StringComparison.Ordinal)).ToArray();
                require(actors.Length == 6 && players.Length == actors.Length && seats.Length > 0, "Expected six seated players.");
                float[] time = actors.Select(t => t.GetCurrentAnimatorStateInfo(0).normalizedTime).ToArray();
                yield return null;
                yield return null;
                for (int i = 0; i < players.Length; i++)
                {
                    var actor = actors[i];
                    var seat = seats[Math.Min(i, seats.Length - 1)];
                    var position = seat.position;
                    position.y = 0;
                    var state = actor.GetCurrentAnimatorStateInfo(0);
                    require(actor.name == "Club Player " + players[i].Id && actor.transform.position == position &&
                        Quaternion.Angle(seat.rotation, actor.transform.rotation) < .1f &&
                        state.IsName("PlayComputer") && state.normalizedTime > time[i] &&
                        actor.GetComponentsInChildren<SkinnedMeshRenderer>().Any(mesh => mesh.isVisible),
                        "Missing live player or stale seat " + i + " in " + phase);
                }
                foreach (var step in WaitForScreen(snapshot(phase))) yield return step;
            }
        }

        private IEnumerator InspectFpsDecider(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string sample = Path.Combine(Application.dataPath, "..", "Samples", "FpsCupDecider.json");
            string path = Path.Combine(Application.persistentDataPath, "legacy-opening." +
                Guid.NewGuid().ToString("N") + ".json");
            File.Copy(sample, path);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == Path.GetFileName(path),
                "The FPS decider did not load through the title.");
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            var fixture = league.GetDuePlayerFixture(home.CurrentDate, _ => false);
            require(fixture is { CompetitionId: 1004, BestOf: 3 } &&
                league.GetFpsSeriesScore(fixture) == (1, 1), "Not the saved BO3.");
            var maps = league.GetFpsGames(fixture).ToArray();
            int? map = league.NextFpsSeriesMap(fixture);
            int uses = league.CupSponsors.Active(0).Remaining;
            long funds = league.Balance;
            if (button("FPS Cup Tab") == null)
                ClickStandalone(home.CheckContinueButton);
            yield return null;
            press("FPS Cup Tab");
            yield return null;
            var page = home.GetComponentsInChildren<Transform>().Single(item => item.name == "FPS Cup");
            var sponsor = page.Find("SponsorInfo/Sponsor1");
            Canvas.ForceUpdateCanvases();
            var start = button("Btn_StartMatch").GetComponentInChildren<Text>();
            require(home.BlurFacility && start.cachedTextGenerator.lineCount == 1 &&
                start.cachedTextGenerator.characterCountVisible >= start.text.Length, "Clipped decider action.");
            require(page.Find("SponsorInfo/Cover").gameObject.activeInHierarchy &&
                sponsor.Find("Lock").gameObject.activeInHierarchy &&
                !sponsor.Find("BtnSelect").GetComponent<Button>().IsInteractable() &&
                sponsor.Find("BtnSelect/Image").gameObject.activeInHierarchy &&
                page.Find("RecordInfo/Score").GetComponent<Text>().text == "1 - 1" && maps.Length == 2 &&
                uses > 0 && map == 3 && !league.CupSponsors.CanSelect(fixture),
                "The locked sponsor or the tied score was lost.");
            foreach (var step in WaitForScreen(snapshot("FpsCupLocked"))) yield return step;
            press("Cup Sponsor Terms");
            yield return null;
            require(button("Select Cup Sponsor 0")?.IsInteractable() == false,
                "A confirmed map must keep the sponsor locked while reviewing terms.");
            foreach (var step in WaitForScreen(snapshot("FpsCupTerms"))) yield return step;
            press("Close Business");
            yield return null;
            foreach (var result in maps)
            {
                string id = "Cup Map " + result.GameNumber;
                require(button(id).transform.Find("Text").GetComponent<Text>().text.Contains(
                    $"{result.PlayerRounds} : {result.OpponentRounds}"), "Incorrect map score.");
                press(id);
                yield return null;
                var report = GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Match Result");
                require(report.Find("Watch FPS Replay") != null && report.Find("Prepare Next FPS Map") == null,
                    "Past maps must open as a read-only report.");
                Canvas.ForceUpdateCanvases();
                for (int side = 1; side <= 2; side++)
                {
                    var titles = report.Find($"Common/Statistics/team{side}/title");
                    require(titles.Find("name").GetComponent<Text>().text ==
                        LegacyTitleGameSettings.Localize("选手名", "Player"), "Wrong player header language.");
                    foreach (var text in titles.GetComponentsInChildren<Text>())
                        require(text.cachedTextGenerator.characterCountVisible >= text.text.Length &&
                            text.cachedTextGenerator.lineCount == 1 &&
                            (!LegacyTitleGameSettings.English || !text.text.Any(c => c >= '一' && c <= '鿿')),
                            "Truncated or untranslated map report header: " + text.text);
                }
                foreach (var step in WaitForScreen(snapshot("FpsCupMap" + result.GameNumber))) yield return step;
                ClickStandalone(report.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                require(page.gameObject.activeInHierarchy && league.NextFpsSeriesMap(fixture) == map &&
                    league.CupSponsors.Selected(fixture) == 0 && !league.CupSponsors.CanSelect(fixture) &&
                    league.CupSponsors.Active(0).Remaining == uses && league.Balance == funds,
                    "Reading a report changed the decider or settled sponsor uses early.");
            }
            foreach (var step in WaitForScreen(snapshot("FpsCupReturn"))) yield return step;
            Debug.Log("Standalone FPS cup locked sponsor and two read-only map reports passed.");
        }

        private IEnumerator InspectManagerMail(bool original, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            IEnumerable Capture(string name)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var wait in WaitForScreen(snapshot(name)))
                    yield return wait;
            }

            void ScrollTo(RectTransform item)
            {
                var scroll = item.GetComponentInParent<ScrollRect>();
                if (scroll == null || !scroll.vertical)
                    return;
                Canvas.ForceUpdateCanvases();
                scroll.StopMovement();
                var viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
                float range = scroll.content.rect.height - viewport.rect.height;
                if (range <= 0)
                    return;
                var local = viewport.InverseTransformPoint(item.TransformPoint(item.rect.center));
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                    (local.y - viewport.rect.center.y) / range);
            }

            IEnumerable OpenLetter(string name)
            {
                if (button("Close Mailbox") == null)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                    ClickStandalone(nav.GetComponentInChildren<Button>());
                    yield return null;
                }
                // The date header adopts the row button. Its original owner may be hidden.
                var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).FirstOrDefault(item =>
                    item.name == name && item.Row != null && item.Row.gameObject.activeInHierarchy);
                require(group != null, "Missing mail entry: " + name);
                ScrollTo(group.Row);
                yield return null;
                ClickStandalone(group.Row.GetComponent<Button>());
                yield return null;
            }

            byte[] before = null;
            string copy = Path.Combine(Application.persistentDataPath, "OriginalCopies", "cross-season.sav");
            if (original)
                before = File.ReadAllBytes(copy);
            else
            {
                // Signing creates a recovery checkpoint. Start each layout from the unsigned
                // original slot, leaving both it and any previous test's recovery untouched.
                string root = Application.persistentDataPath;
                string path = Path.Combine(root, "legacy-opening." + Guid.NewGuid().ToString("N") + ".json");
                File.Copy(Path.Combine(root, "legacy-opening.json"), path);
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            }
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            if (original)
            {
                press("Open Career Slots");
                yield return null;
                var slot = GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Career Save Slot ",
                    StringComparison.Ordinal)).OrderBy(b => int.Parse(b.name.Split(' ').Last())).Last();
                ScrollTo((RectTransform)slot.transform);
                yield return null;
                ClickStandalone(slot);
                yield return null;
                press("Confirm Career Load");
                yield return null;
                press("Confirm Manager Save Operation");
            }
            else
                press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null, "Manager did not load.");
            yield return null;
            if (!original)
            {
                var offers = league.CupSponsors.Offers(0).ToArray();
                require(offers.Length == 3 && league.CupSponsors.Active(0).Offer == null, "Expected three offers.");
                if (button("Choose Cup Sponsor") == null)
                    foreach (var step in OpenLetter("Cup Sponsor Mail Row")) yield return step;
                foreach (var step in Capture("SponsorLetter")) yield return step;
                press("Choose Cup Sponsor");
                yield return null;
                press("Sign Cup Sponsor 0 0");
                foreach (var step in Capture("SponsorComparison")) yield return step;
                press("Confirm Cup Sponsor Contract");
                yield return null;
                var contract = league.CupSponsors.Active(0);
                require(contract.Offer == offers[0] && contract.Remaining == offers[0].Uses &&
                    league.CupSponsors.Offers(0).Count == 0 && league.CupSponsors.Offers(1).Count == 3,
                    "Signing must bind exactly one sponsor at full uses.");
                foreach (var step in Capture("SponsorSigned")) yield return step;
                press("Close Business");
                yield return null;
                require(button("Choose Cup Sponsor") != null, "Closing the offer must restore its source letter.");
                foreach (var step in Capture("SponsorLetterReturn")) yield return step;
                var (loaded, _) = league.CaptureCheckpoint(home.CurrentDate).Restore();
                var restored = loaded.CupSponsors.Active(0);
                require(restored.Offer?.Id == contract.Offer.Id && restored.Remaining == contract.Remaining,
                    "Contract changed after reload.");
                Debug.Log("Standalone cup sponsor letter, signature, return and reload passed.");
                yield break;
            }

            var day = new DateTime(2018, 6, 1);
            require(home.CurrentDate == day && league.OriginalManager != null &&
                league.OriginalManager.transactions.Length == 484, "Missing cross-season journal.");
            var funds = league.Balance;
            var points = league.CupPoints;
            home.CheckHomeCounters();
            if (button("Cup Details 37") == null)
                foreach (var step in OpenLetter("Cup Registration Mail")) yield return step;
            require(button("Toggle Cup Registration 37")?.IsInteractable() == false &&
                button("Confirm Cup Registration") == null && button("Skip Cup Registration") != null,
                "A qualified club must not select or lose its spot.");
            foreach (var step in Capture("WorldInvitation")) yield return step;
            press("Cup Details 37");
            foreach (var step in Capture("WorldGroups")) yield return step;
            press("Return To Cup Letter");
            yield return null;
            require(button("Cup Details 37") != null, "Return did not restore the original registration.");
            foreach (var step in OpenLetter("Cup Reward Mail")) yield return step;
            foreach (var step in Capture("OriginalCupReward")) yield return step;
            press("Previous Cup Reward");
            yield return null;
            require(button("Confirm Cup Reward") == null && button("Return To Cup Reward") != null,
                "An archived reward must be read-only.");
            foreach (var step in Capture("OriginalPreviousCup")) yield return step;
            press("Return To Cup Reward");
            yield return null;
            foreach (string link in new[] { "Cup Reward Prize Ledger", "Cup Reward Bonus Ledger" })
            {
                press(link);
                yield return null;
                require(button("Back To Finance Overview") != null &&
                    home.GetComponentsInChildren<Text>().Any(text => text.text.StartsWith("> ", StringComparison.Ordinal)),
                    "A combined prize must locate the single original journal row.");
                foreach (var step in Capture(link.Contains("Prize") ? "OriginalJournal" : "OriginalBonus")) yield return step;
                press("Close Finance");
                yield return null;
                require(button("Cup Reward Prize Ledger") != null, "Ledger lost the source prize letter.");
            }
            foreach (var step in OpenLetter("Cup Registration Mail")) yield return step;
            press("Skip Cup Registration");
            yield return null;
            require(!league.CupRegistration.HasPending && league.GetWorldCupStatus(37, day).Entry ==
                    LegacyOpeningLeague.WorldCupEntry.PlayerQualified && league.Balance == funds &&
                league.CupPoints == points && File.ReadAllBytes(copy).SequenceEqual(before),
                "Registration changed the team, cash, prize points or source copy.");
            Debug.Log("Standalone world invitation, groups and combined original prize ledger passed.");
        }
    }
}
#endif
