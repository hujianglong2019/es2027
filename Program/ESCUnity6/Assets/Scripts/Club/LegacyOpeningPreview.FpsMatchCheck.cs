#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        internal LegacyFpsMatchFrame ObservedFpsFrame => fpsSpectator?.DisplayedRound;
        internal string ObservedFpsFunds => funds.text;
    }

    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable CheckFpsMapReport(Transform report, LegacyOpeningFpsMatchResult result,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var card = result.DisplayStatistics();
            var common = report.Find("Common");
            var mvp = common.Find("MVP");
            var winners = card.Players.Where(player => player.Side == card.WinnerSide).ToArray();
            var best = winners.OrderByDescending(player => player.Rating).ThenByDescending(player => player.Kills).First();
            if (best.Rating == 0 && best.Kills == 0)
                best = winners.Last();
            var member = league.CurrentMatchParticipant(result.Fixture, best.MemberId, home.CurrentDate).Member;
            bool archived = best.Positions.Count > 0 && !string.IsNullOrEmpty(best.Nation);
            require(result.SeriesMorale ? archived : member != null && best.Positions.Count == 0 && string.IsNullOrEmpty(best.Nation),
                "Run both fixtures: map-time identity on new maps, member-ID lookup on the older recordings.");
            var identity = member?.Draft.PlayerIdentity ?? default;
            string nation = archived ? best.Nation : identity.Nation;
            string region = archived ? best.Region : identity.Region;
            string position = archived ? best.Positions[0] : member.Draft.Positions[0];
            string Caption(Transform parent, string path) => parent.Find(path).GetComponent<Text>().text;
            require(Caption(mvp, "nation/img_nation/nationName") == LegacyRegionLabels.Origin(
                league.IdentityEditConfig.DisplayNation(nation, nation), nation, region) &&
                mvp.Find("nation/img_nation").GetComponent<Image>().sprite != null &&
                Caption(mvp, "Position/Position/Position1/Text") == LegacyOpeningFpsPresentation.RoleLabel(position) &&
                Caption(mvp, "start/Text") == LegacyTitleGameSettings.Localize("首发", "Starter") &&
                Caption(common, "MvpKDA/Kill/Value") == best.Kills.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                "Recover the winning player by ID with the correct native captions.");
            if (result.GameNumber != 1)
                yield break;
            IEnumerable Capture(string name)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsReport" + name))) yield return step;
            }
            IEnumerable WaitForFeed(Transform replay, string feed)
            {
                // The replay index advances by a bounded number of ticks per Update. The history
                // shell appears immediately, but its controls only become raycastable after layout.
                const string root = "FPS Round History/Rounds/";
                double deadline = Time.realtimeSinceStartupAsDouble + 16;
                while (replay != null && replay.gameObject.activeInHierarchy && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    var title = replay.Find(root + feed + "/Round")?.GetComponent<Text>();
                    if (title != null && title.isActiveAndEnabled && title.depth >= 0 && !title.canvasRenderer.cull &&
                        title.cachedTextGenerator.vertexCount >= 4 && replay.Find(root + "Progress")?.gameObject.activeInHierarchy != true)
                        yield break;
                    yield return null;
                }
                require(false, "The replay index did not draw " + feed + " before opening the report.");
            }
            var stats = common.Find("Statistics");
            var accuracy = stats.Find("team1/title/Accuracy").GetComponent<Button>();
            ClickStandalone(accuracy);
            foreach (var step in Capture("Counts")) yield return step;
            var lead = card.Players.OrderByDescending(player => player.Shots == 0 ? 0f :
                (float)player.Hits / player.Shots).First();
            var cell = stats.Find($"team{lead.Side + 1}/player{lead.Slot + 1}/Accuracy").GetComponent<Text>();
            string units = $"{lead.Hits}/{lead.Shots}";
            require(cell.text == units && cell.color == Color.yellow, "Mark the hit-rate leader in count mode.");
            foreach (int side in new[] { 0, 1 })
            {
                var club = result.Club(league, side);
                var name = stats.Find($"clubicon{side + 1}/name").GetComponent<TMPro.TMP_Text>();
                var link = name.GetComponent<Button>();
                require(link != null && name.text == club.name && name.raycastTarget && !name.isTextTruncated &&
                    name.textInfo.lineCount == 1 && (name.fontStyle & TMPro.FontStyles.Underline) != 0,
                    "The archived map should link both original club names.");
                ClickStandalone(link);
                foreach (var step in Capture(side == 0 ? "OwnTeam" : "RivalTeam")) yield return step;
                var team = report.parent.Find("FPS Report Team");
                Button TeamButton(string key) => team.GetComponentsInChildren<Button>().Single(b => b.name == key);
                var players = side == 0 ? league.AllPlayerMembers.ToArray() :
                    league.GetAiRosterOn(league.GetMatchTeam(club.teamId), home.CurrentDate).Members.ToArray();
                int slot = side == 0 ? 1 : 0; // The decider setup renamed our second starter after this map.
                string nickname = players[slot].Draft.PlayerIdentity.Nickname;
                require(!report.gameObject.activeSelf && team.gameObject.activeInHierarchy &&
                    Caption(TeamButton("Team Member " + slot).transform, "person/nickname") == nickname &&
                    team.GetComponentsInChildren<Text>().Single(t => t.name == "Team Home Title").text
                        .Contains(LegacyTitleGameSettings.FormatDate(home.CurrentDate)),
                    "Show today's roster without replacing the historical scoreboard.");
                ClickStandalone(TeamButton("Close Team Home"));
                yield return null;
                require(report.gameObject.activeInHierarchy && team == null && name.text == club.name &&
                    EventSystem.current.currentSelectedGameObject == link.gameObject && cell.text == units &&
                    !report.Find("FPS Report Map 1").GetComponent<Button>().IsInteractable(),
                    "Return to the same map, selected club and hit-count display.");
            }
            ClickStandalone(mvp.Find("Head").GetComponent<Button>());
            foreach (var step in Capture("Mvp")) yield return step;
            var detail = report.Find("FPS Report Profile");
            string Selected() => Caption(detail, "Map Player/Nickname");
            require(Selected() == best.Nickname && !accuracy.IsInteractable(), "Open this MVP, not the same slot on the other team.");
            ClickStandalone(detail.Find("Map Player/Next Player").GetComponent<Button>());
            foreach (var step in Capture("Next")) yield return step;
            require(Selected() == card.Players[(best.Side * 5 + best.Slot + 1) % card.Players.Count].Nickname,
                "Next player must follow the original map order.");
            ClickStandalone(detail.Find("Map Player/Previous Player").GetComponent<Button>());
            yield return null;
            foreach (string tab in new[] { "Fights", "Utility" })
            {
                ClickStandalone(detail.Find("Map Player/Player " + tab).GetComponent<Button>());
                yield return null;
                var viewer = GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Replay");
                var history = viewer.Find("FPS Round History/Rounds");
                require(history != null && !report.gameObject.activeInHierarchy, "Open the selected player's history.");
                foreach (var step in WaitForFeed(viewer, tab == "Fights" ? "Kill Feed" : "Utility Feed")) yield return step;
                foreach (var step in Capture(tab)) yield return step;
                if (result.SeriesMorale)
                {
                    foreach (var step in CheckFpsReplayLogs(viewer, tab, Capture, require)) yield return step;
                    history = viewer.Find("FPS Round History/Rounds");
                }
                ClickStandalone(history.Find("Return").GetComponent<Button>());
                yield return null;
                require(detail.gameObject.activeInHierarchy && Selected() == best.Nickname && cell.text == units,
                    "Keep the same report, MVP, and units when leaving player history.");
            }
            ClickStandalone(detail.Find("Current Player/Btn_Close").GetComponent<Button>());
            yield return null;
            if (result.SeriesMorale)
            {
                ClickStandalone(stats.Find("team1/player1/AvgDamage").GetComponent<Button>());
                yield return null;
                var replay = GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Replay");
                foreach (var step in WaitForFeed(replay, "Spending")) yield return step;
                foreach (var step in CheckFpsReplayLogs(replay, "Spending", Capture, require)) yield return step;
                require(report.gameObject.activeInHierarchy && cell.text == units &&
                    !report.Find("FPS Report Map 1").GetComponent<Button>().IsInteractable(),
                    "The spending receipt must return to the originating map and accuracy units.");
            }
            ClickStandalone(stats.Find("team2/title/Accuracy").GetComponent<Button>());
            yield return null;
            require(cell.text.Contains("%"), "The other team header restores percentages.");
            ClickStandalone(report.Find("FPS Map Development").GetComponent<Button>());
            foreach (var step in Capture("ReadOnly")) yield return step;
            CheckFpsGrowthTable(report, result, false, require);
            require(report.Find("FPS Growth Panel/Apply FPS Lineup") == null, "An archived report cannot change the lineup.");
            ClickStandalone(report.Find("FPS Growth Panel/Close FPS Growth").GetComponent<Button>());
            yield return null;
            require(stats.gameObject.activeInHierarchy && cell.text.Contains("%"), "Restore the original map and accuracy display.");

            foreach (int number in new[] { 2, 1 })
            {
                ClickStandalone(report.Find("FPS Report Map " + number).GetComponent<Button>());
                foreach (var step in Capture("Map" + number)) yield return step;
                report = GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Match Result");
                var current = report.Find("FPS Report Map " + number).GetComponent<Button>();
                require(!current.IsInteractable() && current.GetComponentInChildren<Text>().color == (Color)new Color32(255, 210, 104, 255) &&
                    report.Find("Prepare Next FPS Map") == null, "Indicate just the active map on the archived report.");
            }
        }

        private static void CheckFpsEventFocus(Transform viewer, PointerEventData cursor, string actor,
            Action<bool, string> require)
        {
            var rows = viewer.Cast<Transform>().Where(row => row.name.StartsWith("Player ", StringComparison.Ordinal) &&
                row.Find("selected") != null).ToArray();
            var map = viewer.Find("Battlefield");
            var name = map.Find("Player Name").GetComponent<Text>();
            var ring = (RectTransform)map.Find("Player Selection");
            string Nick(Transform row) => row.Find("txt_name").GetComponent<Text>().text;
            bool Focused(Transform row) => row.Find("selected").gameObject.activeSelf && name.isActiveAndEnabled &&
                name.text == Nick(row) && ring.gameObject.activeInHierarchy &&
                ring.anchoredPosition == ((RectTransform)map.Find(row.name)).anchoredPosition;
            void CheckActor()
            {
                var selected = rows.SingleOrDefault(row => row.Find("selected").gameObject.activeSelf);
                require(rows.Length == 10 && rows.All(row => !row.Find("Gear Detail").gameObject.activeSelf) &&
                    (actor == "—" ? selected == null && !name.isActiveAndEnabled : selected != null && Focused(selected) &&
                    actor.EndsWith(" · " + Nick(selected), StringComparison.Ordinal) &&
                    map.Find("Player Status").GetComponent<Text>().text.StartsWith(actor.Split(' ')[0] + " · ", StringComparison.Ordinal)),
                    $"The parked pointer must not override {actor} with {name.text} or open an equipment tooltip.");
            }
            // Repeat uGUI's enter + zero-delta move after the log has disappeared, at the actual button location.
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(cursor, hits);
            require(hits.Count > 0, "The event button should uncover the spectator.");
            cursor.pointerCurrentRaycast = hits[0];
            var hit = hits[0].gameObject.transform;
            for (var t = hit; t != null && t != viewer; t = t.parent)
            {
                ExecuteEvents.Execute(t.gameObject, cursor, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(t.gameObject, cursor, ExecuteEvents.pointerMoveHandler);
            }
            CheckActor();
            for (var t = hit; t != null && t != viewer; t = t.parent)
                ExecuteEvents.Execute(t.gameObject, cursor, ExecuteEvents.pointerExitHandler);

            // A second stationary entry over a living rival's equipment also must not change focus.
            var other = rows.First(row => !row.Find("selected").gameObject.activeSelf && row.Find("gear").gameObject.activeInHierarchy);
            var gear = other.Find("gear");
            var over = DraftPointerAt(gear);
            void CheckEquipmentHit()
            {
                var target = over.pointerCurrentRaycast.gameObject;
                require(target != null && ExecuteEvents.GetEventHandler<IPointerEnterHandler>(target) == gear.gameObject &&
                    ExecuteEvents.GetEventHandler<IPointerMoveHandler>(target) == gear.gameObject &&
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) == gear.gameObject,
                    $"Unreachable equipment on {other.name} at {over.position}, hit {target?.name}, " +
                    $"depth {gear.GetComponent<Image>().depth}, culled {gear.GetComponent<Image>().canvasRenderer.cull}.");
            }
            CheckEquipmentHit();
            foreach (var target in new[] { gear, other })
                ExecuteEvents.Execute(target.gameObject, over, ExecuteEvents.pointerEnterHandler);
            CheckActor();
            over.delta = Vector2.right;
            over.position += over.delta;
            EventSystem.current.RaycastAll(over, hits);
            over.pointerCurrentRaycast = hits.FirstOrDefault();
            CheckEquipmentHit();
            foreach (var target in new[] { gear, other })
                ExecuteEvents.Execute(target.gameObject, over, ExecuteEvents.pointerMoveHandler);
            require(Focused(other) && other.Find("Gear Detail").gameObject.activeSelf,
                "Moving inside the same row must resume the preview and equipment tooltip.");
            foreach (var target in new[] { gear, other })
                ExecuteEvents.Execute(target.gameObject, over, ExecuteEvents.pointerExitHandler);
            CheckActor();
        }

        private IEnumerable CheckFpsReplayLogs(Transform viewer, string tab, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            Transform Find(string path) => viewer.Find("FPS Round History/Rounds/" + path);
            string Read(string path) => Find(path).GetComponent<Text>().text;
            void Press(string path)
            {
                var button = Find(path)?.GetComponent<Button>();
                require(button != null && button.isActiveAndEnabled && button.IsInteractable(), "Unavailable: " + path);
                ClickStandalone(button);
            }
            IEnumerable Watch(string target, string back, string label, string source, bool landing = false)
            {
                string original = Read(source);
                string actor = landing ? Read("Utility Feed/Event 1/Watch/Text") :
                    label == "C4" ? Read("C4 Feed/Event 1/Player") : null;
                var cursor = actor == null ? null : DraftPointerAt(Find(target));
                Press(target);
                yield return null;
                double end = Time.realtimeSinceStartupAsDouble + 14;
                var button = viewer.Find(back)?.GetComponent<Button>();
                require(button != null && button.isActiveAndEnabled, "Missing replay return: " + back);
                while (!button.IsInteractable() && Time.realtimeSinceStartupAsDouble < end) yield return null;
                require(button.IsInteractable() && viewer.Find("FPS Round History") == null, "Failed replay seek: " + label);
                if (landing)
                {
                    require(viewer.Find("Battlefield/Utility landing")?.gameObject.activeInHierarchy == true,
                        "Stop on the frame with the grenade landing.");
                    var effects = viewer.Find("Battlefield").GetComponentsInChildren<RawImage>()
                        .Where(image => image.name.EndsWith(" landing", StringComparison.Ordinal)).ToArray();
                    require(effects.Length == 1 && LegacyMirageValidation.VisibleParticlePixels(effects[0]) > 12,
                        "The selected utility should be visible while paused, without other landings.");
                }
                if (actor != null)
                {
                    // Seek can re-enable a previously dead player's gear in the same Update as
                    // the return button. Give those Graphics a canvas depth before raycasting.
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    CheckFpsEventFocus(viewer, cursor, actor, require);
                }
                foreach (var step in capture(label + "View")) yield return step;
                ClickStandalone(button);
                yield return null;
                require(Find(source) != null && Read(source) == original, "Wrong page or player on return to " + label);
                foreach (var step in capture(label + "Back")) yield return step;
            }
            if (tab == "Spending")
            {
                const string basket = "FPS Round History/FPS Purchase Receipt/Panel";
                foreach (var step in capture("Spending")) yield return step;
                Press("Spending/Round 1/Receipt");
                yield return null;
                var receipt = viewer.Find(basket);
                require(receipt != null && receipt.Find("Lines/Repeat 0") == null,
                    "Purchases in the recorded round are read-only.");
                foreach (var step in capture("Orders")) yield return step;
                ClickStandalone(receipt.Find("BtnConfirm").GetComponent<Button>());
                yield return null;
                Press("Spending/Next");
                yield return null;
                Press("Spending/Choose player");
                yield return null;
                Press("Spending roster/TeamSwitch/Bth_Team2");
                yield return null;
                Press("Spending roster/Team 2/Player 1");
                yield return null;
                string opponent = Read("Spending/Round");
                string cost = Read("Spending/Round 16/Spend");
                require(Read("Spending/Round 16/After buy") != "—", "Missing second-half receipt.");
                foreach (var step in capture("OpponentCost")) yield return step;
                Press("Spending/Round 16/Receipt");
                yield return null;
                receipt = viewer.Find(basket);
                ClickStandalone(receipt.Find("Player/Player2").GetComponent<Button>());
                yield return null;
                ClickStandalone(receipt.Find("Watch opening").GetComponent<Button>());
                yield return null;
                var back = viewer.Find("Back to spending").GetComponent<Button>();
                double deadline = Time.realtimeSinceStartupAsDouble + 14;
                while (!back.IsInteractable() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                require(back.IsInteractable() && viewer.Find("Player 2-2/selected").gameObject.activeInHierarchy,
                    "Follow the second player from the selected receipt.");
                foreach (var step in capture("OpponentStart")) yield return step;
                ClickStandalone(back);
                yield return null;
                require(Read("Spending/Round") == opponent && Read("Spending/Round 16/Spend") == cost,
                    "Return to the original buyer and spending page, not the followed teammate.");
                foreach (var step in capture("OpponentBack")) yield return step;
                Press("Return");
                yield return null;
                yield break;
            }
            if (tab == "Fights")
            {
                Press("Kill Feed/Next");
                yield return null;
                foreach (var step in Watch("Kill Feed/Kill 1/Watch", "Back to fights", "Fight", "Kill Feed/Kill 1/Time"))
                    yield return step;
                yield break;
            }
            Press("Utility Feed/Next");
            yield return null;
            string first = Read("Utility Feed/Event 1/Time");
            string personal = Read("Utility Feed/Round");
            foreach (var step in Watch("Utility Feed/Event 1/Locate", "Back to utility log", "Landing",
                "Utility Feed/Event 1/Time", true)) yield return step;
            Press("Utility Feed/Loadouts");
            yield return null;
            Press("Utility Loadouts/Switch team");
            yield return null;
            if (Find("Utility Loadouts/Round 11") == null)
            {
                Press("Utility Loadouts/Next");
                yield return null;
            }
            foreach (var step in Watch("Utility Loadouts/Round 11/Watch", "Back to loadouts", "Carried",
                "Utility Loadouts/Round")) yield return step;
            require(Find("Utility Loadouts/Round 11") != null, "Restore the selected team's second loadout page.");
            Press("Utility Loadouts/Log");
            yield return null;
            require(Read("Utility Feed/Round") == personal && Read("Utility Feed/Event 1/Time") == first,
                "Browsing the other team's loadout must preserve the original thrower's log and page.");
            Press("Utility Feed/Filter");
            yield return null;
            require(Read("Utility Feed/Round") != personal, "Switch to all throws.");
            foreach (var step in Watch("Utility Feed/Event 1/Watch", "Back to utility log", "Throw",
                "Utility Feed/Event 1/Time")) yield return step;
            require(Read("Utility Feed/Round") != personal, "Do not filter by a player just watched.");
            Press("Utility Feed/Rounds");
            yield return null;
            var page = Find("Page");
            var firstMvp = page.GetComponentsInChildren<Button>().First(b => b.name == "MVP");
            string nickname = firstMvp.GetComponent<Text>().text;
            var selectedRound = firstMvp.transform.parent;
            require(page.Find("Club 1").GetComponent<LegacyClubBadgeView>() != null &&
                page.Find("Club 2").GetComponent<LegacyClubBadgeView>() != null &&
                page.Find("Statistics header").GetComponent<Image>().sprite != null &&
                selectedRound.GetComponent<Image>().sprite != null &&
                selectedRound.Find("Win reason").GetComponent<Image>().sprite.name.StartsWith("win_"),
                "Keep the report headers, replay badges and the round outcome.");
            foreach (var step in capture("RoundList")) yield return step;
            ClickStandalone(firstMvp);
            foreach (var step in capture("RoundMvp")) yield return step;
            require(Read("Kill Feed/Round").StartsWith(nickname + " · ") && !page.gameObject.activeSelf,
                "Follow this round's MVP instead of seeking to the start of the row.");
            Press("Kill Feed/Rounds");
            yield return null;
            require(page.gameObject.activeInHierarchy && Read("Page/Player fights/Text").Contains(nickname),
                "Return to the same page with this MVP pinned.");
            foreach (var key in new[] { "Weapons", "C4" })
            {
                Press("Page/" + key);
                yield return null;
                string feed = key == "Weapons" ? "Gun Feed" : "C4 Feed";
                string row = feed + "/Event 1/";
                foreach (var step in Watch(row + (key == "Weapons" ? "To" : "Watch"),
                    key == "Weapons" ? "Back to weapons" : "Back to C4", key, row + "Time")) yield return step;
                Press(feed + "/Rounds");
                yield return null;
            }
        }

        private void CheckFpsGrowthTable(Transform report, LegacyOpeningFpsMatchResult game, bool live,
            Action<bool, string> require)
        {
            var panel = report.Find("FPS Growth Panel");
            var table = report.Find("Common/Statistics");
            var title = panel.Find("Map/dk");
            require(report.Find("Team").gameObject.activeInHierarchy && !table.gameObject.activeInHierarchy &&
                report.Find("Common/MVP").gameObject.activeInHierarchy == !live &&
                title.GetComponent<Image>().sprite == table.Find("dk").GetComponent<Image>().sprite &&
                title.Find("MVP").GetComponent<Text>().text.Contains(LegacyOpeningFpsResearch.MapName(game.MapId)) &&
                (panel.Find("Next Map") != null) == live, "Keep the GameEndResult banner and the correct map's report frame.");
            foreach (var text in panel.GetComponentsInChildren<Text>().Where(t => !string.IsNullOrEmpty(t.text)))
                require(text.cachedTextGenerator.characterCountVisible >= text.text.Replace("\n", "").Length,
                    $"Show the complete growth caption {text.name} '{text.text}'.");
            if (game.Development.Count == 0)
                require(panel.Find("Missing Growth") != null, "A score without growth cannot supply historical gauges.");
            var corners = new Vector3[4];
            void GaugeFits(Transform row, string key)
            {
                var cells = row.Find(key + "/UIbarBG");
                var last = (RectTransform)cells.Cast<Transform>().Last(c => c.gameObject.activeInHierarchy);
                last.GetWorldCorners(corners);
                float end = corners[2].x;
                ((RectTransform)row).GetWorldCorners(corners);
                require(end > corners[0].x && end < corners[2].x, $"Keep {key} inside {row.name}.");
            }
            foreach (var entry in game.Development)
            {
                var played = game.Statistics.Players.Single(p => p.Side == 0 && p.MemberId == entry.MemberId);
                var row = panel.Find("Played " + entry.MemberId);
                string values = panel.Find("Growth " + entry.MemberId).GetComponent<Text>().text;
                require(row.Find("Head/head").GetComponent<Image>().sprite != null &&
                    row.GetComponent<Image>().sprite == table.Find("team1/player1").GetComponent<Image>().sprite &&
                    panel.Find("Player " + entry.MemberId).GetComponent<Text>().text == played.Nickname &&
                    values.Contains($"{entry.EnduranceBefore} → {entry.EnduranceAfter}") &&
                    values.Contains(FormattableString.Invariant($"{entry.ExperienceBefore:0.00} → {entry.ExperienceAfter:0.00}")),
                    "A substitution cannot rewrite a played slot, portrait or scorecard.");
                foreach (var (key, limit) in new[] { ("Stamina", entry.EnduranceLimit), ("XP", entry.ExperienceLimit) })
                {
                    var gauge = row.Find(key);
                    require(gauge.gameObject.activeInHierarchy == (limit > 0) && (limit == 0 ||
                        gauge.Find("UIbarBG").childCount == Math.Min(limit, 30)), "Draw only recorded growth capacities.");
                    if (limit > 0) GaugeFits(row, key);
                }
            }
            if (!live) return;
            for (int i = 0; i < LegacyStarterRoster.FpsSlots.Length; i++)
            {
                var member = league.PlayerTeam.Members[i];
                var row = panel.Find("Change FPS Slot " + i);
                if (member.Draft.Growth.Endurance > 0) GaugeFits(row, "Stamina");
                require(row.Find("Head/head").GetComponent<Image>().sprite != null &&
                    row.Find("Label").GetComponent<Text>().text == member.Draft.PlayerIdentity.Nickname &&
                    row.Find("Current").GetComponent<Text>().text == $"{member.Draft.Endurance}/{member.Draft.Growth.Endurance}" &&
                    row.Find("Off Role").gameObject.activeInHierarchy != LegacyOpeningLeague.MatchesFpsRole(member, i),
                    "The next-map column must show the current starter, stamina and role penalty.");
            }
        }

        private IEnumerable CheckFpsIntermission(LegacyOpeningFpsMatchResult game, Action<string> press,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            // Reopen the completed second map as a live intermission only inside this isolated product.
            int[] Order() => league.GetFpsLineups(game.Fixture).Player.Select(member => member.Id).ToArray();
            var before = Order();
            var card = game.DisplayStatistics();
            string oldName = card.Players.First(p => p.Side == 0 && p.Slot == 0).Nickname;
            int originalId = card.Players.First(p => p.Side == 0 && p.Slot == 0).MemberId;
            var report = home.CheckFpsIntermission(game);
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsIntermission" + page))) yield return step;
            }
            foreach (var step in Capture("Report")) yield return step;
            press("FPS Map Development");
            foreach (var step in Capture("Growth")) yield return step;
            CheckFpsGrowthTable(report, game, true, require);
            var panel = report.Find("FPS Growth Panel");
            string Value(string path) => panel.Find(path).GetComponent<Text>().text;
            string bonus = Value("Series Win Bonus");
            string history = Value("Growth " + originalId);
            require(Value("Player " + originalId) == oldName && !report.Find("Btn_Finish").gameObject.activeSelf,
                "Keep the played map separate from the new lineup.");
            press("Change FPS Slot 0");
            foreach (var step in Capture("Select")) yield return step;
            string first = Value("Slot Abilities");
            press("Switch FPS Slot");
            foreach (var step in Capture("Other")) yield return step;
            CheckFpsGrowthTable(report, game, true, require);
            require(Order().SequenceEqual(before) && first != Value("Slot Abilities") &&
                Value("Series Win Bonus") == bonus && Value("Growth " + originalId) == history,
                "Previewing the other position must not change history, bonuses, or starters.");
            press("Apply FPS Lineup");
            foreach (var step in Capture("Changed")) yield return step;
            CheckFpsGrowthTable(report, game, true, require);
            require(Order()[0] == before[1] && Order()[1] == before[0] && Value("Series Win Bonus") == bonus &&
                Value("Growth " + originalId) == history && Value("Player " + originalId) == oldName,
                "A starter swap must not change the archived growth or count win bonuses twice.");
            press("Close FPS Growth");
            yield return null;
            ClickStandalone(report.Find("Common/Statistics/team1/player1/name").GetComponent<Button>());
            foreach (var step in Capture("Played")) yield return step;
            var profile = report.Find("FPS Report Profile");
            require(profile.Find("Map Player/Nickname").GetComponent<Text>().text == oldName,
                "The match report followed the new starter into a past map.");
            ClickStandalone(profile.Find("Current Player/Btn_Close").GetComponent<Button>());
            yield return null;
            press("FPS Map Development");
            yield return null;
            press("Change FPS Slot 0");
            yield return null;
            press("Apply FPS Lineup");
            yield return null;
            require(Order().SequenceEqual(before) && Value("Series Win Bonus") == bonus, "Restore the opening lineup.");
            press("Close FPS Growth");
            yield return null;
            press("Prepare Next FPS Map");
            foreach (var step in Capture("Prepare")) yield return step;
            require(!report || !report.gameObject.activeInHierarchy, "Return from the intermission to preparation.");
        }

        private void EditFpsDeciderRoster(LegacyOpeningLeague.PlayerFixture fixture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var terms = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
            for (int i = league.AllPlayerMembers.Count(); i < LegacyOpeningRecruitment.RosterLimit; i++)
                require(league.Recruitment.Market(day).Any(c => league.Recruitment.TrySign(c, day, terms)),
                    "Fill the FPS bench from the free market.");

            // The first two maps keep their recorded identities. The decider must pick
            // up the edited names in the starting five and at the end of the bench.
            var members = league.AllPlayerMembers.ToArray();
            var edits = members.Select(m => new LegacyOpeningLeague.PlayerEdit(m.Draft.PlayerIdentity)).ToArray();
            var lineup = league.ProjectFpsBonuses(fixture).ToArray();
            void Rename(int memberId, string value)
            {
                int slot = Array.FindIndex(members, m => m.Id == memberId);
                var old = edits[slot];
                edits[slot] = new LegacyOpeningLeague.PlayerEdit(value, old.FirstName, old.LastName, old.Nation, old.CustomFigure);
            }
            Rename(lineup[1].Member.Id, LegacyTitleGameSettings.Localize("深蓝海岸战术分析师九号", "ThunderWolves_2027"));
            Rename(lineup.Last().Member.Id, LegacyTitleGameSettings.Localize("北方临海竞技俱乐部中路替补", "NorthernCoastReserve_2017"));
            require(league.ApplyCurrentPlayerEdits(members, edits, out _) == LegacyOpeningLeague.PlayerEditRejection.None,
                "Update two names between maps through the squad editor.");
        }

        private IEnumerable CheckFpsOverviewCup(LegacyOpeningLeague.PlayerFixture fixture, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var header = home.transform.Find("FPS Match Preparation/content/FPS Overview/overview");
            var link = header.Find("cup").GetComponent<Button>();
            string Caption(string path) => header.Find(path).GetComponent<Text>().text;
            var labels = league.GetCupMatchLabels(fixture);
            var day = home.CurrentDate;
            var balance = league.Balance;
            int sponsor = league.CupSponsors.Selected(fixture);
            int? next = league.NextFpsSeriesMap(fixture);
            require(fixture.CompetitionId == 1004 && Caption("matchHolder") == "BO3" &&
                Caption("competitionPhase") == labels.Round && Caption("cup/Name") == labels.Name &&
                link.transform.Find("Icon").GetComponent<Image>().sprite.name == "regional_10_bg_10" &&
                Caption("cupScore1") == "1" && Caption("cupScore2") == "1" &&
                !header.Find("score").gameObject.activeSelf && !header.Find("competitionName").gameObject.activeSelf,
                "Use the original cup badge and the split 1–1 score for the Cruise Challenge decider.");
            ClickStandalone(link);
            yield return null;
            var cup = button("Close Club Cup").transform.parent;
            require(cup.GetComponentsInChildren<Text>(true).Single(t => t.name == "Cup Dates").text
                .Contains((fixture.SeasonId / 1000000).ToString()), "Open the fixture's own cup edition.");
            press("Cup Schedule Tab");
            yield return null;
            foreach (var step in capture("OverviewDraw")) yield return step;
            require(cup.GetComponentsInChildren<Text>().Single(t => t.name == "Cup Schedule Name").text == labels.Name,
                "Open the selected draw directly from the pregame overview.");
            press("Cup Schedule Prizes");
            yield return null;
            foreach (var step in capture("OverviewPrizes")) yield return step;
            var champion = cup.GetComponentsInChildren<Transform>().Single(row => row.name == "Cup Prize Band 1");
            require(champion.Find("FirstBonus").GetComponent<Text>().text == LegacyTitleGameSettings.FormatMoney(30000),
                "Cup 1004 pays 50 percent of its 60,000 pool for first place.");
            press("Close Club Cup");
            yield return null;
            require(link.isActiveAndEnabled && button("Close Club Cup") == null && home.CurrentDate == day &&
                league.Balance == balance && league.NextFpsSeriesMap(fixture) == next &&
                league.CupSponsors.Selected(fixture) == sponsor && !league.CupSponsors.CanSelect(fixture) &&
                league.GetFpsSeriesScore(fixture) == (1, 1), "Restore the overview without settling or unlocking the series.");
        }

        private IEnumerable CheckFpsBonusTab(LegacyOpeningLeague.PlayerFixture fixture, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var before = league.ProjectFpsBonuses(fixture).ToArray();
            var reserve = before.Last();
            var outgoing = before[0];
            long funds = league.Balance;
            string Row(int id) => "Bonus Player " + id;
            string Value(int id, string label) => button(Row(id)).transform.Find(label).GetComponent<Text>().text;
            string Money(long amount) => LegacyTitleGameSettings.FormatMoney(amount, true);
            bool Starts(int id) => league.GetFpsLineups(fixture).Player[0].Id == id;
            require(reserve.FirstMap == 0 && reserve.Bonus > 0 && outgoing.FirstMap == 1, "Expected an unused paid reserve.");
            const LegacyOpeningSettings.EmailType resultMail = LegacyOpeningSettings.EmailType.MatchResult;
            bool originalMail = league.Settings.IsEmailEnabled(resultMail);
            league.Settings.SetEmailEnabled(resultMail, false);
            foreach (string tab in new[] { "Cup", "Overview", "Tactic", "Bonus" })
            {
                press("FPS " + tab + " Tab");
                yield return null;
                foreach (var step in capture("Lineup" + tab)) yield return step;
                if (tab == "Cup")
                {
                    var record = button("Cup Map 2").transform;
                    foreach (var step in InspectPregameClubs(record, fixture, press, button, capture, require, cupRecord: true))
                        yield return step;
                }
                else if (tab == "Overview")
                    foreach (var step in CheckFpsOverviewCup(fixture, press, button, capture, require)) yield return step;
                var active = (RectTransform)button("FPS " + tab + " Tab").transform;
                var marker = (RectTransform)active.parent.Find("Btn_Select");
                require(Vector2.Distance(active.anchoredPosition, marker.anchoredPosition) < 1f, "Wrong FPS tab highlight.");
            }
            press(Row(reserve.Member.Id));
            yield return null;
            require(button("Start Reserve").transform.parent.Find("Estimated Net").GetComponent<Text>().text ==
                LegacyOpeningFpsPresentation.BlockedResultMessage &&
                Value(outgoing.Member.Id, "Action") == LegacyTitleGameSettings.Localize("换下此人", "Replace"),
                "Blocked result mail must hide any net and bonus changes.");
            foreach (var frame in capture("Blocked")) yield return frame;
            press("Cancel Reserve");
            yield return null;
            league.Settings.SetEmailEnabled(resultMail, true);
            press("FPS Overview Tab");
            yield return null;
            press("FPS Bonus Tab");
            yield return null;
            foreach (var frame in capture("Budget")) yield return frame;
            foreach (var entry in before)
            {
                var card = button(Row(entry.Member.Id));
                var face = card.transform.Find("Head");
                require(face.GetComponent<LegacyRosterFaceView>().isActiveAndEnabled &&
                    face.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                    card.transform.Find("Player").GetComponent<Text>().text == entry.Member.Draft.PlayerIdentity.Nickname,
                    "Each bonus row needs its own non-blocking lineup portrait and name.");
            }
            press(Row(reserve.Member.Id));
            yield return null;
            require(!button("Start Reserve").interactable && before.Take(5).All(p =>
                Value(p.Member.Id, "Action") == Money(reserve.Bonus)), "Keep all previous participants in the estimate.");
            for (int i = 0; i < 5; i++)
                require(Value(before[i].Member.Id, "Role").Contains("−10%") != LegacyOpeningLeague.MatchesFpsRole(reserve.Member, i),
                    "Show a position penalty only where the selected reserve has one.");
            foreach (var frame in capture("Compare")) yield return frame;
            press(Row(outgoing.Member.Id));
            foreach (var frame in capture("Replace")) yield return frame;
            string Summary() => button("Start Reserve").transform.parent.Find("Change Summary").GetComponent<Text>().text;
            long projected = before.Where(p => p.Starts || p.FirstMap > 0).Sum(p => p.Bonus) + reserve.Bonus;
            require(Starts(outgoing.Member.Id) && Summary().Contains(Money(league.MatchRevenue(fixture, true) - projected)),
                "Preview the new net before committing.");
            press("Cancel Reserve");
            yield return null;
            require(Starts(outgoing.Member.Id) && button("Start Reserve") == null, "Cancel must discard the choice.");
            press(Row(reserve.Member.Id));
            yield return null;
            press(Row(outgoing.Member.Id));
            yield return null;
            press("Start Reserve");
            yield return null;
            require(Starts(reserve.Member.Id), "Confirm the reserved starting slot.");
            press(Row(outgoing.Member.Id));
            yield return null;
            require(Value(reserve.Member.Id, "Action") == Money(-reserve.Bonus) &&
                Value(before[1].Member.Id, "Action") == LegacyTitleGameSettings.Localize("不变", "No change"),
                "Only replacing the unused reserve may reduce the bonus.");
            press(Row(reserve.Member.Id));
            foreach (var frame in capture("Restore")) yield return frame;
            press("Start Reserve");
            yield return null;
            league.Settings.SetEmailEnabled(resultMail, originalMail);
            require(Starts(outgoing.Member.Id) && funds == league.Balance, "Restoring the lineup must not charge the estimate.");
            press("FPS Cup Tab");
            yield return null;
        }

        private static void CheckSpectatorNames(Transform panel, Action<bool, string> require)
        {
            for (int team = 1; team <= 2; team++)
                for (int i = 1; i <= 5; i++)
                {
                    var row = panel.Find($"Player {team}-{i}");
                    var name = row.Find("txt_name").GetComponent<Text>();
                    var drawn = name.cachedTextGenerator;
                    require(name.isActiveAndEnabled && !string.IsNullOrEmpty(name.text) &&
                        drawn.characterCountVisible >= name.text.Length && drawn.lineCount == 1 &&
                        name.rectTransform.offsetMax.x < ((RectTransform)row.Find("img_weapon")).offsetMin.x,
                        $"Keep player {team}-{i} on one line, clear of the weapon and armor.");
                }
        }

        private IEnumerable CheckFpsCupSettlement(LegacyOpeningLeague.PlayerFixture match, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            const LegacyOpeningSettings.EmailType resultMail = LegacyOpeningSettings.EmailType.MatchResult;
            league.Settings.SetEmailEnabled(resultMail, true);
            league.Settings.SetEmailAutoConfirmed(resultMail, false);
            var lineup = league.ProjectFpsBonuses(match).ToArray();
            var reserve = lineup.Last();
            var outgoing = lineup.First();
            int uses = league.CupSponsors.Active(0).Remaining;
            long bonus = lineup.Where(row => row.FirstMap > 0).Sum(row => row.Bonus) + reserve.Bonus;
            var before = league.AllPlayerMembers.ToDictionary(m => m.Id, m => league.TeamRelations.GetBaseMorale(m.Id));
            var fitness = league.AllPlayerMembers.ToDictionary(m => m.Id, m => league.Injuries.GetHealth(m.Id));
            press("FPS Bonus Tab");
            yield return null;
            press("Bonus Player " + reserve.Member.Id);
            yield return null;
            press("Bonus Player " + outgoing.Member.Id);
            yield return null;
            press("Start Reserve");
            yield return null;
            press("FPS Cup Tab");
            yield return null;
            press("Btn_StartMatch");
            yield return null;
            foreach (var step in InspectManagerMatchLoading(match, true, capture, require)) yield return step;
            var knife = transform.Find("FPS Knife Round");
            var play = knife.Find("ChooseSidePanel/Start").GetComponent<Button>();
            float deadline = Time.realtimeSinceStartup + 35;
            while (!(play.isActiveAndEnabled && play.IsInteractable()) && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return new WaitForSecondsRealtime(.6f);
            ClickStandalone(play);
            deadline = Time.realtimeSinceStartup + 12;
            while (transform.Find("FPS Spectator") == null && Time.realtimeSinceStartup < deadline) yield return null;
            var viewer = transform.Find("FPS Spectator");
            require(viewer != null, "Enter the actual third map.");
            yield return new WaitForSecondsRealtime(.8f);
            foreach (var step in capture("Decider")) yield return step;
            CheckSpectatorNames(viewer, require);
            ClickStandalone(viewer.Find("Btn_Finish").GetComponent<Button>());
            deadline = Time.realtimeSinceStartup + 80;
            while (transform.Find("FPS Match Result") == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            var result = league.GetFpsMatchResult(match);
            var games = league.GetFpsGames(match);
            require(result != null && games.Count == 3 && games[2] == result && result.Replay != null &&
                result.Statistics.Players.Any(p => p.Side == 0 && p.MemberId == reserve.Member.Id) &&
                !result.Statistics.Players.Any(p => p.Side == 0 && p.MemberId == outgoing.Member.Id) &&
                league.NextFpsSeriesMap(match) == null, "The live map must use the confirmed replacement.");
            var starters = result.Statistics.Players.Where(p => p.Side == 0).Select(p => p.MemberId).ToHashSet();
            void CheckCondition(LegacyOpeningLeague state)
            {
                foreach (var member in state.AllPlayerMembers)
                {
                    var original = fitness[member.Id];
                    var health = state.Injuries.GetHealth(member.Id);
                    int age = day.Year - member.Draft.PlayerIdentity.BirthDate.Year;
                    float factor = Mathf.Clamp01(1 - .2f * (age - 23));
                    // CfgMatchConsume[0] for a cup or friendly, once even in a BO3.
                    float Cost(float endurance) => starters.Contains(member.Id) ? 1.5f - endurance * factor / 100f : 0f;
                    require(Mathf.Approximately(health.Mental, Mathf.Max(0, original.Mental - Cost(member.Draft.MentalEndurance))) &&
                        Mathf.Approximately(health.Physical, Mathf.Max(0, original.Physical - Cost(member.Draft.BodyEndurance))),
                        "Spend both fitness costs exactly once for the five decider starters, including the replacement.");
                }
            }
            CheckCondition(league);
            bool won = result.WinnerTeamId == match.Team1Id;
            if (result.SeriesMorale)
            {
                require(games.Take(2).All(g => g.MatchMorale.Length == 0) &&
                    result.MatchMorale.Select(row => row.memberId).OrderBy(id => id)
                        .SequenceEqual(league.FpsFirstAppearances(match).Keys.OrderBy(id => id)) &&
                    result.MatchMorale.Length == 6, "Settle all six known players once on the final map.");
                foreach (var change in result.MatchMorale)
                    require(Mathf.Approximately(before[change.memberId] + change.amount,
                        league.TeamRelations.GetBaseMorale(change.memberId)), "Series morale was applied twice.");
            }
            else
                require(result.MatchMorale.Length == 0 &&
                    league.TeamRelations.GetBaseMorale(outgoing.Member.Id) == before[outgoing.Member.Id],
                    "Do not pay old per-map morale a second time to an outgoing starter.");
            int remaining = uses - (league.CupSponsors.RecordedRank(match.CompetitionId, day).HasValue ? 1 : 0);
            require(league.CupSponsors.Active(0).Remaining == remaining, "Only a cup result can consume a sponsor use.");
            LegacyOpeningMatchMail.Notice Receipt(LegacyOpeningLeague state) => state.MatchMail.Visible(day)
                .Single(m => m.type == resultMail && m.fixtureTicks == match.Date.Ticks &&
                    m.seasonId == match.SeasonId && m.matchId == match.MatchId);
            var pending = Receipt(league);
            var bill = pending.finance;
            int credit = league.MatchMail.EarnedCredit;
            long balance = league.Balance;
            require(pending.Pending && bill.credit == 3 && bill.bonus == (won ? bonus : 0) &&
                bill.revenue == league.MatchRevenue(match, won) && (!won || bill.fpsBonuses.Length == 6) &&
                Receipt(recoverySave.Load().Restore().League).Pending, "Preserve the unclaimed three-map settlement.");
            foreach (var step in capture("FinalMap")) yield return step;
            var table = transform.Find("FPS Match Result/Common/Statistics");
            foreach (var player in result.Statistics.Players)
            {
                var label = table.Find($"team{player.Side + 1}/player{player.Slot + 1}/name").GetComponent<TMPro.TMP_Text>();
                require(label.text == player.Nickname && !label.isTextTruncated && label.textInfo.lineCount == 1 &&
                    label.renderedWidth <= label.rectTransform.rect.width + 1,
                    $"Keep the map nickname clear of K/D/A at {player.Side}-{player.Slot}.");
            }
            ClickStandalone(transform.Find("FPS Match Result/Btn_Finish").GetComponent<Button>());
            yield return null;
            if (button("Close Mailbox") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                item.name == "Match Result Mail Row" && item.Row != null && item.Row.gameObject.activeInHierarchy);
            ScrollTo(group.Row);
            yield return null;
            ClickStandalone(group.Row.GetComponent<Button>());
            yield return null;
            var receipt = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_GameEndResult");
            var scroll = receipt.GetComponentInParent<ScrollRect>();
            foreach (var step in capture("Receipt")) yield return step;
            CheckMatchReceiptActions(receipt, require);
            foreach (var step in InspectReceiptTeams(receipt, match, press, button, capture, require)) yield return step;
            require(pending.Pending, "Viewing both teams must not claim the three-map receipt.");
            require(receipt.Find("Credit/Content/Text").GetComponent<Text>().text == "× 3" &&
                receipt.Find("Account/Mask1/Root/Match Total/Cost").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.FormatMoney(bill.Net, true) &&
                receipt.Find("Morale").gameObject.activeSelf == result.SeriesMorale &&
                receipt.Find("Endurance/Mask0/Match Stamina " + outgoing.Member.Id) != null &&
                receipt.Find("Exp/Mask0/Match XP " + reserve.Member.Id) != null, "Show archived participants and net.");
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = .52f;
            yield return null;
            foreach (var step in capture("PlayerChanges")) yield return step;
            int startingId = outgoing.Member.Id;
            int reserveId = reserve.Member.Id;
            var knowledge = receipt.Find("SkillItem/Mask0");
            var individuals = knowledge.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("Match Knowledge ", StringComparison.Ordinal)).ToArray();
            require(individuals.Length == 6 && individuals.All(row =>
                    row.Find("None").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("无", "None") &&
                    row.Find("None").gameObject.activeInHierarchy && !row.Find("Hero").gameObject.activeSelf),
                "List all FPS participants without giving personal credit for team map XP.");
            var skillToggle = receipt.Find("SkillItem/title0/Button").GetComponent<Button>();
            ScrollTo((RectTransform)skillToggle.transform);
            yield return null;
            ClickStandalone(skillToggle);
            yield return null;
            require(!knowledge.gameObject.activeSelf, "Collapse the individual knowledge rows.");
            ClickStandalone(skillToggle);
            yield return null;
            require(knowledge.gameObject.activeInHierarchy, "Reopen the individual knowledge rows.");
            foreach (var step in InspectReceiptPlayers(receipt, press, button, capture, require,
                (receipt.Find($"Endurance/Mask0/Match Stamina {startingId}/name (1)"), startingId, "StartingPlayer"),
                (receipt.Find($"Exp/Mask0/Match XP {reserveId}/name"), reserveId, "ReservePlayer"),
                (knowledge.Find($"Match Knowledge {startingId}/name"), startingId, "KnowledgePlayer"))) yield return step;
            if (result.SeriesMorale)
                foreach (var step in InspectReceiptPlayers(receipt, press, button, name => capture("Mood" + name), require,
                    (receipt.Find($"Morale/MoraleMask/Match Morale {reserveId}/name (2)"), reserveId, "Player")))
                    yield return step;
            require(league.Balance == balance && pending.Pending, "Player profiles must not claim the result.");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            foreach (var step in capture("Account")) yield return step;
            var toggle = receipt.Find("Account/title1/Button").GetComponent<Button>();
            var costs = receipt.Find("Account/Mask1");
            ClickStandalone(toggle);
            yield return null;
            require(!costs.gameObject.activeInHierarchy, "Collapse the balance sheet.");
            foreach (var step in capture("Collapsed")) yield return step;
            ClickStandalone(toggle);
            yield return null;
            require(costs.gameObject.activeInHierarchy && league.Balance == balance && pending.Pending,
                "Expanding the bill must never pay it.");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            if (won)
            {
                var link = button("FPS Bonus " + reserve.Member.Id);
                require(link.transform.Find("Map").GetComponent<Text>().text == LegacyTitleGameSettings.Localize(
                    "查看第 3 图", "View map 3"), "The paid reserve first appears on the deciding map.");
                ScrollTo((RectTransform)link.transform);
                yield return null;
                ClickStandalone(link);
                yield return null;
                var history = transform.Find("FPS Match Result");
                require(!history.Find("FPS Report Map 3").GetComponent<Button>().IsInteractable(),
                    "Open the substitute's first actual map.");
                foreach (var step in capture("ReserveHistory")) yield return step;
                ClickStandalone(history.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                require(pending.Pending && league.Balance == balance && receipt.gameObject.activeInHierarchy,
                    "Read-only review must return to the same unpaid bill.");
            }
            press("Confirm Match Result Mail");
            yield return null;
            foreach (var step in capture("Settled")) yield return step;
            require(!pending.Pending && !button("Confirm Match Result Mail").IsInteractable() &&
                league.Balance == balance + bill.Net && league.MatchMail.EarnedCredit == credit + 3 &&
                !league.MatchMail.TryAcknowledgeOn(pending, day), "Settle the three-map final bill exactly once.");
            var restored = recoverySave.Load().Restore().League;
            CheckCondition(restored);
            var letter = Receipt(restored);
            var saved = restored.GetFpsMatchResult(restored.MatchMail.FindFixture(letter));
            require(!letter.Pending && !restored.MatchMail.TryAcknowledgeOn(letter, day) &&
                restored.Balance == balance + bill.Net && restored.MatchMail.EarnedCredit == credit + 3 &&
                restored.CupSponsors.Active(0).Remaining == remaining &&
                saved.SeriesMorale == result.SeriesMorale && saved.MatchMorale.Length == result.MatchMorale.Length &&
                result.MatchMorale.All(row => Mathf.Approximately(restored.TeamRelations.GetBaseMorale(row.memberId),
                    league.TeamRelations.GetBaseMorale(row.memberId))), "Reopen the receipt without any second payment.");
            foreach (var step in InspectFormerParticipants(restored, letter, press, button, capture, require))
                yield return step;
            Debug.Log($"FPS decider settled once: {result.PlayerRounds}-{result.OpponentRounds}, " +
                $"won {won}, bonus {bill.bonus}, net {bill.Net}, credit +3, uses {uses}->{remaining}, " +
                $"series morale {result.SeriesMorale} for {result.MatchMorale.Length} players.");
            foreach (var step in CheckFpsCupChampionship(press, button, capture, require))
                yield return step;
        }

        private IEnumerable CheckFpsCupChampionship(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            // The live decider can go either way. Use controlled scores on a separate Cruise Challenge draw.
            const int cupId = 1004, prize = 30000, points = 10;
            var state = CreateShopClub(1729);
            state.ManagerTutorial.SetEnabled(false);
            state.Settings.SetEmailEnabled(Email.MatchResult, false);
            state.Settings.SetEmailEnabled(Email.PlayerExtraPotential, false);
            state.Settings.SetEmailEnabled(Email.LeagueSponsorGet, false);
            state.Settings.SetEmailEnabled(Email.CupSponsorRemind, false);
            state.Settings.SetEmailEnabled(Email.CupSecretaryEnd, true);
            state.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            var cup = state.GetOpeningCup(cupId);
            var first = cup.FirstDay;
            var semiDay = first.AddDays(1);
            var finalDay = cup.LastDay;
            var delivery = finalDay.AddDays(1);
            require(cup.Register(state.OpeningDate), "Register for the 2017 Cruise Challenge.");
            LegacyOpeningLeague.PlayerFixture Due(DateTime day) => state.GetDuePlayerFixture(day, _ => false);
            var qualifier = Due(first);
            require(qualifier?.CompetitionId == cupId && qualifier.BestOf == 1, "Start with the BO1 qualifier.");
            var sponsors = state.CupSponsors;
            sponsors.ProcessCalendarDay(first);
            var offer = sponsors.Offers(0).First(item => sponsors.Terms(item, qualifier).Cash > 0);
            var terms = sponsors.Terms(offer, qualifier);
            require(sponsors.TrySignForCup(qualifier, 0, offer.Id, first), "Sign an eligible regional sponsor.");
            int uses = sponsors.Active(0).Remaining;
            // Check the lock before the first score. A recorded map also blocks selection on its own.
            sponsors.Lock(qualifier);
            require(!sponsors.TrySelect(qualifier, -1) && state.TryRecordFpsMatch(qualifier, 1729, 16, 9),
                "The qualifier must keep the signed contract.");
            var friendly = Due(semiDay);
            require(friendly?.IsFriendly == true && state.TryRecordFpsMatch(friendly, 1729, 16, 9) &&
                sponsors.Active(0).Remaining == uses, "Play the same-day friendly without consuming a cup contract.");
            var semi = Due(semiDay);
            var rested = state.PlayerTeam.Members.Take(5).ToDictionary(m => m.Id, m => state.Injuries.GetHealth(m.Id));
            bool SameFitness() => rested.All(pair =>
            {
                var current = state.Injuries.GetHealth(pair.Key);
                return current.Mental == pair.Value.Mental && current.Physical == pair.Value.Physical;
            });
            int[] maps = { 1, 2, 3 };
            require(semi?.CompetitionId == cupId && state.TrySetFpsSeriesMaps(semi, maps) &&
                state.TryRecordFpsMatch(semi, 1729, 16, 9, 1) && state.TryRecordFpsMatch(semi, 1730, 9, 16, 2) &&
                Due(finalDay) == null && SameFitness(), "A split semifinal cannot seed the final or charge fitness yet.");
            static LegacyOpeningLeague Restore(string json) =>
                JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(json).Restore().League;
            state = Restore(JsonUtility.ToJson(state.CaptureCheckpoint(semiDay)));
            semi = Due(semiDay);
            require(SameFitness() && semi?.CompetitionId == cupId && state.GetFpsSeriesScore(semi) == (1, 1) &&
                state.CupSponsors.Selected(semi) == 0 && !state.CupSponsors.TrySelect(semi, -1) &&
                state.TryRecordFpsMatch(semi, 1731, 16, 9, 3), "Resume the locked semifinal and reach the final.");
            var final = Due(finalDay);
            require(final?.CompetitionId == cupId && state.CupSponsors.Selected(final) == 0 &&
                state.TrySetFpsSeriesMaps(final, maps) && state.TryRecordFpsMatch(final, 1732, 16, 9, 1) &&
                state.TryRecordFpsMatch(final, 1733, 16, 9, 2), "Win the best-of-three final under the same contract.");
            state.AdvanceOpeningCupThrough(finalDay);
            require(state.GetOpeningCup(cupId).FinalRank() == 1 && state.CupSponsors.Active(0).Remaining == uses &&
                state.CupRewards.ForEdition(cupId, delivery) == null, "Wait for the day after the final to settle.");
            long balance = state.Balance;
            int score = state.CupPoints;
            const string claim = "Confirm Cup Reward";
            foreach (bool paid in new[] { false, true })
            {
                state.AdvanceOpeningCupThrough(delivery);
                var award = state.CupRewards.ForEdition(cupId, delivery);
                var receipt = state.CupSponsors.Receipt(cupId, 1, delivery);
                require(award?.Rank == 1 && award.IsClaimed == paid && award.Points == points &&
                    award.SponsorCash == terms.Cash && award.Cash == prize + terms.Cash &&
                    receipt.Sponsor?.Id == offer.Id && receipt.Target == terms.Rank && receipt.Bonus == terms.Cash &&
                    state.CupSponsors.Active(0).Remaining == uses - 1, "Settle one sponsor use for the winning edition.");
                var view = Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), transform, false);
                home.gameObject.SetActive(false);
                try
                {
                    view.Show(state, delivery);
                    yield return null;
                    if (button("Close Mailbox") == null)
                    {
                        var nav = view.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                        ClickStandalone(nav.GetComponentInChildren<Button>());
                        yield return null;
                    }
                    // The date header owns the visible button even if the original mail group is hidden.
                    var row = view.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                        .Single(group => group.name == "Cup Reward Mail" && group.Row != null &&
                            group.Row.gameObject.activeInHierarchy).Row;
                    ScrollTo(row);
                    yield return null;
                    ClickStandalone(row.GetComponent<Button>());
                    yield return null;
                    string Label(string name) => view.GetComponentsInChildren<Text>().Single(label => label.name == name).text;
                    require(award.IsRead && (button(claim) == null) == paid && Label("Cup Reward Points") == "+10",
                        "Reopen the champion statement with its correct claim status and regional points.");
                    string checkpoint = null;
                    if (!paid)
                    {
                        require(state.Balance == balance && state.CupPoints == score, "Reading must not pay a manual award.");
                        foreach (var step in capture("ChampionPending")) yield return step;
                        view.CheckpointChanged += date => checkpoint = JsonUtility.ToJson(state.CaptureCheckpoint(date));
                        press(claim);
                        yield return null;
                        require(checkpoint != null && button(claim) == null, "Claiming must checkpoint the paid letter.");
                    }
                    var entries = state.FinanceLedger.Report(state.OpeningDate, delivery).Entries
                        .Where(entry => state.CupRewards.RecordedAward(entry) == award).ToArray();
                    require(Label("Cup Reward Status") == LegacyTitleGameSettings.Localize("奖励已入账", "Reward credited") &&
                        award.ClaimedOn == delivery && !state.CupRewards.TryClaimOn(award, delivery) &&
                        state.Balance == balance + prize + terms.Cash && state.CupPoints == score + points &&
                        entries.Length == 2 && entries.Any(e => e.kind == Kind.TournamentPrize && e.amount == prize) &&
                        entries.Any(e => e.kind == Kind.Sponsorship && e.amount == terms.Cash),
                        "Credit the cup prize, sponsor bonus and points only once across a checkpoint.");
                    foreach (var step in capture(paid ? "ChampionReopened" : "ChampionPaid")) yield return step;
                    if (!paid) state = Restore(checkpoint);
                }
                finally
                {
                    view.gameObject.SetActive(false);
                    Destroy(view.gameObject);
                    home.gameObject.SetActive(true);
                }
            }
            Debug.Log($"FPS Cruise Challenge credited once after reload: prize {prize}, sponsor {terms.Cash}, points {points}.");
        }

        private IEnumerable InspectManagerMatchLoading(LegacyOpeningLeague.PlayerFixture fixture, bool fps,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var screen = home.transform.parent.Find("UILoadingMatch");
            require(screen != null && screen.gameObject.activeInHierarchy, "Missing original match loading panel.");
            var board = screen.Find("GameBoard");
            var slider = board.Find("progress").GetComponent<Slider>();
            float first = Time.realtimeSinceStartup;
            while (slider != null && slider.value < .8f && Time.realtimeSinceStartup - first < 5)
                yield return null;
            Canvas.ForceUpdateCanvases();
            Text Read(string path) => board.Find(path).GetComponent<Text>();
            require(slider != null && slider.value >= .8f && !slider.IsInteractable() &&
                Read("txt_loading").text.Contains(LegacyTitleGameSettings.English ? "Loading" : "载入") &&
                Read("txt_hintInfo").cachedTextGenerator.characterCountVisible > 0 &&
                screen.Find("img_bg").GetComponent<Image>().raycastTarget,
                "The loading tip and progress must be visible with input blocked.");
            var rivals = league.GetMatchTeam(fixture.Team2Id);
            var corners = new Vector3[4];
            float right = float.NegativeInfinity;
            var lineups = fps ? league.GetFpsLineups(fixture) : default;
            for (int side = 1; side <= 2; side++)
            {
                var team = side == 1 ? league.PlayerTeam : rivals;
                require(Read($"txt_team{side}").text == team.Name &&
                    board.Find($"clubicon{side}").GetComponent<LegacyClubBadgeView>() != null,
                    "Load the active clubs in player-first order.");
                for (int i = 0; i < 5; i++)
                {
                    var player = (RectTransform)board.Find($"players_team{side}").GetChild(i);
                    player.GetWorldCorners(corners);
                    require(corners[0].x > right && corners[2].x > corners[0].x,
                        "Both rows need five separate, left-to-right player portraits.");
                    right = corners[2].x;
                    var head = player.Find("Head");
                    var name = head.Find("name").GetComponent<Text>();
                    var identity = (fps ? side == 1 ? lineups.Player[i] : lineups.Opponent[i] : team.Members[i]).Draft.PlayerIdentity;
                    require(name.text == (string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname) &&
                        name.cachedTextGenerator.characterCountVisible >= name.text.Length && head.Find("head").GetComponent<Image>().sprite != null,
                        $"Loading lineup mismatch for team {side}, slot {i}.");
                }
            }
            foreach (var step in capture("Loading")) yield return step;
            while (screen != null && screen.gameObject.activeInHierarchy && Time.realtimeSinceStartup - first < 5)
                yield return null;
            require(screen == null || !screen.gameObject.activeInHierarchy, "Loading must give input back to the match.");
        }
        private static LegacyOpeningLeague CreateShopClub(int teamSeed = 17729, int playerSeed = 1729)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS,
                2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, teamSeed, playerSeed);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            return source;
        }

        private static IEnumerable InspectFpsRosterFollow(Transform hud, LegacyOpeningFpsSpectatorView viewer,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var first = hud.Find("Player 1-1");
            var second = hud.Find("Player 2-1");
            var map = (RectTransform)hud.Find("Battlefield");
            var ring = (RectTransform)map.Find("Player Selection");
            var hint = map.Find("Stack Hint").GetComponent<Text>();
            var name = map.Find("Player Name").GetComponent<Text>();
            bool Follows(Transform row) => row.Find("selected").gameObject.activeInHierarchy &&
                ring.gameObject.activeInHierarchy && ring.anchoredPosition == ((RectTransform)map.Find(row.name)).anchoredPosition;
            void Hover(Transform row, bool enter)
            {
                var pointer = DraftPointerAt(row.Find("txt_name"));
                var hit = pointer.pointerCurrentRaycast.gameObject;
                require(hit != null && ExecuteEvents.GetEventHandler<IPointerEnterHandler>(hit) == row.gameObject,
                    $"Reach {row.name} by hovering the roster name, got {hit?.name}.");
                if (enter) ExecuteEvents.Execute(row.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                else ExecuteEvents.Execute(row.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            }

            var play = hud.Find("GameController/Btn_Play").GetComponent<Button>();
            var speed = hud.Find("GameController/Btn_PlaySpeed").GetComponent<Button>();
            var speedLabel = speed.transform.Find("Text").GetComponent<Text>();
            float globalClock = Time.timeScale;
            bool Rate(string expected) => speedLabel.text.Split(' ')[0] == expected && Time.timeScale == globalClock;
            var opening = viewer.DisplayedRound;
            require(Rate("X1") && viewer.TryPlaybackShortcut(KeyCode.L) && Rate("X0.1"),
                "Start each FPS viewer at normal speed, then slow only its own clock.");
            viewer.Advance(2.1875f);
            require(viewer.DisplayedRound == opening, "At a tenth speed a quarter-second tick cannot finish before 2.5 seconds.");
            viewer.Advance(.3125f);
            require(viewer.DisplayedRound.RoundTick == opening.RoundTick + 1,
                "At a tenth speed exactly one FPS tick must pass in 2.5 seconds.");
            var pointer = DraftPointerAt(speed.transform);
            ExecuteEvents.Execute(speed.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture("Slow")) yield return step;
            require(speedLabel.text == LegacyTitleGameSettings.Localize("X0.1  L 恢复", "X0.1  L Restore") &&
                speedLabel.cachedTextGenerator.lineCount == 1 &&
                speedLabel.cachedTextGenerator.characterCountVisible >= speedLabel.text.Length,
                "Show the active multiplier and shortcut together on the original speed control.");
            ExecuteEvents.Execute(speed.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(viewer.TryPlaybackShortcut(KeyCode.L) && Rate("X1"), "Leave slow motion without changing the base speed.");
            Hover(first, true);
            foreach (var step in capture("Hover")) yield return step;
            require(Follows(first) && hint.isActiveAndEnabled && hint.text ==
                LegacyTitleGameSettings.Localize("移开继续跟看 · 点击固定", "Hover to follow · Click to pin") &&
                hint.cachedTextGenerator.lineCount == 1 && hint.cachedTextGenerator.characterCountVisible >= hint.text.Length,
                "Explain how hovering and pinning differ without clipping the hint.");
            var grid = new LegacyFpsBattlefield(LegacyFpsBattlefield.DefaultMapId);
            Vector2 Point(LegacyFpsPlayerFrame player) => new Vector2(
                (player.X / (float)grid.Width - .5f) * map.rect.width,
                (player.Y / (float)grid.Height - .5f) * map.rect.height);
            Vector2 from = default, to = default;
            for (int step = 0; step < 12; step++)
            {
                from = Point(viewer.DisplayedRound.Players[0]);
                viewer.Advance(.25f);
                var player = viewer.DisplayedRound.Players[0];
                to = Point(player);
                if (from != to && player.IsAlive && !player.IsInCombat) break;
            }
            var moving = viewer.DisplayedRound;
            require(from != to && moving.Players[0].IsAlive && !moving.Players[0].IsInCombat,
                "Reach the first walking step of the opening tactic.");
            void CheckWalk(float fraction)
            {
                Vector2 point = Vector2.Lerp(from, to, fraction);
                float limit = (map.rect.width - name.rectTransform.rect.width) * .5f;
                var caption = new Vector2(Mathf.Clamp(point.x, -limit, limit),
                    point.y < 96 - map.rect.height * .5f ? point.y + 100 : point.y - 33);
                require(viewer.DisplayedRound == moving && Follows(first) && Vector2.Distance(ring.anchoredPosition, point) < .05f &&
                    name.isActiveAndEnabled && Vector2.Distance(name.rectTransform.anchoredPosition, caption) < .05f &&
                    Vector2.Distance(hint.rectTransform.anchoredPosition, caption + Vector2.down * 47) < .05f,
                    $"Follow a walking player between ticks at {fraction}: {from} to {to}, got {ring.anchoredPosition}.");
            }
            CheckWalk(0);
            ClickStandalone(speed);
            require(Rate("X2") && viewer.TryPlaybackShortcut(KeyCode.L) && Rate("X0.2"), "Combine 2x playback with slow motion.");
            viewer.Advance(.3125f);
            CheckWalk(.25f);
            require(viewer.TryPlaybackShortcut(KeyCode.L) && Rate("X2"), "Return to 2x without jumping the map token.");
            viewer.Advance(.03125f);
            CheckWalk(.5f);
            for (int i = 0; i < 3; i++) ClickStandalone(speed);
            ClickStandalone(play);
            require(!viewer.TryPlaybackShortcut(KeyCode.L) && Rate("X1"), "Slow motion cannot override pause.");
            viewer.Advance(.5f);
            CheckWalk(.5f);
            foreach (var step in capture("MidStep")) yield return step;
            ClickStandalone(speed);
            ClickStandalone(play);
            viewer.Advance(.03125f);
            CheckWalk(.75f);
            for (int i = 0; i < 3; i++) ClickStandalone(speed);
            Hover(first, false);
            var start = ring.anchoredPosition;
            viewer.Advance(.0625f);
            require(Follows(first) && start != ring.anchoredPosition && !name.isActiveAndEnabled && !hint.isActiveAndEnabled,
                "Without clicking, follow the player's movement after leaving the row and close the detail.");
            foreach (var step in capture("Follow")) yield return step;
            Hover(second, true);
            Hover(second, false);
            require(Follows(second) && !first.Find("selected").gameObject.activeSelf, "Switch the highlight to the opposing starter.");
            ClickStandalone(second.GetComponent<Button>());
            Hover(first, true);
            Hover(first, false);
            require(Follows(second) && name.isActiveAndEnabled, "Restore the manual pin after previewing a teammate.");
            ClickStandalone(second.GetComponent<Button>());
            require(!ring.gameObject.activeSelf && !second.Find("selected").gameObject.activeSelf, "Unpin without reviving an earlier hover.");
        }

        private static IEnumerable InspectFpsLogScroll(Transform hud, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var log = hud.Find("GameLogger");
            var scroll = log.Find("Scroll View").GetComponent<ScrollRect>();
            var feed = scroll.content.Find("TextMeshPro Text").GetComponent<TMPro.TMP_Text>();
            var older = log.Find("Older log").GetComponent<Button>();
            var newer = log.Find("Newer log").GetComponent<Button>();
            string latest = feed.text;
            var wheel = DraftPointerAt(scroll.viewport);
            var hit = wheel.pointerCurrentRaycast.gameObject;
            require(hit && ExecuteEvents.GetEventHandler<IScrollHandler>(hit) == scroll.gameObject,
                "Reach the paused feed through the original viewport.");
            void Roll(float step)
            {
                wheel.scrollDelta = new Vector2(0, step);
                ExecuteEvents.ExecuteHierarchy(hit, wheel, ExecuteEvents.scrollHandler);
            }
            Roll(1);
            require(feed.text == latest && scroll.verticalNormalizedPosition > 0 && !newer.interactable,
                "Scroll within the current page before crossing its upper edge.");
            int limit = Mathf.CeilToInt(scroll.content.rect.height / scroll.scrollSensitivity) + 2;
            for (int i = 0; i < limit && feed.text == latest; i++)
                Roll(1);
            foreach (var step in capture("EarlierPlays")) yield return step;
            string earlier = feed.text;
            require(earlier != latest && newer.interactable && scroll.verticalNormalizedPosition < .01f,
                "Scrolling up must reach the end of the preceding page.");
            Roll(-1);
            yield return null;
            require(feed.text == latest && !newer.interactable && scroll.verticalNormalizedPosition > .99f,
                "Scrolling down must reach the beginning of the next page.");

            var drag = DraftPointerAt(scroll.viewport);
            drag.pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(drag.pointerCurrentRaycast.gameObject);
            require(drag.pointerDrag == scroll.gameObject, "Reach the feed for dragging.");
            drag.pressPosition = drag.position;
            drag.pointerPressRaycast = drag.pointerCurrentRaycast;
            ExecuteEvents.Execute(drag.pointerDrag, drag, ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(drag.pointerDrag, drag, ExecuteEvents.beginDragHandler);
            drag.dragging = true;
            drag.position += Vector2.down * 20;
            ExecuteEvents.Execute(drag.pointerDrag, drag, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(drag.pointerDrag, drag, ExecuteEvents.endDragHandler);
            require(feed.text == earlier, "Pull past the upper edge and release to review earlier plays.");
            ClickStandalone(hud.Find("GameController/Btn_Play").GetComponent<Button>());
            require(feed.text == latest && !older.gameObject.activeSelf && scroll.verticalNormalizedPosition < .01f,
                "Resume following the newest play from an earlier page.");
        }

        private IEnumerable InspectFpsAim(LegacyOpeningLeague.PlayerFixture fixture,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var (first, second) = league.GetFpsLineups(fixture);
            const int seed = 38474;
            foreach (var map in LegacyFpsBattlefield.AvailableMaps)
            {
                var input = league.CreateFpsMatchInput(fixture, first, second, seed, map.MapId, null);
                var game = new LegacyFpsMatchSimulation(input);
                // The third CT route on Train has a sequence of angles at the same waypoint.
                require(game.TrySetOpeningRoundPlan(0, map.MapId == 4 ? 10003 : 10001), "Select the opening CT route.");
                LegacyFpsPlayerFrame sample = null;
                int tick = 0;
                while (game.CanSetNextRoundPlan && game.ElapsedTicks < 40000)
                {
                    game.AdvanceTick();
                    if (game.ElapsedTicks % 500 == 0) yield return null;
                    if (sample != null) continue;
                    var frame = game.Capture();
                    foreach (var player in frame.Players)
                    {
                        if (player.Side != 0 || !player.IsAlive || player.IsInCombat || player.DisplayFacing == Vector2.zero ||
                            player.DisplayFacing == new Vector2(player.FacingX, player.FacingY)) continue;
                        var route = game.Battlefield.GetTactic(frame.FirstOnDefense, game.CurrentFirstTeamTacticId);
                        var orders = route.players.Single(row => row.slot == player.Slot).orders;
                        require(orders.Any(order => order.kind == 1 && order.x == player.X && order.y == player.Y &&
                            new Vector2(order.aimTarget.x - order.x, order.aimTarget.y - order.y) == player.DisplayFacing),
                            $"Face the authored point from the assigned waypoint on {map.Name}.");
                        sample = player;
                        tick = game.ElapsedTicks;
                        break;
                    }
                }
                var result = game.Capture();
                require(sample != null && result.WinnerSide.HasValue, $"Show a tactical aim and finish {map.Name}.");
                var recording = LegacyOpeningFpsReplay.Capture(input, league.GetMatchTeam(fixture.Team1Id),
                    league.GetMatchTeam(fixture.Team2Id), game.TacticCommands, game.ElapsedTicks);
                var restored = JsonUtility.FromJson<LegacyOpeningFpsReplay.Saved>(
                    JsonUtility.ToJson(recording.CaptureCheckpoint())).Restore(seed, map.MapId);
                var archive = new LegacyOpeningFpsMatchResult(fixture, seed, result.FirstScore, result.SecondScore, map.MapId, restored, null);
                var viewer = new LegacyOpeningFpsSpectatorView(home.transform, league, fixture, null, null,
                    seed, map.MapId, null, () => { }, archive);
                try
                {
                    yield return null;
                    var hud = home.transform.Find("FPS Replay");
                    for (int i = 0; i < tick; i++) viewer.Advance(.25f);
                    ClickStandalone(hud.Find("GameController/Btn_Play").GetComponent<Button>());
                    string row = $"Player 1-{sample.Slot + 1}";
                    ClickStandalone(hud.Find(row).GetComponent<Button>());
                    foreach (var step in capture("Aim-" + map.Name)) yield return step;
                    var replayed = viewer.DisplayedRound.Players[sample.Slot];
                    var indicator = hud.Find($"Battlefield/{row}/Facing").GetComponent<Image>();
                    require(replayed.X == sample.X && replayed.Y == sample.Y && replayed.DisplayFacing == sample.DisplayFacing &&
                        replayed.FacingX == sample.FacingX && replayed.FacingY == sample.FacingY &&
                        indicator.isActiveAndEnabled && !indicator.canvasRenderer.cull &&
                        Vector2.Dot(indicator.rectTransform.anchoredPosition.normalized, sample.DisplayFacing.normalized) > .99f,
                        $"Restore the {map.Name} aim in the replay at tick {tick}, slot {sample.Slot}.");
                }
                finally { viewer.Dispose(); }
                yield return null;
            }
        }

        private IEnumerator InspectFpsPeriods(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            careerMenu.Hide();
            league = CreateShopClub(17740, 1740);
            league.ManagerTutorial.SetEnabled(false);
            var fixture = league.GetNextPlayerFixture(league.OpeningDate, _ => false);
            home = Instantiate(homePrefab, transform, false);
            home.Show(league, fixture.Date);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            foreach (var step in InspectFpsAim(fixture, Capture, require)) yield return step;
            var (first, second) = league.GetFpsLineups(fixture);
            const int map = LegacyFpsBattlefield.DefaultMapId;
            // These two generated lineups reach 15-15 with the normal rules.
            const int seed = 38474;
            int settlements = 0;
            var viewer = new LegacyOpeningFpsSpectatorView(home.transform, league, fixture, first, second,
                seed, map, _ => settlements++, () => { });
            var hud = home.transform.Find("FPS Spectator");
            void Click(string path) => ClickStandalone(hud.Find(path).GetComponent<Button>());
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsPeriods" + page))) yield return step;
            }
            IEnumerable WatchRound(int round)
            {
                const string picker = "FPS Round History/Rounds/Round picker";
                var target = hud.Find(picker + "/Round " + round).GetComponent<Button>();
                var highlight = target.image.color;
                var original = viewer.DisplayedRound;
                ClickStandalone(target);
                if (round == 16)
                {
                    // This viewer advances only when the check drives it. Do not slow down the player's replay.
                    foreach (var item in Capture("Prepare16")) yield return item;
                    var load = hud.Find("Prepare round");
                    var board = load.Find("Progress");
                    var slider = board.Find("progress").GetComponent<Slider>();
                    var progressText = board.Find("txt_loading").GetComponent<Text>();
                    string title = LegacyTitleGameSettings.Localize("正在回看第 16 回合", "Loading round 16");
                    require(!target.IsInteractable() && load.gameObject.activeInHierarchy &&
                        !slider.interactable && slider.value > 0f && slider.value < 1f &&
                        slider.fillRect.GetComponent<Image>().sprite != null &&
                        progressText.text.StartsWith(title, StringComparison.Ordinal) && progressText.text.EndsWith("%") &&
                        progressText.cachedTextGenerator.characterCountVisible >= progressText.text.Length &&
                        board.GetComponentsInChildren<LegacyRosterFaceView>().Length == 10 &&
                        board.GetComponentsInChildren<LegacyClubBadgeView>().Length == 2,
                        "Load the earlier round with the original team board, portraits and read-only progress.");
                    for (int side = 1; side <= 2; side++)
                        require(board.Find($"txt_team{side}").GetComponent<Text>().text ==
                            hud.Find($"GameScoreBoard/txt_team{side}").GetComponent<Text>().text,
                            "Use the same teams as the match being watched.");
                    var progress = slider.value;
                    if (progress < .5f)
                    {
                        viewer.Advance(.1f);
                        require(slider.value > progress && slider.value < 1f, "Advance the replay progress before cancellation.");
                    }
                    Click("Prepare round/Return");
                    yield return null;
                    viewer.Advance(.1f);
                    require(hud.Find("Prepare round") == null && home.transform.Find("FPS Instant Replay") == null &&
                        target.isActiveAndEnabled && target.IsInteractable() && target.image.color == highlight &&
                        hud.Find("Player 2-1/selected").gameObject.activeSelf && viewer.DisplayedRound == original && settlements == 0,
                        "Cancel into the same picker, round and pinned player without a settlement or a late replay.");
                    foreach (var item in Capture("Cancel16")) yield return item;
                    ClickStandalone(target);
                }
                for (int i = 0; i < 160 && home.transform.Find("FPS Instant Replay") == null; i++)
                {
                    viewer.Advance(0.1f);
                    yield return null;
                }
                var clip = home.transform.Find("FPS Instant Replay");
                string label = LegacyTitleGameSettings.Localize($"回看第 {round} 回合", $"Replay R{round}");
                require(clip != null && clip.Find("Player 2-1/selected").gameObject.activeSelf &&
                    clip.Find("GameController/Btn_PlaySpeed/Text").GetComponent<Text>().text == "X1" &&
                    clip.Find("GameController/txt_timer").GetComponent<Text>().text.StartsWith(label),
                    "Replay must follow the pinned opponent in round " + round);
                foreach (var item in Capture("Replay" + round)) yield return item;
                if (round == 16)
                {
                    ClickStandalone(clip.Find("Player 2-1").GetComponent<Button>());
                    ClickStandalone(clip.Find("GameController/Btn_Play").GetComponent<Button>());
                    foreach (var item in InspectFpsRosterFollow(clip, viewer, page => Capture("Replay" + page + round), require))
                        yield return item;
                    require(viewer.TryPlaybackShortcut(KeyCode.L), "Close the clip during slow motion.");
                }
                ClickStandalone(clip.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                require(hud.Find(picker).gameObject.activeInHierarchy && hud.Find("Player 2-1/selected").gameObject.activeSelf,
                    "Return to the round picker with the live selection unchanged.");
                require(!viewer.TryPlaybackShortcut(KeyCode.L) &&
                    hud.Find("GameController/Btn_PlaySpeed/Text").GetComponent<Text>().text.StartsWith("X1"),
                    "Closing a slow clip must leave the live clock unchanged and the picker must block shortcuts.");
            }
            void CheckClocks(LegacyFpsMatchFrame frame)
            {
                int round = frame.RoundTicksRemaining / 2, board = frame.TicksRemaining / 2;
                require(hud.Find("GameController/txt_timer").GetComponent<Text>().text == $"{round / 60:00}:{round % 60:00}" &&
                    hud.Find("GameScoreBoard/txt_roundTime").GetComponent<Text>().text == $"{board / 60:00}'{board % 60:00}''",
                    $"Both FPS clocks must follow their own counters in round {frame.Round}.");
            }
            try
            {
                yield return null;
                foreach (var step in InspectFpsRosterFollow(hud, viewer, Capture, require)) yield return step;
                Click("Player 2-1");
                bool clockChecked = false, startedOnDefense = viewer.DisplayedRound.FirstOnDefense;
                var actionLabel = hud.Find("Battlefield/FPS Bomb Action").GetComponent<Text>();
                var actionFill = actionLabel.transform.Find("Progress/Fill").GetComponent<Image>();
                var fullBars = new System.Collections.Generic.HashSet<LegacyFpsBombActionKind>();
                var completed = new System.Collections.Generic.HashSet<LegacyFpsBombActionKind>();
                var endings = new System.Collections.Generic.HashSet<LegacyFpsRoundReason>();
                for (int round = 1; round <= 120; round++)
                {
                    for (int step = 0; step < 320 && !viewer.ReviewingRound; step++)
                    {
                        // Inspect every tick until both a plant and a defuse have completed.
                        bool checkingC4 = completed.Count < 2;
                        var before = viewer.DisplayedRound;
                        viewer.Advance(checkingC4 ? .25f : 3f);
                        var frame = viewer.DisplayedRound;
                        if (checkingC4)
                        {
                            require(actionFill.isActiveAndEnabled == frame.BombAction.HasValue &&
                                !actionFill.raycastTarget && !actionFill.transform.parent.GetComponent<Image>().raycastTarget,
                                "Only active C4 work shows a bar. The bar must not block map clicks.");
                            if (frame.BombAction is { } action)
                            {
                                int duration = action.Kind == LegacyFpsBombActionKind.Plant ? 3 :
                                    frame.Players[action.Side * 5 + action.Slot].HasDefuseKit ? 5 : 10;
                                require(Mathf.Approximately(actionFill.rectTransform.localScale.x, action.CompletedTicks / (float)duration) &&
                                    actionLabel.text.EndsWith($"{action.CompletedTicks * 100 / duration}%", StringComparison.Ordinal),
                                    "Render the original C4 timer for the acting player's equipment.");
                                if (action.CompletedTicks == duration && fullBars.Add(action.Kind))
                                {
                                    foreach (var item in Capture("Full" + action.Kind)) yield return item;
                                    var layout = actionLabel.cachedTextGenerator;
                                    require(layout.characterCountVisible >= actionLabel.text.Length && layout.lineCount == 1 &&
                                        actionLabel.text.EndsWith("100%", StringComparison.Ordinal) && actionLabel.isActiveAndEnabled,
                                        $"Show the full C4 percentage without clipping. '{actionLabel.text}' has {layout.characterCountVisible} " +
                                        $"visible characters on {layout.lineCount} lines in {actionLabel.rectTransform.rect.size}.");
                                }
                            }
                            foreach (var entry in frame.Events)
                            {
                                if (entry.Kind is not (LegacyFpsMatchEventKind.BombPlanted or LegacyFpsMatchEventKind.BombDefused))
                                    continue;
                                var kind = entry.Kind == LegacyFpsMatchEventKind.BombPlanted ?
                                    LegacyFpsBombActionKind.Plant : LegacyFpsBombActionKind.Defuse;
                                // Several attackers can reach full progress together. Only the defuser is unique.
                                require(fullBars.Contains(kind) && before.BombAction is { } prior && prior.Kind == kind &&
                                    prior.Side == entry.Side && (kind == LegacyFpsBombActionKind.Plant || prior.Slot == entry.Slot) &&
                                    prior.CompletedTicks + 1 == prior.RequiredTicks &&
                                    frame.RoundTick == before.RoundTick + 1 && !actionLabel.gameObject.activeSelf,
                                    "Settle the C4 action on the tick after a full bar and hide it on completion.");
                                completed.Add(kind);
                            }
                        }
                        if (step == 0)
                        {
                            CheckClocks(frame);
                            if (round is 16 or 31 or 34)
                            {
                                require(frame.Round == round && frame.FirstOnDefense == (round == 34 ? startedOnDefense : !startedOnDefense) &&
                                    frame.Overtime == (round > 30 ? 1 : 0), "Switch at 16 and 34 and retain sides into round 31.");
                                foreach (var item in Capture("Live" + round)) yield return item;
                            }
                        }
                        if (frame.LastRound?.Round == round) break;
                        if (clockChecked || !frame.BombPlanted || frame.TicksRemaining < 24) continue;
                        CheckClocks(frame);
                        Click("GameController/Btn_Play");
                        viewer.Advance(2f);
                        require(viewer.DisplayedRound.RoundTick == frame.RoundTick, "Pause must stop both clocks.");
                        foreach (var item in Capture("Plant")) yield return item;
                        Click("GameController/Btn_Play");
                        viewer.Advance(1f);
                        var next = viewer.DisplayedRound;
                        if (next.LastRound?.Round == round) break;
                        CheckClocks(next);
                        require(frame.RoundTicksRemaining == next.RoundTicksRemaining && next.TicksRemaining < frame.TicksRemaining,
                            "The bomb countdown runs while the regulation clock stays at planting time.");
                        foreach (var item in Capture("Running")) yield return item;
                        clockChecked = true;
                    }
                    var score = viewer.DisplayedRound;
                    var message = hud.Find("Tip/Tips/Panel/Text").GetComponent<Text>();
                    require(score.LastRound?.Round == round && !viewer.ReviewingRound && message.isActiveAndEnabled &&
                        message.text.StartsWith(LegacyOpeningFpsPresentation.SideName(
                            (score.LastRound.WinnerSide == 0) == score.LastRound.FirstOnDefense)),
                        "Show the winner on the battlefield before reviewing round " + round);
                    viewer.Advance(.5f);
                    if (endings.Add(score.LastRound.Reason))
                        foreach (var item in Capture("Win" + score.LastRound.Reason)) yield return item;
                    if (score.WinnerSide.HasValue)
                    {
                        Click("GameController/Btn_Play");
                        viewer.Advance(6f);
                        require(!viewer.ReviewingRound && viewer.DisplayedRound == score && settlements == 0,
                            "Keep the last overtime frame until playback resumes.");
                        foreach (var item in Capture("FinalPlay")) yield return item;
                        foreach (var item in InspectFpsLogScroll(hud, Capture, require)) yield return item;
                    }
                    viewer.Advance(.375f);
                    require(!viewer.ReviewingRound && viewer.DisplayedRound == score && settlements == 0,
                        "The battlefield must remain visible for a full second.");
                    viewer.Advance(.125f);
                    require(viewer.ReviewingRound && viewer.DisplayedRound == score && settlements == 0,
                        "Open one review after one second, including a C4 explosion, in round " + round);
                    var review = hud.Find("FPS Round Review");
                    if (round is 15 or 30 or 33)
                    {
                        foreach (var item in Capture("Reset" + round)) yield return item;
                        string phase = round == 30 ? LegacyTitleGameSettings.Localize("加时", "Overtime")
                            : LegacyTitleGameSettings.Localize("换边", "Side switch");
                        var summary = review.Find("txt_roundDesc").GetComponent<Text>();
                        require(summary.text.Contains(phase) && summary.text.Contains("$800") &&
                            summary.cachedTextGenerator.characterCountVisible >= summary.text.Length,
                            $"Next-round economy missing at {round}: {summary.text}");
                    }
                    bool final = score.WinnerSide.HasValue;
                    if (final)
                    {
                        require(clockChecked && round >= 34 && score.Overtime > 0 && completed.Count == 2,
                            "Complete an overtime map with full planting and defusing progress.");
                        foreach (var item in Capture("Final")) yield return item;
                        Click("FPS Round Review/Round history");
                        yield return null;
                        const string records = "FPS Round History/Rounds/";
                        Click(records + "Page/Pick round");
                        foreach (var item in Capture("Overtime")) yield return item;
                        require(hud.Find(records + "Round picker/Round " + round) != null, "Keep absolute overtime round numbers.");
                        int secondHalf = 31 + (score.Overtime - 1) * LegacyFpsMatchSimulation.OvertimeRounds +
                            LegacyFpsMatchSimulation.OvertimeRounds / 2;
                        if (round == secondHalf)
                            require(hud.Find(records + "Round picker/Half 2").GetComponent<Text>().text.EndsWith(
                                LegacyTitleGameSettings.Localize($"第 {round} 回合", $"Round {round}")), "A single round must not be shown as a score.");
                        for (int stage = score.Overtime - 1; stage >= 0; stage--)
                        {
                            Click(records + "Round picker/Previous stage");
                            yield return null;
                            int firstRound = stage == 0 ? 1 : 31 + (stage - 1) * LegacyFpsMatchSimulation.OvertimeRounds;
                            require(hud.Find(records + "Round picker/Round " + firstRound) != null,
                                "Return through every overtime period back to regulation.");
                        }
                        foreach (var item in Capture("Previous")) yield return item;
                        foreach (var item in WatchRound(16)) yield return item;
                        for (int stage = 1; stage <= score.Overtime; stage++)
                        {
                            Click(records + "Round picker/Next stage");
                            yield return null;
                            int firstRound = 31 + (stage - 1) * LegacyFpsMatchSimulation.OvertimeRounds;
                            foreach (var item in WatchRound(firstRound)) yield return item;
                        }
                        Click(records + "Round picker/Rounds");
                        yield return null;
                        Click(records + "Return");
                        yield return null;
                        require(settlements == 0 && viewer.DisplayedRound == score, "History cannot settle or advance the match.");
                    }
                    yield return null;
                    Click("FPS Round Review/Btn_Finish");
                    yield return null;
                    if (!final) continue;
                    require(settlements == 1, "Settle the last overtime round once.");
                    Debug.Log($"Standalone overtime completed {score.FirstScore}-{score.SecondScore} in {round} rounds");
                    yield break;
                }
                require(false, "The seeded overtime fixture did not settle.");
            }
            finally { viewer.Dispose(); }
        }

        private IEnumerable InspectPregameClubs(Transform section, LegacyOpeningLeague.PlayerFixture fixture,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require,
            Action<int> checkSavedFollow = null, bool cupRecord = false)
        {
            var day = home.CurrentDate;
            var balance = league.Balance;
            var roster = league.AllPlayerMembers.Select(member => member.Id).ToArray();
            var start = button("Btn_StartMatch");
            string caption = start.GetComponentInChildren<Text>().text;
            var page = section.GetComponentInParent<LegacyOpeningMobaOverview>()?.transform ?? home.transform.Find("FPS Match Preparation");
            var list = cupRecord ? section.GetComponentInParent<ScrollRect>() : null;
            var scrollPosition = cupRecord ? list.content.anchoredPosition : Vector2.zero;
            foreach (int side in new[] { 1, 2 })
            {
                int id = side == 1 ? fixture.Team1Id : fixture.Team2Id;
                var team = league.GetMatchTeam(id);
                bool own = id == league.PlayerTeam.Id;
                var member = own ? league.AllPlayerMembers.First() : league.GetAiRosterOn(team, day).Members[0];
                string nickname = member.Draft.PlayerIdentity.Nickname;
                var link = section.Find(cupRecord ? $"Team{side}/name" : $"overview/clubicon{side}/club").GetComponent<Button>();
                var label = link.targetGraphic;
                string clubName = label is Text text ? text.text : ((TMPro.TMP_Text)label).text;
                require(clubName == team.Name && label.raycastTarget && link.IsInteractable(),
                    "Use the original clickable pregame club name.");
                ClickStandalone(link);
                foreach (var item in capture((cupRecord ? "Record" : "") + (own ? "OwnTeam" : "RivalTeam"))) yield return item;
                require(!label.isActiveAndEnabled && !start.isActiveAndEnabled && button("Team Open Transfers") == null &&
                    button("Team Member 0").transform.Find("person/nickname").GetComponent<Text>().text == nickname &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Team Home Title").text
                        .Contains(LegacyTitleGameSettings.FormatDate(day)), "Open the selected team's current roster over preparation.");
                press("Team Member 0");
                yield return null;
                var name = own ? button("Close Cup Member").transform.parent.Find("Title/Text").GetComponent<Text>()
                    : home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name");
                require(name.text == nickname && button("Review Rival Offer") == null, "Inspect the correct player without a transfer offer.");
                if (!own && checkSavedFollow != null)
                {
                    bool followed = league.ContractMarket.IsFollowed(member.Id);
                    press("Follow Rival Member");
                    yield return null;
                    require(league.ContractMarket.IsFollowed(member.Id) != followed, "Follow the selected opponent.");
                    checkSavedFollow(member.Id);
                    press("Follow Rival Member");
                    yield return null;
                    require(league.ContractMarket.IsFollowed(member.Id) == followed, "Restore the original follow choice.");
                    checkSavedFollow(member.Id);
                }
                press(own ? "Close Cup Member" : "Close Rival Member");
                yield return null;
                press("Close Team Home");
                yield return null;
                require(link.isActiveAndEnabled && EventSystem.current.currentSelectedGameObject == link.gameObject &&
                    page.Find("Pregame Club Browser") == null && button("Close Team Home") == null &&
                    start.IsInteractable() && start.GetComponentInChildren<Text>().text == caption &&
                    home.CurrentDate == day && league.Balance == balance && league.AllPlayerMembers.Select(p => p.Id).SequenceEqual(roster),
                    "Remove the roster and restore the selected name, preparation action, date, funds and lineup.");
                if (cupRecord)
                {
                    var hit = DraftPointerAt(section.Find("Text")).pointerCurrentRaycast.gameObject;
                    require(Vector2.Distance(scrollPosition, list.content.anchoredPosition) < .5f && hit != null &&
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == section.gameObject,
                        "Preserve the cup record scroll and keep the score linked to the match report.");
                }
            }
        }

        private static GameObject InspectFpsBuyHint(Transform tactics, string key, string zh, string en,
            Action<bool, string> require, bool selected = false, bool leaveOpen = false)
        {
            Canvas.ForceUpdateCanvases();
            var button = tactics.Find($"BuyTendency_Setting/{key}").GetComponent<Button>();
            var preview = tactics.Find("Plan Preview").GetComponent<Text>();
            string plan = preview.text;
            var label = button.transform.Find("Label");
            var pointer = DraftPointerAt(label);
            var hit = pointer.pointerCurrentRaycast.gameObject;
            require(hit && ExecuteEvents.GetEventHandler<IPointerEnterHandler>(hit) == button.gameObject &&
                button.interactable == !selected, $"Reach the {key} buy label, including an already selected preset.");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Canvas.ForceUpdateCanvases();
            var tip = tactics.Find("FPS Buy Hint");
            require(tip && tip.gameObject.activeInHierarchy, $"Hovering {key} opens its buy hint.");
            var text = tip.Find("content/content").GetComponent<Text>();
            var background = tip.Find("content").GetComponent<Image>();
            var corners = new Vector3[4];
            ((RectTransform)tip).GetWorldCorners(corners);
            var camera = tip.GetComponentInParent<Canvas>().worldCamera;
            var bounds = corners.Select(c => RectTransformUtility.WorldToScreenPoint(camera, c)).ToArray();
            background.rectTransform.GetWorldCorners(corners);
            bool aligned = background.isActiveAndEnabled && background.color.a > 0 &&
                bounds.Select((p, i) => Vector2.Distance(p, RectTransformUtility.WorldToScreenPoint(camera, corners[i]))).Max() < .5f;
            int visible = text.cachedTextGenerator.characterCountVisible;
            bool blocks = tip.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget);
            var click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(DraftPointerAt(label).pointerCurrentRaycast.gameObject);
            bool valid = text.isActiveAndEnabled && text.text.Contains(LegacyTitleGameSettings.Localize(zh, en)) &&
                visible >= text.text.Length && aligned &&
                bounds.All(p => p.x >= 0 && p.x <= Screen.width && p.y > pointer.position.y && p.y <= Screen.height) &&
                !blocks && click == button.gameObject && preview.text == plan && button.interactable == !selected;
            if (!valid)
                require(false, $"Read the full {key} hint without blocking the button or changing the plan. " +
                    $"Text '{text.text}' ({visible}/{text.text.Length}), active={text.isActiveAndEnabled}, " +
                    $"box={bounds[0]}..{bounds[2]}, background aligned={aligned}, pointer={pointer.position}, " +
                    $"blocks={blocks}, click={click?.name}, unchanged={preview.text == plan}, interactable={button.interactable}.");
            if (!leaveOpen)
            {
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!tip.gameObject.activeSelf, $"Hide the {key} hint when the pointer leaves.");
            }
            return tip.gameObject;
        }

        private static Button FpsContractAction(Transform card) => card.GetComponentsInChildren<Button>()
            .SingleOrDefault(b => b.name == "btnRenewal" && b.transform.parent.name == "contractSelf");

        private IEnumerable InspectFpsPregameRenewal(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            league = CreateRenewalClub(config, club, out var day);
            var fixture = league.GetNextPlayerFixture(day, _ => false);
            require(fixture != null, "The renewal window must have an upcoming fixture.");
            var reserve = league.Reserves.Single();
            var starters = league.GetFpsLineups(fixture).Player.Select(m => m.Id).ToArray();
            var offer = new LegacyOpeningRecruitment.Choice(3, 0, 0, 1, 1, true);
            var quote = league.ContractMarket.QuoteRenewal(reserve, day, offer, true);
            league.ManagerTutorial.SetEnabled(false);
            home = Instantiate(homePrefab, transform, false);
            home.Show(league, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            if (button("Close FPS Pregame") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "pergame");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            int changes = 0;
            home.CheckpointChanged += _ => changes++;
            long balance = league.Balance;
            var preparation = home.transform.Find("FPS Match Preparation");
            var overview = preparation.Find("content/FPS Overview");
            var name = overview.Find("TeamMembers/Scroll View/Viewport/Content/FPS Overview Starter 5/person/Name");
            ScrollTo((RectTransform)name);
            yield return null;
            ClickStandalone(name.GetComponent<Button>());
            yield return null;
            var card = overview.Find("FPS Overview Profile");
            require(PregameListingButton(card) is { } locked && !locked.IsInteractable(),
                "A recently signed reserve must not be listed in April.");
            var renew = FpsContractAction(card);
            require(renew != null && renew.IsInteractable() && !renew.transform.parent.parent.Find("Cover").gameObject.activeSelf,
                "Expose the original contract row on the reserve's pregame profile.");
            ScrollTo((RectTransform)renew.transform);
            yield return null;
            ClickStandalone(renew);
            yield return null;
            var sheet = preparation.GetComponentsInChildren<Transform>().Single(t => t.name == "Player Terms");
            // BindProfile renames the portrait button after populating the selected player's name.
            var portrait = sheet.Find("Player/Show Contract Profile");
            require(portrait != null && portrait.Find("name")?.GetComponent<Text>()?.text == reserve.Draft.PlayerIdentity.Nickname,
                "Open renewal for the selected reserve, not the first starter.");
            press("Toggle Player Claims");
            yield return null;
            var menus = sheet.GetComponentsInChildren<Dropdown>().Where(d => d.name.StartsWith("Player Clause "))
                .OrderBy(d => d.name).ToArray();
            require(menus.Length == 7, "Show all seven renewal clauses.");
            for (int i = 0; i < menus.Length; i++)
                menus[i].value = offer.Option(i);
            foreach (var step in capture("PregameRenewal")) yield return step;
            press("Send Player Terms");
            yield return null;
            press("Confirm Player Terms");
            yield return null;
            require(changes == 0 && league.Balance == balance && !league.ContractMarket.PendingContract(reserve, day).HasValue,
                "Keep the pregame offer unpaid until the expense is confirmed.");
            press("Confirm Renewal Payment");
            yield return null;
            var signed = league.ContractMarket.PendingContract(reserve, day);
            require(signed.HasValue && signed.Value.Equals(quote.Terms) && card.gameObject.activeInHierarchy &&
                renew.GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("查看新合同", "New contract"),
                "Return to the same reserve with the newly signed agreement.");
            ScrollTo((RectTransform)renew.transform);
            yield return null;
            ClickStandalone(renew);
            foreach (var step in capture("PregameSigned")) yield return step;
            require(MatchesSignedTerms(button("Manage Signed Contract"), signed.Value) && button("Send Player Terms") == null,
                "Reopening the signed deal must not submit another offer.");
            press("Cancel Player Contract");
            yield return null;
            require(changes == 1 && league.Balance == balance - quote.SigningFee &&
                home.ObservedFpsFunds == LegacyTitleGameSettings.FormatMoney(league.Balance) && league.PendingFpsVeto(fixture) == null &&
                league.GetFpsLineups(fixture).Player.Select(m => m.Id).SequenceEqual(starters) && card.gameObject.activeInHierarchy,
                "A promised role must not change today's lineup, begin the veto or charge twice.");
            ClickStandalone(card.Find("Btn_Close").GetComponent<Button>());
            yield return null;
            ClickStandalone(overview.Find("TeamMembers2/KeyPlayer/Name").GetComponent<Button>());
            yield return null;
            require(card.gameObject.activeInHierarchy && FpsContractAction(card) == null && PregameListingButton(card) == null,
                "Reusing the profile for the opponent must remove renewal and listing.");
            Destroy(home.gameObject);
            yield return null;
            foreach (var step in InspectPregameListing(league, day, press, button, capture, require)) yield return step;
        }

        private IEnumerator InspectFpsMatch(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require, bool manual)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            if (!manual)
                foreach (var step in InspectFpsPregameRenewal(press, button, Capture, require)) yield return step;
            var source = CreateShopClub();
            if (!manual)
            {
                var roster = source.AllPlayerMembers.ToArray();
                var edits = roster.Select(member => new LegacyOpeningLeague.PlayerEdit(member.Draft.PlayerIdentity)).ToArray();
                for (int slot = 0; slot < 2; slot++)
                {
                    var old = edits[slot];
                    edits[slot] = new LegacyOpeningLeague.PlayerEdit(slot == 0
                        ? LegacyTitleGameSettings.Localize("深蓝海岸战术分析师九号", "ThunderWolves_2027")
                        : LegacyTitleGameSettings.Localize("北方临海竞技俱乐部中路替补", "NorthernCoastReserve_2017"),
                        old.FirstName, old.LastName, old.Nation, old.CustomFigure);
                }
                require(source.ApplyCurrentPlayerEdits(roster, edits, out _) == LegacyOpeningLeague.PlayerEditRejection.None,
                    "Carry edited names through the role swap, knife feed and purchase receipt.");
            }
            var fixture = source.GetNextPlayerFixture(source.OpeningDate, _ => false);
            var day = fixture.Date;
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
                foreach (var step in WaitForScreen(snapshot((manual ? "FpsOpening" : "FpsMatch") + page))) yield return step;
            }
            require(home.TryShowMatchDay(day, _ => false), "Open the regular match from the FPS calendar.");
            foreach (var step in Capture("Overview")) yield return step;
            if (!manual)
            {
                var overview = home.transform.Find("FPS Match Preparation/content/FPS Overview");
                foreach (var step in InspectPregameClubs(overview, fixture, press, button, Capture, require)) yield return step;
                require(source.PendingFpsVeto(fixture) == null, "Visiting either roster must not start map selection.");
            }
            var starters = source.GetFpsLineups(fixture).Player;
            var original = starters[0].Id;
            var alternate = starters[1].Id;
            press("Btn_StartMatch");
            foreach (var step in Capture("Tactics")) yield return step;
            void CheckLabel(Transform parent, string path, string expected = null)
            {
                var number = parent.Find(path).GetComponent<Text>();
                require(number.isActiveAndEnabled && !string.IsNullOrEmpty(number.text) &&
                    (expected == null || number.text == expected) &&
                    number.cachedTextGenerator.vertexCount >= number.text.Count(c => !char.IsWhiteSpace(c)) * 4,
                    $"Missing glyphs in {parent.name}/{path} for {number.text}.");
            }

            for (int slot = 0; slot < 5; slot++)
            {
                var card = button($"Fps Lineup Slot {slot}").transform.parent;
                CheckLabel(card, "t1/index", (slot + 1).ToString());
                var nickname = card.Find("name/nickName").GetComponent<Text>();
                require(nickname.text == starters[slot].Draft.PlayerIdentity.Nickname &&
                    nickname.cachedTextGenerator.lineCount == 1 &&
                    nickname.cachedTextGenerator.characterCountVisible >= nickname.text.Length &&
                    nickname.preferredWidth * nickname.rectTransform.localScale.x <= nickname.rectTransform.rect.width + 1,
                    $"Keep the full nickname in tactical lineup slot {slot}.");
            }
            var manager = home.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Tactic Manager");
            var rows = manager.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Tactic Rating ")).ToArray();
            require(rows.Length == 10, "Show five defensive and five attacking tactics.");
            CheckLabel(manager, "LineUp/title");
            CheckLabel(manager, "Tactic/TacticExp/Title");
            CheckLabel(manager, "Tactic/T_Overall/Image/Text");
            CheckLabel(manager, "Tactic/CT_Overall/Image/Text");
            foreach (var row in rows)
            {
                CheckLabel(row, "Image/Text");
                CheckLabel(row, "Btn_Levelup/Text", "+1");
            }
            require(source.PendingFpsVeto(fixture) == null, "Viewing tactics must not open the veto.");
            if (!manual)
            {
                var lineup = starters.Select(member => member.Id).ToArray();
                var oldName = starters[2].Draft.PlayerIdentity.Nickname;
                var tacticMaps = manager.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Tactic Map ")).ToArray();
                var initialMap = tacticMaps.Single(b => !b.interactable);
                var tacticMap = tacticMaps.First(b => b.interactable);
                ClickStandalone(tacticMap);
                press("FPS Starter Card 2");
                yield return null;
                var sidebar = home.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Lineup Profile");
                var contract = FpsContractAction(sidebar);
                ScrollTo((RectTransform)contract.transform);
                yield return null;
                ClickStandalone(contract);
                yield return null;
                require(MatchesSignedTerms(button("Manage Signed Contract"), source.ContractAt(starters[2], day)),
                    "Open the current contract outside the selected starter's renewal window.");
                press("Cancel Player Contract");
                yield return null;
                require(sidebar.gameObject.activeInHierarchy && !tacticMap.interactable && source.PendingFpsVeto(fixture) == null,
                    "Return to the same starter on the selected tactic map.");
                var edit = sidebar.GetComponentsInChildren<Button>().Single(b => b.name == "editBtn");
                CheckLabel(edit.transform, "Text", LegacyTitleGameSettings.Localize("编辑", "Edit"));
                TMPro.TMP_InputField Nickname() => button("Apply Player Identity")
                    .GetComponentInParent<LegacyOpeningPlayerEditView>().GetComponentsInChildren<TMPro.TMP_InputField>()
                    .Single(field => field.name == "NickNameInput");
                void CheckStarter(string nickname)
                {
                    require(edit.IsInteractable() && button("Apply Player Identity") == null &&
                        manager.gameObject.activeInHierarchy && !tacticMap.interactable &&
                        source.PendingFpsVeto(fixture) == null && source.GetFpsLineups(fixture).Player
                            .Select(member => member.Id).SequenceEqual(lineup) &&
                        source.PlayerTeam.Members[2].Draft.PlayerIdentity.Nickname == nickname,
                        "Keep the same lineup, tactic map and match stage after editing the starter.");
                    CheckLabel(sidebar, "Title/Text", nickname);
                    CheckLabel(button("FPS Starter Card 2").transform, "name/nickName", nickname);
                }

                ClickStandalone(edit);
                foreach (var step in Capture("LineupEditor")) yield return step;
                require(!edit.IsInteractable() && Nickname().text == oldName, "Open the selected starter in the original editor.");
                Nickname().text = "Discard7";
                press("Cancel Player Identity");
                yield return null;
                CheckStarter(oldName);
                ClickStandalone(edit);
                yield return null;
                require(Nickname().text == oldName, "Discard the cancelled draft.");
                string rename = LegacyTitleGameSettings.Localize("战术三号", "TacticThree");
                Nickname().text = rename;
                press("Apply Player Identity");
                foreach (var step in Capture("LineupEdited")) yield return step;
                CheckStarter(rename);
                press("FPS Overview Tab");
                yield return null;
                var overview = manager.parent.Find("FPS Overview/TeamMembers/Scroll View").GetComponent<ScrollRect>();
                CheckLabel(overview.content, "FPS Overview Starter 2/person/Name", rename);
                require(!sidebar.gameObject.activeInHierarchy, "Close the starter profile on the overview tab.");
                press("FPS Tactic Tab");
                // The tab reactivates the whole tactic sheet. GraphicRaycaster skips graphics not yet drawn.
                yield return null;
                CheckLabel(button("FPS Starter Card 2").transform, "name/nickName", rename);
                press("FPS Starter Card 2");
                yield return null;
                ClickStandalone(edit);
                yield return null;
                require(Nickname().text == rename, "Reopen the edited starter from tactics.");
                Nickname().text = oldName;
                press("Apply Player Identity");
                yield return null;
                CheckStarter(oldName);
                ClickStandalone(initialMap);
            }
            press("Fps Lineup Slot 0");
            yield return null;
            press("Fps Lineup Candidate 1");
            foreach (var step in Capture("Starter")) yield return step;
            for (int i = 0; i < starters.Count(); i++)
            {
                var row = button($"Fps Lineup Candidate {i}").transform;
                var nickname = row.Find("nickname").GetComponent<Text>();
                var role = (RectTransform)row.Find("position");
                require(nickname.cachedTextGenerator.characterCountVisible >= nickname.text.Length &&
                    nickname.cachedTextGenerator.lineCount == 1 &&
                    nickname.rectTransform.offsetMax.x + 10 <= role.offsetMin.x &&
                    nickname.rectTransform.localScale.x > .9f, $"Keep the nickname clear of the role in row {i}.");
            }
            var profile = home.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Lineup Profile");
            require(FpsContractAction(profile) == null, "Changing slots must not open a candidate's contract.");
            if (LegacyTitleGameSettings.English)
            {
                var captions = profile.GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
                require(new[] { "Potential", "Current rating", "Potential rating", "Condition", "Traits" }
                    .All(captions.Contains) && captions.All(s => !s.Any(c => c >= '一' && c <= '鿿')),
                    "The English FPS profile must localize all visible labels.");
            }
            foreach (string section in new[] { "status", "characteristic" })
            {
                var header = profile.GetComponentsInChildren<Transform>().Single(t =>
                    t.name == section && t.Find("Title") != null);
                CheckLabel(header, "Title");
            }
            require(source.GetFpsLineups(fixture).Player[0].Id == alternate, "Swap two starters.");
            press("Fps Lineup Candidate 1");
            require(source.GetFpsLineups(fixture).Player[0].Id == original, "Restore the original starter.");
            press("Btn_StartMatch");
            foreach (var step in Capture("Veto")) yield return step;

            Transform Cards() => transform.Find("FPS Map Draft/MapSelect/Content");
            var cards = Cards();
            Button Available() => cards.Cast<Transform>().Select(card => card.Find("btnBan").GetComponent<Button>())
                .FirstOrDefault(b => b.isActiveAndEnabled && b.IsInteractable());
            float deadline = Time.realtimeSinceStartup + 10;
            while (Available() == null && Time.realtimeSinceStartup < deadline) yield return null;
            foreach (var step in InspectVetoLineup(source, fixture, Capture, require)) yield return step;
            var ban = Available();
            require(ban != null, "The local club must be able to ban a map.");
            string banned = ban.transform.parent.name;
            ClickStandalone(ban);
            yield return null;
            press("Pause FPS Veto");
            foreach (var step in Capture("Paused")) yield return step;
            var veto = source.PendingFpsVeto(fixture);
            require(veto != null && veto.Turn > 0, "Return to preparation with a saved ban.");
            int turns = veto.Turn;
            press("Btn_StartMatch");
            yield return null;
            require(Cards().Find(banned + "/Ban").gameObject.activeInHierarchy && turns == veto.Turn,
                "Resuming must go directly to the same veto.");
            ClickStandalone(Cards().GetChild(0).Find("btnVS").GetComponent<Button>());
            foreach (var step in Capture("Comparison")) yield return step;
            var comparison = transform.Find("FPS Tactic Comparison");
            var attack = comparison.Find("Button_T").GetComponent<Button>();
            var defend = comparison.Find("Button_CT2").GetComponent<Button>();
            ClickStandalone(attack);
            ClickStandalone(defend);
            foreach (var step in Capture("VetoOtherSide")) yield return step;
            require(!attack.interactable && !defend.interactable && source.PendingFpsVeto(fixture).Turn == turns,
                "Review the reverse sides without advancing veto.");
            ClickStandalone(comparison.Find("Btn_Finish").GetComponent<Button>());
            yield return null;
            press("BtnPass");
            foreach (var step in Capture("Selection")) yield return step;
            require(Cards().Cast<Transform>().Count(c => c.Find("Ban").gameObject.activeInHierarchy) == 3,
                "A BO1 map selection requires exactly three bans.");
            press("Confirm FPS Maps and Prepare");
            foreach (var step in Capture("Locked")) yield return step;
            var picked = source.NextFpsSeriesMap(fixture);
            require(picked.HasValue, "Confirming a map must lock its order before entering the knife round.");
            press("Btn_StartMatch");
            yield return null;
            foreach (var step in InspectManagerMatchLoading(fixture, true, Capture, require)) yield return step;
            var knife = transform.Find("FPS Knife Round");
            var map = LegacyFpsBattlefield.AvailableMaps.Single(m => m.MapId == picked.Value);
            require(knife != null && transform.Find("Knife Arena/Battlefield").GetComponent<Image>().sprite ==
                Resources.Load<Sprite>(map.TextureResourcePath), "Show the locked map during the knife round.");
            yield return new WaitForSecondsRealtime(2.8f);
            foreach (var step in Capture("Knife")) yield return step;
            var play = knife.Find("ChooseSidePanel/Start").GetComponent<Button>();
            deadline = Time.realtimeSinceStartup + 30;
            while (!(play.isActiveAndEnabled && play.IsInteractable()) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in Capture("Sides")) yield return step;
            string openingTactic = null;
            foreach (var step in InspectDaggerComparison(knife, Capture, require, manual ? name => openingTactic = name : null))
                yield return step;
            ClickStandalone(play);
            deadline = Time.realtimeSinceStartup + 10;
            while (transform.Find("FPS Spectator") == null && Time.realtimeSinceStartup < deadline) yield return null;
            if (manual)
            {
                foreach (var step in Capture("OpeningPlan")) yield return step;
                var opening = transform.Find("FPS Spectator/FPS Round Tactics");
                require(opening != null && opening.GetComponentsInChildren<Button>().Any(row =>
                    row.name == openingTactic && row.transform.Find("select").gameObject.activeInHierarchy),
                    "Carry the specific knife-round choice through into the first-round plan.");
                ClickStandalone(opening.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                require(!opening || !opening.gameObject.activeSelf, "Start round 1 with the proposed plan.");
            }
            foreach (var step in Capture("Live")) yield return step;
            require(transform.Find("Knife Arena") == null &&
                transform.Find("FPS Spectator/Battlefield").GetComponent<Image>().sprite ==
                Resources.Load<Sprite>(map.TextureResourcePath), "The observer must run the confirmed map.");
            var live = transform.Find("FPS Spectator");
            CheckSpectatorNames(live, require);
            var field = live.Find("Battlefield");
            var slots = Enumerable.Range(0, 10).Select(i => field.Find($"Player {i / 5 + 1}-{i % 5 + 1}")).ToArray();
            bool Aiming(Transform slot) => slot.Find("Facing").gameObject.activeInHierarchy;
            deadline = Time.realtimeSinceStartup + 6f;
            while (!slots.Any(Aiming) && Time.realtimeSinceStartup < deadline) yield return null;
            require(slots.Any(Aiming), "The live round must show player headings.");
            foreach (var slot in slots)
            {
                var body = slot.Find("Body").GetComponent<Image>();
                var light = slot.Find("Facing").GetComponent<Image>();
                var digit = slot.Find("Number").GetComponent<Image>();
                require(!light.raycastTarget && !body.raycastTarget && !digit.raycastTarget &&
                    light.sprite.name == "fps_player_view" && slot.Find("Shadow").GetComponent<Image>().sprite.name == "fps_player_shadow" &&
                    (!Aiming(slot) || (body.rectTransform.rect.width > 41 && body.rectTransform.rect.width < 42 &&
                        Vector2.Dot(light.rectTransform.anchoredPosition.normalized, body.rectTransform.up) > .99f &&
                        Quaternion.Angle(digit.transform.localRotation, Quaternion.identity) < .01f)),
                    "Facing, shadow, digit or heading layer is wrong for " + slot.name);
            }
            var feed = live.Find("GameLogger/Scroll View/Viewport/Content/TextMeshPro Text").GetComponent<TMPro.TMP_Text>();
            foreach (var step in Capture("Headings")) yield return step;
            string verb = LegacyTitleGameSettings.Localize(" 使用了战术 ", " used tactic ");
            int Occurrences(string value) => feed.text.Split(new[] { value }, StringSplitOptions.None).Length - 1;
            if (manual)
            {
                var chosen = LegacyOpeningFpsTactics.ForMap(picked.Value).Single(option => $"Tactic {option.Id}" == openingTactic);
                require(Occurrences(LegacyOpeningFpsRoundTacticsView.TacticLabel(chosen.Name, false)) == 1,
                    "The first-round feed must name the chosen opening tactic exactly once.");
            }
            require(feed.richText && feed.spriteAsset != null && feed.spriteAsset.spriteCharacterTable.Count == 42 &&
                Occurrences(verb) == (manual ? 1 : 2) &&
                feed.text.Contains("<color=#22a9ff>") && feed.text.Contains("<color=#ff4b2d>"),
                "The opening feed must report each automatic tactic once, using the current CT and T colors.");
            // TMP overwrites its parsed sprite count with a zero field after layout.
            // Check the actual atlas quad emitted by the opening transfer instead.
            bool DrawnWeapon(TMPro.TMP_CharacterInfo entry)
            {
                if (entry.elementType != TMPro.TMP_TextElementType.Sprite || !entry.isVisible)
                    return false;
                var mesh = feed.textInfo.meshInfo[entry.materialReferenceIndex];
                int vertex = entry.vertexIndex;
                return mesh.material.mainTexture == feed.spriteAsset.spriteSheet && vertex + 3 < mesh.vertexCount &&
                    mesh.colors32[vertex].a > 0 && mesh.vertices[vertex + 2].x > mesh.vertices[vertex].x &&
                    mesh.vertices[vertex + 2].y > mesh.vertices[vertex].y;
            }
            require(feed.textInfo.characterInfo.Take(feed.textInfo.characterCount).Any(DrawnWeapon),
                "The opening transfer in this match must show a visible weapon sprite.");
            var call = live.Find("Btn_Setting").GetComponent<Button>();
            var hint = call.transform.Find("SettingDesc").GetComponent<Text>();
            require(!hint.gameObject.activeSelf, "No pending instruction on a new map.");
            var openingBalances = new int[5];
            foreach (var step in InspectOpeningReceipt(live, openingBalances, Capture, require)) yield return step;
            ClickStandalone(call);
            yield return null;
            var tacticsPanel = live.Find("FPS Round Tactics");
            void Plan(string path) => ClickStandalone(tacticsPanel.Find(path).GetComponent<Button>());
            InspectFpsBuyHint(tacticsPanel, "Auto", "自动选择", "Choose a buy plan", require, selected: true);
            InspectFpsBuyHint(tacticsPanel, "ECO", "为下局长枪留钱", "Save for a full buy", require);
            InspectFpsBuyHint(tacticsPanel, "ForceBuy", "尽量起枪", "Prioritize guns", require);
            InspectFpsBuyHint(tacticsPanel, "FullBuy", "全甲", "full armor", require);
            var buyHint = InspectFpsBuyHint(tacticsPanel, "HalfForceBuy", "半甲", "Kevlar vests", require, leaveOpen: true);
            Plan("BuyTendency_Setting/HalfForceBuy");
            require(!buyHint.activeSelf, "Click through the hint to choose a half buy.");
            InspectFpsBuyHint(tacticsPanel, "HalfForceBuy", "手枪、半甲和投掷物", "pistols, Kevlar vests and grenades",
                require, selected: true, leaveOpen: true);
            foreach (var step in Capture("BuyHint")) yield return step;
            InspectFpsBuyHint(tacticsPanel, "Custom", "若有下一局", "if play continues", require, leaveOpen: true);
            Plan("BuyTendency_Setting/Custom");
            require(!buyHint.activeSelf, "Queuing the shop clears the previous instruction.");
            foreach (var step in Capture("Queue")) yield return step;
            InspectFpsBuyHint(tacticsPanel, "Custom", "取消", "Cancel the scheduled", require, leaveOpen: true);
            Plan("Btn_Finish");
            require(!buyHint || !buyHint.activeSelf, "Remove the hint when the tactical pause closes.");
            foreach (var step in Capture("Queued")) yield return step;
            require(hint.gameObject.activeInHierarchy && hint.text.Contains(LegacyTitleGameSettings.Localize("第 2 回合", "Round 2")) &&
                hint.text.Contains(LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(LegacyFpsBuyMode.HalfForceBuy)) &&
                hint.text.Contains(LegacyTitleGameSettings.Localize("打开商店", "Shop")), "The confirmed plan and reservation must coexist.");
            var beforeCancel = hint.text;
            ClickStandalone(call);
            yield return null;
            tacticsPanel = live.Find("FPS Round Tactics");
            Plan("BuyTendency_Setting/Custom");
            Plan("Btn_Back");
            yield return null;
            require(hint.text == beforeCancel && hint.gameObject.activeInHierarchy, "Cancel must keep the existing order.");
            var speed = live.Find("GameController/Btn_PlaySpeed").GetComponent<Button>();
            var grid = new LegacyFpsBattlefield(picked.Value);
            float pitch = ((RectTransform)field).rect.width / grid.Width;
            bool InMotion(int index)
            {
                var slot = slots[index];
                if (home.ObservedFpsFrame?.Players[index].IsInCombat != true || !slot.Find("Number").gameObject.activeSelf)
                    return false;
                float x = ((RectTransform)slot).anchoredPosition.x + ((RectTransform)field).rect.width * .5f;
                float dx = x - Mathf.Round(x / pitch) * pitch;
                return dx > 1f && dx < 3.29f;
            }
            bool Fallen(Transform slot) => !slot.Find("Number").gameObject.activeSelf &&
                slot.Find("Body").gameObject.activeSelf && !slot.GetComponent<Image>().raycastTarget;
            bool moved = false, fallen = false, pausedAtWin = false;
            var winner = live.Find("Tip/Tips/Panel/Text").GetComponent<Text>();
            var toggle = live.Find("GameController/Btn_Play").GetComponent<Button>();
            for (int i = 0; i < 3; i++) ClickStandalone(speed);
            deadline = Time.realtimeSinceStartup + 50;
            while (live.Find("FPS Custom Equipment") == null && Time.realtimeSinceStartup < deadline)
            {
                if (!pausedAtWin && winner.isActiveAndEnabled)
                {
                    pausedAtWin = true;
                    require(toggle.IsInteractable() && !speed.IsInteractable() && !call.IsInteractable() &&
                        !live.Find("Btn_Finish").GetComponent<Button>().IsInteractable(),
                        "Only playback can change the transition to the queued shop.");
                    ClickStandalone(toggle);
                    var opponent = live.Find("Player 2-1").GetComponent<Button>();
                    ClickStandalone(opponent);
                    yield return new WaitForSecondsRealtime(1.1f);
                    require(winner.isActiveAndEnabled && !winner.raycastTarget && toggle.image.sprite.name == "btn_play" &&
                        live.Find("Player 2-1/selected").gameObject.activeSelf && hint.text == beforeCancel &&
                        live.Find("FPS Round Review") == null && live.Find("FPS Custom Equipment") == null,
                        "Pause the deciding play at X4 and inspect a player without consuming the reservation.");
                    foreach (var step in Capture("DecidingPlay")) yield return step;
                    ClickStandalone(opponent);
                    ClickStandalone(toggle);
                }
                if (!moved && Enumerable.Range(0, slots.Length).Any(InMotion))
                {
                    moved = true;
                    foreach (var step in Capture("Combat")) yield return step;
                }
                if (!fallen && slots.Any(Fallen))
                {
                    fallen = true;
                    foreach (var step in Capture("Fallen")) yield return step;
                }
                yield return null;
            }
            require(moved && fallen && pausedAtWin, "See combat, a fallen marker and the winning play before the next shop.");
            foreach (var step in Capture("Shop")) yield return step;
            var shop = live.Find("FPS Custom Equipment");
            require(shop != null && shop.gameObject.activeInHierarchy && !speed.IsInteractable() &&
                !call.transform.Find("Text").GetComponent<Text>().text.Contains(LegacyTitleGameSettings.Localize("已预约", "queued")),
                "A confirmed reservation must open the shop once the first round settles.");
            foreach (var step in InspectEquipmentShop(shop, Capture, require)) yield return step;
            ClickStandalone(shop.Find("Panel/Back to tactics").GetComponent<Button>());
            foreach (var step in Capture("Settled")) yield return step;
            tacticsPanel = live.Find("FPS Round Tactics");
            require(tacticsPanel.gameObject.activeInHierarchy && !tacticsPanel.Find("BuyTendency_Setting/HalfForceBuy")
                .GetComponent<Button>().interactable, "Keep the pending economy order on return from the shop.");
            buyHint = InspectFpsBuyHint(tacticsPanel, "Custom", "分配枪械", "assign weapons", require, leaveOpen: true);
            Plan("BuyTendency_Setting/Custom");
            yield return null;
            var equipment = live.Find("FPS Custom Equipment/Panel");
            var thirdBuyer = equipment.Find("Player/Player3").GetComponent<Button>();
            require(thirdBuyer.IsInteractable(), "Open the shop with a different buyer than player three.");
            ClickStandalone(thirdBuyer);
            require(!thirdBuyer.interactable && !buyHint.activeSelf, "Switching buyers must leave the tactics hint hidden.");
            ClickStandalone(equipment.Find("Back to tactics").GetComponent<Button>());
            yield return null;
            require(!buyHint.activeSelf && tacticsPanel.gameObject.activeInHierarchy &&
                !tacticsPanel.Find("BuyTendency_Setting/HalfForceBuy").GetComponent<Button>().interactable,
                "Returning from a different buyer must restore the plan without a stale hint.");
            foreach (var step in InspectLastRoundOrders(live, tacticsPanel, openingBalances, Capture, require)) yield return step;
            foreach (var step in ConfirmEquipmentOrder(live, live.Find("FPS Round Tactics"), Capture, require)) yield return step;
            Debug.Log($"Standalone FPS fixture passed: {day:yyyy-MM-dd}, {banned} banned, veto resumed after {turns}, {map.Name} live.");
        }
    }
}
#endif
