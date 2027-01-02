#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static Button MobaProfileRenewal(Transform profile) => profile.GetComponentsInChildren<Button>()
            .SingleOrDefault(b => b.name == "btnRenewal" && b.transform.parent.name == "contractSelf");

        private static IEnumerable OpenMobaProfileContract(Transform profile, Action<bool, string> require)
        {
            var overview = profile.GetComponentInChildren<LegacyOpeningPlayerDetail>().TutorialOverviewTab;
            if (overview.isActiveAndEnabled && overview.IsInteractable())
            {
                ClickStandalone(overview);
                yield return null;
            }
            var renewal = MobaProfileRenewal(profile);
            require(renewal != null && renewal.IsInteractable() && !renewal.transform.parent.parent.Find("Cover").gameObject.activeSelf,
                "The own-player profile needs an accessible contract button.");
            ScrollTo((RectTransform)renewal.transform);
            yield return null;
            ClickStandalone(renewal);
            yield return null;
            var layer = profile.GetComponentInParent<LegacyOpeningMobaOverview>()?.transform ?? profile.parent;
            var sheet = layer.GetComponentsInChildren<Transform>().Single(t => t.name == "Player Terms");
            require(!renewal.IsInteractable() && sheet.Find("Player/Show Contract Profile/name").GetComponent<Text>().text ==
                profile.Find("Title/Text").GetComponent<Text>().text, "The contract must cover the selected player's profile.");
        }

        private IEnumerable InspectMobaPregameRenewal(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var state = CreateRenewalClub(config, club, out var day);
            var reserve = state.Reserves.Single();
            var starters = state.PlayerTeam.Members.Select(m => m.Id).ToArray();
            var offer = new LegacyOpeningRecruitment.Choice(3, 0, 0, 1, 1, true);
            var quote = state.ContractMarket.QuoteRenewal(reserve, day, offer, true);
            state.ManagerTutorial.SetEnabled(false);
            var sample = Instantiate(homePrefab, transform, false);
            sample.Show(state, day);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            if (sample.GetComponentInChildren<LegacyOpeningMobaOverview>() == null)
            {
                var nav = sample.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "pergame");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            var page = sample.GetComponentInChildren<LegacyOpeningMobaOverview>();
            ClickStandalone(page.transform.Find("UICenter/TabsBg/1 (1)").GetComponent<Button>());
            yield return null;
            var tactics = page.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
            var row = tactics.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>().Last().GetComponent<Button>();
            ScrollTo((RectTransform)row.transform);
            yield return null;
            ClickStandalone(row);
            yield return null;
            var card = tactics.transform.Find("MOBA Lineup Profile");
            var before = page.CapturePreparation();
            require(PregameListingButton(card) is { } locked && !locked.IsInteractable(),
                "A recently signed reserve must not be listed in April.");
            long balance = state.Balance;
            int changes = 0;
            sample.CheckpointChanged += _ => changes++;
            foreach (var step in OpenMobaProfileContract(card, require)) yield return step;
            press("Toggle Player Claims");
            yield return null;
            var menus = page.GetComponentsInChildren<Dropdown>().Where(d => d.name.StartsWith("Player Clause "))
                .OrderBy(d => d.name).ToArray();
            require(menus.Length == 7, "Open the reserve's seven contract terms.");
            for (int i = 0; i < menus.Length; i++) menus[i].value = offer.Option(i);
            foreach (var step in capture("PregameRenewal")) yield return step;
            press("Send Player Terms");
            yield return null;
            press("Confirm Player Terms");
            yield return null;
            require(changes == 0 && state.Balance == balance && !state.ContractMarket.PendingContract(reserve, day).HasValue,
                "Negotiating must not spend funds before payment.");
            press("Confirm Renewal Payment");
            yield return null;
            var signed = state.ContractMarket.PendingContract(reserve, day);
            require(signed.HasValue && signed.Value.Equals(quote.Terms) && card.gameObject.activeInHierarchy &&
                MobaProfileRenewal(card).GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("查看新合同", "New contract"),
                "Show the new contract on the original reserve's profile.");
            foreach (var step in OpenMobaProfileContract(card, require)) yield return step;
            foreach (var step in capture("PregameSigned")) yield return step;
            require(MatchesSignedTerms(button("Manage Signed Contract"), signed.Value) && button("Send Player Terms") == null,
                "The signed renewal can be read without a new offer.");
            press("Cancel Player Contract");
            yield return null;
            require(changes == 1 && state.Balance == balance - quote.SigningFee && sample.CurrentDate == day &&
                page.CapturePreparation().Equals(before) && !state.MobaLineupLocked && row.IsInteractable() &&
                starters.SequenceEqual(state.PlayerTeam.Members.Select(m => m.Id)) && state.Reserves.Single() == reserve,
                "Charge once and preserve the scheduled match, lineup and preparation page.");
            Destroy(sample.gameObject);
            yield return null;
            foreach (var step in InspectPregameListing(state, day, press, button, capture, require)) yield return step;
        }

        private IEnumerable InspectCupPreparation(LegacyOpeningMobaOverview pregame, LegacyOpeningLeague.PlayerFixture fixture,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var sponsors = league.CupSponsors;
            var cards = GameObject.Find("MOBA Cup").transform.Find("SponsorInfo");
            foreach (var step in InspectClubTip(button("Cup Sponsor Help"), "Match Cup Sponsor", "SponsorHelp",
                LegacyTitleGameSettings.Localize("选择杯赛赞助", "Cup Sponsorship"), capture, require))
                yield return step;
            Button Choose(int slot) => cards.Find($"Sponsor{slot + 1}/BtnSelect").GetComponent<Button>();
            bool IsSelected(int slot) => sponsors.Selected(fixture) == slot &&
                Choose(slot).transform.Find("Image").gameObject.activeInHierarchy &&
                !Choose(1 - slot).transform.Find("Image").gameObject.activeInHierarchy;
            if (fixture.BestOf == 1)
            {
                require(IsSelected(0) && Choose(1).IsInteractable(), "First sponsor selected before the qualifier.");
                ClickStandalone(Choose(1));
                foreach (var step in capture("Changed")) yield return step;
                require(IsSelected(1), "Switch to the second sponsor.");
                ClickStandalone(Choose(1));
                foreach (var step in capture("Off")) yield return step;
                require(sponsors.Selected(fixture) == -1, "Allow an explicitly unsigned edition.");
                ClickStandalone(Choose(1));
                yield return null;
                press("Open Match Cup Sponsors");
                foreach (var step in capture("Signed")) yield return step;
                press("Close Business");
                foreach (var step in capture("Return")) yield return step;
                var saved = recoverySave.Load().Restore().League;
                require(IsSelected(1) && saved.CupSponsors.Selected(saved.GetDuePlayerFixture(day, _ => false)) == 1 &&
                    league.GetMobaGames(fixture).Count == 0, "Closing business must keep the selected sponsor and the unplayed game.");
                yield break;
            }
            require(IsSelected(1) && !Choose(0).IsInteractable() && !Choose(1).IsInteractable() &&
                cards.Find("Cover").gameObject.activeInHierarchy, "Semifinal sponsor is already locked.");
            var previous = league.GetMobaGames(fixture).Single();
            var record = button("Cup Game 1");
            var first = button("MOBA Cup Tab").transform;
            var tabs = first.parent.GetComponentsInChildren<Button>()
                .Where(b => b.transform.parent == first.parent && b.transform.GetSiblingIndex() >= first.GetSiblingIndex())
                .Take(4).ToArray();
            require(record != null && tabs.Length == 4 && tabs[0].name == "MOBA Cup Tab",
                $"Four tabs and the first result. Tabs {tabs.Length}, row {record != null}.");
            press("BtnDetail");
            foreach (var step in capture("CupDetails")) yield return step;
            press("Cup Schedule Tab");
            foreach (var step in capture("CupTree")) yield return step;
            press("Close Club Cup");
            yield return null;
            require(record.isActiveAndEnabled, "Details must return to the same cup.");

            // Stage the due date of a short endorsement against the loaded semifinal, keeping the series intact.
            var campaigns = league.Endorsements;
            var product = LegacyOpeningEndorsements.Products.Single(p => p.Id == 1102);
            var start = day.AddDays(-product.Days);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.ClubEndorsementResult, true);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.ClubEndorsementResult, false);
            require(campaigns.TryUnlock(product, start) &&
                campaigns.TryStart(0, product, league.PlayerTeam.Members[0].Id, start), "Set up a due installment.");
            campaigns.Advance(day);
            var report = campaigns.Visible(day).Single();
            long balance = league.Balance;
            press("Cup Sponsor Help");
            foreach (var step in capture("Sponsors")) yield return step;
            press("Open Business Endorsements");
            yield return null;
            press("Open Business Payments");
            yield return null;
            press("Business Report 0");
            void CheckCovered()
            {
                var group = pregame.GetComponent<CanvasGroup>();
                require(!record.IsInteractable() && group != null && group.alpha == 0 &&
                    !group.interactable && !group.blocksRaycasts, "Cover the match during the entire payment visit.");
            }
            foreach (var step in capture("Payment")) yield return step;
            CheckCovered();
            press("Confirm Endorsement Result");
            foreach (var step in capture("Paid")) yield return step;
            CheckCovered();
            press("Open Endorsement Ledger");
            foreach (var step in capture("PaymentLedger")) yield return step;
            CheckCovered();
            press("Close Finance");
            foreach (var step in capture("PaymentReturn")) yield return step;
            CheckCovered();
            require(button("Return To Match Sponsors") != null && !report.Pending &&
                league.Balance == balance + campaigns.Total(report), "Return to the paid letter without a second payout.");
            press("Return To Match Sponsors");
            foreach (var step in capture("SponsorsReturn")) yield return step;
            CheckCovered();
            press("Close Business");
            foreach (var step in capture("CupReturn")) yield return step;
            require(IsSelected(1) && record.isActiveAndEnabled && record.IsInteractable() && !report.Pending && league.Balance == balance + campaigns.Total(report),
                "Collect once and return to this series.");
            var preparation = pregame.CapturePreparation();
            void CheckFollow(int memberId)
            {
                var checkpoint = recoverySave.Load();
                var saved = checkpoint.mobaPreparation;
                require((checkpoint.followedPlayerIds?.Contains(memberId) == true) == league.ContractMarket.IsFollowed(memberId) &&
                    saved.fixtureTicks == fixture.Date.Ticks && saved.seasonId == fixture.SeasonId && saved.matchId == fixture.MatchId &&
                    saved.page == preparation.page && saved.step == preparation.step &&
                    saved.gameNumber == 2 && saved.opponent == fixture.Team2Id && previous == league.GetMobaGames(fixture).Single(),
                    "Save the rival follow without replacing the completed game or advancing preparation.");
            }
            foreach (var item in InspectPregameClubs(record.transform, fixture, press, button, capture, require, CheckFollow, cupRecord: true))
                yield return item;
            require(preparation.page == LegacyOpeningSave.MobaPreparation.Page.Cup && pregame.CapturePreparation().Equals(preparation) &&
                IsSelected(1) && record.isActiveAndEnabled, "Keep the cup page, sponsor and first game available after inspecting each team.");
            ClickStandalone(record);
            foreach (var step in capture("FirstResult")) yield return step;
            press("Close MOBA Result");
            foreach (var step in capture("ReportReturn")) yield return step;
            require(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject == record.gameObject,
                "Restore focus to the game that opened the report.");
            foreach (int tab in new[] { 1, 2, 3, 0 })
            {
                ClickStandalone(tabs[tab]);
                foreach (var step in capture("Tab" + tab)) yield return step;
                if (tab == 1)
                {
                    preparation = pregame.CapturePreparation();
                    var overview = pregame.transform.Find("content/UIPerGameOverviewMoba");
                    foreach (var item in InspectPregameClubs(overview, fixture, press, button, capture, require, CheckFollow))
                        yield return item;
                    foreach (var item in InspectOverviewStarters(pregame, fixture, tabs[1], press, button, capture, require))
                        yield return item;
                    require(preparation.page == LegacyOpeningSave.MobaPreparation.Page.Overview &&
                        pregame.CapturePreparation().Equals(preparation) && overview.gameObject.activeInHierarchy &&
                        sponsors.Selected(fixture) == 1, "Return to the same overview with the locked sponsor unchanged.");
                }
            }
            require(record.isActiveAndEnabled && pregame.isActiveAndEnabled && home.CurrentDate == day &&
                previous == league.GetMobaGames(fixture).Single() && league.Balance == balance + campaigns.Total(report),
                "Keep the first game and receipt while switching preparation tabs.");
        }

        private IEnumerable InspectOverviewStarters(LegacyOpeningMobaOverview pregame, LegacyOpeningLeague.PlayerFixture fixture,
            Button overview, Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var before = pregame.CapturePreparation();
            var firstGame = league.GetMobaGames(fixture).Single();
            var priorIds = firstGame.Statistics.Player.Select(p => p.MemberId).ToArray();
            int[] starters = league.PlayerTeam.Members.Select(m => m.Id).ToArray();
            var rival = league.GetAiAgedTeam(league.GetMatchTeam(fixture.Team2Id), fixture.Date).Members[4];
            var knowledge = league.Scouting.GetSpectatorReport(rival.Id, home.CurrentDate);
            press("MOBA Rival Starter 4");
            foreach (var step in capture("OpponentStarter")) yield return step;
            var opponent = pregame.transform.Find("MOBA Opponent Profile");
            require(MobaProfileRenewal(opponent) == null, "Opponent scouting must not expose our renewal controls.");
            var sheet = opponent.GetComponentInChildren<ScrollRect>().content;
            require(opponent.Find("Title/Text").GetComponent<Text>().text == rival.Draft.PlayerIdentity.Nickname &&
                sheet.Find("investigate/Investigate/ProgressText").GetComponent<Text>().text ==
                LegacyOpeningScoutingView.Percent(knowledge.Knowledge) && !sheet.Find("contract").gameObject.activeSelf &&
                !sheet.Find("investigate/Investigate/Relationship Scouting Status").GetComponent<Button>().IsInteractable(),
                "Inspect the last opponent with current scouting knowledge and no contract or scouting actions.");
            ClickStandalone(sheet.Find("buttonType/Contract Profile Ability").GetComponent<Button>());
            yield return null;
            require(sheet.Find("abilitiesandstates/content/rating/overall").gameObject.activeInHierarchy == (knowledge.Knowledge > 0),
                "Hide an unknown opponent's rating.");
            press("Close MOBA Opponent Profile");
            yield return null;

            for (int pass = 0; pass < 2; pass++)
            {
                // Revisit the same row after a lane swap. Its current player must be the source of the next swap.
                var selected = league.PlayerTeam.Members[4];
                press("MOBA Own Starter 4");
                foreach (var step in capture(pass == 0 ? "OwnStarter" : "ChangedStarter")) yield return step;
                var frame = pregame.transform.Find("MOBA Overview Profile");
                require(frame.Find("Title/Text").GetComponent<Text>().text == selected.Draft.PlayerIdentity.Nickname &&
                    pregame.CapturePreparation().Equals(before), "Reading the current starter must not advance the match.");
                if (pass == 0)
                {
                    foreach (var step in OpenMobaProfileContract(frame, require)) yield return step;
                    foreach (var step in capture("StarterContract")) yield return step;
                    press("Cancel Player Contract");
                    yield return null;
                    require(pregame.CapturePreparation().Equals(before) && MobaProfileRenewal(frame).IsInteractable() &&
                        league.GetMobaGames(fixture).Single() == firstGame, "Return to the same starter between games.");
                    ClickStandalone(frame.GetComponentInChildren<LegacyOpeningPlayerDetail>().TutorialAbilityTab);
                    yield return null;
                    var pool = frame.GetComponentInChildren<LegacyOpeningHeroPool>();
                    var scroll = pool.GetComponentInParent<ScrollRect>();
                    scroll.StopMovement();
                    scroll.verticalNormalizedPosition = 0;
                    yield return null;
                    ClickStandalone(pool.transform.Find("DetailBtn").GetComponent<Button>());
                    foreach (var step in capture("StarterPool")) yield return step;
                    var selector = GameObject.Find("MOBA Overview Hero Pool");
                    require(!selector.transform.Find("Select").gameObject.activeSelf && !overview.IsInteractable() &&
                        !button("Btn_StartMatch").IsInteractable(), "The hero pool must block the match and leave priorities read-only.");
                    ClickStandalone(selector.transform.Find("btnOK").GetComponent<Button>());
                    yield return null;
                }
                ClickStandalone(frame.Find("Profile Lineup Action").GetComponent<Button>());
                yield return null;
                var tactics = pregame.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
                var menu = tactics.GetComponentsInChildren<Transform>().Single(t => t.name == "PlayerSelect");
                if (pass == 0)
                    foreach (var step in capture("StarterSwap")) yield return step;
                ClickStandalone(menu.GetComponentsInChildren<Button>()[0]);
                yield return null;
                require(league.PlayerTeam.Members[0].Id == selected.Id && pregame.CapturePreparation().step == before.step,
                    "Swap the inspected starter without advancing the preparation step.");
                ClickStandalone(overview);
                yield return null;
            }
            require(starters.SequenceEqual(league.PlayerTeam.Members.Select(m => m.Id)) &&
                firstGame == league.GetMobaGames(fixture).Single() && priorIds.SequenceEqual(firstGame.Statistics.Player.Select(p => p.MemberId)) &&
                pregame.CapturePreparation().Equals(before), "Restore the lineup and preserve the first game and preparation page.");
        }

        private IEnumerable InspectBenchPool(LegacyOpeningMobaTacticsPanel tactics, Func<string, IEnumerable> capture,
            Action<bool, string> require, Action<Text> singleLine)
        {
            var reserve = league.Reserves.Single();
            var starters = league.PlayerTeam.Members.Select(member => member.Id).ToArray();
            var priorities = league.PlayerTeam.MobaTactics.GetPickPreferences(5).ToArray();
            var row = tactics.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>()[5];
            var originalList = row.GetComponentInParent<ScrollRect>();
            originalList.StopMovement();
            originalList.verticalNormalizedPosition = 0;
            yield return null;
            ClickStandalone(row.GetComponent<Button>());
            foreach (var step in capture("BenchProfile")) yield return step;
            var frame = tactics.transform.Find("MOBA Lineup Profile");
            require(frame.Find("Title/Text").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname,
                "Inspect the actual replacement before changing the lineup.");
            var orders = (RectTransform)tactics.transform.Find("Attitude");
            var corners = new Vector3[4];
            orders.GetWorldCorners(corners);
            float ordersRight = corners[2].x;
            ((RectTransform)frame).GetWorldCorners(corners);
            require(orders.gameObject.activeInHierarchy && corners[0].x >= ordersRight && corners[2].x <= Screen.width &&
                corners[0].y >= 0 && corners[2].y <= Screen.height, "Leave the tactics settings visible beside the profile.");
            var ability = frame.GetComponentInChildren<LegacyOpeningPlayerDetail>().TutorialAbilityTab;
            if (ability.IsInteractable()) ClickStandalone(ability);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var pool = frame.GetComponentInChildren<LegacyOpeningHeroPool>();
            var scroll = pool.GetComponentInParent<ScrollRect>();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in capture("BenchAbility")) yield return step;
            var more = pool.transform.Find("DetailBtn").GetComponent<Button>();
            ClickStandalone(more);
            foreach (var step in capture("BenchPool")) yield return step;
            var selector = tactics.GetComponentInParent<Canvas>().rootCanvas
                .GetComponentsInChildren<LegacyOpeningMobaPickSelector>().Single(p => p.name == "MOBA Lineup Hero Pool");
            require(!selector.transform.Find("Select").gameObject.activeSelf && !row.GetComponent<Button>().IsInteractable(),
                "Inspect the reserve without changing priorities or clicking through to the team.");
            var filters = selector.transform.Find("TouggleType").GetComponentsInChildren<Toggle>();
            var all = filters.Single(f => f.isOn);
            var fighter = filters.First(f => f != all);
            LegacyOpeningMobaPickCard[] Cards() => selector.GetComponentsInChildren<LegacyOpeningMobaPickCard>();
            var initial = Cards();
            var ids = initial.Select(c => c.HeroId).ToArray();
            require(ids.Count(id => id == 0) == 6 && ids.Length > 6, "Show all class cards and the actual heroes.");
            ClickStandalone(initial[0].GetComponentInChildren<Button>());
            foreach (var step in capture("Category")) yield return step;
            var header = selector.GetComponentsInChildren<Transform>(true).Single(t => t.name == "CharacterDetail");
            require(all.isOn && header.gameObject.activeInHierarchy && ids.SequenceEqual(Cards().Select(c => c.HeroId)),
                "Clicking a class must leave the full list and all filters intact.");
            ClickStandalone(initial[6].GetComponentInChildren<Button>());
            foreach (var step in capture("ClassHero")) yield return step;
            require(!header.gameObject.activeSelf && all.isOn, "Inspect a hero directly after reading shared skills.");
            ClickStandalone(fighter);
            foreach (var step in capture("ClassFilter")) yield return step;
            require(fighter.isOn && Cards().Length < ids.Length && Cards().Count(c => c.HeroId == 0) == 1,
                "Only the role control narrows the list.");
            ClickStandalone(all);
            yield return null;
            require(ids.SequenceEqual(Cards().Select(c => c.HeroId)), "Reset the role filter without losing any cards.");
            ClickStandalone(selector.transform.Find("btnOK").GetComponent<Button>());
            foreach (var step in capture("BenchReturn")) yield return step;
            require(more.IsInteractable() && !ability.IsInteractable() && !selector.gameObject.activeSelf,
                "Return to the same player and ability tab.");
            var start = frame.Find("Profile Lineup Action").GetComponent<Button>();
            singleLine(start.GetComponentInChildren<Text>());
            ClickStandalone(start);
            foreach (var step in capture("Positions")) yield return step;
            var menu = tactics.GetComponentsInChildren<Transform>().Single(t => t.name == "PlayerSelect");
            require(menu.GetComponentsInChildren<Button>().Count(b => b.IsInteractable()) == 5,
                "All five starting positions must be available from the bench profile.");
            ClickStandalone(start);
            yield return null;
            require(!menu.gameObject.activeSelf && league.Reserves.Single().Id == reserve.Id &&
                starters.SequenceEqual(league.PlayerTeam.Members.Select(member => member.Id)) &&
                priorities.SequenceEqual(league.PlayerTeam.MobaTactics.GetPickPreferences(5)),
                "Cancel position selection without changing the lineup or BP priorities.");
            ClickStandalone(frame.Find("Btn_Close").GetComponent<Button>());
            yield return null;
            originalList.verticalNormalizedPosition = 1;
            yield return null;
        }

        private IEnumerable InspectPreparationSave(bool restored, Action<string> press, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var team = league.PlayerTeam;
            var tactics = team.MobaTactics;
            int[] Orders() => Enumerable.Range(0, LegacyOpeningMobaTactics.InstructionCount)
                .Select(i => tactics.GetInstruction((LegacyOpeningMobaTactics.Instruction)i)).ToArray();
            int[] prior = Orders();
            var lanes = tactics.CustomLanes;
            foreach (var step in capture(restored ? "Restored" : "Instructions")) yield return step;
            var window = GameObject.Find("MOBA Preparation Tactics");
            require(window != null, "The pending editor must be open in this series.");
            var covered = home.GetComponentInChildren<LegacyOpeningMobaOverview>().GetComponent<CanvasGroup>();
            require(covered.alpha == 0 && !covered.blocksRaycasts && !covered.interactable,
                "The lineup must not show or intercept input through the tactics editor.");
            var panel = window.transform.Find("UICenter/Tactics Panel");
            var instructions = panel.Find("Early/Gank/Jungle").GetComponentInChildren<Dropdown>();
            var custom = panel.Find("Late/Attack/Toggles/Custom").GetComponent<Toggle>();
            if (!restored)
            {
                int next = (instructions.value + 1) % instructions.options.Count;
                ClickStandalone(instructions);
                yield return null;
                ClickStandalone(instructions.transform.Find("Dropdown List").GetComponentsInChildren<Toggle>()[next]);
                for (int i = 0; i < 60 && instructions.transform.Find("Dropdown List") != null; i++) yield return null;
                if (!custom.isOn) ClickStandalone(custom);
                yield return null;
                var lane = panel.Find("Late/Attack/CustomPanel/Top/Positions");
                ClickStandalone(lane.GetComponentsInChildren<Toggle>().First(t => !t.isOn && t.IsInteractable()));
                foreach (var step in capture("DraftOrders")) yield return step;
                require(instructions.value == next, "Change the jungler's draft instruction.");
            }
            var pending = home.GetComponentInChildren<LegacyOpeningMobaOverview>().CapturePreparation();
            var edit = pending.pendingTactics;
            require(custom.isOn && edit.customLanes && edit.laneMask != lanes.Mask && !edit.instructions.SequenceEqual(prior) &&
                pending.editingStarters.SequenceEqual(team.Members.Select(p => p.Id)) && Orders().SequenceEqual(prior),
                "The editor changes must belong to this exact starting lineup and remain unapplied.");
            if (restored)
            {
                var written = save.Load().mobaPreparation;
                require(written.pendingTactics.instructions.SequenceEqual(edit.instructions) &&
                    written.pendingTactics.laneMask == edit.laneMask && written.editingStarters.SequenceEqual(pending.editingStarters),
                    "The resumed editor must display the saved bench rotation, instructions and lane picks.");
                ClickStandalone(window.transform.Find("UICenter/Button_OK").GetComponent<Button>());
                foreach (var step in capture("Applied")) yield return step;
                require(!window.activeInHierarchy && Orders().SequenceEqual(edit.instructions) &&
                    tactics.CustomLanes.Enabled && tactics.CustomLanes.Mask == edit.laneMask,
                    "Apply the restored draft to the team exactly once.");
                foreach (var step in InspectFullLineup(capture, require)) yield return step;
                yield break;
            }

            string previous = save.FileName;
            press("Save Preparation As");
            foreach (var step in capture("SaveAs")) yield return step;
            var name = GetComponentsInChildren<InputField>().Single(f => f.name == "Manager Save Name");
            name.text = "Draft " + Guid.NewGuid().ToString("N").Substring(0, 6);
            yield return null;
            press("Save Manager Career As");
            while (savingProfile) yield return null;
            foreach (var step in capture("Saved")) yield return step;
            var saved = save.Load().mobaPreparation;
            press("Close Manager Save Panel");
            foreach (var step in capture("BackToOrders")) yield return step;
            require(save.FileName != previous && window.activeInHierarchy && instructions.IsInteractable() &&
                saved.pendingTactics.instructions.SequenceEqual(edit.instructions) &&
                saved.pendingTactics.laneMask == edit.laneMask && saved.editingStarters.SequenceEqual(pending.editingStarters),
                "The new save must contain the edited tactics and return to the open editor.");
            File.Copy(Path.Combine(Application.persistentDataPath, save.FileName),
                Path.Combine(Application.dataPath, "..", "Samples", "MobaTacticResumeNext.json"), true);
            ClickStandalone(window.transform.Find("UICenter/Button_Cancel").GetComponent<Button>());
            foreach (var step in capture("DiscardOrders")) yield return step;
            var dialog = GameObject.Find("Cancel Confirmation").transform.Find("Animation");
            require(dialog.GetComponent<Image>().color.a == 1, "The discard prompt must obscure the order text.");
            ClickStandalone(dialog.Find("btn/btnConfirm").GetComponent<Button>());
            foreach (var step in capture("PriorOrders")) yield return step;
            require(covered.alpha == 1 && covered.blocksRaycasts && covered.interactable,
                "The existing lineup must be visible and interactive again after closing tactics.");
            require(!window.activeInHierarchy && Orders().SequenceEqual(prior) &&
                tactics.CustomLanes.Enabled == lanes.Enabled && tactics.CustomLanes.Mask == lanes.Mask,
                "Discarding the current editor must retain the previous instructions and custom lanes.");
        }

        private IEnumerable InspectFullLineup(Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var market = league.Recruitment;
            var offer = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
            var day = home.CurrentDate;
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            int previous = league.GetMobaGames(fixture).Single().Statistics.Player[4].MemberId;
            for (int i = league.AllPlayerMembers.Count(); i < LegacyOpeningRecruitment.RosterLimit; i++)
                require(market.Market(day).Any(candidate => market.TrySign(candidate, day, offer)),
                    "Fill the remaining bench slots through recruitment.");
            var panel = home.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
            panel.ShowForDay(league, day, fixture);
            yield return null;
            var rows = panel.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>();
            var scroll = rows[0].GetComponentInParent<ScrollRect>();
            require(rows.Length == 10 && scroll.content.rect.height > scroll.viewport.rect.height,
                "The full roster must scroll to all five bench players.");
            ClickStandalone(rows[4].Change);
            foreach (var step in capture("TenChoices")) yield return step;
            var menu = panel.GetComponentsInChildren<Transform>().Single(t => t.name == "PlayerSelect");
            var choices = menu.GetComponentsInChildren<Button>();
            var corners = new Vector3[4];
            ((RectTransform)menu).GetWorldCorners(corners);
            require(choices.Length == 10 && corners[0].y >= -.1f && corners[2].y <= Screen.height + .1f,
                "Keep all ten names visible when choosing a replacement for Support.");
            ClickStandalone(choices[4]);
            yield return null;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in capture("LastReserve")) yield return step;
            int id = league.Reserves.Last().Id;
            ClickStandalone(rows[9].GetComponent<Button>());
            yield return null;
            var profile = panel.transform.Find("MOBA Lineup Profile");
            ClickStandalone(profile.Find("Profile Lineup Action").GetComponent<Button>());
            yield return null;
            ClickStandalone(menu.GetComponentsInChildren<Button>()[4]);
            foreach (var step in capture("PromoteReserve")) yield return step;
            require(league.PlayerTeam.Members[4].Id == id && league.GetMobaGames(fixture).Single().Statistics.Player[4].MemberId == previous,
                "The tenth player can start at Support without changing the first game.");
        }

        private IEnumerable InspectPickPriority(Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var bp = home.GetComponentInChildren<LegacyOpeningMobaBpPanel>();
            var modes = bp.transform.Find("BPStep/HandOrAuto");
            var prior = modes.GetComponentsInChildren<Toggle>().Single(t => t.isOn);
            var custom = modes.Find("Custom").GetComponent<Toggle>();
            if (!custom.isOn) ClickStandalone(custom);
            yield return null;
            var starter = league.PlayerTeam.Members[0];
            var row = bp.GetComponentsInChildren<LegacyOpeningMobaBpRow>().First().GetComponent<Button>();
            ClickStandalone(row);
            foreach (var step in capture("BpPlayer")) yield return step;
            var frame = GameObject.Find("MOBA BP Member Profile").transform;
            var page = bp.GetComponentInParent<LegacyOpeningMobaOverview>();
            var before = page.CapturePreparation();
            var picks = league.PlayerTeam.MobaTactics.GetPickPreferences(0).ToArray();
            foreach (var step in OpenMobaProfileContract(frame, require)) yield return step;
            foreach (var step in capture("BpContract")) yield return step;
            ClickStandalone(frame.parent.GetComponentsInChildren<Button>().Single(b => b.name == "Cancel Player Contract"));
            yield return null;
            require(!row.IsInteractable() && MobaProfileRenewal(frame).IsInteractable() && page.CapturePreparation().Equals(before) &&
                picks.SequenceEqual(league.PlayerTeam.MobaTactics.GetPickPreferences(0)),
                "The BP profile must still cover the same pick row without advancing the draft.");
            var corners = new Vector3[4];
            ((RectTransform)bp.transform).GetWorldCorners(corners);
            float right = corners[2].x;
            ((RectTransform)frame).GetWorldCorners(corners);
            require(corners[0].x >= right && corners[2].x <= Screen.width &&
                frame.Find("Title/Text").GetComponent<Text>().text == starter.Draft.PlayerIdentity.Nickname,
                "The BP profile must show the new starter beside the settings.");
            var ability = frame.GetComponentInChildren<LegacyOpeningPlayerDetail>().TutorialAbilityTab;
            if (ability.IsInteractable()) ClickStandalone(ability);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var section = frame.GetComponentInChildren<LegacyOpeningHeroPool>();
            var scroll = section.GetComponentInParent<ScrollRect>();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in capture("BpAbility")) yield return step;
            ClickStandalone(section.transform.Find("DetailBtn").GetComponent<Button>());
            foreach (var step in capture("BpPool")) yield return step;
            var pool = GameObject.Find("MOBA BP Hero Pool").GetComponent<LegacyOpeningMobaPickSelector>();
            var order = league.PlayerTeam.MobaTactics.GetPickPreferences(0).ToArray();
            var hero = pool.GetComponentsInChildren<LegacyOpeningMobaPickCard>().First(c =>
                c.HeroId > 0 && c.HeroId != order[0] && (order.Contains(c.HeroId) || order.Contains(0)));
            int chosen = hero.HeroId;
            var grid = hero.GetComponentInParent<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            float range = grid.content.rect.height - grid.viewport.rect.height;
            if (range > 0)
            {
                float y = grid.content.InverseTransformPoint(hero.transform.position).y;
                grid.StopMovement();
                grid.verticalNormalizedPosition = 1f - Mathf.Clamp01((grid.content.rect.yMax - y - grid.viewport.rect.height / 2) / range);
            }
            yield return null;
            ClickStandalone(hero.GetComponentInChildren<Button>());
            yield return null;
            ClickStandalone(pool.transform.Find("Hero Priority").GetComponent<Button>());
            foreach (var step in capture("EditPriority")) yield return step;
            var selector = GetComponentsInChildren<LegacyOpeningMobaPickSelector>().Single(s => s.isActiveAndEnabled);
            require(selector != pool && !pool.gameObject.activeSelf, "Open the priority editor for the inspected hero.");
            ClickStandalone(selector.transform.Find("Hero Priority").GetComponent<Button>());
            foreach (var step in capture("Promoted")) yield return step;
            var updated = league.PlayerTeam.MobaTactics.GetPickPreferences(0);
            require(updated[0] == chosen && updated.Count(h => h == chosen) == 1 &&
                updated.Skip(1).Where(h => h != 0).SequenceEqual(order.Where(h => h != 0 && h != chosen)),
                "Promote the selected hero without duplicates or losing the order of other heroes.");
            ClickStandalone(selector.transform.Find("btnOK").GetComponent<Button>());
            yield return null;
            require(pool.gameObject.activeInHierarchy && !selector.gameObject.activeSelf,
                "Return to the original pool before returning to the player's abilities.");
            ClickStandalone(pool.transform.Find("btnOK").GetComponent<Button>());
            yield return null;
            require(frame.gameObject.activeInHierarchy && !ability.IsInteractable(), "Return to the same ability tab.");
            ClickStandalone(frame.Find("Btn_Close").GetComponent<Button>());
            foreach (var step in capture("BpReturn")) yield return step;
            require(row.IsInteractable() && league.PlayerTeam.Members[0].Id == starter.Id,
                "Return to BP after editing the correct starter.");
            if (!prior.isOn) ClickStandalone(prior);
            yield return null;
        }
    }
}
#endif
