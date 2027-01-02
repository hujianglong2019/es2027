using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using MarketProfile = ESportsClub.Club.LegacyOpeningFreeMarketView;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Listing = ESportsClub.Club.LegacyOpeningContractMarket.Listing;
using static ESportsClub.Club.LegacyOpeningPlayerContractSheet;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private Transform playerSide;
        private Image selectedResult;
        private Color previousColor;
        private System.Action<bool> closeSeller;

        private void CloseMarketSide()
        {
            closeSeller?.Invoke(false);
            if (selectedResult != null)
                selectedResult.color = previousColor;
            selectedResult = null;
            if (restoreQuoteControls != null) quoteSide.gameObject.SetActive(true);
            if (playerSide == null) return;
            playerSide.gameObject.SetActive(false);
            Object.Destroy(playerSide.gameObject);
            playerSide = null;
        }

        internal enum AgentAction { Contract, Scout }
        internal System.Action<Candidate, AgentAction, System.Action> FreeAgentRequested { get; set; }

        private void RequestAgent(Candidate agent, AgentAction action)
        {
            if (agent == null || !InMarketList || !IsOpen || FreeAgentRequested == null) return;
            if (!league.Recruitment.Market(date).Contains(agent) ||
                action == AgentAction.Contract && league.Recruitment.OffersLeft(agent, date) <= 0)
            {
                Refresh();
                return;
            }
            Close();
            FreeAgentRequested(agent, action, () =>
            {
                root.SetAsLastSibling();
                root.gameObject.SetActive(true);
                Refresh();
            });
        }

        private void InspectOtherPlayer(MarketRow entry, Image row)
        {
            if (!InMarketList || !panel.gameObject.activeInHierarchy) return;
            CloseMarketSide();
            if (entry.Agent is { } agent)
            {
                playerSide = MarketProfile.AgentProfile(panel, panel, font, league, date, agent,
                    PositionLabel(agent.Player.Positions[0]), () => RequestAgent(agent, AgentAction.Scout), out var other);
                var offer = other.Find("btnNegotiateContract");
                offer.gameObject.SetActive(true);
                ContractText(offer, "Text", Localize("协商合同", "Negotiate"));
                Connect(offer, "Open Market Agent Contract", () => RequestAgent(agent, AgentAction.Contract))
                    .interactable = FreeAgentRequested != null && league.Recruitment.OffersLeft(agent, date) > 0;
                playerSide.name = "Market Agent Profile";
                BindMarketEditor(playerSide, entry);
            }
            else
            {
                var profile = OwnedProfile(panel, league, entry.Player, date, player =>
                {
                    Show(league, date, true);
                    SelectRenewalMember(player);
                }, out playerSide, out var scroll);
                profile.ShowOverview();
                scroll.verticalNormalizedPosition = 1;
                playerSide.name = "Market Teammate Profile";
                BindMarketEditor(playerSide, entry, scroll.content.Find("person/editBtn").GetComponent<Button>());
            }
            if (quoteSide != null) quoteSide.gameObject.SetActive(false);
            selectedResult = row;
            previousColor = row.color;
            row.color = ListingRowColor(0, true);
            ((RectTransform)playerSide).anchoredPosition += new Vector2(76, 8);
            LegacyOpeningCareerMenu.Bind(playerSide, "Btn_Close", "Close Market Player Profile", CloseMarketSide);
        }

        private void BindMarketEditor(Transform side, MarketRow entry, Button edit = null)
        {
            MarketProfile.BindProfileEditor(side, panel, "Edit Market Player", editor =>
            {
                if (entry.Agent != null)
                    editor.ShowProspect(league, entry.Agent, date);
                else
                    editor.ShowCurrentTeam(league, entry.Id, entry.Rival?.Id);
            }, () =>
            {
                if (side == null || playerSide != side || !side.gameObject.activeInHierarchy)
                    return;
                CloseMarketSide();
                // Editing a teammate can replace multiple member objects. Preserve the list's offset
                // and resolve the selected row again by ID, even when nicknames are identical.
                DrawMarket(SortedRows().ToArray());
                ReopenMarketRow(entry.Id);
                changed();
            }, edit);
        }

        private void ReopenMarketRow(int id)
        {
            int index = System.Array.FindIndex(marketRows, item => item.Id == id);
            if (!visibleRows.TryGetValue(index, out var row)) return;
            var current = marketRows[index];
            var image = row.GetComponent<Image>();
            if (current.Listing != null)
                InspectMarketPlayer(current.Listing, image);
            else if (current.Rival != null)
                InspectRival(current, image);
            else
                InspectOtherPlayer(current, image);
        }

        private void ScoutMarketPlayer(MarketRow entry, Button dispatch = null)
        {
            if (!InMarketList || !IsOpen || !offerControls.interactable) return;
            var report = MarketKnowledge(entry);
            if (report.FullKnowledge || dispatch != null && report.Remaining > 0) return;
            if (entry.Listing != null && !league.ContractMarket.CurrentOffer(entry.Listing, date))
            {
                Refresh();
                feedback.text = OfferUnavailable(entry.Listing);
                return;
            }
            CloseMarketSide();
            marketScroll.StopMovement();
            listedInvestigation = new LegacyOpeningScoutSearchView(root, offerControls, font, league, date, 0, _ =>
            {
                // Keep the scroll position and draft filters intact on row dispatch.
                // The profile can also cancel a task, so rebind its updated list state.
                if (dispatch != null && dispatch.isActiveAndEnabled)
                    ShowMarketInvestigation(dispatch, true);
                else
                    Refresh();
                changed();
            }, rival: entry.Player, replaceList: true);
        }

        private void InspectRival(MarketRow entry, Image row)
        {
            if (!InMarketList || !panel.gameObject.activeInHierarchy) return;
            CloseMarketSide();
            if (quoteSide != null) quoteSide.gameObject.SetActive(false);
            selectedResult = row;
            previousColor = row.color;
            row.color = ListingRowColor(0, true);
            playerSide = RivalProfile(panel, font, league, date, entry.Rival, entry.Player,
                MarketKnowledge(entry), null, entry.Division.LeagueDisplayName, false,
                () => ScoutMarketPlayer(entry), out var contract);
            BindSeller(contract, entry, false);
            contract.Find("btnNegotiateTransfer").gameObject.SetActive(false);
            BindMarketEditor(playerSide, entry);
            LegacyOpeningCareerMenu.Bind(playerSide, "Btn_Close", "Close Listed Profile", CloseMarketSide);
        }

        private void InspectMarketPlayer(Listing quote, Image row)
        {
            if (!InMarketList || !panel.gameObject.activeInHierarchy) return;
            CloseMarketSide();
            if (!league.ContractMarket.CurrentOffer(quote, date))
            {
                OpenCandidate(quote.Player, quote);
                return;
            }
            if (quoteSide != null) quoteSide.gameObject.SetActive(false);
            selectedResult = row;
            previousColor = row.color;
            row.color = ListingRowColor(0, true);
            ShowMarketSide(quote, panel, false);
        }

        // UITeamMemberItemContract links the club name to UITeam while keeping the inspected offer underneath.
        private void BindSeller(Transform contract, MarketRow entry, bool reviewing)
        {
            var origin = playerSide;
            Bind(contract.Find("clubicon/Name"), "Open Transfer Seller");
            // UIContractTransfer has its own UIClubIcon in addition to the inspected player's contract.
            if (reviewing)
                Bind(transferReview.Find("UIContractTransfer/Team/clubicon/name"));

            void Bind(Transform slot, string action = null)
            {
                var label = slot.GetComponent<Text>();
                label.raycastTarget = true;
                label.color = new Color32(110, 235, 255, 255);
                SizeText(label);
                Connect(slot, action ?? slot.name, Open);
            }

            void Open()
            {
                if (closeSeller != null || origin == null || playerSide != origin || !origin.gameObject.activeInHierarchy)
                    return;
                var source = reviewing ? transferReview : panel;
                var layer = Rect("Transfer Seller", root, 0, 0, 1, 1);
                LegacyOpeningTeamHomeView seller = null;
                bool dirty = false;
                bool Active() => layer != null && layer.gameObject.activeInHierarchy && origin == playerSide;
                void Return(bool resume)
                {
                    if (layer == null || !layer.gameObject.activeSelf) return;
                    closeSeller = null;
                    seller.Close();
                    layer.gameObject.SetActive(false);
                    Object.Destroy(layer.gameObject);
                    if (source == null) return;
                    source.gameObject.SetActive(true);
                    if (!resume || !dirty || !InMarketList) return;
                    // A follow change can reorder the list or remove the row from Favourites.
                    CloseMarketSide();
                    Refresh();
                    ReopenMarketRow(entry.Id);
                }
                void Review(Listing quote)
                {
                    if (!Active() || !league.ContractMarket.CurrentOffer(quote, date)) return;
                    Return(false);
                    if (reviewing && quote == listing) return;
                    if (reviewing) CloseTransferReview();
                    else CloseMarketSide();
                    Select(quote.Player, quote);
                }
                seller = new LegacyOpeningTeamHomeView(layer, font, member =>
                {
                    if (Active())
                        seller.ShowRival(member, HasMarketList ? Review : null, () => { dirty = true; changed(); });
                }, null, null, null, () => Return(true), null);
                if (!seller.ShowSeller(league, date, entry.Division.LeagueId, entry.Rival.Id))
                {
                    layer.gameObject.SetActive(false);
                    Object.Destroy(layer.gameObject);
                    return;
                }
                closeSeller = Return;
                marketScroll?.StopMovement();
                source.gameObject.SetActive(false);
            }
        }

        internal static Transform RivalProfile(RectTransform parent, Font font, LegacyOpeningLeague league,
            System.DateTime date, LegacyOpeningLeague.LeagueTeam team, LegacyOpeningLeague.LeagueMember player,
            LegacyOpeningScouting.Report report, Listing quote, string competition, bool reviewing,
            System.Action investigate, out Transform contract, Vector2? offset = null)
        {
            var draft = league.ContractMarket.PlayerAfterAgingOn(player, date).Draft;
            var side = LegacyOpeningCareerMenu.Instantiate("UI/Club/player_side", parent,
                "Transfer Player Side", font).transform;
            ((RectTransform)side).anchoredPosition += offset ?? new Vector2(76, 8);
            var body = PrepareProfile(side, font, league, date, draft, LegacyOpeningCoachView.TrainingPositionName(draft.Positions[0]),
                competition, out var scroll);
            side.Find("Title/Text").name = "Listed Name";
            var person = body.Find("person");
            person.Find("nation/img_nation/nationName").name = "Listed Origin";
            bool onTeam = league.GetAiRosterOn(team, date).Members.Take(LegacyOpeningMobaTactics.StarterCount).Any(m => m.Id == player.Id);
            person.Find("start").gameObject.SetActive(true);
            ContractText(person, "start/Text", onTeam ? Localize("首发", "Starter") : Localize("替补", "Reserve"));
            var deal = body.Find("contract");
            deal.Find("contractSelf").gameObject.SetActive(false);
            contract = deal.Find("contract");
            contract.gameObject.SetActive(true);
            contract.Find("freeAgent").gameObject.SetActive(false);
            contract.Find("btnNegotiateContract").gameObject.SetActive(false);
            var club = contract.Find("clubicon");
            LegacyClubBadgeView.BindOriginal(club).ShowNamedBadge(team.Name,
                team.BadgeFigure, league.IdentityEditConfig.Colors);
            ContractText(club, "Name", team.Name);
            contract.Find("listingTip").gameObject.SetActive(quote != null);
            if (quote != null)
                ContractText(contract, "listingTip", quote.Direct ? Localize("未挂牌", "Unlisted") : Localize("待售选手", "Listed"));
            var terms = quote?.Contract ?? league.ContractMarket.ResolveAiContract(player, date,
                league.GetTransferSellerConfig(team.Id).Contracts);
            long price = league.ContractMarket.RivalValue(player, date);
            string value = report.FullKnowledge ? FormatMoney(price) : Localize("未知", "Unknown");
            ContractText(contract, "value", Localize("身价 ", "Value ") + value).fontStyle = FontStyle.Normal;
            string expiry = FormatDate(terms.EndDate);
            ContractText(contract, "salaryUnitl", report.FullKnowledge || reviewing
                ? FormatMoney(terms.MonthlySalary) + Localize(" / 月\n到期 ", " / month\nExpires ") + expiry
                : Localize("合同未知", "Unknown contract"));
            MarketProfile.BindScoutingSide(parent, font, league, date, body, scroll, draft, player.Id, report, player,
                null, investigate);
            LegacyOpeningPlayerDetail.BindRivalLeague(person.Find("competition/Name").GetComponent<Text>(),
                league, player, date, parent, font);
            return side;
        }
        private void ShowMarketSide(Listing quote, RectTransform parent, bool reviewing)
        {
            var player = quote.Player;
            Transform side = null;
            side = playerSide = RivalProfile(parent, font, league, date, quote.Seller, player,
                league.Scouting.GetSpectatorReport(player.Id, date), quote, quote.Division.LeagueDisplayName, reviewing,
                () =>
                {
                    if (reviewing)
                    {
                        if (Choose()) ScoutSelected();
                    }
                    else if (CurrentSide())
                        ScoutMarketPlayer(new MarketRow(player, quote));
                }, out var contract);
            BindSeller(contract, new MarketRow(player, quote), reviewing);
            bool CurrentSide() => side != null && side == playerSide && side.gameObject.activeInHierarchy;
            bool Choose()
            {
                if (!CurrentSide())
                    return false;
                if (reviewing)
                    CloseTransferReview();
                else
                    CloseMarketSide();
                if (!league.ContractMarket.CurrentOffer(quote, date))
                {
                    OpenCandidate(player, quote);
                    return false;
                }
                if (listing != quote)
                    Select(player, quote);
                return true;
            }

            var offer = contract.Find("btnNegotiateTransfer");
            offer.gameObject.SetActive(!reviewing);
            if (!reviewing)
            {
                BindMarketEditor(side, new MarketRow(player, quote));
                ContractText(offer, "Text", Localize("查看报价", "View quote"));
                Connect(offer, "Back To Listing", () => Choose());
                var compare = (RectTransform)Object.Instantiate(contract.Find("btnNegotiateContract"), contract, false);
                compare.anchoredPosition += Vector2.left * 145;
                compare.gameObject.SetActive(true);
                ContractText(compare, "Text", Localize("阵容对比", "Compare"));
                Connect(compare, "Compare Market Player", () =>
                {
                    if (Choose()) OpenListedProfile();
                });
            }

            LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Close Listed Profile", CloseMarketSide);
        }
    }
}
