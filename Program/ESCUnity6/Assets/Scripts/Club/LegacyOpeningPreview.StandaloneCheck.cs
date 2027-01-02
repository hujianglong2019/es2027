#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // Compiled only in the isolated test player. One operation per process.
    internal sealed partial class LegacyPlayerCareerView
    {
        internal LegacyPlayerCareer StandaloneCareer => career;
    }

    public sealed partial class LegacyOpeningPreview
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RunStandaloneCheck()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-es2027Check");
            if (index < 0) return;
            var host = FindFirstObjectByType<LegacyOpeningPreview>();
            if (host == null || index + 1 >= args.Length ||
                !Application.productName.StartsWith("ESCUnity6-Test-", StringComparison.Ordinal) ||
                Path.GetFileName(Application.persistentDataPath) != Application.productName)
            {
                Debug.LogError("Standalone check requires an isolated profile and a valid entry scene.");
                if (host != null) host.QuitPlayer(1);
                else Application.Quit(1);
                return;
            }
            host.StartCoroutine(host.CheckStandalone(args[index + 1]));
        }

        // Drive the same navigation and hit testing as an ordinary manager. These checks are
        // available only in RunIsolated's test player and never edit a manager or a contract.
        private IEnumerator InspectManagement(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot)
        {
            void Navigate(string id)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == id);
                ClickStandalone(nav.GetComponentInChildren<Button>());
            }
            void Expect(bool condition, string action)
            {
                if (!condition)
                    throw new InvalidOperationException("Standalone management check failed at " + action);
            }
            IEnumerator Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                string file = snapshot(page);
                foreach (var wait in WaitForScreen(file)) yield return wait;
            }

            var clubHome = Capture("ClubHome");
            while (clubHome.MoveNext()) yield return clubHome.Current;
            var actors = facility.GetComponentsInChildren<Animator>()
                .Where(animator => animator.name.StartsWith("Club Player ", StringComparison.Ordinal)).ToArray();
            Expect(actors.Length == league.AllPlayerMembers.Count() && actors.Length >= 5, "team in the training room");
            var time = actors.Select(actor => actor.GetCurrentAnimatorStateInfo(0).normalizedTime).ToArray();
            yield return null;
            yield return null;
            for (int i = 0; i < actors.Length; i++)
            {
                var playing = actors[i].GetCurrentAnimatorStateInfo(0);
                Expect(playing.IsName("PlayComputer") && playing.normalizedTime > time[i] &&
                    actors[i].GetComponentsInChildren<SkinnedMeshRenderer>().Any(mesh => mesh.isVisible),
                    "visible seated player " + i);
            }
            press("Open Club Pause Menu");
            yield return null;
            press("GameSetting");
            var blocked = Capture("MailSettings");
            while (blocked.MoveNext()) yield return blocked.Current;
            Toggle MailToggle(string name) => settings.GetComponentsInChildren<Toggle>().Single(t => t.name == name);
            Toggle MailRow(LegacyOpeningSettings.EmailType type) =>
                settings.GetComponentsInChildren<Toggle>().Single(t => t.transform.parent.name == type.ToString());
            void CheckMailCaptions()
            {
                Canvas.ForceUpdateCanvases();
                foreach (var toggle in settings.GetComponentsInChildren<Toggle>())
                {
                    var label = toggle.GetComponentInChildren<Text>();
                    if (label == null)
                        continue;
                    Expect(label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                        "unclipped mail setting " + label.text);
                }
            }
            CheckMailCaptions();
            var welcome = MailRow(LegacyOpeningSettings.EmailType.Welcome);
            bool original = welcome.isOn;
            ClickStandalone(welcome);
            Expect(welcome.isOn != original, "change the welcome mail setting");
            ClickStandalone(MailToggle("Tab2"));
            yield return new WaitForSecondsRealtime(.15f);
            Expect(!welcome.isActiveAndEnabled, "switch to automatic mail");
            var automatic = Capture("AutomaticMail");
            while (automatic.MoveNext()) yield return automatic.Current;
            CheckMailCaptions();
            var reward = MailRow(LegacyOpeningSettings.EmailType.CupSecretaryEnd);
            Expect(reward.isOn == league.Settings.IsEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd),
                "show auto-confirmation from the current save");
            ClickStandalone(reward);
            ClickStandalone(reward);
            ClickStandalone(MailToggle("Tab1"));
            yield return new WaitForSecondsRealtime(.15f);
            Expect(welcome.isActiveAndEnabled && welcome.isOn != original, "retain an unconfirmed change across tabs");
            ClickStandalone(welcome);
            ClickStandalone(settings.GetComponentsInChildren<Button>().Single(b => b.name == "Button_OK"));
            yield return null;
            Expect(!settings.gameObject.activeSelf && league.Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.Welcome) != original,
                "confirm mail settings and return to pause");
            press("Resume");
            yield return null;
            var observer = league.ObserversOn(home.CurrentDate).Single().Staff;
            Expect(button("Advice Recruit Coach") == null && button("Advice Recruit Analyst") == null,
                "filled jobs must not advertise recruitment");
            press("Advice Search Players " + observer.Id);
            var search = Capture("AdviceSearch");
            while (search.MoveNext()) yield return search.Current;
            Expect(button("Advice Build Facility") == null, "advice must hide behind the dispatch panel");
            press("Close Scout Search");
            yield return null;
            press("Close Scouting");
            yield return null;
            press("Advice Build Facility");
            var facilities = Capture("Facility");
            while (facilities.MoveNext()) yield return facilities.Current;
            var panel = home.transform.Find("Facility Management/Facility Details");
            long beforeBuild = league.Balance;
            int visited = 0;
            foreach (var room in LegacyOpeningFacilityCatalog.Rooms)
            {
                string id = room.Id;
                press("Room " + id);
                var roomScreen = Capture("Room" + ++visited);
                while (roomScreen.MoveNext()) yield return roomScreen.Current;
                var roomPage = panel.Find("Facility " + id);
                var preview = roomPage.GetComponentsInChildren<Image>().Single(image => image.name == "HomeImage");
                Expect(roomPage.gameObject.activeInHierarchy && preview.sprite != null &&
                    button("Room " + id).transform.Find("Select").gameObject.activeInHierarchy, "room selection " + id);
                foreach (var copy in panel.GetComponentsInChildren<Text>())
                {
                    string value = copy.text ?? string.Empty;
                    if (value.Length == 0)
                        continue;
                    Expect(!value.Contains("WORD.") && !value.Contains("STRINGS.") &&
                        (!LegacyTitleGameSettings.English || !value.Any(ch => ch >= '\u4e00' && ch <= '\u9fff')),
                        $"room {id} caption {copy.name} '{value}'");
                    if (copy.name == "Func" || copy.name == "HomeDesc" || copy.name == "DisableText" ||
                        copy.name == "Name" || copy.name == "Upkeep Forecast")
                        Expect(copy.cachedTextGenerator.characterCountVisible >= value.Replace("\n", "").Length,
                            $"room {id} truncated {copy.name} '{value}'");
                }
                if (visited is 2 or 3)
                {
                    press(visited == 2 ? "BtnLevelUp" : "BtnBuild");
                    var offer = Capture(visited == 2 ? "UpgradeQuote" : "BuildQuote");
                    while (offer.MoveNext()) yield return offer.Current;
                    Expect(button("Confirm Construction") != null && league.Balance == beforeBuild, "unpaid quote " + id);
                    press("Cancel Construction Quote");
                    yield return null;
                    Expect(button("Confirm Construction") == null && league.Balance == beforeBuild &&
                        league.Construction.Active == null, "cancel quote " + id);
                }
                else if (visited >= 5)
                    Expect(!button("BtnBuild").interactable, "locked room " + id);
            }
            press("Room Home");
            yield return null;
            press("Review Room BedRoom");
            yield return null;
            Expect(button("BtnBuild").interactable && league.Balance == beforeBuild, "summary to bedroom");
            press("Close Facility");
            yield return null;
            var projects = InspectConstruction(press, button, snapshot);
            while (projects.MoveNext()) yield return projects.Current;
            yield return null;
            Expect(button("Advice Search Players " + observer.Id) != null, "advice must return after closing facilities");

            Navigate("staff");
            var staff = Capture("StaffCenter");
            while (staff.MoveNext()) yield return staff.Current;
            Expect(home.GetComponentInChildren<LegacyTeamInitView>() == null, "staff must open recruitment");
            press("Close Staff Center");
            yield return null;
            var badge = home.transform.Find("Team/Button").GetComponent<Button>();
            Expect(badge.IsInteractable(), "club badge outside tutorial");
            ClickStandalone(badge);
            var overview = Capture("TeamHome");
            while (overview.MoveNext()) yield return overview.Current;
            Expect(home.GetComponentInChildren<LegacyTeamInitView>() == null &&
                button("Team Open Calendar") != null, "team home from badge");
            var beforeEdit = league.PlayerClub;
            press("Edit Club Teams");
            yield return null;
            var input = home.GetComponentsInChildren<InputField>().Single(field => field.name == "Team Name Input");
            Expect(input.text == beforeEdit.Name, "team editor opens on this club");
            input.text = LegacyTitleGameSettings.Localize("测试战队", "Test team");
            press("Choose Team Badge 13");
            var editor = Capture("TeamEdit");
            while (editor.MoveNext()) yield return editor.Current;
            Expect(button("Choose Team Badge 13").transform.Find("select").gameObject.activeInHierarchy,
                "selected team badge");
            press("Cancel Team Edits");
            yield return null;
            Expect(league.PlayerClub == beforeEdit && button("Apply Team Edits") == null,
                "cancel must discard staged edits");
            press("Team Coach 0");
            var coach = Capture("RosterCoach");
            while (coach.MoveNext()) yield return coach.Current;
            var contract = GetComponentsInChildren<Transform>().Single(t => t.name == "Original Staff Contract Summary");
            var game = contract.parent.Find("Original Staff Profile Header/gameType").GetComponent<Image>();
            var contractValue = contract.Find("contractSelf/value").GetComponent<Text>();
            var salary = contract.Find("contractSelf/salaryUnitl").GetComponent<Text>();
            Expect(game.sprite != null && game.sprite.name == league.GameType.ToString() &&
                contractValue.cachedTextGenerator.vertexCount > 0 && salary.cachedTextGenerator.lineCount >= 2,
                "coach game badge, value and terms must render");
            press("Close Staff Contract Profile");
            yield return null;
            press("Team Member 0");
            var player = Capture("RosterPlayer");
            while (player.MoveNext()) yield return player.Current;
            var roster = home.GetComponentInChildren<LegacyTeamInitView>();
            Expect(roster != null && roster.ProfileOnly && button("Team Open Calendar") != null &&
                roster.transform.Find("Team Member Profile/Detail/Member").gameObject.activeInHierarchy &&
                !roster.transform.Find("Title").gameObject.activeInHierarchy, "profile over the original team page");
            if (league.GameType == LegacyOpeningConfig.Game.MOBA)
            {
                var detail = roster.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                ClickStandalone(detail.TutorialAbilityTab);
                yield return null;
                Canvas.ForceUpdateCanvases();
                detail.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0f;
                var abilities = Capture("RosterAbilities");
                while (abilities.MoveNext()) yield return abilities.Current;
                var more = detail.GetComponentInChildren<LegacyOpeningHeroPool>().transform.Find("DetailBtn");
                ClickStandalone(more.GetComponent<Button>());
                var heroes = Capture("RosterHeroes");
                while (heroes.MoveNext()) yield return heroes.Current;
                var pool = roster.GetComponentInChildren<LegacyOpeningMobaPickSelector>();
                Expect(pool != null && !pool.transform.Find("Select").gameObject.activeSelf, "read-only hero pool");
                var poolHeader = pool.transform.Find("Original Member Hero Pool");
                Expect(poolHeader != null && poolHeader.Find("Member/head").GetComponent<Image>().sprite != null &&
                    poolHeader.Find("MemberText").GetComponent<Text>().cachedTextGenerator.vertexCount > 0, "member identity");
                var levels = (RectTransform)pool.transform.Find("ToggleLevel");
                var all = (RectTransform)levels.Find("ALL/Background");
                Expect(levels.rect.Contains(levels.InverseTransformPoint(all.TransformPoint(all.rect.center))),
                    "mastery filters stay to the right of the portrait");
                var cards = pool.GetComponentsInChildren<LegacyOpeningMobaPickCard>();
                var viewport = cards[0].GetComponentInParent<ScrollRect>().viewport;
                Expect(cards.Length == 36 && cards.All(item =>
                {
                    var value = item.transform.Find("Exp").GetComponent<Text>();
                    var book = item.transform.Find("Knowledge Book").GetComponent<Image>();
                    var center = value.rectTransform.TransformPoint(value.rectTransform.rect.center);
                    var heroName = item.transform.Find("Name").GetComponent<Text>().cachedTextGenerator;
                    return heroName.vertexCount > 0 && heroName.lineCount == 1 &&
                        value.cachedTextGenerator.vertexCount > 0 && int.TryParse(value.text, out _) &&
                        book.isActiveAndEnabled && book.sprite != null &&
                        viewport.rect.Contains(viewport.InverseTransformPoint(center));
                }), "four fully visible rows of hero and class knowledge");
                LegacyOpeningMobaPickCard[] PoolCards() => pool.GetComponentsInChildren<LegacyOpeningMobaPickCard>();
                var heroIds = cards.Select(c => c.HeroId).ToArray();
                var roles = pool.transform.Find("TouggleType").GetComponentsInChildren<Toggle>();
                var allRoles = roles.Single(t => t.isOn);
                var fighterRole = roles.First(t => t != allRoles);
                ClickStandalone(cards[0].GetComponent<Button>());
                var shared = Capture("RosterHeroClass");
                while (shared.MoveNext()) yield return shared.Current;
                Expect(allRoles.isOn && heroIds.SequenceEqual(PoolCards().Select(c => c.HeroId)) &&
                    pool.GetComponentsInChildren<Transform>().Any(t => t.name == "CharacterDetail"),
                    "class cards show shared skills without filtering the grid");
                ClickStandalone(fighterRole);
                var fighter = Capture("RosterHeroFilter");
                while (fighter.MoveNext()) yield return fighter.Current;
                Expect(fighterRole.isOn && PoolCards().Length < cards.Length && PoolCards().Count(c => c.HeroId == 0) == 1,
                    "only the selected role filters the hero grid");
                ClickStandalone(allRoles);
                yield return null;
                Canvas.ForceUpdateCanvases();
                Expect(heroIds.SequenceEqual(PoolCards().Select(c => c.HeroId)), "return to all heroes in order");
                ClickStandalone(pool.transform.Find("btnOK").GetComponent<Button>());
                yield return null;
                Expect(!pool.gameObject.activeSelf && !detail.TutorialAbilityTab.interactable, "return to abilities");
            }
            press("Close Team Member");
            yield return null;
            Expect(button("Team Open Calendar") != null, "return to roster");
            string direction = button("Next Club Team").IsInteractable() ? "Next Club Team" : "Previous Club Team";
            press(direction);
            var other = Capture("RivalTeam");
            while (other.MoveNext()) yield return other.Current;
            Expect(button("Team Open Calendar") == null && button("Team Open Transfers") == null, "rival team restrictions");
            press(direction == "Next Club Team" ? "Previous Club Team" : "Next Club Team");
            yield return null;
            Expect(button("Team Open Transfers") != null, "return to managed club");
            press("Team Open Transfers");
            var agents = Capture("TeamRecruitment");
            while (agents.MoveNext()) yield return agents.Current;
            Expect(button("Open Listed Transfers") != null && button("Close Contract Market") == null,
                "team recruitment starts on free agents");
            press("Open Listed Transfers");
            var listings = Capture("TeamListings");
            while (listings.MoveNext()) yield return listings.Current;
            press("Listed To Tasks");
            yield return null;
            Expect(button("Return to Market Offer") != null, "listed players to analyst tasks");
            press("Return to Market Offer");
            yield return null;
            press("Dismiss Free Market");
            yield return null;
            Expect(button("Team Open Calendar") != null, "return from transfers to managed club");
            press("Team Open Calendar");
            var calendar = Capture("TeamCalendar");
            while (calendar.MoveNext()) yield return calendar.Current;
            var grid = home.transform.Find("Club Schedule/Schedule Panel/Days");
            var first = new DateTime(home.CurrentDate.Year, home.CurrentDate.Month, 1);
            first = first.AddDays(-(int)first.DayOfWeek);
            Expect(grid.childCount == 42, "six-week calendar grid");
            for (int i = 0; i < grid.childCount; i++)
            {
                var day = first.AddDays(i);
                var cell = grid.GetChild(i);
                Expect(cell.Find("Day").GetComponent<Image>().enabled == (day == home.CurrentDate.Date) &&
                    cell.Find("Day/TransferTextBG").gameObject.activeInHierarchy == league.ContractMarket.WindowOpen(day),
                    "transfer window and today marker");
            }
            press("Next Month");
            var nextMonth = Capture("TeamCalendarLeague");
            while (nextMonth.MoveNext()) yield return nextMonth.Current;
            press("Previous Month");
            yield return null;
            press("Toggle Standings");
            var standings = Capture("TeamStandings");
            while (standings.MoveNext()) yield return standings.Current;
            press("Toggle Standings");
            yield return null;
            press("Close Schedule");
            yield return null;
            Expect(button("Team Open Transfers") != null, "return from calendar to managed club");
            press("Close Team Home");
            yield return null;
            Expect(button("Close Team Home") == null && badge.IsInteractable(), "return from roster");

            Navigate("teamrelationmanager");
            yield return null;
            press("Team Relation Member 1");
            yield return null;
            Expect(button("Team Relation Member 1").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy &&
                !button("Team Relation Member 0").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                "selecting a teammate");
            var capture = Capture("Relations");
            while (capture.MoveNext()) yield return capture.Current;
            press("Show Active Team Activities");
            capture = Capture("TeamActivities");
            while (capture.MoveNext()) yield return capture.Current;
            press("Show Team Activities");
            capture = Capture("PlanTeamActivity");
            while (capture.MoveNext()) yield return capture.Current;
            press("Cancel Team Building");
            yield return null;
            press("Close Team Relations");
            yield return null;
            Expect(button("Close Team Relations") == null, "return from team relations");

            Navigate("communication");
            capture = Capture("Communication");
            while (capture.MoveNext()) yield return capture.Current;
            press("Communication Training");
            capture = Capture("TrainingInvites");
            while (capture.MoveNext()) yield return capture.Current;
            press("Communication Trades");
            yield return null;
            press("Close Club Communication");
            yield return null;
            Expect(button("Close Club Communication") == null, "return from communication");

            Navigate("scouting");
            capture = Capture("TransferCenter");
            while (capture.MoveNext()) yield return capture.Current;
            Expect(button("Browse Rival Clubs") != null && button("Free Market Tab") != null,
                "open the original transfers page before browsing rival clubs");
            press("Browse Rival Clubs");
            yield return null;
            capture = Capture("Scouting");
            while (capture.MoveNext()) yield return capture.Current;
            press("Open Free Market");
            yield return null;
            press("Market Analyst Tasks");
            capture = Capture("AnalystTasks");
            while (capture.MoveNext()) yield return capture.Current;
            press("Return to Market Offer");
            yield return null;
            Expect(button("Return to Market Offer") == null, "back to free agents");
            press("Dismiss Free Market");
            yield return null;
            press("Close Scouting");
            yield return null;
            Expect(button("Close Scouting") == null, "return from scouting");
            Debug.Log("Standalone management screens passed: staff, badge roster, relations, activities, communication and analyst tasks.");
        }

        private IEnumerator InspectConstruction(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot)
        {
            // Replay only the construction clock in a separate copy. No checkpoint or user profile is written.
            var (state, day) = save.Load().Restore();
            var model = state.Construction;
            var initial = model.RehabPlan(day);
            long funds = state.Balance;
            home.gameObject.SetActive(false);
            var previous = home;
            var previousLeague = league;
            home = Instantiate(homePrefab, transform, false);
            league = state;
            IEnumerator OpenBase()
            {
                home.Show(state, day);
                RefreshFacilityRooms();
                yield return null;
                if (button("Close Mailbox") != null)
                    press("Close Mailbox");
                yield return null;
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "construction");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            IEnumerator Capture(string key)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                string file = snapshot(key);
                foreach (var wait in WaitForScreen(file)) yield return wait;
            }
            for (int step = 0; step < 7; step++)
            {
                var open = OpenBase();
                while (open.MoveNext()) yield return open.Current;
                string next = model.RehabPlan(day).Next;
                press("Plan Rehab Center");
                yield return null;
                if (step == 0)
                {
                    var preview = Capture("RehabQuote");
                    while (preview.MoveNext()) yield return preview.Current;
                }
                press("Confirm Construction");
                yield return null;
                if (model.Active?.Quote.RoomId != next || button("Confirm Construction") != null)
                    throw new InvalidOperationException("Wrong project or stale confirmation after step " + step);
                if (step == 0)
                {
                    var building = Capture("RoomBuilding");
                    while (building.MoveNext()) yield return building.Current;
                    press("Room Home");
                    var summary = Capture("BaseBuilding");
                    while (summary.MoveNext()) yield return summary.Current;
                }
                day = model.Active.CompletionDay;
                model.AdvanceThrough(day);
                if (next == LegacyOpeningFacilityCatalog.Home)
                {
                    open = OpenBase();
                    while (open.MoveNext()) yield return open.Current;
                    var upgraded = Capture("BaseLevel" + model.GetLevel(next));
                    while (upgraded.MoveNext()) yield return upgraded.Current;
                }
            }
            var finished = OpenBase();
            while (finished.MoveNext()) yield return finished.Current;
            press("Room HealthCenter");
            var center = Capture("ReadyHealthCenter");
            while (center.MoveNext()) yield return center.Current;
            if (state.Balance != funds - initial.Remaining || day != initial.Earliest ||
                !state.Injuries.HasTreatmentRoom || button("Plan Rehab Center") != null)
                throw new InvalidOperationException("Rehab center did not unlock on the quoted terms.");
            home.gameObject.SetActive(false);
            Destroy(home.gameObject);
            home = previous;
            league = previousLeague;
            RefreshFacilityRooms();
            home.gameObject.SetActive(true);
            Debug.Log("Standalone facility passed: seven confirmed projects and all three base levels.");
        }

        private IEnumerator InspectPotential(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot)
        {
            var (state, day) = save.Load().Restore();
            var initial = state.AllPlayerMembers.First(player => player.Draft.Growth.PotentialGoals.Count > 0 &&
                player.Draft.Growth.PotentialGoals[0].ClaimId == 210006);
            int id = initial.Id;
            // The starter seed only guarantees one eligible prospect. In this isolated
            // fixture give a different player the original cup objective. Keep the real
            // 16-win prospect, club, contracts and both players' identities intact.
            var teammate = state.AllPlayerMembers.First(player => player.Id != id);
            var draft = teammate.Draft;
            var source = draft.Growth;
            var growth = new LegacyStarterRoster.Growth(source.ExperienceMax, source.Endurance, source.Personality,
                source.Patience, source.ContractAttitudeId, source.ConversationPoolId,
                source.TeamClaims.ToArray(), source.Traits.ToArray(),
                new[] { new LegacyStarterRoster.PotentialGoal(230004, draft.Potential + 10) });
            var other = teammate.WithDraft(new LegacyStarterRoster.Starter(draft.PlayerIdentity, draft.TemplateId,
                draft.Positions.ToArray(), draft.Abilities.ToArray(), draft.Potential, draft.Fans,
                draft.BodyEndurance, draft.MentalEndurance, growth, draft.Development));
            state.ReplaceOwnedMember(teammate, other);
            foreach (var candidate in new[] { initial, other })
            {
                var skills = candidate.Draft.Abilities.ToArray();
                skills[0] += candidate.Draft.Potential - skills.Sum() + .01f;
                state.ReplaceTrainingMember(candidate, candidate.Experience, skills, candidate.Draft.Endurance);
            }
            day = day.AddDays(1);
            state.AdvanceManagementDay(day);
            home.gameObject.SetActive(false);
            var fixture = Instantiate(homePrefab, transform, false);
            fixture.Show(state, day);
            yield return null;
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            if (state.Training.PotentialFor(other.Id).goal != 230004 || state.Training.PotentialFor(id).goal != 210006 ||
                button("Advice Dialogue " + other.Id) == null || button("Advice Dialogue " + id) == null)
                throw new InvalidOperationException("Two breakthroughs on the same day need two distinct player cards.");
            foreach (var wait in WaitForScreen(snapshot("PotentialPair"))) yield return wait;
            press("Advice Dialogue " + id);
            float until = Time.realtimeSinceStartup + 12;
            while (button("Player Dialogue Reply 0") == null && Time.realtimeSinceStartup < until)
                yield return null;
            yield return new WaitForSecondsRealtime(.25f);
            string prompt = snapshot("PotentialOffer");
            foreach (var wait in WaitForScreen(prompt)) yield return wait;
            string goal = LegacyTitleGameSettings.Localize("赢下 16 局比赛。", "Win 16 games.");
            if (!File.Exists(prompt) || button("Player Dialogue Reply 2") == null ||
                !fixture.GetComponentsInChildren<TMPro.TMP_Text>().Any(text => text.text.Contains(goal) && !text.isTextOverflowing))
                throw new InvalidOperationException("Missing original three-way breakthrough dialogue.");
            press("Player Dialogue Reply 0");
            until = Time.realtimeSinceStartup + 16;
            while (button("Confirm Player Dialogue") == null && Time.realtimeSinceStartup < until)
                yield return null;
            string reply = snapshot("PotentialAccepted");
            foreach (var wait in WaitForScreen(reply)) yield return wait;
            press("Confirm Player Dialogue");
            yield return null;
            if (state.Training.PotentialFor(id).stage != LegacyOpeningTraining.PotentialStage.Active ||
                state.Training.PotentialFor(other.Id).stage != LegacyOpeningTraining.PotentialStage.Offered ||
                button("Close Team Member") == null ||
                !fixture.GetComponentsInChildren<Text>().Any(text => text.name == "request" && text.text == goal))
                throw new InvalidOperationException("Refresh the speaker's profile without answering the other player.");
            foreach (var wait in WaitForScreen(snapshot("PotentialProfile"))) yield return wait;
            Text TaskLabel() => fixture.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Player Potential Task")
                .Find("content/content").GetComponent<Text>();
            var task = TaskLabel();
            if (task.text != goal + "\n0/16" || task.cachedTextGenerator.characterCountVisible < task.text.Length ||
                button("Finish Potential Task") != null || task.transform.parent.parent.GetSiblingIndex() != 0)
                throw new InvalidOperationException("Show the full active goal above the profile without a claim button.");
            press("Close Team Member");
            yield return null;
            yield return null;
            if (button("Close Mailbox") != null || button("Advice Dialogue " + other.Id) == null)
                throw new InvalidOperationException("Return to the club with the unanswered breakthrough still available.");
            press("Advice Potential " + id);
            yield return null;
            var detail = fixture.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            detail.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0f;
            yield return null;
            string progress = snapshot("PotentialProgress");
            foreach (var wait in WaitForScreen(progress)) yield return wait;
            var evaluation = detail.GetComponentsInChildren<LegacyOpeningPlayerOverview>().Single().transform;
            var labels = evaluation.GetComponentsInChildren<Text>()
                .Concat(evaluation.parent.Find("characteristic").GetComponentsInChildren<Text>()).ToArray();
            if (!File.Exists(reply) || !File.Exists(progress) || !labels.Any(text => text.text == "0/16") ||
                !labels.Any(text => text.name == "request" && text.text == goal &&
                    text.cachedTextGenerator.characterCountVisible >= goal.Length) ||
                LegacyTitleGameSettings.English && labels.Any(text => text.text.Any(ch => ch >= '\u4e00' && ch <= '\u9fff')))
                throw new InvalidOperationException("Missing player-specific 16-win progress.");
            press("Close Team Member");
            yield return null;
            yield return null;
            if (button("Close Mailbox") != null || button("Advice Potential " + id) == null ||
                button("Advice Dialogue " + other.Id) == null)
                throw new InvalidOperationException("Profile advice must return home rather than opening the inbox.");
            foreach (var wait in WaitForScreen(snapshot("PotentialReturn"))) yield return wait;

            // This second home is detached from the user's slot. Feed its ordinary match counter, then let the
            // management day decide the result and send the completion dialogue.
            state.Training.CheckBreakthroughWins(id, 16);
            day = day.AddDays(1);
            state.AdvanceManagementDay(day);
            var completed = state.Training.PotentialFor(id);
            if (completed.stage != LegacyOpeningTraining.PotentialStage.Success || completed.count != 16)
                throw new InvalidOperationException("Expected a pending reward for the completed objective.");
            fixture.Show(state, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            var players = state.AllPlayerMembers.ToArray();
            int slot = Array.FindIndex(players, player => player.Id == id);
            int before = players[slot].Draft.Potential;
            int ceiling = players[slot].Draft.Growth.PotentialGoals[completed.level].Target;
            int Potential() => state.AllPlayerMembers.Single(player => player.Id == id).Draft.Potential;
            ClickStandalone(fixture.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(nav => nav.name == "training")
                .GetComponentInChildren<Button>());
            yield return null;
            press("Inspect Trainee " + slot);
            yield return null;
            foreach (var wait in WaitForScreen(snapshot("PotentialFinish"))) yield return wait;
            if (TaskLabel().text != goal || button("Finish Potential Task") == null || ceiling <= before)
                throw new InvalidOperationException("Missing the original task completion button.");
            press("Finish Potential Task");
            until = Time.realtimeSinceStartup + 16f;
            while (button("Confirm Player Dialogue") == null && Time.realtimeSinceStartup < until)
                yield return null;
            foreach (var wait in WaitForScreen(snapshot("PotentialSuccess"))) yield return wait;
            if (button("Confirm Player Dialogue") == null || Potential() != before)
                throw new InvalidOperationException("Opening the completion dialogue must not pay the reward.");
            press("Confirm Player Dialogue");
            yield return null;
            foreach (var wait in WaitForScreen(snapshot("PotentialReward"))) yield return wait;
            if (Potential() != ceiling || state.Training.PotentialFor(id).level != completed.level + 1 ||
                state.Training.PotentialFor(other.Id).stage != LegacyOpeningTraining.PotentialStage.Offered ||
                button("Finish Potential Task") != null || button("Close Club Training") == null ||
                fixture.GetComponentsInChildren<Transform>().Any(t => t.name == "Player Potential Task") ||
                state.Training.ReplyPotential(id, completed, LegacyOpeningTraining.PotentialChoice.Acknowledge, day))
                throw new InvalidOperationException("Claim once, refresh training and leave the other offer alone.");
            press("Close Club Training");
            yield return null;
            if (button("Advice Dialogue " + other.Id) == null || button("Advice Dialogue " + id) != null)
                throw new InvalidOperationException("Only the unclaimed player's advice should remain.");
            Debug.Log($"Standalone potential reward passed: {before} to {ceiling}, once, other offer preserved.");
            fixture.gameObject.SetActive(false);
            Destroy(fixture.gameObject);
            home.gameObject.SetActive(true);
            Debug.Log("Standalone potential passed: three choices, accepted goal and player progress.");
        }

        private IEnumerator InspectAdviceFixtures(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot)
        {
            // This temporary home has no save handler. Execute the UI against a second copy
            // to avoid charging, dispatching or changing the slot used for reload comparisons.
            var (state, day) = save.Load().Restore();
            var savedHome = home;
            home.gameObject.SetActive(false);
            var fixtureHome = Instantiate(homePrefab, transform, false);
            home = fixtureHome;
            void Check(bool ok, string action)
            {
                if (!ok)
                    throw new InvalidOperationException("Standalone advice check failed at " + action);
            }
            string Caption(string name) => fixtureHome.GetComponentsInChildren<Text>().Single(item => item.name == name).text;
            var trainee = state.PlayerTeam.Members.Skip(1).First(item =>
                item.Draft.GetOverallAbility() < item.Draft.Potential && item.Draft.Growth.Endurance > 4);
            state.ReplaceTrainingMember(trainee, trainee.Draft.Growth.ExperienceMax, trainee.Draft.Abilities,
                trainee.Draft.Growth.Endurance);
            var scientist = state.PlayerTeam.Members.Last(item => item.Id != trainee.Id);
            var hero = state.DevelopmentRules.Champions.First(candidate =>
                scientist.Draft.Development.Skills.All(skill => skill.HeroId != candidate.Id));
            int limit = LegacyOpeningMobaResearch.Cost(1);
            state.Communication.AddMatchUnderstanding(scientist.Id, hero.Id, limit);
            Check(state.MobaResearch.NextSkill(scientist)?.HeroId != hero.Id, "strict research boundary");
            state.Communication.AddMatchUnderstanding(scientist.Id, hero.Id, 1);
            Check(state.MobaResearch.NextSkill(scientist) == (hero.Id, 1), "research just above cost");
            fixtureHome.Show(state, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            string path = snapshot("AdvicePlayers");
            for (int i = 0; i < 40 && !File.Exists(path); i++) yield return null;
            Check(File.Exists(path), "player cards");
            press("Advice Train " + trainee.Id);
            yield return null;
            Check(Caption("Training Member Name") == trainee.Draft.PlayerIdentity.Nickname, "training focus");
            int slot = Array.FindIndex(state.AllPlayerMembers.ToArray(), m => m.Id == trainee.Id);
            var plans = state.Training.PlansOn(day);
            var firstPlan = plans[0];
            var selectedCoach = state.CoachesOn(day).First().Staff;
            LegacyOpeningLeague.LeagueMember CurrentTrainee() => state.AllPlayerMembers.Single(m => m.Id == trainee.Id);
            int stamina = CurrentTrainee().Draft.Endurance;
            float xp = CurrentTrainee().Experience;
            IEnumerator SaveTrainingPage(string key)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                string screen = snapshot("Training" + key);
                foreach (var wait in WaitForScreen(screen)) yield return wait;
            }
            var details = fixtureHome.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            ClickStandalone(details.TutorialAbilityTab);
            yield return null;
            Check(details.TutorialAbilitySummary.gameObject.activeInHierarchy, "sidebar abilities");
            ClickStandalone(details.TutorialOverviewTab);
            yield return null;
            press("Close Training Sidebar");
            yield return null;
            Check(button("Close Training Sidebar") == null, "hide player details");
            press("Inspect Trainee " + slot);
            yield return null;
            Check(Caption("Training Member Name") == trainee.Draft.PlayerIdentity.Nickname, "reopen player details");
            var course = SaveTrainingPage("Base");
            while (course.MoveNext()) yield return course.Current;
            var menu = fixtureHome.transform.Find("Club Training/Original Training Layout/Original Training/TrainingBase/Report/Dropdown")
                .GetComponent<Dropdown>();
            Check(menu.options.Count == 3, "ability comparison periods");
            ClickStandalone(menu);
            yield return null;
            var option = menu.GetComponentsInChildren<Toggle>().Last();
            ClickStandalone(option);
            for (int i = 0; i < 30 && menu.transform.Find("Dropdown List") != null; i++) yield return null;
            Check(menu.value == 2, "annual changes");
            press("Add Training Plan " + slot);
            yield return null;
            Check(!button("Confirm Training Selection").IsInteractable(), "no plan preselected");
            press("Next Original Plans");
            yield return null;
            press("Training Card Page 0");
            yield return null;
            press("Choose Training Card 0");
            var card = SaveTrainingPage("Choice");
            while (card.MoveNext()) yield return card.Current;
            press("Cancel Training Selection");
            yield return null;
            Check(state.Training.GetActive(trainee.Id) == null && CurrentTrainee().Draft.Endurance == stamina &&
                CurrentTrainee().Experience == xp, "browsing must not change training");
            press("Add Training Plan " + slot);
            yield return null;
            press("Choose Training Card 0");
            yield return null;
            press("Toggle Plan Player");
            yield return null;
            press("Toggle Plan Player");
            yield return null;
            var list = button("Choose Training Card 0").GetComponentInParent<ScrollRect>();
            list.verticalNormalizedPosition = 0;
            yield return null;
            press("Choose Training Coach 0");
            var coach = SaveTrainingPage("Coach");
            while (coach.MoveNext()) yield return coach.Current;
            var accept = button("Confirm Training Selection");
            press("Confirm Training Selection");
            yield return null;
            accept.onClick.Invoke();
            var active = state.Training.GetActive(trainee.Id);
            Check(active != null && active.PlanId == firstPlan.Id && active.CoachId == selectedCoach.Id &&
                active.EndsOn == day.AddDays(firstPlan.Days) && CurrentTrainee().Draft.Endurance == stamina - firstPlan.EnduranceCost &&
                CurrentTrainee().Experience == xp - firstPlan.ExperienceCost, "one coached enrollment and one charge");
            var running = SaveTrainingPage("Progress");
            while (running.MoveNext()) yield return running.Current;
            press("End Training Plan " + slot);
            yield return null;
            press("Keep Current Training");
            yield return null;
            Check(state.Training.GetActive(trainee.Id) == active, "retain current training");
            press("End Training Plan " + slot);
            yield return null;
            press("Stop Current Training");
            yield return null;
            Check(state.Training.GetActive(trainee.Id) == null && CurrentTrainee().Draft.Endurance == stamina - firstPlan.EnduranceCost &&
                CurrentTrainee().Experience == xp - firstPlan.ExperienceCost, "no refund on cancellation");
            press("Training Skill Counters");
            var guide = SaveTrainingPage("Counters");
            while (guide.MoveNext()) yield return guide.Current;
            var rules = fixtureHome.GetComponentInChildren<LegacyOpeningMobaSkillGuide>();
            ClickStandalone(rules.transform.Find("UICenter/Btn_Close").GetComponent<Button>());
            yield return null;
            Check(button("Add Training Plan " + slot) != null, "back from skill counters");
            Debug.Log("Standalone training passed: annual report, cards, coaching, one charge, early stop and counters.");
            press("Close Club Training");
            yield return null;
            press("Advice Research " + scientist.Id);
            yield return null;
            Check(Caption("Training Member Name") == scientist.Draft.PlayerIdentity.Nickname &&
                Caption("Research Knowledge") == (limit + 1).ToString(), "research focus");
            const string approve = "Original Research Application Accept";
            const string cancel = "Original Research Application Cancel";
            var project = SaveTrainingPage("ResearchHero");
            while (project.MoveNext()) yield return project.Current;
            press("Choose Research Subject");
            var selector = SaveTrainingPage("ResearchSelector");
            while (selector.MoveNext()) yield return selector.Current;
            press("Research Hero 0");
            yield return null;
            press("Cancel Research Heroes");
            yield return null;
            Check(Caption("Research Knowledge") == (limit + 1).ToString(), "cancel target replacement");
            press("Research Category 0");
            yield return null;
            Check(!button(approve).IsInteractable(), "coach assignment required");
            var tasks = button("Research Category 0").GetComponentInParent<ScrollRect>();
            tasks.verticalNormalizedPosition = 0;
            yield return null;
            press("Research Guide 0");
            var summary = SaveTrainingPage("ResearchCoach");
            while (summary.MoveNext()) yield return summary.Current;
            var startProject = button(approve);
            press(approve);
            yield return null;
            startProject.onClick.Invoke();
            var runningProject = state.MobaResearch.Projects.Single(item => item.MemberId == scientist.Id);
            Check(runningProject.Target == hero.Id && runningProject.CoachId == selectedCoach.Id &&
                state.Communication.HeroUnderstanding(scientist.Id, hero.Id) == 1, "one charge for one project");
            var lab = SaveTrainingPage("ResearchOverview");
            while (lab.MoveNext()) yield return lab.Current;
            press("Compare League Skills 0");
            yield return null;
            press("Close League Comparison");
            yield return null;
            press("Mastery Role 1");
            yield return null;
            press("Mastery Role 0");
            yield return null;
            press("New Original Research");
            var empty = SaveTrainingPage("ResearchNew");
            while (empty.MoveNext()) yield return empty.Current;
            Check(!button(approve).IsInteractable(), "manual application starts empty");
            press("Original Research Application Player 0");
            yield return null;
            press("Choose Research Subject");
            yield return null;
            press("Research Hero 0");
            yield return null;
            press("Close Research Heroes");
            yield return null;
            Check(button("Research Category 0") != null, "use a role instead of a hero");
            press(cancel);
            yield return null;
            press("Review Research Project " + runningProject.Id);
            yield return null;
            Check(Caption("Research Member") == scientist.Draft.PlayerIdentity.Nickname, "review research for right player");
            press("Return to Research Overview");
            yield return null;
            press("Skill Player 0");
            yield return null;
            int beforeSkills = state.AllPlayerMembers.First().Draft.Development.Skills.Count;
            Check(beforeSkills >= 2, "at least two removable skills");
            press("Open Original Skill Forget");
            yield return null;
            press("Mark Skill 0");
            var forget = SaveTrainingPage("ResearchForget");
            while (forget.MoveNext()) yield return forget.Current;
            press("Original Skill Removal Accept");
            yield return null;
            press("Original Skill Removal Cancel");
            yield return null;
            Check(state.AllPlayerMembers.First().Draft.Development.Skills.Count == beforeSkills, "no removal before confirmation");
            press("Open Original Skill Forget");
            yield return null;
            var all = fixtureHome.transform.Find("Club MOBA Skill Research/Original Research/Original Skill Removal/" +
                "Scroll View/Viewport/Content/Skill/Toggle").GetComponent<Toggle>();
            ClickStandalone(all);
            yield return null;
            Check(all.isOn, "select all learned skills");
            press("Original Skill Removal Accept");
            yield return null;
            press("Original Skill Removal Accept");
            yield return null;
            Check(state.AllPlayerMembers.First().Draft.Development.Skills.Count == 0 &&
                state.CaptureCheckpoint(day).Restore().League.AllPlayerMembers.First().Draft.Development.Skills.Count == 0,
                "multi-skill removal and reload");
            Debug.Log("Standalone skill research passed: member and target, one charge, role filter, select all, forget and reload.");
            press("Close MOBA Research");
            yield return null;
            int id = state.ObserversOn(day).Single().Staff.Id;
            press("Advice Search Players " + id);
            yield return null;
            press("Confirm Scout Search");
            yield return null;
            press("Close Scouting");
            yield return null;
            Check(state.Scouting.CurrentSeek(id) != null && button("Advice Search Players " + id) == null,
                "dispatch must remove idle analyst");
            fixtureHome.gameObject.SetActive(false);
            Destroy(fixtureHome.gameObject);
            home = savedHome;
            var model = state.Training;
            var plan = model.PlansOn(day).First(item => model.StartBlock(trainee.Id, item.Id, false, day).Length == 0);
            Check(model.TryStart(trainee.Id, plan.Id, false, day) && model.TryStop(trainee.Id, day), "training stop");
            var player = state.AllPlayerMembers.Single(item => item.Id == trainee.Id);
            state.ReplaceTrainingMember(player, player.Draft.Growth.ExperienceMax, player.Draft.Abilities,
                player.Draft.Growth.Endurance);
            var restored = state.CaptureCheckpoint(day).Restore().League;
            player = restored.AllPlayerMembers.Single(item => item.Id == trainee.Id);
            Check(!restored.Training.NeedsTraining(player, day.AddDays(59)) &&
                restored.Training.NeedsTraining(player, day.AddDays(60)), "60 days after a stopped course and reload");
            home.gameObject.SetActive(true);
            Debug.Log("Standalone advice passed: training, research, dispatch and 60-day reminder.");
        }

        private IEnumerator InspectFpsResearch(Action<string> press, Func<string, Button> button, Func<string, string> snapshot)
        {
            void Check(bool pass, string step)
            {
                if (!pass)
                    throw new InvalidOperationException("Standalone FPS research failed: " + step);
            }
            IEnumerator Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                var file = snapshot("FpsResearch" + page);
                foreach (var wait in WaitForScreen(file)) yield return wait;
            }

            // Original retail FPS matches do not award inventory. Give this disposable team materials
            // directly, leaving the user's roster, the 2025 save and the production rules untouched.
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var state = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("Session Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            state.SelectLeague(config.LeagueId);
            state.ConfirmTeam();
            var day = state.OpeningDate;
            var players = state.AllPlayerMembers.ToArray();
            int id = players[0].Id, other = players[1].Id;
            var edits = players.Select(p => new LegacyOpeningLeague.PlayerEdit(p.Draft.PlayerIdentity)).ToArray();
            var identity = edits[0];
            var longName = LegacyTitleGameSettings.Localize("深蓝海岸战术分析师九号", "NorthernCoastReserve_2017");
            edits[0] = new LegacyOpeningLeague.PlayerEdit(longName, identity.FirstName, identity.LastName,
                identity.Nation, identity.CustomFigure);
            Check(state.ApplyCurrentPlayerEdits(players, edits, out _) == LegacyOpeningLeague.PlayerEditRejection.None,
                "name a player before starting research");
            var model = state.FpsResearch;
            model.Restore(new LegacyOpeningFpsResearch.Saved
            {
                knowledge = new[]
                {
                    new LegacyOpeningFpsResearch.Knowledge { memberId = id, mapId = 1, level = 1, count = 16 },
                    new LegacyOpeningFpsResearch.Knowledge { memberId = id, mapId = 2, level = 3, count = 1 },
                    new LegacyOpeningFpsResearch.Knowledge { memberId = other, mapId = 3, level = 2, count = 1 },
                    new LegacyOpeningFpsResearch.Knowledge { memberId = other, mapId = 4, level = 3, count = 1 }
                },
                techniqueKnowledge = new[]
                {
                    new LegacyOpeningFpsResearch.TechniqueKnowledge { memberId = id, knowledgeId = 2, count = 4 },
                    new LegacyOpeningFpsResearch.TechniqueKnowledge { memberId = id, knowledgeId = 4, count = 3 },
                    new LegacyOpeningFpsResearch.TechniqueKnowledge { memberId = other, knowledgeId = 4, count = 2 },
                    new LegacyOpeningFpsResearch.TechniqueKnowledge { memberId = other, knowledgeId = 8, count = 4 }
                },
                learnedSkills = new[]
                {
                    new LegacyOpeningFpsResearch.LearnedSkill { memberId = id, mapId = 1, skillId = 3 },
                    new LegacyOpeningFpsResearch.LearnedSkill { memberId = id, mapId = 2, skillId = 3 },
                    new LegacyOpeningFpsResearch.LearnedSkill { memberId = other, mapId = 3, skillId = 1 }
                }
            }, day);
            var prior = home;
            prior.gameObject.SetActive(false);
            home = Instantiate(homePrefab, transform, false);
            home.Show(state, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "training")
                .GetComponentInChildren<Button>());
            yield return null;
            press("Open FPS Map Research");
            var main = Capture("Home");
            while (main.MoveNext()) yield return main.Current;
            press("View FPS Skills");
            var learned = Capture("Learned");
            while (learned.MoveNext()) yield return learned.Current;
            Check(home.HasOpenPanel && home.BlurFacility, "modal research background");
            press("Inspect FPS Skill 1");
            yield return null;
            var filter = button("Inspect FPS Skill 1").transform.parent.parent.parent.parent.Find("Dropdown_Map")
                .GetComponent<Dropdown>();
            ClickStandalone(filter);
            yield return null;
            ClickStandalone(filter.GetComponentsInChildren<Toggle>().ElementAt(1));
            for (int i = 0; i < 35 && filter.transform.Find("Dropdown List") != null; i++) yield return null;
            Check(filter.value == 1 && button("Inspect FPS Skill 0") != null && button("Inspect FPS Skill 1") == null,
                "filter identical skills by map");
            press("FPS Research Player 1");
            yield return null;
            Check(filter.value == 0 && button("Inspect FPS Skill 0") != null,
                "another player's skills must not be hidden by the previous map filter");
            press("FPS Research Player 0");
            yield return null;
            press("View FPS Knowledge");
            yield return null;
            press("Open FPS Map Application");
            yield return null;
            press("FPS Application Map 2");
            yield return null;
            const string map = "FPS Map Application Accept";
            Check(!button(map).IsInteractable(), "cannot borrow inventory from another map");
            press("FPS Application Map 1");
            yield return null;
            press("FPS Application Tier 3");
            yield return null;
            Check(!button(map).IsInteractable(), "tier must match");
            press("FPS Map Application Player 0");
            yield return null;
            Check(button("FPS Application Tier 3").transform.Find("Select").gameObject.activeInHierarchy,
                "inspecting the same player must keep the chosen map tier");
            press("FPS Application Map 2");
            yield return null;
            Check(button("FPS Application Tier 2").transform.Find("Select").gameObject.activeInHierarchy &&
                !button(map).IsInteractable(), "reset to tier two and price the new map");
            press("FPS Application Map 1");
            var apply = Capture("Map");
            while (apply.MoveNext()) yield return apply.Current;
            var submit = button(map);
            Check(submit.IsInteractable(), "switching back restores the affordable tier without spending materials");
            submit.transform.parent.parent.Find("Scroll View").GetComponent<ScrollRect>().verticalNormalizedPosition = 0;
            var price = Capture("Cost");
            while (price.MoveNext()) yield return price.Current;
            press(map);
            yield return null;
            submit.onClick.Invoke();
            var project = model.Active(id);
            Check(project is { mapId: 1, level: 2 } && model.Count(id, 1, 1) == 1 && project.DueOn == day.AddDays(7),
                "one charge and correct due date");
            Transform Card(int index) => button("Inspect FPS Project " + index).transform.Find("Doing");
            void Inspect(int index, string path) => ClickStandalone(Card(index).Find(path).GetComponent<Button>());
            const string closePlayer = "Close Training Sidebar", closeCoach = "Close Staff Contract Profile";
            string PlayerName() => button(closePlayer).transform.parent.Find("Title/Training Member Name").GetComponent<Text>().text;
            Check(!Card(project.id).Find("Coach").gameObject.activeSelf, "map research has no instructor link");
            press("Inspect FPS Project " + project.id);
            yield return null;
            press("Return to FPS Overview");
            yield return null;
            press("FPS Research Player 2");
            yield return null;
            press("Open FPS Skill Application");
            var empty = Capture("Empty");
            while (empty.MoveNext()) yield return empty.Current;
            const string train = "FPS Skill Application Accept";
            Check(!button(train).IsInteractable() && !button("FPS Skill Application Player 0").IsInteractable(),
                "no starting materials and no second assignment for a busy player");
            press("FPS Skill Application Player 1");
            var skills = Capture("Skill");
            while (skills.MoveNext()) yield return skills.Current;
            press("FPS Application Skill 1");
            yield return null;
            var scroll = button("FPS Application Skill 1").GetComponentInParent<ScrollRect>();
            press("FPS Skill Material 0");
            yield return null;
            Check(button("FPS Application Skill 1").transform.Find("Select").gameObject.activeInHierarchy,
                "the same map material keeps the chosen skill");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            press("FPS Application Coach 0");
            yield return null;
            scroll.verticalNormalizedPosition = 1;
            yield return null;
            press("FPS Skill Material 1");
            yield return null;
            var firstSkill = button("FPS Application Skill 0").transform;
            Check(firstSkill.Find("Select").gameObject.activeInHierarchy &&
                firstSkill.Find("Conflict").gameObject.activeInHierarchy && !button(train).IsInteractable() &&
                button("FPS Application Coach 0") == null && button("Close Staff Contract Profile") == null &&
                !scroll.content.Find("Summary").gameObject.activeInHierarchy && model.KnowledgeCount(other) == 2,
                "a new tier with insufficient techniques must clear the old skill, coach and summary");
            scroll.verticalNormalizedPosition = 0;
            var shortage = Capture("SkillShortfall");
            while (shortage.MoveNext()) yield return shortage.Current;
            scroll.verticalNormalizedPosition = 1;
            yield return null;
            press("FPS Skill Material 0");
            yield return null;
            Check(firstSkill.Find("Select").gameObject.activeInHierarchy &&
                !firstSkill.Find("Conflict").gameObject.activeInHierarchy && button(train).IsInteractable() &&
                button("FPS Application Coach 0").transform.Find("Select").gameObject.activeInHierarchy &&
                scroll.content.Find("Summary").gameObject.activeInHierarchy, "restore the available skill and first coach");
            press("FPS Application Skill 1");
            yield return null;
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            press("FPS Application Coach 0");
            var coach = Capture("Coach");
            while (coach.MoveNext()) yield return coach.Current;
            foreach (var step in LegacyOpeningFpsResearchView.CheckResearchCoach(press, button, Capture, Check))
                yield return step;
            press(train);
            var active = Capture("Active");
            while (active.MoveNext()) yield return active.Current;
            Check(model.Active(other) is { mapId: 3, skillId: 7 } && model.KnowledgeCount(other) == 1 &&
                model.Count(other, 4, 3) == 1 &&
                model.TechniqueCount(other, 4) == 0 && model.TechniqueCount(other, 8) == 0, "skill and technique charge");
            var skill = model.Active(other);
            var coachProfile = state.TrainingCoach(skill.coachId);
            Inspect(skill.id, "Coach/name");
            var coachCard = Capture("ProjectCoach");
            while (coachCard.MoveNext()) yield return coachCard.Current;
            Check(button(closePlayer) == null && button(closeCoach) != null && ShowsTrainingCoach(coachProfile),
                "the project coach name opens the assigned instructor, not the project");
            press("Open Staff Renewal Offer");
            yield return null;
            press("Close Staff Contract");
            yield return null;
            Check(ShowsTrainingCoach(coachProfile), "return from renewal to the assigned coach");
            Inspect(project.id, "Member/nickname");
            var playerCard = Capture("ProjectPlayer");
            while (playerCard.MoveNext()) yield return playerCard.Current;
            var label = Card(project.id).Find("Member/nickname").GetComponent<Text>();
            Check(button(closeCoach) == null && PlayerName() == longName && label.text == longName &&
                label.preferredWidth * label.rectTransform.localScale.x <= label.rectTransform.rect.width + .5f &&
                button("FPS Research Player 1").transform.Find("Image").gameObject.activeSelf,
                "the long name opens the other project's player without changing the inventory owner");
            press(closePlayer);
            yield return null;
            Inspect(skill.id, "Member");
            yield return null;
            Check(PlayerName() == skill.memberName, "the first card must follow the shorter project after sorting");
            Inspect(skill.id, "Coach");
            yield return null;
            Check(button(closePlayer) == null && ShowsTrainingCoach(coachProfile), "switch profiles from the portraits");
            press(closeCoach);
            yield return null;
            Check(button(closeCoach) == null && button(closePlayer) == null && button("Return to FPS Overview") == null &&
                model.Active(id) == project && model.Active(other) == skill, "profile visits leave both projects running");
            press("FPS Research Player 0");
            yield return null;
            press("Forget FPS Materials");
            yield return null;
            press("FPS Forget Entry 0 0");
            yield return null;
            press("FPS Skill Removal Accept");
            yield return null;
            press("FPS Skill Removal Cancel");
            yield return null;
            Check(model.KnowledgeCount(id) == 2, "cancel cannot spend inventory");
            var stale = model.TechniqueMaterials(id).ToArray();
            stale[0].count++;
            Check(!model.TryForgetSelection(id, model.MapMaterials(id).ToArray(), stale, model.Learned(id).ToArray(),
                new[] { 1 }) && model.KnowledgeCount(id) == 2 && model.Learned(id).Count() == 2 &&
                model.TechniqueCount(id, 2) == 4, "a stale stack must cancel the entire operation");
            press("Forget FPS Materials");
            yield return null;
            press("FPS Forget Entry 0 0");
            yield return null;
            var pick = button("FPS Forget Entry 1 0");
            ClickStandalone(pick.transform.parent.parent.Find("Toggle").GetComponent<Toggle>());
            yield return null;
            pick.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0;
            yield return null;
            press("FPS Forget Entry 2 1");
            yield return null;
            press("FPS Skill Removal Accept");
            var forget = Capture("Forget");
            while (forget.MoveNext()) yield return forget.Current;
            press("FPS Skill Removal Accept");
            yield return null;
            var loaded = state.CaptureCheckpoint(day).Restore().League;
            var restored = loaded.FpsResearch;
            Check(restored.Count(id, 2, 3) == 1 && restored.Count(id, 1, 1) == 0 &&
                !restored.TechniqueMaterials(id).Any() && restored.Learned(id).Single().mapId == 1 &&
                restored.Active(other)?.skillId == 7 && restored.Active(id)?.level == 2, "group removal and reload");
            press("Leave FPS Research");
            yield return null;
            press("Close Club Training");
            yield return null;
            loaded.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.PlayerFpsMapResearch, false);
            restored.AdvanceThrough(skill.DueOn);
            home.Show(loaded, skill.DueOn);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "training")
                .GetComponentInChildren<Button>());
            yield return null;
            press("Open FPS Map Research");
            yield return null;
            Inspect(skill.id, "Coach/name");
            yield return null;
            Check(ShowsTrainingCoach(coachProfile), "inspect the same instructor after completion and reload");
            press(closeCoach);
            var readyCard = Capture("ProjectReady");
            while (readyCard.MoveNext()) yield return readyCard.Current;
            Check(restored.AwaitingClaim(other)?.id == skill.id && restored.Learned(other).Count() == 1 &&
                restored.Active(id)?.id == project.id && !Card(project.id).Find("Coach").gameObject.activeSelf,
                "profile inspection cannot collect the ready reward or start another project");
            press("Leave FPS Research");
            yield return null;
            press("Close Club Training");
            yield return null;
            home.gameObject.SetActive(false);
            Destroy(home.gameObject);
            home = prior;
            home.gameObject.SetActive(true);
            Debug.Log("Standalone FPS research passed: two projects, costs, empty, cancel, selection and reload.");
        }

        // CaptureScreenshot writes asynchronously. A frame count is unreliable on fast
        // render loops and when a concurrent editor build is using the same disk.
        private static IEnumerable WaitForScreen(string file)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (!File.Exists(file) || new FileInfo(file).Length == 0)
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    throw new IOException("Capture did not arrive: " + Path.GetFileName(file));
                yield return null;
            }
            // A successful click can still leave blank captions in the legacy font boxes.
            // Record node paths only. Screen-specific checks decide which captions are required.
            foreach (var label in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            {
                if (!label.isActiveAndEnabled || label.canvasRenderer.cull ||
                    label.canvasRenderer.GetInheritedAlpha() < .01f || label.color.a < .01f ||
                    string.IsNullOrWhiteSpace(label.text) || label.cachedTextGenerator.vertexCount > 0)
                    continue;
                var node = label.transform;
                string address = node.name;
                for (int i = 0; i < 4 && node.parent != null; i++)
                {
                    node = node.parent;
                    address = node.name + "/" + address;
                }
                Debug.Log($"Standalone blank label: {Path.GetFileName(file)} {address}");
            }
        }

        private IEnumerator InspectTitleSettings(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool english = Environment.GetCommandLineArgs().Contains("-checkEnglish");
            bool reload = phase == "SettingsReload";
            bool startup = LegacyTitleGameSettings.English;
            int currency = english ? 1 : 0, date = english ? 2 : 0;
            string target = english ? "English" : "Chinese";

            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + target + page))) yield return step;
            }

            Dropdown Field(string name) =>
                titleSettings.transform.Find("Animation/Game/" + name + "/Dropdown").GetComponent<Dropdown>();

            IEnumerable Select(string field, int value)
            {
                var menu = Field(field);
                ClickStandalone(menu);
                yield return null;
                var list = menu.transform.Find("Dropdown List");
                require(list != null, "No settings dropdown for " + field);
                ClickStandalone(list.GetComponentsInChildren<Toggle>()[value]);
                while (menu.transform.Find("Dropdown List") != null) yield return null;
                require(menu.value == value, "Settings dropdown lost selection for " + field);
            }

            void VerifyLanguage()
            {
                Canvas.ForceUpdateCanvases();
                var background = titleSettings.transform.Find("Animation/Game/RunInBackground").GetComponent<Text>();
                require(background.cachedTextGenerator.characterCountVisible >= background.text.Length &&
                    background.cachedTextGenerator.lineCount <= 2, "Truncated run-in-background caption.");
                require(Field("Language").value == (english ? 1 : 0) &&
                    Field("Currency").value == currency && Field("TimeFormat").value == date &&
                    Field("Currency").captionText.text == (english ? "CNY" : "美元") &&
                    titleSettings.GetComponentsInChildren<Text>().Any(t => t.text == (english ? "Language" : "语言")),
                    "Wrong settings language, currency or date.");
            }

            while (button("Open Career Title Settings") == null) yield return null;
            yield return null;
            require(startup == (reload ? english : !english), "Unexpected startup language. Run both settings directions in order.");
            press("Open Career Title Settings");
            foreach (var step in Capture("Game")) yield return step;
            var entry = button("Open Career Title Settings");
            var rect = (RectTransform)entry.transform;
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(entry.GetComponentInParent<Canvas>().worldCamera,
                    rect.TransformPoint(rect.rect.center))
            };
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(titleSettings.transform),
                "Settings failed to block the title menu.");
            if (reload)
            {
                VerifyLanguage();
                require(LegacyTitleGameSettings.FormatMoney(300000) == (english ? "2,086,746 CNY" : "$300,000") &&
                    LegacyTitleGameSettings.FormatDate(new DateTime(2017, 1, 19)) ==
                        (english ? "2017/01/19" : "19/01/2017"), "Reopened game lost the selected display formats.");
                press("Button_Cancel");
                yield return null;
                require(titleSettings == null, "Unchanged settings require no discard confirmation.");
                foreach (var step in Capture("Title")) yield return step;
                yield break;
            }

            foreach (var step in Select("Currency", currency)) yield return step;
            foreach (var step in Select("TimeFormat", date)) yield return step;
            foreach (var step in Select("Language", english ? 1 : 0)) yield return step;
            VerifyLanguage();
            require(LegacyTitleGameSettings.English == startup, "Preview overwrote persisted language.");
            foreach (var step in Capture("Preview")) yield return step;
            press("BtnVideo");
            foreach (var step in Capture("Video")) yield return step;
            press("BtnAudio");
            foreach (var step in Capture("Audio")) yield return step;
            press("BtnGame");
            yield return null;
            press("Button_Cancel");
            foreach (var step in Capture("Discard")) yield return step;
            require(!button("Button_OK").IsInteractable(), "Discard prompt must block the settings below it.");
            press("Keep Editing Settings");
            yield return null;
            VerifyLanguage();
            press("Button_Cancel");
            yield return null;
            press("Confirm Discard Settings");
            yield return null;
            require(titleSettings == null && LegacyTitleGameSettings.English == startup,
                "Discard persisted tentative language.");
            press("Open Career Title Settings");
            yield return null;
            require(Field("Currency").value != currency && Field("TimeFormat").value != date,
                "Discard persisted tentative currency or date.");
            foreach (var step in Select("Language", english ? 1 : 0)) yield return step;
            foreach (var step in Select("Currency", currency)) yield return step;
            foreach (var step in Select("TimeFormat", date)) yield return step;
            VerifyLanguage();
            press("Button_OK");
            foreach (var step in Capture("Confirmed")) yield return step;
            require(titleSettings == null && LegacyTitleGameSettings.English == english, "Did not commit language.");
            void Caption(Button item, string name, string expected)
            {
                var text = item.transform.Find(name).GetComponent<Text>();
                require(text.isActiveAndEnabled && text.text == expected &&
                    text.cachedTextGenerator.characterCountVisible >= expected.Length &&
                    text.cachedTextGenerator.lineCount == 1, "Incomplete title caption: " + expected);
            }
            var registration = button("Register Career Player");
            require(!registration.interactable, "Offline player registration must stay unavailable.");
            Caption(registration, "Newgame1", english ? "Player Registration" : "选手注册");
            Caption(registration, "Newgame1 (1)", english ? "Unavailable in this build" : "本版本未开放");
            press("Enter Career Game");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in Capture("Modes")) yield return step;
            Caption(button("Open Career Manager Mode"), "Newgame1", english ? "Manager Mode" : "经理模式");
            Caption(button("Open Career Story Mode"), "Newgame1", english ? "Story Mode" : "故事模式");
            press("Back To Career Title");
            yield return new WaitForSecondsRealtime(.6f);
            require(button("Open Career Title Settings") != null, "Return from modes to the title.");
        }

        private IEnumerator CheckStandalone(string phase)
        {
            string root = Application.persistentDataPath;
            bool inspectSponsors = phase == "MOBA-reload" && Environment.GetCommandLineArgs().Contains("-checkCupSponsors");
            bool inspectManagement = phase == "MOBA-reload" && Environment.GetCommandLineArgs().Contains("-checkManagement");
            bool inspectAdvice = phase == "MOBA-reload" && Environment.GetCommandLineArgs().Contains("-checkHomeAdvice");
            // Title settings deliberately exercise saved preferences and an unsaved preview.
            // Every other isolated run chooses its language even if this phase has just been added.
            bool testingLanguage = phase is "SettingsApply" or "SettingsReload";
            bool checkEnglish = Environment.GetCommandLineArgs().Contains("-checkEnglish");
            if (!testingLanguage)
                PlayerPrefs.SetInt(LegacyTitleGameSettings.LanguageKey, checkEnglish ? 1 : 0);

            string Snapshot(string page)
            {
                Require(testingLanguage || LegacyTitleGameSettings.English == checkEnglish,
                    $"Unexpected language for {phase} at {page}.");
                string language = LegacyTitleGameSettings.English ? "en" : "zh";
                string file = $"{page}-{language}-{Screen.width}x{Screen.height}.png";
                string path = Path.Combine(root, file);
                // Repeating a phase must wait for this frame's file, not a capture from a previous run.
                if (File.Exists(path))
                    path = Path.Combine(root, Guid.NewGuid().ToString("N") + "-" + file);
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("Standalone screen: " + Path.GetFileName(path));
                return path;
            }

            // The full feedback pass writes over 70 captures. Keep individual action and capture deadlines.
            float budget = phase is "Preview-live" or "Preview-finalPlay" or "Preview-finalDefend" ? 325f :
                phase is "ChessFX" or "ChessFXLow" ? 160f : 100f;
            float deadline = Time.realtimeSinceStartup + budget;
            string lastAction = "startup";
            Button ButtonFor(string id) => GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == id);
            void Press(string id)
            {
                lastAction = id;
                var b = ButtonFor(id);
                if (b == null || !b.IsInteractable())
                    throw new InvalidOperationException("Required button unavailable: " + id);
                ClickStandalone(b);
            }
            void Require(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException(message);
            }
            IEnumerator Run()
            {
                string[] parts = phase.Split('-');
                Require(parts.Length == 2 && parts[0] is "MOBA" or "FPS" or "Story" &&
                    parts[1] is "save" or "reload", "Invalid phase.");
                bool writing = parts[1] == "save";
                bool story = parts[0] == "Story";
                string label = "Standalone " + parts[0];
                if (phase == "MOBA-save")
                {
                    Require(!Directory.EnumerateFiles(root, "*.json").Any(), "Expected a fresh test profile.");
                    var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
                    var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
                    var source = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
                    source.SelectLeague(config.LeagueId);
                    source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                    source.ConfirmTeam();
                    var delivery = source.OpeningDate.AddDays(1);
                    Require(!source.CupSponsors.HasAvailableOffers, "No sponsor offers before advancing the calendar.");
                    source.AdvanceManagementDay(delivery);
                    Require(source.CupSponsors.AvailableOfferCount == 6 && source.LeagueSponsors.HasOffersOn(delivery),
                        "The first management day must deliver the two cup batches and league terms.");
                    File.WriteAllText(Path.Combine(root, "legacy-opening.json"), JsonUtility.ToJson(source.CaptureCheckpoint(delivery)));
                }
                if (phase is "FPS-save" or "Story-save")
                {
                    string prefix = story ? "legacy-player-career." : "legacy-opening.";
                    string sample = Path.Combine(Application.dataPath, "..", "Samples", parts[0] + ".json");
                    string path = Path.Combine(root, prefix + Guid.NewGuid().ToString("N") + ".json");
                    File.Copy(sample, path);
                    File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                }
                while (ButtonFor("Enter Career Game") == null) yield return null;
                // Newly activated panels participate in the UI raycast after the next canvas pass.
                yield return null;
                Press("Enter Career Game");
                yield return null;
                Press(story ? "Open Career Story Mode" : "Open Career Manager Mode");
                yield return null;
                if (story)
                {
                    // Match the ordering in the actual title picker. Free-time checks may already
                    // have populated this isolated profile with additional career slots.
                    var slots = LegacyPlayerCareerStore.Discover(root);
                    var target = slots.First();
                    string path = Path.Combine(root, target.Store.FileName);
                    var untouched = slots.Skip(1).Select(entry => Path.Combine(root, entry.Store.FileName))
                        .ToDictionary(name => name, File.ReadAllText);
                    string initial = File.ReadAllText(path);
                    Press("Open Player Career Slots");
                    yield return null;
                    var card = ButtonFor("Player Career Title Save Slot 0").transform.Find("Panel");
                    Require(card.Find("Text").GetComponent<Text>().text == (writing ? "06/11" : "06/12") &&
                        card.Find("Text (4)").GetComponent<Text>().text == "LV 17",
                        "The title card must display the archived June story's saved date and settled level.");
                    Press("Confirm Player Career Title Load");
                    yield return null;
                    Press("Load Selected Player Career");
                    while (loadingProfile) yield return null;
                    yield return null;
                    var career = playerCareer.StandaloneCareer;
                    Require(career != null, "The story profile failed to load.");
                    var disk = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(initial);
                    Require(career.Date == new DateTime(2017, 6, writing ? 11 : 12) &&
                        career.Node.id == disk.node && disk.rosterVersion == 0 && File.ReadAllText(path) == initial,
                        "Title did not restore the original story checkpoint.");
                    if (writing)
                    {
                        Require(career.CanVisitFreeTime && !career.IsNoonFreeTime, "Restore the June 11 evening.");
                        Press("Finish Career Free Time");
                        var calendar = GetComponentsInChildren<RectTransform>().Single(t => t.name == "Original Player Career Next Day");
                        var days = (RectTransform)calendar.Find("Day/Days");
                        var curtain = (RectTransform)calendar.Find("Time/Black");
                        // A slow frame may span both clips. The actual player must still present the day and time.
                        playerCareer.AdvancePlayerFrame(5f);
                        Require(career.Node.action == "CareerCalendarTransition" && days.gameObject.activeInHierarchy,
                            "A stalled frame must not skip the day transition.");
                        float minDayX = 0, maxCurtainX = 0;
                        while (career.Node.action == "CareerCalendarTransition")
                        {
                            if (days.gameObject.activeInHierarchy) minDayX = Mathf.Min(minDayX, days.anchoredPosition.x);
                            if (curtain.gameObject.activeInHierarchy) maxCurtainX = Mathf.Max(maxCurtainX, curtain.anchoredPosition.x);
                            yield return null;
                        }
                        Debug.Log($"Standalone calendar minDayX={minDayX} maxCurtainX={maxCurtainX}.");
                        Require(minDayX < -190f && maxCurtainX > 2200f, "The calendar transition did not animate in the player.");
                        disk = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(path));
                        Require(career.Date == new DateTime(2017, 6, 12) && disk.node == career.Node.id &&
                            disk.rosterVersion == 0 && File.ReadAllText(path) != initial, "Day change did not persist.");
                    }
                    Require(LegacyPlayerCareerStore.Discover(root).Count == slots.Count &&
                        untouched.All(pair => File.ReadAllText(pair.Key) == pair.Value),
                        "Advancing or loading the story modified a different career slot.");
                    Debug.Log($"Standalone story {career.Date:yyyy-MM-dd} node={career.Node.id} balance={career.Money} otherSlots={untouched.Count}.");
                }
                else
                {
                    Press("Continue Latest Career");
                    while (loadingProfile) yield return null;
                    Require(home != null && save != null && league != null, "The manager profile failed to load.");
                    yield return null;
                    if (parts[0] == "FPS")
                        CheckDisplayedMatchMail(writing);
                    if (phase == "FPS-reload")
                    {
                        string folder = Path.Combine(Application.dataPath, "..");
                        LegacyMirageValidation.CheckArchived(File.ReadAllText(Path.Combine(folder, "Samples", "mirage-v1.json")),
                            Path.Combine(folder, "..", "mirage-frames.txt"));
                        string utilityArchive = Path.Combine(folder, "Samples", "train-v3-utility.json");
                        if (File.Exists(utilityArchive))
                        {
                            string json = File.ReadAllText(utilityArchive);
                            LegacyMirageValidation.CheckUtilityArchive(json, Path.Combine(folder, "..", "train-v3-frames.txt"));
                            LegacyMirageValidation.CheckUtilityPresentation(json);
                        }
                    }
                    if (parts[0] == "FPS")
                        Require(LegacyStarterRoster.FpsSlots.Select(LegacyOpeningCoachView.TrainingPositionName)
                            .SequenceEqual(LegacyTitleGameSettings.English
                                ? new[] { "Entry Fragger", "Support", "Lurker", "IGL", "Sniper" }
                                : new[] { "突破手", "辅助", "自由人", "指挥", "狙击手" }),
                            "Wrong FPS training labels for the current language.");
                    string club = parts[0] == "MOBA" ? "Season Test" : "FPS 2025 Test";
                    var current = save.Load();
                    // Original MOBA checkpoints predate the optional game field.
                    bool MatchesGame(string game) => (string.IsNullOrEmpty(game) ? "MOBA" : game) == parts[0];
                    Require(league.PlayerClub.Name == club && current.clubName == club && MatchesGame(current.game) &&
                        LegacyOpeningConfig.StartDate.AddDays(current.days) == home.CurrentDate, "Manager profile mismatch.");
                    if (writing)
                    {
                        if (ButtonFor("Close Mailbox") != null) Press("Close Mailbox");
                        yield return null;
                        string old = save.FileName;
                        Press("Open Club Pause Menu");
                        yield return null;
                        Press("Save Game  As");
                        yield return null;
                        GetComponentsInChildren<InputField>().Single(f => f.name == "Manager Save Name").text = label;
                        yield return null;
                        Press("Save Manager Career As");
                        Require(savingProfile, "Save As must display the input-blocking original progress strip.");
                        while (savingProfile) yield return null;
                        Require(save.FileName != old, "Save As did not activate a separate slot.");
                    }
                    if (inspectSponsors)
                    {
                        if (ButtonFor("Close Mailbox") != null) Press("Close Mailbox");
                        yield return null;
                        var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
                        ClickStandalone(nav.GetComponentInChildren<Button>());
                        yield return null;
                        string sponsorsShot = Snapshot("Sponsors");
                        foreach (var step in WaitForScreen(sponsorsShot)) yield return step;
                        Require(home.transform.Find("Business Sponsors/UIBusiness/UITeamSponser/Cup").gameObject.activeInHierarchy,
                            "The original cup sponsor panel must open from the club.");
                        Press("Sign Cup Sponsor 0 0");
                        yield return null;
                        string offersShot = Snapshot("Offers");
                        foreach (var step in WaitForScreen(offersShot)) yield return step;
                        Require(ButtonFor("Confirm Cup Sponsor Contract") != null, "Missing offer confirmation.");
                        Press("Back To Cup Sponsors");
                        yield return null;
                        Require(ButtonFor("Sign Cup Sponsor 0 0") != null, "Back must not sign a contract.");
                        Press("Open Business Endorsements");
                        yield return null;
                        string endorsementsShot = Snapshot("Endorsements");
                        foreach (var step in WaitForScreen(endorsementsShot)) yield return step;
                        Press("Endorsement Publicity Tab");
                        yield return null;
                        string publicityShot = Snapshot("Publicity");
                        foreach (var step in WaitForScreen(publicityShot)) yield return step;
                        Press("Return to Business Sponsors");
                        yield return null;
                        Require(ButtonFor("Sign Cup Sponsor 0 0")?.IsInteractable() == true &&
                            ButtonFor("Open League Sponsors")?.IsInteractable() == true,
                            "The original business tabs must retain both delivered sponsor routes.");
                        Press("Close Business");
                        yield return null;
                        Require(ButtonFor("Close Business") == null, "Business did not close.");
                    }
                    if (inspectManagement)
                    {
                        if (ButtonFor("Close Mailbox") != null) Press("Close Mailbox");
                        yield return null;
                        var steps = InspectManagement(Press, ButtonFor, Snapshot);
                        while (steps.MoveNext()) yield return steps.Current;
                    }
                    if (inspectAdvice)
                    {
                        var steps = InspectAdviceFixtures(Press, ButtonFor, Snapshot);
                        while (steps.MoveNext()) yield return steps.Current;
                        steps = InspectPotential(Press, ButtonFor, Snapshot);
                        while (steps.MoveNext()) yield return steps.Current;
                    }
                    if (phase == "FPS-reload" && Environment.GetCommandLineArgs().Contains("-checkFpsResearch"))
                    {
                        var steps = InspectFpsResearch(Press, ButtonFor, Snapshot);
                        while (steps.MoveNext()) yield return steps.Current;
                    }
                    var saved = save.Load();
                    Require(saved.saveName == label && saved.days == current.days && MatchesGame(saved.game) &&
                        saved.clubName == club && saved.gameSeed == current.gameSeed, "Saved manager checkpoint mismatch.");
                    Require(JsonUtility.ToJson(saved.financeLedger) == JsonUtility.ToJson(current.financeLedger),
                        "Save As changed the finance ledger.");
                    if (parts[0] == "FPS")
                        Require(saved.matchMail.Length == 398 && saved.matchMail.Select(row => (row.Key, row.read, row.acknowledged))
                            .SequenceEqual(league.MatchMail.Capture().Select(row => (row.Key, row.read, row.acknowledged))) &&
                            !saved.retirementReports.OrderBy(report => report.dayTicks).Last().read &&
                            saved.fpsResults.Length == 398 && saved.fpsResults.Select(row => JsonUtility.ToJson(row))
                            .SequenceEqual(current.fpsResults.Select(row => JsonUtility.ToJson(row))),
                            "Saving changed the historical FPS results.");
                    Debug.Log($"Standalone manager {club} {home.CurrentDate:yyyy-MM-dd} days={saved.days} seed={saved.gameSeed} slot={save.FileName}.");
                }
            }

            var run = testingLanguage
                ? InspectTitleSettings(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaChampion" or "FpsChampion" ? InspectChampionAward(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaTrainingMail" or "FpsTrainingMail" ? InspectTrainingMail(phase, Press, ButtonFor, Snapshot, Require)
                    : phase is "MobaStaffUnlock" or "FpsStaffUnlock" ? InspectStaffUnlock(phase, Press, ButtonFor, Snapshot, Require)
                    : phase is "MobaFacilityMail" or "FpsFacilityMail" ? InspectFacilityMail(phase, Press, ButtonFor, Snapshot, Require)
                    : phase == "CupClaims" ? InspectCupClaims(Press, ButtonFor, Snapshot, Require)
                : phase is "ChapterLocked" or "ChapterGrant" or "ChapterKeep" or "ChapterSlots" or "ChapterAccept" or "ChapterRefuse"
                ? InspectChapter(phase, Press, ButtonFor, Snapshot, Require)
                : phase == "FullEncounter" ? InspectFullEncounter(Press, ButtonFor, Snapshot, Require)
                : phase is "MobaYouth" or "FpsYouth" ? InspectYouthCup(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaWorldTitle" or "FpsWorldTitle" or "MobaWorldKeep" or "FpsWorldKeep"
                    ? InspectWorldChampion(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "LessonStart" or "LessonResume" ? InspectResearchLesson(phase == "LessonResume", Press, ButtonFor, Snapshot, Require)
                : phase is "ChessFX" or "ChessFXLow" ? InspectChessFeedback(Press, ButtonFor, Snapshot, Require, phase == "ChessFXLow")
                : phase == "TransferHistory" ? InspectTransferHistory(Press, ButtonFor, Snapshot, Require)
                : phase is "MobaClubMail" or "FpsClubMail" or "MobaTable" or "FpsTable" or "MobaTableEnd" or "FpsTableEnd" or "MobaTableWinter" or "FpsTableWinter" ? InspectLeagueTable(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaResult" or "FpsResult" or "MobaDiscard" or "FpsDiscard" ? InspectResearchLetters(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaStaff" or "FpsStaff" or "MobaHire" or "FpsHire" ? InspectStaffCenter(phase, Press, ButtonFor, Snapshot, Require)
                : phase == "StorySlots" ? InspectStorySlots(Press, ButtonFor, Snapshot, Require)
                : phase is "MobaSlots" or "FpsSlots" ? InspectSaveCards(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "AdvicePriority" or "TwoCoaches" or "MobaTraining" or "FpsTraining" or "MobaIdentity" or "FpsIdentity" or "MobaDeparture" or "FpsDeparture"
                        ? InspectPlayerEditor(phase, Press, ButtonFor, Snapshot, Require)
                : phase == "RoomMax" ? InspectFullBase(Press, ButtonFor, Snapshot, Require)
                : phase is "MobaHealth" or "FpsHealth" or "MobaHealthFull" or "FpsHealthFull" ? InspectHealth(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "ClubCamp" or "CampRepeat" or "ClubBundle" or "ClubCash" or "ClubShort" or "ClubKnowledge" or "ClubTrade" or "ClubDecline" or "TradeMail" or "TrainMail" or "CampEndMail" ? InspectCommunication(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaCup" or "MobaCupNext" or "MobaSponsorNext" or "MobaSponsorStart" or "MobaBenchNext" or "MobaStatsResume" or "MobaGoldResume" or "MobaOrdersResume" or "MobaChartsNext" or "MobaTacticResumeNext" or "MobaBattle" or "MobaSkills" or "MobaWorld" or "MobaWorldNext" or "MobaWorldDecider" or "MobaWorldNews" or "MobaCupReports"
                    ? InspectMobaSeries(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "SponsorTabs" or "SponsorBrands" or "LeagueQuotes" or "BusinessDetails" or "FpsPublicity" or "MobaPublicity" or "FpsCampaignResult" or "MobaCampaignResult" or "BusinessEndorser" or "MobaEndorsementResult" or "FpsEndorsementResult" or "EndorserListing" or "EndorserRenewal" ? InspectSponsorTabs(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaDraw" or "FpsDraw" ? InspectCupSchedule(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaActivity" or "FpsActivity" ? InspectActivityMail(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaAnalysis" or "FpsAnalysis" ? InspectAnalysisMail(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaTeam" or "FpsTeam" or "MobaRate" or "FpsRate" ? InspectTeamBuilding(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaScoutMail" or "FpsScoutMail" or "MobaFreeScout" or "FpsFreeScout" or "MobaCompare" or "FpsCompare" or "PlayerMarket" or "FpsMarket" or "MobaRelationFull" or "FpsRelationFull" or "MobaScoutMove" or "FpsScoutMove" or "MobaScoutHistory" or "FpsScoutHistory" or "MobaClosed" or "FpsClosed" or "PlayerTerms" or "FpsTerms" or "PlayerRenew" or "FpsRenew" or "MobaRelationRenew" or "FpsRelationRenew" ? InspectTransferMarket(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "FpsPrizeFromBusiness" or "FpsBonusFromMail" or "MobaRenewalMail" or "MobaRenewalPair" or
                    "MobaTitlePay" or "FpsTitlePay" ? InspectFinanceSample(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaBadgeHistory" or "FpsBadgeHistory" ? InspectBadgeHistory(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "MobaNat" or "FpsNat" or "MobaObserverExit" or "FpsObserverExit" or "MobaObserverYear" or "FpsObserverYear" or "MobaArchive" or "FpsArchive" or "MobaBills" or "MobaFinance" or "FpsFinance" ? InspectClubRecords(phase, Press, ButtonFor, Snapshot, Require)
                : phase == "ClubHistory" ? InspectClubHistory(Press, ButtonFor, Snapshot, Require)
                : phase == "RoomReserve" ? InspectReserveRoom(Press, ButtonFor, Snapshot, Require)
                : phase.StartsWith("Night", StringComparison.Ordinal) && phase.Length > 5 && char.IsDigit(phase[5]) ||
                    phase.StartsWith("Noon", StringComparison.Ordinal) && phase.Length > 4 && char.IsDigit(phase[4])
                    ? InspectSceneResume(phase, Press, ButtonFor, Snapshot, Require)
                : phase is "HeroResearch" or "ResearchSlots" ? InspectHeroResearch(phase, Press, ButtonFor, Snapshot, Require)
                : phase == "FpsSpareShop" ? InspectFpsSpareShop(ButtonFor, Snapshot, Require)
                : phase == "FpsPlayoff" ? InspectFpsPlayoff(Press, ButtonFor, Snapshot, Require)
                : phase == "FpsPeriods" ? InspectFpsPeriods(Press, ButtonFor, Snapshot, Require)
                : phase is "FpsMatch" or "FpsOpening" ? InspectFpsMatch(Press, ButtonFor, Snapshot, Require,
                    phase == "FpsOpening")
                : phase is "MobaAdvance" or "FpsAdvance" ? InspectCalendarAdvance(phase, Press, ButtonFor, Snapshot, Require)
                : phase == "FpsCupDecider" ? InspectFpsDecider(Press, ButtonFor, Snapshot, Require)
                : phase is "WorldEntry" or "SponsorSign"
                ? InspectManagerMail(phase == "WorldEntry", Press, ButtonFor, Snapshot, Require)
                : phase.StartsWith("MentorTour", StringComparison.Ordinal) || phase is "LadderAuto" or "LadderResume" or "LadderTeam" or "LadderPlayer" or "ContactQueue" or "ContactReload" or
                    "NightBed" or "NightPC" or "NightBedReload" or "NightPCReload" or "DayMap" or "NightMap" or
                    "Rank2" or "Rank3" or "Rank10" or "RankReload" or
                    "HeroCatalog" or "CareerRoster" or "CareerSettings" or "FreeNoon" or "FreeEvening" or
                    "AprilTraining" or "AprilTrainingMid" or "AprilTrainingJungle" or
                    "AprilTrainingEarly" or "AprilTrainingCommon" or "AprilCoach" or
                    "DraftClock" or "DraftHand" or "DraftBench0" or "DraftBench1" or "DraftBench2" or "DraftBench3" or "DraftBench4" or "DraftEquipped" or "DraftLibrary" or "PhoneVisit" or "MentorVisit" or "MentorCinema" or "MentorTrain" or "MentorLimit" or "MentorNear" or "MentorOver" or "MentorApril" or "MentorJune" or "MentorPair" or
                    "DormNap" or "DormPC" or "DormForum" or "Restaurant" or "BookVisit" or "SocialFeed" or "FoodUse" or "FoodReturn" or "FoodPressure" or "PlanStore" or "PlanTrain" or "PlanJune" or "PlanFans" or "PlanAprilFans" or "PlanJuneStore" or
                    "QuizStart" or "QuizResume" or "CityVote" or "BarVisit" or "BallotEligible" or "BallotLoss" or
                    "BallotRegistered" or "BallotClosed" or "BallotNoon" or "AprilWin" or "AprilLoss" or
                    "AprilVote" or "BarExact" or "BarBroke"
                ? InspectExploration(phase, Press, ButtonFor, Snapshot, Require)
                : phase.StartsWith("Preview-", StringComparison.Ordinal)
                ? CheckPreview(phase, Press, Require, Snapshot, ButtonFor) : Run();
            while (true)
            {
                try
                {
                    Application.runInBackground = true;
                    Require(Time.realtimeSinceStartup < deadline, $"Standalone {phase} exceeded {budget} seconds. Last requested action: {lastAction}.");
                    if (!run.MoveNext()) break;
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    QuitPlayer(1);
                    yield break;
                }
                yield return run.Current;
            }
            Debug.Log("Standalone phase passed: " + phase);
            QuitPlayer(0);
        }
    }

    internal sealed partial class LegacyOpeningTraining
    {
        internal void CheckBreakthroughWins(int id, int wins)
        {
            for (int round = 0; round < wins; round++)
                RecordPotentialGame(id, 0, true);
        }
    }
}
#endif
