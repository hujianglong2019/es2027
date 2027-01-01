using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningScoutingView
    {
        private Transform rivalCard;
        private readonly RectTransform analystCard, targetCard;
        private LegacyOpeningStaffCenterView analystProfile;

        // The rival desk and the assignment picker use the same UIObserverTaskPanel cards.
        private RectTransform DeskCard(Transform template, string title, float y, string button, string key,
            System.Action action)
        {
            var card = (RectTransform)Object.Instantiate(template, scoutingControls.transform, false);
            card.name = title;
            card.anchorMin = card.anchorMax = new Vector2(.698f, y);
            card.anchoredPosition = Vector2.zero;
            card.localScale = Vector3.one * .84f;
            foreach (var label in card.GetComponentsInChildren<Text>(true))
            {
                label.font = font;
                label.supportRichText = false;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = label.fontSize;
            }
            foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            LegacyOpeningCareerMenu.Bind(card, button, key, () => action());
            card.gameObject.SetActive(true);
            return card;
        }

        private void InspectAnalyst()
        {
            // Investigation records use 0 for the original analyst. Contracts need the actual employee ID.
            if (!IsOpen || !scoutingControls.interactable || league.ObserverOn(SelectedObserverId(), date) is not { } analyst)
                return;
            analystProfile ??= new LegacyOpeningStaffCenterView(root, font, () => UpdateTask(true), null)
            {
                InvestigationRequested = (owner, target) =>
                {
                    analystProfile.Close();
                    if (league.Scouting.Prospect(target) is { } prospect)
                        ProspectRequested?.Invoke(prospect);
                    else if (FindPlayer(target, out int club, out int member))
                    {
                        SelectTeam(club, member);
                        OpenProfile();
                    }
                    else
                        RivalReportRequested?.Invoke(owner, target);
                }
            };
            analystProfile.OpenProfile(league, date, analyst.Staff.Id);
        }

        private void CloseRivalCard()
        {
            if (rivalCard == null) return;
            rivalCard.gameObject.SetActive(false);
            Object.Destroy(rivalCard.gameObject);
            rivalCard = null;
        }

        private void ShowRivalCard(LegacyOpeningLeague.LeagueTeam team, LegacyOpeningLeague.LeagueMember player,
            LegacyOpeningScouting.Report report)
        {
            CloseRivalCard();
            var offer = checkListing.interactable ? league.ContractMarket.FindOffer(team.Id, player.Id, date) : null;
            var parent = (RectTransform)scoutingControls.transform;
            var side = rivalCard = LegacyOpeningContractMarketView.RivalProfile(parent, font, league, date,
                team, player, report, offer, division.text, false, Investigate, out var contract);
            side.name = "Rival Player Side";
            side.Find("Title/Listed Name").name = "Rival Name";
            LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Close Rival Player Side", CloseRivalCard);
            var button = contract.Find("btnNegotiateTransfer");
            button.gameObject.SetActive(true);
            LegacyOpeningPlayerContractSheet.ContractText(button, "Text", Localize("查看报价", "View quote"));
            var inspect = LegacyOpeningCareerMenu.Bind(contract, "btnNegotiateTransfer", "Review Rival Offer", CheckListing);
            inspect.interactable = offer != null;

            void Investigate()
            {
                if (!IsOpen || !scoutingControls.interactable || player != opponents[teamIndex].Members[memberIndex])
                    return;
                searchPicker = new LegacyOpeningScoutSearchView(root, scoutingControls, font, league, date,
                    SelectedObserverId(), id =>
                    {
                        selectedObserver = System.Math.Max(0, System.Array.FindIndex(league.ObserversOn(date).ToArray(), slot => slot.Staff.Id == id));
                        UpdateTask(true);
                    }, rival: player);
            }
        }

        private void DecorateClub(Button button, LegacyOpeningLeague.LeagueTeam team)
        {
            var source = Resources.Load<GameObject>("UI/Club/player_market").transform.Find("TeamMember/Item/clubicon");
            var badge = (RectTransform)Object.Instantiate(source, button.transform, false);
            LegacyClubBadgeView.BindOriginal(badge).ShowFigure(team.BadgeFigure, league.IdentityEditConfig.Colors);
            badge.Find("name").gameObject.SetActive(false);
            badge.anchorMin = badge.anchorMax = new Vector2(0, .5f);
            badge.anchoredPosition = new Vector2(28, 0);
            float size = Mathf.Min(38, clubs.rect.height / opponents.Length - 8);
            badge.localScale = Vector3.one * Mathf.Max(10, size) / badge.sizeDelta.x;
            foreach (var image in badge.GetComponentsInChildren<Image>(true))
                image.raycastTarget = false;
            // UIClubIcon opens UITeam. Keep the rest of the row for choosing the scouting target.
            var target = Rect("Open Scouting Club", button.transform, Vector2.zero, Vector2.up);
            target.offsetMin = new Vector2(4, 0);
            target.offsetMax = new Vector2(52, 0);
            var hit = target.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var open = target.gameObject.AddComponent<Button>();
            open.targetGraphic = hit;
            open.onClick.AddListener(() => ShowClub(team));
            var title = button.transform.Find("Label").GetComponent<Text>();
            title.rectTransform.offsetMin = new Vector2(54, 0);
            title.alignment = TextAnchor.MiddleLeft;
        }

        private void ShowClub(LegacyOpeningLeague.LeagueTeam team)
        {
            if (!IsOpen || !scoutingControls.interactable || closeClub != null || !opponents.Contains(team))
                return;
            var layer = Rect("Scouting Club", root, Vector2.zero, Vector2.one);
            LegacyOpeningTeamHomeView page = null;
            bool dirty = false;
            bool Active() => layer != null && layer.gameObject.activeInHierarchy && closeClub != null;
            void Return()
            {
                if (!Active()) return;
                closeClub = null;
                page.Close();
                layer.gameObject.SetActive(false);
                Object.Destroy(layer.gameObject);
                scoutingControls.gameObject.SetActive(true);
                if (dirty && opponents is { Length: > 0 }) RefreshPlayers(preservePosition: true);
            }

            void Review(LegacyOpeningContractMarket.Listing offer)
            {
                if (!Active() || !league.ContractMarket.CurrentOffer(offer, date)) return;
                Return();
                ListingRequested?.Invoke(offer);
            }

            page = new LegacyOpeningTeamHomeView(layer, font, member =>
            {
                if (!Active()) return;
                page.ShowRival(member, ListingRequested == null ? null : Review, () =>
                {
                    dirty = true;
                    onChanged();
                });
            }, null, null, null, Return, null);
            if (!page.ShowSeller(league, date, league.GetEnrolledLeagueId(date), team.Id))
            {
                layer.gameObject.SetActive(false);
                Object.Destroy(layer.gameObject);
                return;
            }
            clubList.StopMovement();
            rosterList.StopMovement();
            closeClub = Return;
            scoutingControls.gameObject.SetActive(false);
        }

        private static void DecoratePlayer(Button button, LegacyOpeningLeague.LeagueMember member)
        {
            var label = button.transform.Find("Label").GetComponent<Text>();
            label.rectTransform.anchorMin = new Vector2(.21f, 0);
            label.rectTransform.anchorMax = new Vector2(.98f, 1);
            var nation = new GameObject("Rival Nation", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            nation.transform.SetParent(button.transform, false);
            nation.gameObject.layer = button.gameObject.layer;
            nation.rectTransform.anchorMin = nation.rectTransform.anchorMax = new Vector2(.12f, .5f);
            nation.rectTransform.sizeDelta = new Vector2(31, 19);
            nation.raycastTarget = false;
            LegacyRosterPortraits.ShowNationFlag(nation, member.Draft.PlayerIdentity.Nation);
        }
    }
}
