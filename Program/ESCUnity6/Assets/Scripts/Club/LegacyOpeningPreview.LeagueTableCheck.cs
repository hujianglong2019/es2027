#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Reflection;
using Relations = ESportsClub.Club.LegacyOpeningTeamRelations;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectMailMemberLeague(string profileClose, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, string stage)
        {
            var link = button("Open Team Member League");
            var close = button(profileClose);
            int division = league.GetEnrolledLeagueId(home.CurrentDate);
            string caption = league.GetDomesticLeagueName(division);
            require(link != null && link.IsInteractable() &&
                link.GetComponent<TMPro.TMP_Text>().text == caption, "Use the current division on a profile opened from mail.");
            var profileScroll = link.GetComponentInParent<ScrollRect>();
            float before = profileScroll.verticalNormalizedPosition;
            ClickStandalone(link);
            yield return null;
            var back = button("Close Team Member League");
            require(back != null && back.IsInteractable() && !link.IsInteractable() && !close.IsInteractable() &&
                home.GetComponentsInChildren<Text>().Single(text => text.name == "Player League Title").text ==
                    league.LeagueOptions.Single(option => option.Id == division).Abbreviation,
                "The letter profile must open only its active league and stay blocked behind it.");
            press("Competition Schedule");
            foreach (var step in capture(stage)) yield return step;
            ClickStandalone(back);
            yield return null;
            require(close.IsInteractable() && link.IsInteractable() && button("Close Team Member League") == null &&
                Mathf.Abs(profileScroll.verticalNormalizedPosition - before) < .01f, "Return to the same member before closing the letter.");
        }

        private static IEnumerable PrepareFinalTable(LegacyOpeningLeague source, int rank, Action<bool, string> require)
        {
            // As in the season calendar check, control only our regular-season results.
            var fixtures = rank == 11 ? source.GetNextSeasonFixtures(source.NextSeasonStartDate) : source.RegularFixtures;
            var dates = fixtures.Select(match => match.Date.Date).Distinct().OrderBy(day => day).ToArray();
            var close = dates[^1].AddDays(1);
            source.SettleDueAiReserveDeals(close);
            source.AdvanceAiMatchesThrough(close);
            var leaders = source.GetStandings(close).Rows.Where(row => !row.IsPlayer).OrderByDescending(row => row.Wins).ToArray();
            int[] losses = rank == 1 ? new int[leaders.Length] : null;
            // The promoted side must finish above exactly one opponent in the second split.
            for (int wins = leaders[^1].Wins; rank == 11 && wins <= leaders[0].Wins; wins++)
            {
                var allocate = new int[leaders.Length];
                for (int i = 0; i < leaders.Length - 1; i++)
                    allocate[i] = Math.Max(0, wins + 1 - leaders[i].Wins);
                int remaining = dates.Length - wins - allocate.Sum();
                if (remaining < 0 || allocate.Any(count => count > 2)) continue;
                for (int i = 0; i < leaders.Length - 1; i++)
                {
                    int extra = Math.Min(remaining, 2 - allocate[i]);
                    allocate[i] += extra;
                    remaining -= extra;
                }
                if (remaining != 0) continue;
                losses = allocate;
                break;
            }
            for (int wins = leaders[0].Wins + 1; rank == 2 && wins >= leaders[0].Wins; wins--)
            {
                int remaining = dates.Length - wins;
                var allocate = new int[leaders.Length];
                for (int i = 0; i < leaders.Length; i++)
                {
                    allocate[i] = Math.Min(remaining, i == 0 ? 2 : Math.Min(2, wins - leaders[i].Wins));
                    remaining -= allocate[i];
                }
                if (remaining != 0 || leaders[0].Wins + allocate[0] <= wins) continue;
                losses = allocate;
                break;
            }
            require(losses != null, $"Find a valid finish at rank {rank}.");
            foreach (var day in dates)
            {
                var fixture = source.GetScheduledPlayerFixtures(day).First();
                int at = Array.FindIndex(leaders, other => other.TeamId == fixture.Team2Id);
                bool win = losses[at] == 0;
                if (!win) losses[at]--;
                RecordTableGame(source, fixture, win, require);
                yield return null;
            }
            require(source.GetStandings(close).Rows.Single(row => row.IsPlayer).Rank == rank, "Finish at the required rank.");
            if (rank != 1) yield break;
            foreach (var member in source.PlayerTeam.Members)
            {
                var market = source.ContractMarket;
                if (market.ContractAt(member, close).RenewalWindowStart > close || market.PendingContract(member, close) != null)
                    continue;
                require(new[] { 3, 2, 1, 0 }.Any(length => market.TryRenew(member, close,
                    new LegacyOpeningRecruitment.Choice(3, length, 2, 0, 2, true, 2), true)),
                    "Renew a promoted starter before advancing to summer.");
            }
        }

        private static void InspectChampionMood(LegacyOpeningLeague source, Action<bool, string> require)
        {
            var prior = new DateTime(2017, 6, 1);
            var delivery = prior.AddDays(1);
            var snapshot = source.CaptureCheckpoint(prior);
            // This fixture plays only the league games. Start daily concern checks on the report date.
            snapshot.teamRelations.throughTicks = prior.Ticks;
            var state = snapshot.Restore().League;
            state.AdvancePromotionThrough(prior);
            state.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSeasonResultTeam, false);
            var result = state.CreateTeamSeasonMail(delivery);
            require(result is { rank: 1, promoted: true } && !state.CreateTeamSeasonMail(prior).HasValue &&
                state.TeamRelations.Capture().players.All(p => p.promotionMoodUntilTicks == 0),
                "The champion advances before the separate day-two team result takes effect.");

            // The controlled 17729 spring season selects the first MOBA or third FPS starter.
            int id = state.PlayerTeam.Members[source.GameType == LegacyOpeningConfig.Game.FPS ? 2 : 0].Id;
            state.AdvanceLeagueResultMail(delivery);
            state.TeamRelations.AdvanceThrough(delivery);
            var winners = state.TeamRelations.Capture().players.Where(p => p.promotionMoodUntilTicks != 0).ToArray();
            require(!state.LeagueResultMail.VisibleTeamSeasons(delivery).Any() &&
                winners.Length == 1 && winners[0].memberId == id && winners[0].promotionMoodUntilTicks == delivery.AddDays(7).Ticks &&
                state.GetPlayerCardEmotion(id).Mood == Relations.EmotionState.Excited &&
                state.TeamRelations.MatchMoodSummary(id).Contains(LegacyTitleGameSettings.Localize("联赛晋级", "Promotion")),
                "A filtered 903 must still grant the seven-day promotion mood to the selected player.");

            var restored = ReloadTeam(state, delivery);
            restored.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSeasonResultTeam, true);
            var before = JsonUtility.ToJson(restored.TeamRelations.Capture());
            restored.AdvanceLeagueResultMail(delivery);
            restored.AdvanceLeagueResultMail(delivery);
            require(before == JsonUtility.ToJson(restored.TeamRelations.Capture()) &&
                restored.LeagueResultMail.VisibleTeamSeasons(delivery).Single().Data.promoted,
                "Redelivering the same report after a reload must not reroll player moods.");
            restored.TeamRelations.AdvanceThrough(delivery.AddDays(6));
            require(restored.GetPlayerCardEmotion(id).Mood == Relations.EmotionState.Excited,
                "Promotion excitement lasts through the seventh day.");
            restored.TeamRelations.AdvanceThrough(delivery.AddDays(7));
            require(restored.GetPlayerCardEmotion(id).Mood == Relations.EmotionState.Calm &&
                restored.TeamRelations.MatchMoodSummary(id).Length == 0, "The promotion effect must expire independently.");

            foreach (bool waiting in new[] { false, true })
            {
                var conditions = new Relations(state, snapshot.gameSeed);
                conditions.Restore(new Relations.Saved
                {
                    throughTicks = delivery.Ticks, nextId = 1, salaryConcerns = new[] { new Relations.SalaryConcern
                    {
                        memberId = id, demand = 1, complainedTicks = prior.Ticks, cooldownTicks = prior.Ticks,
                        waitingTicks = waiting ? prior.AddDays(60).Ticks : 0
                    } }
                }, delivery);
                conditions.ApplyPromotionMood(result.Value.season, delivery);
                var expiry = conditions.Capture().players.SingleOrDefault(p => p.memberId == id).promotionMoodUntilTicks;
                require(expiry == (waiting ? delivery.AddDays(3).Ticks : 0),
                    "Unsettled complaints block excitement and a waiting promise halves seven days to three.");
            }
        }

        private static void RecordTableGame(LegacyOpeningLeague source, LegacyOpeningLeague.PlayerFixture fixture,
            bool win, Action<bool, string> require)
        {
            if (source.GameType == LegacyOpeningConfig.Game.FPS)
                require(source.TryRecordFpsMatch(fixture, 1729, win ? 16 : 9, win ? 9 : 16,
                    source.NextFpsSeriesMap(fixture) ?? LegacyOpeningLeague.OriginalFpsTrainMapId), "Complete the FPS fixture.");
            else
            {
                var draft = source.CreateDueMobaDraft(fixture.Date.Date, _ => false);
                draft.PassRemainingTurns();
                var random = new System.Random(fixture.Team2Id);
                while (!draft.IsComplete) draft.AdvanceAutomatic(random);
                var clock = new LegacyMobaMatchClock(false);
                clock.BeginTick(!win, win, 0, 0);
                require(source.TryRecordMobaResult(draft.CreateMatchInput(1), clock, default, default), "Complete the MOBA fixture.");
            }
        }

        private IEnumerable InspectPromotion(Action<string> press,
            Func<string, IEnumerable> capture, Action<bool, string> require, Transform page,
            LegacyOpeningStandings table, string name)
        {
            var match = league.GetDuePlayerFixture(home.CurrentDate, _ => false);
            int rank = table.Rows.Single(row => row.IsPlayer).Rank;
            bool defending = rank == 11;
            require(match is { IsPromotionPlayoff: true } && match.IsRelegationPlayoff == defending &&
                table.SettledMatches == table.DueMatches, "Open the right playoff after the final round.");
            var card = page.Find($"Home/TeamRank/Rank/Viewport/Content/Standing {rank}/clubicon/Team").GetComponent<Text>();
            bool Readable(Text text) => text.cachedTextGenerator.characterCountVisible >= text.text.Length;
            bool visible = card.text == name && Readable(card);
            press("Previous League Round");
            yield return null;
            press("Next League Round");
            foreach (var step in capture("LastRound")) yield return step;
            var side = page.GetComponentsInChildren<Text>().Single(t => (t.name is "First Club" or "Second Club") && t.text == name);
            visible &= Readable(side);
            var regularScore = side.transform.parent.Find("Round Score").GetComponent<Text>();
            require(regularScore.text.EndsWith("1-0", StringComparison.Ordinal) ||
                regularScore.text.EndsWith("0-1", StringComparison.Ordinal),
                "The final regular round must use game wins, not round totals: " + regularScore.text);
            press("Competition Schedule");
            foreach (var step in capture("Schedule")) yield return step;
            var select = page.Find("Schedule/Dropdown_phase").GetComponent<Dropdown>();
            ClickStandalone(select);
            yield return new WaitForSecondsRealtime(.25f);
            require(select.options.Count == (defending ? 3 : 2), "Offer the appropriate postseason phases.");
            ClickStandalone(select.GetComponentsInChildren<Toggle>().Where(t => t.name.StartsWith("Item ")).ElementAt(defending ? 2 : 1));
            yield return new WaitForSecondsRealtime(.25f);
            foreach (var step in capture(defending ? "Relegation" : "Promotion")) yield return step;
            var game = page.Find("Schedule/Scroll View").GetComponent<ScrollRect>().content.Find("League Fixture 1");
            var upper = game.Find("Team/teamname").GetComponent<Text>();
            var lower = game.Find("Team2/teamname").GetComponent<Text>();
            var rival = league.GetMatchTeam(match.Team2Id).Name;
            require(upper.text == (defending ? name : rival) && lower.text == (defending ? rival : name) &&
                game.Find("VS/score").GetComponent<Text>().text == "–", "Show the actual opponent in the defending slot before play.");
            require(visible && Readable(upper) && Readable(lower), "All three views must show the full club name.");
            press("Competition Home");
            yield return null;
            press("Toggle Standings");
            yield return null;
            press("Close Schedule");
            yield return null;
            require(league.GetDuePlayerFixture(home.CurrentDate, _ => false)?.MatchId == match.MatchId &&
                league.GetStandings(home.CurrentDate).Rows.Single(row => row.IsPlayer).Rank == rank,
                "Reading the final table cannot play the pending match.");
        }

        private IEnumerable InspectRivalFinals(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            // Only the fixture may settle games. Opening a player cannot simulate any outstanding rounds.
            league.AdvancePromotionThrough(day);
            var local = league.LeagueOptions.Single(option => option.Level == 3);
            var foreign = league.TransferDivisions().First(item => item.Level == 4 &&
                !league.LeagueOptions.Any(option => option.Id == item.LeagueId));
            var overseas = league.GetWorldTopDivisionStandings(foreign.LeagueId, day);
            require(overseas.SettledMatches > 0 && !league.ContractMarket.WindowOpen(day), "Finish the spring leagues.");
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>()
                .Single(n => n.name == "scouting").GetComponentInChildren<Button>());
            yield return null;
            press("Open Listed Transfers");
            yield return null;
            press("All Transfer Players");
            yield return null;
            foreach (var id in new[] { local.Id, foreign.LeagueId })
            {
                var current = league.GetTransferDivision(id, day);
                require(current.Table.SettledMatches == current.Fixtures.Count && current.Table.SettledMatches > 0,
                    $"Missing stored results in {id}: {current.Table.SettledMatches}/{current.Fixtures.Count}");
                var player = current.Teams[0].Members[0];
                league.ContractMarket.ToggleFollow(player.Id);
                press("Toggle Followed Listings");
                yield return null;
                press("Registered Rival");
                yield return null;
                foreach (var step in InspectRivalLeague(current, player, id == local.Id ? "Higher" : "Overseas",
                    press, button, capture, require)) yield return step;
                press("Close Listed Profile");
                yield return null;
                league.ContractMarket.ToggleFollow(player.Id);
                press("Toggle Followed Listings");
                yield return null;
            }
            press("Dismiss Contract Market");
            yield return null;
            if (button("Close Free Market") != null) press("Close Free Market");
            yield return null;
        }

        private IEnumerable InspectDecidedPromotion(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, bool defending)
        {
            var initial = league;
            var day = home.CurrentDate;
            int current = initial.GetEnrolledLeagueId(day);
            bool en = LegacyTitleGameSettings.English;
            foreach (bool won in new[] { true, false })
            {
                Destroy(home.gameObject);
                yield return null;
                var branch = ReloadTeam(initial, day);
                var fixture = branch.GetDuePlayerFixture(day, _ => false);
                bool fps = branch.GameType == LegacyOpeningConfig.Game.FPS;
                int best = fixture.BestOf;
                if (fps && best > 1)
                    require(branch.TrySetFpsSeriesMaps(fixture, Enumerable.Range(1, best).ToArray()), "Choose the playoff maps.");
                for (int i = 0; i < best; i++)
                    RecordTableGame(branch, fixture, (i % 2 == 0) == won, require);
                if (fps && best == 1)
                    require(LegacyOpeningScheduleView.FixtureScoreOrTime(branch, fixture) == (won ? "16-9" : "9-16"),
                        "Calendar details still show the round score for a single FPS map.");
                league = ReloadTeam(branch, day);
                var entry = defending ? league.GetWinterMembership(day) : league.GetNextSeasonMembership(day);
                require(entry.HasValue && (entry.Value.LeagueId == current) == (defending == won),
                    "The result must award the right division after a reload.");
                if (!defending && won)
                {
                    var reportDay = day.AddDays(2);
                    branch.AdvanceLeagueResultMail(reportDay);
                    require(branch.LeagueResultMail.VisibleTeamSeasons(reportDay).Single().Data is { rank: 2, promoted: true } &&
                        branch.TeamRelations.Capture().players.All(p => p.promotionMoodUntilTicks == 0),
                        "A runner-up winning the promotion playoff does not receive champion excitement.");
                }
                home = Instantiate(homePrefab, transform, false);
                home.Show(league, day);
                RefreshFacilityRooms();
                yield return null;
                if (button("Close Mailbox") != null) press("Close Mailbox");
                yield return null;
                ClickStandalone((Button)typeof(LegacyOpeningHomeView).GetField("dateButton",
                    BindingFlags.NonPublic | BindingFlags.Instance).GetValue(home));
                string tag = won ? "Won" : "Lost";
                foreach (var step in capture(tag)) yield return step;
                var page = home.transform.Find("Club Schedule/Schedule Panel/League Standings");
                var result = page.Find("Regular Season Result").GetComponent<Text>();
                string expected = defending
                    ? en ? won ? "Avoided relegation" : "Relegated" : won ? "保级成功" : "降级"
                    : en ? won ? "Promoted" : "Missed promotion" : won ? "晋级成功" : "未能晋级";
                int high = best / 2 + 1;
                int low = best / 2;
                string Score(bool firstWon) => firstWon ? $"{high}-{low}" : $"{low}-{high}";
                require(result.gameObject.activeInHierarchy && result.text.Contains(expected) &&
                    result.text.Contains("(" + Score(won) + ")") && result.cachedTextGenerator.characterCountVisible >= result.text.Length,
                    "The summary must show the outcome and player-first score: " + result.text);
                press("Competition Schedule");
                yield return null;
                var select = page.Find("Schedule/Dropdown_phase").GetComponent<Dropdown>();
                ClickStandalone(select);
                yield return new WaitForSecondsRealtime(.25f);
                ClickStandalone(select.GetComponentsInChildren<Toggle>().Where(t => t.name.StartsWith("Item "))
                    .ElementAt(defending ? 2 : 1));
                yield return new WaitForSecondsRealtime(.25f);
                foreach (var step in capture(tag + "Schedule")) yield return step;
                var score = page.Find("Schedule/Scroll View").GetComponent<ScrollRect>().content
                    .Find("League Fixture 1/VS/score").GetComponent<Text>();
                require(score.text == Score(won == defending), "The upper division must stay on the left: " + score.text);
                press("Competition Home");
                yield return null;
                require(result.text.Contains(expected) && league.GetDuePlayerFixture(day, _ => false)?.IsPromotionPlayoff != true,
                    "Returning to the summary must keep the settled result.");
            }
        }

        private IEnumerable InspectClubLink(Graphic name, int teamId, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, string screen = null,
            LegacyOpeningMailbox mail = null)
        {
            bool own = teamId == league.PlayerTeam.Id;
            var team = league.GetMatchTeam(teamId);
            string first = (own ? league.AllPlayerMembers.First() : league.GetAiRosterOn(team, home.CurrentDate).Members[0])
                .Draft.PlayerIdentity.Nickname;
            string Caption() => name is Text label ? label.text : ((TMPro.TMP_Text)name).text;
            var sourceClose = button("Close Team Home");
            // Renewal from the free market keeps the previous scouting view behind
            // LegacyOpeningTransferWindow.Cover. It must stay completely inaccessible.
            var previousOffer = button("Review Rival Offer");
            require(Caption() == team.Name && name.raycastTarget, "Use the club name link on the selected row.");
            ClickStandalone(name.GetComponent<Button>());
            foreach (var step in capture(screen ?? (own ? "DigestCurrentTeam" : "RankedOpponent"))) yield return step;
            var title = home.GetComponentsInChildren<Text>().Single(text => text.name == "Team Home Title");
            bool hidden = mail == null ? !name.gameObject.activeInHierarchy :
                mail.isActiveAndEnabled && home.BlurFacility && home.HasOpenPanel &&
                mail.GetComponent<CanvasGroup>() is { alpha: 0f, interactable: false, blocksRaycasts: false } &&
                !name.GetComponent<Button>().IsInteractable();
            require(hidden && button("Competition Home") == null &&
                title.text.Contains(LegacyTitleGameSettings.FormatDate(home.CurrentDate)) &&
                button("Team Member 0").transform.Find("person/nickname").GetComponent<Text>().text == first,
                "The linked team must show today's roster and date in place of the source panel.");
            press("Team Member 0");
            yield return null;
            var player = own ? button("Close Cup Member").transform.parent.Find("Title/Text").GetComponent<Text>()
                : home.GetComponentsInChildren<Text>().Single(text => text.name == "Listed Name");
            if (screen != null)
                foreach (var step in capture(screen + "Player")) yield return step;
            require(player.text == first, $"The selected club's first player must be {first}, found {player.text}.");
            var offers = home.GetComponentsInChildren<Button>().Where(item => item.name == "Review Rival Offer");
            require(offers.All(item => item == previousOffer && !item.IsInteractable() &&
                item.GetComponentsInParent<CanvasGroup>().Any(group =>
                    group.alpha == 0f && !group.interactable && !group.blocksRaycasts)),
                "A linked profile must never expose a rival negotiation or uncover the previous scouting view.");
            press(own ? "Close Cup Member" : "Close Rival Member");
            yield return null;
            press("Close Team Home");
            yield return null;
            require(name.isActiveAndEnabled && Caption() == team.Name && button("Close Team Home") == sourceClose,
                "Closing the club must restore the same source row.");
        }

        private IEnumerable InspectSeasonDigest(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var delivery = home.CurrentDate.AddDays(1);
            foreach (var step in InspectDigestMail(delivery, false, press, button, capture, require)) yield return step;

            // The controlled table above deliberately has no player statistics. Use a separate season
            // with native scorecards for all 22 rounds, as in ValidateLeagueSeasonMail.
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, gameSeed: 17729, unitySeed: 38467);
            source.SelectLeague(config.LeagueId);
            source.ManagerTutorial.SetEnabled(false);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueRoundResult, false);
            source.ConfirmTeam();
            var end = delivery.AddDays(-1);
            var first = source.RegularFixtures.Min(item => item.Date.Date);
            foreach (var step in RecordTeamLineups(source, end, require, from: first)) yield return step;
            source.AdvancePromotionThrough(end);
            if (source.GetDuePlayerFixture(end, _ => false) is { IsPromotionPlayoff: true } playoff)
                for (int i = 0; i <= playoff.BestOf / 2; i++)
                    RecordTableGame(source, playoff, true, require);
            league = source;
            foreach (var step in InspectDigestMail(delivery, true, press, button, capture, require)) yield return step;
        }

        private IEnumerable InspectDigestMail(DateTime delivery, bool honors, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            // Follow the completed spring playoff into its next-day 902 letter after a reload.
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSeasonResult, true);
            league.AdvanceLeagueResultMail(delivery);
            league = ReloadTeam(league, delivery);
            Destroy(home.gameObject);
            yield return null;
            home = Instantiate(homePrefab, transform, false);
            home.Show(league, delivery);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") == null)
            {
                ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email")
                    .GetComponentInChildren<Button>());
                yield return null;
            }
            string subject = LegacyTitleGameSettings.Localize("赛季总结", "Season summary");
            var mail = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                item.Row != null && item.Row.gameObject.activeInHierarchy && item.Subject == subject);
            ScrollTo(mail.Row);
            yield return null;
            ClickStandalone(mail.Row.GetComponent<Button>());
            yield return null;
            var link = button("Open Season League Details");
            var scroll = link.GetComponentInParent<ScrollRect>();
            var body = scroll.content;
            var data = league.LeagueResultMail.VisibleSeasons(delivery).Single(item => item.Day == delivery).Data;
            int unread = league.UnreadMailCount;
            long balance = league.Balance;
            bool Returned(float y) => mail.Read && scroll.content == body && body.gameObject.activeInHierarchy &&
                Mathf.Abs(scroll.verticalNormalizedPosition - y) < .01f && league.UnreadMailCount == unread && league.Balance == balance;
            var stars = body.Find("SeasonStars/bg");
            var best = body.Find("bestof5/bg");
            if (honors)
            {
                require(data.bestFive is { Length: 5 }, "A complete native season must have five recorded winners.");
                var winners = new[] { data.killLeader, data.assistLeader }.Concat(data.bestFive).ToArray();
                var names = new[] { stars.Find("P1/Head"), stars.Find("P1 (1)/Head") }
                    .Concat(Enumerable.Range(0, 5).Select(i => best.Find(i.ToString())))
                    .Select(head => head.GetComponentInChildren<TMPro.TMP_Text>()).ToArray();
                // The margin has no text or portrait. A wheel notch must still scroll the real paper.
                var viewport = scroll.viewport;
                var wheel = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(null,
                        viewport.TransformPoint(viewport.rect.center + Vector2.left * (viewport.rect.width * .46f))),
                    scrollDelta = Vector2.down
                };
                var wheelHits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(wheel, wheelHits);
                float top = body.anchoredPosition.y;
                require(wheelHits.Count > 0 && ExecuteEvents.ExecuteHierarchy(wheelHits[0].gameObject, wheel,
                    ExecuteEvents.scrollHandler) == scroll.gameObject, "Wheel over the empty margin must reach the season paper.");
                yield return null;
                var bar = scroll.verticalScrollbar;
                require(Mathf.Abs(body.anchoredPosition.y - top - 50f) < 1f &&
                    bar != null && bar.gameObject.activeInHierarchy && bar.value > 0f && bar.value < 1f,
                    "Move by one original UIEmail step and update its scrollbar.");
                foreach (var step in DragThumb(true)) yield return step;
                require(Returned(0f), "The original scrollbar must reveal the report without changing the mail.");
                foreach (var step in capture("DigestReport")) yield return step;
                foreach (var step in DragThumb(false)) yield return step;
                require(Returned(1f), "Return to the promotion section with the same record.");
                foreach (bool down in new[] { true, false })
                {
                    var rail = (RectTransform)bar.transform;
                    var point = RectTransformUtility.WorldToScreenPoint(bar.GetComponentInParent<Canvas>().worldCamera,
                        rail.TransformPoint(rail.rect.center + new Vector2(down ? -8 : 8, rail.rect.height * (down ? -.45f : .45f))));
                    var pointer = new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Left, position = point, pressPosition = point };
                    float target = down ? 0f : 1f;
                    for (int hit = 0; hit < 2 && !Returned(target); hit++)
                    {
                        float priorValue = bar.value;
                        EventSystem.current.RaycastAll(pointer, wheelHits);
                        require(wheelHits.Count > 0 && wheelHits[0].gameObject == bar.gameObject, "Hit the clear part of the rail.");
                        pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = wheelHits[0];
                        ExecuteEvents.Execute(bar.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                        yield return null;
                        ExecuteEvents.Execute(bar.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                        yield return null;
                        require(down ? bar.value < priorValue : bar.value > priorValue, "Page the digest in the requested direction.");
                    }
                    require(Returned(target), "Page to either end of the digest without activating a link.");
                    foreach (var step in capture(down ? "DigestPageDown" : "DigestPageUp")) yield return step;
                }

                IEnumerable DragThumb(bool down)
                {
                    var art = bar.targetGraphic.rectTransform;
                    var track = (RectTransform)bar.handleRect.parent;
                    var camera = bar.GetComponentInParent<Canvas>().worldCamera;
                    // Press beside the visible thumb and off its vertical centre on each side.
                    var start = RectTransformUtility.WorldToScreenPoint(camera, art.TransformPoint(
                        art.rect.center + new Vector2(-9, art.rect.height * .2f) * (down ? 1 : -1)));
                    var end = RectTransformUtility.WorldToScreenPoint(camera, track.TransformPoint(
                        new Vector2(track.rect.center.x, down ? track.rect.yMin : track.rect.yMax)));
                    var pointer = new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Left, position = start, pressPosition = start };
                    EventSystem.current.RaycastAll(pointer, wheelHits);
                    require(Mathf.Abs(art.rect.width - 8) < .01f && wheelHits.Count > 0 &&
                        ExecuteEvents.GetEventHandler<IDragHandler>(wheelHits[0].gameObject) == bar.gameObject,
                        "Grab both edges of the mail thumb without widening the original art.");
                    pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = wheelHits[0];
                    float beforePress = bar.value;
                    pointer.pointerPress = ExecuteEvents.ExecuteHierarchy(wheelHits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
                    pointer.pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(wheelHits[0].gameObject);
                    ExecuteEvents.Execute(pointer.pointerDrag, pointer, ExecuteEvents.initializePotentialDrag);
                    require(pointer.pointerPress == bar.gameObject && Mathf.Approximately(bar.value, beforePress),
                        "An off-centre press on the thumb must not jump to the cursor.");
                    ExecuteEvents.Execute(pointer.pointerDrag, pointer, ExecuteEvents.beginDragHandler);
                    pointer.dragging = true;
                    for (int i = 1; i <= 4; i++)
                    {
                        var point = Vector2.Lerp(start, end, i / 4f);
                        pointer.delta = point - pointer.position;
                        pointer.position = point;
                        ExecuteEvents.Execute(pointer.pointerDrag, pointer, ExecuteEvents.dragHandler);
                        yield return null;
                        if (i == 1) require(bar.value > 0 && bar.value < 1 && (down ? bar.value < beforePress : bar.value > beforePress),
                            "Dragging must move the letter progressively in the requested direction.");
                    }
                    ExecuteEvents.Execute(pointer.pointerPress, pointer, ExecuteEvents.pointerUpHandler);
                    ExecuteEvents.Execute(pointer.pointerDrag, pointer, ExecuteEvents.endDragHandler);
                }

                ScrollTo(names[2].rectTransform);
                foreach (var step in capture("DigestAwards")) yield return step;
                bool isEnglish = LegacyTitleGameSettings.English;
                var killLabel = stars.Find("P1/points").GetComponent<Text>();
                var assistLabel = stars.Find("P1 (1)/points").GetComponent<Text>();
                var summary = body.Find("DetailMember/seasonReport").GetComponent<Text>();
                require(killLabel.text.StartsWith(isEnglish ? "Kills per match " : "场均击杀 ", StringComparison.Ordinal) &&
                    assistLabel.text.StartsWith(isEnglish ? "Assists per match " : "场均助攻 ", StringComparison.Ordinal) &&
                    summary.text.Contains(isEnglish ? "season MVP" : "赛季评分") &&
                    killLabel.cachedTextGenerator.characterCountVisible == killLabel.text.Length &&
                    assistLabel.cachedTextGenerator.characterCountVisible == assistLabel.text.Length,
                    "Show complete localized per-match figures and the recorded season rating.");
                for (int i = 0; i < winners.Length; i++)
                {
                    var winner = winners[i];
                    var name = names[i];
                    ScrollTo(name.rectTransform);
                    yield return null;
                    var open = name.GetComponent<Button>();
                    require(name.text == winner.nickname && name.raycastTarget && open != null && open.IsInteractable() &&
                        !name.canvasRenderer.cull && !name.isTextTruncated, "Show the recorded clickable name for " + winner.memberId);
                    float y = scroll.verticalNormalizedPosition;
                    // Duplicate a visible nickname only, never the roster or the saved letter.
                    if (i == 3) name.text = names[2].text;
                    ClickStandalone(open);
                    name.text = winner.nickname;
                    yield return null;
                    bool own = league.AllPlayerMembers.Any(member => member.Id == winner.memberId);
                    string close = own ? "Close Letter Sidebar" : "Close Team Member";
                    var dismiss = button(close);
                    require(dismiss != null, $"Open {close} for season award {i} (player {winner.memberId}).");
                    var profile = dismiss.transform.parent.GetComponentInChildren<LegacyOpeningPlayerDetail>();
                    require(profile != null && (int)typeof(LegacyOpeningPlayerDetail).GetField("displayedMemberId",
                        BindingFlags.NonPublic | BindingFlags.Instance).GetValue(profile) == winner.memberId,
                        "Resolve the winner by recorded member ID, including namesakes.");
                    if (i == 0) foreach (var step in capture("DigestPlayer")) yield return step;
                    if (i == 0 || i == 5)
                        foreach (var step in InspectMailMemberLeague(close, press, button, capture, require,
                                     i == 0 ? "DigestPlayerLeague" : "DigestBestLeague")) yield return step;
                    press(close);
                    yield return null;
                    require(Returned(y) && open.IsInteractable() && button(close) == null,
                        "Closing an award profile must restore the same read letter without a payout.");
                }
                foreach (var step in capture("DigestAwardsReturn")) yield return step;
                yield break;
            }
            require(data.bestFive is not { Length: > 0 } && !stars.Find("P1/Head").gameObject.activeSelf &&
                !stars.Find("P1 (1)/Head").gameObject.activeSelf && !best.GetComponentsInChildren<Button>().Any(),
                "An old season without player statistics must have no clickable winners.");
            var inbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            var promoted = body.Find("Promoted/bg/Team1/clubicon").GetComponent<LegacyClubBadgeView>().ClubNameLabel;
            ScrollTo(promoted.rectTransform);
            foreach (var step in capture("DigestPromotion")) yield return step;
            var place = body.Find("Promoted/bg/Team1/Rank").GetComponent<Text>();
            require(LegacyTitleGameSettings.English ? place.text == "1st" : place.text == "第 1 名",
                "The promoted champion must use the selected language.");
            float start = scroll.verticalNormalizedPosition;
            foreach (var step in InspectClubLink(promoted, data.promoted[0].teamId, press, button, capture, require,
                "DigestPromotedTeam", inbox)) yield return step;
            require(Returned(start) && promoted.GetComponent<Button>().IsInteractable(),
                "The promoted team must return to its original row without changing read state or the balance.");
            ScrollTo((RectTransform)link.transform);
            foreach (var step in capture("Digest")) yield return step;
            float before = scroll.verticalNormalizedPosition;
            ClickStandalone(link);
            foreach (var step in capture("DigestOverview")) yield return step;
            var overlay = home.GetComponentInChildren<LegacyOpeningMailbox>().transform.Find("Season League Details");
            var page = overlay.Find("Season Competition/League Standings");
            Text Field(string path) => page.Find(path).GetComponent<Text>();
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current)
                { position = new Vector2(Screen.width * .05f, Screen.height * .5f) }, hits);
            require(hits.Count > 0 && hits[0].gameObject == overlay.gameObject, "Mask clicks outside the season panel.");
            var club = Field("Home/TeamRank/Rank/Viewport/Content/Standing 2/clubicon/Team");
            require(Field("Home/Name/cpDate").text.StartsWith("2017, S1") && club.text == league.PlayerClub.Name &&
                club.isActiveAndEnabled && !club.canvasRenderer.cull && club.cachedTextGenerator.characterCountVisible >= club.text.Length,
                "Show the complete runner-up name in the spring archive: " + club.text);
            foreach (var step in InspectClubLink(club, league.PlayerTeam.Id, press, button, capture, require)) yield return step;
            press("Competition Schedule");
            foreach (var step in capture("DigestSchedule")) yield return step;
            var rounds = page.Find("Schedule/Dropdown_round").GetComponent<Dropdown>();
            require(rounds.isActiveAndEnabled && rounds.options.Count == 22 && rounds.value == 21, "Open the final spring round.");
            press("Competition Stat");
            yield return null;
            var kills = page.Find("Stat/personalStat/League Metric 1").GetComponent<Toggle>();
            ClickStandalone(kills);
            foreach (var step in capture("DigestStats")) yield return step;
            var leader = Field("Stat/personalStat/stat/bg/Scroll View/Viewport/Content/League Leader 1/value");
            require(kills.isOn && leader.isActiveAndEnabled && int.TryParse(leader.text, out int score) && score > 0,
                "Display a recorded kills leader.");
            press("Competition About");
            foreach (var step in capture("DigestRules")) yield return step;
            var rules = Field("About/rules/bg/Text");
            require(rules.isActiveAndEnabled && rules.text.Contains(LegacyTitleGameSettings.Localize("晋级", "Promotion")),
                "Show the spring league promotion rules.");
            press("Competition Home");
            yield return null;
            press("Close Season League Details");
            foreach (var step in capture("DigestReturn")) yield return step;
            require(!overlay.gameObject.activeSelf && mail.Read && scroll.content == body && body.gameObject.activeInHierarchy &&
                Mathf.Abs(scroll.verticalNormalizedPosition - before) < .01f && league.Balance == balance,
                "Return to the same read letter at its original scroll position without a payout.");
            press("Open Season Mail Standings");
            yield return null;
            require(body.Find("Season Mail Standings").gameObject.activeInHierarchy, "Restore clicks on the inline standings link.");
        }

        private IEnumerable InspectClubMail(LegacyOpeningLeague source, string phase, Action<string> press,
            Func<string, Button> button, Func<string, string> snapshot, Action<bool, string> require)
        {
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, true);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueRoundResult, true);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSeasonResultTeam, true);
            source.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.LeagueSeasonResultTeam, false);
            source.ManagerTutorial.SetEnabled(false);
            source.ConfirmTeam();
            league = source;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            IEnumerable ReadLetter(DateTime date, Func<LegacyOpeningMailGroup, bool> choose)
            {
                if (home != null)
                {
                    Destroy(home.gameObject);
                    yield return null;
                }
                home = Instantiate(homePrefab, transform, false);
                home.Show(league, date);
                RefreshFacilityRooms();
                yield return null;
                if (button("Close Mailbox") == null)
                {
                    ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email")
                        .GetComponentInChildren<Button>());
                    yield return null;
                }
                var letters = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Where(item =>
                    item.Row != null && item.Row.gameObject.activeInHierarchy && choose(item)).ToArray();
                require(letters.Length == 1, $"Find one matching letter on {date:d}, got {letters.Length}.");
                ScrollTo(letters[0].Row);
                yield return null;
                ClickStandalone(letters[0].Row.GetComponent<Button>());
                yield return null;
                require(letters[0].Read, "Read the selected letter.");
            }
            IEnumerable Visit(string stage, int teamId, int count)
            {
                var inbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                var links = inbox.GetComponentsInChildren<LegacyClubBadgeView>().Where(b =>
                    b.ClubNameLabel != null && b.ClubNameLabel.GetComponent<Button>() != null).ToArray();
                require(links.Length == count, $"{stage} requires {count} linked club names, got {links.Length}.");
                string target = league.GetMatchTeam(teamId).Name;
                var label = links.Select(b => b.ClubNameLabel).First(name =>
                    (name is Text text ? text.text : ((TMPro.TMP_Text)name).text) == target);
                ScrollTo(label.rectTransform);
                foreach (var step in Capture(stage + "Letter")) yield return step;
                var scroll = label.GetComponentInParent<ScrollRect>();
                float y = scroll.verticalNormalizedPosition;
                int unread = league.UnreadMailCount;
                long funds = league.Balance;
                foreach (var step in InspectClubLink(label, teamId, press, button, Capture, require, stage + "Team", inbox))
                    yield return step;
                foreach (var step in Capture(stage + "Return")) yield return step;
                require(inbox.isActiveAndEnabled && label.isActiveAndEnabled && label.GetComponent<Button>().IsInteractable() &&
                    inbox.GetComponent<CanvasGroup>() is { alpha: 1f, interactable: true, blocksRaycasts: true } &&
                    Mathf.Abs(scroll.verticalNormalizedPosition - y) < .01f && league.UnreadMailCount == unread &&
                    league.Balance == funds, "Return to the same letter without losing its position or changing funds.");
            }

            foreach (var step in ReadLetter(source.OpeningDate, item => item.From == LegacyOpeningLeague.WelcomeLetter.Sender))
                yield return step;
            foreach (var step in Visit("Friendly", league.FriendlyFixtures[1].Team2Id, 4)) yield return step;
            require(league.WelcomeMail.IsRead, "The welcome must stay read.");
            press("Close Mailbox");
            yield return null;
            var advice = button("Advice Build Facility");
            var badgeName = advice.transform.Find("clubicon/name").GetComponent<Text>();
            long fundsBefore = league.Balance;
            var dateBefore = home.CurrentDate;
            require(badgeName.text == league.PlayerClub.Name && badgeName.raycastTarget,
                "The construction advice must name the player's own club.");
            ClickStandalone(badgeName.GetComponent<Button>());
            foreach (var step in Capture("AdviceClub")) yield return step;
            require(!advice.gameObject.activeInHierarchy && button("Team Open Calendar") != null &&
                button("Team Member 0") != null && button("Close Team Home") != null,
                "The club text on advice must open its own squad, independently of the card action.");
            press("Close Team Home");
            foreach (var step in Capture("AdviceBack")) yield return step;
            require(advice.IsInteractable() && badgeName.GetComponent<Button>().IsInteractable() &&
                home.CurrentDate == dateBefore && league.Balance == fundsBefore, "Restore advice without starting a build.");

            foreach (var step in PrepareFinalTable(source, 1, require)) yield return step;
            if (source.GameType == LegacyOpeningConfig.Game.MOBA)
            {
                var morning = source.RegularFixtures.Max(fixture => fixture.Date.Date).AddDays(1);
                source.AdvanceLeagueResultMail(morning);
                var report = source.LeagueResultMail.Visible(morning).Single();
                foreach (var step in ReadLetter(morning, item => item.Subject ==
                    LegacyTitleGameSettings.Localize("本轮比赛结果", "Round results"))) yield return step;
                foreach (var step in Visit("Round", report.Standings.Last().teamId, report.Standings.Count))
                    yield return step;
                require(report.IsRead, "Retain the read status of the round result.");
                press("Close Mailbox");
                yield return null;
            }
            var prior = new DateTime(2017, 6, 1);
            var delivery = prior.AddDays(1);
            var state = source.CaptureCheckpoint(prior);
            state.teamRelations.throughTicks = prior.Ticks;
            league = state.Restore().League;
            league.AdvancePromotionThrough(prior);
            league.AdvanceLeagueResultMail(delivery);
            var season = league.LeagueResultMail.VisibleTeamSeasons(delivery).Single();
            foreach (var step in ReadLetter(delivery, item => item.Subject.StartsWith(
                LegacyTitleGameSettings.Localize("战队赛季结果", "Season results"), StringComparison.Ordinal)))
                yield return step;
            foreach (var step in Visit("Champion", season.Data.podium[0], 3)) yield return step;
            foreach (var step in Visit("RunnerUp", season.Data.podium[1], 3)) yield return step;
            require(season.Pending && season.Data.read, "Reading the podium must not collect the prize.");
        }

        private IEnumerable InspectLeagueLeader(Transform table, LegacyOpeningLeague.SeasonPlayer[] ranking,
            Toggle metric, bool completed, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var scroll = table.Find("Stat/personalStat/stat/bg/Scroll View").GetComponent<ScrollRect>();
            var listed = ranking.Take(15).ToArray();
            bool Ours(int id) => league.AllPlayerMembers.Any(member => member.Id == id);
            int place = Array.FindLastIndex(listed, entry => entry.Member != null && Ours(entry.MemberId) == completed);
            if (place < 0) place = Array.FindLastIndex(listed, entry => entry.Member != null);
            require(place >= 0, "The seeded assist table needs an active player.");
            var leader = listed[place];
            bool own = Ours(leader.MemberId);
            var row = (RectTransform)scroll.content.Find("League Leader " + (place + 1));
            var ownTint = new Color32(28, 92, 119, 128);
            for (int i = 0; i < Math.Min(listed.Length, 5); i++)
            {
                var top = table.Find("Home/StatsAssist/Stats/Viewport/Content/Top " + (i + 1));
                var tint = Ours(listed[i].MemberId) ? ownTint : new Color32(79, 85, 113, (byte)(i % 2 == 0 ? 46 : 77));
                require(top.GetComponent<Image>().color == (Color)tint, "Use the original league summary row colour.");
            }
            ScrollTo(row);
            foreach (var step in capture("AssistRow")) yield return step;
            float y = scroll.verticalNormalizedPosition;
            long funds = league.Balance;
            require(row.GetComponent<Image>().color == (own ? (Color)ownTint : Color.clear),
                "Keep the full list's player marker in sync with the selected category.");
            ClickStandalone(row.GetComponent<Button>());
            foreach (var step in capture(own ? "OwnLeader" : "RivalLeader")) yield return step;
            string close = own ? "Close Cup Member" : "Close Rival Member";
            var title = own ? button(close).transform.parent.Find("Title/Text").GetComponent<Text>() :
                home.GetComponentsInChildren<Text>().Single(t => t.name == "Listed Name");
            require(!table.gameObject.activeInHierarchy && title.text == leader.Member.Draft.PlayerIdentity.Nickname &&
                button("Review Rival Offer") == null, "Open the exact ranked player with the team's usual visibility.");
            press(close);
            yield return null;
            press("Close Team Home");
            foreach (var step in capture("AssistReturn")) yield return step;
            require(row.gameObject.activeInHierarchy && metric.isOn && Mathf.Abs(scroll.verticalNormalizedPosition - y) < .01f &&
                league.Balance == funds, "Restore the ranking and its scroll offset without spending money.");
        }

        private IEnumerator InspectLeagueTable(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            foreach (int level in new[] { 2, 3, 4 })
            {
                var check = InspectLeagueLevel(phase, level, press, button, snapshot, require);
                while (check.MoveNext()) yield return check.Current;
                if (level == 4 || !phase.EndsWith("Table", StringComparison.Ordinal))
                    break;
                Destroy(home.gameObject);
                yield return null;
            }
        }

        private IEnumerator InspectLeagueLevel(string phase, int level, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase.StartsWith("Fps", StringComparison.Ordinal);
            bool winter = phase.EndsWith("Winter", StringComparison.Ordinal);
            bool last = winter || phase.EndsWith("TableEnd", StringComparison.Ordinal);
            phase += level == 3 ? "Middle" : level == 4 ? "Top" : "";
            var config = LegacyOpeningConfig.Load("CHN", fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA,
                2, LegacyOpeningConfig.Finance.Normal);
            var clubName = last ? LegacyTitleGameSettings.Localize("星河远征电子竞技俱乐部", "North River Athletics") : "Season Test";
            var club = new LegacyOpeningLeague.ClubIdentity(clubName, "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 1729);
            source.SelectLeague(config.LeagueOptions.Single(option => option.Level == level).Id);
            if (phase is "MobaClubMail" or "FpsClubMail")
            {
                foreach (var step in InspectClubMail(source, phase, press, button, snapshot, require)) yield return step;
                yield break;
            }
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var day = source.RegularFixtures.Min(match => match.Date).Date;
            if (last)
            {
                if (winter)
                {
                    source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.StaffPositionUnlock, false);
                    source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.StaffRecruitStyleUnlock, false);
                    foreach (var step in PrepareFinalTable(source, 1, require)) yield return step;
                    InspectChampionMood(source, require);
                    var july = source.NextSeasonStartDate;
                    source.GetPromotionExchanges(july);
                    source = ReloadTeam(source, july);
                }
                foreach (var step in PrepareFinalTable(source, winter ? 11 : 2, require)) yield return step;
                day = winter ? new DateTime(2017, 11, 28) : new DateTime(2017, 5, 31);
            }
            else source.AdvanceAiMatchesThrough(day);
            var table = source.GetStandings(day);
            var ranking = source.GetSeasonLeaders(table, out int missing);
            if (!last) require(table.SettledAiMatches == 5 && missing == 0 && ranking[0][0].Rating > 0 &&
                ranking[1][0].Kills == ranking[0].Max(row => row.Kills) &&
                ranking[2][0].Assists == ranking[0].Max(row => row.Assists) &&
                ranking[3][0].Deaths == ranking[0].Max(row => row.Deaths),
                "The first five AI results supply all four season metrics.");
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
            var date = (Button)typeof(LegacyOpeningHomeView).GetField("dateButton",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(home);
            ClickStandalone(date);
            yield return null;
            if (last)
            {
                require(button("Previous League Round") != null, "The completed season opens straight to the table.");
                foreach (var step in Capture("Automatic")) yield return step;
                press("Toggle Standings");
                foreach (var step in Capture("Calendar")) yield return step;
            }
            else if (level == 2)
            {
                var panel = home.transform.Find("Club Schedule/Schedule Panel");
                var days = panel.Find("Days");
                int index = day.Day - 1 + (int)new DateTime(day.Year, day.Month, 1).DayOfWeek;
                var badge = days.GetChild(index).Find("AI Schedule").GetComponent<Button>();
                var coverage = badge.GetComponentInChildren<Text>();
                require(coverage.text == LegacyTitleGameSettings.Localize("其他 5/5", "Other 5/5") &&
                    coverage.cachedTextGenerator.characterCountVisible >= coverage.text.Length,
                    "Show all five recorded results on the calendar.");
                ClickStandalone(badge);
                foreach (var step in Capture("OtherMatches")) yield return step;
                var list = panel.Find("AI Match Results").GetComponent<ScrollRect>();
                var games = source.GetAiFixturesOn(day).ToArray();
                require(games.Length == 5 && list.content.childCount == games.Length && !days.gameObject.activeSelf,
                    "Open the other five fixtures in the original competition schedule list.");
                for (int i = 0; i < games.Length; i++)
                {
                    var row = list.content.GetChild(i);
                    Text Value(string path) => row.Find(path).GetComponent<Text>();
                    var game = games[i];
                    var first = source.ResolveFixtureClub(game.ScheduledClub1Id);
                    var second = source.ResolveFixtureClub(game.ScheduledClub2Id);
                    var left = Value("Team/teamname");
                    var right = Value("Team2/teamname");
                    require(left.text == first.Name && right.text == second.Name &&
                        Value("Time/date").text == LegacyTitleGameSettings.FormatDate(game.Date) &&
                        Value("Time/time").text == game.Date.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) &&
                        Value("VS/score").text == LegacyOpeningAiResultsView.Score(source, game) &&
                        left.cachedTextGenerator.characterCountVisible >= left.text.Length &&
                        right.cachedTextGenerator.characterCountVisible >= right.text.Length,
                        "Show the actual opponents, time and result of each scheduled fixture.");
                    if (i == 0)
                        foreach (var step in InspectClubLink(left, first.Id, press, button, Capture, require, "HomeClub"))
                            yield return step;
                    if (i == games.Length - 1)
                        foreach (var step in InspectClubLink(right, second.Id, press, button, Capture, require, "AwayClub"))
                            yield return step;
                }
                press("Toggle Standings");
                foreach (var step in Capture("CalendarBack")) yield return step;
                require(!list.gameObject.activeSelf && badge.isActiveAndEnabled,
                    "Restore the same calendar month and date button after visiting both clubs.");
                var resume = button(fps ? "Resume FPS Fixture" : "Resume MOBA Fixture");
                var caption = resume.GetComponentInChildren<Text>();
                Vector3[] toolbar = new Vector3[4];
                ((RectTransform)resume.transform).GetWorldCorners(toolbar);
                Vector3[] nextDay = new Vector3[4];
                ((RectTransform)home.CheckContinueButton.transform).GetWorldCorners(nextDay);
                require(toolbar[0].x > Screen.width * .475f && toolbar[2].x < nextDay[0].x &&
                    caption.cachedTextGenerator.characterCountVisible >= caption.text.Length,
                    "Keep the entire fixture shortcut between the home navigation and Continue.");
                var upcoming = source.RegularFixtures.Select(item => item.Date.Date)
                    .First(value => value > day && value.Month == day.Month && source.GetAiFixturesOn(value).Any());
                var futureDay = days.GetChild(index + (upcoming - day).Days);
                ClickStandalone(futureDay.Find("AI Schedule").GetComponent<Button>());
                foreach (var step in Capture("Upcoming")) yield return step;
                var pending = source.GetAiFixturesOn(upcoming).ToArray();
                require(list.gameObject.activeInHierarchy && pending.Length == 5 &&
                    pending.All(item => LegacyOpeningAiResultsView.Score(source, item) == null) &&
                    Enumerable.Range(0, pending.Length).All(i =>
                        list.content.GetChild(i).Find("VS/score").GetComponent<Text>().text == "–") &&
                    source.GetStandings(day).SettledAiMatches == 5,
                    "Viewing a later round clears the old score cells without simulating a single match.");
                press("Toggle Standings");
                yield return null;
                var competition = futureDay.Find("Competition").GetComponent<Button>();
                require(competition.isActiveAndEnabled && competition.GetComponent<Text>().raycastTarget &&
                    !days.GetChild(0).Find("Competition").GetComponent<Button>().enabled,
                    "Only the single league fixture has a competition link.");
                ClickStandalone(competition);
                foreach (var step in Capture("CalendarLeague")) yield return step;
                require(panel.Find("League Standings").gameObject.activeInHierarchy && !days.gameObject.activeSelf &&
                    panel.Find("Schedule Title").GetComponent<Text>().text == competition.GetComponent<Text>().text &&
                    pending.All(item => LegacyOpeningAiResultsView.Score(source, item) == null),
                    "The competition link opens this league's current standings without starting the next match.");
                press("Toggle Standings");
                yield return null;
                require(resume.isActiveAndEnabled && competition.isActiveAndEnabled && badge.isActiveAndEnabled,
                    "Return to the same month with the pending match shortcut intact.");
            }
            press("Toggle Standings");
            foreach (var step in Capture("Overview")) yield return step;
            var page = home.transform.Find("Club Schedule/Schedule Panel/League Standings");
            Text Field(string path) => page.Find(path).GetComponent<Text>();
            var heading = Field("Home/TeamRank/Season Standings Heading");
            var selectedDivision = source.LeagueOptions.Single(item => item.Id == source.GetEnrolledLeagueId(day));
            require(page.parent.Find("Schedule Title").GetComponent<Text>().text == selectedDivision.Abbreviation &&
                !string.IsNullOrWhiteSpace(heading.text) && heading.cachedTextGenerator.characterCountVisible >= heading.text.Length,
                "Use the abbreviation on the overview and keep the season heading readable over the ranks.");
            require(Field("Home/StatsKill/Stats/Viewport/Content/Top 1/value").text == ranking[1][0].Kills.ToString() &&
                page.Find("Home/TeamRank/Rank/Viewport/Content").childCount == table.Rows.Count,
                "All teams and the leading scorer must reach the overview.");
            if (last)
            {
                foreach (var step in InspectPromotion(press, Capture, require, page, table, clubName))
                    yield return step;
                if (!winter && level == 2)
                    foreach (var step in InspectRivalFinals(press, button, Capture, require)) yield return step;
                foreach (var step in InspectDecidedPromotion(press, button, Capture, require, winter))
                    yield return step;
                if (phase == "MobaTableEnd")
                    foreach (var step in InspectSeasonDigest(press, button, Capture, require)) yield return step;
                yield break;
            }
            press("Next League Round");
            foreach (var step in Capture("NextRound")) yield return step;
            require(button("Round Report") == null && button("Round Pregame") == null, "Future games cannot be opened.");
            if (level == 2)
            {
                var opponent = table.Rows.First(row => !row.IsPlayer);
                var link = Field($"Home/TeamRank/Rank/Viewport/Content/Standing {opponent.Rank}/clubicon/Team");
                foreach (var step in InspectClubLink(link, opponent.TeamId, press, button, Capture, require)) yield return step;
            }
            press("Competition Schedule");
            foreach (var step in Capture("Schedule")) yield return step;
            var rounds = page.Find("Schedule/Dropdown_round").GetComponent<Dropdown>();
            require(rounds.value == 1 && rounds.options.Count == 22, "Follow the selected round into the schedule.");
            ClickStandalone(rounds);
            yield return new WaitForSecondsRealtime(.25f);
            foreach (var step in Capture("Rounds")) yield return step;
            var choices = rounds.GetComponentsInChildren<Toggle>().Where(t => t.name.StartsWith("Item ")).ToArray();
            require(choices.Length == 22, "The original dropdown must render all 22 rounds.");
            ClickStandalone(choices[0]);
            yield return new WaitForSecondsRealtime(.25f);
            require(rounds.value == 0, "Select the opening round.");
            foreach (var step in Capture("RoundOne")) yield return step;
            var stages = page.Find("Schedule/Dropdown_phase").GetComponent<Dropdown>();
            var title = page.parent.Find("Schedule Title").GetComponent<Text>();
            require(title.text == config.LeagueOptions.Single(option => option.Level == level).Abbreviation,
                "Use the current league abbreviation over the original schedule.");
            int count = level == 3 ? 3 : 2;
            require(stages.interactable && stages.options.Count == count, "Only the middle league has both playoff phases.");
            for (int i = 1; i <= count; i++)
            {
                int choice = i % count;
                ClickStandalone(stages);
                yield return new WaitForSecondsRealtime(.25f);
                if (i == 1)
                    foreach (var step in Capture("Stages")) yield return step;
                var options = stages.GetComponentsInChildren<Toggle>().Where(t => t.name.StartsWith("Item ")).ToArray();
                require(options.Length == count, "Open the original schedule stage picker.");
                ClickStandalone(options[choice]);
                yield return new WaitForSecondsRealtime(.25f);
                bool regular = choice == 0;
                bool relegation = level == 4 || choice == 2;
                foreach (var step in Capture(regular ? "RegularAgain" : relegation ? "Relegation" : "Promotion"))
                    yield return step;
                var games = page.Find("Schedule/Scroll View").GetComponent<ScrollRect>().content;
                var item = games.Find("League Fixture 1");
                require(stages.value == choice && rounds.options.Count == (regular ? 22 : 1) &&
                    rounds.interactable == regular && games.Cast<Transform>().Count(x => x.gameObject.activeSelf) == (regular ? 6 : 1),
                    "Switch between six regular fixtures and one playoff without stale rows.");
                foreach (string side in new[] { "Team", "Team2" })
                {
                    var slot = item.Find(side);
                    var badge = slot.Find(side == "Team" ? "clubicon" : "clubicon (1)");
                    var logo = badge.Find("logo").GetComponent<Image>();
                    bool pending = logo.gameObject.activeInHierarchy && logo.sprite != null && logo.sprite.name == "question";
                    var name = slot.Find("teamname").GetComponent<Text>();
                    var division = slot.Find("cpName").GetComponent<Text>();
                    require(badge.gameObject.activeInHierarchy && (name.text.Length > 0) == regular &&
                        pending != regular && (regular || badge.GetComponent<Image>().color == Color.black) &&
                        division.gameObject.activeInHierarchy != regular, "Restore the team badge and caption after leaving a playoff.");
                    if (!regular)
                    {
                        int upper = relegation ? level : level + 1;
                        var rule = config.LeagueOptions.Single(l => l.Level == (side == "Team" ? upper : upper - 1));
                        require(division.text == rule.DisplayName && division.cachedTextGenerator.characterCountVisible >= division.text.Length &&
                            slot.Find("rank").GetComponent<Text>().text.Length > 0, "Show both league names and pending ranks.");
                    }
                }
                if (!regular)
                    require(item.Find("VS/score").GetComponent<Text>().text == "–" &&
                        item.Find("Time/date").GetComponent<Text>().text.Length > 0, "A future playoff cannot have a result.");
            }
            press("Competition Stat");
            foreach (var step in Capture("Rating")) yield return step;
            for (int i = 1; i < 4; i++)
            {
                var target = page.Find("Stat/personalStat/League Metric " + i).GetComponent<Toggle>();
                ClickStandalone(target);
                yield return null;
                int total = i == 1 ? ranking[i][0].Kills : i == 2 ? ranking[i][0].Assists : ranking[i][0].Deaths;
                require(target.isOn && Field("Stat/personalStat/stat/bg/Scroll View/Viewport/Content/League Leader 1/value").text ==
                    total.ToString(), "Refresh the actual fifteen-player ranking after switching metric " + i);
                foreach (var step in Capture("Metric" + i)) yield return step;
                if (i == 2)
                    foreach (var step in InspectLeagueLeader(page, ranking[i], target, last, press, button, Capture, require))
                        yield return step;
            }
            press("Competition About");
            foreach (var step in Capture("Rules")) yield return step;
            Text Detail(string path) => Field("About/" + path + "/bg/Text");
            var intro = Detail("introducution");
            var rules = Detail("rules");
            bool english = LegacyTitleGameSettings.English;
            require(intro.text.Contains(english ? "Transfer windows" : "转会期") &&
                intro.cachedTextGenerator.characterCountVisible >= intro.text.Length &&
                rules.cachedTextGenerator.characterCountVisible >= rules.text.Length &&
                rules.text.Contains(english ? "Promotion" : "晋级") == (level != 4) &&
                rules.text.Contains(english ? "Relegation" : "保级") == (level != 2),
                $"Show all the dates and only relevant rules at level {level}: {intro.cachedTextGenerator.characterCountVisible}/" +
                $"{intro.text.Length} and {rules.cachedTextGenerator.characterCountVisible}/{rules.text.Length}.");
            foreach (int startDay in config.SeasonStartDays)
            {
                var opening = new DateTime(day.Year, 1, 1).AddDays(startDay - 1);
                var closing = source.ContractMarket.WindowCloses(opening);
                require(closing.HasValue && source.ContractMarket.WindowOpen(closing.Value) &&
                    !source.ContractMarket.WindowOpen(closing.Value.AddDays(1)) &&
                    intro.text.Contains(LegacyTitleGameSettings.FormatDate(opening)) &&
                    intro.text.Contains(LegacyTitleGameSettings.FormatDate(closing.Value)),
                    "Use both dates from the actual inclusive transfer window.");
            }
            press("Competition Home");
            yield return null;
            require(!button("Previous League Round").interactable, "The original arrows reflect the chosen schedule round.");
            press("StatsAssist");
            yield return null;
            require(page.Find("Stat/personalStat/League Metric 2").GetComponent<Toggle>().isOn, "Open assists from the overview.");
            press("Toggle Standings");
            yield return null;
            press("Close Schedule");
            yield return null;
            require(source.GetStandings(day).Rows.SequenceEqual(table.Rows), "Inspecting the competition must not settle games.");
            if (level == 2)
            {
                // Check the actual game-day actions without using a prepared result to open pregame.
                var recorded = ReloadTeam(source, day);
                ClickStandalone(date);
                yield return null;
                press("Toggle Standings");
                yield return null;
                require(button("Round Pregame") != null && button("Round Report") == null,
                    "The first unplayed league round must lead to pregame.");
                press("Round Pregame");
                foreach (var step in Capture("EnteredPregame")) yield return step;
                require(button("Close Schedule") == null && (fps ? button("Close FPS Pregame") != null
                    : home.GetComponentInChildren<LegacyOpeningMobaOverview>() != null),
                    "Enter the actual match preparation page from the standings.");

                // Settle a separate copy of the very same fixture, then load it through the regular save format.
                var fixture = recorded.GetDuePlayerFixture(day, _ => false);
                require(fixture?.RegularFixture != null && fixture.BestOf == 1, "Use the opening league BO1.");
                foreach (var step in RecordTeamLineups(recorded, day.AddDays(1), require, true, day)) yield return step;
                Destroy(home.gameObject);
                yield return null;
                league = ReloadTeam(recorded, day);
                home = Instantiate(homePrefab, transform, false);
                home.Show(league, day);
                RefreshFacilityRooms();
                yield return null;
                if (button("Close Mailbox") != null) press("Close Mailbox");
                yield return null;
                ClickStandalone((Button)typeof(LegacyOpeningHomeView).GetField("dateButton",
                    BindingFlags.NonPublic | BindingFlags.Instance).GetValue(home));
                yield return null;
                press("Toggle Standings");
                foreach (var step in Capture("Played")) yield return step;
                require(button("Round Report") != null && button("Round Pregame") == null,
                    "A settled fixture offers its report without another pregame.");
                press("Round Report");
                foreach (var step in Capture("OpenedReport")) yield return step;
                var close = fps ? "Btn_Finish" : "Close MOBA Result";
                require(button("Close Schedule") == null && button(close) != null,
                    "Open the actual result of the first league game from the table.");
                var played = league.GetScheduledPlayerFixtures(day).Single(game => game.RegularFixture != null);
                var report = fps ? GetComponentsInChildren<Transform>().Single(view => view.name == "FPS Match Result")
                    : button(close).transform.parent.Find("MOBA Scoreboard");
                var stats = report.Find("Common/Statistics");
                var names = fps
                    ? league.GetFpsMatchResult(played).DisplayStatistics().Players.OrderBy(row => row.Side)
                        .ThenBy(row => row.Slot).Select(row => row.Nickname).ToArray()
                    : league.GetLatestMobaGame(played).Statistics.Player.Concat(league.GetLatestMobaGame(played).Statistics.Opponent)
                        .Select(row => row.Nickname).ToArray();
                require(names.Length == 10, "Record both starting fives before loading their match report.");
                for (int i = 0; i < names.Length; i++)
                {
                    var field = stats.Find($"team{1 + i / 5}/player{1 + i % 5}/name");
                    var label = fps ? field.GetComponent<TMPro.TMP_Text>().text : field.GetComponent<Text>().text;
                    require(field.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(label) &&
                        (string.IsNullOrWhiteSpace(names[i]) || label == names[i]),
                        $"League report row {i} must come from the recorded lineup.");
                }
                press(close);
                yield return null;
                require(button(close) == null && league.GetDuePlayerFixture(day, _ => false) == null,
                    "Closing the report cannot replay the completed game.");
                if (!fps)
                {
                    var rematch = league.RegularFixtures.Select(match => match.Date.Date).Distinct()
                        .Where(next => next > day).OrderBy(next => next)
                        .Select(next => league.GetDuePlayerFixture(next, _ => false))
                        .First(next => next?.Team2Id == played.Team2Id && next.RegularFixture.HasValue);
                    require(home.TryShowMatchDay(rematch.Date.Date, _ => false, _ =>
                        throw new InvalidOperationException("Reviewing a meeting must not start a draft.")),
                        "Open preparation for the second leg.");
                    foreach (var step in InspectMobaMeeting(rematch, league.GetMobaResult(played),
                        press, button, Capture, require)) yield return step;
                }
            }
            Debug.Log($"Standalone league table passed: {phase} AI {table.SettledAiMatches}, kills {ranking[1][0].Kills}, " +
                $"assists {ranking[2][0].Assists}, deaths {ranking[3][0].Deaths}, rating {ranking[0][0].Rating:0.00}.");
        }
    }
}
#endif
