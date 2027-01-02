#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        internal void ShowCheckEdition(LegacyOpeningLeague.OpeningCup cup) =>
            CupBrowser.ShowEdition(league, currentDate, cup);
    }

    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectWorldNews(LegacyOpeningLeague.PlayerFixture fixture, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            yield return null;
            foreach (bool personal in new[] { false, true })
            {
                string scene = personal ? "Secretary" : "Official";
                string name = "Cup " + (personal ? "CupSecretaryBegin" : "CupOfficialBegin") + " 37";
                var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                    item.name == name && item.Row != null && item.Row.gameObject.activeInHierarchy);
                ScrollTo(group.Row);
                yield return null;
                ClickStandalone(group.Row.GetComponent<Button>());
                foreach (var step in capture(scene)) yield return step;
                var paper = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Cup Announcement");
                var info = paper.GetComponent<ScrollRect>().content;
                var detail = info.Find(personal ? "CupInfo/Detail" : "CupInformation/Detail").GetComponent<Button>();
                ClickStandalone(detail);
                foreach (var step in capture(scene + "Overview")) yield return step;
                var window = button("Close Club Cup").transform.parent;
                require(window.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Cup Entrant ")) == 10,
                    "The season in the original announcement must show all ten qualifiers.");
                press("Cup Schedule Tab");
                foreach (var step in capture(scene + "Tree")) yield return step;
                if (personal)
                {
                    var phases = window.Find("Schedule/Phase").GetComponent<Dropdown>();
                    ClickStandalone(phases);
                    yield return null;
                    ClickStandalone(phases.GetComponentsInChildren<Toggle>().First());
                    for (int i = 0; i < 60 && phases.transform.Find("Dropdown List") != null; i++) yield return null;
                    var pool = window.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Cup Pool Match ")).ToArray();
                    require(pool.Length == 45 && pool.Count(b => b.IsInteractable()) == 9,
                        "Only the nine played matches of our team should have reports.");
                    var source = pool.First(b => b.IsInteractable());
                    ScrollTo((RectTransform)source.transform);
                    foreach (var step in capture("Group")) yield return step;
                    ClickCupScore(source);
                    foreach (var step in capture("GroupReport")) yield return step;
                    require(button("Leave MOBA Result") == null && button("Previous Game") == null, "Group report must be read-only BO1.");
                    press("Close MOBA Result");
                    foreach (var step in capture("GroupReturn")) yield return step;
                    require(source.IsInteractable() && source.isActiveAndEnabled, "Return to the same pool row.");
                }
                else
                    foreach (var step in InspectKnockoutReport(fixture, press, button, capture, require)) yield return step;
                press("Close Club Cup");
                foreach (var step in capture(scene + "Return")) yield return step;
                require(detail.isActiveAndEnabled && paper.GetComponent<ScrollRect>().content == info,
                    "Restore the exact source announcement.");
            }
            press("Close Mailbox");
            require(league.GetMobaGames(fixture).Count == 4 && league.GetMobaResult(fixture) == null,
                "Browsing news must leave the deciding game pending.");
        }

        private IEnumerable EnterCalendarCup(LegacyOpeningLeague.PlayerFixture fixture, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate.Date;
            var edition = league.CalendarCupEntries(day.Year).Single(c =>
                c.FirstDay.Date <= day && day <= c.LastDay.Date);
            var matches = league.GetScheduledPlayerFixtures(day).ToArray();
            int position = Array.IndexOf(matches, fixture);
            require(fixture.IsCup && position >= 0, "The saved cup must appear on the day of play.");
            var openingBalance = league.Balance;
            ClickStandalone(home.transform.Find("Btn_Date/bg").GetComponent<Button>());
            yield return null;
            int index = day.Day - 1 + (int)new DateTime(day.Year, day.Month, 1).DayOfWeek;
            var date = button("Day " + index);
            var shortcut = date.transform.Find("cup").GetComponent<Button>();
            var badge = shortcut.transform.Find("Icon").GetComponent<Image>();
            var backing = shortcut.transform.Find("Cup Backing").GetComponent<Image>();
            require(backing.isActiveAndEnabled && !backing.raycastTarget && backing.sprite != null &&
                edition.Rewards.Icon.EndsWith(backing.sprite.name.Substring(4), StringComparison.Ordinal),
                "Use the edition's own background behind the calendar badge.");
            require(date.IsInteractable() && shortcut.isActiveAndEnabled && shortcut.IsInteractable() &&
                shortcut.image.raycastTarget && badge.isActiveAndEnabled && badge.sprite != null &&
                badge.sprite == Resources.Load<Sprite>("UI/cuplogo/" + edition.Rewards.Icon),
                "Missing calendar cup shortcut alongside the fixture.");
            foreach (var step in capture("DualDay")) yield return step;
            var competition = date.transform.Find("Competition").GetComponent<Text>();
            require(competition.cachedTextGenerator.characterCountVisible == competition.text.Length &&
                (matches.Length != 1 || date.transform.Find("AI Schedule").gameObject.activeSelf ||
                    competition.text == league.GetCupMatchLabels(fixture).Name),
                "The date must show its full competition caption: " + competition.text);
            bool previous = button("Previous Month").IsInteractable();
            press(previous ? "Previous Month" : "Next Month");
            yield return null;
            press(previous ? "Next Month" : "Previous Month");
            yield return null;
            require(shortcut.isActiveAndEnabled && date.IsInteractable(), "Lost the two links after a month change.");
            ClickStandalone(shortcut);
            yield return null;
            require(button("Close Club Cup") != null, "Badge did not open this edition.");
            if (button("Cup Schedule Tab").IsInteractable())
                press("Cup Schedule Tab");
            yield return null;
            var title = button("Close Club Cup").transform.parent.GetComponentsInChildren<Text>(true)
                .Single(item => item.name == "Cup Title");
            require(title.text == LegacyOpeningCupDefinition.DisplayName(edition.Name),
                "The badge selected a different competition.");
            foreach (var step in capture("DualCup")) yield return step;
            press("Close Club Cup");
            yield return null;
            require(button("Close Schedule") != null && shortcut.isActiveAndEnabled &&
                home.CurrentDate.Date == day && league.Balance == openingBalance &&
                league.GetDuePlayerFixture(day, _ => false) == fixture,
                "Browsing the cup must return to the same schedule without advancing.");
            foreach (var step in capture("DualBack")) yield return step;
            ClickStandalone(date);
            yield return null;
            if (matches.Length > 1)
            {
                for (int i = 0; i < matches.Length; i++)
                {
                    var match = matches[i];
                    var row = button("Match Day Row " + (i + 1));
                    var team = row.transform.Find("bg/team");
                    var icon = row.transform.Find("bg/competition/leagueIcon");
                    require(row.isActiveAndEnabled &&
                        team.Find("clubicon/name").GetComponent<Text>().text == league.GetMatchTeam(match.Team1Id).Name &&
                        team.Find("clubicon (1)/name").GetComponent<Text>().text == league.GetMatchTeam(match.Team2Id).Name &&
                        team.Find("clubicon/logo").GetComponent<Image>().sprite != null &&
                        team.Find("clubicon (1)/logo").GetComponent<Image>().sprite != null &&
                        icon.Find("phase").GetComponent<Text>().text.Contains($"BO{match.BestOf}") &&
                        (!match.IsCup || icon.GetComponent<Image>().sprite == badge.sprite &&
                            icon.parent.Find("Cup Backing").GetComponent<Image>().sprite == backing.sprite),
                        $"Missing the original badges or competition in fixture {i}.");
                }
                foreach (var step in capture("DualMatches")) yield return step;
                if (league.GameType == LegacyOpeningConfig.Game.FPS && position > 0 &&
                    league.GetFpsMatchResult(matches[0]) is { } report)
                {
                    var first = button("Match Day Row 1");
                    require(first.transform.Find("bg/team/vs").GetComponent<Text>().text ==
                        $"{report.PlayerRounds}-{report.OpponentRounds}", "Missing the completed friendly score.");
                    press("Match Day Row 1");
                    yield return null;
                    require(button("Btn_Finish") != null, "The earlier fixture must open its own report.");
                    foreach (var step in capture("EarlierReport")) yield return step;
                    press("Btn_Finish");
                    yield return null;
                    ClickStandalone(home.transform.Find("Btn_Date/bg").GetComponent<Button>());
                    yield return null;
                    ClickStandalone(button("Day " + index));
                    yield return null;
                    require(home.CurrentDate.Date == day && league.Balance == openingBalance &&
                        league.GetDuePlayerFixture(day, _ => false) == fixture, "A report changed the pending match.");
                    foreach (var step in capture("DualReopen")) yield return step;
                }
                press("Match Day Row " + (position + 1));
                yield return null;
            }
            Debug.Log($"Calendar cup day {day:yyyy-MM-dd}, edition {edition.Id}, fixtures {matches.Length}.");
        }

        private IEnumerable InspectPregameCupReport(LegacyOpeningLeague.PlayerFixture fixture, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var details = button("BtnDetail");
            var start = button("Btn_StartMatch");
            var banner = details.GetComponentInChildren<Text>();
            press("BtnDetail");
            foreach (var step in capture("ReportOverview")) yield return step;
            require(!start.IsInteractable() && !details.IsInteractable() && banner.canvasRenderer.GetInheritedAlpha() == 0,
                "Hide the pregame title and block the live controls under the cup overview.");
            press("Cup Schedule Tab");
            foreach (var step in capture("ReportTree")) yield return step;
            foreach (var step in InspectKnockoutReport(fixture, press, button, capture, require)) yield return step;
            if (!fixture.IsWorldCup)
            {
                press("Cup Schedule All");
                foreach (var step in capture("ReportList")) yield return step;
                var reports = home.GetComponentsInChildren<Button>().Where(b => b.name == "Cup Report").ToArray();
                require(reports.Length > 0 && reports.All(b => b.transform.Find("Text").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.Localize("查看战报", "Report")) &&
                    !button("Previous Cup").IsInteractable() && !button("Next Cup").IsInteractable() &&
                    !start.IsInteractable() && banner.canvasRenderer.GetInheritedAlpha() == 0,
                    "Keep the edition and native cup report controls while pregame waits.");
                ClickStandalone(reports.Last());
                foreach (var step in capture("ListReport")) yield return step;
                press("Close MOBA Result");
                yield return null;
                require(reports.Last().isActiveAndEnabled, "Return to the same page of matches.");
            }
            press("Close Club Cup");
            foreach (var step in capture("ReportPregame")) yield return step;
            require(start.IsInteractable() && details.IsInteractable() && banner.canvasRenderer.GetInheritedAlpha() > .9f &&
                league.GetMobaResult(fixture) == null, "Return to pregame without starting the next game.");
        }

        private static void ClickCupScore(Button row)
        {
            Canvas.ForceUpdateCanvases();
            var pointer = DraftPointerAt(row.transform.Find("Score"));
            var hit = pointer.pointerCurrentRaycast.gameObject;
            if (!row.IsInteractable() || hit == null || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != row.gameObject)
                throw new InvalidOperationException($"The score of {row.name} must reach the match, hit {hit?.name}.");
            pointer.pointerPressRaycast = pointer.pointerCurrentRaycast;
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerClickHandler);
            Debug.Log($"Standalone pointer cup score at {pointer.position}");
        }

        private IEnumerable InspectKnockoutReport(LegacyOpeningLeague.PlayerFixture fixture, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var games = league.GetMobaGames(fixture);
            int count = games.Count;
            var score = league.GetMobaSeriesScore(fixture);
            var window = button("Close Club Cup").transform.parent;
            var tip = window.Find("Tips");
            var pointer = DraftPointerAt(tip);
            require(pointer.pointerCurrentRaycast.gameObject == tip.gameObject, "The original cup rule icon is blocked.");
            ExecuteEvents.Execute(tip.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture("RuleHint")) yield return step;
            var card = window.parent.Find("Cup Rule Hint/content");
            var text = card.Find("content").GetComponent<Text>();
            require(card.Find("title/title").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("赛程", "Schedule") &&
                card.Find("title/icon").GetComponent<Image>().sprite.name == "tip2" &&
                card.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                text.isActiveAndEnabled && text.text.Length > 0 &&
                text.cachedTextGenerator.characterCountVisible >= text.text.Length &&
                (!fixture.IsWorldCup || text.text.Contains("BO5")), "Show the full rules of the selected event.");
            ExecuteEvents.Execute(tip.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!text.isActiveAndEnabled, "Dismiss the rules on exit.");
            var tree = window.Find("Schedule/KnockOut");
            var row = tree.GetComponentsInChildren<Button>().Last(b => (b.name is "Team1" or "Team2") &&
                b.transform.Find("IsPlayer").gameObject.activeInHierarchy);
            var hint = window.Find("Cup Report Hint").GetComponent<Text>();
            require(hint.isActiveAndEnabled && hint.text.Length > 0 && hint.color == row.transform.Find("Score").GetComponent<Text>().color,
                "Report links must be identifiable before opening them.");
            ClickCupScore(row);
            foreach (var step in capture("TreeReport")) yield return step;
            var board = button("Close MOBA Result").transform.parent.Find("MOBA Scoreboard");
            void Check(int game)
            {
                var expected = league.GetMobaScoreThrough(fixture, game);
                require(board.Find("Score1").GetComponent<Text>().text == expected.Blue.ToString() &&
                    board.Find("Score2").GetComponent<Text>().text == expected.Red.ToString() &&
                    button("Leave MOBA Result") == null, "Open a read-only report through the selected map.");
            }
            Check(count);
            if (count > 1)
            {
                press("Previous Game");
                foreach (var step in capture("TreeEarlier")) yield return step;
                Check(count - 1);
                press("Next Game");
                yield return null;
                Check(count);
            }
            if (games[^1].CanReplay)
            {
                press("Watch MOBA Replay");
                float limit = Time.realtimeSinceStartup + 25;
                while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
                foreach (var step in capture("TreeReplay")) yield return step;
                press("Btn_Finish");
                foreach (var step in capture("TreeReplayReturn")) yield return step;
                Check(count);
            }
            press("Close MOBA Result");
            foreach (var step in capture("TreeReturn")) yield return step;
            require(row.isActiveAndEnabled && row.IsInteractable() && league.GetMobaGames(fixture).Count == count &&
                league.GetMobaSeriesScore(fixture) == score, "Replay must restore the draw without affecting the series.");
        }

        private IEnumerable InspectCupJourney(int offset, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var badge = home.transform.Find("Cup").GetComponent<Button>();
            ClickStandalone(badge);
            yield return null;
            var panel = home.transform.Find("Club Cup/Championship Journey/UIChampionshipJourney");
            Button[] Cards() => panel.GetComponentsInChildren<Button>()
                .Where(card => card.name.StartsWith("Cup Journey Event ", StringComparison.Ordinal)).ToArray();
            Toggle Filter(string tier) => panel.Find("Toggles/Toggle" + tier).GetComponent<Toggle>();
            void CheckCaption(Text label, string expected)
            {
                var generated = label.cachedTextGenerator;
                require(label.isActiveAndEnabled && !label.canvasRenderer.cull && label.text == expected &&
                    generated.characterCountVisible >= expected.Length && generated.lineCount == 1,
                    $"Journey caption '{expected}' rendered '{label.text}' with {generated.characterCountVisible} " +
                    $"of {expected.Length} characters on {generated.lineCount} lines.");
            }
            require(panel.gameObject.activeInHierarchy && Filter("All").isOn && Cards().Length == 39 &&
                panel.Find("CupPoints/PointsValue").GetComponent<Text>().text == league.CupPoints.ToString() &&
                Cards().All(card => card.transform.Find("Optimal/OptimalValue").GetComponent<Text>().text == "—" &&
                    card.transform.Find("Cup").GetComponent<Image>().sprite.name == "cup_4"),
                "The home cup counter must open the 39 competitions for this game with no invented results.");
            foreach (var step in capture("Journey")) yield return step;
            var tab = (RectTransform)panel.parent.Find("Title");
            var heading = tab.Find("Text").GetComponent<Text>();
            CheckCaption(heading, LegacyTitleGameSettings.Localize("冠军之路", "Championship Journey"));
            require(tab.GetComponent<Image>().isActiveAndEnabled && tab.GetComponent<Image>().sprite != null &&
                heading.rectTransform.offsetMin.x + heading.preferredWidth <= tab.rect.width - 48,
                "The full journey title must fit before the diagonal edge of its original tab.");
            CheckCaption(panel.Find("CupPoints/Text").GetComponent<Text>(), LegacyTitleGameSettings.Localize("杯赛积分", "Cup points"));
            foreach (string tier in new[] { "All", "MINI", "AREA", "IC", "WORLD" })
                CheckCaption(Filter(tier).transform.Find("Label").GetComponent<Text>(), tier == "All"
                    ? LegacyTitleGameSettings.Localize("全部", "All") : LegacyOpeningCupView.TierName(tier));
            var list = panel.Find("ScrollView").GetComponent<ScrollRect>();
            list.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -3) });
            yield return null;
            require(list.content.anchoredPosition.y > 0, "The three-column journey must scroll.");
            // Move every row into the viewport before inspecting its actual generated glyphs.
            var entries = league.CupJourneyThrough(home.CurrentDate);
            var allCards = Cards();
            require(entries.Length == allCards.Length, "The journey must include every original event.");
            list.StopMovement();
            for (int first = 0; first < entries.Length; first += 3)
            {
                list.verticalNormalizedPosition = 1f - (float)first / (entries.Length - 3);
                yield return null;
                for (int index = first; index < first + 3; index++)
                {
                    var cup = entries[index].Cup;
                    var card = (RectTransform)allCards[index].transform;
                    var label = card.Find("Name").GetComponent<Text>();
                    require(card.name == "Cup Journey Event " + cup.Id && label.rectTransform.rect.width <= card.rect.width,
                        $"Journey event {cup.Id} must keep the caption inside its own card.");
                    CheckCaption(label, LegacyOpeningCupDefinition.DisplayName(cup.Name));
                }
            }
            foreach (var (tier, count) in new[] { ("MINI", 20), ("AREA", 13), ("IC", 4), ("WORLD", 2), ("All", 39) })
            {
                ClickStandalone(Filter(tier));
                yield return null;
                var cards = Cards();
                require(Filter(tier).isOn && cards.Length == count && Mathf.Abs(list.content.anchoredPosition.y) < 1 &&
                    cards.All(card => tier == "All" ||
                        card.transform.Find("Type").GetComponent<Image>().sprite.name == "cup_" + tier.ToLowerInvariant()),
                    $"Journey category {tier} must filter the current game and reset the list.");
                if (tier is not ("WORLD" or "IC")) continue;
                var card = tier == "WORLD" ? button("Cup Journey Event " + (offset + 38)) : cards[0];
                string name = card.transform.Find("Name").GetComponent<Text>().text;
                ClickStandalone(card);
                yield return null;
                require(!panel.gameObject.activeInHierarchy && button("Close Club Cup") != null &&
                    home.transform.Find("Club Cup/UICenter/OverView/CupDetail/Top/Name").GetComponent<Text>().text == name,
                    "The journey must open the selected event's original overview.");
                if (tier == "IC")
                {
                    press("Cup Overview Prizes");
                    foreach (var step in capture("JourneyPrizes")) yield return step;
                    press("Cup Prizes");
                    foreach (var step in capture("JourneyFixtures")) yield return step;
                    var rounds = home.GetComponentsInChildren<Transform>().Where(t =>
                        t.name.StartsWith("Cup Record ", StringComparison.Ordinal)).ToArray();
                    require(rounds.Length > 0 && rounds.All(t =>
                        t.Find("Club1Icon/name").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("待定", "TBD") &&
                        t.Find("Club2Icon/name").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("待定", "TBD") &&
                        t.Find("Club1Icon/logo").GetComponent<Image>().sprite != null &&
                        !t.Find("Cup Report").gameObject.activeSelf) &&
                        button("Next Cup").transform.Find("Image").GetComponent<Image>().sprite != null,
                        "Show the original draw placeholders and no report or opponent before the draw.");
                    press("Back From Cup Schedule");
                }
                else
                    press("Close Club Cup");
                yield return null;
                require(panel.gameObject.activeInHierarchy && Filter(tier).isOn && Cards().Length == count,
                    "Closing the overview must return to the same category.");
                if (tier == "WORLD")
                    foreach (var step in capture("JourneyWorld")) yield return step;
            }
            press("Close Cup Journey");
            yield return null;
            require(!panel.gameObject.activeInHierarchy && !league.CalendarCupEntries(home.CurrentDate.Year).Any(),
                "A visit to Championship Journey cannot register the club.");
        }

        private IEnumerable InspectCupEntryDecision(int offset, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var cup = league.GetOpeningCup(offset + 5);
            var day = cup.RegistrationOpen;
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupRegister, true);
            league.CupRegistration.ProcessDay(day);
            var invitations = league.GetOpeningCups(day.Year).Where(item => item.RegistrationOpen == day)
                .ToDictionary(item => item.Id, item => item.DrawInitialInvitations().Teams.Select(team => team.Id).ToArray());
            // Seed 1729 selects the third uninvited club for the first city cup in both games.
            int substitute = league.GetCupDomesticTeams(2, day).Where(team => team.Id != league.PlayerTeam.Id &&
                !invitations.Values.Any(ids => ids.Contains(team.Id))).ElementAt(2).Id;
            home.Show(league, day);
            yield return null;
            var invitation = button("Toggle Cup Registration " + cup.Id);
            ClickStandalone(invitation);
            yield return null;
            var mail = league.CupRegistration.Visible(day).Single(item => item.Day == day);
            var list = invitation.GetComponentInParent<ScrollRect>();
            float position = list.verticalNormalizedPosition;
            foreach (bool skip in new[] { true, false })
            {
                press(skip ? "Skip Cup Registration" : "Confirm Cup Registration");
                foreach (var step in capture(skip ? "EntrySkip" : "EntryConfirm")) yield return step;
                var accept = button("Accept Cup Registration");
                var text = accept.transform.parent.parent.Find("content").GetComponent<Text>();
                var row = (RectTransform)invitation.transform;
                var hits = new System.Collections.Generic.List<RaycastResult>();
                var point = RectTransformUtility.WorldToScreenPoint(row.GetComponentInParent<Canvas>().worldCamera,
                    row.TransformPoint(row.rect.center));
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(accept.transform.parent.parent.parent),
                    "The confirmation must block clicks on the underlying invitation.");
                require(text.text.Contains(LegacyOpeningCupDefinition.DisplayName(cup.Name)) &&
                    !text.canvasRenderer.cull && text.cachedTextGenerator.characterCountVisible >= text.text.Length &&
                    !cup.HasDraw && !mail.IsConfirmed && mail.IsSelected(cup.Id), "Review the selected cup before drawing.");
                if (!skip) break;
                press("Cancel Cup Registration");
                yield return null;
                require(button("Accept Cup Registration") == null && button("Confirm Cup Registration").IsInteractable() &&
                    mail.IsSelected(cup.Id) && !cup.HasDraw && Mathf.Abs(list.verticalNormalizedPosition - position) < .01f,
                    "Cancel the skip without losing the selected cup or moving its letter.");
            }
            press("Accept Cup Registration");
            foreach (var step in capture("EntryDrawn")) yield return step;
            require(mail.IsConfirmed && cup.Entered && button("Confirm Cup Registration") == null &&
                cup.Draw.Select(row => row.Team.Id).SequenceEqual(invitations[cup.Id].Skip(1)
                    .Append(substitute).Append(league.PlayerTeam.Id)) &&
                league.GetScheduledPlayerFixtures(cup.FirstDay).Any(match => match.CompetitionId == cup.Id),
                "Confirm the monthly first-group replacement and append the player in the open slot.");
        }

        private IEnumerator InspectCupSchedule(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var game = phase == "FpsDraw" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ManagerTutorial.SetEnabled(false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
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
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the test roster.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            IEnumerable Set(string name, int value, string prefix = "")
            {
                var field = home.GetComponentsInChildren<Dropdown>().Single(item => item.name == name);
                if (field.value == value) yield break;
                ClickStandalone(field);
                yield return null;
                foreach (var step in Capture(prefix + name + value)) yield return step;
                ClickStandalone(field.GetComponentsInChildren<Toggle>().ElementAt(value));
                for (int i = 0; i < 60 && field.transform.Find("Dropdown List") != null; i++) yield return null;
                require(field.value == value, "Could not change draw " + name);
            }
            Transform[] Rows(string prefix) => home.GetComponentsInChildren<Transform>()
                .Where(row => row.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            IEnumerable VisitClub(Transform icon, LegacyOpeningLeague.LeagueTeam team, string stage = null)
            {
                var name = icon.Find("name").GetComponent<Text>();
                var list = name.GetComponentInParent<ScrollRect>();
                ScrollTo(name.rectTransform);
                yield return null;
                var position = list.content.anchoredPosition;
                require(name.text == team.Name && name.raycastTarget && name.cachedTextGenerator.characterCountVisible >= name.text.Length,
                    $"The full club name must be clickable for {team.Name}.");
                ClickStandalone(name.GetComponent<Button>());
                yield return null;
                if (stage != null)
                    foreach (var step in Capture(stage)) yield return step;
                var first = team.Id == league.PlayerTeam.Id ? league.AllPlayerMembers.First() :
                    league.GetAiRosterOn(league.GetMatchTeam(team.Id), home.CurrentDate).Members[0];
                require(!name.gameObject.activeInHierarchy && button("Close Club Cup") == null &&
                    button("Team Member 0").transform.Find("person/nickname").GetComponent<Text>().text == first.Draft.PlayerIdentity.Nickname,
                    $"The draw must open the current roster of {team.Name}.");
                press("Close Team Home");
                yield return null;
                require(name.isActiveAndEnabled && name.text == team.Name && Vector2.Distance(position, list.content.anchoredPosition) < 1f,
                    "The same draw row and scroll position must return after inspecting the team.");
            }
            int id = game == LegacyOpeningConfig.Game.FPS ? 1000 : 0;
            foreach (var step in InspectCupJourney(id, press, button, Capture, require)) yield return step;
            var cup = league.GetOpeningCup(id + 23);
            home.ShowCheckEdition(cup);
            foreach (var step in Capture("Overview")) yield return step;
            var ratings = Rows("Ratings").Single(row => row.name == "Ratings");
            require(Mathf.Abs(((RectTransform)ratings.Find("Fans/Star/starMask")).rect.width -
                    cup.Definition.FansLevel * 16) < .05f &&
                    ratings.Find("Value/Icon").GetComponent<Image>().sprite.name == "cup_mini",
                "Load the original city tier and decimal prestige from CfgCup.");
            press("Cup Schedule Tab");
            foreach (var step in Capture("PoolPreview")) yield return step;
            require(Rows("Cup Standing ").Length == 4 && Rows("Cup Pool Match ").Length == 6 &&
                Rows("Cup Pool Match ").All(row => row.Find("No1").gameObject.activeInHierarchy) && !cup.HasDraw,
                "Preview all six games without drawing clubs.");
            press("Cup Schedule Prizes");
            foreach (var step in Capture("Prizes")) yield return step;
            var championBand = Rows("Cup Prize Band ").Single(row => row.name == "Cup Prize Band 1");
            var unpaid = Rows("Cup Prize Band ").Single(row => row.name == "Cup Prize Band 3");
            require(!unpaid.Find("Third").gameObject.activeSelf &&
                unpaid.Find("ThirdBonus").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(0) &&
                unpaid.Find("Prize Points").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("0 杯赛积分", "0 cup points"),
                "Keep the unpaid ranks visible without awarding a bronze trophy.");
            var artwork = Rows("Cup Prize Artwork").Single();
            var meters = Rows("Cup Prize Ratings").Single();
            require(championBand.Find("First").GetComponent<Image>().sprite != null &&
                championBand.Find("Place").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("第 1 名", "Rank 1") &&
                championBand.Find("FirstBonus").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(cup.Rewards.Prize(1)) &&
                championBand.Find("Prize Points").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("5 杯赛积分", "5 cup points") &&
                artwork.Find("Icon").GetComponent<Image>().sprite.name == cup.Rewards.Icon &&
                meters.Find("Value/Icon").GetComponent<Image>().sprite.name == "cup_mini" &&
                Mathf.Abs(((RectTransform)meters.Find("Fans/Star/starMask")).rect.width - cup.Definition.FansLevel * 16) < .05f &&
                Rows("Match Details").Length == 1 && !cup.HasDraw,
                "Prize bands reuse the same trophy, artwork and decimal rating without drawing teams.");
            press("Cup Prizes");
            yield return null;
            require(Rows("Cup Standing ").Length == 4 && Rows("Cup Reward Table").Length == 0,
                "Return from prizes to the same table.");
            press("Close Club Cup");
            yield return null;

            var youth = league.GetOpeningCup(id + 501);
            require(youth.Register(youth.FirstDay.AddDays(-1)), "Enter the youth qualifier.");
            home.ShowCheckEdition(youth);
            foreach (var step in Capture("Youth")) yield return step;
            press("Cup Schedule Tab");
            foreach (var step in Capture("Qualifiers")) yield return step;
            require(Rows("Cup Pair ").Length == 4 && Rows("Cup Winner ").Length == 4,
                "There are four separate qualifying winners before reseeding.");
            foreach (var step in Set("Phase", 1)) yield return step;
            foreach (var step in Capture("Reseed")) yield return step;
            require(Rows("Cup Pair ").Length == 3 && Rows("Cup Winner ").Length == 1 &&
                Rows("Cup Pair ").All(row => row.Find("Team1/Text").gameObject.activeInHierarchy),
                "Never draw fixed connections into the reseeded semifinals.");
            foreach (var step in Set("Phase", 0)) yield return step;
            yield return null;
            var seed = Rows("Cup Pair ").First().Find("Team2").GetComponent<Button>();
            foreach (var step in VisitClub(seed.transform.Find("ClubIcon"), youth.Matches.First().Second, "BracketClub")) yield return step;
            ClickCupScore(seed);
            foreach (var step in Capture("TeamGames")) yield return step;
            require(Rows("Cup Record ").Length == 1, "The qualifier seed opens that team's fixtures.");
            press("Close Club Cup");
            yield return null;

            var shanghai = league.GetOpeningCup(id + 18);
            require(shanghai.Register(shanghai.FirstDay.AddDays(-1)), "Draw the Shanghai cup.");
            home.ShowCheckEdition(shanghai);
            foreach (var step in Capture("ShanghaiOverview")) yield return step;
            press("Cup Overview Prizes");
            foreach (var step in Capture("ShanghaiPrizes")) yield return step;
            var thirdBand = Rows("Cup Prize Band ").Single(row => row.name == "Cup Prize Band 3");
            require(thirdBand.Find("Third").gameObject.activeInHierarchy == (shanghai.Rewards.Prize(3) > 0) &&
                thirdBand.Find("ThirdBonus").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(shanghai.Rewards.Prize(3)) &&
                Rows("Cup Prize Artwork").Single().Find("Icon").GetComponent<Image>().sprite.name == shanghai.Rewards.Icon &&
                shanghai.Entered && shanghai.HasDraw, "A new edition updates the awards without changing registration.");
            press("Cup Overview Tab");
            foreach (var step in Capture("Clubs")) yield return step;
            require(Rows("Cup Reward Table").Length == 0, "No award bands leak into the overview.");
            var drawn = shanghai.Draw.Select(row => row.Team).ToArray();
            foreach (bool own in new[] { false, true })
            {
                int slot = Array.FindIndex(drawn, team => (team.Id == league.PlayerTeam.Id) == own);
                var entrant = button("Cup Entrant " + (slot + 1));
                var link = entrant.transform.Find("RankItem/ClubIcon/name").GetComponent<Button>();
                var list = entrant.GetComponentInParent<ScrollRect>();
                ScrollTo((RectTransform)link.transform);
                yield return null;
                float position = list.verticalNormalizedPosition;
                ClickStandalone(link);
                foreach (var step in Capture(own ? "OwnClub" : "RivalClub")) yield return step;
                var first = own ? league.AllPlayerMembers.First() : league.GetAiRosterOn(drawn[slot], home.CurrentDate).Members[0];
                string nickname = first.Draft.PlayerIdentity.Nickname;
                require(!entrant.gameObject.activeInHierarchy && button("Close Club Cup") == null &&
                    button("Team Member 0").transform.Find("person/nickname").GetComponent<Text>().text == nickname,
                    "The club link opens its live squad and hides the draw.");
                press("Team Member 0");
                foreach (var step in Capture(own ? "OwnMember" : "RivalMember")) yield return step;
                var title = own ? Rows("Player Contract Profile").Single().Find("Title/Text").GetComponent<Text>()
                    : home.GetComponentsInChildren<Text>().Single(text => text.name == "Listed Name");
                require(title.text == nickname && button("Review Rival Offer") == null, "Inspect the selected player from a cup.");
                press(own ? "Close Cup Member" : "Close Rival Member");
                yield return null;
                press("Close Team Home");
                yield return null;
                require(button("Cup Entrant " + (slot + 1)) == entrant && Mathf.Abs(list.verticalNormalizedPosition - position) < .01f,
                    "Return to the same entry and scroll position in the draw.");
            }
            press("Cup Schedule Tab");
            foreach (var step in Capture("ClubPool")) yield return step;
            var standings = Rows("Cup Standing ");
            require(standings.Length == 8 && Rows("Cup Pool Match ").Length == 28 &&
                standings.Count(row => row.Find("IsPlayer").gameObject.activeInHierarchy) == 1,
                "The draw must open our own group and include every match.");
            int selected = home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Group").value;
            var ownRow = standings.Single(row => row.Find("IsPlayer").gameObject.activeInHierarchy);
            foreach (var step in VisitClub(ownRow.Find("ClubIcon"), league.PlayerTeam, "PoolClub")) yield return step;
            foreach (var step in Set("Group", 1 - selected)) yield return step;
            foreach (var step in Capture("OtherPool")) yield return step;
            require(!Rows("Cup Standing ").Any(row => row.Find("IsPlayer").gameObject.activeInHierarchy),
                "Do not retain our highlight on another group.");
            var fixture = shanghai.Matches.Where(match => match.GroupIndex == 1 - selected).OrderBy(match => match.Fixture.MatchId).First();
            var record = Rows("Cup Pool Match ").First();
            foreach (var step in VisitClub(record.Find("Club1Icon"), fixture.First)) yield return step;
            foreach (var step in VisitClub(record.Find("Club2Icon"), fixture.Second)) yield return step;
            press("Cup Schedule Records");
            foreach (var step in Capture("PoolList")) yield return step;
            press("Cup Next Page");
            yield return null;
            press("Cup Group Fixtures");
            yield return null;
            require(home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Group").value == 1 - selected,
                "The fixture list must return to its own group.");
            foreach (var step in Set("Phase", 1)) yield return step;
            foreach (var step in Capture("PlayoffPreview")) yield return step;
            require(Rows("Cup Pair ").Length == 7 && Rows("Cup Winner ").Length == 1,
                "Four quarterfinals, two semifinals and a final.");
            press("Close Club Cup");
            yield return null;

            var london = league.GetOpeningCup(id + 7);
            london.DrawWithReplacement(london.FirstDay.AddDays(-1));
            for (var time = london.FirstDay; time <= london.LastDay; time = time.AddDays(1))
            {
                london.AdvanceThrough(time);
                yield return null;
            }
            require(london.Completed, "All spectator fixtures have real results.");
            home.ShowCheckEdition(london);
            foreach (var step in Capture("International")) yield return step;
            press("Cup Schedule Tab");
            foreach (var step in Capture("Champion")) yield return step;
            var final = london.Matches.Last();
            var champion = final.Winner(league);
            var winner = Rows("Cup Winner ").Single().Find("Team/ClubIcon");
            require(champion != null && winner.gameObject.activeInHierarchy &&
                winner.Find("name").GetComponent<Text>().text == champion.Name &&
                Rows("Cup Pair ").All(row => row.Find("Team1/Score").GetComponent<Text>().text != "0" ||
                    row.Find("Team2/Score").GetComponent<Text>().text != "0"),
                "The bracket follows all completed scores to the actual champion.");
            foreach (var step in VisitClub(winner, champion)) yield return step;
            foreach (var step in Set("Phase", 0)) yield return step;
            foreach (var step in Capture("Standing")) yield return step;
            var results = london.GetGroupStandings(0);
            var rows = Rows("Cup Standing ");
            require(rows.Length == results.Count && rows.Select((row, i) =>
                row.Find("Point").GetComponent<Text>().text == results[i].Wins.ToString() &&
                row.Find("Record").GetComponent<Text>().text == $"{results[i].Wins}-{results[i].Losses}").All(x => x),
                "Points and records must match the completed group.");
            ClickStandalone(rows[0].GetComponent<Button>());
            foreach (var step in Capture("Leader")) yield return step;
            require(Rows("Cup Record ").Length >= results.Count - 1, "List the leader's games.");
            press("Cup Player Matches");
            yield return null;
            press("Cup Knockout");
            foreach (var step in Capture("Return")) yield return step;
            press("Close Club Cup");
            yield return null;
            // In the one-day Plank Cup the three AI matches can finish before our first BO1.
            var plank = league.GetOpeningCup(id + 5);
            require(plank.Register(plank.FirstDay.AddDays(-1)), "Enter the four-team Plank Cup.");
            plank.AdvanceThrough(plank.FirstDay);
            home.ShowCheckEdition(plank);
            yield return null;
            press("Cup Schedule Tab");
            foreach (var step in Capture("PlankLive")) yield return step;
            var live = Rows("Cup Standing ");
            var order = plank.GetGroupStandings(0).OrderByDescending(team => team.Wins)
                .ThenBy(team => team.Played).ThenByDescending(team => team.AverageRating).ToArray();
            require(live.Length == 4 && order.Length == 4 && order.Sum(team => team.Played) == 6 &&
                live.Select((row, i) => row.Find("Result").GetComponent<Text>().text == "" &&
                    row.Find("ClubIcon/name").GetComponent<Text>().text == order[i].Team.Name &&
                    row.Find("Record").GetComponent<Text>().text == $"{order[i].Wins}-{order[i].Losses}").All(ok => ok),
                "Order live standings by points, fewer games and average rating without awarding places.");
            press("Close Club Cup");
            yield return null;
            ClickStandalone(home.transform.Find("Btn_Date/bg").GetComponent<Button>());
            yield return null;
            press("Open World Cups");
            yield return null;
            press("World Cup Finals");
            foreach (var step in Capture("WorldCalendar")) yield return step;
            var worldCalendar = Rows("World Cup Calendar").Single();
            require(worldCalendar.Find("World Cup Artwork/Icon").GetComponent<Image>().sprite != null &&
                Rows("World Cup Standing ").All(row => row.Find("No").gameObject.activeInHierarchy &&
                    !row.Find("ClubIcon").gameObject.activeInHierarchy) &&
                Rows("World Cup Match ").All(row => row.Find("Score").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.Localize("等待晋级队伍", "Awaiting teams")),
                "Do not reveal clubs in the calendar before qualification.");
            press("World Cup Details");
            foreach (var step in Capture("WorldFinals")) yield return step;
            require(Rows("Cup Entrant ").Length == 16 && button("Cup Entrant 1")?.IsInteractable() == false &&
                !button("Cup Entrant 1").transform.Find("RankItem/ClubIcon/name").gameObject.activeInHierarchy,
                "Do not generate the finals draw before the qualification date.");
            press("Cup Schedule Tab");
            foreach (var step in Capture("WorldPools")) yield return step;
            foreach (var step in Set("Group", 3, "Finals")) yield return step;
            foreach (var step in Capture("WorldLastPool")) yield return step;
            require(Rows("Cup Standing ").Length == 4 && Rows("Cup Pool Match ").Length == 12 &&
                Rows("Cup Pool Match ").All(row => row.Find("No1").gameObject.activeInHierarchy &&
                    !row.Find("Club1Icon/name").GetComponent<Button>().interactable),
                "Preview both cycles of Group D without revealing a team.");
            foreach (var step in Set("Phase", 1, "Finals")) yield return step;
            foreach (var step in Capture("WorldPlayoff")) yield return step;
            require(Rows("Cup Pair ").Length == 7, "World Championship knockout has seven matches.");
            press("Close Club Cup");
            yield return null;
            require(button("World Cup Finals")?.IsInteractable() == false, "Return to the selected edition.");
            press("Close Schedule");
            yield return null;
            // Start the monthly letter from the untouched checkpoint before the draw previews.
            league = source;
            foreach (var step in InspectCupEntryDecision(id, press, button, Capture, require)) yield return step;
            Debug.Log($"Standalone cup draw verified: {phase}, {london.Matches.Count()} games, champion {champion.Name}.");
        }
    }
}
#endif
