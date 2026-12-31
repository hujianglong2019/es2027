#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using UnityEngine.EventSystems;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectFacilityMail(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsFacilityMail";
            var game = fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Rich);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(Email.Welcome, false);
            const Email type = Email.ClubFacilityRomeLevelUp;
            bool auto = Screen.width >= 1920;
            source.Settings.SetEmailAutoConfirmed(type, auto);
            source.ConfirmTeam();
            source.ManagerTutorial.SetEnabled(false);
            var day = source.OpeningDate;
            var model = source.Construction;
            const string main = LegacyOpeningFacilityCatalog.Home;
            var catalog = model.Catalog;
            long start = source.Balance, cost = 0;
            // Only the construction clock advances. Each project uses the live order, expense and completion rules.
            void Finish(string room)
            {
                var quote = model.GetQuote(room);
                require(quote.IsAvailable && model.TryOrder(room, day), "Cannot build " + room + " " + quote.Requirement);
                cost += quote.Terms.Price;
                day = model.Active.CompletionDay;
                model.AdvanceThrough(day);
                require(model.GetLevel(room) == quote.Level && source.Balance == start - cost, "Wrong level or construction debit.");
            }
            source.Settings.SetEmailEnabled(type, false);
            Finish("BedRoom");
            source.Settings.SetEmailEnabled(type, true);
            while (model.GetLevel(main) < catalog.MaxLevel(main))
            {
                foreach (var id in catalog.AvailableRooms(model.GetLevel(main)))
                    if (model.GetLevel(id) == 0) Finish(id);
                Finish(main);
            }
            Finish("TrainingRoom");
            Finish("PeripheralProducts");
            Finish("Media");
            var data = source.CaptureCheckpoint(day);
            var legacy = source.CaptureCheckpoint(day);
            for (int i = 0; i < legacy.construction.Length; i++)
                legacy.construction[i].report = default;
            var prior = legacy.Restore().League.Construction;
            require(prior.UnreadReports == 1 && !prior.HasPendingReport, "Old saves never acquire new mandatory replies.");
            legacy.readConstructionReportTicks = day.Ticks;
            require(legacy.Restore().League.Construction.UnreadReports == 0, "An old read date must survive.");
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonUtility.ToJson(data));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the construction archive.");
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + page))) yield return step;
            }
            var restored = league.Construction;
            var notices = restored.ReportsOn(day).OrderByDescending(n => n.CompletionDay).ToArray();
            require(notices.Length == data.construction.Length - 1 && notices.All(n => n.Quote.RoomId != "BedRoom") &&
                league.Balance == start - cost, "Re-enabling letters must not deliver a suppressed completion.");
            if (button("Close Mailbox") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            foreach (var notice in notices.Take(4))
            {
                var key = "Facility Mail " + (notice.CompletionDay - league.OpeningDate).Days;
                var mail = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                    item.name == key && item.Row != null && item.Row.gameObject.activeInHierarchy);
                ScrollTo(mail.Row);
                yield return null;
                ClickStandalone(mail.Row.GetComponent<Button>());
                yield return null;
                var room = notice.Quote.RoomId;
                foreach (var step in Capture(room)) yield return step;
                var card = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Content_ClubFacilityRoomLevelUp");
                var price = card.Find("Bg/Fee/Text").GetComponent<Text>();
                var tier = card.Find("Bg/title/Level").GetComponent<Text>();
                var effect = card.Find("Bg/FuncText/Func").GetComponent<Text>();
                require(notice.ReportRead && notice.ReportPending != auto &&
                    button("Confirm Facility Completion").IsInteractable() == !auto &&
                    card.Find("Info/Icon/Icon").GetComponent<Image>().sprite != null &&
                    tier.text.Contains(LegacyOpeningFacilityCatalog.DisplayName(room)) &&
                    price.text.Length > 1 && effect.text.Length > 1 &&
                    effect.cachedTextGenerator.characterCountVisible >= effect.text.Length,
                    "Show the selected project, its effect and its own response state: " + room);
                if (room == "Media")
                {
                    var channel = card.GetComponentsInChildren<RectTransform>().First(t => t.name.StartsWith("Completed Media "));
                    var scroll = card.GetComponentInParent<ScrollRect>();
                    scroll.verticalNormalizedPosition = 0;
                    yield return null;
                    var pointer = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(channel.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    foreach (var step in Capture("Channel")) yield return step;
                    var detail = scroll.transform.Find("detail");
                    require(detail.gameObject.activeInHierarchy &&
                        detail.Find("bg/fighthistory/Text").GetComponent<Text>().text.Length > 0, "Show the channel description.");
                    ExecuteEvents.Execute(channel.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                    require(!detail.gameObject.activeSelf, "Hide the channel description on exit.");
                }
                if (!auto) press("Confirm Facility Completion");
                yield return null;
                require(!notice.ReportPending && !notice.ConfirmReport(), "Only one response per completion.");
            }
            var saved = recoverySave.Load().Restore().League;
            var reports = saved.Construction.ReportsOn(day).OrderByDescending(n => n.CompletionDay).ToArray();
            require(reports.Length == notices.Length && reports.Take(4).All(n => n.ReportRead && !n.ReportPending) &&
                reports.Skip(4).All(n => !n.ReportRead && n.ReportPending) && saved.Balance == start - cost,
                "Keep the responses separate after reload without paying again.");
            press("Manage Completed Facility");
            foreach (var step in Capture("Return")) yield return step;
            require(button("Close Facility") != null, "Open club facilities from the letter.");
        }
    }
}
#endif
